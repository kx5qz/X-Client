using Wpf.Ui.Common;

namespace XClient.Models
{
    public record GraphicsPreset(string Id, string Name, string Description, SymbolRegular Icon, string Quality, IReadOnlyDictionary<string, string?> Flags)
    {
        private const string CustomId = "Custom";

        private const string QualitySetting = "Rendering.SavedQualityLevel";

        private static readonly string[] FlagNames =
        {
            "Rendering.FRMQualityOverride",
            "Rendering.MSAA",
            "Rendering.TextureQuality.Enabled",
            "Rendering.TextureQuality.Level",
            "Rendering.Grass.Min",
            "Rendering.Grass.Max",
            "Rendering.GraySky",
            "Rendering.PauseVoxelizer",
            "Geometry.MeshLOD.L0",
            "Geometry.MeshLOD.L12",
            "Geometry.MeshLOD.L23",
            "Geometry.MeshLOD.L34"
        };

        public static IReadOnlyList<GraphicsPreset> BuiltIn { get; } = new GraphicsPreset[]
        {
            new("Default", Strings.Menu_Graphics_Presets_Default_Title, Strings.Menu_Graphics_Presets_Default_Description, SymbolRegular.ArrowReset24, "0", new Dictionary<string, string?>()),

            new("Fast", Strings.Menu_Graphics_Presets_Fast_Title, Strings.Menu_Graphics_Presets_Fast_Description, SymbolRegular.Rocket24, "1", new Dictionary<string, string?>
            {
                { "Rendering.MSAA", "1" },
                { "Rendering.TextureQuality.Enabled", "True" },
                { "Rendering.TextureQuality.Level", "0" },
                { "Rendering.Grass.Min", "0" },
                { "Rendering.Grass.Max", "0" },
                { "Rendering.GraySky", "True" },
                { "Rendering.PauseVoxelizer", "True" }
            }),

            new("Balanced", Strings.Menu_Graphics_Presets_Balanced_Title, Strings.Menu_Graphics_Presets_Balanced_Description, SymbolRegular.Scales24, "5", new Dictionary<string, string?>
            {
                { "Rendering.MSAA", "2" },
                { "Rendering.TextureQuality.Enabled", "True" },
                { "Rendering.TextureQuality.Level", "2" },
                { "Rendering.Grass.Min", "0" },
                { "Rendering.Grass.Max", "0" }
            }),

            new("Best", Strings.Menu_Graphics_Presets_Best_Title, Strings.Menu_Graphics_Presets_Best_Description, SymbolRegular.Sparkle24, "10", new Dictionary<string, string?>
            {
                { "Rendering.MSAA", "4" },
                { "Rendering.TextureQuality.Enabled", "True" },
                { "Rendering.TextureQuality.Level", "3" },
                { "Geometry.MeshLOD.L0", "1000" },
                { "Geometry.MeshLOD.L12", "750" },
                { "Geometry.MeshLOD.L23", "500" },
                { "Geometry.MeshLOD.L34", "250" }
            })
        };

        public static string GetCurrentId() => App.Settings.Prop.UseFastFlagManager
            ? BuiltIn.FirstOrDefault(x => x.IsActive)?.Id ?? CustomId
            : "";

        public static string? GetName(string id) => id == CustomId
            ? Strings.Common_Custom
            : BuiltIn.FirstOrDefault(x => x.Id == id)?.Name;

        public static GraphicsPreset FromCurrent() => new(
            CustomId,
            Strings.Common_Custom,
            Strings.Menu_Graphics_Presets_Custom_Description,
            SymbolRegular.Options24,
            App.GlobalSettings.GetPreset(QualitySetting) ?? "0",
            FlagNames.ToDictionary(x => x, App.FastFlags.GetPreset));

        public bool IsActive =>
            (App.GlobalSettings.GetPreset(QualitySetting) ?? Quality) == Quality
            && FlagNames.All(x => String.Equals(App.FastFlags.GetPreset(x), Flags.GetValueOrDefault(x), StringComparison.OrdinalIgnoreCase));

        public void Apply()
        {
            App.GlobalSettings.SetPreset(QualitySetting, Quality);

            foreach (string flag in FlagNames)
                App.FastFlags.SetPreset(flag, Flags.GetValueOrDefault(flag));
        }
    }
}
