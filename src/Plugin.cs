using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using QuickLook.Common.Plugin;

[assembly: System.Reflection.AssemblyVersion("1.2.1.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.1.0")]

namespace QuickLook.Plugin.PATPreview
{
    public class Plugin : IViewer
    {
        public int Priority => 50;

        public void Init()
        {
        }

        public bool CanHandle(string path)
        {
            return !Directory.Exists(path)
                && string.Equals(Path.GetExtension(path), ".pat", StringComparison.OrdinalIgnoreCase);
        }

        public void Prepare(string path, ContextObject context)
        {
            context.PreferredSize = new Size { Width = 760, Height = 620 };
        }

        public void View(string path, ContextObject context)
        {
            try
            {
                var definitions = PatParser.Parse(path);

                if (definitions.Count == 0)
                {
                    context.ViewerContent = MakeMessage(
                        "PAT Preview",
                        "No valid AutoCAD hatch definition was found in this file.");
                    context.Title = Path.GetFileName(path);
                    context.IsBusy = false;
                    return;
                }

                var definition = definitions[0];

                var root = new Grid
                {
                    Background = Brushes.White,
                    Margin = new Thickness(12),
                    ClipToBounds = true
                };

                root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                root.RowDefinitions.Add(new RowDefinition
                {
                    Height = new GridLength(1, GridUnitType.Star),
                    MinHeight = 180
                });
                root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                var header = new TextBlock
                {
                    Text = definition.Name,
                    FontSize = 22,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.Black,
                    Margin = new Thickness(8, 4, 8, 8)
                };
                Grid.SetRow(header, 0);
                root.Children.Add(header);

                var canvas = new PatCanvas(definition);
                var caption = definition.Description;
                if (definitions.Count > 1) caption += $"  •  First of {definitions.Count} patterns";
                if (definition.HasComplexShapes) caption += "  •  Complex SHX shape references are not rendered.";
                if (definition.SkippedRows > 0) caption += $"  •  Skipped invalid rows: {definition.SkippedRows}";

                var border = new Border
                {
                    Background = Brushes.White,
                    BorderBrush = new SolidColorBrush(Color.FromRgb(210, 210, 210)),
                    BorderThickness = new Thickness(1),
                    Child = canvas,
                    Margin = new Thickness(8),
                    ClipToBounds = true
                };

                Grid.SetRow(border, 1);
                root.Children.Add(border);

                var defaultFooter = caption + "  •  Wheel = scale, double-click = reset";
                var footer = new TextBlock
                {
                    Text = defaultFooter,
                    FontSize = 12,
                    Foreground = Brushes.Gray,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(8, 4, 8, 8)
                };

                Grid.SetRow(footer, 2);
                root.Children.Add(footer);

                canvas.ScaleChanged += (s, e) =>
                {
                    // Restore the original wrapping as well as the geometry.
                    footer.Text = canvas.IsDefaultScale ? defaultFooter : caption +
                                  "  •  Scale " + canvas.ScaleText +
                                  "  •  Wheel = scale, double-click = reset";
                };

                context.ViewerContent = root;
                context.Title = Path.GetFileName(path);
                context.IsBusy = false;
            }
            catch (Exception ex)
            {
                context.ViewerContent = MakeMessage(
                    "PAT Preview Error",
                    ex.Message);
                context.Title = Path.GetFileName(path);
                context.IsBusy = false;
            }
        }

