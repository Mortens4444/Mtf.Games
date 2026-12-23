using System.Drawing;
using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>
/// The vehicles of the town from above, lit from the upper left: a soft shadow, the tyres (the front ones turned as
/// they steer), a body with rounded corners and darker sides, the glass of the cabin (the windscreen with a glint, the
/// side and rear windows), a lighter roof, the mirrors, the head lamps and the rear lamps (bright and glowing while
/// braking, white while reversing), the blinking indicators. The cars have their bodies (saloon, hatchback, estate,
/// van, taxi), the rescue units their paint and their blue lights: the police car white with blue sides, the
/// ambulance a white van with red stripes and a red cross, the fire engine a red lorry with its ladder.
/// </summary>
public sealed partial class TownView
{
    private static readonly Color HeadLamp = TownMap.Hex(0xfff6d2);
    private static readonly Color RearLamp = TownMap.Hex(0xc8221c);
    private static readonly Color BrakeLamp = TownMap.Hex(0xff2a2a);
    private static readonly Color Amber = TownMap.Hex(0xffa020);
    private static readonly Color BlueLight = TownMap.Hex(0x4aa3ff);
    private static readonly Color BlueDark = TownMap.Hex(0x1b3f73);
    private static readonly Color PoliceBlue = TownMap.Hex(0x1f4e9c);
    private static readonly Color RescueRed = TownMap.Hex(0xd32f2f);

    // Where the glass of a body is, as parts of its half length from the middle (+ ahead): the windscreen's foot, the
    // roof's front and back, the rear window's foot.
    private readonly record struct Cabin(float Windscreen, float RoofFront, float RoofBack, float RearWindow);

    private static Cabin CabinOf(TownVehicleKind kind, TownCarModel model) => kind switch
    {
        TownVehicleKind.Ambulance => new Cabin(0.8f, 0.6f, -0.97f, -0.98f),
        TownVehicleKind.PoliceCar => new Cabin(0.38f, 0.1f, -0.42f, -0.62f),
        _ => model switch
        {
            TownCarModel.Hatchback => new Cabin(0.3f, 0.04f, -0.6f, -0.84f),
            TownCarModel.Estate => new Cabin(0.36f, 0.08f, -0.76f, -0.9f),
            TownCarModel.Van => new Cabin(0.76f, 0.56f, -0.95f, -0.97f),
            TownCarModel.Suv => new Cabin(0.34f, 0.06f, -0.8f, -0.9f),
            TownCarModel.Pickup => new Cabin(0.32f, 0.05f, -0.25f, -0.32f),
            TownCarModel.Coupe => new Cabin(0.24f, -0.02f, -0.36f, -0.56f),
            _ => new Cabin(0.38f, 0.1f, -0.42f, -0.62f)
        }
    };

    /// <summary>A vehicle from above, with its lamps.</summary>
    public void DrawVehicle(TownPose pose, float length, float width, TownVehicleLook look, float time = 0f)
    {
        ArgumentNullException.ThrowIfNull(look);
        if (!Visible(pose.Position, length))
        {
            return;
        }

        var car = new Frame(pose, length / 2f, width / 2f);
        if (look.Ring is { } ring)
        {
            Circle(pose.Position, car.Half + 1.2f, Color.FromArgb(90, ring));
        }

        // A soft shadow toward the lower right.
        var shadow = new Frame(new TownPose(pose.Position + new Vector2(0.3f, 0.4f), pose.Heading), car.Half + 0.1f, car.Side + 0.1f);
        Polygon(shadow.Rounded(0.6f, 0.5f), Color.FromArgb(45, 0, 0, 0), true);
        Polygon(shadow.Rounded(0.5f, 0.4f, -0.12f), Color.FromArgb(45, 0, 0, 0), true);

        if (look.Kind == TownVehicleKind.FireEngine)
        {
            DrawFireEngine(car, look, time);
        }
        else if (look.Kind == TownVehicleKind.Bus)
        {
            DrawBus(car, look);
        }
        else
        {
            DrawCar(car, look, time);
        }

        DrawLamps(car, look, time);
    }

