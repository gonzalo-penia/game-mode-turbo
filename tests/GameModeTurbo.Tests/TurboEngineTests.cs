using GameModeTurbo.Core.Abstractions;
using GameModeTurbo.Core.Engine;
using GameModeTurbo.Core.Models;

namespace GameModeTurbo.Tests;

public class TurboEngineTests
{
    private const string BalancedGuid = "381b4222-f694-41f0-9685-ff5bb260df2e";
    private const string HighPerfGuid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    private const string PowerSaverGuid = "a1841308-3541-4fab-bc81-f71556f20b4a";

    [Fact]
    public async Task SimulateAsync_DoesNotMutateSystemOrPersistState()
    {
        var harness = new TestHarness();
        harness.Processes.Running.Add(new RunningProcessInfo(101, "chrome", 512L * 1024 * 1024, true));
        harness.Services.States["WSearch"] = WindowsServiceState.Running;

        var config = new AppConfig
        {
            ActiveProfile = GameProfileType.Valorant,
            TargetPowerPlanName = "Alto rendimiento",
            EnabledServices = ["WSearch"]
        };

        var result = await harness.Engine.SimulateAsync(config);

        Assert.True(result.IsDryRun);
        Assert.True(result.Success);
        Assert.Single(result.ProcessesClosed);
        Assert.Single(result.ServicesStopped);
        Assert.True(result.PowerPlanChanged);

        Assert.Empty(harness.Processes.CloseCalls);
        Assert.Empty(harness.Services.StopCalls);
        Assert.Empty(harness.PowerPlans.SetActiveCalls);
        Assert.Equal(0, harness.StateStore.SaveCount);
        Assert.False(harness.StateStore.State.IsTurboActive);
    }

    [Fact]
    public async Task ActivateAsync_BlocksAntiCheatsGamesWindowsCriticalAndActiveProfileLauncher()
    {
        var harness = new TestHarness();
        harness.Processes.Running.AddRange([
            new RunningProcessInfo(1, "vgc", 10, false),
            new RunningProcessInfo(2, "VALORANT-Win64-Shipping", 10, true),
            new RunningProcessInfo(3, "csrss", 10, false),
            new RunningProcessInfo(4, "RiotClientServices", 10, true),
            new RunningProcessInfo(5, "steam", 10, true),
            new RunningProcessInfo(6, "chrome", 200, true)
        ]);

        var config = new AppConfig
        {
            ActiveProfile = GameProfileType.Valorant,
            EnableServiceOptimization = false,
            EnablePowerPlanSwitch = false,
            ProcessCategories = new(StringComparer.OrdinalIgnoreCase)
            {
                ["Custom"] = ["vgc", "VALORANT-Win64-Shipping.exe", "csrss", "RiotClientServices", "steam", "chrome"]
            },
            CategoryEnabled = new(StringComparer.OrdinalIgnoreCase)
            {
                ["Custom"] = true
            }
        };

        var result = await harness.Engine.ActivateAsync(config);

        Assert.True(result.Success);
        Assert.Equal(4, result.ProcessesBlocked.Count);
        Assert.Equal(["steam", "chrome"], harness.Processes.CloseCalls);
    }

