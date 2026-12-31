# claude-usage

A Windows tray icon that shows how much of your Claude limits is left.

- **Top bar:** 5-hour limit. **Bottom bar:** weekly limit. A full bar means nothing is used yet.
- **Colour:** white (black on a light taskbar), amber below 25% left, red below 10%, grey when the numbers are missing or out of date.
- **Hover:** percentages and time until each reset.
- **Click:** reset times, per-model weekly limits, refresh, start with Windows, exit.

## Requirements

Windows 10 or 11 (x64), a Claude subscription, and Claude Code logged in on the same PC.

## Install

Download `ClaudeUsageTray` from the latest run under [Actions](../../actions), unzip it, put the `.exe` anywhere and run it. Windows may warn that the publisher is unknown, because the file is not signed.

Or build `publish/ClaudeUsageTray.exe` yourself with the [.NET 10 SDK](https://dotnet.microsoft.com/download):

```
dotnet publish src/ClaudeUsageTray -c Release -o publish
```

Windows hides new tray icons behind the `^` arrow. Drag the icon next to the clock to keep it visible.

## How it works

Every 5 minutes the app reads the login token that Claude Code stores in `%USERPROFILE%\.claude\.credentials.json` (or in `CLAUDE_CONFIG_DIR`) and asks Anthropic for the current usage. The token is sent only to `api.anthropic.com`, and is never stored or changed.

- The usage endpoint is undocumented. If Anthropic changes it, the icon turns grey until the app is updated.
- The token expires after some hours without Claude Code. The tooltip then asks you to use Claude Code, which renews it.
