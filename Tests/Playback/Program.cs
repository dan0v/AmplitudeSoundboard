using System.Collections;
using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using ManagedBass;
using System.Reflection;
using System.Runtime.CompilerServices;
using Amplitude.Helpers;
using Amplitude.Models;

static void Check(bool ok, string message) { if (!ok) throw new Exception(message); Console.WriteLine("PASS: " + message); }
static void Set(object obj, string field, object value) => obj.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(obj, value);
static object? Call(object obj, string method, params object?[] args) => obj.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.Invoke(obj, args);

string lib = OperatingSystem.IsMacOS() ? "libbass.dylib" : OperatingSystem.IsWindows() ? "bass.dll" : "libbass.so";
NativeLibrary.SetDllImportResolver(typeof(Bass).Assembly, (name, _, _) => name.Contains("bass") ? NativeLibrary.Load(Path.Combine(AppContext.BaseDirectory, lib)) : IntPtr.Zero);
Check(Bass.Init(0, 44100), "BASS initializes its no-sound device");
var engineType = typeof(ISoundEngine).Assembly.GetType("Amplitude.Helpers.MSoundEngine")!;
var engine = (ISoundEngine)RuntimeHelpers.GetUninitializedObject(engineType);
Set(engine, "queueLock", new object()); Set(engine, "currentlyPlayingLock", new object()); Set(engine, "streamsToFreeLock", new object());
var pendingField = engineType.GetField("_streamsToFree", BindingFlags.Instance | BindingFlags.NonPublic)!;
pendingField.SetValue(engine, Activator.CreateInstance(pendingField.FieldType));
var playing = new ObservableCollection<PlayingClip>();
Set(engine, "_currentlyPlaying", playing); Set(engine, "_queued", new ObservableCollection<SoundClip>());
void Tick() => Call(engine, "RefreshPlaybackProgressAndCheckQueue", null, null);
string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".wav");
try {
    // Generated 80 ms PCM fixture: shorter than one progress timer interval.
    using (var writer = new BinaryWriter(File.Create(path))) {
        const int bytes = 3528 * 2;
        writer.Write("RIFF"u8.ToArray()); writer.Write(36 + bytes); writer.Write("WAVEfmt "u8.ToArray());
        writer.Write(16); writer.Write((short)1); writer.Write((short)1); writer.Write(44100); writer.Write(88200);
        writer.Write((short)2); writer.Write((short)16); writer.Write("data"u8.ToArray()); writer.Write(bytes);
        for (int i = 0; i < 3528; i++) writer.Write((short)(Math.Sin(i * 0.1) * 2000));
    }
    int Open(int fade = 0) {
        int handle = Bass.CreateStream(path, 0, 0, BassFlags.Decode);
        Check(handle != 0, "generated PCM opens");
        playing.Add(new PlayingClip("Fixture", "fixture", "No sound", handle, Bass.ChannelBytes2Seconds(handle, Bass.ChannelGetLength(handle)), false, fade));
        return handle;
    }
    int stream = Open(); long expected = Bass.ChannelGetLength(stream), consumed = 0;
    for (int i = 0; i < 10; i++) Tick();
    Check(Bass.ChannelGetLength(stream) == expected && playing.Count == 1, "early timer ticks do not truncate an 80 ms clip");
    var buffer = new byte[256];
    while (Bass.ChannelIsActive(stream) != PlaybackState.Stopped) {
        int count = Bass.ChannelGetData(stream, buffer, buffer.Length);
        if (count < 0) throw new Exception("PCM read failed: " + Bass.LastError);
        consumed += count;
        if (consumed < expected) Tick();
    }
    Check(consumed == expected, "every PCM byte survives progress updates");
    Tick(); Check(playing.Count == 0 && Bass.ChannelGetLength(stream) < 0, "natural completion frees the stream");
    stream = Open(100); Tick(); Tick();
    Check(((IDictionary)pendingField.GetValue(engine)!).Count == 1, "repeated timer ticks schedule only one fade");
    engine.StopPlaying(stream, 0, 0);
    Check(playing.Count == 0 && ((IDictionary)pendingField.GetValue(engine)!).Count == 0, "explicit Stop frees playback and cancels pending fade cleanup");
} finally { Bass.Free(); File.Delete(path); }
Console.WriteLine("No speaker, microphone, or personal recording was used.");
