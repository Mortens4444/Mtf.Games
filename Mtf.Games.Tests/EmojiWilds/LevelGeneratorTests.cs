using EmojiWilds.Console.Game;

namespace Mtf.Games.Tests.Wilds;

[TestFixture]
public class LevelGeneratorTests
{
    private static readonly (int Width, int Height)[] Sizes = [(20, 12), (36, 20), (40, 22)];

    [Test]
    public void Generate_BuildsPlayableMaps()
    {
        foreach (var (width, height) in Sizes)
        {
            for (var number = 1; number <= 10; number++)
            {
                for (var seed = 0; seed < 12; seed++)
                {
                    var level = LevelGenerator.Generate(width, height, number, new Random(seed));
                    var context = $"{width}x{height}, level {number}, seed {seed}";

                    Assert.Multiple(() =>
                    {
                        Assert.That(level.Width, Is.EqualTo(width), context);
                        Assert.That(level.Height, Is.EqualTo(height), context);
                        Assert.That(level.IsReachable(level.Start), Is.True, context);
                        Assert.That(level.IsReachable(level.Portal), Is.True, context);
                        Assert.That(level.Portal, Is.Not.EqualTo(level.Start), context);
                        Assert.That(level[level.Portal].Kind, Is.EqualTo(TileKind.Ground), context);
                        Assert.That(level.FoodGoal, Is.InRange(8, 20), context);
                        Assert.That(level.Items.Count(item => item.Type.IsFood), Is.GreaterThan(0), context);
                    });

                    foreach (var item in level.Items)
                    {
                        var inVault = level.VaultInterior.Contains(item.Position);
                        Assert.That(level.IsReachable(item.Position) || inVault, Is.True, $"{context}: {item.Type.Name}");
                        Assert.That(item.Position, Is.Not.EqualTo(level.Portal), context);
                    }

                    Assert.That(level.Items.Select(item => item.Position).Distinct().Count(), Is.EqualTo(level.Items.Count), context);

                    foreach (var animal in level.Animals)
                    {
                        var tile = level[animal.Position];
                        if (animal.Type.Behavior == Behavior.Swimmer)
                        {
                            Assert.That(tile.Kind, Is.EqualTo(TileKind.Water), context);
                        }
                        else
                        {
                            Assert.That(level.IsReachable(animal.Position), Is.True, $"{context}: {animal.Type.Name}");
                        }
                    }
                }
            }
        }
    }

    [Test]
    public void Generate_HidesTreasuresBehindALockedDoorAndPutsTheKeyOutside()
    {
        for (var seed = 0; seed < 30; seed++)
        {
            var level = LevelGenerator.Generate(36, 20, 1 + seed % 5, new Random(seed));
            var doors = level.Positions().Where(p => level[p].Kind == TileKind.LockedDoor).ToList();
            var key = level.Items.Single(item => item.Type.Kind == ItemKind.Key);

            Assert.Multiple(() =>
            {
                Assert.That(doors, Has.Count.EqualTo(1));
                Assert.That(level.VaultInterior, Has.Count.EqualTo(6));
                Assert.That(level.VaultInterior.All(p => !level.IsReachable(p)), Is.True);
                Assert.That(level.Items.Count(item => level.VaultInterior.Contains(item.Position)), Is.EqualTo(3));
                Assert.That(level.IsReachable(key.Position), Is.True);
            });
        }
    }

    [Test]
    public void Generate_PutsTheDragonOnTheMountains()
    {
        var mountains = LevelGenerator.Generate(36, 20, 5, new Random(3));
        var meadow = LevelGenerator.Generate(36, 20, 1, new Random(3));

        Assert.Multiple(() =>
        {
            Assert.That(mountains.Theme, Is.SameAs(Themes.Mountains));
            Assert.That(mountains.Animals.Count(animal => animal.Type == Animals.Dragon), Is.EqualTo(1));
            Assert.That(meadow.Animals.Any(animal => animal.Type == Animals.Dragon), Is.False);
            Assert.That(Themes.ForLevel(6), Is.SameAs(Themes.Meadow));
            Assert.That(Themes.RoundOf(6), Is.EqualTo(1));
        });
    }

    [Test]
    public void Generate_RejectsTooSmallMaps()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LevelGenerator.Generate(LevelGenerator.MinWidth - 1, 20, 1, new Random(1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => LevelGenerator.Generate(36, LevelGenerator.MinHeight - 1, 1, new Random(1)));
    }
}
