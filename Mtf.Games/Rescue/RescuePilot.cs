using Mtf.Games.Town;
using System.Numerics;

namespace Mtf.Games.Rescue;

/// <summary>The pedals and the wheel of a unit: steer -1 left to 1 right, throttle 0 to 1, brake 0 to 1.</summary>
public readonly record struct RescueHands(float Steer, float Throttle, float Brake, bool Act, bool Reverse = false);

/// <summary>
/// The machine's driver of the rescue game: it drives a unit to a point, to the crossroads ahead of it on its street,
/// then crossroads to crossroads by the shortest way (not through the roundabout when it can be helped), the last
/// stretch along the street of the point; along the middle of the street round its bends (the traffic pulls over for
/// its siren), its corners rounded as the unit can take them without leaving the road (wider for the long fire
/// engine), steered toward a point a little ahead on that way, as fast as the bends ahead and the end allow.
/// </summary>
public static class RescuePilot
{
    private const float Fast = 19f;

    // The speed a unit crosses a crossroads at.
    private const float Crossing = 9f;
    private const float Deceleration = 2.5f;
    private const float Lateral = 2.2f;

    private static float BaseOf(RescueKind kind) => kind switch
    {
        RescueKind.Fire => 5.8f,
        RescueKind.Ambulance => 3.8f,
        _ => 2.9f
    };

    // The metres a way through the roundabout counts longer: the units keep off it when another way is near as short.
    private const float RingToll = 400f;

