# Recovery regression checks

Checks the production recovery schedule against a simulated clock: healthy polling, device settling, active playback, capped failure backoff, and sleep/wake gaps. No native audio output is opened.

Run from the repository root with the .NET 10 SDK:

```sh
dotnet run --project Tests/Recovery/Recovery.csproj -c Release -r osx-arm64
```

Use `osx-x64`, `win-x64`, or `linux-x64` for the corresponding host. These are console regression checks and fail with a nonzero exit code. They do not start the GUI or install an app.
