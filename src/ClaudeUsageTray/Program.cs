namespace ClaudeUsageTray;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var instance = new Mutex(true, "ClaudeUsageTray", out var isFirst);
        if (!isFirst) return;

        ApplicationConfiguration.Initialize();
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(20),
        };
        using var app = new TrayApp(new UsageClient(http, UsageClient.DefaultCredentialsPath()));
        Application.Run(app);
    }
}
