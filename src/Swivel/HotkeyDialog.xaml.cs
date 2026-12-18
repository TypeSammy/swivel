using System.Windows;
using System.Windows.Input;

namespace Swivel;

/// <summary>Records one key combination while this dialog has focus. Nothing is captured outside it.</summary>
public partial class HotkeyDialog : Window
{
    public Hotkey? Hotkey { get; private set; }

    public HotkeyDialog(string profileName)
    {
        InitializeComponent();
        Prompt.Text = $"Press the shortcut for \"{profileName}\".";
        Loaded += (_, _) => KeyBox.Focus();
    }

    private void KeyBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin
            or Key.Tab or Key.Escape or Key.Enter)
        {
            // Let Escape/Enter still close the dialog.
            if (key is Key.Escape or Key.Enter) e.Handled = false;
            return;
        }

        var mods = Keyboard.Modifiers;
        uint flags = 0;
        if (mods.HasFlag(ModifierKeys.Control)) flags |= Native.MOD_CONTROL;
        if (mods.HasFlag(ModifierKeys.Alt)) flags |= Native.MOD_ALT;
        if (mods.HasFlag(ModifierKeys.Shift)) flags |= Native.MOD_SHIFT;
        if (mods.HasFlag(ModifierKeys.Windows)) flags |= Native.MOD_WIN;

        var candidate = new Hotkey(flags, (uint)KeyInterop.VirtualKeyFromKey(key));
        bool allowed = HotkeyText.IsAllowed(candidate);
        KeyBox.Text = candidate.ToString();
        Hotkey = allowed ? candidate : null;
        OkButton.IsEnabled = allowed;
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
