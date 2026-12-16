using System.Diagnostics.CodeAnalysis;

using DiscordRPC;

using RichPresence = DiscordRPC.RichPresence;

namespace XClient.Integrations
{
    public record PresenceContext(string Game, string Creator, string Server);

    public static class CustomPresence
    {
        private const int MaxTextBytes = 128;
        private const int MaxImageLength = 256;
        private const int MaxButtonLabelBytes = 31;
        private const int MaxUrlLength = 512;
        private const int MaxButtons = 2;

        private const string BuiltInImage = "roblox";

        private static readonly Regex ApplicationIdPattern = new(@"^[0-9]{17,20}$");

        private static readonly Regex PlaceholderPattern = new(@"\{(game|creator|server)\}", RegexOptions.IgnoreCase);

        public static bool UsesOwnApplication(CustomPresenceSettings settings) =>
            settings.Enabled && ApplicationIdPattern.IsMatch(settings.ApplicationId?.Trim() ?? "");

        public static string GetApplicationId(CustomPresenceSettings settings) =>
            UsesOwnApplication(settings) ? settings.ApplicationId.Trim() : DiscordRichPresence.ApplicationId;

        public static string? GetActivityName(CustomPresenceSettings settings)
        {
            if (settings.Enabled && !string.IsNullOrWhiteSpace(settings.Name))
                return FitText(settings.Name.Trim());

            return UsesOwnApplication(settings) ? null : DiscordRichPresence.DefaultActivityName;
        }

        public static RichPresence Apply(RichPresence original, PresenceContext context, CustomPresenceSettings settings)
        {
            if (!settings.Enabled)
                return original;

            var presence = original.Clone();

            if (TryFill(settings.Details, context, out string? details))
                presence.Details = details;

            if (TryFill(settings.State, context, out string? state))
                presence.State = state;

            if (!settings.ShowElapsed)
                presence.Timestamps = null;

            presence.Assets ??= new Assets();

            if (UsesOwnApplication(settings) && presence.Assets.SmallImageKey == BuiltInImage)
            {
                presence.Assets.SmallImageKey = null;
                presence.Assets.SmallImageText = null;
            }

            if (TryGetImage(settings.LargeImage, out string? largeImage))
                presence.Assets.LargeImageKey = largeImage;

            if (TryFill(settings.LargeImageText, context, out string? largeText))
                presence.Assets.LargeImageText = largeText;

            if (TryGetImage(settings.SmallImage, out string? smallImage))
                presence.Assets.SmallImageKey = smallImage;

            if (TryFill(settings.SmallImageText, context, out string? smallText))
                presence.Assets.SmallImageText = smallText;

            if (!presence.HasSecrets())
            {
                var buttons = GetButtons(settings, context);

                if (buttons.Length > 0)
                    presence.Buttons = buttons;
            }

            return presence;
        }

        public static RichPresence? ForMenu(CustomPresenceSettings settings)
        {
            var context = new PresenceContext("Roblox", "Roblox", "");

            if (!settings.Enabled || !TryFill(settings.MenuText, context, out string? text))
                return null;

            var presence = new RichPresence { Details = text };

            if (TryGetImage(settings.LargeImage, out string? image))
                presence.Assets = new Assets { LargeImageKey = image };

            return presence;
        }

        public static bool IsWebLink(string? text) =>
            Uri.TryCreate(text?.Trim(), UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

        private static Button[] GetButtons(CustomPresenceSettings settings, PresenceContext context)
        {
            var buttons = new List<Button>();

            void Add(string? label, string? url)
            {
                url = url?.Trim();

                if (string.IsNullOrWhiteSpace(label) || !IsWebLink(url) || url!.Length > MaxUrlLength)
                    return;

                label = Fill(label, context).Trim();

                if (label.Length > 0)
                    buttons.Add(new Button { Label = CutToBytes(label, MaxButtonLabelBytes), Url = url });
            }

            Add(settings.Button1Label, settings.Button1Url);
            Add(settings.Button2Label, settings.Button2Url);

            return buttons.Take(MaxButtons).ToArray();
        }

        private static bool TryGetImage(string? image, [NotNullWhen(true)] out string? result)
        {
            result = image?.Trim();

            return !string.IsNullOrEmpty(result) && result.Length <= MaxImageLength;
        }

        private static bool TryFill(string? template, PresenceContext context, [NotNullWhen(true)] out string? result)
        {
            result = null;

            if (string.IsNullOrWhiteSpace(template))
                return false;

            string text = Fill(template, context).Trim();

            if (text.Length == 0)
                return false;

            result = FitText(text);
            return true;
        }

        private static string Fill(string template, PresenceContext context) =>
            PlaceholderPattern.Replace(template, match => match.Groups[1].Value.ToLowerInvariant() switch
            {
                "game" => context.Game,
                "creator" => context.Creator,
                _ => context.Server
            });

        private static string FitText(string text)
        {
            if (text.Length < 2)
                text += "\u2800\u2800\u2800";

            return CutToBytes(text, MaxTextBytes);
        }

        private static string CutToBytes(string text, int maxBytes)
        {
            if (Encoding.UTF8.GetByteCount(text) <= maxBytes)
                return text;

            var builder = new StringBuilder();
            int bytes = 0;

            foreach (Rune rune in text.EnumerateRunes())
            {
                bytes += rune.Utf8SequenceLength;

                if (bytes > maxBytes)
                    break;

                builder.Append(rune.ToString());
            }

            return builder.ToString();
        }
    }
}
