using GameModeTurbo.Core.Models;

namespace GameModeTurbo.Core.Security;

/// <summary>
/// Reglas de seguridad inmutables compiladas en código (PROYECT.md §4.2, §5 y §6).
/// No pueden ser sobreescritas ni deshabilitadas desde config.json.
/// </summary>
public static class ProtectedGuardrails
{
    public static IReadOnlySet<string> ImmutableProtectedProcesses { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        // Núcleo y sesión de Windows
        "system",
        "idle",
        "smss",
        "csrss",
        "wininit",
        "winlogon",
        "services",
        "lsass",
        "svchost",
        "dwm",
        "explorer",
        "fontdrvhost",
        "sihost",
        "taskhostw",
        "ctfmon",
        "runtimebroker",
        "conhost",
        "dllhost",
        "spoolsv",
        "audiodg",
        "wudfhost",
        "memory compression",
        "registry",

        // Anti-cheats (Zero-Touch)
        "vgc",
        "vgk",
        "vgtray",
        "easyanticheat",
        "easyanticheat_eos",
        "beservice",
        "bedaisy",
        "faceitservice",
        "faceitclient",
        "faceit",

        // Juegos objetivo (Zero-Touch)
        "valorant",
        "valorant-win64-shipping",
        "cs2",
        "csgo",

        // Seguridad y Microsoft Defender
        "msmpeng",
        "nissrv",
        "securityhealthservice",
        "securityhealthsystray",
        "smartscreen",

        // Drivers y servicios base AMD Radeon
        "amdrsserv",
        "amddvr",
        "radeonsoftware",
        "cncmd",
        "atieclxx",
        "atiesrxx",

        // El propio proceso de GameModeTurbo
        "gamemodeturbo",
        "gamemodeturbo.ui"
    };

    public static IReadOnlySet<string> AllowedStoppableServices { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "WSearch",
        "wuauserv",
        "Spooler",
        "DiagTrack",
        "SysMain"
    };

    public static IReadOnlySet<string> ImmutableProtectedServices { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        // Anti-cheats
        "vgc",
        "vgk",
        "EasyAntiCheat",
        "EasyAntiCheat_EOS",
        "BEService",
        "FACEIT",

        // Red y núcleo de Windows
        "RpcSs",
        "Dhcp",
        "Dnscache",
        "NlaSvc",
        "Netman",
        "BFE",
        "mpssvc",

        // Seguridad
        "WinDefend",
        "SecurityHealthService",

        // Audio
        "Audiosrv",
        "AudioEndpointBuilder",

        // AMD Radeon base
        "AMD External Events Utility",
        "AMD Crash Defender Service"
    };

    private static readonly HashSet<string> ValorantRequiredLaunchers = new(StringComparer.OrdinalIgnoreCase)
    {
        "riotclientservices",
        "riotclientux",
        "riotclientuxrender"
    };

    private static readonly HashSet<string> CounterStrike2RequiredLaunchers = new(StringComparer.OrdinalIgnoreCase)
    {
        "steam",
        "steamwebhelper",
        "steamservice"
    };

    public static string NormalizeProcessName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        var trimmed = name.Trim();
        if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[..^4];
        }

        return trimmed.Trim();
    }

    public static bool IsProcessProtected(string? processName)
    {
        var normalized = NormalizeProcessName(processName);
        if (string.IsNullOrEmpty(normalized))
        {
            // Fail-closed: nombres vacíos o nulos siempre se consideran protegidos.
            return true;
        }

        return ImmutableProtectedProcesses.Contains(normalized);
    }

    public static bool IsProcessProtectedForProfile(string? processName, GameProfileType profile)
    {
        if (IsProcessProtected(processName))
        {
            return true;
        }

        var normalized = NormalizeProcessName(processName);
        return profile switch
        {
            GameProfileType.Valorant => ValorantRequiredLaunchers.Contains(normalized),
            GameProfileType.CounterStrike2 => CounterStrike2RequiredLaunchers.Contains(normalized),
            _ => false
        };
    }

    public static bool IsServiceAllowedToStop(string? serviceName)
    {
        if (string.IsNullOrWhiteSpace(serviceName))
        {
            return false;
        }

        var trimmed = serviceName.Trim();
        if (ImmutableProtectedServices.Contains(trimmed))
        {
            return false;
        }

        return AllowedStoppableServices.Contains(trimmed);
    }
}
