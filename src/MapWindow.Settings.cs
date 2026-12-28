using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace TarkovOverlay
{
    // The Settings panel under the button in the top left: everything that is not about the map itself
    public partial class MapWindow
    {
        private Button _gunsBtn, _settingsBtn;
        private Border _settingsPanel;
        private readonly List<Action> _settingsRefresh = new List<Action>();

        // "prices", "guns", "mode:<name>", "refresh", "scan", "debug", "sample", "quit": carried out by OverlayWindow
        public event Action<string> AppCommand;

        private void Command(string name)
        {
            Action<string> handler = AppCommand;
            if (handler != null) handler(name);
        }

        private UIElement BuildSettingsPanel()
        {
            StackPanel rows = new StackPanel();
            AddSettingsHeading(rows, "PRICES");
            AddSwitch(rows, "Item prices", "Point at an item to see its price", delegate { return _state.HoverPricesEnabled; }, delegate { Command("prices"); });
            AddSwitch(rows, "Gun prices", "Inspect a gun and hold the mouse still over it: Mechanic's price for the gun and its mods", delegate { return _state.GunPricesEnabled; }, delegate { Command("guns"); });
            AddChoice(rows, "Yellow from, per slot", new string[] { "15k", "20k", "25k", "30k" }, delegate { return _state.HighlightPerSlotThreshold / 1000 + "k"; },
                delegate(string v) { _state.HighlightPerSlotThreshold = int.Parse(v.TrimEnd('k')) * 1000; StateStore.Save(_state); });
            AddChoice(rows, "Popup opacity", new string[] { "96%", "85%", "72%" }, delegate { return Math.Round(_state.Opacity * 100) + "%"; },
                delegate(string v) { _state.Opacity = int.Parse(v.TrimEnd('%')) / 100.0; StateStore.Save(_state); });

            AddSettingsHeading(rows, "GAME");
            AddChoice(rows, "Character", new string[] { "PvP", "Season", "PvE" }, delegate { return _state.GameMode == GameModes.Season ? "Season" : _state.GameMode == "pve" ? "PvE" : "PvP"; },
                delegate(string v) { Command("mode:" + (v == "Season" ? GameModes.Season : v == "PvE" ? "pve" : "regular")); });
            AddSwitch(rows, "Delete raid screenshots", "After they are read. Ones taken in the menus, such as your stash, are kept", delegate { return _state.AutoDeleteScreenshots; }, delegate
            {
                _state.AutoDeleteScreenshots = !_state.AutoDeleteScreenshots;
                StateStore.Save(_state);
                Action<bool> handler = AutoDeleteChanged;
                if (handler != null) handler(_state.AutoDeleteScreenshots);
            });
            AddSwitch(rows, "Remember map buttons", "Start with Tasks, Boss, Mines, UN, Keys and Loot as you left them", delegate { return _state.RememberButtons; }, delegate { SetRememberButtons(!_state.RememberButtons); });

            AddSettingsHeading(rows, "TOOLS");
            WrapPanel tools = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
            AddTool(tools, "Refresh prices", "refresh", "Get the newest prices from tarkov.dev now");
            AddTool(tools, "Scan gun in 3 s", "scan", "If a gun is not recognised by itself: click here, then point at the open Inspect window");
            AddTool(tools, "Sample popup", "sample", "Shows what a price popup looks like, for 3 seconds");
            AddTool(tools, "Debug picture in 3 s", "debug", "Saves what the price checker sees at the mouse, for finding problems");
            AddTool(tools, "Quit overlay", "quit", "Closes the overlay completely");
            rows.Children.Add(tools);

            _settingsPanel = new Border
            {
                Background = BgIslandBrush,
                BorderBrush = BorderStandbyBrush,
                BorderThickness = new Thickness(1.0),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(12, 8, 12, 10),
                Width = 318,
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(12, 46, 0, 12),
                Visibility = Visibility.Collapsed,
                Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 6, Direction = 270, Color = Colors.Black, Opacity = 0.78 },
                Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = rows }
            };
            return _settingsPanel;
        }

        private void AddSettingsHeading(StackPanel rows, string text)
        {
            rows.Children.Add(new TextBlock { Text = text, FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = TextMutedBrush, Margin = new Thickness(0, rows.Children.Count == 0 ? 0 : 10, 0, 2) });
        }

        private DockPanel AddSettingsRow(StackPanel rows, string name, string about, UIElement control)
        {
            DockPanel row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            DockPanel.SetDock(control, Dock.Right);
            row.Children.Add(control);
            StackPanel text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            text.Children.Add(new TextBlock { Text = name, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = TextPrimaryBrush });
            if (about.Length > 0) text.Children.Add(new TextBlock { Text = about, FontSize = 10.5, Foreground = TextSecondaryBrush, TextWrapping = TextWrapping.Wrap });
            row.Children.Add(text);
            rows.Children.Add(row);
            return row;
        }

        private void AddSwitch(StackPanel rows, string name, string about, Func<bool> isOn, Action toggle)
        {
            Button b = CreateFilterButton("Off");
            b.Tag = name;
            b.MinWidth = 38;
            b.VerticalAlignment = VerticalAlignment.Center;
            b.Click += delegate { toggle(); RefreshSettings(); };
            _settingsRefresh.Add(delegate { b.Content = isOn() ? "On" : "Off"; SetPicked(b, isOn()); });
            AddSettingsRow(rows, name, about, b);
        }

        private void AddChoice(StackPanel rows, string name, string[] values, Func<string> current, Action<string> choose)
        {
            StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (string value in values)
            {
                string captured = value;
                Button b = CreateFilterButton(value);
                b.Tag = name + " " + value;
                b.Click += delegate { choose(captured); RefreshSettings(); };
                _settingsRefresh.Add(delegate { SetPicked(b, current() == captured); });
                buttons.Children.Add(b);
            }
            AddSettingsRow(rows, name, "", buttons);
        }

        private void AddTool(Panel tools, string name, string command, string about)
        {
            Button b = CreateFilterButton(name);
            b.Tag = name;
            b.Foreground = command == "quit" ? AppleRedBrush : AppleBlueBrush;
            b.ToolTip = about;
            b.Click += delegate { CloseSettings(); Command(command); };
            tools.Children.Add(b);
        }

        private void ToggleSettings()
        {
            if (_settingsPanel.Visibility == Visibility.Visible)
            {
                CloseSettings();
                return;
            }
            CloseMapPopover();
            RefreshSettings();
            _popoverBackdrop.Visibility = Visibility.Visible;
            _settingsPanel.Visibility = Visibility.Visible;
            AnimateFadeIn(_settingsPanel);
        }

        private void CloseSettings()
        {
            if (_settingsPanel == null || _settingsPanel.Visibility != Visibility.Visible) return;
            _settingsPanel.Visibility = Visibility.Collapsed;
            if (!_isMapPopoverOpen) _popoverBackdrop.Visibility = Visibility.Collapsed;
        }

        // Also after a change that did not come from the panel
        public void RefreshSettings()
        {
            if (_pricesBtn == null) return;
            ShowDot(_pricesBtn, "Prices", _state.HoverPricesEnabled);
            ShowDot(_gunsBtn, "Guns", _state.GunPricesEnabled);
            foreach (Action refresh in _settingsRefresh) refresh();
        }

        private static void ShowDot(Button b, string name, bool on)
        {
            b.Content = (on ? "●" : "○") + " " + name;
            b.Foreground = on ? AppleGreenBrush : TextSecondaryBrush;
        }
    }
}
