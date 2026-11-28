namespace CyEngineHub.Updates;

public sealed record ApplicationRelease(string TagName, string Title, string Notes, Uri ReleaseUri,
    DateTimeOffset? PublishedAt, bool CanInstall = true);
public sealed record ApplicationUpdateCheck(ApplicationRelease? Release, string Status, bool Offline = false, bool Cached = false);
public sealed record ApplicationUpdatePreferences(bool AutoCheck, bool IncludePrereleases);
public interface IApplicationUpdateService
{
    bool IsManaged { get; }
    bool IsDevelopmentBuild { get; }
    bool IsUpdateWindowOpen { get; }
    string SourceRepository { get; }
    Task<ApplicationUpdateCheck> CheckForUpdateAsync(bool automatic, CancellationToken cancellationToken = default);
    Task<ApplicationUpdatePreferences> GetPreferencesAsync(CancellationToken cancellationToken = default);
    Task SavePreferencesAsync(ApplicationUpdatePreferences preferences, CancellationToken cancellationToken = default);
    Task OpenUpdateWindowAsync(CancellationToken cancellationToken = default);
    Task<bool> StartupAsync(CancellationToken cancellationToken = default);
    Task ConfirmStartupAsync(CancellationToken cancellationToken = default);
}
public sealed class ApplicationUpdateException : Exception
{
    public ApplicationUpdateException(string message) : base(message) { }
    public ApplicationUpdateException(string message, Exception innerException) : base(message, innerException) { }
}
