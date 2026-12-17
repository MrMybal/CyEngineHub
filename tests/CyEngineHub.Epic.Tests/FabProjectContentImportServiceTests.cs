using System.Text.Json;
using CyEngineHub.Fab.Import;

namespace CyEngineHub.Epic.Tests;

public sealed class FabProjectContentImportServiceTests
{
    [Fact]
    public async Task LiveEditorStrictImportNeverReplacesNewConflict()
    {
        using var temporary = new TemporaryDirectory();
        var source = Directory.CreateDirectory(Path.Combine(temporary.Path, "Pack/Content"));
        await File.WriteAllTextAsync(Path.Combine(source.FullName, "Asset.uasset"), "pack");
        var project = Path.Combine(temporary.Path, "Project/Project.uproject"); Directory.CreateDirectory(Path.GetDirectoryName(project)!);
        await File.WriteAllTextAsync(project, "{}");
        var service = new FabProjectContentImportService();
        var plan = (await service.PrepareAsync(source.FullName, project)) with { AllowReplacement = false };
        var destination = Path.Combine(Path.GetDirectoryName(project)!, "Content/Asset.uasset"); Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        await File.WriteAllTextAsync(destination, "editor-created");
        await Assert.ThrowsAsync<FabContentOperationException>(() => service.ExecuteAsync(plan));
        Assert.Equal("editor-created", await File.ReadAllTextAsync(destination));
    }
    [Fact]
    public async Task ImportPreservesContentLayoutAndBacksUpConflicts()
    {
        using var temporary = new TemporaryDirectory();
        var sourceRoot = Directory.CreateDirectory(Path.Combine(temporary.Path, "FabPack"));
        var sourceContent = Directory.CreateDirectory(Path.Combine(
            sourceRoot.FullName,
            "Content",
            "EnvironmentPack"));
        await File.WriteAllTextAsync(Path.Combine(sourceRoot.FullName, "FabPack.uproject"), "{}");
        await File.WriteAllTextAsync(Path.Combine(sourceContent.FullName, "Asset.uasset"), "new-asset");
        await File.WriteAllTextAsync(Path.Combine(sourceContent.FullName, "Overview.umap"), "new-map");
        await File.WriteAllTextAsync(Path.Combine(sourceContent.FullName, "Ignored.exe"), "not-copied");

        var targetRoot = Directory.CreateDirectory(Path.Combine(temporary.Path, "TargetProject"));
        var targetProject = Path.Combine(targetRoot.FullName, "TargetProject.uproject");
        await File.WriteAllTextAsync(targetProject, "{}");
        var targetPack = Directory.CreateDirectory(Path.Combine(
            targetRoot.FullName,
            "Content",
            "EnvironmentPack"));
        var existing = Path.Combine(targetPack.FullName, "Asset.uasset");
        await File.WriteAllTextAsync(existing, "old-asset");
        var service = new FabProjectContentImportService();

        var plan = await service.PrepareAsync(sourceRoot.FullName, targetProject);

        Assert.Equal(2, plan.Files.Count);
        Assert.Equal(1, plan.ConflictCount);
        Assert.Equal(1, plan.SkippedFileCount);
        var result = await service.ExecuteAsync(plan);

        Assert.Equal(2, result.ImportedFileCount);
        Assert.Equal(1, result.ReplacedFileCount);
        Assert.Equal("new-asset", await File.ReadAllTextAsync(existing));
        Assert.Equal(
            "new-map",
            await File.ReadAllTextAsync(Path.Combine(targetPack.FullName, "Overview.umap")));
        Assert.False(File.Exists(Path.Combine(targetPack.FullName, "Ignored.exe")));
        Assert.NotNull(result.BackupDirectory);
        Assert.Equal(
            "old-asset",
            await File.ReadAllTextAsync(Path.Combine(
                result.BackupDirectory,
                "EnvironmentPack",
                "Asset.uasset")));
        Assert.False(Directory.Exists(Path.Combine(
            targetRoot.FullName,
            "Saved",
            "CyEngineHubFabStaging",
            plan.Id.ToString("N"))));
    }