        private static UIElement MakeMessage(string title, string message)
        {
            var panel = new StackPanel
            {
                Margin = new Thickness(24),
                VerticalAlignment = VerticalAlignment.Center
            };

            panel.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 24,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 12)
            });

            panel.Children.Add(new TextBlock
            {
                Text = message,
                FontSize = 14,
                Foreground = Brushes.Gray,
                TextWrapping = TextWrapping.Wrap
            });

            return panel;
        }

        public void Cleanup()
        {
        }
    }

    internal sealed class PatDefinition
    {
        public string Name;
        public string Description;
        public List<PatLine> Lines = new List<PatLine>();
        public bool HasComplexShapes;
        public int SkippedRows;
    }

    internal sealed class PatLine
    {
        public double Angle;
        public double OriginX;
        public double OriginY;
        public double DeltaX;
        public double DeltaY;
        public List<double> Dashes = new List<double>();
    }

    internal static class PatParser
    {
        public static List<PatDefinition> Parse(string path)
        {
            var result = new List<PatDefinition>();
            PatDefinition current = null;

            foreach (var raw in File.ReadLines(path))
            {
                var comment = raw.IndexOf(';');
                var line = (comment < 0 ? raw : raw.Substring(0, comment)).Trim().TrimEnd((char)26).TrimEnd();

                if (line.Length == 0 || line.StartsWith(";"))
                    continue;

                if (line.StartsWith("*"))
                {
                    if (current != null && current.Lines.Count > 0)
                        result.Add(current);

                    var header = line.Substring(1);
                    var comma = header.IndexOf(',');

                    current = new PatDefinition
                    {
                        Name = comma >= 0 ? header.Substring(0, comma).Trim() : header.Trim(),
                        Description = comma >= 0 ? header.Substring(comma + 1).Trim() : ""
                    };

                    continue;
                }

                if (current == null)
                    continue;

                // Standard PAT geometry line:
                // angle, originX, originY, deltaX, deltaY [, dash, gap, ...]
                // Complex shape references such as [BAT,xxx.shx,...] are flagged.
                if (line.Contains("[") && line.Contains("]"))
                {
                    current.HasComplexShapes = true;
                    continue;
                }

                var parts = line.Split(',');
                var values = new double[parts.Length];
                var valid = parts.Length >= 5;
                for (int i = 0; valid && i < parts.Length; i++)
                {
                    valid = double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture,
                        out values[i]) && !double.IsNaN(values[i]) && !double.IsInfinity(values[i]);
                }
                if (!valid)
                {
                    current.SkippedRows++;
                    continue;
                }

                var p = new PatLine
                {
                    Angle = values[0],
                    OriginX = values[1],
                    OriginY = values[2],
                    DeltaX = values[3],
                    DeltaY = values[4]
                };

                for (int i = 5; i < values.Length; i++)
                    p.Dashes.Add(values[i]);

                current.Lines.Add(p);
            }

            if (current != null && current.Lines.Count > 0)
                result.Add(current);

            return result;
        }
    }


    internal sealed class PatCanvas : FrameworkElement
    {
        private readonly DrawingGroup _drawing;
        private readonly double _baseScale;
        private readonly PatDefinition _definition;
        private readonly double _cx, _cy, _minScale;
        private StreamGeometry _lines, _dots;
        private double _coverage;
        private static readonly SolidColorBrush Stroke = MakeStroke();

        private static SolidColorBrush MakeStroke()
        {
            var brush = new SolidColorBrush(Color.FromRgb(70, 70, 70));
            brush.Freeze();
            return brush;
        }

        private double _patScale = 1.0;

        public event EventHandler ScaleChanged;

        public bool IsDefaultScale => _patScale == 1;

        public string ScaleText =>
            _patScale.ToString("0.00", CultureInfo.InvariantCulture) + "×";

        public PatCanvas(PatDefinition definition)
        {
            var segments = PatRenderer.GenerateSegments(definition);

            _baseScale = PatRenderer.CalculateNativeScale(segments);
            if (segments.Count == 0 || double.IsInfinity(_baseScale))
                throw new InvalidDataException("No drawable lines in the preview area.");
            _definition = definition;
            _cx = (segments.Min(s => Math.Min(s.X1, s.X2)) + segments.Max(s => Math.Max(s.X1, s.X2))) / 2;
            _cy = (segments.Min(s => Math.Min(s.Y1, s.Y2)) + segments.Max(s => Math.Max(s.Y1, s.Y2))) / 2;
            _minScale = Math.Max(0.05, Math.Min(1, Math.Sqrt(segments.Count / 24000.0)));
            _drawing = BuildDrawing(segments, _baseScale);

            Focusable = true;
            ClipToBounds = true;
            SnapsToDevicePixels = true;

            AddHandler(
                UIElement.MouseWheelEvent,
                new MouseWheelEventHandler(OnMouseWheel),
                true);

            MouseLeftButtonDown += OnMouseLeftButtonDown;
        }

        private DrawingGroup BuildDrawing(
            List<PatRenderer.Segment> segments,
            double scale)
        {
            var group = new DrawingGroup();

            using (var dc = group.Open())
            {
                var cx = _cx;
                var cy = _cy;
                var pen = new Pen(Stroke, 1.0);
                pen.Freeze();

                foreach (var s in segments)
                {
                    if (s.IsDot)
                    {
                        dc.DrawEllipse(pen.Brush, null, new Point(
                            (s.X1 - cx) * scale, -(s.Y1 - cy) * scale), 0.9, 0.9);
                        continue;
                    }
                    dc.DrawLine(
                        pen,
                        new Point(
                            (s.X1 - cx) * scale,
                            -(s.Y1 - cy) * scale),
                        new Point(
                            (s.X2 - cx) * scale,
                            -(s.Y2 - cy) * scale));
                }
            }

            group.Freeze();
            return group;
        }

        // Expand only when zoom exposes new PAT coordinates. Keep a single
        // enlarged vector cache and the original 1x drawing for exact reset.
        private bool PrepareZoom(double scale)
        {
            var required = Math.Max(1, 1 / scale);
            if (_coverage >= required) return true;
            var extent = Math.Min(1 / _minScale, required * 1.5);
            List<PatRenderer.Segment> segments;
            try
            {
                segments = PatRenderer.GenerateSegments(_definition, 560 * extent / _baseScale, _cx, _cy);
            }
            catch (InvalidDataException)
            {
                // A nonuniform pattern can exceed the estimate. Try just the
                // visible bounds, then keep the last complete view.
                extent = required;
                try
                {
                    segments = PatRenderer.GenerateSegments(_definition, 560 * extent / _baseScale, _cx, _cy);
                }
                catch (InvalidDataException) { return false; }
            }

            var lines = new StreamGeometry();
            var dots = new StreamGeometry();
            using (var path = lines.Open())
            using (var marks = dots.Open())
            {
                foreach (var segment in segments)
                {
                    var start = new Point((segment.X1 - _cx) * _baseScale, (_cy - segment.Y1) * _baseScale);
                    if (segment.IsDot)
                    {
                        marks.BeginFigure(start, false, false);
                        marks.LineTo(new Point(start.X + 0.0001, start.Y), true, false);
                    }
                    else
                    {
                        path.BeginFigure(start, false, false);
                        path.LineTo(new Point((segment.X2 - _cx) * _baseScale,
                            (_cy - segment.Y2) * _baseScale), true, false);
                    }
                }
            }
            lines.Freeze();
            dots.Freeze();
            _lines = lines;
            _dots = dots;
            _coverage = extent;
            return true;
        }

        private void OnMouseWheel(object sender, MouseWheelEventArgs e)
        {
            ChangeScale(e.Delta > 0 ? 1.20 : 1.0 / 1.20);
            e.Handled = true;
        }

        private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                ResetScale();
                e.Handled = true;
            }
        }

        public void ChangeScale(double factor)
        {
            var old = _patScale;
            var next = Clamp(old * factor, _minScale, 100.0);
            if (Math.Abs(next - 1) < 0.000001) next = 1;
            if (next != 1 && !PrepareZoom(next)) return;
            _patScale = next;

            if (Math.Abs(old - _patScale) < 0.000001)
                return;

            InvalidateVisual();
            ScaleChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ResetScale()
        {
            if (Math.Abs(_patScale - 1.0) < 0.000001)
                return;

            _patScale = 1.0;
            InvalidateVisual();
            ScaleChanged?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);

            var width = ActualWidth;
            var height = ActualHeight;

            if (width <= 1 || height <= 1)
                return;

            dc.DrawRectangle(
                Brushes.White,
                null,
                new Rect(0, 0, width, height));

            dc.PushClip(new RectangleGeometry(
                new Rect(0.5, 0.5, Math.Max(0, width - 1), Math.Max(0, height - 1))));

            dc.PushTransform(new TranslateTransform(width / 2.0, height / 2.0));
            if (_patScale == 1)
            {
                dc.DrawDrawing(_drawing);
            }
            else
            {
                // Counter-scale pen widths so only the geometry changes size.
                double half = 280 * Math.Max(1, _patScale);
                dc.PushClip(new RectangleGeometry(new Rect(-half, -half, 2 * half, 2 * half)));
                dc.PushTransform(new ScaleTransform(_patScale, _patScale));
                dc.DrawGeometry(null, new Pen(Stroke, 1 / _patScale), _lines);
                var dotPen = new Pen(Stroke, 1.8 / _patScale)
                {
                    StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
                };
                dc.DrawGeometry(null, dotPen, _dots);
                dc.Pop();
                dc.Pop();
            }
            dc.Pop();

            var borderPen = new Pen(
                new SolidColorBrush(Color.FromRgb(205, 205, 205)), 1.0);

            dc.DrawRectangle(
                null,
                borderPen,
                new Rect(0.5, 0.5, Math.Max(0, width - 1),
                         Math.Max(0, height - 1)));
            dc.Pop();
        }

        private static double Clamp(double value, double min, double max)
        {
            return Math.Max(min, Math.Min(max, value));
        }
    }

    internal static class PatRenderer
    {
        // This renderer follows the geometry strategy used by FreeCAD's
        // TechDraw PAT engine: PAT delta-X is the along-line offset and
        // delta-Y is the perpendicular interval.  Each line family is
        // generated over a finite preview box, and the dash sequence is
        // repeated along the line.  See FreeCAD HatchLine.cpp:
        // https://github.com/FreeCAD/FreeCAD/blob/main/src/Mod/TechDraw/App/DrawGeomHatch.cpp
        private const double Eps = 1e-10;
        private const double Degrees = Math.PI / 180.0;
        private const int MaxSegments = 32000;
        private const int MaxOperations = 1500000;

        public static BitmapSource Render(PatDefinition definition, int width, int height)
        {
            var segments = GenerateSegments(definition);

            var drawing = new DrawingVisual();
            using (var dc = drawing.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));

                if (segments.Count == 0)
                {
                    DrawNoGeometry(dc, width, height);
                }
                else
                {
                    DrawFitted(dc, segments, width, height);
                }

                var borderPen = new Pen(
                    new SolidColorBrush(Color.FromRgb(205, 205, 205)), 1.0);
                dc.DrawRectangle(
                    null,
                    borderPen,
                    new Rect(0.5, 0.5, width - 1.0, height - 1.0));
            }

            var bitmap = new RenderTargetBitmap(
                width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(drawing);
            bitmap.Freeze();
            return bitmap;
        }

        internal sealed class Segment
        {
            public double X1;
            public double Y1;
            public double X2;
            public double Y2;
            public bool IsDot;
        }

        internal static double CalculateNativeScale(List<Segment> segments)
        {
            // PAT files have no inherent screen pixel size. Define 1.00x as a
            // fixed, deterministic presentation scale based on the generated
            // vector tile itself. This is NOT recalculated from the QuickLook
            // window, so resizing the window does not change PAT scale.
            if (segments == null || segments.Count == 0)
                return 1.0;

            var minX = segments.Min(s => Math.Min(s.X1, s.X2));
            var maxX = segments.Max(s => Math.Max(s.X1, s.X2));
            var minY = segments.Min(s => Math.Min(s.Y1, s.Y2));
            var maxY = segments.Max(s => Math.Max(s.Y1, s.Y2));

            var spanX = Math.Abs(maxX - minX);
            var spanY = Math.Abs(maxY - minY);
            var span = Math.Max(spanX, spanY);

            if (span <= 0 || double.IsNaN(span) || double.IsInfinity(span))
                return 1.0;

            // A fixed 560-unit virtual preview. The canvas is merely a window
            // onto this drawing; it does not determine the scale.
            return 560.0 / span;
        }

        internal static List<Segment> GenerateSegments(PatDefinition definition)
        {
            if (definition == null || definition.Lines.Count == 0) return new List<Segment>();
            var span = PreviewSpan(definition);
            var result = GenerateSegments(definition, span, 0, 0);
            // A very long gap can cover the whole sample around (0,0).
            // Retry at the start of a visible mark without changing phase.
            if (result.Count == 0)
            {
                foreach (var line in definition.Lines)
                {
                    if (line.Dashes.Count != 0 && line.Dashes.All(d => d < 0)) continue;
                    var lead = -line.Dashes.TakeWhile(d => d < 0).Sum();
                    var angle = (line.Angle % 360) * Degrees;
                    return GenerateSegments(definition, span,
                        line.OriginX + lead * Math.Cos(angle), line.OriginY + lead * Math.Sin(angle));
                }
            }
            return result;
        }

        internal static List<Segment> GenerateSegments(PatDefinition definition,
            double virtualSize, double cx, double cy)
        {
            var result = new List<Segment>();
            if (definition == null || definition.Lines.Count == 0)
                return result;

            if (!(virtualSize > 0) || double.IsInfinity(virtualSize))
                throw new InvalidDataException("Invalid PAT drawing extent.");

            var radius = virtualSize / 2;
            var budget = MaxOperations;
            foreach (var line in definition.Lines)
                AddLineFamily(result, line, cx - radius, cx + radius,
                    cy - radius, cy + radius, ref budget);

            return result;
        }

        private static double PreviewSpan(PatDefinition definition)
        {
            // One dash cycle sweeps a strip of area period * perpendicular
            // spacing. Its square root is a length even for oblique families
            // with tiny spacing and very long gaps. Phase has no effect.
            var sizes = new List<double>();
            double shortest = double.MaxValue, marks = 0, ink = 0;
            foreach (var line in definition.Lines)
            {
                var spacing = Math.Abs(line.DeltaY);
                var period = DashPeriod(line.Dashes);
                if (spacing == 0)
                {
                    if (period > 0) sizes.Add(period);
                    continue;
                }
                shortest = Math.Min(shortest, spacing);
                if (period == 0)
                {
                    sizes.Add(spacing);
                    ink += 1 / spacing;
                    continue;
                }
                var area = spacing * period;
                sizes.Add(Math.Sqrt(area));
                marks += line.Dashes.Count(d => d >= 0) / area;
                ink += line.Dashes.Sum(d => Math.Max(d, 0)) / area;
            }
            if (sizes.Count == 0) return 12;
            sizes.Sort();
            var typical = sizes[sizes.Count / 2];
            // Traced hatches sometimes encode individual short strokes with
            // a very long blank tail. Their cycle area overestimates the
            // useful field of view. Bound the sample before enumerating
            // parallel members, without modifying any PAT coordinates.
            double membersPerUnit = definition.Lines
                .Where(line => line.DeltaY != 0)
                .Sum(line => 1 / Math.Abs(line.DeltaY));
            if (5 * typical * membersPerUnit > MaxOperations / 12)
            {
                var steps = definition.Lines.Where(line => line.DeltaY != 0)
                    .Select(line => Math.Sqrt(line.DeltaX * line.DeltaX + line.DeltaY * line.DeltaY))
                    .OrderBy(step => step).ToArray();
                if (steps.Length > 0)
                    typical = Math.Min(typical, steps[steps.Length / 2]);
            }
            // Retain the original framing for regular, simple grids.
            var span = sizes.Count <= 5 && shortest >= typical * 0.6 && shortest < double.MaxValue
                ? 12 * shortest : 5 * typical;
            // Reserve headroom for clipped edges and avoid packing dense
            // motifs together until adjacent strokes become indistinguishable.
            if (marks > 0) span = Math.Min(span, Math.Sqrt(4200 / marks));
            if (ink > 0) span = Math.Min(span, 90 / ink);
            return span;
        }

        private static void AddLineFamily(
            List<Segment> output,
            PatLine line,
            double minX,
            double maxX,
            double minY,
            double maxY, ref int budget)
        {
            var angle = (line.Angle % 360) * Degrees;
            var ux = Math.Cos(angle);
            var uy = Math.Sin(angle);
            var nx = -uy;
            var ny = ux;

            var interval = line.DeltaY;
            var offset = line.DeltaX;

            // With no perpendicular separation there is only one member,
            // but it still has the normal dash sequence and phase.
            bool single = interval == 0;
            if (single) interval = 1;

            var originX = line.OriginX;
            var originY = line.OriginY;

            // Equivalent to FreeCAD's makeEdgeOverlay(): project the four
            // bounding-box corners onto the hatch normal divided by interval.
            var p1 = (minX - originX) * nx + (maxY - originY) * ny;
            var p2 = (maxX - originX) * nx + (maxY - originY) * ny;
            var p3 = (minX - originX) * nx + (minY - originY) * ny;
            var p4 = (maxX - originX) * nx + (minY - originY) * ny;

            var a = p1 / interval;
            var b = p2 / interval;
            var c = p3 / interval;
            var d = p4 / interval;

            var firstRepeat = single ? 0 : Math.Ceiling(Math.Min(Math.Min(a, b), Math.Min(c, d)));
            var lastRepeat = single ? 0 : Math.Floor(Math.Max(Math.Max(a, b), Math.Max(c, d)));
            var count = lastRepeat - firstRepeat + 1;
            if (!(count <= budget) || Math.Abs(firstRepeat) > 9e15)
                throw new InvalidDataException("PAT line spacing exceeds preview limits.");

            var dashPeriod = DashPeriod(line.Dashes);
            var dashes = line.Dashes;

            // Bound candidate visits, including lines consisting only of gaps.
            // Integer loop counters avoid rollover at distant PAT origins.
            for (int member = 0; member < count; member++)
            {
                if (--budget < 0 || output.Count >= MaxSegments)
                    throw new InvalidDataException("PAT exceeds the preview detail limit.");
                var i = firstRepeat + member;
                var normal = originX * nx + originY * ny + i * interval;
                if (double.IsNaN(normal) || double.IsInfinity(normal))
                    throw new InvalidDataException("Invalid PAT line position.");
                var currentOriginX = normal * nx;
                var currentOriginY = normal * ny;
                if (dashes.Count == 0)
                {
                    AddSinglePatLine(output, currentOriginX, currentOriginY,
                        ux, uy, minX, maxX, minY, maxY);
                    continue;
                }
                if (dashPeriod == 0)
                {
                    AddDotIfInside(output, originX + i * (offset * ux + interval * nx),
                        originY + i * (offset * uy + interval * ny), minX, maxX, minY, maxY);
                    continue;
                }

                // Moving a whole number of dash cycles leaves a line unchanged.
                // Reduce the phase before computing the visible cycle range.
                var phase = ((originX * ux + originY * uy) % dashPeriod
                    + (i * (offset % dashPeriod)) % dashPeriod) % dashPeriod;
                currentOriginX += phase * ux;
                currentOriginY += phase * uy;

                // Find a dash-index range broad enough to cross the preview box.
                double firstDash;
                double lastDash;

                if (Math.Abs(ux) > Math.Abs(uy))
                {
                    firstDash = ux > 0
                        ? Math.Floor((minX - currentOriginX) / (dashPeriod * ux))
                        : Math.Floor((maxX - currentOriginX) / (dashPeriod * ux));

                    lastDash = ux > 0
                        ? Math.Ceiling((maxX - currentOriginX) / (dashPeriod * ux))
                        : Math.Ceiling((minX - currentOriginX) / (dashPeriod * ux));
                }
                else
                {
                    firstDash = uy > 0
                        ? Math.Floor((minY - currentOriginY) / (dashPeriod * uy))
                        : Math.Floor((maxY - currentOriginY) / (dashPeriod * uy));

                    lastDash = uy > 0
                        ? Math.Ceiling((maxY - currentOriginY) / (dashPeriod * uy))
                        : Math.Ceiling((minY - currentOriginY) / (dashPeriod * uy));
                }

                if (!((lastDash - firstDash) * dashes.Count <= budget))
                    throw new InvalidDataException("PAT dash frequency exceeds preview limits.");
                for (int cycle = 0; cycle < lastDash - firstDash; cycle++)
                {
                    var j = firstDash + cycle;
                    budget -= dashes.Count;
                    var currentX = currentOriginX + j * dashPeriod * ux;
                    var currentY = currentOriginY + j * dashPeriod * uy;

                    foreach (var dash in dashes)
                    {
                        var length = Math.Abs(dash);
                        var nextX = currentX + length * ux;
                        var nextY = currentY + length * uy;

                        // Positive = visible segment. Negative = gap.
                        // Zero is a dot drawn in display units.
                        if (dash > 0)
                        {
                            AddClippedSegment(
                                output,
                                currentX, currentY,
                                nextX, nextY,
                                minX, maxX, minY, maxY);
                        }
                        else if (dash == 0)
                        {
                            AddDotIfInside(
                                output,
                                currentX, currentY,
                                minX, maxX, minY, maxY);
                        }

                        currentX = nextX;
                        currentY = nextY;

                        if (output.Count >= MaxSegments)
                            throw new InvalidDataException("PAT exceeds the preview detail limit.");
                    }
                }
            }
        }

        private static void AddSinglePatLine(
            List<Segment> output,
            double ox,
            double oy,
            double ux,
            double uy,
            double minX,
            double maxX,
            double minY,
            double maxY)
        {
            var radius = Math.Sqrt(
                (maxX - minX) * (maxX - minX) +
                (maxY - minY) * (maxY - minY)) * 2.0;

            var middle = (minX + maxX) * ux / 2 + (minY + maxY) * uy / 2;
            ox += middle * ux;
            oy += middle * uy;
            var x1 = ox - ux * radius;
            var y1 = oy - uy * radius;
            var x2 = ox + ux * radius;
            var y2 = oy + uy * radius;

            AddClippedSegment(output, x1, y1, x2, y2,
                minX, maxX, minY, maxY);
        }

        private static void AddClippedSegment(
            List<Segment> output,
            double x1,
            double y1,
            double x2,
            double y2,
            double minX,
            double maxX,
            double minY,
            double maxY)
        {
            if (!ClipLineToRect(
                    ref x1, ref y1, ref x2, ref y2,
                    minX, maxX, minY, maxY))
                return;

            output.Add(new Segment
            {
                X1 = x1,
                Y1 = y1,
                X2 = x2,
                Y2 = y2
            });
        }

        private static bool ClipLineToRect(
            ref double x1,
            ref double y1,
            ref double x2,
            ref double y2,
            double minX,
            double maxX,
            double minY,
            double maxY)
        {
            var dx = x2 - x1;
            var dy = y2 - y1;
            var t0 = 0.0;
            var t1 = 1.0;

            if (!ClipTest(-dx, x1 - minX, ref t0, ref t1)) return false;
            if (!ClipTest( dx, maxX - x1, ref t0, ref t1)) return false;
            if (!ClipTest(-dy, y1 - minY, ref t0, ref t1)) return false;
            if (!ClipTest( dy, maxY - y1, ref t0, ref t1)) return false;

            var nx1 = x1 + t0 * dx;
            var ny1 = y1 + t0 * dy;
            var nx2 = x1 + t1 * dx;
            var ny2 = y1 + t1 * dy;

            x1 = nx1;
            y1 = ny1;
            x2 = nx2;
            y2 = ny2;

            return x2 != x1 || y2 != y1;
        }

        private static bool ClipTest(double p, double q, ref double t0, ref double t1)
        {
            if (p == 0)
                return q >= 0;

            var r = q / p;
            if (p < 0)
            {
                if (r > t1) return false;
                if (r > t0) t0 = r;
            }
            else
            {
                if (r < t0) return false;
                if (r < t1) t1 = r;
            }

            return true;
        }

        private static void AddDotIfInside(
            List<Segment> output,
            double x,
            double y,
            double minX,
            double maxX,
            double minY,
            double maxY)
        {
            if (!(x >= minX && x <= maxX && y >= minY && y <= maxY))
                return;


            output.Add(new Segment
            {
                IsDot = true,
                X1 = x,
                Y1 = y,
                X2 = x,
                Y2 = y
            });
        }

        private static double DashPeriod(List<double> dashes)
        {
            if (dashes == null || dashes.Count == 0)
                return 0.0;

            return dashes.Sum(x => Math.Abs(x));
        }

        private static void DrawFitted(
            DrawingContext dc,
            List<Segment> segments,
            int width,
            int height)
        {
            var minX = segments.Min(s => Math.Min(s.X1, s.X2));
            var maxX = segments.Max(s => Math.Max(s.X1, s.X2));
            var minY = segments.Min(s => Math.Min(s.Y1, s.Y2));
            var maxY = segments.Max(s => Math.Max(s.Y1, s.Y2));

            var dataWidth = Math.Max(maxX - minX, Eps);
            var dataHeight = Math.Max(maxY - minY, Eps);
            var margin = 24.0;
            var scale = Math.Min(
                (width - margin * 2.0) / dataWidth,
                (height - margin * 2.0) / dataHeight);

            var cx = (minX + maxX) / 2.0;
            var cy = (minY + maxY) / 2.0;
            var px = width / 2.0;
            var py = height / 2.0;

            var pen = new Pen(
                new SolidColorBrush(Color.FromRgb(105, 105, 105)), 1.0);
            pen.Freeze();

            foreach (var s in segments)
            {
                if (s.IsDot)
                {
                    dc.DrawEllipse(pen.Brush, null, new Point(px + (s.X1 - cx) * scale,
                        py - (s.Y1 - cy) * scale), 0.9, 0.9);
                    continue;
                }
                dc.DrawLine(
                    pen,
                    new Point(px + (s.X1 - cx) * scale,
                              py - (s.Y1 - cy) * scale),
                    new Point(px + (s.X2 - cx) * scale,
                              py - (s.Y2 - cy) * scale));
            }
        }

        private static double Clamp(double value, double min, double max)
        {
            return Math.Max(min, Math.Min(max, value));
        }

        private static void DrawNoGeometry(DrawingContext dc, int width, int height)
        {
            var pen = new Pen(Brushes.Gray, 1.0);
            dc.DrawRectangle(
                null,
                pen,
                new Rect(20, 20, width - 40, height - 40));

            var text = new FormattedText(
                "No renderable PAT geometry",
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface("Segoe UI"),
                18,
                Brushes.Gray,
                1.0);

            dc.DrawText(
                text,
                new Point(
                    (width - text.Width) / 2.0,
                    (height - text.Height) / 2.0));
        }
    }
}
