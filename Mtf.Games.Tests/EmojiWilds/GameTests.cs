using EmojiWilds.Console.Game;

namespace Mtf.Games.Tests.Wilds;

[TestFixture]
public class GameTests
{
    private const int Width = 36;
    private const int Height = 20;

    private static readonly GameCommand[] Commands =
    [
        GameCommand.Up, GameCommand.Down, GameCommand.Left, GameCommand.Right,
        GameCommand.Up, GameCommand.Down, GameCommand.Left, GameCommand.Right,
        GameCommand.Shoot, GameCommand.Fire, GameCommand.None
    ];

    private static Game CreateQuietGame(int seed = 1, int heroIndex = 0)
    {
        var game = new Game(Heroes.All[heroIndex], Width, Height, new Random(seed));
        game.Level.Animals.Clear();
        game.Level.Hazards.Clear();
        return game;
    }

    /// <summary>
    /// Puts the player next to <paramref name="target"/> and returns the command that steps onto it.
    /// </summary>
    private static GameCommand StandNextTo(Game game, Position target)
    {
        foreach (var (command, dx, dy) in new[] { (GameCommand.Right, -1, 0), (GameCommand.Left, 1, 0), (GameCommand.Down, 0, -1), (GameCommand.Up, 0, 1) })
        {
            var from = target.Offset(dx, dy);
            if (game.Level.Contains(from) && game.Level[from].IsLand && game.Level.AnimalAt(from) == null)
            {
                game.Player = from;
                return command;
            }
        }

        Assert.Fail($"No land next to {target}.");
        return GameCommand.None;
    }

    private static Position FreeLandWithFreeNeighbors(Game game) =>
        game.Level.Positions().First(p =>
            p.X > 0 && p.X < game.Level.Width - 1 && game.Level.IsFree(p) &&
            game.Level.IsFree(p.Offset(-1, 0)) && game.Level.IsFree(p.Offset(1, 0)));

    [Test]
    public void RandomPlay_KeepsTheGameConsistent()
    {
        for (var seed = 0; seed < 10; seed++)
        {
            for (var heroIndex = 0; heroIndex < Heroes.All.Length; heroIndex++)
            {
                var random = new Random(seed * 31 + heroIndex);
                var game = new Game(Heroes.All[heroIndex], Width, Height, new Random(seed));
                for (var tick = 0; tick < 2500 && !game.IsOver; tick++)
                {
                    game.Update(Commands[random.Next(Commands.Length)]);
                    if (game.LevelComplete)
                    {
                        game.NextLevel(Width, Height);
                    }

                    var tile = game.Level[game.Player];
                    Assert.Multiple(() =>
                    {
                        Assert.That(game.Level.Contains(game.Player), Is.True);
                        Assert.That(tile.IsLand || (tile.Kind == TileKind.Water && game.CanSwim), Is.True, $"seed {seed}, hero {heroIndex}, tick {tick}: {tile.Kind}");
                        Assert.That(game.Hearts, Is.InRange(0, game.MaxHearts));
                        Assert.That(game.Energy, Is.InRange(0, Game.MaxEnergy));
                        Assert.That(game.Arrows, Is.InRange(0, game.ArrowCapacity));
                        Assert.That(game.FireCharges, Is.InRange(0, game.FireCapacity));
                        Assert.That(game.Level.Animals.All(animal => !animal.IsDead), Is.True);
                        Assert.That(game.Level.Animals.Select(animal => animal.Position).Distinct().Count(), Is.EqualTo(game.Level.Animals.Count));
                    });
                }
            }
        }
    }

    [Test]
    public void EatingTheLastFood_OpensThePortal_AndThePortalCompletesTheLevel()
    {
        var game = CreateQuietGame();
        var food = FreeLandWithFreeNeighbors(game);
        game.FoodEaten = game.Level.FoodGoal - 1;
        game.Level.Items.Add(new Item(Items.RedApple, food));
        var step = StandNextTo(game, food);

        game.Update(step);

        Assert.Multiple(() =>
        {
            Assert.That(game.Player, Is.EqualTo(food));
            Assert.That(game.FoodEaten, Is.EqualTo(game.Level.FoodGoal));
            Assert.That(game.PortalIsOpen, Is.True);
        });

        var scoreBefore = game.Score;
        game.Update(StandNextTo(game, game.Level.Portal));

        Assert.Multiple(() =>
        {
            Assert.That(game.LevelComplete, Is.True);
            Assert.That(game.LevelBonus, Is.GreaterThan(0));
            Assert.That(game.Score, Is.EqualTo(scoreBefore + game.LevelBonus));
        });

        game.NextLevel(Width, Height);

        Assert.Multiple(() =>
        {
            Assert.That(game.Level.Number, Is.EqualTo(2));
            Assert.That(game.LevelComplete, Is.False);
            Assert.That(game.FoodEaten, Is.Zero);
            Assert.That(game.Player, Is.EqualTo(game.Level.Start));
        });
    }

    [Test]
    public void ClosedPortal_DoesNotCompleteTheLevel()
    {
        var game = CreateQuietGame();

        game.Update(StandNextTo(game, game.Level.Portal));

        Assert.Multiple(() =>
        {
            Assert.That(game.LevelComplete, Is.False);
            Assert.That(game.Message, Does.Contain("more food"));
        });
    }

