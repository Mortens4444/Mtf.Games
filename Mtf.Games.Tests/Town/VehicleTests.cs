using Mtf.Drawing;
using Mtf.Drawing.Interfaces;
using Mtf.Games.Interfaces;
using Mtf.Games.Town;
using System.Drawing;
using System.Numerics;

namespace Mtf.Games.Tests.Town;

/// <summary>A vehicle on the grass, and the small faces of a car in the driver's view.</summary>
public sealed class VehicleTests
{
    private const float Step = 1f / 60f;

    // The speed a car gets to with the gas held for a while, driving straight from a place.
    private static float TopSpeedFrom(TownWorld world, TownPose start, float seconds)
    {
        var car = new TownVehicle(TownVehicleSpec.Car, start);
        for (var k = 0; k < seconds * 60f; k++)
        {
            car.Drive(Step, 1f, 0f, 0f, false, world);
        }

        return car.Speed;
    }

    [Test]
    public void OnTheGrassACarGetsPastFiftyButNotAsFastAsOnTheRoad()
    {
        var town = new TownMap(1);
        var world = new TownWorld(town, [], []);

        // Out on the main road (a long straight), and on the open grass south of the town, heading east.
        var highway = town.Streets.First(street => street.Highway && !street.Link);
        var road = TopSpeedFrom(world, new TownPose(highway.From.Position + new Vector2(0f, TownMap.Lane), Vector2.UnitX), 12f);
        var grass = TopSpeedFrom(world, new TownPose(new Vector2(500f, town.Size + 25f), Vector2.UnitX), 12f);
        var slow = new TownVehicle(TownVehicleSpec.Car, new TownPose(new Vector2(500f, town.Size + 25f), Vector2.UnitX));
        slow.Drive(Step, 1f, 0f, 0f, false, world);
        var quick = new TownVehicle(TownVehicleSpec.Car, new TownPose(highway.From.Position + new Vector2(0f, TownMap.Lane), Vector2.UnitX));
        quick.Drive(Step, 1f, 0f, 0f, false, world);

        Assert.Multiple(() =>
        {
            Assert.That(town.IsOnRoad(new Vector2(500f, town.Size + 25f)), Is.False);
            Assert.That(grass * 3.6f, Is.GreaterThan(52f), "more than 50 km/h on the grass");
            Assert.That(grass, Is.LessThan(road * 0.85f), "but not as fast as on the road");
            Assert.That(slow.Speed, Is.LessThan(quick.Speed), "and slower up to speed");
        });
    }

    [TestCase(-35f)]
    [TestCase(20f)]
    [TestCase(50f)]
    public void BothBrakeLampsOfACarSeenAtAnAngleShow(float degrees)
    {
        var canvas = new Fills();
        var view = new TownCockpitView(canvas);
        var town = new TownMap(1);
        var street = town.Streets.First(s => !s.Highway && s.Arm == 0 && !s.From.Round && !s.To.Round);
        var me = TownPath.Along(TownMap.LaneOf(street.From, street.To, street.Arm), 10f);
        var car = new TownVehicle(TownVehicleSpec.Car, me);

        // A car ahead, turned a little (as round a bend), braking.
        var turned = TownPath.HeadingOf(TownPath.AngleOf(me.Heading) + degrees * MathF.PI / 180f);
        var ahead = new TownSceneVehicle(new TownPose(me.Position + me.Heading * 13f, turned), TownVehicleSpec.Car, TownVehicleKind.Car, Color.SteelBlue, Braking: true);
        var scene = new TownScene(town, [], [], new TownTraffic(town, 0, new TownRandom(1)), null, 0f) { Vehicles = [ahead] };

        view.Draw(new RectangleF(0f, 0f, 300f, 220f), scene, car, Color.Red, 0);

        // The brake lamps: both drawn, and nothing drawn after them over their middles (not the tail they lie on).
        var brake = Color.FromArgb(0xff, 0x4a, 0x3a);
        var lamps = canvas.Drawn.Select((fill, index) => (fill, index)).Where(item => item.fill.Colour.ToArgb() == brake.ToArgb()).ToList();
        Assert.That(lamps, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            foreach (var (lamp, index) in lamps)
            {
                var middle = new PointF(lamp.Points.Average(point => point.X), lamp.Points.Average(point => point.Y));
                Assert.That(canvas.Drawn.Skip(index + 1).Any(later => Inside(later.Points, middle)), Is.False, $"the lamp at {middle} is painted over");
            }
        });
    }

    private static bool Inside(PointF[] polygon, PointF point)
    {
        var inside = false;
        for (int k = 0, last = polygon.Length - 1; k < polygon.Length; last = k++)
        {
            if ((polygon[k].Y > point.Y) != (polygon[last].Y > point.Y) &&
                point.X < (polygon[last].X - polygon[k].X) * (point.Y - polygon[k].Y) / (polygon[last].Y - polygon[k].Y) + polygon[k].X)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    // A canvas that keeps the polygons filled, in their order.
    private sealed class Fills : ICanvas, IPolygonCanvas
    {
        public List<(PointF[] Points, Color Colour)> Drawn { get; } = [];

        public int ScreenWidth => 300;

        public int ScreenHeight => 220;

        public int HorizontalCenter => 150;

        public int VerticalCenter => 110;

        public void Clear()
        {
        }

        public void Update()
        {
        }

        public void Draw(IPrimitive primitive, Color color)
        {
        }

        public void ShowOnMiddleOfScreen(string text, FontType fontType, int v2)
        {
        }

        public void FillPolygon(PointF[] points, Color color) => Drawn.Add((points, color));
    }
}
