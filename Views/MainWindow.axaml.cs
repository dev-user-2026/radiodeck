using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using RadioDeck.Models;
using RadioDeck.ViewModels;

namespace RadioDeck.Views;

public partial class MainWindow : Window
{
    private bool _forceClose;
    public MainWindow() { AvaloniaXamlLoader.Load(this); AddHandler(PointerWheelChangedEvent, OnWheel, RoutingStrategies.Tunnel); }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        if (!_forceClose)
        {
            e.Cancel = true;
            var res = await new CloseConfirmWindow().ShowDialog<CloseAction>(this);
            if (res == CloseAction.Tray) { App.SetTrayVisible(true); Hide(); }
            else if (res == CloseAction.Exit) { _forceClose = true; (DataContext as MainViewModel)?.Dispose(); Close(); }
        }
        base.OnClosing(e);
    }

    private async void OnAddClick(object? sender, RoutedEventArgs e)
    {
        if (await new AddStationWindow().ShowDialog<Station?>(this) is { } s && DataContext is MainViewModel vm)
            vm.AddOrUpdateStation(null, s);
    }

    private async void OnEditMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: Station st } && DataContext is MainViewModel vm &&
            await new AddStationWindow(st).ShowDialog<Station?>(this) is { } updated)
            vm.AddOrUpdateStation(st, updated);
    }

    private void OnMoveUpClick(object? sender, RoutedEventArgs e) { if (sender is Control { DataContext: Station st } && DataContext is MainViewModel vm) vm.MoveUpCommand.Execute(st); }
    private void OnMoveDownClick(object? sender, RoutedEventArgs e) { if (sender is Control { DataContext: Station st } && DataContext is MainViewModel vm) vm.MoveDownCommand.Execute(st); }
    private void OnWheel(object? s, PointerWheelEventArgs e) { if (DataContext is MainViewModel vm) { if (e.Delta.Y > 0) vm.VolumeUpCommand.Execute(null); else if (e.Delta.Y < 0) vm.VolumeDownCommand.Execute(null); e.Handled = true; } }
    private void OnDeleteClick(object? sender, RoutedEventArgs e) { if (sender is Control { DataContext: Station st } && DataContext is MainViewModel vm) vm.DeleteStationCommand.Execute(st); }
}