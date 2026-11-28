using System.Globalization;
using System.Text.Json;

namespace CyEngineHub.Updates;

/// <summary>The installed engine selects, verifies, downloads and applies every release.</summary>
public sealed class CyInstallerUpdateService : IApplicationUpdateService
{
    public const string ApplicationId = "mrmybal.cyenginehub";
    public const string DefaultRepository = "MrMybal/CyEngineHub";
    private static readonly string[] JsonArguments = ["--json"];
    private static readonly string[] AppSelector = ["--app", ApplicationId];
    private static readonly SemaphoreSlim Operations = new(1, 1);
    private readonly string _root, _engineDirectory;
    private readonly ICyInstallerProcessRunner _runner;
    private int _windowOpen;
    public CyInstallerUpdateService(string installationRoot, bool developmentBuild = false, ICyInstallerProcessRunner? runner = null)
    {
        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installationRoot));
        _engineDirectory = Path.Combine(_root, "_cyinstall");
        _runner = runner ?? new CyInstallerProcessRunner();
        IsDevelopmentBuild = developmentBuild;
    }
    public bool IsDevelopmentBuild { get; }
    public bool IsUpdateWindowOpen => Volatile.Read(ref _windowOpen) != 0;
    public string SourceRepository
    {
        get
        {
            try { using var m = JsonDocument.Parse(File.ReadAllText(Path.Combine(_engineDirectory, "cyinstaller.json")));
                return m.RootElement.GetProperty("source").GetProperty("github").GetString() ?? DefaultRepository; }
            catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException or InvalidOperationException) { return DefaultRepository; }
        }
    }
    public bool IsManaged
    {
        get
        {
            if (!File.Exists(Executable(false)) || !File.Exists(Executable(true)) ||
                IsLinked(_root) || IsLinked(_engineDirectory) || IsLinked(Executable(false)) || IsLinked(Executable(true))) return false;
            try
            {
                using var receipt = JsonDocument.Parse(File.ReadAllText(Path.Combine(_engineDirectory, "app-install.json")));
                using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(_engineDirectory, "cyinstaller.json")));
                var id = receipt.RootElement.GetProperty("app_id").GetString();
                var directory = receipt.RootElement.GetProperty("install_dir").GetString()!;
                var portable = receipt.RootElement.TryGetProperty("portable", out var mode) && mode.ValueKind == JsonValueKind.True;
                if (portable)
                {
                    using var marker = JsonDocument.Parse(File.ReadAllText(Path.Combine(_engineDirectory, "portable.json")));
                    if (directory != "." || marker.RootElement.GetProperty("portable_format").GetInt32() != 1 ||
                        marker.RootElement.GetProperty("app_id").GetString() != ApplicationId) return false;
                }
                else if (!Path.IsPathFullyQualified(directory) || File.Exists(Path.Combine(_engineDirectory, "portable.json"))) return false;
                var recordedRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory, _root));
                return id == ApplicationId && manifest.RootElement.GetProperty("app").GetProperty("id").GetString() == id &&
                    string.Equals(recordedRoot, _root, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
            }
            catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException or ArgumentException or InvalidOperationException or UnauthorizedAccessException) { return false; }
        }
    }
    private static bool IsLinked(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
    private string Executable(bool ui) => Path.Combine(_engineDirectory,
        (ui ? "cyinstall-ui" : "cyinstall") + (OperatingSystem.IsWindows() ? ".exe" : ""));
    private void RequireInstallation()
    {
        if (!IsManaged) throw new ApplicationUpdateException(IsDevelopmentBuild
            ? "Build de développement : installez le setup CyInstaller dans un dossier d’essai pour tester les mises à jour."
            : "Installation CyInstaller absente ou endommagée. Utilisez le setup officiel dans un dossier vide distinct, ou réparez une installation déjà gérée. Vos données sont conservées.");
    }
    public async Task<ApplicationUpdateCheck> CheckForUpdateAsync(bool automatic, CancellationToken cancellationToken = default)
    {
        var result = await RunAsync(automatic ? ["check", "--auto"] : ["check"], [0, 100, 102], cancellationToken).ConfigureAwait(false);
        ApplicationRelease? release = null;
        if (result.GetProperty("code").GetInt32() is 100 or 102)
        {
            var version = result.GetProperty("latest_version").GetString()!;
            var notes = result.TryGetProperty("changelog", out var changes)
                ? string.Join("\n\n", changes.EnumerateArray().Select(c => "## " + c.GetProperty("version").GetString() + "\n" + c.GetProperty("notes").GetString())) : "";
            var uri = new Uri(result.GetProperty("release_url").GetString()!);
            if (uri.Scheme != Uri.UriSchemeHttps) throw new ApplicationUpdateException("Lien de release CyInstaller invalide.");
            DateTimeOffset? date = result.TryGetProperty("released_at", out var at) && DateTimeOffset.TryParse(at.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;
            release = new("v" + version, "CyEngineHub " + version, notes, uri, date, !result.TryGetProperty("warning", out _));
        }
        return new(release, result.GetProperty("status").GetString() ?? "unknown", Flag(result, "offline"), Flag(result, "cached"));
    }
    private static bool Flag(JsonElement value, string name) => value.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.True;
    public async Task<ApplicationUpdatePreferences> GetPreferencesAsync(CancellationToken cancellationToken = default)
    {
        var auto = await RunAsync(["config", "get", "auto_check"], [0], cancellationToken).ConfigureAwait(false);
        var channel = await RunAsync(["config", "get", "channel"], [0], cancellationToken).ConfigureAwait(false);
        return new(auto.GetProperty("value").GetBoolean(), channel.GetProperty("value").GetString() == "beta");
    }
    public async Task SavePreferencesAsync(ApplicationUpdatePreferences preferences, CancellationToken cancellationToken = default)
    {
        await RunAsync(["config", "set", "auto_check", preferences.AutoCheck ? "true" : "false"], [0], cancellationToken).ConfigureAwait(false);
        await RunAsync(["config", "set", "channel", preferences.IncludePrereleases ? "beta" : "stable"], [0], cancellationToken).ConfigureAwait(false);
    }
    private static string[] WindowArguments(string command) => command == "startup"
        ? ["startup", "--app", ApplicationId, "--wait-pid", Environment.ProcessId.ToString(CultureInfo.InvariantCulture), "--relaunch"]
        : ["update", "ui", "--app", ApplicationId, "--wait-pid", Environment.ProcessId.ToString(CultureInfo.InvariantCulture), "--relaunch"];
    public async Task OpenUpdateWindowAsync(CancellationToken cancellationToken = default)
    {
        RequireInstallation();
        if (!await Operations.WaitAsync(0, cancellationToken).ConfigureAwait(false)) throw new ApplicationUpdateException("Une opération CyInstaller est déjà en cours.");
        Interlocked.Exchange(ref _windowOpen, 1);
        try
        {
            var result = await _runner.RunAsync(Executable(true), _engineDirectory, WindowArguments("update"), true, cancellationToken).ConfigureAwait(false);
            if (result.ExitCode is not (0 or 6 or 101)) throw Failure(result);
        }
        finally { Interlocked.Exchange(ref _windowOpen, 0); Operations.Release(); }
    }
    public async Task<bool> StartupAsync(CancellationToken cancellationToken = default)
    {
        if (!IsManaged && IsDevelopmentBuild) return false;
        var result = await RunAsync(["startup"], [0, 103], cancellationToken).ConfigureAwait(false);
        if (result.GetProperty("code").GetInt32() != 103) return false;
        _runner.StartDetached(Executable(true), _engineDirectory, WindowArguments("startup"));
        return true; // Caller must save work and close normally.
    }
    public async Task ConfirmStartupAsync(CancellationToken cancellationToken = default)
    {
        if (!IsManaged && IsDevelopmentBuild) return;
        await RunAsync(["confirm"], [0], cancellationToken).ConfigureAwait(false);
    }
    private async Task<JsonElement> RunAsync(string[] arguments, int[] acceptedCodes, CancellationToken cancellationToken)
    {
        RequireInstallation();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        await Operations.WaitAsync(timeout.Token).ConfigureAwait(false);
        try
        {
            var args = JsonArguments.Concat(arguments).Concat(AppSelector).ToArray();
            var result = await _runner.RunAsync(Executable(false), _engineDirectory, args, false, timeout.Token).ConfigureAwait(false);
            return ParseResult(result, acceptedCodes);
        }
        finally { Operations.Release(); }
    }
    public static JsonElement ParseResult(CyInstallerProcessResult process, IReadOnlyCollection<int> acceptedCodes)
    {
        JsonElement? last = null;
        try
        {
            foreach (var line in process.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                using var doc = JsonDocument.Parse(line);
                if (doc.RootElement.TryGetProperty("type", out var type) && type.GetString() == "result") last = doc.RootElement.Clone();
            }
        }
        catch (JsonException e) { throw new ApplicationUpdateException("Réponse JSON CyInstaller invalide.", e); }
        if (last is not { } result || !result.TryGetProperty("v", out var protocol) || protocol.GetInt32() != 1 ||
            !result.TryGetProperty("code", out var code) || code.GetInt32() != process.ExitCode)
            throw new ApplicationUpdateException("CyInstaller n’a pas fourni de résultat final cohérent. " + process.Error);
        if (!acceptedCodes.Contains(process.ExitCode)) throw Failure(process, result);
        return result;
    }
    private static ApplicationUpdateException Failure(CyInstallerProcessResult process, JsonElement result = default) => new(
        "CyInstaller (code " + process.ExitCode.ToString(CultureInfo.InvariantCulture) + ") : " +
        (result.ValueKind == JsonValueKind.Object && result.TryGetProperty("message", out var message) ? message.GetString() : process.Error));
}
