using CyEngineHub.Desktop.ViewModels;
using CyEngineHub.Desktop.Services;

namespace CyEngineHub.Desktop.Views;

public sealed class MainWindow : SdlWindow
{
    private ExtensionHubWindow? _extensionHubWindow;
    private MainWindowViewModel? _viewModel;
    private DocumentationWindow? _documentationWindow;
    public string DocumentationProfileDirectory { get; init; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CyEngineHub", "DocumentationWebView");
    private CancellationTokenSource? _fabAuthorizationCaptureCancellation;
    private FabAuthorizationWindow? _fabAuthorizationWindow;
    private readonly Dictionary<string, MarketplaceBrowserWindow> _marketplaceWindows = new(StringComparer.OrdinalIgnoreCase);

    public MainWindow()
    {
        Title = "CyEngineHub V2 · Alpha";
        Width = 1440; Height = 900; MinWidth = 960; MinHeight = 640;
        Content = new ImGui.ImGuiHost("Main", name =>
        {
            switch (name)
            {
                case "BrowseDerivedSourceFolder": BrowseDerivedSourceFolder(this, new()); break;
                case "BrowseManualEnginePath": BrowseManualEnginePath(this, new()); break;
                case "BrowseSourceEngineTarget": BrowseSourceEngineTarget(this, new()); break;
                case "BrowseEpicEngineTarget": BrowseEpicEngineTarget(this, new()); break;
                case "BrowseNewProjectParentDirectory": BrowseNewProjectParentDirectory(this, new()); break;
                case "BrowseNativeStoreSource": BrowseNativeStoreSource(this, new()); break;
                case "FocusEngineCompilation":
                    Content?.Surface.Workspace?.FocusCompilation(); break;
            }
        });
        DataContextChanged += OnDataContextChanged;
        Closed += OnClosed;
        KeyPressed += key =>
        {
            if (key == SDL3.SDL.Keycode.F1) _viewModel?.ShowContextualDocumentationCommand.Execute(null);
        };
    }

    private void OnDataContextChanged(object? sender, EventArgs args) =>
        AttachViewModel(DataContext as MainWindowViewModel);

    private void AttachViewModel(MainWindowViewModel? viewModel)
    {
        if (_viewModel is not null)
        {
            _viewModel.ExtensionWindowRequested -= OnExtensionWindowRequested;
            _viewModel.DocumentationRequested -= OnDocumentationRequested;
            _documentationWindow?.Close(); _documentationWindow = null;
            _viewModel.FabAuthorizationCaptureRequested -= OnFabAuthorizationCaptureRequested;
            _viewModel.FabWebAuthorizationRequested -= OnFabWebAuthorizationRequested;
            _viewModel.MarketplaceBrowserRequested -= OnMarketplaceBrowserRequested;
            _viewModel.MarketplaceImportRequested -= OnMarketplaceImportRequested;
            _viewModel.MarketplaceLibraryActivated -= OnMarketplaceLibraryActivated;
            foreach (var browser in _marketplaceWindows.Values.ToArray()) browser.ForceClose();
            _marketplaceWindows.Clear();
            _fabAuthorizationWindow?.Close(new FabWebAuthorizationResult());
        }

        _viewModel = viewModel;
        if (_viewModel is not null)
        {
            _viewModel.ExtensionWindowRequested += OnExtensionWindowRequested;
            _viewModel.DocumentationRequested += OnDocumentationRequested;
            _viewModel.FabAuthorizationCaptureRequested += OnFabAuthorizationCaptureRequested;
            _viewModel.FabWebAuthorizationRequested += OnFabWebAuthorizationRequested;
            _viewModel.MarketplaceBrowserRequested += OnMarketplaceBrowserRequested;
            _viewModel.MarketplaceImportRequested += OnMarketplaceImportRequested;
            _viewModel.MarketplaceLibraryActivated += OnMarketplaceLibraryActivated;
        }
    }

    private void OnDocumentationRequested(object? sender, DocumentationRequest request)
    {
        if (_viewModel is not { } model) return;
        try
        {
            if (_documentationWindow is null)
            {
                var location = new Documentation.DocumentationLocation(Path.Combine(AppContext.BaseDirectory, "Documentation"));
                var uri = location.CreateUri(request.Page, model.DocumentationLanguage, request.Anchor, request.Media);
                var profile = DocumentationProfileDirectory;
                _documentationWindow = new(location, uri, profile, link => _launcherForDocumentation(link), language => model.DocumentationLanguage = language);
                _documentationWindow.Closed += (_, _) => { _documentationWindow = null; Activate(); };
                _documentationWindow.Show(this);
            }
            else
            {
                _documentationWindow.Navigate(request.Page, model.DocumentationLanguage, request.Anchor, request.Media);
                if (_documentationWindow.WindowState == WindowState.Minimized) _documentationWindow.WindowState = WindowState.Normal;
                _documentationWindow.Activate();
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException)
        { model.ReportDocumentationError(); }
    }

    private static Task _launcherForDocumentation(Uri uri)
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        return Task.CompletedTask;
    }

    private void OnMarketplaceBrowserRequested(object? sender, MarketplaceBrowserRequestEventArgs request)
    {
        if (_marketplaceWindows.TryGetValue(request.Id, out var existing))
        {
            existing.Show();
            if (existing.WindowState == WindowState.Minimized) existing.WindowState = WindowState.Normal;
            existing.Activate();
            return;
        }
        var window = new MarketplaceBrowserWindow(request);
        _marketplaceWindows.Add(request.Id, window);
        window.Closed += (_, _) => _marketplaceWindows.Remove(request.Id);
        window.Show(this);
    }

    private void OnMarketplaceLibraryActivated(object? sender, EventArgs args)
    {
        // Owned browser windows otherwise remain in front of their native library owner.
        // Minimize instead of closing: ongoing downloads and the WebView session are kept.
        foreach (var browser in _marketplaceWindows.Values) browser.WindowState = WindowState.Minimized;
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    private async void OnMarketplaceImportRequested(object? sender, MarketplaceImportRequestEventArgs args)
    {
        try
        {
            args.Completion.TrySetResult(await SdlPicker.SelectAsync(this, args.SelectDirectory,
                multiple: !args.SelectDirectory,
                title: args.SelectDirectory ? "Ajouter le dossier d’un kit · copie, originaux conservés" :
                    "Ajouter des fichiers téléchargés · originaux conservés sur place",
                packages: !args.SelectDirectory));
        }
        catch (Exception exception) { args.Completion.TrySetException(exception); }
    }

    private void OnClosed(object? sender, EventArgs args)
    {
        _fabAuthorizationCaptureCancellation?.Cancel();
        _fabAuthorizationCaptureCancellation?.Dispose();
        _fabAuthorizationCaptureCancellation = null;
        AttachViewModel(null);
    }

    private async void BrowseDerivedSourceFolder(object? sender, EventArgs args)
    {
        if (_viewModel is null) return;
        await BrowseFolderAsync("Choisir le dossier déjà préparé à enregistrer comme dérivé", path => _viewModel.DerivedSourceFolder = path);
    }

    private void OnFabAuthorizationCaptureRequested(object? sender, EventArgs args)
    {
        _fabAuthorizationCaptureCancellation?.Cancel();
        _fabAuthorizationCaptureCancellation?.Dispose();
        var cancellation = new CancellationTokenSource();
        _fabAuthorizationCaptureCancellation = cancellation;
        _ = CaptureFabAuthorizationAsync(cancellation);
    }

    private async void OnFabWebAuthorizationRequested(object? sender, FabWebAuthorizationRequestEventArgs request)
    {
        _fabAuthorizationCaptureCancellation?.Cancel();
        if (_fabAuthorizationWindow is not null)
        {
            request.Complete(new FabWebAuthorizationResult());
            return;
        }
        try
        {
            var window = new FabAuthorizationWindow(request);
            _fabAuthorizationWindow = window;
            request.Complete(await window.ShowDialogAsync(this) ?? new FabWebAuthorizationResult());
        }
        catch (Exception)
        {
            request.Complete(new FabWebAuthorizationResult { UseManualMode = true });
        }
        finally { _fabAuthorizationWindow = null; }
    }

    private async Task CaptureFabAuthorizationAsync(CancellationTokenSource cancellation)
    {
        try
        {
            var previousText = SDL3.SDL.GetClipboardText();
            for (var attempt = 0; attempt < 240; attempt++)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500), cancellation.Token);
                var currentText = SDL3.SDL.GetClipboardText();
                if (string.IsNullOrWhiteSpace(currentText) ||
                    string.Equals(currentText, previousText, StringComparison.Ordinal))
                {
                    continue;
                }

                previousText = currentText;
                if (_viewModel is not null &&
                    await _viewModel.TryConnectAuthorizationFromClipboardAsync(currentText))
                {
                    return;
                }
            }

            _viewModel?.NotifyFabAuthorizationCaptureTimedOut();
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (ReferenceEquals(_fabAuthorizationCaptureCancellation, cancellation))
            {
                _fabAuthorizationCaptureCancellation.Dispose();
                _fabAuthorizationCaptureCancellation = null;
            }
        }
    }

    private void OnExtensionWindowRequested(object? sender, EventArgs args)
    {
        if (_extensionHubWindow is not null)
        {
            _extensionHubWindow.Activate();
            return;
        }

        _extensionHubWindow = new ExtensionHubWindow { DataContext = DataContext };
        _extensionHubWindow.Closed += (_, _) => _extensionHubWindow = null;
        _extensionHubWindow.Show(this);
    }

    private async void BrowseManualEnginePath(object? sender, EventArgs args)
    {
        if (_viewModel is null)
        {
            return;
        }

        await BrowseFolderAsync("Choisir l’installation du moteur", path => _viewModel.ManualEnginePath = path);
    }

    private async void BrowseSourceEngineTarget(object? sender, EventArgs args)
    {
        if (_viewModel is null)
        {
            return;
        }

        await BrowseFolderAsync("Choisir le dossier cible Unreal Engine", path => _viewModel.SourceEngineTargetDirectory = path);
    }

    private async void BrowseEpicEngineTarget(object? sender, EventArgs args)
    {
        if (_viewModel is null)
        {
            return;
        }

        await BrowseFolderAsync("Choisir le dossier parent du moteur Unreal", path =>
        {
            var selected = _viewModel.SelectedEpicEngineRelease;
            _viewModel.EpicEngineTargetDirectory = Path.Combine(
                path,
                selected?.AppName ?? "UE_Official");
        });
    }

    private async void BrowseNewProjectParentDirectory(object? sender, EventArgs args)
    {
        if (_viewModel is null) return;
        await BrowseFolderAsync("Choisir le dossier parent du nouveau projet", path => _viewModel.NewProjectParentDirectory = path);
    }

    private async void BrowseNativeStoreSource(object? sender, EventArgs args)
    {
        if (_viewModel is null)
        {
            return;
        }

        await BrowseFolderAsync(_viewModel.PendingNativeStoreTitle, path => _viewModel.PendingNativeStorePath = path);
    }

    private Task BrowseFolderAsync(string title, Action<string> apply) => SafeFolderSelection.SelectAsync(async () =>
    {
        return (await SdlPicker.SelectAsync(this, true, title: title)).FirstOrDefault();
    }, apply, message => _viewModel?.ReportFolderSelectionError(message));
}
