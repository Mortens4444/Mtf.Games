using Mtf.Drawing;
using Mtf.Games.General.Arcade;
using Mtf.Games.Interfaces;
using System.Drawing;

namespace Mtf.Games.F1;

/// <summary>
/// Drawing of the race. The world is 100 x 100 units, scaled to the window and centered in it;
/// the sky, the grass and the road fill the rest of the window too.
/// </summary>
public partial class F1GameEngine
{
    // Chase camera, in world units: the horizon and the line the rear wheels of the player car stand on.
    private const float HorizonY = 36f;
    private const float PlayerGroundY = 94f;
    private const float CameraDistance = 16f; // Segments between the camera and the rear of the player car
    private const float CameraZoom = 1.4f;
    private const float ChaseBendGain = 3f;
    private const float DrawDistance = 150f;
    private const float DetailDistance = 70f;
    private const float FogStart = 50f;
    private const int FogLevels = 6;
    private const float MaxFog = 0.8f;

    // Top-down camera
    private const float TopDownRowsPerSegment = 2.5f;
    private const float TopDownBendGain = 1.5f;

    private const int StripeLength = 3;
    private const int DashLength = 4;
    private const int BendBehind = 16;
    private const float KmhPerSpeed = 205f;

    private static readonly Color GrassLight = Color.FromArgb(78, 162, 62);
    private static readonly Color GrassDark = Color.FromArgb(62, 140, 50);
    private static readonly Color AsphaltLight = Color.FromArgb(110, 110, 116);
    private static readonly Color AsphaltDark = Color.FromArgb(101, 101, 107);
    private static readonly Color CurbRed = Color.FromArgb(210, 35, 35);
    private static readonly Color CurbWhite = Color.FromArgb(240, 240, 240);
    private static readonly Color LineWhite = Color.FromArgb(235, 235, 235);
    private static readonly Color Haze = Color.FromArgb(190, 212, 228);
    private static readonly Color Shadow = Color.FromArgb(80, 0, 0, 0);
    private static readonly Color TrunkColor = Color.FromArgb(105, 70, 40);
    private static readonly Color LeafDark = Color.FromArgb(30, 105, 40);
    private static readonly Color LeafMid = Color.FromArgb(48, 132, 52);
    private static readonly Color LeafLight = Color.FromArgb(88, 165, 72);
    private static readonly Color PineDark = Color.FromArgb(22, 82, 48);
    private static readonly Color PineLight = Color.FromArgb(38, 108, 62);
    private static readonly Color TireColor = Color.FromArgb(28, 28, 30);
    private static readonly Color TireTop = Color.FromArgb(62, 62, 66);
    private static readonly Color CarbonColor = Color.FromArgb(45, 45, 50);
    private static readonly Color BrakeLightOn = Color.FromArgb(255, 45, 45);
    private static readonly Color BrakeLightOff = Color.FromArgb(110, 15, 15);
    private static readonly Color FarHills = Color.FromArgb(128, 160, 192);
    private static readonly Color NearHills = Color.FromArgb(82, 136, 98);
    private static readonly Color Cloud = Color.FromArgb(230, 255, 255, 255);
    private static readonly Color Smoke = Color.FromArgb(170, 90, 90, 90);
    private static readonly Color HudPanel = Color.FromArgb(150, 0, 0, 0);
    private static readonly Color HudBarBack = Color.FromArgb(70, 70, 70);
    private static readonly Color GantryColor = Color.FromArgb(30, 30, 34);
    private static readonly Color LightOff = Color.FromArgb(60, 20, 20);
    private static readonly Color OilColor = Color.FromArgb(18, 18, 24);
    private static readonly Color OilSheen = Color.FromArgb(140, 130, 90, 210);
    private static readonly Color PotholeRim = Color.FromArgb(150, 146, 140);
    private static readonly Color PotholeHole = Color.FromArgb(30, 26, 24);
    private static readonly Color CheckerBlack = Color.FromArgb(20, 20, 20);
    private static readonly Color PostColor = Color.FromArgb(70, 70, 78);

    private static readonly Color[] SkyBands =
    [
        Color.FromArgb(48, 118, 205),
        Color.FromArgb(72, 140, 216),
        Color.FromArgb(100, 162, 226),
        Color.FromArgb(132, 184, 234),
        Color.FromArgb(162, 202, 238),
        Color.FromArgb(185, 214, 240)
    ];

    private readonly List<(float Depth, F1Car? Car, RoadsideTree? Tree)> sceneObjects = [];

    // The lateral bend of the road ahead and behind the player, relative to the direction the player car points to.
    private float[] bend = [];
    private int bendBaseDistance;
    private float bendSlope;

    // The view of the current frame: world units to pixels.
    private float viewScale;
    private float viewOffsetX;
    private float viewOffsetY;
    private float screenWidth;
    private float screenHeight;
    private float shake;

    /// <summary>
    /// Height of one row of the grass, the curbs and the road, in pixels. A window has plenty of pixels,
    /// a host with few of them (a terminal) draws every pixel row to keep the road smooth.
    /// </summary>
    protected virtual float RowStepPixels => 2f;

