using Mtf.Drawing.Render;
using Mtf.Games.General;
using Mtf.Games.General.Arcade;
using Mtf.Games.Interfaces;
using System.Drawing;

namespace Mtf.Games.F1;

public class F1GameEngine : GameEngineBase
{
    private const int MaxTrafficCars = 3;
    private const int MinTrafficSpawnDistance = 50;
    private const int MaxTrafficSpawnDistance = 65;
    private const int MinTrafficSpawnInterval = 90;
    private const int MaxTrafficSpawnInterval = 150;
    private const float BasePlayerSpeed = 1.0f;
    private const float MinPlayerSpeed = 0.5f;
    private const float MaxPlayerSpeed = 1.65f;
    private const float Acceleration = 0.02f;
    private const float Braking = 0.03f;
    private const float SpeedRecovery = 0.025f;
    private const int ChaseHorizonY = 12;
    private const float HorizonRoadScale = 0.20f;

    private int trafficSpawnCountdown;

    public const int PlayerScreenY = 70;
    private const int WorldWidth = 100;
    private const int WorldHeight = 100;
   
    private const int RoadBehind = 60;
    private const int RoadAhead = 70;
    private const int PlayerStartX = 46; // Near center
    private const int CountdownFrames = 30; // Frames per countdown number (30 fps = 1 second)

    private RoadGenerator roadGenerator = null!;
    private List<RoadSegment> roadAhead = null!;
    private F1Car playerCar = null!;
    private List<F1Car> opponents = null!;
    private int totalDistance;
    private int playerPosition; // 1 = 1st place, 4 = 4th place
    private int countdownFramesRemaining; // Frames until next countdown number
    private int currentCountdown; // 0 = not started, 1 = "1", 2 = "2", 3 = "3", 4 = "Go", 5 = racing
    public F1GameEngine(
        IGameContext? gameContext,
        F1CameraMode cameraMode = F1CameraMode.TopDown)
        : base(gameContext)
    {
        CameraMode = cameraMode;
    }

    public F1CameraMode CameraMode { get; set; }

    public void ToggleCameraMode()
    {
        CameraMode = CameraMode == F1CameraMode.TopDown
            ? F1CameraMode.Chase
            : F1CameraMode.TopDown;
    }

    protected override void StartNewGame()
    {
        roadGenerator = new RoadGenerator();
        roadAhead = [];

        // Generate initial road ahead
        for (int distance = -RoadBehind; distance <= RoadAhead; distance++)
        {
            roadAhead.Add(roadGenerator.GenerateNextSegment(distance));
        }

        playerCar = new F1Car(PlayerStartX, isAI: false);
        opponents = [];
        trafficSpawnCountdown = Random.Shared.Next(30, 46);

        totalDistance = 0;
        inGame = true;
        message = string.Empty;
        currentCountdown = 3; // Start showing "3"
        countdownFramesRemaining = CountdownFrames;
    }

    public override IButtonStates? GameMoment()
    {
        if (!inGame)
        {
            return null;
        }

        var buttonStates = gameContext.GetButtonStates();
        if (buttonStates == null)
        {
            return null;
        }

        // Handle countdown
        if (currentCountdown <= 4)
        {
            countdownFramesRemaining--;
            if (countdownFramesRemaining <= 0)
            {
                currentCountdown--;
                countdownFramesRemaining = CountdownFrames;

                if (currentCountdown < 0)
                {
                    currentCountdown = 5; // Start racing
                }
            }

            // Draw countdown and return early (no game logic during countdown)
            DrawCountdown();
            return buttonStates;
        }

        // Only process game logic after countdown is done
        // Handle player input (steering)
        if (buttonStates.IsLeftButtonPressed())
        {
            playerCar.X = Math.Max(0, playerCar.X - 3);
        }

        if (buttonStates.IsRightButtonPressed())
        {
            playerCar.X = Math.Min(WorldWidth - playerCar.Width, playerCar.X + 3);
        }

        UpdatePlayerSpeed(buttonStates);
        playerCar.UpdatePosition();
        playerCar.SetScreenY(PlayerScreenY);
        totalDistance = (int)playerCar.DistanceTraveled;
        UpdateRoad();

        var playerRoadSegment = GetRoadSegmentAtCarPosition(playerCar);
        if (playerRoadSegment != null &&
            !playerRoadSegment.IsCarOnRoad(playerCar.X, playerCar.Width))
        {
            Lost();
            return null;
        }

        if (!UpdateTraffic())
        {
            return null;
        }

        // Check if player lapped (very advanced player)
        if (totalDistance > 10000)
        {
            Won();
            return null;
        }

        // Calculate player position
        CalculatePlayerPosition();

        // Draw game
        DrawGame();

        return buttonStates;
    }

