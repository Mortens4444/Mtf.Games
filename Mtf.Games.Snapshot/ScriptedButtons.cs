using Mtf.Games.Interfaces;

namespace Mtf.Games.Snapshot;

/// <summary>
/// The buttons of a game moment from the command line: the arrows, space, enter and escape by their names,
/// the letter and digit keys by themselves.
/// </summary>
internal sealed class ScriptedButtons(IReadOnlySet<string> keys) : IButtonStates, ISecondaryButtonStates, IKeyButtonStates
{
    public bool IsUpButtonPressed() => keys.Contains("up");

    public bool IsDownButtonPressed() => keys.Contains("down");

    public bool IsLeftButtonPressed() => keys.Contains("left");

    public bool IsRightButtonPressed() => keys.Contains("right");

    public bool IsCenterButtonPressed() => keys.Contains("space");

    public bool IsSecondaryButtonPressed() => keys.Contains("enter");

    public bool IsBackButtonPressed() => keys.Contains("escape");

    public bool IsAnyButtonPressed() => keys.Count > 0;

    public bool IsKeyPressed(char key) => keys.Contains(char.ToLowerInvariant(key).ToString());
}
