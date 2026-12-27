using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TarkovOverlay
{
    // The Stash tab: what the inventory screenshots showed, what it is worth and which quests it is for
    public partial class MapWindow
    {
        private Button _tabStashBtn;
        private TextBlock _tabStashText;
        private Border _tabStashUnderline;
        private StashStore _stash;
        private StashReader _stashReader;
        private string _stashSearchQuery = "";
        private string _stashArea = ""; // "" = everything
        private string _stashNote = "";
        private bool _stashNoteBad;
        private int _stashReading;
        private Dictionary<string, FleaItemResult> _itemsById;
        private List<FleaItemResult> _itemsByIdOf;

        public Func<string> FindScreenshotFolder;
        private string _screenshotFolder;

        // For "Read recent screenshots". Looked up each time: Tarkov makes the folder with the first screenshot
        public string ScreenshotFolder
        {
            get { return _screenshotFolder ?? (FindScreenshotFolder != null ? FindScreenshotFolder() : null); }
            set { _screenshotFolder = value; }
        }

        private void InitStash()
        {
            _stash = new StashStore(Path.Combine(StateStore.GetFolder(), "stash.json"));
            _stash.Changed += delegate { UpdateQuestsFromStash(); };
        }

        private UIElement BuildStashTab()
        {
            _tabStashBtn = CreateTabButton("Stash", out _tabStashText, out _tabStashUnderline);
            _tabStashBtn.Margin = new Thickness(13, 0, 0, 0);
            _tabStashBtn.ToolTip = "Take a Tarkov screenshot of your stash and see what you have and what it is worth";
            _tabStashBtn.Click += delegate { OpenStashTab(); };
            return _tabStashBtn;
        }

        private void OpenStashTab()
        {
            _activeBottomTab = "stash";
            SetSheetExpanded(true);
            RefreshMapAndLists();
        }

        private void RefreshStashTab(bool active)
        {
            if (_tabStashText == null) return;
            _tabStashText.Foreground = active ? TextPrimaryBrush : TextMutedBrush;
            _tabStashUnderline.Background = active ? AppleYellowBrush : Brushes.Transparent;
        }

        // ==================== READING ====================

        // Called from a background thread with each screenshot that was not taken in a raid
        public void ReadStashScreenshot(string path)
        {
            System.Threading.Interlocked.Increment(ref _stashReading);
            try
            {
                List<FleaItemResult> items = TarkovApiService.RefreshIfChangedAsync(_state.GameMode, false, 60.0).ConfigureAwait(false).GetAwaiter().GetResult().Items;
                StashShot shot;
                lock (_stash)
                {
                    if (_stashReader == null) _stashReader = new StashReader();
                    shot = _stashReader.Read(path, items);
                }
                Dispatcher.Invoke(new Action(delegate { ApplyStashShot(shot, items, path); }));
            }
            catch (IOException) { throw; } // Still being written; the watcher tries again
            catch (Exception)
            {
                Dispatcher.Invoke(new Action(delegate { SetStashNote("The last screenshot could not be read. Try another one.", true); }));
            }
            finally
            {
                System.Threading.Interlocked.Decrement(ref _stashReading);
                MemoryTrim.Schedule();
            }
        }

        private void ApplyStashShot(StashShot shot, List<FleaItemResult> items, string path)
        {
            _items = items;
            _itemsMode = _state.GameMode;
            if (shot.Items.Count == 0 && !shot.HasStash)
            {
                SetStashNote(shot.Problem ?? "No items found in the last screenshot.", true);
                return;
            }
            int unread = _stash.Add(Quests.Current, shot, path);
            string note = "Last screenshot: " + CountText(shot.Items.Count, "item") + " read" + (shot.Box != null ? " in " + shot.Box.Name : "") + ".";
            if (shot.Problem != null) note += " " + shot.Problem;
            if (shot.StacksMissed > 0) note += " The size of " + CountText(shot.StacksMissed, "stack") + " could not be read and counts as 1.";
            SetStashNote(note, shot.Problem != null || unread > 0 || shot.StacksMissed > 0);
        }

        private void SetStashNote(string text, bool bad)
        {
            _stashNote = text;
            _stashNoteBad = bad;
            if (_isSheetExpanded && _activeBottomTab == "stash") RebuildBottomList();
        }

        private void ReadRecentScreenshots()
        {
            string dir = ScreenshotFolder;
            DateTime since = DateTime.UtcNow.AddDays(-2);
            DateTime? cleared = _stash.Of(Quests.Current).ClearedUtc;
            if (cleared.HasValue && cleared.Value > since) since = cleared.Value;
            SetStashNote("Reading...", false);
            Task.Run(delegate
            {
                List<string> files = new List<string>();
                try
                {
                    if (dir != null && Directory.Exists(dir)) files.AddRange(Directory.GetFiles(dir, "*.png"));
                }
                catch { }
                files.RemoveAll(delegate(string f) { return ScreenshotWatcher.ParseFilename(f) != null || File.GetLastWriteTimeUtc(f) < since; });
                files.Sort(delegate(string a, string b) { return File.GetLastWriteTimeUtc(a).CompareTo(File.GetLastWriteTimeUtc(b)); });
                foreach (string f in files)
                {
                    try { ReadStashScreenshot(f); }
                    catch { }
                }
                if (files.Count == 0) Dispatcher.BeginInvoke(new Action(delegate { SetStashNote(cleared.HasValue ? "No screenshots taken outside a raid since you deleted all." : "No screenshots from the last two days that were taken outside a raid.", true); }));
            });
        }

        // ==================== QUESTS ====================

        private void UpdateQuestsFromStash()
        {
            if (_stash == null || _maps == null || _maps.Count == 0) return;
            List<QuestInfo> quests = new List<QuestInfo>();
            foreach (QuestInfo q in _maps[0].Quests.Values) if (Quests.StatusOf(q.Id) != "done") quests.Add(q);
            SortQuests(quests);
            Quests.SetFromStash(StashStore.Share(_stash.Of(Quests.Current).Items, quests));
        }

        // The active quests that take this item, or "" when there are none
        private string ActiveQuestsFor(string itemId)
        {
            List<string> names = new List<string>();
            foreach (KeyValuePair<QuestInfo, QuestItemNeed> kv in NeedsFor(itemId))
            {
                if (!kv.Value.IsAnyOfKind && Quests.StatusOf(kv.Key.Id) == "active" && !names.Contains(kv.Key.Name)) names.Add(kv.Key.Name);
            }
            return string.Join(", ", names);
        }

        // ==================== LIST ====================

        private class StashLine
        {
            public FleaItemResult Item;
            public string Key, Name;
            public int Fir, Other, Unsure;
            public bool Needed, NotSure;
            public List<StashItem> Parts = new List<StashItem>();
            public int Count { get { return Fir + Other + Unsure; } }
            public long Value;
        }

        private static readonly HashSet<string> MoneyIds = new HashSet<string> { "5449016a4bdc2d6f028b456f", "5696686a4bdc2da3298b456a", "569668774bdc2da2298b4568" };

        private FleaItemResult ItemById(string id)
        {
            if (_items == null) return null;
            if (_itemsByIdOf != _items)
            {
                _itemsById = new Dictionary<string, FleaItemResult>();
                foreach (FleaItemResult i in _items) _itemsById[i.Id] = i;
                _itemsByIdOf = _items;
            }
            FleaItemResult r;
            return _itemsById.TryGetValue(id, out r) ? r : null;
        }

        private static long WorthOf(FleaItemResult item)
        {
            if (item == null) return 0;
            return MoneyIds.Contains(item.Id) ? item.BasePrice : item.HighestSellPrice;
        }

        private List<StashLine> StashLines(List<StashItem> items)
        {
            Dictionary<string, StashLine> lines = new Dictionary<string, StashLine>();
            foreach (StashItem i in items)
            {
                // Pictures of dogtags do not show the side, and nobody remembers it either
                bool dogtag = i.Text == "Dogtag" && i.Ids.Count > 1, choose = i.Ids.Count > 1 && !dogtag;
                string key = dogtag ? "dogtag" : choose ? string.Join("/", i.Ids) : i.Ids[0];
                // Every question is about one item
                if (choose || i.Fir == "unsure") key += " " + i.Area + " " + i.X + " " + i.Y;
                StashLine l;
                if (!lines.TryGetValue(key, out l))
                {
                    FleaItemResult item = ItemById(i.Ids[0]);
                    l = lines[key] = new StashLine { Key = key, Item = item, NotSure = choose, Name = dogtag || choose ? i.Text : item != null ? item.Name : i.Text };
                }
                if (i.Fir == "yes") l.Fir += i.Count;
                else if (i.Fir == "no") l.Other += i.Count;
                else l.Unsure += i.Count;
                l.Needed |= i.Needed;
                l.Parts.Add(i);
            }
            List<StashLine> list = new List<StashLine>(lines.Values);
            foreach (StashLine l in list) l.Value = WorthOf(l.Item) * l.Count;
            list.Sort(delegate(StashLine a, StashLine b)
            {
                int c = b.Value.CompareTo(a.Value);
                return c != 0 ? c : string.CompareOrdinal(a.Name + a.Key, b.Name + b.Key);
            });
            return list;
        }

        private static string RubLong(long value)
        {
            return value.ToString("N0") + " ₽";
        }

        private void RebuildStashList()
        {
            RefreshItemPrices();
            StashProfile p = _stash.Of(Quests.Current);
            if (_stashArea.StartsWith("box:") && !p.Boxes.Exists(delegate(StashBox b) { return b.Area == _stashArea; })) _stashArea = "";

            if (p.Items.Count == 0)
            {
                AddItemNote("Open your stash in Tarkov and press your screenshot key. Scroll down and take another one until you have seen all of it. An opened container, such as a Scav Junk box, is read too.", TextSecondaryBrush);
                if (_stashNote.Length > 0) AddItemNote(_stashNote, _stashNoteBad ? AppleOrangeBrush : TextMutedBrush);
                _bottomListPanel.Children.Add(CreateStashButtons(p));
                return;
            }
            if (_items == null) { AddItemNote("Loading prices...", TextSecondaryBrush); return; }

            List<StashItem> shown = p.Items.FindAll(delegate(StashItem i) { return _stashArea.Length == 0 || i.Area == _stashArea; });
            List<StashLine> lines = StashLines(shown);
            long total = 0;
            int count = 0;
            foreach (StashLine l in lines) { total += l.Value; if (l.Item == null || !MoneyIds.Contains(l.Item.Id)) count += l.Count; }

            DockPanel head = new DockPanel { Margin = new Thickness(8, 6, 8, 2) };
            TextBlock worth = new TextBlock { Text = "about " + RubLong(total), FontSize = 16, FontWeight = FontWeights.Bold, Foreground = AppleYellowBrush, ToolTip = "The best of flea market (after the fee) and trader for each item. Guns are counted without your changes, and used items as if they were full." };
            DockPanel.SetDock(worth, Dock.Right);
            head.Children.Add(worth);
            head.Children.Add(new TextBlock { Text = CountText(count, "item") + " · " + Quests.ProfileLabel + " character", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = TextPrimaryBrush, VerticalAlignment = VerticalAlignment.Center });
            _bottomListPanel.Children.Add(head);

            string seen = "";
            if (p.Rows > 0) seen = p.RowsSeen.Count >= p.Rows ? "All " + p.Rows + " stash rows seen. " : string.Format("{0} of {1} stash rows seen: {2}. ", p.RowsSeen.Count, p.Rows, RowRanges(p.RowsSeen));
            if (p.UpdatedUtc.HasValue) seen += "Updated " + p.UpdatedUtc.Value.ToLocalTime().ToString("MMM d HH:mm") + ".";
            if (_stashNote.Length > 0 && !_stashNoteBad) seen += " " + _stashNote;
            AddItemNote(seen, TextMutedBrush);
            if (_stashNote.Length > 0 && _stashNoteBad) AddItemNote(_stashNote, AppleOrangeBrush);
            AddSavedCopyNote();
            if (_items.Count > 0 && _items[0].FleaClosed) AddItemNote("The season flea market is not open yet, so this counts what traders pay.", TextMutedBrush);
            if (p.Unread != null && p.Unread.Count > 0) AddItemNote("⚠ " + CountText(p.Unread.Count, "square") + " could not be read and " + (p.Unread.Count == 1 ? "is" : "are") + " not counted: " + SquareNames(p.Unread) + ". Take a picture of that part again with your mouse outside the stash.", AppleOrangeBrush);
            int cut = p.Items.FindAll(delegate(StashItem i) { return i.Cut && i.Fir == "unsure"; }).Count;
            if (cut > 0) AddItemNote(CountText(cut, "item") + (cut == 1 ? " was" : " were") + " cut off at the bottom of a picture. Answer below, or take one that shows them completely.", TextMutedBrush);
            DockPanel tools = new DockPanel { Margin = new Thickness(0, 4, 4, 6) };
            UIElement buttons = CreateStashButtons(p);
            DockPanel.SetDock(buttons, Dock.Right);
            tools.Children.Add(buttons);
            tools.Children.Add(CreateStashAreas(p));
            _bottomListPanel.Children.Add(tools);

            List<StashLine> ask = new List<StashLine>(), rest = new List<StashLine>();
            foreach (StashLine l in lines)
            {
                if (_stashSearchQuery.Length > 0 && l.Name.IndexOf(_stashSearchQuery, StringComparison.OrdinalIgnoreCase) < 0 && (l.Item == null || l.Item.ShortName.IndexOf(_stashSearchQuery, StringComparison.OrdinalIgnoreCase) < 0)) continue;
                if (l.NotSure || l.Unsure > 0) ask.Add(l); else rest.Add(l);
            }
            if (ask.Count > 0)
            {
                AddItemHeading("PLEASE CHECK");
                foreach (StashLine l in ask) _bottomListPanel.Children.Add(CreateStashRow(l));
                if (rest.Count > 0) AddItemHeading("EVERYTHING ELSE");
            }
            AddRows(0, 22 + (int)(_listScroller.VerticalOffset / 25), rest.Count, delegate(int i) { _bottomListPanel.Children.Add(CreateStashRow(rest[i])); }, _listRun);
            if (ask.Count + rest.Count == 0) AddItemNote("Nothing in your stash is called \"" + _stashSearchQuery + "\".", TextSecondaryBrush);
        }

        // "row 4 column 5, row 6 column 5"
        private static string SquareNames(List<int> squares)
        {
            List<int> s = new List<int>(squares);
            s.Sort();
            List<string> parts = new List<string>();
            foreach (int i in s) if (parts.Count < 6) parts.Add("row " + (i / 10 + 1) + " column " + (i % 10 + 1));
            return string.Join(", ", parts) + (s.Count > 6 ? " and " + (s.Count - 6) + " more" : "");
        }

        // "1-13, 40-52"
        private static string RowRanges(List<int> rows)
        {
            List<int> r = new List<int>(rows);
            r.Sort();
            List<string> parts = new List<string>();
            for (int i = 0; i < r.Count; i++)
            {
                int from = r[i];
                while (i + 1 < r.Count && r[i + 1] == r[i] + 1) i++;
                parts.Add(from == r[i] ? (from + 1).ToString() : (from + 1) + "-" + (r[i] + 1));
            }
            return string.Join(", ", parts);
        }

        private UIElement CreateStashAreas(StashProfile p)
        {
            WrapPanel wrap = new WrapPanel { Margin = new Thickness(4, 2, 4, 4) };
            List<KeyValuePair<string, string>> areas = new List<KeyValuePair<string, string>>();
            areas.Add(new KeyValuePair<string, string>("", "Everything"));
            areas.Add(new KeyValuePair<string, string>("stash", "Stash"));
            foreach (StashBox b in p.Boxes) areas.Add(new KeyValuePair<string, string>(b.Area, b.Name));
            foreach (KeyValuePair<string, string> a in areas)
            {
                string area = a.Key;
                if (area.Length > 0 && !area.StartsWith("box:") && !p.Items.Exists(delegate(StashItem i) { return i.Area == area; })) continue;
                Button b = CreateFilterButton(a.Value);
                SetPicked(b, area == _stashArea);
                b.Margin = new Thickness(0, 0, 4, 0);
                b.Click += delegate { _stashArea = area; RebuildBottomList(); };
                wrap.Children.Add(b);
            }
            if (_stashArea.StartsWith("box:"))
            {
                Button remove = CreateInlineTextButton("Forget this container", 11.5, FontWeights.SemiBold);
                remove.Foreground = TextMutedBrush;
                remove.ToolTip = "Takes the container and what is in it out of this list. Nothing changes in Tarkov.";
                remove.Click += delegate { _stash.RemoveBox(Quests.Current, _stashArea); RebuildBottomList(); };
                wrap.Children.Add(remove);
            }
            return wrap;
        }

        private UIElement CreateStashButtons(StashProfile p)
        {
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 3, 4, 3), VerticalAlignment = VerticalAlignment.Top };
            Button recent = CreateInlineTextButton("Read recent screenshots", 11.5, FontWeights.SemiBold);
            recent.Foreground = AppleBlueBrush;
            recent.ToolTip = "Reads the stash screenshots of the last two days again, for example ones taken while the overlay was closed";
            recent.Click += delegate { ReadRecentScreenshots(); };
            sp.Children.Add(recent);
            if (p.Items.Count > 0)
            {
                Button clear = CreateInlineTextButton("Delete all", 11.5, FontWeights.SemiBold);
                clear.Foreground = TextMutedBrush;
                clear.Margin = new Thickness(12, 0, 0, 0);
                clear.ToolTip = "Empties this list, with its containers, and deletes the screenshots it was read from. Nothing changes in Tarkov.";
                bool asked = false;
                clear.Click += delegate
                {
                    int files = StashFilesOnDisk(p).Count;
                    if (!asked)
                    {
                        asked = true;
                        clear.Content = "Click again to empty the list" + (files > 0 ? " and move " + CountText(files, "screenshot") + " to the Recycle Bin" : "");
                        clear.Foreground = AppleOrangeBrush;
                        return;
                    }
                    DeleteWholeStash();
                };
                sp.Children.Add(clear);
            }
            return sp;
        }

        // Only pictures this list was read from, and only from the screenshot folder
        private List<string> StashFilesOnDisk(StashProfile p)
        {
            return p.Files.FindAll(delegate(string f)
            {
                return ScreenshotFolder != null && File.Exists(f) && ScreenshotWatcher.ParseFilename(f) == null
                    && string.Equals(Path.GetFullPath(Path.GetDirectoryName(f)), Path.GetFullPath(ScreenshotFolder).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            });
        }

        internal Action<string> Discard = delegate(string f)
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(f, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
        };

        private void DeleteWholeStash()
        {
            int failed = 0;
            foreach (string f in StashFilesOnDisk(_stash.Of(Quests.Current)))
            {
                try { Discard(f); }
                catch { failed++; }
            }
            _stashArea = "";
            _stash.Clear(Quests.Current);
            SetStashNote(failed > 0 ? CountText(failed, "screenshot") + " could not be deleted. They will not be read again." : "", failed > 0);
        }

        private UIElement CreateStashRow(StashLine l)
        {
            StackPanel block = new StackPanel();
            DockPanel row = new DockPanel();
            TextBlock value = new TextBlock { Text = l.Value > 0 ? RubLong(l.Value) : "no price", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = l.Value > 0 ? TextPrimaryBrush : TextMutedBrush, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            if (l.Count > 1 && l.Value > 0) value.ToolTip = RubLong(l.Value / l.Count) + " each";
            DockPanel.SetDock(value, Dock.Right);
            row.Children.Add(value);

            TextBlock name = new TextBlock { FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            name.Inlines.Add(new System.Windows.Documents.Run(l.Count.ToString("N0") + "× ") { Foreground = AppleYellowBrush, FontWeight = FontWeights.Bold });
            name.Inlines.Add(new System.Windows.Documents.Run(l.Name) { Foreground = TextPrimaryBrush, FontWeight = FontWeights.SemiBold });
            if (!l.NotSure)
            {
                name.Cursor = System.Windows.Input.Cursors.Hand;
                name.ToolTip = "Show its price and quests";
                name.MouseLeftButtonUp += delegate(object s, System.Windows.Input.MouseButtonEventArgs e) { e.Handled = true; OpenItemsTab(l.Name); };
            }
            row.Children.Add(name);
            block.Children.Add(row);

            WrapPanel info = new WrapPanel { Margin = new Thickness(0, 1, 0, 0) };
            string quests = l.NotSure ? "" : ActiveQuestsFor(l.Item.Id);
            // Yellow as in Tarkov: found in raid, and a quest you have now wants it
            bool wanted = l.Fir > 0 && (l.Needed || quests.Length > 0);
            if (l.Fir > 0) info.Children.Add(StashTag("✓ " + l.Fir.ToString("N0") + " found in raid", wanted ? AppleYellowBrush : AppleGreenBrush, "Marked as found in raid"));
            if (l.Other > 0) info.Children.Add(StashTag(l.Other.ToString("N0") + " not found in raid", TextMutedBrush, null));
            if (l.Unsure > 0) info.Children.Add(StashTag("? " + l.Unsure.ToString("N0") + (l.Parts[0].Cut ? " cut off in the picture" : " checkmark unclear"), AppleOrangeBrush, "Not used for found-in-raid quests until you answer below"));
            if (l.NotSure || l.Unsure > 0) info.Children.Add(StashTag(PlaceOf(l.Parts[0]), TextMutedBrush, null));
            if (quests.Length > 0) info.Children.Add(StashTag("NEEDED NOW: " + quests, AppleOrangeBrush, null));
            else if (l.Needed) info.Children.Add(StashTag("NEEDED NOW", AppleOrangeBrush, "Tarkov shows a yellow checkmark on it. The quest is not in the list of this app."));
            else if (!l.NotSure)
            {
                int later = 0;
                foreach (KeyValuePair<QuestInfo, QuestItemNeed> kv in NeedsFor(l.Item.Id)) if (!kv.Value.IsAnyOfKind && Quests.StatusOf(kv.Key.Id) == "open") later += kv.Value.Count;
                if (later > 0) info.Children.Add(StashTag("later quests want " + later.ToString("N0"), AppleBlueBrush, null));
            }
            block.Children.Add(info);

            if (l.NotSure)
            {
                WrapPanel pick = new WrapPanel();
                pick.Children.Add(new TextBlock { Text = "Which one?", FontSize = 11, Foreground = AppleOrangeBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
                foreach (string id in l.Parts[0].Ids)
                {
                    string chosen = id;
                    FleaItemResult option = ItemById(id);
                    if (option == null) continue;
                    pick.Children.Add(StashAnswer(option.Name, delegate { foreach (StashItem i in l.Parts) { i.Ids = new List<string> { chosen }; i.ByHand = true; } }));
                }
                block.Children.Add(pick);
            }
            else if (l.Unsure > 0)
            {
                WrapPanel pick = new WrapPanel();
                pick.Children.Add(new TextBlock { Text = "Does it have a checkmark?", FontSize = 11, Foreground = AppleOrangeBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
                foreach (string answer in new string[] { "yes", "no" })
                {
                    string fir = answer;
                    pick.Children.Add(StashAnswer(answer == "yes" ? "Yes" : "No", delegate { foreach (StashItem i in l.Parts) if (i.Fir == "unsure") { i.Fir = fir; i.ByHand = true; } }));
                }
                block.Children.Add(pick);
            }
            return WrapItemBlock(block);
        }

        private string PlaceOf(StashItem i)
        {
            StashBox box = _stash.Of(Quests.Current).Boxes.Find(delegate(StashBox b) { return b.Area == i.Area; });
            return "in " + (box != null ? box.Name : "your stash") + ", row " + (i.Y + 1) + ", column " + (i.X + 1);
        }

        private Button StashAnswer(string text, Action apply)
        {
            Button b = CreateInlineTextButton(text, 11.5, FontWeights.SemiBold);
            b.Foreground = AppleBlueBrush;
            b.Margin = new Thickness(2, 0, 6, 0);
            b.Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; apply(); _stash.Save(); RebuildBottomList(); };
            return b;
        }

        private static TextBlock StashTag(string text, Brush color, string tip)
        {
            return new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = color, Margin = new Thickness(0, 0, 10, 0), ToolTip = tip };
        }
    }
}
