using Mtf.Drawing;
using Mtf.Games.General;
using Mtf.Games.Interfaces;

namespace Mtf.Games.F1;

/// <summary>
/// A formula racing game. The track bends in corners that ease in and out and push the car to their outside,
/// the more the faster it goes: brake before a hard corner. The grass beside the road slows the car down,
/// an oil slick makes the car slide, a pothole costs speed, a tree or another car ends the race.
/// Crossing the finish line wins it. The secondary button (Enter) switches between the chase and the top-down camera.
/// </summary>
public partial class F1GameEngine : GameEngineBase
{
    /// <summary>
    /// The top-down camera draws the rear of the player car on this row.
    /// </summary>
    public const int PlayerScreenY = 78;

    /// <summary>
    /// Width of the red and white curbs inside the road edges.
    /// </summary>
    public const float CurbWidth = 3f;

    private const int WorldWidth = 100;
    private const int WorldHeight = 100;
    private const int RoadBehind = 20;
    private const int RoadAhead = 170;
    private const int PlayerStartX = 46;
    private const int CountdownFrames = 30; // Frames per countdown light (30 fps = 1 second)
    private const int RaceDistance = 6000;
    private const int FinishLineLength = 2;

    private const float BasePlayerSpeed = 1.0f;
    private const float MinPlayerSpeed = 0.5f;
    private const float MaxPlayerSpeed = 1.65f;
    private const float Acceleration = 0.02f;
    private const float Braking = 0.04f;
    private const float SpeedRecovery = 0.025f;
    private const float OffRoadMaxSpeed = 0.7f;
    private const float OffRoadDrag = 0.05f;
    private const int BumpDuration = 12;
    private const float PotholeSpeedLoss = 0.35f;
    private const float PotholeMinSpeed = 0.4f;
    private const float PotholeKick = 0.7f;

    private const int MaxTrafficCars = 4;
    private const int MinTrafficSpawnDistance = 90;
    private const int MaxTrafficSpawnDistance = 120;
    private const int MinTrafficSpawnInterval = 70;
    private const int MaxTrafficSpawnInterval = 130;
    private const float TrafficDespawnBehind = -14f;
    private const float AiFollowDistance = 8f;
    private const float AiSteeringLookAhead = 6f;

    private const float CameraFollow = 0.18f;
    private const float BackgroundScrollFactor = 22f;

    private readonly HashSet<F1Car> carsAhead = [];

    private RoadGenerator roadGenerator = null!;
    private List<RoadSegment> road = null!;
    private F1Car playerCar = null!;
    private List<F1Car> opponents = null!;
    private int trafficSpawnCountdown;
    private int totalDistance;
    private int carsPassed;
    private int currentCountdown; // 3, 2, 1 while the start lights come on, 0 while racing
    private int countdownFramesRemaining;
    private int goFramesRemaining;
    private bool secondaryWasPressed;
    private bool isOffRoad;
    private bool isOnCurb;
    private bool crashed;
    private int bumpFrames; // The car still shakes after a pothole
    private RoadHazard? lastHazard; // A hazard acts once, while the car drives over it
    private int frame;
    private float cameraX;
    private float backgroundScroll;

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
        road = [];

        for (int distance = -RoadBehind; distance <= RoadAhead; distance++)
        {
            road.Add(roadGenerator.GenerateNextSegment(distance));
        }

        playerCar = new F1Car(PlayerStartX, isAI: false);
        opponents = CreateStartingGrid();
        carsAhead.Clear();
        carsAhead.UnionWith(opponents);
        trafficSpawnCountdown = Random.Shared.Next(MinTrafficSpawnInterval, MaxTrafficSpawnInterval + 1);

        totalDistance = 0;
        carsPassed = 0;
        isOffRoad = false;
        isOnCurb = false;
        crashed = false;
        bumpFrames = 0;
        lastHazard = null;
        frame = 0;
        cameraX = playerCar.X + playerCar.Width / 2f;
        backgroundScroll = 0f;
        inGame = true;
        message = String.Empty;
        currentCountdown = 3;
        countdownFramesRemaining = CountdownFrames;
        goFramesRemaining = 0;

