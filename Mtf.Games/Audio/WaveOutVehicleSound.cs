using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Mtf.Games.Audio;

/// <summary>
/// Plays a <see cref="VehicleSynthesizer"/> on the default sound device of Windows (the waveOut functions of winmm), in
/// a thread of its own that keeps three short buffers queued, about 70 ms ahead: the engine, the sirens and the short
/// tones of the games, at the volume set. When the device cannot be opened the vehicles simply stay silent. The hosts
/// create it at their first sound and dispose it with themselves.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WaveOutVehicleSound : IDisposable
{
    private const int BufferCount = 3;
    private const int SamplesPerBuffer = 512;
    private const int WaveMapper = -1;
    private const int Done = 1;

    private readonly VehicleSynthesizer synthesizer = new();
    private readonly IntPtr device;
    private readonly IntPtr[] headers = new IntPtr[BufferCount];
    private readonly IntPtr[] data = new IntPtr[BufferCount];
    private readonly Thread? thread;
    private readonly int headerSize = Marshal.SizeOf<WaveHeader>();
    private readonly int flagsOffset = (int)Marshal.OffsetOf<WaveHeader>(nameof(WaveHeader.Flags));
    private volatile bool running;
    private int written;
    private bool disposed;

    public WaveOutVehicleSound()
    {
        var format = new WaveFormat
        {
            FormatTag = 1,
            Channels = 1,
            SamplesPerSecond = VehicleSynthesizer.SampleRate,
            AverageBytesPerSecond = VehicleSynthesizer.SampleRate * 2,
            BlockAlign = 2,
            BitsPerSample = 16
        };
        if (NativeMethods.waveOutOpen(out device, WaveMapper, ref format, IntPtr.Zero, IntPtr.Zero, 0) != 0)
        {
            device = IntPtr.Zero;
            return;
        }

        for (var k = 0; k < BufferCount; k++)
        {
            data[k] = Marshal.AllocHGlobal(SamplesPerBuffer * 2);
            headers[k] = Marshal.AllocHGlobal(headerSize);
            Marshal.StructureToPtr(new WaveHeader { Data = data[k], BufferLength = SamplesPerBuffer * 2 }, headers[k], false);
            _ = NativeMethods.waveOutPrepareHeader(device, headers[k], headerSize);
        }

        running = true;
        thread = new Thread(Play) { IsBackground = true, Name = "Engine sound", Priority = ThreadPriority.AboveNormal };
        thread.Start();
    }

    /// <summary>True when the sound device was opened: without it the vehicles stay silent.</summary>
    public bool Opened => device != IntPtr.Zero;

    /// <summary>The buffers handed to the device so far.</summary>
    public int BuffersWritten => Volatile.Read(ref written);

    /// <summary>The engine now: revolutions and load from 0 to 1.</summary>
    public void SetEngine(float revolutions, float load) => synthesizer.SetEngine(revolutions, load);

    /// <summary>A siren now, its volume from 0 to 1.</summary>
    public void SetSiren(Interfaces.SirenKind kind, float volume) => synthesizer.SetSiren(kind, volume);

    /// <summary>The volume of everything played, from 0 (silent) to 1 (full).</summary>
    public float Volume
    {
        get => synthesizer.Volume;
        set => synthesizer.Volume = value;
    }

    /// <summary>
    /// Starts a short tone, mixed with the vehicles' sounds. False when it was not played: the tone before it still
    /// sounds, or the device is not open.
    /// </summary>
    public bool PlayTone(int frequency, int milliseconds) => Opened && synthesizer.PlayTone(frequency, milliseconds);

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        running = false;
        thread?.Join(500);
        if (device == IntPtr.Zero)
        {
            return;
        }

        _ = NativeMethods.waveOutReset(device);
        for (var k = 0; k < BufferCount; k++)
        {
            _ = NativeMethods.waveOutUnprepareHeader(device, headers[k], headerSize);
            Marshal.FreeHGlobal(headers[k]);
            Marshal.FreeHGlobal(data[k]);
        }

        _ = NativeMethods.waveOutClose(device);
    }

    // Every buffer the device has played gets the next samples and goes back into the queue.
    private void Play()
    {
        var queued = new bool[BufferCount];
        var samples = new short[SamplesPerBuffer];
        while (running)
        {
            for (var k = 0; k < BufferCount; k++)
            {
                if (queued[k] && (Marshal.ReadInt32(headers[k], flagsOffset) & Done) == 0)
                {
                    continue;
                }

                synthesizer.Fill(samples);
                Marshal.Copy(samples, 0, data[k], SamplesPerBuffer);
                queued[k] = NativeMethods.waveOutWrite(device, headers[k], headerSize) == 0;
                if (queued[k])
                {
                    Interlocked.Increment(ref written);
                }
            }

            Thread.Sleep(4);
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct WaveFormat
    {
        public ushort FormatTag;
        public ushort Channels;
        public int SamplesPerSecond;
        public int AverageBytesPerSecond;
        public ushort BlockAlign;
        public ushort BitsPerSample;
        public ushort Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHeader
    {
        public IntPtr Data;
        public int BufferLength;
        public int BytesRecorded;
        public IntPtr User;
        public int Flags;
        public int Loops;
        public IntPtr Next;
        public IntPtr Reserved;
    }

    private static class NativeMethods
    {
        [DllImport("winmm.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int waveOutOpen(out IntPtr device, int deviceId, ref WaveFormat format, IntPtr callback, IntPtr instance, int flags);

        [DllImport("winmm.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int waveOutPrepareHeader(IntPtr device, IntPtr header, int size);

        [DllImport("winmm.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int waveOutUnprepareHeader(IntPtr device, IntPtr header, int size);

        [DllImport("winmm.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int waveOutWrite(IntPtr device, IntPtr header, int size);

        [DllImport("winmm.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int waveOutReset(IntPtr device);

        [DllImport("winmm.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int waveOutClose(IntPtr device);
    }
}
