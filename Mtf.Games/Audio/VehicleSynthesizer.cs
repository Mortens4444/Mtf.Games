using Mtf.Games.Interfaces;
using System.Diagnostics;

namespace Mtf.Games.Audio;

/// <summary>
/// The sounds of vehicles as 16 bit mono samples. The engine: the firing of its cylinders (a tone with its overtones,
/// so that small speakers play it too, and a short burst of noise at every firing, stronger under load), its pitch
/// following the revolutions. The sirens: the two tone horns of the fire engine (low and slow) and of the ambulance
/// (higher and quicker), and the wail of the police car, rising and falling. The values glide to their new settings,
/// and a sound fades out when it is not set for a quarter of a second. The short tones of the games (a beep of a
/// frequency for some milliseconds) are mixed in too, so they have the same volume control: <see cref="Volume"/> scales
/// every sample. Numbers only: <see cref="WaveOutVehicleSound"/> plays the samples.
/// </summary>
public sealed class VehicleSynthesizer
{
    /// <summary>The samples of a second.</summary>
    public const int SampleRate = 22050;

    // The firing frequency at idle and at the red line (a four cylinder engine at 800 and 6000 a minute).
    private const double IdleFiring = 27.0;
    private const double RedLineFiring = 200.0;
    private const double Silence = 0.25;
    private const double EngineVolume = 0.3;
    private const double SirenVolume = 0.22;
    private const double ToneVolume = 0.2;

    // A tone rises in 3 ms and falls in 6: no click at its ends.
    private const int ToneAttack = SampleRate * 3 / 1000;
    private const int ToneRelease = SampleRate * 6 / 1000;

    private readonly object sync = new();
    private readonly Func<double> clock;
    private readonly Voice engine = new();
    private readonly Voice[] sirens = [new(), new(), new()];
    private double targetRevolutions;
    private double targetLoad;
    private double revolutions;
    private double load;
    private double phase;
    private double burst;
    private double rumble;
    private uint noise = 0x9E3779B9;
    private long sample;
    private readonly double[] sirenPhases = new double[3];
    private double tonePitch;
    private double tonePhase;
    private int toneLength;
    private int toneLeft;
    private float volume = 1f;

    private sealed class Voice
    {
        public double Target;
        public double LastSet = double.NegativeInfinity;
        public double Volume;
    }

    /// <summary>A synthesizer on the real clock, or on a clock of seconds given (for tests).</summary>
    public VehicleSynthesizer(Func<double>? clock = null)
    {
        this.clock = clock ?? (() => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);
    }

    /// <summary>The engine now: revolutions and load from 0 to 1.</summary>
    public void SetEngine(float newRevolutions, float newLoad)
    {
        lock (sync)
        {
            targetRevolutions = Math.Clamp(newRevolutions, 0f, 1f);
            targetLoad = Math.Clamp(newLoad, 0f, 1f);
            engine.Target = 0.45 + 0.3 * targetLoad + 0.25 * targetRevolutions;
            engine.LastSet = clock();
        }
    }

    /// <summary>A siren now, its volume from 0 to 1.</summary>
    public void SetSiren(SirenKind kind, float volume)
    {
        lock (sync)
        {
            var voice = sirens[(int)kind];
            voice.Target = Math.Clamp(volume, 0f, 1f);
            voice.LastSet = clock();
        }
    }

    /// <summary>
    /// The volume of everything, from 0 (silent) to 1 (full, the default). The ear hears loudness by ratios: the
    /// samples are scaled by its square, so a half sounds about half as loud.
    /// </summary>
    public float Volume
    {
        get
        {
            lock (sync)
            {
                return volume;
            }
        }

        set
        {
            lock (sync)
            {
                volume = Math.Clamp(value, 0f, 1f);
            }
        }
    }

    /// <summary>
    /// Starts a short tone of a frequency (in Hz) for some milliseconds. False when the tone before it still sounds:
    /// that one goes on, this one is dropped.
    /// </summary>
    public bool PlayTone(int frequency, int milliseconds)
    {
        lock (sync)
        {
            if (toneLeft > 0)
            {
                return false;
            }

            tonePitch = Math.Clamp(frequency, 37, SampleRate / 2 - 500);
            toneLength = Math.Max(1, Math.Min(2000, milliseconds)) * SampleRate / 1000;
            toneLeft = toneLength;
            tonePhase = 0.0;
            return true;
        }
    }

    /// <summary>True while a sound is set or not yet faded out, or a tone sounds.</summary>
    public bool Audible
    {
        get
        {
            lock (sync)
            {
                var now = clock();
                return toneLeft > 0 || engine.Volume > 0.0005 || now - engine.LastSet < Silence ||
                    sirens.Any(voice => voice.Volume > 0.0005 || now - voice.LastSet < Silence);
            }
        }
    }

