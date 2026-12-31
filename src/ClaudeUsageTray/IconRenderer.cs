using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace ClaudeUsageTray;

/// <summary>Draws the icon: two bars showing what is left, the 5-hour limit above the weekly limit.</summary>
public static class IconRenderer
{
    public static Icon Render(Usage? usage, bool stale, bool lightTaskbar, int size)
    {
        using var bitmap = Draw(usage, stale, lightTaskbar, size);
        var handle = bitmap.GetHicon();
        try
        {
            // FromHandle does not own the handle, so copy the icon and free the original.
            using var borrowed = Icon.FromHandle(handle);
            return (Icon)borrowed.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    public static Bitmap Draw(Usage? usage, bool stale, bool lightTaskbar, int size)
    {
        var bitmap = new Bitmap(size, size);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.PixelOffsetMode = PixelOffsetMode.Half; // Whole-pixel edges stay sharp at 16 px.

        var gap = Math.Max(2, size / 8);
        var barHeight = (size - 2 * gap) / 2;
        var top = (size - 2 * barHeight - gap) / 2;
        DrawBar(graphics, usage?.FiveHour, stale, lightTaskbar, new Rectangle(0, top, size, barHeight));
        DrawBar(graphics, usage?.Weekly, stale, lightTaskbar,
            new Rectangle(0, top + barHeight + gap, size, barHeight));
        return bitmap;
    }

    private static void DrawBar(Graphics graphics, UsageWindow? window, bool stale, bool light, Rectangle area)
    {
        var (outline, fill) = ColorsOf(window, stale, light);
        using var outlineBrush = new SolidBrush(outline);
        graphics.FillRectangle(outlineBrush, area);

        // Everything is opaque: icon handles do not carry partial transparency reliably.
        var border = Math.Max(1, area.Width / 16);
        var inside = Rectangle.Inflate(area, -border, -border);
        using var emptyBrush = new SolidBrush(light ? Color.White : Color.FromArgb(32, 32, 32));
        graphics.FillRectangle(emptyBrush, inside);
        if (window is null || window.PercentLeft == 0) return;

        using var fillBrush = new SolidBrush(fill);
        var width = Math.Max(1, (int)Math.Round(inside.Width * window.PercentLeft / 100.0));
        graphics.FillRectangle(fillBrush, inside.X, inside.Y, width, inside.Height);
    }

    private static (Color Outline, Color Fill) ColorsOf(UsageWindow? window, bool stale, bool light)
    {
        if (window is null || stale)
        {
            var grey = light ? Color.FromArgb(130, 130, 130) : Color.FromArgb(150, 150, 150);
            return (grey, grey);
        }

        // A low bar has little fill to show its colour, so its outline takes the colour too.
        var red = light ? Color.FromArgb(200, 30, 30) : Color.FromArgb(255, 100, 100);
        var amber = light ? Color.FromArgb(175, 95, 0) : Color.FromArgb(255, 185, 50);
        return UsageText.LevelOf(window.PercentLeft) switch
        {
            Level.Critical => (red, red),
            Level.Low => (amber, amber),
            _ => light
                ? (Color.FromArgb(60, 60, 60), Color.FromArgb(16, 124, 16))
                : (Color.FromArgb(220, 220, 220), Color.FromArgb(108, 203, 95)),
        };
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);
}
