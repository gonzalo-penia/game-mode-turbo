using GameModeTurbo.Core.Models;

namespace GameModeTurbo.Core.Abstractions;

public interface IProcessSystem
{
    IReadOnlyList<RunningProcessInfo> GetRunningProcesses();

    ProcessCloseResult TryCloseProcess(
        int pid,
        string expectedProcessName,
        int gracefulTimeoutMs,
        bool allowForceKill);
}
