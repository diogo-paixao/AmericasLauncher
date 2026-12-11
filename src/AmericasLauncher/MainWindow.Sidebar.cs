// SPDX-License-Identifier: GPL-2.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using AmericasLauncher.Models;
using AmericasLauncher.Services;

namespace AmericasLauncher;

/// <summary>
/// The sidebar items under Launch (Settings > Sidebar Entries). An entry opens either a page of its own
/// (Larp-CNF, Darner, FoxHound, ReVIctory, Vodka) or the Launch page with its runner selected. An entry with a
/// pinned version gets its own card and source folder, so versions of one runner stay installed side by side;
/// settings (console, GPU, resolution, launch options) stay per runner.
/// </summary>
public partial class MainWindow
{
    /// <summary>The card of each shown entry (the runner itself, or its pinned copy).</summary>
    private readonly Dictionary<RadioButton, RunnerProfile> _sidebarTargets = new();

    private bool SidebarEntrySelected => _sidebarTargets.Keys.Any(b => b.IsChecked == true);

    private sealed record SidebarTarget(string Id, string Name)
    {
        public override string ToString() => Name;   // the ComboBox template shows this
    }

    private string? _lastLaunchKey;
    private bool _vodkaPage;

    /// <summary>The built-in pages an entry can open, by id, with their sidebar buttons.</summary>
    private Dictionary<string, RadioButton> PageButtons() => new()
    {
        ["cnf"] = CnfNavButton,
        ["nvidia"] = NvidiaNavButton,
        ["foxhound"] = FoxHoundNavButton,
        ["revictory"] = ReVIctoryNavButton,
        ["vodka"] = VodkaNavButton,
    };

    /// <summary>Runners that are shown on a page with a runner list; Darner's page has none.</summary>
    private IEnumerable<RunnerProfile> SidebarRunners() => _profiles.Where(p => !IsNvidiaProfile(p));

    private IEnumerable<SidebarTarget> SidebarTargets() => new SidebarTarget[]
    {
        new("cnf", "Larp-CNF"), new("nvidia", "Darner"), new("foxhound", "FoxHound"), new("revictory", "ReVIctory"),
    }
    .Concat(SidebarRunners().Select(p => new SidebarTarget(p.Id, p.Name)));

    private bool OnVodkaPage => VodkaNavButton.IsChecked == true
        || _sidebarTargets.Any(t => t.Key.IsChecked == true && IsVodka(t.Value));

    /// <summary>
    /// Launch and Vodka share one view. This shows only that page's runners and its header. While a runner is
    /// installing or running the list is locked, so it is left as it is.
    /// </summary>
    private void ApplyRunnerPage(bool vodka)
    {
        if (!RunnerBox.IsEnabled) return;
        if (vodka != _vodkaPage && Selected is { } leaving && !IsVodka(leaving)) _lastLaunchKey = leaving.Key;
        _vodkaPage = vodka;
        RunnerBox.Items.Filter = o => IsVodka((RunnerProfile)o) == vodka;
        VodkaPageHeader.Visibility = vodka ? Visibility.Visible : Visibility.Collapsed;
        RunnerCardsRow.Height = vodka ? GridLength.Auto : new GridLength(300);
        RunnerBox.VerticalAlignment = vodka ? VerticalAlignment.Top : VerticalAlignment.Stretch;   // keep card height
        if (Selected == null) SelectRunner(_lastLaunchKey);
    }

    private void SelectRunner(string? key)
    {
        var shown = RunnerBox.Items.Cast<RunnerProfile>().ToList();
        RunnerBox.SelectedItem = shown.FirstOrDefault(p => p.Key == key) ?? shown.FirstOrDefault();
    }