    [Fact]
    public async Task ActivateAndRestore_RoundTrip_StopsOnlyRunningAllowlistedServicesAndRestoresPowerPlan()
    {
        var harness = new TestHarness();
        harness.Services.States["WSearch"] = WindowsServiceState.Running;
        harness.Services.States["Spooler"] = WindowsServiceState.Stopped;
        harness.Services.States["WinDefend"] = WindowsServiceState.Running;

        var config = new AppConfig
        {
            ActiveProfile = GameProfileType.CounterStrike2,
            EnableProcessClosing = false,
            EnableServiceOptimization = true,
            EnablePowerPlanSwitch = true,
            TargetPowerPlanName = "Alto rendimiento",
            EnabledServices = ["WSearch", "Spooler", "WinDefend"]
        };

        var activateResult = await harness.Engine.ActivateAsync(config);

        Assert.True(activateResult.Success);
        Assert.Equal(["WSearch"], activateResult.ServicesStopped);
        Assert.Equal(["Spooler"], activateResult.ServicesSkippedNotRunning);
        Assert.Equal(["WinDefend"], activateResult.ServicesBlocked);
        Assert.True(activateResult.PowerPlanChanged);
        Assert.Equal(BalancedGuid, harness.StateStore.State.OriginalPowerPlanGuid);
        Assert.Equal(["WSearch"], harness.StateStore.State.StoppedServices);
        Assert.Equal(HighPerfGuid, harness.PowerPlans.ActiveGuid);

        var restoreResult = await harness.Engine.RestoreAsync();

        Assert.True(restoreResult.Success);
        Assert.True(restoreResult.HadActiveState);
        Assert.True(restoreResult.PowerPlanRestored);
        Assert.Equal(["WSearch"], restoreResult.ServicesRestored);
        Assert.Equal(BalancedGuid, harness.PowerPlans.ActiveGuid);
        Assert.Equal(WindowsServiceState.Running, harness.Services.States["WSearch"]);
        Assert.Equal(WindowsServiceState.Stopped, harness.Services.States["Spooler"]);
        Assert.False(harness.StateStore.State.IsTurboActive);
        Assert.True(harness.StateStore.ClearCount >= 1);
    }

    [Fact]
    public async Task ActivateAsync_CalledTwice_PreservesOriginalPowerPlanGuid()
    {
        var harness = new TestHarness();

        var firstConfig = new AppConfig
        {
            EnableProcessClosing = false,
            EnableServiceOptimization = false,
            TargetPowerPlanName = "Alto rendimiento"
        };

        var secondConfig = new AppConfig
        {
            EnableProcessClosing = false,
            EnableServiceOptimization = false,
            TargetPowerPlanName = "Economizador"
        };

        await harness.Engine.ActivateAsync(firstConfig);
        await harness.Engine.ActivateAsync(secondConfig);

        Assert.Equal(PowerSaverGuid, harness.PowerPlans.ActiveGuid);
        Assert.Equal(BalancedGuid, harness.StateStore.State.OriginalPowerPlanGuid);
    }

    [Fact]
    public async Task ActivateAsync_WithoutAdmin_ClosesUserProcessesAndSkipsServicesGracefully()
    {
        var harness = new TestHarness { Metrics = { IsAdmin = false } };
        harness.Processes.Running.Add(new RunningProcessInfo(42, "chrome", 100, true));
        harness.Services.States["WSearch"] = WindowsServiceState.Running;

        var config = new AppConfig
        {
            EnablePowerPlanSwitch = false,
            EnabledServices = ["WSearch"]
        };

        var result = await harness.Engine.ActivateAsync(config);

        Assert.True(result.Success);
        Assert.Equal(["chrome"], harness.Processes.CloseCalls);
        Assert.Empty(harness.Services.StopCalls);
        Assert.Contains(result.Logs, l => l.Level == ActionLogLevel.Warning && l.Category == "SERVICIOS");
    }

    [Fact]
    public async Task RestoreAsync_WithoutAdmin_PreservesUnrestoredServicesInState()
    {
        var harness = new TestHarness { Metrics = { IsAdmin = false } };
        harness.StateStore.State = new TurboState
        {
            IsTurboActive = true,
            OriginalPowerPlanGuid = BalancedGuid,
            StoppedServices = ["WSearch", "Spooler"]
        };
        harness.PowerPlans.ActiveGuid = HighPerfGuid;

        var result = await harness.Engine.RestoreAsync();

        Assert.False(result.Success);
        Assert.True(result.HadActiveState);
        Assert.True(result.PowerPlanRestored);
        Assert.Equal(["WSearch", "Spooler"], result.ServicesFailed);
        Assert.True(harness.StateStore.State.IsTurboActive);
        Assert.Equal(["WSearch", "Spooler"], harness.StateStore.State.StoppedServices);
        Assert.Null(harness.StateStore.State.OriginalPowerPlanGuid);
        Assert.Equal(0, harness.StateStore.ClearCount);
    }

