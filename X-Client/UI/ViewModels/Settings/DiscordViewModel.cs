using System.Runtime.CompilerServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using DiscordRPC;

using XClient.Integrations;

using RichPresence = DiscordRPC.RichPresence;

namespace XClient.UI.ViewModels.Settings
{
    public class DiscordViewModel : NotifyPropertyChangedViewModel
    {
        private static CustomPresenceSettings Custom => App.Settings.Prop.CustomPresence;

        private RichPresence _preview = null!;
        private bool _showImages = false;

        public DiscordViewModel()
        {
            BuildPreview();
        }

        public bool DiscordActivityEnabled
        {
            get => App.Settings.Prop.UseDiscordRichPresence;
            set
            {
                App.Settings.Prop.UseDiscordRichPresence = value;
                OnPropertyChanged(nameof(DiscordActivityEnabled));

                if (!value)
                {
                    DiscordActivityJoinEnabled = value;
                    DiscordInvitesEnabled = value;
                    DiscordAccountOnProfile = value;
                    OnPropertyChanged(nameof(DiscordActivityJoinEnabled));
                    OnPropertyChanged(nameof(DiscordInvitesEnabled));
                    OnPropertyChanged(nameof(DiscordAccountOnProfile));
                }
            }
        }

        public IReadOnlyList<DiscordRPCStatusDisplay> DiscordActivityStatusDisplayTypes => DiscordRPCStatusDisplayEx.Selections;

        public DiscordRPCStatusDisplay DiscordActivityStatusDisplayType
        {
            get => App.Settings.Prop.RichPresenceStatusDisplayType;
            set => App.Settings.Prop.RichPresenceStatusDisplayType = value;
        }

        public bool DiscordActivityJoinEnabled
        {
            get => !App.Settings.Prop.HideRPCButtons;
            set => App.Settings.Prop.HideRPCButtons = !value;
        }

        public bool DiscordInvitesEnabled
        {
            get => App.Settings.Prop.AllowDiscordInvites;
            set
            {
                App.Settings.Prop.AllowDiscordInvites = value;
                RefreshPreview();
            }
        }

        public bool DiscordAccountOnProfile
        {
            get => App.Settings.Prop.ShowAccountOnRichPresence;
            set => App.Settings.Prop.ShowAccountOnRichPresence = value;
        }

        #region Custom status

        public bool CustomEnabled
        {
            get => Custom.Enabled;
            set { Custom.Enabled = value; Changed(); }
        }

        public bool ShowElapsed
        {
            get => Custom.ShowElapsed;
            set { Custom.ShowElapsed = value; Changed(); }
        }

        public string Name { get => Custom.Name; set { Custom.Name = value; Changed(); } }
        public string ApplicationId { get => Custom.ApplicationId; set { Custom.ApplicationId = value; Changed(); } }
        public string Details { get => Custom.Details; set { Custom.Details = value; Changed(); } }
        public string State { get => Custom.State; set { Custom.State = value; Changed(); } }
        public string LargeImage { get => Custom.LargeImage; set { Custom.LargeImage = value; Changed(); } }
        public string LargeImageText { get => Custom.LargeImageText; set { Custom.LargeImageText = value; Changed(); } }
        public string SmallImage { get => Custom.SmallImage; set { Custom.SmallImage = value; Changed(); } }
        public string SmallImageText { get => Custom.SmallImageText; set { Custom.SmallImageText = value; Changed(); } }
        public string Button1Label { get => Custom.Button1Label; set { Custom.Button1Label = value; Changed(); } }
        public string Button1Url { get => Custom.Button1Url; set { Custom.Button1Url = value; Changed(); } }
        public string Button2Label { get => Custom.Button2Label; set { Custom.Button2Label = value; Changed(); } }
        public string Button2Url { get => Custom.Button2Url; set { Custom.Button2Url = value; Changed(); } }
        public string MenuText { get => Custom.MenuText; set { Custom.MenuText = value; Changed(); } }

        private void Changed([CallerMemberName] string property = "")
        {
            OnPropertyChanged(property);
            RefreshPreview();
        }

