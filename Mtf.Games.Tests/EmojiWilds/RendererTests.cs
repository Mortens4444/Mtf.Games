using EmojiWilds.Console.Game;
using System.Reflection;

namespace Mtf.Games.Tests.Wilds;

[TestFixture]
public class RendererTests
{
    [Test]
    public void EveryGlyph_IsTwoColumnsWide()
    {
        var glyphs = typeof(Glyphs).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (field.Name, Value: (string)field.GetRawConstantValue()!))
            .ToList();

        Assert.That(glyphs, Has.Count.GreaterThan(130));
        foreach (var (name, value) in glyphs)
        {
            Assert.That(TextWidth.Of(value), Is.EqualTo(2), name);
        }
    }

    [Test]
    public void TextWidth_CountsGraphemes()
    {
        Assert.Multiple(() =>
        {
            Assert.That(TextWidth.Of("Score 12"), Is.EqualTo(8));
            Assert.That(TextWidth.Of($"{Glyphs.BlackCat} cat"), Is.EqualTo(6));
            Assert.That(TextWidth.Of($"{Glyphs.Lime}{Glyphs.BrownMushroom}{Glyphs.Phoenix}"), Is.EqualTo(6));
            Assert.That(TextWidth.Of($"{Glyphs.Tornado}x"), Is.EqualTo(3));
            Assert.That(TextWidth.Of("─>"), Is.EqualTo(2));
            Assert.That(TextWidth.Of(string.Empty), Is.Zero);
        });
    }

    [Test]
    public void DrawGame_FillsEveryCellWithATwoColumnPicture()
    {
        for (var number = 1; number <= 5; number++)
        {
            var game = new Game(Heroes.All[number - 1], 36, 20, new Random(number));
            for (var i = 1; i < number; i++)
            {
                game.NextLevel(36, 20);
            }

            for (var tick = 0; tick < 60; tick++)
            {
                game.Update(tick % 2 == 0 ? GameCommand.Right : GameCommand.Shoot);
                var screen = new Screen(120, 30);
                Renderer.DrawGame(screen, game, tick, tick % 3 == 0 ? ["PAUSED", string.Empty, "P  continue"] : null);

                Assert.Multiple(() =>
                {
                    Assert.That(screen.GridWidth, Is.EqualTo(36));
                    Assert.That(screen.GridHeight, Is.EqualTo(20));
                    Assert.That(screen.GridLeft + screen.GridWidth * 2, Is.LessThanOrEqualTo(screen.Width));
                    Assert.That(screen.Cells.All(cell => cell.Glyph != null && TextWidth.Of(cell.Glyph) == 2), Is.True, $"level {number}, tick {tick}");
                    Assert.That(screen.RunsAt(0), Is.Not.Null);
                    Assert.That(screen.RunsAt(Renderer.HudRows + 20), Is.Not.Null);
                });
            }
        }
    }

    [Test]
    public void MenuScreens_DrawWithoutAGrid()
    {
        var game = new Game(Heroes.All[0], 36, 20, new Random(1));
        foreach (var (width, height) in new[] { (120, 30), (60, 18), (20, 5) })
        {
            var title = new Screen(width, height);
            Renderer.Title(title, 7, 1234);
            var heroes = new Screen(width, height);
            Renderer.HeroSelect(heroes, 3, 7);
            var help = new Screen(width, height);
            Renderer.Help(help);
            var over = new Screen(width, height);
            Renderer.GameOver(over, game, 99, newBest: true);
            var tooSmall = new Screen(width, height);
            Renderer.TooSmall(tooSmall, game.Level);

            foreach (var screen in new[] { title, heroes, help, over, tooSmall })
            {
                Assert.That(screen.Cells, Is.Empty);
                for (var row = 0; row < screen.Height; row++)
                {
                    foreach (var run in screen.RunsAt(row) ?? [])
                    {
                        Assert.That(run.Column, Is.InRange(0, width - 1));
                    }
                }
            }
        }
    }

    [Test]
    public void MapSizeFor_FitsTheTerminal()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Renderer.MapSizeFor(120, 30), Is.EqualTo((40, 22)));
            Assert.That(Renderer.MapSizeFor(80, 24), Is.EqualTo((39, 20)));
            Assert.That(Renderer.MapSizeFor(10, 5), Is.EqualTo((LevelGenerator.MinWidth, LevelGenerator.MinHeight)));
        });

        var level = LevelGenerator.Generate(39, 20, 1, new Random(1));
        Assert.Multiple(() =>
        {
            Assert.That(Renderer.Fits(80, 24, level), Is.True);
            Assert.That(Renderer.Fits(79, 24, level), Is.False);
            Assert.That(Renderer.Fits(80, 23, level), Is.False);
        });
    }
}