    /// <summary>
    /// The way along the streets from the unit to a point: the shortest one from the crossroads ahead of it to the
    /// street of the point and along that to it, round the bends of the streets, and round the roundabout (or the
    /// turning circle of a dead end) when the way leads through it.
    /// </summary>
    internal static List<Vector2> Route(TownMap town, RescueUnit unit, Vector2 target)
    {
        ArgumentNullException.ThrowIfNull(town);
        ArgumentNullException.ThrowIfNull(unit);
        // On a street: on to the crossroads ahead, and not straight back from there along the same street (no turning
        // round on the road: round the block instead), unless it is a dead end.
        var place = town.PlaceOf(unit.Vehicle.Position, unit.Vehicle.Heading);
        if (place is not { Distance: > 0f, Street: not null })
        {
            place = null;
        }

        Vector2? back = null;
        var start = place?.Junction;
        if (place is null && !town.IsOnRoad(unit.Vehicle.Position))
        {
            // Off the road: back to the nearest street first, then on to the end of it the unit looks toward.
            var street = town.Streets.MinBy(street => street.DistanceTo(unit.Vehicle.Position))!;
            var along = Math.Clamp(street.Locate(unit.Vehicle.Position, street.From).Along, 0f, street.Length);
            back = street.PoseAt(along).Position;
            start = Vector2.Dot(street.To.Position - street.From.Position, unit.Vehicle.Heading) >= 0f ? street.To : street.From;
        }

        // In a crossroads: on from it by any arm but the one it came by.
        var nearest = town.NearestJunction(unit.Vehicle.Position);
        var inside = start is null && Vector2.Distance(nearest.Position, unit.Vehicle.Position) < nearest.Reach + 1f ? nearest : null;
        start ??= inside ?? Ahead(town, unit.Vehicle);
        var behind = start.ArmCount < 2 ? null
            : place is not null ? place.Street!.Other(start)
            : inside is not null ? TownMap.Next(inside, inside.Arms.MaxBy(arm => Vector2.Dot(inside.Outbound(arm), -unit.Vehicle.Heading)))
            : null;

        // The street of the point, and how far along it the point lies.
        var goalStreet = town.Streets.Where(street => !street.Link).MinBy(street => street.DistanceTo(target))!;
        var goalAlong = Math.Clamp(goalStreet.Locate(target, goalStreet.From).Along, 0f, goalStreet.Length);
        float Along(TownJunction from) => from == goalStreet.From ? goalAlong : goalStreet.Length - goalAlong;

        var corners = new List<Vector2> { unit.Vehicle.Position };
        if (back is { } road && Vector2.Distance(road, unit.Vehicle.Position) > 2f)
        {
            corners.Add(road);
        }

        if (place?.Street is { } first)
        {
            // The point on this street ahead: straight to it, round the bends between. Else on to the first crossroads.
            var along = first.Locate(unit.Vehicle.Position, start).Along;
            var goal = first == goalStreet ? Along(start) : float.MaxValue;
            var ahead = goal < along - 2f;
            if (first.Curved)
            {
                corners.AddRange(Bends(first, start).Where(point => first.Locate(point, start).Along is var at && at < along - 3f && (!ahead || at > goal + 3f)).Reverse());
            }

            if (ahead)
            {
                corners.Add(target);
                return Rounded(corners, unit.Spec);
            }
        }

        // The shortest ways from the start, told apart by the street each crossroads is reached by: a turn too sharp for
        // the unit at a crossroads counts as a long way round, so the long fire engine goes round the block rather than
        // back on itself in the crossroads of six arms, and does not turn round in the turning circle of a dead end,
        // too small for it. Of two ways as short the one found first.
        var sharpest = SharpestOf(unit.Kind);
        var roundCircle = unit.Spec.Wheelbase / MathF.Tan(unit.Spec.SteerAngle) < TownMap.TurnStop;
        float Sharp(TownJunction at, TownStreet? by, TownStreet on) =>
            by is null || at.Round || (at.DeadEnd && roundCircle) ? 0f
            : by == on ? TurnToll
            : MathF.Abs(at.TurnAngle(at.ArmTo(by), at.ArmTo(on))) > sharpest ? SharpToll : 0f;
        var origin = (Junction: start, By: place?.Street);
        var previous = new Dictionary<(TownJunction Junction, TownStreet? By), (TownJunction Junction, TownStreet? By)?> { [origin] = null };
        var reached = new Dictionary<(TownJunction Junction, TownStreet? By), float> { [origin] = 0f };
        var done = new HashSet<(TownJunction, TownStreet?)>();
        var queue = new PriorityQueue<(TownJunction Junction, TownStreet? By), (float, int)>();
        var order = 0;
        queue.Enqueue(origin, (0f, order++));
        while (queue.TryDequeue(out var state, out _))
        {
            if (!done.Add(state))
            {
                continue;
            }

            foreach (var arm in state.Junction.Arms)
            {
                var street = state.Junction.StreetOf(arm)!;
                var next = (Junction: street.Other(state.Junction), By: (TownStreet?)street);
                if ((state.Junction == start && next.Junction == behind) || street.Link)
                {
                    continue;
                }

                var length = reached[state] + street.Length + (next.Junction.Round ? RingToll : 0f) + Sharp(state.Junction, state.By, street);
                if (state == origin && inside is not null && !inside.Round)
                {
                    // In a crossroads already: on the way the unit heads (a new way does not turn it round in there).
                    var off = MathF.Acos(Math.Clamp(Vector2.Dot(unit.Vehicle.Heading, inside.Outbound(arm)), -1f, 1f));
                    length += off > Swerve ? SharpToll : off * 20f;
                }

                if (!reached.TryGetValue(next, out var known) || length < known - 0.01f)
                {
                    reached[next] = length;
                    previous[next] = state;
                    queue.Enqueue(next, (length, order++));
                }
            }
        }

        // The end of the point's street to arrive by, and the street to arrive there by: the shortest way in all, the
        // turn onto the point's street counted too (not back along the street the unit came by: no turning round on
        // the road).
        var last = origin;
        var shortest = float.MaxValue;
        foreach (var (state, length) in reached)
        {
            if (state.Junction == goalStreet.From || state.Junction == goalStreet.To)
            {
                var total = length + Along(state.Junction) + Sharp(state.Junction, state.By, goalStreet);
                if (total < shortest)
                {
                    (last, shortest) = (state, total);
                }
            }
        }

        var nodes = new List<TownJunction>();
        for ((TownJunction Junction, TownStreet? By)? state = last; state is not null; state = previous[state.Value])
        {
            nodes.Insert(0, state.Value.Junction);
        }

        for (var k = 0; k < nodes.Count; k++)
        {
            var here = nodes[k];
            var onward = k + 1 < nodes.Count ? Between(here, nodes[k + 1])! : goalStreet;
            if (here.Round)
            {
                // Round the island, as the traffic drives: from the arm it arrives by (at the start: the one it is on;
                // in the roundabout already, on from where it is) to the arm it leaves by.
                var bearing = TownJunction.AngleOf(unit.Vehicle.Position - here.Position);
                var within = k == 0 && place is null;
                var from = k > 0 ? here.ArmTo(Between(nodes[k - 1], here)!)
                    : place?.Arm ?? here.Arms.MinBy(arm => (bearing - here.ArmOf(arm).Angle + MathF.Tau) % MathF.Tau);
                if (here.ArmTo(onward) is var exit and >= 0)
                {
                    var round = here.PathOf(from, exit);
                    var nearestPoint = within ? Array.IndexOf(round, round.MinBy(point => Vector2.DistanceSquared(point, unit.Vehicle.Position))) : -1;
                    corners.AddRange(round.Skip(Math.Min(nearestPoint + 1, round.Length - 1)));
                }
            }
            else if (here.DeadEnd && k > 0 && Between(nodes[k - 1], here) == onward)
            {
                // Round the turning circle and back.
                corners.AddRange(here.PathOf(here.ArmTo(onward), here.ArmTo(onward)));
            }
            else if (!(k == 0 && inside is not null))
            {
                // (in the first crossroads already: straight on to the street out of it)
                corners.Add(here.Position);
            }

            // Round the bends of the street on; the last one as far as the point lies along it.
            if (onward.Curved && (onward.From == here || onward.To == here))
            {
                var reach = k + 1 < nodes.Count ? float.MaxValue : Along(here) - 3f;
                corners.AddRange(Bends(onward, here).Where(point => onward.Locate(point, here).Along < reach));
            }
        }

        corners.Add(target);
        return Rounded(corners, unit.Spec);
    }

