using System.Runtime.InteropServices;

namespace EmojiWilds.WinForms.Game;

/// <summary>
/// Fills rectangles and draws text with Direct2D and DirectWrite into a GDI device context.
/// GDI and GDI+ draw the emoji without colors, DirectWrite draws them in color.
/// </summary>
/// <remarks>
/// The COM interfaces are called through their method tables, so the project needs no package for the interop.
/// The slot numbers are the positions of the methods in the interfaces of d2d1.h and dwrite.h, counted from the
/// three methods of IUnknown. One pixel is one device independent unit (96 DPI).
/// </remarks>
internal sealed unsafe class Direct2DSurface : IDisposable
{
    private const int RecreateTarget = unchecked((int)0x8899000C);
    private const int EnableColorFont = 4;
    private const int Clip = 2;
    private const int Bgra = 87;
    private const int Premultiplied = 1;
    private const int IgnoreAlpha = 3;
    private const int MaxPictures = 1024;

    private static readonly Guid Direct2DFactoryId = new("06152247-6f50-465a-9245-118bfd3b6007");
    private static readonly Guid DirectWriteFactoryId = new("b859ee5a-d838-4b5b-a2e8-1adc7d93db48");

    private readonly Dictionary<(string Family, float Size), nint> formats = [];
    private readonly Dictionary<(string Text, string Family, float Size, int Width, int Height), nint> pictures = [];
    private void* factory;
    private void* writeFactory;
    private void* target;
    private void* brush;
    private bool drawing;

    public Direct2DSurface()
    {
        void* created;
        var id = Direct2DFactoryId;
        Check(D2D1CreateFactory(0, &id, null, &created));
        factory = created;

        id = DirectWriteFactoryId;
        Check(DWriteCreateFactory(0, &id, &created));
        writeFactory = created;
    }

