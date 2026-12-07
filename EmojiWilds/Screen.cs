namespace EmojiWilds;

/// <summary>
/// A cell of the map on the screen: a picture two columns wide (an emoji, or two narrow characters) with its colors.
/// </summary>
internal readonly record struct CellView(string Glyph, int Background, int Foreground);

/// <summary>
/// A piece of text in a row of the screen.
/// </summary>
internal readonly record struct TextRun(int Column, string Text, int Foreground, int Background);

/// <summary>
/// One frame in columns and rows of a terminal, built by the renderer and shown by the host (the terminal or a window). It has two parts:
/// the rows of text and the grid of the map. The two do not share a row.
/// </summary>
internal sealed class Screen
{
    private readonly List<TextRun>?[] rows;

    public Screen(int width, int height)
    {
        Width = Math.Max(0, width);
        Height = Math.Max(0, height);
        rows = new List<TextRun>?[Height];
    }

    public int Width { get; }

    public int Height { get; }

    public int GridLeft { get; private set; }

    public int GridTop { get; private set; }

    public int GridWidth { get; private set; }

    public int GridHeight { get; private set; }

    public CellView[] Cells { get; private set; } = [];

    /// <summary>
    /// Places the grid: <paramref name="width"/> cells (twice as many columns) and <paramref name="height"/> rows from the given column and row.
    /// </summary>
    public void SetGrid(int left, int top, int width, int height)
    {
        GridLeft = left;
        GridTop = top;
        GridWidth = width;
        GridHeight = height;
        Cells = new CellView[width * height];
    }

    public ref CellView Cell(int x, int y) => ref Cells[y * GridWidth + x];

    public ref CellView Cell(Position position) => ref Cells[position.Y * GridWidth + position.X];

    /// <summary>
    /// Writes a text from the given column. Returns the column after the text.
    /// </summary>
    public int Text(int row, int column, string text, int foreground, int background = Palette.Background)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (row >= 0 && row < Height && column >= 0 && column < Width && text.Length > 0)
        {
            (rows[row] ??= []).Add(new TextRun(column, text, foreground, background));
        }

        return column + TextWidth.Of(text);
    }

    /// <summary>
    /// Writes a text in the middle of a row. Returns the column where it starts.
    /// </summary>
    public int Center(int row, string text, int foreground, int background = Palette.Background)
    {
        var column = Math.Max(0, (Width - TextWidth.Of(text)) / 2);
        Text(row, column, text, foreground, background);
        return column;
    }

    public IReadOnlyList<TextRun>? RunsAt(int row) => rows[row];
}
