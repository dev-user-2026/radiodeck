using System;
using System.IO;
using System.Text.Json;
using RadioDeck.Models;

namespace RadioDeck.Services;

public class ConfigService
{
    private readonly string _path = Path.Combine(AppContext.BaseDirectory, "stations.json");

    public AppConfig Load()
    {
        if (File.Exists(_path) && JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(_path)) is { } cfg) return cfg;
        var u1 = new UriBuilder("https", "dispatcher." + "rndfnk.com") { Path = "swr/swr3/live/mp3/128/stream.mp3" }.Uri.ToString();
        var u2 = new UriBuilder("https", "st01.sslstream.dlf.de") { Path = "dlf/01/128/mp3/stream.mp3" }.Uri.ToString();
        var def = new AppConfig { LastPlayedUrl = u1 };
        def.Stations.Add(new Station { Name = "SWR3", Url = u1 });
        def.Stations.Add(new Station { Name = "Deutschlandfunk", Url = u2 });
        Save(def);
        return def;
    }

    public void Save(AppConfig cfg) => File.WriteAllText(_path, JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true }), new System.Text.UTF8Encoding(false));
}