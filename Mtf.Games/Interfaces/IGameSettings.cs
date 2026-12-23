namespace Mtf.Games.Interfaces;

/// <summary>
/// Optional capability of a game context: settings that outlive the program, as texts under names
/// (the driving games keep the view chosen with V). A context without it keeps nothing, and the games use their defaults.
/// </summary>
public interface IGameSettings
{
    /// <summary>The value kept under the name, or null.</summary>
    string? ReadSetting(string name);

    /// <summary>Keeps the value under the name.</summary>
    void WriteSetting(string name, string value);
}
