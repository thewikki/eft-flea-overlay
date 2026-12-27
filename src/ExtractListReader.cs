using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;

namespace TarkovOverlay
{
    public class ExtractLine
    {
        public string Text;
        public bool Red; // Tarkov writes the label in red when the extract is hostile to you
    }

    public class ExtractListMatch
    {
        public HashSet<MapExtractPoint> Hostile = new HashSet<MapExtractPoint>();
        public List<MapExtractPoint> Extracts = new List<MapExtractPoint>();
        public int Listed; // EXFIL rows seen, including any whose name was not recognised
    }

    // Reads the extract list Tarkov shows at the start of a raid (or after pressing O) from the picture on screen.
    // Uses only screen pixels and the player's own screenshots: no key presses, no key listening, no game memory.
    public sealed class ExtractListReader : IDisposable
    {
        private const int WatchSeconds = 50; // Countdown is about 12 s; the list can appear before or after it

        private readonly HoverOcrScanner _scanner = new HoverOcrScanner();
        private readonly Func<List<ExtractLine>, bool> _apply; // Gets the lines read; true once every listed extract is known
        private int _watchId;

        public ExtractListReader(Func<List<ExtractLine>, bool> apply)
        {
            _apply = apply;
        }

        public void WatchRaidStart()
        {
            if (!_scanner.IsAvailable) return;
            int id = Interlocked.Increment(ref _watchId);
            Thread t = new Thread(delegate() { Watch(id); });
            t.IsBackground = true;
            t.Priority = ThreadPriority.BelowNormal;
            t.Start();
        }

        public void StopWatching()
        {
            Interlocked.Increment(ref _watchId);
        }

        private void Watch(int id)
        {
            DateTime until = DateTime.UtcNow.AddSeconds(WatchSeconds);
            int complete = 0;
            while (DateTime.UtcNow < until && Volatile.Read(ref _watchId) == id)
            {
                try
                {
                    if (NativeMethods.IsTarkovForeground())
                    {
                        List<ExtractLine> lines;
                        Rectangle screen = System.Windows.Forms.Screen.FromHandle(NativeMethods.GetForegroundWindow()).Bounds;
                        Rectangle area = ListArea(screen.Width, screen.Height);
                        using (Bitmap shot = new Bitmap(area.Width, area.Height))
                        {
                            using (Graphics g = Graphics.FromImage(shot))
                            {
                                g.CopyFromScreen(screen.X + area.X, screen.Y + area.Y, 0, 0, area.Size);
                            }
                            lines = ReadLines(shot, screen.Height);
                        }
                        // The list fades in, so two more looks make sure that no row and no red label was still missing
                        if (Volatile.Read(ref _watchId) == id && _apply(lines) && ++complete == 3) return;
                    }
                }
                catch { }
                Thread.Sleep(1000);
            }
        }

