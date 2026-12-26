namespace GameModeTurbo.Core.Models;

public enum GameProfileType
{
    Valorant,
    CounterStrike2,
    Custom
}

public sealed class AppConfig
{
    public GameProfileType ActiveProfile { get; set; } = GameProfileType.Valorant;

    public bool ForceKillAfterGracefulTimeout { get; set; } = false;

    public int GracefulCloseTimeoutMs { get; set; } = 3000;

    public string TargetPowerPlanName { get; set; } = "Alto rendimiento";

    public bool EnableProcessClosing { get; set; } = true;

    public bool EnableServiceOptimization { get; set; } = true;

    public bool EnablePowerPlanSwitch { get; set; } = true;

    public Dictionary<string, bool> CategoryEnabled { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Navegadores"] = true,
        ["Launchers secundarios"] = true,
        ["Sincronización en la nube"] = true,
        ["Apps opcionales"] = false
    };

    public Dictionary<string, List<string>> ProcessCategories { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Navegadores"] = ["chrome", "msedge", "firefox", "brave", "opera"],
        ["Launchers secundarios"] = ["EpicGamesLauncher", "EADesktop", "upc", "Battle.net", "XboxApp"],
        ["Sincronización en la nube"] = ["OneDrive", "Dropbox", "GoogleDriveFS"],
        ["Apps opcionales"] = ["Spotify", "Code", "Docker Desktop", "slack", "Teams", "Zoom"]
    };

    /// <summary>
    /// Servicios no críticos habilitados por defecto para pausa temporal reversible.
    /// SysMain queda desactivado por defecto según PROYECT.md §4.2.
    /// </summary>
    public List<string> EnabledServices { get; set; } =
    [
        "WSearch",
        "wuauserv",
        "Spooler",
        "DiagTrack"
    ];
}
