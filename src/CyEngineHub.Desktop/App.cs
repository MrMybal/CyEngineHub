using System.Reflection;
using System.Text.Json;
using System.Diagnostics;
using CyEngineHub.Core.Settings;
using CyEngineHub.Core.Tasks;
using CyEngineHub.Build.Execution;
using CyEngineHub.Build.Presets;
using CyEngineHub.CryEngine.Integration;
using CyEngineHub.Desktop.ViewModels;
using CyEngineHub.Desktop.Views;
using CyEngineHub.Epic.Acquisition;
using CyEngineHub.Epic.Authentication;
using CyEngineHub.Epic.Local;
using CyEngineHub.Epic.Persistence;
using CyEngineHub.Engines;
using CyEngineHub.Extensions;
using CyEngineHub.Fab;
using CyEngineHub.Fab.Import;
using CyEngineHub.Fab.Library;
using CyEngineHub.Fab.Remote;
using CyEngineHub.Infrastructure.AppData;
using CyEngineHub.Infrastructure.Diagnostics;
using CyEngineHub.Infrastructure.Persistence;
using CyEngineHub.Infrastructure.Processes;
using CyEngineHub.Git.Analysis;
using CyEngineHub.Git.Persistence;
using CyEngineHub.Godot.Integration;
using CyEngineHub.Plugins.Compatibility;
using CyEngineHub.Plugins.Discovery;
using CyEngineHub.Plugins.Installation;
using CyEngineHub.Plugins.Parsing;
using CyEngineHub.Plugins.Persistence;
using CyEngineHub.Projects.Detection;
using CyEngineHub.Projects.Parsing;
using CyEngineHub.Storage.Analysis;
using CyEngineHub.Storage.Cleanup;
using CyEngineHub.Storage.Persistence;
using CyEngineHub.Toolchains.Compatibility;
using CyEngineHub.Toolchains.Detection;
using CyEngineHub.Toolchains.Persistence;
using CyEngineHub.Unreal.Detection;
using CyEngineHub.Unreal.Acquisition;
using CyEngineHub.Unreal.Registration;
using CyEngineHub.Unreal.Integration;
using CyEngineHub.Unity.Integration;
using CyEngineHub.Updates;

namespace CyEngineHub.Desktop;

public sealed class App : IAsyncDisposable
{
    private HubTaskScheduler? _taskScheduler;
    private JsonLineAppLogger? _logger;
    private HttpClient? _fabHttpClient;
    private CyInstallerUpdateService? _applicationUpdates;
    private DirectFabApiClient? _directFabClient;
    private QuixelMegascansApiClient? _quixelClient;
    private MainWindow? _mainWindow;
    private bool _isExplicitShutdown;
    private Task? _cleanup;
    private WindowsUpdateCloseFilter? _updateCloseFilter;

    private SdlApplication? _desktop;
    private WindowsTrayIcon? _tray;

    public void Start(SdlApplication desktop, bool background = false)
    {
        _desktop = desktop;
        var appData = AppDataPaths.Resolve();
        _logger = new JsonLineAppLogger(appData.LogsDirectory);
        var store = new SqliteCatalogStore(appData.DatabasePath);
        _taskScheduler = new HubTaskScheduler(maximumConcurrency: 1);
        _fabHttpClient = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(30),
        };
        _applicationUpdates = new CyInstallerUpdateService(AppContext.BaseDirectory,
            developmentBuild: typeof(App).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Any(value => value.Key == "CyInstallerDevelopmentBuild" && value.Value == "true"));
        var directEpicSessionStore = new WindowsCredentialFabSessionStore();
        _directFabClient = new DirectFabApiClient(
            _fabHttpClient,
            directEpicSessionStore);
        _quixelClient = new QuixelMegascansApiClient(
            _fabHttpClient,
            new WindowsCredentialQuixelSessionStore(),
            directEpicSessionStore);
        var processRunner = new SystemProcessRunner();
        var hubExtensionManifestParser = new HubExtensionManifestParser();

