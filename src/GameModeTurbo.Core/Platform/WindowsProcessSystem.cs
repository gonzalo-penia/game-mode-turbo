using System.ComponentModel;
using System.Diagnostics;
using GameModeTurbo.Core.Abstractions;
using GameModeTurbo.Core.Models;
using GameModeTurbo.Core.Security;

namespace GameModeTurbo.Core.Platform;

/// <summary>
/// Adaptador de procesos de Windows con estricto cumplimiento Zero-Touch Anti-Cheat:
/// nunca lee handles, memoria ni propiedades extra de procesos protegidos.
/// </summary>
public sealed class WindowsProcessSystem : IProcessSystem
{
    public IReadOnlyList<RunningProcessInfo> GetRunningProcesses()
    {
        var results = new List<RunningProcessInfo>();
        Process[] processes;

        try
        {
            processes = Process.GetProcesses();
        }
        catch
        {
            return results;
        }

        foreach (var process in processes)
        {
            try
            {
                string name;
                try
                {
                    name = process.ProcessName;
                }
                catch
                {
                    continue;
                }

                // Zero-Touch: si el proceso es protegido, se omite inmediatamente
                // antes de consultar MainWindowHandle, WorkingSet64 o cualquier otro atributo.
                if (ProtectedGuardrails.IsProcessProtected(name))
                {
                    continue;
                }

                var pid = process.Id;
                var workingSet = 0L;
                var hasMainWindow = false;

                try
                {
                    workingSet = process.WorkingSet64;
                }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
                {
                    // Proceso salió o no permite leer working set.
                }

                try
                {
                    hasMainWindow = process.MainWindowHandle != IntPtr.Zero;
                }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
                {
                    // Proceso salió o no permite leer MainWindowHandle.
                }

                results.Add(new RunningProcessInfo(pid, name, workingSet, hasMainWindow));
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or ArgumentException)
            {
                // Ignorar procesos transitorios.
            }
            finally
            {
                process.Dispose();
            }
        }

        return results;
    }

    public ProcessCloseResult TryCloseProcess(
        int pid,
        string expectedProcessName,
        int gracefulTimeoutMs,
        bool allowForceKill)
    {
        if (ProtectedGuardrails.IsProcessProtected(expectedProcessName))
        {
            return new ProcessCloseResult(
                pid,
                expectedProcessName,
                ProcessCloseOutcome.BlockedByGuardrail,
                "Bloqueado por denylist inmutable.");
        }

        try
        {
            using var process = Process.GetProcessById(pid);
            var actualName = process.ProcessName;

            if (ProtectedGuardrails.IsProcessProtected(actualName))
            {
                return new ProcessCloseResult(
                    pid,
                    actualName,
                    ProcessCloseOutcome.BlockedByGuardrail,
                    "Bloqueado por denylist inmutable tras verificar PID.");
            }

            if (!string.Equals(
                    ProtectedGuardrails.NormalizeProcessName(actualName),
                    ProtectedGuardrails.NormalizeProcessName(expectedProcessName),
                    StringComparison.OrdinalIgnoreCase))
            {
                return new ProcessCloseResult(
                    pid,
                    expectedProcessName,
                    ProcessCloseOutcome.AlreadyExited,
                    $"El PID {pid} fue reutilizado por '{actualName}'.");
            }

            var timeout = Math.Clamp(gracefulTimeoutMs, 250, 30000);
            var hasMainWindow = false;
            try
            {
                hasMainWindow = process.MainWindowHandle != IntPtr.Zero;
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
            {
                // Sin ventana principal accesible.
            }

            if (hasMainWindow)
            {
                _ = process.CloseMainWindow();
                if (process.WaitForExit(timeout))
                {
                    return new ProcessCloseResult(pid, actualName, ProcessCloseOutcome.ClosedGracefully);
                }
            }
            else if (process.WaitForExit(100))
            {
                return new ProcessCloseResult(pid, actualName, ProcessCloseOutcome.AlreadyExited);
            }

            if (allowForceKill)
            {
                process.Kill(entireProcessTree: false);
                if (process.WaitForExit(2000))
                {
                    return new ProcessCloseResult(
                        pid,
                        actualName,
                        ProcessCloseOutcome.KilledAfterTimeout,
                        hasMainWindow ? "Cierre forzado tras timeout." : "Proceso sin ventana cerrado por opción habilitada.");
                }

                return new ProcessCloseResult(
                    pid,
                    actualName,
                    ProcessCloseOutcome.Failed,
                    "El proceso no finalizó tras Kill.");
            }

            return new ProcessCloseResult(
                pid,
                actualName,
                ProcessCloseOutcome.TimeoutNotKilled,
                hasMainWindow
                    ? "No se cerró en el tiempo esperado y el cierre forzado está desactivado."
                    : "No tiene ventana principal y el cierre forzado está desactivado.");
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return new ProcessCloseResult(pid, expectedProcessName, ProcessCloseOutcome.AlreadyExited, ex.Message);
        }
        catch (Win32Exception ex)
        {
            return new ProcessCloseResult(pid, expectedProcessName, ProcessCloseOutcome.AccessDenied, ex.Message);
        }
        catch (Exception ex)
        {
            return new ProcessCloseResult(pid, expectedProcessName, ProcessCloseOutcome.Failed, ex.Message);
        }
    }
}
