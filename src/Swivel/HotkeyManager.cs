using System;
using System.Collections.Generic;
using System.Windows.Interop;

namespace Swivel;

/// <summary>
/// Global shortcuts via RegisterHotKey. Windows only tells us when one of *our* shortcuts is pressed;
/// Swivel never sees any other keys.
/// </summary>
public sealed class HotkeyManager : IDisposable
{
    private static readonly IntPtr HWND_MESSAGE = new(-3);
    private readonly HwndSource _window;
    private readonly Dictionary<int, Profile> _registered = new();

    public event Action<Profile>? Pressed;

    public HotkeyManager()
    {
        // A hidden, message-only window to receive WM_HOTKEY.
        _window = new HwndSource(new HwndSourceParameters("SwivelHotkeys") { ParentWindow = HWND_MESSAGE, WindowStyle = 0 });
        _window.AddHook(WndProc);
    }

    /// <summary>Re-registers every profile's shortcut. Returns the profiles whose shortcut another app already owns.</summary>
    public List<Profile> RegisterAll(IEnumerable<Profile> profiles)
    {
        UnregisterAll();
        var failed = new List<Profile>();
        int id = 1;
        foreach (var p in profiles)
        {
            if (p.Hotkey is null) continue;
            if (Native.RegisterHotKey(_window.Handle, id, p.Hotkey.Modifiers | Native.MOD_NOREPEAT, p.Hotkey.Key))
                _registered[id] = p;
            else
                failed.Add(p);
            id++;
        }
        return failed;
    }

    private void UnregisterAll()
    {
        foreach (int id in _registered.Keys) Native.UnregisterHotKey(_window.Handle, id);
        _registered.Clear();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Native.WM_HOTKEY && _registered.TryGetValue(wParam.ToInt32(), out var profile))
        {
            handled = true;
            Pressed?.Invoke(profile);
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        UnregisterAll();
        _window.RemoveHook(WndProc);
        _window.Dispose();
    }
}