        async Task<IReadOnlyCollection<string>> ReadPathsAsync(
            string key,
            CancellationToken cancellationToken)
        {
            var json = await ((ISettingsStore)store).GetAsync(key, cancellationToken)
                .ConfigureAwait(false);
            return string.IsNullOrWhiteSpace(json)
                ? []
                : JsonSerializer.Deserialize<string[]>(json) ?? [];
        }

        var engineDiscovery = new EngineDiscoveryService(
            [
                new WindowsRegistryEngineDiscoverySource(),
                new EpicManifestEngineDiscoverySource(logger: _logger),
                new ConfiguredEngineDiscoverySource(
                    token => ReadPathsAsync(MainWindowViewModel.EngineRootsSetting, token)),
            ],
            new EngineInspector(),
            store,
            _logger);
        var projectDiscovery = new ProjectDiscoveryService(
            [
                new RecentProjectDiscoverySource(),
                new ConfiguredProjectRootDiscoverySource(
                    token => ReadPathsAsync(MainWindowViewModel.ProjectRootsSetting, token)),
            ],
            new UprojectDescriptorParser(),
            store,
            _logger);
        var pluginParser = new UpluginDescriptorParser();
        var pluginCompatibility = new PluginCompatibilityService();
        var toolchainRequirements = new UnrealToolchainRequirementParser();
        var toolchainCompatibility = new ToolchainCompatibilityService();
        var engineModules = new EngineModuleRegistry(
        [
            new UnrealEngineModule(),
            new UnityEngineModule(),
            new GodotEngineModule(),
            new CryEngineModule(),
        ]);
        var viewModel = new MainWindowViewModel(
            store,
            store,
            store,
            engineModules,
            new HubExtensionCatalogService(hubExtensionManifestParser),
            new HubExtensionInstallationService(hubExtensionManifestParser),
            new HubExtensionExecutionService(processRunner),
            engineDiscovery,
            projectDiscovery,
            _taskScheduler,
            new UnrealBuildExecutor(processRunner),
            new UnrealBuildPresetCatalog(store),
            new UnrealEngineRegistrationService(
                new WindowsRegistryEngineRegistrationStore()),
            new GitRepositoryDiscoveryService(
                new GitRepositoryInspector(processRunner)),
            new GitSnapshotCache(store),
            new PluginDiscoveryService(pluginParser),
            new PluginSnapshotCache(store),
            new PluginInstallationService(pluginCompatibility, pluginParser),
            new ToolchainInventoryService(
                processRunner,
                toolchainRequirements,
                toolchainCompatibility),
            new ToolchainSnapshotCache(store),
            new StorageAnalysisService(),
            new StorageSnapshotCache(store),
            new StorageCleanupService(),
            new EpicLocalCatalogService(),
            new EpicSnapshotCache(store),
            new OfficialEpicWebAuthenticationService(),
            new OfficialFabWebBackend(),
            _directFabClient,
            _quixelClient,
            new OfficialEpicGamesLauncherEngineBackend(
                _fabHttpClient,
                _directFabClient,
                directEpicSessionStore),
            new FabProjectContentImportService(),
            new UnityFabAssetImportService(),
            new GodotFabAssetImportService(),
            new CryEngineFabAssetImportService(),
            new FabLocalContentLibraryService(),
            new UnrealSourceDownloadService(processRunner),
            processRunner,
            new PlatformLauncher(),
            _applicationUpdates,
            appData);
        var launchArguments = Environment.GetCommandLineArgs();
        var recoveryArgument = Array.IndexOf(launchArguments, "--restore-download-queue");
        if (recoveryArgument >= 0 && recoveryArgument + 1 < launchArguments.Length)
        {
            viewModel.DownloadRecoveryPath = launchArguments[recoveryArgument + 1];
            viewModel.ImportDownloadRecoveryOnStartup = true;
        }
        _mainWindow = new MainWindow
        {
            DataContext = viewModel,
        };
        _mainWindow.Closing += OnMainWindowClosing;
        if (OperatingSystem.IsWindows())
            _updateCloseFilter = new WindowsUpdateCloseFilter(
                () => _isExplicitShutdown || _applicationUpdates?.IsUpdateWindowOpen == true,
                () => _mainWindow.NativeHandle);
        desktop.MainWindow = _mainWindow;
        desktop.QuitRequested += RequestShutdown;
        _mainWindow.Show();
        if (OperatingSystem.IsWindows()) ConfigureTrayIcon(viewModel);
        Program.InstanceHost?.SetActivationHandler(ShowMainWindow);
        if (_tray != null && (background || launchArguments.Contains("--background", StringComparer.OrdinalIgnoreCase)))
            _mainWindow.Hide();
        _ = InitializeApplicationAsync(viewModel);
    }

    private void ConfigureTrayIcon(MainWindowViewModel viewModel)
    {
        if (!OperatingSystem.IsWindows() || _mainWindow is null) return;
        _tray = WindowsTrayIcon.Create(_mainWindow.NativeHandle, $"CyEngineHub Alpha · {viewModel.ApplicationVersion}",
            ShowMainWindow, () => UiDispatcher.UIThread.Post(RequestShutdown));
    }

    private void OnMainWindowClosing(object? sender, System.ComponentModel.CancelEventArgs args)
    {
        args.Cancel = true;
        if (_tray is null || _mainWindow?.DataContext is MainWindowViewModel { IsCyInstallerWindowOpen: true })
            RequestShutdown();
        else _mainWindow?.Hide();
    }

    private void ShowMainWindow() => UiDispatcher.UIThread.Post(() =>
    {
        if (!_isExplicitShutdown) _mainWindow?.Activate();
    });

    private void RequestShutdown()
    {
        if (_isExplicitShutdown || _desktop is not { } desktop) return;
        _isExplicitShutdown = true;
        if (_mainWindow is not null) _mainWindow.IsEnabled = false;
        UiDispatcher.UIThread.Post(() => _ = ShutdownAfterCleanupAsync(desktop));
    }

    private async Task ShutdownAfterCleanupAsync(SdlApplication desktop)
    {
        try { await DisposeAsync().ConfigureAwait(true); }
        finally { desktop.Shutdown(); }
    }

    private async Task InitializeApplicationAsync(MainWindowViewModel viewModel)
    {
        if (_applicationUpdates is null) return;
        var keepRunning = await new ApplicationUpdateLifecycle(_applicationUpdates).InitializeAsync(async () =>
        {
            await viewModel.InitializeAsync().ConfigureAwait(true);
            return viewModel.IsApplicationInitialized && !_isExplicitShutdown;
        }, viewModel.ReportUpdateLifecycleError).ConfigureAwait(true);
        if (!keepRunning) { RequestShutdown(); return; }
        var args = Environment.GetCommandLineArgs();
        var previous = Array.IndexOf(args, "--cy-updated-from");
        if (viewModel.IsApplicationInitialized && previous >= 0 && previous + 1 < args.Length)
            viewModel.NotifyApplicationUpdated(args[previous + 1]);
    }

    public ValueTask DisposeAsync() => new(_cleanup ??= CleanupAsync());

    private async Task CleanupAsync()
    {
        var viewModel = _mainWindow?.DataContext as MainWindowViewModel;
        viewModel?.StopMcp();
        viewModel?.StopEditorBridge();
        var assistantStop = viewModel?.StopAssistantAsync() ?? Task.CompletedTask;
        var settingsWrite = viewModel?.FlushMarketplaceSettingsWritesAsync() ?? Task.CompletedTask;
        if (OperatingSystem.IsWindows()) _updateCloseFilter?.Dispose();
        if (OperatingSystem.IsWindows()) _tray?.Dispose();
        _tray = null;
        try
        {
            try { await assistantStop.ConfigureAwait(false); }
            catch (Exception exception) { Debug.WriteLine("Assistant shutdown: " + exception.Message); }
            if (_taskScheduler is not null) await _taskScheduler.DisposeAsync().ConfigureAwait(false);
            try { await settingsWrite.ConfigureAwait(false); }
            catch (Exception exception) { Debug.WriteLine("Marketplace settings not saved: " + exception.Message); }
        }
        finally
        {
            _directFabClient?.Dispose();
            _fabHttpClient?.Dispose();
            _logger?.Dispose();
        }
    }
}