    private void DrawGame()
    {
        PrepareView();
        ComputeBend();

        if (CameraMode == F1CameraMode.Chase)
        {
            DrawChaseScene();
        }
        else
        {
            DrawTopDownScene();
        }

        if (currentCountdown > 0 || goFramesRemaining > 0)
        {
            DrawStartLights();
        }

        DrawHud();
    }

    private void PrepareView()
    {
        screenWidth = gameContext.ScreenWidth;
        screenHeight = gameContext.ScreenHeight;
        viewScale = MathF.Min(screenWidth / WorldWidth, screenHeight / WorldHeight);
        viewOffsetX = (screenWidth - WorldWidth * viewScale) / 2f;
        viewOffsetY = (screenHeight - WorldHeight * viewScale) / 2f;

        // The curbs rumble, the grass shakes the car.
        shake = 0f;
        if (currentCountdown == 0 && !crashed)
        {
            float amplitude = isOffRoad ? 0.5f * playerCar.Speed : isOnCurb ? 0.25f : 0f;
            if (bumpFrames > 0)
            {
                amplitude = MathF.Max(amplitude, 1.2f * bumpFrames / BumpDuration);
            }

            shake = frame % 2 == 0 ? amplitude : -amplitude;
        }
    }

    private float ScreenX(float worldX) => viewOffsetX + worldX * viewScale;

    private float ScreenY(float worldY) => viewOffsetY + (worldY + shake) * viewScale;

    private float CurveAt(int distance)
    {
        int index = Math.Clamp(distance - road[0].Distance, 0, road.Count - 1);
        return road[index].Curve;
    }

    // Integrates the curvature twice, so a corner bends the road ahead more and more.
    private void ComputeBend()
    {
        int ahead = (int)DrawDistance + 2;
        int size = BendBehind + ahead + 1;
        if (bend.Length != size)
        {
            bend = new float[size];
        }

        bendBaseDistance = (int)MathF.Floor(playerCar.DistanceTraveled);

        float slope = 0f;
        float position = 0f;
        bend[BendBehind] = 0f;
        for (int k = 0; k < ahead; k++)
        {
            slope += CurveAt(bendBaseDistance + k);
            position += slope;
            bend[BendBehind + k + 1] = position;
        }

        bendSlope = CurveAt(bendBaseDistance);
        slope = bendSlope;
        position = 0f;
        for (int k = 0; k < BendBehind; k++)
        {
            slope -= CurveAt(bendBaseDistance - k);
            position -= slope;
            bend[BendBehind - k - 1] = position;
        }
    }

    // The bend at a depth relative to the player, without the direction the road has under the player car:
    // the camera looks along the road.
    private float BendAt(float depth)
    {
        float position = playerCar.DistanceTraveled - bendBaseDistance + depth;
        float index = Math.Clamp(position + BendBehind, 0f, bend.Length - 1.001f);
        int i = (int)index;
        float value = bend[i] + (bend[i + 1] - bend[i]) * (index - i);
        return value - bendSlope * position;
    }

    private (float Left, float Right) RoadEdgesAt(float distance)
    {
        float position = Math.Clamp(distance - road[0].Distance, 0f, road.Count - 1f);
        int i = (int)position;
        int j = Math.Min(i + 1, road.Count - 1);
        float t = position - i;

        return (Lerp(road[i].Left, road[j].Left, t), Lerp(road[i].Right, road[j].Right, t));
    }

    private static float ChaseGroundY(float depth) =>
        HorizonY + (PlayerGroundY - HorizonY) * CameraDistance / (depth + CameraDistance);

    private static float ChaseScale(float depth) =>
        CameraZoom * CameraDistance / (depth + CameraDistance);

    private static float ChaseDepthAtRow(float worldY) =>
        (PlayerGroundY - HorizonY) * CameraDistance / (worldY - HorizonY) - CameraDistance;

    private float ChaseScreenX(float lateral, float depth) =>
        ScreenX(WorldWidth / 2f + (lateral - cameraX + ChaseBendGain * BendAt(depth)) * ChaseScale(depth));

    private float TopDownScreenX(float lateral, float depth) =>
        ScreenX(lateral + TopDownBendGain * BendAt(depth));

    private float TopDownScreenY(float depth) =>
        ScreenY(PlayerScreenY - depth * TopDownRowsPerSegment);

    private static float TopDownDepthAtRow(float worldY) =>
        (PlayerScreenY - worldY) / TopDownRowsPerSegment;

    private void DrawChaseScene()
    {
        DrawSky();
        DrawGround(chase: true);
        DrawHazards(chase: true);
        DrawChaseObjects();
    }

    private void DrawTopDownScene()
    {
        DrawGround(chase: false);
        DrawHazards(chase: false);

        float playerDistance = playerCar.DistanceTraveled;
        foreach (var opponent in opponents)
        {
            DrawTopDownCar(opponent, opponent.DistanceTraveled - playerDistance);
        }

        DrawTopDownCar(playerCar, 0f);
        DrawTopDownTrees();

        if (crashed)
        {
            float x = TopDownScreenX(playerCar.X + playerCar.Width / 2f, 1.5f);
            DrawSmoke(x, TopDownScreenY(1.5f), viewScale);
        }
    }

