using System.Globalization;

namespace EmojiWilds.WinForms.Game;

/// <summary>
/// The place of the terminal cells in the window. The window shows a terminal of <see cref="ScreenRows"/> rows and at least
/// <see cref="MinColumns"/> columns, as large as it fits. A column is half as wide as a row is high, so a cell of the map is square.
/// </summary>
internal readonly record struct CellLayout(int Left, int Top, int ColumnWidth, int RowHeight, int Columns, int Rows)
{
    /// <summary>
    /// From 96 columns on the help page shows its items in two columns.
    /// </summary>
    public const int MinColumns = 96;

    /// <summary>
    /// The largest map (22 rows), the two status rows, the message row and a row of room above and below.
    /// </summary>
    public const int ScreenRows = 28;

    public static CellLayout For(Size client)
    {
        var columnWidth = Math.Max(1, Math.Min(client.Width / MinColumns, client.Height / (ScreenRows * 2)));
        var rowHeight = columnWidth * 2;
        var columns = Math.Max(MinColumns, client.Width / columnWidth);
        return new CellLayout(
            (client.Width - columns * columnWidth) / 2,
            (client.Height - ScreenRows * rowHeight) / 2,
            columnWidth,
            rowHeight,
            columns,
            ScreenRows);
    }
}

/// <summary>
/// Paints a <see cref="Screen"/> into a window as a terminal would show it: every text element in its own columns,
/// an emoji in two of them.
/// </summary>
internal sealed class ScreenPainter : IDisposable
{
    private const string TextFont = "Consolas";
    private const string EmojiFont = "Segoe UI Emoji";
    private const string FullBlock = "█";
    private const string LightShade = "░";

    private readonly Direct2DSurface surface = new();

    public void Paint(nint deviceContext, Rectangle bounds, Screen screen, CellLayout layout)
    {
        ArgumentNullException.ThrowIfNull(screen);

        surface.Begin(deviceContext, bounds);
        try
        {
            surface.Clear(Palette.Background);
            for (var row = 0; row < screen.Height; row++)
            {
                var runs = screen.RunsAt(row);
                if (runs == null)
                {
                    continue;
                }

                foreach (var run in runs)
                {
                    PaintRun(layout, row, run);
                }
            }

            PaintGrid(screen, layout);
        }
        finally
        {
            surface.End();
        }
    }

    public void Dispose() => surface.Dispose();

    private void PaintRun(CellLayout layout, int row, TextRun run)
    {
        var width = Math.Min(TextWidth.Of(run.Text), layout.Columns - run.Column);
        if (width <= 0)
        {
            return;
        }

        surface.Fill(X(layout, run.Column), Y(layout, row), width * layout.ColumnWidth, layout.RowHeight, run.Background);
        PaintText(layout, row, run.Column, layout.Columns, run.Text, run.Foreground, run.Background);
    }

    private void PaintGrid(Screen screen, CellLayout layout)
    {
        for (var y = 0; y < screen.GridHeight; y++)
        {
            var row = screen.GridTop + y;
            for (var x = 0; x < screen.GridWidth; x++)
            {
                var column = screen.GridLeft + x * 2;
                if (column + 2 > layout.Columns)
                {
                    break;
                }

                var cell = screen.Cell(x, y);
                surface.Fill(X(layout, column), Y(layout, row), layout.ColumnWidth * 2, layout.RowHeight, cell.Background);
                PaintText(layout, row, column, column + 2, cell.Glyph ?? Glyphs.Empty, cell.Foreground, cell.Background);
            }
        }
    }

    /// <summary>
    /// Paints the text elements from <paramref name="column"/> until <paramref name="end"/>, the background is painted already.
    /// </summary>
    private void PaintText(CellLayout layout, int row, int column, int end, string text, int foreground, int background)
    {
        var y = Y(layout, row);
        var elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext())
        {
            var element = elements.GetTextElement();
            var width = TextWidth.OfElement(element);
            if (column + width > end)
            {
                break;
            }

            var x = X(layout, column);
            column += width;
            if (width == 0 || string.IsNullOrWhiteSpace(element))
            {
                continue;
            }

            if (width == 2)
            {
                surface.Picture(element, EmojiFont, layout.RowHeight * 0.9f, x, y, layout.ColumnWidth * 2, layout.RowHeight);
            }
            else if (element == FullBlock)
            {
                // The bars of the status line are whole cells, as in a terminal.
                surface.Fill(x, y, layout.ColumnWidth, layout.RowHeight, foreground);
            }
            else if (element == LightShade)
            {
                surface.Fill(x, y, layout.ColumnWidth, layout.RowHeight, Palette.Mix(background, foreground, 0.3));
            }
            else
            {
                surface.Text(element, TextFont, layout.RowHeight * 0.8f, x, y, layout.ColumnWidth, layout.RowHeight, foreground);
            }
        }
    }

    private static int X(CellLayout layout, int column) => layout.Left + column * layout.ColumnWidth;

    private static int Y(CellLayout layout, int row) => layout.Top + row * layout.RowHeight;
}
