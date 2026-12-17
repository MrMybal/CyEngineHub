using System.Reflection;
using System.Text.Json;
using CyEngineHub.Fab.Import;
using CyEngineHub.Desktop.ViewModels;
using CyEngineHub.Fab.Remote;
using CyEngineHub.Fab.Packaging;
using CyEngineHub.Fab.Storage;
using CyEngineHub.Core.Tasks;

static partial class Program
{
    static async Task TestFabReliability(MainWindowViewModel vm)
    {
        var type = typeof(MainWindowViewModel);
        object Invoke(string name, params object?[] args) => type.GetMethod(name, Private)!.Invoke(vm, args)!;
        var client = (FixtureFab)type.GetField("_directFabClient", Private)!.GetValue(vm)!;
        client.FailProductDetails = true;
        var version = new RemoteFabProjectVersion("fixture-v1", [], ["5.5"], ["Windows"]);
        RemoteFabAsset Asset(string id, string title) => new(id, "fab", title, "", "Fab", "assetPack", null, null, [], [version]);
        var first = Asset("demo-A", "Ocean");
        var second = Asset("demo-B", "Forest");
        var third = Asset("demo-C", "For-est!");
        var library = Path.Combine(Output, "Library", "Fab");
        async Task<DirectFabDownloadResult> Save(RemoteFabAsset item, string suffix = "")
        {
            var folder = Directory.CreateDirectory(Path.Combine(library, item.AssetId + suffix)).FullName;
            Directory.CreateDirectory(Path.Combine(folder, "Content"));
            File.WriteAllText(Path.Combine(folder, "Content", "Data.uasset"), "old");
            var result = await LibraryPackageService.PackageAsync(item, version,
                new DirectFabDownloadResult(item.AssetId, item.Title, folder, 1, 3, DateTimeOffset.UtcNow.AddDays(-1)),
                LibraryPackageStorageMode.Uncompressed);
            await (Task)Invoke("SaveStoredFabDownloadAsync", item, new FabInstallVersionOptionViewModel(version, true), result);
            return result;
        }
        void Open(RemoteFabAsset item)
        {
            using var card = (RemoteFabAssetCardViewModel)Invoke("CreateRemoteAssetCard", item);
            card.OpenDetailsCommand.Execute(null);
        }
        Open(second);
        await Save(second);
        var oldResult = await Save(first);
        Check(vm.SelectedFabStoredDownloads.Single().AssetId == second.AssetId,
            "A background download cannot populate another product's deletion list");
        await Save(third);
        Open(second);
        Check(vm.SelectedFabStoredDownloads.Single().AssetId == second.AssetId,
            "Similar titles do not merge distinct product identifiers");
        vm.RequestDeleteAllFabDownloadsCommand.Execute(null);
        Check(vm.IsDeleteAllFabDownloadsConfirmationVisible && vm.FabDeletionSummary.Contains(Path.Combine(library, second.AssetId)),
            "Deletion preview identifies the actual package directory");
        Open(first);
        Check(!vm.IsDeleteAllFabDownloadsConfirmationVisible && !vm.ConfirmDeleteAllFabDownloadsCommand.CanExecute(null),
            "Switching products invalidates the deletion snapshot");

        Open(second);
        vm.RequestDeleteAllFabDownloadsCommand.Execute(null);
        await Save(second, "-another");
        Check(!vm.IsDeleteAllFabDownloadsConfirmationVisible, "A new version invalidates the old confirmation");
        var folder = Path.Combine(library, second.AssetId);
        var manifest = Path.Combine(folder + "-another", LibraryPackageService.ManifestFileName);
        var original = File.ReadAllText(manifest);
        File.WriteAllText(manifest, original.Replace(second.AssetId, third.AssetId));
        vm.RequestDeleteAllFabDownloadsCommand.Execute(null);
        var refused = false;
        try { await (Task)Invoke("DeleteAllSelectedFabDownloadsAsync"); }
        catch (InvalidOperationException error) when (error.Message.Contains("Manifeste")) { refused = true; }
        Check(refused && Directory.Exists(folder) && File.Exists(manifest), "All manifests are checked before the first deletion");
        File.WriteAllText(manifest, original);
        vm.RequestDeleteAllFabDownloadsCommand.Execute(null);
        await (Task)Invoke("DeleteAllSelectedFabDownloadsAsync");
        Check(!Directory.Exists(folder) && !Directory.Exists(folder + "-another") &&
            Directory.Exists(Path.Combine(library, first.AssetId)) && Directory.Exists(Path.Combine(library, third.AssetId)) &&
            vm.SelectedFabStoredDownloads.Count == 0, "Batch deletion only removes the confirmed product's two copies");

        vm.OpenFabInstallOptionsCommand.Execute(null);
        vm.BypassFabInstallChecks = true;
        Open(first);
        vm.OpenFabInstallOptionsCommand.Execute(null);
        Check(!vm.BypassFabInstallChecks && vm.SelectedFabStoredDownloads.Single().AssetId == first.AssetId,
            "Force installation is reset and the other product remains indexed");
        var target = vm.FabInstallTargets.Single();
        Check(Path.GetFullPath(target.Path) == Path.Combine(Output, "Project"), "Installation target is the isolated project");
        target.IsSelected = true;
        vm.FabInstallTargetSearchQuery = "not-a-project";
        Check(vm.HasHiddenFabInstallTargets && !vm.InstallSelectedFabVersionsCommand.CanExecute(null),
            "Search cannot silently install to a hidden project");
        vm.BypassFabInstallChecks = true;
        vm.InstallSelectedFabVersionsCommand.Execute(null);
        var destination = Path.Combine(target.Path, "Content", "Data.uasset");
        Check(!vm.InstallSelectedFabVersionsCommand.CanExecute(null) && !vm.IsFabTargetInstallationActive && !File.Exists(destination),
            "Force mode cannot bypass selection review");
        vm.RevealFabInstallTargetsCommand.Execute(null);
        Check(!vm.HasHiddenFabInstallTargets && vm.FilteredFabInstallTargets.First() == target && target.IsSelected &&
            vm.InstallSelectedFabVersionsCommand.CanExecute(null), "Review reveals the selected target without installing");
        vm.BypassFabInstallChecks = false;
        vm.ShowFabProjectInstallTargets = false;
        Check(vm.HasHiddenFabInstallTargets && !vm.InstallSelectedFabVersionsCommand.CanExecute(null),
            "Target type filters also block hidden selections");
        vm.RevealFabInstallTargetsCommand.Execute(null);

        var incompatible = new FabInstallTargetOptionViewModel("fixture-incompatible", "Another project", "Project",
            target.Path, "4.27", false, false, LibraryPackageContentKind.CodePlugin, [], project: target.Project) { IsSelected = true };
        vm.FabInstallTargets.Add(incompatible);
        vm.ShowOnlyCompatibleFabTargets = true;
        Check(!incompatible.IsVisible && vm.HasHiddenFabInstallTargets && !vm.InstallSelectedFabVersionsCommand.CanExecute(null),
            "Compatibility filtering also requires reviewing hidden selections");
        vm.RevealFabInstallTargetsCommand.Execute(null);
        vm.FabInstallTargets.Remove(incompatible);
        vm.ShowOnlyCompatibleFabTargets = true;
        vm.ShowOnlyCompatibleFabTargets = false;

        var journalPath = Path.Combine(Output, "test-queue.json");
        var journalField = type.GetField("_downloadJournal", Private)!;
        var storage = new MarketplaceStorageProfile("Fab", Output, Output, [new(library)]);
        var id = "Fab:" + first.AssetId + ":" + version.ArtifactId;
        async Task<string?> Resume(string state, DateTimeOffset created, DirectFabDownloadResult? result = null)
        {
            var pending = new { Asset = first, Version = version, Storage = storage, Mode = 0,
                CreatedAt = created, State = state, Result = result };
            File.WriteAllText(journalPath, JsonSerializer.Serialize(new Dictionary<string, object> { [id] = pending }));
            journalField.SetValue(vm, Activator.CreateInstance(journalField.FieldType, journalPath));
            client.FailNextDownload = true;
            await (Task)Invoke("ResumeLibraryDownloadsAsync", true);
            var deadline = DateTime.UtcNow.AddSeconds(15);
            while (vm.IsFabDownloadActive && DateTime.UtcNow < deadline) await Task.Delay(25);
            using var queue = JsonDocument.Parse(File.ReadAllText(journalPath));
            return queue.RootElement.GetProperty(id).GetProperty("State").GetString();
        }
        Check(await Resume("Pending", DateTimeOffset.UtcNow) == "Failed" && client.DownloadCalls == 1,
            "A new request is retried and cannot claim success from an older local copy");
        Check(await Resume("Failed", DateTimeOffset.UtcNow, oldResult) == "Failed" && client.DownloadCalls == 2,
            "A result older than the request cannot complete a retry");
        Check(await Resume("Pending", oldResult.CompletedAt.AddMinutes(-1), oldResult) == "Completed" && client.DownloadCalls == 2,
            "A verified result for this request completes without another download");

        var service = new FabProjectContentImportService();
        var project = Path.Combine(target.Path, "Fixture.uproject");
        var import = await service.ExecuteAsync(await service.PrepareAsync(Path.Combine(library, first.AssetId, "Content"), project));
        var rollback = await service.PrepareRollbackAsync(import.Receipt);
        type.GetField("_pendingFabRollback", Private)!.SetValue(vm, rollback);
        var scheduler = (HubTaskScheduler)type.GetField("_taskScheduler", Private)!.GetValue(vm)!;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var install = scheduler.Enqueue(new HubTaskDefinition("Fab", "Fixture install", async (_, token) =>
            { started.SetResult(); await release.Task.WaitAsync(token); })
            { IsInstallation = true, Resources = new() { ExclusivePaths = new[] { target.Path } } });
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Task undo;
        try
        {
            undo = (Task)Invoke("ConfirmFabRollbackAsync");
            var snapshot = scheduler.GetSnapshot().Single(task => task.Links.Any(link => link.Kind == "project" && link.Id == project));
            Check(snapshot.Status == HubTaskStatus.Queued && File.Exists(destination),
                "A real rollback waits while an installation holds the same project");
        }
        finally { release.TrySetResult(); }
        await Task.WhenAll(install.Completion, undo).WaitAsync(TimeSpan.FromSeconds(10));
        Check(!File.Exists(destination), "The queued rollback runs once the project is released");
    }
}
