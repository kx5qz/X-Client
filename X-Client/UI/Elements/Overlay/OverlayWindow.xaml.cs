using System.Windows;
using System.Windows.Interop;

using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

using XClient.Integrations.Overlay;

namespace XClient.UI.Elements.Overlay
{
    public partial class OverlayWindow : Window
    {
        private const int EdgeMargin = 12;

        private const int ShortcutId = 1;

        private HWND _hWnd;
        private HWND _game;
        private OverlayPosition _position;
        private bool _hasShortcut;

        public event EventHandler? ShortcutPressed;

        public OverlayWindow()
        {
            InitializeComponent();

            new WindowInteropHelper(this).EnsureHandle();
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

            var source = HwndSource.FromHwnd(_hWnd);

            source.CompositionTarget.RenderMode = RenderMode.SoftwareOnly;
            source.AddHook(OnMessage);
        }

        private IntPtr OnMessage(IntPtr hWnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_SIZE = 0x0005;
            const int WM_HOTKEY = 0x0312;

            if (message == WM_SIZE)
            {
                MoveToCorner();
            }
            else if (message == WM_HOTKEY && wParam.ToInt32() == ShortcutId)
            {
                handled = true;
                ShortcutPressed?.Invoke(this, EventArgs.Empty);
            }

            return IntPtr.Zero;
        }

        protected override void OnClosed(EventArgs e)
        {
            SetShortcut(false);

            base.OnClosed(e);
        }

        public void Update(OverlayContent content, OverlaySize size, int opacity)
        {
            Panel.Stats = content;
            Panel.Size = size;
            Panel.BackgroundOpacity = opacity;
        }

        internal void Follow(HWND game, bool shown, OverlayPosition position, bool useShortcut)
        {
            SetShortcut(useShortcut && game != default);

            _game = game;
            _position = position;

            if (!shown || game == default || Panel.Stats?.Rows.Count is null or 0)
            {
                if (IsVisible)
                    Hide();

                return;
            }

            if (!IsVisible)
                Show();

            MoveToCorner();
        }

        private void SetShortcut(bool active)
        {
            if (active == _hasShortcut)
                return;

            _hasShortcut = active;

            if (!active)
                PInvoke.UnregisterHotKey(_hWnd, ShortcutId);
            else if (!PInvoke.RegisterHotKey(_hWnd, ShortcutId, HOT_KEY_MODIFIERS.MOD_CONTROL | HOT_KEY_MODIFIERS.MOD_SHIFT | HOT_KEY_MODIFIERS.MOD_NOREPEAT, 'H'))
                App.Logger.WriteLine("OverlayWindow::SetShortcut", "Another app is already using the shortcut");
        }

        private void MoveToCorner()
        {
            if (!IsVisible || _game == default)
                return;

            using var _ = new RealPixels();

            var origin = new System.Drawing.Point(0, 0);

            if (!PInvoke.GetClientRect(_game, out RECT client) || !PInvoke.ClientToScreen(_game, ref origin) || !PInvoke.GetWindowRect(_hWnd, out RECT self))
                return;

            var (x, y) = GetCorner(client.right, client.bottom, self.right - self.left, self.bottom - self.top, _position);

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
