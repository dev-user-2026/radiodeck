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
    private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = true }) { Timeout = TimeSpan.FromSeconds(6) };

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
                    for (int block = 0; block < 2; block++)
                    {
                        int rem = metaInt;
                        while (rem > 0) { int r = await stream.ReadAsync(skip.AsMemory(0, Math.Min(rem, skip.Length))); if (r <= 0) break; rem -= r; }
                        int lenByte = stream.ReadByte();
                        if (lenByte <= 0) continue;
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
        return await FetchWebFallbackAsync(url, stationName);
    }

    private async Task<string?> FetchWebFallbackAsync(string url, string? stationName)
    {
        try
        {
            string key = $"{stationName} {url}".ToLowerInvariant();
            string host = key.Contains("oldie") ? "www.oldie-" + "antenne.de" : (key.Contains("antenne") ? "www." + "antenne.de" : "");
            if (host.Length == 0 && Uri.TryCreate(url, UriKind.Absolute, out var u))
            {
                var parts = u.Host.Split('.');
                if (parts.Length >= 2) host = "www." + parts[^2] + "." + parts[^1];
            }
            if (host.Length == 0) return null;
            var html = await _http.GetStringAsync(new UriBuilder("https", host).Uri);
            var m = Regex.Match(html, @"(?:Aktueller Titel|Gerade l(?:ä|&auml;)uft|On Air)[:\s<>/a-zA-Z0-9=""'-]*?([A-Za-z0-9ÄÖÜäöüß&'.,!?() ]{3,45}\s-\s[A-Za-z0-9ÄÖÜäöüß&'.,!?() ]{3,45})");
            if (m.Success) return WebUtility.HtmlDecode(Regex.Replace(m.Groups[1].Value, "<[^>]+>", "").Trim());
        }
        catch { }
        return null;
    }
}