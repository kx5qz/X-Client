using System.Collections.Concurrent;

using XClient.RobloxInterfaces;

namespace XClient.Models.Entities
{
    public class UniverseDetails
    {
        private static readonly ConcurrentDictionary<long, UniverseDetails> _cache = new();

        private static readonly ConcurrentDictionary<long, Task> _fetches = new();

        public GameDetailResponse Data { get; set; } = null!;

        public ThumbnailResponse Thumbnail { get; set; } = null!;

        public static UniverseDetails? LoadFromCache(long id) => _cache.GetValueOrDefault(id);

        public static async Task<UniverseDetails> Get(long id)
        {
            if (LoadFromCache(id) is UniverseDetails known)
                return known;

            try
            {
                await _fetches.GetOrAdd(id, x => FetchSingle(x));
            }
            finally
            {
                _fetches.TryRemove(id, out _);
            }

            return _cache[id];
        }

        public static Task FetchSingle(long id, ThumbnailResolution thumbnailResolution = ThumbnailResolution.Res128) => FetchBulk(id.ToString(), thumbnailResolution);

        public static async Task FetchBulk(string ids, ThumbnailResolution thumbnailResolution = ThumbnailResolution.Res128)
        {
            string resolution = ThumbnailResolutionToString(thumbnailResolution);
            Uri gameDetailsUrl = UrlBuilder.BuildApiUrl("games", $"v1/games?universeIds={ids}");
            Uri thumbnailsUrl = UrlBuilder.BuildApiUrl("thumbnails", $"v1/games/icons?universeIds={ids}&returnPolicy=PlaceHolder&size={resolution}&format=Png&isCircular=false");
            ApiArrayResponse<GameDetailResponse> gameDetailResponse;

            if (App.Cookies.Loaded)
                gameDetailResponse = await Http.AuthGetJson<ApiArrayResponse<GameDetailResponse>>(gameDetailsUrl);
            else
                gameDetailResponse = await Http.GetJson<ApiArrayResponse<GameDetailResponse>>(gameDetailsUrl);

            if (!gameDetailResponse.Data.Any())
                throw new InvalidHTTPResponseException("Roblox API for Game Details returned invalid data");

            var universeThumbnailResponse = await Http.GetJson<ApiArrayResponse<ThumbnailResponse>>(thumbnailsUrl);

            if (!universeThumbnailResponse.Data.Any())
                throw new InvalidHTTPResponseException("Roblox API for Game Thumbnails returned invalid data");

            foreach (string strId in ids.Split(','))
            {
                long id = long.Parse(strId);

                _cache[id] = new UniverseDetails
                {
                    Data = gameDetailResponse.Data.Where(x => x.Id == id).First(),
                    Thumbnail = universeThumbnailResponse.Data.Where(x => x.TargetId == id).First(),
                };
            }
        }

        private static string ThumbnailResolutionToString(ThumbnailResolution resolution)
        {
            switch (resolution)
            {
                case ThumbnailResolution.Res128:
                    return "128x128";
                case ThumbnailResolution.Res256:
                    return "256x256";
                default:
                    return "128x128";
            }
        }
    }
}
