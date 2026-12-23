using Mtf.Games.Interfaces;
using Mtf.Games.WinForms;

namespace Mtf.Games.Snapshot;

/// <summary>
/// The context of the WinForms window for a picture: it paints the same, but it plays no sound (no tones, no engine,
/// no sirens) and keeps no settings, so a run neither sounds nor reads or changes the view the player has chosen in
/// <c>settings.json</c>.
/// </summary>
internal class QuietWinFormsContext(Form form) : WinFormsGameContext(form), ISoundEffectContext, IVehicleSoundContext, IGameSettings
{
    void IVehicleSoundContext.SetEngine(float revolutions, float load)
    {
    }

    void IVehicleSoundContext.SetSiren(SirenKind kind, float volume)
    {
    }

    void ISoundEffectContext.PlayTone(int frequency, int durationMilliseconds)
    {
    }

    string? IGameSettings.ReadSetting(string name) => null;

    void IGameSettings.WriteSetting(string name, string value)
    {
    }
}
