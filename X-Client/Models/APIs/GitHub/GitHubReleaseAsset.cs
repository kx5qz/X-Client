using System.Security.Cryptography;

namespace XClient.Models.APIs.GitHub
{
    public class GithubReleaseAsset
    {
        private const string DigestPrefix = "sha256:";

        [JsonPropertyName("browser_download_url")]
        public string BrowserDownloadUrl { get; set; } = null!;

        [JsonPropertyName("name")]
        public string Name { get; set; } = null!;

        [JsonPropertyName("digest")]
        public string? Digest { get; set; }

        private bool HasDigest => Digest is not null && Digest.StartsWith(DigestPrefix, StringComparison.OrdinalIgnoreCase);

        public bool MatchesDigest(string path) => !HasDigest || IsSameFile(path);

        public bool IsSameFile(string path)
        {
            if (!HasDigest)
                return false;

            using var sha256 = SHA256.Create();
            using var stream = File.OpenRead(path);

            string hash = Convert.ToHexString(sha256.ComputeHash(stream));

            return hash.Equals(Digest![DigestPrefix.Length..], StringComparison.OrdinalIgnoreCase);
        }
    }
}
