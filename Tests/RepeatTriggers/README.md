# RepeatTriggers regression checks

Checks configuration persistence and the real playback entry point with empty output profiles, including defaults, active/queued clips, repeat-to-stop precedence, and queue advancement. No audio device is opened.

Run from the repository root with the .NET 10 SDK:

```sh
dotnet run --project Tests/RepeatTriggers/RepeatTriggers.csproj -c Release -r osx-arm64
```

Use `osx-x64`, `win-x64`, or `linux-x64` for the corresponding host. These are console regression checks and fail with a nonzero exit code. They do not start the GUI or install an app.
