using System.Drawing.Drawing2D;
using Mtf.Drawing.Interfaces;

namespace Mtf.Games.WinForms;

internal sealed class AirwolfPlant(PointF anchor, float size, bool tree, bool dusk, uint seed) : IPrimitive
{
    public void DrawOnGraphics(Graphics graphics, Color color) => DrawOnGraphics(graphics);

    public void DrawOnGraphics(Graphics graphics)
    {
        var state = graphics.Save();
        try
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TranslateTransform(anchor.X, anchor.Y);
            graphics.ScaleTransform(size, size);

            using var shade = new SolidBrush(Color.FromArgb(95, 22, 38, 35));
            graphics.FillEllipse(shade, tree ? -0.29f : -0.68f, -0.055f, tree ? 0.60f : 1.36f, 0.12f);
            if (tree)
            {
                DrawFir(graphics);
            }
            else
            {
                DrawBush(graphics);
            }
        }
        finally
        {
            graphics.Restore(state);
        }
    }

    private void DrawFir(Graphics graphics)
    {
        float lean = (((seed >> 5) & 7) - 3.5f) * 0.018f;
        float spread = 0.86f + ((seed >> 10) & 7) * 0.037f;
        using var bark = new SolidBrush(dusk ? Color.FromArgb(72, 60, 53) : Color.FromArgb(105, 83, 60));
        PointF[] trunk = [new(-0.057f, 0f), new(-0.025f, -0.47f), new(0.031f, -0.47f), new(0.062f, 0f)];
        graphics.FillPolygon(bark, trunk);
        PointF[] boughs =
        [
            new(lean, -1.02f), new(0.19f * spread, -0.69f), new(0.083f, -0.71f),
            new(0.29f * spread, -0.49f), new(0.17f, -0.52f), new(0.42f * spread, -0.23f),
            new(0.17f, -0.27f), new(0.02f, -0.19f), new(-0.14f, -0.25f), new(-0.39f * spread, -0.21f),
            new(-0.15f, -0.49f), new(-0.27f * spread, -0.45f), new(-0.084f, -0.68f), new(-0.18f * spread, -0.63f)
        ];
        using var needles = new LinearGradientBrush(new RectangleF(-0.5f, -1.04f, 1f, 0.90f),
            dusk ? Color.FromArgb(75, 111, 102) : Color.FromArgb(102, 143, 102),
            dusk ? Color.FromArgb(30, 59, 62) : Color.FromArgb(38, 78, 64), LinearGradientMode.Vertical);
        graphics.FillPolygon(needles, boughs);
        using var shadedSide = new SolidBrush(Color.FromArgb(dusk ? 68 : 54, 15, 46, 45));
        graphics.FillPolygon(shadedSide, [.. boughs[..8], new(lean * 0.6f - 0.02f, -0.56f)]);
    }

    private void DrawBush(Graphics graphics)
    {
        bool warm = ((seed >> 6) & 3) == 0;
        var light = dusk ? (warm ? Color.FromArgb(139, 122, 91) : Color.FromArgb(90, 124, 109))
            : (warm ? Color.FromArgb(168, 144, 82) : Color.FromArgb(124, 157, 96));
        var dark = dusk ? Color.FromArgb(39, 67, 63) : Color.FromArgb(55, 96, 65);
        float peak = -0.64f - ((seed >> 12) & 3) * 0.05f;
        using var leaves = new GraphicsPath();
        leaves.StartFigure();
        leaves.AddBezier(-0.70f, -0.035f, -0.79f, -0.26f, -0.50f, -0.46f, -0.33f, -0.34f);
        leaves.AddBezier(-0.33f, -0.34f, -0.40f, peak, 0.04f, peak - 0.03f, 0.16f, -0.47f);
        leaves.AddBezier(0.16f, -0.47f, 0.37f, -0.66f, 0.55f, -0.44f, 0.56f, -0.32f);
        leaves.AddBezier(0.56f, -0.32f, 0.78f, -0.41f, 0.80f, -0.15f, 0.70f, -0.04f);
        leaves.AddBezier(0.70f, -0.04f, 0.20f, 0.015f, -0.34f, 0.015f, -0.70f, -0.035f);
        leaves.CloseFigure();
        using var canopy = new LinearGradientBrush(new RectangleF(-0.85f, -0.90f, 1.7f, 0.94f), light, dark, LinearGradientMode.Vertical);
        graphics.FillPath(canopy, leaves);
        using var buds = new SolidBrush(Color.FromArgb(dusk ? 58 : 78, light));
        graphics.FillEllipse(buds, -0.29f, peak + 0.10f, 0.32f, 0.13f);
        graphics.FillEllipse(buds, 0.25f, -0.46f, 0.22f, 0.11f);
    }
}
