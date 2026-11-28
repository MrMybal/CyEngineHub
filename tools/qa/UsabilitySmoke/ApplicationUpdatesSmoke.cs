using Avalonia.Controls;
using CyEngineHub.Core.Settings;
using CyEngineHub.Desktop.ImGui;
using CyEngineHub.Desktop.ViewModels;
using CyEngineHub.Updates;

static partial class Program
{
    static async Task TestApplicationUpdates(Window window, MainWindowViewModel vm,
        ApplicationUpdateFixtureSettings settings, ApplicationUpdateFixtureService service, RecordingLauncher launcher)
    {
        settings.GateTheme = true;
        service.Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var initialize = vm.InitializeAsync();
        try
        {
            await Wait(() => settings.ThemeReached && service.Checks == 1);
            Check(!initialize.IsCompleted && vm.IsUpdateCheckActive && service.Automatic,
                "Automatic CyInstaller lookup runs in the background before unrelated initialization completes");
            Check(service.PreferenceWrites == 1 && service.Preferences.IncludePrereleases,
                "Legacy preferences migrate once into engine configuration");
            var release = new ApplicationRelease("v2.0.0-alpha.48", "CyEngineHub", "Engine-selected signed release notes",
                new("https://github.com/MrMybal/CyEngineHub/releases/tag/v2.0.0-alpha.48"), DateTimeOffset.UtcNow);
            service.Result = new(release, "update_available");
            service.Gate.SetResult(service.Result); service.Gate = null;
            await Wait(() => vm.IsUpdateAvailablePopupVisible && !vm.IsUpdateCheckActive);
            Check(vm.AvailableUpdate == release && service.Windows == 0, "Engine-selected release is displayed without executing a setup");
            await ImGuiDiagnostics.FramesAsync(window, 4);
            await ImGuiDiagnostics.ClickAsync(window, "command/PostponeUpdateCommand");
            Check(!vm.IsUpdateAvailablePopupVisible && service.Windows == 0, "Later keeps the application running without launching an updater");
            vm.ShowAvailableUpdateCommand.Execute(null);
            await ImGuiDiagnostics.FramesAsync(window, 3);
            service.WindowGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
            await ImGuiDiagnostics.ClickAsync(window, "command/DownloadAndInstallUpdateCommand");
            await Wait(() => service.Windows == 1);
            Check(service.IsUpdateWindowOpen && vm.IsCyInstallerWindowOpen && !vm.IsUpdateDownloadProgressVisible,
                "Explicit update action opens CyInstaller while the application remains usable");
            service.WindowGate.SetResult();
            await Wait(() => !vm.IsUpdateDownloadActive);
            Check(!service.IsUpdateWindowOpen && launcher.Launches.Count == 0, "CyInstaller Later does not trigger the historical installer helper");
            service.Result = new(null, "up_to_date", Offline: true, Cached: true);
            await Invoke("CheckForUpdatesAsync", true);
            Check(!service.Automatic && !vm.HasCheckedForUpdates && vm.UpdateStatus.Contains("cache", StringComparison.Ordinal),
                "Manual checks omit auto and cached offline results never claim the application is current");
            service.Failure = new ApplicationUpdateException("signature rejected (code 4)");
            await Invoke("CheckForUpdatesOnStartupAsync"); // already requested: remains single-shot
            try { await Invoke("CheckForUpdatesAsync", true); } catch (ApplicationUpdateException) { }
            Check(vm.IsUpdateCheckFailed && vm.AvailableUpdate is null && !vm.HasCheckedForUpdates,
                "Signature/transport errors clear stale proposals and remain retryable");
            service.Failure = null;
            service.Result = new(null, "up_to_date");
            await Invoke("CheckForUpdatesAsync", true);
            Check(vm.HasCheckedForUpdates && !vm.IsUpdateCheckFailed, "A successful explicit engine result clears the error state");
            var writes = service.PreferenceWrites;
            service.Preferences = new(false, false);
            await Invoke("LoadUpdateSettingsAsync");
            Check(service.PreferenceWrites == writes && !vm.AutoCheckStableUpdates && !vm.IncludePrereleaseUpdates,
                "Reloading preserves changes made in CyInstaller instead of replaying legacy preferences");
            service.IsManaged = false;
            await Invoke("LoadUpdateSettingsAsync");
            Check(vm.UpdateStatus.Contains("setup", StringComparison.OrdinalIgnoreCase), "Missing installation offers setup/repair without any legacy fallback");
            Check(launcher.OpenedUris.Count == 0, "No release or setup is opened automatically");
        }
        finally { settings.AbortInitialization(); await initialize; }
        Task Invoke(string name, params object[] args) => (Task)typeof(MainWindowViewModel).GetMethod(name, Private)!.Invoke(vm, args)!;
        static async Task Wait(Func<bool> condition)
        {
            var until = DateTime.UtcNow.AddSeconds(10);
            while (!condition() && DateTime.UtcNow < until) await Task.Delay(20);
            Check(condition(), "Update fixture completed its pending transition");
        }
    }
    sealed class ApplicationUpdateFixtureSettings(ISettingsStore inner) : ISettingsStore
    {
        readonly TaskCompletionSource<string?> _theme = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool GateTheme { get; set; }
        public bool ThemeReached { get; private set; }
        public Task<string?> GetAsync(string key, CancellationToken token = default)
        {
            if (GateTheme && key == "interface.theme.v1") { ThemeReached = true; return _theme.Task.WaitAsync(token); }
            return inner.GetAsync(key, token);
        }
        public Task SetAsync(string key, string value, CancellationToken token = default) => inner.SetAsync(key, value, token);
        public void AbortInitialization() => _theme.TrySetException(new OperationCanceledException("Fixture finished."));
    }
    sealed class ApplicationUpdateFixtureService : IApplicationUpdateService
    {
        public bool IsManaged { get; set; } = true;
        public bool IsDevelopmentBuild => false;
        public bool IsUpdateWindowOpen { get; private set; }
        public string SourceRepository => MainWindowViewModel.OfficialUpdateRepository;
        public int Checks { get; private set; }
        public int Windows { get; private set; }
        public int PreferenceWrites { get; private set; }
        public bool Automatic { get; private set; }
        public ApplicationUpdatePreferences Preferences { get; set; } = new(true, true);
        public ApplicationUpdateCheck Result { get; set; } = new(null, "up_to_date");
        public Exception? Failure { get; set; }
        public TaskCompletionSource<ApplicationUpdateCheck>? Gate { get; set; }
        public TaskCompletionSource? WindowGate { get; set; }
        public async Task<ApplicationUpdateCheck> CheckForUpdateAsync(bool automatic, CancellationToken cancellationToken = default)
        { Checks++; Automatic = automatic; if (Failure is not null) throw Failure; return Gate is { } gate ? await gate.Task.WaitAsync(cancellationToken) : Result; }
        public Task<ApplicationUpdatePreferences> GetPreferencesAsync(CancellationToken cancellationToken = default) => Task.FromResult(Preferences);
        public Task SavePreferencesAsync(ApplicationUpdatePreferences preferences, CancellationToken cancellationToken = default)
        { PreferenceWrites++; Preferences = preferences; return Task.CompletedTask; }
        public async Task OpenUpdateWindowAsync(CancellationToken cancellationToken = default)
        { Windows++; IsUpdateWindowOpen = true; try { if (WindowGate is { } gate) await gate.Task.WaitAsync(cancellationToken); } finally { IsUpdateWindowOpen = false; } }
        public Task<bool> StartupAsync(CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task ConfirmStartupAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
