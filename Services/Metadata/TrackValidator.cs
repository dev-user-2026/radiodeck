using System;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace RadioDeck.Services.Metadata;

public static class TrackValidator
{
    public static string CleanTitle(string raw, string? stationName)
    {
        var s = Regex.Replace(raw, @"\s+", " ").Trim();
        if (!string.IsNullOrWhiteSpace(stationName) && s.StartsWith(stationName + " - ", StringComparison.OrdinalIgnoreCase))
            s = s[(stationName.Length + 3)..].Trim();
        return s;
    }

    public static bool IsRealSongTitle(string? raw, string? stationName)
    {
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var s = CleanTitle(raw, stationName);
        if (s.Length <= 4 || s.StartsWith("***") || s.Equals("mp3", StringComparison.OrdinalIgnoreCase) || s.Equals("aac", StringComparison.OrdinalIgnoreCase) || s.Equals("stream", StringComparison.OrdinalIgnoreCase)) return false;
        if (s.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) || s.EndsWith(".aac", StringComparison.OrdinalIgnoreCase) || s.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase)) return false;
        if (s.Contains("Das Beste", StringComparison.OrdinalIgnoreCase) || s.Contains("Werbung", StringComparison.OrdinalIgnoreCase) || s.Contains("Nachrichten", StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.IsNullOrWhiteSpace(stationName) && Regex.Replace(s, @"[\s\-/]+", "").Equals(Regex.Replace(stationName, @"[\s\-/]+", ""), StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    public static TrackResult? ExtractFromJson(JsonElement el, string? stationName)
    {
        if (el.ValueKind == JsonValueKind.Object)
        {
            string? artist = null, title = null, cover = null;
            foreach (var p in el.EnumerateObject())
            {
                if (p.Value.ValueKind != JsonValueKind.String) continue;
                var n = p.Name.ToLowerInvariant();
                if (n is "artist" or "interpret" or "band") artist = p.Value.GetString();
                else if (n is "title" or "titel" or "song") title = p.Value.GetString();
                else if (n is "cover" or "coverurl" or "image" or "artwork") cover = p.Value.GetString();
            }
            if (!string.IsNullOrWhiteSpace(artist) && !string.IsNullOrWhiteSpace(title))
            {
                var combined = $"{artist.Trim()} - {title.Trim()}";
                if (IsRealSongTitle(combined, stationName)) return new TrackResult(combined, cover);
            }
            foreach (var p in el.EnumerateObject()) if (ExtractFromJson(p.Value, stationName) is { } sub) return sub;
        }
        else if (el.ValueKind == JsonValueKind.Array)
            foreach (var item in el.EnumerateArray()) if (ExtractFromJson(item, stationName) is { } sub) return sub;
        return null;
    }
}