    [Test]
    public void Dragon_KeepsThePortalShutUntilItIsBeaten()
    {
        var game = new Game(Heroes.All[0], Width, Height, new Random(2));
        for (var i = 1; i < 5; i++)
        {
            game.NextLevel(Width, Height);
        }

        game.FoodEaten = game.Level.FoodGoal;
        var dragon = game.Boss;

        Assert.That(dragon, Is.Not.Null);
        Assert.That(game.PortalIsOpen, Is.False);

        dragon!.Hp = 0;

        Assert.That(game.PortalIsOpen, Is.True);
    }

    [Test]
    public void Key_OpensTheVault()
    {
        var game = CreateQuietGame(seed: 4);
        var door = game.Level.Positions().Single(p => game.Level[p].Kind == TileKind.LockedDoor);
        game.Keys = 1;

        game.Update(StandNextTo(game, door));

        Assert.Multiple(() =>
        {
            Assert.That(game.Level[door].Kind, Is.EqualTo(TileKind.OpenDoor));
            Assert.That(game.Keys, Is.Zero);
            Assert.That(game.Level.VaultInterior.All(game.Level.IsReachable), Is.True);
        });
    }

    [Test]
    public void LockedDoor_StopsThePlayerWithoutAKey()
    {
        var game = CreateQuietGame(seed: 4);
        var door = game.Level.Positions().Single(p => game.Level[p].Kind == TileKind.LockedDoor);
        var step = StandNextTo(game, door);
        var before = game.Player;

        game.Update(step);

        Assert.Multiple(() =>
        {
            Assert.That(game.Player, Is.EqualTo(before));
            Assert.That(game.Level[door].Kind, Is.EqualTo(TileKind.LockedDoor));
        });
    }

    [Test]
    public void Drink_ReversesTheControls()
    {
        var game = CreateQuietGame();
        var start = FreeLandWithFreeNeighbors(game);
        game.Player = start;
        game.Dizzy = 20;

        game.Update(GameCommand.Right);

        Assert.That(game.Player, Is.EqualTo(start.Offset(-1, 0)));
    }

    [Test]
    public void Weapon_BeatsAHunter_AndBarePawsGetBitten()
    {
        var game = CreateQuietGame();
        var snakeCell = FreeLandWithFreeNeighbors(game);
        var snake = new Animal(Animals.Snake, snakeCell) { MoveTimer = 100 };
        game.Level.Animals.Add(snake);
        var step = StandNextTo(game, snakeCell);
        game.Invulnerable = 0;

        game.Update(step);

        Assert.That(game.Hearts, Is.EqualTo(game.MaxHearts - 1));

        game.Weapon = Weapon.Knife;
        var score = game.Score;
        game.Update(step);

        Assert.Multiple(() =>
        {
            Assert.That(game.Level.Animals, Does.Not.Contain(snake));
            Assert.That(game.Score, Is.EqualTo(score + Animals.Snake.Points));
        });
    }

    [Test]
    public void Arrow_FliesAndHitsAHunter()
    {
        var game = CreateQuietGame();
        var row = game.Level.Positions().First(p =>
            Enumerable.Range(0, 5).All(dx => game.Level.Contains(p.Offset(dx, 0)) && game.Level.IsFree(p.Offset(dx, 0))));
        game.Player = row;
        game.Level.Animals.Add(new Animal(Animals.Snake, row.Offset(4, 0)) { MoveTimer = 100 });
        game.Arrows = 1;

        // A level starts with the player facing to the right; an arrow flies two cells a moment.
        game.Update(GameCommand.Shoot);
        game.Update(GameCommand.None);
        game.Update(GameCommand.None);

        Assert.Multiple(() =>
        {
            Assert.That(game.Arrows, Is.Zero);
            Assert.That(game.Level.Animals, Is.Empty);
        });
    }

    [Test]
    public void Phoenix_GivesASecondLife()
    {
        var game = CreateQuietGame();
        game.ExtraLives = 1;
        game.Hearts = 1;
        game.Invulnerable = 0;
        var cell = FreeLandWithFreeNeighbors(game);
        game.Level.Items.Add(new Item(Items.PoisonMushroom, cell));

        game.Update(StandNextTo(game, cell));

        Assert.Multiple(() =>
        {
            Assert.That(game.IsOver, Is.False);
            Assert.That(game.ExtraLives, Is.Zero);
            Assert.That(game.Hearts, Is.EqualTo(game.MaxHearts));
        });
    }

    [Test]
    public void LosingTheLastHeart_EndsTheGame()
    {
        var game = CreateQuietGame();
        game.Hearts = 1;
        game.Invulnerable = 0;
        var cell = FreeLandWithFreeNeighbors(game);
        game.Level.Items.Add(new Item(Items.PoisonMushroom, cell));

        game.Update(StandNextTo(game, cell));
        game.Update(GameCommand.Left);

        Assert.Multiple(() =>
        {
            Assert.That(game.IsOver, Is.True);
            Assert.That(game.Hearts, Is.Zero);
        });
    }

    [Test]
    public void Water_StopsTheWalker_ButNotThePenguin()
    {
        foreach (var heroIndex in new[] { 0, 2 })
        {
            var game = CreateQuietGame(seed: 1, heroIndex);
            var shore = game.Level.Positions().Where(p =>
                game.Level[p].Kind == TileKind.Water &&
                Directions.All.Any(d => game.Level.Contains(p.Step(d)) && game.Level[p.Step(d)].IsLand)).ToList();
            if (shore.Count == 0)
            {
                Assert.Ignore("The map has no water.");
            }

            var water = shore[0];
            game.Update(StandNextTo(game, water));

            Assert.That(game.Player == water, Is.EqualTo(game.Hero.Perk == Perk.Swimmer), game.Hero.Name);
        }
    }
}
