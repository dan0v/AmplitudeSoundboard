# Hotkeys regression checks

Exercises actual hook handlers with synthetic press/release events, including key repeat, Stop, and hook restart. No system keyboard hook is started.

Run from the repository root with the .NET 10 SDK:

```sh
dotnet run --project Tests/Hotkeys/Hotkeys.csproj -c Release -r osx-arm64
```

Use `osx-x64`, `win-x64`, or `linux-x64` for the corresponding host. These are console regression checks and fail with a nonzero exit code. They do not start the GUI or install an app.