    private void DrawSky()
    {
        float horizon = ScreenY(HorizonY);
        if (horizon <= 0f)
        {
            return;
        }

        float band = horizon / SkyBands.Length;
        for (int i = 0; i < SkyBands.Length; i++)
        {
            gameContext.DrawBox(0f, MathF.Floor(i * band), screenWidth, MathF.Ceiling(band) + 1f, true, SkyBands[i]);
        }

        DrawClouds();
        DrawHillLayer(0.25f, 7f, 4f, 0.045f, 0f, FarHills);
        DrawHillLayer(0.5f, 3f, 2.2f, 0.08f, 2.1f, NearHills);
    }

    private void DrawClouds()
    {
        const float pattern = 240f;

        for (int i = 0; i < 6; i++)
        {
            float x = Wrap(i * 40f + i % 2 * 13f - backgroundScroll * 0.15f, pattern) - 70f;
            float y = 6f + i * 7 % 5 * 3.5f;
            if (y > HorizonY - 8f)
            {
                continue;
            }

            float px = ScreenX(x);
            float py = ScreenY(y);
            float r = (2.2f + i % 3 * 0.6f) * viewScale;

            gameContext.DrawDisc(px, py, r, true, Cloud);
            gameContext.DrawDisc(px - 1.6f * r, py + 0.35f * r, 0.75f * r, true, Cloud);
            gameContext.DrawDisc(px + 1.5f * r, py + 0.3f * r, 0.8f * r, true, Cloud);
            gameContext.DrawDisc(px + 0.6f * r, py - 0.45f * r, 0.8f * r, true, Cloud);
        }
    }

    private void DrawHillLayer(float parallax, float baseHeight, float amplitude, float frequency, float phase, Color color)
    {
        const float columnPixels = 6f;
        float horizon = ScreenY(HorizonY);

        for (float px = 0f; px < screenWidth; px += columnPixels)
        {
            float worldX = (px - viewOffsetX) / viewScale + backgroundScroll * parallax;
            float x = worldX * frequency + phase;
            float ridge = 0.55f * MathF.Sin(x) + 0.3f * MathF.Sin(2.3f * x + 1.7f) + 0.15f * MathF.Sin(5.1f * x + 0.4f);
            float height = (baseHeight + amplitude * ridge) * viewScale;

            gameContext.DrawBox(px, horizon - height, columnPixels, height + 1f, true, color);
        }
    }

    private void DrawGround(bool chase)
    {
        float top = chase ? MathF.Max(0f, MathF.Floor(ScreenY(HorizonY))) : 0f;

        for (float py = top; py < screenHeight; py += RowStepPixels)
        {
            float worldY = (py + RowStepPixels / 2f - viewOffsetY) / viewScale - shake;
            float depth = chase
                ? (worldY - HorizonY > 0.01f ? ChaseDepthAtRow(worldY) : float.MaxValue)
                : TopDownDepthAtRow(worldY);

            DrawGroundRow(py, depth, chase);
        }
    }

    private void DrawGroundRow(float py, float depth, bool chase)
    {
        float distance = playerCar.DistanceTraveled + depth;
        int fog = chase ? FogLevel(depth) : 0;

        // Far away the stripes would flicker: the rows are drawn with the average colors there.
        bool detailed = !chase || depth < DetailDistance;
        bool stripe = IsStripe(distance, StripeLength);

        var grass = detailed ? (stripe ? GrassDark : GrassLight) : Blend(GrassLight, GrassDark, 0.5f);
        gameContext.DrawBox(0f, py, screenWidth, RowStepPixels, true, Fog(grass, fog));

        if (chase && depth > DrawDistance)
        {
            return;
        }

        var (left, right) = RoadEdgesAt(distance);
        float unit = (chase ? ChaseScale(depth) : 1f) * viewScale;
        float xLeft = chase ? ChaseScreenX(left, depth) : TopDownScreenX(left, depth);
        float xRight = xLeft + (right - left) * unit;

        if (xRight < 0f || xLeft > screenWidth)
        {
            return;
        }

        var curb = detailed ? (stripe ? CurbRed : CurbWhite) : Blend(CurbRed, CurbWhite, 0.5f);
        gameContext.DrawBox(xLeft, py, xRight - xLeft, RowStepPixels, true, Fog(curb, fog));

        float curbWidth = CurbWidth * unit;
        var asphalt = detailed && stripe ? AsphaltDark : AsphaltLight;
        gameContext.DrawBox(xLeft + curbWidth, py, xRight - xLeft - 2f * curbWidth, RowStepPixels, true, Fog(asphalt, fog));

        if (!detailed)
        {
            return;
        }

        if (distance >= RaceDistance - FinishLineLength && distance < RaceDistance)
        {
            DrawCheckeredRow(py, xLeft + curbWidth, xRight - curbWidth, distance);
            return;
        }

        var white = Fog(LineWhite, fog);
        float line = MathF.Max(1f, 0.6f * unit);
        gameContext.DrawBox(xLeft + curbWidth + 0.5f * unit, py, line, RowStepPixels, true, white);
        gameContext.DrawBox(xRight - curbWidth - 0.5f * unit - line, py, line, RowStepPixels, true, white);

        if (IsStripe(distance, DashLength))
        {
            float dash = MathF.Max(1f, 0.8f * unit);
            gameContext.DrawBox((xLeft + xRight - dash) / 2f, py, dash, RowStepPixels, true, white);
        }
    }

