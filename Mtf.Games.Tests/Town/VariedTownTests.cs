using Mtf.Games.Town;
using System.Numerics;

namespace Mtf.Games.Tests.Town;

/// <summary>The bigger, irregular town: its streets, its crossroads of many arms, its dead ends, its houses, its traffic.</summary>
public sealed class VariedTownTests
{
    private const float Step = 1f / 60f;

    // The crossroads a car may reach from one, driving lawfully (or against the one-way streets, backward).
    private static HashSet<TownJunction> Reach(TownJunction start, bool backward)
    {
        var seen = new HashSet<TownJunction> { start };
        var queue = new Queue<TownJunction>(seen);
        while (queue.Count > 0)
        {
            var here = queue.Dequeue();
            foreach (var arm in here.Arms)
            {
                var street = here.StreetOf(arm)!;
                var next = street.Other(here);
                if (!street.Link && street.AllowedFrom(backward ? next : here) && seen.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return seen;
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    public void EveryVariedTownIsWholeAndHasItsPlaces(int seed)
    {
        var town = new TownMap(seed, TownLayout.Varied);
        var start = town.JunctionAt(0, 0)!;
        var all = town.Junctions.Where(junction => junction != town.LinkEnd).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(Reach(start, false), Is.SupersetOf(all), "every crossroads can be reached");
            Assert.That(Reach(start, true), Is.SupersetOf(all), "from every crossroads the start can be reached");
            Assert.That(town.Size, Is.GreaterThan((TownMap.Grid - 1) * TownMap.Block));
            Assert.That(town.Ring.Round && town.Ring.ArmCount >= 4, Is.True);
            Assert.That(town.Junctions.Count(junction => junction.ArmCount >= 5 && !junction.Round), Is.GreaterThanOrEqualTo(1));
            Assert.That(town.Junctions.Count(junction => junction.ArmCount == 3), Is.GreaterThanOrEqualTo(10));
            Assert.That(town.DeadEnds, Has.Count.GreaterThanOrEqualTo(3));
            Assert.That(town.Lit?.ArmCount, Is.EqualTo(4));
            Assert.That(town.MainStreets, Has.Count.EqualTo(town.Span - 1));
            Assert.That(town.Streets.Count(street => street.Stop != 0), Is.EqualTo(4));
            Assert.That(town.School.School && town.OneWayStreet is not null && town.NoLeftJunction is not null, Is.True);
            Assert.That(town.Junctions.SelectMany(junction => junction.Arms.Select(junction.StopOf)), Has.All.InRange(TownMap.TurnStop, TownMap.Entry));
        });
    }

    [Test]
    public void TheHousesKeepOffTheRoadsAndEachOther()
    {
        var town = new TownMap(3, TownLayout.Varied);
        var houses = town.Lots.Where(lot => lot.House is not null).Select(lot => lot.House!).ToList();

        Assert.That(houses, Has.Count.GreaterThan(300));
        Assert.Multiple(() =>
        {
            foreach (var house in houses)
            {
                Assert.That(house.Corners().Append(house.Middle).Any(town.IsOnRoad), Is.False, house.Key);
                Assert.That(houses.Any(other => other != house && other.DistanceTo(house.Middle) == 0f), Is.False, house.Key);
            }
        });
    }

    // A town with a crossroads of six arms.
    private static TownMap WithStar() => Enumerable.Range(1, 20).Select(seed => new TownMap(seed, TownLayout.Varied)).First(town => town.Star?.ArmCount == 6);

    [Test]
    public void AtTheSixArmedCrossroadsEveryoneGivesWayToTheRight()
    {
        var town = WithStar();
        var star = town.Star!;
        var controls = TownPriority.ControlsOf(star);
        var arms = star.Arms.ToList();
        var cars = arms.Select(arm => new TownMove(arm, arms[(arms.IndexOf(arm) + 3) % 6])).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(controls, Has.All.EqualTo(TownControl.None));
            Assert.That(arms.All(a => arms.Count(b => star.FromRight(a, b)) >= 2), Is.True, "every arm has two or more arms on its right");
            Assert.That(TownPriority.Order(star, cars, controls), Is.Null, "six cars, each with one on its right: a deadlock");
            foreach (var a in arms)
            {
                foreach (var b in arms.Where(b => star.FromRight(a, b)))
                {
                    var mine = new TownMove(a, star.ExitOf(a, TownTurn.Straight) is var exit and >= 0 ? exit : b);
                    var theirs = new TownMove(b, a);
                    if (TownPriority.Clash(star, mine, theirs))
                    {
                        Assert.That(TownPriority.GivesWay(star, mine, theirs, controls), Is.True, $"{a} gives way to {b} on its right");
                    }
                }
            }
        });
    }

