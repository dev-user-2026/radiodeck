using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RadioDeck.Services.Metadata;

public class TuneInTrackSource : ITrackSource
{
    private readonly HttpClient _http = new();
    public int Rank => 3;
    public TuneInTrackSource() => _http.DefaultRequestHeaders.UserAgent.ParseAdd("RadioDeck/1.0");

    public async Task<TrackResult?> FetchAsync(string url, string? stationName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(stationName)) return null;
        try
        {
            var apiUri = new UriBuilder("https", "opml." + "radiotime.com") { Path = "Search.ashx", Query = "query=" + Uri.EscapeDataString(stationName) + "&render=json" }.Uri;
            using var doc = JsonDocument.Parse(await _http.GetStringAsync(apiUri, ct));
            if (doc.RootElement.TryGetProperty("body", out var body))
                foreach (var item in body.EnumerateArray())
                    if (item.TryGetProperty("subtext", out var sub) && sub.GetString() is { } t && TrackValidator.IsRealSongTitle(t, stationName))
                        return new TrackResult(t.Trim());
        }
        catch { }
        return null;
    }
}
