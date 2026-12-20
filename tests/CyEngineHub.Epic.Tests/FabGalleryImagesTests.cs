using System.Text.Json;
using CyEngineHub.Fab.Remote;
using CyEngineHub.Fab.Storage;

namespace CyEngineHub.Epic.Tests;

public sealed class FabGalleryImagesTests
{
    [Fact]
    public void PrefersHighestResolutionBeforeApplyingTheLimit()
    {
        const string prefix = "https://media.fab.com/image_previews/gallery_images/d0f02ae6-9c2c-4805-9a60-5cba8f29561f/";
        var details = JsonSerializer.SerializeToElement(new
        {
            images = Enumerable.Range(1, 80).Select(n => new { width = n * 40, height = n * 30, url = prefix + n + ".jpg" }),
            other = new { url = "https://media.fab.com/image_previews/gallery_images/88e2a160-2819-4bab-900a-c6a89e1669bb/other.jpg" }
        });
        var result = FabGalleryImages.SelectBest([new Uri(prefix + "cover.jpg")], details);
        Assert.Equal(2, result.Length);
        Assert.Equal(prefix + "80.jpg", result[0].AbsoluteUri);
        Assert.EndsWith("other.jpg", result[1].AbsolutePath, StringComparison.Ordinal);
    }

    [Fact]
    public void CachedSizesCollapseButDistinctAssetsAndSignedLinksStayIntact()
    {
        var result = FabGalleryImages.SelectBest([
            new("https://example.test/image?asset=1&w=160"),
            new("https://example.test/image?asset=2&w=160"),
            new("https://example.test/image?asset=1&w=2048"),
            new("https://example.test/other_200x130.jpg"),
            new("https://example.test/other_1920x1080.jpg"),
            new("https://example.test/other.jpg"),
            new("http://insecure.test/image.jpg")]);
        Assert.Equal(3, result.Length);
        Assert.Equal("?asset=1&w=2048", result[0].Query);
        Assert.Equal("?asset=2&w=160", result[1].Query);
        Assert.Equal("/other.jpg", result[2].AbsolutePath);
    }

    [Fact]
    public void MeasuringMissingLibraryDoesNotCreateIt()
    {
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Assert.ThrowsAny<IOException>(() => MarketplaceStorageRouter.MeasureLibrary(missing));
        Assert.False(Directory.Exists(missing));
    }
}