    private void DrawChaseObjects()
    {
        sceneObjects.Clear();
        float playerDistance = playerCar.DistanceTraveled;

        int first = Math.Max(0, (int)MathF.Ceiling(playerDistance - 4f) - road[0].Distance);
        for (int i = first; i < road.Count; i++)
        {
            float depth = road[i].Distance - playerDistance;
            if (depth > DrawDistance)
            {
                break;
            }

            foreach (var tree in road[i].Trees)
            {
                sceneObjects.Add((depth, null, tree));
            }
        }

        foreach (var opponent in opponents)
        {
            float depth = opponent.DistanceTraveled - playerDistance;
            if (depth > -4f && depth < DrawDistance)
            {
                sceneObjects.Add((depth, opponent, null));
            }
        }

        sceneObjects.Add((0f, playerCar, null));

        // Neither a car nor a tree: the finish gantry.
        float finishDepth = RaceDistance - FinishLineLength / 2f - playerDistance;
        if (finishDepth > -3f && finishDepth < DrawDistance)
        {
            sceneObjects.Add((finishDepth, null, null));
        }

        // Painter's algorithm: the far objects first.
        sceneObjects.Sort((a, b) => b.Depth.CompareTo(a.Depth));

        foreach (var (depth, car, tree) in sceneObjects)
        {
            if (tree != null)
            {
                DrawChaseTree(tree, depth);
            }
            else if (car != null)
            {
                DrawChaseCar(car, depth);
            }
            else
            {
                DrawFinishGantry(depth);
            }
        }

        if (crashed)
        {
            float unit = ChaseScale(1.5f) * viewScale;
            float x = ChaseScreenX(playerCar.X + playerCar.Width / 2f, 1.5f);
            DrawSmoke(x, ScreenY(ChaseGroundY(1.5f)) - 3f * unit, unit);
        }
    }

    private void DrawChaseTree(RoadsideTree tree, float depth)
    {
        float unit = ChaseScale(depth) * viewScale * tree.Size;
        if (unit < 0.2f)
        {
            return;
        }

        float x = ChaseScreenX(tree.X, depth);
        if (x + 6f * unit < 0f || x - 6f * unit > screenWidth)
        {
            return;
        }

        float ground = ScreenY(ChaseGroundY(depth));
        int fog = FogLevel(depth);

        gameContext.DrawBox(x - 3.5f * unit, ground - 0.5f * unit, 7f * unit, unit, true, Shadow);

        if (tree.Kind == TreeKind.Pine)
        {
            DrawPine(x, ground, unit, fog);
        }
        else
        {
            DrawRoundTree(x, ground, unit, fog);
        }
    }

    private void DrawRoundTree(float x, float ground, float unit, int fog)
    {
        gameContext.DrawBox(x - 0.7f * unit, ground - 6f * unit, 1.4f * unit, 6f * unit, true, Fog(TrunkColor, fog));
        gameContext.DrawDisc(x - 2.4f * unit, ground - 7f * unit, 3f * unit, true, Fog(LeafDark, fog));
        gameContext.DrawDisc(x + 2.4f * unit, ground - 7.2f * unit, 3f * unit, true, Fog(LeafDark, fog));
        gameContext.DrawDisc(x, ground - 9f * unit, 4f * unit, true, Fog(LeafMid, fog));
        gameContext.DrawDisc(x - 1.2f * unit, ground - 10.2f * unit, 2.2f * unit, true, Fog(LeafLight, fog));
    }

    private void DrawPine(float x, float ground, float unit, int fog)
    {
        gameContext.DrawBox(x - 0.6f * unit, ground - 3f * unit, 1.2f * unit, 3f * unit, true, Fog(TrunkColor, fog));

        float top = ground - 2.2f * unit;
        for (int tier = 0; tier < 4; tier++)
        {
            float width = (8f - tier * 1.8f) * unit;
            top -= 2.6f * unit;
            var color = Fog(tier % 2 == 0 ? PineDark : PineLight, fog);

            gameContext.DrawBox(x - width / 2f, top, width, 3.4f * unit, true, color);
            gameContext.DrawBox(x - width * 0.3f, top - 0.6f * unit, width * 0.6f, 0.7f * unit, true, color);
        }

        gameContext.DrawBox(x - 0.6f * unit, top - 2f * unit, 1.2f * unit, 1.6f * unit, true, Fog(PineDark, fog));
    }

