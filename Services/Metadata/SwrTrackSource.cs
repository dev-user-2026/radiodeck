using System;
using System.Globalization;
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
        var key = $"{stationName} {url}".ToLowerInvariant();
        if (!key.Contains("swr3")) return null;
        try
        {
            var uri = new UriBuilder("https", "www.swr3.de") { Path = "playlisten/index.html" }.Uri;
            var html = await _http.GetStringAsync(uri, ct);
            var txt = Regex.Replace(Regex.Replace(html, "<[^>]+>", " "), @"\s+", " ");
            var m = Regex.Match(txt, @"(\d{2}\.\d{2}\.\d{4}\s+\d{2}:\d{2})\s+Titel\s+(.+?)\s+Interpret\s+(.+?)\s+(?:Credits|Komponiert)");
            if (!m.Success) return null;
            if (DateTime.TryParseExact(m.Groups[1].Value, "dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var ts))
                if ((DateTime.Now - ts).TotalMinutes > 7) return null;
            var full = $"{m.Groups[3].Value.Trim()} - {m.Groups[2].Value.Trim()}";
            return TrackValidator.IsRealSongTitle(full, stationName) ? new TrackResult(full) : null;
        }
        catch { return null; }
    }
}
