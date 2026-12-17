namespace XClient.Extensions
{
    internal static class HttpClientEx
    {
        public static Task<HttpResponseMessage> GetWithRetriesAsync(this HttpClient client, Uri url, int retries, CancellationToken token)
            => SendWithRetriesAsync(() => client.GetAsync(url, token), retries, token);

        public static Task<HttpResponseMessage> PostWithRetriesAsync(this HttpClient client, Uri url, HttpContent? content, int retries, CancellationToken token)
            => SendWithRetriesAsync(() => client.PostAsync(url, content, token), retries, token);

        private static async Task<HttpResponseMessage> SendWithRetriesAsync(Func<Task<HttpResponseMessage>> send, int retries, CancellationToken token)
        {
            const string LOG_IDENT = "HttpClientEx::SendWithRetriesAsync";

            for (int i = 1; ; i++)
            {
                try
                {
                    var response = await send();

                    bool worthRetrying = (int)response.StatusCode >= 500 || response.StatusCode == HttpStatusCode.TooManyRequests;

                    if (!worthRetrying || i >= retries)
                        return response;

                    App.Logger.WriteLine(LOG_IDENT, $"Server answered with {(int)response.StatusCode} ({i}/{retries})");
                    response.Dispose();
                }
                catch (Exception ex) when (ex is not OperationCanceledException && i < retries)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Request failed ({i}/{retries})");
                    App.Logger.WriteException(LOG_IDENT, ex);
                }

                await Task.Delay(TimeSpan.FromSeconds(0.5 * i), token);
            }
        }

        public static async Task<T?> GetFromJsonWithRetriesAsync<T>(this HttpClient client, Uri url, int retries, CancellationToken token) where T : class
        {
            using var response = await GetWithRetriesAsync(client, url, retries, token);
            return await ReadJsonAsync<T>(response, token);
        }

        public static async Task<T?> PostFromJsonWithRetriesAsync<T>(this HttpClient client, Uri url, HttpContent? content, int retries, CancellationToken token) where T : class
        {
            using var response = await PostWithRetriesAsync(client, url, content, retries, token);
            return await ReadJsonAsync<T>(response, token);
        }

        private static async Task<T?> ReadJsonAsync<T>(HttpResponseMessage response, CancellationToken token) where T : class
        {
            response.EnsureSuccessStatusCode();

            using var stream = await response.Content.ReadAsStreamAsync(token);
            return await JsonSerializer.DeserializeAsync<T>(stream, cancellationToken: token);
        }
    }
}
