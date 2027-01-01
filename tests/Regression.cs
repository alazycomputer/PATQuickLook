using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QuickLook.Common.Plugin;
using QuickLook.Plugin.PATPreview;

// Compiled with tools/Preview.cs against the unpacked release DLL.
// Inspect internal geometry without changing the plugin's public surface.
internal static class Regression
{
    static void Expect(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    static double Coordinate(object segment, string name)
    {
        return (double)segment.GetType().GetField(name).GetValue(segment);
    }

    static void Geometry(string path)
    {
        File.WriteAllText(path,
            "*Dash,Comment; ignore\n0,1000000,0,0.25,-1,0.5,-0.5 ; inline\n" +
            "NaN,0,0,0,1\n0,0,0,0,Infinity\n0,0,0,0,1,[A,shape.shx]\n" +
            "*Single\n0,0,0,0,0,.25,-.75\n*Dots\n0,0,0,0,1,0,-1\n" +
            "*Tiny\n0,0,0,0,1e-12,5e-13,-5e-13\n*Gaps\n0,0,0,0,1,-.000000001\n" +
            "*Far\n0,0,12345,0,0,1,-1\n*Long\n0,0,1,1e12,1\n");

        var assembly = typeof(Plugin).Assembly;
        var ns = typeof(Plugin).Namespace + ".";
        var parse = assembly.GetType(ns + "PatParser", true).GetMethod("Parse");
        var defs = (IList)parse.Invoke(null, new object[] { path });
        Expect(defs.Count == 7, "Definition count");
        var type = defs[0].GetType();
        Expect((int)type.GetField("SkippedRows").GetValue(defs[0]) == 2, "Nonfinite input");
        Expect((bool)type.GetField("HasComplexShapes").GetValue(defs[0]), "Missing SHX warning");
        var generate = assembly.GetType(ns + "PatRenderer", true).GetMethod("GenerateSegments",
            BindingFlags.NonPublic | BindingFlags.Static, null, new[] { type }, null);
        Func<int, object[]> segments = i =>
            ((IList)generate.Invoke(null, new[] { defs[i] })).Cast<object>().ToArray();
        Expect(segments(0).Any(s => Coordinate(s, "Y1") == -1 && Coordinate(s, "X1") == .25
            && Coordinate(s, "X2") == .75), "Negative spacing and dash phase");
        var single = segments(1);
        Expect(single.Length > 1 && single.All(s => Coordinate(s, "X2") - Coordinate(s, "X1") <= .25),
            "Zero spacing lost the dash sequence");
        var dots = segments(2);
        Expect(dots.Length > 0 && dots.All(s => (bool)s.GetType().GetField("IsDot").GetValue(s)), "Dots");
        Expect(segments(3).Length > 0, "Small units");
        bool blocked = false;
        try { segments(4); }
        catch (TargetInvocationException e) { blocked = e.InnerException is InvalidDataException; }
        Expect(blocked, "Unbounded gap-only traversal");
        var far = segments(5);
        Expect(far.Length > 0 && far.All(s => Coordinate(s, "Y1") == 12345), "Distant origin");
        Expect(segments(6).Length == 13, "Continuous line phase");
        Console.WriteLine("Parser and geometry checks passed.");
    }

    static void LongFooter(string path)
    {
        File.WriteAllText(path, "*WRAP," + new string('M', 42) + "\n45,0,0,0,1\n");
        IViewer viewer = new Plugin();
        viewer.Init();
        try
        {
            var context = new ContextObject();
            viewer.Prepare(path, context);
            viewer.View(path, context);
            var grid = (Grid)context.ViewerContent;
            var canvas = ((Border)grid.Children[1]).Child;
            var footer = (TextBlock)grid.Children[2];
            var original = Preview.PatternPixels(Preview.Render(grid));
            string caption = footer.Text;
            foreach (int delta in new[] { 120, -120, -120, -120 })
            {
                canvas.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, delta)
                    { RoutedEvent = UIElement.MouseWheelEvent });
                Preview.Render(grid);
            }
            Expect(footer.Text.Contains("0.69"), "Unexpected wheel scale");
            canvas.GetType().GetMethod("ResetScale").Invoke(canvas, null);
            Expect(footer.Text == caption && original.SequenceEqual(Preview.PatternPixels(Preview.Render(grid))),
                "Reset changed the footer or canvas position");
        }
        finally { viewer.Cleanup(); }
    }

    static byte[] Pixels(string path)
    {
        var decoder = new PngBitmapDecoder(new Uri(Path.GetFullPath(path)),
            BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        return Preview.PatternPixels(new FormatConvertedBitmap(decoder.Frames[0], PixelFormats.Pbgra32, null, 0));
    }

    static void Compare(string output, string reference)
    {
        var names = Directory.GetFiles(reference, "*.png").Select(Path.GetFileName).ToArray();
        Expect(names.Contains("037.png") && names.Contains("043.png"), "Missing reference grids");
        foreach (var name in names)
        {
            var expected = Pixels(Path.Combine(reference, name));
            var actual = Pixels(Path.Combine(output, name));
            // Exclude header, frame and footer. Compare monochrome intensity
            // in the pattern area, allowing small rasterization differences.
            long delta = 0;
            for (int i = 0; i < expected.Length; i += 4) delta += Math.Abs(expected[i] - actual[i]);
            double error = delta * 4.0 / expected.Length;
            Console.WriteLine("{0} mean pixel error {1:F4} / 255", name, error);
            Expect(error < 1.0, "Visual regression in " + name);
        }
    }

    [STAThread]
    internal static int Main(string[] args)
    {
        try
        {
            string samples = args[0], output = args[1], reference = args[2];
            Expect(!String.Equals(Path.GetFullPath(output).TrimEnd('\\'), Path.GetFullPath(reference).TrimEnd('\\'),
                StringComparison.OrdinalIgnoreCase), "Test output must be separate from the references");
            var fixtures = Directory.CreateDirectory(Path.Combine(output, "..", "fixtures"));
            Geometry(Path.Combine(fixtures.FullName, "geometry.pat"));
            LongFooter(Path.Combine(fixtures.FullName, "wrap.pat"));
            if (Preview.Main(new[] { samples, output }) != 0) return 1;
            foreach (var png in Directory.GetFiles(reference, "*.png"))
                Expect(File.Exists(Path.Combine(samples, Path.GetFileNameWithoutExtension(png) + ".pat")),
                    "Missing sample for " + png);
            Compare(output, reference);
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
