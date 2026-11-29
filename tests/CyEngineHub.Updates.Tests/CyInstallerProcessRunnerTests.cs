using CyEngineHub.Updates;
using Xunit;

namespace CyEngineHub.Updates.Tests;

public sealed class CyInstallerProcessRunnerTests
{
    [Fact]
    public async Task GraphicalSessionWaitsForTheVerifiedRelayInsteadOfItsLauncher()
    {
        if (!OperatingSystem.IsWindows()) return;
        var root = Path.Combine(Path.GetTempPath(), "cyhub-relay-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        Task<CyInstallerProcessResult>? running = null;
        try
        {
            var executable = Path.Combine(AppContext.BaseDirectory, "RelayProbe", "cyinstall-ui.exe");
            running = new CyInstallerProcessRunner().RunAsync(executable, Path.GetDirectoryName(executable)!, [root], true, CancellationToken.None);
            for (var i = 0; i < 500 && !File.Exists(Path.Combine(root, "ready")); i++) await Task.Delay(10);
            Assert.True(File.Exists(Path.Combine(root, "ready")));
            await Task.Delay(250);
            Assert.False(running.IsCompleted); // the launcher already returned 0
            File.WriteAllText(Path.Combine(root, "release"), "finish");
            var result = await running.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(7, result.ExitCode); // the actual GUI session's result
        }
        finally
        {
            File.WriteAllText(Path.Combine(root, "release"), "finish");
            if (running is not null) await running.WaitAsync(TimeSpan.FromSeconds(10));
            Directory.Delete(root, recursive: true);
        }
    }
}