    /// <summary>
    /// Starts a frame on the device context. Every frame ends with <see cref="End"/>.
    /// </summary>
    public void Begin(nint deviceContext, Rectangle bounds)
    {
        ObjectDisposedException.ThrowIf(factory == null, this);

        CreateTarget();
        var rect = new Rect(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
        Check(((delegate* unmanaged[Stdcall]<void*, nint, Rect*, int>)Method(target, 57))(target, deviceContext, &rect));
        BeginDraw(target);
        drawing = true;
    }

    /// <summary>
    /// Ends the frame and copies it to the device context.
    /// </summary>
    public void End()
    {
        if (!drawing)
        {
            return;
        }

        drawing = false;
        var result = EndDraw(target);
        if (result == RecreateTarget)
        {
            // The device was lost: the next frame gets a new target.
            ReleaseTarget();
            return;
        }

        Check(result);
    }

    public void Clear(int rgb) => Clear(target, ColorF.From(rgb));

    public void Fill(float x, float y, float width, float height, int rgb)
    {
        SetColor(rgb);
        var rect = new RectF(x, y, x + width, y + height);
        ((delegate* unmanaged[Stdcall]<void*, RectF*, void*, void>)Method(target, 17))(target, &rect, brush);
    }

    /// <summary>
    /// Draws a text in the middle of a rectangle, without wrapping it.
    /// </summary>
    public void Text(string text, string family, float size, float x, float y, float width, float height, int rgb)
    {
        ArgumentNullException.ThrowIfNull(text);

        SetColor(rgb);
        DrawText(target, text, Format(family, size), new RectF(x, y, x + width, y + height));
    }

    /// <summary>
    /// Draws a text in its own colors (an emoji) in the middle of a rectangle. A color emoji takes milliseconds to draw,
    /// so it is drawn once into a picture with a transparent background, and the picture is copied from then on.
    /// </summary>
    public void Picture(string text, string family, float size, int x, int y, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (width <= 0 || height <= 0)
        {
            return;
        }

        var key = (text, family, size, width, height);
        if (!pictures.TryGetValue(key, out var picture))
        {
            if (pictures.Count >= MaxPictures)
            {
                // The pictures of earlier window sizes.
                ReleasePictures();
            }

            picture = (nint)DrawPicture(text, Format(family, size), width, height);
            pictures[key] = picture;
        }

        var rect = new RectF(x, y, x + width, y + height);

        // Opacity 1, nearest neighbor: the picture has the size of the rectangle.
        ((delegate* unmanaged[Stdcall]<void*, void*, RectF*, float, int, RectF*, void>)Method(target, 26))(target, (void*)picture, &rect, 1f, 0, null);
    }

    public void Dispose()
    {
        ReleaseTarget();
        foreach (var format in formats.Values)
        {
            Release((void*)format);
        }

        formats.Clear();
        Release(writeFactory);
        writeFactory = null;
        Release(factory);
        factory = null;
    }

    private static void* Method(void* instance, int slot) => (*(void***)instance)[slot];

    private static void Release(void* instance)
    {
        if (instance != null)
        {
            ((delegate* unmanaged[Stdcall]<void*, uint>)Method(instance, 2))(instance);
        }
    }

    private static void Check(int result) => Marshal.ThrowExceptionForHR(result);

    private static void BeginDraw(void* renderTarget) => ((delegate* unmanaged[Stdcall]<void*, void>)Method(renderTarget, 48))(renderTarget);

    private static int EndDraw(void* renderTarget) => ((delegate* unmanaged[Stdcall]<void*, ulong*, ulong*, int>)Method(renderTarget, 49))(renderTarget, null, null);

    private static void Clear(void* renderTarget, ColorF color) => ((delegate* unmanaged[Stdcall]<void*, ColorF*, void>)Method(renderTarget, 47))(renderTarget, &color);

    private void DrawText(void* renderTarget, string text, nint format, RectF rect)
    {
        fixed (char* characters = text)
        {
            // Natural measuring mode (0).
            ((delegate* unmanaged[Stdcall]<void*, char*, uint, void*, RectF*, void*, int, int, void>)Method(renderTarget, 27))(
                renderTarget, characters, (uint)text.Length, (void*)format, &rect, brush, EnableColorFont | Clip, 0);
        }
    }

    private void* DrawPicture(string text, nint format, int width, int height)
    {
        var size = new SizeF(width, height);
        var pixelFormat = new PixelFormat(Bgra, Premultiplied);
        void* pictureTarget;

        // A render target that shares the brush of the window and makes a bitmap of the window's device (no options, 0).
        Check(((delegate* unmanaged[Stdcall]<void*, SizeF*, void*, PixelFormat*, int, void**, int>)Method(target, 12))(
            target, &size, null, &pixelFormat, 0, &pictureTarget));
        try
        {
            BeginDraw(pictureTarget);
            Clear(pictureTarget, default);
            SetColor(0xFFFFFF);
            DrawText(pictureTarget, text, format, new RectF(0, 0, width, height));
            Check(EndDraw(pictureTarget));

            void* bitmap;
            Check(((delegate* unmanaged[Stdcall]<void*, void**, int>)Method(pictureTarget, 57))(pictureTarget, &bitmap));
            return bitmap;
        }
        finally
        {
            Release(pictureTarget);
        }
    }

    private void CreateTarget()
    {
        if (target != null)
        {
            return;
        }

        // A target for any device context: B8G8R8A8 without alpha, so the text can be drawn with ClearType.
        var properties = new RenderTargetProperties
        {
            PixelFormat = new PixelFormat(Bgra, IgnoreAlpha),
            DpiX = 96f,
            DpiY = 96f
        };
        void* created;
        Check(((delegate* unmanaged[Stdcall]<void*, RenderTargetProperties*, void**, int>)Method(factory, 16))(factory, &properties, &created));
        target = created;

        var color = ColorF.From(0);
        Check(((delegate* unmanaged[Stdcall]<void*, ColorF*, void*, void**, int>)Method(target, 8))(target, &color, null, &created));
        brush = created;
    }

    private void ReleaseTarget()
    {
        // The pictures and the brush belong to the device of the target.
        ReleasePictures();
        Release(brush);
        brush = null;
        Release(target);
        target = null;
    }

    private void ReleasePictures()
    {
        foreach (var picture in pictures.Values)
        {
            Release((void*)picture);
        }

        pictures.Clear();
    }

    private void SetColor(int rgb)
    {
        var color = ColorF.From(rgb);
        ((delegate* unmanaged[Stdcall]<void*, ColorF*, void>)Method(brush, 8))(brush, &color);
    }

    private nint Format(string family, float size)
    {
        if (formats.TryGetValue((family, size), out var format))
        {
            return format;
        }

        void* created;
        fixed (char* name = family)
        fixed (char* locale = "en-us")
        {
            // Normal weight (400), style (0) and stretch (5).
            Check(((delegate* unmanaged[Stdcall]<void*, char*, void*, int, int, int, float, char*, void**, int>)Method(writeFactory, 15))(
                writeFactory, name, null, 400, 0, 5, size, locale, &created));
        }

        // Centered (2) in both directions, no wrapping (1).
        Check(((delegate* unmanaged[Stdcall]<void*, int, int>)Method(created, 3))(created, 2));
        Check(((delegate* unmanaged[Stdcall]<void*, int, int>)Method(created, 4))(created, 2));
        Check(((delegate* unmanaged[Stdcall]<void*, int, int>)Method(created, 5))(created, 1));
        format = (nint)created;
        formats[(family, size)] = format;
        return format;
    }

    [DllImport("d2d1.dll", ExactSpelling = true)]
    private static extern int D2D1CreateFactory(int factoryType, Guid* id, void* options, void** created);

    [DllImport("dwrite.dll", ExactSpelling = true)]
    private static extern int DWriteCreateFactory(int factoryType, Guid* id, void** created);

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct PixelFormat(int format, int alphaMode)
    {
        public readonly int Format = format;
        public readonly int AlphaMode = alphaMode;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RenderTargetProperties
    {
        public int Type;
        public PixelFormat PixelFormat;
        public float DpiX;
        public float DpiY;
        public int Usage;
        public int MinLevel;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct ColorF(float red, float green, float blue, float alpha)
    {
        public readonly float Red = red;
        public readonly float Green = green;
        public readonly float Blue = blue;
        public readonly float Alpha = alpha;

        public static ColorF From(int rgb) => new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct SizeF(float width, float height)
    {
        public readonly float Width = width;
        public readonly float Height = height;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct RectF(float left, float top, float right, float bottom)
    {
        public readonly float Left = left;
        public readonly float Top = top;
        public readonly float Right = right;
        public readonly float Bottom = bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct Rect(int left, int top, int right, int bottom)
    {
        public readonly int Left = left;
        public readonly int Top = top;
        public readonly int Right = right;
        public readonly int Bottom = bottom;
    }
}