    private sealed class TestHarness
    {
        public FakeProcessSystem Processes { get; } = new();
        public FakeServiceSystem Services { get; } = new();
        public FakePowerPlanSystem PowerPlans { get; } = new();
        public FakeMetricsProvider Metrics { get; } = new();
        public FakeStateStore StateStore { get; } = new();
        public TurboEngine Engine { get; }

        public TestHarness()
        {
            Engine = new TurboEngine(Processes, Services, PowerPlans, Metrics, StateStore);
        }
    }

    private sealed class FakeProcessSystem : IProcessSystem
    {
        public List<RunningProcessInfo> Running { get; } = [];
        public List<string> CloseCalls { get; } = [];

        public IReadOnlyList<RunningProcessInfo> GetRunningProcesses() => Running;

        public ProcessCloseResult TryCloseProcess(int pid, string expectedProcessName, int gracefulTimeoutMs, bool allowForceKill)
        {
            CloseCalls.Add(expectedProcessName);
            return new ProcessCloseResult(pid, expectedProcessName, ProcessCloseOutcome.ClosedGracefully);
        }
    }

    private sealed class FakeServiceSystem : IServiceSystem
    {
        public Dictionary<string, WindowsServiceState> States { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> StopCalls { get; } = [];
        public List<string> StartCalls { get; } = [];

        public WindowsServiceState GetServiceState(string serviceName)
            => States.TryGetValue(serviceName, out var state) ? state : WindowsServiceState.NotFound;

        public bool TryStopService(string serviceName, TimeSpan timeout, out string? error)
        {
            StopCalls.Add(serviceName);
            States[serviceName] = WindowsServiceState.Stopped;
            error = null;
            return true;
        }

        public bool TryStartService(string serviceName, TimeSpan timeout, out string? error)
        {
            StartCalls.Add(serviceName);
            States[serviceName] = WindowsServiceState.Running;
            error = null;
            return true;
        }
    }

    private sealed class FakePowerPlanSystem : IPowerPlanSystem
    {
        public string ActiveGuid { get; set; } = BalancedGuid;
        public List<string> SetActiveCalls { get; } = [];

        private readonly List<PowerPlanInfo> _plans =
        [
            new(BalancedGuid, "Equilibrado", false),
            new(HighPerfGuid, "Alto rendimiento", false),
            new(PowerSaverGuid, "Economizador", false)
        ];

        public IReadOnlyList<PowerPlanInfo> ListPowerPlans()
            => _plans.Select(p => p with { IsActive = string.Equals(p.Guid, ActiveGuid, StringComparison.OrdinalIgnoreCase) }).ToList();

        public PowerPlanInfo? GetActivePowerPlan()
            => ListPowerPlans().FirstOrDefault(p => p.IsActive);

        public bool TrySetActivePowerPlan(string guid, out string? error)
        {
            SetActiveCalls.Add(guid);
            ActiveGuid = guid;
            error = null;
            return true;
        }
    }

    private sealed class FakeMetricsProvider : ISystemMetricsProvider
    {
        public bool IsAdmin { get; set; } = true;

        public MemorySnapshot GetMemorySnapshot() => new(16L * 1024 * 1024 * 1024, 8L * 1024 * 1024 * 1024);

        public bool IsRunningAsAdministrator() => IsAdmin;
    }

    private sealed class FakeStateStore : IStateStore
    {
        public TurboState State { get; set; } = new();
        public int SaveCount { get; private set; }
        public int ClearCount { get; private set; }

        public TurboState Load() => new()
        {
            IsTurboActive = State.IsTurboActive,
            AppliedAtUtc = State.AppliedAtUtc,
            AppliedProfile = State.AppliedProfile,
            OriginalPowerPlanGuid = State.OriginalPowerPlanGuid,
            StoppedServices = [.. State.StoppedServices],
            ClosedProcesses = [.. State.ClosedProcesses]
        };

        public void Save(TurboState state)
        {
            SaveCount++;
            State = state;
        }

        public void Clear()
        {
            ClearCount++;
            State = new TurboState();
        }
    }
}
