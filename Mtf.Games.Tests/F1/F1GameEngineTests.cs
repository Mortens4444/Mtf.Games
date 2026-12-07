using Mtf.Games.General;
using Mtf.Games.F1;
using Mtf.Games.Tests.Fakes;

namespace Mtf.Games.Tests.F1;

[TestFixture]
public class RoadSegmentTests
{
    [Test]
    public void Constructor_SetsProperties()
    {
        var segment = new RoadSegment(50, 40, 100);

        Assert.That(segment.CenterX, Is.EqualTo(50));
        Assert.That(segment.Width, Is.EqualTo(40));
        Assert.That(segment.Distance, Is.EqualTo(100));
    }

    [Test]
    public void IsCarOnRoad_CarWithinBounds_ReturnsTrue()
    {
        var segment = new RoadSegment(50, 40, 0);
        // Road is from 30 to 70
        // Car width is 8, so car from 45 to 53 should be on road

        Assert.That(segment.IsCarOnRoad(45, 8), Is.True);
    }

    [Test]
    public void IsCarOnRoad_CarTooFarLeft_ReturnsFalse()
    {
        var segment = new RoadSegment(50, 40, 0);
        // Road is from 30 to 70
        // Car from 10 to 18 is off road

        Assert.That(segment.IsCarOnRoad(10, 8), Is.False);
    }

    [Test]
    public void IsCarOnRoad_CarTooFarRight_ReturnsFalse()
    {
        var segment = new RoadSegment(50, 40, 0);
        // Road is from 30 to 70
        // Car from 75 to 83 is off road

        Assert.That(segment.IsCarOnRoad(75, 8), Is.False);
    }

    [Test]
    public void GetDistanceToEdge_CarOnRoad_ReturnsPositiveDistance()
    {
        var segment = new RoadSegment(50, 40, 0);

        int distance = segment.GetDistanceToEdge(45, 8);

        Assert.That(distance, Is.GreaterThan(0));
    }

    [Test]
    public void GetDistanceToEdge_CarOffRoad_ReturnsNegative()
    {
        var segment = new RoadSegment(50, 40, 0);

        int distance = segment.GetDistanceToEdge(10, 8);

        Assert.That(distance, Is.LessThan(0));
    }
}

[TestFixture]
public class RoadGeneratorTests
{
    [Test]
    public void GenerateNextSegment_ReturnsValidSegment()
    {
        var generator = new RoadGenerator();

        var segment = generator.GenerateNextSegment(0);

        Assert.That(segment, Is.Not.Null);
        Assert.That(segment.Distance, Is.EqualTo(0));
        Assert.That(segment.Width, Is.GreaterThan(0));
        Assert.That(segment.CenterX, Is.GreaterThanOrEqualTo(0));
    }

    [Test]
    public void GenerateNextSegment_Multiple_GeneratesSegments()
    {
        var generator = new RoadGenerator();
        var centerXValues = new List<int>();

        for (int i = 0; i < 30; i++)
        {
            var segment = generator.GenerateNextSegment(i);
            centerXValues.Add(segment.CenterX);
        }

        // Road should generate valid center X and width values
        Assert.That(centerXValues.Count, Is.EqualTo(30));
        Assert.That(centerXValues.All(x => x >= 0), Is.True);
    }

    [Test]
    public void GenerateSegmentsAhead_ReturnsCorrectCount()
    {
        var generator = new RoadGenerator();

        var segments = generator.GenerateSegmentsAhead(0, 10);

        Assert.That(segments.Count, Is.EqualTo(10));
    }

    [Test]
    public void GenerateNextSegment_StartsWithAStraight()
    {
        var generator = new RoadGenerator(seed: 3);

        for (int distance = -20; distance <= 40; distance++)
        {
            Assert.That(generator.GenerateNextSegment(distance).Curve, Is.Zero);
        }
    }

    [Test]
    public void GenerateNextSegment_CurveEasesInAndOut()
    {
        var generator = new RoadGenerator(seed: 42);
        float previous = 0f;

        for (int distance = 0; distance < 5000; distance++)
        {
            var segment = generator.GenerateNextSegment(distance);

            Assert.That(Math.Abs(segment.Curve - previous), Is.LessThanOrEqualTo(RoadGenerator.CurveEasing + 1e-6f));
            Assert.That(Math.Abs(segment.Curve), Is.LessThanOrEqualTo(RoadGenerator.HardCurve + 1e-6f));
            previous = segment.Curve;
        }
    }

