using System.Globalization;

namespace ClaudeUsageTray;

public enum Level { Normal, Low, Critical }

public static class UsageText
{
    public static Level LevelOf(int percentLeft) => percentLeft switch
    {
        < 10 => Level.Critical,
        < 25 => Level.Low,
        _ => Level.Normal,
    };

    /// <summary>"3d 4h", "2h 14m" or "9m".</summary>
    public static string Duration(TimeSpan time)
    {
        var minutes = Math.Max(1, (long)Math.Ceiling(time.TotalMinutes));
        var (days, hours) = (minutes / 1440, minutes / 60 % 24);
        if (days > 0) return $"{days}d {hours}h";
        return hours > 0 ? $"{hours}h {minutes % 60}m" : $"{minutes}m";
    }

    public static string Line(string label, UsageWindow? window, DateTimeOffset now)
    {
        if (window is null) return $"{label}: no data";
        var line = $"{label}: {window.PercentLeft}% left";
        if (window.ResetsAt is not { } resetsAt) return line;
        return resetsAt <= now ? $"{line}, reset due" : $"{line}, resets in {Duration(resetsAt - now)}";
    }

    /// <summary>Like <see cref="Line"/>, plus the local clock time of the reset.</summary>
    public static string DetailLine(string label, UsageWindow window, DateTimeOffset now)
    {
        var line = Line(label, window, now);
        return window.ResetsAt > now
            ? line + window.ResetsAt.Value.ToLocalTime().ToString(" (ddd HH:mm)", CultureInfo.InvariantCulture)
            : line;
    }

    public static string Tooltip(Usage? usage, string? problem, DateTimeOffset now)
    {
        var lines = new List<string>();
        if (usage is not null)
        {
            lines.Add(Line("5h", usage.FiveHour, now));
            lines.Add(Line("Week", usage.Weekly, now));
        }
        if (problem is not null) lines.Add(problem);
        if (lines.Count == 0) lines.Add("Claude usage: loading…");

        // NotifyIcon.Text throws above 127 characters.
        var text = string.Join('\n', lines);
        return text.Length <= 127 ? text : text[..126] + "…";
    }
}
