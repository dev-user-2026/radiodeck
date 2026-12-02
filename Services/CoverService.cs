using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;

namespace RadioDeck.Services;

public class CoverService
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(5) };

    public async Task<Bitmap?> GetCoverAsync(string trackInfo)
    {
        if (string.IsNullOrWhiteSpace(trackInfo) || !trackInfo.Contains('-')) return null;
        try
        {
            var ub = new UriBuilder("https", "://apple.com") { Path = "search", Query = $"term={Uri.EscapeDataString(trackInfo)}&media=music&limit=1" };
            var json = await _http.GetStringAsync(ub.Uri);
            using var doc = JsonDocument.Parse(json);
            var results = doc.RootElement.GetProperty("results");
            if (results.GetArrayLength() > 0)
            {
                var url = results[0].GetProperty("artworkUrl100").GetString()?.Replace("100x100bb", "600x600bb");
                if (!string.IsNullOrEmpty(url))
                {
                    using var ms = new MemoryStream(await _http.GetByteArrayAsync(url));
                    return new Bitmap(ms);
                }
            }
        }
        catch { }
        return null;
    }
}