    /// <summary>Goes to the page that lists this runner and selects it.</summary>
    private void OpenRunnerPage(RunnerProfile profile)
    {
        (IsVodka(profile) ? VodkaNavButton : LaunchNavButton).IsChecked = true;
        ApplyRunnerPage(IsVodka(profile));
        RunnerBox.SelectedItem = _launchProfiles.FirstOrDefault(p => p.Id == profile.Id && p.Variant == null);
    }

    private void VodkaNav_Checked(object sender, RoutedEventArgs e)
    {
        Nav_Checked(sender, e);
        if (RunnerBox.IsEnabled) SelectRunner("vodka");
    }

    /// <summary>Rebuilds the sidebar items and the pinned runner cards from the saved entries.</summary>
    private void RebuildSidebarEntries()
    {
        var selectedKey = Selected?.Key;
        CustomNavPanel.Children.Clear();
        _sidebarTargets.Clear();
        var pages = PageButtons();

        var pinned = new List<RunnerProfile>();
        foreach (var entry in _config.SidebarEntries)
        {
            if (string.IsNullOrWhiteSpace(entry.Label)) continue;

            // The built-in button of a page: the first entry for it, without a version.
            if (pages.TryGetValue(entry.RunnerId, out var page) && (entry.RunnerId != "vodka" || entry.Version.Length == 0))
            {
                if (!CustomNavPanel.Children.Contains(page))
                {
                    page.Content = NavContent(entry.Label);
                    page.Visibility = Visibility.Visible;
                    CustomNavPanel.Children.Add(page);
                    continue;
                }
                if (entry.RunnerId != "vodka")
                {
                    var link = NavButton(entry.Label);
                    link.Checked += (_, _) => page.IsChecked = true;
                    CustomNavPanel.Children.Add(link);
                    continue;
                }
            }

            var runner = SidebarRunners().FirstOrDefault(p => p.Id == entry.RunnerId);
            if (runner == null) continue;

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

            var button = NavButton(entry.Label);
            button.Checked += SidebarEntry_Checked;
            _sidebarTargets[button] = target;
            CustomNavPanel.Children.Add(button);
        }

        // Page buttons without an entry stay in the panel, hidden, so other code can still open their page.
        foreach (var page in pages.Values.Where(b => !CustomNavPanel.Children.Contains(b)))
        {
            page.Visibility = Visibility.Collapsed;
            CustomNavPanel.Children.Add(page);
        }

        _launchProfiles.RemoveAll(p => p.Variant != null);
        _launchProfiles.AddRange(pinned);
        RunnerBox.Items.Refresh();
        SelectRunner(selectedKey);
    }

    private RadioButton NavButton(string label) => new()
    {
        GroupName = "Nav",
        Style = (Style)FindResource("NavRadioStyle"),
        Margin = new Thickness(8, 0, 0, 0),
        Height = 30,
        FontSize = 13,
        Content = NavContent(label),
    };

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
        {
            ApplyRunnerPage(IsVodka(target));
            RunnerBox.SelectedItem = target;
        }
        Nav_Checked(sender, e);
    }

    /// <summary>Settings > Sidebar Entries: one row per saved entry. Changes save as they are made.</summary>
    private void LoadSidebarEditor()
    {
        SidebarEntryRows.Children.Clear();
        var targets = SidebarTargets().ToList();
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
                ItemsSource = targets,
                DisplayMemberPath = nameof(SidebarTarget.Name),
                SelectedItem = targets.FirstOrDefault(t => t.Id == entry.RunnerId),
                Margin = new Thickness(0, 0, 8, 0),
                ToolTip = "Page or runner",
            };
            runner.SelectionChanged += (_, _) =>
            {
                if (runner.SelectedItem is not SidebarTarget t || t.Id == entry.RunnerId) return;
                SaveSidebarValue(entry.RunnerId, t.Id, v => entry.RunnerId = v);
                LoadSidebarEditor();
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

            // Only runners built from source have versions.
            version.IsEnabled = entry.RunnerId == "vodka" || !PageButtons().ContainsKey(entry.RunnerId);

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
