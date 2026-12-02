using Mtf.Drawing;
using Mtf.Drawing.Render;
using Mtf.Games.General;
using Mtf.Games.General.Arcade;
using Mtf.Games.Interfaces;
using System.Drawing;

namespace Mtf.Games.F1;

public class F1GameEngine : GameEngineBase
{
    private const int ScreenWidth = 100;
    private const int PlayerStartX = 46; // Near center
    private const int NumOpponents = 3;
    private const int CountdownFrames = 30; // Frames per countdown number (30 fps = 1 second)

    private RoadGenerator roadGenerator = null!;
    private List<RoadSegment> roadAhead = null!;
    private F1Car playerCar = null!;
    private List<F1Car> opponents = null!;
    private int totalDistance;
    private int playerPosition; // 1 = 1st place, 4 = 4th place
    private int countdownFramesRemaining; // Frames until next countdown number
    private int currentCountdown; // 0 = not started, 1 = "1", 2 = "2", 3 = "3", 4 = "Go", 5 = racing

    public F1GameEngine(IGameContext? gameContext) : base(gameContext)
    {
    }

    protected override void StartNewGame()
    {
        roadGenerator = new RoadGenerator();
        roadAhead = new List<RoadSegment>();

        // Generate initial road ahead
        for (int i = 0; i < 20; i++)
        {
            roadAhead.Add(roadGenerator.GenerateNextSegment(i));
        }

        playerCar = new F1Car(PlayerStartX, isAI: false);
        opponents = new List<F1Car>();

        // Create opponent cars at different X positions
        opponents.Add(new F1Car(35, isAI: true));
        opponents.Add(new F1Car(50, isAI: true));
        opponents.Add(new F1Car(65, isAI: true));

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
            playerCar.X = Math.Min(ScreenWidth - playerCar.Width, playerCar.X + 3);
        }

        // Update player car
        playerCar.UpdatePosition();
        totalDistance = playerCar.DistanceTraveled + (70 - playerCar.Y);

        // Check collision with road
        var playerRoadSegment = GetRoadSegmentAtCarPosition(playerCar);
        if (playerRoadSegment != null && !playerRoadSegment.IsCarOnRoad(playerCar.X, playerCar.Width))
        {
            Lost();
            return null;
        }

        // Update opponents
        foreach (var opponent in opponents)
        {
            opponent.UpdatePosition();
            var oppRoadSegment = GetRoadSegmentAtCarPosition(opponent);
            if (oppRoadSegment != null)
            {
                opponent.UpdateAI(oppRoadSegment);
            }

            // Check if opponent went off road (they crash too)
            if (oppRoadSegment != null && !oppRoadSegment.IsCarOnRoad(opponent.X, opponent.Width))
            {
                opponents.Remove(opponent);
                break; // Modify list during iteration, so break
            }

            // Check collision between player and opponent
            if (playerCar.CollidesWith(opponent))
            {
                Lost();
                return null;
            }
        }

        // Check if player lapped (very advanced player)
        if (totalDistance > 10000)
        {
            Won();
            return null;
        }

        // Generate new road segments as needed
        while (roadAhead.Count < 30)
        {
            roadAhead.Add(roadGenerator.GenerateNextSegment(totalDistance + roadAhead.Count));
        }

        // Remove road segments that are behind the camera
        while (roadAhead.Count > 0 && roadAhead[0].Distance < totalDistance - 5)
        {
            roadAhead.RemoveAt(0);
        }

        // Calculate player position
        CalculatePlayerPosition();

        // Draw game
        DrawGame();

