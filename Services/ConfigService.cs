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
        if (File.Exists(_path))
        {
            var cfg = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(_path));
            if (cfg != null) return cfg;
        }

        var def = new AppConfig();
        def.Stations.Add(new Station { Name = "SWR3", Url = "https://swr.de" });
        def.Stations.Add(new Station { Name = "Deutschlandfunk", Url = "https://dlf.de" });
        def.LastPlayedUrl = def.Stations[0].Url;
        Save(def);
        return def;
    }

    public void Save(AppConfig cfg)
    {
        var json = JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(_path, json, new System.Text.UTF8Encoding(false));
    }
}