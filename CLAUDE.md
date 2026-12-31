# Rules

Read `PLAN.md` for decisions and `TODO.md` for open work. Update both when a change affects them.

## Commands

- Test: `dotnet test tests/ClaudeUsageTray.Tests` (any OS)
- Build: `dotnet publish src/ClaudeUsageTray -c Release -o publish`
- Check on Windows: `tests/smoke.ps1 -Exe publish/ClaudeUsageTray.exe`
- GitHub Actions runs all three on every push

## Security

- Send the login token only to `https://api.anthropic.com`. Never log, show or store it.
- Never write to `.credentials.json` and never use the refresh token.
- Never commit real credentials. Tests use fake tokens.

## Behaviour

- Never present old or missing numbers as current: grey bars, and the reason in the tooltip.
- Poll at most every 5 minutes (every minute after an error) and respect `Retry-After`.
- Both bars show what is *left*, 5-hour on top.

## Code

- Keep it small: no NuGet packages in the app, no settings nobody asked for.
- Logic goes in `Usage*.cs` without Windows APIs and gets a test. The test project compiles those files directly.
- Warnings are errors.
