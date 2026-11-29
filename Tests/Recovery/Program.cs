using System.Reflection;
using System.Runtime.CompilerServices;
using Amplitude.Helpers;
using Amplitude.Models;

static void Check(bool ok, string message) { if (!ok) throw new Exception(message); Console.WriteLine("PASS: " + message); }
static object? Call(object obj, string method, params object?[] args) => obj.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.Invoke(obj, args);

if (!OperatingSystem.IsMacOS()) { Console.WriteLine("Recovery is macOS-only; run these checks on macOS."); return; }
var type = typeof(ISoundEngine).Assembly.GetType("Amplitude.Helpers.RecoverySchedule")!;
var schedule = Activator.CreateInstance(type, true)!;
var start = DateTimeOffset.UtcNow;
bool Due(int seconds) => (bool)Call(schedule, "ShouldPoll", start.AddSeconds(seconds))!;
bool Observe(int seconds, string devices) => (bool)Call(schedule, "Observe", start.AddSeconds(seconds), devices)!;
void Complete(int seconds, bool? ready) => Call(schedule, "Complete", start.AddSeconds(seconds), ready);
Check(Due(0) && !Observe(0, "A"), "initial device list is allowed to settle");
Check(Due(5) && Observe(5, "A"), "stable devices permit recovery"); Complete(5, true);
for (int t = 10; t < 35; t += 5) Check(!Due(t), "healthy state skips native polling until 30 seconds");
Check(Due(35) && !Observe(35, "A"), "unchanged healthy devices do not trigger resets");
for (int t = 40; t < 65; t += 5) Check(!Due(t), "light timer ticks do not enumerate devices");
Check(Due(65) && !Observe(65, "B"), "a device change starts a settling delay");
Check(Due(70) && Observe(70, "B"), "settled device change requests repair"); Complete(70, null);
Check(Due(75) && Observe(75, "B"), "active playback defers repair without a failure penalty"); Complete(75, false);
int current = 75;
foreach (int delay in new[] { 30, 60, 120, 240, 300, 300 }) {
    for (int t = current + 5; t < current + delay; t += 5)
        if (Due(t)) throw new Exception("Unavailable device polled before retry deadline");
    current += delay;
    Check(Due(current) && Observe(current, "B"), "retry runs at its deadline"); Complete(current, false);
}
// A long timer gap represents sleep/unlock and bypasses the remaining backoff.
current += 25;
Check(Due(current) && !Observe(current, "C"), "wake gap detects topology promptly and waits for settling");
Check(Due(current + 5) && Observe(current + 5, "C"), "wake recovery runs once devices settle"); Complete(current + 5, true);
Check(!Due(current + 10), "successful recovery returns to healthy polling");
var engineType = typeof(ISoundEngine).Assembly.GetType("Amplitude.Helpers.MSoundEngine")!;
var engine = RuntimeHelpers.GetUninitializedObject(engineType);
void Field(string name, object value) => engineType.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(engine, value);
Field("bass_lock", new object()); Field("currentlyPlayingLock", new object());
var playing = new System.Collections.ObjectModel.ObservableCollection<PlayingClip>();
Field("_currentlyPlaying", playing); Field("usedOutputs", new HashSet<string>());
Check((bool?)Call(engine, "RecoverOutputs") == true, "an unused engine does not initialize or reset audio devices");
playing.Add(new PlayingClip("Busy", "busy", "Default", 1, 1, false, 0));
Check(Call(engine, "RecoverOutputs") == null, "active playback prevents native output teardown");
Console.WriteLine("No native audio device or keyboard hook was opened.");
