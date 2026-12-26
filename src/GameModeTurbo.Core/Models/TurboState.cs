namespace GameModeTurbo.Core.Models;

/// <summary>
/// Representa el snapshot persistido en state.json para restaurar el sistema.
/// </summary>
public sealed class TurboState
{
    public bool IsTurboActive { get; set; }

    public DateTimeOffset? AppliedAtUtc { get; set; }

    public GameProfileType AppliedProfile { get; set; } = GameProfileType.Valorant;

    public string? OriginalPowerPlanGuid { get; set; }

    public List<string> StoppedServices { get; set; } = [];

    public List<string> ClosedProcesses { get; set; } = [];
}
