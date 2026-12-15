using System.Text.Json;
using System.Drawing.Imaging;
using Mtf.Drawing.Interfaces;

namespace Mtf.Games.WinForms;

internal sealed class VehicleSpriteSheet(Bitmap image, VehicleSpriteSheet.Row[] rows, Dictionary<Rectangle, Rectangle> opaque)
{
    internal sealed record Row(string Clip, float Yaw, float Tilt, float Steer, Rectangle[] Frames);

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
            int sideIndex = name.LastIndexOf('_');
            if (variants.TryGetValue(name, out var variant))
            {
                string clip = variant.TryGetProperty("clip", out var clipName) ? clipName.GetString()! : string.Empty;
                return new Row(clip, directions[variant.GetProperty("side").GetString()!],
                    variant.GetProperty("tilt").GetSingle(), variant.GetProperty("steer").GetSingle(), cells);
            }

            return new Row(sideIndex >= 0 ? name[..sideIndex] : string.Empty, directions[name[(sideIndex + 1)..]], 0, 0, cells);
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

    internal SpriteFrame? Select(RectangleF bounds, float yaw, float tilt, float steer, int frame,
        float highlight = 0f, string? clip = null)
    {
        var choices = clip is null ? rows : rows.Where(row => row.Clip == clip);
        var row = choices.MinBy(row =>
            Math.Abs(Math.IEEERemainder(row.Yaw - yaw, 360)) + Math.Abs(row.Tilt - tilt) + 10 * Math.Abs(row.Steer - steer));
        if (row is null)
        {
            return null;
        }
        var src = row.Frames[frame % row.Frames.Length];
        float scale = Math.Min(bounds.Width / src.Width, bounds.Height / src.Height);
        float width = src.Width * scale;
        float height = src.Height * scale;
        var dst = new RectangleF(bounds.X + (bounds.Width - width) / 2, bounds.Bottom - height, width, height);
        var solid = opaque[src];
        var visible = new RectangleF(dst.X + (solid.X - src.X) * scale, dst.Y + (solid.Y - src.Y) * scale,
            solid.Width * scale, solid.Height * scale);
        return new SpriteFrame(image, src, dst, visible, highlight);
    }

    internal sealed class SpriteFrame(Bitmap image, Rectangle source, RectangleF target, RectangleF visibleBounds, float highlight) : IPrimitive
    {
        internal RectangleF VisibleBounds => visibleBounds;

        public void DrawOnGraphics(Graphics graphics)
        {
            if (highlight <= 0f)
            {
                graphics.DrawImage(image, target, source, GraphicsUnit.Pixel);
                return;
            }

            // Mix amber into the existing color; leave alpha alone so the rotor and silhouette stay intact.
            float amount = Math.Clamp(highlight, 0f, 1f) * 0.34f;
            float keep = 1f - amount;
            using var attributes = new ImageAttributes();
            attributes.SetColorMatrix(new ColorMatrix
            {
                Matrix00 = keep, Matrix11 = keep, Matrix22 = keep,
                Matrix40 = amount, Matrix41 = amount * 0.75f, Matrix42 = amount * 0.43f
            });
            PointF[] corners = [target.Location, new(target.Right, target.Top), new(target.Left, target.Bottom)];
            graphics.DrawImage(image, corners, source, GraphicsUnit.Pixel, attributes);
        }

        public void DrawOnGraphics(Graphics graphics, Color color) => DrawOnGraphics(graphics);
    }
}