        public string CustomNotice
        {
            get
            {
                var notices = new List<string>();

                if (!string.IsNullOrWhiteSpace(ApplicationId) && !CustomPresence.UsesOwnApplication(Custom))
                    notices.Add(Strings.Menu_Discord_Custom_BadApplicationId);

                if (HasBadLink(Button1Label, Button1Url) || HasBadLink(Button2Label, Button2Url))
                    notices.Add(Strings.Menu_Discord_Custom_BadButton);

                if (DiscordInvitesEnabled && CustomPresence.UsesOwnApplication(Custom))
                    notices.Add(Strings.Menu_Discord_Custom_NoInvites);
                else if (DiscordInvitesEnabled && !string.IsNullOrWhiteSpace(Button1Label + Button2Label))
                    notices.Add(Strings.Menu_Discord_Custom_NoButtons);

                return string.Join("\n", notices);
            }
        }

        public bool HasCustomNotice => CustomNotice.Length > 0;

        private static bool HasBadLink(string label, string url) =>
            !string.IsNullOrWhiteSpace(label) && !CustomPresence.IsWebLink(url);

        #endregion

        #region Preview

        public string PreviewTitle => string.Format(Strings.Menu_Discord_Custom_PreviewTitle, CustomPresence.GetActivityName(Custom) ?? Strings.Menu_Discord_Custom_OwnApplication);
        public string PreviewDetails => _preview.Details;
        public string PreviewState => _preview.State;
        public string? PreviewLargeText => _preview.Assets.LargeImageText;
        public string? PreviewSmallText => _preview.Assets.SmallImageText;
        public ImageSource? PreviewLargeImage => LoadImage(_preview.Assets.LargeImageKey);
        public ImageSource? PreviewSmallImage => LoadImage(_preview.Assets.SmallImageKey);
        public bool PreviewHasSmallImage => !string.IsNullOrEmpty(_preview.Assets.SmallImageKey);
        public IEnumerable<string> PreviewButtons => _preview.Buttons?.Select(x => x.Label) ?? Enumerable.Empty<string>();

        private string? _loadedLargeLink;
        private string? _loadedSmallLink;

        public void ShowImages()
        {
            _showImages = true;
            RefreshPreview();
        }

        private void BuildPreview()
        {
            var game = new RichPresence
            {
                Details = "Natural Disaster Survival",
                State = "by Stickmasterluke",
                Assets = new Assets
                {
                    LargeImageKey = "game",
                    LargeImageText = "Natural Disaster Survival",
                    SmallImageKey = "roblox",
                    SmallImageText = "Roblox"
                },
                Buttons = new Button[] { new() { Label = "See game page", Url = "https://www.roblox.com" } }
            };

            _preview = CustomPresence.Apply(game, new PresenceContext("Natural Disaster Survival", "Stickmasterluke", "Public server"), Custom);
        }

        private void RefreshPreview()
        {
            BuildPreview();

            foreach (string property in new[]
            {
                nameof(PreviewTitle), nameof(PreviewDetails), nameof(PreviewState), nameof(PreviewLargeText), nameof(PreviewSmallText),
                nameof(PreviewHasSmallImage), nameof(PreviewButtons), nameof(CustomNotice), nameof(HasCustomNotice)
            })
                OnPropertyChanged(property);

            if (!_showImages)
                return;

            if (_loadedLargeLink != _preview.Assets.LargeImageKey)
            {
                _loadedLargeLink = _preview.Assets.LargeImageKey;
                OnPropertyChanged(nameof(PreviewLargeImage));
            }

            if (_loadedSmallLink != _preview.Assets.SmallImageKey)
            {
                _loadedSmallLink = _preview.Assets.SmallImageKey;
                OnPropertyChanged(nameof(PreviewSmallImage));
            }
        }

        private ImageSource? LoadImage(string? link)
        {
            if (!_showImages || !CustomPresence.IsWebLink(link))
                return null;

            try
            {
                return new BitmapImage(new Uri(link!.Trim()));
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine("DiscordViewModel::LoadImage", $"Couldn't show the picture: {ex.Message}");
                return null;
            }
        }

        #endregion
    }
}
