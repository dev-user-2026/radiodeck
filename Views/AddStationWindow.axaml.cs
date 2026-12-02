using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using RadioDeck.Models;
using RadioDeck.ViewModels;

namespace RadioDeck.Views;

public partial class AddStationWindow : Window
{
    public AddStationWindow(Station? existing = null)
    {
        AvaloniaXamlLoader.Load(this);
        var vm = new AddStationViewModel();
        if (existing != null) { vm.DialogTitle = "Sender bearbeiten"; vm.Name = existing.Name; vm.Url = existing.Url; }
        vm.RequestClose += s => Close(s);
        DataContext = vm;
    }
    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(null);
}