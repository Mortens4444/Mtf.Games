using Mtf.Drawing.Render;
using Mtf.Games.Driving;
using Mtf.Games.General;
using Mtf.Games.Rescue;
using Mtf.Games.Tests.Fakes;
using Mtf.Games.Town;
using System.Drawing;

namespace Mtf.Games.Tests.Town;

/// <summary>The small map of the town games: in the bottom right corner, or at the top for a host with touch buttons.</summary>
public sealed class MapCornerTests
{
    private static readonly Color MapBox = Color.FromArgb(185, 18, 26, 34);

    // The top of the small map's box in the last moment.
    private static float MapTop(FakeGameContext context) =>
        context.DrawnColors.Last(drawn => drawn.Color == MapBox && drawn.Primitive is RectanglePrimitive).Primitive is RectanglePrimitive box ? box.Rect.Y : float.NaN;

    [TestCase(false)]
    [TestCase(true)]
    public void TheMapOfTheDrivingGameIsWhereTheHostWantsIt(bool top)
    {
        var context = new FakeGameContext { ScreenWidth = 800, ScreenHeight = 600 };
        var game = new DrivingGameEngine(context, 2, 0, TownLayout.Varied) { RealTime = false, MapAtTop = top };

        game.GameMoment();

        Assert.That(MapTop(context), top ? Is.LessThan(context.ScreenHeight / 4f) : Is.GreaterThan(context.ScreenHeight / 2f));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void TheMapOfTheRescueGameIsWhereTheHostWantsIt(bool top)
    {
        var context = new FakeGameContext { ScreenWidth = 800, ScreenHeight = 600 };
        var game = new RescueGameEngine(context, 2, TownLayout.Varied) { RealTime = false, MapAtTop = top };

        game.GameMoment();

        Assert.That(MapTop(context), top ? Is.LessThan(context.ScreenHeight / 4f) : Is.GreaterThan(context.ScreenHeight / 2f));
    }

    [Test]
    public void AtTheTopTheMapLiesBelowTheStatusLines()
    {
        var context = new FakeSceneGameContext { ScreenWidth = 900, ScreenHeight = 400 };
        var game = new DrivingGameEngine(context, 2, 0, TownLayout.Varied) { RealTime = false, MapAtTop = true };

        game.GameMoment();

        // The status band is the first box drawn over the whole width from the top.
        var band = context.DrawnColors.Select(drawn => drawn.Primitive).OfType<RectanglePrimitive>().First(box => box.Rect.Y == 0f && box.Rect.Width >= context.ScreenWidth - 1);
        Assert.That(MapTop(context), Is.GreaterThanOrEqualTo(band.Rect.Height));
    }
}
