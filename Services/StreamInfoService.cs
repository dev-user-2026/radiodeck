using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using RadioDeck.Services.Metadata;

namespace RadioDeck.Services;

public class StreamInfoService
{
    private readonly string _mapPath = Path.Combine(AppContext.BaseDirectory, "station_sources.json");
    private readonly Dictionary<string, int> _sourceMap = new();
    private readonly IcyTrackSource _icy = new();
    private readonly ITrackSource[] _pollSources = [new SwrTrackSource(), new StationJsonTrackSource(), new TuneInTrackSource(), new RadioBrowserTrackSource()];
    public event Action<TrackResult>? TrackChanged;

    public StreamInfoService()
    {
        _icy.TrackChanged += t => TrackChanged?.Invoke(t);
        try { if (File.Exists(_mapPath)) foreach (var kv in JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(_mapPath)) ?? []) _sourceMap[kv.Key] = kv.Value; } catch { }
    }

    private void SaveSource(string url, int rank)
    {
        _sourceMap[url] = rank;
        try { File.WriteAllText(_mapPath, JsonSerializer.Serialize(_sourceMap)); } catch { }
    }

    public async Task RunMetadataListenerAsync(string url, string? stationName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        _ = _icy.ListenAsync(url, stationName, ct);
        string lastKey = "";
        while (!ct.IsCancellationRequested)
        {
            var res = await FetchPollTrackAsync(url, stationName, ct);
            if (res != null && res.Title != lastKey) { lastKey = res.Title; TrackChanged?.Invoke(res); }
            try { await Task.Delay(3500, ct); } catch { break; }
        }
    }

    public async Task<TrackResult?> FetchCurrentTrackAsync(string url, string? stationName, CancellationToken ct) => await FetchPollTrackAsync(url, stationName, ct);

    private async Task<TrackResult?> FetchPollTrackAsync(string url, string? stationName, CancellationToken ct)
    {
        if (_sourceMap.TryGetValue(url, out var saved) && saved > 0 && _pollSources.FirstOrDefault(s => s.Rank == saved) is { } best)
            return await best.FetchAsync(url, stationName, ct);

        foreach (var src in _pollSources.OrderBy(s => s.Rank))
        {
            if (ct.IsCancellationRequested) return null;
            var res = await src.FetchAsync(url, stationName, ct);
            if (res != null && !res.IsBreak) { SaveSource(url, src.Rank); return res; }
        }
        return null;
    }

    public async Task<string?> ResolveStationNameAsync(string url)
    {
        try
        {
            using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(4) };
            using var req = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get, url);
            using var resp = await http.SendAsync(req, System.Net.Http.HttpCompletionOption.ResponseHeadersRead);
            if (resp.Headers.TryGetValues("icy-name", out var v)) { var n = string.Join("", v).Trim(); if (!string.IsNullOrWhiteSpace(n)) return n; }
        }
        catch { }
        return null;
    }
}
