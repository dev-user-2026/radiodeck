using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RadioDeck.Services.Metadata;

public class StationJsonTrackSource : ITrackSource
{
    private readonly HttpClient _http = new();
    private readonly Dictionary<string, string?> _homepageCache = new();
    public int Rank => 2;
    public StationJsonTrackSource() => _http.DefaultRequestHeaders.UserAgent.ParseAdd("RadioDeck/1.0");

    public async Task<TrackResult?> FetchAsync(string url, string? stationName, CancellationToken ct)
    {
        try
        {
            if (!_homepageCache.TryGetValue(url, out var home))
            {
                var rb = $"https://radio-browser.info{Uri.EscapeDataString(url)}";
                using var rbDoc = JsonDocument.Parse(await _http.GetStringAsync(rb, ct));
                home = rbDoc.RootElement.GetArrayLength() > 0 && rbDoc.RootElement[0].TryGetProperty("homepage", out var hp) ? hp.GetString()?.TrimEnd('/') : null;
                _homepageCache[url] = home;
            }
            var roots = new List<string>();
            if (!string.IsNullOrWhiteSpace(home) && Uri.TryCreate(home, UriKind.Absolute, out var hUri)) roots.Add($"{hUri.Scheme}://{hUri.Host}");
            if (Uri.TryCreate(url, UriKind.Absolute, out var sUri) && sUri.Host.Split('.') is { Length: >= 2 } hp2)
            {
                roots.Add($"https://www.{hp2[^2]}.{hp2[^1]}");
                foreach (var seg in sUri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries))
                    if (seg.Length >= 3 && !seg.Contains('.')) roots.Add($"https://www.{seg.ToLowerInvariant()}.{hp2[^1]}");
            }
            foreach (var rootUrl in roots.Distinct())
                foreach (var path in new[] { "/api/metadata", "/api/nowplaying", "/api/onair", "/onair.json", "/ext/nowplaying.json", "/api/v1/nowplaying" })
                {
                    if (ct.IsCancellationRequested) return null;
                    try
                    {
                        using var doc = JsonDocument.Parse(await _http.GetStringAsync(rootUrl + path, ct));
                        if (TrackValidator.ExtractFromJson(doc.RootElement, stationName) is { } res) return res;
                    }
                    catch { }
                }
        }
        catch { }
        return null;
    }
}
