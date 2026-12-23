using Mtf.Games.General.Arcade;
using Mtf.Games.Interfaces;
using System.Diagnostics.CodeAnalysis;

namespace Mtf.Games.BuildingSite;

/// <summary>
/// The building site seen from above: dig the foundation pit with the excavator into the truck, haul the soil to the dump site,
/// press the access road flat with the roller and pour the slab with the concrete mixer; then the builders put up the house.
/// The time is the score, the lower the better. The arrows drive the machine, the center button (Space) digs, dumps, unloads
/// or pours, the secondary button (Enter) takes the next machine, and the keys 1 to 4 of a keyboard pick a machine.
/// P pauses and R starts the same plot again. The rules run in steps of a sixtieth of a second, two in every game moment.
/// </summary>
public partial class BuildingSiteGameEngine(IGameContext? context, int? plotNumber = null, Random? randomSource = null)
    : ArcadeGameEngineBase(context, randomSource)
{
    /// <summary>
    /// Seconds of one step of the rules, as in the browser version.
    /// </summary>
    public const double StepSeconds = 1.0 / 60.0;

    /// <summary>
    /// Steps in one game moment: a moment of about 33 milliseconds plays them in real time.
    /// </summary>
    public const int StepsPerMoment = 2;

    /// <summary>
    /// The plot numbers a new game picks from when no number is given.
    /// </summary>
    public const int MaxPlotNumber = 999;

    // The finished house stays on the screen for this many game moments; a new press of Space or Enter ends it sooner.
    private const int ShowHouseMoments = 90;
    private const int ShowHouseLockedMoments = 10;

    private static readonly char[] MachineKeys = ['1', '2', '3', '4'];

    // Assigned before the base constructor starts the first game.
    private readonly int? requestedPlot = plotNumber;
    private readonly bool[] machineKeysDown = new bool[MachineKeys.Length];
    private readonly List<SiteEvent> momentEvents = [];

    // Assigned by SetupLevel, which the base constructor invokes.
    private ConstructionSite site = null!;
    private MachineKind? pickedMachine;
    private bool pauseKeyDown;
    private bool restartKeyDown;
    private bool pauseRequested;
    private bool restartRequested;
    private bool paused;
    private int shownHouseMoments;

    /// <summary>
    /// The site being built. Its rules can be driven directly, for example by a test.
    /// </summary>
    public ConstructionSite Site => site;

    /// <summary>
    /// The number of the plot: the same number gives the same hills, pit and road.
    /// </summary>
    public int PlotNumber => site.Seed;

    public bool IsPaused => paused;

    /// <summary>
    /// The result when the house is built, for example "House built in 7:15", else empty.
    /// The <see cref="ArcadeGameEngineBase.Score"/> is the same time in whole seconds.
    /// </summary>
    public string ResultText => site.IsDone ? $"House built in {SiteGuide.Clock(site.Time)}" : String.Empty;

    public override string ResultLine => ResultText.Length > 0 ? ResultText : base.ResultLine;

    protected override bool CenterButtonPauses => false;

    protected override string HudText => StatusText();

    protected override void SetupLevel()
    {
        site = new ConstructionSite(requestedPlot ?? PickPlotNumber());
        paused = false;
        shownHouseMoments = 0;
        pickedMachine = null;
        pauseRequested = false;
        restartRequested = false;
        momentEvents.Clear();

        // A key that is still down when the game starts acts only after it was let go.
        Array.Fill(machineKeysDown, true);
        pauseKeyDown = true;
        restartKeyDown = true;
    }

    /// <summary>
    /// Plays the moment, then reads the letter and digit keys of the same button states: they act in the next moment.
    /// </summary>
    public override IButtonStates? GameMoment()
    {
        var buttonStates = base.GameMoment();
        ReadKeys(buttonStates);
        return buttonStates;
    }

    protected override void UpdateGame()
    {
        if (restartRequested)
        {
            restartRequested = false;
            var plot = site.Seed;
            site = new ConstructionSite(plot);
            paused = false;
            shownHouseMoments = 0;
            PlayTone(520, 60);
            return;
        }

        if (pauseRequested)
        {
            pauseRequested = false;
            if (!site.IsDone)
            {
                paused = !paused;
                PlayTone(440, 40);
            }
        }

        if (paused)
        {
            pickedMachine = null;
            return;
        }

        if (site.IsDone)
        {
            ShowHouse();
            return;
        }

        var input = new SiteInput(
            Buttons.HorizontalAxis,
            -Buttons.VerticalAxis,
            Buttons.WasPressed(ArcadeButton.Center),
            Buttons.WasPressed(ArcadeButton.Secondary),
            pickedMachine);
        pickedMachine = null;

        momentEvents.Clear();
        for (var step = 0; step < StepsPerMoment; step++)
        {
            // A press acts once: in the first step of the moment.
            site.Step(step == 0 ? input : input with { Act = false, NextMachine = false, Pick = null }, StepSeconds);
            momentEvents.AddRange(site.Events);
        }

        PlaySounds();
    }

    // The finished house stays on the screen for a while, then the game is won with the time as its score.
    private void ShowHouse()
    {
        shownHouseMoments++;
        var skipped = shownHouseMoments > ShowHouseLockedMoments
            && (Buttons.WasPressed(ArcadeButton.Center) || Buttons.WasPressed(ArcadeButton.Secondary));
        if (skipped || shownHouseMoments >= ShowHouseMoments)
        {
            AddScore((int)Math.Floor(site.Time));
            CompleteLevel();
        }
    }

    private void ReadKeys(IButtonStates? buttonStates)
    {
        if (buttonStates is not IKeyButtonStates keys)
        {
            return;
        }

        for (var i = 0; i < MachineKeys.Length; i++)
        {
            var down = keys.IsKeyPressed(MachineKeys[i]);
            if (down && !machineKeysDown[i])
            {
                pickedMachine = (MachineKind)i;
            }

            machineKeysDown[i] = down;
        }

        var pauseDown = keys.IsKeyPressed('P');
        pauseRequested |= pauseDown && !pauseKeyDown;
        pauseKeyDown = pauseDown;

        var restartDown = keys.IsKeyPressed('R');
        restartRequested |= restartDown && !restartKeyDown;
        restartKeyDown = restartDown;
    }

    // One short tone in a moment: the most important thing that happened in it.
    private void PlaySounds()
    {
        var best = -1;
        (int Frequency, int Length) tone = default;
        foreach (var siteEvent in momentEvents)
        {
            var (rank, frequency, length) = ToneOf(siteEvent);
            if (rank > best)
            {
                best = rank;
                tone = (frequency, length);
            }
        }

        if (best >= 0)
        {
            PlayTone(tone.Frequency, tone.Length);
        }
    }

    private static (int Rank, int Frequency, int Length) ToneOf(SiteEvent siteEvent) => siteEvent switch
    {
        SiteEvent.Swap => (0, 650, 40),
        SiteEvent.Scoop => (1, 420, 60),
        SiteEvent.Dump => (2, 110, 80),
        SiteEvent.Scraped => (3, 300, 30),
        SiteEvent.Scooped => (4, 260, 120),
        SiteEvent.Dumped => (5, 180, 120),
        SiteEvent.Loaded => (6, 740, 100),
        SiteEvent.Hauled => (7, 880, 140),
        SiteEvent.Pour => (8, 150, 250),
        SiteEvent.Poured => (9, 520, 150),
        SiteEvent.Build => (10, 659, 150),
        _ => (11, 1047, 300)
    };

    [SuppressMessage("Security", "CA5394:Do not use insecure randomness", Justification = "The number of a plot in a game, not a secret.")]
    private int PickPlotNumber() => Randomizer.Next(1, MaxPlotNumber + 1);

    private string StatusText()
    {
        var machine = site.ActiveMachine;
        var cargo = SiteGuide.CargoOf(machine);
        return cargo.Length > 0
            ? $"{SiteGuide.NameOf(machine.Kind)} · {cargo} · {SiteGuide.Clock(site.Time)}"
            : $"{SiteGuide.NameOf(machine.Kind)} · {SiteGuide.Clock(site.Time)}";
    }
}
