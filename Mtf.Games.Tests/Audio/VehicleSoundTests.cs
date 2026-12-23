using Mtf.Games.Audio;
using Mtf.Games.Interfaces;
using Mtf.Games.Town;
using System.Numerics;

namespace Mtf.Games.Tests.Audio;

public sealed class VehicleSoundTests
{
    private const int HalfSecond = VehicleSynthesizer.SampleRate / 2;

    [Test]
    public void NothingSetIsSilence()
    {
        var synthesizer = new VehicleSynthesizer(() => 0.0);
        var samples = new short[HalfSecond];

        synthesizer.Fill(samples);

        Assert.Multiple(() =>
        {
            Assert.That(samples, Is.All.EqualTo(0));
            Assert.That(synthesizer.Audible, Is.False);
        });
    }

    [Test]
    public void TheEngineSoundsAndFadesOutWhenNotSetAnyMore()
    {
        var now = 0.0;
        var synthesizer = new VehicleSynthesizer(() => now);
        var samples = new short[HalfSecond];

        synthesizer.SetEngine(0.5f, 1f);
        synthesizer.Fill(samples);
        var running = Loudness(samples);
        now = 1.0;
        synthesizer.Fill(samples);
        var faded = Loudness(samples.AsSpan(samples.Length / 2));

        Assert.Multiple(() =>
        {
            Assert.That(running, Is.GreaterThan(1000.0));
            Assert.That(faded, Is.LessThan(1.0));
            Assert.That(synthesizer.Audible, Is.False);
        });
    }

    [Test]
    public void AToneSoundsForItsTimeAndTheNextOneWaitsForItsEnd()
    {
        var synthesizer = new VehicleSynthesizer(() => 0.0);
        var samples = new short[HalfSecond];

        var started = synthesizer.PlayTone(440, 200);
        var dropped = synthesizer.PlayTone(880, 200);
        var audible = synthesizer.Audible;
        synthesizer.Fill(samples);
        var during = Loudness(samples.AsSpan(0, VehicleSynthesizer.SampleRate / 10));
        var after = Loudness(samples.AsSpan(VehicleSynthesizer.SampleRate / 4));

        // 440 Hz for a fifth of a second: 88 waves, each crossing zero twice.
        var crossings = 0;
        for (var i = 1; i < VehicleSynthesizer.SampleRate / 5; i++)
        {
            crossings += (samples[i - 1] < 0) != (samples[i] < 0) ? 1 : 0;
        }

        Assert.Multiple(() =>
        {
            Assert.That(started, Is.True);
            Assert.That(dropped, Is.False, "the tone before it still sounds");
            Assert.That(audible, Is.True);
            Assert.That(during, Is.GreaterThan(1000.0));
            Assert.That(after, Is.Zero);
            Assert.That(crossings, Is.EqualTo(176).Within(4));
            Assert.That(synthesizer.Audible, Is.False);
            Assert.That(synthesizer.PlayTone(880, 50), Is.True, "the next one after its end");
        });
    }

    [Test]
    public void TheVolumeScalesEverySound()
    {
        static double LoudnessAt(float volume)
        {
            var synthesizer = new VehicleSynthesizer(() => 0.0) { Volume = volume };
            var samples = new short[HalfSecond];
            synthesizer.SetEngine(0.5f, 1f);
            synthesizer.SetSiren(SirenKind.Police, 1f);
            synthesizer.PlayTone(660, 400);
            synthesizer.Fill(samples);
            return Loudness(samples.AsSpan(samples.Length / 2));
        }

        var full = LoudnessAt(1f);
        var half = LoudnessAt(0.5f);

        Assert.Multiple(() =>
        {
            Assert.That(full, Is.GreaterThan(1000.0));
            Assert.That(LoudnessAt(0f), Is.Zero, "off is silence");
            Assert.That(half, Is.EqualTo(full / 4.0).Within(full * 0.02), "a half sounds about half as loud: a quarter of the samples");
            Assert.That(LoudnessAt(0.75f), Is.GreaterThan(half).And.LessThan(full));
            Assert.That(new VehicleSynthesizer { Volume = 7f }.Volume, Is.EqualTo(1f));
        });
    }

    [Test]
    public void HigherRevolutionsSoundHigher()
    {
        Assert.That(Crossings(1f), Is.GreaterThan(Crossings(0f) * 2));
    }