    /// <summary>Fills the buffer with the next samples.</summary>
    public void Fill(Span<short> samples)
    {
        double wantedRevolutions, wantedLoad, wantedEngine, gain;
        int tone;
        var wantedSirens = new double[3];
        lock (sync)
        {
            var now = clock();
            gain = volume * (double)volume;
            tone = toneLeft;
            wantedRevolutions = targetRevolutions;
            wantedLoad = targetLoad;
            wantedEngine = now - engine.LastSet < Silence ? engine.Target : 0.0;
            for (var k = 0; k < 3; k++)
            {
                wantedSirens[k] = now - sirens[k].LastSet < Silence ? sirens[k].Target : 0.0;
            }
        }

        // The glides of a sample: the revolutions rise in about a twentieth of a second, a volume in a tenth.
        const double glide = 20.0 / SampleRate;
        const double fade = 1.0 / (0.1 * SampleRate);
        for (var i = 0; i < samples.Length; i++)
        {
            sample++;
            revolutions += (wantedRevolutions - revolutions) * glide;
            load += (wantedLoad - load) * glide;
            engine.Volume += Math.Clamp(wantedEngine - engine.Volume, -fade, fade);
            var value = engine.Volume > 0.0 ? EngineSample() * engine.Volume * EngineVolume : 0.0;
            for (var k = 0; k < 3; k++)
            {
                var voice = sirens[k];
                voice.Volume += Math.Clamp(wantedSirens[k] - voice.Volume, -fade, fade);
                if (voice.Volume > 0.0)
                {
                    value += SirenSample(k) * voice.Volume * SirenVolume;
                }
            }

            if (tone > 0)
            {
                value += ToneSample(tone) * ToneVolume;
                tone--;
            }

            samples[i] = (short)(Math.Tanh(value) * gain * short.MaxValue);
        }

        // (a tone that sounded here cannot have been replaced meanwhile: a new one is dropped while it sounds)
        if (tone != toneLeft)
        {
            lock (sync)
            {
                toneLeft = tone;
            }
        }
    }

    // A beep: a square wave softened to its first odd overtones (the ones the sample rate can carry), rising and
    // falling at its ends.
    private double ToneSample(int left)
    {
        tonePhase = (tonePhase + tonePitch / SampleRate) % 1.0;
        var angle = 2 * Math.PI * tonePhase;
        var value = Math.Sin(angle);
        for (var overtone = 3; overtone <= 7 && tonePitch * overtone < SampleRate * 0.45; overtone += 2)
        {
            value += Math.Sin(overtone * angle) / (overtone == 7 ? 9 : overtone);
        }

        var played = toneLength - left;
        return value * Math.Min(1.0, Math.Min((played + 1) / (double)ToneAttack, left / (double)ToneRelease));
    }

    private double EngineSample()
    {
        var firing = IdleFiring + (RedLineFiring - IdleFiring) * revolutions;
        phase += firing / SampleRate;
        if (phase >= 1.0)
        {
            phase -= 1.0;
            burst = 0.5 + 0.5 * load;
        }

        burst *= 0.9965;
        rumble += (Noise() * 0.5 - rumble) * 0.08;
        var angle = 2 * Math.PI * phase;
        var tone = Math.Sin(angle) + 0.7 * Math.Sin(2 * angle + 0.3) + 0.5 * Math.Sin(3 * angle + 0.9)
            + 0.35 * Math.Sin(4 * angle) + 0.25 * Math.Sin(6 * angle + 1.7) + 0.15 * Math.Sin(8 * angle);
        return tone * 0.4 + burst * Noise() * 0.6 + rumble * (0.4 + load);
    }

    /// <summary>The pitch of a siren at a time in seconds.</summary>
    public static double SirenPitch(SirenKind kind, double seconds) => kind switch
    {
        // The fire engine: 440 and 585 Hz, 0.65 s each.
        SirenKind.Fire => seconds % 1.3 < 0.65 ? 440.0 : 585.0,

        // The ambulance: 600 and 800 Hz, 0.45 s each.
        SirenKind.Ambulance => seconds % 0.9 < 0.45 ? 800.0 : 600.0,

        // The police car: up from 650 to 1350 Hz in 2.2 s and down again.
        _ => 650.0 + 700.0 * (1.0 - Math.Abs(seconds % 4.4 / 2.2 - 1.0))
    };

    // A horn: a square wave softened to its first odd overtones.
    private double SirenSample(int kind)
    {
        var pitch = SirenPitch((SirenKind)kind, sample / (double)SampleRate);
        sirenPhases[kind] = (sirenPhases[kind] + pitch / SampleRate) % 1.0;
        var angle = 2 * Math.PI * sirenPhases[kind];
        return kind == (int)SirenKind.Police
            ? Math.Sin(angle) + 0.3 * Math.Sin(2 * angle) + 0.15 * Math.Sin(3 * angle)
            : Math.Sin(angle) + Math.Sin(3 * angle) / 3 + Math.Sin(5 * angle) / 5 + Math.Sin(7 * angle) / 9;
    }

    // White noise from -1 to 1 (xorshift).
    private double Noise()
    {
        noise ^= noise << 13;
        noise ^= noise >> 17;
        noise ^= noise << 5;
        return noise / (double)uint.MaxValue * 2.0 - 1.0;
    }
}
