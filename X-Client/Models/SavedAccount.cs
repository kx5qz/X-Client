namespace XClient.Models
{
    public class SavedAccount
    {
        public long UserId { get; set; }

        public string Username { get; set; } = "";

        public string DisplayName { get; set; } = "";

        public string CookiesFile { get; set; } = "";

        public bool IsAlt { get; set; }

        public DateTime SavedAt { get; set; }
    }
}
