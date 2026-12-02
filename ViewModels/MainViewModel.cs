using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LibVLCSharp.Shared;
using RadioDeck.Models;
using RadioDeck.Services;
using RadioDeck.Services.Metadata;

namespace RadioDeck.ViewModels;

public partial class MainViewModel : ViewModelBase, IDisposable
{
    private readonly LibVLC _libVlc = new();
    private readonly MediaPlayer _player;
    private readonly ICoverProvider _cover = new CoverProvider();
    private readonly StreamInfoService _streamInfo = new();
    private CancellationTokenSource? _stationCts;
    private string? _blockedOldTrack; private string? _prevTrack; private DateTime _prevTrackUntil;
    private int _metaTick; private bool _hasVlcMeta;
    private readonly ConfigService _cfgService = new();
    private readonly DispatcherTimer _timer;
    private bool _init = true;
    private int _sleepSec;

    [ObservableProperty] public partial ObservableCollection<Station> Stations { get; set; } = new();
    [ObservableProperty] public partial Station? SelectedStation { get; set; }
    [ObservableProperty] public partial string CurrentTitle { get; set; } = "Bereit";
    [ObservableProperty] public partial Bitmap? AlbumCover { get; set; }
    [ObservableProperty] public partial string? LastPlayedUrl { get; set; }
    [ObservableProperty] public partial bool IsPlaying { get; set; }
    [ObservableProperty] public partial int Volume { get; set; } = 80;
    [ObservableProperty] public partial bool IsMuted { get; set; }
    [ObservableProperty] public partial bool IsMiniMode { get; set; }
    partial void OnCurrentTitleChanged(string value) { if (!IsValidTrack(value)) AlbumCover = null; OnPropertyChanged(nameof(StatusMarqueeText)); }
    partial void OnIsMiniModeChanged(bool value) => OnPropertyChanged(nameof(MiniModeTip));
    [ObservableProperty] public partial AppColorTheme CurrentTheme { get; set; } = AppColorTheme.AmberDark;
    [ObservableProperty] public partial bool AutoAdDucking { get; set; } = true;
    [ObservableProperty] public partial bool IsAdActive { get; set; }
    [ObservableProperty] public partial string StreamQuality { get; set; } = "\u25CF Bereit";
    [ObservableProperty] public partial string SleepTimerText { get; set; } = "Aus";

    public string StatusMarqueeText => $"{CurrentTitle}   \u2022   {StreamQuality}"; public string PlayStopTip => IsPlaying ? "Wiedergabe stoppen" : "Wiedergabe starten";
    public string MuteTip => IsMuted ? "Ton einschalten" : "Stummschalten";
    public string MiniModeTip => IsMiniMode ? "Senderliste einblenden" : "In Mini-Player wechseln";
    public string ThemeTip => $"Theme: {CurrentTheme} (Klick zum Wechseln)";
    public string AdDuckTip => !AutoAdDucking ? "Auto-Werbe-Leise: Aus" : (IsAdActive ? "Werbung erkannt (Lautstärke reduziert)" : "Auto-Werbe-Leise: Aktiv");
    public string SleepTip => _sleepSec == 0 ? "Sleep-Timer: Aus (Klick für 15 Min.)" : $"Sleep-Timer aktiv: {SleepTimerText} verbleibend";

    public MainViewModel()
    {
        Core.Initialize();
        _player = new MediaPlayer(_libVlc);
        _player.Playing += (_, _) => Dispatcher.UIThread.Post(() => { if (CurrentTitle.StartsWith("Verbinde")) CurrentTitle = SelectedStation?.Name ?? "Live-Stream"; });
        var cfg = _cfgService.Load();
        Stations = new ObservableCollection<Station>(cfg.Stations);
        LastPlayedUrl = cfg.LastPlayedUrl;
        Volume = Math.Clamp(cfg.Volume, 0, 100);
        AutoAdDucking = cfg.AutoAdDucking;
        CurrentTheme = cfg.Theme;
        ThemeService.ApplyTheme(CurrentTheme); _streamInfo.TrackChanged += t => Dispatcher.UIThread.Post(() => { if (_stationCts != null && IsPlaying) OnTrackEvent(t, _stationCts.Token); });
        _player.Volume = Volume;
        _init = false;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += OnTick;
        _timer.Start();

        if (!string.IsNullOrEmpty(LastPlayedUrl) && Stations.FirstOrDefault(s => s.Url == LastPlayedUrl) is { } last) { SelectedStation = last; Play(); }
    }

