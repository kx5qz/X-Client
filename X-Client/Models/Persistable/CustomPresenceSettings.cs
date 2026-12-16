namespace XClient.Models.Persistable
{
    public class CustomPresenceSettings
    {
        public bool Enabled { get; set; } = false;

        public string Name { get; set; } = "";

        public string ApplicationId { get; set; } = "";

        public string Details { get; set; } = "";
        public string State { get; set; } = "";

        public string LargeImage { get; set; } = "";
        public string LargeImageText { get; set; } = "";
        public string SmallImage { get; set; } = "";
        public string SmallImageText { get; set; } = "";

        public string Button1Label { get; set; } = "";
        public string Button1Url { get; set; } = "";
        public string Button2Label { get; set; } = "";
        public string Button2Url { get; set; } = "";

        public bool ShowElapsed { get; set; } = true;

        public string MenuText { get; set; } = "";
    }
}