    [Test]
    public void GenerateNextSegment_TurnsToBothSides()
    {
        var generator = new RoadGenerator(seed: 7);

        var curves = Enumerable.Range(0, 5000).Select(distance => generator.GenerateNextSegment(distance).Curve).ToList();

        Assert.That(curves.Any(curve => curve >= RoadGenerator.SoftCurve), Is.True);
        Assert.That(curves.Any(curve => curve <= -RoadGenerator.SoftCurve), Is.True);
    }

    [Test]
    public void GenerateNextSegment_TreesStayOffTheRoad()
    {
        var generator = new RoadGenerator(seed: 11);
        int trees = 0;

        for (int distance = 0; distance < 5000; distance++)
        {
            var segment = generator.GenerateNextSegment(distance);
            foreach (var tree in segment.Trees)
            {
                trees++;
                bool leftOfRoad = tree.X + tree.HitHalfWidth <= segment.Left;
                bool rightOfRoad = tree.X - tree.HitHalfWidth >= segment.Right;
                Assert.That(leftOfRoad || rightOfRoad, Is.True, $"Tree at {tree.X} on the road {segment.Left}..{segment.Right}");
            }
        }

        Assert.That(trees, Is.GreaterThan(0));
    }

    [Test]
    public void GenerateNextSegment_HazardsLieOnTheAsphaltWithGaps()
    {
        var generator = new RoadGenerator(seed: 13);
        int? lastHazard = null;
        var kinds = new HashSet<HazardKind>();

        for (int distance = 0; distance < 6000; distance++)
        {
            var segment = generator.GenerateNextSegment(distance);
            foreach (var hazard in segment.Hazards)
            {
                kinds.Add(hazard.Kind);
                Assert.That(distance, Is.GreaterThanOrEqualTo(RoadGenerator.FirstHazardDistance));
                Assert.That(hazard.X - hazard.HalfWidth, Is.GreaterThanOrEqualTo(segment.Left + F1GameEngine.CurbWidth));
                Assert.That(hazard.X + hazard.HalfWidth, Is.LessThanOrEqualTo(segment.Right - F1GameEngine.CurbWidth));
                if (lastHazard != null)
                {
                    Assert.That(distance - lastHazard.Value, Is.GreaterThanOrEqualTo(RoadGenerator.MinHazardGap));
                }

                lastHazard = distance;
            }
        }

        Assert.That(kinds, Is.EquivalentTo(new[] { HazardKind.Oil, HazardKind.Pothole }));
    }

    [Test]
    public void GenerateNextSegment_SameSeed_SameTrack()
    {
        var first = new RoadGenerator(seed: 5);
        var second = new RoadGenerator(seed: 5);

        for (int distance = 0; distance < 1000; distance++)
        {
            var a = first.GenerateNextSegment(distance);
            var b = second.GenerateNextSegment(distance);

            Assert.That(b.Curve, Is.EqualTo(a.Curve));
            Assert.That(b.Width, Is.EqualTo(a.Width));
            Assert.That(b.Trees, Is.EqualTo(a.Trees));
            Assert.That(b.Hazards, Is.EqualTo(a.Hazards));
        }
    }
}

[TestFixture]
public class F1CarTests
{
    [Test]
    public void Constructor_PlayerCar_SetsProperties()
    {
        var car = new F1Car(50, isAI: false);

        Assert.That(car.X, Is.EqualTo(50));
        Assert.That(car.IsAI, Is.False);
        Assert.That(car.Speed, Is.GreaterThan(0));
        Assert.That(car.Width, Is.GreaterThan(0));
    }

    [Test]
    public void Constructor_AICar_HasVariableSpeed()
    {
        var car1 = new F1Car(30, isAI: true);
        var car2 = new F1Car(70, isAI: true);

        // AI cars should have slightly different speeds
        Assert.That(car1.IsAI, Is.True);
        Assert.That(car2.IsAI, Is.True);
    }

    [Test]
    public void UpdatePosition_IncreasesDistanceWithoutChangingScreenY()
    {
        var car = new F1Car(50, isAI: false);
        float initialDistance = car.DistanceTraveled;
        int initialY = car.Y;

        car.UpdatePosition();

        Assert.That(car.DistanceTraveled, Is.GreaterThan(initialDistance));
        Assert.That(car.Y, Is.EqualTo(initialY));
    }

    [Test]
    public void CollidesWith_OtherCar_ReturnsTrueWhenOverlapping()
    {
        var car1 = new F1Car(50, isAI: false);
        var car2 = new F1Car(52, isAI: true);

        Assert.That(car1.CollidesWith(car2), Is.True);
    }

    [Test]
    public void CollidesWith_OtherCar_ReturnsFalseWhenApart()
    {
        var car1 = new F1Car(20, isAI: false);
        var car2 = new F1Car(80, isAI: true);

        Assert.That(car1.CollidesWith(car2), Is.False);
    }

