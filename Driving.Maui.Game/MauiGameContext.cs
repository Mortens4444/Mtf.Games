using Mtf.Drawing;
using Mtf.Drawing.Geometry;
using Mtf.Drawing.Interfaces;
using Mtf.Drawing.Render;
using Mtf.Games.General;
using Mtf.Games.Interfaces;
using Mtf.Games.Town;
using System.Globalization;
using System.Text;
using DrawingColor = System.Drawing.Color;
using PointF = System.Drawing.PointF;
using SizeF = System.Drawing.SizeF;

namespace Driving.Maui.Game;

/// <summary>
/// The game context of the MAUI host: a web page in a HybridWebView paints everything. A town game tells it its town
/// (<see cref="ISceneContext"/>), which the page shows in three dimensions; whatever the games draw on the canvas (the
/// status lines, the small map, the menu) goes to the page as a list of shapes, painted over the town. The game thread
/// fills a frame and hands it over at <see cref="Update"/>; the UI thread sends the newest one to the page and takes
/// the page's messages: its size and the keys.
/// </summary>
public sealed partial class MauiGameContext : IGameContext, ISceneContext, IPolygonCanvas, ITextMeasureContext, IGameSettings, ISoundEffectContext, IDisposable
{
    private const float DefaultFontSize = 12f;
    private const float ReferenceHeight = 300f;

    // The width of a character of the page's font (a monospaced one) in its size, and the height of a line.
    private const float CharacterWidth = 0.55f;
    private const float LineSpacing = 1.2f;

    private readonly HybridWebView web;
    private readonly FileGameSettings settings;
    private readonly Lock sync = new();
    private readonly HashSet<string> pressed = [];

    // The keys pressed since the game last read the buttons: a tap shorter than a moment still counts once.
    private readonly HashSet<string> struck = [];
    private readonly StringBuilder shapes = new();
    private string? moment;
    private string? scenery;
    private string? pendingScenery;
    private string? outgoing;
    private int scheduled;
    private int width = 1200;
    private int height = 900;
    private bool ready;
    private bool touch;

    public MauiGameContext(HybridWebView web, string settingsPath)
    {
        this.web = web ?? throw new ArgumentNullException(nameof(web));
        settings = new FileGameSettings(settingsPath);
        web.RawMessageReceived += (_, e) => Receive(e.Message);
        OpenSound();
    }

    /// <summary>The page is ready, the first time or loaded again (on the UI thread): the game can start.</summary>
    public event Action? Ready;

    /// <summary>The game has ended (the menu's Exit): the host leaves its page (on the UI thread).</summary>
    public event Action? Closed;

    /// <summary>The page shows buttons on a touch screen: the small map of a town game goes to the top.</summary>
    public bool Touch
    {
        get
        {
            lock (sync)
            {
                return touch;
            }
        }
    }

    public int ScreenWidth
    {
        get
        {
            lock (sync)
            {
                return width;
            }
        }
    }

    public int ScreenHeight
    {
        get
        {
            lock (sync)
            {
                return height;
            }
        }
    }

    public int HorizontalCenter => ScreenWidth / 2;

    public int VerticalCenter => ScreenHeight / 2;

    // ---- The frame, filled by the game thread.
    public void Clear()
    {
        shapes.Clear();
        moment = null;
    }

    public void Draw(IPrimitive primitive, DrawingColor color)
    {
        switch (primitive)
        {
            case RectanglePrimitive box:
                Shape("r", box.Rect.X, box.Rect.Y, box.Rect.Width, box.Rect.Height).Colour(color).Append(',').Append(box.Fill ? 1 : 0).Append(',').Number(box.Thickness).End();
                break;
            case CirclePrimitive circle:
                Shape("c", (float)circle.Circle.Center.X, (float)circle.Circle.Center.Y, circle.Circle.Radius).Colour(color).Append(',').Append(circle.Fill ? 1 : 0).End();
                break;
            case LinePrimitive line:
                Shape("l", line.Line.A.X, line.Line.A.Y, line.Line.B.X, line.Line.B.Y).Colour(color).Append(',').Number(line.Thickness).End();
                break;
            case PointPrimitive point:
                Shape("r", (float)point.ShapeData.Point.X, (float)point.ShapeData.Point.Y, 3f, 3f).Colour(color).Append(",1,1").End();
                break;
            case TextPrimitive text:
                Shape("t", (float)text.Layout.Position.X, (float)text.Layout.Position.Y).Append(',').Text(text.Layout.Text).Append(',').Number(PixelsOf(text.Layout.FontSize)).Colour(color).End();
                break;
        }
    }

