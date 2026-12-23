using System.Drawing;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace Mtf.Games.Town;

/// <summary>
/// The scenery and the moments of a town as compact JSON, for a host that shows the town in a web page (three.js, a
/// HybridWebView). Places are in metres to the centimetre, x to the east and z to the south, as on the map; colours
/// are "#rrggbb" (with the alpha in front, "#aarrggbb", when it is not full); the rows of the many things are arrays
/// of numbers in a fixed order, so a moment of a town with its traffic stays a few kilobytes. The order of every row
/// is written at the method.
/// </summary>
public static class TownSceneJson
{
    // The bits of the flags of a vehicle of a moment.
    private const int Braking = 1;
    private const int Reversing = 2;
    private const int Hazard = 4;
    private const int Flash = 8;
    private const int Siren = 16;
    private const int Driven = 32;

    // The bits of the flags of a figure.
    private const int Waving = 1;
    private const int Lying = 2;
    private const int Walking = 4;

    /// <summary>
    /// The scenery:
    /// <c>{"extent":[left,top,width,height],"bounds":[...],
    /// "ground":[{"kind":"Road","points":[x,z,...],"triangles":[a,b,c,...]},...],
    /// "buildings":[[x,z,facingX,facingZ,width,depth,height,"#wall","#roof",flat],...],
    /// "trees":[x,z,...],
    /// "signs":[["Stop",x,z,facingX,facingZ,height,"text"],...],
    /// "signals":[[x,z,facingX,facingZ,junction,arm],...],
    /// "shelters":[[x,z,headingX,headingZ,length,depth],...],
    /// "rails":[[x,z,...],...],
    /// "places":[["name",x,z,building],...],
    /// "crossings":[[train, wayX,wayZ,postX,postZ,pivotX,pivotZ,armX,armZ, (the same of the other way)],...]}</c>:
    /// the rail crossings (1 a train's level crossing with lamps and half barriers, 0 a tram's), each with its two ways
    /// onto it, the post on the right of each way, the pivot of its barrier and the way the barrier lies when it is down.
    /// </summary>
    public static string Write(TownScenery scenery)
    {
        ArgumentNullException.ThrowIfNull(scenery);
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream))
        {
            json.WriteStartObject();
            Box(json, "extent", scenery.Extent);
            Box(json, "bounds", scenery.Bounds);
            json.WriteStartArray("ground");
            foreach (var surface in scenery.Ground)
            {
                json.WriteStartObject();
                json.WriteString("kind", surface.Kind.ToString());
                json.WriteStartArray("points");
                foreach (var point in surface.Points)
                {
                    Number(json, point.X);
                    Number(json, point.Y);
                }

                json.WriteEndArray();
                json.WriteStartArray("triangles");
                foreach (var index in surface.Triangles)
                {
                    json.WriteNumberValue(index);
                }

                json.WriteEndArray();
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartArray("buildings");
            foreach (var building in scenery.Buildings)
            {
                json.WriteStartArray();
                Number(json, building.X);
                Number(json, building.Z);
                Unit(json, building.Facing);
                Number(json, building.Width);
                Number(json, building.Depth);
                Number(json, building.Height);
                json.WriteStringValue(Colour(building.Wall));
                json.WriteStringValue(Colour(building.Roof));
                json.WriteNumberValue(building.FlatRoof ? 1 : 0);
                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteStartArray("trees");
            foreach (var tree in scenery.Trees)
            {
                Number(json, tree.X);
                Number(json, tree.Y);
            }

            json.WriteEndArray();
            json.WriteStartArray("signs");
            foreach (var sign in scenery.Signs)
            {
                json.WriteStartArray();
                json.WriteStringValue(sign.Kind.ToString());
                Point(json, sign.Position);
                Unit(json, sign.Facing);
                Number(json, sign.Height);
                json.WriteStringValue(sign.Text);
                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteStartArray("signals");
            foreach (var signal in scenery.Signals)
            {
                json.WriteStartArray();
                Point(json, signal.Position);
                Unit(json, signal.Facing);
                json.WriteNumberValue(signal.Junction);
                json.WriteNumberValue(signal.Arm);
                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteStartArray("shelters");
            foreach (var shelter in scenery.Shelters)
            {
                json.WriteStartArray();
                Point(json, shelter.Position);
                Unit(json, shelter.Heading);
                Number(json, shelter.Length);
                Number(json, shelter.Depth);
                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteStartArray("rails");
            foreach (var rail in scenery.Rails)
            {
                json.WriteStartArray();
                foreach (var point in rail)
                {
                    Point(json, point);
                }

                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteStartArray("places");
            foreach (var place in scenery.Places)
            {
                json.WriteStartArray();
                json.WriteStringValue(place.Name);
                Point(json, place.Position);
                json.WriteNumberValue(place.Building);
                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteStartArray("crossings");
            foreach (var crossing in scenery.RailCrossings)
            {
                json.WriteStartArray();
                json.WriteNumberValue(crossing.Line.Kind == TownRailKind.Train ? 1 : 0);
                foreach (var (way, post, pivot, arm) in crossing.Approaches())
                {
                    Unit(json, way);
                    Point(json, post);
                    Point(json, pivot);
                    Unit(json, arm);
                }

                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }

    /// <summary>
    /// A moment:
    /// <c>{"time":t,"view":"Inside","eye":[x,z,headingX,headingZ,height],"indicators":0|1,"blue":0|1,
    /// "vehicles":[[id,"Kind","Model",x,z,headingX,headingZ,length,width,"#paint",speed,steer,indicator,flags],...],
    /// "lights":["Green","Red",...],
    /// "figures":[[x,z,height,"#clothes",flags,headingX,headingZ],...],
    /// "beacons":[[x,z,"#colour"],...],"fires":[[building,flame],...],
    /// "ladders":[[footX,footZ,footHeight,topX,topZ,topHeight],...],"jets":[[fromX,fromZ,toX,toZ,height],...],
    /// "crossings":[["Red",leftLit,rightLit,barrier],...]}</c>: the light of every rail crossing (Off, White, Red), its
    /// two lamps lit (1) or not, and how far its barriers are down (0 up, 1 down), in the order of the scenery's.
    /// The flags of a vehicle: 1 braking, 2 reversing, 4 the hazard lights, 8 the headlamps flashed, 16 the blue
    /// lights, 32 the player drives it; "indicators" and "blue" tell whether the blinking lamps that are on are lit now.
    /// The flags of a figure: 1 waving, 2 lying, 4 walking.
    /// </summary>
    public static string Write(TownMoment moment)
    {
        ArgumentNullException.ThrowIfNull(moment);
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream))
        {
            json.WriteStartObject();
            json.WritePropertyName("time");
            json.WriteNumberValue(Math.Round(moment.Time, 3));
            json.WriteString("view", moment.View.ToString());
            json.WriteStartArray("eye");
            Point(json, moment.Eye.Position);
            Unit(json, moment.Eye.Heading);
            Number(json, moment.Eye.Height);
            json.WriteEndArray();
            json.WriteNumber("indicators", moment.IndicatorsLit ? 1 : 0);
            json.WriteNumber("blue", moment.BlueLit ? 1 : 0);
            json.WriteStartArray("vehicles");
            foreach (var vehicle in moment.Vehicles)
            {
                json.WriteStartArray();
                json.WriteNumberValue(vehicle.Id);
                json.WriteStringValue(vehicle.Kind.ToString());
                json.WriteStringValue(vehicle.Model.ToString());
                Point(json, vehicle.Position);
                Unit(json, vehicle.Heading);
                Number(json, vehicle.Length);
                Number(json, vehicle.Width);
                json.WriteStringValue(Colour(vehicle.Paint));
                Number(json, vehicle.Speed);
                Number(json, vehicle.Steer);
                json.WriteNumberValue(vehicle.Indicator);
                json.WriteNumberValue((vehicle.Braking ? Braking : 0) | (vehicle.Reversing ? Reversing : 0) | (vehicle.Hazard ? Hazard : 0) |
                    (vehicle.Flash ? Flash : 0) | (vehicle.Siren ? Siren : 0) | (vehicle.Driven ? Driven : 0));
                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteStartArray("lights");
            foreach (var light in moment.Lights)
            {
                json.WriteStringValue(light.ToString());
            }

            json.WriteEndArray();
            json.WriteStartArray("figures");
            foreach (var figure in moment.Figures)
            {
                json.WriteStartArray();
                Point(json, figure.Point);
                Number(json, figure.Height);
                json.WriteStringValue(Colour(figure.Clothes));
                json.WriteNumberValue((figure.Waving ? Waving : 0) | (figure.Lying ? Lying : 0) | (figure.Walking ? Walking : 0));
                Unit(json, figure.Heading);
                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteStartArray("beacons");
            foreach (var beacon in moment.Beacons)
            {
                json.WriteStartArray();
                Point(json, beacon.Point);
                json.WriteStringValue(Colour(beacon.Colour));
                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteStartArray("fires");
            foreach (var fire in moment.Fires)
            {
                json.WriteStartArray();
                json.WriteNumberValue(fire.Building);
                Number(json, fire.Flame);
                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteStartArray("ladders");
            foreach (var ladder in moment.Ladders)
            {
                json.WriteStartArray();
                Point(json, ladder.Foot);
                Number(json, ladder.FootHeight);
                Point(json, ladder.Top);
                Number(json, ladder.TopHeight);
                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteStartArray("jets");
            foreach (var jet in moment.Jets)
            {
                json.WriteStartArray();
                Point(json, jet.From);
                Point(json, jet.To);
                Number(json, jet.Height);
                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteStartArray("crossings");
            foreach (var crossing in moment.Crossings)
            {
                json.WriteStartArray();
                json.WriteStringValue(crossing.Light.ToString());
                json.WriteNumberValue(crossing.LeftLit ? 1 : 0);
                json.WriteNumberValue(crossing.RightLit ? 1 : 0);
                json.WriteNumberValue(Math.Round(crossing.Barrier, 3));
                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }

    /// <summary>A colour as "#rrggbb", or "#aarrggbb" when it is not opaque.</summary>
    public static string Colour(Color colour) => colour.A == 255
        ? string.Create(CultureInfo.InvariantCulture, $"#{colour.R:x2}{colour.G:x2}{colour.B:x2}")
        : string.Create(CultureInfo.InvariantCulture, $"#{colour.A:x2}{colour.R:x2}{colour.G:x2}{colour.B:x2}");

    // A length or a place to the centimetre.
    private static void Number(Utf8JsonWriter json, float value) => json.WriteNumberValue(Math.Round(value, 2));

    private static void Point(Utf8JsonWriter json, Vector2 point)
    {
        Number(json, point.X);
        Number(json, point.Y);
    }

    // A way to the thousandth.
    private static void Unit(Utf8JsonWriter json, Vector2 way)
    {
        json.WriteNumberValue(Math.Round(way.X, 3));
        json.WriteNumberValue(Math.Round(way.Y, 3));
    }

    private static void Box(Utf8JsonWriter json, string name, RectangleF box)
    {
        json.WriteStartArray(name);
        Number(json, box.X);
        Number(json, box.Y);
        Number(json, box.Width);
        Number(json, box.Height);
        json.WriteEndArray();
    }
}
