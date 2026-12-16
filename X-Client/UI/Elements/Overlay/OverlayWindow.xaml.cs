using System.Windows;
using System.Windows.Interop;

using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

using XClient.Integrations;
using XClient.Integrations.Overlay;

namespace XClient.UI.Elements.Overlay
{
    public record OverlayRow(string Label, string Value);

    public partial class OverlayWindow : Window
    {
        private const int EdgeMargin = 12;

        private HWND _hWnd;

        public OverlayWindow()
        {
            InitializeComponent();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);

            const int WS_EX_TRANSPARENT = 0x00000020;
            const int WS_EX_TOOLWINDOW = 0x00000080;
            const int WS_EX_NOACTIVATE = 0x08000000;

            _hWnd = (HWND)new WindowInteropHelper(this).Handle;

            int style = PInvoke.GetWindowLong(_hWnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
            PInvoke.SetWindowLong(_hWnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, style | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        }

        public void SetRows(IReadOnlyList<OverlayRow> rows) => Rows.ItemsSource = rows;

        public static IReadOnlyList<OverlayRow> BuildRows(HardwareStats stats, double? fps, bool canCountFrames, Models.Persistable.Settings settings)
        {
            var rows = new List<OverlayRow>();

            static string Join(double? usage, double? temperature) => string.Join("  ", new[]
            {
                usage is null ? null : $"{usage:0}%",
                temperature is null ? null : $"{temperature:0}°C"
            }.Where(x => x is not null));

            void Add(bool enabled, string label, string value)
            {
                if (enabled && value.Length > 0)
                    rows.Add(new(label, value));
            }

            Add(settings.OverlayShowFps && canCountFrames, "FPS", fps is null ? "-" : $"{fps:0}");
            Add(settings.OverlayShowCpu, "CPU", Join(stats.CpuUsage, stats.CpuTemperature));
            Add(settings.OverlayShowGpu, "GPU", Join(stats.GpuUsage, stats.GpuTemperature));
            Add(settings.OverlayShowCores, Strings.Overlay_Cores, stats.CoresUsed is null ? "" : $"{stats.CoresUsed:0.0} / {stats.CoreCount}");

            return rows;
        }

        public unsafe void Follow(int processId, OverlayPosition position)
        {
            var target = PInvoke.GetForegroundWindow();
            uint owner = 0;

            if (target != default)
                PInvoke.GetWindowThreadProcessId(target, &owner);

            if (owner != (uint)processId || PInvoke.IsIconic(target) || !Rows.HasItems)
            {
                if (IsVisible)
                    Hide();

                return;
            }

            if (!IsVisible)
                Show();

            using var _ = new RealPixels();

            var origin = new System.Drawing.Point(0, 0);

            if (!PInvoke.GetClientRect(target, out RECT client) || !PInvoke.ClientToScreen(target, ref origin) || !PInvoke.GetWindowRect(_hWnd, out RECT self))
                return;

            var (x, y) = GetCorner(client.right, client.bottom, self.right - self.left, self.bottom - self.top, position);

            PInvoke.SetWindowPos(_hWnd, (HWND)(IntPtr)(-1), origin.X + x, origin.Y + y, 0, 0, SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
        }

        public static (int X, int Y) GetCorner(int width, int height, int ownWidth, int ownHeight, OverlayPosition position)
        {
            bool right = position is OverlayPosition.TopRight or OverlayPosition.BottomRight;
            bool bottom = position is OverlayPosition.BottomLeft or OverlayPosition.BottomRight;

            return (right ? width - ownWidth - EdgeMargin : EdgeMargin, bottom ? height - ownHeight - EdgeMargin : EdgeMargin);
        }
    }
}
