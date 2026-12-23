using Mtf.Games.Interfaces;

namespace Driving.Maui.Game;

/// <summary>
/// The buttons of one game moment, by the names of the keys the page sends: Up, Down, Left, Right, Space, Enter,
/// Escape, or a letter or a digit in upper case. The set is a copy: it does not change while the game reads it.
/// </summary>
public sealed class MauiButtonStates(HashSet<string> keys) : IButtonStates, ISecondaryButtonStates, IKeyButtonStates
{
    public bool IsUpButtonPressed() => keys.Contains("Up");

    public bool IsDownButtonPressed() => keys.Contains("Down");

    public bool IsLeftButtonPressed() => keys.Contains("Left");

    public bool IsRightButtonPressed() => keys.Contains("Right");

    public bool IsCenterButtonPressed() => keys.Contains("Space");

    public bool IsSecondaryButtonPressed() => keys.Contains("Enter");

    public bool IsBackButtonPressed() => keys.Contains("Escape");

    public bool IsAnyButtonPressed() => keys.Count > 0;

    public bool IsKeyPressed(char key) => char.IsAsciiLetterOrDigit(key) && keys.Contains(char.ToUpperInvariant(key).ToString());
}
