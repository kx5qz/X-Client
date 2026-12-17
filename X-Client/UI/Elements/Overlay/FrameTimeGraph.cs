using System.Windows;
using System.Windows.Media;

namespace XClient.UI.Elements.Overlay
{
    public class FrameTimeGraph : FrameworkElement
    {
        private const double LabelHeight = 13;

        private const double LeastRange = 2.5;

        private const double MostRange = 8;

        private static readonly Typeface LabelTypeface = new(new System.Windows.Media.FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

        private static readonly Brush LabelBrush = Frozen(new SolidColorBrush(Color.FromArgb(0xB0, 0xFF, 0xFF, 0xFF)));
        private static readonly Brush AreaBrush = Frozen(new SolidColorBrush(Color.FromArgb(0x2E, 0xFF, 0x6B, 0x81)));
        private static readonly Pen LinePen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0xFF, 0x6B, 0x81)), 1.5) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
        private static readonly Pen BaselinePen = Frozen(new Pen(new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)), 1));

        public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(
            nameof(Values), typeof(IReadOnlyList<double>), typeof(FrameTimeGraph),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public IReadOnlyList<double>? Values
        {
            get => (IReadOnlyList<double>?)GetValue(ValuesProperty);
            set => SetValue(ValuesProperty, value);
        }

        private static T Frozen<T>(T resource) where T : Freezable
        {
            resource.Freeze();
            return resource;
        }

        public static double GetRange(IReadOnlyCollection<double> times)
        {
            double typical = times.OrderBy(x => x).ElementAt(times.Count / 2);

            return Math.Clamp(times.Max() * 1.1, typical * LeastRange, typical * MostRange);
        }

        protected override void OnRender(DrawingContext context)
        {
            double width = ActualWidth;
            double bottom = ActualHeight - 0.5;
            double plotHeight = bottom - LabelHeight;

            if (width <= 0 || plotHeight <= 0)
                return;

            context.DrawLine(BaselinePen, new Point(0, bottom), new Point(width, bottom));

            IReadOnlyList<double> values = Values ?? Array.Empty<double>();
            int first = values.TakeWhile(x => x <= 0).Count();

            if (values.Count - first < 2)
                return;

            var times = values.Skip(first).ToList();
            double range = GetRange(times);

            Point GetPoint(int index) => new(
                width * (first + index) / (values.Count - 1),
                bottom - plotHeight * Math.Min(times[index] / range, 1));

            var line = new StreamGeometry();
            var area = new StreamGeometry();

            using (var lineContext = line.Open())
            using (var areaContext = area.Open())
            {
                lineContext.BeginFigure(GetPoint(0), false, false);
                areaContext.BeginFigure(new Point(GetPoint(0).X, bottom), true, true);
                areaContext.LineTo(GetPoint(0), false, false);

                for (int i = 1; i < times.Count; i++)
                {
                    lineContext.LineTo(GetPoint(i), true, true);
                    areaContext.LineTo(GetPoint(i), false, false);
                }

                areaContext.LineTo(new Point(width, bottom), false, false);
            }

            line.Freeze();
            area.Freeze();

            context.DrawGeometry(AreaBrush, null, area);
            context.DrawGeometry(null, LinePen, line);

            var label = new FormattedText(
                string.Format(Strings.Overlay_SlowestFrame, $"{times.Max():0}"),
                CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                LabelTypeface, 10, LabelBrush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

            context.DrawText(label, new Point(width - label.Width, 0));
        }
    }
}
