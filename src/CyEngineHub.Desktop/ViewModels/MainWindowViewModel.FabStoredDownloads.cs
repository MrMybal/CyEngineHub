using System.Text.Json;
using CyEngineHub.Fab.Packaging;
using CyEngineHub.Fab.Remote;

namespace CyEngineHub.Desktop.ViewModels;

public sealed partial class MainWindowViewModel
{
    private void RebuildSelectedFabStoredDownloads(string assetId)
    {
        if (SelectedRemoteFabAsset is not { } current ||
            !current.AssetId.Equals(assetId, StringComparison.OrdinalIgnoreCase)) return;

        CancelFabDeletion();
        SelectedFabStoredDownloads.Clear();
        foreach (var stored in StoredCopies(current)
                     .OrderByDescending(item => item.DownloadedAt))
        {
            var sizes = ResolveStoredDownloadSizes(stored);
            SelectedFabStoredDownloads.Add(new FabStoredDownloadViewModel(
                stored.AssetId,
                stored.Version,
                stored.ArtifactId,
                stored.Path,
                stored.Bytes,
                stored.DownloadedAt,
                stored.Source,
                stored.PackageKind,
                stored.StorageMode,
                stored.ManifestPath,
                sizes.UncompressedBytes,
                sizes.StoredBytes,
                OpenFolderAsync,
                DeleteStoredFabDownloadAsync,
                ShowError,
                stored.DerivationName,
                stored.DerivationNotes,
                stored.SourceArtifactId,
                OpenDerivedForInstallationAsync,
                OpenDerivedWorkspaceCreator,
                OpenPackTestCreator,
                stored.EngineVersions));
            if (_fabUpdateReports.TryGetValue(stored.AssetId, out var report) && report.Versions.TryGetValue(stored.Path, out var update))
                SelectedFabStoredDownloads[^1].UpdateLabel = update;
        }
        OnPropertyChanged(nameof(HasSelectedFabStoredDownloads));
    }

