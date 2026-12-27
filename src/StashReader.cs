using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace TarkovOverlay
{
    // One item as seen in an inventory screenshot
    public class StashItem
    {
        public string Area { get; set; } // "stash", "gear" or "box:<number>"
        public int X { get; set; }       // Column and row; for "gear" the place in the panel in pixels
        public int Y { get; set; }
        public int W { get; set; }       // Size in cells
        public int H { get; set; }
        public string Text { get; set; } // The short name on the picture
        public List<string> Ids { get; set; } // Which item it is, or the possible ones when it is not certain
        public int Count { get; set; }
        public string Fir { get; set; }  // Found in raid: "yes", "no" or "unsure"
        public bool Needed { get; set; } // Yellow checkmark: a quest you have now wants it
        public bool ByHand { get; set; } // Corrected by the player

        public StashItem()
        {
            Ids = new List<string>();
            Count = 1;
            Fir = "no";
        }
    }

    public class StashBox
    {
        public string Area { get; set; }
        public string ItemId { get; set; }
        public string Name { get; set; }
    }

    public class StashShot
    {
        public string Problem; // Set when nothing could be used
        public List<StashItem> Items = new List<StashItem>();
        public StashBox Box;   // An open container; the rest of the picture is then ignored, because the window covers it
        public bool HasStash, HasGear;
        public int Rows, FirstRow, LastRow; // Stash rows that are completely in view
        public int GearFrom, GearTo;
        public HashSet<int> Unread = new HashSet<int>(); // Stash squares with something on them that was not read: row * 10 + column
        public HashSet<int> Hanging = new HashSet<int>(); // The unread squares of items that start above the picture
        public int CutOff;     // Items partly outside the picture
    }

    // Reads the character screen from Tarkov's own screenshots. Uses only the picture.
    public sealed class StashReader : IDisposable
    {
        private const int Columns = 10;
        private const double Cell = 84; // All sizes are for a 1440 pixels high picture
        private static readonly Rectangle GearPanel = new Rectangle(16, 67, 1610, 1199);
        private static readonly Rectangle StashPanel = new Rectangle(1687, 105, 841, 1157);
        private static readonly HashSet<string> WornHeads = new HashSet<string> {
            "EARPIECE", "HEADWEAR", "FACECOVER", "ARMBAND", "BODYARMOR", "EYEWEAR", "DOGTAG", "ONSLING", "HOLSTER", "ONBACK", "SHEATH", "SCABBARD", "TACTICALRIG", "BACKPACK", "POUCHES", "SECURECONTAINER" };

        private readonly HoverOcrScanner _scanner = new HoverOcrScanner();
        private readonly Dictionary<string, float[]> _pictures = new Dictionary<string, float[]>();
        private readonly object _lock = new object();

        private List<FleaItemResult> _items;
        private Dictionary<string, List<FleaItemResult>> _byShortName;

        internal Action<string> Log; // For tests

        private Pixels _px;
        private double _k;
        private int _faint = 62; // The frame of an item is at least this bright
        private int _shift; // Extra width of a screen wider than 16:9

        private class Phrase
        {
            public string Text;
            public Rectangle Box;
            public List<string> Readings = new List<string>();
        }

        private class Found
        {
            public Phrase Name;
            public Rectangle Box;
            public int W, H;
            public bool Cut;
        }

        public bool IsAvailable
        {
            get { return _scanner.IsAvailable; }
        }

        public StashShot Read(string path, List<FleaItemResult> items)
        {
            lock (_lock)
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                using (Bitmap full = Open(fs))
                {
                    try
                    {
                        _faint = full.Height >= 1300 ? 62 : 50;
                        if (full.Height >= 1300 || full.Height < 900) return Read(full, items);
                        // Small text is read better after enlarging, and everything is then as on a 1440p screen
                        using (Bitmap large = new Bitmap((int)Math.Round(full.Width * 1440.0 / full.Height), 1440, PixelFormat.Format32bppArgb))
                        {
                            using (Graphics g = Graphics.FromImage(large))
                            {
                                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                                g.DrawImage(full, 0, 0, large.Width, large.Height);
                            }
                            return Read(large, items);
                        }
                    }
                    finally { _px = null; }
                }
            }
        }

        private static Bitmap Open(FileStream fs)
        {
            try { return new Bitmap(fs); }
            catch (ArgumentException) { throw new IOException("Not completely written yet"); }
        }

        private int Px(double v) { return (int)Math.Round(v * _k); }

        private Rectangle Scale(Rectangle r, int shift)
        {
            return new Rectangle(Px(r.X) + shift, Px(r.Y), Px(r.Width), Px(r.Height));
        }

        private StashShot Read(Bitmap full, List<FleaItemResult> items)
        {
            StashShot shot = new StashShot();
            Index(items);
            _k = full.Height / 1440.0;
            _shift = full.Width - Px(2560);
            if (_shift < -2 || full.Height < 900)
            {
                shot.Problem = "This screen size cannot be read.";
                return shot;
            }
            _px = new Pixels(full);
            Rectangle stash = Scale(StashPanel, _shift), gear = Scale(GearPanel, 0);

            List<Phrase> phrases = new List<Phrase>();
            Rectangle everything = Rectangle.FromLTRB(gear.Left, gear.Top, Math.Min(full.Width, stash.Right + Px(8)), Math.Min(full.Height, gear.Bottom + 4));
            using (Bitmap part = full.Clone(everything, PixelFormat.Format32bppArgb))
            {
                int scale = Math.Max(1, Math.Min(3, (int)Math.Round(2880.0 / full.Height)));
                AddWords(phrases, part, false, scale, everything.Location);
                AddWords(phrases, part, true, scale, everything.Location);
                if (scale < 3)
                {
                    AddWords(phrases, part, false, scale + 1, everything.Location);
                    AddWords(phrases, part, true, scale + 1, everything.Location);
                }
            }

            bool character = phrases.Exists(delegate(Phrase p)
            {
                string t = Letters(p.Text);
                return t == "TACTICALRIG" || t == "BACKPACK" || t == "POCKETS" || t == "EARPIECE" || t == "HEADWEAR" || t == "SPECIALSLOTS";
            });

            Rectangle boxGrid;
            FleaItemResult container = FindOpenContainer(phrases, out boxGrid);
            if (container == null && !character)
            {
                shot.Problem = "Not a picture of your character screen, so it was skipped.";
                return shot;
            }

            List<Found> found = new List<Found>();
            foreach (Phrase p in phrases)
            {
                bool inStash = p.Box.Left >= stash.Left && p.Box.Right <= stash.Right + 2;
                Rectangle panel = container != null ? boxGrid : inStash ? stash : gear;
                if (!panel.Contains(p.Box.Left + p.Box.Width / 2, p.Box.Top + p.Box.Height / 2)) continue;
                Found f = Measure(p, panel);
                if (f == null)
                {
                    if (Log != null) Log("no corner " + string.Join("/", p.Readings) + " " + p.Box);
                    continue;
                }
                if (found.Exists(delegate(Found o) { return Math.Abs(o.Box.Right - f.Box.Right) < Px(12) && Math.Abs(o.Box.Top - f.Box.Top) < Px(12); })) continue;
                found.Add(f);
            }

            if (container != null)
            {
                shot.Box = new StashBox { ItemId = container.Id, Name = container.Name };
                foreach (Found f in found)
                {
                    StashItem it = Identify(f, phrases, full);
                    if (it == null) continue;
                    it.Area = "box";
                    it.X = (int)Math.Round((f.Box.Left - boxGrid.Left) / (Cell * _k));
                    it.Y = (int)Math.Round((f.Box.Top - boxGrid.Top) / (Cell * _k));
                    shot.Items.Add(it);
                }
                return shot;
            }

            ReadStash(shot, found, phrases, full, stash);
            ReadGear(shot, found, phrases, full, gear, stash);
            return shot;
        }

        // ==================== TEXT ====================

        private void AddWords(List<Phrase> phrases, Bitmap part, bool contrast, int scale, Point origin)
        {
            Phrase open = null;
            int line = -1;
            foreach (OcrWordBox w in _scanner.RecognizeWords(part, contrast, scale))
            {
                Rectangle r = w.Bounds;
                r.Offset(origin);
                bool joins = open != null && w.Line == line && r.Left - open.Box.Right < Math.Max(Px(9), open.Box.Height * 0.9)
                    && r.Left > open.Box.Left && !BorderBetween(open.Box.Right, r.Left, r.Top, r.Bottom);
                if (joins)
                {
                    open.Text += " " + w.Text;
                    open.Box = Rectangle.Union(open.Box, r);
                }
                else
                {
                    AddPhrase(phrases, open);
                    open = new Phrase { Text = w.Text, Box = r };
                }
                line = w.Line;
            }
            AddPhrase(phrases, open);
        }

        // Several passes read the same text; all readings are kept, because one of them may be the item's exact name
        private void AddPhrase(List<Phrase> phrases, Phrase p)
        {
            if (p == null) return;
            foreach (Phrase o in phrases)
            {
                if (Math.Abs(o.Box.Right - p.Box.Right) > Px(6) || Math.Abs(o.Box.Top - p.Box.Top) > Px(6)) continue;
                if (!o.Readings.Contains(p.Text)) o.Readings.Add(p.Text);
                if (p.Box.Left < o.Box.Left) o.Box = Rectangle.Union(o.Box, p.Box);
                return;
            }
            p.Readings.Add(p.Text);
            phrases.Add(p);
        }

        private bool BorderBetween(int left, int right, int top, int bottom)
        {
            for (int x = left; x <= right; x++) if (VLine(x, top - Px(2), bottom + Px(8), 0)) return true;
            return false;
        }

        // Only letters, for headings
        private static string Letters(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in s.ToUpperInvariant()) if (c >= 'A' && c <= 'Z') sb.Append(c);
            return sb.ToString();
        }

        // Letters and digits that text recognition mixes up become the same character
        private static string Fold(string s)
        {
            StringBuilder sb = new StringBuilder(s.Length);
            foreach (char raw in s.ToUpperInvariant())
            {
                char c = raw;
                if (c == 'O' || c == 'Q' || c == 'Ø') c = '0';
                else if (c == 'I' || c == 'L' || c == '|' || c == '!') c = '1';
                else if (c == 'Z') c = '2';
                else if (c == 'S') c = '5';
                else if (c == 'B') c = '8';
                if (char.IsLetterOrDigit(c)) sb.Append(c);
            }
            return sb.ToString();
        }

        private static string Digits(string s)
        {
            return s.Replace('Ø', '0').Replace('ø', '0').Replace('O', '0').Replace('o', '0').Replace('l', '1').Replace('I', '1').Replace('|', '1').Replace("'", "").Replace(",", "").Replace(" ", "");
        }

        // ==================== LINES AND CELLS ====================

        private bool VLine(int x, int y0, int y1, int slack)
        {
            for (int o = 0; o <= slack; o++)
            {
                if (LineAt(x + o, y0, y1, true) || (o > 0 && LineAt(x - o, y0, y1, true))) return true;
            }
            return false;
        }

        private bool HLine(int y, int x0, int x1, int slack)
        {
            for (int o = 0; o <= slack; o++)
            {
                if (LineAt(y + o, x0, x1, false) || (o > 0 && LineAt(y - o, x0, x1, false))) return true;
            }
            return false;
        }

        // The frame of an item is brighter than both sides of it; lines inside an item or between empty squares are much fainter
        private bool LineAt(int at, int from, int to, bool vertical)
        {
            int side = Math.Max(3, Px(4)), hits = 0, n = 0;
            for (int i = from; i <= to; i += 2)
            {
                n++;
                int c = vertical ? _px.Max(at, i) : _px.Max(i, at);
                if (c < _faint) continue;
                int a = vertical ? _px.Max(at - side, i) : _px.Max(i, at - side);
                int b = vertical ? _px.Max(at + side, i) : _px.Max(i, at + side);
                if (c > Math.Min(a, b) + 14 && c + 25 > Math.Max(a, b)) hits++;
            }
            return n > 0 && hits >= n * 0.6;
        }

        // The name is in the top right corner of its item. Null when there is no such corner, so the text is something else.
        private Found Measure(Phrase name, Rectangle panel)
        {
            int cell = Px(Cell), right = -1, top = -1;
            for (int y = name.Box.Top - 1; y >= name.Box.Top - Px(8); y--)
            {
                if (HLine(y, name.Box.Right - Px(55), name.Box.Right, 0)) { top = y; break; }
            }
            if (top < 0) return null;
            for (int x = name.Box.Right - Px(3); x <= name.Box.Right + Px(8); x++)
            {
                if (VLine(x, top + Px(3), top + Px(56), 0)) { right = x; break; }
            }
            if (right < 0) return null;

            Found f = new Found { Name = name };
            int left = -1, bottom = -1, slack = Math.Max(2, Px(5));
            for (int k = 1; k <= 14 && left < 0; k++)
            {
                int x = right - (int)Math.Round(k * Cell * _k);
                if (x < panel.Left - slack) break;
                int low = Math.Min(panel.Bottom, top + Px(56));
                for (int o = 0; o <= slack && left < 0; o++)
                {
                    // The number of a quick slot can cover the upper part
                    if (LineAt(x - o, top + Px(3), low, true) || LineAt(x - o, top + Px(28), Math.Min(panel.Bottom, top + Px(78)), true)) left = x - o;
                    else if (LineAt(x + o, top + Px(3), low, true) || LineAt(x + o, top + Px(28), Math.Min(panel.Bottom, top + Px(78)), true)) left = x + o;
                }
                f.W = k;
            }
            if (left < 0) return null;
            for (int k = 1; k <= 14 && bottom < 0; k++)
            {
                int y = top + (int)Math.Round(k * Cell * _k);
                f.H = k;
                if (y > panel.Bottom + slack) { f.Cut = true; bottom = panel.Bottom; break; }
                for (int o = 0; o <= slack && bottom < 0; o++)
                {
                    if (LineAt(y - o, right - cell + Px(6), right - Px(4), false)) bottom = y - o;
                    else if (LineAt(y + o, right - cell + Px(6), right - Px(4), false)) bottom = y + o;
                }
                // Slots for an armband and a dogtag are lower than a cell
                if (k == 1 && bottom < 0 && LineAt(top + Px(62), right - cell, right - Px(4), false)) bottom = top + Px(62);
            }
            if (bottom < 0) return null;
            f.Box = Rectangle.FromLTRB(left, top, right, bottom);
            return f;
        }

        private FleaItemResult FindOpenContainer(List<Phrase> phrases, out Rectangle grid)
        {
            grid = Rectangle.Empty;
            foreach (Phrase p in phrases)
            {
                foreach (string reading in p.Readings)
                {
                    string text = Fold(reading);
                    if (text.Length < 4) continue;
                    foreach (FleaItemResult c in _items)
                    {
                        if (c.GridWidth == 0 || (Similar(text, Fold(c.Name)) < 0.85 && text != Fold(c.ShortName))) continue;
                        if (FindGridBelow(p.Box, c, out grid)) return c;
                    }
                }
            }
            return null;
        }

        // An open container is a window: its title, and below it a frame as large as the container's inside
        private bool FindGridBelow(Rectangle title, FleaItemResult c, out Rectangle grid)
        {
            grid = Rectangle.Empty;
            int w = (int)Math.Round(c.GridWidth * Cell * _k), h = (int)Math.Round(c.GridHeight * Cell * _k), slack = Px(5);
            for (int y = title.Bottom; y < title.Bottom + Px(70); y++)
            {
                if (!HLine(y, title.Left, title.Left + Px(60), 0)) continue;
                for (int x = title.Left + Px(20); x > title.Left - Px(80); x--)
                {
                    int edges = VLine(x, y + Px(4), y + Math.Min(h, Px(160)), 0) ? 1 : 0;
                    if (edges == 0 && !VLine(x + w, y + Px(4), y + Math.Min(h, Px(160)), 0)) continue;
                    if (edges == 1 && VLine(x + w, y + Px(4), y + Math.Min(h, Px(160)), slack)) edges = 2;
                    if (edges < 2 && !HLine(y + h, x + Px(4), x + Math.Min(w, Px(160)), slack)) continue;
                    grid = new Rectangle(x, y, w + slack, h + slack);
                    return true;
                }
            }
            return false;
        }

        // ==================== PANELS ====================

        // Where the panel is scrolled to: 0 = top. Length is the height of everything in it, in pixels.
        private void ReadScrollBar(int x, Rectangle panel, out double offset, out double length)
        {
            int from = -1, to = -1;
            for (int y = panel.Top; y < panel.Bottom; y++)
            {
                if (_px.Min(x, y) < 120)
                {
                    if (from >= 0 && to - from > Px(20)) break;
                    from = to = -1;
                    continue;
                }
                if (from < 0) from = y;
                to = y;
            }
            offset = 0;
            length = panel.Height;
            if (from < 0 || to - from < Px(20)) return;
            double thumb = to - from + 1, track = panel.Height;
            if (thumb > track - 3) return;
            length = track * track / thumb;
            offset = Math.Max(0, Math.Min(1, (from - panel.Top) / (track - thumb))) * (length - track);
        }

        private void ReadStash(StashShot shot, List<Found> all, List<Phrase> phrases, Bitmap full, Rectangle stash)
        {
            // The first of the buttons beside the stash is lit while no filter hides items
            int lit = 0, n = 0;
            for (int x = Px(1646) + _shift; x < Px(1676) + _shift; x++) { lit += _px.Max(x, Px(111)); n++; }
            if (lit / n < 90) { shot.Problem = "A filter is on in your stash (the buttons left of it), so only your gear was read."; return; }

            double cell = Cell * _k, offset, length;
            List<Found> found = all.FindAll(delegate(Found f) { return f.Box.Left >= stash.Left - Px(6); });
            if (found.Count == 0) return;
            // All items share one grid: the most common distance from a cell line is the grid's
            int[] votes = new int[(int)Math.Ceiling(cell) + 1];
            foreach (Found f in found) votes[(int)Math.Round((f.Box.Top - stash.Top) % cell)]++;
            int phase = 0, best = -1;
            for (int i = 0; i < votes.Length; i++)
            {
                int v = votes[i] * 2 + votes[(i + 1) % votes.Length] + votes[(i + votes.Length - 1) % votes.Length];
                if (v > best) { best = v; phase = i; }
            }

            ReadScrollBar(Px(2536) + _shift, stash, out offset, out length);
            int rows = (int)Math.Round(length / cell);
            if (length > stash.Height) offset *= (rows * cell - stash.Height) / (length - stash.Height);
            int firstRow = (int)Math.Round((offset + phase) / cell); // The first row whose top line is in view
            int visible = (int)Math.Floor((stash.Height - phase + Px(4)) / cell);
            shot.HasStash = true;
            shot.Rows = Math.Max(rows, firstRow + visible);
            shot.FirstRow = firstRow;
            shot.LastRow = firstRow + visible - 1;

            HashSet<int> covered = new HashSet<int>();
            foreach (Found f in found)
            {
                if (f.Cut) { shot.CutOff++; continue; }
                int col = (int)Math.Round((f.Box.Left - stash.Left) / cell), row = (int)Math.Round((f.Box.Top - stash.Top - phase) / cell);
                if (Math.Abs(f.Box.Top - stash.Top - phase - row * cell) > Px(7) || col < 0 || col + f.W > Columns) continue;
                StashItem it = Identify(f, phrases, full);
                col = (int)Math.Round((f.Box.Left - stash.Left) / cell);
                for (int r = 0; r < f.H; r++) for (int c = 0; c < f.W; c++) covered.Add((row + r) * Columns + col + c);
                if (it == null)
                {
                    for (int r = 0; r < f.H; r++) for (int c = 0; c < f.W; c++) shot.Unread.Add((firstRow + row + r) * Columns + col + c);
                    continue;
                }
                it.Area = "stash";
                it.X = col;
                it.Y = firstRow + row;
                shot.Items.Add(it);
            }

            // Squares that hold something without a readable name; the ones that hang over the top edge belong to cut-off items
            HashSet<int> full2 = new HashSet<int>();
            int from = phase > Px(20) ? -1 : 0;
            for (int row = from; row < visible; row++)
            {
                for (int col = 0; col < Columns; col++)
                {
                    int top = stash.Top + phase + (int)Math.Round(row * cell);
                    Rectangle r = Rectangle.FromLTRB(stash.Left + (int)Math.Round(col * cell), Math.Max(stash.Top, top), stash.Left + (int)Math.Round((col + 1) * cell), top + (int)cell);
                    if (!covered.Contains(row * Columns + col) && IsOccupied(r)) full2.Add((row + 1) * Columns + col);
                }
            }
            HashSet<int> hanging = new HashSet<int>();
            for (int col = 0; from < 0 && col < Columns; col++)
            {
                for (int row = 0; row <= visible && full2.Contains(row * Columns + col); row++)
                {
                    hanging.Add(row * Columns + col);
                    int line = stash.Top + phase + (int)Math.Round(row * cell), x = stash.Left + (int)Math.Round(col * cell);
                    if (HLine(line, x + Px(8), x + (int)cell - Px(8), Px(3))) break; // Its bottom edge
                }
            }
            if (hanging.Count > 0) shot.CutOff++;
            foreach (int s in full2)
            {
                int row = s / Columns - 1 + firstRow;
                if (row >= 0) shot.Unread.Add(row * Columns + s % Columns);
            }
            foreach (int s in hanging) shot.Hanging.Add((s / Columns - 1 + firstRow) * Columns + s % Columns);
        }

        // Empty squares are dark and even
        private bool IsOccupied(Rectangle r)
        {
            int m = Px(7), n = 0;
            double sum = 0, squares = 0;
            for (int y = r.Top + m; y < r.Bottom - m; y += 2)
            {
                for (int x = r.Left + m; x < r.Right - m; x += 2)
                {
                    int v = _px.Max(x, y);
                    sum += v;
                    squares += v * v;
                    n++;
                }
            }
            if (n < 20) return false;
            double mean = sum / n;
            return mean > 48 || squares / n - mean * mean > 64;
        }

        private void ReadGear(StashShot shot, List<Found> all, List<Phrase> phrases, Bitmap full, Rectangle gear, Rectangle stash)
        {
            double offset, length;
            ReadScrollBar(Px(1627), gear, out offset, out length);
            shot.HasGear = true;
            shot.GearFrom = (int)Math.Round(offset / _k);
            shot.GearTo = (int)Math.Round((offset + gear.Height) / _k);
            foreach (Found f in all)
            {
                if (f.Box.Left >= stash.Left - Px(6)) continue;
                if (f.Cut) { shot.CutOff++; continue; }
                StashItem it = Identify(f, phrases, full);
                if (it == null) continue;
                it.Area = "gear";
                it.X = (int)Math.Round(f.Box.Left / _k);
                it.Y = (int)Math.Round((f.Box.Top - gear.Top + offset) / _k);
                shot.Items.Add(it);
            }
        }

        // ==================== WHICH ITEM ====================

        private void Index(List<FleaItemResult> items)
        {
            if (_items == items) return;
            _items = items;
            _byShortName = new Dictionary<string, List<FleaItemResult>>();
            foreach (FleaItemResult i in items)
            {
                string key = Fold(i.ShortName);
                if (key.Length == 0) continue;
                List<FleaItemResult> same;
                if (!_byShortName.TryGetValue(key, out same)) _byShortName[key] = same = new List<FleaItemResult>();
                same.Add(i);
            }
        }

        private List<FleaItemResult> Named(Phrase p, out bool exact)
        {
            exact = true;
            List<FleaItemResult> list;
            foreach (string r in p.Readings) if (_byShortName.TryGetValue(Fold(r), out list)) return new List<FleaItemResult>(list);
            exact = false;
            list = new List<FleaItemResult>();
            foreach (string r in p.Readings)
            {
                string text = Fold(r);
                if (text.Length < 4) continue;
                foreach (KeyValuePair<string, List<FleaItemResult>> kv in _byShortName)
                {
                    // Long names are cut off at the edge of the item
                    bool cut = text.Length >= 6 && kv.Key.StartsWith(text, StringComparison.Ordinal);
                    if (cut || (text.Length >= 5 && Math.Abs(kv.Key.Length - text.Length) <= 1 && Similar(text, kv.Key) >= 1.0 - 1.01 / text.Length)) list.AddRange(kv.Value);
                }
                if (list.Count > 0) break;
            }
            return list;
        }

        private StashItem Identify(Found f, List<Phrase> phrases, Bitmap full)
        {
            int nameLight = 0;
            for (int y = f.Name.Box.Top; y < f.Name.Box.Bottom; y++) for (int x = f.Name.Box.Left; x < f.Name.Box.Right; x++) nameLight = Math.Max(nameLight, _px.Min(x, y));
            if (nameLight < 135) return null; // A locked slot shows its item greyed out

            string head = null, calibreText = "";
            bool calibre = false, uses = false;
            int number = 0;
            foreach (Phrase p in phrases)
            {
                int middle = p.Box.Top + p.Box.Height / 2;
                if (p.Box.Left >= f.Box.Left - 2 && p.Box.Left < f.Box.Left + Px(14) && middle > f.Box.Top - Px(28) && middle < f.Box.Top - Px(5) && WornHeads.Contains(Letters(p.Text))) head = Letters(p.Text);
                if (p == f.Name || !f.Box.Contains(p.Box.Left + p.Box.Width / 2, middle)) continue;
                bool atBottom = p.Box.Bottom > f.Box.Bottom - Px(12);
                foreach (string r in p.Readings)
                {
                    Match cal = Regex.Match(Digits(r), "^[0-9g]{1,4}x[0-9]{2}");
                    if (cal.Success && calibreText.Length == 0) calibreText = cal.Value.Replace('g', '9');
                    if (atBottom && p.Box.Left < f.Box.Left + Px(10) && Regex.IsMatch(r, "[0-9g][xX][0-9S]{2}|^\\.?[0-9]{2,3} ?[A-Za-z]{2}")) calibre = true;
                    if (!atBottom || p.Box.Right < f.Box.Right - Px(12)) continue;
                    string d = Digits(r);
                    if (Regex.IsMatch(d, "[0-9]*/[0-9]+$")) uses = true;
                    else if (number == 0 && Regex.IsMatch(d, "^[0-9]{1,7}$")) int.TryParse(d, out number);
                }
            }
            if (head == "DOGTAG") return null; // Your own
            bool worn = head != null, gun = calibre || head == "ONSLING" || head == "ONBACK" || head == "HOLSTER";

            StashItem it = new StashItem { Text = f.Name.Text, W = f.W, H = f.H };
            bool exact, dogtag = false;
            List<FleaItemResult> named = Named(f.Name, out exact);
            List<FleaItemResult> options = named.FindAll(delegate(FleaItemResult i)
            {
                if (i.IsGun) return gun;
                if (gun) return false;
                return worn || (i.Width == f.W && i.Height == f.H) || (i.Width == f.H && i.Height == f.W);
            });
            if (options.Count == 0 && exact && !gun)
            {
                // Something in the picture looked like the item's edge: try the size the item should have
                foreach (FleaItemResult i in named)
                {
                    if (i.IsGun || i.Slots == 1 || !(HasSize(f, i.Width, i.Height) || HasSize(f, i.Height, i.Width))) continue;
                    options.Add(i);
                    it.W = f.W;
                    it.H = f.H;
                    break;
                }
            }
            if (options.Count == 0 && f.W > 1)
            {
                options = named.FindAll(delegate(FleaItemResult i) { return i.IsGun; }); // Its calibre was not read
                gun = options.Count > 0;
            }
            // Special slots show larger items in one square
            if (options.Count == 0 && exact && f.Box.Right < Px(GearPanel.Right) && f.W == 1 && f.H == 1) { worn = true; options = named.FindAll(delegate(FleaItemResult i) { return !i.IsGun; }); }
            // Only loose ammo and money have a plain number, boxes of the same ammo do not
            if (number > 1 && !uses && options.Exists(delegate(FleaItemResult i) { return i.StackMax > 1; })) options.RemoveAll(delegate(FleaItemResult i) { return i.StackMax <= 1; });
            if (gun)
            {
                if (calibreText.Length > 0)
                {
                    List<FleaItemResult> fits = options.FindAll(delegate(FleaItemResult i) { return i.Name.Replace(".", "").Contains(calibreText); });
                    if (fits.Count > 0) options = fits;
                }
                // A gun you changed still has its own name; ready-made builds have theirs
                List<FleaItemResult> plain = options.FindAll(delegate(FleaItemResult i) { return !i.IsPreset; });
                if (plain.Count > 0) options = plain;
                // What is left are colours of one gun
                options.Sort(delegate(FleaItemResult a, FleaItemResult b) { int c = a.Name.Length.CompareTo(b.Name.Length); return c != 0 ? c : string.CompareOrdinal(a.Id, b.Id); });
                if (options.Count > 1) options.RemoveRange(1, options.Count - 1);
            }
            if (options.Count == 0 && !gun && f.W == 1 && f.H == 1)
            {
                // A dogtag carries its owner's name, which is not kept
                options = _items.FindAll(delegate(FleaItemResult i) { return i.Name.StartsWith("Dogtag", StringComparison.OrdinalIgnoreCase); });
                dogtag = true;
            }
            if (Log != null) Log("item " + string.Join("/", f.Name.Readings) + " " + f.W + "x" + f.H + (worn ? " worn" : "") + (gun ? " gun " + calibreText : "") + " options " + options.Count);
            if (options.Count == 0) return null;

            it.Ids = Rank(f, options, worn, exact, dogtag);
            if (it.Ids.Count == 0) return null;
            if (dogtag) it.Text = "Dogtag";

            FleaItemResult first = options.Find(delegate(FleaItemResult i) { return i.Id == it.Ids[0]; });
            if (first.StackMax > 1 && !uses)
            {
                if (number == 0) number = ReadNumber(full, f.Box);
                it.Count = Math.Max(1, Math.Min(number, first.StackMax));
            }
            ReadCheck(it, f, worn && gun);
            return it;
        }

        private bool HasSize(Found f, int w, int h)
        {
            int left = f.Box.Right - (int)Math.Round(w * Cell * _k), bottom = f.Box.Top + (int)Math.Round(h * Cell * _k), slack = Px(5);
            if (!VLine(left, f.Box.Top + Px(3), f.Box.Top + Px(56), slack) || !HLine(bottom, f.Box.Right - Px(76), f.Box.Right - Px(4), slack)) return false;
            f.W = w;
            f.H = h;
            f.Box = Rectangle.FromLTRB(left, f.Box.Top, f.Box.Right, bottom);
            return true;
        }

        private int ReadNumber(Bitmap full, Rectangle box)
        {
            Rectangle r = Rectangle.FromLTRB(Math.Max(box.Left + 2, box.Right - Px(80)), box.Bottom - Px(24), box.Right - 1, box.Bottom - 1);
            using (Bitmap part = full.Clone(r, PixelFormat.Format32bppArgb))
            {
                foreach (bool contrast in new bool[] { false, true })
                {
                    foreach (OcrWordBox w in _scanner.RecognizeWords(part, contrast, 3))
                    {
                        int n;
                        if (w.Bounds.Right > r.Width - Px(12) && Regex.IsMatch(Digits(w.Text), "^[0-9]{1,7}$") && int.TryParse(Digits(w.Text), out n)) return n;
                    }
                }
            }
            return 0;
        }

        // ==================== PICTURES ====================

        // One ID when it is certain, otherwise the likely ones with the best first
        private List<string> Rank(Found f, List<FleaItemResult> options, bool worn, bool exact, bool dogtag)
        {
            List<string> ids = new List<string>();
            if (options.Count == 1 && exact) { ids.Add(options[0].Id); return ids; }
            if (options.Count > 40) options = options.GetRange(0, 40);
            LoadPictures(options);

            List<KeyValuePair<double, FleaItemResult>> scored = new List<KeyValuePair<double, FleaItemResult>>();
            foreach (FleaItemResult i in options) scored.Add(new KeyValuePair<double, FleaItemResult>(i.IsGun ? 0 : Likeness(f, i, worn), i));
            scored.Sort(delegate(KeyValuePair<double, FleaItemResult> a, KeyValuePair<double, FleaItemResult> b)
            {
                int c = b.Key.CompareTo(a.Key);
                return c != 0 ? c : string.CompareOrdinal(a.Value.Id, b.Value.Id);
            });
            double top = scored[0].Key;
            if (Log != null) Log("rank " + f.Name.Text + " " + string.Join(" | ", scored.ConvertAll(delegate(KeyValuePair<double, FleaItemResult> s) { return s.Key.ToString("0.00") + " " + s.Value.Name; })));
            if (dogtag && top < 0.9) return ids;
            if (!exact && !options[0].IsGun && top < 0.75) return ids;
            bool sure = top >= 0.75 && (scored.Count == 1 || top - scored[1].Key >= 0.08);
            foreach (KeyValuePair<double, FleaItemResult> s in scored)
            {
                if (ids.Count > 0 && (sure || (top >= 0.75 && s.Key < top - 0.15) || (dogtag && s.Key < top - 0.03) || ids.Count == 5)) break;
                ids.Add(s.Value.Id);
            }
            return ids;
        }

        private const int Fine = 16; // Points per cell when comparing

        private double Likeness(Found f, FleaItemResult item, bool worn)
        {
            float[] theirs = Picture(item);
            if (theirs == null) return 0;
            int w = item.Width * Fine, h = item.Height * Fine;
            bool turned = !worn && f.W == item.Height && f.H == item.Width && f.W != f.H;
            Rectangle box = f.Box;
            if (worn)
            {
                // Drawn as large as fits in the slot
                double s = Math.Min(box.Width / (double)w, box.Height / (double)h);
                box = new Rectangle(box.Left + (int)((box.Width - w * s) / 2), box.Top + (int)((box.Height - h * s) / 2), (int)(w * s), (int)(h * s));
            }
            if (turned) { int t = w; w = h; h = t; }

            float[] ours = _px.Shrink(box, w, h);
            if (turned)
            {
                float[] r = new float[theirs.Length];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) for (int c = 0; c < 3; c++) r[(y * w + x) * 3 + c] = theirs[((w - 1 - x) * h + y) * 3 + c];
                theirs = r;
            }
            double best = 0;
            for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) best = Math.Max(best, Correlation(ours, theirs, w, h, dx, dy));
            return best;
        }

        // Leaves out the top and bottom, where the name and the numbers are
        private static double Correlation(float[] a, float[] b, int w, int h, int dx, int dy)
        {
            double ab = 0, aa = 0, bb = 0;
            for (int c = 0; c < 3; c++)
            {
                double sa = 0, sb = 0, sab = 0, saa = 0, sbb = 0;
                int n = 0;
                for (int y = 4; y < h - 4; y++)
                {
                    for (int x = 1; x < w - 1; x++)
                    {
                        double p = a[(y * w + x) * 3 + c], q = b[((y + dy) * w + x + dx) * 3 + c];
                        sa += p; sb += q; sab += p * q; saa += p * p; sbb += q * q;
                        n++;
                    }
                }
                ab += sab - sa * sb / n;
                aa += saa - sa * sa / n;
                bb += sbb - sb * sb / n;
            }
            return aa < 1 || bb < 1 ? 0 : ab / Math.Sqrt(aa * bb);
        }

        private void LoadPictures(List<FleaItemResult> items)
        {
            List<FleaItemResult> missing = items.FindAll(delegate(FleaItemResult i) { return !i.IsGun && !_pictures.ContainsKey(i.Id); });
            if (missing.Count < 2) return;
            System.Threading.Tasks.Parallel.ForEach(missing, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 8 }, delegate(FleaItemResult i) { Picture(i); });
        }

        // The item's picture from tarkov.dev, kept on disk
        private float[] Picture(FleaItemResult item)
        {
            float[] p;
            lock (_pictures) if (_pictures.TryGetValue(item.Id, out p)) return p;
            try
            {
                string dir = Path.Combine(StateStore.GetFolder(), "item-pictures");
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, item.Id + ".webp");
                if (!File.Exists(file)) File.WriteAllBytes(file, Http.GetBytes("https://assets.tarkov.dev/" + item.Id + "-grid-image.webp"));
                using (MemoryStream ms = new MemoryStream(File.ReadAllBytes(file)))
                {
                    System.Windows.Media.Imaging.BitmapSource src = System.Windows.Media.Imaging.BitmapDecoder.Create(ms, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames[0];
                    src = new System.Windows.Media.Imaging.FormatConvertedBitmap(src, System.Windows.Media.PixelFormats.Bgr32, null, 0);
                    byte[] raw = new byte[src.PixelWidth * src.PixelHeight * 4];
                    src.CopyPixels(raw, src.PixelWidth * 4, 0);
                    p = new Pixels(raw, src.PixelWidth, src.PixelHeight).Shrink(new Rectangle(0, 0, src.PixelWidth, src.PixelHeight), item.Width * Fine, item.Height * Fine);
                }
            }
            catch { return null; } // No connection, or Windows cannot open this kind of picture: the player is asked instead
            lock (_pictures) _pictures[item.Id] = p;
            return p;
        }

        // ==================== FOUND IN RAID ====================

        private float[] _check, _shield;
        private int _checkSize;
        private double _checkFor;

        // Tarkov's mark is a ring with a checkmark that sticks out at the top right
        private void DrawCheck()
        {
            if (_check != null && _checkFor == _k) return;
            _checkFor = _k;
            _checkSize = Px(19);
            using (Bitmap b = new Bitmap(_checkSize, _checkSize, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(b))
                using (Pen ring = new Pen(Color.White, (float)(1.6 * _k)), tick = new Pen(Color.White, (float)(2.0 * _k)))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.Black);
                    float k = (float)_k;
                    g.DrawEllipse(ring, 2.9f * k, 4.0f * k, 11.8f * k, 11.8f * k);
                    g.DrawLines(tick, new PointF[] { new PointF(5.8f * k, 8.6f * k), new PointF(8.9f * k, 11.8f * k), new PointF(16.0f * k, 4.6f * k) });
                }
                _check = Lightness(b);
                using (Graphics g = Graphics.FromImage(b))
                using (Pen edge = new Pen(Color.White, (float)(1.6 * _k)))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.Black);
                    float k = (float)_k;
                    g.DrawPolygon(edge, new PointF[] { new PointF(3.3f * k, 3.0f * k), new PointF(15.2f * k, 3.0f * k), new PointF(15.2f * k, 8.5f * k), new PointF(12.6f * k, 13.4f * k), new PointF(9.3f * k, 16.4f * k), new PointF(6.0f * k, 13.4f * k), new PointF(3.3f * k, 8.5f * k) });
                }
                _shield = Lightness(b);
            }
        }

        private static float[] Lightness(Bitmap b)
        {
            Pixels p = new Pixels(b);
            float[] v = new float[b.Width * b.Height];
            for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) v[y * b.Width + x] = p.Max(x, y);
            return v;
        }


        private void ReadCheck(StashItem it, Found f, bool heldGun)
        {
            DrawCheck();
            int s = _checkSize, bestX = 0, bestY = 0;
            double best = 0, shield = 0;
            int left = f.Box.Right - Px(heldGun ? 46 : 28), top = Math.Max(f.Box.Top + Px(18), f.Box.Bottom - Px(heldGun ? 80 : 44));
            for (int y = top; y + s <= f.Box.Bottom + 1; y++)
            {
                for (int x = left; x + s <= f.Box.Right + 1; x++)
                {
                    double c = CheckAt(_check, x, y);
                    shield = Math.Max(shield, CheckAt(_shield, x, y));
                    if (c > best) { best = c; bestX = x; bestY = y; }
                }
            }
            if (Log != null) Log("check " + it.Text + " " + best.ToString("0.00") + " shield " + shield.ToString("0.00"));
            it.Fir = best < shield ? "no" : best >= 0.54 ? "yes" : best >= 0.49 ? "unsure" : "no"; // The shield means insured
            if (it.Fir != "yes") return;
            double r = 0, g = 0, b = 0;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    if (_check[y * s + x] < 200) continue;
                    r += _px.Red(bestX + x, bestY + y);
                    g += _px.Green(bestX + x, bestY + y);
                    b += _px.Blue(bestX + x, bestY + y);
                }
            }
            it.Needed = r > b * 1.5 && g > b * 1.25;
        }

        private double CheckAt(float[] mark, int x0, int y0)
        {
            int s = _checkSize, n = s * s;
            double sa = 0, sb = 0, sab = 0, saa = 0, sbb = 0;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    double p = _px.Max(x0 + x, y0 + y), q = mark[y * s + x];
                    sa += p; sb += q; sab += p * q; saa += p * p; sbb += q * q;
                }
            }
            double va = saa - sa * sa / n, vb = sbb - sb * sb / n;
            return va < n * 60 ? 0 : (sab - sa * sb / n) / Math.Sqrt(va * vb);
        }

        // ==================== HELPERS ====================

        private static double Similar(string a, string b)
        {
            int longest = Math.Max(a.Length, b.Length);
            return longest == 0 ? 0 : 1.0 - (double)ExtractListReader.Distance(a, b) / longest;
        }

        // The picture as plain bytes; Bitmap.GetPixel is too slow for this
        private sealed class Pixels
        {
            private readonly byte[] _b;
            private readonly int _w, _h;

            public Pixels(byte[] bgr32, int w, int h) { _b = bgr32; _w = w; _h = h; }

            public Pixels(Bitmap bmp)
            {
                _w = bmp.Width;
                _h = bmp.Height;
                _b = new byte[_w * _h * 4];
                BitmapData d = bmp.LockBits(new Rectangle(0, 0, _w, _h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                try { for (int y = 0; y < _h; y++) Marshal.Copy(d.Scan0 + y * d.Stride, _b, y * _w * 4, _w * 4); }
                finally { bmp.UnlockBits(d); }
            }

            private int At(int x, int y)
            {
                x = x < 0 ? 0 : x >= _w ? _w - 1 : x;
                y = y < 0 ? 0 : y >= _h ? _h - 1 : y;
                return (y * _w + x) * 4;
            }

            public int Blue(int x, int y) { return _b[At(x, y)]; }
            public int Green(int x, int y) { return _b[At(x, y) + 1]; }
            public int Red(int x, int y) { return _b[At(x, y) + 2]; }
            public int Max(int x, int y) { int i = At(x, y); return Math.Max(_b[i], Math.Max(_b[i + 1], _b[i + 2])); }
            public int Min(int x, int y) { int i = At(x, y); return Math.Min(_b[i], Math.Min(_b[i + 1], _b[i + 2])); }

            public float[] Shrink(Rectangle r, int w, int h)
            {
                float[] o = new float[w * h * 3];
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        float a = 0, b = 0, c = 0;
                        for (int j = 0; j < 4; j++)
                        {
                            for (int i = 0; i < 4; i++)
                            {
                                int p = At(r.Left + (int)((x + (i + 0.5) / 4) * r.Width / w), r.Top + (int)((y + (j + 0.5) / 4) * r.Height / h));
                                a += _b[p]; b += _b[p + 1]; c += _b[p + 2];
                            }
                        }
                        int q = (y * w + x) * 3;
                        o[q] = a / 16; o[q + 1] = b / 16; o[q + 2] = c / 16;
                    }
                }
                return o;
            }
        }

        public void Dispose()
        {
            _scanner.Dispose();
        }
    }
}