    [Fact]
    public async Task ExecuteRejectsSourceChangedAfterConfirmation()
    {
        using var temporary = new TemporaryDirectory();
        var sourceContent = Directory.CreateDirectory(Path.Combine(
            temporary.Path,
            "FabPack",
            "Content"));
        var asset = Path.Combine(sourceContent.FullName, "Asset.uasset");
        await File.WriteAllTextAsync(asset, "initial");
        var targetRoot = Directory.CreateDirectory(Path.Combine(temporary.Path, "Target"));
        var targetProject = Path.Combine(targetRoot.FullName, "Target.uproject");
        await File.WriteAllTextAsync(targetProject, "{}");
        var service = new FabProjectContentImportService();
        var plan = await service.PrepareAsync(sourceContent.FullName, targetProject);
        await File.WriteAllTextAsync(asset, "changed-after-plan");

        var exception = await Assert.ThrowsAsync<FabContentOperationException>(
            () => service.ExecuteAsync(plan));

        Assert.Equal("ExecuteImport", exception.Operation);
        Assert.False(File.Exists(Path.Combine(targetRoot.FullName, "Content", "Asset.uasset")));
    }

    [Fact]
    public async Task PrepareRejectsSourceInsideTargetProject()
    {
        using var temporary = new TemporaryDirectory();
        var targetRoot = Directory.CreateDirectory(Path.Combine(temporary.Path, "Target"));
        var targetProject = Path.Combine(targetRoot.FullName, "Target.uproject");
        await File.WriteAllTextAsync(targetProject, "{}");
        var sourceContent = Directory.CreateDirectory(Path.Combine(
            targetRoot.FullName,
            "DownloadedFabPack",
            "Content"));
        await File.WriteAllTextAsync(Path.Combine(sourceContent.FullName, "Asset.uasset"), "asset");

        var exception = await Assert.ThrowsAsync<FabContentOperationException>(
            () => new FabProjectContentImportService().PrepareAsync(
                sourceContent.FullName,
                targetProject));

        Assert.Equal("ValidateRoots", exception.Operation);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PrepareRejectsContentFromNewerEngineVersion(bool utf16)
    {
        using var temporary = new TemporaryDirectory();
        var sourceRoot = Directory.CreateDirectory(Path.Combine(temporary.Path, "FabPack"));
        var sourceContent = Directory.CreateDirectory(Path.Combine(sourceRoot.FullName, "Content"));
        await File.WriteAllTextAsync(
            Path.Combine(sourceRoot.FullName, "FabPack.uproject"),
            "{\"EngineAssociation\":\"5.6\"}");
        await File.WriteAllTextAsync(Path.Combine(sourceContent.FullName, "Asset.uasset"), "asset");
        var targetRoot = Directory.CreateDirectory(Path.Combine(temporary.Path, "Target"));
        var targetProject = Path.Combine(targetRoot.FullName, "Target.uproject");
        await File.WriteAllTextAsync(targetProject, "{/* UE */ \"EngineAssociation\":\"5.5\",}",
            utf16 ? System.Text.Encoding.Unicode : System.Text.Encoding.UTF8);

        var exception = await Assert.ThrowsAsync<FabContentOperationException>(
            () => new FabProjectContentImportService().PrepareAsync(
                sourceRoot.FullName,
                targetProject));

        Assert.Equal("ValidateCompatibility", exception.Operation);
    }

    private static async Task<(string Source, string Project, string Destination)> CreateReplacementAsync(string root)
    {
        var source = Directory.CreateDirectory(Path.Combine(root, "Pack", "Content")).FullName;
        await File.WriteAllTextAsync(Path.Combine(source, "Data.uasset"), "installed");
        var target = Directory.CreateDirectory(Path.Combine(root, "Project", "Content")).FullName;
        var project = Path.Combine(root, "Project", "Project.uproject");
        await File.WriteAllTextAsync(project, "{}");
        var destination = Path.Combine(target, "Data.uasset");
        await File.WriteAllTextAsync(destination, "previous");
        return (source, project, destination);
    }

    [Fact]
    public async Task InvalidDescriptorIsNotTreatedAsAnUnknownVersion()
    {
        using var temporary = new TemporaryDirectory();
        var (source, project, _) = await CreateReplacementAsync(temporary.Path);
        await File.WriteAllTextAsync(project, "{invalid");
        var error = await Assert.ThrowsAsync<FabContentOperationException>(() =>
            new FabProjectContentImportService().PrepareAsync(source, project));
        Assert.Equal("ValidateCompatibility", error.Operation);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task InterruptedImportKeepsBothOriginalFiles(int stopAfter)
    {
        using var temporary = new TemporaryDirectory();
        var (source, project, destination) = await CreateReplacementAsync(temporary.Path);
        var second = Path.Combine(Path.GetDirectoryName(destination)!, "Second.uasset");
        await File.WriteAllTextAsync(second, "also previous");
        await File.WriteAllTextAsync(Path.Combine(source, "Second.uasset"), "replacement");
        var service = new FabProjectContentImportService();
        var plan = await service.PrepareAsync(source, project);
        using var stop = new CancellationTokenSource();
        var progress = new SyncProgress(value =>
        {
            if (value.Completed == stopAfter) stop.Cancel();
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.ExecuteAsync(plan, progress, stop.Token));
        Assert.Equal("previous", await File.ReadAllTextAsync(destination));
        Assert.Equal("also previous", await File.ReadAllTextAsync(second));
        Assert.Empty(await service.LoadHistoryAsync([project]));
    }

    [Fact]
    public async Task ReplayingImportDoesNotConsumeBackupOrInvalidateReceipt()
    {
        using var temporary = new TemporaryDirectory();
        var (source, project, destination) = await CreateReplacementAsync(temporary.Path);
        var service = new FabProjectContentImportService();
        var plan = await service.PrepareAsync(source, project);
        var result = await service.ExecuteAsync(plan);

        await Assert.ThrowsAsync<FabContentOperationException>(() => service.ExecuteAsync(plan));
        Assert.Equal("previous", await File.ReadAllTextAsync(Path.Combine(result.BackupDirectory!, "Data.uasset")));
        await service.ExecuteRollbackAsync(await service.PrepareRollbackAsync(result.Receipt));
        Assert.Equal("previous", await File.ReadAllTextAsync(destination));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task RollbackPreservesEditAfterPreflight(bool cancel, bool replacing)
    {
        using var temporary = new TemporaryDirectory();
        var (source, project, destination) = await CreateReplacementAsync(temporary.Path);
        if (!replacing) File.Delete(destination);
        var service = new FabProjectContentImportService();
        var result = await service.ExecuteAsync(await service.PrepareAsync(source, project));
        var rollback = await service.PrepareRollbackAsync(result.Receipt);
        using var stop = new CancellationTokenSource();
        var progress = new SyncProgress(value =>
        {
            if (value.Completed != 1) return;
            var timestamp = File.GetLastWriteTimeUtc(destination);
            File.WriteAllText(destination, "new edits");
            File.SetLastWriteTimeUtc(destination, timestamp);
            if (cancel) stop.Cancel();
        });

        if (cancel)
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.ExecuteRollbackAsync(rollback, progress, stop.Token));
        else
            await Assert.ThrowsAsync<FabContentOperationException>(() => service.ExecuteRollbackAsync(rollback, progress, stop.Token));
        Assert.Equal("new edits", await File.ReadAllTextAsync(destination));
        if (replacing)
            Assert.Equal("previous", await File.ReadAllTextAsync(Path.Combine(result.BackupDirectory!, "Data.uasset")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InterruptedRollbackRestoresOnlyUnchangedFilesAndRetainsRecoveryData(bool edit)
    {
        using var temporary = new TemporaryDirectory();
        var (source, project, destination) = await CreateReplacementAsync(temporary.Path);
        var service = new FabProjectContentImportService();
        var result = await service.ExecuteAsync(await service.PrepareAsync(source, project));
        var rollback = await service.PrepareRollbackAsync(result.Receipt);
        using var stop = new CancellationTokenSource();
        var progress = new SyncProgress(value =>
        {
            if (value.Completed != 2) return;
            if (edit) File.WriteAllText(destination, "concurrent edit");
            stop.Cancel();
        });

        if (edit)
        {
            var error = await Assert.ThrowsAsync<FabContentOperationException>(() => service.ExecuteRollbackAsync(rollback, progress, stop.Token));
            var recovery = Path.Combine(temporary.Path, "Project", "Saved", "CyEngineHubFabRollbackStaging", rollback.Id.ToString("N"));
            Assert.Contains(recovery, error.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("installed", await File.ReadAllTextAsync(Path.Combine(recovery, "installed", "Data.uasset")));
            Assert.Equal("concurrent edit", await File.ReadAllTextAsync(destination));
        }
        else
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.ExecuteRollbackAsync(rollback, progress, stop.Token));
            Assert.Equal("installed", await File.ReadAllTextAsync(destination));
            await service.ExecuteRollbackAsync(await service.PrepareRollbackAsync(result.Receipt));
            Assert.Equal("previous", await File.ReadAllTextAsync(destination));
        }
    }

    private sealed class SyncProgress(Action<FabProjectImportProgress> report) : IProgress<FabProjectImportProgress>
    {
        public void Report(FabProjectImportProgress value) => report(value);
    }

    [Fact]
    public async Task ReceiptHistoryAndRollbackRestoreTheProject()
    {
        using var temporary = new TemporaryDirectory();
        var sourceContent = Directory.CreateDirectory(Path.Combine(
            temporary.Path,
            "FabPack",
            "Content",
            "Props"));
        await File.WriteAllTextAsync(Path.Combine(sourceContent.FullName, "Chair.uasset"), "new-chair");
        await File.WriteAllTextAsync(Path.Combine(sourceContent.FullName, "Table.uasset"), "new-table");
        var targetRoot = Directory.CreateDirectory(Path.Combine(temporary.Path, "Target"));
        var targetProject = Path.Combine(targetRoot.FullName, "Target.uproject");
        await File.WriteAllTextAsync(targetProject, "{}");
        var targetProps = Directory.CreateDirectory(Path.Combine(
            targetRoot.FullName,
            "Content",
            "Props"));
        var chair = Path.Combine(targetProps.FullName, "Chair.uasset");
        var table = Path.Combine(targetProps.FullName, "Table.uasset");
        await File.WriteAllTextAsync(chair, "old-chair");
        var service = new FabProjectContentImportService();

        var import = await service.ExecuteAsync(
            await service.PrepareAsync(sourceContent.Parent!.FullName, targetProject));
        var history = await service.LoadHistoryAsync([targetProject]);

        var receipt = Assert.Single(history);
        Assert.Equal(import.Receipt.Id, receipt.Id);
        Assert.True(receipt.IsApplied);
        Assert.True(File.Exists(receipt.ReceiptPath));
        Assert.Equal("new-chair", await File.ReadAllTextAsync(chair));
        Assert.Equal("new-table", await File.ReadAllTextAsync(table));

        var plan = await service.PrepareRollbackAsync(receipt);
        var rollback = await service.ExecuteRollbackAsync(plan);

        Assert.Equal(1, rollback.RestoredFileCount);
        Assert.Equal(1, rollback.DeletedFileCount);
        Assert.False(rollback.Receipt.IsApplied);
        Assert.Equal("old-chair", await File.ReadAllTextAsync(chair));
        Assert.False(File.Exists(table));
        var reloadedReceipt = Assert.Single(await service.LoadHistoryAsync([targetProject]));
        Assert.False(reloadedReceipt.IsApplied);
    }

    [Fact]
    public async Task LargeExistingReceiptCanBeReloadedAndRolledBack()
    {
        using var temporary = new TemporaryDirectory();
        var source = Directory.CreateDirectory(Path.Combine(temporary.Path, "Pack", "Content"));
        await File.WriteAllTextAsync(Path.Combine(source.FullName, "Asset.uasset"), "test");
        var project = Path.Combine(Directory.CreateDirectory(Path.Combine(temporary.Path, "Target")).FullName, "Target.uproject");
        await File.WriteAllTextAsync(project, "{}");
        var service = new FabProjectContentImportService();
        var imported = await service.ExecuteAsync(await service.PrepareAsync(source.FullName, project));
        // Exercise the old on-disk boundary without creating thousands of assets on every CI run.
        await File.AppendAllTextAsync(imported.Receipt.ReceiptPath, new string(' ', 8 * 1024 * 1024));
        var restarted = new FabProjectContentImportService();
        var receipt = Assert.Single(await restarted.LoadHistoryAsync([project]));
        var result = await restarted.ExecuteRollbackAsync(await restarted.PrepareRollbackAsync(receipt));
        Assert.Equal(1, result.DeletedFileCount);
        Assert.False(Assert.Single(await restarted.LoadHistoryAsync([project])).IsApplied);
    }

    [Fact]
    public async Task LegacyReceiptHistoryRemainsVisibleAndMigratesOnRollback()
    {
        using var temporary = new TemporaryDirectory();
        var sourceContent = Directory.CreateDirectory(Path.Combine(
            temporary.Path,
            "FabPack",
            "Content"));
        await File.WriteAllTextAsync(Path.Combine(sourceContent.FullName, "Asset.uasset"), "asset");
        var targetRoot = Directory.CreateDirectory(Path.Combine(temporary.Path, "Target"));
        var targetProject = Path.Combine(targetRoot.FullName, "Target.uproject");
        await File.WriteAllTextAsync(targetProject, "{}");
        var service = new FabProjectContentImportService();
        var import = await service.ExecuteAsync(
            await service.PrepareAsync(sourceContent.FullName, targetProject));
        var legacyHistory = Directory.CreateDirectory(Path.Combine(
            targetRoot.FullName,
            "Saved",
            "CyUEHubFabImports"));
        var legacyReceiptPath = Path.Combine(
            legacyHistory.FullName,
            Path.GetFileName(import.Receipt.ReceiptPath));
        File.Move(import.Receipt.ReceiptPath, legacyReceiptPath);

        var legacyReceipt = Assert.Single(await service.LoadHistoryAsync([targetProject]));

        Assert.Equal(legacyReceiptPath, legacyReceipt.ReceiptPath);
        var rollback = await service.ExecuteRollbackAsync(
            await service.PrepareRollbackAsync(legacyReceipt));
        Assert.False(rollback.Receipt.IsApplied);
        Assert.Contains(
            "CyEngineHubFabImports",
            rollback.Receipt.ReceiptPath,
            StringComparison.Ordinal);
        Assert.True(File.Exists(rollback.Receipt.ReceiptPath));
        Assert.False(File.Exists(legacyReceiptPath));
    }

    [Fact]
    public async Task RollbackRejectsAReceiptWithAForgedReceiptPath()
    {
        using var temporary = new TemporaryDirectory();
        var sourceContent = Directory.CreateDirectory(Path.Combine(
            temporary.Path,
            "FabPack",
            "Content"));
        await File.WriteAllTextAsync(Path.Combine(sourceContent.FullName, "Asset.uasset"), "asset");
        var targetRoot = Directory.CreateDirectory(Path.Combine(temporary.Path, "Target"));
        var targetProject = Path.Combine(targetRoot.FullName, "Target.uproject");
        await File.WriteAllTextAsync(targetProject, "{}");
        var service = new FabProjectContentImportService();
        var import = await service.ExecuteAsync(
            await service.PrepareAsync(sourceContent.FullName, targetProject));
        var forgedReceipt = import.Receipt with
        {
            ReceiptPath = Path.Combine(temporary.Path, "forged.json"),
        };

        var exception = await Assert.ThrowsAsync<FabContentOperationException>(
            () => service.PrepareRollbackAsync(forgedReceipt));

        Assert.Equal("PrepareRollback", exception.Operation);
        Assert.True(import.Receipt.IsApplied);
        Assert.True(File.Exists(import.Receipt.ReceiptPath));
    }

    [Fact]
    public async Task RollbackIsBlockedWhenImportedFileWasModified()
    {
        using var temporary = new TemporaryDirectory();
        var sourceContent = Directory.CreateDirectory(Path.Combine(
            temporary.Path,
            "FabPack",
            "Content"));
        await File.WriteAllTextAsync(Path.Combine(sourceContent.FullName, "Asset.uasset"), "imported");
        var targetRoot = Directory.CreateDirectory(Path.Combine(temporary.Path, "Target"));
        var targetProject = Path.Combine(targetRoot.FullName, "Target.uproject");
        await File.WriteAllTextAsync(targetProject, "{}");
        var service = new FabProjectContentImportService();
        var import = await service.ExecuteAsync(
            await service.PrepareAsync(sourceContent.FullName, targetProject));
        var installed = Path.Combine(targetRoot.FullName, "Content", "Asset.uasset");
        await File.WriteAllTextAsync(installed, "user-change");

        var exception = await Assert.ThrowsAsync<FabContentOperationException>(
            () => service.PrepareRollbackAsync(import.Receipt));

        Assert.Equal("PrepareRollback", exception.Operation);
        Assert.Contains("changé", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("user-change", await File.ReadAllTextAsync(installed));
        Assert.True(import.Receipt.IsApplied);
    }

    [Fact]
    public async Task HistoryIgnoresCorruptReceiptFiles()
    {
        using var temporary = new TemporaryDirectory();
        var targetRoot = Directory.CreateDirectory(Path.Combine(temporary.Path, "Target"));
        var targetProject = Path.Combine(targetRoot.FullName, "Target.uproject");
        await File.WriteAllTextAsync(targetProject, "{}");
        var historyDirectory = Directory.CreateDirectory(Path.Combine(
            targetRoot.FullName,
            "Saved",
            "CyEngineHubFabImports"));
        await File.WriteAllTextAsync(Path.Combine(historyDirectory.FullName, "invalid.json"), "{not-json");
        var malformedId = Guid.NewGuid();
        var malformed = new FabImportReceipt(
            malformedId,
            temporary.Path,
            "Malformed",
            targetProject,
            null!,
            [new FabImportedFileReceipt("Asset.uasset", false, 1, DateTimeOffset.UtcNow, new string('0', 64), null, null, null)],
            1,
            null,
            "unknown",
            DateTimeOffset.UtcNow,
            null);
        await File.WriteAllTextAsync(
            Path.Combine(historyDirectory.FullName, $"{malformedId:N}.json"),
            JsonSerializer.Serialize(malformed));

        var history = await new FabProjectContentImportService().LoadHistoryAsync([targetProject]);

        Assert.Empty(history);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"CyEngineHub-FabImportTests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
