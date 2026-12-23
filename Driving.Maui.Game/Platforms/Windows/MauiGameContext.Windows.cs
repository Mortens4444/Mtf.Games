using Mtf.Games.Audio;
using Mtf.Games.Interfaces;

namespace Driving.Maui.Game;

/// <summary>
/// The sound on Windows, as the WinForms and the terminal hosts make it: the short tones, the engine and the sirens
/// mixed on the sound device, at the volume of the menu's Settings page.
/// </summary>
public sealed partial class MauiGameContext : IVehicleSoundContext, ISoundVolumeContext
{
    private WaveOutVehicleSound? sound;
    private float volume = 1f;

    /// <summary>The volume of every sound, from 0 to 1: the one kept in the settings at first, then as the menu sets it.</summary>
    public float SoundVolume
    {
        get => volume;
        set
        {
            volume = Math.Clamp(value, 0f, 1f);
            if (sound is { } device)
            {
                device.Volume = volume;
            }
        }
    }

    public void SetEngine(float revolutions, float load) => Device()?.SetEngine(revolutions, load);

    public void SetSiren(SirenKind kind, float volume) => Device()?.SetSiren(kind, volume);

    partial void OpenSound() => volume = SoundLevel.Of(settings);

    partial void Tone(int frequency, int milliseconds)
    {
        if (volume > 0f && Device() is { Opened: true } device)
        {
            device.PlayTone(frequency, milliseconds);
        }
    }

    partial void CloseSound()
    {
        sound?.Dispose();
        sound = null;
    }

    // Opened at the first sound.
    private WaveOutVehicleSound? Device() => sound ??= new WaveOutVehicleSound { Volume = volume };
}
