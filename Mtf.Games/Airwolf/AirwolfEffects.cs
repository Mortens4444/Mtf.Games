using System.Drawing;
using Mtf.Games.General.Arcade;
using Mtf.Games.Interfaces;

namespace Mtf.Games.Airwolf;

internal static class AirwolfEffects
{
    internal static void DrawTracer(ICanvas canvas, BoxSprite shot, bool player)
    {
        if (canvas is not IAirwolfSceneryCanvas)
        {
            shot.Draw(canvas);
            return;
        }

        float speed = MathF.Sqrt(shot.VelocityX * shot.VelocityX + shot.VelocityY * shot.VelocityY);
        if (speed <= 0f)
        {
            shot.Draw(canvas);
            return;
        }

        float dx = shot.VelocityX / speed;
        float dy = shot.VelocityY / speed;
        float radius = MathF.Max(1f, shot.Height * (player ? 0.43f : 0.34f));
        float length = player ? shot.Width : MathF.Max(shot.Width * 1.7f, speed * 1.1f);
        float lead = player ? shot.Width * 0.5f - radius : radius * 0.5f;
        float tipX = shot.CenterX + dx * lead;
        float tipY = shot.CenterY + dy * lead;
        float coreLength = length * (player ? 0.68f : 0.40f);
        Color glow = player ? Color.FromArgb(150, 100, 235, 255) : Color.FromArgb(180, 255, 139, 66);
        Color outline = player ? Color.FromArgb(55, 96, 130) : Color.FromArgb(121, 61, 43);
        Color core = player ? Color.FromArgb(222, 255, 252) : Color.FromArgb(255, 232, 161);
        canvas.DrawSegment(tipX - dx * length, tipY - dy * length, tipX, tipY, glow, radius * 1.8f);
        canvas.DrawSegment(tipX - dx * coreLength, tipY - dy * coreLength, tipX, tipY, outline, radius * 2.4f);
        canvas.DrawSegment(tipX - dx * coreLength, tipY - dy * coreLength, tipX, tipY, core, radius * 1.3f);
        if (!player)
        {
            canvas.DrawDisc(tipX, tipY, radius, true, core);
        }
    }

    internal static void DrawMuzzle(ICanvas canvas, float x, float y, float dx, float dy, float size)
    {
        Color halo = Color.FromArgb(150, 255, 151, 59);
        canvas.DrawSegment(x - dx * size * 0.25f, y - dy * size * 0.25f,
            x + dx * size, y + dy * size, halo, size * 0.55f);
        canvas.DrawSegment(x, y, x + dx * size * 0.72f, y + dy * size * 0.72f, AirwolfColors.Flash, size * 0.25f);
        canvas.DrawDisc(x, y, size * 0.18f, true, AirwolfColors.Flash);
    }
}
