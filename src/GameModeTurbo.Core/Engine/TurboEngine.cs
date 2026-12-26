using GameModeTurbo.Core.Abstractions;
using GameModeTurbo.Core.Models;
using GameModeTurbo.Core.Persistence;
using GameModeTurbo.Core.Platform;
using GameModeTurbo.Core.Security;

namespace GameModeTurbo.Core.Engine;

public sealed class TurboEngine
{
    private static readonly TimeSpan ServiceOperationTimeout = TimeSpan.FromSeconds(10);

    private readonly IProcessSystem _processSystem;
    private readonly IServiceSystem _serviceSystem;
    private readonly IPowerPlanSystem _powerPlanSystem;
    private readonly ISystemMetricsProvider _metricsProvider;
    private readonly IStateStore _stateStore;
    private readonly IActionLogSink? _logSink;

    public TurboEngine(
        IProcessSystem processSystem,
        IServiceSystem serviceSystem,
        IPowerPlanSystem powerPlanSystem,
        ISystemMetricsProvider metricsProvider,
        IStateStore stateStore,
        IActionLogSink? logSink = null)
    {
        _processSystem = processSystem;
        _serviceSystem = serviceSystem;
        _powerPlanSystem = powerPlanSystem;
        _metricsProvider = metricsProvider;
        _stateStore = stateStore;
        _logSink = logSink;
    }

    public static TurboEngine CreateDefault(string baseDirectory)
    {
        var statePath = Path.Combine(baseDirectory, "state.json");
        var logsDir = Path.Combine(baseDirectory, "logs");

        return new TurboEngine(
            new WindowsProcessSystem(),
            new WindowsServiceSystem(),
            new WindowsPowerPlanSystem(),
            new WindowsSystemMetricsProvider(),
            new JsonStateStore(statePath),
            new FileActionLogSink(logsDir));
    }

    public TurboState GetCurrentState() => _stateStore.Load();

    public bool IsRunningAsAdministrator() => _metricsProvider.IsRunningAsAdministrator();

    public MemorySnapshot GetMemorySnapshot() => _metricsProvider.GetMemorySnapshot();

    public IReadOnlyList<PowerPlanInfo> GetAvailablePowerPlans() => _powerPlanSystem.ListPowerPlans();

    public PowerPlanInfo? GetActivePowerPlan() => _powerPlanSystem.GetActivePowerPlan();

    public WindowsServiceState GetServiceState(string serviceName) => _serviceSystem.GetServiceState(serviceName);

    public IReadOnlyList<RunningProcessInfo> GetCandidateRunningProcesses() => _processSystem.GetRunningProcesses();

    public int CountMatchingRunningProcesses(AppConfig config)
    {
        var enabledTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (category, names) in config.ProcessCategories)
        {
            var isEnabled = !config.CategoryEnabled.TryGetValue(category, out var flag) || flag;
            if (!isEnabled)
            {
                continue;
            }

            foreach (var rawName in names)
            {
                var normalized = ProtectedGuardrails.NormalizeProcessName(rawName);
                if (string.IsNullOrEmpty(normalized))
                {
                    continue;
                }

                if (ProtectedGuardrails.IsProcessProtectedForProfile(normalized, config.ActiveProfile))
                {
                    continue;
                }

                enabledTargets.Add(normalized);
            }
        }

        if (enabledTargets.Count == 0)
        {
            return 0;
        }

