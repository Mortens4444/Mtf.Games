using Mtf.Games.AlienAttack;
using Mtf.Games.Interfaces;

namespace AlienAttack.Console.Game;

/// <summary>
/// Alien Attack with the status line of a terminal: a text row takes two pixels, the separator line goes below it.
/// </summary>
internal sealed class ConsoleAlienAttackGameEngine(IGameContext? context, Random? randomSource = null) : AlienAttackGameEngine(context, randomSource)
{
    protected override int HudHeight => 4;
}
