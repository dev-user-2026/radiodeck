using System;
using System.IO;
using System.Threading;
using Avalonia;

namespace RadioDeck;

sealed class Program
{
    public static EventWaitHandle? ActivateEvent;

    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            using var mutex = new Mutex(true, "Local\\RadioDeck_SingleInstance_Mutex", out bool isNew);
            ActivateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\RadioDeck_Activate_Event");
            if (!isNew) { ActivateEvent.Set(); return; }
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex) { File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "error.log"), ex.ToString()); }
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}