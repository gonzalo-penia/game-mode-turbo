using GameModeTurbo.Core.Abstractions;
using GameModeTurbo.Core.Engine;
using GameModeTurbo.Core.Models;
using GameModeTurbo.Core.Persistence;

namespace GameModeTurbo.Tests;

public sealed class TurboEngineQueriesTests : IDisposable
{
    private readonly string _tempDir;

    public TurboEngineQueriesTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"GameModeTurboQueriesTests-{Guid.NewGuid():N}");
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
    public void CountMatchingRunningProcesses_CountsOnlyEnabledCategoriesAndExcludesProtectedAndActiveLauncher()
    {
        var processes = new FakeProcessSystem
        {
            Running =
            [
                new RunningProcessInfo(1, "chrome", 200, true),
                new RunningProcessInfo(2, "chrome", 150, false),
                new RunningProcessInfo(3, "Spotify", 100, true), // Disabled category
                new RunningProcessInfo(4, "RiotClientServices", 120, true), // Protected in Valorant profile
                new RunningProcessInfo(5, "steam", 120, true), // Not protected in Valorant profile
                new RunningProcessInfo(6, "vgc", 50, false) // Immutable protected
            ]
        };

        var engine = new TurboEngine(
            processes,
            new FakeServiceSystem(),
            new FakePowerPlanSystem(),
            new FakeMetricsProvider(),
            new FakeStateStore());

        var config = new AppConfig
        {
            ActiveProfile = GameProfileType.Valorant,
            ProcessCategories = new(StringComparer.OrdinalIgnoreCase)
            {
                ["Navegadores"] = ["chrome", "vgc"],
                ["Launchers"] = ["RiotClientServices", "steam"],
                ["Apps opcionales"] = ["Spotify"]
            },
            CategoryEnabled = new(StringComparer.OrdinalIgnoreCase)
            {
                ["Navegadores"] = true,
                ["Launchers"] = true,
                ["Apps opcionales"] = false
            }
        };

        // chrome (2) + steam (1) = 3
        Assert.Equal(3, engine.CountMatchingRunningProcesses(config));

        // En CS2: steam queda protegido y RiotClientServices deja de estarlo -> chrome (2) + RiotClientServices (1) = 3
        config.ActiveProfile = GameProfileType.CounterStrike2;
        Assert.Equal(3, engine.CountMatchingRunningProcesses(config));
    }

    [Fact]
    public void QueryMethods_DelegateCleanlyToAbstractions()
    {
        var processes = new FakeProcessSystem
        {
            Running = [new RunningProcessInfo(10, "chrome", 100, true)]
        };
        var services = new FakeServiceSystem
        {
            States = { ["WSearch"] = WindowsServiceState.Running }
        };
        var powerPlans = new FakePowerPlanSystem();

        var engine = new TurboEngine(
            processes,
            services,
            powerPlans,
            new FakeMetricsProvider(),
            new FakeStateStore());

        Assert.Single(engine.GetCandidateRunningProcesses());
        Assert.Equal(WindowsServiceState.Running, engine.GetServiceState("WSearch"));
        Assert.Equal(2, engine.GetAvailablePowerPlans().Count);
        Assert.Equal("Equilibrado", engine.GetActivePowerPlan()?.Name);
    }

    [Fact]
    public void JsonConfigStore_ReloadPreservesCaseInsensitiveDictionaryLookups()
    {
        var path = Path.Combine(_tempDir, "config.json");
        var store = new JsonConfigStore(path);

        var config = store.Load();
        config.GracefulCloseTimeoutMs = 50; // Should be clamped to 250 on reload
        store.Save(config);

        var reloaded = store.Load();
        Assert.True(reloaded.ProcessCategories.ContainsKey("navegadores"));
        Assert.True(reloaded.CategoryEnabled.ContainsKey("navegadores"));
        Assert.True(reloaded.CategoryEnabled["NAVEGADORES"]);
        Assert.Equal(250, reloaded.GracefulCloseTimeoutMs);
    }

    private sealed class FakeProcessSystem : IProcessSystem
    {
        public List<RunningProcessInfo> Running { get; init; } = [];
        public IReadOnlyList<RunningProcessInfo> GetRunningProcesses() => Running;
        public ProcessCloseResult TryCloseProcess(int pid, string expectedProcessName, int gracefulTimeoutMs, bool allowForceKill)
            => new(pid, expectedProcessName, ProcessCloseOutcome.ClosedGracefully);
    }

    private sealed class FakeServiceSystem : IServiceSystem
    {
        public Dictionary<string, WindowsServiceState> States { get; } = new(StringComparer.OrdinalIgnoreCase);
        public WindowsServiceState GetServiceState(string serviceName)
            => States.TryGetValue(serviceName, out var state) ? state : WindowsServiceState.NotFound;
        public bool TryStopService(string serviceName, TimeSpan timeout, out string? error)
        {
            error = null;
            return true;
        }
        public bool TryStartService(string serviceName, TimeSpan timeout, out string? error)
        {
            error = null;
            return true;
        }
    }

    private sealed class FakePowerPlanSystem : IPowerPlanSystem
    {
        private readonly List<PowerPlanInfo> _plans =
        [
            new("381b4222-f694-41f0-9685-ff5bb260df2e", "Equilibrado", true),
            new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", "Alto rendimiento", false)
        ];

        public IReadOnlyList<PowerPlanInfo> ListPowerPlans() => _plans;
        public PowerPlanInfo? GetActivePowerPlan() => _plans[0];
        public bool TrySetActivePowerPlan(string guid, out string? error)
        {
            error = null;
            return true;
        }
    }

    private sealed class FakeMetricsProvider : ISystemMetricsProvider
    {
        public MemorySnapshot GetMemorySnapshot() => new(16L * 1024 * 1024 * 1024, 8L * 1024 * 1024 * 1024);
        public bool IsRunningAsAdministrator() => true;
    }

    private sealed class FakeStateStore : IStateStore
    {
        public TurboState Load() => new();
        public void Save(TurboState state) { }
        public void Clear() { }
    }
}
