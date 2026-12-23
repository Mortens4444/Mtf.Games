using Mtf.Games.Town;

namespace Mtf.Games.Interfaces;

/// <summary>
/// Optional capability of a host: it shows the town of the town games itself, in three dimensions, with models of its
/// own. The games then do not draw the town and its vehicles on the canvas. They tell the host what is in the town:
/// once what stands still, then in every moment what moves. On the canvas they draw only what lies over the picture:
/// the status lines, the banners and the small map. A frame in which no moment was shown (the menu, another game) has
/// no town to show.
/// </summary>
public interface ISceneContext
{
    /// <summary>The town of a game that starts: its ground, buildings, trees, signs and traffic lights.</summary>
    void ShowScenery(TownScenery scenery);

    /// <summary>A moment of the game in the town shown last: its vehicles, its people, its lights.</summary>
    void ShowMoment(TownMoment moment);
}
