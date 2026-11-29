using System.Collections.ObjectModel;
using System.Text.Json;
using Splat;
using System.Reflection;
using System.Runtime.CompilerServices;
using Amplitude.Helpers;
using Amplitude.Models;

static void Check(bool ok, string message) { if (!ok) throw new Exception(message); Console.WriteLine("PASS: " + message); }
static void Set(object obj, string field, object value) => obj.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(obj, value);
static Lazy<T> Unused<T>() => new(() => throw new Exception("Unexpected dependency: " + typeof(T).Name));

var config = new Config();
Check(!config.IgnoreRepeatedClipTriggers, "new configurations preserve overlapping playback by default");
var io = new JsonIoManager(Unused<WindowManager>());
Check(!io.ConvertObjectsFromJSON<Config>("{}")!.IgnoreRepeatedClipTriggers, "old configurations keep existing repeat behavior");
config.IgnoreRepeatedClipTriggers = true;
Check(io.ConvertObjectsFromJSON<Config>(io.ConvertObjectsToJSON(config))!.IgnoreRepeatedClipTriggers, "the setting survives save/load");
int notifications = 0;
config.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Config.IgnoreRepeatedClipTriggers)) notifications++; };
config.IgnoreRepeatedClipTriggers = false; config.IgnoreRepeatedClipTriggers = false;
Check(notifications == 1, "the settings UI receives change notifications");
var engineType = typeof(ISoundEngine).Assembly.GetType("Amplitude.Helpers.MSoundEngine")!;
var engine = (ISoundEngine)RuntimeHelpers.GetUninitializedObject(engineType);
var manager = (ConfigManager)RuntimeHelpers.GetUninitializedObject(typeof(ConfigManager));
Set(manager, "_config", config); Set(engine, "_configManager", new Lazy<ConfigManager>(() => manager));
Set(engine, "queueLock", new object()); Set(engine, "currentlyPlayingLock", new object());
var playing = new ObservableCollection<PlayingClip>(); var queued = new ObservableCollection<SoundClip>();
Set(engine, "_currentlyPlaying", playing); Set(engine, "_queued", queued);
var profiles = (OutputProfileManager)RuntimeHelpers.GetUninitializedObject(typeof(OutputProfileManager));
Set(profiles, "_outputProfiles", new Dictionary<string, OutputProfile> { [OutputProfileManager.DEFAULT_OUTPUTPROFILE] = new OutputProfile(new Collection<OutputSettings>()) });
int profileReads = 0;
Locator.CurrentMutable.Register(() => { profileReads++; return profiles; }, typeof(OutputProfileManager));
string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".wav");
File.WriteAllBytes(path, []); // No output settings: this file is validated but never decoded.
try {
    var clip = new SoundClip { AudioFilePath = path }; clip.InitializeId("test");
    playing.Add(new PlayingClip("Test", "test", "Output A", 1, 1, false, 0));
    playing.Add(new PlayingClip("Test", "test", "Output B", 2, 1, false, 0));
    engine.Play(clip);
    Check(profileReads == 1, "disabled setting allows another playback to reach its outputs");
    config.IgnoreRepeatedClipTriggers = true;
    for (int i = 0; i < 100; i++) engine.Play(clip);
    Check(profileReads == 1 && playing.Count == 2, "enabled setting preserves both outputs without layering");
    playing.Clear(); queued.Add(clip); engine.Play(clip);
    Check(profileReads == 1 && queued.Count == 1, "a queued copy is not duplicated or removed");
    engine.Play(clip, fromQueue: true);
    Check(profileReads == 2, "normal queue advancement bypasses repeat suppression");
    config.StopAudioOnRepeatTrigger = true; engine.Play(clip);
    Check(queued.Count == 0, "repeat-to-stop takes precedence when both settings are true");
    config.StopAudioOnRepeatTrigger = false; engine.Play(clip);
    Check(profileReads == 3, "the clip can play again after completion");
} finally { File.Delete(path); }
Console.WriteLine("No audio device was opened.");
