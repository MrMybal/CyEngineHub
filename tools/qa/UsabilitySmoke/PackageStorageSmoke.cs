using System.IO.Compression;
using Avalonia.Controls;
using CyEngineHub.Core.Settings;
using CyEngineHub.Desktop.ImGui;
using CyEngineHub.Desktop.ViewModels;
using CyEngineHub.Fab.Packaging;
using CyEngineHub.Fab.Remote;

static partial class Program
{
    static async Task TestPackageStorage(Window window, MainWindowViewModel vm, ISettingsStore settings)
    {
        var type = typeof(MainWindowViewModel);
        Task Reload() => (Task)type.GetMethod("LoadPackageStorageModesAsync", Private)!.Invoke(vm, null)!;
        bool AllFolders() => new[] { vm.SelectedFabCompressionOption, vm.SelectedQuixelCompressionOption,
            vm.SelectedUnityCompressionOption }.All(option => option?.StorageMode == LibraryPackageStorageMode.Uncompressed);
        Check(AllFolders(), "Fab, Megascans and Unity start in folder mode before preferences load");
        await Reload();
        Check(AllFolders(), "An empty native settings store never opts into ZIP");
        var journal = type.GetField("_downloadJournal", Private)!;
        journal.SetValue(vm, Activator.CreateInstance(journal.FieldType, Path.Combine(Output, "package-queue.json")));
        var client = (FixtureFab)type.GetField("_directFabClient", Private)!.GetValue(vm)!;
        client.FailProductDetails = true;
        var version = new RemoteFabProjectVersion("test-55", [], ["5.5"], ["Windows"]);
        var asset = new RemoteFabAsset("storage-fixture", "fab", "Forest", "", "Fab", "assetPack", null, null, [], [version]);

        async Task<string> Download(string expected)
        {
            var source = Path.Combine(Output, "Transfer", "Fab", expected);
            Directory.CreateDirectory(Path.Combine(source, "Content"));
            await File.WriteAllTextAsync(Path.Combine(source, "Content", "Tree.uasset"), "fixture");
            client.EditorFixtureSource = source;
            vm.ShowLibraryCommand.Execute(null);
            using var card = (RemoteFabAssetCardViewModel)type.GetMethod("CreateRemoteAssetCard", Private)!.Invoke(vm, [asset])!;
            card.OpenDetailsCommand.Execute(null);
            vm.OpenFabDownloadOptionsCommand.Execute(null);
            await ImGuiDiagnostics.FramesAsync(window, 5);
            if (expected == "Uncompressed")
            {
                await ImGuiDiagnostics.EscapeAsync(window);
                Check(!vm.IsFabDownloadOptionsVisible && vm.IsRemoteFabProductVisible,
                    "Escape closes only the active download panel and leaves the product open");
                vm.OpenFabDownloadOptionsCommand.Execute(null);
                await ImGuiDiagnostics.FramesAsync(window, 4);
                await ImGuiDiagnostics.ClickAsync(window, "variant-label/test-55");
                Check(!vm.DownloadSelectedFabVersionsCommand.CanExecute(null),
                    "A cleared variant selection disables the download action");
                await ImGuiDiagnostics.ClickAsync(window, "variant-label/test-55");
            }
            Check(vm.FabDownloadTitle.Contains(asset.Title) && vm.FabDownloadStorageSummary.Contains(
                expected == "Uncompressed" ? "Dossier sans compression" : "ZIP · Rapide"),
                "The active product and selected format are visible before download");
            await ImGuiDiagnostics.CaptureAsync(window, Path.Combine(Output, "download-" + expected + ".png"));
            await ImGuiDiagnostics.ClickAsync(window, "command/DownloadSelectedFabVersionsCommand");
            var until = DateTime.UtcNow.AddSeconds(15);
            // The transfer can finish before the UI has persisted and rebuilt the library index.
            while ((vm.IsFabDownloadActive || !vm.SelectedFabStoredDownloads.Any(item => item.StorageMode == expected)) &&
                   DateTime.UtcNow < until) await Task.Delay(25);
            var copy = vm.SelectedFabStoredDownloads.Single(item => item.StorageMode == expected);
            Check(File.Exists(copy.ManifestPath) && copy.Path.StartsWith(Path.Combine(Output, "Library"), StringComparison.OrdinalIgnoreCase),
                "The actual download command places " + expected + " with its manifest in the isolated library");
            return copy.Path;
        }

        var raw = await Download("Uncompressed");
        var rawAsset = Path.Combine(raw, "Content", "Tree.uasset");
        Check(!File.Exists(Path.Combine(raw, "content.zip")) && await File.ReadAllTextAsync(rawAsset) == "fixture",
            "The default transfer leaves directly readable files and no ZIP");
        vm.ShowSettingsCommand.Execute(null);
        await ImGuiDiagnostics.FramesAsync(window, 4);
        await ImGuiDiagnostics.ClickAsync(window, "section-tab/settings/marketplaces");
        await ImGuiDiagnostics.ClickAsync(window, "settings-subtab/marketplaces/Fab");
        async Task SelectFormat(string mode)
        {
            await ImGuiDiagnostics.ClickAsync(window, "combo/SelectedFabCompressionOption");
            if (mode == "ZipFastest")
                await ImGuiDiagnostics.CaptureAsync(window, Path.Combine(Output, "storage-options.png"));
            await ImGuiDiagnostics.ClickAsync(window, "combo-option/SelectedFabCompressionOption/" + mode);
            await ImGuiDiagnostics.ClickAsync(window, "action/SaveFabMarketplacePanelCommand");
            var until = DateTime.UtcNow.AddSeconds(5);
            while (await settings.GetAsync(MainWindowViewModel.FabPackageCompressionSetting) != mode &&
                   DateTime.UtcNow < until) await Task.Delay(25);
            await Reload();
            Check(vm.SelectedFabCompressionOption?.StorageMode.ToString() == mode &&
                vm.SelectedQuixelCompressionOption?.StorageMode == LibraryPackageStorageMode.Uncompressed,
                "The saved Fab mode " + mode + " survives reload independently from Megascans");
        }

        await SelectFormat("ZipFastest");
        var archive = await Download("ZipFastest");
        using (var zip = ZipFile.OpenRead(Path.Combine(archive, "content.zip")))
        {
            using var reader = new StreamReader(zip.GetEntry("Content/Tree.uasset")!.Open());
            Check(await reader.ReadToEndAsync() == "fixture" && File.Exists(rawAsset),
                "Opt-in ZIP stores the payload without converting the earlier folder");
        }
        vm.ShowSettingsCommand.Execute(null);
        await ImGuiDiagnostics.FramesAsync(window, 4);
        await ImGuiDiagnostics.ClickAsync(window, "section-tab/settings/marketplaces");
        await ImGuiDiagnostics.ClickAsync(window, "settings-subtab/marketplaces/Fab");
        await SelectFormat("Uncompressed");
        Check(File.Exists(Path.Combine(archive, "content.zip")), "Returning to folder mode preserves existing archives");
        await settings.SetAsync(MainWindowViewModel.LibraryPackageCompressionSetting, "True");
        await settings.SetAsync(MainWindowViewModel.UnityPackageCompressionSetting, "999");
        await Reload();
        Check(vm.SelectedFabCompressionOption?.StorageMode == LibraryPackageStorageMode.Uncompressed &&
            vm.SelectedQuixelCompressionOption?.StorageMode == LibraryPackageStorageMode.ZipFastest &&
            vm.SelectedUnityCompressionOption?.StorageMode == LibraryPackageStorageMode.Uncompressed,
            "Explicit folder wins over legacy ZIP, and invalid formats safely fall back to a folder");
        await settings.SetAsync(MainWindowViewModel.LibraryPackageCompressionSetting, "False");
        await Reload();
        Check(AllFolders(), "Legacy false no longer creates a ZIP without compression");
        window.Width = 960;
        window.Height = 720;
        await ImGuiDiagnostics.FramesAsync(window, 6);
        await ImGuiDiagnostics.CaptureAsync(window, Path.Combine(Output, "storage-narrow.png"));
        var save = ImGuiDiagnostics.ElementBounds(window, "marketplace-settings/save");
        Check(save.Z <= window.Width && save.W < window.Height - 27, "Fab storage can be saved at 960 x 720 without scrolling");
    }
}
