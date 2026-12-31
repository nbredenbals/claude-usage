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
        // The track keeps the level colour, so an empty bar still shows up red. It is opaque because
        // icon handles do not carry partial transparency reliably.
        var color = ColorOf(window, stale, light);
        using var track = new SolidBrush(Mix(color, light ? Color.White : Color.Black));
        graphics.FillRectangle(track, area);
        if (window is null || window.PercentLeft == 0) return;

        using var fill = new SolidBrush(color);
        var width = Math.Max(1, (int)Math.Round(area.Width * window.PercentLeft / 100.0));
        graphics.FillRectangle(fill, area.X, area.Y, width, area.Height);
    }

    private static Color Mix(Color color, Color background)
    {
        return Color.FromArgb(Channel(color.R, background.R), Channel(color.G, background.G),
            Channel(color.B, background.B));

        static int Channel(int from, int to) => (from * 45 + to * 55) / 100;
    }

    private static Color ColorOf(UsageWindow? window, bool stale, bool light)
    {
        if (window is null || stale) return light ? Color.FromArgb(130, 130, 130) : Color.FromArgb(150, 150, 150);
        return UsageText.LevelOf(window.PercentLeft) switch
        {
            Level.Critical => light ? Color.FromArgb(200, 30, 30) : Color.FromArgb(255, 100, 100),
            Level.Low => light ? Color.FromArgb(175, 95, 0) : Color.FromArgb(255, 185, 50),
            _ => light ? Color.FromArgb(25, 25, 25) : Color.White,
        };
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);
}
