using System.Diagnostics;
using System.Text;

namespace CyEngineHub.Updates;

public sealed record CyInstallerProcessResult(int ExitCode, string Output, string Error);
public interface ICyInstallerProcessRunner
{
    Task<CyInstallerProcessResult> RunAsync(string executable, string workingDirectory,
        IReadOnlyList<string> arguments, bool graphical, CancellationToken cancellationToken);
    void StartDetached(string executable, string workingDirectory, IReadOnlyList<string> arguments);
}
public sealed class CyInstallerProcessRunner : ICyInstallerProcessRunner
{
    private static ProcessStartInfo StartInfo(string executable, string directory, IReadOnlyList<string> args, bool graphical)
    {
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = !graphical,
            RedirectStandardOutput = !graphical, RedirectStandardError = !graphical, RedirectStandardInput = !graphical,
        };
        if (!graphical) { start.StandardOutputEncoding = Encoding.UTF8; start.StandardErrorEncoding = Encoding.UTF8; }
        foreach (var arg in args) start.ArgumentList.Add(arg);
        return start;
    }
    public void StartDetached(string executable, string workingDirectory, IReadOnlyList<string> arguments)
    {
        using var process = Process.Start(StartInfo(executable, workingDirectory, arguments, true))
            ?? throw new ApplicationUpdateException("Impossible de lancer CyInstaller.");
    }
    public async Task<CyInstallerProcessResult> RunAsync(string executable, string workingDirectory,
        IReadOnlyList<string> arguments, bool graphical, CancellationToken cancellationToken)
    {
        using var process = Process.Start(StartInfo(executable, workingDirectory, arguments, graphical))
            ?? throw new ApplicationUpdateException("Impossible de lancer CyInstaller.");
        var output = graphical ? Task.FromResult("") : process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errors = graphical ? Task.FromResult("") : process.StandardError.ReadToEndAsync(cancellationToken);
        try { await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            // Only check/config/startup/confirm run here, never payload replacement.
            if (!graphical && !process.HasExited)
            {
                try { await process.StandardInput.WriteLineAsync("{\"cmd\":\"cancel\"}").ConfigureAwait(false); }
                catch (IOException) { }
                try { await process.WaitForExitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(2), CancellationToken.None).ConfigureAwait(false); }
                catch (TimeoutException) { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            }
            throw;
        }
        return new(process.ExitCode, await output.ConfigureAwait(false), await errors.ConfigureAwait(false));
    }
}