    private void DrawCar(Frame car, TownVehicleLook look, float time)
    {
        var cabin = CabinOf(look.Kind, look.Model);
        var half = car.Half;
        var side = car.Side;
        DrawTyres(car, look.Steer, 0.62f);

        // The body: darker at its sides, the top lighter.
        var police = look.Kind == TownVehicleKind.PoliceCar;
        var ambulance = look.Kind == TownVehicleKind.Ambulance;
        var paint = police || ambulance ? Color.White : look.Paint;
        var flank = police ? PoliceBlue : Shade(paint, 0.72f);
        var front = look.Kind == TownVehicleKind.Ambulance || look.Model == TownCarModel.Van ? 0.3f : 0.55f;
        Polygon(car.Rounded(front, 0.4f), flank, true);
        Polygon(car.Rounded(front - 0.05f, 0.35f, -0.16f), paint, true);
        if (police)
        {
            // The blue bonnet and boot lids of the Hungarian police.
            Polygon([car.At(half - 0.25f, -side + 0.25f), car.At(half - 0.25f, side - 0.25f), car.At(half * cabin.Windscreen, side - 0.22f), car.At(half * cabin.Windscreen, -side + 0.22f)], PoliceBlue, true);
        }

        if (ambulance)
        {
            // Red stripes along the sides.
            Polygon([car.At(half - 0.4f, -side), car.At(-half + 0.3f, -side), car.At(-half + 0.3f, -side + 0.22f), car.At(half - 0.4f, -side + 0.22f)], RescueRed, true);
            Polygon([car.At(half - 0.4f, side - 0.22f), car.At(-half + 0.3f, side - 0.22f), car.At(-half + 0.3f, side), car.At(half - 0.4f, side)], RescueRed, true);
        }

        if (look.Model == TownCarModel.Coupe)
        {
            // Two racing stripes from the nose to the tail.
            foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
            {
                Polygon([car.At(half - 0.05f, way * 0.12f), car.At(half - 0.05f, way * 0.32f), car.At(-half + 0.05f, way * 0.32f), car.At(-half + 0.05f, way * 0.12f)], Shade(paint, 1.35f), true);
            }
        }

        // The bonnet's crease, the cabin's glass and its roof.
        var glass = TownMap.Hex(0x22303d);
        var sideGlass = TownMap.Hex(0x2e3e4c);
        var foot = half * cabin.Windscreen;
        var roofFront = half * cabin.RoofFront;
        var roofBack = half * cabin.RoofBack;
        var rear = half * cabin.RearWindow;
        if (cabin.Windscreen < 0.6f)
        {
            Polygon([car.At(half - 0.15f, -0.08f), car.At(half - 0.15f, 0.08f), car.At(foot + 0.05f, 0.05f), car.At(foot + 0.05f, -0.05f)], Shade(paint, 1.1f), true);
        }

        Polygon([car.At(foot, -side + 0.32f), car.At(foot, side - 0.32f), car.At(roofFront, side - 0.2f), car.At(roofFront, -side + 0.2f)], glass, true);
        Polygon([car.At(foot - 0.05f, -side + 0.18f), car.At(roofFront, -side + 0.2f), car.At(roofBack, -side + 0.2f), car.At(rear + 0.1f, -side + 0.2f), car.At(rear + 0.1f, -side + 0.1f), car.At(foot - 0.1f, -side + 0.1f)], sideGlass, true);
        Polygon([car.At(foot - 0.05f, side - 0.18f), car.At(foot - 0.1f, side - 0.1f), car.At(rear + 0.1f, side - 0.1f), car.At(rear + 0.1f, side - 0.2f), car.At(roofBack, side - 0.2f), car.At(roofFront, side - 0.2f)], sideGlass, true);
        if (roofBack - rear < -0.05f || roofBack - rear > 0.05f)
        {
            Polygon([car.At(roofBack, -side + 0.2f), car.At(roofBack, side - 0.2f), car.At(rear, side - 0.32f), car.At(rear, -side + 0.32f)], glass, true);
        }

        var roof = Shade(paint, 1.06f);
        Polygon([car.At(roofFront, -side + 0.2f), car.At(roofFront, side - 0.2f), car.At(roofBack, side - 0.2f), car.At(roofBack, -side + 0.2f)], roof, true);

        // A glint on the windscreen and on the roof.
        Polygon([car.At(roofFront + 0.12f, -side + 0.45f), car.At(roofFront + 0.04f, -side + 0.75f), car.At(foot - 0.1f, -side + 0.62f), car.At(foot - 0.05f, -side + 0.42f)], Color.FromArgb(70, 255, 255, 255), true);
        Polygon([car.At(roofFront - 0.15f, -side + 0.3f), car.At(roofBack + 0.2f, -side + 0.3f), car.At(roofBack + 0.2f, -side + 0.45f), car.At(roofFront - 0.15f, -side + 0.45f)], Color.FromArgb(45, 255, 255, 255), true);

        // The mirrors at the foot of the windscreen.
        foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
        {
            Polygon([car.At(foot + 0.02f, way * side), car.At(foot + 0.02f, way * (side + 0.16f)), car.At(foot - 0.14f, way * (side + 0.16f)), car.At(foot - 0.18f, way * side)], Shade(paint, 0.8f), true);
        }

        switch (look.Model)
        {
            case TownCarModel.Suv:
                foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
                {
                    Polygon([car.At(roofFront - 0.05f, way * (side - 0.3f)), car.At(roofFront - 0.05f, way * (side - 0.22f)), car.At(roofBack + 0.05f, way * (side - 0.22f)), car.At(roofBack + 0.05f, way * (side - 0.3f))], TownMap.Hex(0x2a2a2a), true);
                }

                break;
            case TownCarModel.Pickup:
                // The open bed behind the cab, its floor ribbed, its tailgate.
                var bed = rear - 0.08f;
                Polygon([car.At(bed, -side + 0.14f), car.At(bed, side - 0.14f), car.At(-half + 0.2f, side - 0.14f), car.At(-half + 0.2f, -side + 0.14f)], TownMap.Hex(0x2e2e2e), true);
                for (var rib = bed - 0.35f; rib > -half + 0.3f; rib -= 0.35f)
                {
                    Polygon([car.At(rib + 0.04f, -side + 0.2f), car.At(rib + 0.04f, side - 0.2f), car.At(rib - 0.04f, side - 0.2f), car.At(rib - 0.04f, -side + 0.2f)], TownMap.Hex(0x3c3c3c));
                }

                break;
            case TownCarModel.Coupe:
                Polygon([car.At(-half + 0.35f, -side + 0.1f), car.At(-half + 0.35f, side - 0.1f), car.At(-half + 0.12f, side - 0.1f), car.At(-half + 0.12f, -side + 0.1f)], TownMap.Hex(0x1e1e1e), true);
                break;
        }

        switch (look.Kind)
        {
            case TownVehicleKind.PoliceCar:
                LightBar(car, (roofFront + roofBack) / 2f, side - 0.3f, look.Siren, time, BlueLight, BlueLight);
                break;
            case TownVehicleKind.Ambulance:
                var middle = (roofFront + roofBack) / 2f;
                Polygon([car.At(middle + 0.7f, -0.22f), car.At(middle + 0.7f, 0.22f), car.At(middle - 0.7f, 0.22f), car.At(middle - 0.7f, -0.22f)], RescueRed, true);
                Polygon([car.At(middle + 0.22f, -0.7f), car.At(middle + 0.22f, 0.7f), car.At(middle - 0.22f, 0.7f), car.At(middle - 0.22f, -0.7f)], RescueRed, true);
                LightBar(car, roofFront - 0.15f, side - 0.25f, look.Siren, time, BlueLight, BlueLight);
                break;
            default:
                if (look.Model == TownCarModel.Taxi)
                {
                    var sign = (roofFront + roofBack) / 2f;
                    Polygon([car.At(sign + 0.18f, -0.42f), car.At(sign + 0.18f, 0.42f), car.At(sign - 0.18f, 0.42f), car.At(sign - 0.18f, -0.42f)], TownMap.Hex(0x222222), true);
                    Polygon([car.At(sign + 0.1f, -0.34f), car.At(sign + 0.1f, 0.34f), car.At(sign - 0.1f, 0.34f), car.At(sign - 0.1f, -0.34f)], TownMap.Hex(0xfff2a0), true);
                }

                break;
        }
    }

