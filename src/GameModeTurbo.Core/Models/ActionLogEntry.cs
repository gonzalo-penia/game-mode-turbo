namespace GameModeTurbo.Core.Models;

public enum ActionLogLevel
{
    Info,
    Warning,
    Blocked,
    Error
}

public sealed record ActionLogEntry(
    DateTimeOffset Timestamp,
    ActionLogLevel Level,
    string Category,
    string Message,
    bool IsDryRun = false);
