using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace SylphLauncher.Desktop;

public sealed class Landscape : Control
{
    private readonly Lazy<RenderTargetBitmap> _scene = new(Paint);

    public Landscape() => RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.None);

    public override void Render(DrawingContext context) => context.DrawImage(_scene.Value, new Rect(Bounds.Size));

    private static RenderTargetBitmap Paint()
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(360, 114));
        using var canvas = bitmap.CreateDrawingContext();
        void Block(string color, int x, int y, int width, int height) =>
            canvas.FillRectangle(Brush.Parse(color), new Rect(x, y, width, height));

        void Ridge(string color, params (int X, int Y)[] points)
        {
            for (int i = 0; i < points.Length - 1; i++)
            {
                var (x, y) = points[i];
                var (end, top) = points[i + 1];
                for (int p = x; p < end; p += 3)
                    Block(color, p, y + (top - y) * (p - x) / (end - x), Math.Min(3, end - p), 114);
            }
        }

        void Pine(int x, int y, int height, string color)
        {
            Block(color, x, y - height, 1, height);
            for (int i = 1; i <= 4; i++)
            {
                int r = height * (i + 2) / 34;
                int bottom = y - height + height * i / 5;
                for (int j = 1; j <= r; j++)
                    Block(color, x - j, bottom - (r - j) * 2, j * 2 + 1, 2);
            }
        }

        var sky = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 0.62, RelativeUnit.Relative),
            GradientStops = new GradientStops
            {
                new(Color.Parse("#5BBBC1"), 0), new(Color.Parse("#B6E7CF"), 0.52), new(Color.Parse("#FFE6AD"), 1)
            }
        };
        canvas.FillRectangle(sky, new Rect(0, 0, 360, 114));
        for (int y = -14; y <= 14; y++)
        {
            int r = (int)Math.Sqrt(210 - y * y);
            Block("#FFF5C5", 266 - r, 31 + y, 2 * r, 1);
        }
        foreach (var (x, y) in new[] { (137, 23), (198, 12), (237, 35), (295, 18) })
        {
            Block("#BFFFFFF0", x, y, 41, 2);
            Block("#BFFFFFF0", x + 7, y - 2, 22, 2);
            Block("#BFFFFFF0", x + 13, y - 4, 10, 2);
            Block("#96FFFFFF", x + 30, y + 4, 16, 1);
        }
        Ridge("#83BDB0", (0, 39), (147, 20), (198, 57), (231, 31), (260, 57), (308, 24), (360, 52));
        Ridge("#509C96", (0, 21), (126, 53), (174, 22), (194, 39), (204, 33), (253, 68), (307, 36), (360, 60));
        Ridge("#347D7A", (0, 26), (174, 22), (187, 48), (246, 74), (302, 54), (330, 34), (360, 19));
        Ridge("#256567", (0, 16), (115, 31), (145, 44), (182, 51), (236, 75), (284, 66), (329, 53), (360, 38));
        var random = new Random(19);
        for (int x = 105; x < 360; x += 3)
            Pine(x, 76 - Math.Abs(x - 246) / 4, random.Next(5, 14), "#256567");

        Block("#64BDB3", 0, 75, 360, 39);
        for (int i = 0; i < 126; i++)
        {
            var x = random.Next(145, 324);
            Block(Math.Abs(x - 257) < 14 ? "#FFE9B5" : i % 2 == 0 ? "#8ED9C6" : "#50A9A3",
                x, random.Next(76, 114), random.Next(2, 17), 1);
        }
        Ridge("#164F50", (0, 62), (142, 60), (191, 79), (217, 90), (235, 114), (269, 114), (288, 84), (360, 60));
        Ridge("#163F43", (0, 57), (144, 68), (216, 108), (236, 114), (257, 114), (304, 85), (360, 78));
        for (int x = 118; x < 200; x += 6)
            Pine(x, 88, random.Next(22, 45) - (x - 118) / 5, "#163F43");

        Block("#387764", 281, 83, 62, 3);
        Block("#A4CE76", 287, 82, 36, 2);
        Block("#AE6040", 295, 70, 21, 12);
        Block("#714239", 307, 70, 9, 12);
        Block("#704035", 310, 57, 4, 11);
        for (int i = 0; i < 6; i++)
            Block(i < 5 ? "#693D39" : "#452E31", 300 - 2 * i, 60 + i * 2, 11 + i * 4, 2);
        Block("#FFDA82", 298, 74, 5, 5);
        Block("#F9B65A", 310, 74, 3, 4);
        for (int i = 0; i < 4; i++)
            Block("#90E4F4DA", 311 + i * 3, 53 - i * 4, 4 + i, 2);

        Pine(285, 85, 25, "#144844");
        Pine(325, 89, 55, "#154F49");
        Pine(342, 95, 75, "#113F40");
        Pine(359, 103, 57, "#0E363C");
        Ridge("#0E3438", (0, 64), (145, 89), (217, 114), (257, 114), (320, 99), (360, 78));
        return bitmap;
    }
}
