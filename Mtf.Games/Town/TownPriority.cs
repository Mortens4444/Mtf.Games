using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>
/// A car at a crossroads, as the right of way sees it: the arm it arrives by and the arm it leaves by.
/// </summary>
public readonly record struct TownMove(int From, int Exit);

/// <summary>
/// Who goes first at a crossroads of any number of arms (the Hungarian KRESZ, right-hand traffic). Two cars clash when
/// their ways through the crossroads cross or end in the same lane. Between two clashing cars: (1) the arms' rank (a
/// main road over an unsigned arm over a give way or a STOP sign; a red light waits for all); (2) of equal rank, the one
/// turning left gives way to the one coming against it (from the arm about straight ahead); (3) else the one with the
/// other on its right gives way: at a crossroads of six arms to every arm on its right.
/// </summary>
public static class TownPriority
{
    // How far apart the ways of two cars must stay: about two car widths.
    private const float Room = 1.3f * TownMap.Lane;

    public static bool Clash(TownJunction junction, TownMove a, TownMove b)
    {
        ArgumentNullException.ThrowIfNull(junction);

        // One behind the other: the first goes first.
        if (a.From == b.From || a.Exit == b.Exit)
        {
            return true;
        }

        var p = junction.PathOf(a.From, a.Exit);
        var q = junction.PathOf(b.From, b.Exit);
        for (var i = 1; i < p.Length; i++)
        {
            for (var j = 1; j < q.Length; j++)
            {
                if (Cross(p[i - 1], p[i], q[j - 1], q[j]))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Whether the ways of two cars come closer than two car widths anywhere.</summary>
    public static bool TooClose(TownJunction junction, TownMove a, TownMove b)
    {
        ArgumentNullException.ThrowIfNull(junction);
        var p = Samples(junction.PathOf(a.From, a.Exit));
        var q = Samples(junction.PathOf(b.From, b.Exit));
        return p.Any(x => q.Any(y => Vector2.Distance(x, y) < Room));
    }

    /// <summary>
    /// Whether car a gives way to car b (they clash). The controls are the crossroads' arms', the lights (green or not)
    /// are given for a lit crossroads only, both by the arms' numbers.
    /// </summary>
    public static bool GivesWay(TownJunction junction, TownMove a, TownMove b, IReadOnlyList<TownControl> controls, IReadOnlyList<bool>? green = null)
    {
        ArgumentNullException.ThrowIfNull(junction);
        ArgumentNullException.ThrowIfNull(controls);
        if (green is not null)
        {
            if (green[a.From] != green[b.From])
            {
                return !green[a.From];
            }
        }
        else
        {
            var rankA = Rank(controls[a.From]);
            var rankB = Rank(controls[b.From]);
            if (rankA != rankB)
            {
                return rankA < rankB;
            }
        }

        // The one turning left lets the oncoming car pass.
        if (junction.Opposite(a.From, b.From))
        {
            return junction.TurnOf(a.From, a.Exit) is TownTurn.Left or TownTurn.UTurn && junction.TurnOf(b.From, b.Exit) is not (TownTurn.Left or TownTurn.UTurn);
        }

        // The rule of the right hand: b comes from a's right.
        return junction.FromRight(a.From, b.From);
    }

    /// <summary>
    /// The order the cars go in: groups of indices that go together. Null when the first cars give way to each
    /// other round (a deadlock).
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<int>>? Order(TownJunction junction, IReadOnlyList<TownMove> cars, IReadOnlyList<TownControl> controls, IReadOnlyList<bool>? green = null)
    {
        ArgumentNullException.ThrowIfNull(junction);
        ArgumentNullException.ThrowIfNull(cars);
        var left = Enumerable.Range(0, cars.Count).ToList();
        var steps = new List<IReadOnlyList<int>>();
        var lights = green?.ToArray();
        while (left.Count > 0)
        {
            var may = left.Where(i => (lights is null || lights[cars[i].From]) &&
                !left.Any(j => j != i && Clash(junction, cars[i], cars[j]) && GivesWay(junction, cars[i], cars[j], controls, lights))).ToList();
            var go = new List<int>();
            foreach (var i in may)
            {
                if (go.All(j => !Clash(junction, cars[i], cars[j])))
                {
                    go.Add(i);
                }
            }

            if (go.Count == 0)
            {
                return steps.Count == 0 ? null : steps;
            }

            steps.Add(go);
            left.RemoveAll(go.Contains);
            if (lights is not null && left.All(i => !lights[cars[i].From]))
            {
                // The lights change.
                lights = [.. lights.Select(light => !light)];
            }
        }

        return steps;
    }

    /// <summary>The controls of a crossroads' arms by their numbers.</summary>
    public static TownControl[] ControlsOf(TownJunction junction)
    {
        ArgumentNullException.ThrowIfNull(junction);
        return [.. Enumerable.Range(0, junction.SlotCount).Select(junction.ControlOf)];
    }

    /// <summary>Which arms of a lit crossroads have green at the time, by their numbers; null without lights.</summary>
    public static bool[]? GreenOf(TownJunction junction, float time)
    {
        ArgumentNullException.ThrowIfNull(junction);
        return junction.Lights ? [.. Enumerable.Range(0, junction.SlotCount).Select(arm => TownMap.LightOf(junction, arm, time) == TownLight.Green)] : null;
    }

    private static int Rank(TownControl control) => control switch
    {
        TownControl.Main => 2,
        TownControl.None => 1,
        _ => 0
    };

    private static List<Vector2> Samples(Vector2[] path)
    {
        var points = new List<Vector2> { path[0] };
        for (var i = 1; i < path.Length; i++)
        {
            foreach (var u in (ReadOnlySpan<float>)[0.5f, 1f])
            {
                points.Add(Vector2.Lerp(path[i - 1], path[i], u));
            }
        }

        return points;
    }

    private static bool Cross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        static float Side(Vector2 p, Vector2 q, Vector2 r) => MathF.Sign((q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X));
        return Side(a, b, c) * Side(a, b, d) < 0 && Side(c, d, a) * Side(c, d, b) < 0;
    }
}
