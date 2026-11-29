using System.Diagnostics;
using System.Security.Cryptography;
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
        byte[]? guiHash = null;
        if (graphical && OperatingSystem.IsWindows())
        {
            using var file = File.OpenRead(executable);
            guiHash = SHA256.HashData(file);
        }
        using var process = Process.Start(StartInfo(executable, workingDirectory, arguments, graphical))
            ?? throw new ApplicationUpdateException("Impossible de lancer CyInstaller.");
        var startedUtc = guiHash is null ? default : process.StartTime.ToUniversalTime();
        var output = graphical ? Task.FromResult("") : process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errors = graphical ? Task.FromResult("") : process.StandardError.ReadToEndAsync(cancellationToken);
        var exitCode = 0;
        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            exitCode = process.ExitCode;
            if (graphical) Trace.WriteLine(FormattableString.Invariant($"CyInstaller GUI launcher {process.Id} exited {exitCode}."));
            if (guiHash is not null && exitCode == 0 && OperatingSystem.IsWindows())
            {
                // The relay is created before its launcher exits, but its module
                // may need a few milliseconds to become queryable by Windows.
                for (var attempt = 0; attempt < 20; attempt++)
                {
                    using var relay = WindowsUiRelay.Find(process.Id, Path.GetFileName(executable), startedUtc, guiHash);
                    if (relay is not null)
                    {
                        Trace.WriteLine(FormattableString.Invariant($"Following verified CyInstaller GUI relay {relay.Id}."));
                        await relay.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
                        exitCode = relay.ExitCode;
                        break;
                    }
                    await Task.Delay(25, cancellationToken).ConfigureAwait(false);
                }
            }
        }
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
        return new(exitCode, await output.ConfigureAwait(false), await errors.ConfigureAwait(false));
    }
}
