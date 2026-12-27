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
        public string Area { get; set; } // "stash" or "box:<number>"
        public int X { get; set; }       // Column and row
        public int Y { get; set; }
        public int W { get; set; }       // Size in cells
        public int H { get; set; }
        public string Text { get; set; } // The short name on the picture
        public List<string> Ids { get; set; } // Which item it is, or the possible ones when it is not certain
        public int Count { get; set; }
        public string Fir { get; set; }  // Found in raid: "yes", "no" or "unsure"
        public bool Needed { get; set; } // Yellow checkmark: a quest you have now wants it
        public bool ByHand { get; set; } // Corrected by the player
        public bool Cut { get; set; }    // The bottom was outside the picture, with the number and the checkmark
        public bool Stack { get; set; }  // Can have a number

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
        public bool HasStash;
        public int Rows, FirstRow, LastRow; // Stash rows that are completely in view
        public HashSet<int> Unread = new HashSet<int>(); // Stash squares with something on them that was not read: row * 10 + column
        public HashSet<int> Hanging = new HashSet<int>(); // The unread squares of items that start above the picture
        public Dictionary<int, StashItem> Checks = new Dictionary<int, StashItem>(); // Checkmarks of items that start above the picture, by their bottom right square
        public int StacksMissed; // Ammo or money without a readable number, counted as 1
        public int CutOff;     // Items partly outside the picture
    }

    // Reads the character screen from Tarkov's own screenshots. Uses only the picture.
    public sealed class StashReader : IDisposable
    {
        private const int Columns = 10;
        private const double Cell = 84; // All sizes are for a 1440 pixels high picture
        private static readonly Rectangle GearPanel = new Rectangle(16, 67, 1610, 1199);
        private static readonly Rectangle StashPanel = new Rectangle(1687, 105, 841, 1157);
        private static readonly Rectangle ScrollTrack = new Rectangle(2532, 108, 8, 1153);

        private readonly HoverOcrScanner _scanner = new HoverOcrScanner();
        private readonly Dictionary<string, float[]> _pictures = new Dictionary<string, float[]>();
        private readonly object _lock = new object();

        private List<FleaItemResult> _items;
        private Dictionary<string, List<FleaItemResult>> _byShortName;

        internal Action<string> Log; // For tests

        private Pixels _px;
        private double _k;
        private int _stacksMissed;
        private int _faint = 62; // The frame of an item is at least this bright
        private int _thumb; // Length of the scroll bar's handle in the last picture that showed all of it
        private Rectangle _tip; // The name under the mouse; it hides what is below it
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
            public List<FleaItemResult> Known; // From the name under the mouse, which is the full one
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
            _stacksMissed = 0;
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

            List<FleaItemResult> pointed = FindTip(phrases);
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
                if (container == null && !inStash) continue; // What you wear and carry
                Rectangle panel = container != null ? boxGrid : stash;
                if (!panel.Contains(p.Box.Left + p.Box.Width / 2, p.Box.Top + p.Box.Height / 2)) continue;
                Found f = Measure(p, panel);
                if (f == null)
                {
                    if (Log != null) Log("no corner " + string.Join("/", p.Readings) + " " + p.Box);
                    continue;
                }
                if (pointed.Count > 0 && IsPointed(f, pointed)) f.Known = pointed;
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
                shot.StacksMissed = _stacksMissed;
                return shot;
            }

            ReadStash(shot, found, phrases, full, stash, pointed);
            shot.StacksMissed = _stacksMissed;
            return shot;
        }

        // ==================== NAME UNDER THE MOUSE ====================

        // A black box with the full name of the item the mouse is on. Returns the items with that name.
        private List<FleaItemResult> FindTip(List<Phrase> phrases)
        {
            _tip = Rectangle.Empty;
            foreach (Phrase p in phrases)
            {
                int x = p.Box.Left - Px(6), y = p.Box.Top + p.Box.Height / 2;
                if (!IsBlack(x, y) || !IsBlack(p.Box.Right + Px(6), y) || !IsBlack(x, p.Box.Top - Px(5)) || !IsBlack(x, p.Box.Bottom + Px(5))) continue;
                int left = x, right = p.Box.Right + Px(6), top = y, bottom = y;
                while (left > x - Px(60) && IsBlack(left - 1, y)) left--;
                while (right < p.Box.Right + Px(66) && IsBlack(right + 1, y)) right++;
                while (top > y - Px(80) && IsBlack(x, top - 1)) top--;
                while (bottom < y + Px(80) && IsBlack(x, bottom + 1)) bottom++;
                if (left <= x - Px(60) || right >= p.Box.Right + Px(66) || top <= y - Px(80) || bottom >= y + Px(80) || bottom - top < Px(30)) continue;
                List<FleaItemResult> named = new List<FleaItemResult>();
                double best = 0.9;
                foreach (string r in p.Readings)
                {
                    foreach (FleaItemResult i in _items)
                    {
                        double s = Similar(Fold(r), Fold(i.Name));
                        if (s < best || i.IsPreset) continue;
                        if (s > best) named.Clear();
                        best = s;
                        if (!named.Contains(i)) named.Add(i);
                    }
                }
                if (named.Count == 0) continue;
                _tip = Rectangle.FromLTRB(left - 2, top - 2, right + 3, bottom + 3);
                if (Log != null) Log("under the mouse " + string.Join("/", p.Readings) + " " + _tip + " " + named.Count);
                phrases.Remove(p);
                return named;
            }
            return new List<FleaItemResult>();
        }

        private bool IsBlack(int x, int y) { return _px.Max(x, y) <= 8; }

        // The lit squares beside that box are the item, when its own short name is hidden
        private Found UnderMouse(List<FleaItemResult> named, Rectangle stash, int phase, int rows, HashSet<int> covered)
        {
            Rectangle near = Rectangle.Inflate(_tip, Px(Cell), Px(Cell)), box = Rectangle.Empty;
            int left = Columns, right = -1, top = rows, bottom = -1, n = 0;
            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < Columns; col++)
                {
                    Rectangle r = Square(stash, phase, row, col);
                    if (covered.Contains(row * Columns + col) || !IsLit(r) || (n == 0 && !near.IntersectsWith(r))) continue;
                    left = Math.Min(left, col); right = Math.Max(right, col);
                    top = Math.Min(top, row); bottom = Math.Max(bottom, row);
                    box = n++ == 0 ? r : Rectangle.Union(box, r);
                }
            }
            int w = right - left + 1, h = bottom - top + 1;
            if (Log != null) Log("lit " + n + " " + box);
            if (n == 0 || !named.Exists(delegate(FleaItemResult i) { return !i.IsGun && ((i.Width == w && i.Height == h) || (i.Width == h && i.Height == w)); })) return null;
            Phrase name = new Phrase { Text = named[0].ShortName, Box = Rectangle.Inflate(_tip, -Px(12), -Px(12)) };
            name.Readings.Add(named[0].ShortName);
            return new Found { Name = name, Box = box, W = w, H = h, Known = named };
        }

        // The mouse is on this item, so its full name is known. Other items can have the same short name.
        private bool IsPointed(Found f, List<FleaItemResult> named)
        {
            int cell = Px(Cell);
            if (!IsLit(new Rectangle(f.Box.Right - cell, f.Box.Top, cell, cell))) return false;
            return named.Exists(delegate(FleaItemResult i)
            {
                if (i.IsGun || !f.Name.Readings.Exists(delegate(string t) { return Fold(t) == Fold(i.ShortName); })) return false;
                foreach (int w in new int[] { i.Width, i.Height })
                {
                    Rectangle r = new Rectangle(f.Box.Right - w * cell, f.Box.Top, w * cell, i.Width * i.Height / w * cell);
                    if (Rectangle.Inflate(r, Px(30), Px(30)).IntersectsWith(_tip)) return true;
                }
                return false;
            });
        }

        // The corners show the background
        private bool IsLit(Rectangle r)
        {
            int seen = 0, lit = 0, m = Px(6);
            foreach (Point p in new Point[] { new Point(r.Left + m, r.Top + m), new Point(r.Right - m, r.Top + m), new Point(r.Left + m, r.Bottom - m), new Point(r.Right - m, r.Bottom - m) })
            {
                if (_tip.Contains(p)) continue;
                seen++;
                int max = _px.Max(p.X, p.Y);
                if (max >= 74 && max <= 125 && max - _px.Min(p.X, p.Y) < 25) lit++;
            }
            return seen > 0 && lit * 2 > seen;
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
        private bool LineAt(int at, int from, int to, bool vertical, bool textAfter = false)
        {
            int side = Math.Max(3, Px(4)), hits = 0, n = 0, all = 0;
            for (int i = from; i <= to; i += 2)
            {
                all++;
                if (vertical ? _tip.Contains(at, i) : _tip.Contains(i, at)) continue;
                n++;
                int c = vertical ? _px.Max(at, i) : _px.Max(i, at);
                if (c < _faint) continue;
                int a = vertical ? _px.Max(at - side, i) : _px.Max(i, at - side);
                int b = textAfter ? a : vertical ? _px.Max(at + side, i) : _px.Max(i, at + side);
                if (c > Math.Min(a, b) + 14 && c + 25 > Math.Max(a, b)) hits++;
                // The square under the mouse is lit, about as bright as the line below it
                else if (textAfter && !vertical && a >= c - 15 && a <= c + 25 && c > _px.Max(i, at + 2) + 30) hits++;
            }
            return n > 0 && n * 3 >= all && hits >= n * 0.6;
        }

        // The name is in the top right corner of its item. Null when there is no such corner, so the text is something else.
        private Found Measure(Phrase name, Rectangle panel)
        {
            int cell = Px(Cell), right = -1, top = -1;
            for (int y = name.Box.Top - 1; y >= name.Box.Top - Px(8); y--)
            {
                if (LineAt(y, name.Box.Right - Px(55), name.Box.Right, false, true)) { top = y; break; } // The name can almost touch this line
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
                    // Under the line can be the name of the next item, which almost touches it
                    foreach (int at in new int[] { y - o, y + o })
                    {
                        if (bottom < 0 && (LineAt(at, right - cell + Px(6), right - Px(4), false) || LineAt(at, right - cell + Px(6), right - Px(4), false, true))) bottom = at;
                    }
                }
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
        private bool ReadScrollBar(int x, Rectangle panel, out double offset, out double length)
        {
            int from = -1, to = -1;
            Rectangle tip = _tip.IsEmpty ? _tip : Rectangle.Inflate(_tip, Px(7), Px(7)); // It has a shadow
            for (int y = panel.Top; y < panel.Bottom; y++)
            {
                if (tip.Contains(x, y)) continue;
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
            // One end can be below the name under the mouse; the length is the same in every picture of one stash
            bool startHidden = from > panel.Top && tip.Contains(x, from - 1), endHidden = to >= 0 && tip.Contains(x, to + 1);
            if (startHidden || endHidden)
            {
                if (_thumb == 0 || (startHidden && endHidden)) return false;
                if (startHidden) from = to - _thumb + 1; else to = from + _thumb - 1;
            }
            else if (from >= 0) _thumb = to - from + 1;
            if (from < 0 || to - from < Px(20)) return true;
            double thumb = to - from + 1, track = panel.Height;
            if (thumb > track - 3) return true;
            double extra = Px(22); // The thumb is drawn a little longer than the part of the stash it stands for
            length = track * (track - extra) / Math.Max(1, thumb - extra);
            offset = Math.Max(0, Math.Min(1, (from - panel.Top) / (track - thumb)));
            return true;
        }

        private void ReadStash(StashShot shot, List<Found> all, List<Phrase> phrases, Bitmap full, Rectangle stash, List<FleaItemResult> pointed)
        {
            // The first of the buttons beside the stash is lit while no filter hides items
            int lit = 0, n = 0;
            for (int x = Px(1646) + _shift; x < Px(1676) + _shift; x++) { lit += _px.Max(x, Px(111)); n++; }
            if (lit / n < 90) { shot.Problem = "A filter is on in your stash (the buttons left of it), so nothing was read. Click the top one and take another screenshot."; return; }

            double cell = Cell * _k, offset, length;
            List<Found> found = all;
            if (found.Count == 0) return;
            // All items share one grid: the most common distance from a cell line is the grid's
            int[] votes = new int[(int)Math.Ceiling(cell) + 1];
            foreach (Found f in found) votes[(int)Math.Round((f.Box.Top - stash.Top + cell) % cell)]++; // Can be a pixel above the panel
            int phase = 0, best = -1;
            for (int i = 0; i < votes.Length; i++)
            {
                int v = votes[i] * 2 + votes[(i + 1) % votes.Length] + votes[(i + votes.Length - 1) % votes.Length];
                if (v > best) { best = v; phase = i; }
            }

            // The first row starts just above the panel. When its names are cut off too, only its checkmarks can be used.
            int above = phase - (int)Math.Round(cell);
            if (above >= -Px(2) || (above > -Px(9) && found.Exists(delegate(Found f) { return Math.Abs(f.Box.Top - stash.Top - above) <= Px(3); }))) phase = above;

            if (!ReadScrollBar(Px(2536) + _shift, Scale(ScrollTrack, _shift), out offset, out length))
            {
                shot.Problem = "The name under the mouse hides the end of the scroll bar, so nothing was read. Move the mouse away and take another screenshot.";
                return;
            }
            int rows = (int)Math.Round(length * stash.Height / Px(ScrollTrack.Height) / cell);
            offset *= Math.Max(0, rows * cell - stash.Height);
            int firstRow = (int)Math.Round((offset + phase) / cell); // The first row whose top line is in view
            int visible = (int)Math.Floor((stash.Height - phase + Px(4)) / cell);
            shot.HasStash = true;
            shot.Rows = Math.Max(rows, firstRow + visible);
            shot.FirstRow = firstRow;
            shot.LastRow = firstRow + visible - 1;

            // Of the row at the bottom edge often only a part shows; with the names in it that is enough to know what is there
            bool partly = stash.Bottom - (stash.Top + phase + visible * cell) >= Px(26);
            if (partly) shot.LastRow++;

            HashSet<int> covered = new HashSet<int>();
            foreach (Found f in found) Place(shot, f, phrases, full, stash, phase, firstRow, covered);
            Found under = pointed.Count > 0 ? UnderMouse(pointed, stash, phase, visible + (partly ? 1 : 0), covered) : null;
            if (under != null && Place(shot, under, phrases, full, stash, phase, firstRow, covered)) shot.Unread.Clear();
            for (int row = 0; row < visible + (partly ? 1 : 0); row++)
            {
                for (int col = 0; col < Columns; col++)
                {
                    Rectangle r = Square(stash, phase, row, col);
                    if (covered.Contains(row * Columns + col) || !IsOccupied(r)) continue;
                    Found f = ReadCorner(r, stash);
                    if (f != null && Place(shot, f, phrases, full, stash, phase, firstRow, covered)) for (int s = 0; s < f.H * f.W; s++) shot.Unread.Remove((firstRow + row + s / f.W) * Columns + col - f.W + 1 + s % f.W);
                }
            }

            // Squares that hold something without a readable name; the ones that hang over the top edge belong to cut-off items
            HashSet<int> full2 = new HashSet<int>();
            int from = phase > Px(20) ? -1 : 0;
            for (int row = from; row < visible + (partly ? 1 : 0); row++)
            {
                for (int col = 0; col < Columns; col++)
                {
                    Rectangle r = Square(stash, phase, row, col);
                    if (!covered.Contains(row * Columns + col) && IsOccupied(r)) full2.Add((row + 1) * Columns + col);
                }
            }
            HashSet<int> hanging = new HashSet<int>();
            for (int col = 0; from < 0 && col < Columns; col++)
            {
                for (int row = 0; row <= visible + 1 && full2.Contains(row * Columns + col); row++)
                {
                    hanging.Add(row * Columns + col);
                    int line = stash.Top + phase + (int)Math.Round(row * cell), x = stash.Left + (int)Math.Round(col * cell);
                    if (HLine(line, x + Px(8), x + (int)cell - Px(8), Px(3))) break; // Its bottom edge
                }
            }
            if (hanging.Count > 0) shot.CutOff++;
            foreach (int s in hanging)
            {
                int row = s / Columns - 1, col = s % Columns, bottom = stash.Top + phase + (int)Math.Round((row + 1) * cell);
                Rectangle r = Rectangle.FromLTRB(stash.Left + (int)Math.Round(col * cell), bottom - (int)cell, stash.Left + (int)Math.Round((col + 1) * cell), bottom);
                if (bottom - stash.Top < Px(48) || !HLine(r.Bottom, r.Left + Px(8), r.Right - Px(8), Px(3)) || !VLine(r.Right, r.Bottom - Px(40), r.Bottom - Px(4), Px(3))) continue;
                StashItem check = new StashItem { Text = "above", Count = ReadDigits(r) };
                ReadCheck(check, new Found { Box = r });
                shot.Checks[(firstRow + row) * Columns + col] = check;
            }
            foreach (int s in full2)
            {
                int row = s / Columns - 1 + firstRow;
                if (row >= 0) shot.Unread.Add(row * Columns + s % Columns);
            }
            foreach (int s in hanging) shot.Hanging.Add((s / Columns - 1 + firstRow) * Columns + s % Columns);
        }

        private Rectangle Square(Rectangle stash, int phase, int row, int col)
        {
            double cell = Cell * _k;
            int top = stash.Top + phase + (int)Math.Round(row * cell);
            return Rectangle.FromLTRB(stash.Left + (int)Math.Round(col * cell), row < 0 ? Math.Max(stash.Top, top) : top, stash.Left + (int)Math.Round((col + 1) * cell), Math.Min(stash.Bottom, top + (int)cell));
        }

        private bool Place(StashShot shot, Found f, List<Phrase> phrases, Bitmap full, Rectangle stash, int phase, int firstRow, HashSet<int> covered)
        {
            double cell = Cell * _k;
            int col = (int)Math.Round((f.Box.Left - stash.Left) / cell), row = (int)Math.Round((f.Box.Top - stash.Top - phase) / cell);
            if (Math.Abs(f.Box.Top - stash.Top - phase - row * cell) > Px(7) || row < 0 || col < 0 || col + f.W > Columns) return false;
            for (int r = 0; r < f.H; r++) for (int c = 0; c < f.W; c++) if (covered.Contains((row + r) * Columns + col + c)) return false;
            StashItem it = Identify(f, phrases, full);
            col = (int)Math.Round((f.Box.Left - stash.Left) / cell);
            for (int r = 0; r < f.H; r++)
            {
                for (int c = 0; c < f.W; c++)
                {
                    if (it != null) covered.Add((row + r) * Columns + col + c);
                    if (it == null) (f.Cut ? shot.Hanging : shot.Unread).Add((firstRow + row + r) * Columns + col + c);
                }
            }
            if (f.Cut) shot.CutOff++;
            if (it == null) return false;
            it.Area = "stash";
            it.X = col;
            it.Y = firstRow + row;
            shot.Items.Add(it);
            return true;
        }

        // Empty squares are dark and even
        private bool IsOccupied(Rectangle r)
        {
            int m = Px(7), n = 0, all = 0;
            double sum = 0, squares = 0;
            for (int y = r.Top + m; y < r.Bottom - m; y += 2)
            {
                for (int x = r.Left + m; x < r.Right - m; x += 2)
                {
                    all++;
                    if (_tip.Contains(x, y)) continue;
                    int v = _px.Max(x, y);
                    sum += v;
                    squares += v * v;
                    n++;
                }
            }
            if (all >= 20 && n * 3 < all) return true; // Hidden, so it is not known to be empty
            if (n < 20) return false;
            double mean = sum / n;
            return mean > 48 || squares / n - mean * mean > 64;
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
            if (nameLight < 135) return null;

            string calibreText = "";
            bool calibre = false, uses = false;
            int number = 0;
            foreach (Phrase p in phrases)
            {
                int middle = p.Box.Top + p.Box.Height / 2;
                if (p == f.Name || !f.Box.Contains(p.Box.Left + p.Box.Width / 2, middle)) continue;
                bool atBottom = p.Box.Bottom > f.Box.Bottom - Px(12);
                foreach (string r in p.Readings)
                {
                    Match cal = Regex.Match(Digits(r), "^[0-9g]{1,4}x[0-9]{2}");
                    if (cal.Success && calibreText.Length == 0) calibreText = cal.Value.Replace('g', '9');
                    if (atBottom && p.Box.Left < f.Box.Left + Px(10) && Regex.IsMatch(r, "[0-9g][xX][0-9S]{2}|^\\.?[0-9]{2,3} ?[A-Za-z]{2}")) calibre = true;
                    if (!atBottom || p.Box.Right < f.Box.Right - Px(12)) continue;
                    string d = Digits(r);
                    if (Log != null) Log("number " + f.Name.Text + " '" + r + "' " + p.Box);
                    if (Regex.IsMatch(d, "[0-9]*/[0-9]+$")) uses = true;
                    else if (number == 0 && Regex.IsMatch(d, "^[0-9]{1,7}$")) int.TryParse(d, out number);
                }
            }
            bool gun = calibre;

            StashItem it = new StashItem { Text = f.Name.Text, W = f.W, H = f.H };
            if (f.Name.Readings.Count == 0)
            {
                // Windows does not see two letters on their own as text, so the picture has to tell
                FleaItemResult only = f.Cut ? null : LooksLike(f, _items.FindAll(delegate(FleaItemResult i) { return i.ShortName.Length <= 3 && !i.IsGun && ((i.Width == f.W && i.Height == f.H) || (i.Width == f.H && i.Height == f.W)); }));
                if (only == null) return null;
                it.Text = only.ShortName;
                it.Ids = new List<string> { only.Id };
                if (only.StackMax > 1)
                {
                    if (number == 0) number = ReadNumber(f.Box);
                    if (number == 0) _stacksMissed++;
                    it.Count = Math.Max(1, Math.Min(number, only.StackMax));
                }
                ReadCheck(it, f);
                return it;
            }
            bool exact, dogtag = false;
            List<FleaItemResult> named = Named(f.Name, out exact);
            if (f.Known != null) { named = f.Known; exact = true; }
            List<FleaItemResult> options = named.FindAll(delegate(FleaItemResult i)
            {
                if (f.Cut) return i.IsGun ? f.W > 1 || f.H > 2 : (i.Width == f.W && i.Height >= f.H) || (i.Height == f.W && i.Width >= f.H);
                if (i.IsGun) return gun;
                if (gun) return false;
                return (i.Width == f.W && i.Height == f.H) || (i.Width == f.H && i.Height == f.W);
            });
            if (f.Cut && options.Exists(delegate(FleaItemResult i) { return i.IsGun; }))
            {
                // A pistol and its magazine can have the same name
                List<FleaItemResult> like = options.FindAll(delegate(FleaItemResult i) { return !i.IsGun && Likeness(f, i) >= 0.75; });
                if (like.Count > 0) options = like; else gun = true;
                if (gun) options.RemoveAll(delegate(FleaItemResult i) { return !i.IsGun; });
            }
            if (options.Count > 0 && exact && !gun && !f.Cut)
            {
                // A line in the picture of a large item can make it look like a small one with the same name
                foreach (FleaItemResult i in named)
                {
                    if (i.IsGun || i.Slots <= f.W * f.H) continue;
                    Found large = new Found { Name = f.Name, Box = f.Box };
                    if (!HasSize(large, i.Width, i.Height) && !HasSize(large, i.Height, i.Width)) continue;
                    double like = Likeness(large, i);
                    if (like < 0.75 || options.Exists(delegate(FleaItemResult o) { return Likeness(f, o) >= like; })) continue;
                    options = new List<FleaItemResult> { i };
                    f.Box = large.Box;
                    it.W = f.W = large.W;
                    it.H = f.H = large.H;
                    break;
                }
            }
            if (options.Count == 0 && exact && !gun)
            {
                // Something in the picture looked like the item's edge: try the size the item should have
                foreach (FleaItemResult i in named)
                {
                    if (i.IsGun || (i.Slots == 1 && _tip.IsEmpty) || !(HasSize(f, i.Width, i.Height) || HasSize(f, i.Height, i.Width))) continue;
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
            if (Log != null) Log("item " + string.Join("/", f.Name.Readings) + " " + f.W + "x" + f.H + (gun ? " gun " + calibreText : "") + " options " + options.Count);
            if (options.Count == 0) return null;

            it.Ids = Rank(f, options, exact, dogtag);
            if (it.Ids.Count == 0) return null;
            if (dogtag) it.Text = "Dogtag";

            FleaItemResult first = options.Find(delegate(FleaItemResult i) { return i.Id == it.Ids[0]; });
            if (f.Cut)
            {
                it.Cut = true;
                it.Fir = "unsure";
                it.Stack = first.StackMax > 1;
                if (it.Stack) _stacksMissed++;
                it.H = first.Width == f.W && first.Height >= f.H ? first.Height : first.Height == f.W && !first.IsGun ? first.Width : f.H;
                return it;
            }
            if (first.StackMax > 1 && !uses)
            {
                if (number == 0) number = ReadNumber(f.Box);
                if (number == 0) _stacksMissed++;
                it.Count = Math.Max(1, Math.Min(number, first.StackMax));
            }
            ReadCheck(it, f);
            // The checkmark is above the number, if there is one
            int up = Px(number > 0 || uses ? 29 : 12);
            if (it.Fir == "no" && _tip.IntersectsWith(new Rectangle(f.Box.Right - Px(20), f.Box.Bottom - up - Px(8), Px(16), Px(16)))) it.Fir = "unsure";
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

        // Windows often sees nothing in a lone small number, so it gets several versions of it. It misses numbers, but does not mix them up.
        private int ReadNumber(Rectangle box)
        {
            int own = ReadDigits(box);
            if (own > 0) return own;
            int w = Math.Min(box.Width - 3, Px(76)), h = Px(20), n = 0;
            string text = ReadStrip(new Rectangle(box.Right - w - 1, box.Bottom - h - 1, w, h), delegate(string t) { return Regex.IsMatch(Digits(t), "^[0-9]{1,7}$"); });
            if (text != null) int.TryParse(Digits(text), out n);
            return n;
        }

        // Tarkov's digits, 7 x 11 points each, from dark (0) to light (9)
        private static readonly string[] DigitShapes = new string[]
        {
            "15666516977786931129992017799204939921851992681199393019977101999322593999994",
            "22103612104981203968121154812100481222048122204812220481221048121124822029999",
            "35666619777787211112901111182221039210138710169611388310696100094222229999999",
            "66666667777789111169310178300277330039999411222592111029000002952222698999993",
            "89994158773049663039711029661028716017710617810065966666477777801111161111106",
            "56666666877777671111167100006733331699999611111391011117000001733222396999996",
            "03666643977779861111185000008533331899999785111288500107850000777222392799996",
            "36666664777777111111611110292221177221039322117612105920111760101175020117501",
            "16666417877794821116881100589311168698889395444877100048710004893222786999982",
            "02444413988896861113993011189301118961111849888890455558000001831111288888897"
        };

        // The number in the bottom right corner by the shape of its digits, or 0 when it is not certain
        private int ReadDigits(Rectangle box)
        {
            string text = "";
            for (int place = 0; place < 7; place++)
            {
                double best = 0, second = 0;
                int digit = -1;
                for (int d = 0; d < 10; d++)
                {
                    double like = 0;
                    for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) like = Math.Max(like, DigitAt(DigitShapes[d], box, place, dx, dy));
                    if (like > best) { second = best; best = like; digit = d; }
                    else if (like > second) second = like;
                }
                if (best < 0.85 || best - second < 0.05)
                {
                    // Something bright that is no digit: part of the number may be missing
                    int bright = 0;
                    for (int y = 0; y < 11; y++) for (int x = 0; x < 7; x++) if (_px.Max(box.Right - Px(11 + 10 * place - x), box.Bottom - Px(16 - y)) >= 150) bright++;
                    if (bright > 6) return 0;
                    break;
                }
                text = digit + text;
            }
            int n;
            if (Log != null && text.Length > 0) Log("digits " + text + " " + box);
            return text.StartsWith("0") || !int.TryParse(text, out n) ? 0 : n;
        }

        private double DigitAt(string shape, Rectangle box, int place, int dx, int dy)
        {
            double sa = 0, sb = 0, sab = 0, saa = 0, sbb = 0;
            int n = 0;
            for (int y = 0; y < 11; y++)
            {
                for (int x = 0; x < 7; x++)
                {
                    int px = box.Right - Px(11 + 10 * place - x) + dx, py = box.Bottom - Px(16 - y) + dy;
                    if (_tip.Contains(px, py)) continue;
                    double p = _px.Max(px, py), q = shape[y * 7 + x] - '0';
                    sa += p; sb += q; sab += p * q; saa += p * p; sbb += q * q;
                    n++;
                }
            }
            if (n < 50) return 0;
            double va = saa - sa * sa / n, vb = sbb - sb * sb / n;
            return va < n * 100 || vb <= 0 ? 0 : (sab - sa * sb / n) / Math.Sqrt(va * vb);
        }

        // The text at the right end of a small part of the picture, in the first version of it that gives something usable
        private string ReadStrip(Rectangle strip, Predicate<string> usable)
        {
            int w = strip.Width, h = strip.Height, pad = Px(14);
            // Enlargement, light background or not, times it is repeated below itself
            int[][] tries = new int[][] { new int[] { 2, 1, 1 }, new int[] { 3, 1, 1 }, new int[] { 4, 1, 4 }, new int[] { 2, 1, 4 }, new int[] { 2, 0, 1 }, new int[] { 4, 0, 4 }, new int[] { 3, 0, 1 } };
            foreach (bool inverted in new bool[] { true, false })
            {
                using (Bitmap part = new Bitmap(w, h, PixelFormat.Format32bppRgb))
                {
                    for (int y = 0; y < h; y++)
                    {
                        for (int x = 0; x < w; x++)
                        {
                            int l = _px.Max(strip.Left + x, strip.Top + y);
                            if (inverted) l = 255 - l;
                            part.SetPixel(x, y, Color.FromArgb(l, l, l));
                        }
                    }
                    foreach (int[] t in tries)
                    {
                        if ((t[1] == 1) != inverted) continue;
                        int s = t[0], step = (h + pad) * s;
                        using (Bitmap sheet = new Bitmap((w + 2 * pad) * s, step * t[2] + pad * s, PixelFormat.Format32bppRgb))
                        {
                            using (Graphics g = Graphics.FromImage(sheet))
                            {
                                g.Clear(inverted ? Color.White : Color.FromArgb(40, 40, 40));
                                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                for (int i = 0; i < t[2]; i++) g.DrawImage(part, pad * s, pad * s + i * step, w * s, h * s);
                            }
                            string text = "";
                            int line = -1;
                            foreach (OcrWordBox word in _scanner.RecognizeWords(sheet, false, 1))
                            {
                                text = word.Line == line ? text + " " + word.Text : word.Text;
                                line = word.Line;
                                if (word.Bounds.Right > (w + pad - Px(12)) * s && usable(text)) return text;
                            }
                        }
                    }
                }
            }
            return null;
        }

        // How wide the name at the right end is
        private int TextWidth(Rectangle strip)
        {
            for (int x = strip.Left; x < strip.Right; x++)
            {
                for (int y = strip.Top + Px(2); y < strip.Bottom - Px(3); y++) if (_px.Min(x, y) >= 130) return strip.Right - x;
            }
            return 0;
        }

        // Short names such as "CF" are missed when the whole picture is read at once
        private Found ReadCorner(Rectangle square, Rectangle panel)
        {
            if (!LineAt(square.Top, square.Right - Px(55), square.Right - Px(4), false, true) && !LineAt(square.Top + 1, square.Right - Px(55), square.Right - Px(4), false, true) && !LineAt(square.Top - 1, square.Right - Px(55), square.Right - Px(4), false, true)) return null;
            Rectangle strip = new Rectangle(square.Left + Px(3), square.Top + Px(2), square.Width - Px(4), Px(18));
            Predicate<string> known = delegate(string t)
            {
                bool exact;
                Phrase one = new Phrase { Text = t };
                one.Readings.Add(t);
                return _byShortName.ContainsKey(Fold(t)) || (t.Length > 5 && Named(one, out exact).Count > 0);
            };
            string text = ReadStrip(strip, known);
            int width = text == null ? TextWidth(strip) : 0;
            if (Log != null) Log("corner " + square + " '" + text + "'");
            bool tiny = width > Px(7) && width <= Px(32);
            if (text == null && !tiny) return null;
            Phrase p = new Phrase { Text = text ?? "", Box = Rectangle.FromLTRB(square.Right - Px(24), square.Top + Px(4), square.Right - Px(2), square.Top + Px(16)) };
            if (text != null) p.Readings.Add(text);
            return Measure(p, panel);
        }

        // ==================== PICTURES ====================

        // One ID when it is certain, otherwise the likely ones with the best first
        private List<string> Rank(Found f, List<FleaItemResult> options, bool exact, bool dogtag)
        {
            List<string> ids = new List<string>();
            if (options.Count == 1 && exact)
            {
                // "-mask" can be the end of a longer name
                bool part = f.Name.Text.Length > 0 && !char.IsLetterOrDigit(f.Name.Text[0]) && f.Name.Text[0] != '.' && !options[0].IsGun;
                double like = part ? Likeness(f, options[0]) : 0;
                if (Log != null && part) Log("part " + f.Name.Text + " " + like.ToString("0.00") + " " + options[0].Name);
                if (like > 0 && like < 0.6) return ids;
                ids.Add(options[0].Id);
                return ids;
            }
            if (options.Count > 40) options = options.GetRange(0, 40);
            LoadPictures(options);

            List<KeyValuePair<double, FleaItemResult>> scored = new List<KeyValuePair<double, FleaItemResult>>();
            foreach (FleaItemResult i in options) scored.Add(new KeyValuePair<double, FleaItemResult>(i.IsGun ? 0 : Likeness(f, i), i));
            scored.Sort(delegate(KeyValuePair<double, FleaItemResult> a, KeyValuePair<double, FleaItemResult> b)
            {
                int c = b.Key.CompareTo(a.Key);
                return c != 0 ? c : string.CompareOrdinal(a.Value.Id, b.Value.Id);
            });
            double top = scored[0].Key;
            if (Log != null) Log("rank " + f.Name.Text + " " + string.Join(" | ", scored.ConvertAll(delegate(KeyValuePair<double, FleaItemResult> s) { return s.Key.ToString("0.00") + " " + s.Value.Name; })));
            if (dogtag && top < 0.9) return ids;
            if (!exact && !options[0].IsGun && top < (scored.Count == 1 ? 0.6 : 0.75)) return ids;
            bool sure = top >= 0.75 && (scored.Count == 1 || top - scored[1].Key >= (top >= 0.97 ? 0.05 : 0.08));
            if (!sure && !dogtag && !f.Cut && top >= 0.75)
            {
                // Colours of one item: only the points where their pictures differ tell which it is
                List<KeyValuePair<double, FleaItemResult>> near = scored.FindAll(delegate(KeyValuePair<double, FleaItemResult> s) { return s.Key >= top - 0.15; });
                int first = near.FindIndex(delegate(KeyValuePair<double, FleaItemResult> a)
                {
                    return near.TrueForAll(delegate(KeyValuePair<double, FleaItemResult> b) { return a.Value == b.Value || IsCloser(f, a.Value, b.Value); });
                });
                if (first >= 0)
                {
                    if (Log != null) Log("colours tell " + near[first].Value.Name);
                    ids.Add(near[first].Value.Id);
                    return ids;
                }
            }
            foreach (KeyValuePair<double, FleaItemResult> s in scored)
            {
                if (ids.Count > 0 && (sure || (top >= 0.75 && s.Key < top - 0.15) || (dogtag && s.Key < top - 0.03) || ids.Count == 5)) break;
                ids.Add(s.Value.Id);
            }
            return ids;
        }

        private FleaItemResult LooksLike(Found f, List<FleaItemResult> options)
        {
            LoadPictures(options);
            FleaItemResult first = null;
            double best = 0, second = 0;
            foreach (FleaItemResult i in options)
            {
                double l = Likeness(f, i);
                if (l > best) { second = best; best = l; first = i; }
                else if (l > second) second = l;
            }
            if (Log != null) Log("looks like " + (first == null ? "" : first.Name) + " " + best.ToString("0.00") + " then " + second.ToString("0.00") + " of " + options.Count);
            return best >= 0.9 && best - second >= 0.05 ? first : null;
        }

        private const int Fine = 16; // Points per cell when comparing

        private double Likeness(Found f, FleaItemResult item)
        {
            float[] theirs = Picture(item);
            if (theirs == null) return 0;
            int w = item.Width * Fine, h = item.Height * Fine;
            bool turned = item.Width != item.Height && f.W == item.Height && (f.Cut ? f.W != item.Width : f.H == item.Width);
            Rectangle box = f.Box;
            if (turned) { int t = w; w = h; h = t; }
            int seen = h;
            if (f.Cut)
            {
                box.Height = (int)Math.Round(h / Fine * Cell * _k);
                seen = Math.Min(h, h * f.Box.Height / box.Height);
            }

            float[] ours = _px.Shrink(box, w, h);
            if (turned)
            {
                float[] r = new float[theirs.Length];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) for (int c = 0; c < 3; c++) r[(y * w + x) * 3 + c] = theirs[((w - 1 - x) * h + y) * 3 + c];
                theirs = r;
            }
            double best = 0;
            for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) best = Math.Max(best, Correlation(ours, theirs, w, seen == h ? h - 4 : seen - 1, dx, dy));
            return best;
        }

        // Whether the item is clearly the first one of two with nearly the same picture
        private bool IsCloser(Found f, FleaItemResult one, FleaItemResult other)
        {
            float[] a = Picture(one), b = Picture(other);
            if (a == null || b == null || a.Length != b.Length || one.Width != f.W || one.Height != f.H || other.Width != f.W) return false;
            int w = f.W * Fine, h = f.H * Fine, n = 0;
            float[] ours = _px.Shrink(f.Box, w, h);
            double toOne = 0, toOther = 0;
            for (int y = 5; y < h - 5; y++)
            {
                for (int x = 2; x < w - 2; x++)
                {
                    if (Nearest(a, b, w, x, y) < 24 && Nearest(b, a, w, x, y) < 24) continue;
                    if (_tip.Contains(f.Box.Left + x * f.Box.Width / w, f.Box.Top + y * f.Box.Height / h)) continue;
                    n++;
                    toOne += Nearest(ours, a, w, x, y);
                    toOther += Nearest(ours, b, w, x, y);
                }
            }
            if (Log != null) Log("differ " + n + " " + (toOne / Math.Max(1, n)).ToString("0.0") + " " + one.Name + " / " + (toOther / Math.Max(1, n)).ToString("0.0") + " " + other.Name);
            return n >= 20 && toOne < n * 15 && toOne < toOther * 0.65;
        }

        // How much a point differs from the best point around that place in the other picture; edges are never exactly in the same place
        private static float Nearest(float[] from, float[] to, int w, int x, int y)
        {
            float best = float.MaxValue;
            int i = (y * w + x) * 3;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int o = i + (dy * w + dx) * 3;
                    best = Math.Min(best, Math.Abs(from[i] - to[o]) + Math.Abs(from[i + 1] - to[o + 1]) + Math.Abs(from[i + 2] - to[o + 2]));
                }
            }
            return best;
        }

        // Leaves out the top and bottom, where the name and the numbers are
        private static double Correlation(float[] a, float[] b, int w, int bottom, int dx, int dy)
        {
            double ab = 0, aa = 0, bb = 0;
            for (int c = 0; c < 3; c++)
            {
                double sa = 0, sb = 0, sab = 0, saa = 0, sbb = 0;
                int n = 0;
                for (int y = 4; y < bottom; y++)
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
        internal static System.Windows.Media.Imaging.BitmapSource LoadPicture(string id)
        {
            string dir = Path.Combine(StateStore.GetFolder(), "item-pictures");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, id + ".webp");
            if (!File.Exists(file)) File.WriteAllBytes(file, Http.GetBytes("https://assets.tarkov.dev/" + id + "-grid-image.webp"));
            using (MemoryStream ms = new MemoryStream(File.ReadAllBytes(file)))
            {
                return System.Windows.Media.Imaging.BitmapDecoder.Create(ms, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames[0];
            }
        }

        private float[] Picture(FleaItemResult item)
        {
            float[] p;
            lock (_pictures) if (_pictures.TryGetValue(item.Id, out p)) return p;
            try
            {
                System.Windows.Media.Imaging.BitmapSource src = LoadPicture(item.Id);
                src = new System.Windows.Media.Imaging.FormatConvertedBitmap(src, System.Windows.Media.PixelFormats.Bgr32, null, 0);
                byte[] raw = new byte[src.PixelWidth * src.PixelHeight * 4];
                src.CopyPixels(raw, src.PixelWidth * 4, 0);
                p = new Pixels(raw, src.PixelWidth, src.PixelHeight).Shrink(new Rectangle(0, 0, src.PixelWidth, src.PixelHeight), item.Width * Fine, item.Height * Fine);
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


        private void ReadCheck(StashItem it, Found f)
        {
            DrawCheck();
            int s = _checkSize, bestX = 0, bestY = 0;
            double best = 0, shield = 0;
            // It is in the corner, or above the number that is there
            int slack = Px(4), cx = f.Box.Right - Px(12) - s / 2;
            for (int y = f.Box.Bottom - Px(29) - s / 2 - slack; y <= f.Box.Bottom - Px(12) - s / 2 + slack; y++)
            {
                if (y > f.Box.Bottom - Px(29) - s / 2 + slack && y < f.Box.Bottom - Px(12) - s / 2 - slack) continue;
                for (int x = cx - slack; x <= cx + slack; x++)
                {
                    double c = CheckAt(_check, x, y);
                    shield = Math.Max(shield, CheckAt(_shield, x, y));
                    if (c > best) { best = c; bestX = x; bestY = y; }
                }
            }
            if (Log != null) Log("check " + it.Text + " " + f.Box + " at " + (f.Box.Right - bestX - s / 2) + "," + (f.Box.Bottom - bestY - s / 2) + " " + best.ToString("0.00") + " shield " + shield.ToString("0.00"));
            bool inPlace = Math.Abs(f.Box.Right - bestX - s / 2 - Px(12)) <= Math.Max(1, Px(1)); // A look-alike in the item's picture rarely is
            // On a light picture the mark stands out less, but then nothing else looks like it either
            it.Fir = best < shield ? "no" : best >= (inPlace ? (best - shield >= 0.15 ? 0.47 : 0.5) : 0.54) ? "yes" : inPlace && best >= 0.49 ? "unsure" : "no"; // The shield means insured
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
            it.Needed = r > b * 1.2 && g > b * 1.18 && r > g * 0.93; // Yellow; on a green picture the white mark looks green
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
