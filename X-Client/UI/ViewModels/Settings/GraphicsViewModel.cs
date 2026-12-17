using System.Collections.ObjectModel;

using XClient.Enums.FlagPresets;

namespace XClient.UI.ViewModels.Settings
{
    public class GraphicsPresetOption : NotifyPropertyChangedViewModel
    {
        private readonly Action _onApplied;

        public GraphicsPreset Preset { get; set; }

        public GraphicsPresetOption(GraphicsPreset preset, Action onApplied)
        {
            Preset = preset;
            _onApplied = onApplied;
        }

        public bool IsSelected
        {
            get => Preset.IsActive;
            set
            {
                if (!value || IsSelected)
                    return;

                Preset.Apply();
                _onApplied();
            }
        }
    }

    public class GraphicsViewModel : NotifyPropertyChangedViewModel
    {
        private static GraphicsPreset? _custom;

        public GlobalSettingsViewModel InGame { get; } = new();

        public bool FlagsOff => !App.Settings.Prop.UseFastFlagManager;

        public ObservableCollection<GraphicsPresetOption> Presets { get; }

        public GraphicsViewModel()
        {
            Presets = new(GraphicsPreset.BuiltIn.Select(x => new GraphicsPresetOption(x, OnPresetApplied)));

            InGame.PropertyChanged += (_, _) => Refresh();
            Refresh();
        }

        private void OnPresetApplied() => InGame.OnPropertyChanged("");

        private void Refresh()
        {
            if (!GraphicsPreset.BuiltIn.Any(x => x.IsActive))
                _custom = GraphicsPreset.FromCurrent();

            if (_custom is not null)
            {
                if (Presets.Count == GraphicsPreset.BuiltIn.Count)
                    Presets.Add(new(_custom, OnPresetApplied));
                else
                    Presets[^1].Preset = _custom;
            }

            foreach (var preset in Presets)
                preset.OnPropertyChanged(nameof(GraphicsPresetOption.IsSelected));

            OnPropertyChanged("");
        }

        private static bool IsOn(string preset) => String.Equals(App.FastFlags.GetPreset(preset), "True", StringComparison.OrdinalIgnoreCase);

        public IReadOnlyDictionary<MSAAMode, string?> MSAALevels => FastFlagManager.MSAAModes;

        public MSAAMode SelectedMSAALevel
        {
            get => MSAALevels.FirstOrDefault(x => x.Value == App.FastFlags.GetPreset("Rendering.MSAA")).Key;
            set
            {
                App.FastFlags.SetPreset("Rendering.MSAA", MSAALevels[value]);
                Refresh();
            }
        }

        public IReadOnlyDictionary<RenderingMode, string> RenderingModes => FastFlagManager.RenderingModes;

        public RenderingMode SelectedRenderingMode
        {
            get => App.FastFlags.GetPresetEnum(RenderingModes, "Rendering.Mode", "True");
            set
            {
                if (value != RenderingMode.Vulkan)
                    App.Settings.Prop.FakeBorderlessFullscreen = false;

                App.FastFlags.SetPresetEnum("Rendering.Mode", value.ToString(), "True");
            }
        }

        public bool FixDisplayScaling
        {
            get => IsOn("Rendering.DisableScaling");
            set => App.FastFlags.SetPreset("Rendering.DisableScaling", value ? "True" : null);
        }

        public IReadOnlyDictionary<TextureQuality, string?> TextureQualities => FastFlagManager.TextureQualities;

        public TextureQuality SelectedTextureQuality
        {
            get
            {
                if (!IsOn("Rendering.TextureQuality.Enabled"))
                    return TextureQuality.Default;

                return TextureQualities.FirstOrDefault(x => x.Value == App.FastFlags.GetPreset("Rendering.TextureQuality.Level")).Key;
            }
            set
            {
                App.FastFlags.SetPreset("Rendering.TextureQuality.Enabled", value == TextureQuality.Default ? null : "True");
                App.FastFlags.SetPreset("Rendering.TextureQuality.Level", TextureQualities[value]);
                Refresh();
            }
        }

        public bool RemoveGrass
        {
            get => App.FastFlags.GetPreset("Rendering.Grass.Max") == "0";
            set
            {
                App.FastFlags.SetPreset("Rendering.Grass", value ? "0" : null);
                Refresh();
            }
        }

        public bool GraySky
        {
            get => IsOn("Rendering.GraySky");
            set
            {
                App.FastFlags.SetPreset("Rendering.GraySky", value ? "True" : null);
                Refresh();
            }
        }

        public bool PauseVoxelizer
        {
            get => IsOn("Rendering.PauseVoxelizer");
            set
            {
                App.FastFlags.SetPreset("Rendering.PauseVoxelizer", value ? "True" : null);
                Refresh();
            }
        }

        private static readonly string[] LODLevels = { "L0", "L12", "L23", "L34" };

        public bool FRMQualityOverrideEnabled
        {
            get => App.FastFlags.GetPreset("Rendering.FRMQualityOverride") != null;
            set
            {
                if (value)
                    FRMQualityOverride = 21;
                else
                    App.FastFlags.SetPreset("Rendering.FRMQualityOverride", null);

                Refresh();
            }
        }

        public int FRMQualityOverride
        {
            get => int.TryParse(App.FastFlags.GetPreset("Rendering.FRMQualityOverride"), out var x) ? x : 21;
            set
            {
                App.FastFlags.SetPreset("Rendering.FRMQualityOverride", value);
                Refresh();
            }
        }

        public bool MeshQualityEnabled
        {
            get => LODLevels.Any(x => App.FastFlags.GetPreset($"Geometry.MeshLOD.{x}") is not null);
            set
            {
                if (value)
                {
                    MeshQuality = 3;
                }
                else
                {
                    foreach (string level in LODLevels)
                        App.FastFlags.SetPreset($"Geometry.MeshLOD.{level}", null);
                }

                Refresh();
            }
        }

        public int MeshQuality
        {
            get => int.TryParse(App.FastFlags.GetPreset("Geometry.MeshLOD.L0"), out var x) ? Math.Clamp(x / 250 - 1, 0, LODLevels.Length - 1) : 0;
            set
            {
                int clamped = Math.Clamp(value, 0, LODLevels.Length - 1);

                for (int i = 0; i < LODLevels.Length; i++)
                {
                    int lodValue = (Math.Clamp(clamped - i, 0, 3) + 1) * 250;
                    string lodLevel = LODLevels[i];

                    App.FastFlags.SetPreset($"Geometry.MeshLOD.{lodLevel}", lodValue);
                }

                Refresh();
            }
        }
    }
}
