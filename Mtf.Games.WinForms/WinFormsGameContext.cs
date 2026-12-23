using Mtf.Drawing;
using Mtf.Drawing.Geometry;
using Mtf.Drawing.Interfaces;
using Mtf.Drawing.Render;
using Mtf.Games.Interfaces;

namespace Mtf.Games.WinForms;

/// <summary>
/// Game context of a Windows Forms window. The game thread fills the draw queue and reads the buttons,
/// the UI thread paints the finished frame and collects the key events.
/// </summary>
public class WinFormsGameContext : IGameContext, ISoundEffectContext, ITextMeasureContext, IVehicleSpriteCanvas, IAirwolfSceneryCanvas,
    IPolygonCanvas, IGameSettings, IVehicleSoundContext, ISoundVolumeContext
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<VehicleSpriteSheet?>> VehicleSheets = new();

    public bool TryDrawVehicle(string sheet, RectangleF bounds, float yaw, float tilt, float steer, int frame) =>
        TryDrawVehicle(sheet, bounds, yaw, tilt, steer, frame, 0f);

    public bool TryDrawVehicle(string sheet, RectangleF bounds, float yaw, float tilt, float steer, int frame,
        float highlight, string? clip = null)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0 ||
            FindVehicleSheet(sheet)?.Select(bounds, yaw, tilt, steer, frame, highlight, clip) is not { } sprite)
        {
            return false;
        }

        Draw(sprite, Color.White);
        return true;
    }

    public RectangleF VehicleVisibleBounds(string sheet, RectangleF bounds, float yaw, float tilt, float steer, int frame) =>
        FindVehicleSheet(sheet)?.Select(bounds, yaw, tilt, steer, frame)?.VisibleBounds ?? bounds;

    void IAirwolfSceneryCanvas.DrawAirwolfScenery(RectangleF field, float scroll, bool dusk) =>
        Draw(new AirwolfBackdrop(field, scroll, dusk), Color.White);

    void IAirwolfSceneryCanvas.DrawAirwolfGround(RectangleF field, PointF[] profile, float unit, bool dusk) =>
        Draw(new AirwolfGround(field, profile, unit, dusk), Color.White);

    bool IAirwolfSceneryCanvas.TryDrawAirwolfPlant(PointF anchor, float size, bool tree, bool dusk, uint seed)
    {
        Draw(new AirwolfPlant(anchor, size, tree, dusk, seed), Color.White);
        return true;
    }

    private Audio.WaveOutVehicleSound? vehicleSound;
    private float soundVolume = Audio.SoundLevel.Of(General.FileGameSettings.Default);

    public void SetEngine(float revolutions, float load) => VehicleSound()?.SetEngine(revolutions, load);

    public void SetSiren(SirenKind kind, float volume) => VehicleSound()?.SetSiren(kind, volume);

    /// <summary>
    /// The volume of every sound, from 0 to 1: the one kept in the settings at first (<see cref="Audio.SoundLevel"/>),
    /// then as the menu sets it.
    /// </summary>
    public float SoundVolume
    {
        get => soundVolume;
        set
        {
            soundVolume = Math.Clamp(value, 0f, 1f);
            if (vehicleSound is { } sound)
            {
                sound.Volume = soundVolume;
            }
        }
    }

    // Opened at the first sound, closed with the window.
    private Audio.WaveOutVehicleSound? VehicleSound()
    {
        if (vehicleSound is null && !form.IsDisposed)
        {
            vehicleSound = new Audio.WaveOutVehicleSound { Volume = soundVolume };
        }

        return vehicleSound;
    }

    public string? ReadSetting(string name) => General.FileGameSettings.Default.ReadSetting(name);

    public void WriteSetting(string name, string value) => General.FileGameSettings.Default.WriteSetting(name, value);

    public void FillPolygon(PointF[] points, Color color)
    {
        ArgumentNullException.ThrowIfNull(points);

        // A copy: the game may reuse its array for the next polygon of the same frame.
        Draw(new FilledPolygon([.. points]), color);
    }

    public void FillPolygon(PointF[] points, Color color, bool smooth)
    {
        ArgumentNullException.ThrowIfNull(points);
        Draw(new FilledPolygon([.. points], smooth), color);
    }

    private static VehicleSpriteSheet? FindVehicleSheet(string sheet) =>
        VehicleSheets.GetOrAdd(sheet, name => new Lazy<VehicleSpriteSheet?>(() => LoadVehicleSheet(name))).Value;

    private static VehicleSpriteSheet? LoadVehicleSheet(string name)
    {
        string besideGame = Path.Combine(AppContext.BaseDirectory, "sprites", name + ".json");
        string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Mtf.Games", "sprites", name + ".json");
        return ReadVehicleSheet(besideGame) ?? ReadVehicleSheet(local);
    }

    private static VehicleSpriteSheet? ReadVehicleSheet(string description)
    {
        try
        {
            return VehicleSpriteSheet.Load(description);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException
            or ArgumentException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private const float DefaultFontSize = 12f;

    // The text keeps its size up to this window height and grows with the window above it, so it stays readable on a full screen.
    private const float ReferenceHeight = 300f;
    private const int MinToneFrequency = 37;
    private const int MaxToneFrequency = 32767;
    private const int MaxMeasuredTexts = 256;

    private readonly Form form;
    private readonly object sync = new();
    private readonly HashSet<Keys> pressedKeys = [];
    private readonly List<(IPrimitive primitive, Color color)> drawQueue = [];
    private readonly Dictionary<float, Font> fonts = [];
    private readonly Dictionary<(string Text, float FontSize), SizeF> measuredTexts = [];

    // The frame handed over to the UI thread. The game thread only replaces the reference.
    private (IPrimitive primitive, Color color)[] frame = [];
    private Size screenSize;
    private int toneIsPlaying;

    public WinFormsGameContext(Form form)
    {
        ArgumentNullException.ThrowIfNull(form);

        this.form = form;
        screenSize = ClientSizeOrDefault(form.ClientSize, new Size(1, 1));
        form.ClientSizeChanged += (_, _) => RememberScreenSize();
        form.Disposed += (_, _) =>
        {
            DisposeFonts();
            vehicleSound?.Dispose();
        };
    }

    public int ScreenWidth
    {
        get
        {
            lock (sync)
            {
                return screenSize.Width;
            }
        }
    }

    public int ScreenHeight
    {
        get
        {
            lock (sync)
            {
                return screenSize.Height;
            }
        }
    }

    public int HorizontalCenter => ScreenWidth / 2;
    public int VerticalCenter => ScreenHeight / 2;

    public void Clear()
    {
        drawQueue.Clear();
    }

    public void Draw(IPrimitive primitive, Color color)
    {
        drawQueue.Add((primitive, color));
    }

    public void Update()
    {
        Volatile.Write(ref frame, [.. drawQueue]);

        // The window can be closed while the game thread is still running.
        if (form.IsDisposed)
        {
            return;
        }

        try
        {
            form.Invalidate();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    public void Render(Graphics g)
    {
        ArgumentNullException.ThrowIfNull(g);

        g.Clear(Color.White);

        var brushes = new Dictionary<Color, SolidBrush>();
        var pens = new Dictionary<(Color, float), Pen>();
        try
        {
            foreach (var (primitive, color) in Volatile.Read(ref frame))
            {
                if (!brushes.TryGetValue(color, out var brush))
                {
                    brush = new SolidBrush(color);
                    brushes.Add(color, brush);
                }

                RenderPrimitive(g, primitive, color, brush, pens);
            }
        }
        finally
        {
            foreach (var brush in brushes.Values)
            {
                brush.Dispose();
            }

            foreach (var pen in pens.Values)
            {
                pen.Dispose();
            }
        }
    }

    public IButtonStates GetButtonStates()
    {
        // A copy: the UI thread keeps changing the set of the pressed keys.
        lock (sync)
        {
            return new WinFormsButtonStates([.. pressedKeys]);
        }
    }

    public void KeyDown(Keys key)
    {
        lock (sync)
        {
            pressedKeys.Add(key);
        }
    }

    public void KeyUp(Keys key)
    {
        lock (sync)
        {
            pressedKeys.Remove(key);
        }
    }

    /// <summary>
    /// Forgets every pressed key. The window gets no key up event when it loses the focus while a key is held.
    /// </summary>
    public void ReleaseKeys()
    {
        lock (sync)
        {
            pressedKeys.Clear();
        }
    }

    public void Start(string destinationAppName) { }

    public void StopApplication() => RunOnUiThread(Application.Exit);

    public void Finish() => RunOnUiThread(form.Close);

    // (tones of the game's own, not the sounds of Windows: they follow the volume set)
    public void PlayGameOver() => PlayTone(200, 300);

    public void PlayYouWon() => PlayTone(880, 200);

    public void StartGame() { }

    /// <summary>
    /// Plays a short tone without blocking the game loop, at the volume set (<see cref="SoundVolume"/>): mixed with
    /// the other sounds on the sound device; with the beep of the system when that cannot be opened. A tone is dropped
    /// when the previous one is still playing.
    /// </summary>
    public void PlayTone(int frequency, int durationMilliseconds)
    {
        if (soundVolume <= 0f)
        {
            return;
        }

        if (VehicleSound() is { Opened: true } sound)
        {
            sound.PlayTone(frequency, durationMilliseconds);
            return;
        }

        if (Interlocked.Exchange(ref toneIsPlaying, 1) == 1)
        {
            return;
        }

        var hertz = Math.Max(MinToneFrequency, Math.Min(MaxToneFrequency, frequency));
        var milliseconds = Math.Max(1, Math.Min(1000, durationMilliseconds));
        Task.Run(() =>
        {
            try
            {
                Console.Beep(hertz, milliseconds);
            }
            catch (Exception ex) when (ex is PlatformNotSupportedException or IOException)
            {
            }
            finally
            {
                Volatile.Write(ref toneIsPlaying, 0);
            }
        });
    }

    /// <summary>
    /// The box a text is painted in: the same font and scale as the game draws it with.
    /// DrawString starts the first glyph a little after the position of the text. The box has the same margin
    /// at its end, so a box that is placed in the middle puts the text itself in the middle.
    /// </summary>
    public SizeF MeasureText(string text, FontType fontType)
    {
        ArgumentNullException.ThrowIfNull(text);

        var layout = new TextPrimitive(0f, 0f, text, fontType).Layout;
        var fontSize = ScaledFontSize(layout.FontSize);

        // A menu measures the same few texts in every frame, and a measurement creates a font and a graphics object.
        lock (measuredTexts)
        {
            if (measuredTexts.TryGetValue((text, fontSize), out var known))
            {
                return known;
            }
        }

        using var font = CreateFont(fontSize);
        using var graphics = Graphics.FromHwnd(IntPtr.Zero);
        var (margin, length) = MeasureGlyphs(graphics, text, font);
        var size = new SizeF(length + 2f * margin, graphics.MeasureString(text, font).Height);
        lock (measuredTexts)
        {
            // A text with a score in it would fill the cache for ever.
            if (measuredTexts.Count >= MaxMeasuredTexts)
            {
                measuredTexts.Clear();
            }

            measuredTexts[(text, fontSize)] = size;
        }

        return size;
    }

    public void ShowOnMiddleOfScreen(string text, FontType fontType, int v2)
    {
        ArgumentNullException.ThrowIfNull(text);

        var primitive = new TextPrimitive(0f, 0f, text, fontType);
        using var font = CreateFont(ScaledFontSize(primitive.Layout.FontSize));

        // The line itself, without the extra space that MeasureString adds below it.
        var lineHeight = TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding).Height;
        primitive.Layout = new TextLayout
        {
            Text = text,
            FontSize = primitive.Layout.FontSize,
            Position = new PointF(
                MathF.Max(0f, HorizontalCenter - MeasureText(text, fontType).Width / 2f),

                // The offset is given for the text at its normal size, and it grows with the text:
                // otherwise a second line would be drawn over a first one on a large window.
                MathF.Max(0f, VerticalCenter - lineHeight / 2f + v2 * TextScale))
        };

        Draw(primitive, Color.Black);
    }

    private static Size ClientSizeOrDefault(Size size, Size fallback)
    {
        return size.Width > 0 && size.Height > 0 ? size : fallback;
    }

    private static Font CreateFont(float size)
    {
        return new Font(SystemFonts.DefaultFont.FontFamily, size, FontStyle.Regular, GraphicsUnit.Pixel);
    }

    private float TextScale => MathF.Max(1f, MathF.Round(ScreenHeight / ReferenceHeight * 4f) / 4f);

    private float ScaledFontSize(float size)
    {
        return (size > 0f ? size : DefaultFontSize) * TextScale;
    }

    // Where DrawString puts the glyphs of a text: the space before the first glyph, and the length of the glyphs.
    // MeasureString would add a different space at each end, and TextRenderer measures with another engine than the one that paints.
    private static (float Margin, float Length) MeasureGlyphs(Graphics graphics, string text, Font font)
    {
        if (text.Length == 0)
        {
            return (0f, 0f);
        }

        using var format = new StringFormat();
        format.SetMeasurableCharacterRanges([new CharacterRange(0, text.Length)]);
        var regions = graphics.MeasureCharacterRanges(text, font, new RectangleF(0f, 0f, 1_000_000f, 1_000_000f), format);
        try
        {
            var bounds = regions[0].GetBounds(graphics);
            return (bounds.Left, bounds.Width);
        }
        finally
        {
            foreach (var region in regions)
            {
                region.Dispose();
            }
        }
    }

    // A minimized window reports an empty client area. The game keeps the last real size instead of collapsing.
    private void RememberScreenSize()
    {
        var size = form.ClientSize;
        if (size.Width <= 0 || size.Height <= 0)
        {
            return;
        }

        lock (sync)
        {
            screenSize = size;
        }
    }

    // Closing or exiting has to happen on the UI thread, the game loop calls these from its own thread.
    private void RunOnUiThread(Action action)
    {
        if (form.IsDisposed)
        {
            return;
        }

        try
        {
            form.BeginInvoke(action);
        }
        catch (InvalidOperationException)
        {
            // No window handle: the window was not shown yet or is already gone.
        }
    }

    private void RenderPrimitive(Graphics g, IPrimitive primitive, Color color, SolidBrush brush, Dictionary<(Color, float), Pen> pens)
    {
        switch (primitive)
        {
            case CirclePrimitive circle:
                var circleBounds = new RectangleF(
                    (float)circle.Circle.Center.X - circle.Circle.Radius,
                    (float)circle.Circle.Center.Y - circle.Circle.Radius,
                    circle.Circle.Radius * 2,
                    circle.Circle.Radius * 2);
                if (circle.Fill)
                {
                    g.FillEllipse(brush, circleBounds);
                }
                else
                {
                    g.DrawEllipse(GetPen(pens, color, 1f), circleBounds);
                }
                break;

            case RectanglePrimitive rectangle:
                if (rectangle.Fill)
                {
                    g.FillRectangle(brush, rectangle.Rect.X, rectangle.Rect.Y, rectangle.Rect.Width, rectangle.Rect.Height);
                }
                else
                {
                    g.DrawRectangle(GetPen(pens, color, rectangle.Thickness), rectangle.Rect.X, rectangle.Rect.Y, rectangle.Rect.Width - 1, rectangle.Rect.Height - 1);
                }
                break;

            case LinePrimitive line:
                g.DrawLine(GetPen(pens, color, line.Thickness), line.Line.A, line.Line.B);
                break;

            case PointPrimitive point:
                g.FillRectangle(
                    brush,
                    (float)point.ShapeData.Point.X,
                    (float)point.ShapeData.Point.Y,
                    3, 3);
                break;

            case TextPrimitive text:
                g.DrawString(
                    text.Layout.Text,
                    GetFont(text.Layout.FontSize),
                    brush,
                    (float)text.Layout.Position.X,
                    (float)text.Layout.Position.Y);
                break;

            case FilledPolygon polygon when polygon.Smooth:
                var mode = g.SmoothingMode;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.FillPolygon(brush, polygon.Points);
                g.SmoothingMode = mode;
                break;

            case FilledPolygon polygon:
                g.FillPolygon(brush, polygon.Points);
                break;

            case EllipsePrimitive or PolylinePrimitive or VehicleSpriteSheet.SpriteFrame or AirwolfBackdrop or AirwolfGround or AirwolfPlant:
                primitive.DrawOnGraphics(g, color);
                break;
        }
    }

    private static Pen GetPen(Dictionary<(Color, float), Pen> pens, Color color, float thickness)
    {
        var width = thickness > 0f ? thickness : 1f;
        if (!pens.TryGetValue((color, width), out var pen))
        {
            pen = new Pen(color, width);
            pens.Add((color, width), pen);
        }

        return pen;
    }

    // Painting runs on the UI thread only, so the fonts need no lock.
    private Font GetFont(float size)
    {
        size = ScaledFontSize(size);
        if (!fonts.TryGetValue(size, out var font))
        {
            font = CreateFont(size);
            fonts.Add(size, font);
        }

        return font;
    }

    private void DisposeFonts()
    {
        foreach (var font in fonts.Values)
        {
            font.Dispose();
        }

        fonts.Clear();
    }
}
