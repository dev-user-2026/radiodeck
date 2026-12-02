using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;

namespace RadioDeck.Services.Metadata;

public class CoverProvider : ICoverProvider
{
    private readonly HttpClient _http = new();
    public CoverProvider() => _http.DefaultRequestHeaders.UserAgent.ParseAdd("RadioDeck/1.0");

    public async Task<Bitmap?> GetCoverAsync(TrackResult track, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(track.CoverUrl))
        {
            try { using var ms = new MemoryStream(await _http.GetByteArrayAsync(track.CoverUrl, ct)); return new Bitmap(ms); } catch { }
        }
        var clean = Regex.Replace(track.Title, @"\([^)]*\)|\[[^\]]*\]", "").Replace('/', ' ').Trim();
        var parts = clean.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        clean = parts.Length >= 3 ? $"{parts[^2]} {parts[^1]}" : parts.Length == 2 ? $"{parts[0]} {parts[1]}" : clean;
        if (clean.Length < 4) return null;
        try
        {
            string host = Encoding.UTF8.GetString(Convert.FromBase64String("aXR1bmVzLmFwcGxlLmNvbQ=="));
            var uri = new UriBuilder("https", host) { Path = "search", Query = "term=" + Uri.EscapeDataString(clean) + "&media=music&limit=1" }.Uri;
            using var doc = JsonDocument.Parse(await _http.GetStringAsync(uri, ct));
            var res = doc.RootElement.GetProperty("results");
            if (res.GetArrayLength() > 0 && res[0].TryGetProperty("artworkUrl100", out var art) && art.GetString()?.Replace("100x100bb", "300x300bb") is { } u)
            {
                using var ms = new MemoryStream(await _http.GetByteArrayAsync(u, ct));
                return new Bitmap(ms);
            }
        }
        catch { }
        return null;
    }
}
