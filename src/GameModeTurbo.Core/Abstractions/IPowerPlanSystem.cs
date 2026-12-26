using GameModeTurbo.Core.Models;

namespace GameModeTurbo.Core.Abstractions;

public interface IPowerPlanSystem
{
    IReadOnlyList<PowerPlanInfo> ListPowerPlans();

    PowerPlanInfo? GetActivePowerPlan();

    bool TrySetActivePowerPlan(string guid, out string? error);
}
