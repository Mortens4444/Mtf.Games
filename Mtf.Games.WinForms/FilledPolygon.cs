using Mtf.Drawing.Interfaces;

namespace Mtf.Games.WinForms;

/// <summary>A filled polygon of a game frame (<see cref="Interfaces.IPolygonCanvas"/>).</summary>
internal sealed class FilledPolygon(PointF[] points, bool smooth = false) : IPrimitive
{
    internal PointF[] Points { get; } = points;

    /// <summary>Its edges are smoothed.</summary>
    internal bool Smooth { get; } = smooth;

    public void DrawOnGraphics(Graphics graphics) => DrawOnGraphics(graphics, Color.Black);

    public void DrawOnGraphics(Graphics graphics, Color color)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        using var brush = new SolidBrush(color);
        graphics.FillPolygon(brush, Points);
    }
}