    partial void OnSelectedStationChanged(Station? value) { if (value != null && !_init) Play(); }
    partial void OnIsPlayingChanged(bool value) => OnPropertyChanged(nameof(PlayStopTip));
    partial void OnIsMutedChanged(bool value) { _player.Mute = value; OnPropertyChanged(nameof(MuteTip)); }
    partial void OnCurrentThemeChanged(AppColorTheme value) { ThemeService.ApplyTheme(value); OnPropertyChanged(nameof(ThemeTip)); Save(); }
    partial void OnAutoAdDuckingChanged(bool value) { ApplyVol(); OnPropertyChanged(nameof(AdDuckTip)); Save(); }
    partial void OnIsAdActiveChanged(bool value) => OnPropertyChanged(nameof(AdDuckTip));

    partial void OnVolumeChanged(int value)
    {
        int c = Math.Clamp(value, 0, 100);
        if (c != value) { Volume = c; return; }
        ApplyVol();
        if (c > 0 && IsMuted) IsMuted = false;
        OnPropertyChanged(nameof(MuteTip)); Save();
    }

    private void ApplyVol() => _player.Volume = Volume;

    private void OnTick(object? sender, EventArgs e)
    {
        if (IsPlaying && _player.Media is { } m)
        {
            var t = m.Tracks.FirstOrDefault(x => x.TrackType == TrackType.Audio);
            if (t.Bitrate > 0) StreamQuality = $"{(System.Text.Encoding.ASCII.GetString(BitConverter.GetBytes(t.Codec)).Trim().ToUpperInvariant() is var fc && (fc.Contains("MP4") || fc.Contains("AAC")) ? "AAC" : fc)} \u00B7 {t.Bitrate / 1000} kbps";
            else if (_player.IsPlaying && StreamQuality.StartsWith("\u25CF Verbinde")) StreamQuality = "Live";
            var np = new[] { m.Meta(MetadataType.NowPlaying), m.Meta(MetadataType.Title) }.FirstOrDefault(x => IsValidTrack(x));
            if (IsValidTrack(np)) { _hasVlcMeta = true; if (np != CurrentTitle) ApplyTitle(new TrackResult(np!), _stationCts?.Token ?? default); } 
            
            else if (!_hasVlcMeta && ++_metaTick % 3 == 1 && SelectedStation != null && _stationCts != null) _ = PollIcyAsync(SelectedStation.Url, _stationCts.Token); else if (_player.IsPlaying && CurrentTitle.StartsWith("Verbinde")) CurrentTitle = SelectedStation?.Name ?? "Live-Stream";
        }
        if (_sleepSec > 0 && --_sleepSec >= 0)
        {
            SleepTimerText = _sleepSec == 0 ? "Aus" : TimeSpan.FromSeconds(_sleepSec).ToString(@"mm\:ss"); OnPropertyChanged(nameof(SleepTip));
            if (_sleepSec <= 10 && _sleepSec > 0) _player.Volume = (int)(Volume * (_sleepSec / 10.0));
            if (_sleepSec == 0) Stop();
        }
    }

