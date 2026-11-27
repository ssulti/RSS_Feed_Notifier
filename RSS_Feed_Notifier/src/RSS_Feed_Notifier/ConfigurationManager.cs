using System.Text.Json;

namespace RSSFeedNotifier;

public sealed class ConfigurationManager
{
    private readonly string _path;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public ConfigurationManager(string? path = null)
    {
        var directory = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RSSFeedNotifier");
        Directory.CreateDirectory(directory);
        _path = path ?? System.IO.Path.Combine(directory, "config.json");
    }

    public string ConfigPath => _path;

    public AppConfiguration Load()
    {
        if (!File.Exists(_path)) return new AppConfiguration();
        try
        {
            var json = File.ReadAllText(_path);
            return JsonSerializer.Deserialize<AppConfiguration>(json, JsonOptions) ?? new AppConfiguration();
        }
        catch (IOException) { return new AppConfiguration(); }
        catch (JsonException) { return new AppConfiguration(); }
        catch (UnauthorizedAccessException) { return new AppConfiguration(); }
    }

    public void Save(AppConfiguration configuration)
    {
        var json = JsonSerializer.Serialize(configuration, JsonOptions);
        var temporary = _path + ".tmp";
        File.WriteAllText(temporary, json);
        File.Move(temporary, _path, overwrite: true);
    }
}
