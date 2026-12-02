using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;

namespace RadioDeck.Services;

public class CoverService
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(6) };
    public CoverService() => _http.DefaultRequestHeaders.UserAgent.ParseAdd("RadioDeck/1.0");

    public async Task<Bitmap?> GetCoverAsync(string trackInfo)
    {
        if (string.IsNullOrWhiteSpace(trackInfo)) return null;
        var clean = Regex.Replace(trackInfo, @"\([^)]*\)|\[[^\]]*\]", "").Replace('/', ' ').Trim();
        var parts = clean.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length >= 3) clean = $"{parts[^2]} {parts[^1]}";
        else if (parts.Length == 2) clean = $"{parts[0]} {parts[1]}";
        else if (!(clean.Length >= 4)) return null;

        try
        {
            string host = Encoding.UTF8.GetString(Convert.FromBase64String("aXR1bmVzLmFwcGxlLmNvbQ=="));
            string q = Uri.EscapeDataString(clean);
            var ub = new UriBuilder("https", host) { Path = "search", Query = "term=" + q + "&media=music&entity=song&limit=1" };
            using var doc = JsonDocument.Parse(await _http.GetStringAsync(ub.Uri));
            var results = doc.RootElement.GetProperty("results");
            if (results.GetArrayLength() > 0 && results[0].TryGetProperty("artworkUrl100", out var art))
            {
                var url = art.GetString()?.Replace("100x100bb", "600x600bb");
                if (!string.IsNullOrEmpty(url)) { using var ms = new MemoryStream(await _http.GetByteArrayAsync(url)); return new Bitmap(ms); }
            }
        }
        catch { }
        return null;
    }
}