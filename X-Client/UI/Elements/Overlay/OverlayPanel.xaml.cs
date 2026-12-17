using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

using XClient.Integrations.Overlay;

namespace XClient.UI.Elements.Overlay
{
    public partial class OverlayPanel : UserControl
    {
        private const int ShadowBelowOpacity = 60;

        private readonly ObservableCollection<OverlayRow> _rows = new();

        public static readonly DependencyProperty StatsProperty = DependencyProperty.Register(
            nameof(Stats), typeof(OverlayContent), typeof(OverlayPanel),
            new PropertyMetadata(null, (d, e) => ((OverlayPanel)d).OnStatsChanged((OverlayContent?)e.NewValue)));

        public static readonly DependencyProperty SizeProperty = DependencyProperty.Register(
            nameof(Size), typeof(OverlaySize), typeof(OverlayPanel),
            new PropertyMetadata(OverlaySize.Normal, (d, e) => ((OverlayPanel)d).OnSizeChanged((OverlaySize)e.NewValue)));

        public static readonly DependencyProperty BackgroundOpacityProperty = DependencyProperty.Register(
            nameof(BackgroundOpacity), typeof(int), typeof(OverlayPanel),
            new PropertyMetadata(-1, (d, e) => ((OverlayPanel)d).OnBackgroundOpacityChanged((int)e.NewValue)));

        public OverlayContent? Stats
        {
            get => (OverlayContent?)GetValue(StatsProperty);
            set => SetValue(StatsProperty, value);
        }

        public OverlaySize Size
        {
            get => (OverlaySize)GetValue(SizeProperty);
            set => SetValue(SizeProperty, value);
        }

        public int BackgroundOpacity
        {
            get => (int)GetValue(BackgroundOpacityProperty);
            set => SetValue(BackgroundOpacityProperty, value);
        }

        public OverlayPanel()
        {
            InitializeComponent();

            Rows.ItemsSource = _rows;
        }

        private void OnStatsChanged(OverlayContent? stats)
        {
            IReadOnlyList<OverlayRow> rows = stats?.Rows ?? Array.Empty<OverlayRow>();

            for (int i = 0; i < rows.Count; i++)
            {
                if (i == _rows.Count)
                    _rows.Add(rows[i]);
                else if (_rows[i] != rows[i])
                    _rows[i] = rows[i];
            }

            while (_rows.Count > rows.Count)
                _rows.RemoveAt(_rows.Count - 1);

            Graph.Values = stats?.Graph;
            Graph.Visibility = stats?.Graph is null ? Visibility.Collapsed : Visibility.Visible;
        }

        private void OnSizeChanged(OverlaySize size)
        {
            double scale = size switch
            {
                OverlaySize.Small => 0.8,
                OverlaySize.Large => 1.25,
                OverlaySize.ExtraLarge => 1.5,
                _ => 1
            };

            Panel.LayoutTransform = new ScaleTransform(scale, scale);
        }

        private void OnBackgroundOpacityChanged(int percent)
        {
            byte alpha = (byte)(Math.Clamp(percent, 0, 100) * 255 / 100);

            Panel.Background = new SolidColorBrush(Color.FromArgb(alpha, 0x10, 0x10, 0x10));
            Contents.Effect = percent < ShadowBelowOpacity ? new DropShadowEffect { ShadowDepth = 0, BlurRadius = 5, Color = Colors.Black } : null;
        }
    }
}
