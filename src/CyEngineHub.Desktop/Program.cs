using CyEngineHub.Core.Processes;

namespace CyEngineHub.Desktop;

internal static class Program
{
    internal static SingleInstanceHost? InstanceHost { get; private set; }
    [STAThread]
    public static void Main(string[] args)
    {
        var root = AppContext.BaseDirectory;
        var portable = File.Exists(Path.Combine(root, "portable.flag")) ||
            File.Exists(Path.Combine(root, "_cyinstall", "portable.json"));
        using var instance = new SingleInstanceHost(portableDirectory: portable ? root : null);
        if (!instance.IsPrimary)
        {
            instance.ActivatePrimaryAsync().GetAwaiter().GetResult();
            return;
        }
        InstanceHost = instance;
        using var insight = new CyEngineHub.Core.Ai.SdkInsightSession();
        using var desktop = new SdlApplication();
        var app = new App();
        app.Start(desktop);
        desktop.Run();
    }
}
