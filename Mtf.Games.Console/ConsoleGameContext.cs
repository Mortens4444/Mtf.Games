using Mtf.Drawing;
using Mtf.Drawing.Interfaces;
using Mtf.Drawing.Render;
using Mtf.Games.Interfaces;
using System.Drawing;
using System.Text;

namespace Mtf.Games.Console;

/// <summary>
/// Game context of a terminal with 24 bit colors (Windows Terminal, or the console of Windows 10 and later).
/// Every character cell shows two pixels one over the other: the upper half block character is painted
/// with the color of the upper pixel on the color of the lower one. So the pixels are square and the
/// screen is twice as high as the number of the text rows. A text is written into the cells, one character per pixel column.
/// </summary>
public sealed class ConsoleGameContext : IGameContext, ISoundEffectContext, ITextMeasureContext, IGameSettings, IVehicleSoundContext, ISoundVolumeContext,
    IDisposable
{
    private const int MinColumns = 40;
    private const int MinRows = 12;
    // A smaller font gives more and sharper pixels: up to 400 x 240 of them.
    private const int MaxColumns = 400;
    private const int MaxRows = 120;

    private readonly Stream output = System.Console.OpenStandardOutput();
    private readonly ConsoleInput input = new();
    private readonly StringBuilder frame = new();
    private readonly uint originalOutputMode;
    private readonly bool outputModeChanged;
    private readonly Encoding originalEncoding = System.Console.OutputEncoding;
    private int columns;
    private int rows;
    private ConsolePixels screen = new(1, 1);
    private (char Character, int Foreground, int Background)[] shown = [];
    private bool repaintAll = true;
    private bool disposed;
    private int background;
    private int toneIsPlaying;
    private Mtf.Games.Audio.WaveOutVehicleSound? vehicleSound;

    public ConsoleGameContext()
    {
        var handle = NativeConsole.GetStdHandle(NativeConsole.StandardOutput);
        if (NativeConsole.GetConsoleMode(handle, out originalOutputMode))
        {
            outputModeChanged = NativeConsole.SetConsoleMode(handle, originalOutputMode | NativeConsole.EnableVirtualTerminalProcessing);
        }

        System.Console.OutputEncoding = new UTF8Encoding(false);
        input.Start();

        // The alternate screen: the terminal looks as it did before when the game ends.
        Write("\u001b[?1049h\u001b[?25l\u001b[2J");
        FitToWindow();
    }

    /// <summary>
    /// The width of the screen in pixels: one pixel for a character column.
    /// </summary>
    public int ScreenWidth => columns;

    /// <summary>
    /// The height of the screen in pixels: two pixels for a text row.
    /// </summary>
    public int ScreenHeight => rows * 2;

    public int HorizontalCenter => ScreenWidth / 2;

    public int VerticalCenter => ScreenHeight / 2;

    /// <summary>
    /// The color of the empty screen, black when not set. A game that draws in black, as on a white window, needs white.
    /// </summary>
    public Color Background
    {
        get => Color.FromArgb(unchecked((int)0xFF000000) | background);
        init => background = value.ToArgb() & 0xFFFFFF;
    }

    // The window can be resized any time. The size changes only here, between two game moments.
    public void Clear()
    {
        input.BeginMoment();
        FitToWindow();
        screen.Background = background;
        screen.Clear();
    }

    public void Draw(IPrimitive primitive, Color color) => screen.Draw(primitive, color);

    // Only the cells that changed since the previous frame are written.
    public void Update()
    {
        frame.Clear();
        var cursorColumn = -1;
        var cursorRow = -1;
        var foreground = -1;
        var background = -1;

        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                var cell = screen.Cell(column, row);
                var index = row * columns + column;
                if (!repaintAll && shown[index] == cell)
                {
                    continue;
                }

                shown[index] = cell;
                if (cursorRow != row || cursorColumn != column)
                {
                    frame.Append("\u001b[").Append(row + 1).Append(';').Append(column + 1).Append('H');
                }

                if (cell.Character != ' ' && cell.Foreground != foreground)
                {
                    AppendColor(38, cell.Foreground);
                    foreground = cell.Foreground;
                }

                if (cell.Background != background)
                {
                    AppendColor(48, cell.Background);
                    background = cell.Background;
                }

                frame.Append(cell.Character);
                cursorRow = row;
                cursorColumn = column + 1;
            }
        }

        repaintAll = false;
        if (frame.Length > 0)
        {
            Write(frame.ToString());
        }
    }

    public IButtonStates GetButtonStates() => input.Poll();

    public void SetEngine(float revolutions, float load) => VehicleSound()?.SetEngine(revolutions, load);

    public void SetSiren(SirenKind kind, float volume) => VehicleSound()?.SetSiren(kind, volume);

    private float soundVolume = Mtf.Games.Audio.SoundLevel.Of(Mtf.Games.General.FileGameSettings.Default);

    /// <summary>
    /// The volume of every sound, from 0 to 1: the one kept in the settings at first, then as the menu sets it.
    /// </summary>
    public float SoundVolume
    {
        get => soundVolume;
        set
        {
            soundVolume = Math.Clamp(value, 0f, 1f);
            if (vehicleSound is { } sound)
            {
                sound.Volume = soundVolume;
            }
        }
    }

    // Opened at the first sound, closed with the context.
    private Mtf.Games.Audio.WaveOutVehicleSound? VehicleSound() =>
        disposed ? null : vehicleSound ??= new Mtf.Games.Audio.WaveOutVehicleSound { Volume = soundVolume };

    public string? ReadSetting(string name) => Mtf.Games.General.FileGameSettings.Default.ReadSetting(name);

    public void WriteSetting(string name, string value) => Mtf.Games.General.FileGameSettings.Default.WriteSetting(name, value);

    public void ShowOnMiddleOfScreen(string text, FontType fontType, int v2)
    {
        ArgumentNullException.ThrowIfNull(text);

        // The text stands out from the empty screen.
        var color = Background.GetBrightness() > 0.5f ? Color.Black : Color.White;
        screen.DrawText(Math.Max(0, (columns - text.Length) / 2), ScreenHeight / 2 + v2 / 2, text, color.ToArgb());
    }

    // A character is one pixel wide, and a text row is two pixels high. The menu keeps two rows of room around a line of text.
    public SizeF MeasureText(string text, FontType fontType)
    {
        ArgumentNullException.ThrowIfNull(text);

        return new SizeF(text.Length, 4f);
    }

    // A tone at the volume set: mixed with the other sounds on the sound device; with the beep of the console when
    // that cannot be opened. A tone is dropped when the previous one is still playing.
    public void PlayTone(int frequency, int durationMilliseconds)
    {
        if (soundVolume <= 0f)
        {
            return;
        }

        if (VehicleSound() is { Opened: true } sound)
        {
            sound.PlayTone(frequency, durationMilliseconds);
            return;
        }

        if (Interlocked.Exchange(ref toneIsPlaying, 1) == 1)
        {
            return;
        }

        var hertz = Math.Max(37, Math.Min(32767, frequency));
        var milliseconds = Math.Max(1, Math.Min(1000, durationMilliseconds));
        Task.Run(() => Beep(hertz, milliseconds, () => Volatile.Write(ref toneIsPlaying, 0)));
    }

    public void PlayGameOver() => PlayTone(200, 300);

    public void PlayYouWon() => PlayTone(880, 200);

    public void Start(string destinationAppName)
    {
    }

    public void StopApplication()
    {
    }

    public void Finish()
    {
    }

    public void StartGame()
    {
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        vehicleSound?.Dispose();
        Write("\u001b[0m\u001b[?25h\u001b[?1049l");
        input.Stop();
        if (outputModeChanged)
        {
            NativeConsole.SetConsoleMode(NativeConsole.GetStdHandle(NativeConsole.StandardOutput), originalOutputMode);
        }

        // The code page of the console outlives the program.
        try
        {
            System.Console.OutputEncoding = originalEncoding;
        }
        catch (IOException)
        {
        }
    }

    private static void Beep(int frequency, int milliseconds, Action? done)
    {
        try
        {
            System.Console.Beep(frequency, milliseconds);
        }
        catch (Exception ex) when (ex is PlatformNotSupportedException or IOException)
        {
        }
        finally
        {
            done?.Invoke();
        }
    }

    private void Write(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        output.Write(bytes, 0, bytes.Length);
        output.Flush();
    }

    private void AppendColor(int layer, int rgb)
    {
        frame.Append("\u001b[").Append(layer).Append(";2;")
            .Append((rgb >> 16) & 0xFF).Append(';')
            .Append((rgb >> 8) & 0xFF).Append(';')
            .Append(rgb & 0xFF).Append('m');
    }

    private void FitToWindow()
    {
        // The last row stays free: a character in the bottom right corner would scroll the window.
        var newColumns = Math.Max(MinColumns, Math.Min(MaxColumns, System.Console.WindowWidth));
        var newRows = Math.Max(MinRows, Math.Min(MaxRows, System.Console.WindowHeight - 1));
        if (newColumns == columns && newRows == rows)
        {
            return;
        }

        columns = newColumns;
        rows = newRows;
        screen = new ConsolePixels(columns, rows) { Background = background };
        shown = new (char, int, int)[columns * rows];
        repaintAll = true;
        Write("\u001b[0m\u001b[2J");
    }
}
