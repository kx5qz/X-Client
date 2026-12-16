using Windows.Win32;
using Windows.Win32.UI.HiDpi;

namespace XClient.Utility
{
    public sealed class RealPixels : IDisposable
    {
        private static readonly DPI_AWARENESS_CONTEXT PerMonitorAware = (DPI_AWARENESS_CONTEXT)(IntPtr)(-4);

        private readonly DPI_AWARENESS_CONTEXT _previous;

        public RealPixels()
        {
            if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393))
                _previous = PInvoke.SetThreadDpiAwarenessContext(PerMonitorAware);
        }

        public void Dispose()
        {
            if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393))
                PInvoke.SetThreadDpiAwarenessContext(_previous);
        }
    }
}
