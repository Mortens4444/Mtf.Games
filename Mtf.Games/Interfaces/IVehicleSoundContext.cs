namespace Mtf.Games.Interfaces;

/// <summary>The sirens of the rescue units: each one its own sound.</summary>
public enum SirenKind
{
    /// <summary>The two tone horn of the fire engine: low, slow.</summary>
    Fire,

    /// <summary>The wail of the police car, rising and falling.</summary>
    Police,

    /// <summary>The two tone horn of the ambulance: higher and quicker than the fire engine's.</summary>
    Ambulance
}

/// <summary>
/// Optional capability of a game context: the continuous sounds of vehicles, next to the short tones of
/// <see cref="ISoundEffectContext"/>: the engine of the vehicle the player drives and the sirens. A game sets them in
/// every moment while they sound; a sound that is not set any more (the menu, a pause, the end of the game, a siren
/// switched off) fades out by itself.
/// </summary>
public interface IVehicleSoundContext
{
    /// <summary>
    /// The engine of this moment: its revolutions from 0 (idle) to 1 (the red line) and its load from 0 (rolling) to 1
    /// (full throttle).
    /// </summary>
    void SetEngine(float revolutions, float load);

    /// <summary>A siren of this moment and its volume from 0 to 1 (the loudest unit of the kind, by its distance).</summary>
    void SetSiren(SirenKind kind, float volume);
}
