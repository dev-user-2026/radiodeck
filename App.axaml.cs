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
            if (TrayIcon.GetIcons(this) is { } trayIcons) foreach (var ic in trayIcons) ic.Icon = winIcon;
            desktop.MainWindow = new MainWindow { DataContext = new MainViewModel(), Icon = winIcon };
            Task.Run(() => { while (Program.ActivateEvent?.WaitOne() == true) Dispatcher.UIThread.Post(ShowMain); });
        }
        base.OnFrameworkInitializationCompleted();
    }

    private void OnTrayClicked(object? sender, EventArgs e) => ShowMain();
    private void OnShowClick(object? sender, EventArgs e) => ShowMain();
    private void OnExitClick(object? sender, EventArgs e) { if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: MainWindow w }) { (w.DataContext as MainViewModel)?.Dispose(); Environment.Exit(0); } }
    private void ShowMain() { if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } w }) { w.Show(); w.WindowState = WindowState.Normal; w.Activate(); } }
}