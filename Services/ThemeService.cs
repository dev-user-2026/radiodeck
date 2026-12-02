using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using RadioDeck.Models;

namespace RadioDeck.Services;

public static class ThemeService
{
    public static void ApplyTheme(AppColorTheme theme)
    {
        if (Application.Current is null) return;
        bool isLight = theme is AppColorTheme.AmberLight or AppColorTheme.IceLight or AppColorTheme.MonoLight;
        Application.Current.RequestedThemeVariant = isLight ? ThemeVariant.Light : ThemeVariant.Dark;

        var res = Application.Current.Resources;
        res["WindowBgBrush"] = new SolidColorBrush(Color.Parse(isLight ? "#F3F4F6" : "#141416"));
        res["CardBgBrush"] = new SolidColorBrush(Color.Parse(isLight ? "#FFFFFF" : "#1E1E22"));
        res["TitleBarBgBrush"] = new SolidColorBrush(Color.Parse(isLight ? "#E5E7EB" : "#18181A"));
        res["BorderSubtleBrush"] = new SolidColorBrush(Color.Parse(isLight ? "#D1D5DB" : "#333338"));
        res["TextPrimaryBrush"] = new SolidColorBrush(Color.Parse(isLight ? "#111827" : "#F3F4F6"));
        res["TextSecondaryBrush"] = new SolidColorBrush(Color.Parse(isLight ? "#6B7280" : "#9CA3AF"));

        string accent = theme switch
        {
            AppColorTheme.AmberDark or AppColorTheme.AmberLight => "#F59E0B",
            AppColorTheme.IceDark or AppColorTheme.IceLight => "#38BDF8",
            _ => isLight ? "#374151" : "#D1D5DB"
        };
        res["AccentBrush"] = new SolidColorBrush(Color.Parse(accent));
    }
}