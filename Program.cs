using System;
using System.Threading;
using Avalonia;

namespace RadioDeck;

sealed class Program
{
    public static EventWaitHandle? ActivateEvent;

    [STAThread]
    public static void Main(string[] args)
    {
        using var mutex = new Mutex(true, "Global\\RadioDeck_SingleInstance_Mutex", out bool isNew);
        ActivateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "Global\\RadioDeck_Activate_Event");
        if (!isNew) { ActivateEvent.Set(); return; }
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}