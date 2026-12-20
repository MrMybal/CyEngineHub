using System.Text.Json;
using System.Text.RegularExpressions;

namespace CyEngineHub.Fab.Remote;

public static partial class FabGalleryImages
{
    // Fab gives each rendition a different filename under a stable gallery image ID.
    // Keep insertion order, replace only the chosen rendition and cap *after* grouping.
    public static Uri[] SelectBest(IEnumerable<Uri> uris, JsonElement? product = null)
    {
        var images = new Dictionary<string, (Uri Uri, long Score)>(StringComparer.Ordinal);
        foreach (var uri in uris) Add(uri, 0);
        if (product is { } root) Visit(root, 0);
        return images.Values.Take(32).Select(value => value.Uri).ToArray();

        void Add(Uri uri, long pixels)
        {
            if (!uri.IsAbsoluteUri || uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0) return;
            var path = uri.AbsolutePath;
            var fab = IsFab(uri);
            var match = fab ? GalleryPath().Match(path) : Match.Empty;
            var size = SizeSuffix().Match(path);
            var score = pixels;
            if (score == 0 && size.Success)
                score = long.Parse(size.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) *
                    long.Parse(size.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
            var query = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
            var other = new List<string>();
            int width = 0, height = 0;
            foreach (var part in query)
            {
                var kv = part.Split('=', 2);
                if (kv.Length == 2 && int.TryParse(kv[1], out var n) && n > 0)
                {
                    if (kv[0] is "w" or "width") { width = n; continue; }
                    if (kv[0] is "h" or "height") { height = n; continue; }
                }
                other.Add(part);
            }
            if (score == 0 && (width > 0 || height > 0)) score = (long)Math.Max(1, width) * Math.Max(1, height);
            var key = match.Success ? "fab/" + match.Groups[1].Value :
                uri.GetLeftPart(UriPartial.Authority) + SizeSuffix().Replace(path, "") + "?" + string.Join('&', other);
            // A plain original outranks a resized URL. Unrated Fab previews are fallback only.
            if (score == 0 && !path.Contains("/image_previews/", StringComparison.OrdinalIgnoreCase)) score = long.MaxValue;
            if (!images.TryGetValue(key, out var current) || score > current.Score)
                images[key] = (uri, score);
        }

        void Visit(JsonElement element, int depth)
        {
            if (depth > 12) return;
            if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var child in element.EnumerateArray()) Visit(child, depth + 1);
            }
            if (element.ValueKind != JsonValueKind.Object) return;
            var width = Dimension(element, "width");
            var height = Dimension(element, "height");
            foreach (var field in element.EnumerateObject())
            {
                if (field.Value.ValueKind == JsonValueKind.String &&
                    (field.Name.Contains("url", StringComparison.OrdinalIgnoreCase) || field.Name.Contains("src", StringComparison.OrdinalIgnoreCase)
                        || field.Name.Contains("image", StringComparison.OrdinalIgnoreCase)) &&
                    Uri.TryCreate(field.Value.GetString(), UriKind.Absolute, out var uri) && IsFab(uri))
                    Add(uri, (long)width * Math.Max(1, height));
                else if (field.Value.ValueKind is JsonValueKind.Array or JsonValueKind.Object) Visit(field.Value, depth + 1);
            }
        }
    }

    private static bool IsFab(Uri uri) => uri.Host.Equals("media.fab.com", StringComparison.OrdinalIgnoreCase) ||
        uri.Host.EndsWith(".media.fab.com", StringComparison.OrdinalIgnoreCase);

    private static int Dimension(JsonElement element, string key) =>
        element.TryGetProperty(key, out var field) && int.TryParse(field.ToString(), out var n) && n is > 0 and <= 100000 ? n : 0;

    [GeneratedRegex(@"/(?:image_previews/)?gallery_images/([0-9a-f-]{32,36})(?:/|\.)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GalleryPath();

    [GeneratedRegex(@"[_-](\d{2,5})x(\d{2,5})(?=\.[a-zA-Z]{3,5}$)", RegexOptions.CultureInvariant)]
    private static partial Regex SizeSuffix();
}
