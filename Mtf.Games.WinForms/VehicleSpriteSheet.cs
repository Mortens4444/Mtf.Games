using System.Text.Json;
using Mtf.Drawing.Interfaces;

namespace Mtf.Games.WinForms;

internal sealed class VehicleSpriteSheet(Bitmap image, VehicleSpriteSheet.Row[] rows, Dictionary<Rectangle, Rectangle> opaque)
{
    internal sealed record Row(float Yaw, float Tilt, float Steer, Rectangle[] Frames);

    internal static VehicleSpriteSheet Load(string description)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(description));
        var root = json.RootElement;
        var meta = root.GetProperty("meta");
        var sprites = meta.GetProperty("sprites");
        var directions = sprites.GetProperty("directions").EnumerateArray().ToDictionary(
            item => item.GetProperty("name").GetString()!, item => item.GetProperty("yaw").GetSingle());
        var variants = sprites.TryGetProperty("rows", out var rowList)
            ? rowList.EnumerateArray().ToDictionary(item => item.GetProperty("name").GetString()!)
            : new Dictionary<string, JsonElement>();
        var frames = root.GetProperty("frames").EnumerateArray().Select(frame =>
        {
            var rect = frame.GetProperty("frame");
            return new Rectangle(rect.GetProperty("x").GetInt32(), rect.GetProperty("y").GetInt32(),
                rect.GetProperty("w").GetInt32(), rect.GetProperty("h").GetInt32());
        }).ToArray();
        var rows = meta.GetProperty("frameTags").EnumerateArray().Select(tag =>
        {
            string name = tag.GetProperty("name").GetString()!;
            var cells = frames[tag.GetProperty("from").GetInt32()..(tag.GetProperty("to").GetInt32() + 1)];
            if (variants.TryGetValue(name, out var variant))
            {
                return new Row(directions[variant.GetProperty("side").GetString()!],
                    variant.GetProperty("tilt").GetSingle(), variant.GetProperty("steer").GetSingle(), cells);
            }

            return new Row(directions[name[(name.LastIndexOf('_') + 1)..]], 0, 0, cells);
        }).ToArray();
        if (rows.Length == 0 || frames.Any(rect => rect.IsEmpty || rect.Width <= 0 || rect.Height <= 0) ||
            rows.Any(row => row.Frames.Length == 0))
        {
            throw new InvalidDataException("A vehicle sprite sheet must contain nonempty frames and rows.");
        }

        string file = Path.GetFileName(meta.GetProperty("image").GetString()) ?? throw new InvalidDataException("Missing image.");
        using var source = new Bitmap(Path.Combine(Path.GetDirectoryName(description)!, file));
        if (frames.Any(frame => !new Rectangle(Point.Empty, source.Size).Contains(frame)))
        {
            throw new InvalidDataException("A vehicle sprite frame lies outside its image.");
        }

        return new VehicleSpriteSheet(new Bitmap(source), rows,
            frames.Distinct().ToDictionary(frame => frame, frame => OpaqueBounds(source, frame)));
    }

    private static Rectangle OpaqueBounds(Bitmap image, Rectangle frame)
    {
        int left = frame.Right, top = frame.Bottom, right = frame.Left, bottom = frame.Top;
        for (int y = frame.Top; y < frame.Bottom; y++)
        {
            for (int x = frame.Left; x < frame.Right; x++)
            {
                if (image.GetPixel(x, y).A >= 128)
                {
                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x + 1);
                    bottom = Math.Max(bottom, y + 1);
                }
            }
        }

        return left < right ? Rectangle.FromLTRB(left, top, right, bottom) : frame;
    }

    internal SpriteFrame Select(RectangleF bounds, float yaw, float tilt, float steer, int frame)
    {
        var row = rows.MinBy(row =>
            Math.Abs(Math.IEEERemainder(row.Yaw - yaw, 360)) + Math.Abs(row.Tilt - tilt) + 10 * Math.Abs(row.Steer - steer))!;
        var src = row.Frames[frame % row.Frames.Length];
        float scale = Math.Min(bounds.Width / src.Width, bounds.Height / src.Height);
        float width = src.Width * scale;
        float height = src.Height * scale;
        var dst = new RectangleF(bounds.X + (bounds.Width - width) / 2, bounds.Bottom - height, width, height);
        var solid = opaque[src];
        var visible = new RectangleF(dst.X + (solid.X - src.X) * scale, dst.Y + (solid.Y - src.Y) * scale,
            solid.Width * scale, solid.Height * scale);
        return new SpriteFrame(image, src, dst, visible);
    }

    internal sealed class SpriteFrame(Bitmap image, Rectangle source, RectangleF target, RectangleF visibleBounds) : IPrimitive
    {
        internal RectangleF VisibleBounds => visibleBounds;

        public void DrawOnGraphics(Graphics graphics) => graphics.DrawImage(image, target, source, GraphicsUnit.Pixel);

        public void DrawOnGraphics(Graphics graphics, Color color) => DrawOnGraphics(graphics);
    }
}
