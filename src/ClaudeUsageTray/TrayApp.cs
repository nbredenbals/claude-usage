using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ClaudeUsageTray;

public sealed class TrayApp : ApplicationContext
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "ClaudeUsageTray";
    private const string ThemeKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(1);

    private readonly UsageClient _client;
    private readonly NotifyIcon _tray = new();
    private readonly ContextMenuStrip _menu = new() { ShowImageMargin = false, ShowCheckMargin = true };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15_000 };

    private Usage? _usage;
    private string? _problem;
    private bool _fetching;
    private DateTimeOffset _nextFetch = DateTimeOffset.MinValue;
    private DateTimeOffset _blockedUntil = DateTimeOffset.MinValue;

    public TrayApp(UsageClient client)
    {
        _client = client;
        _menu.Opening += (_, e) =>
        {
            FillMenu();
            e.Cancel = false; // An empty menu cancels its own opening.
        };
        _tray.ContextMenuStrip = _menu;
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            // Without the foreground, the menu would stay open when clicking elsewhere.
            SetForegroundWindow(new HandleRef(_menu, _menu.Handle));
            _menu.Show(Cursor.Position);
        };
        _timer.Tick += (_, _) => Tick();

        UpdateIcon();
        _tray.Visible = true;
        _timer.Start();
        Tick();
    }

    private async void Tick()
    {
        var now = DateTimeOffset.Now;
        // A window that just reset makes the numbers wrong, so don't wait for the next poll.
        var resetSinceFetch = _problem is null && _usage is { } usage &&
            (Usage.HasReset(usage.FiveHour, now) || Usage.HasReset(usage.Weekly, now)) &&
            now - usage.FetchedAt > RetryInterval;

        if (now >= _nextFetch || resetSinceFetch) await RefreshAsync();
        else UpdateIcon();
    }

    private async Task RefreshAsync()
    {
        var now = DateTimeOffset.Now;
        if (_fetching || now < _blockedUntil) return;
        _fetching = true;
        try
        {
            _usage = await _client.FetchAsync(now);
            _problem = null;
            _nextFetch = now + PollInterval;
        }
        catch (UsageException e)
        {
            _problem = e.Message;
            _nextFetch = now + RetryInterval;
            if (e.RetryAfter is { } wait)
            {
                _blockedUntil = now + wait;
                _nextFetch = _blockedUntil > _nextFetch ? _blockedUntil : _nextFetch;
            }
        }
        finally
        {
            _fetching = false;
        }
        UpdateIcon();
    }

    private void UpdateIcon()
    {
        var now = DateTimeOffset.Now;
        var lightTaskbar = Registry.GetValue(ThemeKey, "SystemUsesLightTheme", 0) is 1;
        var old = _tray.Icon;
        _tray.Icon = IconRenderer.Render(_usage, _usage?.IsStale(now) ?? true, lightTaskbar,
            SystemInformation.SmallIconSize.Width);
        old?.Dispose();
        _tray.Text = UsageText.Tooltip(_usage, _problem, now);
    }

    private void FillMenu()
    {
        var now = DateTimeOffset.Now;
        foreach (var item in _menu.Items.Cast<ToolStripItem>().ToArray()) item.Dispose();
        _menu.Items.Clear();

        if (_usage is { } usage)
        {
            AddInfo("5-hour limit", usage.FiveHour);
            AddInfo("Weekly limit", usage.Weekly);
            AddInfo("Weekly Opus", usage.WeeklyOpus);
            AddInfo("Weekly Sonnet", usage.WeeklySonnet);
            _menu.Items.Add(new ToolStripLabel($"Updated {usage.FetchedAt.ToLocalTime():HH:mm}"));
        }
        if (_problem is not null) _menu.Items.Add(new ToolStripLabel(_problem));
        if (_menu.Items.Count == 0) _menu.Items.Add(new ToolStripLabel("Loading…"));

        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Refresh now", null, async (_, _) => await RefreshAsync());
        _menu.Items.Add(new ToolStripMenuItem("Start with Windows", null, (_, _) => ToggleStartup())
        {
            Checked = StartsWithWindows(),
        });
        _menu.Items.Add("Exit", null, (_, _) => ExitThread());

        void AddInfo(string label, UsageWindow? window)
        {
            if (window is not null) _menu.Items.Add(new ToolStripLabel(UsageText.DetailLine(label, window, now)));
        }
    }

    private static string StartupCommand => $"\"{Environment.ProcessPath}\"";

    private static bool StartsWithWindows()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        // A different path means the .exe was moved; unticked, so that ticking repairs it.
        return key?.GetValue(RunValue) as string == StartupCommand;
    }

    private static void ToggleStartup()
    {
        var enabled = StartsWithWindows();
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.DeleteValue(RunValue, throwOnMissingValue: false);
        else key.SetValue(RunValue, StartupCommand);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _tray.Visible = false;
            _tray.Icon?.Dispose();
            _tray.Dispose();
            _menu.Dispose();
        }
        base.Dispose(disposing);
    }

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(HandleRef window);
}
