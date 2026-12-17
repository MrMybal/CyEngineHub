using System.Text.Json;

namespace CyEngineHub.Fab.Packaging;

public static class LibraryPackageIdentity
{
    // Bridge manifests identify the source artifact. Native library manifests identify the stored copy.
    public static bool Matches(string directory, string? manifestPath, string source, string assetId,
        string artifactId, bool bridge = false)
    {
        if (string.IsNullOrWhiteSpace(assetId) || string.IsNullOrWhiteSpace(artifactId)) return false;
        try
        {
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
            var path = Path.GetFullPath(manifestPath ?? Path.Combine(root, LibraryPackageService.ManifestFileName));
            var name = Path.GetFileName(path);
            if (!string.Equals(Path.GetDirectoryName(path), root, OperatingSystem.IsWindows()
                    ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal) ||
                (bridge ? name is not ("cyenginehub-derived-variant.json" or "cyenginehub-relocated-variant.json")
                        : name != LibraryPackageService.ManifestFileName)) return false;

            var info = new FileInfo(path);
            if (!info.Exists || info.Length is 0 or > 16 * 1024 * 1024 || (info.Attributes & FileAttributes.ReparsePoint) != 0)
                return false;
            using var stream = info.OpenRead();
            using var json = JsonDocument.Parse(stream);
            var data = json.RootElement;
            bool Same(string key, string expected) =>
                data.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String &&
                string.Equals(value.GetString(), expected, StringComparison.OrdinalIgnoreCase);
            return data.ValueKind == JsonValueKind.Object && Same("assetId", assetId) &&
                Same("artifactId", artifactId) && (bridge || Same("source", source));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            return false;
        }
    }
}