    [Test]
    public void TheSirensHaveTheirOwnTones()
    {
        Assert.Multiple(() =>
        {
            Assert.That(VehicleSynthesizer.SirenPitch(SirenKind.Fire, 0.1), Is.EqualTo(440.0));
            Assert.That(VehicleSynthesizer.SirenPitch(SirenKind.Fire, 0.8), Is.EqualTo(585.0));
            Assert.That(VehicleSynthesizer.SirenPitch(SirenKind.Ambulance, 0.1), Is.EqualTo(800.0));
            Assert.That(VehicleSynthesizer.SirenPitch(SirenKind.Ambulance, 0.5), Is.EqualTo(600.0));
            Assert.That(VehicleSynthesizer.SirenPitch(SirenKind.Police, 0.0), Is.EqualTo(650.0).Within(1e-9));
            Assert.That(VehicleSynthesizer.SirenPitch(SirenKind.Police, 2.2), Is.EqualTo(1350.0).Within(1e-9));
        });
    }

    [Test]
    public void ASirenSoundsWhileItIsSet()
    {
        var now = 0.0;
        var synthesizer = new VehicleSynthesizer(() => now);
        var samples = new short[HalfSecond];

        synthesizer.SetSiren(SirenKind.Fire, 1f);
        synthesizer.Fill(samples);
        var on = Loudness(samples);
        now = 1.0;
        synthesizer.Fill(samples);

        Assert.Multiple(() =>
        {
            Assert.That(on, Is.GreaterThan(1000.0));
            Assert.That(Loudness(samples.AsSpan(samples.Length / 2)), Is.LessThan(1.0));
        });
    }

    [Test]
    public void TheRevolutionsClimbThroughTheGears()
    {
        var car = new TownVehicle(TownVehicleSpec.Car, new TownPose(Vector2.Zero, Vector2.UnitX));
        float At(float speed)
        {
            car.Speed = speed;
            return car.Engine(1f).Revolutions;
        }

        var top = TownVehicleSpec.Car.TopSpeed;
        Assert.Multiple(() =>
        {
            Assert.That(At(0f), Is.GreaterThan(0.3f), "the gas revs a standing engine");
            Assert.That(At(top * 0.2f), Is.GreaterThan(At(top * 0.05f)));
            Assert.That(At(top * 0.23f), Is.LessThan(At(top * 0.21f)), "a change up drops the revolutions");
            Assert.That(At(top), Is.LessThanOrEqualTo(1f));
        });
    }

    [Test]
    public void TheSoundDeviceTakesBuffers()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Ignore("The vehicle sounds play on Windows only.");
            return;
        }

        // Nothing is set: the device plays silence.
        using var sound = new WaveOutVehicleSound();
        if (!sound.Opened)
        {
            Assert.Ignore("No sound device.");
        }

        // A tone goes to the same device (at no volume here: nothing is heard); a second one waits for its end.
        sound.Volume = 0f;
        var tone = sound.PlayTone(440, 200);
        var second = sound.PlayTone(880, 200);
        Thread.Sleep(400);
        var written = sound.BuffersWritten;
        var third = sound.PlayTone(880, 20);
        var volume = sound.Volume;
        Assert.Multiple(() =>
        {
            Assert.That(written, Is.GreaterThan(5));
            Assert.That(tone, Is.True);
            Assert.That(second, Is.False);
            Assert.That(third, Is.True, "after the first one ended");
            Assert.That(volume, Is.Zero);
        });
    }

    private static double Loudness(ReadOnlySpan<short> samples)
    {
        var sum = 0.0;
        foreach (var sample in samples)
        {
            sum += sample * (double)sample;
        }

        return Math.Sqrt(sum / samples.Length);
    }

    private static int Crossings(float revolutions)
    {
        var synthesizer = new VehicleSynthesizer(() => 0.0);
        var samples = new short[HalfSecond];
        synthesizer.SetEngine(revolutions, 0f);
        synthesizer.Fill(samples);
        synthesizer.Fill(samples);
        var count = 0;
        for (var i = 1; i < samples.Length; i++)
        {
            if ((samples[i - 1] < 0) != (samples[i] < 0))
            {
                count++;
            }
        }

        return count;
    }
}
