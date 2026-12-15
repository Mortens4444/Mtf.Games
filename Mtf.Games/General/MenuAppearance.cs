using System.Drawing;
using Mtf.Games.Interfaces;

namespace Mtf.Games.General;

/// <summary>Presentation only; menu layout, input and game state are managed by <see cref="MenuGameEngine"/>.</summary>
public sealed record MenuAppearance(
    Color BackdropTop, Color BackdropBottom, Color Title, Color TitleShadow,
    Color Item, Color Selected, Color SelectedText, Color Hint,
    Color? SelectionAccent = null, Action<IGameContext>? Backdrop = null)
{
    public static MenuAppearance Default { get; } = new(
        Color.FromArgb(12, 16, 40), Color.FromArgb(75, 50, 115),
        Color.FromArgb(255, 205, 60), Color.FromArgb(10, 10, 25),
        Color.FromArgb(225, 230, 245), Color.FromArgb(255, 205, 60),
        Color.FromArgb(25, 30, 48), Color.FromArgb(140, 150, 185));
}
