using Mtf.Drawing.Render;
using Mtf.Games.Driving;
using Mtf.Games.General;
using Mtf.Games.Rescue;
using Mtf.Games.Tests.Fakes;
using Mtf.Games.Town;

namespace Mtf.Games.Tests.General;

public sealed class MenuSettingsTests
{
    private static readonly MenuSetting Speed = new("Speed", "Test.Speed", [new("Slow", "slow"), new("Fast", "fast")]);

    [Test]
    public void ASettingReadsItsKeptChoiceOrItsDefault()
    {
        var context = new FakeGameContext();
        var traffic = new MenuSetting("Traffic", "Test.Traffic", [new("Light", "8"), new("Normal", "20")], 1);

        Assert.That(traffic.ValueIn(context), Is.EqualTo("20"));
        context.Settings["Test.Traffic"] = "8";
        Assert.That(traffic.ValueIn(context), Is.EqualTo("8"));
        context.Settings["Test.Traffic"] = "unknown";
        Assert.That(traffic.ValueIn(context), Is.EqualTo("20"));
    }

    [Test]
    public void TheSettingsPageChangesAndKeepsASetting()
    {
        var context = new FakeGameContext { MaxButtonStateReads = 10_000 };
        var menu = new MenuGameEngine(context, "TEST", game => new DrivingGameEngine(game, 1), []) { Settings = [Speed] };

        // New Game, Settings, Credits, Exit: two down and the center button open the page.
        Press(menu, context, new FakeButtonStates { Down = true });
        Press(menu, context, new FakeButtonStates { Center = true });
        Press(menu, context, new FakeButtonStates { Right = true });
        var changed = context.ReadSetting("Test.Speed");
        Press(menu, context, new FakeButtonStates { Right = true });

        Assert.Multiple(() =>
        {
            Assert.That(changed, Is.EqualTo("fast"));
            Assert.That(context.ReadSetting("Test.Speed"), Is.EqualTo("slow"));
        });
    }

    [Test]
    public void TheDrivingGameTakesItsSettings()
    {
        var context = new FakeGameContext();
        context.Settings["Driving.Traffic"] = "36";
        context.Settings["Driving.CarBody"] = nameof(TownCarModel.Coupe);
        context.Settings["Driving.CarColour"] = "2f6fb5";

        var game = new DrivingGameEngine(context, 2);

        Assert.Multiple(() =>
        {
            Assert.That(game.Traffic.Cars, Has.Count.GreaterThan(20));
            Assert.That(game.Car.Spec.Name, Is.EqualTo("Sports car"));
            Assert.That(game.CarColour.ToArgb() & 0xFFFFFF, Is.EqualTo(0x2f6fb5));
        });
    }

    [Test]
    public void TheRescueGameTakesItsSettings()
    {
        var context = new FakeGameContext();
        context.Settings["Rescue.Auto"] = "off";
        context.Settings["Rescue.Traffic"] = "6";
        context.Settings["Rescue.Town"] = nameof(TownLayout.Grid);

        var game = new RescueGameEngine(context, 2);
        var varied = new RescueGameEngine(new FakeGameContext(), 2);

        Assert.Multiple(() =>
        {
            Assert.That(game.Shift.Auto, Is.False);
            Assert.That(game.Shift.City.Town.Layout, Is.EqualTo(TownLayout.Grid));
            Assert.That(game.Shift.Traffic.Cars, Has.Count.LessThanOrEqualTo(6));
            Assert.That(varied.Shift.City.Town.Layout, Is.EqualTo(TownLayout.Varied), "the varied town without the setting");
        });
    }

    [Test]
    public void AHostWithAVolumeHasItOnTheSettingsPageOfEveryGame()
    {
        var context = new FakeSoundGameContext { MaxButtonStateReads = 10_000 };
        var menu = new MenuGameEngine(context, "TEST", game => new DrivingGameEngine(game, 1), []);

        // New Game, Settings, Credits, Exit: the game has no settings of its own, the page has the volume alone.
        Press(menu, context, new FakeButtonStates { Down = true });
        Press(menu, context, new FakeButtonStates { Center = true });
        context.Texts.Clear();
        context.Drawn.Clear();
        menu.GameMoment();
        var full = context.Drawn.OfType<TextPrimitive>().Select(text => text.Layout.Text).ToList();
        Press(menu, context, new FakeButtonStates { Left = true });
        var quieter = (context.ReadSetting(Mtf.Games.Audio.SoundLevel.Key), context.SoundVolume);
        Press(menu, context, new FakeButtonStates { Left = true });
        Press(menu, context, new FakeButtonStates { Left = true });
        Press(menu, context, new FakeButtonStates { Left = true });
        var off = (context.ReadSetting(Mtf.Games.Audio.SoundLevel.Key), context.SoundVolume);
        Press(menu, context, new FakeButtonStates { Left = true });

        Assert.Multiple(() =>
        {
            Assert.That(full, Does.Contain("Volume:  < 100% >"));
            Assert.That(quieter, Is.EqualTo(("75", 0.75f)));
            Assert.That(off, Is.EqualTo(("0", 0f)));
            Assert.That(context.SoundVolume, Is.EqualTo(1f), "round to full again");
            Assert.That(Mtf.Games.Audio.SoundLevel.Of(context), Is.EqualTo(1f));
            Assert.That(Mtf.Games.Audio.SoundLevel.Of(new FakeGameContext()), Is.EqualTo(1f), "full without a setting kept");
        });
    }

    [Test]
    public void TheVolumeComesAfterTheSettingsOfTheGame()
    {
        var context = new FakeSoundGameContext { MaxButtonStateReads = 10_000 };
        var menu = new MenuGameEngine(context, "TEST", game => new DrivingGameEngine(game, 1), []) { Settings = [Speed] };

        // The page: Speed, Volume, Back. Down to the volume, left makes it quieter; the game's setting stays.
        Press(menu, context, new FakeButtonStates { Down = true });
        Press(menu, context, new FakeButtonStates { Center = true });
        Press(menu, context, new FakeButtonStates { Down = true });
        Press(menu, context, new FakeButtonStates { Left = true });

        Assert.Multiple(() =>
        {
            Assert.That(context.SoundVolume, Is.EqualTo(0.75f));
            Assert.That(context.ReadSetting("Test.Speed"), Is.Null);
        });
    }

    // A press: the button down for a moment, then up for one.
    private static void Press(MenuGameEngine menu, FakeGameContext context, FakeButtonStates buttons)
    {
        context.ButtonStateQueue.Enqueue(buttons);
        menu.GameMoment();
        context.ButtonStateQueue.Enqueue(new FakeButtonStates());
        menu.GameMoment();
    }
}
