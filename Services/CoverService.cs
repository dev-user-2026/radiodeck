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
        if (string.IsNullOrWhiteSpace(trackInfo) || !trackInfo.Contains('-'))
            return null;

        try
        {
            var query = Uri.EscapeDataString(trackInfo);
            var json = await _http.GetStringAsync($"https://apple.com{query}&media=music&limit=1");
            using var doc = JsonDocument.Parse(json);
            var results = doc.RootElement.GetProperty("results");
            if (results.GetArrayLength() > 0)
            {
                var url = results[0].GetProperty("artworkUrl100").GetString()?.Replace("100x100bb", "600x600bb");
                if (!string.IsNullOrEmpty(url))
                {
                    var bytes = await _http.GetByteArrayAsync(url);
                    using var ms = new MemoryStream(bytes);
                    return new Bitmap(ms);
                }
            }
        }
        catch { }
        return null;
    }
}