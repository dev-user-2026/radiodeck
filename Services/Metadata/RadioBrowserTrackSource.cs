using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RadioDeck.Services.Metadata;

public class RadioBrowserTrackSource : ITrackSource
{
    private readonly HttpClient _http = new();
    public int Rank => 4;
    public RadioBrowserTrackSource() => _http.DefaultRequestHeaders.UserAgent.ParseAdd("RadioDeck/1.0");

    public async Task<TrackResult?> FetchAsync(string url, string? stationName, CancellationToken ct)
    {
        try
        {
            var apiUri = new UriBuilder("https", "de1.api.radio-browser.info") { Path = "json/stations/byurl", Query = "url=" + Uri.EscapeDataString(url) }.Uri;
            using var doc = JsonDocument.Parse(await _http.GetStringAsync(apiUri, ct));
            if (doc.RootElement.GetArrayLength() > 0) return TrackValidator.ExtractFromJson(doc.RootElement[0], stationName);
        }
        catch { }
        return null;
    }
}