    private float RenderScale => Math.Min(
        gameContext.ScreenWidth / (float)WorldWidth,
        gameContext.ScreenHeight / (float)WorldHeight);

    private float OffsetX => (gameContext.ScreenWidth - WorldWidth * RenderScale) / 2f;
    private float OffsetY => (gameContext.ScreenHeight - WorldHeight * RenderScale) / 2f;

    private int MapX(int x) => (int)Math.Round(OffsetX + x * RenderScale);
    private int MapY(int y) => (int)Math.Round(OffsetY + y * RenderScale);

    private void DrawWorldBox(int x, int y, int width, int height, bool fill, Color color)
    {
        int screenX = MapX(x);
        int screenY = MapY(y);
        int screenWidth = MapX(x + width) - screenX;
        int screenHeight = MapY(y + height) - screenY;

        gameContext.DrawBox(screenX, screenY, screenWidth, screenHeight, fill, color);
    }

    private bool UpdateTraffic()
    {
        for (int i = opponents.Count - 1; i >= 0; i--)
        {
            var opponent = opponents[i];
            opponent.UpdatePosition();

            float depth = opponent.DistanceTraveled - playerCar.DistanceTraveled;

            int screenY = CameraMode == F1CameraMode.Chase
                ? GetChaseScreenY(depth)
                : PlayerScreenY + (int)Math.Round(-depth);

            opponent.SetScreenY(screenY);

            // Remove cars that have left the visible area.
            if (screenY > WorldHeight + 45 || screenY + opponent.Height < 0)
            {
                opponents.RemoveAt(i);
                continue;
            }

            // Look ahead to anticipate upcoming curves.
            var steeringSegment = GetRoadSegmentAtDistance(
                opponent.DistanceTraveled + 6);

            if (steeringSegment != null)
            {
                opponent.UpdateAI(steeringSegment);
            }

            // Check the actual road position after steering.
            var currentSegment = GetRoadSegmentAtCarPosition(opponent);

            if (currentSegment != null &&
                !currentSegment.IsCarOnRoad(opponent.X, opponent.Width))
            {
                opponents.RemoveAt(i);
                continue;
            }

            if (CarsCollide(playerCar, opponent))
            {
                Lost();
                return false;
            }
        }

        trafficSpawnCountdown--;

        if (trafficSpawnCountdown <= 0)
        {
            TrySpawnTrafficCar();
            trafficSpawnCountdown = Random.Shared.Next(
                MinTrafficSpawnInterval,
                MaxTrafficSpawnInterval + 1);
        }

        return true;
    }

    private bool CarsCollide(F1Car first, F1Car second)
    {
        bool horizontalOverlap =
            first.X < second.X + second.Width &&
            first.X + first.Width > second.X;

        bool distanceOverlap =
            first.DistanceTraveled < second.DistanceTraveled + second.Height &&
            first.DistanceTraveled + first.Height > second.DistanceTraveled;

        return horizontalOverlap && distanceOverlap;
    }

    private void UpdatePlayerSpeed(IButtonStates buttonStates)
    {
        if (buttonStates.IsUpButtonPressed() &&
            !buttonStates.IsDownButtonPressed())
        {
            playerCar.Speed = Math.Min(
                MaxPlayerSpeed,
                playerCar.Speed + Acceleration);
        }
        else if (buttonStates.IsDownButtonPressed() &&
                 !buttonStates.IsUpButtonPressed())
        {
            playerCar.Speed = Math.Max(
                MinPlayerSpeed,
                playerCar.Speed - Braking);
        }
        else if (playerCar.Speed > BasePlayerSpeed)
        {
            playerCar.Speed = Math.Max(
                BasePlayerSpeed,
                playerCar.Speed - SpeedRecovery);
        }
        else if (playerCar.Speed < BasePlayerSpeed)
        {
            playerCar.Speed = Math.Min(
                BasePlayerSpeed,
                playerCar.Speed + SpeedRecovery);
        }
    }

