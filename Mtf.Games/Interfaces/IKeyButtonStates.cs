namespace Mtf.Games.Interfaces;

/// <summary>
/// Optional capability of the button states of a host: the letter and digit keys of a keyboard.
/// The driving games use it for the indicators and to pick a vehicle by its number.
/// A host without a keyboard simply does not implement it, and the games stay playable with the arcade buttons.
/// </summary>
public interface IKeyButtonStates
{
    /// <summary>
    /// True while the key of the letter (A to Z, either case) or the digit (0 to 9) is down.
    /// </summary>
    bool IsKeyPressed(char key);
}