    private void DrawFireEngine(Frame truck, TownVehicleLook look, float time)
    {
        var half = truck.Half;
        var side = truck.Side;
        DrawTyres(truck, look.Steer, 0.7f, true);
        var paint = look.Paint;
        Polygon(truck.Rounded(0.35f, 0.25f), Shade(paint, 0.7f), true);
        Polygon(truck.Rounded(0.3f, 0.2f, -0.15f), paint, true);

        // The cab in front: its windscreen and roof with the blue lights.
        var cab = half - 2.2f;
        Polygon([truck.At(half - 0.15f, -side + 0.3f), truck.At(half - 0.15f, side - 0.3f), truck.At(half - 0.55f, side - 0.2f), truck.At(half - 0.55f, -side + 0.2f)], TownMap.Hex(0x22303d), true);
        Polygon([truck.At(half - 0.55f, -side + 0.2f), truck.At(half - 0.55f, side - 0.2f), truck.At(cab, side - 0.2f), truck.At(cab, -side + 0.2f)], Shade(paint, 1.12f), true);
        LightBar(truck, half - 0.75f, side - 0.25f, look.Siren, time, BlueLight, BlueLight);

        // The body behind it: the silver roof with its lockers, the turntable and the ladder.
        Polygon([truck.At(cab - 0.15f, -side + 0.15f), truck.At(cab - 0.15f, side - 0.15f), truck.At(-half + 0.2f, side - 0.15f), truck.At(-half + 0.2f, -side + 0.15f)], TownMap.Hex(0xb9bcc0), true);
        for (var locker = cab - 0.6f; locker > -half + 0.6f; locker -= 1.3f)
        {
            Polygon([truck.At(locker, -side + 0.15f), truck.At(locker, -side + 0.4f), truck.At(locker - 1f, -side + 0.4f), truck.At(locker - 1f, -side + 0.15f)], TownMap.Hex(0x9ea2a7), true);
            Polygon([truck.At(locker, side - 0.4f), truck.At(locker, side - 0.15f), truck.At(locker - 1f, side - 0.15f), truck.At(locker - 1f, side - 0.4f)], TownMap.Hex(0x9ea2a7), true);
        }

        var turntable = -half + 2.1f;
        Circle(truck.At(turntable, 0f), 0.75f, TownMap.Hex(0x5c5f63));
        var rail = TownMap.Hex(0xe6e6e6);
        Polygon([truck.At(half - 0.6f, -0.42f), truck.At(half - 0.6f, -0.3f), truck.At(turntable, -0.3f), truck.At(turntable, -0.42f)], rail, true);
        Polygon([truck.At(half - 0.6f, 0.3f), truck.At(half - 0.6f, 0.42f), truck.At(turntable, 0.42f), truck.At(turntable, 0.3f)], rail, true);
        for (var rung = turntable + 0.4f; rung < half - 0.7f; rung += 0.45f)
        {
            Polygon([truck.At(rung + 0.05f, -0.3f), truck.At(rung + 0.05f, 0.3f), truck.At(rung - 0.05f, 0.3f), truck.At(rung - 0.05f, -0.3f)], TownMap.Hex(0xa8a8a8));
        }
    }

