using Mtf.Games.Interfaces;
using System.Text.Json;

namespace Mtf.Games.General;

/// <summary>
/// Settings in a JSON file of names and texts, written at every change. <see cref="Default"/> is the file of all the
/// games of this user, <c>%LOCALAPPDATA%\Mtf.Games\settings.json</c>, next to the sprite sheets. A file that cannot be
/// read or written is no error: the settings stay for the run only.
/// </summary>
public sealed class FileGameSettings(string path) : IGameSettings
{
    private readonly object sync = new();
    private Dictionary<string, string>? values;

    public static FileGameSettings Default { get; } = new(System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mtf.Games", "settings.json"));

    public string Path { get; } = path ?? throw new ArgumentNullException(nameof(path));

    public string? ReadSetting(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        lock (sync)
        {
            return Values().TryGetValue(name, out var value) ? value : null;
        }
    }

    public void WriteSetting(string name, string value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);
        lock (sync)
        {
            var all = Values();
            if (all.TryGetValue(name, out var known) && known == value)
            {
                return;
            }

            all[name] = value;
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);

                // Written beside it first: a program stopped while it writes leaves the old file whole.
                var fresh = Path + ".new";
                File.WriteAllText(fresh, JsonSerializer.Serialize(all, Indented));
                File.Move(fresh, Path, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    private Dictionary<string, string> Values()
    {
        if (values is not null)
        {
            return values;
        }

        try
        {
            values = File.Exists(Path) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path)) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
        }

        return values ??= [];
    }
}