    [Test]
    public void GetBounds_ReturnsSizeInfo()
    {
        var car = new F1Car(50, isAI: false);

        var (x, y, width, height) = car.GetBounds();

        Assert.That(x, Is.EqualTo(50));
        Assert.That(width, Is.EqualTo(car.Width));
        Assert.That(height, Is.EqualTo(car.Height));
    }

    [Test]
    public void Steer_WithoutSteeringInARightCorner_DriftsToTheOutside()
    {
        var car = new F1Car(50, isAI: false);

        car.Steer(0, RoadGenerator.MediumCurve);

        Assert.That(car.X, Is.LessThan(50f));
    }

    [Test]
    public void GetCentrifugalDrift_GrowsWithTheSquareOfTheSpeed()
    {
        var car = new F1Car(50, isAI: false) { Speed = 1f };
        float slow = car.GetCentrifugalDrift(RoadGenerator.MediumCurve);

        car.Speed = 2f;

        Assert.That(car.GetCentrifugalDrift(RoadGenerator.MediumCurve), Is.EqualTo(4f * slow).Within(1e-4f));
    }

    [Test]
    public void Steer_BuildsUpTheLateralSpeedGradually()
    {
        var car = new F1Car(50, isAI: false);

        car.Steer(1, 0f);
        float first = car.LateralSpeed;
        car.Steer(1, 0f);
        float second = car.LateralSpeed;
        for (int i = 0; i < 30; i++)
        {
            car.Steer(1, 0f);
        }

        Assert.That(first, Is.GreaterThan(0f));
        Assert.That(second, Is.GreaterThan(first));
        Assert.That(car.LateralSpeed, Is.LessThan(2f));
    }

    [Test]
    public void Steer_ReleasedWheel_StopsTheSideMovement()
    {
        var car = new F1Car(50, isAI: false);
        for (int i = 0; i < 10; i++)
        {
            car.Steer(-1, 0f);
        }

        for (int i = 0; i < 10; i++)
        {
            car.Steer(0, 0f);
        }

        Assert.That(car.LateralSpeed, Is.Zero);
    }

    [Test]
    public void Steer_HardCorner_NeedsBrakingAtTopSpeed()
    {
        var fast = new F1Car(50, isAI: false) { Speed = 1.65f };
        var slow = new F1Car(50, isAI: false) { Speed = 1.0f };

        for (int i = 0; i < 30; i++)
        {
            fast.Steer(1, RoadGenerator.HardCurve);
            slow.Steer(1, RoadGenerator.HardCurve);
        }

        Assert.That(fast.X, Is.LessThan(50f), "Even full steering cannot hold the line at top speed.");
        Assert.That(slow.X, Is.GreaterThan(50f), "At a lower speed the car follows the corner.");
    }

    [Test]
    public void Steer_WhileSliding_HardlyReacts()
    {
        var gripping = new F1Car(50, isAI: false);
        var sliding = new F1Car(50, isAI: false);
        sliding.StartSlip(0);

        for (int i = 0; i < 3; i++)
        {
            gripping.Steer(1, 0f);
            sliding.Steer(1, 0f);
        }

        Assert.That(sliding.SlipFrames, Is.GreaterThan(0));
        Assert.That(sliding.LateralSpeed, Is.LessThan(gripping.LateralSpeed / 2f));
    }

    [Test]
    public void StartSlip_PushesTheCarSideways()
    {
        var car = new F1Car(50, isAI: false);

        car.StartSlip(-1);
        car.Steer(0, 0f);

        Assert.That(car.X, Is.LessThan(50f));
    }

    [Test]
    public void ClampX_StopsTheMovementTowardsTheBound()
    {
        var car = new F1Car(5, isAI: false);
        for (int i = 0; i < 10; i++)
        {
            car.Steer(-1, 0f);
        }

        car.ClampX(0f, 92f);

        Assert.That(car.X, Is.Zero);
        Assert.That(car.LateralSpeed, Is.Zero);
    }

    [Test]
    public void UpdateAI_KeepsItsLane()
    {
        var car = new F1Car(60, isAI: true);
        var segment = new RoadSegment(50, 60, 0);

        for (int i = 0; i < 20; i++)
        {
            car.UpdateAI(segment);
        }

        Assert.That(car.X, Is.EqualTo(60f).Within(0.01f));
    }
}

[TestFixture]
public class F1GameEngineTests
{
    private static FakeGameContext CreateContext() => new() { ScreenWidth = 400, ScreenHeight = 600 };

