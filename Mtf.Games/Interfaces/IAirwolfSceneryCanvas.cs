using System.Drawing;

namespace Mtf.Games.Interfaces;

/// <summary>Optional smooth, parallax backdrop for Airwolf. Other hosts use the built-in scenery.</summary>
public interface IAirwolfSceneryCanvas
{
    void DrawAirwolfScenery(RectangleF field, float scroll, bool dusk);

    void DrawAirwolfGround(RectangleF field, PointF[] profile, float unit, bool dusk);

    bool TryDrawAirwolfPlant(PointF anchor, float size, bool tree, bool dusk, uint seed) => false;
}
