using CyEngineHub.Desktop.ImGui;
using CyEngineHub.Desktop.ViewModels;
using CyEngineHub.Epic.Acquisition;
using CyEngineHub.Fab.Remote;
using CyEngineHub.Projects.Models;
using CyEngineHub.Unreal.Models;

static partial class Program
{
    static async Task TestEngineComponents(Window window, MainWindowViewModel vm)
    {
        var original = vm.Engines.Single().Engine;
        var engines = new List<UnrealEngineInstallation>();
        var releases = new List<EpicBinaryEngineRelease>();
        foreach (var minor in new[] { 6, 7, 8, 9, 3, 4 })
        {
            var branch = "5." + minor;
            var path = Path.Combine(Output, "UE_" + branch);
            var editor = Path.Combine(path, "Engine/Binaries/Win64/UnrealEditor.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(editor)!);
            Directory.CreateDirectory(Path.Combine(path, "Engine/Source/Runtime/Android"));
            Directory.CreateDirectory(Path.Combine(path, "Engine/Source/Runtime/IOS"));
            Directory.CreateDirectory(Path.Combine(path, "Engine/Platforms/Linux"));
            await File.WriteAllTextAsync(editor, "fixture only");
            engines.Add(original with { Id = branch, AssociationId = branch, Version = new(5, minor, 0),
                DisplayName = "Unreal Engine " + branch, RootPath = path, EditorPath = editor });
            releases.Add(new(branch, "UE_" + branch, branch, "Fixture"));
        }
        var partial = engines[1].RootPath;
        foreach (var root in new[] { partial, engines[0].RootPath, partial + ".cyenginehub-components/files" })
        {
            Directory.CreateDirectory(Path.Combine(root, "Engine/Binaries/Linux"));
            await File.WriteAllTextAsync(Path.Combine(root, "Engine/Binaries/Linux/UnrealGame"), "partial");
        }
        EngineBackend.Releases = releases;
        Call(vm, "ReplaceCatalog", engines.ToArray(), Array.Empty<UnrealProject>());
        Call(vm, "ApplyDirectFabStatus", new DirectFabStatus(DirectFabConnectionState.Connected, "Fixture"));
        vm.DownloadConcurrency = 2;
        vm.SaveDownloadQueueSettingsCommand.Execute(null);
        await WaitFor(() => vm.DownloadQueueStatus.Contains("Enregistré"));
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondBatch = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var installed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempts = 0;
        var calls = new System.Collections.Concurrent.ConcurrentQueue<string>();
        EngineBackend.ComponentsHandler = async (release, path, components, progress, token) =>
        {
            calls.Enqueue(Path.GetFileName(path) + "/" + string.Join(",", components));
            progress!.Report(new(.35, "Téléchargement des blocs Unreal", 2500, 5000) { IsTransferring = true });
            await (release.Version is "5.7" or "5.8" ? gate : secondBatch).Task.WaitAsync(token);
            await ((ScheduledEngineProgress)progress).BeginInstallationAsync();
            progress.Report(new(.92, "Installation · 654/31 338 fichiers", 5000, 5000) { Stage = "Installation", StageFraction = 654d / 31338 });
            await installed.Task.WaitAsync(token);
            if (release.Version == "5.8" && Interlocked.Increment(ref attempts) == 1)
                throw new IOException("Échec après 6 tentatives. Données corrompues. L’empreinte SHA-1 du chunk d55739bd453a0cb7699142b314099ea2 diffère du manifeste Epic. Le cache vérifié a été conservé.");
            return new(release, path, release.Version, 1, 5000, components.ToArray());
        };
        EngineCardViewModel Engine(int minor) => vm.Engines.Single(item => item.Engine.Version.Minor == minor);
        async Task Select(int minor, string component)
        {
            var engine = Engine(minor);
            engine.OpenDetailsCommand.Execute(null);
            await ImGuiDiagnostics.FramesAsync(window, 3);
            await ImGuiDiagnostics.ClickAsync(window, "engine-detail-tab/1");
            await ImGuiDiagnostics.ClickAsync(window, ImGuiDiagnostics.Elements(window).Single(id => id.StartsWith("command/ToggleEngineInstallationEditCommand/")));
            var option = engine.InstallationOptions.Single(o => o.Id == component);
            Check(option.CanEditSelection && vm.UpdateSelectedEngineComponentsCommand.CanExecute(null),
                $"UE 5.{minor} permits selecting {component} despite headers, partial installs and other queued jobs");
            await ImGuiDiagnostics.ClickAsync(window, "engine-option/" + component);
            Check(option.IsSelected, "Clicking the component selects it");
            await ImGuiDiagnostics.FramesAsync(window, 3);
        }
        async Task Submit(bool blocked = true)
        {
            await ImGuiDiagnostics.ClickAsync(window, ImGuiDiagnostics.Elements(window).Single(id => id.StartsWith("command/UpdateSelectedEngineComponentsCommand/")));
            if (blocked)
                Check(!vm.IsEpicBusy && !vm.ToggleEngineInstallationEditCommand.CanExecute(null),
                    "Only the submitted installation is locked");
        }
        try
        {
            await Select(7, "linux");
            await Submit();
            await WaitFor(() => vm.EngineComponentUpdateStatus.Contains("blocs Unreal"));
            await Select(8, "android");
            Check(!vm.EngineComponentUpdateStatus.Contains("blocs Unreal"), "Background progress never leaks onto another sheet");
            await Submit();
            await Select(9, "ios");
            await Submit();
            await Select(3, "android");
            await Submit();
            await Select(4, "linux");
            await Submit();
            await WaitFor(() => vm.QueuedDownloads == 3 && vm.RunningDownloads == 2);
            Check(vm.Tasks.Where(row => row.IsRunning).All(row => row.ProgressPercent == 50), "Transfer bars show bytes transferred, not weighted installation progress");
            Check(calls.Count == 2 && vm.EngineComponentUpdateStatus.Contains("attente", StringComparison.OrdinalIgnoreCase),
                "Two engine downloads run under the saved limit even with only one ordinary action slot");
            Engine(6).ApplyOfficialUpdate("Mise à jour disponible", true);
            vm.RequestOfficialEngineUpdate(Engine(6));
            vm.ConfirmOfficialEngineUpdateCommand.Execute(null);
            await WaitFor(() => vm.QueuedDownloads == 4);
            Check(EngineBackend.UpdateCalls == 0, "A full engine patch shares the same transfer limit");
            vm.Tasks.Single(row => row.IsQueued && row.Title.StartsWith("Mettre à jour")).CancelCommand.Execute(null);
            await WaitFor(() => vm.QueuedDownloads == 3 && vm.ToggleEngineInstallationEditCommand.CanExecute(null));
            vm.ShowTasksCommand.Execute(null);
            await ImGuiDiagnostics.FramesAsync(window, 4);
            Check(vm.VisibleActivityTasks.Take(2).All(row => row.IsRunning) &&
                vm.VisibleActivityTasks.Skip(2).First().Title.Contains("5.9"), "Running transfers lead the pending requests in FIFO order");
            await ImGuiDiagnostics.CaptureAsync(window, Path.Combine(Output, "engine-transfers.png"));
            gate.TrySetResult();
            await WaitFor(() => vm.RunningActions == 2 && vm.RunningDownloads == 2 && vm.QueuedDownloads == 1 && calls.Count == 4);
            await WaitFor(() => vm.Tasks.Count(row => row.IsRunning && !row.IsDownload && row.Message.Contains("654/31")) == 2);
            Check(vm.Tasks.Where(row => row.IsRunning && !row.IsDownload).All(row => row.ProgressPercent is > 2 and < 3 && !row.Message.Contains("100")),
                "Two transfers overlap two local installations without showing a stale 100% transfer");
            secondBatch.TrySetResult();
            await WaitFor(() => vm.QueuedActions == 3 && vm.RunningActions == 2 && vm.RunningDownloads == 0 && calls.Count == 5);
            Check(vm.Tasks.Where(row => row.IsQueued).All(row => row.Message.Contains("Téléchargement terminé")),
                "A pending install holds no download slot");
            await Select(6, "linux");
            await ImGuiDiagnostics.CaptureAsync(window, Path.Combine(Output, "engine-components-edit.png"));
            vm.ShowActionsCommand.Execute(null);
            await ImGuiDiagnostics.FramesAsync(window, 4);
            await ImGuiDiagnostics.CaptureAsync(window, Path.Combine(Output, "engine-components-queued.png"));
            installed.TrySetResult();
            await WaitFor(() => vm.FailedActions == 1 && vm.RunningActions == 0 && vm.QueuedActions == 0);
            var failed = vm.Tasks.Single(row => row.IsFailed);
            await WaitFor(() => failed.RetryCommand is not null);
            await ImGuiDiagnostics.FramesAsync(window, 4);
            Check(vm.IsActionsVisible && vm.SelectedEngineDetails == Engine(6) && vm.IsEngineInstallationEditing &&
                Engine(6).InstallationOptions.Single(o => o.Id == "linux").IsSelected, "Background completion preserves both navigation and unsent edits");
            Check(calls.Order().SequenceEqual(["UE_5.3/android", "UE_5.4/linux", "UE_5.7/linux", "UE_5.8/android", "UE_5.9/ios"]),
                "Concurrent transfers keep all targets and selections across failures");
            Check(ImGuiDiagnostics.Elements(window).Contains("nav-count/actions/failed/1") &&
                ImGuiDiagnostics.Elements(window).Contains("task/error/" + failed.Id), "Failure and cause are visible without hover");
            await ImGuiDiagnostics.CaptureAsync(window, Path.Combine(Output, "engine-components-error.png"));
            await ImGuiDiagnostics.ClickAsync(window, "task/retry/" + failed.Id);
            await WaitFor(() => calls.Count == 6 && vm.RunningActions == 0 && vm.QueuedActions == 0 && vm.RunningDownloads == 0 && vm.FailedActions == 0);
            Check(calls.Last() == "UE_5.8/android" && failed.RetryCommand is null && vm.FailedActions == 0,
                "Retry restores the original request once and clears the active failure");
            EngineBackend.Releases = [];
            await Select(9, "ios");
            await Submit(blocked: false);
            await WaitFor(() => vm.FailedDownloads == 1);
            Check(vm.Tasks.Any(row => row.IsFailed && row.Message.Contains("Aucun manifeste Epic")) &&
                vm.ToggleEngineInstallationEditCommand.CanExecute(null), "Manifest lookup failures appear in Downloads and release the engine");
        }
        finally { gate.TrySetResult(); secondBatch.TrySetResult(); installed.TrySetResult(); EngineBackend.ComponentsHandler = null; }

    }
}
