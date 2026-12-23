using Mtf.Games.Town;
using System.Drawing;
using System.Numerics;

namespace Mtf.Games.Driving;

/// <summary>
/// A task of the driving game: a place of the town to reach, or the car park to park in.
/// </summary>
public sealed record DrivingTask(string Text, Vector2 Point, float Radius, bool Park = false, bool Bus = false, bool Motorway = false)
{
    /// <summary>
    /// The tasks of a town in the order of its seed: through the roundabout, over the zebra of the school, along the
    /// one-way street, through the lights, to the crossroads without a left turn, along the main road, to a STOP sign,
    /// and parking at the market.
    /// </summary>
    public static IReadOnlyList<DrivingTask> Of(TownMap town, TownCrossing zebra)
    {
        ArgumentNullException.ThrowIfNull(town);
        ArgumentNullException.ThrowIfNull(zebra);
        var tasks = new List<DrivingTask>
        {
            new("Drive into the roundabout and leave it, signalling right before you leave.", town.Ring.Position, TownMap.RingRadius),
            new("Cross the pedestrian crossing by the school, giving way to anyone on it.", zebra.Position, 5f)
        };
        if (town.OneWayStreet is { } oneWay)
        {
            var exit = oneWay.OneWay == 1 ? oneWay.To : oneWay.From;
            var way = Vector2.Normalize(exit.Position - oneWay.Other(exit).Position);
            tasks.Add(new("Drive along the one-way street the right way, to its end.",
                exit.Position - way * (exit.StopOf(exit.ArmTo(oneWay)) + 6f) + TownMap.RightOf(way) * TownMap.Lane, 6f));
        }

        if (town.Lit is { } lit)
        {
            tasks.Add(new("Drive through the crossroads with the traffic lights.", lit.Position, 7f));
        }

        if (town.NoLeftJunction is { } noLeft)
        {
            tasks.Add(new("Drive through the crossroads where one arm forbids turning left.", noLeft.Position, 7f));
        }

        var main = town.MainStreets;
        if (main.Count > 0)
        {
            tasks.Add(new("Drive along the main road: the side streets give way to you.", main[main.Count / 2].Middle, 7f));
        }

        if (town.Streets.FirstOrDefault(street => street.Stop != 0) is { } busStop)
        {
            tasks.Add(new("Let a bus pull out of its stop: give way to it while it signals left at its bay.", TownMap.BayOf(busStop).Position, 20f, Bus: true));
        }

        if (town.Star is { } star)
        {
            tasks.Add(new("Cross the crossroads of six equal roads: give way to everyone coming from your right.", star.Position, 8f));
        }

        if (town.DeadEnds.FirstOrDefault(end => end.Column >= 0 && end.Row >= 0) is { } deadEnd)
        {
            tasks.Add(new("Drive into the dead end and turn round in its turning circle.", deadEnd.Position, TownMap.TurnRadius));
        }

        if (town.Hill is { } hill)
        {
            tasks.Add(new("Drive up the hill road to the viewpoint at its end: two hairpin bends, 30 km/h, a solid line.", hill.To.Position, TownMap.TurnRadius));
        }

        if (town.JunctionAt(town.Span - 1 + TownMap.Out, town.HighwayRows.South) is { } far)
        {
            tasks.Add(new("Drive out of the town on the main road, at most 90 km/h, to the far end of its loop.", far.Position, 9f));
        }

        tasks.Add(new("Take the motorway: from the link road onto the entry ramp, merge, drive round and leave it at the exit.",
            town.LinkEnd.Position, 8f, Motorway: true));

        var stop = town.Junctions.FirstOrDefault(j => !j.Round && j.Arms.Any(arm => j.ControlOf(arm) == TownControl.Stop));
        if (stop is not null)
        {
            tasks.Add(new("Drive to the crossroads with a STOP sign, and stop at its line if you meet it.", stop.Position, 7f));
        }

        var park = new Vector2(TownMap.CarPark.X + TownMap.CarPark.Width / 2f, TownMap.CarPark.Y + TownMap.CarPark.Height / 2f);
        tasks.Add(new("Park in the market's car park: stand still inside it for a second.", park, 14f, true));

        // The order from the seed: the car park stays last, it is where the car starts.
        var random = new TownRandom((uint)(town.Seed * 7 + 3));
        var shuffled = tasks.Take(tasks.Count - 1).OrderBy(_ => random.Next()).ToList();
        shuffled.Add(tasks[^1]);
        return shuffled;
    }

    public static Color Colour => Color.FromArgb(255, 214, 64);
}