    private void DrawChaseCar(F1Car car, float depth)
    {
        int fog = FogLevel(depth);

        float shadowTop = ScreenY(ChaseGroundY(depth + car.Height + 0.1f));
        float shadowBottom = ScreenY(ChaseGroundY(depth - 0.15f));
        float shadowLeft = ChaseScreenX(car.X - 0.3f, depth + 1.5f);
        float shadowRight = ChaseScreenX(car.X + car.Width + 0.3f, depth + 1.5f);
        gameContext.DrawBox(shadowLeft, shadowTop, shadowRight - shadowLeft, shadowBottom - shadowTop, true, Shadow);

        float yaw = CarYaw(car);
        float left = ChaseScreenX(car.X, depth);
        float right = ChaseScreenX(car.X + car.Width, depth);
        float bottom = ScreenY(ChaseGroundY(depth));
        float top = ScreenY(ChaseGroundY(depth + car.Height));
        if (gameContext is IVehicleSpriteCanvas sprites && sprites.TryDrawVehicle("f1_sprites",
            new RectangleF(left, top - (right - left) * 0.25f, right - left, bottom - top + (right - left) * 0.25f),
            180 + Math.Clamp(yaw * 8, -8, 8), 0, car.SteeringDirection, (int)car.DistanceTraveled & 3))
        {
            return;
        }

        foreach (var part in F1CarModel.Parts)
        {
            DrawChasePart(car, depth, part, PartLateralOffset(part, yaw, car.SteeringDirection), fog);
        }
    }

    private void DrawChasePart(F1Car car, float depth, F1CarModel.Part part, float lateralOffset, int fog)
    {
        float rearDepth = depth + part.Rear;
        float frontDepth = depth + part.Front;
        float left = car.X + part.Left + lateralOffset;
        float right = car.X + part.Right + lateralOffset;
        var color = PartColor(car, part.Paint);

        if (part.Paint == F1CarModel.Paint.Helmet)
        {
            float centerDepth = (rearDepth + frontDepth) / 2f;
            float helmetUnit = ChaseScale(centerDepth) * viewScale;
            float centerX = ChaseScreenX((left + right) / 2f, centerDepth);
            float centerY = ScreenY(ChaseGroundY(centerDepth)) - (part.Bottom + part.Top) / 2f * helmetUnit;
            float radius = (right - left) / 2f * helmetUnit;

            gameContext.DrawDisc(centerX, centerY, radius, true, Fog(color, fog));
            gameContext.DrawBox(centerX - radius, centerY - 0.15f * radius, 2f * radius, 0.35f * radius, true, Fog(car.BodyColor, fog));
            return;
        }

        float rearUnit = ChaseScale(rearDepth) * viewScale;
        float rearGround = ScreenY(ChaseGroundY(rearDepth));
        float rearLeft = ChaseScreenX(left, rearDepth);
        float rearRight = ChaseScreenX(right, rearDepth);
        float rearTop = rearGround - part.Top * rearUnit;
        float rearBottom = rearGround - part.Bottom * rearUnit;

        // The camera is above the car: the top of a part shows above its rear side.
        float frontTop = ScreenY(ChaseGroundY(frontDepth)) - part.Top * ChaseScale(frontDepth) * viewScale;
        if (frontTop < rearTop - 0.5f)
        {
            float topLeft = (rearLeft + ChaseScreenX(left, frontDepth)) / 2f;
            float topRight = (rearRight + ChaseScreenX(right, frontDepth)) / 2f;
            gameContext.DrawBox(topLeft, frontTop, topRight - topLeft, rearTop - frontTop, true, Fog(TopColor(part.Paint, color), fog));
        }

        gameContext.DrawBox(rearLeft, rearTop, rearRight - rearLeft, rearBottom - rearTop, true, Fog(color, fog));

        // A rolling tread line on the tires.
        if (part.Paint == F1CarModel.Paint.Tire)
        {
            float phase = car.DistanceTraveled * 0.37f % 1f;
            float y = rearTop + phase * (rearBottom - rearTop);
            gameContext.DrawBox(rearLeft, y, rearRight - rearLeft, MathF.Max(1f, 0.2f * rearUnit), true, Fog(TireTop, fog));
        }
    }

    private void DrawTopDownCar(F1Car car, float depth)
    {
        float yaw = CarYaw(car);
        if (gameContext is IVehicleSpriteCanvas sprites)
        {
            float center = TopDownScreenX(car.X + car.Width / 2, depth);
            float top = TopDownScreenY(depth + car.Height);
            float length = TopDownScreenY(depth) - top;
            if (sprites.TryDrawVehicle("f1_top_sprites",
                new RectangleF(center - length / 2, top, length, length), 180, 0, 0, 0))
            {
                return;
            }
        }

        float shadowOffset = 0.6f * viewScale;

        // The shadow follows the shape of the car.
        foreach (var part in F1CarModel.TopDownParts)
        {
            var (x, top, width, height) = TopDownPartBounds(car, depth, part, yaw);
            gameContext.DrawBox(x + shadowOffset, top + shadowOffset, width, height, true, Shadow);
        }

        foreach (var part in F1CarModel.TopDownParts)
        {
            var (x, top, width, height) = TopDownPartBounds(car, depth, part, yaw);
            var color = PartColor(car, part.Paint);

            if (part.Paint == F1CarModel.Paint.Helmet)
            {
                gameContext.DrawDisc(x + width / 2f, top + height / 2f, width / 2f, true, color);
            }
            else
            {
                var topColor = part.Paint == F1CarModel.Paint.Tire ? color : TopColor(part.Paint, color);
                gameContext.DrawBox(x, top, width, height, true, topColor);
            }
        }
    }