    // A city bus: blue, its white roof with the boxes of the air conditioning, a band of windows on both sides, the big
    // windscreen in front, the engine's grille at the back.
    private void DrawBus(Frame bus, TownVehicleLook look)
    {
        var half = bus.Half;
        var side = bus.Side;
        DrawTyres(bus, look.Steer, 0.62f);
        Polygon(bus.Rounded(0.35f, 0.3f), Shade(look.Paint, 0.7f), true);
        Polygon(bus.Rounded(0.3f, 0.25f, -0.12f), look.Paint, true);
        var glass = TownMap.Hex(0x22303d);
        Polygon([bus.At(half - 0.05f, -side + 0.25f), bus.At(half - 0.05f, side - 0.25f), bus.At(half - 0.5f, side - 0.15f), bus.At(half - 0.5f, -side + 0.15f)], glass, true);
        foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
        {
            Polygon([bus.At(half - 0.6f, way * (side - 0.1f)), bus.At(half - 0.6f, way * (side - 0.28f)), bus.At(-half + 0.8f, way * (side - 0.28f)), bus.At(-half + 0.8f, way * (side - 0.1f))], glass, true);
        }

        Polygon([bus.At(half - 0.6f, -side + 0.5f), bus.At(half - 0.6f, side - 0.5f), bus.At(-half + 0.45f, side - 0.5f), bus.At(-half + 0.45f, -side + 0.5f)], TownMap.Hex(0xeef0f2), true);
        foreach (var box in (ReadOnlySpan<float>)[half * 0.35f, -half * 0.3f])
        {
            Polygon([bus.At(box + 0.9f, -0.6f), bus.At(box + 0.9f, 0.6f), bus.At(box - 0.9f, 0.6f), bus.At(box - 0.9f, -0.6f)], TownMap.Hex(0xb9bcc0), true);
        }

        Polygon([bus.At(-half + 0.4f, -side + 0.5f), bus.At(-half + 0.4f, side - 0.5f), bus.At(-half + 0.15f, side - 0.5f), bus.At(-half + 0.15f, -side + 0.5f)], TownMap.Hex(0x2a2a2a), true);
    }

