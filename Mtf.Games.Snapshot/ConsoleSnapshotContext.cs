using Mtf.Drawing;
using Mtf.Drawing.Interfaces;
using Mtf.Games.Console;
using Mtf.Games.Interfaces;
using System.Drawing;
using System.Drawing.Imaging;

namespace Mtf.Games.Snapshot;

/// <summary>
/// A terminal of the given size that is not there: the game draws into the same pixels of half block characters as
/// in <see cref="ConsoleGameContext"/>, and the picture is painted into an image, a cell 8 x 16 pixels, the texts in
/// a monospaced font, as a terminal shows them.
/// </summary>
internal sealed class ConsoleSnapshotContext(int columns, int rows) : IGameContext, ITextMeasureContext
{
    private const int CellWidth = 8;
    private const int CellHeight = 16;

    private readonly ConsolePixels screen = new(columns, rows);

    public IReadOnlySet<string> Keys { get; set; } = new HashSet<string>();

    /// <summary>The color of the empty screen, black when not set, as in the terminal.</summary>
    public Color Background { get; init; } = Color.Black;

    public int ScreenWidth => screen.Width;

    public int ScreenHeight => screen.Height;

    public int HorizontalCenter => ScreenWidth / 2;

    public int VerticalCenter => ScreenHeight / 2;

    public void Clear()
    {
        screen.Background = Background.ToArgb() & 0xFFFFFF;
        screen.Clear();
    }

    public void Draw(IPrimitive primitive, Color color) => screen.Draw(primitive, color);

    public void Update()
    {
    }

    public void ShowOnMiddleOfScreen(string text, FontType fontType, int v2)
    {
        ArgumentNullException.ThrowIfNull(text);
        var color = Background.GetBrightness() > 0.5f ? Color.Black : Color.White;
        screen.DrawText(Math.Max(0, (screen.Columns - text.Length) / 2), ScreenHeight / 2 + v2 / 2, text, color.ToArgb());
    }

    // As in the terminal: a character is one pixel wide, a text row two pixels high, a line of text keeps four.
    public SizeF MeasureText(string text, FontType fontType)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new SizeF(text.Length, 4f);
    }

    public IButtonStates GetButtonStates() => new ScriptedButtons(Keys);

    public void Start(string destinationAppName)
    {
    }

    public void StopApplication()
    {
    }

    public void PlayGameOver()
    {
    }

    public void PlayYouWon()
    {
    }

    public void Finish()
    {
    }

    public void StartGame()
    {
    }

    public void Save(string path)
    {
        using var image = new Bitmap(screen.Columns * CellWidth, screen.Rows * CellHeight);
        using var graphics = Graphics.FromImage(image);
        using var font = new Font("Consolas", 12f, FontStyle.Regular, GraphicsUnit.Pixel);
        using var format = new StringFormat(StringFormat.GenericTypographic);
        graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        for (var row = 0; row < screen.Rows; row++)
        {
            for (var column = 0; column < screen.Columns; column++)
            {
                var (character, foreground, background) = screen.Cell(column, row);
                var x = column * CellWidth;
                var y = row * CellHeight;
                using var back = new SolidBrush(Rgb(background));
                graphics.FillRectangle(back, x, y, CellWidth, CellHeight);
                if (character == '▀')
                {
                    using var upper = new SolidBrush(Rgb(foreground));
                    graphics.FillRectangle(upper, x, y, CellWidth, CellHeight / 2);
                }
                else if (character != ' ')
                {
                    using var text = new SolidBrush(Rgb(foreground));
                    graphics.DrawString(character.ToString(), font, text, x, y + 1, format);
                }
            }
        }

        image.Save(path, ImageFormat.Png);
    }

    private static Color Rgb(int rgb) => Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
}
