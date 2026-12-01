using Mtf.Drawing;
using System.Drawing;

namespace Mtf.Games.Interfaces;

/// <summary>
/// Optional capability of a game context: the size a text takes on the screen.
/// It is the box the text is painted in, so a box that is placed in the middle puts the text in the middle:
/// a host that paints a text with some space before its first glyph includes that space at both ends of the box.
/// The menu uses it to center texts and stays with a rough estimate when the context does not implement it.
/// </summary>
public interface ITextMeasureContext
{
    SizeF MeasureText(string text, FontType fontType);
}
