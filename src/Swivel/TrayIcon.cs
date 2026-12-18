using System;
using System.Drawing;
using System.IO;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

namespace Swivel;

/// <summary>Notification-area icon. Left-click opens Swivel; right-click lists layouts.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly WinForms.NotifyIcon _icon = new();
    private readonly WinForms.ContextMenuStrip _menu = new();

    public TrayIcon()
    {
        _icon.Text = "Swivel";
        _icon.Icon = LoadIcon();
        _icon.ContextMenuStrip = _menu;
        _menu.Opening += (_, e) => { BuildMenu(); e.Cancel = false; };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == WinForms.MouseButtons.Left) App.Instance.ShowMainWindow();
        };
        _icon.Visible = true;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public void Notify(string message) =>
        _icon.ShowBalloonTip(5000, "Swivel", message, WinForms.ToolTipIcon.Warning);

    private void BuildMenu()
    {
        _menu.Items.Clear();
        var app = App.Instance;
        var current = app.TryCaptureLayout();

        if (app.Store.Profiles.Count == 0)
            _menu.Items.Add(new WinForms.ToolStripMenuItem("No saved layouts") { Enabled = false });

        foreach (var profile in app.Store.Profiles)
        {
            var item = new WinForms.ToolStripMenuItem(profile.Name)
            {
                Checked = current is not null && DisplayConfig.Matches(profile, current),
                ShortcutKeyDisplayString = profile.Hotkey?.ToString(),
            };
            item.Click += (_, _) => app.ApplyProfile(profile);
            _menu.Items.Add(item);
        }

        _menu.Items.Add(new WinForms.ToolStripSeparator());
        var open = new WinForms.ToolStripMenuItem("Open Swivel");
        open.Font = new Font(open.Font, System.Drawing.FontStyle.Bold);
        open.Click += (_, _) => app.ShowMainWindow();
        _menu.Items.Add(open);

        var startup = new WinForms.ToolStripMenuItem("Start with Windows") { Checked = StartupSetting.IsEnabled };
        startup.Click += (_, _) => app.SetStartWithWindows(!StartupSetting.IsEnabled);
        _menu.Items.Add(startup);

        _menu.Items.Add(new WinForms.ToolStripSeparator());
        var quit = new WinForms.ToolStripMenuItem("Quit");
        quit.Click += (_, _) => app.Quit();
        _menu.Items.Add(quit);
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        // Taskbar switched between light and dark: swap the icon to match.
        if (e.Category == UserPreferenceCategory.General)
            App.Instance.Dispatcher.InvokeAsync(() =>
            {
                // NotifyIcon doesn't own its Icon, so free the old one after the swap.
                var old = _icon.Icon;
                _icon.Icon = LoadIcon();
                old?.Dispose();
            });
    }

    /// <summary>
    /// tray-light.ico is for a light taskbar (dark glyph); tray-dark.ico is for a dark taskbar (light glyph).
    /// Falls back to the app icon, then the generic Windows icon, so a missing file never breaks the app.
    /// </summary>
    private static Icon LoadIcon()
    {
        string name = TaskbarIsLight() ? "tray-light.ico" : "tray-dark.ico";
        using Stream? stream = OpenAsset(name) ?? OpenAsset("swivel.ico");
        return stream is not null
            ? new Icon(stream, WinForms.SystemInformation.SmallIconSize)
            : (Icon)SystemIcons.Application.Clone();
    }

    private static Stream? OpenAsset(string name) =>
        typeof(TrayIcon).Assembly.GetManifestResourceStream("Swivel.Assets." + name);

    private static bool TaskbarIsLight()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("SystemUsesLightTheme") is int v && v == 1;
    }

    public void Dispose()
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        _icon.Visible = false;
        var icon = _icon.Icon;
        _icon.Dispose();
        icon?.Dispose();
        _menu.Dispose();
    }
}
