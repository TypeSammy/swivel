using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Swivel;

/// <summary>Asks for a layout name. No extra "are you sure": if the name exists, the button says Replace.</summary>
public partial class NameDialog : Window
{
    private readonly IReadOnlyCollection<string> _existing;
    private readonly bool _allowReplace;
    private readonly string _okText;

    public string ChosenName => NameBox.Text.Trim();

    public NameDialog(string title, string okText, string initial, IReadOnlyCollection<string> existing, bool allowReplace)
    {
        InitializeComponent();
        Title = title;
        _okText = okText;
        _existing = existing;
        _allowReplace = allowReplace;
        NameBox.Text = initial;
        Update();
        Loaded += (_, _) => { NameBox.Focus(); NameBox.SelectAll(); };
    }

    private void NameBox_TextChanged(object sender, TextChangedEventArgs e) => Update();

    private void Update()
    {
        if (OkButton is null) return; // during InitializeComponent
        bool taken = _existing.Any(n => string.Equals(n, ChosenName, StringComparison.CurrentCultureIgnoreCase));
        OkButton.Content = taken && _allowReplace ? "Replace" : _okText;
        OkButton.IsEnabled = ChosenName.Length > 0 && (!taken || _allowReplace);
        Hint.Text = !taken ? "" : _allowReplace
            ? "A layout with this name exists. It will be replaced with your current screens; its shortcut is kept."
            : "Another layout already has this name.";
        Hint.Visibility = taken ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
