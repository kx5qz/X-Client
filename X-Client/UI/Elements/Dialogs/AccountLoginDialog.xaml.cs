using System.Windows;
using System.Windows.Threading;

using Microsoft.Web.WebView2.Core;

using XClient.RobloxInterfaces;

namespace XClient.UI.Elements.Dialogs
{
    public partial class AccountLoginDialog
    {
        private const string AuthCookieName = ".ROBLOSECURITY";

        public string? AuthCookie { get; private set; }

        private readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromSeconds(1) };

        private bool _closed;

        private string SiteUrl => $"https://www.{Deployment.RobloxDomain}";

        public AccountLoginDialog()
        {
            InitializeComponent();

            _poll.Tick += Poll_Tick;
            Loaded += AccountLoginDialog_Loaded;
        }

        private async void AccountLoginDialog_Loaded(object sender, RoutedEventArgs e)
        {
            const string LOG_IDENT = "AccountLoginDialog::Loaded";

            try
            {
                var environment = await CoreWebView2Environment.CreateAsync(
                    userDataFolder: Path.Combine(Paths.Base, "SignIn"));

                await Browser.EnsureCoreWebView2Async(environment);

                if (_closed)
                    return;

                var core = Browser.CoreWebView2;

                await core.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.AllSite);

                if (_closed)
                    return;

                core.Settings.AreDevToolsEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.IsPasswordAutosaveEnabled = false;

                core.NewWindowRequested += (_, args) => args.Handled = true;
                core.NavigationStarting += (_, args) => args.Cancel = !IsRobloxPage(args.Uri);

                core.Navigate($"{SiteUrl}/login");
            }
            catch (Exception ex)
            {
                if (_closed)
                    return;

                App.Logger.WriteLine(LOG_IDENT, "Failed to start the browser");
                App.Logger.WriteException(LOG_IDENT, ex);

                Frontend.ShowMessageBox(string.Format(Strings.Menu_Accounts_SignIn_BrowserFailed, ex.Message), MessageBoxImage.Error);
                Close();
                return;
            }

            _poll.Start();
        }

        private static bool IsRobloxPage(string address)
            => Uri.TryCreate(address, UriKind.Absolute, out var uri)
                && uri.Scheme == Uri.UriSchemeHttps
                && (uri.Host.Equals(Deployment.RobloxDomain, StringComparison.OrdinalIgnoreCase)
                    || uri.Host.EndsWith($".{Deployment.RobloxDomain}", StringComparison.OrdinalIgnoreCase));

        private async void Poll_Tick(object? sender, EventArgs e)
        {
            const string LOG_IDENT = "AccountLoginDialog::Poll";

            if (_closed || AuthCookie is not null || Browser.CoreWebView2 is null)
                return;

            string? value;

            try
            {
                var cookies = await Browser.CoreWebView2.CookieManager.GetCookiesAsync(SiteUrl);
                value = cookies.FirstOrDefault(x => x.Name == AuthCookieName)?.Value;
            }
            catch (Exception ex)
            {
                if (!_closed)
                    App.Logger.WriteException(LOG_IDENT, ex);

                return;
            }

            if (_closed || string.IsNullOrEmpty(value) || AuthCookie is not null)
                return;

            App.Logger.WriteLine(LOG_IDENT, "Signed in");

            AuthCookie = value;
            _poll.Stop();

            try
            {
                await Browser.CoreWebView2.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.AllSite);
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
            }

            if (!_closed)
                Close();
        }

        protected override void OnClosed(EventArgs e)
        {
            _closed = true;
            _poll.Stop();
            Browser.Dispose();

            base.OnClosed(e);
        }
    }
}
