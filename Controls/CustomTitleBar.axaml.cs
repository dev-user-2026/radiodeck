using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;

namespace RadioDeck.Controls;

public partial class CustomTitleBar : UserControl
{
    public static readonly StyledProperty<string> TitleProperty = AvaloniaProperty.Register<CustomTitleBar, string>(nameof(Title), "RadioDeck");
    public static readonly StyledProperty<bool> ShowMinimizeProperty = AvaloniaProperty.Register<CustomTitleBar, bool>(nameof(ShowMinimize), true);
    public static readonly StyledProperty<object?> ExtraContentProperty = AvaloniaProperty.Register<CustomTitleBar, object?>(nameof(ExtraContent));

    public string Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public bool ShowMinimize { get => GetValue(ShowMinimizeProperty); set => SetValue(ShowMinimizeProperty, value); }
    public object? ExtraContent { get => GetValue(ExtraContentProperty); set => SetValue(ExtraContentProperty, value); }

    public CustomTitleBar() => AvaloniaXamlLoader.Load(this);
    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e) { if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) this.FindAncestorOfType<Window>()?.BeginMoveDrag(e); }
    private void OnMinimizeClick(object? sender, RoutedEventArgs e) { if (this.FindAncestorOfType<Window>() is { } w) w.WindowState = WindowState.Minimized; }
    private void OnCloseClick(object? sender, RoutedEventArgs e) => this.FindAncestorOfType<Window>()?.Close();
}