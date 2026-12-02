using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using RadioDeck.Services.Metadata;

namespace RadioDeck.Services;

public class StreamInfoService
{
    private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = true });
    private readonly string _cachePath = Path.Combine(AppContext.BaseDirectory, "station_sources.json");
    private readonly Dictionary<string, int> _sourceMap;
    private readonly HashSet<string> _detecting = new();
    private readonly ITrackSource[] _sources = [new SwrTrackSource(), new IcyTrackSource(), new StationJsonTrackSource(), new TuneInTrackSource(), new RadioBrowserTrackSource()];

    public StreamInfoService()
    {
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("RadioDeck/1.0");
        _sourceMap = File.Exists(_cachePath) ? JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(_cachePath)) ?? new() : new();
    }

    private void SaveSource(string url, int rank)
    {
        lock (_sourceMap)
        {
            if (_sourceMap.TryGetValue(url, out int cur) && cur == rank) return;
            _sourceMap[url] = rank;
            try { File.WriteAllText(_cachePath, JsonSerializer.Serialize(_sourceMap)); } catch { }
        }
    }

    public async Task<string?> ResolveStationNameAsync(string url, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return null;
        try
        {
            var req = new HttpRequestMessage(HttpMethod.Get, uri);
            req.Headers.TryAddWithoutValidation("Icy-MetaData", "1");
            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            return resp.Headers.FirstOrDefault(h => h.Key.Equals("icy-name", StringComparison.OrdinalIgnoreCase)).Value?.FirstOrDefault()?.Trim();
        }
        catch { return null; }
    }

    public async Task<TrackResult?> FetchCurrentTrackAsync(string url, string? stationName, CancellationToken ct)
    {
        int saved;
        lock (_sourceMap) { _sourceMap.TryGetValue(url, out saved); }
        if (saved == 0)
        {
            lock (_detecting) { if (!_detecting.Add(url)) return null; }
            try
            {
                foreach (var src in _sources)
                {
                    if (ct.IsCancellationRequested) return null;
                    if (await src.FetchAsync(url, stationName, ct) is { } res) { SaveSource(url, src.Rank); return res; }
                }
            }
            finally { lock (_detecting) { _detecting.Remove(url); } }
            return null;
        }
        var ordered = _sources.Where(s => s.Rank >= saved).Concat(_sources.Where(s => s.Rank < saved));
        foreach (var src in ordered)
        {
            if (ct.IsCancellationRequested) return null;
            if (await src.FetchAsync(url, stationName, ct) is { } res) { SaveSource(url, src.Rank); return res; }
        }
        return null;
    }
}