        return buttonStates;
    }

    private RoadSegment? GetRoadSegmentAtCarPosition(F1Car car)
    {
        // Car is at Y=70, so find the corresponding road segment
        // Road is scrolled, so we need to find the segment that aligns with the car
        return roadAhead.FirstOrDefault(s => s.Distance >= totalDistance - 5 && s.Distance <= totalDistance + 5);
    }

    private void CalculatePlayerPosition()
    {
        playerPosition = 1; // Player starts as 1st
        foreach (var opponent in opponents)
        {
            if (opponent.DistanceTraveled + (70 - opponent.Y) > totalDistance)
            {
                playerPosition++;
            }
        }
    }

    private void DrawGame()
    {
        // Draw road from back to front for proper layering
        int roadStartY = 5;
        int roadLineHeight = 4;

        // Draw road segments
        for (int i = roadAhead.Count - 1; i >= 0; i--)
        {
            if (i < 0)
                break;

            var segment = roadAhead[i];
            int segmentDistance = segment.Distance;
            int relativeDistance = segmentDistance - (totalDistance - 80);

            if (relativeDistance < 0 || relativeDistance > 100)
                continue;

            int screenY = 95 - relativeDistance; // Convert to screen coordinates
            int roadLeft = segment.CenterX - segment.Width / 2;
            int roadRight = segment.CenterX + segment.Width / 2;

            // Draw grass (off-road)
            gameContext.DrawBox(0, screenY, roadLeft, roadLineHeight, true, Color.DarkGreen);
            gameContext.DrawBox(roadRight, screenY, ScreenWidth - roadRight, roadLineHeight, true, Color.DarkGreen);

            // Draw road
            gameContext.DrawBox(roadLeft, screenY, segment.Width, roadLineHeight, true, Color.Gray);

            // Draw road markings
            if ((segmentDistance / 5) % 2 == 0)
            {
                gameContext.DrawBox(segment.CenterX - 1, screenY, 2, roadLineHeight, true, Color.Yellow);
            }
        }

        // Draw opponent cars
        foreach (var opponent in opponents)
        {
            DrawCar(opponent);
        }

        // Draw player car (on top)
        DrawCar(playerCar);

        // Draw HUD
        var hudText = new TextPrimitive(new PointPrimitive(2, 2),
            $"Pos: {playerPosition}/4  Dist: {totalDistance}");
        gameContext.Draw(hudText, Color.Black);
    }

    private void DrawCar(F1Car car)
    {
        int screenX = car.X;
        int screenY = car.Y;
        var color = car.GetColor();

        gameContext.DrawBox(screenX, screenY, car.Width, car.Height, true, color);
        gameContext.DrawBox(screenX, screenY, car.Width, car.Height, false, Color.Black);
    }

    private void DrawCountdown()
    {
        // Draw road during countdown
        int roadStartY = 5;
        int roadLineHeight = 4;

        for (int i = roadAhead.Count - 1; i >= 0; i--)
        {
            if (i < 0)
                break;

            var segment = roadAhead[i];
            int segmentDistance = segment.Distance;
            int relativeDistance = segmentDistance - (totalDistance - 80);

            if (relativeDistance < 0 || relativeDistance > 100)
                continue;

            int screenY = 95 - relativeDistance;
            int roadLeft = segment.CenterX - segment.Width / 2;
            int roadRight = segment.CenterX + segment.Width / 2;

            gameContext.DrawBox(0, screenY, roadLeft, roadLineHeight, true, Color.DarkGreen);
            gameContext.DrawBox(roadRight, screenY, ScreenWidth - roadRight, roadLineHeight, true, Color.DarkGreen);
            gameContext.DrawBox(roadLeft, screenY, segment.Width, roadLineHeight, true, Color.Gray);

            if ((segmentDistance / 5) % 2 == 0)
            {
                gameContext.DrawBox(segment.CenterX - 1, screenY, 2, roadLineHeight, true, Color.Yellow);
            }
        }

        // Draw cars during countdown
        foreach (var opponent in opponents)
        {
            DrawCar(opponent);
        }
        DrawCar(playerCar);

        // Display large countdown text in center
        string countdownText = currentCountdown switch
        {
            3 => "3",
            2 => "2",
            1 => "1",
            0 => "GO!",
            _ => ""
        };

        if (!string.IsNullOrEmpty(countdownText))
        {
            var countdownMsg = new TextPrimitive(new PointPrimitive(40, 45), countdownText);
            gameContext.Draw(countdownMsg, Color.Red);
        }
    }
}
