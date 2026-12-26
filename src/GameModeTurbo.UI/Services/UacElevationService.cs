using System.ComponentModel;
using System.Diagnostics;

namespace GameModeTurbo.UI.Services;

public static class UacElevationService
{
    public static bool TryRestartElevated(out string? error)
    {
        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            error = "No se pudo determinar la ruta del ejecutable actual.";
            return false;
        }

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = exePath,
                UseShellExecute = true,
                Verb = "runas"
            };

            Process.Start(startInfo);
            error = null;
            return true;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            error = "Elevación cancelada por el usuario.";
            return false;
        }
        catch (Exception ex)
        {
            error = $"No se pudo reiniciar como Administrador: {ex.Message}";
            return false;
        }
    }
}
