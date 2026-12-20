using System.Diagnostics.CodeAnalysis;
using CyEngineHub.Desktop.ViewModels;
using Microsoft.Web.WebView2.Core;
using System.Collections.ObjectModel;
using CyEngineHub.Core.Marketplaces;

namespace CyEngineHub.Desktop.Views;

[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "Browser disposed when this window closes.")]
public sealed class MarketplaceBrowserWindow : BrowserWindow
{
    private readonly MarketplaceBrowserRequestEventArgs _request;
    private readonly MarketplaceWebView _browser;
    private readonly BrowserButton _back;
    private readonly BrowserButton _forward;
    private readonly BrowserButton _lastDownload;
    private string? _lastCompletedPath;
    private event EventHandler<string>? LocalDownloadCompleted;
    private readonly List<MarketplaceBrowserWindow> _popups = [];
    private readonly ObservableCollection<BrowserDownloadViewModel> _downloadRows = [];
    private bool _forceClose;

    public MarketplaceBrowserWindow(MarketplaceBrowserRequestEventArgs request, CoreWebView2Environment? environment = null)
    {
        _request = request;
        Title = request.Name + " — Navigateur CyEngineHub";
        Width = 1280; Height = 860; MinWidth = 700; MinHeight = 480;
        _browser = new MarketplaceWebView(environment is null ? request.InventoryUri : null, request.ProfileDirectory,
            request.GetDownloadDirectory, request.RegisterDownload, environment);
        var library = new BrowserButton { Content = request.SynchronizeFabLibrary is null ? "Mes assets téléchargés" : "Fiches natives / MCP" };
        library.Click += async (_, _) =>
        {
            try { await request.ShowLocalLibrary(null); }
            catch (Exception) { Status = "Impossible d’ouvrir la bibliothèque locale."; }
        };
        Toolbar.Add(library);
        if (request.SynchronizeFabLibrary is not null && environment is null)
        {
            var sync = new BrowserButton { Content = "Synchroniser les fiches Megascans" };
            var stop = new BrowserButton { Content = "Annuler la synchronisation", IsVisible = false };
            CancellationTokenSource? cancellation = null;
            stop.Click += (_, _) => cancellation?.Cancel();
            Closed += (_, _) => cancellation?.Cancel();
            sync.Click += async (_, _) =>
            {
                sync.IsEnabled = false; stop.IsVisible = true;
                cancellation = new CancellationTokenSource();
                try
                {
                    Status = "Synchronisation des fiches acquises · aucun asset téléchargé…";
                    await request.SynchronizeFabLibrary(_browser.ReadFabLibraryPageAsync, cancellation.Token);
                    Status = "Fiches synchronisées : disponibles dans la bibliothèque native et le MCP.";
                }
                catch (OperationCanceledException) { Status = "Synchronisation annulée. Cache précédent conservé."; }
                catch (Exception exception) { Status = exception.Message; }
                finally { cancellation.Dispose(); cancellation = null; sync.IsEnabled = true; stop.IsVisible = false; }
            };
            Toolbar.Add(sync); Toolbar.Add(stop);
        }
        _lastDownload = new BrowserButton { Content = "Voir la fiche du dernier téléchargement", IsEnabled = false };
        _lastDownload.Click += async (_, _) =>
        {
            var path = _lastCompletedPath;
            if (path is null) return;
            _lastDownload.IsEnabled = false;
            try
            {
                // Also retries indexing when the download succeeded but catalogue writing failed.
                await request.RegisterDownload(path);
                await request.ShowLocalLibrary(path);
            }
            catch (Exception) { Status = "Fiche indisponible. Le fichier reste dans son dossier de téléchargement."; }
            finally { _lastDownload.IsEnabled = true; }
        };
        Toolbar.Add(_lastDownload);
        _back = AddButton("←", _browser.Back);
        _forward = AddButton("→", _browser.Forward);
        AddButton("Actualiser", _browser.Reload);
        var isMegascansFab = request.InventoryUri.Host.Equals("www.fab.com", StringComparison.OrdinalIgnoreCase);
        AddButton(isMegascansFab ? "Catalogue Megascans" : "Mon inventaire", () => _browser.Navigate(request.InventoryUri));
        if (isMegascansFab) AddButton("Ma bibliothèque Fab", () => _browser.Navigate(new Uri("https://www.fab.com/library")));
        AddButton("Téléchargements", _browser.ShowDownloads);
        var folder = new BrowserButton { Content = "Dossier des téléchargements" };
        folder.Click += async (_, _) =>
        {
            try { await request.OpenDownloadDirectory(); }
            catch (Exception) { Status = "Dossier indisponible : vérifiez Paramètres → Marketplaces."; }
        };
        Toolbar.Add(folder);
        var external = new BrowserButton { Content = isMegascansFab ? "Catalogue en externe ↗" : "Inventaire en externe ↗" };
        external.Click += async (_, _) =>
        {
            try { await request.OpenExternal(); }
            catch (Exception) { Status = "Impossible d’ouvrir le navigateur externe."; }
        };
        Toolbar.Add(external);
        Downloads = _downloadRows;
        Status = "Initialisation du navigateur interne…";
        Activated += (_, _) =>
        {
            try { Note = "Dossier : " + request.GetDownloadDirectory() + " · Réglable dans Paramètres → Marketplaces. Un sous-dossier par transfert, sans écrasement."; }
            catch (Exception) { Note = "Dossier non disponible ou marketplace désactivée : vérifiez Paramètres → Marketplaces."; }
        };
        _browser.StatusChanged += (_, message) => Status = message;
        _browser.BrowserStateChanged += (_, _) => UpdateButtons();
        _browser.CloseRequested += (_, _) => Close();
        _browser.LocalDownloadCompleted += (_, path) => OnLocalDownloadCompleted(path);
        _browser.DownloadProgressChanged += (_, snapshot) => UpdateDownload(snapshot);
        _browser.CreatePopupAsync = CreatePopupAsync;
        Opened += (_, _) =>
        {
            if (OperatingSystem.IsWindows()) SetBrowser(_browser);
            else Status = "Le navigateur intégré nécessite Windows et Microsoft Edge WebView2.";
        };
        Closing += (_, args) =>
        {
            if (!_forceClose && HasActiveDownloads)
            {
                args.Cancel = true;
                Status = "Téléchargement actif : la fenêtre reste disponible. Terminez ou annulez-le dans Téléchargements avant de fermer.";
            }
        };
        Closed += (_, _) =>
        {
            foreach (var popup in _popups.ToArray()) popup.ForceClose();
            _browser.Dispose();
        };
        UpdateButtons();
    }

