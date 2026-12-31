using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace ClaudeUsageTray;

/// <summary>A failure with a message fit for the tooltip.</summary>
public sealed class UsageException(string message, TimeSpan? retryAfter = null) : Exception(message)
{
    public TimeSpan? RetryAfter { get; } = retryAfter;
}

/// <summary>
/// Reads the usage limits with the login Claude Code keeps on this PC.
/// The token is only read, never refreshed: refreshing replaces it, which could log Claude Code out.
/// </summary>
public sealed class UsageClient(HttpClient http, string credentialsPath)
{
    private const string UsageUrl = "https://api.anthropic.com/api/oauth/usage";

    public static string DefaultCredentialsPath()
    {
        var directory = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR");
        if (string.IsNullOrWhiteSpace(directory))
            directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");
        return Path.Combine(directory, ".credentials.json");
    }

    /// <exception cref="UsageException">The usage could not be read.</exception>
    public async Task<Usage> FetchAsync(DateTimeOffset now)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, UsageUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ReadToken(now));
        request.Headers.Add("anthropic-beta", "oauth-2025-04-20");
        request.Headers.UserAgent.ParseAdd("claude-usage-tray/1.0");

        try
        {
            using var response = await http.SendAsync(request);
            if (response.StatusCode is HttpStatusCode.Unauthorized)
                throw LoginExpired();
            if (response.StatusCode is HttpStatusCode.TooManyRequests)
                throw new UsageException("Too many requests, waiting", RetryAfter(response, now));
            if (!response.IsSuccessStatusCode)
                throw new UsageException($"Claude answered with error {(int)response.StatusCode}");
            return Usage.Parse(await response.Content.ReadAsStringAsync(), now);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new UsageException("Can't reach Claude");
        }
        catch (JsonException)
        {
            throw new UsageException("Unexpected answer from Claude");
        }
    }

    private string ReadToken(DateTimeOffset now)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(credentialsPath));
            var login = document.RootElement.GetProperty("claudeAiOauth");
            if (login.TryGetProperty("expiresAt", out var expiresAt) && expiresAt.ValueKind == JsonValueKind.Number &&
                expiresAt.GetDouble() <= now.ToUnixTimeMilliseconds())
                throw LoginExpired();
            if (login.GetProperty("accessToken").GetString() is { Length: > 0 } token)
                return token;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException
                                      or KeyNotFoundException or InvalidOperationException)
        {
            // Missing, half-written or without a claude.ai login: all handled below.
        }
        throw new UsageException("Log in to Claude Code first");
    }

    private static UsageException LoginExpired() => new("Login expired, use Claude Code to renew");

    private static TimeSpan? RetryAfter(HttpResponseMessage response, DateTimeOffset now)
    {
        var header = response.Headers.RetryAfter;
        return header?.Delta ?? header?.Date - now;
    }
}