    // The metres a way counts longer that turns back at a crossroads along the street it came by.
    private const float TurnToll = 2000f;

    // The metres a way counts longer for every turn at a crossroads that is too sharp for the unit.
    private const float SharpToll = 250f;

    // How far (in radians) the way out of a crossroads may lie from the heading of a unit already in it: it may still
    // turn to a side there, not back.
    private const float Swerve = 2f;

    // The sharpest turn (in radians) a unit takes at a crossroads without it counting as a long way round.
    private static float SharpestOf(RescueKind kind) => kind switch
    {
        RescueKind.Fire => 1.85f,
        RescueKind.Ambulance => 2.2f,
        _ => 2.5f
    };

    // The street between two neighbouring crossroads, or null.
    private static TownStreet? Between(TownJunction a, TownJunction b) => a.Arms.Select(a.StreetOf).FirstOrDefault(street => street!.Other(a) == b);

    // The points of a bent street between its stop lines, from one of its ends.
    private static IEnumerable<Vector2> Bends(TownStreet street, TownJunction from)
    {
        var points = street.Points.Skip(1).Take(street.Points.Count - 2);
        return street.From == from ? points : points.Reverse();
    }

    /// <summary>
    /// The hands that drive the unit along its way (the way is eaten as it is passed), so many metres to the right of
    /// it, no faster than a limit.
    /// </summary>
    internal static RescueHands SteerTo(RescueUnit unit, List<Vector2> way, float aside = 0f, float limit = Fast)
    {
        ArgumentNullException.ThrowIfNull(unit);
        ArgumentNullException.ThrowIfNull(way);
        var at = unit.Vehicle.Position;
        // A point is eaten when the unit is at it, or has driven past it on the stretch that led to it: never one
        // farther on, though it may lie nearer where the way turns back.
        while (way.Count > 1)
        {
            var leg = way[0] - (unit.Passed ?? at);
            if (Vector2.Distance(way[0], at) >= 3f && Vector2.Dot(at - way[0], leg) <= 0f)
            {
                break;
            }

            unit.Passed = way[0];
            way.RemoveAt(0);
        }

        if (way.Count == 0)
        {
            return new RescueHands(0f, 0f, 1f, false);
        }

        var speed = unit.Vehicle.Speed;
        var look = 3f + BaseOf(unit.Kind) + MathF.Abs(speed) * 0.5f;
        var aim = way[^1];
        var walked = Vector2.Distance(way[0], at);
        if (walked >= look)
        {
            aim = way[0];
        }
        else
        {
            for (var i = 1; i < way.Count; i++)
            {
                var length = Vector2.Distance(way[i], way[i - 1]);
                if (walked + length >= look)
                {
                    aim = Vector2.Lerp(way[i - 1], way[i], (look - walked) / length);
                    break;
                }

                walked += length;
            }
        }

        // The speed: each bend ahead within reach as its radius allows, the end a stop.
        var want = float.MaxValue;
        var distance = Vector2.Distance(way[0], at);
        for (var i = 0; i < way.Count && distance < 120f; i++)
        {
            var before = i > 0 ? way[i - 1] : at;
            if (i + 1 >= way.Count)
            {
                want = MathF.Min(want, MathF.Sqrt(2f * Deceleration * MathF.Max(0f, distance - 2f)));
                break;
            }

            var next = way[i + 1];
            var length = Vector2.Distance(next, way[i]);
            var bend = MathF.Abs(TownPath.Wrap(Leg(way[i], next) - Leg(before, way[i])));
            if (bend > 0.05f)
            {
                want = MathF.Min(want, MathF.Sqrt(Lateral * MathF.Min(length, Vector2.Distance(way[i], before)) / bend + 2f * Deceleration * distance));
            }

            distance += length;
        }

        want = MathF.Min(MathF.Min(Fast, limit), want);
        if (aside != 0f && Vector2.DistanceSquared(aim, at) > 1f)
        {
            aim += TownMap.RightOf(Vector2.Normalize(aim - at)) * aside;
            want = MathF.Min(want, Fast * 0.6f);
        }

        var turn = TownPath.Wrap(Leg(at, aim) - unit.Vehicle.Angle);
        var end = way.Count == 1 && Vector2.Distance(way[0], at) < 2.5f;
        var steer = Math.Clamp(turn * 2.2f, -1f, 1f);
        if (end)
        {
            return new RescueHands(steer, 0f, MathF.Abs(speed) > 0.3f ? 1f : 0f, false);
        }

        if (MathF.Abs(turn) > 2f && speed > 3f)
        {
            return new RescueHands(steer, 0f, 1f, false);
        }

        return speed < want - 0.5f ? new RescueHands(steer, 1f, 0f, false)
            : speed > want + 0.8f ? new RescueHands(steer, 0f, MathF.Min(1f, (speed - want) / 3f), false)
            : new RescueHands(steer, 0.15f, 0f, false);
    }