        var running = _processSystem.GetRunningProcesses();
        return running.Count(p =>
        {
            var normalized = ProtectedGuardrails.NormalizeProcessName(p.Name);
            return enabledTargets.Contains(normalized)
                && !ProtectedGuardrails.IsProcessProtectedForProfile(normalized, config.ActiveProfile);
        });
    }

    public Task<TurboExecutionResult> SimulateAsync(AppConfig config, CancellationToken ct = default)
    {
        return Task.Run(() => ExecuteInternal(config, isDryRun: true, ct), ct);
    }

    public Task<TurboExecutionResult> ActivateAsync(AppConfig config, CancellationToken ct = default)
    {
        return Task.Run(() => ExecuteInternal(config, isDryRun: false, ct), ct);
    }

    public Task<TurboRestoreResult> RestoreAsync(bool isDryRun = false, CancellationToken ct = default)
    {
        return Task.Run(() => RestoreInternal(isDryRun, ct), ct);
    }

    private TurboExecutionResult ExecuteInternal(AppConfig config, bool isDryRun, CancellationToken ct)
    {
        var result = new TurboExecutionResult
        {
            IsDryRun = isDryRun,
            Profile = config.ActiveProfile,
            MemoryBefore = _metricsProvider.GetMemorySnapshot()
        };

        var state = _stateStore.Load();
        var isAdmin = _metricsProvider.IsRunningAsAdministrator();
        var stateChanged = false;

        Log(result.Logs, ActionLogLevel.Info, "ENGINE",
            isDryRun
                ? $"Simulación iniciada para perfil '{config.ActiveProfile}' (sin cambios reales)."
                : $"Activando Modo Turbo para perfil '{config.ActiveProfile}'...",
            isDryRun);

        Log(result.Logs, ActionLogLevel.Info, "MEMORIA",
            $"RAM disponible inicial: {result.MemoryBefore.AvailableMegabytes:N0} MB / {result.MemoryBefore.TotalMegabytes:N0} MB.",
            isDryRun);

        if (config.EnableProcessClosing)
        {
            ProcessStage(config, isDryRun, result, state, ref stateChanged, ct);
        }
        else
        {
            Log(result.Logs, ActionLogLevel.Info, "PROCESOS", "Cierre de procesos desactivado en la configuración.", isDryRun);
        }

        if (config.EnableServiceOptimization)
        {
            ServiceStage(config, isDryRun, isAdmin, result, state, ref stateChanged, ct);
        }
        else
        {
            Log(result.Logs, ActionLogLevel.Info, "SERVICIOS", "Pausa temporal de servicios desactivada en la configuración.", isDryRun);
        }

        if (config.EnablePowerPlanSwitch)
        {
            PowerPlanStage(config, isDryRun, result, state, ref stateChanged);
        }
        else
        {
            Log(result.Logs, ActionLogLevel.Info, "ENERGÍA", "Cambio de plan de energía desactivado en la configuración.", isDryRun);
        }

        if (!isDryRun && stateChanged)
        {
            state.IsTurboActive = true;
            state.AppliedAtUtc = DateTimeOffset.UtcNow;
            state.AppliedProfile = config.ActiveProfile;
            _stateStore.Save(state);
        }
        else if (!isDryRun && !state.IsTurboActive && (result.ProcessesClosed.Count > 0 || result.ServicesStopped.Count > 0 || result.PowerPlanChanged))
        {
            state.IsTurboActive = true;
            state.AppliedAtUtc = DateTimeOffset.UtcNow;
            state.AppliedProfile = config.ActiveProfile;
            _stateStore.Save(state);
        }

        result.MemoryAfter = _metricsProvider.GetMemorySnapshot();
        var deltaMb = result.MemoryAfter.AvailableMegabytes - result.MemoryBefore.AvailableMegabytes;
        var deltaText = isDryRun ? "N/A (simulación)" : $"{deltaMb:+0;-0;0} MB";

        result.Success = result.ProcessesFailed.Count == 0 && result.ServicesFailed.Count == 0;

        Log(result.Logs, ActionLogLevel.Info, "RESUMEN",
            $"Procesos {(isDryRun ? "a cerrar" : "cerrados")}: {result.ProcessesClosed.Count} (bloqueados: {result.ProcessesBlocked.Count}, fallidos: {result.ProcessesFailed.Count}) | " +
            $"Servicios {(isDryRun ? "a pausar" : "pausados")}: {result.ServicesStopped.Count} (no activos: {result.ServicesSkippedNotRunning.Count}, bloqueados: {result.ServicesBlocked.Count}, fallidos: {result.ServicesFailed.Count}) | " +
            $"Plan cambiado: {(result.PowerPlanChanged ? "Sí" : "No")} | RAM delta: {deltaText}.",
            isDryRun);

        _logSink?.WriteEntries(result.Logs);
        return result;
    }

    private void ProcessStage(
        AppConfig config,
        bool isDryRun,
        TurboExecutionResult result,
        TurboState state,
        ref bool stateChanged,
        CancellationToken ct)
    {
        var configuredNames = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (category, names) in config.ProcessCategories)
        {
            var isEnabled = !config.CategoryEnabled.TryGetValue(category, out var flag) || flag;
            if (!isEnabled)
            {
                continue;
            }

            foreach (var rawName in names)
            {
                var trimmed = rawName?.Trim() ?? string.Empty;
                if (string.IsNullOrEmpty(trimmed))
                {
                    continue;
                }

                var key = ProtectedGuardrails.NormalizeProcessName(trimmed);
                if (seen.Add(key))
                {
                    configuredNames.Add(trimmed);
                }
            }
        }

        if (configuredNames.Count == 0)
        {
            Log(result.Logs, ActionLogLevel.Info, "PROCESOS", "No hay procesos configurados en categorías activas.", isDryRun);
            return;
        }

        var running = _processSystem.GetRunningProcesses();

        foreach (var name in configuredNames)
        {
            ct.ThrowIfCancellationRequested();

            if (ProtectedGuardrails.IsProcessProtectedForProfile(name, config.ActiveProfile))
            {
                result.ProcessesBlocked.Add(name);
                Log(result.Logs, ActionLogLevel.Blocked, "GUARDRAIL",
                    $"Proceso '{name}' bloqueado por regla inmutable o launcher requerido del perfil '{config.ActiveProfile}'.",
                    isDryRun);
                continue;
            }

            var normalizedTarget = ProtectedGuardrails.NormalizeProcessName(name);
            var matches = running
                .Where(p => string.Equals(
                    ProtectedGuardrails.NormalizeProcessName(p.Name),
                    normalizedTarget,
                    StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (matches.Count == 0)
            {
                continue;
            }

            foreach (var proc in matches)
            {
                ct.ThrowIfCancellationRequested();

                var label = $"{proc.Name} (PID {proc.Pid})";
                result.ProcessesTargeted.Add(label);

                if (isDryRun)
                {
                    var mb = proc.WorkingSetBytes / (1024d * 1024d);
                    result.ProcessesClosed.Add(label);
                    Log(result.Logs, ActionLogLevel.Info, "PROCESOS",
                        $"Se cerraría {label} (~{mb:N0} MB).",
                        isDryRun: true);
                    continue;
                }

                var closeResult = _processSystem.TryCloseProcess(
                    proc.Pid,
                    proc.Name,
                    config.GracefulCloseTimeoutMs,
                    config.ForceKillAfterGracefulTimeout);

                switch (closeResult.Outcome)
                {
                    case ProcessCloseOutcome.ClosedGracefully:
                    case ProcessCloseOutcome.KilledAfterTimeout:
                    case ProcessCloseOutcome.AlreadyExited:
                        result.ProcessesClosed.Add(label);
                        AddUnique(state.ClosedProcesses, proc.Name);
                        stateChanged = true;
                        Log(result.Logs, ActionLogLevel.Info, "PROCESOS",
                            $"{label}: {FormatCloseOutcome(closeResult)}.");
                        break;

                    case ProcessCloseOutcome.BlockedByGuardrail:
                        result.ProcessesBlocked.Add(label);
                        Log(result.Logs, ActionLogLevel.Blocked, "GUARDRAIL",
                            $"{label}: {closeResult.Detail ?? "Bloqueado por denylist inmutable."}");
                        break;

                    default:
                        result.ProcessesFailed.Add(label);
                        Log(result.Logs, ActionLogLevel.Warning, "PROCESOS",
                            $"{label}: {FormatCloseOutcome(closeResult)}.");
                        break;
                }
            }
        }
    }

    private void ServiceStage(
        AppConfig config,
        bool isDryRun,
        bool isAdmin,
        TurboExecutionResult result,
        TurboState state,
        ref bool stateChanged,
        CancellationToken ct)
    {
        if (config.EnabledServices.Count == 0)
        {
            Log(result.Logs, ActionLogLevel.Info, "SERVICIOS", "No hay servicios seleccionados en la configuración.", isDryRun);
            return;
        }

        if (!isAdmin)
        {
            Log(result.Logs, ActionLogLevel.Warning, "SERVICIOS",
                isDryRun
                    ? "Ejecutándose sin permisos de Administrador. En modo real se omitirá la pausa de servicios (modo limitado)."
                    : "Sin permisos de Administrador: se omite la pausa de servicios (modo limitado).",
                isDryRun);

            if (!isDryRun)
            {
                return;
            }
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rawService in config.EnabledServices)
        {
            ct.ThrowIfCancellationRequested();

            var service = rawService?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(service) || !seen.Add(service))
            {
                continue;
            }

            if (!ProtectedGuardrails.IsServiceAllowedToStop(service))
            {
                result.ServicesBlocked.Add(service);
                Log(result.Logs, ActionLogLevel.Blocked, "GUARDRAIL",
                    $"Servicio '{service}' bloqueado: no pertenece a la allowlist inmutable o está protegido.",
                    isDryRun);
                continue;
            }

            var currentState = _serviceSystem.GetServiceState(service);
            if (currentState != WindowsServiceState.Running)
            {
                result.ServicesSkippedNotRunning.Add(service);
                Log(result.Logs, ActionLogLevel.Info, "SERVICIOS",
                    $"Servicio '{service}' omitido (estado actual: {currentState}).",
                    isDryRun);
                continue;
            }

            result.ServicesTargeted.Add(service);

            if (isDryRun)
            {
                result.ServicesStopped.Add(service);
                Log(result.Logs, ActionLogLevel.Info, "SERVICIOS",
                    $"Se pausaría temporalmente el servicio '{service}'.",
                    isDryRun: true);
                continue;
            }

            if (_serviceSystem.TryStopService(service, ServiceOperationTimeout, out var error))
            {
                result.ServicesStopped.Add(service);
                AddUnique(state.StoppedServices, service);
                stateChanged = true;
                Log(result.Logs, ActionLogLevel.Info, "SERVICIOS",
                    $"Servicio '{service}' pausado correctamente.");
            }
            else
            {
                result.ServicesFailed.Add(service);
                Log(result.Logs, ActionLogLevel.Warning, "SERVICIOS",
                    $"No se pudo pausar '{service}': {error}");
            }
        }
    }

    private void PowerPlanStage(
        AppConfig config,
        bool isDryRun,
        TurboExecutionResult result,
        TurboState state,
        ref bool stateChanged)
    {
        var activePlan = _powerPlanSystem.GetActivePowerPlan();
        if (activePlan is not null)
        {
            result.PreviousPowerPlanGuid = activePlan.Guid;
            result.PreviousPowerPlanName = activePlan.Name;
        }

        var targetQuery = config.TargetPowerPlanName?.Trim();
        if (string.IsNullOrEmpty(targetQuery))
        {
            Log(result.Logs, ActionLogLevel.Warning, "ENERGÍA", "No se especificó un plan de energía destino.", isDryRun);
            return;
        }

        var plans = _powerPlanSystem.ListPowerPlans();
        var targetPlan = FindTargetPowerPlan(plans, targetQuery);

        if (targetPlan is null)
        {
            Log(result.Logs, ActionLogLevel.Warning, "ENERGÍA",
                $"No se encontró el plan de energía '{targetQuery}' en el sistema.",
                isDryRun);
            return;
        }

        result.TargetPowerPlanGuid = targetPlan.Guid;
        result.TargetPowerPlanName = targetPlan.Name;

        if (activePlan is not null && string.Equals(activePlan.Guid, targetPlan.Guid, StringComparison.OrdinalIgnoreCase))
        {
            Log(result.Logs, ActionLogLevel.Info, "ENERGÍA",
                $"El plan '{targetPlan.Name}' ({targetPlan.Guid}) ya está activo. No se requiere cambio.",
                isDryRun);
            return;
        }

        if (isDryRun)
        {
            result.PowerPlanChanged = true;
            Log(result.Logs, ActionLogLevel.Info, "ENERGÍA",
                $"Se cambiaría el plan de energía de '{activePlan?.Name ?? "Desconocido"}' a '{targetPlan.Name}' ({targetPlan.Guid}).",
                isDryRun: true);
            return;
        }

        if (_powerPlanSystem.TrySetActivePowerPlan(targetPlan.Guid, out var error))
        {
            // Preservar siempre el GUID original si ya había una sesión Turbo activa.
            if (string.IsNullOrWhiteSpace(state.OriginalPowerPlanGuid) && activePlan is not null)
            {
                state.OriginalPowerPlanGuid = activePlan.Guid;
            }

            result.PowerPlanChanged = true;
            stateChanged = true;
            Log(result.Logs, ActionLogLevel.Info, "ENERGÍA",
                $"Plan de energía cambiado a '{targetPlan.Name}' ({targetPlan.Guid}). Original guardado: {state.OriginalPowerPlanGuid}.");
        }
        else
        {
            Log(result.Logs, ActionLogLevel.Warning, "ENERGÍA",
                $"No se pudo cambiar al plan '{targetPlan.Name}': {error}");
        }
    }

    private TurboRestoreResult RestoreInternal(bool isDryRun, CancellationToken ct)
    {
        var result = new TurboRestoreResult
        {
            IsDryRun = isDryRun
        };

        var state = _stateStore.Load();
        var hasWork = state.IsTurboActive
            || state.StoppedServices.Count > 0
            || !string.IsNullOrWhiteSpace(state.OriginalPowerPlanGuid);

        if (!hasWork)
        {
            result.HadActiveState = false;
            result.Success = true;
            Log(result.Logs, ActionLogLevel.Info, "RESTAURAR",
                "No hay cambios pendientes en state.json. El sistema ya se encuentra en estado normal.",
                isDryRun);
            _logSink?.WriteEntries(result.Logs);
            return result;
        }

        result.HadActiveState = true;
        var isAdmin = _metricsProvider.IsRunningAsAdministrator();
        var powerPlanPending = false;
        var remainingServices = new List<string>();

        if (!string.IsNullOrWhiteSpace(state.OriginalPowerPlanGuid))
        {
            if (!PowerPlanParser.IsValidGuid(state.OriginalPowerPlanGuid))
            {
                Log(result.Logs, ActionLogLevel.Warning, "ENERGÍA",
                    $"GUID original inválido en state.json: '{state.OriginalPowerPlanGuid}'.",
                    isDryRun);
            }
            else
            {
                var currentPlan = _powerPlanSystem.GetActivePowerPlan();
                if (currentPlan is not null && string.Equals(currentPlan.Guid, state.OriginalPowerPlanGuid, StringComparison.OrdinalIgnoreCase))
                {
                    result.PowerPlanRestored = true;
                    result.RestoredPowerPlanGuid = state.OriginalPowerPlanGuid;
                    Log(result.Logs, ActionLogLevel.Info, "ENERGÍA",
                        $"El plan original ({state.OriginalPowerPlanGuid}) ya estaba activo.",
                        isDryRun);
                }
                else if (isDryRun)
                {
                    result.PowerPlanRestored = true;
                    result.RestoredPowerPlanGuid = state.OriginalPowerPlanGuid;
                    Log(result.Logs, ActionLogLevel.Info, "ENERGÍA",
                        $"Se restauraría el plan de energía al GUID {state.OriginalPowerPlanGuid}.",
                        isDryRun: true);
                }
                else if (_powerPlanSystem.TrySetActivePowerPlan(state.OriginalPowerPlanGuid, out var error))
                {
                    result.PowerPlanRestored = true;
                    result.RestoredPowerPlanGuid = state.OriginalPowerPlanGuid;
                    Log(result.Logs, ActionLogLevel.Info, "ENERGÍA",
                        $"Plan de energía restaurado al GUID {state.OriginalPowerPlanGuid}.");
                }
                else
                {
                    powerPlanPending = true;
                    Log(result.Logs, ActionLogLevel.Warning, "ENERGÍA",
                        $"No se pudo restaurar el plan de energía ({state.OriginalPowerPlanGuid}): {error}");
                }
            }
        }

        if (state.StoppedServices.Count > 0)
        {
            if (!isAdmin && !isDryRun)
            {
                Log(result.Logs, ActionLogLevel.Warning, "SERVICIOS",
                    "Sin permisos de Administrador: no se pueden reiniciar los servicios pausados. Se conservarán en state.json para reintentar elevado.");
                foreach (var service in state.StoppedServices)
                {
                    result.ServicesFailed.Add(service);
                    remainingServices.Add(service);
                }
            }
            else
            {
                foreach (var service in state.StoppedServices)
                {
                    ct.ThrowIfCancellationRequested();

                    if (!ProtectedGuardrails.IsServiceAllowedToStop(service))
                    {
                        Log(result.Logs, ActionLogLevel.Blocked, "GUARDRAIL",
                            $"Servicio '{service}' ignorado al restaurar: fuera de allowlist inmutable.",
                            isDryRun);
                        continue;
                    }

                    if (isDryRun)
                    {
                        result.ServicesRestored.Add(service);
                        Log(result.Logs, ActionLogLevel.Info, "SERVICIOS",
                            $"Se volvería a iniciar el servicio '{service}'.",
                            isDryRun: true);
                        continue;
                    }

                    if (_serviceSystem.TryStartService(service, ServiceOperationTimeout, out var error))
                    {
                        result.ServicesRestored.Add(service);
                        Log(result.Logs, ActionLogLevel.Info, "SERVICIOS",
                            $"Servicio '{service}' reiniciado correctamente.");
                    }
                    else
                    {
                        result.ServicesFailed.Add(service);
                        remainingServices.Add(service);
                        Log(result.Logs, ActionLogLevel.Warning, "SERVICIOS",
                            $"No se pudo reiniciar '{service}': {error}");
                    }
                }
            }
        }

        if (!isDryRun)
        {
            if (remainingServices.Count == 0 && !powerPlanPending)
            {
                _stateStore.Clear();
                result.Success = true;
                Log(result.Logs, ActionLogLevel.Info, "RESTAURAR",
                    "Estado previo restaurado por completo. state.json limpiado.");
            }
            else
            {
                state.StoppedServices = remainingServices;
                state.OriginalPowerPlanGuid = powerPlanPending ? state.OriginalPowerPlanGuid : null;
                state.IsTurboActive = true;
                _stateStore.Save(state);
                result.Success = false;
                Log(result.Logs, ActionLogLevel.Warning, "RESTAURAR",
                    $"Restauración parcial: quedan {remainingServices.Count} servicio(s) pendientes en state.json.");
            }
        }
        else
        {
            result.Success = true;
        }

        _logSink?.WriteEntries(result.Logs);
        return result;
    }

    private static PowerPlanInfo? FindTargetPowerPlan(IReadOnlyList<PowerPlanInfo> plans, string query)
    {
        return plans.FirstOrDefault(p => string.Equals(p.Guid, query, StringComparison.OrdinalIgnoreCase))
            ?? plans.FirstOrDefault(p => string.Equals(p.Name, query, StringComparison.OrdinalIgnoreCase))
            ?? plans.FirstOrDefault(p => p.Name.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    private static void AddUnique(List<string> list, string value)
    {
        if (!list.Any(existing => string.Equals(existing, value, StringComparison.OrdinalIgnoreCase)))
        {
            list.Add(value);
        }
    }

    private static string FormatCloseOutcome(ProcessCloseResult closeResult) => closeResult.Outcome switch
    {
        ProcessCloseOutcome.ClosedGracefully => "Cerrado ordenadamente.",
        ProcessCloseOutcome.KilledAfterTimeout => $"Cerrado forzadamente ({closeResult.Detail}).",
        ProcessCloseOutcome.AlreadyExited => $"Ya había finalizado ({closeResult.Detail}).",
        ProcessCloseOutcome.TimeoutNotKilled => closeResult.Detail ?? "No respondió al cierre ordenado.",
        ProcessCloseOutcome.AccessDenied => $"Acceso denegado: {closeResult.Detail}",
        ProcessCloseOutcome.BlockedByGuardrail => closeResult.Detail ?? "Bloqueado por denylist inmutable.",
        _ => $"Error: {closeResult.Detail}"
    };

    private static void Log(List<ActionLogEntry> logs, ActionLogLevel level, string category, string message, bool isDryRun = false)
    {
        logs.Add(new ActionLogEntry(DateTimeOffset.Now, level, category, message, isDryRun));
    }
}
