using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace EmojiWilds.Console.Game;

/// <summary>
/// Writes the frames to a terminal that understands the VT escape sequences and 24 bit colors (Windows Terminal,
/// the terminals of Linux and macOS). Only the rows and cells that changed since the previous frame are written.
/// The game runs on the alternate screen, so the terminal looks as before when it ends.
/// </summary>
/// <remarks>
/// Terminals do not agree on the width of every emoji, so the cursor is positioned again before every map cell
/// and after every wide character of a text. A row of the map is redrawn from its first changed cell to its end,
/// so a picture that turned out wider than expected is covered by the cells after it.
/// </remarks>
internal sealed class Terminal : IDisposable
{
    private const string Csi = "\u001b[";
    private readonly Stream output = System.Console.OpenStandardOutput();
    private readonly StringBuilder frame = new();
    private readonly Encoding originalEncoding;
    private readonly bool originalTreatControlCAsInput;
    private readonly WindowsConsoleMode? consoleMode;
    private string?[] shownRows = [];
    private CellView[] shownCells = [];
    private (int Left, int Top, int Width, int Height) shownGrid;
    private int width = -1;
    private int height = -1;
    private bool disposed;

    public Terminal()
    {
        consoleMode = WindowsConsoleMode.EnableVirtualTerminal();
        originalEncoding = System.Console.OutputEncoding;
        System.Console.OutputEncoding = new UTF8Encoding(false);
        originalTreatControlCAsInput = System.Console.TreatControlCAsInput;
        System.Console.TreatControlCAsInput = true;

        // The alternate screen, no cursor and no automatic wrap at the end of a line.
        Write($"{Csi}?1049h{Csi}?25l{Csi}?7l");
    }

    public int Columns => ReadSize(() => System.Console.WindowWidth, 80);

    public int Rows => ReadSize(() => System.Console.WindowHeight, 25);

    public void Present(Screen screen)
    {
        ArgumentNullException.ThrowIfNull(screen);
        ObjectDisposedException.ThrowIf(disposed, this);

        frame.Clear();

        // Synchronized output: the terminal shows the frame when it is complete. Terminals that do not know it ignore it.
        frame.Append(Csi).Append("?2026h");

        var grid = (screen.GridLeft, screen.GridTop, screen.GridWidth, screen.GridHeight);
        if (screen.Width != width || screen.Height != height || grid != shownGrid)
        {
            width = screen.Width;
            height = screen.Height;
            shownGrid = grid;
            shownRows = new string?[height];
            shownCells = new CellView[screen.Cells.Length];
            frame.Append(Csi).Append("0m");
            AppendBackground(Palette.Background);
            frame.Append(Csi).Append("2J");
        }

        var clearedRows = new bool[height];
        for (var row = 0; row < height; row++)
        {
            var runs = screen.RunsAt(row);
            var key = RowKey(runs);
            if (key == shownRows[row])
            {
                continue;
            }

            shownRows[row] = key;
            clearedRows[row] = true;
            AppendCursor(row, 0);
            frame.Append(Csi).Append("0m");
            AppendBackground(Palette.Background);
            frame.Append(Csi).Append("2K");
            if (runs != null)
            {
                foreach (var run in runs)
                {
                    AppendRun(row, run);
                }
            }
        }

        AppendGrid(screen, clearedRows);
        frame.Append(Csi).Append("0m").Append(Csi).Append("?2026l");
        Write(frame.ToString());
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        Write($"{Csi}0m{Csi}?7h{Csi}?25h{Csi}?1049l");
        consoleMode?.Restore();
        try
        {
            System.Console.OutputEncoding = originalEncoding;
            System.Console.TreatControlCAsInput = originalTreatControlCAsInput;
        }
        catch (IOException)
        {
            // The console is gone already.
        }
    }

    private static int ReadSize(Func<int> read, int fallback)
    {
        try
        {
            var value = read();
            return value > 0 ? value : fallback;
        }
        catch (IOException)
        {
            return fallback;
        }
    }