    [RelayCommand] private void TogglePlayStop() { if (IsPlaying) Stop(); else Play(); }
    [RelayCommand] private void ToggleMute() => IsMuted = !IsMuted;
    [RelayCommand] private void VolumeUp() => Volume = Math.Min(100, Volume + 5);
    [RelayCommand] private void VolumeDown() => Volume = Math.Max(0, Volume - 5);
    [RelayCommand] private void ToggleMiniMode() => IsMiniMode = !IsMiniMode;
    [RelayCommand] private void ToggleAdDucking() => AutoAdDucking = !AutoAdDucking;
    [RelayCommand] private void CycleSleepTimer() { int m = _sleepSec switch { 0 => 15, <= 900 => 30, <= 1800 => 60, _ => 0 }; _sleepSec = m * 60; SleepTimerText = m == 0 ? "Aus" : $"{m}:00"; OnPropertyChanged(nameof(SleepTip)); ApplyVol(); }
    [RelayCommand] private void CycleTheme() { var all = Enum.GetValues<AppColorTheme>(); CurrentTheme = all[(Array.IndexOf(all, CurrentTheme) + 1) % all.Length]; }

    public void AddOrUpdateStation(Station? old, Station updated)
    {
        if (old != null) { int i = Stations.IndexOf(old); if (i >= 0) Stations[i] = updated; if (SelectedStation == old) SelectedStation = updated; }
        else Stations.Add(updated);
        Save();
    }

    [RelayCommand] private void DeleteStation(Station? s) { if (s == null) return; if (SelectedStation == s) Stop(); Stations.Remove(s); if (LastPlayedUrl == s.Url) LastPlayedUrl = null; Save(); }
    [RelayCommand] private void MoveUp(Station? s) { if (s != null && Stations.IndexOf(s) is > 0 and int i) { Stations.Move(i, i - 1); Save(); } }
    [RelayCommand] private void MoveDown(Station? s) { if (s != null && Stations.IndexOf(s) is >= 0 and int i && i < Stations.Count - 1) { Stations.Move(i, i + 1); Save(); } }

    private void Play()
    {
        if (SelectedStation == null) return;
        Stop(); _stationCts = new CancellationTokenSource(); var ct = _stationCts.Token; _metaTick = 0; _hasVlcMeta = false; _blockedOldTrack = null; _prevTrack = null; IsAdActive = false; IsPlaying = true;
        CurrentTitle = $"Verbinde mit {SelectedStation.Name}..."; StreamQuality = "Verbinde..."; AlbumCover = null;
        LastPlayedUrl = SelectedStation.Url; Save();
        var media = new Media(_libVlc, new Uri(SelectedStation.Url));
        media.MetaChanged += OnMetaChanged; _ = media.Parse(MediaParseOptions.ParseNetwork);
        ApplyVol(); _player.Mute = IsMuted; _player.Play(media); _ = PollIcyAsync(SelectedStation.Url, ct);
    }

    private void Stop()
    {
        _stationCts?.Cancel(); _stationCts?.Dispose(); _stationCts = null;
        if (_player.Media != null) { _player.Media.MetaChanged -= OnMetaChanged; _player.Stop(); }
        IsPlaying = false; IsAdActive = false; StreamQuality = "Gestoppt"; CurrentTitle = "Gestoppt"; AlbumCover = null;
    }

    private void OnMetaChanged(object? sender, MediaMetaChangedEventArgs e)
    {
        if ((e.MetadataType == MetadataType.NowPlaying || e.MetadataType == MetadataType.Title) && sender is Media m && (new[] { m.Meta(MetadataType.NowPlaying), m.Meta(MetadataType.Title) }.FirstOrDefault(x => IsValidTrack(x))) is { Length: > 0 } title && IsValidTrack(title) && title != CurrentTitle)
        {
            var ct = _stationCts?.Token ?? default;
            _ = System.Threading.Tasks.Task.Run(async () => { if (_hasVlcMeta) await System.Threading.Tasks.Task.Delay(8000, ct); Dispatcher.UIThread.Post(() => { _hasVlcMeta = true; ApplyTitle(new TrackResult(title), ct); }); }, ct);
        }
    }

