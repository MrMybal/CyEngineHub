using CyEngineHub.Core.Diagnostics;
using System.Text.Json;

namespace CyEngineHub.Unreal.Detection;

public sealed class EpicManifestEngineDiscoverySource : IEngineDiscoverySource
{
    private readonly string _manifestDirectory;

    private readonly IAppLogger _logger;

    public EpicManifestEngineDiscoverySource(string? commonApplicationData = null, IAppLogger? logger = null)
    {
        _logger = logger ?? NullAppLogger.Instance;
        var programData = commonApplicationData
            ?? Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        _manifestDirectory = Path.Combine(
            programData,
            "Epic",
            "EpicGamesLauncher",
            "Data",
            "Manifests");
    }

    internal const string SourceName = "Epic manifests";
    public string Name => SourceName;

    public async Task<IReadOnlyList<EngineCandidate>> DiscoverAsync(
        CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_manifestDirectory))
        {
            return [];
        }

        var candidates = new List<EngineCandidate>();
        foreach (var manifestPath in Directory.EnumerateFiles(
                     _manifestDirectory,
                     "*.item",
                     SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await using var stream = new FileStream(
                    manifestPath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete,
                    16 * 1024,
                    FileOptions.Asynchronous | FileOptions.SequentialScan);
                using var document = await JsonDocument.ParseAsync(
                    stream,
                    cancellationToken: cancellationToken).ConfigureAwait(false);
                var root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                    throw new JsonException("Le manifeste Epic doit contenir un objet JSON.");
                var installLocation = GetString(root, "InstallLocation");
                var appName = GetString(root, "AppName");
                // Installed add-ons (Fab, Quixel Bridge…) share the engine root and its Build.version.
                // Discovery keeps the first candidate per path, so an add-on must never claim it.
                if (string.IsNullOrWhiteSpace(installLocation) ||
                    appName?.StartsWith("UE_", StringComparison.OrdinalIgnoreCase) != true ||
                    !Version.TryParse(appName.AsSpan(3), out var version))
                {
                    continue;
                }

                candidates.Add(new EngineCandidate(
                    installLocation,
                    Name,
                    $"{version.Major}.{version.Minor}",
                    GetString(root, "DisplayName")));
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or JsonException)
            {
                await _logger.WriteAsync(AppLogLevel.Warning, nameof(EpicManifestEngineDiscoverySource),
                    $"Manifeste Epic ignoré · {Path.GetFileName(manifestPath)}", exception, cancellationToken).ConfigureAwait(false);
            }
        }

        return candidates;
    }

    private static string? GetString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}

