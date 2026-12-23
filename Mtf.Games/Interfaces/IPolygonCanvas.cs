using System.Drawing;

namespace Mtf.Games.Interfaces;

/// <summary>
/// Optional capability of a canvas: a filled polygon in one call.
/// Without it <see cref="General.Arcade.ArcadeCanvasExtensions.DrawPolygon"/> fills the polygon row by row with lines.
/// </summary>
public interface IPolygonCanvas
{
    /// <summary>
    /// Fills the polygon given by its corners in screen pixels. The corners may lie off the screen.
    /// </summary>
    void FillPolygon(PointF[] points, Color color);

    /// <summary>
    /// Fills the polygon, with smoothed edges when <paramref name="smooth"/> is true (for a small shape on a background:
    /// two smoothed polygons side by side leave a faint seam between them). A canvas that cannot smooth fills it so.
    /// </summary>
    void FillPolygon(PointF[] points, Color color, bool smooth) => FillPolygon(points, color);
}
