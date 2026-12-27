using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TarkovOverlay
{
    // What a quest in the Tasks list needs, opened below its line
    public partial class MapWindow
    {
        private readonly HashSet<string> _openTasks = new HashSet<string>(); // MapTaskSpot.UniqueKey
        private readonly Dictionary<string, BitmapSource> _itemPictures = new Dictionary<string, BitmapSource>();

        private void ToggleTaskDetails(string key)
        {
            if (!_openTasks.Remove(key)) _openTasks.Add(key);
            RebuildBottomList();
        }

        private Button CreateTaskDetailsButton(MapTaskSpot t)
        {
            bool open = _openTasks.Contains(t.UniqueKey);
            Button b = CreateInlineTextButton(open ? "Details ▾" : "Details ▸", 11, FontWeights.SemiBold);
            b.Foreground = open ? TextPrimaryBrush : TextSecondaryBrush;
            b.Margin = new Thickness(12, 0, 0, 0);
            b.VerticalAlignment = VerticalAlignment.Center;
            b.ToolTip = open ? "Close" : "See everything this quest needs and what you have";
            b.Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; ToggleTaskDetails(t.UniqueKey); };
            return b;
        }

        private UIElement CreateTaskDetails(MapTaskSpot t)
        {
            StackPanel all = new StackPanel { Margin = new Thickness(82, 5, 4, 4), Cursor = Cursors.Arrow, Background = Brushes.Transparent };
            all.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; }; // Not a click on the quest's line
            QuestInfo q;
            if (!_activeMap.Quests.TryGetValue(t.QuestId, out q)) return all;
            bool done = Quests.StatusOf(q.Id) == "done";

            string who = q.MinLevel > 1 ? "From level " + q.MinLevel : "";
            if (done) who += (who.Length > 0 ? " · " : "") + "Marked as finished; click ✓ if that is wrong";
            if (who.Length > 0) all.Children.Add(new TextBlock { Text = who, FontSize = 11, Foreground = TextMutedBrush, Margin = new Thickness(0, 0, 0, 3) });

            foreach (string step in QuestSteps(q)) all.Children.Add(new TextBlock { Text = "•  " + step, FontSize = 11.5, Foreground = TextPrimaryBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 1) });
            foreach (QuestItemNeed n in q.Items) all.Children.Add(CreateNeedCard(n, done));
            return all;
        }

        // What to do and where; handing in items is left out, because the items follow with their pictures
        private List<string> QuestSteps(QuestInfo q)
        {
            List<string> steps = new List<string>();
            List<List<string>> on = new List<List<string>>();
            foreach (TarkovMapData m in _maps)
            {
                foreach (MapTaskSpot t in m.Tasks) if (t.QuestId == q.Id && (!t.Optional || _state.OptionalQuestSteps)) AddSteps(q, t, m.Name, steps, on);
            }
            foreach (MapTaskSpot t in _activeMap.AnyMapTasks) if (t.QuestId == q.Id) AddSteps(q, t, "", steps, on);
            for (int i = 0; i < steps.Count; i++)
            {
                List<string> names = on[i].FindAll(delegate(string n) { return n.Length > 0 && steps[i].IndexOf(n, StringComparison.OrdinalIgnoreCase) < 0; });
                if (names.Count > 0) steps[i] += "  (" + string.Join(", ", names) + ")";
            }
            return steps;
        }

        private static void AddSteps(QuestInfo q, MapTaskSpot t, string map, List<string> steps, List<List<string>> on)
        {
            foreach (string part in (t.ObjectiveText ?? "").Split(new string[] { " · " }, StringSplitOptions.RemoveEmptyEntries))
            {
                bool item = (part.StartsWith("Hand over", StringComparison.OrdinalIgnoreCase) || part.StartsWith("Find", StringComparison.OrdinalIgnoreCase))
                    && q.Items.Exists(delegate(QuestItemNeed n) { return n.Kind != "key" && !string.IsNullOrEmpty(n.Text) && part.IndexOf(n.Text, StringComparison.OrdinalIgnoreCase) >= 0; });
                if (item) continue;
                int i = steps.IndexOf(part);
                if (i < 0)
                {
                    i = steps.Count;
                    steps.Add(part);
                    on.Add(new List<string>());
                }
                if (!on[i].Contains(map)) on[i].Add(map);
            }
        }

        private UIElement CreateNeedCard(QuestItemNeed n, bool done)
        {
            DockPanel row = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
            Border frame = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(5), Background = BgChipBrush, BorderBrush = BorderChipBrush, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 10, 0) };
            if (!n.IsAnyOfKind && n.ItemIds.Count > 0)
            {
                Image picture = new Image { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(1) };
                RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
                ShowItemPicture(picture, n.ItemIds[0]);
                frame.Child = picture;
            }
            DockPanel.SetDock(frame, Dock.Left);
            row.Children.Add(frame);

            StackPanel text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            StackPanel first = new StackPanel { Orientation = Orientation.Horizontal };
            if (!done) first.Children.Add(CreateHaveCounter(n));
            first.Children.Add(new TextBlock { Text = n.Text, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = TextPrimaryBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(done ? 0 : 6, 0, 0, 0) });
            text.Children.Add(first);

            string how = n.Kind == "key" ? "Opens a door for it" : (n.Kind == "place" ? "Place " : n.Kind == "find" ? "Find " : "Hand in ") + n.Count.ToString("N0");
            if (n.FoundInRaid) how += ", found in raid";
            if (n.Optional) how += ", optional";
            if (n.IsAnyOfKind) how += " · any of " + n.ItemIds.Count + " items";
            TextBlock line = new TextBlock { FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(done ? 0 : 10, 1, 0, 0) };
            line.Inlines.Add(new System.Windows.Documents.Run(how) { Foreground = n.FoundInRaid ? AppleOrangeBrush : TextSecondaryBrush });
            line.Inlines.Add(new System.Windows.Documents.Run("   " + InStashText(n)) { Foreground = TextMutedBrush });
            text.Children.Add(line);
            row.Children.Add(text);
            return row;
        }

        // Everything in the stash screenshots, also what goes to another quest
        private string InStashText(QuestItemNeed n)
        {
            if (_stash == null) return "";
            List<StashItem> items = _stash.Of(Quests.Current).Items;
            if (items.Count == 0) return "Take a picture of your stash to see what you have";
            int raid = 0, other = 0, unsure = 0;
            foreach (StashItem i in items)
            {
                if (i.Ids.Count == 0 || !i.Ids.TrueForAll(n.ItemIds.Contains)) continue;
                if (i.Fir == "yes") raid += i.Count;
                else if (i.Fir == "unsure") unsure += i.Count;
                else other += i.Count;
            }
            if (raid + other + unsure == 0) return "None in your stash";
            if (!n.FoundInRaid) return "In your stash: " + (raid + other + unsure).ToString("N0");
            List<string> parts = new List<string>();
            if (raid > 0) parts.Add(raid.ToString("N0") + " found in raid");
            if (other > 0) parts.Add(other.ToString("N0") + " not found in raid");
            if (unsure > 0) parts.Add(unsure.ToString("N0") + " to check in the Stash tab");
            return "In your stash: " + string.Join(", ", parts);
        }

        // From the disk, or from tarkov.dev the first time
        private void ShowItemPicture(Image target, string id)
        {
            BitmapSource known;
            if (_itemPictures.TryGetValue(id, out known))
            {
                target.Source = known;
                return;
            }
            Task.Run(delegate
            {
                BitmapSource p = null;
                try
                {
                    p = StashReader.LoadPicture(id);
                    if (p.CanFreeze) p.Freeze();
                }
                catch { return; }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _itemPictures[id] = p;
                    target.Source = p;
                }));
            });
        }
    }
}
