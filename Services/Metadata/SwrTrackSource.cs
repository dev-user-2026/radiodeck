using System;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace RadioDeck.Services.Metadata;

public class SwrTrackSource : ITrackSource
{
    private readonly HttpClient _http = new();
    public int Rank => 1;
    public SwrTrackSource() => _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");

    public async Task<TrackResult?> FetchAsync(string url, string? stationName, CancellationToken ct)
    {
        if (!$"{stationName} {url}".Contains("swr3", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            var ub = new UriBuilder("https", "www.swr3.de") { Path = "playlisten/index.html", Query = "t=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
            var html = await _http.GetStringAsync(ub.Uri, ct);
            var txt = WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(html, "<[^>]+>", " "), @"\s+", " "));
            var m = Regex.Match(txt, @"(\d{2}\.\d{2}\.\d{4}\s+\d{2}:\d{2})\s+Titel\s+(.+?)\s+Interpret\s+(.+?)\s+(?:Credits|Komponiert)");
            return m.Success ? new TrackResult($"{m.Groups[3].Value.Trim()} - {m.Groups[2].Value.Trim()}") : null;
        }
        catch { return null; }
    }
}
