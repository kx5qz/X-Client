using Microsoft.Win32;

namespace XClient.Utility
{
    internal static class OtherLaunchers
    {
        private const string UninstallKeys = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";

        public static string? FindLatestData()
        {
            return GetLocalFolders()
                .Concat(GetRegisteredFolders())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(IsOtherLauncher)
                .OrderByDescending(x => File.GetLastWriteTimeUtc(Path.Combine(x, "Settings.json")))
                .FirstOrDefault();
        }

        public static bool AnyInstalled()
        {
            return GetRegisteredFolders().Any(IsOtherLauncher)
                || GetLocalFolders().Any(x => IsOtherLauncher(x) && HasExecutable(x));
        }

        public static bool OwnsFolder(string path)
        {
            for (var folder = new DirectoryInfo(path); folder is not null; folder = folder.Parent)
            {
                if (IsOtherLauncher(folder.FullName) && HasExecutable(folder.FullName))
                    return true;
            }

            return false;
        }

        private static bool IsOtherLauncher(string folder)
        {
            string settings = Path.Combine(folder, "Settings.json");

            if (!File.Exists(settings))
                return false;

            string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));

            if (name.StartsWith("X-Client", StringComparison.OrdinalIgnoreCase) || File.Exists(Path.Combine(folder, $"{App.ProjectName}.exe")))
                return false;

            try
            {
                return File.ReadAllText(settings).Contains("\"BootstrapperStyle\"", StringComparison.Ordinal);
            }
            catch (Exception)
            {
                return File.Exists(Path.Combine(folder, "State.json"));
            }
        }

        private static bool HasExecutable(string folder)
        {
            try
            {
                return Directory.EnumerateFiles(folder, "*.exe").Any();
            }
            catch (Exception)
            {
                return true;
            }
        }

        private static IEnumerable<string> GetLocalFolders()
        {
            try
            {
                return Directory.GetDirectories(Paths.LocalAppData);
            }
            catch (Exception)
            {
                return Enumerable.Empty<string>();
            }
        }

        private static List<string> GetRegisteredFolders()
        {
            var folders = new List<string>();

            using var root = Registry.CurrentUser.OpenSubKey(UninstallKeys);

            if (root is null)
                return folders;

            foreach (string name in root.GetSubKeyNames())
            {
                using var key = root.OpenSubKey(name);

                if (key?.GetValue("InstallLocation") is string folder && Path.IsPathFullyQualified(folder))
                    folders.Add(folder);
            }

            return folders;
        }
    }
}
