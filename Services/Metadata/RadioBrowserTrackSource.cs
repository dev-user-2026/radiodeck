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
            var api = $"https://radio-browser.info{Uri.EscapeDataString(url)}";
            using var doc = JsonDocument.Parse(await _http.GetStringAsync(api, ct));
            if (doc.RootElement.GetArrayLength() > 0) return TrackValidator.ExtractFromJson(doc.RootElement[0], stationName);
        }
        catch { }
        return null;
    }
}
