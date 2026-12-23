using Mtf.Games.Arkanoid;
using Mtf.Games.Interfaces;

namespace Arkanoid.Console.Game;

/// <summary>
/// Arkanoid with the status line of a terminal: a text row takes two pixels, the separator line goes below it.
/// </summary>
internal sealed class ConsoleArkanoidGameEngine(IGameContext? context, Random? randomSource = null) : ArkanoidGameEngine(context, randomSource)
{
    protected override int HudHeight => 4;
}
