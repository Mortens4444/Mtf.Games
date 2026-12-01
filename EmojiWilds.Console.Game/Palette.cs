namespace EmojiWilds.Console.Game;

/// <summary>
/// The colors of the game as 0xRRGGBB values. The terminal gets them as 24 bit colors.
/// </summary>
internal static class Palette
{
    public const int Background = 0x0E1116;
    public const int Text = 0xE6E6E6;
    public const int Dim = 0x8B919C;
    public const int Gold = 0xFFD45A;
    public const int Red = 0xFF6464;
    public const int Green = 0x78DC78;
    public const int Cyan = 0x6CD4FF;
    public const int Panel = 0x1C2230;
    public const int Highlight = 0x2A3346;
    public const int PortalOpen = 0x7A4FD0;
    public const int PortalClosed = 0x34303C;
    public const int Lightning = 0xFFE066;
    public const int Lava = 0xC8320A;
    public const int Sky = 0x8EC9F0;
    public const int Arrow = 0xF5E6C8;

    public static int Shade(int rgb, double factor)
    {
        var red = Clamp(((rgb >> 16) & 0xFF) * factor);
        var green = Clamp(((rgb >> 8) & 0xFF) * factor);
        var blue = Clamp((rgb & 0xFF) * factor);
        return (red << 16) | (green << 8) | blue;
    }

    /// <summary>
    /// The color between <paramref name="from"/> (amount 0) and <paramref name="to"/> (amount 1).
    /// </summary>
    public static int Mix(int from, int to, double amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        var red = Clamp(((from >> 16) & 0xFF) * (1 - amount) + ((to >> 16) & 0xFF) * amount);
        var green = Clamp(((from >> 8) & 0xFF) * (1 - amount) + ((to >> 8) & 0xFF) * amount);
        var blue = Clamp((from & 0xFF) * (1 - amount) + (to & 0xFF) * amount);
        return (red << 16) | (green << 8) | blue;
    }

    private static int Clamp(double value) => (int)Math.Clamp(Math.Round(value), 0, 255);
}
