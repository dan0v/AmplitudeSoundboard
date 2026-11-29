/*
    AmplitudeSoundboard
    Copyright (C) 2021-2026 dan0v
    https://git.dan0v.com/AmplitudeSoundboard

    This file is part of AmplitudeSoundboard.

    AmplitudeSoundboard is free software: you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation, either version 3 of the License, or
    (at your option) any later version.

    AmplitudeSoundboard is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with AmplitudeSoundboard.  If not, see <https://www.gnu.org/licenses/>.
*/

#if MacOS
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia.Threading;

namespace Amplitude.Helpers;

// A light timer checks the schedule; native enumeration normally runs only
// every 30 seconds. Native recovery runs on a worker and never interrupts clips.
internal sealed class SoundboardRecovery : IDisposable
{
    private readonly MSoundEngine engine;
    private readonly DispatcherTimer timer;
    private readonly RecoverySchedule schedule = new();
    private bool checking;
    private bool disposed;

    internal SoundboardRecovery(MSoundEngine engine)
    {
        this.engine = engine;
        timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        timer.Tick += Tick;
        timer.Start();
    }

    private async void Tick(object? sender, EventArgs args)
    {
        if (disposed || checking || MacSession.IsLocked()) return;
        var now = DateTimeOffset.UtcNow;
        if (!schedule.ShouldPoll(now)) return;
        checking = true;
        try
        {
            string devices = await Task.Run(engine.DeviceSnapshot);
            if (disposed || !schedule.Observe(DateTimeOffset.UtcNow, devices)) return;
            bool? ready = await Task.Run(engine.RecoverOutputs);
            if (!disposed) schedule.Complete(DateTimeOffset.UtcNow, ready);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Audio recovery failed: {ex}");
            if (!disposed) schedule.Complete(DateTimeOffset.UtcNow, false);
        }
        finally { checking = false; }
    }

    public void Dispose()
    {
        disposed = true;
        timer.Stop();
        timer.Tick -= Tick;
    }
}

internal static class MacSession
{
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    [DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
    private static extern IntPtr CGSessionCopyCurrentDictionary();
    [DllImport(CoreFoundation)]
    private static extern IntPtr CFStringCreateWithCString(IntPtr allocator, string value, uint encoding);
    [DllImport(CoreFoundation)]
    private static extern IntPtr CFDictionaryGetValue(IntPtr dictionary, IntPtr key);
    [DllImport(CoreFoundation)]
    private static extern byte CFBooleanGetValue(IntPtr value);
    [DllImport(CoreFoundation)]
    private static extern void CFRelease(IntPtr value);

    internal static bool IsLocked()
    {
        if (!OperatingSystem.IsMacOS()) return false;
        var dictionary = CGSessionCopyCurrentDictionary();
        if (dictionary == IntPtr.Zero) return true;
        var key = CFStringCreateWithCString(IntPtr.Zero, "CGSSessionScreenIsLocked", 0x08000100);
        try
        {
            var value = CFDictionaryGetValue(dictionary, key);
            return value != IntPtr.Zero && CFBooleanGetValue(value) != 0;
        }
        finally
        {
            if (key != IntPtr.Zero) CFRelease(key);
            CFRelease(dictionary);
        }
    }
}

// Independent of native audio so settling, wake detection, and retry timing
// can be tested without connecting a headset or opening an output device.
internal sealed class RecoverySchedule
{
    private DateTimeOffset lastTick;
    private DateTimeOffset nextPoll;
    private string? snapshot;
    private bool pending;
    private int failures;

    internal bool ShouldPoll(DateTimeOffset now)
    {
        if (lastTick != default && now - lastTick > TimeSpan.FromSeconds(15))
        {
            snapshot = null;
            failures = 0;
            nextPoll = now;
        }
        lastTick = now;
        return now >= nextPoll;
    }

    internal bool Observe(DateTimeOffset now, string devices)
    {
        if (devices != snapshot)
        {
            snapshot = devices;
            pending = true;
            failures = 0;
            nextPoll = now.AddSeconds(5);
            return false;
        }
        if (pending) return true;
        nextPoll = now.AddSeconds(30);
        return false;
    }

    // null means playback is active, not a failed device. Wait for it to end.
    internal void Complete(DateTimeOffset now, bool? ready)
    {
        if (ready == null)
        {
            nextPoll = now.AddSeconds(5);
            return;
        }
        pending = !ready.Value;
        if (ready.Value)
        {
            failures = 0;
            nextPoll = now.AddSeconds(30);
        }
        else
        {
            int seconds = Math.Min(300, 30 * (1 << Math.Min(failures, 4)));
            failures++;
            nextPoll = now.AddSeconds(seconds);
        }
    }
}
#endif
