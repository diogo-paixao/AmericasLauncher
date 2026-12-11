// SPDX-License-Identifier: GPL-2.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using AmericasLauncher.Models;
using AmericasLauncher.Services;

namespace AmericasLauncher;

/// <summary>
/// The sidebar items under Launch (Settings > Sidebar Entries). An entry opens either a built-in page
/// (Larp-CNF, Darner, FoxHound, ReVIctory) or a single view of one runner: the Launch page without the other
/// runners. An entry with a pinned version gets its own card and source folder, so versions of one runner stay
/// installed side by side; settings (console, GPU, resolution, launch options) stay per runner.
/// </summary>
public partial class MainWindow
{
    /// <summary>The runner of each shown entry (the runner itself, or its pinned copy) and the entry's label.</summary>
    private readonly Dictionary<RadioButton, (RunnerProfile Runner, string Label)> _sidebarTargets = new();

    private bool SidebarEntrySelected => _sidebarTargets.Keys.Any(b => b.IsChecked == true);

    private sealed record SidebarTarget(string Id, string Name)
    {
        public override string ToString() => Name;   // the ComboBox template shows this
    }

    private string? _lastLaunchKey;

    /// <summary>The built-in pages an entry can open, by id, with their sidebar buttons.</summary>
    private Dictionary<string, RadioButton> PageButtons() => new()
    {
        ["cnf"] = CnfNavButton,
        ["nvidia"] = NvidiaNavButton,
        ["foxhound"] = FoxHoundNavButton,
        ["revictory"] = ReVIctoryNavButton,
    };

    /// <summary>Runners that are shown on a page with a runner list; Darner's page has none.</summary>
    private IEnumerable<RunnerProfile> SidebarRunners() => _profiles.Where(p => !IsNvidiaProfile(p));

    private IEnumerable<SidebarTarget> SidebarTargets() => new SidebarTarget[]
    {
        new("cnf", "Larp-CNF"), new("nvidia", "Darner"), new("foxhound", "FoxHound"), new("revictory", "ReVIctory"),
    }
    .Concat(SidebarRunners().Select(p => new SidebarTarget(p.Id, p.Name)));

    /// <summary>
    /// The Launch page lists every runner; an entry's page shows only its own, under a header. While a runner
    /// is installing or running the list is locked, so the view is left as it is.
    /// </summary>
    private void ApplyRunnerPage((RunnerProfile Runner, string Label)? page)
    {
        if (!RunnerBox.IsEnabled) return;
        var single = page != null;
        if (RunnerPageHeader.Visibility != Visibility.Visible && Selected is { } current) _lastLaunchKey = current.Key;

        RunnerBox.Items.Filter = single ? o => ((RunnerProfile)o).Key == page!.Value.Runner.Key : null;
        RunnerBox.SelectedItem = single
            ? page!.Value.Runner
            : _launchProfiles.FirstOrDefault(p => p.Key == _lastLaunchKey) ?? _launchProfiles.FirstOrDefault();

        RunnerPageTitle.Text = page?.Label ?? "";
        RunnerPageDescription.Text = page?.Runner.Notes ?? "";
        RunnerPageHeader.Visibility = single ? Visibility.Visible : Visibility.Collapsed;
        RunnerBox.Visibility = single ? Visibility.Collapsed : Visibility.Visible;
        RunnerCardsRow.Height = single ? new GridLength(0) : new GridLength(300);
        // Without the cards, the status panel sits beside the header and the notes.
        Grid.SetRow(RunnerStatusPanel, single ? 0 : 1);
        Grid.SetRowSpan(RunnerStatusPanel, single ? 3 : 1);
    }

