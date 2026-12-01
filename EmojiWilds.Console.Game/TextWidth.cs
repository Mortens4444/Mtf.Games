using System.Globalization;
using System.Text;

namespace EmojiWilds.Console.Game;

/// <summary>
/// The number of terminal columns a text takes. A user-perceived character (a grapheme cluster, for example an emoji
/// joined of several code points) is two columns wide when it is an emoji or a wide East Asian character, and one otherwise.
/// It is an estimate: the terminal decides at last, so the screen writer positions the cursor again after every wide character.
/// </summary>
internal static class TextWidth
{
    private const char VariationSelector16 = '️';

    public static int Of(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var width = 0;
        var elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext())
        {
            width += OfElement(elements.GetTextElement());
        }

        return width;
    }

    public static int OfElement(string element)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (element.Length == 0)
        {
            return 0;
        }

        if (element.Contains(VariationSelector16, StringComparison.Ordinal))
        {
            return 2;
        }

        var value = Rune.GetRuneAt(element, 0).Value;
        if (Rune.GetUnicodeCategory(Rune.GetRuneAt(element, 0)) is UnicodeCategory.NonSpacingMark or UnicodeCategory.Format or UnicodeCategory.Control)
        {
            return 0;
        }

        return IsWide(value) ? 2 : 1;
    }

    private static bool IsWide(int value) =>
        value >= 0x1F000 ||
        value is 0x231A or 0x231B or (>= 0x23E9 and <= 0x23EC) or 0x23F0 or 0x23F3 or 0x25FD or 0x25FE ||
        value is 0x2614 or 0x2615 or (>= 0x2648 and <= 0x2653) or 0x267F or 0x2693 or 0x26A1 or 0x26AA or 0x26AB ||
        value is 0x26BD or 0x26BE or 0x26C4 or 0x26C5 or 0x26CE or 0x26D4 or 0x26EA or 0x26F2 or 0x26F3 or 0x26F5 ||
        value is 0x26FA or 0x26FD or 0x2705 or 0x270A or 0x270B or 0x2728 or 0x274C or 0x274E ||
        value is (>= 0x2753 and <= 0x2755) or 0x2757 or (>= 0x2795 and <= 0x2797) or 0x27B0 or 0x27BF ||
        value is 0x2B1B or 0x2B1C or 0x2B50 or 0x2B55 ||
        value is (>= 0x1100 and <= 0x115F) or (>= 0x2E80 and <= 0xA4CF) or (>= 0xAC00 and <= 0xD7A3) ||
        value is (>= 0xF900 and <= 0xFAFF) or (>= 0xFE30 and <= 0xFE4F) or (>= 0xFF00 and <= 0xFF60) or (>= 0xFFE0 and <= 0xFFE6);
}
