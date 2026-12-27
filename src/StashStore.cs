using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace TarkovOverlay
{
    // What the screenshots showed, for one character
    public class StashProfile
    {
        public List<StashItem> Items { get; set; }
        public List<StashBox> Boxes { get; set; }
        public int Rows { get; set; }           // Height of the whole stash
        public List<int> RowsSeen { get; set; }
        public List<int> Unread { get; set; }    // Squares that hold something unknown: row * 10 + column
        public int NextBox { get; set; }
        public DateTime? UpdatedUtc { get; set; }
        public DateTime? ClearedUtc { get; set; } // Older screenshots are not read again
        public List<string> Files { get; set; }  // The screenshots it came from

        public StashProfile()
        {
            Items = new List<StashItem>();
            Boxes = new List<StashBox>();
            RowsSeen = new List<int>();
            Unread = new List<int>();
            Files = new List<string>();
            NextBox = 1;
        }
    }

    // Keeps the items at the place they were seen, so a second picture of the same part replaces it instead of counting twice
    public sealed class StashStore
    {
        private const int Columns = 10;
        private readonly string _path;
        private Dictionary<string, StashProfile> _profiles = new Dictionary<string, StashProfile>();

        public event Action Changed;

        public StashStore(string path)
        {
            _path = path;
            try
            {
                if (File.Exists(path)) _profiles = JsonSerializer.Deserialize<Dictionary<string, StashProfile>>(File.ReadAllText(path)) ?? _profiles;
            }
            catch { }
            // The first version also kept what you wear and carry
            foreach (StashProfile p in _profiles.Values) if (p != null) p.Items.RemoveAll(delegate(StashItem i) { return i.Area == "gear"; });
        }

        public StashProfile Of(string profile)
        {
            StashProfile p;
            if (!_profiles.TryGetValue(profile, out p) || p == null) _profiles[profile] = p = new StashProfile();
            return p;
        }

        public void Clear(string profile)
        {
            _profiles[profile] = new StashProfile { ClearedUtc = DateTime.UtcNow };
            Save();
        }

        public void RemoveBox(string profile, string area)
        {
            StashProfile p = Of(profile);
            p.Boxes.RemoveAll(delegate(StashBox b) { return b.Area == area; });
            p.Items.RemoveAll(delegate(StashItem i) { return i.Area == area; });
            Save();
        }

        public void Save()
        {
            try
            {
                string tmp = _path + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(_profiles));
                File.Move(tmp, _path, true);
            }
            catch { }
            Action handler = Changed;
            if (handler != null) handler();
        }

        // Returns how many squares hold something that is still not known
        public int Add(string profile, StashShot shot, string file = null)
        {
            StashProfile p = Of(profile);
            if (shot.Box != null) AddBox(p, shot);
            int unknown = shot.HasStash ? AddStash(p, shot) : 0;
            if (file != null && !p.Files.Contains(file)) p.Files.Add(file);
            p.UpdatedUtc = DateTime.UtcNow;
            Save();
            return unknown;
        }

        // A correction made by hand stays as long as the same thing is seen in the same place
        private static void KeepCorrection(List<StashItem> old, StashItem now)
        {
            StashItem o = old.Find(delegate(StashItem i)
            {
                return i.ByHand && i.Area == now.Area && i.X == now.X && i.Y == now.Y && i.W == now.W && i.H == now.H;
            });
            if (o == null || o.Ids.Count == 0) return;
            if (now.Ids.Count > 1 && now.Ids.Contains(o.Ids[0])) now.Ids = new List<string>(o.Ids);
            if (now.Fir == "unsure" && o.Fir != "unsure") now.Fir = o.Fir;
            now.ByHand = true;
        }

        private static bool Overlap(StashItem a, StashItem b)
        {
            return a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H;
        }

        private static int AddStash(StashProfile p, StashShot shot)
        {
            List<StashItem> old = p.Items.FindAll(delegate(StashItem i) { return i.Area == "stash"; });
            List<StashItem> seen = shot.Items.FindAll(delegate(StashItem i) { return i.Area == "stash"; });

            // The scroll bar is short, so the row can be one off in the middle of a large stash: known items decide
            int shift = 0, best = -1;
            foreach (int s in new int[] { 0, -1, 1 })
            {
                int same = 0;
                foreach (StashItem i in seen)
                {
                    if (old.Exists(delegate(StashItem o) { return o.X == i.X && o.Y == i.Y + s && o.W == i.W && o.H == i.H && o.Ids.Count > 0 && i.Ids.Contains(o.Ids[0]); })) same++;
                }
                if (same > best + (s == 0 ? 0 : 1)) { best = same; shift = s; }
            }
            if (shot.FirstRow + shift < 0) shift = 0;
            foreach (StashItem i in seen) i.Y += shift;
            // What was seen completely before is better than what now shows only partly
            seen.RemoveAll(delegate(StashItem i)
            {
                return i.Cut && old.Exists(delegate(StashItem o) { return !o.Cut && o.X == i.X && o.Y == i.Y && o.W == i.W && o.Ids.Count > 0 && i.Ids.Contains(o.Ids[0]); });
            });

            int first = shot.FirstRow + shift, last = shot.LastRow + shift;
            foreach (StashItem o in old)
            {
                bool replaced = seen.Exists(delegate(StashItem i) { return Overlap(i, o); });
                bool shown = shot.Items.Exists(delegate(StashItem i) { return i.Cut && i.X == o.X && i.Y == o.Y; });
                if (!replaced && !shown && o.Y >= first && o.Y + o.H - 1 <= last)
                {
                    // Gone, unless its squares still hold something that could not be read this time
                    bool there = true;
                    for (int r = 0; r < o.H; r++) for (int c = 0; c < o.W; c++) there &= shot.Unread.Contains((o.Y + r - shift) * Columns + o.X + c) || shot.Hanging.Contains((o.Y + r - shift) * Columns + o.X + c);
                    replaced = !there;
                }
                if (replaced) p.Items.Remove(o);
            }
            foreach (StashItem i in seen)
            {
                KeepCorrection(old, i);
                p.Items.Add(i);
            }
            // The lower part of an item that was cut off in the picture before
            foreach (StashItem i in p.Items)
            {
                StashItem check = null;
                // The height of a gun depends on its parts, so its lower edge can be further down
                for (int h = i.H; check == null && h < i.H + 3 && i.Area == "stash" && i.Cut && i.Fir == "unsure"; h++) shot.Checks.TryGetValue((i.Y + h - 1 - shift) * Columns + i.X + i.W - 1, out check);
                if (check == null) continue;
                i.Fir = check.Fir;
                i.Needed = check.Needed;
                if (i.Stack && check.Count > 0) i.Count = check.Count;
            }
            p.Rows = p.Rows > 0 && Math.Abs(p.Rows - shot.Rows) <= 1 ? Math.Max(p.Rows, last + 1) : shot.Rows;
            for (int r = first; r <= last; r++) if (!p.RowsSeen.Contains(r)) p.RowsSeen.Add(r);
            p.RowsSeen.RemoveAll(delegate(int r) { return r >= p.Rows; });

            p.Unread.RemoveAll(delegate(int s) { return s / Columns >= first && s / Columns <= last; });
            int unknown = 0;
            foreach (int s in shot.Unread)
            {
                int x = s % Columns, y = s / Columns + shift;
                if (shot.Hanging.Contains(s) || p.Items.Exists(delegate(StashItem i) { return i.Area == "stash" && x >= i.X && x < i.X + i.W && y >= i.Y && y < i.Y + i.H; })) continue;
                unknown++;
                if (!p.Unread.Contains(y * Columns + x)) p.Unread.Add(y * Columns + x);
            }
            p.Unread.RemoveAll(delegate(int s) { return s / Columns >= p.Rows || p.Items.Exists(delegate(StashItem i) { return i.Area == "stash" && s % Columns >= i.X && s % Columns < i.X + i.W && s / Columns >= i.Y && s / Columns < i.Y + i.H; }); });
            return unknown;
        }

        private static void AddBox(StashProfile p, StashShot shot)
        {
            // The same container again when most of it is where it was; otherwise it is another one of that kind
            StashBox box = null;
            foreach (StashBox b in p.Boxes)
            {
                if (b.ItemId != shot.Box.ItemId) continue;
                List<StashItem> inside = p.Items.FindAll(delegate(StashItem i) { return i.Area == b.Area; });
                int same = 0;
                foreach (StashItem i in shot.Items) if (inside.Exists(delegate(StashItem o) { return o.X == i.X && o.Y == i.Y && o.Ids[0] == i.Ids[0]; })) same++;
                if (same * 2 >= Math.Min(inside.Count, shot.Items.Count)) { box = b; break; }
            }
            List<StashItem> old = new List<StashItem>();
            if (box == null)
            {
                int n = 1;
                foreach (StashBox b in p.Boxes) if (b.ItemId == shot.Box.ItemId) n++;
                box = new StashBox { Area = "box:" + p.NextBox++, ItemId = shot.Box.ItemId, Name = shot.Box.Name + (n > 1 ? " " + n : "") };
                p.Boxes.Add(box);
            }
            else
            {
                old = p.Items.FindAll(delegate(StashItem i) { return i.Area == box.Area; });
                p.Items.RemoveAll(delegate(StashItem i) { return i.Area == box.Area; });
            }
            foreach (StashItem i in shot.Items)
            {
                i.Area = box.Area;
                KeepCorrection(old, i);
                p.Items.Add(i);
            }
        }

        // ==================== QUESTS ====================

        // How many items of the stash go to each quest need. Active quests come first, and one item never counts for two quests.
        public static Dictionary<string, int> Share(List<StashItem> items, List<QuestInfo> questsInOrder)
        {
            Dictionary<string, int> fir = new Dictionary<string, int>(), other = new Dictionary<string, int>(), result = new Dictionary<string, int>();
            foreach (StashItem i in items)
            {
                // Until it is confirmed, "not sure" counts as not found in raid
                Dictionary<string, int> pool = i.Fir == "yes" ? fir : other;
                int n;
                string key = string.Join(" ", i.Ids);
                pool.TryGetValue(key, out n);
                pool[key] = n + i.Count;
            }
            // Needs that only take found-in-raid items choose first, and "any medicine" takes what is left
            foreach (bool any in new bool[] { false, true })
            {
                foreach (bool raid in new bool[] { true, false })
                {
                    foreach (QuestInfo q in questsInOrder)
                    {
                        foreach (QuestItemNeed need in q.Items)
                        {
                            if (need.IsAnyOfKind != any || need.FoundInRaid != raid) continue;
                            bool keeps = need.Kind == "key" || need.Kind == "find";
                            int have = Take(other, need, raid ? 0 : need.Count, keeps);
                            have += Take(fir, need, need.Count - have, keeps);
                            if (have > 0) result[need.Id] = have;
                        }
                    }
                }
            }
            return result;
        }

        private static int Take(Dictionary<string, int> pool, QuestItemNeed need, int wanted, bool keeps)
        {
            int got = 0;
            foreach (string key in new List<string>(pool.Keys))
            {
                if (got >= wanted) break;
                int n = pool[key];
                // When it is not certain which item it is, all possible ones must be fine for the quest
                if (n <= 0 || !Array.TrueForAll(key.Split(' '), need.ItemIds.Contains)) continue;
                int take = Math.Min(n, wanted - got);
                if (!keeps) pool[key] = n - take;
                got += take;
            }
            return got;
        }
    }
}
