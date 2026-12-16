using System.Security.Cryptography;

namespace XClient
{
    public static class AccountManager
    {
        private const string AuthPattern = @"(?<=\t\.ROBLOSECURITY\t)[^\t;\r\n]*";

        private const string BlankJar = "#HttpOnly_.roblox.com\tTRUE\t/\tTRUE\t0\t.ROBLOSECURITY\t";

        private static string StorePath => Path.Combine(Paths.Base, "Accounts.json");

        private static readonly HttpClient LookupClient = new(
            new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All, UseCookies = false })
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

        public static List<SavedAccount> Load()
        {
            const string LOG_IDENT = "AccountManager::Load";

            if (!File.Exists(StorePath))
                return new();

            try
            {
                return JsonSerializer.Deserialize<List<SavedAccount>>(File.ReadAllText(StorePath)) ?? new();
            }
            catch (JsonException ex)
            {
                string backupPath = Path.Combine(Paths.Base, $"Accounts.damaged-{DateTime.Now:yyyyMMdd-HHmmss}.json");

                App.Logger.WriteLine(LOG_IDENT, $"Saved accounts are damaged, moving them to {backupPath}");
                App.Logger.WriteException(LOG_IDENT, ex);

                File.Move(StorePath, backupPath, true);
                return new();
            }
        }

        private static void Save(List<SavedAccount> accounts)
        {
            Directory.CreateDirectory(Paths.Base);
            Filesystem.WriteAllTextAtomic(StorePath, JsonSerializer.Serialize(accounts, new JsonSerializerOptions { WriteIndented = true }));
        }

        public static async Task<AuthenticatedUser?> GetLoggedInUser()
        {
            string? file = ReadCookiesFile();
            return file is null ? null : await Identify(file);
        }

        public static async Task<SavedAccount?> SaveCurrent(bool addIfMissing = true)
        {
            string? file = ReadCookiesFile();
            if (file is null)
                return null;

            AuthenticatedUser? user = await Identify(file);
            if (user is null)
                return null;

            var accounts = Load();
            var account = accounts.FirstOrDefault(x => x.UserId == user.Id);

            if (account is null)
            {
                if (!addIfMissing)
                    return null;

                account = new SavedAccount { UserId = user.Id };
                accounts.Add(account);
            }

            account.Username = user.Username;
            account.DisplayName = user.Displayname;
            account.CookiesFile = file;
            account.SavedAt = DateTime.Now;

            Save(accounts);
            return account;
        }

        public static async Task<SavedAccount?> AddFromAuthCookie(string authCookie)
        {
            AuthenticatedUser? user = await IdentifyCookie(authCookie);
            if (user is null)
                return null;

            var accounts = Load();
            var account = accounts.FirstOrDefault(x => x.UserId == user.Id);

            if (account is null)
            {
                account = new SavedAccount { UserId = user.Id };
                accounts.Add(account);
            }

            account.Username = user.Username;
            account.DisplayName = user.Displayname;
            account.CookiesFile = BuildCookiesFile(authCookie);
            account.SavedAt = DateTime.Now;

            Save(accounts);
            return account;
        }

        public static async Task<bool> SwitchTo(long userId)
        {
            const string LOG_IDENT = "AccountManager::SwitchTo";

            if (Utilities.IsRobloxRunning())
                throw new InvalidOperationException("Roblox is running");

            var target = Load().FirstOrDefault(x => x.UserId == userId)
                ?? throw new ArgumentException("Account is not saved", nameof(userId));

            if (await Identify(target.CookiesFile) is null)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Saved login for {userId} has expired");
                return false;
            }

            await SaveCurrent(addIfMissing: false);

            Directory.CreateDirectory(Path.GetDirectoryName(CookiesManager.CookiesPath)!);
            Filesystem.WriteAllTextAtomic(CookiesManager.CookiesPath, target.CookiesFile);
            App.Logger.WriteLine(LOG_IDENT, $"Switched to {userId}");

            await App.Cookies.Reload();
            return true;
        }

        public static void SetAlt(long userId, bool isAlt)
        {
            var accounts = Load();
            var account = accounts.FirstOrDefault(x => x.UserId == userId);

            if (account is null || account.IsAlt == isAlt)
                return;

            account.IsAlt = isAlt;
            Save(accounts);
        }

        public static void Remove(long userId)
        {
            var accounts = Load();
            accounts.RemoveAll(x => x.UserId == userId);
            Save(accounts);
        }

        private static string? ReadCookiesFile()
        {
            string path = CookiesManager.CookiesPath;
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }

        private static string? DecryptJar(string cookiesFile)
        {
            const string LOG_IDENT = "AccountManager::DecryptJar";

            try
            {
                var cookies = JsonSerializer.Deserialize<RobloxCookies>(cookiesFile)!;
                byte[] data = ProtectedData.Unprotect(Convert.FromBase64String(cookies.Cookies), null, DataProtectionScope.CurrentUser);

                return Encoding.UTF8.GetString(data);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to read cookies");
                App.Logger.WriteException(LOG_IDENT, ex);
                return null;
            }
        }

        private static string? ExtractAuthCookie(string cookiesFile)
        {
            string? jar = DecryptJar(cookiesFile);
            if (jar is null)
                return null;

            Match match = Regex.Match(jar, AuthPattern);
            return match.Success ? match.Value : null;
        }

        private static string BuildCookiesFile(string authCookie)
        {
            string? template = ReadCookiesFile()
                ?? Load().Select(x => x.CookiesFile).FirstOrDefault(x => !string.IsNullOrEmpty(x));

            string? jar = template is null ? null : DecryptJar(template);

            jar = jar is not null && Regex.IsMatch(jar, AuthPattern)
                ? Regex.Replace(jar, AuthPattern, _ => authCookie)
                : BlankJar + authCookie;

            byte[] encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(jar), null, DataProtectionScope.CurrentUser);

            return JsonSerializer.Serialize(new RobloxCookies
            {
                Version = "1",
                Cookies = Convert.ToBase64String(encrypted)
            });
        }

        private static async Task<AuthenticatedUser?> Identify(string cookiesFile)
            => await IdentifyCookie(ExtractAuthCookie(cookiesFile));

        private static async Task<AuthenticatedUser?> IdentifyCookie(string? cookie)
        {
            if (string.IsNullOrEmpty(cookie))
                return null;

            var request = new HttpRequestMessage(HttpMethod.Get, UrlBuilder.BuildApiUrl("users", "v1/users/authenticated"));
            request.Headers.Add("Cookie", $".ROBLOSECURITY={cookie}");
            request.Headers.Add("User-Agent", $"{App.ProjectName}/{App.Version}");

            var response = await LookupClient.SendAsync(request);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return null;

            response.EnsureSuccessStatusCode();

            var user = JsonSerializer.Deserialize<AuthenticatedUser>(await response.Content.ReadAsStringAsync());
            return user is null || user.Id == 0 ? null : user;
        }
    }
}
