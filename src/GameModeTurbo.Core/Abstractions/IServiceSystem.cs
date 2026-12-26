using GameModeTurbo.Core.Models;

namespace GameModeTurbo.Core.Abstractions;

public interface IServiceSystem
{
    WindowsServiceState GetServiceState(string serviceName);

    bool TryStopService(string serviceName, TimeSpan timeout, out string? error);

    bool TryStartService(string serviceName, TimeSpan timeout, out string? error);
}