        // The key that started the race (Enter in a menu) may still be down: only a new press switches the camera.
        secondaryWasPressed = true;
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

        frame++;
        HandleCameraToggle(buttonStates);

        if (currentCountdown > 0)
        {
            UpdateCountdown();
            DrawGame();
            return buttonStates;
        }

        int steering =
            (buttonStates.IsRightButtonPressed() ? 1 : 0) -
            (buttonStates.IsLeftButtonPressed() ? 1 : 0);
        float curve = GetRoadSegmentAtDistance(playerCar.DistanceTraveled)?.Curve ?? 0f;

        UpdatePlayerSpeed(buttonStates);
        playerCar.Steer(steering, curve);
        playerCar.ClampX(0, WorldWidth - playerCar.Width);
        playerCar.UpdatePosition();
        playerCar.SetScreenY(PlayerScreenY - (int)Math.Round(playerCar.Height * TopDownRowsPerSegment));
        totalDistance = (int)playerCar.DistanceTraveled;
        UpdateRoad();
        UpdateSurface();
        UpdateHazards();
        UpdateCamera(curve);

        if (HitsTree(playerCar) || !UpdateTraffic())
        {
            Crash();
            return null;
        }

        if (totalDistance >= RaceDistance)
        {
            DrawGame();
            gameContext.ShowOnMiddleOfScreen($"Finished, {carsPassed} cars overtaken", FontType.Normal, 30);
            Won();
            return null;
        }

        if (goFramesRemaining > 0)
        {
            goFramesRemaining--;
        }