    private void TrySpawnTrafficCar()
    {
        if (opponents.Count >= MaxTrafficCars)
        {
            return;
        }

        float spawnDistance = playerCar.DistanceTraveled +
            Random.Shared.Next(MinTrafficSpawnDistance, MaxTrafficSpawnDistance + 1);

        var roadSegment = GetRoadSegmentAtDistance(spawnDistance);

        if (roadSegment == null)
        {
            return;
        }

        int roadLeft = roadSegment.CenterX - roadSegment.Width / 2;
        int roadRight = roadSegment.CenterX + roadSegment.Width / 2;

        int minX = roadLeft + 3;
        int maxX = roadRight - F1Car.CarWidth - 3;

        if (maxX < minX)
        {
            return;
        }

        // Three possible lanes, relative to the future road position.
        int[] lanes =
        [
            minX,
        (minX + maxX) / 2,
        maxX
        ];

        // Randomize the starting lane.
        int firstLane = Random.Shared.Next(lanes.Length);

        for (int i = 0; i < lanes.Length; i++)
        {
            int x = lanes[(firstLane + i) % lanes.Length];

            bool overlapsAnotherCar = opponents.Any(car =>
                Math.Abs(car.DistanceTraveled - spawnDistance) < 18 &&
                x < car.X + car.Width + 3 &&
                x + F1Car.CarWidth + 3 > car.X);

            if (overlapsAnotherCar)
            {
                continue;
            }

            var car = new F1Car(
                x,
                isAI: true,
                initialDistance: spawnDistance);

            car.SetScreenY(
                PlayerScreenY +
                (int)Math.Round(playerCar.DistanceTraveled - car.DistanceTraveled));

            opponents.Add(car);
            return;
        }
    }

    private RoadSegment? GetRoadSegmentAtDistance(float distance)
    {
        return roadAhead.MinBy(segment =>
            Math.Abs(segment.Distance - distance));
    }

    private RoadSegment? GetRoadSegmentAtCarPosition(F1Car car)
    {
        return roadAhead.MinBy(segment => Math.Abs(segment.Distance - car.DistanceTraveled));
    }

    private void CalculatePlayerPosition()
    {
        playerPosition = 1 + opponents.Count(opponent =>
            opponent.DistanceTraveled > playerCar.DistanceTraveled);
    }

    private void DrawCar(F1Car car)
    {
        var color = car.GetColor();

        DrawWorldBox(car.X, car.Y, car.Width, car.Height, true, color);
        DrawWorldBox(car.X, car.Y, car.Width, car.Height, false, Color.Black);
    }

    private void DrawGame()
    {
        DrawScene();

        var hudText = new TextPrimitive(
            new PointPrimitive(2, 2),
            $"Pos: {playerPosition}/{opponents.Count + 1}  " +
            $"Speed: {playerCar.Speed:0.00}  " +
            $"Dist: {totalDistance}");

        gameContext.Draw(hudText, Color.Black);
    }

    private void DrawCountdown()
    {
        DrawScene();

        string countdownText = currentCountdown switch
        {
            3 => "3",
            2 => "2",
            1 => "1",
            0 => "GO!",
            _ => String.Empty
        };
        var countdownMsg = new TextPrimitive(new PointPrimitive(40, 45), countdownText);
        gameContext.Draw(countdownMsg, Color.Red);
    }

    private void DrawScene()
    {
        switch (CameraMode)
        {
            case F1CameraMode.TopDown:
                DrawTopDownScene();
                break;

            case F1CameraMode.Chase:
                DrawChaseScene();
                break;
        }
    }

    private void DrawTopDownScene()
    {
        const int roadLineHeight = 1;

        for (int i = roadAhead.Count - 1; i >= 0; i--)
        {
            var segment = roadAhead[i];

            int screenY = PlayerScreenY + totalDistance - segment.Distance;

            if (screenY < 0 || screenY >= WorldHeight)
            {
                continue;
            }

            int halfWidth = segment.Width / 2;
            int roadLeft = segment.CenterX - halfWidth;
            int roadRight = segment.CenterX + halfWidth;

            DrawWorldBox(0, screenY, roadLeft, roadLineHeight, true, Color.DarkGreen);
            DrawWorldBox(roadRight, screenY, WorldWidth - roadRight, roadLineHeight, true, Color.DarkGreen);
            DrawWorldBox(roadLeft, screenY, segment.Width, roadLineHeight, true, Color.Gray);

            if ((segment.Distance / 5) % 2 == 0)
            {
                DrawWorldBox(segment.CenterX - 1, screenY, 2, roadLineHeight, true, Color.Yellow);
            }
        }

        foreach (var opponent in opponents)
        {
            DrawCar(opponent);
        }

        DrawCar(playerCar);
    }

