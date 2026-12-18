using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using Microsoft.Win32;

namespace Swivel;

public partial class App : Application
{
    // Shared with installer/swivel.iss (AppMutex) so the installer can tell when Swivel is running.
    public const string MutexName = "SwivelSingleInstance-6c1f0e2a";
    private const string ShowEventName = "SwivelShowWindow-6c1f0e2a";

    private Mutex? _mutex;
    private bool _ownsMutex;
    private EventWaitHandle? _showEvent;

    public static App Instance => (App)Current;
    public ProfileStore Store { get; private set; } = new(ProfileStore.DefaultFolder);
    public bool IsQuitting { get; private set; }

    private HotkeyManager? _hotkeys;
    private TrayIcon? _tray;
    private MainWindow? _window;

    protected override void OnStartup(StartupEventArgs e)
    {
        // Single instance: a second launch asks the first one to show its window, then exits.
        _mutex = new Mutex(true, MutexName, out _ownsMutex);
        if (!_ownsMutex)
        {
            try { EventWaitHandle.OpenExisting(ShowEventName).Set(); } catch (WaitHandleCannotBeOpenedException) { }
            Shutdown();
            return;
        }
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        new Thread(() =>
        {
            while (_showEvent.WaitOne() && !IsQuitting)
                Dispatcher.InvokeAsync(ShowMainWindow);
        }) { IsBackground = true, Name = "Swivel show-window listener" }.Start();

        base.OnStartup(e);
        System.Windows.Forms.Application.EnableVisualStyles();

        Store = ProfileStore.Load(ProfileStore.DefaultFolder, out string? loadError);
        _window = new MainWindow();
        _tray = new TrayIcon();
        _hotkeys = new HotkeyManager();
        _hotkeys.Pressed += ApplyProfile;
        RegisterHotkeys();

        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

        if (!e.Args.Contains("--tray")) ShowMainWindow();
        if (loadError is not null) ShowMessage(loadError, isError: true);
    }

    public void ShowMainWindow()
    {
        if (_window is null) return;
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    /// <summary>Reads the current layout for the "Current" badge. Returns null if Windows won't say.</summary>
    public IReadOnlyList<DisplaySettings>? TryCaptureLayout()
    {
        try { return DisplayConfig.Capture(includeColorProfiles: false); }
        catch (SwitchException) { return null; }
    }

    // ---------- Actions (used by the window, the tray menu and hotkeys) ----------

    private bool _confirming;

    public void ApplyProfile(Profile profile)
    {
        // A hotkey pressed while the question below is open would start a second switch. Ignore it.
        if (_confirming) return;
        try
        {
            if (!ConfirmScreensTurnedOff(profile)) return;
            var warnings = DisplayConfig.Apply(profile);
            if (warnings.Count > 0) ShowMessage(string.Join("\n", warnings), isError: true);
            else _window?.ShowStatus(null);
        }
        catch (SwitchException ex)
        {
            ShowMessage(ex.Message, isError: true);
        }
        _window?.Refresh();
    }

    /// <summary>Saves the current Windows layout under this name. An existing layout with the same name is replaced; its shortcut is kept.</summary>
    public void SaveCurrentLayout(string name)
    {
        List<DisplaySettings> displays;
        try { displays = DisplayConfig.Capture(includeColorProfiles: true); }
        catch (SwitchException ex) { ShowMessage(ex.Message, isError: true); return; }

        var existing = Store.Find(name);
        if (existing is not null) existing.Displays = displays;
        else Store.Profiles.Add(new Profile { Name = name, Displays = displays });

        if (TrySave()) ShowMessage($"Saved \"{name}\".", isError: false);
        _window?.Refresh();
    }

    public void Rename(Profile profile, string newName)
    {
        profile.Name = newName;
        TrySave();
        _window?.Refresh();
    }

    public void Delete(Profile profile)
    {
        Store.Profiles.Remove(profile);
        TrySave();
        RegisterHotkeys();
        _window?.Refresh();
    }

    public void SetHotkey(Profile profile, Hotkey? hotkey)
    {
        if (hotkey is not null)
        {
            var clash = Store.Profiles.FirstOrDefault(p => p != profile && p.Hotkey == hotkey);
            if (clash is not null)
            {
                ShowMessage($"{hotkey} is already used by \"{clash.Name}\".", isError: true);
                return;
            }
        }

        var previous = profile.Hotkey;
        profile.Hotkey = hotkey;
        if (hotkey is not null && _hotkeys!.RegisterAll(Store.Profiles).Contains(profile))
        {
            profile.Hotkey = previous;
            RegisterHotkeys();
            ShowMessage($"{hotkey} is already used by another app. Try a different shortcut.", isError: true);
            return;
        }
        RegisterHotkeys();
        TrySave();
        _window?.Refresh();
    }

    public void SetStartWithWindows(bool enabled)
    {
        try { StartupSetting.Set(enabled); }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            ShowMessage($"Couldn't change \"Start with Windows\": {ex.Message}", isError: true);
        }
    }

    public void Quit()
    {
        IsQuitting = true;
        _showEvent?.Set(); // wake the listener thread so it can exit
        _window?.Close();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _hotkeys?.Dispose();
        _tray?.Dispose();
        _showEvent?.Dispose();
        if (_ownsMutex) _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        base.OnExit(e);
    }

    // ---------- Helpers ----------

    /// <summary>
    /// The only question Swivel asks before switching: when a screen that is on now isn't in the layout,
    /// switching turns it off. Shows the window first so the question is in front, even from a hotkey or
    /// the tray. Returns true to go ahead (including when nothing would be turned off).
    /// </summary>
    private bool ConfirmScreensTurnedOff(Profile profile)
    {
        var off = DisplayConfig.DisplaysTurnedOff(profile);
        if (off.Count == 0) return true;

        string names = string.Join(", ", off);
        string verb = off.Count == 1 ? "isn't" : "aren't";
        string message = $"{names} {verb} in \"{profile.Name}\" and will be turned off. Continue?";

        _confirming = true;
        try
        {
            ShowMainWindow();
            var answer = _window is not null
                ? MessageBox.Show(_window, message, "Swivel", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No)
                : MessageBox.Show(message, "Swivel", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            return answer == MessageBoxResult.Yes;
        }
        finally
        {
            _confirming = false;
        }
    }

    private void RegisterHotkeys()
    {
        if (_hotkeys is null) return;
        var failed = _hotkeys.RegisterAll(Store.Profiles);
        if (failed.Count > 0)
            ShowMessage("These shortcuts are used by another app and won't work: " +
                string.Join(", ", failed.Select(p => $"{p.Hotkey} ({p.Name})")), isError: true);
    }

    private bool TrySave()
    {
        try { Store.Save(); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowMessage($"Couldn't save to {Store.FilePath}: {ex.Message}", isError: true);
            return false;
        }
    }

    /// <summary>In the window if it's open, otherwise as a notification from the tray icon.</summary>
    private void ShowMessage(string message, bool isError)
    {
        if (_window is not null && _window.IsVisible) _window.ShowStatus(message, isError);
        else if (isError) _tray?.Notify(message);
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) =>
        Dispatcher.InvokeAsync(() => _window?.Refresh());
}
