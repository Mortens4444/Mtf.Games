using System.Drawing.Drawing2D;
using Mtf.Drawing.Interfaces;

namespace Mtf.Games.WinForms;

internal sealed class AirwolfBackdrop(RectangleF field, float scroll, bool dusk) : IPrimitive
{
    public void DrawOnGraphics(Graphics graphics, Color color) => DrawOnGraphics(graphics);

    public void DrawOnGraphics(Graphics graphics)
    {
        if (field.Width <= 0 || field.Height <= 0)
        {
            return;
        }

        var state = graphics.Save();
        try
        {
            graphics.SetClip(field, CombineMode.Intersect);
            // Keep the first pixel inside the brush; GDI+ wraps pixels on the gradient's boundary.
            var skyBounds = RectangleF.Inflate(field, 1f, 1f);
            using var sky = new LinearGradientBrush(skyBounds, Color.Black, Color.White, LinearGradientMode.Vertical);
            sky.InterpolationColors = new ColorBlend
            {
                Positions = [0f, 0.39f, 0.79f, 1f],
                Colors = dusk ? [Rgb(0x252A4D), Rgb(0x716686), Rgb(0xE7AA87), Rgb(0xEBBC9C)]
                    : [Rgb(0x29496A), Rgb(0x6392AD), Rgb(0xCCDACE), Rgb(0xE1DDC7)]
            };
            graphics.SmoothingMode = SmoothingMode.None;
            graphics.FillRectangle(sky, field);

            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            DrawSun(graphics);
            DrawClouds(graphics);
            DrawRidge(graphics, 0.10f, 0.77f, 0.22f, 2.4f, dusk ? 0xA88FA0 : 0x9FB4B8, dusk ? 0x83778F : 0x819EA8);
            DrawRidge(graphics, 0.24f, 0.84f, 0.20f, 6.7f, dusk ? 0x716A85 : 0x718F98, dusk ? 0x635D76 : 0x567985);
            DrawRidge(graphics, 0.43f, 0.92f, 0.17f, 4.1f, dusk ? 0x4C536C : 0x4F7579, dusk ? 0x3D485D : 0x3C5D65);
        }
        finally
        {
            graphics.Restore(state);
        }
    }

    private void DrawSun(Graphics graphics)
    {
        float radius = MathF.Min(field.Height, field.Width) * (dusk ? 0.051f : 0.037f);
        float x = field.Left + field.Width * 0.78f;
        float y = field.Top + field.Height * (dusk ? 0.49f : 0.28f);
        var glow = new RectangleF(x - radius * 3, y - radius * 3, radius * 6, radius * 6);
        using var halo = new GraphicsPath();
        halo.AddEllipse(glow);
        using var brush = new PathGradientBrush(halo)
        {
            CenterColor = Color.FromArgb(108, Rgb(dusk ? 0xFFBD85 : 0xFFF0BE)),
            SurroundColors = [Color.Transparent]
        };
        graphics.FillEllipse(brush, glow);
        using var sun = new SolidBrush(Rgb(dusk ? 0xFFDC9D : 0xFFF3CB));
        graphics.FillEllipse(sun, x - radius, y - radius, radius * 2, radius * 2);
    }

    private void DrawClouds(Graphics graphics)
    {
        using var brush = new SolidBrush(Color.FromArgb(dusk ? 49 : 56, Rgb(dusk ? 0xFFD4C8 : 0xF5F1DF)));
        float cycle = field.Width * 1.35f;
        for (int i = 0; i < 5; i++)
        {
            float left = field.Left + ((i * 0.27f * cycle - scroll * 0.13f) % cycle + cycle) % cycle - field.Width * 0.25f;
            float width = field.Width * (0.18f + i % 3 * 0.045f);
            float y = field.Top + field.Height * (0.13f + (i * 3 % 5) * 0.075f);
            float depth = field.Height * (0.008f + i % 2 * 0.008f);
            using var wisp = new GraphicsPath();
            wisp.AddBezier(left, y, left + width * 0.25f, y - depth * 2, left + width * 0.64f, y - depth, left + width, y);
            wisp.AddBezier(left + width, y, left + width * 0.73f, y + depth * 0.5f, left + width * 0.48f, y + depth, left, y);
            graphics.FillPath(brush, wisp);
        }
    }

    private void DrawRidge(Graphics graphics, float speed, float baseline, float height, float phase, int crest, int baseColor)
    {
        int samples = Math.Max(24, (int)MathF.Ceiling(field.Width / 7f));
        var points = new PointF[samples + 3];
        float wavelength = MathF.Max(1f, field.Height * 0.63f);
        for (int i = 0; i <= samples; i++)
        {
            float x = field.Width * i / samples;
            float wave = (x + scroll * speed) / wavelength + phase;
            float relief = 0.54f + MathF.Sin(wave * 2f) * 0.19f + MathF.Sin(wave * 4.6f - 0.4f) * 0.15f
                + MathF.Abs(MathF.Sin(wave * 8.4f)) * 0.14f + MathF.Sin(wave * 19f) * 0.045f;
            points[i] = new PointF(field.Left + x, field.Top + field.Height * (baseline - relief * height));
        }

        points[^2] = new PointF(field.Right, field.Bottom);
        points[^1] = new PointF(field.Left, field.Bottom);
        var gradient = RectangleF.FromLTRB(field.Left, field.Top + field.Height * (baseline - height), field.Right, field.Bottom);
        using var brush = new LinearGradientBrush(gradient, Rgb(crest), Rgb(baseColor), LinearGradientMode.Vertical);
        graphics.FillPolygon(brush, points);
    }

    private static Color Rgb(int rgb) => Color.FromArgb(unchecked((int)0xFF000000) | rgb);
}