    private (float X, float Top, float Width, float Height) TopDownPartBounds(F1Car car, float depth, F1CarModel.Part part, float yaw)
    {
        float left = car.X + part.Left + PartLateralOffset(part, yaw, car.SteeringDirection);
        float rear = depth + part.Rear;
        float front = depth + part.Front;
        float top = TopDownScreenY(front);

        return (
            TopDownScreenX(left, (rear + front) / 2f),
            top,
            (part.Right - part.Left) * viewScale,
            TopDownScreenY(rear) - top);
    }

    private void DrawTopDownTrees()
    {
        float playerDistance = playerCar.DistanceTraveled;
        float nearest = TopDownDepthAtRow((screenHeight - viewOffsetY) / viewScale) - 2f;
        float farthest = TopDownDepthAtRow(-viewOffsetY / viewScale) + 2f;
        int first = Math.Max(0, (int)MathF.Floor(playerDistance + nearest) - road[0].Distance);

        for (int i = first; i < road.Count; i++)
        {
            float depth = road[i].Distance - playerDistance;
            if (depth > farthest)
            {
                break;
            }

            foreach (var tree in road[i].Trees)
            {
                float x = TopDownScreenX(tree.X, depth);
                float y = TopDownScreenY(depth);
                float r = 3.6f * tree.Size * viewScale;

                gameContext.DrawDisc(x + 0.35f * r, y + 0.35f * r, r, true, Shadow);
                if (tree.Kind == TreeKind.Pine)
                {
                    gameContext.DrawDisc(x, y, r * 0.85f, true, PineDark);
                    gameContext.DrawDisc(x - 0.1f * r, y - 0.1f * r, r * 0.6f, true, PineLight);
                    gameContext.DrawDisc(x - 0.2f * r, y - 0.2f * r, r * 0.3f, true, LeafMid);
                }
                else
                {
                    gameContext.DrawDisc(x, y, r, true, LeafDark);
                    gameContext.DrawDisc(x - 0.2f * r, y - 0.2f * r, r * 0.68f, true, LeafMid);
                    gameContext.DrawDisc(x - 0.4f * r, y - 0.4f * r, r * 0.3f, true, LeafLight);
                }
            }
        }
    }

    private void DrawSmoke(float x, float y, float unit)
    {
        float puff = (frame % 6) * 0.15f * unit;
        gameContext.DrawDisc(x, y, 3f * unit + puff, true, Smoke);
        gameContext.DrawDisc(x - 2.5f * unit, y - 1.5f * unit, 2.2f * unit + puff, true, Smoke);
        gameContext.DrawDisc(x + 2.2f * unit, y - 2.5f * unit, 2.5f * unit, true, Smoke);
        gameContext.DrawDisc(x + 0.5f * unit, y - 4.5f * unit, 2f * unit + puff, true, Smoke);
    }

    private void DrawHud()
    {
        string speedText = $"{playerCar.Speed * KmhPerSpeed:0} km/h";
        string passedText = $"Passed: {carsPassed}";
        var textSize = MeasureText(speedText);

        float margin = screenHeight * 0.015f;
        float padding = textSize.Height * 0.25f;
        float barHeight = textSize.Height * 0.3f;
        float panelWidth = MathF.Max(MathF.Max(textSize.Width, MeasureText(passedText).Width), screenWidth * 0.14f) + 2f * padding;
        float panelHeight = textSize.Height + barHeight + 3f * padding;
        float barWidth = panelWidth - 2f * padding;
        float barY = margin + 2f * padding + textSize.Height;

        // Speed
        float speedFill = Math.Clamp(playerCar.Speed / MaxPlayerSpeed, 0f, 1f);
        var speedColor = speedFill < 0.65f ? Color.LimeGreen : speedFill < 0.85f ? Color.Gold : Color.OrangeRed;
        gameContext.DrawBox(margin, margin, panelWidth, panelHeight, true, HudPanel);
        gameContext.DrawLabel(margin + padding, margin + padding, speedText, FontType.Normal, Color.White);
        gameContext.DrawBox(margin + padding, barY, barWidth, barHeight, true, HudBarBack);
        gameContext.DrawBox(margin + padding, barY, barWidth * speedFill, barHeight, true, speedColor);

        // Overtakes and the way to the finish
        float right = screenWidth - margin - panelWidth;
        float progress = Math.Clamp(playerCar.DistanceTraveled / RaceDistance, 0f, 1f);
        gameContext.DrawBox(right, margin, panelWidth, panelHeight, true, HudPanel);
        gameContext.DrawLabel(right + padding, margin + padding, passedText, FontType.Normal, Color.White);
        gameContext.DrawBox(right + padding, barY, barWidth, barHeight, true, HudBarBack);
        gameContext.DrawBox(right + padding, barY, barWidth * progress, barHeight, true, Color.DeepSkyBlue);

        string? warning = playerCar.SlipFrames > 0 ? "SLIDING!" : isOffRoad ? "OFF TRACK" : null;
        if (warning != null && currentCountdown == 0 && frame / 6 % 2 == 0)
        {
            float warningWidth = MeasureText(warning).Width;
            var warningColor = playerCar.SlipFrames > 0 ? Color.Orange : Color.Yellow;
            gameContext.DrawLabel((screenWidth - warningWidth) / 2f, margin + padding, warning, FontType.Normal, warningColor);
        }
    }

