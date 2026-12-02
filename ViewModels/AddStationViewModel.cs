using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RadioDeck.Models;
using RadioDeck.Services;

namespace RadioDeck.ViewModels;

public partial class AddStationViewModel : ObservableObject
{
    private readonly StreamInfoService _streamInfo = new();
    private string? _pendingName;
    public event Action<Station?>? RequestClose;

    [ObservableProperty] public partial string DialogTitle { get; set; } = "Neuen Sender hinzufügen";
    [ObservableProperty] public partial string Url { get; set; } = string.Empty;
    [ObservableProperty] public partial string Name { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IsDetecting { get; set; }
    [ObservableProperty] public partial string StatusText { get; set; } = string.Empty;
    [ObservableProperty] public partial bool ShowOverwritePrompt { get; set; }
    [ObservableProperty] public partial string OverwriteMessage { get; set; } = string.Empty;

    [RelayCommand]
    private async Task DetectNameAsync()
    {
        if (string.IsNullOrWhiteSpace(Url)) { StatusText = "Bitte zuerst Stream-URL eingeben."; return; }
        ShowOverwritePrompt = false; IsDetecting = true; StatusText = "Ermittle Sendernamen...";
        var detected = await _streamInfo.ResolveStationNameAsync(Url);
        IsDetecting = false;
        if (string.IsNullOrWhiteSpace(detected)) { StatusText = "Kein Sendername im Stream gefunden."; return; }
        StatusText = string.Empty;

        if (!string.IsNullOrWhiteSpace(Name) && !Name.Trim().Equals(detected, StringComparison.OrdinalIgnoreCase))
        {
            _pendingName = detected;
            OverwriteMessage = $"Gefundener Name: „{detected}“. Vorhandenen Namen überschreiben?";
            ShowOverwritePrompt = true;
        }
        else Name = detected;
    }

    [RelayCommand] private void ConfirmOverwrite() { if (!string.IsNullOrWhiteSpace(_pendingName)) Name = _pendingName; ShowOverwritePrompt = false; }
    [RelayCommand] private void KeepExistingName() => ShowOverwritePrompt = false;

    [RelayCommand]
    private void Save()
    {
        if (string.IsNullOrWhiteSpace(Url)) { StatusText = "Stream-URL darf nicht leer sein."; return; }
        RequestClose?.Invoke(new Station { Name = string.IsNullOrWhiteSpace(Name) ? Url.Trim() : Name.Trim(), Url = Url.Trim() });
    }
}