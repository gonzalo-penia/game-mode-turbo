using System.Text.Json;
using System.Text.Json.Serialization;
using GameModeTurbo.Core.Abstractions;
using GameModeTurbo.Core.Models;

namespace GameModeTurbo.Core.Persistence;

public sealed class JsonStateStore : IStateStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _filePath;

    public JsonStateStore(string filePath)
    {
        _filePath = filePath;
    }

    public TurboState Load()
    {
        if (!File.Exists(_filePath))
        {
            return new TurboState();
        }

        try
        {
            var json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<TurboState>(json, SerializerOptions) ?? new TurboState();
        }
        catch
        {
            return new TurboState();
        }
    }

    public void Save(TurboState state)
    {
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(state, SerializerOptions);
        var tempPath = $"{_filePath}.tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, _filePath, overwrite: true);
    }

    public void Clear()
    {
        if (File.Exists(_filePath))
        {
            File.Delete(_filePath);
        }
    }
}
