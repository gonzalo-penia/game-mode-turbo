using GameModeTurbo.Core.Models;

namespace GameModeTurbo.Core.Abstractions;

public interface ISystemMetricsProvider
{
    MemorySnapshot GetMemorySnapshot();

    bool IsRunningAsAdministrator();
}
