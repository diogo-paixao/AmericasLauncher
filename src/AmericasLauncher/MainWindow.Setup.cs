// SPDX-License-Identifier: GPL-2.0-only
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AmericasLauncher.Models;
using AmericasLauncher.Services;

namespace AmericasLauncher;

public partial class MainWindow
{
    // ---- Custom Runners: rename (Launch page, pencil on the card) -----------------------------------------------

    private void ApplyCustomRunnerNames()
    {
        foreach (var p in _profiles.Where(p => p.IsCustom))
            if (_config.CustomRunnerNames.TryGetValue(p.Id, out var name) && !string.IsNullOrWhiteSpace(name))
                p.Name = name;
    }

    private void RenameRunner_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;   // not a click on the card
        if (sender is not Button { Tag: RunnerProfile profile } || !profile.IsCustom) return;
        var name = AskText("Rename runner", "Name for this Custom Runner:", profile.Name);
        if (name == null) return;
        name = name.Trim();
        if (name.Length == 0) return;
        if (name.Length > 40) name = name[..40];
        profile.Name = name;
        _config.CustomRunnerNames[profile.Id] = name;
        _configService.Save(_config);
        UpdateOneClickState();
    }

    /// <summary>A small window in the launcher's colours with one text box. Null when cancelled.</summary>
    private string? AskText(string title, string label, string initial)
    {
        var box = new TextBox
        {
            Text = initial, Background = Hex("#131823"), Foreground = Hex("#F8FAFC"), CaretBrush = Hex("#F8FAFC"),
            BorderBrush = Hex("#2E3A52"), Padding = new Thickness(10, 8, 10, 8), FontSize = 13, MaxLength = 40
        };
        string? result = null;
        var win = NewDialog(title, 420, 190);
        var ok = new Button { Content = "OK", Style = (Style)FindResource("PatriotBlueButton"), Padding = new Thickness(22, 8, 22, 8), IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "Cancel", Style = (Style)FindResource("SecondaryButton"), Padding = new Thickness(18, 8, 18, 8), IsCancel = true };
        ok.Click += (_, _) => { result = box.Text; win.Close(); };
        cancel.Click += (_, _) => win.Close();
        win.Content = DialogLayout(new UIElement[] { Txt(label), box }, ok, cancel);
        win.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        win.ShowDialog();
        return result;
    }

    private static Brush Hex(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;

    private static TextBlock Txt(string text, double size = 13, string color = "#CBD5E1") => new()
    {
        Text = text, FontSize = size, Foreground = Hex(color), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8)
    };

    private Window NewDialog(string title, double width, double height)
    {
        var win = new Window
        {
            Title = title, Owner = this, Width = width, Height = height, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Hex("#191E29"), Foreground = Hex("#F8FAFC"), ShowInTaskbar = false, ResizeMode = ResizeMode.CanResize
        };
        win.Loaded += (_, _) => Localizer.Apply(win);   // the launcher language
        return win;
    }

    private static UIElement DialogLayout(IEnumerable<UIElement> body, params Button[] buttons)
    {
        var grid = new Grid { Margin = new Thickness(20) };
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var stack = new StackPanel();
        foreach (var e in body) stack.Children.Add(e);
        grid.Children.Add(stack);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        foreach (var b in buttons) bar.Children.Add(b);
        Grid.SetRow(bar, 1);
        grid.Children.Add(bar);
        return grid;
    }

    // ---- Home > Quick Play --------------------------------------------------------------------------------------

    // Quick Play for the CNF runners: the setup stores "cnf:original", "cnf:community" or "cnf:amd" as the runner id.
    private static CnfRunner? QuickCnfRunner(string id) => id switch
    {
        "cnf:original" => CnfRunner.Original,
        "cnf:community" => CnfRunner.Community,
        "cnf:amd" => CnfRunner.Amd,
        _ => null
    };

    private static string QuickCnfId(CnfRunner r) => r switch
    {
        CnfRunner.Community => "cnf:community",
        CnfRunner.Amd => "cnf:amd",
        _ => "cnf:original"
    };

    private static string QuickCnfName(CnfRunner r) => CnfDisplayName(r);

    private CnfRunner? OneClickCnf => QuickCnfRunner(_config.OneClickRunnerId);

    /// <summary>The Game Folder and the Game Executable are both chosen in Settings.</summary>
    private bool GameSetupDone => !string.IsNullOrWhiteSpace(_config.GameFolder) && !string.IsNullOrWhiteSpace(_config.GameExe);

    /// <summary>Settings: the label and the Game Folder card turn red while the Game Folder or the Game Executable is missing.</summary>
    private void UpdateGameSetupIndicators()
    {
        if (SettingsNavLabel == null || GameSetupCard == null) return;
        if (GameSetupDone)
        {
            SettingsNavLabel.ClearValue(TextBlock.ForegroundProperty);
            GameSetupCard.BorderBrush = Hex("#2E3A52");
            GameSetupCard.BorderThickness = new Thickness(1);
        }
        else
        {
            SettingsNavLabel.Foreground = Hex("#EF4444");
            GameSetupCard.BorderBrush = Hex("#EF4444");
            GameSetupCard.BorderThickness = new Thickness(2);
        }
    }

    /// <summary>The game picture (xbs_splash.png in the Game Folder): shown above Quick Play once its setup is done.</summary>
    private void UpdateQuickPlayImage()
    {
        if (QuickPlayImage == null) return;
        var setupDone = OneClickProfile != null || OneClickCnf != null;
        string? file = null;
        string hint;
        if (!GameSetupDone)
            hint = "Choose the Game Folder and the Game Executable in Settings. The game picture will show here once Quick Play is set up.";
        else if (!setupDone)
            hint = "The game picture will show here after the Quick Play setup.";
        else
        {
            file = Path.Combine(_config.GameFolder, "xbs_splash.png");
            if (!File.Exists(file)) { file = null; hint = "xbs_splash.png was not found in the Game Folder."; }
            else hint = "";
        }
        if (file != null)
        {
            try
            {
                var bmp = new System.Windows.Media.Imaging.BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;   // the file is not locked
                bmp.UriSource = new Uri(file, UriKind.Absolute);
                bmp.EndInit();
                // The banner shows the picture from 316 px down (of the 1920x1080 original), full width, cut to the
                // banner's shape. Top aligned, so the crop starts exactly at that row.
                const double startRow = 316;
                var top = Math.Min(startRow, Math.Max(0, bmp.PixelHeight - 1));
                QuickPlayImage.Fill = new System.Windows.Media.ImageBrush(bmp)
                {
                    ViewboxUnits = System.Windows.Media.BrushMappingMode.Absolute,
                    Viewbox = new Rect(0, top, bmp.PixelWidth, bmp.PixelHeight - top),
                    Stretch = System.Windows.Media.Stretch.UniformToFill,
                    AlignmentX = System.Windows.Media.AlignmentX.Center,
                    AlignmentY = System.Windows.Media.AlignmentY.Top
                };
                QuickPlayImage.Visibility = Visibility.Visible;
                QuickPlayImageHint.Visibility = Visibility.Collapsed;
                return;
            }
            catch (Exception)
            {
                hint = "xbs_splash.png could not be read.";
            }
        }
        QuickPlayImage.Fill = null;
        QuickPlayImage.Visibility = Visibility.Collapsed;
        QuickPlayImageHint.Text = hint;
        QuickPlayImageHint.Visibility = Visibility.Visible;
    }

    private bool _oneClickUpdateReady;   // the button says "Update" (a check found something)

    private RunnerProfile? OneClickProfile =>
        string.IsNullOrEmpty(_config.OneClickRunnerId) ? null : _profiles.FirstOrDefault(p => p.Id == _config.OneClickRunnerId);

    private void UpdateOneClickState()
    {
        if (OneClickInfoText == null) return;
        var p = OneClickProfile;
        var cnf = OneClickCnf;
        var has = p != null || cnf != null;
        var nvidia = p != null && IsNvidiaProfile(p);
        if (QuickPlayRunnerName != null)
            QuickPlayRunnerName.Text = !has ? "" : cnf is { } rc ? QuickCnfName(rc) : p!.Name;
        OneClickInfoText.Text = has
            ? cnf is { } c
                ? $"Runner: {QuickCnfName(c)}. Check Update, then Play Series S or Series X."
                : $"Runner: {p!.Name}. Check Update, Build, then Play."
            : "Set up once: pick a runner and its settings. After that it is just Check Update, Build and Play.";
        OneClickSetupButton.Visibility = has ? Visibility.Collapsed : Visibility.Visible;
        OneClickCheckButton.Visibility = OneClickPlayButton.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
        OneClickBuildButton.Visibility = has && cnf == null ? Visibility.Visible : Visibility.Collapsed;
        OneClickCheckButton.Content = _oneClickUpdateReady ? "Update" : "Check Update";
        OneClickBuildButton.IsEnabled = has && !nvidia;
        OneClickBuildButton.ToolTip = nvidia ? "Darner has nothing to build: Update downloads darner.exe." : null;
        OneClickChangeButton.IsEnabled = p != null;
        OneClickDeleteButton.IsEnabled = has;
        if (!has) OneClickStatusText.Text = "";
        UpdateQuickPlayImage();
        UpdateGameSetupIndicators();
    }

    private void OneClickGear_Click(object sender, RoutedEventArgs e) => OneClickMenu.IsOpen = !OneClickMenu.IsOpen;

    private void OneClickDelete_Click(object sender, RoutedEventArgs e)
    {
        OneClickMenu.IsOpen = false;
        if (OneClickProfile == null && OneClickCnf == null) return;
        if (LocBox.Show("Delete the Quick Play setup? Installed runners and their settings are kept.", "Delete Setup",
                MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        _config.OneClickRunnerId = "";
        _configService.Save(_config);
        _oneClickUpdateReady = false;
        UpdateOneClickState();
    }

    private void OneClickChange_Click(object sender, RoutedEventArgs e)
    {
        OneClickMenu.IsOpen = false;
        if (OneClickProfile is { } p) ShowRunnerSettingsPopup(p, finishSetup: false);
    }

    /// <summary>New Setup: pick a runner (or CNF, which asks for its version), then its settings in a pop-up; Save finishes the setup.</summary>
    private void OneClickNewSetup_Click(object sender, RoutedEventArgs e)
    {
        OneClickMenu.IsOpen = false;
        if (OneClickProfile != null || OneClickCnf != null)
        {
            if (LocBox.Show("Start a new setup? It replaces the current one.", "New Setup", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK)
                return;
        }

        // CNF is one more entry in the list; choosing it asks which CNF version (PickCnfQuickRunner).
        var items = new List<object> { new CnfListItem() };   // CNF first
        items.AddRange(_profiles.Where(p => !p.IsCustom));   // Custom Runners are not offered in Quick Play
        var list = new ListBox
        {
            ItemsSource = items, DisplayMemberPath = "Name", Background = Hex("#131823"), Foreground = Hex("#F8FAFC"),
            BorderBrush = Hex("#2E3A52"), FontSize = 13, Height = 260, SelectedIndex = 0
        };
        object? picked = null;
        var win = NewDialog("New Setup", 460, 440);
        var next = new Button { Content = "Next", Style = (Style)FindResource("PatriotBlueButton"), Padding = new Thickness(22, 8, 22, 8), IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "Cancel", Style = (Style)FindResource("SecondaryButton"), Padding = new Thickness(18, 8, 18, 8), IsCancel = true };
        next.Click += (_, _) => { picked = list.SelectedItem; if (picked != null) win.Close(); };
        cancel.Click += (_, _) => win.Close();
        list.MouseDoubleClick += (_, _) => { picked = list.SelectedItem; if (picked != null) win.Close(); };
        win.Content = DialogLayout(new UIElement[] { Txt("1. Choose the runner for Quick Play:", 14, "#F8FAFC"), list }, next, cancel);
        win.ShowDialog();
        if (picked is CnfListItem) { PickCnfQuickRunner(); return; }
        if (picked is RunnerProfile profile) ShowRunnerSettingsPopup(profile, finishSetup: true);
    }

    /// <summary>The CNF entry in the New Setup list (its name is shown; the three CNF versions are asked next).</summary>
    public sealed record CnfListItem
    {
        public string Name => "CNF (Larp)";
    }

    /// <summary>New Setup > CNF: which CNF version Quick Play uses. Each choice is a button.</summary>
    private void PickCnfQuickRunner()
    {
        CnfRunner? chosen = null;
        var win = NewDialog("CNF setup", 460, 300);
        Button Choice(string text, CnfRunner r)
        {
            var b = new Button { Content = text, Style = (Style)FindResource("PatriotBlueButton"), Height = 28, Padding = new Thickness(18, 0, 18, 0), Margin = new Thickness(0, 0, 0, 8), FontSize = 14 };
            b.Click += (_, _) => { chosen = r; win.Close(); };
            return b;
        }
        var cancel = new Button { Content = "Cancel", Style = (Style)FindResource("SecondaryButton"), Padding = new Thickness(18, 8, 18, 8), IsCancel = true };
        cancel.Click += (_, _) => win.Close();
        win.Content = DialogLayout(new UIElement[]
        {
            Txt("Which CNF version should Quick Play use?", 14, "#F8FAFC"),
            Choice(CnfDisplayName(CnfRunner.Original), CnfRunner.Original),
            Choice(CnfDisplayName(CnfRunner.Community), CnfRunner.Community),
            Choice(CnfDisplayName(CnfRunner.Amd), CnfRunner.Amd),
        }, cancel);
        win.ShowDialog();
        if (chosen is { } r) StartCnfQuickSetup(r);
    }

    /// <summary>The CNF setup started from Quick Play; it is finished when its configure ends.</summary>
    private CnfRunner? _quickSetupCnf;

    /// <summary>Installs the chosen CNF version (when it is not there yet); its configure then finishes the setup.</summary>
    private void StartCnfQuickSetup(CnfRunner r)
    {
        if (!GameSetupDone)
        {
            LocBox.Show("Choose the Game Folder and the Game Executable in Settings first.", "Quick Play", MessageBoxButton.OK, MessageBoxImage.Information);
            SettingsNavButton.IsChecked = true;
            return;
        }
        OpenCnfSection(r);
        if (CnfFilesPresent)
        {
            FinishQuickSetupCnf(r);   // already installed: nothing to download or configure
            return;
        }
        if (_cnfBusy || _cnfRunning)
        {
            LocBox.Show("Wait until CNF has finished.", "Quick Play", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        _quickSetupCnf = r;
        CnfInstallLast_Click(this, new RoutedEventArgs());
    }

    /// <summary>Called when the CNF configure starts: Original CNF needs its answers from the log, so the user is pointed there.</summary>
    private void QuickSetupCnfConfiguring()
    {
        if (_quickSetupCnf != CnfRunner.Original) return;
        Dispatcher.BeginInvoke(new Action(() =>
            LocBox.Show("Please select the required information from the log.", "Quick Play", MessageBoxButton.OK, MessageBoxImage.Information)));
    }

    /// <summary>Saves the CNF version as the Quick Play runner, says the setup is completed and goes back to Home.</summary>
    private void FinishQuickSetupCnf(CnfRunner r)
    {
        _quickSetupCnf = null;
        _config.OneClickRunnerId = QuickCnfId(r);
        _configService.Save(_config);
        _oneClickUpdateReady = false;
        UpdateOneClickState();
        LocBox.Show("Setup completed.", "Quick Play", MessageBoxButton.OK, MessageBoxImage.Information);
        HomeNavButton.IsChecked = true;
    }

    /// <summary>
    /// Shows the runner's own settings (the same controls as on the Nvidia page, or in Settings) in a pop-up: the controls are
    /// moved into the pop-up and put back when it closes. "Save" saves them, closes the pop-up and, for a new setup, finishes it.
    /// </summary>
    private void ShowRunnerSettingsPopup(RunnerProfile profile, bool finishSetup)
    {
        Expander host;
        string title;
        if (IsNvidiaProfile(profile))
        {
            host = NvSettingsExpander;
            title = "Darner: DLSS settings";
            LoadNvidiaSettings();
        }
        else if (profile.IsCustom)
        {
            host = CustomRunnersExpander;
            title = $"{profile.Name}: Custom Runner settings";
        }
        else
        {
            host = RunnerSettingsExpander;
            title = $"{profile.Name}: Recommended settings & Launch options";
            _launchOptionsTarget = profile;
            LoadLaunchOptionsEditor();
        }

        if (host.Content is not UIElement content) return;
        host.Content = null;

        var scroller = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = content };
        var save = new Button
        {
            Content = finishSetup ? "Save and finish setup" : "Save and close", Style = (Style)FindResource("PatriotBlueButton"),
            Padding = new Thickness(22, 8, 22, 8), Margin = new Thickness(0, 0, 8, 0)
        };
        var cancel = new Button { Content = "Cancel", Style = (Style)FindResource("SecondaryButton"), Padding = new Thickness(18, 8, 18, 8), IsCancel = true };
        var win = NewDialog(title, 940, 760);
        win.MinWidth = 700;
        var grid = new Grid { Margin = new Thickness(20) };
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.Children.Add(scroller);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        bar.Children.Add(save);
        bar.Children.Add(cancel);
        Grid.SetRow(bar, 1);
        grid.Children.Add(bar);
        win.Content = grid;

        var saved = false;
        save.Click += (_, _) =>
        {
            if (!SaveRunnerSettings(profile)) return;
            saved = true;
            win.Close();
        };
        cancel.Click += (_, _) => win.Close();
        win.Closed += (_, _) =>
        {
            scroller.Content = null;   // the controls go back where they were
            host.Content = content;
        };
        win.ShowDialog();

        if (saved && finishSetup)
        {
            _config.OneClickRunnerId = profile.Id;
            _configService.Save(_config);
            _oneClickUpdateReady = false;
            if (!IsNvidiaProfile(profile)) RunnerBox.SelectedItem = _launchProfiles.FirstOrDefault(p => p.Id == profile.Id);
            UpdateOneClickState();
            OneClickStatusText.Text = "Setup saved. Press Check Update.";
        }
    }

    /// <summary>Saves what the pop-up shows; false (pop-up stays open) when something is missing.</summary>
    private bool SaveRunnerSettings(RunnerProfile profile)
    {
        if (IsNvidiaProfile(profile))
        {
            // Locked until the game ran once (it creates the settings file): then there is nothing to save yet.
            if (NvSettingsBody.IsEnabled) NvSaveSettings_Click(this, new RoutedEventArgs());
            return true;
        }
        if (profile.IsCustom)
        {
            var (box, _) = CustomUi(profile.Id);
            if (string.IsNullOrWhiteSpace(box?.Text))
            {
                LocBox.Show("Enter the GitHub URL of this Custom Runner first.", "Custom Runner", MessageBoxButton.OK, MessageBoxImage.Information);
                return false;
            }
            SaveCustomUrl(profile.Id);
            return true;
        }
        FlushLaunchOptionsSave();
        return true;
    }

    // Check Update / Update ------------------------------------------------------------------------------------

    private async void OneClickCheck_Click(object sender, RoutedEventArgs e)
    {
        if (OneClickCnf is { } cr)
        {
            OpenCnfSection(cr);   // the CNF page checks for the update and shows the result there
            CnfCheck_Click(this, new RoutedEventArgs());
            return;
        }
        if (OneClickProfile is not { } p) return;

        if (_oneClickUpdateReady)
        {
            _oneClickUpdateReady = false;
            UpdateOneClickState();
            if (IsNvidiaProfile(p))
            {
                NvidiaNavButton.IsChecked = true;
                NvidiaInstall_Click(this, new RoutedEventArgs());
            }
            else
            {
                RunnerBox.SelectedItem = _launchProfiles.FirstOrDefault(x => x.Id == p.Id);
                LaunchNavButton.IsChecked = true;   // the log is on the Launch page
                if (_config.ReviewBeforeBuild) UpdateSource_Click(this, new RoutedEventArgs());
                else Install_Click(this, new RoutedEventArgs());
            }
            return;
        }

        OneClickCheckButton.IsEnabled = false;
        OneClickStatusText.Text = "Checking...";
        try
        {
            if (IsNvidiaProfile(p))
            {
                if (!NvidiaInstalled) { _oneClickUpdateReady = true; OneClickStatusText.Text = "darner.exe is not downloaded yet. Press Update."; }
                else
                {
                    var latest = (await GetLatestNvidiaAsync()).Tag;
                    if (latest.Length == 0) OneClickStatusText.Text = "Could not read the latest release.";
                    else if (!string.Equals(latest, _config.NvidiaTag, StringComparison.OrdinalIgnoreCase))
                    { _oneClickUpdateReady = true; OneClickStatusText.Text = $"A new release is available ({latest}). Press Update."; }
                    else OneClickStatusText.Text = $"Up to date (release {latest}).";
                }
            }
            else if (IsMissingCustomUrl(p))
            {
                OneClickStatusText.Text = "This Custom Runner has no GitHub URL yet. Use the gear > Change Settings.";
            }
            else
            {
                var st = await _runners.CheckForUpdateAsync(p);
                switch (st)
                {
                    case UpdateStatus.UpToDate: OneClickStatusText.Text = "Up to date."; break;
                    case UpdateStatus.UpdateAvailable: _oneClickUpdateReady = true; OneClickStatusText.Text = "A new release is available. Press Update."; break;
                    case UpdateStatus.NotInstalled: _oneClickUpdateReady = true; OneClickStatusText.Text = "Not installed yet. Press Update to download it, then Build."; break;
                    default: OneClickStatusText.Text = "Could not check (offline or git missing)."; break;
                }
            }
        }
        catch (Exception ex)
        {
            OneClickStatusText.Text = "Could not check: " + ex.Message;
        }
        finally
        {
            OneClickCheckButton.IsEnabled = true;
            UpdateOneClickState();
        }
    }

    private void OneClickBuild_Click(object sender, RoutedEventArgs e)
    {
        if (OneClickProfile is not { } p || IsNvidiaProfile(p)) return;
        RunnerBox.SelectedItem = _launchProfiles.FirstOrDefault(x => x.Id == p.Id);
        LaunchNavButton.IsChecked = true;
        Install_Click(this, new RoutedEventArgs());   // Build with Review Before Build on, else download and build
    }

    private void OneClickPlay_Click(object sender, RoutedEventArgs e)
    {
        if (OneClickCnf != null)
        {
            if (_config.OneClickCnfConsole == "s") { PlayOneClickCnf(true); return; }
            if (_config.OneClickCnfConsole == "x") { PlayOneClickCnf(false); return; }
            OneClickPlayMenu.IsOpen = !OneClickPlayMenu.IsOpen;   // First time: ask Series S / Series X
            return;
        }
        if (OneClickProfile is not { } p) return;
        if (IsNvidiaProfile(p))
        {
            NvidiaNavButton.IsChecked = true;
            NvidiaFramegen_Click(this, new RoutedEventArgs());
            return;
        }
        RunnerBox.SelectedItem = _launchProfiles.FirstOrDefault(x => x.Id == p.Id);
        LaunchNavButton.IsChecked = true;
        Launch_Click(this, new RoutedEventArgs());
    }

    private void OneClickChangeConsole_Click(object sender, RoutedEventArgs e)
    {
        OneClickMenu.IsOpen = false;
        OneClickPlayMenu.IsOpen = true;
    }

    private void OneClickPlayS_Click(object sender, RoutedEventArgs e)
    {
        _config.OneClickCnfConsole = "s";
        _configService.Save(_config);
        PlayOneClickCnf(true);
    }

    private void OneClickPlayX_Click(object sender, RoutedEventArgs e)
    {
        _config.OneClickCnfConsole = "x";
        _configService.Save(_config);
        PlayOneClickCnf(false);
    }

    /// <summary>Starts Series S or Series X of the Quick Play CNF version, on the CNF page so its log is visible.</summary>
    private void PlayOneClickCnf(bool seriesS)
    {
        OneClickPlayMenu.IsOpen = false;
        if (OneClickCnf is not { } r) return;
        OpenCnfSection(r);
        if (seriesS) CnfPlayS_Click(this, new RoutedEventArgs());
        else CnfPlayX_Click(this, new RoutedEventArgs());
    }
}
