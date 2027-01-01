using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QuickLook.Common.Plugin;
using QuickLook.Plugin.PATPreview;

// Exercise the same IViewer entry points as QuickLook. No screenshot of the
// desktop, installed plugin or AutoCAD process is needed.
internal static class Preview
{
    const int Width = 760, Height = 620;

    internal static RenderTargetBitmap Render(Grid view)
    {
        view.Measure(new Size(Width, Height));
        view.Arrange(new Rect(0, 0, Width, Height));
        view.UpdateLayout();
        var image = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        image.Render(view);
        return image;
    }

    internal static byte[] PatternPixels(BitmapSource image)
    {
        var region = new Int32Rect(26, 68, Width - 52, 480);
        var data = new byte[region.Width * region.Height * 4];
        image.CopyPixels(region, data, region.Width * 4, 0);
        return data;
    }

    static void Capture(IViewer viewer, string path, string output)
    {
        if (!viewer.CanHandle(path)) throw new InvalidDataException("Unsupported file");
        var context = new ContextObject();
        viewer.Prepare(path, context);
        viewer.View(path, context);
        var grid = context.ViewerContent as Grid;
        if (grid == null || grid.Children.Count != 3)
        {
            var message = context.ViewerContent as StackPanel;
            throw new InvalidDataException(message == null ? "No preview" :
                string.Join(" ", message.Children.OfType<TextBlock>().Select(t => t.Text)));
        }

        var canvas = ((Border)grid.Children[1]).Child;
        var original = Render(grid);
        var pixels = PatternPixels(original);
        bool visible = false;
        for (int i = 0; i < pixels.Length; i += 4)
            if (pixels[i + 3] == 255 && pixels[i] < 230) { visible = true; break; }
        if (!visible) throw new InvalidDataException("Empty pattern");

        var wheel = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, 120)
            { RoutedEvent = UIElement.MouseWheelEvent };
        canvas.RaiseEvent(wheel);
        if (!wheel.Handled || PatternPixels(Render(grid)).SequenceEqual(pixels))
            throw new InvalidOperationException("Wheel did not change the preview");
        canvas.GetType().GetMethod("ResetScale").Invoke(canvas, null);
        if (!PatternPixels(Render(grid)).SequenceEqual(pixels))
            throw new InvalidOperationException("Reset did not restore the preview");

        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(original));
        var name = Path.GetFileNameWithoutExtension(path);
        using (var file = File.Create(Path.Combine(output, name + ".png"))) png.Save(file);
    }

    [STAThread]
    internal static int Main(string[] args)
    {
        if (args.Length != 2) return 2;
        Directory.CreateDirectory(args[1]);
        var files = Directory.GetFiles(args[0], "*.pat");
        IViewer viewer = new Plugin();
        viewer.Init();
        int errors = 0;
        foreach (var file in files)
        {
            try { Capture(viewer, file, args[1]); }
            catch (Exception ex)
            {
                ++errors;
                Console.Error.WriteLine("{0} - {1}", Path.GetFileName(file), ex.Message);
            }
            finally { viewer.Cleanup(); }
        }
        Console.WriteLine("{0}/{1} previews passed visibility, zoom and reset checks.",
            files.Length - errors, files.Length);
        return errors == 0 && files.Length > 0 ? 0 : 1;
    }
}
