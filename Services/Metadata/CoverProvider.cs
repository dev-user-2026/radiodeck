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

    public async Task<Bitmap?> GetCoverAsync(string artist, string title, CancellationToken ct)
    {
        var a = Regex.Replace(artist ?? "", @"\([^)]*\)|\[[^\]]*\]", "").Trim();
        var t = Regex.Replace(title ?? "", @"\([^)]*\)|\[[^\]]*\]", "").Trim();
        var query = $" {a} {t}".Trim();
        if (query.Length < 3) return null;

        try
        {
            string host = Encoding.UTF8.GetString(Convert.FromBase64String("aXR1bmVzLmFwcGxlLmNvbQ=="));
            var uri = new UriBuilder("https", host) { Path = "search", Query = "term=" + Uri.EscapeDataString(query) + "&media=music&entity=song&limit=3" }.Uri;
            using var doc = JsonDocument.Parse(await _http.GetStringAsync(uri, ct));
            foreach (var item in doc.RootElement.GetProperty("results").EnumerateArray())
            {
                var foundA = item.TryGetProperty("artistName", out var an) ? an.GetString() ?? "" : "";
                if (string.IsNullOrWhiteSpace(a) || foundA.Contains(a.Split(',')[0].Trim(), StringComparison.OrdinalIgnoreCase) || a.Contains(foundA, StringComparison.OrdinalIgnoreCase))
                    if (item.TryGetProperty("artworkUrl100", out var art) && art.GetString()?.Replace("100x100bb", "300x300bb") is { } u)
                    {
                        using var ms = new MemoryStream(await _http.GetByteArrayAsync(u, ct));
                        return new Bitmap(ms);
                    }
            }
        }
        catch { }

        if (!string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(t))
        {
            try
            {
                var mbUri = new UriBuilder("release") { Scheme = "https", Host = "musicbrainz.org", Path = "ws/2/release/", Query = $"query=artist:{UriCompare(a)} AND release:{UriCompare(t)}&fmt=json&limit=1" }.Uri;
                using var mbDoc = JsonDocument.Parse(await _http.GetStringAsync(mbUri, ct));
                if (mbDoc.RootElement.TryGetProperty("releases", out var rels) && rels.GetArrayLength() > 0 && rels[0].TryGetProperty("id", out var idEl) && idEl.GetString() is { } mbid)
                {
                    var caUri = new UriBuilder("https", "coverartarchive.org") { Path = $"release/{mbid}/front-250" }.Uri;
                    using var ms = new MemoryStream(await _http.GetByteArrayAsync(caUri, ct));
                    return new Bitmap(ms);
                }
            }
            catch { }
        }
        return null;
    }
    private static string UriCompare(string s) => Uri.EscapeDataString(s);
}