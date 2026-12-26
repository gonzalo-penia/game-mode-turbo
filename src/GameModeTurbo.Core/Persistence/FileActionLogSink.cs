using System.Text;
using GameModeTurbo.Core.Abstractions;
using GameModeTurbo.Core.Models;

namespace GameModeTurbo.Core.Persistence;

public sealed class FileActionLogSink : IActionLogSink
{
    private readonly string _logsDirectory;

    public FileActionLogSink(string logsDirectory)
    {
        _logsDirectory = logsDirectory;
    }

    public void WriteEntries(IEnumerable<ActionLogEntry> entries)
    {
        var list = entries as ICollection<ActionLogEntry> ?? [.. entries];
        if (list.Count == 0)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(_logsDirectory);
            var filePath = Path.Combine(_logsDirectory, $"gamemodeturbo-{DateTime.Now:yyyy-MM-dd}.log");
            var builder = new StringBuilder();

            foreach (var entry in list)
            {
                var dryRunPrefix = entry.IsDryRun ? "[DRY-RUN] " : string.Empty;
                builder.AppendLine(
                    $"[{entry.Timestamp.ToLocalTime():yyyy-MM-dd HH:mm:ss}] [{entry.Level.ToString().ToUpperInvariant()}] {dryRunPrefix}[{entry.Category}] {entry.Message}");
            }

            File.AppendAllText(filePath, builder.ToString(), Encoding.UTF8);
        }
        catch
        {
            // El fallo de escritura en disco no debe interrumpir el motor ni la restauración.
        }
    }
}
