using GameModeTurbo.Core.Models;
using GameModeTurbo.Core.Persistence;

namespace GameModeTurbo.Tests;

public sealed class PersistenceStoreTests : IDisposable
{
    private readonly string _tempDir;

    public PersistenceStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"GameModeTurboTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void JsonConfigStore_CreatesDefaultAndRoundTrips()
    {
        var path = Path.Combine(_tempDir, "config.json");
        var store = new JsonConfigStore(path);

        var loadedDefault = store.Load();
        Assert.True(File.Exists(path));
        Assert.Equal(GameProfileType.Valorant, loadedDefault.ActiveProfile);
        Assert.DoesNotContain("SysMain", loadedDefault.EnabledServices);

        loadedDefault.ActiveProfile = GameProfileType.CounterStrike2;
        loadedDefault.ForceKillAfterGracefulTimeout = true;
        loadedDefault.TargetPowerPlanName = "Bitsum Highest Performance";
        store.Save(loadedDefault);

        var reloaded = store.Load();
        Assert.Equal(GameProfileType.CounterStrike2, reloaded.ActiveProfile);
        Assert.True(reloaded.ForceKillAfterGracefulTimeout);
        Assert.Equal("Bitsum Highest Performance", reloaded.TargetPowerPlanName);
    }

    [Fact]
    public void JsonStateStore_AtomicSaveLoadAndClear()
    {
        var path = Path.Combine(_tempDir, "state.json");
        var store = new JsonStateStore(path);

        var empty = store.Load();
        Assert.False(empty.IsTurboActive);

        var snapshot = new TurboState
        {
            IsTurboActive = true,
            AppliedAtUtc = DateTimeOffset.UtcNow,
            AppliedProfile = GameProfileType.Valorant,
            OriginalPowerPlanGuid = "381b4222-f694-41f0-9685-ff5bb260df2e",
            StoppedServices = ["WSearch", "Spooler"],
            ClosedProcesses = ["chrome"]
        };

        store.Save(snapshot);
        Assert.True(File.Exists(path));
        Assert.False(File.Exists($"{path}.tmp"));

        var loaded = store.Load();
        Assert.True(loaded.IsTurboActive);
        Assert.Equal(GameProfileType.Valorant, loaded.AppliedProfile);
        Assert.Equal("381b4222-f694-41f0-9685-ff5bb260df2e", loaded.OriginalPowerPlanGuid);
        Assert.Equal(["WSearch", "Spooler"], loaded.StoppedServices);
        Assert.Equal(["chrome"], loaded.ClosedProcesses);

        store.Clear();
        Assert.False(File.Exists(path));
        Assert.False(store.Load().IsTurboActive);
    }
}
