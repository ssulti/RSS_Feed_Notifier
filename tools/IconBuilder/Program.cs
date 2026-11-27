using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

var destination = args.Length > 0 ? args[0] : "rss-notifier.ico";
using var master = DrawIcon(512);
master.Save(Path.ChangeExtension(destination, ".png"), ImageFormat.Png);
var sizes = new[] { 16, 24, 32, 48, 64, 128, 256 };
var images = new List<byte[]>();
foreach (var size in sizes)
{
    using var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
    using (var graphics = Graphics.FromImage(bitmap))
    {
        graphics.Clear(Color.Transparent);
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.SmoothingMode = SmoothingMode.HighQuality;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.DrawImage(master, new Rectangle(0, 0, size, size));
    }
    using var png = new MemoryStream();
    bitmap.Save(png, ImageFormat.Png);
    images.Add(png.ToArray());
}

using var output = File.Create(destination);
using var writer = new BinaryWriter(output);
writer.Write((ushort)0);
writer.Write((ushort)1);
writer.Write((ushort)images.Count);
var offset = 6 + 16 * images.Count;
for (var index = 0; index < sizes.Length; index++)
{
    var size = sizes[index];
    var image = images[index];
    writer.Write((byte)(size == 256 ? 0 : size));
    writer.Write((byte)(size == 256 ? 0 : size));
    writer.Write((byte)0);
    writer.Write((byte)0);
    writer.Write((ushort)1);
    writer.Write((ushort)32);
    writer.Write((uint)image.Length);
    writer.Write((uint)offset);
    offset += image.Length;
}
foreach (var image in images) writer.Write(image);

static Bitmap DrawIcon(int size)
{
    var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
    using var graphics = Graphics.FromImage(bitmap);
    graphics.SmoothingMode = SmoothingMode.AntiAlias;
    graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    graphics.Clear(Color.Transparent);
    graphics.ScaleTransform(size / 256f, size / 256f);

    using (var bg = new SolidBrush(Color.FromArgb(22, 111, 130)))
    using (var outline = new Pen(Color.FromArgb(16, 43, 58), 8))
    {
        graphics.FillEllipse(bg, 10, 10, 236, 236);
        graphics.DrawEllipse(outline, 10, 10, 236, 236);
    }

    // Handle first so the glass sits naturally over the newspaper.
    using (var handleOutline = new Pen(Color.FromArgb(20, 42, 55), 25) { StartCap = LineCap.Round, EndCap = LineCap.Round })
    using (var handle = new Pen(Color.FromArgb(245, 164, 64), 13) { StartCap = LineCap.Round, EndCap = LineCap.Round })
    {
        graphics.DrawLine(handleOutline, 174, 166, 218, 211);
        graphics.DrawLine(handle, 174, 166, 218, 211);
    }

    graphics.TranslateTransform(3, 0);
    graphics.RotateTransform(-6);
    using (var paperPath = RoundedRectangle(new Rectangle(42, 30, 150, 195), 13))
    using (var shadow = new SolidBrush(Color.FromArgb(65, 5, 28, 38)))
    using (var paper = new SolidBrush(Color.FromArgb(255, 250, 229)))
    using (var edge = new Pen(Color.FromArgb(26, 43, 53), 7))
    {
        graphics.TranslateTransform(3, 5);
        graphics.FillPath(shadow, paperPath);
        graphics.TranslateTransform(-3, -5);
        graphics.FillPath(paper, paperPath);
        graphics.DrawPath(edge, paperPath);
    }
    graphics.ResetTransform();
    graphics.ScaleTransform(size / 256f, size / 256f);

    // Newspaper masthead, headline, and readable-at-small-size story marks.
    using (var red = new SolidBrush(Color.FromArgb(220, 73, 64)))
        graphics.FillRectangle(red, 57, 48, 96, 24);
    using (var mastheadFont = new Font("Arial", 15, FontStyle.Bold, GraphicsUnit.Pixel))
    using (var white = new SolidBrush(Color.White))
        graphics.DrawString("DAILY", mastheadFont, white, 62, 50);

    using (var ink = new SolidBrush(Color.FromArgb(35, 53, 63)))
    using (var headlineFont = new Font("Arial", 17, FontStyle.Bold, GraphicsUnit.Pixel))
        graphics.DrawString("RSS", headlineFont, ink, 59, 79);

    using (var blue = new SolidBrush(Color.FromArgb(63, 168, 184)))
        graphics.FillRectangle(blue, 59, 106, 57, 7);
    using (var rule = new Pen(Color.FromArgb(71, 92, 99), 4))
    {
        graphics.DrawLine(rule, 59, 123, 151, 123);
        graphics.DrawLine(rule, 59, 135, 141, 135);
        graphics.DrawLine(rule, 59, 147, 132, 147);
        graphics.DrawLine(rule, 59, 171, 126, 171);
        graphics.DrawLine(rule, 59, 183, 122, 183);
        graphics.DrawLine(rule, 59, 195, 115, 195);
    }

    // Oversized blue-rimmed magnifying glass, the focal point of the caricature.
    using (var outer = new SolidBrush(Color.FromArgb(20, 42, 55)))
    using (var rim = new SolidBrush(Color.FromArgb(77, 202, 220)))
    using (var lens = new SolidBrush(Color.FromArgb(214, 242, 240)))
    using (var shine = new Pen(Color.FromArgb(255, 255, 255), 6) { StartCap = LineCap.Round, EndCap = LineCap.Round })
    {
        graphics.FillEllipse(outer, 113, 82, 105, 105);
        graphics.FillEllipse(rim, 120, 89, 91, 91);
        graphics.FillEllipse(lens, 128, 97, 75, 75);
        graphics.DrawArc(shine, 133, 101, 57, 57, 205, 63);
    }
    using (var lensFont = new Font("Arial", 24, FontStyle.Bold, GraphicsUnit.Pixel))
    using (var lensInk = new SolidBrush(Color.FromArgb(38, 104, 119)))
    using (var centerText = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        graphics.DrawString("RSS", lensFont, lensInk, new RectangleF(132, 116, 67, 43), centerText);
    return bitmap;
}

static GraphicsPath RoundedRectangle(Rectangle rect, int radius)
{
    var path = new GraphicsPath();
    var diameter = radius * 2;
    path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
    path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
    path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
    path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
    path.CloseFigure();
    return path;
}
