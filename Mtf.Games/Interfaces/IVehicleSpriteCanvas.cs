using System.Drawing;

namespace Mtf.Games.Interfaces;

/// <summary>Optional renderer for vehicle sprite sheets. False leaves the caller's primitive drawing in use.</summary>
public interface IVehicleSpriteCanvas
{
    bool TryDrawVehicle(string sheet, RectangleF bounds, float yaw, float tilt, float steer, int frame);

    bool TryDrawVehicle(string sheet, RectangleF bounds, float yaw, float tilt, float steer, int frame,
        float highlight, string? clip = null) => clip is null && TryDrawVehicle(sheet, bounds, yaw, tilt, steer, frame);

    RectangleF VehicleVisibleBounds(string sheet, RectangleF bounds, float yaw, float tilt, float steer, int frame) => bounds;
}
