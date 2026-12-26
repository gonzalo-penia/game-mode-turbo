using GameModeTurbo.Core.Models;

namespace GameModeTurbo.Core.Abstractions;

public interface IConfigStore
{
    AppConfig Load();

    void Save(AppConfig config);
}

public interface IStateStore
{
    TurboState Load();

    void Save(TurboState state);

    void Clear();
}

public interface IActionLogSink
{
    void WriteEntries(IEnumerable<ActionLogEntry> entries);
}
