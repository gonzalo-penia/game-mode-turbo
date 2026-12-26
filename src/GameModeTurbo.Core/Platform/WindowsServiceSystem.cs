using System.ComponentModel;
using System.ServiceProcess;
using GameModeTurbo.Core.Abstractions;
using GameModeTurbo.Core.Models;
using GameModeTurbo.Core.Security;

namespace GameModeTurbo.Core.Platform;

public sealed class WindowsServiceSystem : IServiceSystem
{
    public WindowsServiceState GetServiceState(string serviceName)
    {
        if (string.IsNullOrWhiteSpace(serviceName))
        {
            return WindowsServiceState.NotFound;
        }

        try
        {
            using var controller = new ServiceController(serviceName.Trim());
            return controller.Status switch
            {
                ServiceControllerStatus.Running => WindowsServiceState.Running,
                ServiceControllerStatus.Stopped => WindowsServiceState.Stopped,
                ServiceControllerStatus.StartPending => WindowsServiceState.StartPending,
                ServiceControllerStatus.StopPending => WindowsServiceState.StopPending,
                ServiceControllerStatus.Paused => WindowsServiceState.Paused,
                _ => WindowsServiceState.Unknown
            };
        }
        catch (InvalidOperationException)
        {
            return WindowsServiceState.NotFound;
        }
        catch (Win32Exception)
        {
            return WindowsServiceState.AccessDenied;
        }
    }

    public bool TryStopService(string serviceName, TimeSpan timeout, out string? error)
    {
        if (!ProtectedGuardrails.IsServiceAllowedToStop(serviceName))
        {
            error = "Bloqueado por allowlist inmutable.";
            return false;
        }

        try
        {
            using var controller = new ServiceController(serviceName.Trim());
            if (controller.Status == ServiceControllerStatus.Stopped)
            {
                error = null;
                return true;
            }

            controller.Stop();
            controller.WaitForStatus(ServiceControllerStatus.Stopped, timeout);
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or System.ServiceProcess.TimeoutException)
        {
            error = ex.Message;
            return false;
        }
    }

    public bool TryStartService(string serviceName, TimeSpan timeout, out string? error)
    {
        if (!ProtectedGuardrails.IsServiceAllowedToStop(serviceName))
        {
            error = "Bloqueado por allowlist inmutable.";
            return false;
        }

        try
        {
            using var controller = new ServiceController(serviceName.Trim());
            if (controller.Status == ServiceControllerStatus.Running)
            {
                error = null;
                return true;
            }

            controller.Start();
            controller.WaitForStatus(ServiceControllerStatus.Running, timeout);
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or System.ServiceProcess.TimeoutException)
        {
            error = ex.Message;
            return false;
        }
    }
}
