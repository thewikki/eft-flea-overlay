using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace TarkovOverlay
{
    // The Items tab: search any item for its price and quests, and mark the items you already have.
    // Also remembers which map buttons were on.
    public partial class MapWindow
    {
        private const int MaxFoundItems = 20;
        private const int QuestPage = 40;

        private Button _tabItemsBtn;
        private TextBlock _tabItemsText;
        private Border _tabItemsUnderline;
        private Button _hideFinishedBtn;
        private string _itemSearchQuery = "";
        private int _questsShown = QuestPage;
        private List<FleaItemResult> _items;
        private string _itemsMode;
        private DateTime _itemsAskedUtc;
        private bool _itemsLoading;
        private bool _itemsFailed;
        private Dictionary<string, List<KeyValuePair<QuestInfo, QuestItemNeed>>> _needsByItem;

        // ==================== REMEMBERED BUTTONS ====================

        private void RestoreButtons()
        {
            if (!_state.RememberButtons) return;
            List<string> on = _state.LayersOn;
            _showTasksLayer = on.Contains("tasks");
            _showBossesLayer = on.Contains("bosses");
            _showHazardsLayer = on.Contains("mines");
            _showUnLayer = on.Contains("un");
            _showKeysLayer = on.Contains("keys");
            _showLootLayer = on.Contains("loot");
        }

        // Called after every change of a button
        private void SaveButtons()
        {
            if (!_state.RememberButtons) return;
            List<string> on = new List<string>();
            if (_showTasksLayer) on.Add("tasks");
            if (_showBossesLayer) on.Add("bosses");
            if (_showHazardsLayer) on.Add("mines");
            if (_showUnLayer) on.Add("un");
            if (_showKeysLayer) on.Add("keys");
            if (_showLootLayer) on.Add("loot");
            if (string.Join(",", on) == string.Join(",", _state.LayersOn)) return;
            _state.LayersOn = on;
            StateStore.Save(_state);
        }

        public void SetRememberButtons(bool remember)
        {
            _state.RememberButtons = remember;
            SaveButtons();
            StateStore.Save(_state);
        }

        // ==================== ITEMS TAB ====================

        private UIElement BuildItemsTab()
        {
            _tabItemsBtn = CreateTabButton("Items", out _tabItemsText, out _tabItemsUnderline);
            _tabItemsBtn.Margin = new Thickness(16, 0, 0, 0);
            _tabItemsBtn.ToolTip = "Search items for prices and quests, and mark what you already have";
            _tabItemsBtn.Click += delegate { OpenItemsTab(_itemSearchQuery); };
            return _tabItemsBtn;
        }

        private UIElement BuildItemFilterPanel()
        {
            _hideFinishedBtn = CreateInlineTextButton("Hide finished", 10.5, FontWeights.SemiBold);
            _hideFinishedBtn.Visibility = Visibility.Collapsed;
            _hideFinishedBtn.Click += delegate
            {
                _state.HideFinishedQuests = !_state.HideFinishedQuests;
                StateStore.Save(_state);
                RefreshMapAndLists();
            };
            return _hideFinishedBtn;
        }

        private void RefreshItemsTab(bool active)
        {
            if (_tabItemsText == null) return;
            _tabItemsText.Foreground = active ? TextPrimaryBrush : TextMutedBrush;
            _tabItemsText.FontWeight = active ? FontWeights.Bold : FontWeights.SemiBold;
            _tabItemsUnderline.Background = active ? AppleGreenBrush : Brushes.Transparent;
            _hideFinishedBtn.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            _hideFinishedBtn.Content = _state.HideFinishedQuests ? "Finished quests: hidden" : "Finished quests: shown";
            _hideFinishedBtn.Foreground = _state.HideFinishedQuests ? AppleGreenBrush : TextMutedBrush;
            _hideFinishedBtn.ToolTip = _state.HideFinishedQuests ? "Click to show quests you have finished" : "Click to hide quests you have finished";
        }

        private void OpenItemsTab(string query)
        {
            SetItemQuery(query);
            _activeBottomTab = "items";
            SetSheetExpanded(true);
            RefreshMapAndLists();
        }

        private void SetItemQuery(string query)
        {
            if (query != _itemSearchQuery) _questsShown = QuestPage;
            _itemSearchQuery = query;
        }

        // Prices come from the list the price checker uses; the server is asked for newer ones at most once a minute
        private async void RefreshItemPrices()
        {
            string mode = _state.GameMode;
            bool right = _items != null && _itemsMode == mode;
            if (_itemsLoading || ((right || _itemsFailed) && (DateTime.UtcNow - _itemsAskedUtc).TotalSeconds < 60)) return;
            _itemsLoading = true;
            _itemsAskedUtc = DateTime.UtcNow;
            CatalogRefreshResult r = null;
            try { r = await TarkovApiService.RefreshIfChangedAsync(mode, false, 60.0).ConfigureAwait(false); }
            catch { }
            Dispatcher.BeginInvoke(new Action(delegate
            {
                bool changed = !right;
                _itemsLoading = false;
                _itemsFailed = r == null || r.Items == null;
                if (!_itemsFailed)
                {
                    changed |= r.Items != _items;
                    _items = r.Items;
                    _itemsMode = mode;
                    if (r.Changed) MemoryTrim.Schedule();
                }
                if (changed && _isSheetExpanded && (_activeBottomTab == "items" || _activeBottomTab == "stash")) RebuildBottomList();
            }));
        }

        private void RebuildItemList()
        {
            RefreshItemPrices();
            AddItemNote(string.Format("{0} character. Tick what you already have, also for quests you have not started yet.", Quests.ProfileLabel), TextMutedBrush);

            List<QuestInfo> quests = new List<QuestInfo>();
            int hidden = 0;
            foreach (QuestInfo q in _activeMap.Quests.Values)
            {
                if (_itemSearchQuery.Length > 0 ? q.Name.IndexOf(_itemSearchQuery, StringComparison.OrdinalIgnoreCase) < 0 : q.Items.Count == 0) continue;
                if (_state.HideFinishedQuests && Quests.StatusOf(q.Id) == "done") hidden++;
                else quests.Add(q);
            }
            SortQuests(quests);

            if (_itemSearchQuery.Length > 0) AddFoundItems(quests.Count + hidden);
            if (quests.Count > 0 && _itemSearchQuery.Length > 0) AddItemHeading("QUESTS NAMED LIKE THIS");
            for (int i = 0; i < quests.Count && i < _questsShown; i++) _bottomListPanel.Children.Add(CreateQuestBlock(quests[i]));
            if (quests.Count > _questsShown)
            {
                Button more = CreateInlineTextButton(string.Format("Show more ({0} left)", quests.Count - _questsShown), 11, FontWeights.SemiBold);
                more.Margin = new Thickness(8, 8, 8, 8);
                more.Foreground = AppleBlueBrush;
                more.Click += delegate { _questsShown += QuestPage; RebuildBottomList(); };
                _bottomListPanel.Children.Add(more);
            }
            if (hidden > 0) AddItemNote(CountText(hidden, "finished quest") + " hidden.", TextMutedBrush);
        }

        // Active quests first, then by the level they open at; finished ones last
        private void SortQuests(List<QuestInfo> quests)
        {
            Dictionary<string, int> rank = new Dictionary<string, int>();
            foreach (QuestInfo q in quests)
            {
                string s = Quests.StatusOf(q.Id);
                rank[q.Id] = s == "active" ? 0 : s == "done" ? 2 : 1;
            }
            quests.Sort(delegate(QuestInfo a, QuestInfo b)
            {
                int c = rank[a.Id].CompareTo(rank[b.Id]);
                if (c == 0) c = a.MinLevel.CompareTo(b.MinLevel);
                if (c == 0) c = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                return c != 0 ? c : string.CompareOrdinal(a.Id, b.Id);
            });
        }

        // ==================== ITEM SEARCH ====================

        private List<KeyValuePair<QuestInfo, QuestItemNeed>> NeedsFor(string itemId)
        {
            if (_needsByItem == null)
            {
                _needsByItem = new Dictionary<string, List<KeyValuePair<QuestInfo, QuestItemNeed>>>();
                if (_activeMap == null) return new List<KeyValuePair<QuestInfo, QuestItemNeed>>();
                foreach (QuestInfo q in _activeMap.Quests.Values)
                {
                    foreach (QuestItemNeed n in q.Items)
                    {
                        foreach (string id in n.ItemIds)
                        {
                            if (!_needsByItem.ContainsKey(id)) _needsByItem[id] = new List<KeyValuePair<QuestInfo, QuestItemNeed>>();
                            _needsByItem[id].Add(new KeyValuePair<QuestInfo, QuestItemNeed>(q, n));
                        }
                    }
                }
            }
            List<KeyValuePair<QuestInfo, QuestItemNeed>> found;
            return _needsByItem.TryGetValue(itemId, out found) ? found : new List<KeyValuePair<QuestInfo, QuestItemNeed>>();
        }

        private static int MatchRank(FleaItemResult item, string query, string[] words)
        {
            foreach (string w in words)
            {
                if (item.Name.IndexOf(w, StringComparison.OrdinalIgnoreCase) < 0 && item.ShortName.IndexOf(w, StringComparison.OrdinalIgnoreCase) < 0) return -1;
            }
            int rank = 3;
            if (item.Name.Equals(query, StringComparison.OrdinalIgnoreCase) || item.ShortName.Equals(query, StringComparison.OrdinalIgnoreCase)) rank = 0;
            else if (item.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase)) rank = 1;
            else if (item.Name.IndexOf(" " + query, StringComparison.OrdinalIgnoreCase) >= 0) rank = 2;
            return item.IsPreset ? rank + 4 : rank;
        }

        // Says so when tarkov.dev is down and the prices come from the last saved copy
        private void AddSavedCopyNote()
        {
            DateTime? saved = Http.SavedCopyInUse(TarkovApiService.NormalizeMode(_state.GameMode), "items");
            if (saved.HasValue) AddItemNote("tarkov.dev cannot be reached. These are its prices of " + saved.Value.ToLocalTime().ToString("MMM d HH:mm") + ".", AppleOrangeBrush);
        }

        private void AddFoundItems(int questsFound)
        {
            AddSavedCopyNote();
            if (_items == null || _itemsMode != _state.GameMode)
            {
                AddItemNote(_itemsFailed ? "Prices could not be loaded. Trying again in a minute." : "Loading prices...", TextSecondaryBrush);
                return;
            }
            string[] words = _itemSearchQuery.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            List<KeyValuePair<int, FleaItemResult>> found = new List<KeyValuePair<int, FleaItemResult>>();
            foreach (FleaItemResult item in _items)
            {
                int rank = MatchRank(item, _itemSearchQuery, words);
                if (rank >= 0) found.Add(new KeyValuePair<int, FleaItemResult>(rank * 2 + (NeedsFor(item.Id).Count > 0 ? 0 : 1), item));
            }
            found.Sort(delegate(KeyValuePair<int, FleaItemResult> a, KeyValuePair<int, FleaItemResult> b)
            {
                int c = a.Key.CompareTo(b.Key);
                if (c == 0) c = a.Value.Name.Length.CompareTo(b.Value.Name.Length);
                return c != 0 ? c : string.CompareOrdinal(a.Value.Name + a.Value.Id, b.Value.Name + b.Value.Id);
            });
            for (int i = 0; i < found.Count && i < MaxFoundItems; i++) _bottomListPanel.Children.Add(CreateItemBlock(found[i].Value));
            if (found.Count > MaxFoundItems) AddItemNote(string.Format("{0} more items match. Type more of the name.", found.Count - MaxFoundItems), TextMutedBrush);
            if (found.Count == 0 && questsFound == 0) AddItemNote("No item or quest is called \"" + _itemSearchQuery + "\".", TextSecondaryBrush);
        }

        private static string Rub(int value)
        {
            return value.ToString("N0") + " ₽";
        }

        private UIElement CreateItemBlock(FleaItemResult item)
        {
            StackPanel block = new StackPanel();
            DockPanel head = new DockPanel();

            StackPanel prices = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            bool valuable = item.BestPricePerSlot >= _state.HighlightPerSlotThreshold;
            prices.Children.Add(new TextBlock
            {
                Text = item.HasFleaPrice ? "Flea " + (item.FleaEuros > 0 ? "€" + item.FleaEuros.ToString("N0") + " ≈ " : "") + Rub(item.FleaSellPrice)
                    : item.IsFleaBanned ? "Not on the flea market" : item.FleaClosed ? "Season flea not open yet" : "No flea offers",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = !item.HasFleaPrice ? TextMutedBrush : valuable ? AppleYellowBrush : TextPrimaryBrush,
                HorizontalAlignment = HorizontalAlignment.Right,
                ToolTip = item.HasFleaPrice
                    ? string.Format("Lowest price{0}\nAbout {1} after the flea fee", item.LastScanUtc.HasValue ? ", seen " + item.LastScanUtc.Value.ToLocalTime().ToString("MMM d HH:mm") : "", Rub(item.FleaNetPrice))
                    : null
            });
            prices.Children.Add(new TextBlock
            {
                Text = item.HasTraderPrice ? item.EffectiveBestTraderName + " " + Rub(item.EffectiveBestTraderPriceRub) : "No trader buys it",
                FontSize = 10,
                Foreground = TextSecondaryBrush,
                HorizontalAlignment = HorizontalAlignment.Right,
                ToolTip = "Best trader to sell it to"
            });
            DockPanel.SetDock(prices, Dock.Right);
            head.Children.Add(prices);

            StackPanel names = new StackPanel();
            names.Children.Add(new TextBlock { Text = item.Name, FontSize = 12, FontWeight = FontWeights.Bold, Foreground = TextPrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
            string sub = item.ShortName == item.Name ? "" : item.ShortName;
            if (item.Slots > 1) sub += (sub.Length > 0 ? " · " : "") + Rub(item.BestPricePerSlot) + " per slot";
            int keep = CountToKeep(item.Id);
            StackPanel subLine = new StackPanel { Orientation = Orientation.Horizontal };
            if (sub.Length > 0) subLine.Children.Add(new TextBlock { Text = sub, FontSize = 10, Foreground = TextMutedBrush });
            if (keep > 0) subLine.Children.Add(new TextBlock { Text = (sub.Length > 0 ? "  " : "") + "KEEP " + keep.ToString("N0") + " FOR QUESTS", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = AppleOrangeBrush, VerticalAlignment = VerticalAlignment.Center });
            names.Children.Add(subLine);
            head.Children.Add(names);
            block.Children.Add(head);

            Dictionary<string, List<QuestItemNeed>> needs = new Dictionary<string, List<QuestItemNeed>>();
            List<QuestInfo> quests = new List<QuestInfo>();
            int hidden = 0;
            foreach (KeyValuePair<QuestInfo, QuestItemNeed> kv in NeedsFor(item.Id))
            {
                if (!needs.ContainsKey(kv.Key.Id))
                {
                    needs[kv.Key.Id] = new List<QuestItemNeed>();
                    if (_state.HideFinishedQuests && Quests.StatusOf(kv.Key.Id) == "done") hidden++;
                    else quests.Add(kv.Key);
                }
                needs[kv.Key.Id].Add(kv.Value);
            }
            SortQuests(quests);
            // Within active, open and finished: quests that want exactly this item come before "any medicine"
            foreach (string status in new string[] { "active", "open", "done" })
            {
                foreach (bool anyKind in new bool[] { false, true })
                {
                    foreach (QuestInfo q in quests)
                    {
                        if (Quests.StatusOf(q.Id) != status) continue;
                        foreach (QuestItemNeed n in needs[q.Id]) if (n.IsAnyOfKind == anyKind) block.Children.Add(CreateNeedRow(q, n, true));
                    }
                }
            }
            string note = quests.Count == 0 && hidden == 0 ? "No quest needs it" : hidden > 0 ? CountText(hidden, "finished quest") + " hidden" : "";
            if (note.Length > 0) block.Children.Add(new TextBlock { Text = note, FontSize = 10, Foreground = TextOffBrush, Margin = new Thickness(4, 2, 0, 0) });
            return WrapItemBlock(block);
        }

        // ==================== QUEST BLOCKS ====================

        private UIElement CreateQuestBlock(QuestInfo q)
        {
            StackPanel block = new StackPanel();
            block.Children.Add(CreateQuestTitle(q));
            foreach (QuestItemNeed n in q.Items) block.Children.Add(CreateNeedRow(q, n, false));
            if (q.Items.Count == 0) block.Children.Add(new TextBlock { Text = "Needs no items", FontSize = 10, Foreground = TextOffBrush, Margin = new Thickness(26, 1, 0, 0) });
            return WrapItemBlock(block);
        }

        private UIElement CreateQuestTitle(QuestInfo q)
        {
            string status = Quests.StatusOf(q.Id);
            StackPanel line = new StackPanel { Orientation = Orientation.Horizontal };
            line.Children.Add(CreateQuestStatusButton(q.Id));
            line.Children.Add(new TextBlock
            {
                Text = q.Name,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = status == "done" ? TextMutedBrush : TextPrimaryBrush,
                TextDecorations = status == "done" ? TextDecorations.Strikethrough : null,
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            string tag = status == "done" ? "FINISHED" : HasAllItems(q) ? "ITEMS READY" : status == "active" ? "ACTIVE" : "";
            if (tag.Length > 0) line.Children.Add(new TextBlock { Text = "  " + tag, FontSize = 9, FontWeight = FontWeights.Bold, Foreground = tag == "ACTIVE" ? AppleOrangeBrush : AppleGreenBrush, VerticalAlignment = VerticalAlignment.Center });
            string who = q.Trader;
            if (q.MinLevel > 1) who += (who.Length > 0 ? " · " : "") + "level " + q.MinLevel;
            if (!string.IsNullOrEmpty(q.Side)) who += " · " + q.Side + " only";
            line.Children.Add(new TextBlock { Text = "  " + who, FontSize = 10, Foreground = TextMutedBrush, VerticalAlignment = VerticalAlignment.Center });
            return line;
        }

        // Under an item the row names the quest; under a quest it names the item
        private UIElement CreateNeedRow(QuestInfo q, QuestItemNeed n, bool underItem)
        {
            DockPanel row = new DockPanel { Margin = new Thickness(underItem ? 0 : 26, 2, 0, 0) };
            bool done = Quests.StatusOf(q.Id) == "done";
            if (!done)
            {
                UIElement counter = CreateHaveCounter(n);
                DockPanel.SetDock(counter, Dock.Right);
                row.Children.Add(counter);
            }

            string how = n.Kind == "key" ? "opens a door for it" : (n.Kind == "place" ? "place " : n.Kind == "find" ? "find " : "hand in ") + n.Count.ToString("N0");
            if (n.FoundInRaid) how += ", found in raid";
            if (n.Optional) how += ", optional";

            StackPanel text = new StackPanel();
            if (underItem)
            {
                text.Children.Add(CreateQuestTitle(q));
                if (n.IsAnyOfKind) how += " · any of " + n.ItemIds.Count + " items: " + n.Text;
                else if (n.ItemIds.Count > 1) how += " · " + n.Text;
                text.Children.Add(new TextBlock { Text = how, FontSize = 10, Foreground = done ? TextOffBrush : TextSecondaryBrush, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = how, Margin = new Thickness(26, 0, 0, 0) });
            }
            else
            {
                TextBlock line = new TextBlock { FontSize = 10.5, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, ToolTip = n.Text };
                line.Inlines.Add(new System.Windows.Documents.Run(n.Text) { Foreground = done ? TextOffBrush : TextPrimaryBrush });
                line.Inlines.Add(new System.Windows.Documents.Run("  " + how) { Foreground = done ? TextOffBrush : TextMutedBrush });
                if (n.ItemIds.Count == 1)
                {
                    line.Cursor = Cursors.Hand;
                    line.ToolTip = "Show its price and other quests";
                    line.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; OpenItemsTab(n.Text); };
                }
                text.Children.Add(line);
            }
            row.Children.Add(text);
            return row;
        }

        private UIElement CreateHaveCounter(QuestItemNeed n)
        {
            int have = Quests.HaveOf(n), stash = Quests.InStash(n);
            bool full = have >= n.Count;
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 2, 0) };
            bool steps = n.Count > 1 && n.Count <= 100;
            if (steps) sp.Children.Add(CreateStepButton("−", n, have - 1, have > stash));

            string count = " " + have.ToString("N0") + "/" + n.Count.ToString("N0");
            Button box = CreateInlineTextButton((full ? "☑" : "☐") + count, 12, FontWeights.SemiBold);
            box.Foreground = full ? AppleGreenBrush : have > 0 ? AppleOrangeBrush : TextSecondaryBrush;
            box.MinWidth = steps ? 46 : 20;
            box.ToolTip = full ? "You have " + (n.Count == 1 ? "it" : "all " + n.Count.ToString("N0")) + ". Click to clear" : "Click when you have " + (n.Count == 1 ? "it" : "all " + n.Count.ToString("N0"));
            if (stash > 0) box.ToolTip = (stash >= n.Count ? "All" : stash.ToString("N0")) + " of these are in your stash" + (full ? "" : ". Click when you have the rest");
            box.Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; Quests.SetHave(n, full ? 0 : n.Count); };
            sp.Children.Add(box);

            if (steps) sp.Children.Add(CreateStepButton("+", n, have + 1, !full));
            return sp;
        }

        private Button CreateStepButton(string sign, QuestItemNeed n, int value, bool enabled)
        {
            Button b = CreateInlineTextButton(sign, 13, FontWeights.Bold);
            b.Width = 20;
            b.Foreground = enabled ? TextPrimaryBrush : TextOffBrush;
            b.IsEnabled = enabled;
            b.Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; Quests.SetHave(n, value); };
            return b;
        }

        private static UIElement WrapItemBlock(UIElement content)
        {
            return new Border { BorderBrush = RowHairlineBrush, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(8, 6, 8, 7), Child = content };
        }

        private void AddItemHeading(string text)
        {
            _bottomListPanel.Children.Add(new TextBlock { Text = text, FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = TextMutedBrush, Margin = new Thickness(8, 9, 8, 1) });
        }

        private void AddItemNote(string text, Brush color)
        {
            _bottomListPanel.Children.Add(new TextBlock { Text = text, FontSize = 10, Foreground = color, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8, 2, 8, 4) });
        }

        // ==================== WHAT TO KEEP ====================

        private bool HasAllItems(QuestInfo q)
        {
            bool any = false;
            foreach (QuestItemNeed n in q.Items)
            {
                if (n.Optional) continue;
                any = true;
                if (Quests.HaveOf(n) < n.Count) return false;
            }
            return any;
        }

        // Without "any medicine" kinds of needs, which would mark almost everything
        private int CountToKeep(string itemId)
        {
            int keep = 0;
            foreach (KeyValuePair<QuestInfo, QuestItemNeed> kv in NeedsFor(itemId))
            {
                if (!kv.Value.IsAnyOfKind && Quests.StatusOf(kv.Key.Id) != "done") keep += kv.Value.Count - Quests.HaveOf(kv.Value);
            }
            return keep;
        }

        // For the price popup: "" when no unfinished quest is waiting for this item
        public string QuestHint(string itemId)
        {
            if (_activeMap == null || string.IsNullOrEmpty(itemId)) return "";
            List<string> names = new List<string>();
            string loose = "";
            foreach (KeyValuePair<QuestInfo, QuestItemNeed> kv in NeedsFor(itemId))
            {
                string status = Quests.StatusOf(kv.Key.Id);
                if (status == "done" || Quests.HaveOf(kv.Value) >= kv.Value.Count) continue;
                if (kv.Value.IsAnyOfKind)
                {
                    if (status == "active") loose = kv.Key.Name;
                }
                else if (!names.Contains(kv.Key.Name)) names.Add(kv.Key.Name);
            }
            if (names.Count == 0) return loose.Length > 0 ? "Counts for " + loose : "";
            string list = names.Count <= 2 ? string.Join(", ", names) : names[0] + " and " + (names.Count - 1) + " more";
            return "Keep " + CountToKeep(itemId).ToString("N0") + " for " + list;
        }

        // In the Tasks list: how many of the quest's items are ready; opens the quest's details
        private Button CreateQuestItemsButton(string questId, string taskKey)
        {
            QuestInfo q;
            if (string.IsNullOrEmpty(questId) || !_activeMap.Quests.TryGetValue(questId, out q) || q.Items.Count == 0 || Quests.StatusOf(questId) == "done") return null;
            int ready = 0;
            foreach (QuestItemNeed n in q.Items) if (Quests.HaveOf(n) >= n.Count) ready++;
            Button b = CreateInlineTextButton(string.Format("Items {0}/{1}", ready, q.Items.Count), 9.5, FontWeights.SemiBold);
            b.Foreground = ready == q.Items.Count ? AppleGreenBrush : AppleBlueBrush;
            b.Margin = new Thickness(8, 0, 0, 0);
            b.ToolTip = "See the items this quest needs and mark the ones you have";
            b.Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; ToggleTaskDetails(taskKey); };
            return b;
        }
    }
}