    /// <summary>Where the alarm of a unit wants it, or null without one.</summary>
    public static Vector2? TargetOf(RescueCity city, IEnumerable<RescueCall> calls, RescueUnit unit)
    {
        ArgumentNullException.ThrowIfNull(city);
        ArgumentNullException.ThrowIfNull(calls);
        ArgumentNullException.ThrowIfNull(unit);
        var call = calls.FirstOrDefault(c => c.Open && c.Unit == unit.Kind);
        if (call is null)
        {
            return null;
        }

        if (call.Kind == RescueCallKind.Accident && call.Stage != RescueStage.Waiting)
        {
            return city.Stations[RescueKind.Ambulance].Bay.Position;
        }

        if (call.Kind == RescueCallKind.Fire && call.Building is { } building)
        {
            // Under the window of the first person still waiting, else in front of the house.
            var front = RescueCity.FrontOf(building);
            return call.Waiting.FirstOrDefault() is { } person ? front + person.Wall * Vector2.Dot(person.Window - front, person.Wall) : front;
        }

        return call.Position;
    }

    /// <summary>
    /// The machine's hands for a unit: along the streets to where its alarm wants it (a new way when that has moved on
    /// or the unit is stuck), at work when there, backing off a little after it ran into something (and waiting a
    /// moment for a vehicle it ran into to drive on), on the right half of the street while another unit comes the
    /// other way.
    /// </summary>
    public static RescueHands Drive(RescueCity city, IEnumerable<RescueCall> calls, RescueUnit unit, float seconds, IEnumerable<RescueUnit>? units = null)
    {
        ArgumentNullException.ThrowIfNull(city);
        ArgumentNullException.ThrowIfNull(unit);
        var target = TargetOf(city, calls, unit);
        if (unit.Kind == RescueKind.Fire && unit.Ladder <= 0f)
        {
            // The ladder while someone waits at a window, the water cannon for the fire.
            unit.Tool = calls.Any(c => c.Open && c.Kind == RescueCallKind.Fire && c.Waiting.Any()) ? RescueTool.Ladder : RescueTool.Water;
        }

        if (target is not { } point)
        {
            return new RescueHands(0f, 0f, unit.Vehicle.Speed > 0.5f ? 1f : 0f, false);
        }

        // (a new way as soon as the point has moved on a little: a thief who turns off is followed in time)
        if (unit.Way.Count == 0 || Vector2.Distance(unit.Way[^1], point) > Moved || unit.Stuck > 4f)
        {
            // (the time it has been stuck runs on over a new way for a point that moved: it still has to back out)
            unit.Stuck = unit.Stuck > 4f ? 0f : unit.Stuck;
            unit.Way = Route(city.Town, unit, point);
            unit.Passed = null;
        }

        // Another unit coming the other way: both keep to the right. One standing ahead by the way (at its bay, at
        // work): round it on the side it leaves free.
        var me = unit.Vehicle;
        unit.Right = MathF.Max(0f, unit.Right - seconds);
        foreach (var other in units?.Where(other => other != unit) ?? [])
        {
            var offset = other.Vehicle.Position - me.Position;
            var ahead = Vector2.Dot(offset, me.Heading);
            var beside = Vector2.Dot(offset, TownMap.RightOf(me.Heading));
            if (Vector2.Dot(other.Vehicle.Heading, me.Heading) < -0.3f && offset.Length() < Meeting && ahead > -6f)
            {
                (unit.Right, unit.Aside) = (MathF.Max(unit.Right, 1.5f), TownMap.Lane);
            }
            else if (MathF.Abs(other.Vehicle.Speed) < 2f && ahead > -other.Spec.Length && ahead < Standing && MathF.Abs(beside) < 6f)
            {
                // (as far beside the way as the two need to get by each other)
                var side = TownPath.Locate(unit.Way, other.Vehicle.Position).Side;
                var room = (other.Spec.Width + unit.Spec.Width) / 2f + Clear;
                if (MathF.Abs(side) < room)
                {
                    (unit.Right, unit.Aside) = (MathF.Max(unit.Right, 1.5f), side >= 0f ? side - room : side + room);
                }
            }
        }

        // A siren does not make a crossroads safe: the unit comes up to each no faster than it could still turn there
        // (its way may change on the way), and crosses it at that speed.
        var limit = city.Town.PlaceOf(me.Position, me.Heading) is { } at
            ? MathF.Sqrt(Crossing * Crossing + 2f * Deceleration * MathF.Max(0f, at.Distance - 4f))
            : Fast;
        var hands = SteerTo(unit, unit.Way, unit.Right > 0f ? unit.Aside : 0f, limit);
        unit.Stuck = MathF.Abs(me.Speed) < 0.5f && hands.Throttle > 0f ? unit.Stuck + seconds : 0f;

        // Where the way goes on lies behind the unit (it stands with its nose to a wall, off its way): it backs until
        // it faces the way again, not only a little.
        var turned = unit.Way.Count > 0 ? MathF.Abs(TownPath.Wrap(Leg(me.Position, unit.Way[0]) - me.Angle)) : 0f;
        if (unit.Back <= 0f && ((unit.Bumped && me.Speed >= 0f) || unit.Stuck > 2f))
        {
            // Off another unit: farther back, to the right of it afterwards, and the units set off one after the other.
            unit.Back = turned > 1.6f ? 4f : unit.Met ? 2.4f : 1.2f;
            unit.Wait = me.Bump != TownBump.Vehicle ? 0f : unit.Met ? 0.5f + 2f * (int)unit.Kind : 1.5f;
            if (unit.Met && unit.Right <= 0f)
            {
                (unit.Right, unit.Aside) = (6f, TownMap.Lane);
            }
        }

        if (unit.Back > 0f)
        {
            // (backing with the wheel the other way turns the unit toward its way; facing it, that is enough)
            unit.Back = unit.Back > 1.2f && turned < 0.5f ? 0f : unit.Back - seconds;
            return new RescueHands(-hands.Steer, 0f, me.Speed > 0.5f ? 1f : 0.7f, false, true);
        }

        if (unit.Wait > 0f)
        {
            // Backed off a vehicle: it gets a moment to drive on.
            unit.Wait -= seconds;
            return new RescueHands(hands.Steer, 0f, 1f, false);
        }

        return hands with { Act = Vector2.Distance(point, me.Position) < 9f };
    }

