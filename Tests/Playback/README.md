# Playback regression checks

Uses a generated 80 ms WAV fixture and the bundled BASS no-sound decoder to catch premature completion, incomplete playback, repeated fade scheduling, and explicit Stop regressions. No speaker or microphone is opened.

Run from the repository root with the .NET 10 SDK:

```sh
dotnet run --project Tests/Playback/Playback.csproj -c Release -r osx-arm64
```

Use `osx-x64`, `win-x64`, or `linux-x64` for the corresponding host. These are console regression checks and fail with a nonzero exit code. They do not start the GUI or install an app.
