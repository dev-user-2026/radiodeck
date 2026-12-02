using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace RadioDeck.Services;

public class StreamInfoService
{
    private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = true }) { Timeout = TimeSpan.FromSeconds(4) };

    private async Task<HttpResponseMessage> GetIcyAsync(Uri uri)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, uri);
        req.Headers.TryAddWithoutValidation("Icy-MetaData", "1");
        req.Headers.TryAddWithoutValidation("User-Agent", "VLC/3.0.20 LibVLC/3.0.20");
        return await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead);
    }

    public async Task<string?> ResolveStationNameAsync(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return null;
        try { using var resp = await GetIcyAsync(uri); return resp.Headers.FirstOrDefault(h => h.Key.Equals("icy-name", StringComparison.OrdinalIgnoreCase)).Value?.FirstOrDefault()?.Trim(); }
        catch { return null; }
    }

    public async Task<string?> FetchCurrentTrackAsync(string url, string? stationName = null)
    {
        var webTask = FetchWebFallbackAsync(url, stationName);
        if (Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            try
            {
                using var resp = await GetIcyAsync(uri);
                var hVal = resp.Headers.FirstOrDefault(h => h.Key.Equals("icy-metaint", StringComparison.OrdinalIgnoreCase)).Value?.FirstOrDefault();
                if (int.TryParse(hVal, out int metaInt) && metaInt > 0)
                {
                    await using var stream = await resp.Content.ReadAsStreamAsync();
                    var skip = new byte[Math.Min(metaInt, 8192)];
                    int rem = metaInt;
                    while (rem > 0) { int r = await stream.ReadAsync(skip.AsMemory(0, Math.Min(rem, skip.Length))); if (r <= 0) break; rem -= r; }
                    int lenByte = stream.ReadByte();
                    if (lenByte > 0)
                    {
                        var metaBuf = new byte[lenByte * 16];
                        int off = 0;
                        while (off < metaBuf.Length) { int r = await stream.ReadAsync(metaBuf.AsMemory(off, metaBuf.Length - off)); if (r <= 0) break; off += r; }
                        var text = Encoding.UTF8.GetString(metaBuf, 0, off);
                        if (text.Contains('\uFFFD')) text = Encoding.Latin1.GetString(metaBuf, 0, off);
                        var m = Regex.Match(text, "StreamTitle='(.*?)';");
                        if (m.Success && !string.IsNullOrWhiteSpace(m.Groups[1].Value))
                        {
                            var st = m.Groups[1].Value.Trim();
                            if (stationName == null || !st.Equals(stationName, StringComparison.OrdinalIgnoreCase)) return st;
                        }
                    }
                }
            }
            catch { }
        }
        return await webTask;
    }

    private async Task<string?> FetchWebFallbackAsync(string url, string? stationName)
    {
        try
        {
            string key = $"{stationName} {url}".ToLowerInvariant();
            string slug = Regex.Replace((stationName ?? "").ToLowerInvariant(), @"[^a-z0-9]", "");
            if (key.Contains("oldie")) slug = "oldieantenne";
            if (slug.Length >= 4)
            {
                var orbBase = Encoding.UTF8.GetString(Convert.FromBase64String("aHR0cHM6Ly9vbmxpbmVyYWRpb2JveC5jb20vZGUv"));
                var req = new HttpRequestMessage(HttpMethod.Get, $"{orbBase}{slug}/?_={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}");
                req.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0");
                req.Headers.TryAddWithoutValidation("Cache-Control", "no-cache, no-store");
                var html = await (await _http.SendAsync(req)).Content.ReadAsStringAsync();
                var live = Regex.Match(html, @"class=""(?:station-title|player__title|live-title|track_history_item)""[^>]*>(.*?)</", RegexOptions.IgnoreCase);
                if (live.Success)
                {
                    var t = WebUtility.HtmlDecode(Regex.Replace(live.Groups[1].Value, "<[^>]+>", " ")).Trim();
                    t = Regex.Replace(t, @"\s+", " ");
                    if (t.Length > 4 && t.Contains('-')) return t;
                }
            }
        }
        catch { }
        return null;
    }
}