    private void DrawStartLights()
    {
        // Three columns of two lights: one more red column for every count, all of them green at the start.
        int lit = currentCountdown > 0 ? 4 - currentCountdown : 3;
        bool go = currentCountdown == 0;

        float unit = viewScale;
        float centerX = screenWidth / 2f;
        float top = ScreenY(7f);
        float columnGap = 7f * unit;
        float width = 3f * columnGap;
        float height = 13f * unit;

        gameContext.DrawBox(0f, top + 1f * unit, screenWidth, 1.5f * unit, true, GantryColor);
        gameContext.DrawBox(centerX - width / 2f, top, width, height, true, GantryColor);

        for (int column = 0; column < 3; column++)
        {
            float x = centerX + (column - 1) * columnGap;
            var color = go ? Color.LimeGreen : column < lit ? Color.Red : LightOff;

            gameContext.DrawDisc(x, top + 3.5f * unit, 2.3f * unit, true, color);
            gameContext.DrawDisc(x, top + 9.5f * unit, 2.3f * unit, true, color);
        }

        string text = go ? "GO!" : currentCountdown.ToString(System.Globalization.CultureInfo.InvariantCulture);
        gameContext.ShowOnMiddleOfScreen(text, FontType.Big, 0);
    }

    // The car turns: its front moves to one side and its rear to the other. An oil slick makes it fishtail.
    private static float CarYaw(F1Car car)
    {
        if (car.IsAI)
        {
            return 0f;
        }

        float yaw = car.LateralSpeed * 0.35f;
        if (car.SlipFrames > 0)
        {
            yaw += MathF.Sin(car.SlipFrames * 0.45f) * 1.3f * car.SlipFrames / F1Car.SlipDuration;
        }

        return yaw;
    }

    private static float PartLateralOffset(F1CarModel.Part part, float yaw, int steeringDirection)
    {
        const float halfLength = F1Car.CarLength / 2f;
        float offset = yaw * ((part.Rear + part.Front) / 2f - halfLength) / halfLength;

        return part.Steers ? offset + steeringDirection * 0.2f : offset;
    }

    private void DrawHazards(bool chase)
    {
        float playerDistance = playerCar.DistanceTraveled;
        float farthest = chase ? DrawDistance : TopDownDepthAtRow(-viewOffsetY / viewScale) + 2f;
        int first = Math.Max(0, (int)MathF.Floor(playerDistance - 12f) - road[0].Distance);

        for (int i = first; i < road.Count; i++)
        {
            float depth = road[i].Distance - playerDistance;
            if (depth > farthest)
            {
                break;
            }

            foreach (var hazard in road[i].Hazards)
            {
                int fog = chase ? FogLevel(depth) : 0;
                if (hazard.Kind == HazardKind.Oil)
                {
                    DrawGroundBlob(chase, hazard.X, depth, hazard.HalfWidth, hazard.HalfLength, hazard.X, Fog(OilColor, fog));
                    DrawGroundBlob(chase, hazard.X - 0.25f * hazard.HalfWidth, depth + 0.1f * hazard.HalfLength, 0.45f * hazard.HalfWidth, 0.45f * hazard.HalfLength, hazard.X + 1f, OilSheen);
                }
                else
                {
                    DrawGroundBlob(chase, hazard.X, depth, hazard.HalfWidth, hazard.HalfLength, hazard.X, Fog(PotholeRim, fog));
                    DrawGroundBlob(chase, hazard.X, depth + 0.1f * hazard.HalfLength, 0.7f * hazard.HalfWidth, 0.65f * hazard.HalfLength, hazard.X + 2f, Fog(PotholeHole, fog));
                }
            }
        }
    }