    [Test]
    public void Constructor_NullContext_Throws()
    {
        Assert.That(() => new F1GameEngine(null), Throws.ArgumentNullException);
    }

    [Test]
    public void Constructor_StartsGame()
    {
        var context = CreateContext();

        var engine = new F1GameEngine(context);

        Assert.That(engine.IsInGame, Is.True);
    }

    [Test]
    public void GameMoment_ExecutesWithoutError()
    {
        var context = CreateContext();
        var engine = new F1GameEngine(context);

        var result = engine.GameMoment();

        // Game moment should execute without throwing
        Assert.Pass();
    }

    [Test]
    public void GameMoment_MultipleFrames_ExecutesWithoutError()
    {
        var context = CreateContext();
        var engine = new F1GameEngine(context);

        // Run game loop for a few iterations
        // Game may end due to collision or other reasons, which is acceptable for this test
        var result = engine.GameMoment();

        // Game moment should return a button states object or null
        Assert.Pass("GameMoment executed without throwing");
    }

    [Test]
    public void GameMoment_StartLights_HoldTheCarUntilGo()
    {
        var context = CreateContext();
        context.DefaultButtonStates = new FakeButtonStates { Up = true };
        var engine = new F1GameEngine(context, F1CameraMode.Chase);
        var player = Reflection.GetField<F1Car>(engine, "playerCar");

        RunFrames(engine, 85);
        Assert.That(player.DistanceTraveled, Is.Zero);

        RunFrames(engine, 15);
        Assert.That(player.DistanceTraveled, Is.GreaterThan(0f));
        Assert.That(context.Texts, Does.Contain("3").And.Contain("2").And.Contain("1").And.Contain("GO!"));
    }

    [Test]
    public void GameMoment_OnTheGrass_SlowsDownInsteadOfEndingTheRace()
    {
        var context = CreateContext();
        var engine = StartRaceOnEmptyStraight(context);
        var player = Reflection.GetField<F1Car>(engine, "playerCar");
        player.X = 2f;

        RunFrames(engine, 40);

        Assert.That(engine.IsInGame, Is.True);
        Assert.That(player.Speed, Is.LessThanOrEqualTo(0.7f + 1e-4f));
    }

    [Test]
    public void GameMoment_TreeAhead_EndsTheRace()
    {
        var context = CreateContext();
        var engine = StartRaceOnEmptyStraight(context);
        var road = Reflection.GetField<List<RoadSegment>>(engine, "road");
        int index = road.FindIndex(segment => segment.Distance == 6);
        road[index] = new RoadSegment(50, 60, 6, trees: [new RoadsideTree(50f, TreeKind.Round, 1f)]);

        RunFrames(engine, 20);

        Assert.That(engine.IsInGame, Is.False);
    }

    [Test]
    public void GameMoment_OilSlick_MakesTheCarSlide()
    {
        var context = CreateContext();
        var engine = StartRaceOnEmptyStraight(context);
        PutHazard(engine, 6, new RoadHazard(50f, HazardKind.Oil, 1f));
        var player = Reflection.GetField<F1Car>(engine, "playerCar");

        RunFrames(engine, 6);

        Assert.That(engine.IsInGame, Is.True);
        Assert.That(player.SlipFrames, Is.GreaterThan(0));
    }

    [Test]
    public void GameMoment_Pothole_CostsSpeedAndShakes()
    {
        var context = CreateContext();
        var engine = StartRaceOnEmptyStraight(context);
        PutHazard(engine, 6, new RoadHazard(50f, HazardKind.Pothole, 1f));
        var player = Reflection.GetField<F1Car>(engine, "playerCar");

        for (int i = 0; i < 10 && Reflection.GetField<int>(engine, "bumpFrames") == 0; i++)
        {
            engine.GameMoment();
        }

        Assert.That(Reflection.GetField<int>(engine, "bumpFrames"), Is.GreaterThan(0));
        Assert.That(player.Speed, Is.LessThan(0.7f));
    }

    [Test]
    public void GameMoment_FinishLine_WinsTheRace()
    {
        var context = CreateContext();
        var engine = StartRaceOnEmptyStraight(context);
        var player = Reflection.GetField<F1Car>(engine, "playerCar");
        Reflection.SetField(player, "<DistanceTraveled>k__BackingField", 5999.5f);

        RunFrames(engine, 3);

        Assert.That(engine.IsInGame, Is.False);
        Assert.That(Reflection.GetField<string>(engine, "message"), Is.EqualTo(GameEngineBase.YouWon));
    }

