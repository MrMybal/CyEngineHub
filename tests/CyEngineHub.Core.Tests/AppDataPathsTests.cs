using CyEngineHub.Infrastructure.AppData;

namespace CyEngineHub.Core.Tests;

public sealed class AppDataPathsTests
{
    [Fact]
    public void ResolveMigratesLegacyProfileAndDatabase()
    {
        using var temporary = new TemporaryDirectory();
        var executableDirectory = Directory.CreateDirectory(
            Path.Combine(temporary.Path, "Executable")).FullName;
        var localAppData = Directory.CreateDirectory(
            Path.Combine(temporary.Path, "LocalAppData")).FullName;
        var legacyRoot = Directory.CreateDirectory(
            Path.Combine(localAppData, "CyUEHub")).FullName;
        File.WriteAllText(Path.Combine(legacyRoot, "cyuehub.db"), "legacy-database");

        var paths = AppDataPaths.Resolve(executableDirectory, localAppData);

        Assert.Equal(Path.Combine(localAppData, "CyEngineHub"), paths.RootDirectory);
        Assert.Equal(Path.Combine(paths.RootDirectory, "cyenginehub.db"), paths.DatabasePath);
        Assert.Equal("legacy-database", File.ReadAllText(paths.DatabasePath));
        Assert.False(Directory.Exists(legacyRoot));
        Assert.False(paths.IsPortable);
    }

    [Fact]
    public void ResolveMigratesLegacyPortableDatabaseInPlace()
    {
        using var temporary = new TemporaryDirectory();
        File.WriteAllText(Path.Combine(temporary.Path, "portable.flag"), string.Empty);
        var dataDirectory = Directory.CreateDirectory(
            Path.Combine(temporary.Path, "Data")).FullName;
        var legacyDatabase = Path.Combine(dataDirectory, "cyuehub.db");
        File.WriteAllText(legacyDatabase, "portable-database");

        var paths = AppDataPaths.Resolve(temporary.Path);

        Assert.True(paths.IsPortable);
        Assert.Equal(Path.Combine(dataDirectory, "cyenginehub.db"), paths.DatabasePath);
        Assert.Equal("portable-database", File.ReadAllText(paths.DatabasePath));
        Assert.False(File.Exists(legacyDatabase));
    }

    [Fact]
    public void ManagedPortableArchiveKeepsDataLocalWithoutLegacyFlag()
    {
        using var temporary = new TemporaryDirectory();
        var engine = Directory.CreateDirectory(Path.Combine(temporary.Path, "_cyinstall"));
        File.WriteAllText(Path.Combine(engine.FullName, "portable.json"), "{\"portable_format\":1,\"app_id\":\"mrmybal.cyenginehub\"}");
        var external = Directory.CreateDirectory(Path.Combine(temporary.Path, "OutsideProfile")).FullName;
        var paths = AppDataPaths.Resolve(temporary.Path, external);
        Assert.True(paths.IsPortable);
        Assert.Equal(Path.Combine(temporary.Path, "Data"), paths.RootDirectory);
        Assert.Equal(Path.Combine(paths.RootDirectory, "Logs"), paths.LogsDirectory);
        Assert.False(Directory.Exists(Path.Combine(external, "CyEngineHub")));
        File.WriteAllText(Path.Combine(engine.FullName, "portable.json"), "damaged marker");
        Assert.Equal(paths.RootDirectory, AppDataPaths.Resolve(temporary.Path, external).RootDirectory);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"CyEngineHub-AppDataTests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
