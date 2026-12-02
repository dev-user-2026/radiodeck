using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace RadioDeck.Services;

public class StreamInfoService
{
    private readonly HttpClient _http;

    public StreamInfoService()
    {
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
        _http.DefaultRequestHeaders.Add("Icy-MetaData", "1");
    }

    public async Task<string?> ResolveStationNameAsync(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
            return null;

        try
        {
            using var resp = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead);
            if (resp.Headers.TryGetValues("icy-name", out var vals))
            {
                var name = vals.FirstOrDefault()?.Trim();
                if (!string.IsNullOrWhiteSpace(name))
                    return name;
            }
        }
        catch { }
        return null;
    }
}