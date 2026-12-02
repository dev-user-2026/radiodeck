using System;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace RadioDeck.Services.Metadata;

public class IcyTrackSource : ITrackSource
{
    private readonly HttpClient _http;
    public int Rank => 2;
    public event Action<TrackResult>? TrackChanged;

    public IcyTrackSource()
    {
        _http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = Timeout.InfiniteTimeSpan };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("VLC/3.0.20");
    }

    public async Task<TrackResult?> FetchAsync(string url, string? stationName, CancellationToken ct) => null;

    public async Task<bool> ListenAsync(string url, string? stationName, CancellationToken ct)
    {
        try
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var current)) return false;
            HttpResponseMessage? resp = null;
            for (int hop = 0; hop < 5; hop++)
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, current);
                req.Headers.Add("Icy-MetaData", "1");
                resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
                if ((int)resp.StatusCode is >= 300 and < 400 && resp.Headers.Location is { } loc)
                {
                    current = loc.IsAbsoluteUri ? loc : new Uri(current, loc);
                    resp.Dispose();
                    continue;
                }
                break;
            }
            if (resp == null || !resp.Headers.TryGetValues("icy-metaint", out var vals)) { resp?.Dispose(); return false; }
            using (resp)
            {
                int metaInt = int.Parse(string.Join("", vals));
                await using var stream = await resp.Content.ReadAsStreamAsync(ct);
                var buf = new byte[metaInt];
                string lastKey = "";
                while (!ct.IsCancellationRequested)
                {
                    int off = 0;
                    while (off < metaInt)
                    {
                        int r = await stream.ReadAsync(buf.AsMemory(off, metaInt - off), ct);
                        if (r <= 0) return true;
                        off += r;
                    }
                    int len = stream.ReadByte() * 16;
                    if (len <= 0) continue;
                    var mb = new byte[len];
                    int moff = 0;
                    while (moff < len)
                    {
                        int r = await stream.ReadAsync(mb.AsMemory(moff, len - moff), ct);
                        if (r <= 0) break;
                        moff += r;
                    }
                    var raw = Encoding.UTF8.GetString(mb).TrimEnd('\0');
                    if (raw.Contains("AdCreativeId=", StringComparison.OrdinalIgnoreCase)) continue;
                    var m = Regex.Match(raw, "StreamTitle='(.*?)';");
                    if (!m.Success) continue;
                    var title = m.Groups[1].Value.Trim();
                    if (title.StartsWith("***") && !title.Contains("Einfach gute Musik", StringComparison.OrdinalIgnoreCase))
                    {
                        if (lastKey != "BREAK") { lastKey = "BREAK"; TrackChanged?.Invoke(new TrackResult("", IsBreak: true)); }
                        continue;
                    }
                    if (!TrackValidator.IsRealSongTitle(title, stationName)) continue;
                    var clean = TrackValidator.CleanTitle(title, stationName);
                    if (!string.IsNullOrWhiteSpace(clean) && clean != lastKey)
                    {
                        lastKey = clean;
                        TrackChanged?.Invoke(new TrackResult(clean));
                    }
                }
            }
            return true;
        }
        catch { return false; }
    }
}