    private void DrawTyres(Frame car, float steer, float axle, bool twin = false)
    {
        var tyre = TownMap.Hex(0x1a1a1a);
        var reach = car.Half * axle;
        var turn = steer * 0.4f;
        foreach (var along in (ReadOnlySpan<float>)[reach, -reach])
        {
            foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
            {
                var middle = car.At(along, way * (car.Side - 0.1f));
                var heading = along > 0f ? TownPath.HeadingOf(TownPath.AngleOf(car.Heading) + turn) : car.Heading;
                var across = TownMap.RightOf(heading);
                var length = twin && along < 0f ? 0.95f : 0.32f;
                Polygon([middle + heading * length - across * 0.16f, middle + heading * length + across * 0.16f,
                    middle - heading * length + across * 0.16f, middle - heading * length - across * 0.16f], tyre, true);
            }
        }
    }

    private void DrawLamps(Frame car, TownVehicleLook look, float time)
    {
        var half = car.Half;
        var side = car.Side;
        var rear = look.Braking ? BrakeLamp : look.Reversing ? Color.White : RearLamp;
        foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
        {
            var inner = way * (side - 0.55f);
            var outer = way * (side - 0.15f);
            Polygon([car.At(half - 0.04f, inner), car.At(half - 0.1f, outer), car.At(half - 0.32f, outer), car.At(half - 0.24f, inner)], HeadLamp, true);
            Polygon([car.At(-half + 0.04f, inner), car.At(-half + 0.08f, outer), car.At(-half + 0.28f, outer), car.At(-half + 0.22f, inner)], rear, true);
            if (look.Braking)
            {
                Circle(car.At(-half - 0.1f, way * (side - 0.35f)), 0.42f, Color.FromArgb(60, 255, 40, 40));
            }
        }

        if (look.Flash)
        {
            // The headlamps flashed: two bright beams ahead.
            foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
            {
                Circle(car.At(half + 1.4f, way * (side - 0.35f)), 1.5f, Color.FromArgb(70, 255, 250, 210));
                Circle(car.At(half + 0.4f, way * (side - 0.35f)), 0.6f, Color.FromArgb(200, 255, 252, 230));
            }
        }

        if (look.Horn)
        {
            // The horn: arcs of sound in front of it.
            foreach (var reach in (ReadOnlySpan<float>)[1.2f, 2f, 2.8f])
            {
                var a = car.At(half + reach, -0.6f - reach * 0.35f);
                var b = car.At(half + reach + 0.35f, 0f);
                var c = car.At(half + reach, 0.6f + reach * 0.35f);
                WorldLine(a, b, HornWave, 0.14f);
                WorldLine(b, c, HornWave, 0.14f);
            }
        }

        if ((look.Indicator != 0 || look.Hazard) && time * 1.6f % 1f < 0.5f)
        {
            foreach (var way in look.Hazard ? (ReadOnlySpan<int>)[-1, 1] : [look.Indicator])
            {
                var across = way * (side - 0.05f);
                foreach (var along in (ReadOnlySpan<float>)[half - 0.15f, -half + 0.15f])
                {
                    Circle(car.At(along, across), 0.6f, Color.FromArgb(80, Amber));
                    Circle(car.At(along, across), 0.22f, Amber);
                }
            }
        }
    }

