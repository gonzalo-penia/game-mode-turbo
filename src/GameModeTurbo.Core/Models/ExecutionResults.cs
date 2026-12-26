namespace GameModeTurbo.Core.Models;

public sealed record MemorySnapshot(long TotalPhysicalBytes, long AvailablePhysicalBytes)
{
    public long UsedPhysicalBytes => Math.Max(0, TotalPhysicalBytes - AvailablePhysicalBytes);

    public double AvailableMegabytes => AvailablePhysicalBytes / (1024d * 1024d);

    public double TotalMegabytes => TotalPhysicalBytes / (1024d * 1024d);
}

public sealed record PowerPlanInfo(string Guid, string Name, bool IsActive);

public sealed record RunningProcessInfo(int Pid, string Name, long WorkingSetBytes, bool HasMainWindow);

public enum ProcessCloseOutcome
{
    ClosedGracefully,
    KilledAfterTimeout,
    AlreadyExited,
    TimeoutNotKilled,
    AccessDenied,
    BlockedByGuardrail,
    Failed
}

public sealed record ProcessCloseResult(
    int Pid,
    string ProcessName,
    ProcessCloseOutcome Outcome,
    string? Detail = null);

public enum WindowsServiceState
{
    Running,
    Stopped,
    StartPending,
    StopPending,
    Paused,
    NotFound,
    AccessDenied,
    Unknown
}

public sealed class TurboExecutionResult
{
    public bool IsDryRun { get; init; }

    public bool Success { get; set; } = true;

    public GameProfileType Profile { get; init; }

    public MemorySnapshot? MemoryBefore { get; set; }

    public MemorySnapshot? MemoryAfter { get; set; }

    public List<string> ProcessesTargeted { get; } = [];

    public List<string> ProcessesClosed { get; } = [];

    public List<string> ProcessesBlocked { get; } = [];

    public List<string> ProcessesFailed { get; } = [];

    public List<string> ServicesTargeted { get; } = [];

    public List<string> ServicesStopped { get; } = [];

    public List<string> ServicesBlocked { get; } = [];

    public List<string> ServicesSkippedNotRunning { get; } = [];

    public List<string> ServicesFailed { get; } = [];

    public string? PreviousPowerPlanGuid { get; set; }

    public string? PreviousPowerPlanName { get; set; }

    public string? TargetPowerPlanGuid { get; set; }

    public string? TargetPowerPlanName { get; set; }

    public bool PowerPlanChanged { get; set; }

    public List<ActionLogEntry> Logs { get; } = [];
}

public sealed class TurboRestoreResult
{
    public bool IsDryRun { get; init; }

    public bool Success { get; set; } = true;

    public bool HadActiveState { get; set; }

    public List<string> ServicesRestored { get; } = [];

    public List<string> ServicesFailed { get; } = [];

    public bool PowerPlanRestored { get; set; }

    public string? RestoredPowerPlanGuid { get; set; }

    public List<ActionLogEntry> Logs { get; } = [];
}
