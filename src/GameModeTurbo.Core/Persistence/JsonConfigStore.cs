using System.Text.Json;
using System.Text.Json.Serialization;
using GameModeTurbo.Core.Abstractions;
using GameModeTurbo.Core.Models;

namespace GameModeTurbo.Core.Persistence;

public sealed class JsonConfigStore : IConfigStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _filePath;

    public JsonConfigStore(string filePath)
    {
        _filePath = filePath;
    }

    public AppConfig Load()
    {
        if (!File.Exists(_filePath))
        {
            var defaultConfig = new AppConfig();
            Save(defaultConfig);
            return defaultConfig;
        }

        try
        {
            var json = File.ReadAllText(_filePath);
            var config = JsonSerializer.Deserialize<AppConfig>(json, SerializerOptions);
            return NormalizeConfig(config ?? new AppConfig());
        }
        catch
        {
            TryBackupCorruptFile();
            return new AppConfig();
        }
    }

    private static AppConfig NormalizeConfig(AppConfig config)
    {
        config.ProcessCategories = config.ProcessCategories is null
            ? new(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, List<string>>(config.ProcessCategories, StringComparer.OrdinalIgnoreCase);

        config.CategoryEnabled = config.CategoryEnabled is null
            ? new(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, bool>(config.CategoryEnabled, StringComparer.OrdinalIgnoreCase);

        config.EnabledServices ??= [];
        config.GracefulCloseTimeoutMs = Math.Clamp(config.GracefulCloseTimeoutMs, 250, 30000);

        return config;
    }

    public void Save(AppConfig config)
    {
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(config, SerializerOptions);
        var tempPath = $"{_filePath}.tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, _filePath, overwrite: true);
    }

    private void TryBackupCorruptFile()
    {
        try
        {
            var backupPath = $"{_filePath}.corrupt-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}";
            File.Copy(_filePath, backupPath, overwrite: true);
        }
        catch
        {
            // No bloquear la carga si el backup falla.
        }
    }
}