    // A flat, slightly irregular ellipse on the road, drawn in slices along its length.
    private void DrawGroundBlob(bool chase, float centerX, float depth, float halfWidth, float halfLength, float seed, Color color)
    {
        const int slices = 6;
        if (chase && depth - halfLength <= 1f - CameraDistance)
        {
            return;
        }

        for (int i = 0; i < slices; i++)
        {
            float near = depth + halfLength * (2f * i / slices - 1f);
            float far = depth + halfLength * (2f * (i + 1) / slices - 1f);
            float middle = (2f * i + 1f) / slices - 1f;
            float width = halfWidth * MathF.Sqrt(MathF.Max(0f, 1f - middle * middle)) * (0.85f + 0.15f * MathF.Sin(i * 2.1f + seed));
            float sliceDepth = (near + far) / 2f;

            float bottom = chase ? ScreenY(ChaseGroundY(near)) : TopDownScreenY(near);
            float top = chase ? ScreenY(ChaseGroundY(far)) : TopDownScreenY(far);
            float left = chase ? ChaseScreenX(centerX - width, sliceDepth) : TopDownScreenX(centerX - width, sliceDepth);
            float right = chase ? ChaseScreenX(centerX + width, sliceDepth) : TopDownScreenX(centerX + width, sliceDepth);

            gameContext.DrawBox(left, top, right - left, MathF.Max(1f, bottom - top), true, color);
        }
    }

    private void DrawCheckeredRow(float py, float left, float right, float distance)
    {
        const int squares = 12;
        float size = (right - left) / squares;
        int row = (int)MathF.Floor((distance - (RaceDistance - FinishLineLength)) * 2f);

        gameContext.DrawBox(left, py, right - left, RowStepPixels, true, Color.White);
        for (int i = row & 1; i < squares; i += 2)
        {
            gameContext.DrawBox(left + i * size, py, size, RowStepPixels, true, CheckerBlack);
        }
    }

    // Two posts beside the road and a checkered banner above it.
    private void DrawFinishGantry(float depth)
    {
        float unit = ChaseScale(depth) * viewScale;
        float ground = ScreenY(ChaseGroundY(depth));
        int fog = FogLevel(depth);
        var (left, right) = RoadEdgesAt(playerCar.DistanceTraveled + depth);

        const float postWidth = 1.2f;
        float leftPost = ChaseScreenX(left - 2f, depth);
        float rightPost = ChaseScreenX(right + 2f - postWidth, depth);
        float postPixels = postWidth * unit;
        var postColor = Fog(PostColor, fog);
        gameContext.DrawBox(leftPost, ground - 12f * unit, postPixels, 12f * unit, true, postColor);
        gameContext.DrawBox(rightPost, ground - 12f * unit, postPixels, 12f * unit, true, postColor);

        const int columns = 24;
        float bannerLeft = leftPost;
        float bannerWidth = rightPost + postPixels - leftPost;
        float bannerTop = ground - 12.5f * unit;
        float half = 1.5f * unit;
        float square = bannerWidth / columns;
        var black = Fog(CheckerBlack, fog);

        gameContext.DrawBox(bannerLeft, bannerTop, bannerWidth, 2f * half, true, Fog(Color.White, fog));
        for (int row = 0; row < 2; row++)
        {
            for (int column = row; column < columns; column += 2)
            {
                gameContext.DrawBox(bannerLeft + column * square, bannerTop + row * half, square, half, true, black);
            }
        }
    }

    private SizeF MeasureText(string text)
    {
        if (gameContext is ITextMeasureContext measure)
        {
            return measure.MeasureText(text, FontType.Normal);
        }

        float scale = MathF.Max(1f, screenHeight / 300f);
        return new SizeF(text.Length * 7f * scale, 14f * scale);
    }

    private static Color PartColor(F1Car car, F1CarModel.Paint paint) => paint switch
    {
        F1CarModel.Paint.Body => car.BodyColor,
        F1CarModel.Paint.BodyDark => Blend(car.BodyColor, Color.Black, 0.4f),
        F1CarModel.Paint.Tire => TireColor,
        F1CarModel.Paint.Light => car.IsBraking ? BrakeLightOn : BrakeLightOff,
        F1CarModel.Paint.Helmet => car.HelmetColor,
        _ => CarbonColor
    };

    private static Color TopColor(F1CarModel.Paint paint, Color color) =>
        paint == F1CarModel.Paint.Tire ? TireTop : Blend(color, Color.White, 0.18f);

    private static int FogLevel(float depth)
    {
        if (depth <= FogStart)
        {
            return 0;
        }

        return Math.Clamp((int)MathF.Ceiling((depth - FogStart) / (DrawDistance - FogStart) * FogLevels), 0, FogLevels);
    }

    private static Color Fog(Color color, int level) =>
        level == 0 ? color : Blend(color, Haze, MaxFog * level / FogLevels);

    private static Color Blend(Color from, Color to, float amount) => Color.FromArgb(
        from.A,
        (int)(from.R + (to.R - from.R) * amount),
        (int)(from.G + (to.G - from.G) * amount),
        (int)(from.B + (to.B - from.B) * amount));

    private static bool IsStripe(float distance, int length) => ((int)MathF.Floor(distance / length) & 1) == 0;

    private static float Lerp(float from, float to, float amount) => from + (to - from) * amount;

    private static float Wrap(float value, float length) => (value % length + length) % length;
}