    private static (long? UncompressedBytes, long? StoredBytes) ResolveStoredDownloadSizes(
        FabStoredDownloadRecord stored)
    {
        var uncompressedBytes = stored.UncompressedBytes is >= 0 ? stored.UncompressedBytes : null;
        var storedBytes = stored.StoredBytes is >= 0 ? stored.StoredBytes : (stored.Bytes > 0 ? stored.Bytes : (long?)null);
        var manifestPath = stored.ManifestPath;
        if (string.IsNullOrWhiteSpace(manifestPath))
        {
            var candidate = Path.Combine(stored.Path, LibraryPackageService.ManifestFileName);
            if (File.Exists(candidate)) manifestPath = candidate;
        }

        if ((!uncompressedBytes.HasValue || stored.StoredBytes is not >= 0) &&
            !string.IsNullOrWhiteSpace(manifestPath) &&
            File.Exists(manifestPath))
        {
            try
            {
                if (new FileInfo(manifestPath).Length > 1024 * 1024) return (uncompressedBytes, storedBytes);
                using var input = File.OpenRead(manifestPath);
                using var document = JsonDocument.Parse(input);
                var root = document.RootElement;
                if (!uncompressedBytes.HasValue &&
                    root.TryGetProperty("uncompressedBytes", out var rawProperty) &&
                    rawProperty.ValueKind == JsonValueKind.Number && rawProperty.TryGetInt64(out var raw) && raw >= 0)
                {
                    uncompressedBytes = raw;
                }
                if (stored.StoredBytes is not >= 0 &&
                    root.TryGetProperty("storedBytes", out var storedProperty) &&
                    storedProperty.ValueKind == JsonValueKind.Number && storedProperty.TryGetInt64(out var compressed) && compressed >= 0)
                {
                    storedBytes = compressed;
                }
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
            {
                // Les anciens téléchargements restent visibles même si leur sidecar est illisible.
            }
        }

        if (!uncompressedBytes.HasValue &&
            string.Equals(stored.StorageMode, "Uncompressed", StringComparison.OrdinalIgnoreCase))
        {
            uncompressedBytes = stored.Bytes >= 0 ? stored.Bytes : null;
        }
        return (uncompressedBytes, storedBytes);
    }

    private FabStoredDownloadRecord[] _pendingFabDeletion = [];
    public string FabDeletionSummary => $"Supprimer définitivement {_pendingFabDeletion.Length} version(s) de {SelectedRemoteFabAssetTitle} ?" +
        Environment.NewLine + string.Join(Environment.NewLine, _pendingFabDeletion.Select(item => item.Path));

    private IEnumerable<FabStoredDownloadRecord> StoredCopies(RemoteFabAsset asset) =>
        _fabStoredDownloads.Where(item => IsStoredDownloadForAsset(item, asset.AssetId, NormalizeAssetSource(asset)));

    private static bool IsStoredDownloadForAsset(FabStoredDownloadRecord item, string assetId, string source) =>
        string.Equals(item.Source, source, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(item.AssetId, assetId, StringComparison.OrdinalIgnoreCase);

    private void PrepareFabDeletion()
    {
        _pendingFabDeletion = SelectedRemoteFabAsset is { } asset ? StoredCopies(asset).ToArray() : [];
        IsDeleteAllFabDownloadsConfirmationVisible = _pendingFabDeletion.Length > 0;
        OnPropertyChanged(nameof(FabDeletionSummary));
        (ConfirmDeleteAllFabDownloadsCommand as AsyncRelayCommand)?.NotifyCanExecuteChanged();
    }

    private void CancelFabDeletion()
    {
        _pendingFabDeletion = [];
        IsDeleteAllFabDownloadsConfirmationVisible = false;
        (ConfirmDeleteAllFabDownloadsCommand as AsyncRelayCommand)?.NotifyCanExecuteChanged();
    }

    private async Task DeleteStoredFabDownloadAsync(FabStoredDownloadViewModel download)
    {
        var asset = SelectedRemoteFabAsset ?? throw new InvalidOperationException("La fiche a été fermée.");
        var copy = StoredCopies(asset).SingleOrDefault(item =>
            item.AssetId == download.AssetId && item.Source == download.Source &&
            item.ArtifactId == download.ArtifactId && item.Path == download.Path)
            ?? throw new InvalidOperationException("La sélection a changé. Vérifiez la version.");
        CancelFabDeletion();
        await DeleteFabCopiesAsync(asset, [copy], batch: false).ConfigureAwait(true);
        StatusMessage = $"{download.Version} supprimée du stockage local.";
    }

    private async Task DeleteAllSelectedFabDownloadsAsync()
    {
        var copies = _pendingFabDeletion;
        CancelFabDeletion();
        if (SelectedRemoteFabAsset is not { } asset || copies.Length == 0 ||
            !copies.SequenceEqual(StoredCopies(asset)))
            throw new InvalidOperationException("Les versions du produit ont changé. Vérifiez à nouveau la sélection.");

        await DeleteFabCopiesAsync(asset, copies, batch: true).ConfigureAwait(true);
        StatusMessage = $"{copies.Length:N0} version(s) locale(s) de {asset.Title} supprimée(s).";
    }

    private async Task DeleteFabCopiesAsync(RemoteFabAsset asset, FabStoredDownloadRecord[] copies, bool batch)
    {
        // Validate the entire snapshot before removing the first file. Never infer ownership from a title.
        foreach (var copy in copies)
        {
            ValidateOwnedFabDownloadDirectory(copy);
            if (_fabStoredDownloads.Any(other => !ReferenceEquals(other, copy) &&
                (SameWorkspaceKey(other.Path, copy.Path) || IsOwnedChildPath(copy.Path, other.Path) || IsOwnedChildPath(other.Path, copy.Path))))
                throw new InvalidOperationException($"Dossier partagé avec une autre version. Suppression refusée pour {copy.Path}.");
            if (!Directory.Exists(copy.Path)) continue;
            var bridge = copy.StorageMode == "DerivedVariant";
            var requiresManifest = batch || bridge || copy.ArtifactId.StartsWith("derived:", StringComparison.Ordinal) ||
                copy.ManifestPath is not null ||
                File.Exists(Path.Combine(copy.Path, LibraryPackageService.ManifestFileName));
            if (requiresManifest && !LibraryPackageIdentity.Matches(copy.Path, copy.ManifestPath, copy.Source,
                    copy.AssetId, bridge ? copy.SourceArtifactId ?? string.Empty : copy.ArtifactId, bridge))
                throw new InvalidOperationException($"Manifeste absent ou incompatible. Suppression refusée pour {copy.Path}.");
        }

        try
        {
            foreach (var copy in copies)
            {
                if (Directory.Exists(copy.Path)) Directory.Delete(copy.Path, recursive: true);
                _fabStoredDownloads.Remove(copy);
                AppendRawLog("INFO", "Library/Fab", $"Version locale supprimée · {copy.Path}");
            }
        }
        finally
        {
            RebuildSelectedFabStoredDownloads(asset.AssetId);
            await PersistStoredFabDownloadsAsync().ConfigureAwait(true);
        }
    }

    private async Task PersistStoredFabDownloadsAsync()
    {
        await _storedDownloadsPersistenceGate.WaitAsync().ConfigureAwait(true);
        try
        {
            InvalidateLibraryLocalIndex();
            await _settings.SetAsync(
                    FabStoredDownloadsSetting,
                    JsonSerializer.Serialize(_fabStoredDownloads.TakeLast(10_000)))
                .ConfigureAwait(true);
        }
        finally { _storedDownloadsPersistenceGate.Release(); }
        await RefreshPackFootprintsAsync().ConfigureAwait(true);
    }

    private void UpdateStoredFabAssetState(string assetId)
    {
        InvalidateLibraryLocalIndex();
    }

    private void InvalidateLibraryLocalIndex()
    {
        _libraryLocalIndexCreatedAt = DateTimeOffset.MinValue;
        QueueRemoteFabViewRefresh();
    }

    private void ValidateOwnedFabDownloadDirectory(FabStoredDownloadRecord copy)
    {
        var quixel = string.Equals(copy.Source, "Quixel", StringComparison.OrdinalIgnoreCase);
        var managedFolder = copy.ArtifactId.StartsWith("derived:", StringComparison.Ordinal)
            ? "Derived" : quixel ? "Megascans" : "Fab";
        var target = Path.GetFullPath(copy.Path);
        var configuredLocations = quixel ? QuixelLibraryLocations : FabLibraryLocations;
        var managedRoots = configuredLocations.Select(location => location.Path)
            .Append(LibraryDownloadRoot)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => Path.GetFullPath(Path.Combine(path.Trim().Trim('"'), managedFolder)));
        if (copy.StorageMode == "DerivedVariant" && !string.IsNullOrWhiteSpace(UnrealVersionBridgeStorageRoot))
            managedRoots = managedRoots.Append(Path.GetFullPath(UnrealVersionBridgeStorageRoot.Trim().Trim('"')));
        var ownerRoot = managedRoots
            .FirstOrDefault(candidate => IsOwnedChildPath(candidate, target));
        if (ownerRoot is null)
        {
            throw new InvalidOperationException(
                "Suppression refusée : le dossier n’appartient à aucun stockage géré par CyEngineHub.");
        }
        var relative = Path.GetRelativePath(ownerRoot, target);
        if (!Directory.Exists(target)) return;

        if ((File.GetAttributes(ownerRoot) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("La bibliothèque est un lien ou une jonction.");
        var current = ownerRoot;
        foreach (var segment in relative.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);
            if (!Directory.Exists(current)) break;
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidOperationException(
                    "Suppression refusée : le chemin contient un lien ou point de jonction.");
            }
        }
    }

    private static bool IsOwnedChildPath(string root, string target)
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(root), Path.GetFullPath(target));
        return relative.Length > 0 && relative != "." && !Path.IsPathRooted(relative) &&
               !relative.Equals("..", StringComparison.Ordinal) &&
               !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    private async Task SaveStoredFabDownloadAsync(
        RemoteFabAsset asset,
        FabInstallVersionOptionViewModel option,
        DirectFabDownloadResult result)
    {
        _fabStoredDownloads.RemoveAll(item =>
            IsStoredDownloadForAsset(item, asset.AssetId, NormalizeAssetSource(asset)) &&
            string.Equals(item.ArtifactId, option.Version.ArtifactId, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(item.Path, result.DestinationDirectory, StringComparison.OrdinalIgnoreCase));
        _fabStoredDownloads.Add(new FabStoredDownloadRecord(
            asset.AssetId,
            option.Label,
            option.Version.ArtifactId,
            result.DestinationDirectory,
            result.DownloadedBytes,
            result.CompletedAt,
            NormalizeAssetSource(asset),
            result.PackageKind,
            result.StorageMode,
            result.ManifestPath,
            result.UncompressedBytes,
            result.StoredBytes,
            asset.Title,
            EngineVersions: option.Version.EngineVersions.ToArray(),
            SourceManifest: result.SourceManifest));
        _fabUpdateReports.Remove(asset.AssetId);
        await PersistStoredFabDownloadsAsync().ConfigureAwait(true);
        foreach (var card in GetRealizedRemoteFabCards().Where(card =>
                     string.Equals(card.Asset.AssetId, asset.AssetId, StringComparison.OrdinalIgnoreCase) &&
                     string.Equals(NormalizeAssetSource(card.Asset), NormalizeAssetSource(asset), StringComparison.OrdinalIgnoreCase)))
        {
            card.SetStoredLocally(true);
            ApplyFabUpdateReport(card);
        }
        RebuildSelectedFabStoredDownloads(asset.AssetId);
    }

    private sealed record FabStoredDownloadRecord(
        string AssetId,
        string Version,
        string ArtifactId,
        string Path,
        long Bytes,
        DateTimeOffset DownloadedAt,
        string Source = "Fab",
        string PackageKind = "Unknown",
        string StorageMode = "Uncompressed",
        string? ManifestPath = null,
        long? UncompressedBytes = null,
        long? StoredBytes = null,
        string? AssetTitle = null,
        string? DerivationName = null,
        string? DerivationNotes = null,
        string? SourceArtifactId = null,
        string[]? EngineVersions = null,
        DirectFabSourceManifest? SourceManifest = null);
}
