using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace SylphLauncher.Desktop;

public sealed class SkinPreview : Control
{
    public static readonly StyledProperty<Bitmap?> SkinProperty =
        AvaloniaProperty.Register<SkinPreview, Bitmap?>(nameof(Skin));
    public static readonly StyledProperty<bool> SlimProperty =
        AvaloniaProperty.Register<SkinPreview, bool>(nameof(Slim));
    public static readonly StyledProperty<double> AngleProperty =
        AvaloniaProperty.Register<SkinPreview, double>(nameof(Angle), -25);

    public Bitmap? Skin
    {
        get => GetValue(SkinProperty);
        set => SetValue(SkinProperty, value);
    }

    public bool Slim
    {
        get => GetValue(SlimProperty);
        set => SetValue(SlimProperty, value);
    }

    public double Angle
    {
        get => GetValue(AngleProperty);
        set => SetValue(AngleProperty, value);
    }

    static SkinPreview() => AffectsRender<SkinPreview>(SkinProperty, SlimProperty, AngleProperty);

    public SkinPreview() => RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.None);

    public override void Render(DrawingContext context)
    {
        if (Skin is not { } skin) return;
        var scale = Math.Min(Bounds.Width / 22, Bounds.Height / 36);
        var (sin, cos) = Math.SinCos(Angle * Math.PI / 180);
        var modern = skin.PixelSize.Height == 64;
        var arm = Slim && modern ? 3 : 4;

        Point Project(double x, double y, double z) => new(
            Bounds.Width / 2 + (x * cos + z * sin) * scale,
            Bounds.Height / 2 + (y - 16 + (z * cos - x * sin) * 0.18) * scale);

        void Face(Rect texture, Point origin, Point across, Point down, bool mirror)
        {
            if (mirror)
            {
                down += across - origin;
                (origin, across) = (across, origin);
            }
            var u = (across - origin) / texture.Width;
            var v = (down - origin) / texture.Height;
            using var transform = context.PushTransform(new Matrix(u.X, u.Y, v.X, v.Y, origin.X, origin.Y));
            var pixels = skin.Size.Width / 64;
            context.DrawImage(skin, new Rect(texture.X * pixels, texture.Y * pixels,
                texture.Width * pixels, texture.Height * pixels), new Rect(texture.Size));
        }

        void Box(int u, int v, int x, int y, int width, int height, int depth,
            double inflate = 0, bool mirror = false)
        {
            var left = x - inflate;
            var right = x + width + inflate;
            var top = y - inflate;
            var bottom = y + height + inflate;
            var front = depth / 2d + inflate;
            var side = sin < 0 ? right : left;
            var start = cos < 0 ? right : left;
            var end = cos < 0 ? left : right;
            var z = cos < 0 ? -front : front;
            var sideZ = sin < 0 ? front : -front;
            Face(new Rect(u + depth, v, width, depth), Project(left, top, -front),
                Project(right, top, -front), Project(left, top, front), mirror);
            if (Math.Abs(sin) > 0.0001)
                Face(new Rect(u + ((sin < 0) != mirror ? depth + width : 0), v + depth, depth, height),
                    Project(side, top, sideZ), Project(side, top, -sideZ), Project(side, bottom, sideZ), mirror);
            if (Math.Abs(cos) > 0.0001)
                Face(new Rect(u + depth + (cos < 0 ? width + depth : 0), v + depth, width, height),
                    Project(start, top, z), Project(end, top, z), Project(start, bottom, z), mirror);
        }

        void Limb(bool left, bool leg)
        {
            var w = leg ? 4 : arm;
            var x = leg ? (left ? 0 : -4) : (left ? 4 : -4 - w);
            var y = leg ? 20 : 8;
            if (left && modern)
            {
                Box(leg ? 16 : 32, 48, x, y, w, 12, 4);
                Box(leg ? 0 : 48, 48, x, y, w, 12, 4, 0.22);
            }
            else
            {
                Box(leg ? 0 : 40, 16, x, y, w, 12, 4, mirror: left);
                if (modern) Box(leg ? 0 : 40, 32, x, y, w, 12, 4, 0.22);
            }
        }

        Limb(sin > 0, true);
        Limb(sin <= 0, true);
        Limb(sin > 0, false);
        Box(16, 16, -4, 8, 8, 12, 4);
        if (modern) Box(16, 32, -4, 8, 8, 12, 4, 0.22);
        Limb(sin <= 0, false);
        Box(0, 0, -4, 0, 8, 8, 8);
        Box(32, 0, -4, 0, 8, 8, 8, 0.45);
    }
}
