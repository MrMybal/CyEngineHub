using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace CyEngineHub.Desktop.ViewModels;

public sealed class RemoteImageCache
{
    private const long MaximumImageBytes = 16 * 1024 * 1024;
    private static readonly HttpClient SharedHttpClient = CreateHttpClient();
    // A card, its gallery strip and its preview can request the same file concurrently.
    // Bound the lock pool and keep disk hits independent of slow HTTP transfers.
    private static readonly SemaphoreSlim[] FileGates = Enumerable.Range(0, 128).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    private static readonly SemaphoreSlim CachedReads = new(4, 4);
    private static readonly SemaphoreSlim SharedDownloadGate = new(4, 4);
    private static readonly ConcurrentDictionary<string, CacheBudget> Budgets = new(
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
    internal const long MaximumCacheBytes = 256L * 1024 * 1024;
    private readonly Func<string> _cacheDirectoryResolver;

    public RemoteImageCache(string cacheDirectory)
        : this(() => cacheDirectory)
    {
    }

    public RemoteImageCache(Func<string> cacheDirectoryResolver)
    {
        _cacheDirectoryResolver = cacheDirectoryResolver ??
                                  throw new ArgumentNullException(nameof(cacheDirectoryResolver));
    }

    public Task<HubImage?> LoadAsync(Uri? uri, CancellationToken cancellationToken = default) =>
        Task.Run(() => LoadQueuedAsync(uri, 2048, cancellationToken), cancellationToken);

    public Task<HubImage?> LoadThumbnailAsync(Uri? uri, CancellationToken cancellationToken = default) =>
        Task.Run(() => LoadQueuedAsync(uri, 640, cancellationToken), cancellationToken);

    public Task<HubImage?> LoadGalleryThumbnailAsync(Uri? uri, CancellationToken cancellationToken = default) =>
        Task.Run(() => LoadQueuedAsync(uri, 192, cancellationToken), cancellationToken);

    private async Task<HubImage?> LoadQueuedAsync(Uri? uri, int maximumEdge, CancellationToken cancellationToken)
    {
        if (uri is null || !uri.IsAbsoluteUri || uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0)
        {
            return null;
        }

        string cachePath;
        try { cachePath = GetCachePath(uri); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return null; }
        var gate = FileGates[StringComparer.OrdinalIgnoreCase.GetHashCode(cachePath) & (FileGates.Length - 1)];
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        var downloading = false;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            HubImage? cached;
            await CachedReads.WaitAsync(cancellationToken).ConfigureAwait(false);
            try { cached = TryLoadCached(cachePath, maximumEdge); }
            finally { CachedReads.Release(); }
            if (cached is not null)
            {
                try { File.SetLastWriteTimeUtc(cachePath, DateTime.UtcNow); }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
                MaintainCache(cachePath, 0);
                return cached;
            }

            await SharedDownloadGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            downloading = true;
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.Accept.ParseAdd("image/webp,image/png,image/jpeg,image/gif");
            using var response = await SharedHttpClient.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            if (response.RequestMessage?.RequestUri is not { Scheme: "https" })
            {
                return null;
            }
            if (response.Content.Headers.ContentLength is > MaximumImageBytes)
            {
                return null;
            }
            var mediaType = response.Content.Headers.ContentType?.MediaType;
            if (mediaType is not null &&
                !mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(mediaType, "application/octet-stream", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(mediaType, "binary/octet-stream", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var temporaryPath = $"{cachePath}.{Guid.NewGuid():N}.partial";
            try
            {
                long total = 0;
                await using var input = await response.Content
                    .ReadAsStreamAsync(cancellationToken)
                    .ConfigureAwait(false);
                await using (var output = new FileStream(
                                 temporaryPath,
                                 FileMode.CreateNew,
                                 FileAccess.Write,
                                 FileShare.None,
                                 81_920,
                                 FileOptions.Asynchronous | FileOptions.SequentialScan))
                {
                    var buffer = new byte[81_920];
                    while (true)
                    {
                        var read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                        if (read == 0)
                        {
                            break;
                        }

                        total += read;
                        if (total > MaximumImageBytes)
                        {
                            return null;
                        }
                        await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken)
                            .ConfigureAwait(false);
                    }
                }

                if (!HasSupportedImageSignature(temporaryPath))
                {
                    return null;
                }
                File.Move(temporaryPath, cachePath, true);
                MaintainCache(cachePath, total);
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }

            return TryLoad(cachePath, maximumEdge);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return null; }
        catch (Exception exception) when (
            exception is HttpRequestException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            if (downloading) SharedDownloadGate.Release();
            gate.Release();
        }
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient(new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
        })
        {
            Timeout = TimeSpan.FromSeconds(30),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CyEngineHub/1.0 ThumbnailCache");
        return client;
    }

    private static HubImage? TryLoadCached(string path, int maximumEdge)
    {
        if (!File.Exists(path))
        {
            return null;
        }
        return TryLoad(path, maximumEdge);
    }

    private static HubImage? TryLoad(string path, int maximumEdge)
    {
        try
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                81_920,
                FileOptions.SequentialScan);
            return HubImage.Load(stream, maximumEdge);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { return null; }
        catch (Exception exception) when (
            exception is ArgumentException or InvalidDataException)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception deleteException) when (
                deleteException is IOException or UnauthorizedAccessException)
            {
            }
            return null;
        }
    }

    private static bool HasSupportedImageSignature(string path)
    {
        Span<byte> header = stackalloc byte[12];
        using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            header.Length,
            FileOptions.SequentialScan);
        var read = stream.Read(header);
        return read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF ||
               read >= 8 && header[..8].SequenceEqual(
                   new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }) ||
               read >= 12 && header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8) ||
               read >= 6 && (header[..6].SequenceEqual("GIF87a"u8) || header[..6].SequenceEqual("GIF89a"u8));
    }

    private string GetCachePath(Uri uri)
    {
        var cacheDirectory = Path.GetFullPath(_cacheDirectoryResolver());
        Directory.CreateDirectory(cacheDirectory);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(uri.AbsoluteUri)));
        return Path.Combine(cacheDirectory, $"{hash}.image");
    }

    private sealed class CacheBudget
    {
        public long RemainingBytes { get; set; }
        public DateTime NextInventoryUtc { get; set; }
    }

    private static void MaintainCache(string cachePath, long addedBytes)
    {
        var directory = Path.GetDirectoryName(cachePath)!;
        var budget = Budgets.GetOrAdd(directory, static _ => new CacheBudget());
        lock (budget)
        {
            var now = DateTime.UtcNow;
            if (now < budget.NextInventoryUtc && addedBytes <= budget.RemainingBytes)
            {
                budget.RemainingBytes -= addedBytes;
                return;
            }
            var used = TrimCache(directory, cachePath);
            budget.RemainingBytes = Math.Max(0, MaximumCacheBytes - used);
            budget.NextInventoryUtc = now.AddMinutes(5);
        }
    }

    // Only our SHA256-named cached images are eligible. Never touch packs, user files or active .partial transfers.
    internal static long TrimCache(string directory, string? preservePath = null, long maximumBytes = MaximumCacheBytes)
    {
        try
        {
            var files = new DirectoryInfo(directory).EnumerateFiles("*.image", SearchOption.TopDirectoryOnly)
                .Where(file => file.Name.Length == 70 && file.Name[..64].All(Uri.IsHexDigit) &&
                    (file.Attributes & FileAttributes.ReparsePoint) == 0).ToArray();
            var total = files.Sum(file => file.Length);
            if (total <= maximumBytes) return total;
            foreach (var file in files.OrderBy(file => file.LastWriteTimeUtc))
            {
                if (string.Equals(file.FullName, preservePath, StringComparison.OrdinalIgnoreCase)) continue;
                try { var length = file.Length; file.Delete(); total -= length; }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
                if (total <= maximumBytes * 3 / 4) break;
            }
            return total;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { return maximumBytes; }
    }
}