    // How far the point a unit drives to may move before the unit looks for a new way.
    private const float Moved = 4f;

    // How near another unit coming the other way makes a unit keep to the right.
    private const float Meeting = 55f;

    // How far ahead a standing unit is gone round, and how far beside the way.
    private const float Standing = 32f;
    private const float Clear = 1f;

    private static float Leg(Vector2 from, Vector2 to) => MathF.Atan2(to.Y - from.Y, to.X - from.X);

    // The crossroads the unit drives toward: of the ones near it, the nearest ahead of it.
    private static TownJunction Ahead(TownMap town, TownVehicle vehicle)
    {
        var near = town.Junctions.OrderBy(j => Vector2.Distance(j.Position, vehicle.Position)).Take(4).ToList();
        return near.FirstOrDefault(j => Vector2.Dot(j.Position - vehicle.Position, vehicle.Heading) > 4f) ?? near[0];
    }

    // The corners rounded, each as its angle asks: a curve through it from so far before it to so far after it that
    // the unit can take it (a longer one for the long fire engine) and its middle keeps on the road at the inside of
    // the corner; at most half the stretches beside it.
    private static List<Vector2> Rounded(List<Vector2> points, TownVehicleSpec spec)
    {
        var turning = spec.Wheelbase / MathF.Tan(spec.SteerAngle) * 1.25f;
        // (a long unit, steered toward a point ahead, cuts a corner deeper than its way does: its way cuts less)
        var inside = TownMap.Road / 2f - spec.Width / 2f + 0.5f - spec.Wheelbase / 4f;
        var rounded = new List<Vector2> { points[0] };
        for (var i = 1; i < points.Count - 1; i++)
        {
            var (p, c, n) = (points[i - 1], points[i], points[i + 1]);
            var la = Vector2.Distance(c, p);
            var lb = Vector2.Distance(n, c);
            var a = la > 0f ? (c - p) / la : Vector2.Zero;
            var b = lb > 0f ? (n - c) / lb : Vector2.Zero;
            var cosine = Math.Clamp(Vector2.Dot(a, b), -1f, 1f);
            var half = MathF.Acos(cosine) / 2f;
            var sine = MathF.Sin(2f * half);

            // The curve's tightest radius is t cos^2(half) / sin(half), and it cuts the corner t sin / 4 deep.
            var want = turning * MathF.Sin(half) / MathF.Max(0.02f, MathF.Cos(half) * MathF.Cos(half));
            var most = sine > 0.02f ? 4f * inside / sine : float.MaxValue;
            var t = MathF.Min(MathF.Min(MathF.Max(want, 0.85f * most), 1.25f * most), MathF.Min(la / 2f, lb / 2f));
            if (cosine < -0.95f || t < 0.3f)
            {
                // Back the way it came, or no room: the corner itself.
                rounded.Add(c);
                continue;
            }

            var s = c - a * t;
            var e = c + b * t;
            for (var k = 0; k <= 6; k++)
            {
                var u = k / 6f;
                rounded.Add((1 - u) * (1 - u) * s + 2 * u * (1 - u) * c + u * u * e);
            }
        }

        rounded.Add(points[^1]);
        return rounded;
    }
}
