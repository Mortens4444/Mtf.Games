using Mtf.Drawing;
using Mtf.Drawing.Interfaces;
using Mtf.Games.Interfaces;
using System.Drawing;

namespace Mtf.Games.Tests.Fakes;

public class FakeGameContext : IGameContext, IGameSettings
{
    public Dictionary<string, string> Settings { get; } = [];

    public string? ReadSetting(string name) => Settings.TryGetValue(name, out var value) ? value : null;

    public void WriteSetting(string name, string value) => Settings[name] = value;

    public int ScreenWidth { get; set; } = 100;
    public int ScreenHeight { get; set; } = 100;
    public int HorizontalCenter => ScreenWidth / 2;
    public int VerticalCenter => ScreenHeight / 2;

    public List<IPrimitive> Drawn { get; } = [];
    public List<(IPrimitive Primitive, Color Color)> DrawnColors { get; } = [];
    public List<string> Texts { get; } = [];
    public List<string> Calls { get; } = [];
    public Queue<IButtonStates> ButtonStateQueue { get; } = new();
    public int MaxButtonStateReads { get; init; } = 1000;
    private int buttonStateReads;
    public FakeButtonStates DefaultButtonStates { get; set; } = new();

    public void Clear() => Calls.Add(nameof(Clear));
    public void Update() => Calls.Add(nameof(Update));
    public void Draw(IPrimitive primitive, Color color)
    {
        Drawn.Add(primitive);
        DrawnColors.Add((primitive, color));
    }

    public void ShowOnMiddleOfScreen(string text, FontType fontType, int v2)
    {
        Calls.Add(nameof(ShowOnMiddleOfScreen));
        Texts.Add(text);
    }

    public IButtonStates GetButtonStates()
    {
        Calls.Add(nameof(GetButtonStates));
        if (++buttonStateReads > MaxButtonStateReads)
        {
            throw new InvalidOperationException($"GetButtonStates called more than {MaxButtonStateReads} times; game loop is probably stuck.");
        }
        return ButtonStateQueue.Count > 0 ? ButtonStateQueue.Dequeue() : DefaultButtonStates;
    }

    public void PlayGameOver() => Calls.Add(nameof(PlayGameOver));
    public void PlayYouWon() => Calls.Add(nameof(PlayYouWon));
    public void Start(string destinationAppName) => Calls.Add(nameof(Start));
    public void StopApplication() => Calls.Add(nameof(StopApplication));
    public void Finish() => Calls.Add(nameof(Finish));
    public void StartGame() => Calls.Add(nameof(StartGame));
}

/// <summary>A host that has a volume too: the menu shows it on its Settings page.</summary>
public sealed class FakeSoundGameContext : FakeGameContext, ISoundVolumeContext
{
    /// <summary>The volume the menu has set (full at first).</summary>
    public float SoundVolume { get; set; } = 1f;
}

/// <summary>A host that shows the town itself: it keeps what the town games tell it.</summary>
public sealed class FakeSceneGameContext : FakeGameContext, ISceneContext
{
    public List<Mtf.Games.Town.TownScenery> Sceneries { get; } = [];

    public List<Mtf.Games.Town.TownMoment> Moments { get; } = [];

    public void ShowScenery(Mtf.Games.Town.TownScenery scenery) => Sceneries.Add(scenery);

    public void ShowMoment(Mtf.Games.Town.TownMoment moment) => Moments.Add(moment);
}