    /// <summary>Rebuilds the sidebar items and the pinned runner cards from the saved entries.</summary>
    private void RebuildSidebarEntries()
    {
        ApplyRunnerPage(null);
        var selectedKey = Selected?.Key;
        CustomNavPanel.Children.Clear();
        _sidebarTargets.Clear();
        var pages = PageButtons();

        var pinned = new List<RunnerProfile>();
        foreach (var entry in _config.SidebarEntries)
        {
            if (string.IsNullOrWhiteSpace(entry.Label)) continue;

            // The built-in button of a page: the first entry for it, without a version.
            if (pages.TryGetValue(entry.RunnerId, out var page))
            {
                if (!CustomNavPanel.Children.Contains(page))
                {
                    page.Content = NavContent(entry.Label);
                    page.Visibility = Visibility.Visible;
                    CustomNavPanel.Children.Add(page);
                }
                else
                {
                    var link = NavButton(entry.Label);
                    link.Checked += (_, _) => page.IsChecked = true;
                    CustomNavPanel.Children.Add(link);
                }
                continue;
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
            _sidebarTargets[button] = (target, entry.Label);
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
        RunnerBox.SelectedItem = _launchProfiles.FirstOrDefault(p => p.Key == selectedKey)
                                 ?? _launchProfiles.FirstOrDefault();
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
        if (sender is RadioButton button && _sidebarTargets.TryGetValue(button, out var page)) ApplyRunnerPage(page);
        Nav_Checked(sender, e);
    }

    /// <summary>Settings > Sidebar Entries: one row per saved entry. Changes save as they are made.</summary>
    private void LoadSidebarEditor()
    {
        SidebarEntryRows.Children.Clear();
        var targets = SidebarTargets().ToList();
        foreach (var entry in _config.SidebarEntries.ToList())
        {
            var row = new Grid();
            // Holds the line that shows where a dragged entry will land; transparent until then, so nothing moves.
            // The background is transparent, not null, so the gaps between the boxes take a drop too.
            var slot = new Border
            {
                Child = row,
                AllowDrop = true,
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0, 2, 0, 2),
                Padding = new Thickness(0, 2, 0, 2),
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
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
            version.IsEnabled = !PageButtons().ContainsKey(entry.RunnerId);

            var remove = new Button { Content = "✕", Padding = new Thickness(10, 4, 10, 4), ToolTip = "Remove entry" };
            remove.Click += (_, _) =>
            {
                _config.SidebarEntries.Remove(entry);
                _configService.Save(_config);
                RebuildSidebarEntries();
                LoadSidebarEditor();
            };

            var handle = DragHandle(entry);
            EnableDrop(slot, entry);

            Grid.SetColumn(label, 1);
            Grid.SetColumn(runner, 2);
            Grid.SetColumn(version, 3);
            Grid.SetColumn(remove, 4);
            row.Children.Add(handle);
            row.Children.Add(label);
            row.Children.Add(runner);
            row.Children.Add(version);
            row.Children.Add(remove);
            SidebarEntryRows.Children.Add(slot);
        }
    }

    // WPF has no grab cursors of its own.
    private static readonly Cursor GrabCursor = LoadCursor("grab.cur"), GrabbingCursor = LoadCursor("grabbing.cur");

    private static Cursor LoadCursor(string file) =>
        new(Application.GetResourceStream(new Uri("pack://application:,,,/assets/" + file)).Stream);

    /// <summary>The dots on the left of a row: drag them onto another row to move the entry there.</summary>
    private TextBlock DragHandle(SidebarEntry entry)
    {
        var handle = new TextBlock
        {
            Text = "⠿",
            FontFamily = new FontFamily("Segoe UI Symbol"),
            FontSize = 18,
            Padding = new Thickness(2, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Background = Brushes.Transparent,
            Cursor = GrabCursor,
            ToolTip = "Drag to reorder",
        };
        handle.SetResourceReference(TextBlock.ForegroundProperty, "Text.Tertiary");
        // While dragging, Windows asks for the cursor here instead of using the one above.
        handle.GiveFeedback += (_, e) =>
        {
            e.UseDefaultCursors = false;
            Mouse.SetCursor(GrabbingCursor);
            e.Handled = true;
        };
        handle.MouseMove += (_, e) =>
        {
            if (e.LeftButton == MouseButtonState.Pressed)
                DragDrop.DoDragDrop(handle, new DataObject(typeof(SidebarEntry), entry), DragDropEffects.Move);
        };
        return handle;
    }

    // The Preview events, because the text boxes in the row would otherwise take the drag for themselves.
    private void EnableDrop(Border slot, SidebarEntry target)
    {
        static bool Below(Border slot, DragEventArgs e) => e.GetPosition(slot).Y > slot.ActualHeight / 2;

        void Clear()
        {
            slot.BorderBrush = Brushes.Transparent;
            slot.BorderThickness = new Thickness(0, 2, 0, 2);
            slot.Padding = new Thickness(0, 2, 0, 2);
        }

        slot.PreviewDragOver += (_, e) =>
        {
            if (!e.Data.GetDataPresent(typeof(SidebarEntry))) return;
            e.Handled = true;
            Clear();
            e.Effects = e.Data.GetData(typeof(SidebarEntry)) == target ? DragDropEffects.None : DragDropEffects.Move;
            if (e.Effects == DragDropEffects.None) return;
            // A line above or below the row, whichever half the pointer is on.
            slot.BorderBrush = Hex("#38BDF8");
            slot.BorderThickness = Below(slot, e) ? new Thickness(0, 0, 0, 2) : new Thickness(0, 2, 0, 0);
            slot.Padding = Below(slot, e) ? new Thickness(0, 4, 0, 2) : new Thickness(0, 2, 0, 4);
        };
        slot.PreviewDragLeave += (_, _) => Clear();
        slot.PreviewDrop += (_, e) =>
        {
            if (e.Data.GetData(typeof(SidebarEntry)) is not SidebarEntry moved) return;
            e.Handled = true;
            Clear();
            if (moved == target || !_config.SidebarEntries.Remove(moved)) return;
            var to = _config.SidebarEntries.IndexOf(target) + (Below(slot, e) ? 1 : 0);
            _config.SidebarEntries.Insert(to, moved);
            _configService.Save(_config);
            RebuildSidebarEntries();
            LoadSidebarEditor();
        };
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
