// SPDX-License-Identifier: GPL-2.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using AmericasLauncher.Models;
using AmericasLauncher.Services;

namespace AmericasLauncher;

/// <summary>
/// The user's own sidebar items (Settings > Sidebar Entries). Each opens the Launch page with its runner
/// selected. An entry with a pinned version gets its own card and its own source folder, so versions of one
/// runner stay installed side by side; settings (console, GPU, resolution, launch options) stay per runner.
/// </summary>
public partial class MainWindow
{
    /// <summary>The card of each shown entry (the runner itself, or its pinned copy).</summary>
    private readonly Dictionary<RadioButton, RunnerProfile> _sidebarTargets = new();

    private bool SidebarEntrySelected => _sidebarTargets.Keys.Any(b => b.IsChecked == true);

    /// <summary>Runners an entry can point at: Darner has its own page, so it is not offered.</summary>
    private IEnumerable<RunnerProfile> SidebarRunners() => _profiles.Where(p => !IsNvidiaProfile(p));

    /// <summary>Rebuilds the sidebar items and the pinned runner cards from the saved entries.</summary>
    private void RebuildSidebarEntries()
    {
        var selectedKey = Selected?.Key;
        CustomNavPanel.Children.Clear();
        _sidebarTargets.Clear();

        var pinned = new List<RunnerProfile>();
        foreach (var entry in _config.SidebarEntries)
        {
            var runner = SidebarRunners().FirstOrDefault(p => p.Id == entry.RunnerId);
            if (runner == null || string.IsNullOrWhiteSpace(entry.Label)) continue;

            var target = runner;
            // Leila is a prebuilt download with no source to check out, so a version means nothing for it.
            if (entry.Version.Length > 0 && SidebarEntry.IsValidVersion(entry.Version) && !IsLeila(runner))
            {
                var variant = runner.Pinned(entry.Version, $"{entry.Label} ({entry.Version})");
                target = pinned.FirstOrDefault(p => p.Key == variant.Key) ?? variant;
                if (ReferenceEquals(target, variant))
                {
                    variant.HealthState = _runners.IsInstalled(variant)
                        ? RunnerHealthState.UpToDate
                        : RunnerHealthState.NotInstalled;
                    pinned.Add(variant);
                }
            }

            var button = new RadioButton
            {
                GroupName = "Nav",
                Style = (Style)FindResource("NavRadioStyle"),
                Margin = new Thickness(8, 0, 0, 0),
                Height = 30,
                FontSize = 13,
                Content = NavContent(entry.Label),
            };
            button.Checked += SidebarEntry_Checked;
            _sidebarTargets[button] = target;
            CustomNavPanel.Children.Add(button);
        }

        _launchProfiles.RemoveAll(p => p.Variant != null);
        _launchProfiles.AddRange(pinned);
        RunnerBox.Items.Refresh();
        RunnerBox.SelectedItem = _launchProfiles.FirstOrDefault(p => p.Key == selectedKey)
                                 ?? _launchProfiles.FirstOrDefault();
    }

    private StackPanel NavContent(string label)
    {
        var tree = new TextBlock
        {
            Text = "└──",
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
            FontFamily = new FontFamily("Consolas"),
        };
        tree.SetResourceReference(TextBlock.ForegroundProperty, "Text.Tertiary");
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(tree);
        panel.Children.Add(new TextBlock
        {
            Text = label,
            MaxWidth = 130,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return panel;
    }

    private void SidebarEntry_Checked(object sender, RoutedEventArgs e)
    {
        // The runner list is locked while a runner is installing or running; then only the page is shown.
        if (sender is RadioButton button && RunnerBox.IsEnabled && _sidebarTargets.TryGetValue(button, out var target))
            RunnerBox.SelectedItem = target;
        Nav_Checked(sender, e);
    }

    /// <summary>Settings > Sidebar Entries: one row per saved entry. Changes save as they are made.</summary>
    private void LoadSidebarEditor()
    {
        SidebarEntryRows.Children.Clear();
        var runners = SidebarRunners().ToList();
        foreach (var entry in _config.SidebarEntries.ToList())
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var label = SidebarTextBox(entry.Label, "Label shown in the sidebar");
            label.LostFocus += (_, _) => SaveSidebarValue(entry.Label, label.Text.Trim(), v => entry.Label = v);

            var runner = new ComboBox
            {
                Style = (Style)FindResource("ModernComboBox"),
                ItemsSource = runners,
                DisplayMemberPath = nameof(RunnerProfile.Name),
                SelectedItem = runners.FirstOrDefault(p => p.Id == entry.RunnerId),
                Margin = new Thickness(0, 0, 8, 0),
                ToolTip = "Runner",
            };
            runner.SelectionChanged += (_, _) =>
            {
                if (runner.SelectedItem is RunnerProfile p) SaveSidebarValue(entry.RunnerId, p.Id, v => entry.RunnerId = v);
            };

            var version = SidebarTextBox(entry.Version, "Version: a git tag or branch. Empty = latest.");
            version.LostFocus += (_, _) =>
            {
                var text = version.Text.Trim();
                if (text.Length > 0 && !SidebarEntry.IsValidVersion(text))
                {
                    LocBox.Show("A version is a git tag or branch name, such as v1.2.0 or main.", "Sidebar entry",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    version.Text = entry.Version;
                    return;
                }
                SaveSidebarValue(entry.Version, text, v => entry.Version = v);
            };

            var remove = new Button { Content = "✕", Padding = new Thickness(10, 4, 10, 4), ToolTip = "Remove entry" };
            remove.Click += (_, _) =>
            {
                _config.SidebarEntries.Remove(entry);
                _configService.Save(_config);
                RebuildSidebarEntries();
                LoadSidebarEditor();
            };

            Grid.SetColumn(runner, 1);
            Grid.SetColumn(version, 2);
            Grid.SetColumn(remove, 3);
            row.Children.Add(label);
            row.Children.Add(runner);
            row.Children.Add(version);
            row.Children.Add(remove);
            SidebarEntryRows.Children.Add(row);
        }
    }

    private TextBox SidebarTextBox(string text, string tip) => new()
    {
        Style = (Style)FindResource("ModernTextBox"),
        Text = text,
        ToolTip = tip,
        Margin = new Thickness(0, 0, 8, 0),
        FlowDirection = FlowDirection.LeftToRight,
    };

    private void SaveSidebarValue(string before, string after, Action<string> set)
    {
        if (before == after) return;
        set(after);
        _configService.Save(_config);
        RebuildSidebarEntries();
    }

    private void AddSidebarEntry_Click(object sender, RoutedEventArgs e)
    {
        var runner = SidebarRunners().FirstOrDefault(p => p.Id == Selected?.Id) ?? SidebarRunners().First();
        _config.SidebarEntries.Add(new SidebarEntry { Label = runner.Name, RunnerId = runner.Id });
        _configService.Save(_config);
        RebuildSidebarEntries();
        LoadSidebarEditor();
    }
}
