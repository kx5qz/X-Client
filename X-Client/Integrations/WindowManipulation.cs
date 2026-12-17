using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;
using System.Windows.Forms;
using System.Drawing;
using Windows.Win32.UI.Accessibility;

namespace XClient.Integrations
{
    public class WindowManipulation
    {
        private WINEVENTPROC? _setTitleHook;

        private HWND _hWnd;
        private uint _robloxPID;

        private const string OriginalTitle = "Roblox";

        private const int WM_SETICON = 0x0080;

        private volatile bool _holdOriginalTitle;

        private volatile string? _gameTitle;

        private readonly object _gameIconLock = new();
        private bool _gameIconShown;
        private readonly LRESULT[] _iconsBefore = new LRESULT[2];
        private readonly HICON[] _gameIcons = new HICON[2];

        private string CurrentTitle => _gameTitle ?? App.Settings.Prop.RobloxTitle;

        public WindowManipulation(long windowHandle, long robloxProcessId)
        {
            const string LOG_IDENT = "WindowManipulation";

            App.Logger.WriteLine(LOG_IDENT, $"Got window handle as {windowHandle}");
            _hWnd = (HWND)(IntPtr)windowHandle;
            _robloxPID = (uint)robloxProcessId;
        }

        public void Start()
        {
            if (App.Settings.Prop.FakeBorderlessFullscreen)
                FakeBorderless();

            ApplyWindowModifications();
        }

        private void FakeBorderless()
        {
            const string LOG_IDENT = "WindowManipulation::BorderlessFullscreen";
            App.Logger.WriteLine(LOG_IDENT, "Setting Roblox to borderless fullscreen");

            const int GWLSTYLE = -16;

            int style = PInvoke.GetWindowLong(_hWnd, (WINDOW_LONG_PTR_INDEX)GWLSTYLE);

            const int WS_CAPTION = 0x00C00000;
            const int WS_THICKFRAME = 0x00040000;
            const int WS_MINIMIZEBOX = 0x00020000;
            const int WS_MAXIMIZEBOX = 0x00010000;
            const int WS_SYSMENU = 0x00080000;

            style &= ~WS_CAPTION;
            style &= ~WS_THICKFRAME;
            style &= ~WS_MINIMIZEBOX;
            style &= ~WS_MAXIMIZEBOX;
            style &= ~WS_SYSMENU;

            PInvoke.SetWindowLong((HWND)_hWnd, (WINDOW_LONG_PTR_INDEX)GWLSTYLE, style);

            using (new RealPixels())
            {
                Rectangle screen = Screen.FromHandle(_hWnd).Bounds;

                PInvoke.SetWindowPos((HWND)_hWnd, (HWND)IntPtr.Zero, screen.X, screen.Y, screen.Width, screen.Height + 1, SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW);
            }
        }

        private void ApplyWindowModifications()
        {
            const string LOG_IDENT = "WindowManipulation::ApplyWindowModifications";
            const int WINEVENT_OUTOFCONTEXT = 0x0;
            const int EVENT_OBJECT_NAMECHANGE = 0x800C;
            App.Logger.WriteLine(LOG_IDENT, "Applying window modifications");

            _setTitleHook = new(SetWindowTitleHook);

            App.Logger.WriteLine(LOG_IDENT, "Setting Roblox icon");
            RobloxIcon robloxIcon = App.Settings.Prop.RobloxIcon;
            if (robloxIcon != RobloxIcon.IconDefault)
                using (var icon = robloxIcon.GetIcon())
                {
                    IntPtr hIconCopy = PInvoke.CopyIcon((HICON)icon.Handle);
                    PInvoke.SendMessage(_hWnd, WM_SETICON, 0, hIconCopy);
                }


            App.Logger.WriteLine(LOG_IDENT, "Setting Roblox title");
            string robloxTitle = App.Settings.Prop.RobloxTitle;
            if (robloxTitle != OriginalTitle || App.Settings.Prop.ShowGameInTitle)
            {
                if (robloxTitle != OriginalTitle)
                    PInvoke.SetWindowText(_hWnd, robloxTitle);

                GCHandle.Alloc(_setTitleHook);

                App.Current.Dispatcher.Invoke(() => PInvoke.SetWinEventHook(EVENT_OBJECT_NAMECHANGE, EVENT_OBJECT_NAMECHANGE, null, _setTitleHook, _robloxPID, 0, WINEVENT_OUTOFCONTEXT));
            }
        }