    public void FillPolygon(PointF[] points, DrawingColor color)
    {
        ArgumentNullException.ThrowIfNull(points);
        Separate();
        shapes.Append("[\"p\",[");
        for (var k = 0; k < points.Length; k++)
        {
            if (k > 0)
            {
                shapes.Append(',');
            }

            Number(points[k].X).Append(',');
            Number(points[k].Y);
        }

        shapes.Append(']');
        Colour(color).End();
    }

    public void ShowScenery(TownScenery scenery)
    {
        var json = TownSceneJson.Write(scenery);
        lock (sync)
        {
            this.scenery = json;
            pendingScenery = json;
        }
    }

    public void ShowMoment(TownMoment moment) => this.moment = TownSceneJson.Write(moment);

    /// <summary>The frame is done: it goes to the page (a newer one replaces it while it waits for the UI thread).</summary>
    public void Update()
    {
        var frame = new StringBuilder(shapes.Length + (moment?.Length ?? 0) + 32);
        frame.Append('{');
        if (moment is not null)
        {
            frame.Append("\"moment\":").Append(moment).Append(',');
        }

        frame.Append("\"hud\":[").Append(shapes).Append("]}");
        Volatile.Write(ref outgoing, frame.ToString());
        if (Interlocked.Exchange(ref scheduled, 1) == 0)
        {
            web.Dispatcher.Dispatch(Send);
        }
    }

    // On the UI thread: the scenery when the page has not got it yet, then the newest frame.
    private void Send()
    {
        Volatile.Write(ref scheduled, 0);
        string? town;
        lock (sync)
        {
            town = ready ? pendingScenery : null;
            if (town is not null)
            {
                pendingScenery = null;
            }
        }

        if (town is not null)
        {
            web.SendRawMessage($"{{\"scenery\":{town}}}");
        }

        if (ready && Interlocked.Exchange(ref outgoing, null) is { } frame)
        {
            web.SendRawMessage(frame);
        }
    }

    // ---- The messages of the page: "ready", "size:w,h", "down:Key", "up:Key", "release".
    private void Receive(string? message)
    {
        if (message is null)
        {
            return;
        }

        var start = false;
        lock (sync)
        {
            if (message == "ready")
            {
                // A page loaded again gets the town again.
                pendingScenery = scenery;
                start = true;
                ready = true;
            }
            else if (message == "touch")
            {
                touch = true;
            }
            else if (message == "release")
            {
                pressed.Clear();
                struck.Clear();
            }
            else if (message.StartsWith("size:", StringComparison.Ordinal))
            {
                var size = message[5..].Split(',');
                if (size.Length == 2 && int.TryParse(size[0], CultureInfo.InvariantCulture, out var w) && int.TryParse(size[1], CultureInfo.InvariantCulture, out var h) && w > 0 && h > 0)
                {
                    width = w;
                    height = h;
                }
            }
            else if (message.StartsWith("down:", StringComparison.Ordinal))
            {
                pressed.Add(message[5..]);
                struck.Add(message[5..]);
            }
            else if (message.StartsWith("up:", StringComparison.Ordinal))
            {
                pressed.Remove(message[3..]);
            }
        }

        // (Android hands the page's messages over on a thread of its own: the page is spoken to on the UI thread only)
        if (start)
        {
            web.Dispatcher.Dispatch(() => Ready?.Invoke());
        }
    }

