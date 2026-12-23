using Mtf.Games.F1;
using Mtf.Games.Interfaces;

namespace F1.Console.Game;

/// <summary>
/// The race on a terminal: a text row shows two pixels one over the other, so the screen has few pixel rows.
/// The road is drawn on every one of them.
/// </summary>
internal sealed class ConsoleF1GameEngine(IGameContext? context) : F1GameEngine(context, F1CameraMode.Chase)
{
    protected override float RowStepPixels => 1f;
}