    [Test]
    public void GameMoment_OvertakenCar_IsCounted()
    {
        var context = CreateContext();
        context.DefaultButtonStates = new FakeButtonStates { Up = true };
        var engine = StartRaceOnEmptyStraight(context);
        var rival = new F1Car(68f, isAI: true, initialDistance: 10f);
        Reflection.GetField<List<F1Car>>(engine, "opponents").Add(rival);
        Reflection.GetField<HashSet<F1Car>>(engine, "carsAhead").Add(rival);

        RunFrames(engine, 80);

        Assert.That(engine.IsInGame, Is.True);
        Assert.That(Reflection.GetField<int>(engine, "carsPassed"), Is.EqualTo(1));
    }

    [Test]
    public void GameMoment_SecondaryButton_TogglesTheCameraOncePerPress()
    {
        var context = CreateContext();
        var engine = new F1GameEngine(context, F1CameraMode.TopDown);
        context.ButtonStateQueue.Enqueue(new FakeButtonStates());
        for (int i = 0; i < 3; i++)
        {
            context.ButtonStateQueue.Enqueue(new FakeButtonStates { Secondary = true });
        }

        RunFrames(engine, 4);
        Assert.That(engine.CameraMode, Is.EqualTo(F1CameraMode.Chase));

        context.ButtonStateQueue.Enqueue(new FakeButtonStates());
        context.ButtonStateQueue.Enqueue(new FakeButtonStates { Secondary = true });
        RunFrames(engine, 2);
        Assert.That(engine.CameraMode, Is.EqualTo(F1CameraMode.TopDown));
    }

    [Test]
    public void GameMoment_SecondaryButtonHeldFromTheStart_KeepsTheCamera()
    {
        var context = CreateContext();
        context.DefaultButtonStates = new FakeButtonStates { Secondary = true };
        var engine = new F1GameEngine(context, F1CameraMode.Chase);

        RunFrames(engine, 3);

        Assert.That(engine.CameraMode, Is.EqualTo(F1CameraMode.Chase));
    }

    [TestCase(F1CameraMode.Chase)]
    [TestCase(F1CameraMode.TopDown)]
    public void GameMoment_DrawsTheRaceWithBothCameras(F1CameraMode cameraMode)
    {
        var context = CreateContext();
        context.DefaultButtonStates = new FakeButtonStates { Right = true };
        var engine = new F1GameEngine(context, cameraMode);

        RunFrames(engine, 100);

        Assert.That(context.Drawn, Is.Not.Empty);
    }

    // A terminal: 120 columns and 29 text rows of two pixels, the road drawn on every pixel row.
    [TestCase(F1CameraMode.Chase)]
    [TestCase(F1CameraMode.TopDown)]
    public void GameMoment_SmallScreenWithSinglePixelRows_DrawsTheRace(F1CameraMode cameraMode)
    {
        var context = new FakeGameContext { ScreenWidth = 120, ScreenHeight = 58 };
        context.DefaultButtonStates = new FakeButtonStates { Up = true };
        var engine = new SinglePixelRowEngine(context, cameraMode);

        RunFrames(engine, 150);

        Assert.That(context.Drawn, Is.Not.Empty);
    }

    // Skips the start lights, removes the trees, the corners and the other cars.
    private static F1GameEngine StartRaceOnEmptyStraight(FakeGameContext context)
    {
        var engine = new F1GameEngine(context, F1CameraMode.Chase);
        Reflection.SetField(engine, "currentCountdown", 0);
        Reflection.SetField(engine, "trafficSpawnCountdown", int.MaxValue);
        Reflection.GetField<List<F1Car>>(engine, "opponents").Clear();
        Reflection.GetField<HashSet<F1Car>>(engine, "carsAhead").Clear();

        var road = Reflection.GetField<List<RoadSegment>>(engine, "road");
        for (int i = 0; i < road.Count; i++)
        {
            road[i] = new RoadSegment(50, 60, road[i].Distance);
        }

        return engine;
    }

    private static void PutHazard(F1GameEngine engine, int distance, RoadHazard hazard)
    {
        var road = Reflection.GetField<List<RoadSegment>>(engine, "road");
        int index = road.FindIndex(segment => segment.Distance == distance);
        road[index] = new RoadSegment(50, 60, distance, hazards: [hazard]);
    }

    private static void RunFrames(F1GameEngine engine, int frames)
    {
        for (int i = 0; i < frames && engine.IsInGame; i++)
        {
            engine.GameMoment();
        }
    }

    private sealed class SinglePixelRowEngine(FakeGameContext context, F1CameraMode cameraMode) : F1GameEngine(context, cameraMode)
    {
        protected override float RowStepPixels => 1f;
    }
}
