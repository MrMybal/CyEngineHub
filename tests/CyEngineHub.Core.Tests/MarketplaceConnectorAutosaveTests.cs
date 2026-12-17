using CyEngineHub.Core.Settings;
using CyEngineHub.Desktop.ViewModels;
using CyEngineHub.Extensions;

namespace CyEngineHub.Core.Tests;

public sealed class MarketplaceConnectorAutosaveTests
{
    private static readonly string[] ExpectedPaths = ["first", "last", "last"];
    private static MarketplaceConnectorViewModel Create(Func<MarketplaceConnectorSettings, Task> save) => new(
        new HubExtensionSnapshot(new HubExtensionManifest
        {
            Id = "test", DisplayName = "Test",
            Marketplace = new HubMarketplaceDescriptor { InventoryUrl = "https://example.com/inventory" }
        }, "", HubExtensionOrigin.BuiltIn, HubExtensionHealth.Ready, null),
        true, "initial", _ => Task.CompletedTask, () => Task.CompletedTask, _ => { }, save);

    [Fact]
    public async Task NewConnectorKeepsFolderModeWhenAnUnrelatedFieldChanges()
    {
        MarketplaceConnectorSettings? saved = null;
        var vm = Create(snapshot => { saved = snapshot; return Task.CompletedTask; });
        Assert.Equal("Uncompressed", vm.SelectedCompressionOption.StorageMode);
        Assert.Equal("Dossier sans compression", vm.SelectedCompressionOption.DisplayLabel);
        Assert.Equal("ZIP sans compression", vm.CompressionOptions.Single(item => item.StorageMode == "ZipStore").DisplayLabel);
        vm.DownloadDirectory = "another";
        await vm.PendingWrite;
        Assert.Equal("Uncompressed", saved!.Compression);
    }

    [Theory]
    [InlineData(null, "Uncompressed")]
    [InlineData("{}", "Uncompressed")]
    [InlineData("{\"Compression\":\"invalid\"}", "Uncompressed")]
    [InlineData("{\"Compression\":\"ZipFastest\"}", "ZipFastest")]
    [InlineData("{\"Compression\":\"ZipStore\"}", "ZipStore")]
    [InlineData("{\"Compression\":\"Uncompressed\"}", "Uncompressed")]
    public async Task ConnectorStorageUsesFoldersUnlessAnArchiveWasSelected(string? json, string expected)
    {
        var store = new MarketplaceConnectorSettingsStore(new ReadOnlySettings(json));
        var settings = await store.LoadAsync("fixture", Path.GetTempPath());
        Assert.Equal(expected, settings.Compression);
    }

    private sealed class ReadOnlySettings(string? json) : ISettingsStore
    {
        public Task<string?> GetAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(key.EndsWith(".settings.v2", StringComparison.Ordinal) ? json : null);
        public Task SetAsync(string key, string value, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Loading a preference must not write it.");
    }

    [Fact]
    public async Task InitializationDoesNotOverwriteSavedSettingsAndEditsKeepOrder()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var writes = new List<MarketplaceConnectorSettings>();
        var vm = Create(async snapshot =>
        {
            if (snapshot.DownloadDirectory == "first")
            {
                started.SetResult();
                await release.Task;
            }
            writes.Add(snapshot);
        });
        Assert.Empty(writes);
        vm.DownloadDirectory = "first";
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        vm.DownloadDirectory = "last";
        vm.IsEnabled = false;
        release.SetResult();
        await vm.PendingWrite.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(ExpectedPaths, writes.Select(item => item.DownloadDirectory));
        Assert.False(writes[^1].Enabled);
    }

    [Fact]
    public async Task AFailedDraftDoesNotPreventSavingCorrection()
    {
        MarketplaceConnectorSettings? saved = null;
        var vm = Create(snapshot =>
        {
            if (snapshot.DownloadDirectory == "") throw new ArgumentException("Invalid path");
            saved = snapshot;
            return Task.CompletedTask;
        });
        vm.DownloadDirectory = "";
        await Assert.ThrowsAsync<ArgumentException>(() => vm.SaveAsync());
        Assert.StartsWith("Non enregistré", vm.SaveStatus, StringComparison.Ordinal);
        vm.DownloadDirectory = "corrected";
        await vm.SaveAsync();
        Assert.Equal("corrected", saved!.DownloadDirectory);
        Assert.Equal("Enregistré automatiquement", vm.SaveStatus);
    }

    [Theory]
    [InlineData("Uncompressed", "Non compressé")]
    [InlineData("ZipStore", "Stockage")]
    [InlineData("ZipFastest", "Rapide")]
    [InlineData("ZipBalanced", "Moyen")]
    [InlineData("ZipHigh", "Élevé")]
    [InlineData("ZipUltra", "Ultra")]
    public async Task FriendlyCompressionOptionsKeepExistingStorageKeys(string mode, string label)
    {
        MarketplaceConnectorSettings? saved = null;
        var vm = Create(snapshot => { saved = snapshot; return Task.CompletedTask; });
        vm.SelectedCompressionOption = vm.CompressionOptions.Single(option => option.StorageMode == mode);
        await vm.SaveAsync();
        Assert.Equal(label, vm.SelectedCompressionOption.Label);
        Assert.Equal(mode, vm.Compression);
        Assert.Equal(mode, saved!.Compression);
    }

    [Fact]
    public async Task UpdatingTheStoredModeNotifiesTheFriendlySelection()
    {
        var vm = Create(_ => Task.CompletedTask);
        var notified = false;
        vm.PropertyChanged += (_, change) => notified |= change.PropertyName == nameof(vm.SelectedCompressionOption);
        vm.Compression = "ZipUltra";
        await vm.PendingWrite;
        Assert.True(notified);
        Assert.Equal("Ultra", vm.SelectedCompressionOption.Label);
    }

    [Fact]
    public void LibraryPriorityNotifiesItsNumberAndFormattedLabel()
    {
        var row = new ConnectorLibraryLocationViewModel("fixture", "", true, _ => { }, _ => { }, _ => { });
        var changed = new List<string?>();
        row.PropertyChanged += (_, change) => changed.Add(change.PropertyName);
        row.SetPriority(7);
        Assert.Equal(7, row.Priority);
        Assert.Equal("#7", row.PriorityLabel);
        Assert.Equal([nameof(row.Priority), nameof(row.PriorityLabel)], changed);
        row.SetPriority(7);
        Assert.Equal(2, changed.Count);
    }
}
