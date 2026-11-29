// Test-only host copied next to a real packaged application in an isolated
// portable copy. It invokes the application's actual update commands; the real
// CyInstaller UI drives its own hidden capture mode, without desktop input.
using System.Reflection;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Fonts.Inter;
using Avalonia.Threading;
using CyEngineHub.Desktop;
using CyEngineHub.Desktop.ViewModels;
using CyEngineHub.Updates;

internal static class Program
{
    private static string Output = "";
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length != 1) throw new ArgumentException("Pass the isolated test report directory.");
        Output = Path.GetFullPath(args[0]);
        if (!File.Exists(Path.Combine(AppContext.BaseDirectory, "_cyinstall", "portable.json")))
            throw new InvalidOperationException("Run only inside an isolated managed portable test copy.");
        Directory.CreateDirectory(Output);
        Trace.Listeners.Add(new TextWriterTraceListener(Path.Combine(Output, "process-trace.log")));
        Trace.AutoFlush = true;
        DispatcherTimer.RunOnce(() => _ = Exercise(), TimeSpan.FromMilliseconds(200));
        return AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont()
            .StartWithClassicDesktopLifetime(["--background"]);
    }
    private static async Task Exercise()
    {
        try
        {
            MainWindowViewModel? vm = null;
            for (var i = 0; i < 900; i++)
            {
                if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime &&
                    lifetime.MainWindow?.DataContext is MainWindowViewModel { IsApplicationInitialized: true } model)
                { vm = model; break; }
                await Task.Delay(100);
            }
            if (vm is null) throw new TimeoutException("Actual application did not initialize.");
            var field = typeof(MainWindowViewModel).GetField("_applicationUpdateService", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var service = (CyInstallerUpdateService)field.GetValue(vm)!;
            if (!service.IsManaged) throw new InvalidOperationException("Actual app rejected its portable receipt.");
            typeof(CyInstallerUpdateService).GetField("_runner", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(service, new CapturingRunner());
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime active && active.MainWindow is { } window)
                window.Closing += (_, e) => File.AppendAllText(Path.Combine(Output, "closing.jsonl"), JsonSerializer.Serialize(new {
                    reason = e.CloseReason.ToString(), e.Cancel, windowOpen = service.IsUpdateWindowOpen,
                    cleanup = (typeof(App).GetField("_cleanup", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(Application.Current) as Task)?.Status.ToString()
                }) + "\n");
            File.WriteAllText(Path.Combine(Output, "started.json"), JsonSerializer.Serialize(new {
                vm.ApplicationVersion, managed = service.IsManaged,
                runnerHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(CyInstallerProcessRunner).Assembly.Location)))
            }));
            vm.CheckForUpdatesCommand.Execute(null);
            for (var i = 0; i < 600 && (vm.IsUpdateCheckActive || vm.AvailableUpdate is null); i++) await Task.Delay(100);
            if (vm.AvailableUpdate is null) throw new InvalidOperationException("Actual Check now command did not find the test release: " + vm.UpdateStatus);
            vm.PostponeUpdateCommand.Execute(null);
            if (vm.IsUpdateAvailablePopupVisible) throw new InvalidOperationException("Later did not dismiss the application's proposal.");
            File.WriteAllText(Path.Combine(Output, "commands.json"), JsonSerializer.Serialize(new { check = true, later = true, version = vm.AvailableUpdate.TagName }));
            vm.DownloadAndInstallUpdateCommand.Execute(null);
            // The real engine asks the real App to close normally; its cleanup
            // and startup/confirm paths, rather than this host, own that lifecycle.
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(Output, "failure.txt"), error.ToString());
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime) lifetime.Shutdown(1);
        }
    }
    private sealed class CapturingRunner : ICyInstallerProcessRunner
    {
        private readonly CyInstallerProcessRunner _inner = new();
        public async Task<CyInstallerProcessResult> RunAsync(string executable, string directory, IReadOnlyList<string> arguments, bool graphical, CancellationToken token)
        {
            var args = graphical ? arguments.Concat(["--capture-dir", Path.Combine(Output, "updater-pages")]).ToArray() : arguments;
            File.AppendAllText(Path.Combine(Output, "engine-calls.jsonl"), JsonSerializer.Serialize(new { executable = Path.GetFileName(executable), args }) + "\n");
            var result = await _inner.RunAsync(executable, directory, args, graphical, token);
            File.AppendAllText(Path.Combine(Output, "engine-results.jsonl"), JsonSerializer.Serialize(new { graphical, result.ExitCode }) + "\n");
            return result;
        }
        public void StartDetached(string executable, string directory, IReadOnlyList<string> arguments) => _inner.StartDetached(executable, directory, arguments);
    }
}