    [Test]
    public void ATurnIsTellByItsAngle()
    {
        var star = WithStar().Star!;
        foreach (var from in star.Arms)
        {
            var turns = star.Arms.Where(exit => exit != from).Select(exit => star.TurnOf(from, exit)).ToList();
            Assert.Multiple(() =>
            {
                Assert.That(turns.Count(turn => turn == TownTurn.Straight), Is.LessThanOrEqualTo(1));
                Assert.That(turns, Does.Contain(TownTurn.Left));
                Assert.That(turns, Does.Contain(TownTurn.Right));
                Assert.That(star.TurnOf(from, from), Is.EqualTo(TownTurn.UTurn));
            });
        }
    }

    [Test]
    public void ACarTurnsRoundInTheTurningCircleOfADeadEnd()
    {
        var town = new TownMap(2, TownLayout.Varied);
        var end = town.DeadEnds[0];
        var arm = end.Arms.Single();
        var path = end.PathOf(arm, arm);
        var street = end.StreetOf(arm)!;
        var arriving = TownMap.LaneOf(street.Other(end), end, street.Other(end).ArmTo(street));
        var leaving = TownMap.LaneOf(end, street.Other(end), arm);

        Assert.Multiple(() =>
        {
            Assert.That(Vector2.Distance(path[0], arriving[^1]), Is.LessThan(0.01f));
            Assert.That(Vector2.Distance(path[^1], leaving[0]), Is.LessThan(0.01f));
            Assert.That(path.All(point => Vector2.Distance(point, end.Position) < TownMap.TurnRadius - 1f), Is.True);
            Assert.That(path.Max(point => Vector2.Dot(point - end.Position, -end.Outbound(arm))), Is.GreaterThan(4f), "round the far side");
        });
    }

    [Test]
    public void TheTrafficKeepsMovingInTheVariedTown()
    {
        var town = new TownMap(4, TownLayout.Varied);
        var traffic = new TownTraffic(town, 40, new TownRandom(4));
        var start = traffic.Cars.Select(car => car.Junction).ToList();
        var last = traffic.Cars.Select(car => car.Pose.Position).ToArray();
        var still = new float[traffic.Cars.Count];
        var longest = new float[traffic.Cars.Count];
        var moved = new HashSet<int>();

        for (var step = 0; step < 60 * 150; step++)
        {
            traffic.Step(Step, [], []);
            for (var i = 0; i < traffic.Cars.Count; i++)
            {
                var car = traffic.Cars[i];
                if (car.Junction != start[i])
                {
                    moved.Add(i);
                }

                still[i] = Vector2.Distance(car.Pose.Position, last[i]) < 0.01f ? still[i] + Step : 0f;
                longest[i] = MathF.Max(longest[i], still[i]);
                last[i] = car.Pose.Position;
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(moved, Has.Count.GreaterThanOrEqualTo(traffic.Cars.Count * 9 / 10));
            Assert.That(longest, Has.All.LessThan(40f));
        });
    }

