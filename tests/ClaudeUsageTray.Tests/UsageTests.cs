using System.Net;
using System.Text.Json;
using ClaudeUsageTray;
using Xunit;

public class UsageTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 5, 12, 0, 0, TimeSpan.Zero);

    private const string Sample = """
        {
          "five_hour": { "utilization": 38.0, "resets_at": "2026-01-05T14:14:00.123456+00:00" },
          "seven_day": { "utilization": 19.5, "resets_at": "2026-01-08T16:00:00+00:00" },
          "seven_day_opus": null,
          "seven_day_sonnet": { "utilization": 4, "resets_at": null },
          "something_new": { "a": 1 }
        }
        """;

    [Fact]
    public void ParsesLimits()
    {
        var usage = Usage.Parse(Sample, Now);
        Assert.Equal(62, usage.FiveHour!.PercentLeft);
        Assert.Equal(80, usage.Weekly!.PercentLeft);
        Assert.Null(usage.WeeklyOpus);
        Assert.Equal(new UsageWindow(96, null), usage.WeeklySonnet);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("<html>")]
    [InlineData("""{"five_hour":null,"seven_day":null}""")]
    public void RejectsBodiesWithoutLimits(string body) =>
        Assert.ThrowsAny<JsonException>(() => Usage.Parse(body, Now));

    [Theory]
    [InlineData(0, 100)]
    [InlineData(99.6, 0)]
    [InlineData(104, 0)]
    public void ClampsPercentLeft(double used, int left)
    {
        var json = JsonSerializer.Serialize(new { five_hour = new { utilization = used } });
        Assert.Equal(left, Usage.Parse(json, Now).FiveHour!.PercentLeft);
    }

    [Fact]
    public void GoesStaleWithAgeAndOnReset()
    {
        var usage = Usage.Parse(Sample, Now);
        Assert.False(usage.IsStale(Now.AddMinutes(14)));
        Assert.True(usage.IsStale(Now.AddMinutes(16)));
        Assert.True((usage with { FetchedAt = Now.AddHours(3) }).IsStale(Now.AddHours(3)));
    }

    [Theory]
    [InlineData(0.2, "1m")]
    [InlineData(9, "9m")]
    [InlineData(59.5, "1h 0m")]
    [InlineData(134, "2h 14m")]
    [InlineData(1440, "1d 0h")]
    [InlineData(4560, "3d 4h")]
    public void FormatsDurations(double minutes, string expected) =>
        Assert.Equal(expected, UsageText.Duration(TimeSpan.FromMinutes(minutes)));

    [Fact]
    public void TooltipShowsBothLimits() =>
        Assert.Equal("5h: 62% left, resets in 2h 15m\nWeek: 80% left, resets in 3d 4h",
            UsageText.Tooltip(Usage.Parse(Sample, Now), null, Now));

    [Fact]
    public void TooltipFitsWindowsLimit() =>
        Assert.Equal(127, UsageText.Tooltip(Usage.Parse(Sample, Now), new string('x', 200), Now).Length);

    [Fact]
    public async Task SendsTokenAndReturnsUsage()
    {
        HttpRequestMessage? sent = null;
        var usage = await Fetch(Login(Now.AddHours(1)), request =>
        {
            sent = request;
            return new HttpResponseMessage { Content = new StringContent(Sample) };
        });
        Assert.Equal(62, usage.FiveHour!.PercentLeft);
        Assert.Equal("https://api.anthropic.com/api/oauth/usage", sent!.RequestUri!.ToString());
        Assert.Equal("Bearer test-token", sent.Headers.Authorization!.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("""{"claudeAiOauth":null}""")]
    public async Task AsksForLoginWithoutUsableCredentials(string? credentials)
    {
        var e = await Assert.ThrowsAsync<UsageException>(() => Fetch(credentials, _ => throw new Exception("called")));
        Assert.Equal("Log in to Claude Code first", e.Message);
    }

    [Fact]
    public async Task DoesNotSendExpiredToken()
    {
        var e = await Assert.ThrowsAsync<UsageException>(
            () => Fetch(Login(Now.AddMinutes(-1)), _ => throw new Exception("called")));
        Assert.StartsWith("Login expired", e.Message);
    }

    [Fact]
    public async Task HonoursRetryAfter()
    {
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.Add("Retry-After", "600");
        var e = await Assert.ThrowsAsync<UsageException>(() => Fetch(Login(Now.AddHours(1)), _ => response));
        Assert.Equal(TimeSpan.FromMinutes(10), e.RetryAfter);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "Login expired")]
    [InlineData(HttpStatusCode.BadGateway, "Claude answered with error 502")]
    [InlineData(HttpStatusCode.OK, "Unexpected answer")]
    public async Task ExplainsFailures(HttpStatusCode status, string message)
    {
        var e = await Assert.ThrowsAsync<UsageException>(
            () => Fetch(Login(Now.AddHours(1)), _ => new HttpResponseMessage(status)));
        Assert.StartsWith(message, e.Message);
    }

    [Fact]
    public async Task ExplainsBeingOffline()
    {
        var e = await Assert.ThrowsAsync<UsageException>(
            () => Fetch(Login(Now.AddHours(1)), _ => throw new HttpRequestException()));
        Assert.Equal("Can't reach Claude", e.Message);
    }

    private static string Login(DateTimeOffset expiresAt) => JsonSerializer.Serialize(new
    {
        claudeAiOauth = new { accessToken = "test-token", expiresAt = expiresAt.ToUnixTimeMilliseconds() },
    });

    private static async Task<Usage> Fetch(string? credentials, Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        if (credentials is not null) await File.WriteAllTextAsync(path, credentials);
        try
        {
            return await new UsageClient(new HttpClient(new StubHandler(respond)), path).FetchAsync(Now);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(respond(request));
    }
}