    private bool HasActiveDownloads => _browser.ActiveDownloads > 0 || _popups.Any(item => item.HasActiveDownloads);
    public void ForceClose() { _forceClose = true; Close(); }

    private async Task<CoreWebView2?> CreatePopupAsync(CoreWebView2Environment environment)
    {
        var completion = new TaskCompletionSource<CoreWebView2?>(TaskCreationOptions.RunContinuationsAsynchronously);
        UiDispatcher.UIThread.Post(async () =>
        {
            try
            {
                var popup = new MarketplaceBrowserWindow(_request, environment);
                _popups.Add(popup);
                popup.LocalDownloadCompleted += (_, path) => OnLocalDownloadCompleted(path);
                popup.Closed += (_, _) => _popups.Remove(popup);
                popup.Show(this);
                completion.TrySetResult(await popup._browser.Ready);
            }
            catch (Exception) { completion.TrySetResult(null); }
        });
        return await completion.Task;
    }

    private void UpdateDownload(DownloadTelemetrySnapshot snapshot)
    {
        var row = _downloadRows.FirstOrDefault(item => item.FilePath == snapshot.FilePath);
        if (row is null) _downloadRows.Insert(0, new BrowserDownloadViewModel(snapshot));
        else row.Update(snapshot);
    }

    private void OnLocalDownloadCompleted(string path)
    {
        _lastCompletedPath = path;
        _lastDownload.IsEnabled = true;
        LocalDownloadCompleted?.Invoke(this, path);
    }

    private void UpdateButtons()
    {
        _back.IsEnabled = _browser.CanGoBack;
        _forward.IsEnabled = _browser.CanGoForward;
    }
}
