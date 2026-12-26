using System.Diagnostics;
using GameModeTurbo.Core.Abstractions;
using GameModeTurbo.Core.Models;

namespace GameModeTurbo.Core.Platform;

public sealed class WindowsPowerPlanSystem : IPowerPlanSystem
{
    private const int CommandTimeoutMs = 5000;

    public IReadOnlyList<PowerPlanInfo> ListPowerPlans()
    {
        var (exitCode, stdout, _) = RunPowerCfg("/list");
        return exitCode == 0 ? PowerPlanParser.ParseListOutput(stdout) : [];
    }

    public PowerPlanInfo? GetActivePowerPlan()
    {
        var (exitCode, stdout, _) = RunPowerCfg("/getactivescheme");
        return exitCode == 0 ? PowerPlanParser.ParseActiveSchemeOutput(stdout) : null;
    }

    public bool TrySetActivePowerPlan(string guid, out string? error)
    {
        if (string.IsNullOrWhiteSpace(guid) || !Guid.TryParse(guid.Trim(), out var parsed))
        {
            error = $"GUID de plan de energía inválido: '{guid}'.";
            return false;
        }

        var canonicalGuid = parsed.ToString("D");
        var (exitCode, stdout, stderr) = RunPowerCfg($"/setactive {canonicalGuid}");
        if (exitCode == 0)
        {
            error = null;
            return true;
        }

        var detail = string.IsNullOrWhiteSpace(stderr) ? stdout : stderr;
        error = string.IsNullOrWhiteSpace(detail)
            ? $"powercfg devolvió código de salida {exitCode}."
            : detail.Trim();
        return false;
    }

    private static (int ExitCode, string StdOut, string StdErr) RunPowerCfg(string arguments)
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "powercfg.exe",
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var process = Process.Start(startInfo);
            if (process is null)
            {
                return (-1, string.Empty, "No se pudo iniciar powercfg.exe.");
            }

            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();

            if (!process.WaitForExit(CommandTimeoutMs))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch
                {
                    // Ignorar si ya salió.
                }

                return (-1, string.Empty, "Tiempo de espera agotado al ejecutar powercfg.exe.");
            }

            return (process.ExitCode, stdoutTask.GetAwaiter().GetResult(), stderrTask.GetAwaiter().GetResult());
        }
        catch (Exception ex)
        {
            return (-1, string.Empty, ex.Message);
        }
    }
}
