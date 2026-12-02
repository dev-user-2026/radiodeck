using System.Collections.Generic;

namespace RadioDeck.Models;

public enum AppColorTheme
{
    AmberDark,
    AmberLight,
    IceDark,
    IceLight,
    MonoDark,
    MonoLight
}

public class Station
{
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public float AdThreshold { get; set; } = 0.28f;
}

public class AppConfig
{
    public string? LastPlayedUrl { get; set; }
    public int Volume { get; set; } = 80;
    public bool AutoAdDucking { get; set; } = true;
    public AppColorTheme Theme { get; set; } = AppColorTheme.AmberDark;
    public List<Station> Stations { get; set; } = new();
}