    private static readonly Color HornWave = TownMap.Hex(0xffe27a);

    // A light bar across the roof: its two halves blink in turn while the siren is on.
    private void LightBar(Frame car, float along, float reach, bool on, float time, Color left, Color right)
    {
        var first = on && time * 4f % 1f < 0.5f;
        var second = on && !first;
        Polygon([car.At(along + 0.18f, -reach), car.At(along + 0.18f, 0f), car.At(along - 0.18f, 0f), car.At(along - 0.18f, -reach)], first ? left : BlueDark, true);
        Polygon([car.At(along + 0.18f, 0f), car.At(along + 0.18f, reach), car.At(along - 0.18f, reach), car.At(along - 0.18f, 0f)], second ? right : BlueDark, true);
        if (first)
        {
            Circle(car.At(along, -reach * 0.5f), 0.85f, Color.FromArgb(50, left));
        }

        if (second)
        {
            Circle(car.At(along, reach * 0.5f), 0.85f, Color.FromArgb(50, right));
        }
    }

    private static Color Shade(Color colour, float amount) => Color.FromArgb(colour.A,
        Math.Clamp((int)(colour.R * amount), 0, 255), Math.Clamp((int)(colour.G * amount), 0, 255), Math.Clamp((int)(colour.B * amount), 0, 255));

    // The body's own frame: a point by its distance ahead of the middle and to the right of it.
    private readonly record struct Frame(TownPose Pose, float Half, float Side)
    {
        public Vector2 Heading => Pose.Heading;

        public Vector2 At(float along, float across) => Pose.Position + Pose.Heading * along + TownMap.RightOf(Pose.Heading) * across;

        // The outline with rounded corners (radius ahead and behind), drawn in by `inset` metres all round.
        public Vector2[] Rounded(float front, float back, float inset = 0f)
        {
            var half = Half + inset;
            var side = Side + inset;
            var points = new List<Vector2>(20);
            var corners = new (float Along, float Across, float Radius, float Start)[]
            {
                (half - front, side - front, front, 0f),
                (-half + back, side - back, back, MathF.PI / 2f),
                (-half + back, -side + back, back, MathF.PI),
                (half - front, -side + front, front, 3f * MathF.PI / 2f)
            };
            foreach (var (along, across, size, start) in corners)
            {
                var radius = MathF.Max(0.01f, size + inset * 0.5f);
                for (var k = 0; k <= 4; k++)
                {
                    var angle = start + k * MathF.PI / 8f;
                    points.Add(At(along + MathF.Cos(angle) * radius, across + MathF.Sin(angle) * radius));
                }
            }

            return [.. points];
        }
    }
}
