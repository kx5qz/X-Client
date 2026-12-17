using Windows.Win32;
using Windows.Win32.Foundation;

namespace XClient.Integrations
{
    internal static class GameWindow
    {
        public static unsafe HWND GetFocused(int processId)
        {
            HWND window = PInvoke.GetForegroundWindow();
            uint owner = 0;

            if (window != default)
                PInvoke.GetWindowThreadProcessId(window, &owner);

            return owner == (uint)processId && !PInvoke.IsIconic(window) ? window : default;
        }

        public static (int Width, int Height) GetSize(HWND window)
        {
            using var _ = new RealPixels();

            return PInvoke.GetClientRect(window, out RECT client) ? (client.right, client.bottom) : (0, 0);
        }
    }
}