        // Throws if the file cannot be opened yet
        public void ReadScreenshot(string path)
        {
            if (!_scanner.IsAvailable) return;
            List<ExtractLine> lines;
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            using (Bitmap full = new Bitmap(fs))
            using (Bitmap part = full.Clone(ListArea(full.Width, full.Height), System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                lines = ReadLines(part, full.Height);
            }
            _apply(lines);
        }

        private static Rectangle ListArea(int width, int height)
        {
            return new Rectangle(width / 2, 0, width - width / 2, height * 3 / 4);
        }

        private List<ExtractLine> ReadLines(Bitmap bmp, int screenHeight)
        {
            List<OcrTextSegment> segments = _scanner.RecognizeSegmentsFromBitmap(bmp, false, screenHeight >= 1300 ? 1 : 2, 0, 0);
            List<Rectangle> redLabels = new List<Rectangle>();
            foreach (OcrTextSegment s in segments)
            {
                if (s.Text.StartsWith("EXF", StringComparison.OrdinalIgnoreCase) && StartsRed(bmp, s.Bounds)) redLabels.Add(s.Bounds);
            }

            List<ExtractLine> lines = new List<ExtractLine>();
            foreach (OcrTextSegment s in segments)
            {
                int middle = s.Bounds.Top + s.Bounds.Height / 2;
                // The label and the name can be returned separately; they are on the same height
                bool red = redLabels.Exists(delegate(Rectangle r) { return middle > r.Top && middle < r.Bottom; });
                // "Hostile to UN Force" stands right under the name
                bool said = segments.Exists(delegate(OcrTextSegment o) { return SaysHostile(o.Text) && middle < o.Bounds.Top && middle > o.Bounds.Top - o.Bounds.Height * 2; });
                lines.Add(new ExtractLine { Text = s.Text, Red = s.Bounds.Height > 0 && (red || said) });
            }
            return lines;
        }

        private static bool SaysHostile(string text)
        {
            string word = Fold(text.Trim().Split(' ')[0]);
            return word.Length >= 6 && Distance(word, Fold("Hostile")) <= 1;
        }

        // Looks at the first letters only, because the name after the label is always grey
        private static bool StartsRed(Bitmap bmp, Rectangle r)
        {
            r.Width = Math.Min(r.Width, r.Height * 3);
            r.Intersect(new Rectangle(0, 0, bmp.Width, bmp.Height));
            int red = 0, bright = 0;
            for (int y = r.Top; y < r.Bottom; y++)
            {
                for (int x = r.Left; x < r.Right; x++)
                {
                    Color c = bmp.GetPixel(x, y);
                    if (Math.Max(c.R, Math.Max(c.G, c.B)) < 110) continue;
                    bright++;
                    if (c.R > c.G * 1.8 && c.R > c.B * 1.8) red++;
                }
            }
            return bright > 10 && red > bright / 2;
        }

        // Null when the lines are not an extract list for this map
        public static ExtractListMatch Match(List<ExtractLine> lines, TarkovMapData map)
        {
            HashSet<string> rows = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ExtractLine line in lines)
            {
                if (line.Text.TrimStart().StartsWith("EXF", StringComparison.OrdinalIgnoreCase)) rows.Add(line.Text.Trim());
            }
            if (rows.Count < 2) return null;

            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> hostile = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> labels = new HashSet<string>();
            foreach (string row in rows)
            {
                // "EXFIL01", "EXFILO1" and "EXFIL 01" are one row, also when its name was returned separately
                string label = Fold(row);
                if (label.Length >= 7) labels.Add(label.Substring(0, 7));
            }
            // Two rows can have the same name, such as "Railway Exfil" on Interchange
            Dictionary<string, HashSet<string>> rowsOfName = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (ExtractLine line in lines)
            {
                if (line.Text.TrimStart().StartsWith("TRANS", StringComparison.OrdinalIgnoreCase)) continue;
                string name = BestName(line.Text, map.Extracts);
                if (name == null) continue;
                names.Add(name);
                string label = Fold(line.Text);
                if (label.StartsWith("EXF", StringComparison.Ordinal) && label.Length > 7)
                {
                    if (!rowsOfName.ContainsKey(name)) rowsOfName[name] = new HashSet<string>();
                    rowsOfName[name].Add(label.Substring(0, 7));
                }
                if (line.Red) hostile.Add(name);
            }
            if (names.Count < 2) return null;

            // Some names exist once for PMCs and once for Scavs: keep the side that the other names point to
            Dictionary<string, List<MapExtractPoint>> byName = new Dictionary<string, List<MapExtractPoint>>(StringComparer.OrdinalIgnoreCase);
            foreach (MapExtractPoint ex in map.Extracts)
            {
                if (!names.Contains(ex.Name)) continue;
                if (!byName.ContainsKey(ex.Name)) byName[ex.Name] = new List<MapExtractPoint>();
                byName[ex.Name].Add(ex);
            }
            int pmc = 0, scav = 0;
            foreach (List<MapExtractPoint> same in byName.Values)
            {
                if (same.Count != 1) continue;
                if (same[0].Faction == "pmc") pmc++;
                else if (same[0].Faction == "scav") scav++;
            }
            string side = scav > pmc ? "scav" : "pmc";

            int repeated = 0;
            foreach (HashSet<string> same in rowsOfName.Values) repeated += same.Count - 1;
            ExtractListMatch result = new ExtractListMatch { Listed = Math.Max(labels.Count - repeated, names.Count) };
            foreach (List<MapExtractPoint> same in byName.Values)
            {
                MapExtractPoint ex = same.Find(delegate(MapExtractPoint e) { return e.Faction == side; }) ?? same[0];
                result.Extracts.Add(ex);
                if (hostile.Contains(ex.Name)) result.Hostile.Add(ex);
            }
            return result;
        }

