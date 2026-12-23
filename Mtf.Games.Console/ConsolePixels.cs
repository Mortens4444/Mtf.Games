using Mtf.Drawing;
using Mtf.Drawing.Interfaces;
using Mtf.Drawing.Render;
using System.Drawing;

namespace Mtf.Games.Console;

/// <summary>
/// The picture of a terminal of true colors: every character cell shows two pixels one over the other, the upper half
/// block character painted with the color of the upper pixel on the color of the lower one, so the pixels are square
/// and the screen is twice as high as the number of the text rows. A text goes into the cells, one character for a
/// pixel column. <see cref="ConsoleGameContext"/> writes it to the terminal; the snapshot tool paints it into an image.
/// </summary>
public sealed class ConsolePixels
{
    private const char UpperHalf = '▀';

    private readonly int columns;
    private readonly int rows;
    private readonly int[] pixels;
    private readonly (char Character, int Color)[] glyphs;

    public ConsolePixels(int columns, int rows)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columns);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);
        this.columns = columns;
        this.rows = rows;
        pixels = new int[columns * rows * 2];
        glyphs = new (char, int)[columns * rows];
    }

    public int Columns => columns;

    public int Rows => rows;

    /// <summary>The width in pixels: a pixel for a character column.</summary>
    public int Width => columns;

    /// <summary>The height in pixels: two pixels for a text row.</summary>
    public int Height => rows * 2;

    /// <summary>The RGB of the empty screen.</summary>
    public int Background { get; set; }

    /// <summary>Empties the screen: its background everywhere, no text.</summary>
    public void Clear()
    {
        Array.Fill(pixels, Background);
        Array.Clear(glyphs);
    }

    public void Draw(IPrimitive primitive, Color color)
    {
        ArgumentNullException.ThrowIfNull(primitive);
        var rgb = color.ToArgb();
        switch (primitive)
        {
            case RectanglePrimitive rectangle:
                DrawRectangle(rectangle, rgb);
                break;
            case LinePrimitive line:
                DrawLine((int)MathF.Round(line.Line.A.X), (int)MathF.Round(line.Line.A.Y), (int)MathF.Round(line.Line.B.X), (int)MathF.Round(line.Line.B.Y), rgb);
                break;
            case CirclePrimitive circle:
                DrawCircle((int)MathF.Round((float)circle.Circle.Center.X), (int)MathF.Round((float)circle.Circle.Center.Y), (int)MathF.Round(circle.Circle.Radius), circle.Fill, rgb);
                break;
            case PointPrimitive point:
                SetPixel((int)point.ShapeData.Point.X, (int)point.ShapeData.Point.Y, rgb);
                break;
            case TextPrimitive text:
                WriteText((int)MathF.Round((float)text.Layout.Position.X), (int)MathF.Round((float)text.Layout.Position.Y), text.Layout.Text, rgb);
                break;
        }
    }

    /// <summary>
    /// The character of a cell and its two colors: the upper half block over the lower pixel, a space on one color, or a
    /// character of a text in its color over the upper pixel.
    /// </summary>
    public (char Character, int Foreground, int Background) Cell(int column, int row)
    {
        var upper = pixels[row * 2 * columns + column];
        var lower = pixels[(row * 2 + 1) * columns + column];
        var glyph = glyphs[row * columns + column];
        if (glyph.Character != 0)
        {
            return (glyph.Character, glyph.Color, upper);
        }

        return upper == lower ? (' ', 0, upper) : (UpperHalf, upper, lower);
    }

    // The empty screen has the background color: the pixel color has the alpha of its own, and a half transparent color blends into what is there.
    private void SetPixel(int x, int y, int argb)
    {
        if (x < 0 || y < 0 || x >= columns || y >= rows * 2)
        {
            return;
        }

        var alpha = (argb >> 24) & 0xFF;
        var index = y * columns + x;
        if (alpha < 255)
        {
            var old = pixels[index];
            var red = (((argb >> 16) & 0xFF) * alpha + ((old >> 16) & 0xFF) * (255 - alpha)) / 255;
            var green = (((argb >> 8) & 0xFF) * alpha + ((old >> 8) & 0xFF) * (255 - alpha)) / 255;
            var blue = ((argb & 0xFF) * alpha + (old & 0xFF) * (255 - alpha)) / 255;
            pixels[index] = (red << 16) | (green << 8) | blue;
        }
        else
        {
            pixels[index] = argb & 0xFFFFFF;
        }
    }

    private void DrawRectangle(RectanglePrimitive rectangle, int argb)
    {
        var left = (int)MathF.Round(rectangle.Rect.X);
        var top = (int)MathF.Round(rectangle.Rect.Y);
        var right = left + Math.Max(1, (int)MathF.Round(rectangle.Rect.Width)) - 1;
        var bottom = top + Math.Max(1, (int)MathF.Round(rectangle.Rect.Height)) - 1;
        for (var y = Math.Max(0, top); y <= Math.Min(rows * 2 - 1, bottom); y++)
        {
            for (var x = Math.Max(0, left); x <= Math.Min(columns - 1, right); x++)
            {
                if (rectangle.Fill || x == left || x == right || y == top || y == bottom)
                {
                    SetPixel(x, y, argb);
                }
            }
        }
    }

    private void DrawLine(int x1, int y1, int x2, int y2, int argb)
    {
        var dx = Math.Abs(x2 - x1);
        var dy = -Math.Abs(y2 - y1);
        var stepX = x1 < x2 ? 1 : -1;
        var stepY = y1 < y2 ? 1 : -1;
        var error = dx + dy;
        while (true)
        {
            SetPixel(x1, y1, argb);
            if (x1 == x2 && y1 == y2)
            {
                return;
            }

            var doubled = 2 * error;
            if (doubled >= dy)
            {
                error += dy;
                x1 += stepX;
            }

            if (doubled <= dx)
            {
                error += dx;
                y1 += stepY;
            }
        }
    }

    private void DrawCircle(int centerX, int centerY, int radius, bool fill, int argb)
    {
        for (var y = -radius; y <= radius; y++)
        {
            for (var x = -radius; x <= radius; x++)
            {
                var distance = Math.Sqrt(x * x + y * y);
                if (fill ? distance <= radius + 0.25 : Math.Abs(distance - radius) < 0.7)
                {
                    SetPixel(centerX + x, centerY + y, argb);
                }
            }
        }
    }

    // The text goes into the cells: the pixel row y is in the text row (y + 1) / 2, so a text of a menu line is centered in its four pixel rows.
    public void DrawText(int x, int y, string text, int argb)
    {
        ArgumentNullException.ThrowIfNull(text);
        WriteText(x, y, text, argb);
    }

    private void WriteText(int x, int y, string text, int argb)
    {
        var row = (y + 1) / 2;
        if (row < 0 || row >= rows)
        {
            return;
        }

        for (var i = 0; i < text.Length; i++)
        {
            var column = x + i;
            if (column >= 0 && column < columns && text[i] != ' ')
            {
                glyphs[row * columns + column] = (text[i], argb & 0xFFFFFF);
            }
        }
    }
}