    [TestCase(1)]
    [TestCase(4)]
    public void TheStreetsBendSmoothlyFromArmToArm(int seed)
    {
        var town = new TownMap(seed, TownLayout.Varied);
        var streets = town.Streets.Where(street => !street.Highway).ToList();

        Assert.That(streets.Count(street => street.Curved), Is.GreaterThan(streets.Count / 2), "most streets bend");
        Assert.Multiple(() =>
        {
            foreach (var street in streets)
            {
                var points = street.Points;
                var name = $"{street.From}-{street.To}";

                // From the middle of one crossroads to the middle of the other, straight along the arms as far as the stop lines.
                Assert.That(points[0], Is.EqualTo(street.From.Position), name);
                Assert.That(points[^1], Is.EqualTo(street.To.Position), name);
                Assert.That(Vector2.Distance(points[1], street.From.Position + street.From.Outbound(street.Arm) * street.From.StopOf(street.Arm)), Is.LessThan(0.01f), name);
                Assert.That(Vector2.Distance(points[^2], street.To.Position + street.To.Outbound(street.ToArm) * street.To.StopOf(street.ToArm)), Is.LessThan(0.01f), name);

                // No sharp corner along it.
                for (var k = 2; k < points.Count; k++)
                {
                    var turn = Vector2.Dot(Vector2.Normalize(points[k - 1] - points[k - 2]), Vector2.Normalize(points[k] - points[k - 1]));
                    Assert.That(turn, Is.GreaterThan(MathF.Cos(0.2f)), $"{name} at {k}");
                }

                // The lanes run beside the middle line all along, and meet the ways through the crossroads.
                foreach (var from in new[] { street.From, street.To })
                {
                    var to = street.Other(from);
                    var lane = TownMap.LaneOf(from, to, from.ArmTo(street));
                    Assert.That(lane.Select(street.DistanceTo), Has.All.EqualTo(TownMap.Lane).Within(0.06f), name);
                    var arm = to.ArmTo(street);
                    var exit = to.Arms.First(other => other != arm || to.ArmCount == 1);
                    Assert.That(Vector2.Distance(to.PathOf(arm, exit)[0], lane[^1]), Is.LessThan(0.01f), name);
                }
            }
        });
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(6)]
    public void TheHillRoadClimbsRoundTwoHairpinBends(int seed)
    {
        var town = new TownMap(seed, TownLayout.Varied);
        var hill = town.Hill!;
        var points = hill.Points;
        var turned = 0f;
        var tightest = float.MaxValue;
        for (var k = 2; k < points.Count; k++)
        {
            var before = points[k - 1] - points[k - 2];
            var after = points[k] - points[k - 1];
            var turn = MathF.Acos(Math.Clamp(Vector2.Dot(Vector2.Normalize(before), Vector2.Normalize(after)), -1f, 1f));
            turned += turn;
            if (turn > 0.01f)
            {
                tightest = MathF.Min(tightest, MathF.Min(before.Length(), after.Length()) / turn);
            }
        }

        var houses = town.Lots.Where(lot => lot.House is not null).Select(lot => lot.House!).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(hill.From.Row, Is.Zero, "off the north edge");
            Assert.That(hill.To.DeadEnd, Is.True, "a turning circle at the viewpoint");
            Assert.That(hill, Has.Property(nameof(TownStreet.Highway)).True.And.Property(nameof(TownStreet.NoOvertaking)).True.And.Property(nameof(TownStreet.Limit)).EqualTo(TownMap.HillLimit));

            // Two bends of half a turn each, of a radius of 13 m; the road ends heading as it set out.
            Assert.That(turned, Is.EqualTo(MathF.Tau).Within(0.1f));
            Assert.That(tightest, Is.EqualTo(13f).Within(0.5f));
            Assert.That(Vector2.Dot(hill.From.Outbound(hill.Arm), hill.To.Inbound(hill.ToArm)), Is.GreaterThan(0.99f));
            Assert.That(hill.Length, Is.GreaterThan(240f));

            // Its lanes keep beside the middle line round the bends, and meet the turning circle.
            foreach (var from in new[] { hill.From, hill.To })
            {
                Assert.That(TownMap.LaneOf(from, hill.Other(from), from.ArmTo(hill)).Select(hill.DistanceTo), Has.All.EqualTo(TownMap.Lane).Within(0.06f));
            }

            var up = TownMap.LaneOf(hill.From, hill.To, hill.Arm);
            Assert.That(Vector2.Distance(hill.To.PathOf(hill.ToArm, hill.ToArm)[0], up[^1]), Is.LessThan(0.01f));

            // In the open, inside the map: no house on it or in its way, every point of it within the town's box.
            Assert.That(houses.Any(house => house.Corners().Append(house.Middle).Any(corner => hill.DistanceTo(corner) < TownMap.Road / 2f + 1f)), Is.False);
            Assert.That(points.All(point => town.Bounds.Contains(point.X, point.Y)), Is.True);
            Assert.That(points.Skip(2).Take(points.Count - 4).All(town.IsOnRoad), Is.True);

            // A car on it is found on it, in its own lane, round the bends too.
            for (var along = 5f; along < TownPath.Length(up); along += 7f)
            {
                var pose = TownPath.Along(up, along);
                var place = town.PlaceOf(pose.Position, pose.Heading);
                Assert.That(place?.Street, Is.SameAs(hill), $"at {along}");
                Assert.That(place!.Side, Is.EqualTo(-TownMap.Lane).Within(0.1f), $"at {along}");
            }
        });
    }

    [Test]
    public void TheTrafficSlowsDownForTheHairpinBends()
    {
        var town = new TownMap(2, TownLayout.Varied);
        var hill = town.Hill!;
        var traffic = new TownTraffic(town, 60, new TownRandom(2));
        var slowest = hill.SlowFrom(hill.From).Min(bend => bend.Speed);
        var climbed = new HashSet<int>();
        var fastest = 0f;
        var still = new Dictionary<int, float>();

        for (var step = 0; step < 60 * 240; step++)
        {
            traffic.Step(Step, [], []);
            foreach (var car in traffic.Cars.Where(car => car.Street == hill && car.Path is null))
            {
                climbed.Add(car.Id);
                still[car.Id] = car.Speed < 0.1f ? still.GetValueOrDefault(car.Id) + Step : 0f;

                // In a bend: no faster than it may be taken (and a little, for the step of the brakes).
                foreach (var (at, speed) in hill.SlowFrom(hill.Other(car.Junction)))
                {
                    if (MathF.Abs(at - car.Distance) < 0.5f)
                    {
                        fastest = MathF.Max(fastest, car.Speed - speed);
                    }
                }
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(slowest, Is.InRange(4f, 6.5f), "a hairpin bend is taken at about 20 km/h");
            Assert.That(climbed, Is.Not.Empty, "some cars drive up the hill road");
            Assert.That(fastest, Is.LessThan(0.6f));
            Assert.That(still.Values, Has.All.LessThan(20f), "no car stands on the hill road");
            Assert.That(town.Streets.Where(street => !street.Highway && street != hill).Sum(street => street.SlowFrom(street.From).Count), Is.LessThan(40), "the town's own bends are gentle");
        });
    }

    [Test]
    public void TheArmsOfTheSixArmedCrossroadsSpreadEvenly()
    {
        var star = WithStar().Star!;
        var angles = star.Arms.Select(arm => star.ArmOf(arm).Angle).Order().ToList();
        var gaps = angles.Select((angle, k) => (angles[(k + 1) % angles.Count] - angle + MathF.Tau) % MathF.Tau).ToList();

        Assert.That(gaps, Has.All.GreaterThan(35f * MathF.PI / 180f));
    }

    [Test]
    public void ACarIsPlacedAlongABend()
    {
        var town = new TownMap(3, TownLayout.Varied);
        var street = town.Streets.Where(s => s.Curved && !s.Highway && !s.From.Round && !s.To.Round && s.OneWay == 0)
            .MaxBy(s => s.Length - Vector2.Distance(s.From.Position, s.To.Position))!;
        var lane = TownMap.LaneOf(street.From, street.To, street.Arm);
        var length = TownPath.Length(lane);

        Assert.Multiple(() =>
        {
            for (var along = 1f; along < length; along += 5f)
            {
                var pose = TownPath.Along(lane, along);
                var place = town.PlaceOf(pose.Position, pose.Heading);
                Assert.That(place?.Street, Is.SameAs(street), $"at {along}");
                Assert.That(place!.Junction, Is.SameAs(street.To));
                Assert.That(place.Side, Is.EqualTo(-TownMap.Lane).Within(0.06f));
                Assert.That(Vector2.Dot(place.Heading, pose.Heading), Is.GreaterThan(0.99f));
                Assert.That(place.Distance, Is.EqualTo(length - along).Within(1.5f));
                Assert.That(town.IsOnRoad(pose.Position), Is.True);
            }

            // Beside the bend, beyond the pavement: off the road.
            var middle = street.PoseAt(street.Length / 2f);
            Assert.That(town.IsOnRoad(middle.Position + TownMap.RightOf(middle.Heading) * (TownMap.Road / 2f + TownMap.Pavement + 1f)), Is.False);
        });
    }

    [Test]
    public void PlaceOfFollowsAStreetAskew()
    {
        var town = new TownMap(5, TownLayout.Varied);
        var street = town.Streets.First(s => !s.Highway && !s.Perimeter && MathF.Abs(s.Direction.X) > 0.05f && MathF.Abs(s.Direction.Y) > 0.05f &&
            !s.To.Round && s.OneWay == 0 && s.Length > 60f);
        var lane = TownMap.LaneOf(street.From, street.To, street.Arm);
        var pose = TownPath.Along(lane, 20f);

        var place = town.PlaceOf(pose.Position, pose.Heading);

        Assert.That(place, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(place!.Junction, Is.SameAs(street.To));
            Assert.That(place.Street, Is.SameAs(street));
            Assert.That(place.Side, Is.EqualTo(-TownMap.Lane).Within(0.01f));
            // (the distance runs along the middle line: round a bend the lane is a little longer or shorter)
            Assert.That(place.Distance, Is.EqualTo(TownPath.Length(lane) - 20f).Within(1f));
        });
    }
}