        private void SetWindowTitleHook(HWINEVENTHOOK hWinEventHook, uint iEvent, HWND hWnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            const string LOG_IDENT = "WindowManipulation::SetWindowTitleHook";
            if (_holdOriginalTitle)
                return;

            string robloxTitle = CurrentTitle;
            string newRobloxTitle = robloxTitle;

            if (robloxTitle == OriginalTitle)
                return;

            Span<char> titleBuffer = new char[256];
            PInvoke.GetWindowText(_hWnd, titleBuffer);

            newRobloxTitle = titleBuffer.TrimEnd('\0').ToString();

            if (newRobloxTitle != robloxTitle)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Setting Roblox title back to {robloxTitle}");
                PInvoke.SetWindowText(_hWnd, robloxTitle);
            }
        }

        public async Task ShowGame(ActivityWatcher activityWatcher)
        {
            const string LOG_IDENT = "WindowManipulation::ShowGame";

            try
            {
                ActivityData game = activityWatcher.Data;

                if (game.UniverseId == 0)
                    return;

                UniverseDetails details = await UniverseDetails.Get(game.UniverseId);

                byte[]? icon = null;

                if (App.Settings.Prop.ShowGameAsIcon && !String.IsNullOrEmpty(details.Thumbnail.ImageUrl))
                    icon = await App.HttpClient.GetByteArrayAsync(details.Thumbnail.ImageUrl);

                if (activityWatcher.Data != game || !activityWatcher.InGame)
                    return;

                if (App.Settings.Prop.ShowGameInTitle)
                {
                    _gameTitle = details.Data.Name;

                    if (!_holdOriginalTitle)
                        PInvoke.SetWindowText(_hWnd, _gameTitle);
                }

                if (icon is not null)
                    SetGameIcon(icon);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Couldn't show the game on the window");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        public void HideGame()
        {
            if (_gameTitle is not null)
            {
                _gameTitle = null;

                if (!_holdOriginalTitle)
                    PInvoke.SetWindowText(_hWnd, CurrentTitle);
            }

            lock (_gameIconLock)
            {
                if (!_gameIconShown)
                    return;

                for (uint size = 0; size < 2; size++)
                {
                    PInvoke.SendMessage(_hWnd, WM_SETICON, size, (nint)_iconsBefore[size]);
                    ReplaceGameIcon(size, default);
                }

                _gameIconShown = false;
            }
        }

        private void SetGameIcon(byte[] image)
        {
            const int WM_GETICON = 0x007F;

            using var stream = new MemoryStream(image);
            using var bitmap = new Bitmap(stream);
            using var small = new Bitmap(bitmap, 32, 32);
            using var big = new Bitmap(bitmap, 64, 64);

            lock (_gameIconLock)
            {
                for (uint size = 0; size < 2; size++)
                {
                    if (!_gameIconShown)
                        _iconsBefore[size] = PInvoke.SendMessage(_hWnd, WM_GETICON, size, 0);

                    var icon = (HICON)(size == 0 ? small : big).GetHicon();

                    PInvoke.SendMessage(_hWnd, WM_SETICON, size, (nint)icon);
                    ReplaceGameIcon(size, icon);
                }

                _gameIconShown = true;
            }
        }

        private void ReplaceGameIcon(uint size, HICON icon)
        {
            if (!_gameIcons[size].IsNull)
                PInvoke.DestroyIcon(_gameIcons[size]);

            _gameIcons[size] = icon;
        }

        public void HoldOriginalTitleWhileRunning(string processName)
        {
            const string LOG_IDENT = "WindowManipulation::HoldOriginalTitleWhileRunning";

            if (CurrentTitle == OriginalTitle || _holdOriginalTitle)
                return;

            App.Logger.WriteLine(LOG_IDENT, $"Using the original title while {processName} runs");

            _holdOriginalTitle = true;
            PInvoke.SetWindowText(_hWnd, OriginalTitle);

            Task.Run(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(10));

                while (Process.GetProcessesByName(processName).Any())
                    await Task.Delay(TimeSpan.FromSeconds(2));

                App.Logger.WriteLine(LOG_IDENT, $"{processName} closed, setting the title back to {CurrentTitle}");

                _holdOriginalTitle = false;
                PInvoke.SetWindowText(_hWnd, CurrentTitle);
            });
        }
    }
}