        DrawGame();
        return buttonStates;
    }

    private static List<F1Car> CreateStartingGrid()
    {
        // Staggered like a real grid, on both sides of the player.
        float[] lanes = [58f, 34f, 58f];
        var grid = new List<F1Car>(lanes.Length);

        for (int i = 0; i < lanes.Length; i++)
        {
            grid.Add(new F1Car(lanes[i], isAI: true, initialDistance: 7f * (i + 1)) { Speed = 0f });
        }

        return grid;
    }

    private void HandleCameraToggle(IButtonStates buttonStates)
    {
        bool pressed = buttonStates is ISecondaryButtonStates secondary && secondary.IsSecondaryButtonPressed();
        if (pressed && !secondaryWasPressed)
        {
            ToggleCameraMode();
        }

        secondaryWasPressed = pressed;
    }

    private void UpdateCountdown()
    {
        if (frame == 1)
        {
            PlayTone(660, 150);
        }

        countdownFramesRemaining--;
        if (countdownFramesRemaining > 0)
        {
            return;
        }

        currentCountdown--;
        countdownFramesRemaining = CountdownFrames;
        if (currentCountdown > 0)
        {
            PlayTone(660, 150);
        }
        else
        {
            goFramesRemaining = CountdownFrames;
            PlayTone(1320, 350);
        }
    }

    private void PlayTone(int frequency, int durationMilliseconds)
    {
        if (gameContext is ISoundEffectContext sound)
        {
            sound.PlayTone(frequency, durationMilliseconds);
        }
    }

    private void Crash()
    {
        crashed = true;
        DrawGame();
        int percent = (int)(Math.Clamp(playerCar.DistanceTraveled / RaceDistance, 0f, 1f) * 100f);
        gameContext.ShowOnMiddleOfScreen($"{percent}% of the race, {carsPassed} cars overtaken", FontType.Normal, 30);
        Lost();
    }

    private void UpdatePlayerSpeed(IButtonStates buttonStates)
    {
        bool accelerating = buttonStates.IsUpButtonPressed() && !buttonStates.IsDownButtonPressed();
        bool braking = buttonStates.IsDownButtonPressed() && !buttonStates.IsUpButtonPressed();
        playerCar.IsBraking = braking;

        if (accelerating)
        {
            playerCar.Speed = Math.Min(MaxPlayerSpeed, playerCar.Speed + Acceleration);
        }
        else if (braking)
        {
            playerCar.Speed = Math.Max(MinPlayerSpeed, playerCar.Speed - Braking);
        }
        else if (playerCar.Speed > BasePlayerSpeed)
        {
            playerCar.Speed = Math.Max(BasePlayerSpeed, playerCar.Speed - SpeedRecovery);
        }
        else if (playerCar.Speed < BasePlayerSpeed)
        {
            playerCar.Speed = Math.Min(BasePlayerSpeed, playerCar.Speed + SpeedRecovery);
        }

        // The grass holds the car back.
        if (isOffRoad && playerCar.Speed > OffRoadMaxSpeed)
        {
            playerCar.Speed = Math.Max(OffRoadMaxSpeed, playerCar.Speed - OffRoadDrag);
        }
    }

    private void UpdateSurface()
    {
        var segment = GetRoadSegmentAtDistance(playerCar.DistanceTraveled);
        if (segment == null)
        {
            isOffRoad = false;
            isOnCurb = false;
            return;
        }

        isOffRoad = !segment.IsCarOnRoad(playerCar.X, playerCar.Width);
        isOnCurb = !isOffRoad &&
            (playerCar.X < segment.Left + CurbWidth || playerCar.X + playerCar.Width > segment.Right - CurbWidth);
    }

    private void UpdateHazards()
    {
        if (bumpFrames > 0)
        {
            bumpFrames--;
        }

        var hazard = FindHazardUnder(playerCar);
        if (hazard == null || ReferenceEquals(hazard, lastHazard))
        {
            return;
        }

        lastHazard = hazard;
        int side = Random.Shared.Next(2) == 0 ? -1 : 1;

        if (hazard.Kind == HazardKind.Oil)
        {
            playerCar.StartSlip(side);
            PlayTone(330, 120);
        }
        else
        {
            bumpFrames = BumpDuration;
            playerCar.Speed = Math.Max(PotholeMinSpeed, playerCar.Speed - PotholeSpeedLoss);
            playerCar.Bump(side * PotholeKick);
            PlayTone(110, 90);
        }
    }

    private RoadHazard? FindHazardUnder(F1Car car)
    {
        if (road.Count == 0)
        {
            return null;
        }

        const float longestHalfLength = 4f;
        float rear = car.DistanceTraveled;
        float front = rear + car.Height;
        int first = Math.Max(0, (int)MathF.Floor(rear - longestHalfLength) - road[0].Distance);

        for (int i = first; i < road.Count && road[i].Distance <= front + longestHalfLength; i++)
        {
            foreach (var hazard in road[i].Hazards)
            {
                if (rear < road[i].Distance + hazard.HalfLength &&
                    front > road[i].Distance - hazard.HalfLength &&
                    car.X < hazard.X + hazard.HalfWidth &&
                    car.X + car.Width > hazard.X - hazard.HalfWidth)
                {
                    return hazard;
                }
            }
        }

        return null;
    }

    private void UpdateCamera(float curve)
    {
        // The chase camera follows the car with a little lag, so a quick steer moves the car on the screen.
        float target = playerCar.X + playerCar.Width / 2f;
        cameraX += (target - cameraX) * CameraFollow;

        // The hills and the clouds drift to the outside of the corner.
        backgroundScroll += curve * playerCar.Speed * BackgroundScrollFactor;
    }

    private bool HitsTree(F1Car car)
    {
        if (road.Count == 0)
        {
            return false;
        }

        float rear = car.DistanceTraveled;
        float front = rear + car.Height;
        int first = Math.Max(0, (int)MathF.Ceiling(rear) - road[0].Distance);

        for (int i = first; i < road.Count && road[i].Distance <= front; i++)
        {
            foreach (var tree in road[i].Trees)
            {
                if (car.X < tree.X + tree.HitHalfWidth &&
                    car.X + car.Width > tree.X - tree.HitHalfWidth)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Moves the other cars. Returns false when one of them hits the player.
    /// </summary>
    private bool UpdateTraffic()
    {
        for (int i = opponents.Count - 1; i >= 0; i--)
        {
            var opponent = opponents[i];
            opponent.TargetSpeed = GetAiTargetSpeed(opponent);

            var steeringSegment = GetRoadSegmentAtDistance(opponent.DistanceTraveled + AiSteeringLookAhead);
            if (steeringSegment != null)
            {
                opponent.UpdateAI(steeringSegment);
            }

            opponent.UpdatePosition();

            float depth = opponent.DistanceTraveled - playerCar.DistanceTraveled;
            opponent.SetScreenY(PlayerScreenY - (int)Math.Round((depth + opponent.Height) * TopDownRowsPerSegment));

            var currentSegment = GetRoadSegmentAtDistance(opponent.DistanceTraveled);
            bool leftTheRoad = currentSegment != null &&
                !currentSegment.IsCarOnRoad(opponent.X, opponent.Width);

            if (depth < TrafficDespawnBehind || depth > RoadAhead || leftTheRoad)
            {
                opponents.RemoveAt(i);
                carsAhead.Remove(opponent);
                continue;
            }

            CountOvertake(opponent, depth);

            if (CarsCollide(playerCar, opponent))
            {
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

    // A slower car ahead in the same lane holds the AI car back instead of being driven through.
    private float GetAiTargetSpeed(F1Car car)
    {
        float target = car.CruiseSpeed;

        foreach (var other in opponents)
        {
            float gap = other.DistanceTraveled - car.DistanceTraveled;
            if (other != car && gap > 0f && gap < AiFollowDistance &&
                car.X < other.X + other.Width + 1f && car.X + car.Width + 1f > other.X)
            {
                target = Math.Min(target, other.Speed);
            }
        }

        return target;
    }

    private void CountOvertake(F1Car opponent, float depth)
    {
        if (depth > 0f)
        {
            if (carsAhead.Add(opponent))
            {
                carsPassed--;
            }
        }
        else if (carsAhead.Remove(opponent))
        {
            carsPassed++;
        }
    }

    private static bool CarsCollide(F1Car first, F1Car second)
    {
        bool horizontalOverlap =
            first.X < second.X + second.Width &&
            first.X + first.Width > second.X;

        bool distanceOverlap =
            first.DistanceTraveled < second.DistanceTraveled + second.Height &&
            first.DistanceTraveled + first.Height > second.DistanceTraveled;

        return horizontalOverlap && distanceOverlap;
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

        // Three cars side by side would close the road.
        bool roadIsBusy = opponents.Count(car => Math.Abs(car.DistanceTraveled - spawnDistance) < 25) >= 2;

        if (roadSegment == null || roadIsBusy)
        {
            return;
        }

        float minX = roadSegment.Left + 4f;
        float maxX = roadSegment.Right - F1Car.CarWidth - 4f;

        if (maxX < minX)
        {
            return;
        }

        // Three possible lanes, relative to the future road position.
        float[] lanes =
        [
            minX,
            (minX + maxX) / 2f,
            maxX
        ];

        // Randomize the starting lane.
        int firstLane = Random.Shared.Next(lanes.Length);

        for (int i = 0; i < lanes.Length; i++)
        {
            float x = lanes[(firstLane + i) % lanes.Length];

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

            opponents.Add(car);
            carsAhead.Add(car);
            return;
        }
    }

    // The segments follow each other one distance unit apart, so the index is the distance from the first one.
    private RoadSegment? GetRoadSegmentAtDistance(float distance)
    {
        if (road.Count == 0)
        {
            return null;
        }

        int index = (int)MathF.Round(distance) - road[0].Distance;
        return road[Math.Clamp(index, 0, road.Count - 1)];
    }

    private void UpdateRoad()
    {
        // The last segment stays: the new ones continue from it.
        while (road.Count > 1 &&
               road[0].Distance < totalDistance - RoadBehind)
        {
            road.RemoveAt(0);
        }

        while (road.Count > 0 &&
               road[^1].Distance < totalDistance + RoadAhead)
        {
            int nextDistance = road[^1].Distance + 1;
            road.Add(roadGenerator.GenerateNextSegment(nextDistance));
        }
    }
}
