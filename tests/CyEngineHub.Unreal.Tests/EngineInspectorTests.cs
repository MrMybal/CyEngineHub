using System.Text.Json;
using CyEngineHub.Unreal.Detection;
using CyEngineHub.Unreal.Models;

namespace CyEngineHub.Unreal.Tests;

public sealed class EngineInspectorTests : IDisposable
{
    private readonly string _testDirectory = Path.Combine(
        Path.GetTempPath(),
        "CyEngineHub.Tests",
        $"Moteur avec espaces é-{Guid.NewGuid():N}");

    [Fact]
    public async Task InspectorReadsSourceForkMetadataAndHealth()
    {
        var buildDirectory = Path.Combine(_testDirectory, "Engine", "Build");
        var editorPath = Path.Combine(
            _testDirectory,
            "Engine",
            "Binaries",
            "Win64",
            "UnrealEditor.exe");
        Directory.CreateDirectory(buildDirectory);
        Directory.CreateDirectory(Path.GetDirectoryName(editorPath)!);
        Directory.CreateDirectory(Path.Combine(
            _testDirectory,
            "Engine",
            "Binaries",
            "DotNET",
            "UnrealBuildTool"));
        Directory.CreateDirectory(Path.Combine(
            _testDirectory,
            "Engine",
            "Build",
            "BatchFiles"));
        Directory.CreateDirectory(Path.Combine(_testDirectory, "Engine", "Source"));
        Directory.CreateDirectory(Path.Combine(_testDirectory, ".git"));
        await File.WriteAllTextAsync(editorPath, string.Empty);
        await File.WriteAllTextAsync(
            Path.Combine(
                _testDirectory,
                "Engine",
                "Binaries",
                "DotNET",
                "UnrealBuildTool",
                "UnrealBuildTool.dll"),
            string.Empty);
        await File.WriteAllTextAsync(
            Path.Combine(_testDirectory, "Engine", "Build", "BatchFiles", "RunUAT.bat"),
            string.Empty);
        await File.WriteAllTextAsync(
            Path.Combine(buildDirectory, "Build.version"),
            JsonSerializer.Serialize(new
            {
                MajorVersion = 5,
                MinorVersion = 8,
                PatchVersion = 1,
                Changelist = 123456,
                BranchName = "++UE5+Release-5.8",
                BuildId = "test-build",
            }));

        var engine = await new EngineInspector().InspectAsync(new EngineCandidate(
            editorPath,
            "Configured paths",
            "{CUSTOM-58}",
            "CyEngine 5.8"));

        Assert.NotNull(engine);
        Assert.Equal(new EngineVersion(5, 8, 1), engine.Version);
        Assert.Equal(EngineInstallationType.SourceFork, engine.Type);
        Assert.Equal(EngineHealth.Healthy, engine.Health);
        Assert.Equal("CyEngine 5.8", engine.DisplayName);
        Assert.Equal("{CUSTOM-58}", engine.AssociationId);
        Assert.Empty(engine.HealthIssues);
    }

    [Theory]
    [InlineData(4, 27, "UE_4.27")]
    [InlineData(5, 9, "QuixelBridge_5.9")]
    [InlineData(5, 9, "FabPlugin_5.9")]
    public async Task EpicDiscoveryAndCachedEntriesUseTheInstalledEngineVersion(int major, int minor, string staleId)
    {
        var version = $"{major}.{minor}";
        var root = Path.Combine(_testDirectory, "UE_" + version);
        var build = Directory.CreateDirectory(Path.Combine(root, "Engine", "Build")).FullName;
        var bin = Directory.CreateDirectory(Path.Combine(root, "Engine", "Binaries", "Win64")).FullName;
        await File.WriteAllTextAsync(Path.Combine(build, "Build.version"),
            JsonSerializer.Serialize(new { MajorVersion = major, MinorVersion = minor, PatchVersion = 2 }));
        await File.WriteAllTextAsync(Path.Combine(build, "InstalledBuild.txt"), "");
        await File.WriteAllTextAsync(Path.Combine(bin, major == 4 ? "UE4Editor.exe" : "UnrealEditor.exe"), "");
        var manifests = Directory.CreateDirectory(Path.Combine(_testDirectory, "Epic", "EpicGamesLauncher", "Data", "Manifests")).FullName;
        foreach (var app in new[] { "QuixelBridge_", "FabPlugin_", "UE_" })
            await File.WriteAllTextAsync(Path.Combine(manifests, app + ".item"),
                JsonSerializer.Serialize(new { InstallLocation = root, AppName = app + version, DisplayName = app }));
        await File.WriteAllTextAsync(Path.Combine(manifests, "invalid-null.item"), "null");
        await File.WriteAllTextAsync(Path.Combine(manifests, "invalid-array.item"), "[]");
        var candidate = Assert.Single(await new EpicManifestEngineDiscoverySource(_testDirectory).DiscoverAsync());
        Assert.Equal(version, candidate.Identifier);
        var engine = await new EngineInspector().InspectAsync(candidate);
        Assert.NotNull(engine);
        Assert.Equal(version, engine.AssociationId);
        var cached = engine with { AssociationId = staleId, DisplayName = "Quixel Bridge" };
        var refreshed = Assert.Single(await EngineCatalogValidation.ValidateAsync([cached]));
        Assert.Equal(version, refreshed.AssociationId);
        Assert.Equal("Unreal Engine " + version, refreshed.DisplayName);
    }

    public void Dispose()
    {
        if (Directory.Exists(_testDirectory))
        {
            Directory.Delete(_testDirectory, recursive: true);
        }
    }
}

