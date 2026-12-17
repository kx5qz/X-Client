using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

namespace XClient.UI.ViewModels.Settings
{
    public class AllowedFlagsViewModel : NotifyPropertyChangedViewModel
    {
        private string _search = "";
        private bool _onlySet;

        public IReadOnlyList<AllowedFlagSection> Sections { get; }

        public AllowedFlagsViewModel()
        {
            Sections = RobloxFlagAllowlist.Flags
                .GroupBy(x => x.Group)
                .Select(x => new AllowedFlagSection(x.Key, x.Select(flag => new AllowedFlagOption(flag, Refresh)).ToList()))
                .ToList();
        }

        private IEnumerable<AllowedFlagOption> Options => Sections.SelectMany(x => x.Options);

        public string Search
        {
            get => _search;
            set
            {
                _search = value.Trim();
                Filter();
            }
        }

        public bool OnlySet
        {
            get => _onlySet;
            set
            {
                _onlySet = value;
                Filter();
            }
        }

        public bool NothingFound => Sections.All(x => !x.IsVisible);

        public string Summary => String.Format(Strings.Menu_FastFlagEditor_Allowed_Summary, Options.Count(x => x.IsSet), Options.Count());

        public void Refresh()
        {
            foreach (var option in Options)
                option.Refresh();

            OnPropertyChanged(nameof(Summary));
        }

        public void Filter()
        {
            foreach (var section in Sections)
            {
                foreach (var option in section.Options)
                    option.IsVisible = option.Matches(_search) && (!_onlySet || option.IsSet);

                section.Refresh();
            }

            OnPropertyChanged(nameof(NothingFound));
        }
    }

    public class AllowedFlagSection : NotifyPropertyChangedViewModel
    {
        public string Title { get; }

        public IReadOnlyList<AllowedFlagOption> Options { get; }

        public bool IsVisible => Options.Any(x => x.IsVisible);

        public AllowedFlagSection(AllowedFlagGroup group, IReadOnlyList<AllowedFlagOption> options)
        {
            Title = Strings.ResourceManager.GetStringSafe($"AllowedFlags.Group.{group}");
            Options = options;
        }

        public void Refresh() => OnPropertyChanged(nameof(IsVisible));
    }

    public record AllowedFlagChoice(string Label, string? Value);

    public class AllowedFlagOption : NotifyPropertyChangedViewModel
    {
        private readonly AllowedFlag _flag;
        private readonly Action _onChanged;

        private bool _isVisible = true;

        public string Name => _flag.Name;

        public string Title { get; }

        public string Description { get; }

        public bool IsEditable => !_flag.IsLocked;

        public bool HasChoices => _flag.IsSwitch || _flag.Values is not null;

        public bool IsNumber => !HasChoices;

        public IReadOnlyList<AllowedFlagChoice> Choices { get; private set; } = Array.Empty<AllowedFlagChoice>();

        public ICommand ResetCommand => new RelayCommand(() => Value = null);

        public AllowedFlagOption(AllowedFlag flag, Action onChanged)
        {
            _flag = flag;
            _onChanged = onChanged;

            Title = Strings.ResourceManager.GetStringSafe($"AllowedFlags.{flag.Name}.Title");
            Description = Strings.ResourceManager.GetStringSafe($"AllowedFlags.{flag.Name}.Description");

            if (HasChoices)
            {
                Choices = (flag.Values ?? new[] { "True", "False" })
                    .Select(x => new AllowedFlagChoice(GetLabel(x), x))
                    .Prepend(new(Strings.Common_Default, null))
                    .ToList();

                AddCurrentChoice();
            }
        }

        public bool IsVisible
        {
            get => _isVisible;
            set
            {
                _isVisible = value;
                OnPropertyChanged(nameof(IsVisible));
            }
        }

        public bool IsSet => Value is not null;

        public bool CanReset => IsSet && IsEditable;

        private string? Value
        {
            get => App.FastFlags.GetValue(Name);
            set
            {
                App.FastFlags.SetValue(Name, value);

                if (value == "True" && Name.StartsWith(GraphicsApiPrefix))
                {
                    foreach (var other in RobloxFlagAllowlist.Flags.Where(x => x.Name.StartsWith(GraphicsApiPrefix) && x.Name != Name))
                        App.FastFlags.SetValue(other.Name, null);
                }

                if (!String.Equals(App.FastFlags.GetPreset("Rendering.Mode.Vulkan"), "True", StringComparison.OrdinalIgnoreCase))
                    App.Settings.Prop.FakeBorderlessFullscreen = false;

                _onChanged();
            }
        }

        private const string GraphicsApiPrefix = "FFlagDebugGraphicsPrefer";

        public AllowedFlagChoice? SelectedChoice
        {
            get => Choices.FirstOrDefault(x => String.Equals(x.Value, Value, StringComparison.OrdinalIgnoreCase));
            set
            {
                if (value is not null && value != SelectedChoice)
                    Value = value.Value;
            }
        }

        public string Number
        {
            get => Value ?? "";
            set
            {
                string text = value.Trim();

                if (text == Number)
                    return;

                if (text.Length == 0)
                    Value = null;
                else if (Int64.TryParse(text, out long number))
                    Value = Math.Clamp(number, _flag.Min, _flag.Max).ToString();

                OnPropertyChanged(nameof(Number));
            }
        }

        public bool Matches(string search) =>
            new[] { Name, Title, Description }.Any(x => x.Contains(search, StringComparison.CurrentCultureIgnoreCase));

        public void Refresh()
        {
            if (HasChoices && AddCurrentChoice())
                OnPropertyChanged(nameof(Choices));

            OnPropertyChanged(nameof(SelectedChoice));
            OnPropertyChanged(nameof(Number));
            OnPropertyChanged(nameof(IsSet));
            OnPropertyChanged(nameof(CanReset));
        }

        private bool AddCurrentChoice()
        {
            if (SelectedChoice is not null)
                return false;

            Choices = Choices.Append(new(Value!, Value)).ToList();
            return true;
        }

        private string GetLabel(string value) => Name switch
        {
            "FIntDebugForceMSAASamples" => $"{value}x",
            "DFIntTextureQualityOverride" => Strings.ResourceManager.GetStringSafe($"Enums.FlagPresets.TextureQuality.Level{value}"),
            _ => value == "True" ? Strings.Common_On : Strings.Common_Off
        };
    }
}
