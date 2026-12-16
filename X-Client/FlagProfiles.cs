namespace XClient
{
    public static class FlagProfiles
    {
        private static string GetPath(string name) => Path.Combine(App.FastFlags.ProfilesLocation, $"{name}.json");

        public static bool IsNameValid(string name) =>
            !String.IsNullOrWhiteSpace(name) && PathValidator.IsFileNameValid($"{name}.json") == PathValidator.ValidationResult.Ok;

        public static List<string> GetNames()
        {
            if (!Directory.Exists(App.FastFlags.ProfilesLocation))
                return new();

            return Directory.EnumerateFiles(App.FastFlags.ProfilesLocation, "*.json")
                .Select(x => Path.GetFileNameWithoutExtension(x))
                .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        public static void Save(string name)
        {
            Directory.CreateDirectory(App.FastFlags.ProfilesLocation);

            Filesystem.WriteAllTextAtomic(GetPath(name), JsonSerializer.Serialize(App.FastFlags.Prop, new JsonSerializerOptions { WriteIndented = true }));

            App.Logger.WriteLine("FlagProfiles::Save", $"Saved {App.FastFlags.Prop.Count} flags");
        }

        public static void Load(string name)
        {
            var flags = JsonSerializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(GetPath(name)))
                ?? throw new JsonException("There are no flags in this file");

            App.FastFlags.Prop.Clear();

            foreach (var pair in flags)
                App.FastFlags.SetValue(pair.Key, pair.Value);

            App.Logger.WriteLine("FlagProfiles::Load", $"Loaded {flags.Count} flags");
        }

        public static void Delete(string name) => File.Delete(GetPath(name));
    }
}
