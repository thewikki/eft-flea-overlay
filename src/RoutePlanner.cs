using System;
using System.Collections.Generic;

namespace TarkovOverlay
{
    public class RoutePlan
    {
        public List<int> Order = new List<int>(); // Indexes of the stops
        public int End = -1;                      // Index of the extract, or -1
        public double Length;
    }

    // The shortest way past all stops to one of the extracts, in straight lines
    public static class RoutePlanner
    {
        private const int ExactUpTo = 12;

        // start is null while your position is not known; the route then begins at the best stop
        public static RoutePlan Plan(WorldPoint2D? start, IList<WorldPoint2D> stops, IList<WorldPoint2D> ends)
        {
            int n = stops.Count;
            RoutePlan plan = new RoutePlan();
            double[] first = new double[n], last = new double[n];
            int[] exit = new int[n];
            for (int i = 0; i < n; i++)
            {
                first[i] = start == null ? 0 : Distance(start.Value, stops[i]);
                exit[i] = Closest(stops[i], ends, out last[i]);
            }
            if (n == 0)
            {
                if (start != null) plan.End = Closest(start.Value, ends, out plan.Length);
                return plan;
            }
            plan.Order = n <= ExactUpTo ? Exact(stops, first, last) : Improve(stops, first, last);
            plan.End = exit[plan.Order[n - 1]];
            plan.Length = Length(plan.Order, stops, first, last);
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

        private static double Length(List<int> order, IList<WorldPoint2D> stops, double[] first, double[] last)
        {
            double sum = first[order[0]] + last[order[order.Count - 1]];
            for (int i = 1; i < order.Count; i++) sum += Distance(stops[order[i - 1]], stops[order[i]]);
            return sum;
        }

        // Best way to have visited each set of stops, for every stop it can end at
        private static List<int> Exact(IList<WorldPoint2D> stops, double[] first, double[] last)
        {
            int n = stops.Count, sets = 1 << n;
            double[,] cost = new double[sets, n];
            int[,] before = new int[sets, n];
            for (int set = 1; set < sets; set++)
            {
                for (int to = 0; to < n; to++)
                {
                    cost[set, to] = double.MaxValue;
                    before[set, to] = -1;
                    if ((set & (1 << to)) == 0) continue;
                    int rest = set & ~(1 << to);
                    if (rest == 0) { cost[set, to] = first[to]; continue; }
                    for (int from = 0; from < n; from++)
                    {
                        if ((rest & (1 << from)) == 0) continue;
                        double c = cost[rest, from] + Distance(stops[from], stops[to]);
                        if (c >= cost[set, to]) continue;
                        cost[set, to] = c;
                        before[set, to] = from;
                    }
                }
            }
            int at = 0, all = sets - 1;
            for (int i = 1; i < n; i++) if (cost[all, i] + last[i] < cost[all, at] + last[at]) at = i;
            List<int> order = new List<int>();
            while (at >= 0)
            {
                order.Insert(0, at);
                int previous = before[all, at];
                all &= ~(1 << at);
                at = previous;
            }
            return order;
        }

        // Too many stops to try everything: always the closest next one, then turn parts around while that helps
        private static List<int> Improve(IList<WorldPoint2D> stops, double[] first, double[] last)
        {
            List<int> left = new List<int>(), order = new List<int>();
            for (int i = 0; i < stops.Count; i++) left.Add(i);
            while (left.Count > 0)
            {
                int best = left[0];
                foreach (int i in left)
                {
                    double a = order.Count == 0 ? first[i] : Distance(stops[order[order.Count - 1]], stops[i]);
                    double b = order.Count == 0 ? first[best] : Distance(stops[order[order.Count - 1]], stops[best]);
                    if (a < b) best = i;
                }
                order.Add(best);
                left.Remove(best);
            }
            bool better = true;
            while (better)
            {
                better = false;
                for (int i = 0; i < order.Count - 1; i++)
                {
                    for (int j = i + 1; j < order.Count; j++)
                    {
                        double old = Length(order, stops, first, last);
                        order.Reverse(i, j - i + 1);
                        if (Length(order, stops, first, last) < old - 0.01) better = true;
                        else order.Reverse(i, j - i + 1);
                    }
                }
            }
            return order;
        }
    }
}
