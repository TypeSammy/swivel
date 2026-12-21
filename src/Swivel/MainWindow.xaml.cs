using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Swivel;

/// <summary>What one card in the list shows.</summary>
public sealed class ProfileItem(Profile profile, bool isCurrent)
{
    public Profile Profile { get; } = profile;
    public Visibility CurrentVisibility => isCurrent ? Visibility.Visible : Visibility.Collapsed;
    public string HotkeyText => Profile.Hotkey is null ? "" : $"Shortcut: {Profile.Hotkey}";
    public Visibility HotkeyVisibility => Profile.Hotkey is null ? Visibility.Collapsed : Visibility.Visible;
}

public partial class MainWindow : Window
{
    private readonly ObservableCollection<ProfileItem> _items = new();

    public MainWindow()
    {
        InitializeComponent();
        ProfileList.ItemsSource = _items;
    }

    public void Refresh()
    {
        var app = App.Instance;
        var current = app.TryCaptureLayout();
        _items.Clear();
        foreach (var p in app.Store.Profiles)
            _items.Add(new ProfileItem(p, current is not null && DisplayConfig.Matches(p, current)));
        EmptyState.Visibility = _items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    public void ShowStatus(string? message, bool isError = true)
    {
        if (string.IsNullOrEmpty(message))
        {
            StatusBar.Visibility = Visibility.Collapsed;
            return;
        }
        StatusText.Text = message;
        StatusBar.SetResourceReference(Border.BackgroundProperty,
            isError ? "SystemFillColorCriticalBackgroundBrush" : "SystemFillColorSuccessBackgroundBrush");
        StatusBar.SetResourceReference(Border.BorderBrushProperty, "CardStrokeColorDefaultBrush");
        StatusBar.Visibility = Visibility.Visible;
    }

    private static ProfileItem? ItemOf(object sender) => (sender as FrameworkElement)?.DataContext as ProfileItem;

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { } item) App.Instance.ApplyProfile(item.Profile);
    }

    private void More_Click(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is not { } item) return;
        var profile = item.Profile;
        // The "…" button uses the icon font; set the window's text font so the menu doesn't inherit it and show boxes.
        var menu = new ContextMenu { PlacementTarget = (UIElement)sender, Placement = PlacementMode.Bottom, FontFamily = FontFamily };

        menu.Items.Add(Item("Rename…", () =>
        {
            var others = App.Instance.Store.Profiles.Where(p => p != profile).Select(p => p.Name).ToList();
            var dialog = new NameDialog("Rename layout", "Rename", profile.Name, others, allowReplace: false) { Owner = this };
            if (dialog.ShowDialog() == true) App.Instance.Rename(profile, dialog.ChosenName);
        }));
        menu.Items.Add(Item(profile.Hotkey is null ? "Set shortcut…" : "Change shortcut…", () =>
        {
            var dialog = new HotkeyDialog(profile.Name) { Owner = this };
            if (dialog.ShowDialog() == true) App.Instance.SetHotkey(profile, dialog.Hotkey);
        }));
        if (profile.Hotkey is not null)
            menu.Items.Add(Item("Remove shortcut", () => App.Instance.SetHotkey(profile, null)));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Delete", () =>
        {
            var answer = MessageBox.Show(this, $"Delete \"{profile.Name}\"? This doesn't change your screens.",
                "Delete layout", MessageBoxButton.OKCancel, MessageBoxImage.None, MessageBoxResult.Cancel);
            if (answer == MessageBoxResult.OK) App.Instance.Delete(profile);
        }));

        menu.IsOpen = true;
    }

    private static MenuItem Item(string header, System.Action onClick)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => onClick();
        return item;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var names = App.Instance.Store.Profiles.Select(p => p.Name).ToList();
        var dialog = new NameDialog("Save current layout", "Save", "", names, allowReplace: true) { Owner = this };
        if (dialog.ShowDialog() == true) App.Instance.SaveCurrentLayout(dialog.ChosenName);
    }

    private void OpenSettings_Click(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo("ms-settings:display") { UseShellExecute = true });

    private void DismissStatus_Click(object sender, RoutedEventArgs e) => ShowStatus(null);

    protected override void OnClosing(CancelEventArgs e)
    {
        // Closing hides to the tray. Quit from the tray menu to exit.
        if (!App.Instance.IsQuitting)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnClosing(e);
    }
}