    private void DrawChaseScene()
    {
        DrawWorldBox(
            0, 0, WorldWidth, ChaseHorizonY,
            true, Color.LightSkyBlue);

        for (int y = ChaseHorizonY; y <= PlayerScreenY; y++)
        {
            float progress =
                (y - ChaseHorizonY) /
                (float)(PlayerScreenY - ChaseHorizonY);

            float depth = (1f - progress) * RoadAhead;

            var segment = GetRoadSegmentAtDistance(
                playerCar.DistanceTraveled + depth);

            if (segment == null)
            {
                continue;
            }

            float perspectiveScale =
                HorizonRoadScale +
                (1f - HorizonRoadScale) * progress;

            float centerX =
                WorldWidth / 2f +
                (segment.CenterX - WorldWidth / 2f) * perspectiveScale;

            float roadWidth = segment.Width * perspectiveScale;

            int roadLeft = Math.Clamp(
                (int)Math.Round(centerX - roadWidth / 2f), 0, WorldWidth);

            int roadRight = Math.Clamp(
                (int)Math.Round(centerX + roadWidth / 2f), 0, WorldWidth);

            if (roadRight <= roadLeft)
            {
                continue;
            }

            DrawWorldBox(0, y, roadLeft, 1, true, Color.DarkGreen);
            DrawWorldBox(
                roadRight, y, WorldWidth - roadRight,
                1, true, Color.DarkGreen);

            DrawWorldBox(
                roadLeft, y, roadRight - roadLeft,
                1, true, Color.Gray);

            // Road edges
            DrawWorldBox(roadLeft, y, 1, 1, true, Color.White);
            DrawWorldBox(roadRight - 1, y, 1, 1, true, Color.White);

            // Dashed center line
            if (((int)(depth + playerCar.DistanceTraveled) / 5) % 2 == 0)
            {
                int markingWidth = Math.Max(1, (int)Math.Round(2 * perspectiveScale));

                DrawWorldBox(
                    (int)Math.Round(centerX) - markingWidth / 2,
                    y,
                    markingWidth,
                    1,
                    true,
                    Color.Yellow);
            }
        }

        foreach (var opponent in opponents)
        {
            DrawChaseCar(opponent);
        }

        DrawPlayerChaseCar();
    }

    private float GetPerspectiveScale(float depth)
    {
        float progress = Math.Clamp(1f - depth / RoadAhead, 0f, 1f);

        return HorizonRoadScale +
               (1f - HorizonRoadScale) * progress;
    }

    private int GetChaseScreenY(float depth)
    {
        if (depth < 0)
        {
            return PlayerScreenY + (int)Math.Round(-depth * 2f);
        }

        float progress = Math.Clamp(
            1f - depth / RoadAhead, 0f, 1f);

        return (int)Math.Round(
            ChaseHorizonY +
            (PlayerScreenY - ChaseHorizonY) * progress);
    }

    private void DrawPlayerChaseCar()
    {
        int x = playerCar.X - 1;
        int y = PlayerScreenY;

        DrawWorldBox(
            x, y, playerCar.Width + 2, playerCar.Height + 3,
            true, Color.Green);

        DrawWorldBox(
            x, y, playerCar.Width + 2, playerCar.Height + 3,
            false, Color.Black);

        // Windshield
        DrawWorldBox(
            x + 2, y + 1, playerCar.Width - 2, 2,
            true, Color.LightBlue);
    }

    private void DrawChaseCar(F1Car car)
    {
        float depth = car.DistanceTraveled - playerCar.DistanceTraveled;

        if (depth > RoadAhead || depth < -15)
        {
            return;
        }

        var segment = GetRoadSegmentAtDistance(car.DistanceTraveled);

        if (segment == null)
        {
            return;
        }

        float scale = GetPerspectiveScale(Math.Max(0, depth));

        float projectedCenter =
            WorldWidth / 2f +
            (segment.CenterX - WorldWidth / 2f) * scale;

        int x = (int)Math.Round(
            projectedCenter + (car.X - segment.CenterX) * scale);

        int width = Math.Max(2, (int)Math.Round(car.Width * scale));
        int height = Math.Max(2, (int)Math.Round(car.Height * scale * 1.4f));

        int y = GetChaseScreenY(depth);

        if (y + height < ChaseHorizonY || y >= WorldHeight)
        {
            return;
        }

        DrawWorldBox(x, y, width, height, true, car.GetColor());
        DrawWorldBox(x, y, width, height, false, Color.Black);
    }

    private void UpdateRoad()
    {
        while (roadAhead.Count > 0 &&
               roadAhead[0].Distance < totalDistance - RoadBehind)
        {
            roadAhead.RemoveAt(0);
        }

        while (roadAhead.Count > 0 &&
               roadAhead[^1].Distance < totalDistance + RoadAhead)
        {
            int nextDistance = roadAhead[^1].Distance + 1;
            roadAhead.Add(roadGenerator.GenerateNextSegment(nextDistance));
        }
    }
}
