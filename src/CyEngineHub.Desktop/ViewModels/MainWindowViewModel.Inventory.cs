using CyEngineHub.Storage.Models;
using CyEngineHub.Toolchains.Models;
using CyEngineHub.Unreal.Detection;

namespace CyEngineHub.Desktop.ViewModels;

public sealed partial class MainWindowViewModel
{
    // Only trim the in-memory view. A disconnected drive can come back later.
    private StorageSnapshot CurrentStorage(StorageSnapshot snapshot, HashSet<string>? missing = null)
    {
        var roots = Engines.Where(card => card.IsInstallationAvailable).Select(card => card.Path)
            .Concat(LocalEngineInstallations.Select(card => card.Installation.RootPath))
            .Select(Path.TrimEndingDirectorySeparator).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (missing != null) roots.ExceptWith(missing);
        var entries = snapshot.Entries.Where(entry =>
            entry.Category is not (StorageCategory.EngineInstallation or StorageCategory.EngineDerivedDataCache) ||
            roots.Contains(Path.TrimEndingDirectorySeparator(entry.OwnerRoot))).ToArray();
        return entries.Length == snapshot.Entries.Count ? snapshot : snapshot with { Entries = entries };
    }

    private ToolchainSnapshot CurrentToolchains(ToolchainSnapshot snapshot, HashSet<string>? missing = null)
    {
        var active = Engines.Where(card => card.IsInstallationAvailable && missing?.Contains(card.Path) != true)
            .Select(card => (card.Engine.Id, Version: card.Engine.Version.ToString())).ToHashSet();
        var ids = active.Select(engine => engine.Id).ToHashSet();
        foreach (var old in snapshot.Engines.Where(engine => !active.Contains((engine.EngineId, engine.EngineVersion))))
            ids.Remove(old.EngineId);
        var checks = snapshot.Engines.Where(engine => active.Contains((engine.EngineId, engine.EngineVersion))).ToArray();
        var installed = snapshot.Installations.Where(item =>
            !item.Details.TryGetValue("EngineId", out var id) || ids.Contains(id)).ToArray();
        return checks.Length == snapshot.Engines.Count && installed.Length == snapshot.Installations.Count
            ? snapshot : snapshot with { Engines = checks, Installations = installed };
    }

    private async Task RecheckInventoryAsync()
    {
        var unreal = Engines.Select(card => card.Engine).ToArray();
        var local = LocalEngineInstallations.Select(card => card.Installation.RootPath).ToArray();
        var missing = await Task.Run(() => unreal.Where(engine => !EngineCatalogValidation.IsPresent(engine))
            .Select(engine => engine.RootPath).Concat(local.Where(root => !Directory.Exists(root)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase)).ConfigureAwait(true);
        ReconcileEngineInventory(missing);
    }

    private void ReconcileEngineInventory(HashSet<string>? missing = null)
    {
        if (_currentStorageSnapshot is { } storage && CurrentStorage(storage, missing) is var filtered && filtered != storage)
        {
            CancelPendingStorageCleanup();
            ReplaceStorageSnapshot(filtered);
            StorageStatusSummary = $"{StorageEntries.Count} emplacement(s) · mesures du {storage.RefreshedAt.ToLocalTime():g}";
        }
        if (_currentToolchainSnapshot is { } tools && CurrentToolchains(tools, missing) is var current && current != tools)
        {
            ReplaceToolchainSnapshot(current);
            ToolchainStatusSummary = $"Diagnostic du {tools.RefreshedAt.ToLocalTime():g} · {ToolchainProblemCount} problème(s) · relancez l’analyse pour les nouveaux moteurs.";
        }
    }
}