    private static string? RowKey(IReadOnlyList<TextRun>? runs)
    {
        if (runs == null)
        {
            return null;
        }

        var key = new StringBuilder();
        foreach (var run in runs)
        {
            key.Append(run.Column).Append(',').Append(run.Foreground).Append(',').Append(run.Background).Append(',').Append(run.Text).Append('\u0001');
        }

        return key.ToString();
    }

    private void AppendGrid(Screen screen, bool[] clearedRows)
    {
        for (var y = 0; y < screen.GridHeight; y++)
        {
            var row = screen.GridTop + y;
            if (row < 0 || row >= height)
            {
                continue;
            }

            var first = -1;
            for (var x = 0; x < screen.GridWidth; x++)
            {
                var index = y * screen.GridWidth + x;
                if (clearedRows[row] || shownCells[index] != screen.Cells[index])
                {
                    first = x;
                    break;
                }
            }

            if (first < 0)
            {
                continue;
            }

            AppendCursor(row, screen.GridLeft + first * 2);
            AppendBackground(Palette.Background);
            frame.Append(Csi).Append('K');
            var foreground = -1;
            var background = Palette.Background;
            for (var x = first; x < screen.GridWidth; x++)
            {
                var column = screen.GridLeft + x * 2;
                if (column + 2 > width - 1)
                {
                    break;
                }

                var index = y * screen.GridWidth + x;
                var cell = screen.Cells[index];
                shownCells[index] = cell;
                AppendCursor(row, column);
                if (cell.Background != background)
                {
                    background = cell.Background;
                    AppendBackground(background);
                }

                if (cell.Foreground != foreground)
                {
                    foreground = cell.Foreground;
                    AppendForeground(foreground);
                }

                frame.Append(cell.Glyph ?? Glyphs.Empty);
            }
        }
    }

    private void AppendRun(int row, TextRun run)
    {
        AppendCursor(row, run.Column);
        AppendForeground(run.Foreground);
        AppendBackground(run.Background);
        var column = run.Column;
        var reposition = false;
        var elements = StringInfo.GetTextElementEnumerator(run.Text);
        while (elements.MoveNext())
        {
            var element = elements.GetTextElement();
            var elementWidth = TextWidth.OfElement(element);
            if (column + elementWidth > width - 1)
            {
                break;
            }

            if (reposition)
            {
                frame.Append(Csi).Append(column + 1).Append('G');
            }

            frame.Append(element);
            column += elementWidth;
            reposition = elementWidth != 1;
        }
    }

    private void AppendCursor(int row, int column) =>
        frame.Append(Csi).Append(row + 1).Append(';').Append(column + 1).Append('H');

    private void AppendForeground(int rgb) => AppendColor(38, rgb);

    private void AppendBackground(int rgb) => AppendColor(48, rgb);

    private void AppendColor(int layer, int rgb) =>
        frame.Append(Csi).Append(layer).Append(";2;")
            .Append((rgb >> 16) & 0xFF).Append(';')
            .Append((rgb >> 8) & 0xFF).Append(';')
            .Append(rgb & 0xFF).Append('m');

    private void Write(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        output.Write(bytes, 0, bytes.Length);
        output.Flush();
    }

    /// <summary>
    /// The console of Windows handles the escape sequences only when it is asked to. Windows Terminal does it anyway.
    /// </summary>
    private sealed class WindowsConsoleMode
    {
        private const int StandardOutput = -11;
        private const uint EnableVirtualTerminalProcessing = 0x0004;
        private readonly IntPtr handle;
        private readonly uint originalMode;

        private WindowsConsoleMode(IntPtr handle, uint originalMode)
        {
            this.handle = handle;
            this.originalMode = originalMode;
        }

        public static WindowsConsoleMode? EnableVirtualTerminal()
        {
            if (!OperatingSystem.IsWindows())
            {
                return null;
            }

            var handle = GetStdHandle(StandardOutput);
            if (!GetConsoleMode(handle, out var mode) || !SetConsoleMode(handle, mode | EnableVirtualTerminalProcessing))
            {
                return null;
            }

            return new WindowsConsoleMode(handle, mode);
        }

        public void Restore() => SetConsoleMode(handle, originalMode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetStdHandle(int handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetConsoleMode(IntPtr handle, out uint mode);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetConsoleMode(IntPtr handle, uint mode);
    }
}