        private static string BestName(string line, List<MapExtractPoint> extracts)
        {
            List<string> words = new List<string>(line.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            // A countdown can follow the name
            while (words.Count > 0 && (words[words.Count - 1].Contains(":") || words[words.Count - 1].Contains("?"))) words.RemoveAt(words.Count - 1);
            // Drop the label, read as "EXFIL01" or "EXFIL 01"
            if (words.Count > 0 && words[0].StartsWith("EXF", StringComparison.OrdinalIgnoreCase))
            {
                bool numberApart = Fold(words[0]).Length < 7;
                words.RemoveAt(0);
                if (numberApart && words.Count > 1 && words[0].Length <= 2) words.RemoveAt(0);
            }

            string best = null;
            double bestScore = 0;
            bool tie = false, tagSkipped = false;
            // The game may put a short tag before the name, such as "UN" in "UN Dorms V-Ex"
            for (int skip = 0; skip <= 1 && skip < words.Count; skip++)
            {
                if (skip == 1 && words[0].Length > 3) break;
                string text = Fold(string.Join("", words.GetRange(skip, words.Count - skip)));
                foreach (MapExtractPoint ex in extracts)
                {
                    string name = Fold(ex.Name);
                    int longest = Math.Max(name.Length, text.Length);
                    if (longest == 0) continue;
                    double score = 1.0 - (double)Distance(text, name) / longest;
                    if (score < (name.Length < 5 ? 1.0 : 0.8)) continue;
                    bool sameName = string.Equals(best, ex.Name, StringComparison.OrdinalIgnoreCase);
                    if (score > bestScore) { best = ex.Name; bestScore = score; tie = false; tagSkipped = skip == 1; }
                    else if (score == bestScore && !sameName && tagSkipped == (skip == 1)) tie = true;
                }
            }
            if (tie) return null;
            // "UN Dorms V-Ex" and "Dorms V-Ex" are two extracts; the tag may have been read as "IJN"
            MapExtractPoint tagged = tagSkipped ? extracts.Find(delegate(MapExtractPoint e) { return string.Equals(e.Name, "UN " + best, StringComparison.OrdinalIgnoreCase); }) : null;
            return tagged != null ? tagged.Name : best;
        }

        // Letters and digits that text recognition mixes up become the same character
        private static string Fold(string s)
        {
            StringBuilder sb = new StringBuilder(s.Length);
            foreach (char raw in s.ToUpperInvariant())
            {
                char c = raw;
                if (c == 'O' || c == 'Q') c = '0';
                else if (c == 'I' || c == 'L' || c == '|' || c == '!') c = '1';
                else if (c == 'Z') c = '2';
                else if (c == 'S') c = '5';
                else if (c == 'B') c = '8';
                if (char.IsLetterOrDigit(c)) sb.Append(c);
            }
            return sb.ToString();
        }

        internal static int Distance(string a, string b)
        {
            int[] prev = new int[b.Length + 1], cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    cur[j] = Math.Min(Math.Min(cur[j - 1], prev[j]) + 1, prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                }
                int[] swap = prev; prev = cur; cur = swap;
            }
            return prev[b.Length];
        }

        public void Dispose()
        {
            StopWatching();
            _scanner.Dispose();
        }
    }
}
