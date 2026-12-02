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
    private readonly HttpClient _http;

    public StreamInfoService()
    {
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        _http.DefaultRequestHeaders.Add("Icy-MetaData", "1");
    }

    public async Task<string?> ResolveStationNameAsync(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return null;
        try
        {
            using var resp = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead);
            if (resp.Headers.TryGetValues("icy-name", out var vals) && vals.FirstOrDefault()?.Trim() is { Length: > 0 } name) return name;
        }
        catch { }
        return null;
    }

    public async Task<string?> FetchCurrentTrackAsync(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return null;
        try
        {
            using var resp = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead);
            if (!resp.Headers.TryGetValues("icy-metaint", out var mVals) || !int.TryParse(mVals.FirstOrDefault(), out int metaInt) || metaInt <= 0) return null;
            await using var stream = await resp.Content.ReadAsStreamAsync();
            var skip = new byte[Math.Min(metaInt, 8192)];
            int rem = metaInt;
            while (rem > 0) { int r = await stream.ReadAsync(skip.AsMemory(0, Math.Min(rem, skip.Length))); if (r <= 0) return null; rem -= r; }
            int lenByte = stream.ReadByte();
            if (lenByte <= 0) return null;
            var metaBuf = new byte[lenByte * 16];
            int off = 0;
            while (off < metaBuf.Length) { int r = await stream.ReadAsync(metaBuf.AsMemory(off, metaBuf.Length - off)); if (r <= 0) break; off += r; }
            var text = Encoding.UTF8.GetString(metaBuf, 0, off);
            var m = Regex.Match(text, "StreamTitle='(.*?)';");
            return m.Success && !string.IsNullOrWhiteSpace(m.Groups[1].Value) ? m.Groups[1].Value.Trim() : null;
        }
        catch { return null; }
    }
}