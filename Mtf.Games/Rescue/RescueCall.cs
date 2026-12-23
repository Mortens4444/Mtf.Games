using Mtf.Games.Town;
using System.Numerics;

namespace Mtf.Games.Rescue;

/// <summary>The kinds of the alarms.</summary>
public enum RescueCallKind
{
    Fire,
    Accident,
    Thief
}

/// <summary>Where an accident is: the injured waits, is being loaded, or is aboard the ambulance.</summary>
public enum RescueStage
{
    Waiting,
    Loading,
    Aboard
}

/// <summary>The tool the fire engine works with.</summary>
public enum RescueTool
{
    /// <summary>The water cannon: puts the fire out.</summary>
    Water,

    /// <summary>The turntable ladder: brings the people at the windows down.</summary>
    Ladder
}

/// <summary>
/// A person at a window of a burning house, waiting for the ladder: the window's place on the street side wall
/// (just out of it), its height over the street, its floor, and the way the wall runs there.
/// </summary>
public sealed class RescueTrapped(Vector2 window, float height, int floor, Vector2? wall = null)
{
    public Vector2 Window { get; } = window;

    /// <summary>The way the wall of the window runs (a unit vector): along its street.</summary>
    public Vector2 Wall { get; } = wall ?? Vector2.UnitY;

    public float Height { get; } = height;

    public int Floor { get; } = floor;

    public bool Rescued { get; internal set; }
}

/// <summary>How an alarm ended.</summary>
public enum RescueEnd
{
    Open,
    Done,
    Missed
}

/// <summary>
/// An alarm of the rescue game. A fire in a house: the fire engine stopped near it puts it out with its hose (the
/// action button held). An accident at a kerb: the ambulance stopped beside the injured takes them in, then brings them
/// to the hospital's bay. A thief runs from crossroads to crossroads along the streets, away from the police car, which
/// catches them by reaching them. Done in time: points, more the sooner; missed: points lost.
/// </summary>
public sealed class RescueCall
{
    internal RescueCall(int id, RescueCallKind kind, Vector2 position, float patience = 1f)
    {
        Id = id;
        Kind = kind;
        Position = position;
        Total = SecondsOf(kind) * patience;
        Left = Total;
    }

    public int Id { get; }

    public RescueCallKind Kind { get; }

    public Vector2 Position { get; internal set; }

    /// <summary>The seconds given to do it: more in a bigger town.</summary>
    public float Total { get; }

    /// <summary>The seconds left to do it.</summary>
    public float Left { get; internal set; }

    public RescueEnd End { get; internal set; }

    /// <summary>The seconds an ended alarm is still shown.</summary>
    public float Shown { get; internal set; } = 3f;

    /// <summary>The burning house.</summary>
    public TownBuilding? Building { get; internal init; }

    /// <summary>How much the fire still burns, from 100 to 0.</summary>
    public float Flame { get; internal set; } = 100f;

    /// <summary>The people at the windows of the burning house.</summary>
    public IReadOnlyList<RescueTrapped> Trapped { get; internal init; } = [];

    /// <summary>The people still at the windows.</summary>
    public IEnumerable<RescueTrapped> Waiting => Trapped.Where(person => !person.Rescued);

    public RescueStage Stage { get; internal set; }

    public float Load { get; internal set; }

    /// <summary>The place the thief runs to now: the next crossroads, or a point of a bend on the way to it.</summary>
    public Vector2? To { get; internal set; }

    /// <summary>The points of the thief's way after <see cref="To"/>, as far as the next crossroads.</summary>
    internal List<Vector2> Trail { get; } = [];

    /// <summary>The heading of the running thief.</summary>
    public Vector2 Heading { get; internal set; } = Vector2.UnitX;

    public bool Open => End == RescueEnd.Open;

    /// <summary>The unit that answers the alarm.</summary>
    public RescueKind Unit => UnitOf(Kind);

    public static RescueKind UnitOf(RescueCallKind kind) => kind switch
    {
        RescueCallKind.Fire => RescueKind.Fire,
        RescueCallKind.Accident => RescueKind.Ambulance,
        _ => RescueKind.Police
    };

    public static float SecondsOf(RescueCallKind kind) => kind switch
    {
        RescueCallKind.Fire => 100f,
        RescueCallKind.Accident => 140f,
        _ => 110f
    };

    public static int PointsOf(RescueCallKind kind) => kind switch
    {
        RescueCallKind.Fire => 300,
        RescueCallKind.Accident => 400,
        _ => 350
    };
}

/// <summary>A unit of the rescue game: its vehicle, and what it does now.</summary>
public sealed class RescueUnit(RescueKind kind, TownVehicle vehicle)
{
    public RescueKind Kind { get; } = kind;

    public TownVehicle Vehicle { get; } = vehicle ?? throw new ArgumentNullException(nameof(vehicle));

    /// <summary>The accident whose injured it carries, or null.</summary>
    public int? Carrying { get; internal set; }

    /// <summary>Its hose is at work.</summary>
    public bool Spraying { get; internal set; }

    /// <summary>It ran into something in the last step.</summary>
    public bool Bumped { get; internal set; }

    /// <summary>The way the machine drives it along, eaten as it is passed.</summary>
    internal List<Vector2> Way { get; set; } = [];

    /// <summary>The point of the way eaten last, or null on a new way.</summary>
    internal Vector2? Passed { get; set; }

    /// <summary>The fire engine's tool: the water cannon or the ladder.</summary>
    public RescueTool Tool { get; set; }

    /// <summary>How far the ladder is raised toward its window, from 0 (lying on the engine) to 1 (at the window).</summary>
    public float Ladder { get; internal set; }

    /// <summary>The window the ladder is raised to, or null.</summary>
    public RescueTrapped? LadderTarget { get; internal set; }

    /// <summary>The seconds the person has climbed down the raised ladder.</summary>
    public float Climb { get; internal set; }

    /// <summary>Where the ladder turns on the engine: behind its cab.</summary>
    public Vector2 LadderBase => Vehicle.Position - Vehicle.Heading * (Spec.Length / 2f - 2.6f);

    internal float Stuck { get; set; }

    internal float Back { get; set; }

    /// <summary>The seconds the machine still waits after it backed off a vehicle.</summary>
    internal float Wait { get; set; }

    /// <summary>The seconds the machine still keeps beside its way, <see cref="Aside"/> metres to the right of it.</summary>
    internal float Right { get; set; }

    internal float Aside { get; set; }

    /// <summary>It ran into another unit in the last step.</summary>
    internal bool Met { get; set; }

    /// <summary>The seconds the unit, driven by the machine, has pushed against a car of the traffic.</summary>
    internal float Jam { get; set; }

    /// <summary>The seconds the unit, driven by the machine, has stood off the road.</summary>
    internal float Lost { get; set; }

    public TownVehicleSpec Spec => Vehicle.Spec;

    public static TownVehicleSpec SpecOf(RescueKind kind) => kind switch
    {
        RescueKind.Fire => TownVehicleSpec.FireEngine,
        RescueKind.Police => TownVehicleSpec.PoliceCar,
        _ => TownVehicleSpec.Ambulance
    };
}
