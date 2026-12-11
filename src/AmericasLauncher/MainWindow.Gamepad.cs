using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using AmericasLauncher.Services;

namespace AmericasLauncher;

// Controller navigation: D-pad / left stick moves focus, A clicks the focused control,
// B returns focus to the sidebar, LB/RB switch between sidebar pages.
// Paused while the window is inactive, a game is running, or the setting is off.
public partial class MainWindow
{
    private GamepadService? _gamepad;

    private void InitControllerNavigation()
    {
        _gamepad = new GamepadService(() =>
            IsActive && _runningProcess == null && _config.EnableControllerNavigation);
        _gamepad.Navigate += MoveControllerFocus;
        _gamepad.Confirm += ControllerConfirm;
        _gamepad.Back += ControllerBack;
        _gamepad.PreviousTab += () => CycleNavPage(-1);
        _gamepad.NextTab += () => CycleNavPage(1);
        _gamepad.StartPressed += ControllerStart;
        _gamepad.Start();
        Closed += (_, _) => _gamepad?.Dispose();
    }

    // In visual order, top to bottom.
    private IEnumerable<RadioButton> NavButtons() => new[]
    {
        HomeNavButton, ReleaseNotesNavButton, LaunchNavButton, CnfNavButton, NvidiaNavButton, FoxHoundNavButton,
        ReVIctoryNavButton,
    }
    .Concat(CustomNavPanel.Children.OfType<RadioButton>())
    .Concat(new[] { SaveNavButton, ModsNavButton, FoldersNavButton, PortStatusNavButton, SettingsNavButton });

    private void MoveControllerFocus(GamepadService.Nav nav)
    {
        if (Keyboard.FocusedElement is not UIElement focused)
        {
            (NavButtons().FirstOrDefault(b => b.IsChecked == true) ?? HomeNavButton).Focus();
            return;
        }

        // The sidebar is a radio group. WPF's focus traversal skips the other radio buttons of a group, so Up and Down
        // step through the menu items by their position in the list instead.
        if (focused is RadioButton focusedNav && NavButtons().Contains(focusedNav) && nav is GamepadService.Nav.Up or GamepadService.Nav.Down)
        {
            var items = NavButtons().Where(b => b.IsEnabled && b.IsVisible).ToList();
            var index = items.IndexOf(focusedNav);
            if (index < 0) return;
            var target = nav == GamepadService.Nav.Up ? index - 1 : index + 1;
            if (target >= 0 && target < items.Count) items[target].Focus();
            return;
        }

        // Left/Right and the content follow the visual order of the focusable items.
        var direction = nav is GamepadService.Nav.Up or GamepadService.Nav.Left
            ? FocusNavigationDirection.Previous
            : FocusNavigationDirection.Next;
        focused.MoveFocus(new TraversalRequest(direction));
    }

    private void ControllerConfirm()
    {
        if (Keyboard.FocusedElement is not ButtonBase { IsEnabled: true, IsVisible: true } button)
            return;

        // A raw ClickEvent bypasses ButtonBase.OnClick, so toggle state and ICommand execution are skipped.
        // Use the control automation pattern to invoke the same action as a real click.
        var peer = UIElementAutomationPeer.CreatePeerForElement(button);
        if (peer?.GetPattern(PatternInterface.Toggle) is IToggleProvider toggle)
            toggle.Toggle();
        else if (peer?.GetPattern(PatternInterface.Invoke) is IInvokeProvider invoke)
            invoke.Invoke();
        else
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    }

    // Start plays Quick Play, the same as pressing its Play button (only when that button is shown and enabled).
    private void ControllerStart()
    {
        if (OneClickPlayButton is not { IsEnabled: true, IsVisible: true }) return;
        OneClickPlay_Click(OneClickPlayButton, new RoutedEventArgs());
    }

    private void ControllerBack()
    {
        if (Keyboard.FocusedElement is RadioButton focusedNav && NavButtons().Contains(focusedNav)) return;
        (NavButtons().FirstOrDefault(b => b.IsChecked == true) ?? HomeNavButton).Focus();
    }

    private void CycleNavPage(int step)
    {
        var items = NavButtons().Where(b => b.IsEnabled && b.IsVisible).ToList();
        if (items.Count == 0) return;
        var current = items.FindIndex(b => b.IsChecked == true);
        var next = items[(Math.Max(current, 0) + step + items.Count) % items.Count];
        next.IsChecked = true;   // Nav_Checked loads the page
        next.Focus();
    }

    private void ControllerNav_Changed(object sender, RoutedEventArgs e)
    {
        if (_config is null) return;   // the XAML sets IsChecked before the config is loaded
        var enabled = ControllerNavToggle.IsChecked == true;
        if (_config.EnableControllerNavigation == enabled) return;
        _config.EnableControllerNavigation = enabled;
        _configService.Save(_config);
        ApplyControllerNav();
    }

    private void ApplyControllerNav()
    {
        ControllerNavToggle.Content = _config.EnableControllerNavigation
            ? "Controller Navigation: ON"
            : "Controller Navigation: OFF";
    }
}