    public IButtonStates GetButtonStates()
    {
        lock (sync)
        {
            var keys = new HashSet<string>(pressed);
            keys.UnionWith(struck);
            struck.Clear();
            return new MauiButtonStates(keys);
        }
    }

    // ---- Texts: the page paints them in a monospaced font, so their size is known here.
    private float TextScale => MathF.Max(1f, MathF.Round(ScreenHeight / ReferenceHeight * 4f) / 4f);

    private float PixelsOf(float fontSize) => (fontSize > 0f ? fontSize : DefaultFontSize) * TextScale;

    public SizeF MeasureText(string text, FontType fontType)
    {
        ArgumentNullException.ThrowIfNull(text);
        var pixels = PixelsOf(new TextPrimitive(0f, 0f, text, fontType).Layout.FontSize);
        return new SizeF(text.Length * pixels * CharacterWidth, pixels * LineSpacing);
    }

    public void ShowOnMiddleOfScreen(string text, FontType fontType, int v2)
    {
        ArgumentNullException.ThrowIfNull(text);
        var size = MeasureText(text, fontType);
        var primitive = new TextPrimitive(0f, 0f, text, fontType);
        primitive.Layout = new TextLayout
        {
            Text = text,
            FontSize = primitive.Layout.FontSize,
            Position = new PointF(MathF.Max(0f, HorizontalCenter - size.Width / 2f), MathF.Max(0f, VerticalCenter - size.Height / 2f + v2 * TextScale))
        };
        Draw(primitive, DrawingColor.Black);
    }

    // ---- The settings, in the app's own folder.
    public string? ReadSetting(string name) => settings.ReadSetting(name);

    public void WriteSetting(string name, string value) => settings.WriteSetting(name, value);

    // ---- The application.
    public void Start(string destinationAppName)
    {
    }

    public void StartGame()
    {
    }

    public void StopApplication() => Close();

    public void Finish() => Close();

    private void Close() => web.Dispatcher.Dispatch(() => Closed?.Invoke());

    public void PlayGameOver() => PlayTone(200, 300);

    public void PlayYouWon() => PlayTone(880, 200);

    public void PlayTone(int frequency, int durationMilliseconds) => Tone(frequency, durationMilliseconds);

    // The sound of the platform: Windows mixes the tones, the engine and the sirens on its sound device; elsewhere
    // the game is silent for now.
    partial void OpenSound();

    partial void Tone(int frequency, int milliseconds);

    partial void CloseSound();

    public void Dispose() => CloseSound();

    // ---- Writing the shapes: ["kind",numbers...,"#colour",...].
    private MauiGameContext Shape(string kind, params ReadOnlySpan<float> numbers)
    {
        Separate();
        shapes.Append("[\"").Append(kind).Append('"');
        foreach (var number in numbers)
        {
            shapes.Append(',');
            Number(number);
        }

        return this;
    }

    private void Separate()
    {
        if (shapes.Length > 0)
        {
            shapes.Append(',');
        }
    }

    private MauiGameContext Number(float value)
    {
        shapes.Append(MathF.Round(value, 2).ToString(CultureInfo.InvariantCulture));
        return this;
    }

    private MauiGameContext Append(string text)
    {
        shapes.Append(text);
        return this;
    }

    private MauiGameContext Append(char character)
    {
        shapes.Append(character);
        return this;
    }

    private MauiGameContext Append(int number)
    {
        shapes.Append(number.ToString(CultureInfo.InvariantCulture));
        return this;
    }

    private MauiGameContext Colour(DrawingColor color)
    {
        shapes.Append(",\"").Append(TownSceneJson.Colour(color)).Append('"');
        return this;
    }

    private MauiGameContext Text(string text)
    {
        shapes.Append(System.Text.Json.JsonSerializer.Serialize(text, TextJson.Default.String));
        return this;
    }

    private void End() => shapes.Append(']');
}

/// <summary>The writing of a text into a JSON string without reflection (trimmed builds).</summary>
[System.Text.Json.Serialization.JsonSerializable(typeof(string))]
internal sealed partial class TextJson : System.Text.Json.Serialization.JsonSerializerContext;
