using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace RadioDeck.Services.Metadata;

public class IcyTrackSource : ITrackSource
{
    private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = false });
    public int Rank => 1;

    public async Task<TrackResult?> FetchAsync(string url, string? stationName, CancellationToken ct)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return null;
        HttpResponseMessage? resp = null;
        try
        {
            for (int hop = 0; hop < 4; hop++)
            {
                var req = new HttpRequestMessage(HttpMethod.Get, uri);
                req.Headers.TryAddWithoutValidation("Icy-MetaData", "1");
                req.Headers.TryAddWithoutValidation("User-Agent", "VLC/3.0.20 LibVLC/3.0.20");
                resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
                if ((int)resp.StatusCode is >= 300 and < 400 && resp.Headers.Location is { } loc)
                {
                    uri = loc.IsAbsoluteUri ? loc : new Uri(uri, loc);
                    resp.Dispose(); resp = null; continue;
                }
                break;
            }
            if (resp == null) return null;
            var hVal = resp.Headers.FirstOrDefault(h => h.Key.Equals("icy-metaint", StringComparison.OrdinalIgnoreCase)).Value?.FirstOrDefault();
            if (!int.TryParse(hVal, out int metaInt) || metaInt <= 0) return null;
            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            var skip = new byte[Math.Min(metaInt, 8192)];
            for (int block = 0; block < 4; block++)
            {
                for (int rem = metaInt; rem > 0;) { int r = await stream.ReadAsync(skip.AsMemory(0, Math.Min(rem, skip.Length)), ct); if (r <= 0) return null; rem -= r; }
                int lenByte = stream.ReadByte();
                if (lenByte < 0) return null;
                if (lenByte == 0) continue;
                var metaBuf = new byte[lenByte * 16];
                for (int off = 0; off < metaBuf.Length;) { int r = await stream.ReadAsync(metaBuf.AsMemory(off, metaBuf.Length - off), ct); if (r <= 0) break; off += r; }
                var text = Encoding.UTF8.GetString(metaBuf);
                if (text.Contains('\uFFFD')) text = Encoding.Latin1.GetString(metaBuf);
                var m = Regex.Match(text, "StreamTitle='(.*?)';");
                var st = m.Success ? m.Groups[1].Value.Trim() : null;
                if (TrackValidator.IsRealSongTitle(st, stationName)) return new TrackResult(st!);
            }
        }
        catch { }
        finally { resp?.Dispose(); }
        return null;
    }
}
