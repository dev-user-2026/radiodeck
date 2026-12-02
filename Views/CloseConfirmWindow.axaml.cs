using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace RadioDeck.Views;

public enum CloseAction { Cancel, Tray, Exit }

public partial class CloseConfirmWindow : Window
{
    public CloseConfirmWindow() => AvaloniaXamlLoader.Load(this);
    private void OnTrayClick(object? sender, RoutedEventArgs e) => Close(CloseAction.Tray);
    private void OnExitClick(object? sender, RoutedEventArgs e) => Close(CloseAction.Exit);
    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(CloseAction.Cancel);
}