namespace CyEngineHub.Updates;

public sealed class ApplicationUpdateLifecycle(IApplicationUpdateService updates)
{
    // false means the recovery UI is waiting for the caller to shut down normally.
    public async Task<bool> InitializeAsync(Func<Task<bool>> initialize, Action<Exception> report,
        CancellationToken cancellationToken = default)
    {
        var startupSucceeded = true;
        try { if (await updates.StartupAsync(cancellationToken).ConfigureAwait(true)) return false; }
        catch (Exception error) { startupSucceeded = false; report(error); }
        var healthy = await initialize().ConfigureAwait(true);
        if (healthy && startupSucceeded)
        {
            try { await updates.ConfirmStartupAsync(cancellationToken).ConfigureAwait(true); }
            catch (Exception error) { report(error); }
        }
        return true;
    }
}