    private bool IsValidTrack(string? t) => TrackValidator.IsRealSongTitle(t, SelectedStation?.Name);
    private bool UnusedOldValidator(string? t)
    {
        if (string.IsNullOrWhiteSpace(t)) return false;
        var s = t.Trim();
        if (s.Length <= 4 || s.Equals("mp3", StringComparison.OrdinalIgnoreCase) || s.Equals("aac", StringComparison.OrdinalIgnoreCase) || s.Equals("stream", StringComparison.OrdinalIgnoreCase)) return false;
        if (s.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) || s.EndsWith(".aac", StringComparison.OrdinalIgnoreCase) || s.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase)) return false;
        if (s.Contains("Das Beste", StringComparison.OrdinalIgnoreCase) || s.Contains("Werbung", StringComparison.OrdinalIgnoreCase) || s.Contains("Nachrichten", StringComparison.OrdinalIgnoreCase)) return false;
        if (SelectedStation != null && System.Text.RegularExpressions.Regex.Replace(s, @"[\s\-]+", "").Equals(System.Text.RegularExpressions.Regex.Replace(SelectedStation.Name, @"[\s\-]+", ""), StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    private void OnTrackEvent(TrackResult t, CancellationToken ct) { if (ct.IsCancellationRequested || !IsPlaying) return; if (t.IsBreak) { if (IsValidTrack(CurrentTitle)) _blockedOldTrack = CurrentTitle; CurrentTitle = SelectedStation?.Name ?? "Live-Stream"; AlbumCover = null; return; } if (IsValidTrack(t.Title) && t.Title != CurrentTitle && t.Title != _blockedOldTrack) ApplyTitle(t, ct); } private async System.Threading.Tasks.Task PollIcyAsync(string url, CancellationToken ct) { var t = await _streamInfo.FetchCurrentTrackAsync(url, SelectedStation?.Name, ct); if (ct.IsCancellationRequested || t == null || !IsPlaying) return; if (t.IsBreak) { if (IsValidTrack(CurrentTitle)) _blockedOldTrack = CurrentTitle; CurrentTitle = SelectedStation?.Name ?? "Live-Stream"; AlbumCover = null; return; } if (IsValidTrack(t.Title) && t.Title != CurrentTitle && t.Title != _blockedOldTrack) ApplyTitle(t, ct); }

    private async void ApplyTitle(TrackResult track, CancellationToken ct)
    {
        var title = track.Title;
        var clean = System.Text.RegularExpressions.Regex.Replace(title, @"\s+", " ").Trim();
        if (ct.IsCancellationRequested || string.IsNullOrWhiteSpace(clean) || clean == CurrentTitle || !IsValidTrack(clean)) return;
        if (clean == _prevTrack && DateTime.UtcNow < _prevTrackUntil) return; if (IsValidTrack(CurrentTitle)) { _prevTrack = CurrentTitle; _prevTrackUntil = DateTime.UtcNow.AddSeconds(25); } _blockedOldTrack = null; CurrentTitle = clean; IsAdActive = false; ApplyVol();
        var sp = clean.Split(new[] { " - ", " / ", "-" }, 2, StringSplitOptions.TrimEntries); var bmp = await _cover.GetCoverAsync(sp.Length == 2 ? sp[0] : "", sp.Length == 2 ? sp[1] : clean, ct);
        if (!ct.IsCancellationRequested && IsPlaying && CurrentTitle == clean) AlbumCover = bmp;
    }

    private void Save() { if (!_init) _cfgService.Save(new AppConfig { LastPlayedUrl = LastPlayedUrl, Volume = Volume, AutoAdDucking = AutoAdDucking, Theme = CurrentTheme, Stations = Stations.ToList() }); }
    public void Dispose() { _stationCts?.Cancel(); _timer.Stop(); _player.Dispose(); _libVlc.Dispose(); }
}


