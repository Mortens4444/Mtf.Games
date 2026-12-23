namespace Mtf.Games.Interfaces;

/// <summary>
/// Optional capability of a game context: the volume of every sound it plays (the short tones, the engine, the
/// sirens), from 0 (silent) to 1 (full). The Settings page of the menu sets it, and a host that keeps settings starts
/// with the volume chosen last.
/// </summary>
public interface ISoundVolumeContext
{
    float SoundVolume { get; set; }
}
