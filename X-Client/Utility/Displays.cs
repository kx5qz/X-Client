using System.Runtime.InteropServices;

using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace XClient.Utility
{
    public record DisplayMode(int Width, int Height, int RefreshRate);

    public static class Displays
    {
        private const string LOG_IDENT_CLASS = "Displays";

        public static string PrimaryDevice => System.Windows.Forms.Screen.PrimaryScreen.DeviceName;

        public static DisplayMode? GetCurrentMode(string device)
        {
            var mode = NewMode();

            if (!PInvoke.EnumDisplaySettings(device, ENUM_DISPLAY_SETTINGS_MODE.ENUM_CURRENT_SETTINGS, ref mode))
                return null;

            return ToDisplayMode(mode);
        }

        public static int GetHighestRefreshRate() => System.Windows.Forms.Screen.AllScreens
            .Select(x => GetCurrentMode(x.DeviceName)?.RefreshRate ?? 0)
            .Select(RoundRefreshRate)
            .DefaultIfEmpty(0)
            .Max();

        public static int RoundRefreshRate(int refreshRate) => refreshRate switch
        {
            <= 1 => 0,
            59 or 74 or 99 or 119 or 143 or 164 or 179 or 239 or 359 => refreshRate + 1,
            _ => refreshRate
        };

        public static IReadOnlyCollection<DisplayMode> GetModes(string device)
        {
            var modes = new HashSet<DisplayMode>();
            var mode = NewMode();

            for (uint i = 0; PInvoke.EnumDisplaySettings(device, (ENUM_DISPLAY_SETTINGS_MODE)i, ref mode); i++)
                modes.Add(ToDisplayMode(mode));

            return modes;
        }

        public static DisplayMode? FindMode(IEnumerable<DisplayMode> modes, int width, int height, int currentRefreshRate) =>
            modes
                .Where(x => x.Width == width && x.Height == height)
                .OrderByDescending(x => x.RefreshRate == currentRefreshRate)
                .ThenByDescending(x => x.RefreshRate)
                .FirstOrDefault();

        public static bool TrySet(string device, DisplayMode target, bool testOnly = false)
        {
            const string LOG_IDENT = $"{LOG_IDENT_CLASS}::TrySet";

            var mode = NewMode();
            mode.dmPelsWidth = (uint)target.Width;
            mode.dmPelsHeight = (uint)target.Height;
            mode.dmDisplayFrequency = (uint)target.RefreshRate;
            mode.dmFields = DEVMODE_FIELD_FLAGS.DM_PELSWIDTH | DEVMODE_FIELD_FLAGS.DM_PELSHEIGHT | DEVMODE_FIELD_FLAGS.DM_DISPLAYFREQUENCY;

            var result = Change(device, mode, CDS_TYPE.CDS_TEST);

            if (result == DISP_CHANGE.DISP_CHANGE_SUCCESSFUL && !testOnly)
                result = Change(device, mode, CDS_TYPE.CDS_FULLSCREEN);

            if (result != DISP_CHANGE.DISP_CHANGE_SUCCESSFUL)
            {
                App.Logger.WriteLine(LOG_IDENT, $"{device} refused {target} ({result})");
                return false;
            }

            return true;
        }

        public static void Restore(string device) => Change(device, null, 0);

        public static string GetPrimaryAdapterName()
        {
            var adapter = new DISPLAY_DEVICEW { cb = (uint)Marshal.SizeOf<DISPLAY_DEVICEW>() };

            for (uint i = 0; PInvoke.EnumDisplayDevices(null, i, ref adapter, 0); i++)
            {
                if (adapter.DeviceName.ToString() == PrimaryDevice)
                    return adapter.DeviceString.ToString();
            }

            return "";
        }

        private static unsafe DISP_CHANGE Change(string device, DEVMODEW? mode, CDS_TYPE flags)
        {
            DEVMODEW value = mode.GetValueOrDefault();

            fixed (char* name = device)
                return PInvoke.ChangeDisplaySettingsEx(name, mode is null ? null : &value, HWND.Null, flags, null);
        }

        private static DEVMODEW NewMode() => new() { dmSize = (ushort)Marshal.SizeOf<DEVMODEW>() };

        private static DisplayMode ToDisplayMode(DEVMODEW mode) => new((int)mode.dmPelsWidth, (int)mode.dmPelsHeight, (int)mode.dmDisplayFrequency);
    }
}
