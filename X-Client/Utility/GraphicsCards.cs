using Windows.Win32;
using Windows.Win32.Graphics.Dxgi;

namespace XClient.Utility
{
    public static class GraphicsCards
    {
        public static string? GetName(RobloxGpu gpu)
        {
            const string LOG_IDENT = "GraphicsCards::GetName";

            if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17134))
                return null;

            try
            {
                PInvoke.CreateDXGIFactory1(typeof(IDXGIFactory6).GUID, out object factory).ThrowOnFailure();

                ((IDXGIFactory6)factory).EnumAdapterByGpuPreference(0, (DXGI_GPU_PREFERENCE)(int)gpu, typeof(IDXGIAdapter1).GUID, out object adapter);

                return ((IDXGIAdapter1)adapter).GetDesc1().Description.ToString();
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                return null;
            }
        }
    }
}
