using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Avalonia.Threading;
using RadioDeck.ViewModels;
using RadioDeck.Views;

namespace RadioDeck;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var winIcon = new WindowIcon(AssetLoader.Open(new Uri("avares://RadioDeck/Assets/radiodeck.png")));
            if (TrayIcon.GetIcons(this) is { } icons) foreach (var ic in icons) { ic.Icon = winIcon; ic.IsVisible = false; }
            desktop.MainWindow = new MainWindow { DataContext = new MainViewModel(), Icon = winIcon };
            desktop.ShutdownRequested += (_, _) => SetTrayVisible(false);
            Task.Run(() => { while (Program.ActivateEvent?.WaitOne() == true) Dispatcher.UIThread.Post(ShowMain); });
        }
        base.OnFrameworkInitializationCompleted();
    }

    public static void SetTrayVisible(bool visible)
    {
        if (Current is { } app && TrayIcon.GetIcons(app) is { } icons)
            foreach (var ic in icons) ic.IsVisible = visible;
    }

    private void OnTrayClicked(object? sender, EventArgs e) => ShowMain();
    private void OnExitClick(object? sender, EventArgs e)
    {
        SetTrayVisible(false);
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: MainWindow w })
            (w.DataContext as MainViewModel)?.Dispose();
        Environment.Exit(0);
    }

    public void ShowMain()
    {
        SetTrayVisible(false);
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } w })
        {
            w.Show(); w.WindowState = WindowState.Normal; w.Activate();
        }
    }
}