using Xunit;
using System.Text.Json;
using CyEngineHub.Updates;

namespace CyEngineHub.Updates.Tests;

public sealed class CyInstallerUpdateServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "cyhub-updates-" + Guid.NewGuid().ToString("N"));
    private readonly Runner _runner = new();
    private CyInstallerUpdateService Create(bool managed = true, bool development = false)
    {
        if (managed)
        {
            var engine = Path.Combine(_root, "_cyinstall");
            Directory.CreateDirectory(engine);
            foreach (var name in new[] { "cyinstall", "cyinstall-ui" }) File.WriteAllText(Path.Combine(engine, name + (OperatingSystem.IsWindows() ? ".exe" : "")), "fixture");
            File.WriteAllText(Path.Combine(engine, "app-install.json"), JsonSerializer.Serialize(new { app_id = CyInstallerUpdateService.ApplicationId, install_dir = _root }));
            File.WriteAllText(Path.Combine(engine, "cyinstaller.json"), JsonSerializer.Serialize(new { app = new { id = CyInstallerUpdateService.ApplicationId }, source = new { github = "MrMybal/CyEngineHub" } }));
        }
        return new(_root, development, _runner);
    }
    [Fact] public async Task MissingProductionEngineRequiresSetupWithoutRunningAnything()
    {
        var service = Create(false);
        Assert.False(service.IsManaged);
        var error = await Assert.ThrowsAsync<ApplicationUpdateException>(() => service.CheckForUpdateAsync(false));
        Assert.Contains("setup", error.Message);
        Assert.Empty(_runner.Calls);
    }
    [Fact] public async Task ExplicitDevelopmentBuildSkipsStartupOnly()
    {
        var service = Create(false, true);
        Assert.False(await service.StartupAsync());
        await service.ConfirmStartupAsync();
        Assert.Empty(_runner.Calls);
        await Assert.ThrowsAsync<ApplicationUpdateException>(() => service.CheckForUpdateAsync(false));
    }
    [Fact] public void CopiedMarkerCannotAddressAnotherInstallation()
    {
        var service = Create();
        File.WriteAllText(Path.Combine(_root, "_cyinstall", "app-install.json"), JsonSerializer.Serialize(new { app_id = CyInstallerUpdateService.ApplicationId, install_dir = _root + "-other" }));
        Assert.False(service.IsManaged);
    }
    [Fact] public async Task ManagedPortableReceiptResolvesAgainstItsOwnRootAfterMoving()
    {
        Create();
        var engine = Path.Combine(_root, "_cyinstall");
        File.WriteAllText(Path.Combine(engine, "portable.json"), JsonSerializer.Serialize(new { portable_format = 1, app_id = CyInstallerUpdateService.ApplicationId }));
        File.WriteAllText(Path.Combine(engine, "app-install.json"), JsonSerializer.Serialize(new { app_id = CyInstallerUpdateService.ApplicationId, portable = true, install_dir = "." }));
        var moved = _root + "-moved";
        Directory.Move(_root, moved);
        try
        {
            var service = new CyInstallerUpdateService(moved, runner: _runner);
            Assert.True(service.IsManaged);
            _runner.Next = Result(0, new { status = "up_to_date" });
            await service.CheckForUpdateAsync(false);
            var call = Assert.Single(_runner.Calls);
            Assert.Equal(Path.Combine(moved, "_cyinstall"), call.Directory);
            Assert.StartsWith(call.Directory + Path.DirectorySeparatorChar, call.Executable, StringComparison.Ordinal);
        }
        finally { Directory.Move(moved, _root); }
    }
    [Theory] [InlineData("../other", 1, "mrmybal.cyenginehub")]
    [InlineData(".", 2, "mrmybal.cyenginehub")] [InlineData(".", 1, "other.application")]
    public void InvalidPortableMarkerCannotBecomeManaged(string directory, int format, string id)
    {
        var service = Create();
        var engine = Path.Combine(_root, "_cyinstall");
        File.WriteAllText(Path.Combine(engine, "portable.json"), JsonSerializer.Serialize(new { portable_format = format, app_id = id }));
        File.WriteAllText(Path.Combine(engine, "app-install.json"), JsonSerializer.Serialize(new { app_id = CyInstallerUpdateService.ApplicationId, portable = true, install_dir = directory }));
        Assert.False(service.IsManaged);
    }
    [Theory] [InlineData(true)] [InlineData(false)]
    public async Task CheckUsesInstalledEngineAndAutomaticFlag(bool automatic)
    {
        var service = Create();
        _runner.Next = Result(0, new { status = "up_to_date", cached = automatic });
        var check = await service.CheckForUpdateAsync(automatic);
        var call = Assert.Single(_runner.Calls);
        Assert.Equal(automatic, call.Args.Contains("--auto"));
        Assert.Equal(Path.Combine(_root, "_cyinstall"), call.Directory);
        Assert.StartsWith(call.Directory + Path.DirectorySeparatorChar, call.Executable, StringComparison.Ordinal);
        Assert.Contains("--json", call.Args);
        Assert.Equal(CyInstallerUpdateService.ApplicationId, call.Args[^1]);
        Assert.Equal(automatic, check.Cached);
    }
    [Theory] [InlineData(100)] [InlineData(102)]
    public async Task EngineSelectsVersionAndPreservesOfflineState(int code)
    {
        var service = Create();
        _runner.Next = Result(code, new { status = "update_available", latest_version = "2.0.0-alpha.48", release_url = "https://github.com/MrMybal/CyEngineHub/releases/tag/v2.0.0-alpha.48", offline = true,
            changelog = new[] { new { version = "2.0.0-alpha.48", notes = "engine notes" } } });
        var result = await service.CheckForUpdateAsync(false);
        Assert.True(result.Offline);
        Assert.Equal("v2.0.0-alpha.48", result.Release!.TagName);
        Assert.Contains("engine notes", result.Release.Notes);
        Assert.True(result.Release.CanInstall);
    }
    [Theory] [InlineData(4)] [InlineData(5)] [InlineData(7)] [InlineData(9)] [InlineData(11)]
    public async Task FailuresRetainEngineCodeAndDetails(int code)
    {
        var service = Create();
        _runner.Next = Result(code, new { status = "error", message = "specific engine failure" });
        var error = await Assert.ThrowsAsync<ApplicationUpdateException>(() => service.CheckForUpdateAsync(false));
        Assert.Contains(code.ToString(System.Globalization.CultureInfo.InvariantCulture), error.Message);
        Assert.Contains("specific engine failure", error.Message);
    }
    [Fact] public async Task Startup103OpensRecoveryAndRequestsOrderlyShutdown()
    {
        var service = Create();
        _runner.Next = Result(103, new { status = "rollback_suggested" });
        Assert.True(await service.StartupAsync());
        Assert.Equal("startup", _runner.Detached!.Args[0]);
        Assert.Contains("--wait-pid", _runner.Detached.Args);
        Assert.Contains("--relaunch", _runner.Detached.Args);
    }
    [Fact] public async Task LaterKeepsApplicationRunningAndSerializesOtherOperations()
    {
        var service = Create();
        _runner.WindowGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var window = service.OpenUpdateWindowAsync();
        Assert.True(service.IsUpdateWindowOpen);
        await Assert.ThrowsAsync<ApplicationUpdateException>(() => service.OpenUpdateWindowAsync());
        Assert.Equal("update", Assert.Single(_runner.Calls).Args[0]);
        Assert.Contains("ui", _runner.Calls[0].Args);
        _runner.WindowGate.SetResult(new(6, "", ""));
        await window;
        Assert.False(service.IsUpdateWindowOpen);
    }
    [Fact] public void LastResultAndExitCodeMustAgree()
    {
        var output = Result(0, new { status = "up_to_date" }).Output + "\n" + Result(4, new { status = "error", message = "signature rejected" }).Output;
        var error = Assert.Throws<ApplicationUpdateException>(() => CyInstallerUpdateService.ParseResult(new(4, output, ""), [0, 100, 102]));
        Assert.Contains("signature rejected", error.Message);
        Assert.Throws<ApplicationUpdateException>(() => CyInstallerUpdateService.ParseResult(new(0, output, ""), [0]));
    }
    [Theory] [InlineData("")] [InlineData("not-json")] [InlineData("{\"v\":1,\"type\":\"start\"}")]
    public void MissingFinalResultCannotMeanUpToDate(string output) => Assert.Throws<ApplicationUpdateException>(() => CyInstallerUpdateService.ParseResult(new(0, output, ""), [0]));
    [Theory] [InlineData(true)] [InlineData(false)]
    public async Task LifecycleConfirmsOnlyAfterHealthyInitialization(bool healthy)
    {
        var service = Create();
        _runner.Next = Result(0, new { status = "ok" });
        var initialized = false;
        Assert.True(await new ApplicationUpdateLifecycle(service).InitializeAsync(() =>
        { Assert.Single(_runner.Calls); initialized = true; return Task.FromResult(healthy); }, _ => Assert.Fail("unexpected lifecycle failure")));
        Assert.True(initialized);
        Assert.Equal(healthy ? 2 : 1, _runner.Calls.Count);
        if (healthy) Assert.Contains("confirm", _runner.Calls[1].Args);
    }
    [Fact] public async Task LifecycleRecoveryPreventsInitializationAndConfirmation()
    {
        var service = Create();
        _runner.Next = Result(103, new { status = "rollback_suggested" });
        var initialized = false;
        Assert.False(await new ApplicationUpdateLifecycle(service).InitializeAsync(() =>
        { initialized = true; return Task.FromResult(true); }, _ => Assert.Fail("unexpected lifecycle failure")));
        Assert.False(initialized);
        Assert.Single(_runner.Calls);
        Assert.NotNull(_runner.Detached);
    }
    [Fact] public async Task DamagedInstallationKeepsApplicationUsableWithoutConfirmingStartup()
    {
        var service = Create(false);
        var errors = new List<Exception>();
        var initialized = false;
        Assert.True(await new ApplicationUpdateLifecycle(service).InitializeAsync(() =>
        { initialized = true; return Task.FromResult(true); }, errors.Add));
        Assert.True(initialized);
        Assert.Single(errors);
        Assert.Empty(_runner.Calls);
    }
    private static CyInstallerProcessResult Result(int code, object fields)
    {
        var value = JsonSerializer.SerializeToNode(fields)!;
        value["v"] = 1; value["type"] = "result"; value["code"] = code;
        return new(code, value.ToJsonString(), "");
    }
    private sealed record Call(string Executable, string Directory, IReadOnlyList<string> Args);
    private sealed class Runner : ICyInstallerProcessRunner
    {
        public List<Call> Calls { get; } = [];
        public Call? Detached { get; private set; }
        public CyInstallerProcessResult Next { get; set; } = Result(0, new { status = "ok" });
        public TaskCompletionSource<CyInstallerProcessResult>? WindowGate { get; set; }
        public Task<CyInstallerProcessResult> RunAsync(string executable, string workingDirectory, IReadOnlyList<string> arguments, bool graphical, CancellationToken cancellationToken)
        { Calls.Add(new(executable, workingDirectory, arguments)); return graphical && WindowGate is { } gate ? gate.Task : Task.FromResult(Next); }
        public void StartDetached(string executable, string workingDirectory, IReadOnlyList<string> arguments) => Detached = new(executable, workingDirectory, arguments);
    }
    public void Dispose()
    {
        var path = Path.GetFullPath(_root);
        if (path.StartsWith(Path.Combine(Path.GetTempPath(), "cyhub-updates-"), StringComparison.OrdinalIgnoreCase) && Directory.Exists(path)) Directory.Delete(path, true);
    }
}
