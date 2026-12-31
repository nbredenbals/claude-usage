# Plan

**Goal:** see the remaining Claude limits on Windows at a glance, without opening anything.

## Decisions

| Topic | Choice | Why |
|---|---|---|
| Place | Tray icon only | Supported by Windows. A strip on the taskbar would need an overlay window that updates can break. |
| Icon | Two bars: 5-hour above weekly | Shows both limits at 16 px. The outline makes a full bar recognisable as a bar. Exact numbers and times are in the tooltip. |
| Technology | C#, .NET 10, WinForms | Built-in tray icon support, one `.exe`, no packages needed. |
| Data | Usage endpoint, using Claude Code's login | Current, and covers the whole subscription. Undocumented, so failures must be visible. |
| Expired login | Show it, never renew it | Renewing replaces the token and could log Claude Code out. |

## Structure

- `Usage.cs`: limits, parsing, when data is out of date
- `UsageText.cs`: tooltip and menu text, colour thresholds
- `UsageClient.cs`: token and request, errors as readable messages
- `IconRenderer.cs`: draws the bars
- `TrayApp.cs`: timer, tray icon, menu
- `tests/`: everything except the Windows UI, runs on any OS

Open work is in [TODO.md](TODO.md), rules are in [CLAUDE.md](CLAUDE.md).
