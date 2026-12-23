using Mtf.Games.General;
using Mtf.Games.Interfaces;
using System.Globalization;

namespace Mtf.Games.Audio;

/// <summary>
/// The volume of the sounds as a setting: one for every game of a host, kept in its settings under
/// <see cref="Key"/>. The menu shows it on its Settings page, the hosts start with it.
/// </summary>
public static class SoundLevel
{
    /// <summary>The name the volume is kept under in the host's settings.</summary>
    public const string Key = "Sound.Volume";

    /// <summary>The row of the Settings page: off, a quarter, a half, three quarters, full (the default).</summary>
    public static MenuSetting Setting { get; } = new("Volume", Key, [new("Off", "0"), new("25%", "25"), new("50%", "50"), new("75%", "75"), new("100%", "100")], 4);

    /// <summary>The volume kept in the settings, from 0 to 1; full without one.</summary>
    public static float Of(IGameSettings? settings) => int.Parse(Setting.ValueIn(settings), CultureInfo.InvariantCulture) / 100f;
}
