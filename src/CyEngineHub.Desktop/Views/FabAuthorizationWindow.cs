using System.Diagnostics.CodeAnalysis;
using CyEngineHub.Desktop.ViewModels;

namespace CyEngineHub.Desktop.Views;

[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "The native browser is disposed when the window closes or reports a failure.")]
public sealed class FabAuthorizationWindow : BrowserWindow
{
    private readonly FabWebAuthorizationRequestEventArgs _request;
    private readonly TaskCompletionSource<FabWebAuthorizationResult?> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly UiTimer _timeout = new() { Interval = TimeSpan.FromMinutes(10) };
    private EpicAuthorizationWebView? _browser;

    public FabAuthorizationWindow(FabWebAuthorizationRequestEventArgs request)
    {
        _request = request;
        Title = $"Connexion {request.ProviderDisplayName} — CyEngineHub";
        Width = 980;
        Height = 800;
        MinWidth = 620;
        MinHeight = 480;
        AddButton("← Retour", () => _browser?.GoBack());
        AddButton("Actualiser", () => _browser?.Reload());
        AddButton("Recommencer la connexion", StartBrowser);
        AddButton("Mode manuel", () => Close(new FabWebAuthorizationResult { UseManualMode = true }));
        AddButton("Annuler", Close);
        Note = "Connectez-vous sur la page officielle. Le code sera récupéré automatiquement. Session privée WebView2 · aucun mot de passe enregistré.";
        Opened += OnOpened;
        Closed += (_, _) =>
        {
            _timeout.Stop();
            _browser?.Dispose();
            _result.TrySetResult(new FabWebAuthorizationResult());
        };
        KeyPressed += key => { if (key == SDL3.SDL.Keycode.Escape) Close(); };
        _timeout.Tick += (_, _) => ShowFailure("Le délai de connexion est dépassé. Fermez cette fenêtre pour réessayer, ou utilisez le mode manuel.");
    }

    public Task<FabWebAuthorizationResult?> ShowDialogAsync(SdlWindow owner)
    {
        Show(owner);
        SDL3.SDL.SetWindowModal(Handle, true);
        return _result.Task;
    }

    public void Close(FabWebAuthorizationResult result)
    {
        _result.TrySetResult(result);
        base.Close();
    }

    private void OnOpened(object? sender, EventArgs args)
        => StartBrowser();

    private void StartBrowser()
    {
        _timeout.Stop();
        SetBrowser(null);
        _browser?.Dispose();
        _browser = null;
        Status = "Initialisation…";
        if (!OperatingSystem.IsWindows())
        {
            ShowFailure("La connexion intégrée nécessite Windows et WebView2. Le mode manuel fonctionne avec votre navigateur.");
            return;
        }
        _browser = new EpicAuthorizationWebView(_request.AuthorizationUri, _request.ProfileDirectory);
        var browser = _browser;
        browser.StatusChanged += (_, message) => { if (ReferenceEquals(_browser, browser)) Status = message; };
        browser.Failed += (_, message) => { if (ReferenceEquals(_browser, browser)) ShowFailure(message); };
        browser.AuthorizationCodeReceived += (_, code) => { if (ReferenceEquals(_browser, browser)) Close(new FabWebAuthorizationResult { Code = code }); };
        browser.CancelRequested += (_, _) => { if (ReferenceEquals(_browser, browser)) Close(new FabWebAuthorizationResult()); };
        SetBrowser(_browser);
        _timeout.Start();
    }

    private void ShowFailure(string message)
    {
        _timeout.Stop();
        SetBrowser(null);
        _browser?.Dispose();
        _browser = null;
        Status = "Connexion automatique indisponible · " + message;
    }
}
