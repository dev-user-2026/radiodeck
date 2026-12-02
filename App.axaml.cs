using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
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
            desktop.MainWindow = new MainWindow { DataContext = new MainViewModel() };
            Task.Run(() => { while (Program.ActivateEvent?.WaitOne() == true) Dispatcher.UIThread.Post(ShowMain); });
        }
        base.OnFrameworkInitializationCompleted();
    }

    private void OnTrayClicked(object? sender, EventArgs e) => ShowMain();
    private void OnShowClick(object? sender, EventArgs e) => ShowMain();
    private void OnExitClick(object? sender, EventArgs e) { if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: MainWindow w }) { (w.DataContext as MainViewModel)?.Dispose(); Environment.Exit(0); } }
    private void ShowMain() { if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } w }) { w.Show(); w.WindowState = WindowState.Normal; w.Activate(); } }
}