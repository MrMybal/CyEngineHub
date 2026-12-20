using CyEngineHub.Desktop.Documentation;

namespace CyEngineHub.Desktop.Views;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "The native view is disposed by the window Closed event.")]
public sealed class DocumentationWindow : BrowserWindow
{
    private readonly DocumentationLocation _location;
    private readonly DocumentationWebView? _view;
    private readonly Func<Uri, Task> _open;
    private Uri _uri;
    public DocumentationWindow(DocumentationLocation location, Uri uri, string profile, Func<Uri, Task> open, Action<string> languageChanged)
    {
        _location = location; _uri = uri; _open = open;
        Title = "CyEngineHub · Documentation / Aide"; Width = 1280; Height = 850; MinWidth = 640; MinHeight = 480;
        AddButton("Back", () => _view?.GoBack());
        AddButton("Forward", () => _view?.GoForward());
        AddButton("Open in browser", () => _ = _open(_uri));
        AddButton("Return to app", Close);
        SetLanguage(uri.Fragment.Split('/').ElementAtOrDefault(1));
        if (OperatingSystem.IsWindows())
        {
            _view = new(location, uri, profile);
            _view.Failed += (_, message) => Status = message;
            _view.ExternalLinkRequested += (_, link) => _ = _open(link);
            _view.SourceChanged += (_, link) => { _uri = link; var locale = link.Fragment.Split('/').ElementAtOrDefault(1); if (locale is "en" or "fr") { SetLanguage(locale); languageChanged(locale); } };
            Opened += (_, _) => SetBrowser(_view);
        }
        else Status = "Use Open in browser to read the bundled file:// documentation on this platform.";
        Closed += (_, _) => Dispose();
    }
    private void SetLanguage(string? language)
    {
        var fr = language == "fr";
        Toolbar[0].Content = fr ? "Précédent" : "Back";
        Toolbar[1].Content = fr ? "Suivant" : "Forward";
        Toolbar[2].Content = fr ? "Ouvrir dans le navigateur" : "Open in browser";
        Toolbar[3].Content = fr ? "Retour au Hub" : "Return to app";
        Status = fr ? "Documentation locale · F1" : "Local documentation · F1";
    }

    public void Navigate(string page, string language, string? anchor = null, string? media = null)
    { _uri = _location.CreateUri(page, language, anchor, media); _view?.Navigate(_uri); }
    private void Dispose() => _view?.Dispose();
}
