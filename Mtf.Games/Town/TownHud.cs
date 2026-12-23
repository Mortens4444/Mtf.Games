using Mtf.Drawing;
using Mtf.Games.General.Arcade;
using Mtf.Games.Interfaces;
using System.Drawing;

namespace Mtf.Games.Town;

/// <summary>
/// Text helpers of the town games' status lines: the height of a line and the width of a text in the host's font
/// (measured when the host can, estimated otherwise), and a speed limit sign.
/// </summary>
public sealed class TownHud(ICanvas canvas)
{
    private readonly ICanvas canvas = canvas ?? throw new ArgumentNullException(nameof(canvas));

    /// <summary>
    /// The height of a status line. A terminal measures a line four pixels high, to give a menu room round it; a status
    /// line there takes one text row, two pixels.
    /// </summary>
    public float LineHeight
    {
        get
        {
            var height = canvas is ITextMeasureContext measure ? measure.MeasureText("Ag", FontType.Normal).Height : MathF.Max(8f, canvas.ScreenHeight / 24f);
            return height <= 4f ? 2f : height;
        }
    }

    /// <summary>A screen too small for the small map and the drawn signs: a terminal of few cells.</summary>
    public bool Small => MathF.Min(canvas.ScreenWidth, canvas.ScreenHeight) < 150f;

    public float WidthOf(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return canvas is ITextMeasureContext measure
            ? measure.MeasureText(text, FontType.Normal).Width
            : text.Length * LineHeight * 0.55f;
    }

    /// <summary>A text; a text too long for the screen is cut at its end.</summary>
    public void Text(float x, float y, string text, Color colour)
    {
        ArgumentNullException.ThrowIfNull(text);
        var room = canvas.ScreenWidth - x;
        while (text.Length > 3 && WidthOf(text) > room)
        {
            text = text[..^4] + "…";
        }

        canvas.DrawLabel(x, y, text, FontType.Normal, colour);
    }

    /// <summary>A text in the middle of the screen at a height, on a dark box.</summary>
    public void Banner(float y, string text, Color colour)
    {
        ArgumentNullException.ThrowIfNull(text);
        var width = MathF.Min(canvas.ScreenWidth, WidthOf(text));
        var x = MathF.Max(0f, (canvas.ScreenWidth - width) / 2f);
        canvas.DrawBox(x - LineHeight * 0.3f, y - LineHeight * 0.1f, width + LineHeight * 0.6f, LineHeight * 1.2f, true, Color.FromArgb(190, 20, 24, 30));
        Text(x, y, text, colour);
    }

    /// <summary>A round speed limit sign, its middle and radius in pixels.</summary>
    public void LimitSign(float x, float y, float radius, int limit)
    {
        // Three digits need a wider sign.
        radius *= limit >= 100 ? 1.2f : 1f;
        canvas.DrawDisc(x, y, radius, true, TownMap.Hex(0xc62828));
        canvas.DrawDisc(x, y, radius * 0.74f, true, Color.White);
        var text = limit.ToString(System.Globalization.CultureInfo.InvariantCulture);
        canvas.DrawLabel(x - WidthOf(text) / 2f, y - LineHeight / 2f, text, FontType.Normal, Color.Black);
    }
}
