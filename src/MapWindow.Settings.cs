using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
            AddScreenshotKey(rows, "Screenshot key");
            AddMapKey(rows);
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
            Button guide = CreateFilterButton("Getting started");
            guide.Tag = "Getting started";
            guide.Foreground = AppleBlueBrush;
            guide.ToolTip = "The steps to set the overlay up";
            guide.Click += delegate { CloseSettings(); ShowWelcome(); };
            tools.Children.Add(guide);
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

        // ---------- The screenshot key ----------

        private bool _waitingForKey;
        private string _keyMessage;
        private bool _keyMessageIsError;

        private void AddScreenshotKey(StackPanel rows, string name)
        {
            Button b = CreateFilterButton("Change");
            b.Tag = "Screenshot key";
            b.VerticalAlignment = VerticalAlignment.Center;
            b.Click += delegate
            {
                if (_waitingForKey) StopWaitingForKey(null, false);
                else
                {
                    if (_waitingForMapKey) StopWaitingForMapKey(null, false);
                    StartWaitingForKey();
                }
            };
            DockPanel row = AddSettingsRow(rows, name, " ", b);
            TextBlock about = (TextBlock)((StackPanel)row.Children[1]).Children[1];
            _settingsRefresh.Add(delegate
            {
                b.Content = _waitingForKey ? "Cancel" : "Change";
                SetPicked(b, true);
                about.Text = _waitingForKey ? "Press the new key now: F1 to F12, Insert, Pause, Scroll Lock or a numpad digit" : _keyMessage ?? AboutScreenshotKey(ScreenshotKey.Current());
                about.Foreground = _waitingForKey ? AppleYellowBrush : _keyMessage == null ? TextSecondaryBrush : _keyMessageIsError ? AppleRedBrush : AppleGreenBrush;
            });
        }

        private static string AboutScreenshotKey(string key)
        {
            if (key == null) return "Tarkov's settings were not found. In Tarkov: Settings > Controls > Take screenshot";
            if (key == "") return "Tarkov has no screenshot key yet, and the map needs one";
            string label = ScreenshotKey.Label(key);
            if (label == "PrintScreen") return "Now PrintScreen. Windows 11 often takes that key for itself, so pick another one";
            if (label == "End") return "Now End, which also scrolls your stash to the bottom. Another key is better";
            return "Now " + label + ". Press it in a raid to see where you are";
        }

        private void StartWaitingForKey()
        {
            _keyMessage = null;
            if (ScreenshotKey.IsGameRunning())
            {
                StopWaitingForKey("Close Tarkov first, then change the key here. Or change it in Tarkov: Settings > Controls > Take screenshot", true);
                return;
            }
            _waitingForKey = true;
            Activate(); // The key has to reach this window
            Focus();
            PreviewKeyDown -= OnNewScreenshotKey;
            PreviewKeyDown += OnNewScreenshotKey;
            RefreshSettings();
        }

        private void StopWaitingForKey(string message, bool isError)
        {
            _waitingForKey = false;
            PreviewKeyDown -= OnNewScreenshotKey;
            _keyMessage = message;
            _keyMessageIsError = isError;
            RefreshSettings();
        }

        private void OnNewScreenshotKey(object sender, KeyEventArgs e)
        {
            e.Handled = true;
            if (_waitingForMapKey)
            {
                TakeMapKey(e.Key == Key.System ? e.SystemKey : e.Key);
                return;
            }
            TakeScreenshotKey(e.Key == Key.System ? e.SystemKey : e.Key); // F10 arrives as a system key
        }

        private void TakeScreenshotKey(Key key)
        {
            if (key == Key.Escape)
            {
                StopWaitingForKey(null, false);
                return;
            }
            string name = ScreenshotKey.NameOf(key);
            if (name == null) return; // Keep waiting: the text says which keys can be used
            string problem = name == _state.MapKeyName ? ScreenshotKey.Label(name) + " already shows and hides the map. Press another key" : ScreenshotKey.Change(name);
            StopWaitingForKey(problem ?? "Changed to " + ScreenshotKey.Label(name) + ". Tarkov uses it from the next start", problem != null);
        }

        // ---------- The key that shows and hides the map ----------

        private ShowHideKey _mapKey;
        private bool _waitingForMapKey;
        private string _mapKeyMessage;
        private bool _mapKeyMessageIsError;

        private void AddMapKey(StackPanel rows)
        {
            Button b = CreateFilterButton("Change");
            b.Tag = "Show / hide key";
            b.VerticalAlignment = VerticalAlignment.Center;
            b.Click += delegate
            {
                if (_waitingForMapKey) StopWaitingForMapKey(null, false);
                else StartWaitingForMapKey();
            };
            DockPanel row = AddSettingsRow(rows, "Show / hide key", " ", b);
            TextBlock about = (TextBlock)((StackPanel)row.Children[1]).Children[1];
            _settingsRefresh.Add(delegate
            {
                b.Content = _waitingForMapKey ? "Cancel" : "Change";
                SetPicked(b, true);
                about.Text = _waitingForMapKey ? "Press F1 to F12, Insert, Pause, Scroll Lock or a numpad digit. Backspace for no key"
                    : _mapKeyMessage ?? (string.IsNullOrEmpty(_state.MapKeyName) ? "None. A key that shows and hides this map from inside the game"
                    : "Now " + ScreenshotKey.Label(_state.MapKeyName) + ". Other programs do not get this key while the overlay runs");
                about.Foreground = _waitingForMapKey ? AppleYellowBrush : _mapKeyMessage == null ? TextSecondaryBrush : _mapKeyMessageIsError ? AppleRedBrush : AppleGreenBrush;
            });
        }

        // At the start, and after a change. False when another program has the key
        public bool ApplyMapKey()
        {
            if (_mapKey == null)
            {
                if (string.IsNullOrEmpty(_state.MapKeyName)) return true;
                _mapKey = new ShowHideKey(ToggleVisible);
            }
            // Never take the screenshot key away from Tarkov
            bool clash = !string.IsNullOrEmpty(_state.MapKeyName) && ScreenshotKey.Current() == _state.MapKeyName;
            bool ok = _mapKey.Set(clash ? null : _state.MapKeyName) && !clash;
            _mapKeyMessage = ok ? null : ScreenshotKey.Label(_state.MapKeyName) + (clash ? " is Tarkov's screenshot key, so it does not work here. Pick another one" : " is taken by another program. Pick another one");
            _mapKeyMessageIsError = !ok;
            return ok;
        }

        public void ReleaseMapKey()
        {
            if (_mapKey != null) _mapKey.Dispose();
            _mapKey = null;
        }

        private void StartWaitingForMapKey()
        {
            if (_waitingForKey) StopWaitingForKey(null, false);
            _waitingForMapKey = true;
            _mapKeyMessage = null;
            if (_mapKey != null) _mapKey.Set(null); // Otherwise pressing the present key would hide the map
            Activate();
            Focus();
            PreviewKeyDown -= OnNewScreenshotKey;
            PreviewKeyDown += OnNewScreenshotKey;
            RefreshSettings();
        }

        private void StopWaitingForMapKey(string message, bool isError)
        {
            _waitingForMapKey = false;
            PreviewKeyDown -= OnNewScreenshotKey;
            if (ApplyMapKey())
            {
                _mapKeyMessage = message;
                _mapKeyMessageIsError = isError;
            }
            RefreshSettings();
        }

        private void TakeMapKey(Key key)
        {
            if (key == Key.Escape)
            {
                StopWaitingForMapKey(null, false);
                return;
            }
            string name = key == Key.Back ? "" : ScreenshotKey.NameOf(key);
            if (name == null) return;
            if (name != "" && ScreenshotKey.UsedByTarkov(name))
            {
                StopWaitingForMapKey(ScreenshotKey.Label(name) + " already does something in Tarkov. Pick another one", true);
                return;
            }
            _state.MapKeyName = name;
            StateStore.Save(_state);
            StopWaitingForMapKey(name == "" ? "No key" : ScreenshotKey.Label(name) + " now shows and hides the map", false);
        }

        // ---------- First start ----------

        private Border _welcomePanel;

        private UIElement BuildWelcomePanel()
        {
            StackPanel rows = new StackPanel();
            rows.Children.Add(new TextBlock { Text = "Getting started", FontSize = 16, FontWeight = FontWeights.Bold, Foreground = TextPrimaryBrush, Margin = new Thickness(0, 0, 0, 6) });
            AddStep(rows, "1. Borderless", "In Tarkov: Settings > Graphics > Screen Mode: Borderless. Otherwise the overlay cannot be seen over the game");
            AddStep(rows, "2. Put this map where you want it", "On a second monitor if you have one. Drag it by the top bar, resize it at the edges");
            AddScreenshotKey(rows, "3. Your screenshot key");
            AddStep(rows, "4. Press that key in a raid", "The map shows where you are, which way you look and the closest extract. Outside a raid it reads your stash");
            AddStep(rows, "Want prices too?", "Turn on Prices in the top left, then point at an item");
            Button done = CreateFilterButton("Got it");
            done.Tag = "Got it";
            done.HorizontalAlignment = HorizontalAlignment.Right;
            done.Margin = new Thickness(0, 8, 0, 0);
            SetPicked(done, true);
            done.Click += delegate { CloseWelcome(); };
            rows.Children.Add(done);

            _welcomePanel = new Border
            {
                Background = BgIslandBrush,
                BorderBrush = BorderStandbyBrush,
                BorderThickness = new Thickness(1.0),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(18, 14, 18, 12),
                Width = 380,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(12, 46, 12, 46),
                Visibility = Visibility.Collapsed,
                Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 6, Direction = 270, Color = Colors.Black, Opacity = 0.78 },
                Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = rows }
            };
            return _welcomePanel;
        }

        private void AddStep(StackPanel rows, string name, string about)
        {
            AddSettingsRow(rows, name, about, new Border());
        }

        public void ShowWelcome()
        {
            _keyMessage = null;
            RefreshSettings();
            _welcomePanel.Visibility = Visibility.Visible;
            AnimateFadeIn(_welcomePanel);
        }

        private void CloseWelcome()
        {
            if (_waitingForKey) StopWaitingForKey(null, false);
            _welcomePanel.Visibility = Visibility.Collapsed;
            _state.WelcomeSeen = true;
            StateStore.Save(_state);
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
            _keyMessage = null;
            RefreshSettings();
            _popoverBackdrop.Visibility = Visibility.Visible;
            _settingsPanel.Visibility = Visibility.Visible;
            AnimateFadeIn(_settingsPanel);
        }

        private void CloseSettings()
        {
            if (_settingsPanel == null || _settingsPanel.Visibility != Visibility.Visible) return;
            if (_waitingForKey) StopWaitingForKey(null, false);
            if (_waitingForMapKey) StopWaitingForMapKey(null, false);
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
