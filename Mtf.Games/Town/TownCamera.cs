namespace Mtf.Games.Town;

/// <summary>
/// How the town games show the town: from above, with the north up or with the heading up, from higher up, or from
/// the driver's seat.
/// </summary>
public enum TownCamera
{
    /// <summary>From above, the north up: the town stands still and the car turns.</summary>
    NorthUp,

    /// <summary>From above, the car's heading up: the town turns under the car, as through a windscreen.</summary>
    HeadingUp,

    /// <summary>From higher up, the north up: more of the town, farther ahead.</summary>
    Overview,

    /// <summary>From the driver's seat, in perspective, over the bonnet and the dashboard.</summary>
    Inside
}

/// <summary>
/// The camera of the views from above: it follows a vehicle a little ahead of it (farther in the overview), and in the
/// heading up view it turns the town smoothly under it. V in the games steps through the views (<see cref="Next"/>).
/// </summary>
public sealed class TownFollowCamera
{
    private System.Numerics.Vector2 middle;
    private float turn;
    private bool placed;

    /// <summary>The view kept in the host's settings under the name, or the fallback.</summary>
    public static TownCamera Load(object? context, string name, TownCamera fallback) =>
        context is Interfaces.IGameSettings settings && Enum.TryParse<TownCamera>(settings.ReadSetting(name), out var kept) && Enum.IsDefined(kept)
            ? kept
            : fallback;

    /// <summary>Keeps the view in the host's settings under the name, when the host keeps settings.</summary>
    public static void Save(object? context, string name, TownCamera camera)
    {
        if (context is Interfaces.IGameSettings settings)
        {
            settings.WriteSetting(name, camera.ToString());
        }
    }

    /// <summary>The next view after one, round.</summary>
    public static TownCamera Next(TownCamera camera) => (TownCamera)(((int)camera + 1) % 4);

    /// <summary>The words of a view for the banner of the games.</summary>
    public static string Describe(TownCamera camera) => camera switch
    {
        TownCamera.HeadingUp => "View: heading up (V: next view)",
        TownCamera.Overview => "View: overview (V: next view)",
        TownCamera.Inside => "View: the driver's seat (V: next view)",
        _ => "View: north up (V: next view)"
    };

    /// <summary>Puts the camera over a point at once.</summary>
    public void Place(System.Numerics.Vector2 point)
    {
        middle = point;
        placed = true;
    }

    /// <summary>
    /// Aims the view from above at the vehicle for this frame: <paramref name="metres"/> metres of the field's
    /// height are seen in the close views, 200 in the overview.
    /// </summary>
    public void Aim(TownView view, System.Drawing.RectangleF field, TownVehicle vehicle, TownCamera camera, int screenHeight, float metres = 72f)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(vehicle);
        var overview = camera == TownCamera.Overview;
        var ahead = vehicle.Position + vehicle.Heading * Math.Clamp(vehicle.Speed * (overview ? 2.5f : 0.9f), -4f, overview ? 40f : 14f);
        middle = placed ? System.Numerics.Vector2.Lerp(middle, ahead, 0.12f) : ahead;
        placed = true;
        turn = camera == TownCamera.HeadingUp ? turn + TownPath.Wrap(TownView.HeadingUp(vehicle.Heading) - turn) * 0.15f : 0f;
        var scale = overview ? MathF.Max(0.8f, screenHeight / 200f) : MathF.Max(1.4f, screenHeight / metres);
        view.Begin(field, middle, scale, turn);
    }
}
