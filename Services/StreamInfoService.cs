using System;
using System.IO;
using System.Linq;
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

    public async Task<string?> FetchCurrentTrackAsync(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return null;
        try
        {
            using var resp = await GetIcyAsync(uri);
            var hVal = resp.Headers.FirstOrDefault(h => h.Key.Equals("icy-metaint", StringComparison.OrdinalIgnoreCase)).Value?.FirstOrDefault();
            if (!int.TryParse(hVal, out int metaInt) || metaInt <= 0) return null;
            await using var stream = await resp.Content.ReadAsStreamAsync();
            var skip = new byte[Math.Min(metaInt, 8192)];
            for (int block = 0; block < 3; block++)
            {
                int rem = metaInt;
                while (rem > 0) { int r = await stream.ReadAsync(skip.AsMemory(0, Math.Min(rem, skip.Length))); if (r <= 0) return null; rem -= r; }
                int lenByte = stream.ReadByte();
                if (lenByte == -1) return null;
                if (lenByte == 0) continue;
                var metaBuf = new byte[lenByte * 16];
                int off = 0;
                while (off < metaBuf.Length) { int r = await stream.ReadAsync(metaBuf.AsMemory(off, metaBuf.Length - off)); if (r <= 0) break; off += r; }
                var text = Encoding.UTF8.GetString(metaBuf, 0, off);
                if (text.Contains('\uFFFD')) text = Encoding.Latin1.GetString(metaBuf, 0, off);
                var m = Regex.Match(text, "StreamTitle='(.*?)';");
                if (m.Success && !string.IsNullOrWhiteSpace(m.Groups[1].Value)) return m.Groups[1].Value.Trim();
            }
        }
        catch { }
        return null;
    }
}