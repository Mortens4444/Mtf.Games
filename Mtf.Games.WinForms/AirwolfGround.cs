using System.Drawing.Drawing2D;
using Mtf.Drawing.Interfaces;

namespace Mtf.Games.WinForms;

internal sealed class AirwolfGround(RectangleF field, PointF[] profile, float unit, bool dusk) : IPrimitive
{
    public void DrawOnGraphics(Graphics graphics, Color color) => DrawOnGraphics(graphics);

    public void DrawOnGraphics(Graphics graphics)
    {
        if (profile.Length < 2 || field.Width <= 0 || field.Height <= 0)
        {
            return;
        }

        var state = graphics.Save();
        try
        {
            graphics.SetClip(field, CombineMode.Intersect);
            graphics.SmoothingMode = SmoothingMode.None;
            using var earth = new LinearGradientBrush(field,
                dusk ? Color.FromArgb(110, 93, 79) : Color.FromArgb(126, 112, 84),
                dusk ? Color.FromArgb(51, 49, 50) : Color.FromArgb(64, 66, 54), LinearGradientMode.Vertical);
            using var grass = new SolidBrush(dusk ? Color.FromArgb(64, 92, 82) : Color.FromArgb(91, 128, 83));
            using var rim = new SolidBrush(dusk ? Color.FromArgb(91, 114, 94) : Color.FromArgb(128, 155, 99));
            float rimDepth = MathF.Max(1, unit * 0.16f);
            float grassDepth = MathF.Max(2, unit * 0.58f);
            FillLayer(graphics, rim, 0f, rimDepth);
            FillLayer(graphics, grass, rimDepth, grassDepth);
            FillLayer(graphics, earth, grassDepth, float.PositiveInfinity);
            using var seam = new Pen(dusk ? Color.FromArgb(96, 111, 92, 78) : Color.FromArgb(94, 124, 109, 81), 1f);
            var strata = new PointF[profile.Length / 2];
            for (int i = 0; i < strata.Length; i++)
            {
                var point = profile[2 * i];
                strata[i] = new PointF(point.X, point.Y + unit * (2.1f + 0.45f * MathF.Sin(point.X / 47f)));
            }
            if (strata.Length >= 2)
            {
                graphics.DrawLines(seam, strata);
            }
        }
        finally
        {
            graphics.Restore(state);
        }
    }

    private void FillLayer(Graphics graphics, Brush brush, float topDepth, float bottomDepth)
    {
        var polygon = new PointF[profile.Length * 2];
        for (int i = 0; i < profile.Length; i++)
        {
            var point = profile[i];
            polygon[i] = new PointF(point.X, MathF.Min(field.Bottom, point.Y + topDepth));
            polygon[polygon.Length - 1 - i] = new PointF(point.X, MathF.Min(field.Bottom, point.Y + bottomDepth));
        }
        graphics.FillPolygon(brush, polygon);
    }
}
