using SharpHook;
using SharpHook.Data;
using System.Reflection;
using System.Runtime.CompilerServices;
using Amplitude.Helpers;
using Amplitude.Models;

static void Check(bool ok, string message) { if (!ok) throw new Exception(message); Console.WriteLine("PASS: " + message); }
static void Set(object obj, string field, object value) => obj.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(obj, value);
static object? Call(object obj, string method, params object?[] args) => obj.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.Invoke(obj, args);
static Lazy<T> Unused<T>() => new(() => throw new Exception("Unexpected dependency: " + typeof(T).Name));

using var hook = new SharpKeyboardHook(Unused<HotkeysManager>(), Unused<SoundClipManager>(), Unused<WindowManager>(), Unused<ConfigManager>());
Set(hook, "hookAvailable", true);
int triggers = 0; string chord = "";
void Key(KeyCode key, bool down) {
    if (down && key is KeyCode.VcF17 or KeyCode.VcF14)
        hook.SetGlobalStopHotkey(new Config(), (_, value) => { triggers++; chord = value; });
    var e = new KeyboardHookEventArgs(new UioHookEvent {
        Type = down ? EventType.KeyPressed : EventType.KeyReleased,
        Keyboard = new KeyboardEventData { KeyCode = key }
    });
    Call(hook, down ? "HandleKeyPressed" : "HandleKeyReleased", null, e);
}
Key(KeyCode.VcLeftControl, true); Key(KeyCode.VcLeftAlt, true);
for (int i = 0; i < 100; i++) Key(KeyCode.VcF17, true);
Check(triggers == 1 && chord == "LCtrl|LAlt|F17", "a held trigger fires once across 100 repeat events");
Key(KeyCode.VcF14, true);
Check(triggers == 2 && chord.EndsWith("F14"), "Stop is accepted while the other key is held");
Key(KeyCode.VcF14, false); Key(KeyCode.VcF17, false); Key(KeyCode.VcF17, true);
Check(triggers == 3, "release and press rearms the trigger");
Call(hook, "HandleHookDisabled", null, null); Call(hook, "HandleHookEnabled", null, null);
Key(KeyCode.VcF17, true);
Check(triggers == 4 && chord == "F17", "hook restart clears stuck keys and modifiers");
Console.WriteLine("No keyboard hook or audio device was opened.");
