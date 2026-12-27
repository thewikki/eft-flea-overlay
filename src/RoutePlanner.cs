using System;
using System.Collections.Generic;

namespace TarkovOverlay
{
    public class RoutePlan
    {
        public List<int> Order = new List<int>(); // Indexes of the stops
        public List<int> Place = new List<int>(); // Which of its places, for each stop in that order
        public int End = -1;                      // Index of the extract, or -1
        public double Length;
    }

    // The shortest way past all stops to one of the extracts, in straight lines. A stop can have several places; one of them is enough.
    public static class RoutePlanner
    {
        private const int ExactUpTo = 12;

        // start is null while your position is not known; the route then begins at the best stop
        public static RoutePlan Plan(WorldPoint2D? start, IList<List<WorldPoint2D>> stops, IList<WorldPoint2D> ends)
        {
            RoutePlan plan = new RoutePlan();
            if (stops.Count == 0)
            {
                if (start != null) plan.End = Closest(start.Value, ends, out plan.Length);
                return plan;
            }
            if (stops.Count <= ExactUpTo) plan.Order = Exact(start, stops, ends);
            else plan.Order = Improve(start, stops, ends);
            plan.Length = Walk(start, plan.Order, stops, ends, plan.Place);
            WorldPoint2D last = stops[plan.Order[plan.Order.Count - 1]][plan.Place[plan.Place.Count - 1]];
            double ignored;
            plan.End = Closest(last, ends, out ignored);
            return plan;
        }

        public static double Distance(WorldPoint2D a, WorldPoint2D b)
        {
            double dx = a.X - b.X, dz = a.Z - b.Z;
            return Math.Sqrt(dx * dx + dz * dz);
        }

        private static int Closest(WorldPoint2D from, IList<WorldPoint2D> ends, out double distance)
        {
            int best = -1;
            distance = 0;
            for (int i = 0; i < ends.Count; i++)
            {
                double d = Distance(from, ends[i]);
                if (best >= 0 && d >= distance) continue;
                best = i;
                distance = d;
            }
            return best;
        }

        // Length of the stops in this order with the best place for each, which goes into places when that is given
        private static double Walk(WorldPoint2D? start, List<int> order, IList<List<WorldPoint2D>> stops, IList<WorldPoint2D> ends, List<int> places)
        {
            double[] cost = null;
            int[][] before = new int[order.Count][];
            for (int i = 0; i < order.Count; i++)
            {
                List<WorldPoint2D> here = stops[order[i]];
                double[] next = new double[here.Count];
                before[i] = new int[here.Count];
                for (int p = 0; p < here.Count; p++)
                {
                    if (i == 0) { next[p] = start == null ? 0 : Distance(start.Value, here[p]); continue; }
                    next[p] = double.MaxValue;
                    List<WorldPoint2D> from = stops[order[i - 1]];
                    for (int f = 0; f < from.Count; f++)
                    {
                        double c = cost[f] + Distance(from[f], here[p]);
                        if (c >= next[p]) continue;
                        next[p] = c;
                        before[i][p] = f;
                    }
                }
                cost = next;
            }
            int at = 0;
            double best = double.MaxValue;
            for (int p = 0; p < cost.Length; p++)
            {
                double leave;
                Closest(stops[order[order.Count - 1]][p], ends, out leave);
                if (cost[p] + leave >= best) continue;
                best = cost[p] + leave;
                at = p;
            }
            if (places == null) return best;
            for (int i = order.Count - 1; i >= 0; i--)
            {
                places.Insert(0, at);
                at = before[i][at];
            }
            return best;
        }

        // Best way to have visited each set of stops, for every place it can end at
        private static List<int> Exact(WorldPoint2D? start, IList<List<WorldPoint2D>> stops, IList<WorldPoint2D> ends)
        {
            int n = stops.Count, sets = 1 << n;
            List<WorldPoint2D> spots = new List<WorldPoint2D>();
            List<int> stopOf = new List<int>();
            for (int i = 0; i < n; i++) foreach (WorldPoint2D p in stops[i]) { spots.Add(p); stopOf.Add(i); }
            int m = spots.Count;
            double[,] cost = new double[sets, m], between = new double[m, m];
            int[,] before = new int[sets, m];
            for (int a = 0; a < m; a++) for (int b = 0; b < m; b++) between[a, b] = Distance(spots[a], spots[b]);
            for (int set = 1; set < sets; set++)
            {
                for (int to = 0; to < m; to++)
                {
                    cost[set, to] = double.MaxValue;
                    before[set, to] = -1;
                    if ((set & (1 << stopOf[to])) == 0) continue;
                    int rest = set & ~(1 << stopOf[to]);
                    if (rest == 0) { cost[set, to] = start == null ? 0 : Distance(start.Value, spots[to]); continue; }
                    for (int from = 0; from < m; from++)
                    {
                        if ((rest & (1 << stopOf[from])) == 0) continue;
                        double c = cost[rest, from] + between[from, to];
                        if (c >= cost[set, to]) continue;
                        cost[set, to] = c;
                        before[set, to] = from;
                    }
                }
            }
            int at = 0, all = sets - 1;
            double best = double.MaxValue;
            for (int i = 0; i < m; i++)
            {
                double leave;
                Closest(spots[i], ends, out leave);
                if (cost[all, i] + leave >= best) continue;
                best = cost[all, i] + leave;
                at = i;
            }
            List<int> order = new List<int>();
            while (at >= 0)
            {
                order.Insert(0, stopOf[at]);
                int previous = before[all, at];
                all &= ~(1 << stopOf[at]);
                at = previous;
            }
            return order;
        }

        // Too many stops to try everything: always the closest next one, then turn parts around while that helps
        private static List<int> Improve(WorldPoint2D? start, IList<List<WorldPoint2D>> stops, IList<WorldPoint2D> ends)
        {
            List<int> left = new List<int>(), order = new List<int>();
            for (int i = 0; i < stops.Count; i++) left.Add(i);
            WorldPoint2D at = start ?? stops[0][0];
            while (left.Count > 0)
            {
                int best = -1;
                double bestDistance = 0;
                WorldPoint2D there = at;
                foreach (int i in left)
                {
                    double d;
                    int p = Closest(at, stops[i], out d);
                    if (best >= 0 && d >= bestDistance) continue;
                    best = i;
                    bestDistance = d;
                    there = stops[i][p];
                }
                order.Add(best);
                left.Remove(best);
                at = there;
            }
            double length = Walk(start, order, stops, ends, null);
            bool better = true;
            while (better)
            {
                better = false;
                for (int i = 0; i < order.Count - 1; i++)
                {
                    for (int j = i + 1; j < order.Count; j++)
                    {
                        order.Reverse(i, j - i + 1);
                        double now = Walk(start, order, stops, ends, null);
                        if (now < length - 0.01) { length = now; better = true; }
                        else order.Reverse(i, j - i + 1);
                    }
                }
            }
            return order;
        }
    }
}
