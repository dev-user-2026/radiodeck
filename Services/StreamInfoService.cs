using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace RadioDeck.Services;

public class StreamInfoService
{
    private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = true });
    private readonly string _cachePath = Path.Combine(AppContext.BaseDirectory, "station_sources.json");
    private readonly Dictionary<string, int> _sourceMap;
    private readonly HashSet<string> _noIcy = new();

    public StreamInfoService()
    {
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("RadioDeck/1.0");
        _sourceMap = File.Exists(_cachePath) ? JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(_cachePath)) ?? new() : new();
    }

    private void SaveSource(string url, int rank)
    {
        if (_sourceMap.TryGetValue(url, out int cur) && cur == rank) return;
        _sourceMap[url] = rank;
        try { File.WriteAllText(_cachePath, JsonSerializer.Serialize(_sourceMap)); } catch { }
    }

    private async Task<HttpResponseMessage> GetIcyAsync(Uri uri, CancellationToken ct)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, uri);
        req.Headers.TryAddWithoutValidation("Icy-MetaData", "1");
        req.Headers.TryAddWithoutValidation("User-Agent", "VLC/3.0.20 LibVLC/3.0.20");
        return await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
    }

    public async Task<string?> ResolveStationNameAsync(string url, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return null;
        try { using var resp = await GetIcyAsync(uri, ct); return resp.Headers.FirstOrDefault(h => h.Key.Equals("icy-name", StringComparison.OrdinalIgnoreCase)).Value?.FirstOrDefault()?.Trim(); }
        catch { return null; }
    }

    public async Task<string?> FetchCurrentTrackAsync(string url, string? stationName, CancellationToken ct)
    {
        int start = 1; int saved = _sourceMap.TryGetValue(url, out int s) ? s : 2;
        foreach (int rank in (_noIcy.Contains(url) ? new[] { saved, 2, 3, 4 }.Where(x => x > 1) : new[] { 1, saved, 2, 3, 4 }).Distinct())
        {
            if (ct.IsCancellationRequested) return null;
            string? res = rank switch
            {
                1 => await TryIcyAsync(url, stationName, ct),
                2 => await TrySenderJsonAsync(url, stationName, ct),
                3 => await TryTuneInJsonAsync(stationName, ct),
                _ => await TryRadioBrowserJsonAsync(url, ct)
            };
            if (!string.IsNullOrWhiteSpace(res)) { SaveSource(url, rank); return res; } if (rank == 1) _noIcy.Add(url);
        }
        return null;
    }

    private async Task<string?> TryIcyAsync(string url, string? stationName, CancellationToken ct)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return null;
        try
        {
            using var resp = await GetIcyAsync(uri, ct);
            var hVal = resp.Headers.FirstOrDefault(h => h.Key.Equals("icy-metaint", StringComparison.OrdinalIgnoreCase)).Value?.FirstOrDefault();
            if (!int.TryParse(hVal, out int metaInt) || metaInt <= 0) return null;
            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            var skip = new byte[Math.Min(metaInt, 8192)];
            for (int rem = metaInt; rem > 0;) { int r = await stream.ReadAsync(skip.AsMemory(0, Math.Min(rem, skip.Length)), ct); if (r <= 0) return null; rem -= r; }
            int lenByte = stream.ReadByte();
            if (lenByte <= 0) return null;
            var metaBuf = new byte[lenByte * 16];
            for (int off = 0; off < metaBuf.Length;) { int r = await stream.ReadAsync(metaBuf.AsMemory(off, metaBuf.Length - off), ct); if (r <= 0) break; off += r; }
            var text = Encoding.UTF8.GetString(metaBuf);
            if (text.Contains('\uFFFD')) text = Encoding.Latin1.GetString(metaBuf);
            var m = Regex.Match(text, "StreamTitle='(.*?)';");
            var st = m.Success ? m.Groups[1].Value.Trim() : null;
            return !string.IsNullOrWhiteSpace(st) && (stationName == null || !st.Equals(stationName, StringComparison.OrdinalIgnoreCase)) ? st : null;
        }
        catch { return null; }
    }

    private async Task<string?> TrySenderJsonAsync(string url, string? stationName, CancellationToken ct)
    {
        try
        {
            string key = $"{stationName} {url}".ToLowerInvariant();
            string? api = key.Contains("oldie") ? "https://oldie-antenne.de"
                        : key.Contains("rockantenne") || key.Contains("rock antenne") ? "https://rockantenne.de"
                        : key.Contains("antenne") ? "https://antenne.de" : null;
            if (api == null) return null;
            using var doc = JsonDocument.Parse(await _http.GetStringAsync(api, ct));
            return FindTrackInJson(doc.RootElement, stationName);
        }
        catch { return null; }
    }

    private async Task<string?> TryTuneInJsonAsync(string? stationName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(stationName)) return null;
        try
        {
            var api = $"https://radiotime.com{Uri.EscapeDataString(stationName)}&render=json";
            using var doc = JsonDocument.Parse(await _http.GetStringAsync(api, ct));
            if (doc.RootElement.TryGetProperty("body", out var body))
                foreach (var item in body.EnumerateArray())
                    if (item.TryGetProperty("subtext", out var sub) && sub.GetString() is { Length: > 4 } t && t.Contains('-'))
                        return t.Trim();
        }
        catch { }
        return null;
    }

    private async Task<string?> TryRadioBrowserJsonAsync(string url, CancellationToken ct)
    {
        try
        {
            var api = $"https://radio-browser.info{Uri.EscapeDataString(url)}";
            using var doc = JsonDocument.Parse(await _http.GetStringAsync(api, ct));
            if (doc.RootElement.GetArrayLength() > 0 && doc.RootElement[0].TryGetProperty("lastcheckok", out _))
                return FindTrackInJson(doc.RootElement[0], null);
        }
        catch { }
        return null;
    }

    private static string? FindTrackInJson(JsonElement el, string? stationName = null)
    {
        if (el.ValueKind == JsonValueKind.Object)
        {
            string? artist = null, title = null;
            foreach (var p in el.EnumerateObject())
            {
                if (p.Name.Equals("artist", StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == JsonValueKind.String) artist = p.Value.GetString();
                if (p.Name.Equals("title", StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == JsonValueKind.String) title = p.Value.GetString();
            }
            if (!string.IsNullOrWhiteSpace(artist) && !string.IsNullOrWhiteSpace(title)) { if (stationName == null || !el.ToString().Contains("channel", StringComparison.OrdinalIgnoreCase) || stationName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length > 3 && !w.Equals("oldie", StringComparison.OrdinalIgnoreCase) && !w.Equals("antenne", StringComparison.OrdinalIgnoreCase)).All(w => el.ToString().Contains(w, StringComparison.OrdinalIgnoreCase))) return $"{artist.Trim()} - {title.Trim()}"; }
            foreach (var p in el.EnumerateObject()) if (FindTrackInJson(p.Value) is { } sub) return sub;
        }
        else if (el.ValueKind == JsonValueKind.Array)
            foreach (var item in el.EnumerateArray()) if (FindTrackInJson(item) is { } sub) return sub;
        return null;
    }
}
