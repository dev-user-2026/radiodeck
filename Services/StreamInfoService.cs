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
    private readonly ITrackSource[] _sources = [new IcyTrackSource(), new SwrTrackSource(), new StationJsonTrackSource(), new TuneInTrackSource(), new RadioBrowserTrackSource()];
    private string _detectingUrl = "";

    public StreamInfoService()
    {
        try { if (File.Exists(_mapPath)) foreach (var kv in JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(_mapPath)) ?? []) _sourceMap[kv.Key] = kv.Value; } catch { }
    }

    private void SaveSource(string url, int rank)
    {
        _sourceMap[url] = rank;
        try { File.WriteAllText(_mapPath, JsonSerializer.Serialize(_sourceMap)); } catch { }
    }

    public async Task<TrackResult?> FetchCurrentTrackAsync(string url, string? stationName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var icy = await _sources[0].FetchAsync(url, stationName, ct);
        if (icy != null) return icy;

        if (_sourceMap.TryGetValue(url, out var saved) && saved > 0 && _sources.FirstOrDefault(s => s.Rank == saved) is { } best)
            return await best.FetchAsync(url, stationName, ct);

        if (_detectingUrl == url) return null;
        _detectingUrl = url;
        try
        {
            foreach (var src in _sources.Where(s => s.Rank != 2).OrderBy(s => s.Rank))
            {
                if (ct.IsCancellationRequested) return null;
                var res = await src.FetchAsync(url, stationName, ct);
                if (res != null && !res.IsBreak) { SaveSource(url, src.Rank); return res; }
            }
        }
        finally { _detectingUrl = ""; }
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