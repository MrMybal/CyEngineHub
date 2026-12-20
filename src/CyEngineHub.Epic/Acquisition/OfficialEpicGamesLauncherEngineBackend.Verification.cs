using System.Buffers;
using System.Diagnostics;
using System.Security.Cryptography;
using CyEngineHub.Fab.Remote;

namespace CyEngineHub.Epic.Acquisition;

public sealed partial class OfficialEpicGamesLauncherEngineBackend
{
    // Limit local reads across simultaneous engine updates, independently of HTTP concurrency.
    private const int VerificationReaders = 4;
    private static readonly SemaphoreSlim VerificationSlots = new(VerificationReaders, VerificationReaders);

    internal static async Task<(List<EpicManifestFile> Changed, HashSet<string> Verified)> VerifyPatchFilesAsync(
        string target, EpicManifestFile[] files, IProgress<EpicBinaryEngineDownloadProgress>? progress, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();
        var lastReport = started;
        var inspected = 0;
        var modified = 0;
        var paths = new HashSet<string>(files.Length, StringComparer.OrdinalIgnoreCase);
        var matches = new bool[files.Length];
        var next = -1;
        var gate = new object();

        void Report()
        {
            var elapsed = Stopwatch.GetElapsedTime(started).TotalSeconds;
            var fraction = (double)inspected / Math.Max(1, files.Length);
            var rate = elapsed < 1 ? "" : $" · {inspected / elapsed:N0} fichiers/s";
            progress?.Report(new(.10 * fraction,
                $"Vérification locale · {inspected:N0}/{files.Length:N0} fichier(s) · {modified:N0} modifié(s){rate}", 0, null)
                { Stage = "Vérification locale", StageFraction = fraction });
        }

        void ScanBatch(byte[] buffer, IncrementalHash hash, CancellationToken ct)
        {
            // Only reuse a directory check during consecutive reads of siblings.
            // Delta preparation, local chunk reads and commit recheck their paths independently.
            string? lastParent = null;
            for (var batch = 0; batch < 64; batch++)
            {
                ct.ThrowIfCancellationRequested();
                var index = Interlocked.Increment(ref next);
                if (index >= files.Length) return;
                var file = files[index];
                if (file.RelativePath.Equals(".cyenginehub-install.manifest", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Le manifest Epic utilise un chemin réservé au suivi de l’installation.");
                var path = GetSafeDestination(target, file.RelativePath);
                var parent = Path.GetDirectoryName(path)!;
                if (parent != lastParent)
                {
                    RejectUpdateLinks(parent);
                    lastParent = parent;
                }
                matches[index] = VerifyPatchFile(path, file, buffer, hash, ct);
                lock (gate)
                {
                    if (!paths.Add(path)) throw new InvalidOperationException("Chemins moteur dupliqués dans le manifest.");
                    if (!matches[index]) modified++;
                    inspected++;
                    if (inspected == files.Length || Stopwatch.GetElapsedTime(lastReport).TotalMilliseconds >= 250)
                    {
                        Report();
                        lastReport = Stopwatch.GetTimestamp();
                    }
                }
            }
        }

        Report();
        var readers = Math.Min(VerificationReaders, files.Length);
        await Parallel.ForAsync(0, readers, new ParallelOptions { MaxDegreeOfParallelism = VerificationReaders, CancellationToken = token },
            async (_, ct) =>
            {
                var buffer = ArrayPool<byte>.Shared.Rent(128 * 1024);
                try
                {
                    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
                    while (Volatile.Read(ref next) < files.Length - 1)
                    {
                        await VerificationSlots.WaitAsync(ct).ConfigureAwait(false);
                        try { ScanBatch(buffer, hash, ct); }
                        finally { VerificationSlots.Release(); }
                    }
                }
                finally { ArrayPool<byte>.Shared.Return(buffer); }
            }).ConfigureAwait(false);

        // Preserve manifest order for chunk prefetch, journaling and deterministic recovery.
        var changed = new List<EpicManifestFile>(modified);
        var verified = new HashSet<string>(files.Length - modified, StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < files.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            if (matches[i]) verified.Add(files[i].RelativePath);
            else changed.Add(files[i]);
        }
        return (changed, verified);
    }

    private static bool VerifyPatchFile(string path, EpicManifestFile file, byte[] buffer, IncrementalHash hash, CancellationToken token)
    {
        var info = new FileInfo(path);
        var attributes = info.Attributes;
        if (attributes == (FileAttributes)(-1)) return false;
        if ((attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Un chemin de mise à jour traverse un lien : " + path);
        if (!info.Exists || info.Length != file.Size || file.Sha1.Length != 20) return false;

        // A worker owns one read buffer and hash for the whole scan, even for tiny header files.
        using var input = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read, FileOptions.SequentialScan);
        long offset = 0;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            var count = RandomAccess.Read(input, buffer, offset);
            if (count == 0) break;
            hash.AppendData(buffer, 0, count);
            offset += count;
        }
        Span<byte> digest = stackalloc byte[20];
        hash.GetHashAndReset(digest);
        return offset == file.Size && digest.SequenceEqual(file.Sha1);
    }
}
