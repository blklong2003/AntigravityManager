using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace AntigravityManager;

internal static class AppIcon
{
    private static readonly Lazy<Icon> Cached = new(Create, System.Threading.LazyThreadSafetyMode.ExecutionAndPublication);

    internal static Icon WindowsForms => Cached.Value;

    internal static Icon CreateTrayIcon()
    {
        using Bitmap source = new(64, 64, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(source);
        graphics.SmoothingMode = SmoothingMode.HighQuality;
        graphics.Clear(Color.Transparent);
        using (GraphicsPath backdrop = RoundedRectangle(new RectangleF(3, 3, 58, 58), 14))
        using (SolidBrush brush = new(Color.FromArgb(255, 27, 55, 105)))
        {
            graphics.FillPath(brush, backdrop);
        }
        DrawRoute(graphics, new PointF(18, 20), new PointF(46, 45), Color.FromArgb(255, 84, 198, 255), false);
        DrawRoute(graphics, new PointF(25, 22), new PointF(46, 43), Color.FromArgb(255, 255, 193, 91), true);
        DrawNode(graphics, new PointF(18, 20), Color.FromArgb(255, 84, 198, 255), "1", 14, 12);
        DrawNode(graphics, new PointF(46, 45), Color.FromArgb(255, 255, 193, 91), "2", 14, 12);
        return CloneFromHandle(source.GetHicon());
    }

    internal static System.Windows.Media.ImageSource? Presentation
    {
        get
        {
            try
            {
                return Imaging.CreateBitmapSourceFromHIcon(
                    WindowsForms.Handle, System.Windows.Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    internal static void SaveIco(string path)
    {
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        using FileStream stream = File.Create(path);
        Cached.Value.Save(stream);
    }

    private static Icon Create()
    {
        using Bitmap bitmap = new(256, 256, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.HighQuality;
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.Clear(Color.Transparent);

        using (GraphicsPath backdrop = RoundedRectangle(new RectangleF(10, 10, 236, 236), 56))
        using (LinearGradientBrush brush = new(new System.Drawing.Point(16, 16), new System.Drawing.Point(240, 240),
                   Color.FromArgb(255, 24, 39, 75), Color.FromArgb(255, 54, 105, 181)))
        {
            graphics.FillPath(brush, backdrop);
        }
        using (GraphicsPath inner = RoundedRectangle(new RectangleF(26, 26, 204, 204), 44))
        using (Pen border = new(Color.FromArgb(150, 170, 205, 255), 2))
        {
            graphics.DrawPath(border, inner);
        }

        DrawRoute(graphics, new PointF(57, 67), new PointF(151, 148), Color.FromArgb(255, 84, 198, 255), false);
        DrawRoute(graphics, new PointF(105, 95), new PointF(199, 190), Color.FromArgb(255, 255, 193, 91), true);

        DrawNode(graphics, new PointF(57, 67), Color.FromArgb(255, 84, 198, 255), "1", 58, 27);
        DrawNode(graphics, new PointF(199, 190), Color.FromArgb(255, 255, 193, 91), "2", 58, 27);
        DrawGlobe(graphics, new PointF(151, 92));
        return CloneFromHandle(bitmap.GetHicon());
    }

    private static Icon CloneFromHandle(IntPtr handle)
    {
        try
        {
            using Icon borrowed = Icon.FromHandle(handle);
            return (Icon)borrowed.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(handle);
        }
    }

    private static void DrawRoute(Graphics graphics, PointF from, PointF to, Color color, bool dashed)
    {
        using Pen glow = new(Color.FromArgb(65, color.R, color.G, color.B), 17);
        glow.SetLineCap(LineCap.Round, LineCap.Round, DashCap.Round);
        graphics.DrawLine(glow, from, to);
        using Pen route = new(color, 7);
        route.SetLineCap(LineCap.Round, LineCap.Round, DashCap.Round);
        if (dashed) route.DashStyle = DashStyle.Dash;
        graphics.DrawLine(route, from, to);
    }

    private static void DrawNode(Graphics graphics, PointF center, Color color, string label, int diameter, int fontSize)
    {
        using GraphicsPath circle = new();
        float radius = diameter / 2f;
        circle.AddEllipse(center.X - radius, center.Y - radius, diameter, diameter);
        using SolidBrush fill = new(Color.FromArgb(255, 247, 250, 255));
        graphics.FillPath(fill, circle);
        using Pen edge = new(color, diameter >= 40 ? 6 : 3);
        graphics.DrawPath(edge, circle);
        using Font font = new("Segoe UI Semibold", fontSize, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel);
        using StringFormat format = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using SolidBrush text = new(Color.FromArgb(255, 28, 45, 78));
        graphics.DrawString(label, font, text,
            new RectangleF(center.X - radius, center.Y - radius, diameter, diameter), format);
    }

    private static void DrawGlobe(Graphics graphics, PointF center)
    {
        using Pen line = new(Color.FromArgb(215, 232, 242), 4);
        graphics.DrawEllipse(line, center.X - 37, center.Y - 37, 74, 74);
        graphics.DrawLine(line, center.X - 37, center.Y, center.X + 37, center.Y);
        graphics.DrawLine(line, center.X, center.Y - 37, center.X, center.Y + 37);
        graphics.DrawEllipse(line, center.X - 17, center.Y - 37, 34, 74);
        graphics.DrawArc(line, center.X - 37, center.Y - 23, 74, 46, 0, 360);
    }

    private static GraphicsPath RoundedRectangle(RectangleF bounds, float radius)
    {
        GraphicsPath path = new();
        float diameter = radius * 2;
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}
