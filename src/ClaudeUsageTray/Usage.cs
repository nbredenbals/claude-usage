using System.Text.Json;

namespace ClaudeUsageTray;

/// <summary>One rate-limit window. ResetsAt is null when the window has not started.</summary>
public sealed record UsageWindow(int PercentLeft, DateTimeOffset? ResetsAt);

public sealed record Usage(
    UsageWindow? FiveHour,
    UsageWindow? Weekly,
    UsageWindow? WeeklyOpus,
    UsageWindow? WeeklySonnet,
    DateTimeOffset FetchedAt)
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(15);

    /// <summary>True once the numbers can no longer be trusted: too old, or a window has reset since.</summary>
    public bool IsStale(DateTimeOffset now) =>
        now - FetchedAt > MaxAge || HasReset(FiveHour, now) || HasReset(Weekly, now);

    public static bool HasReset(UsageWindow? window, DateTimeOffset now) => window?.ResetsAt <= now;

    /// <exception cref="JsonException">The body is not a usage response.</exception>
    public static Usage Parse(string json, DateTimeOffset fetchedAt)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new JsonException("Expected a JSON object.");

        var usage = new Usage(
            Window(root, "five_hour"),
            Window(root, "seven_day"),
            Window(root, "seven_day_opus"),
            Window(root, "seven_day_sonnet"),
            fetchedAt);

        if (usage.FiveHour is null && usage.Weekly is null)
            throw new JsonException("No usage limits in the response.");
        return usage;
    }

    private static UsageWindow? Window(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var window) || window.ValueKind != JsonValueKind.Object ||
            !window.TryGetProperty("utilization", out var used) || used.ValueKind != JsonValueKind.Number)
            return null;

        DateTimeOffset? resetsAt =
            window.TryGetProperty("resets_at", out var reset) && reset.ValueKind == JsonValueKind.String &&
            reset.TryGetDateTimeOffset(out var parsed) ? parsed : null;

        // Round down so that "0" never hides behind a "1".
        var left = (int)Math.Floor(Math.Clamp(100 - used.GetDouble(), 0, 100));
        return new UsageWindow(left, resetsAt);
    }
}
