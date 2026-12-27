using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace TarkovOverlay
{
    // One route past several quests to an extract
    public partial class MapWindow
    {
        private readonly List<string> _routePicks = new List<string>(); // MapTaskSpot.UniqueKey
        private string _routeMap = "";
        private Button _routeDoneBtn;
        private string _undoQuest, _undoName, _undoStatus, _undoProfile; // The last quest marked with "Quest done"

        private class MapRoute
        {
            public List<MapTaskSpot> Stops = new List<MapTaskSpot>(); // In the order to visit them
            public List<double> Legs = new List<double>();            // Distance to each stop, then to the end; -1 = not known
            public string EndName = "", EndNote = "";
            public MapTaskSpot EndQuest; // The quest that wants you to use this extract
            public WorldPoint2D? End;
            public double Length;
        }

        private bool OnRoute(MapTaskSpot t)
        {
            return RoutePicks().Exists(delegate(List<MapTaskSpot> g) { return g[0].UniqueKey == t.UniqueKey; });
        }

        // What is picked on this map, each with all its possible places. Finished quests drop out.
        private List<List<MapTaskSpot>> RoutePicks()
        {
            List<List<MapTaskSpot>> picks = new List<List<MapTaskSpot>>();
            if (_activeMap == null || _routeMap != _activeMap.NormalizedName) return picks;
            for (int i = 0; i < _routePicks.Count; i++)
            {
                string key = _routePicks[i];
                List<MapTaskSpot> places = _activeMap.Tasks.FindAll(delegate(MapTaskSpot t) { return !t.NoPlace && t.UniqueKey == key && Quests.StatusOf(t.QuestId) != "done"; });
                if (places.Count > 0) picks.Add(places);
                else _routePicks.RemoveAt(i--);
            }
            return picks;
        }

        private void ToggleRoute(MapTaskSpot t)
        {
            if (_activeMap == null || t.NoPlace) return;
            if (_routeMap != _activeMap.NormalizedName)
            {
                _routePicks.Clear();
                _routeMap = _activeMap.NormalizedName;
            }
            if (!_routePicks.Remove(t.UniqueKey)) _routePicks.Add(t.UniqueKey);
            _selectedTask = null;
            _selectedKey = null;
            RefreshMapAndLists();
        }

        private void ClearRoute()
        {
            _routePicks.Clear();
            RefreshMapAndLists();
        }

        // The quests you picked with + or ★ come first, each with all its lines together
        private List<MapTaskSpot> SelectedFirst(List<MapTaskSpot> items, MapRoute route)
        {
            List<string> quests = new List<string>();
            if (route != null)
            {
                foreach (MapTaskSpot t in route.Stops) if (!quests.Contains(t.QuestId)) quests.Add(t.QuestId);
                if (route.EndQuest != null && !quests.Contains(route.EndQuest.QuestId)) quests.Add(route.EndQuest.QuestId);
            }
            foreach (MapTaskSpot t in items) if (_pinnedTasks.Contains(t.UniqueKey) && !quests.Contains(t.QuestId) && Quests.StatusOf(t.QuestId) != "done") quests.Add(t.QuestId);
            List<MapTaskSpot> list = new List<MapTaskSpot>();
            foreach (string id in quests) list.AddRange(items.FindAll(delegate(MapTaskSpot t) { return t.QuestId == id; }));
            return list;
        }

        private Button CreateQuestDoneButton(string questId, string name)
        {
            string was = Quests.StatusOf(questId);
            Button b = CreateInlineTextButton("Quest done", 11.5, FontWeights.SemiBold);
            b.Foreground = AppleGreenBrush;
            b.Margin = new Thickness(10, 0, 0, 0);
            b.VerticalAlignment = VerticalAlignment.Center;
            b.ToolTip = "Marks the whole quest as finished and takes it off this list. Undo is at the top of the list.";
            b.Click += delegate(object s, RoutedEventArgs e)
            {
                e.Handled = true;
                _undoQuest = questId;
                _undoName = name;
                _undoStatus = was;
                _undoProfile = Quests.Current;
                Quests.SetByHand(questId, "done");
            };
            return b;
        }

        // Null when there is nothing to undo, or it was undone or changed in another way
        private Button CreateUndoDoneButton()
        {
            if (_undoQuest == null || _undoProfile != Quests.Current || Quests.StatusOf(_undoQuest) != "done") return null;
            Button b = CreateInlineTextButton("Undo: " + _undoName + " done", 11, FontWeights.SemiBold);
            b.Foreground = AppleBlueBrush;
            b.Margin = new Thickness(0, 0, 12, 0);
            b.Click += delegate(object s, RoutedEventArgs e)
            {
                e.Handled = true;
                string id = _undoQuest;
                _undoQuest = null;
                Quests.SetByHand(id, _undoStatus);
            };
            return b;
        }

        private MapRoute PlanRoute()
        {
            List<List<MapTaskSpot>> picks = RoutePicks();
            if (picks.Count == 0) return null;
            MapRoute route = new MapRoute();
            WorldPoint2D? start = null;
            if (HasLivePositionOnActiveMap()) start = new WorldPoint2D(_lastLocation.X, _lastLocation.Z);

            // Leaving is always last, and you can only do it once
            List<MapTaskSpot> leave = picks.Find(delegate(List<MapTaskSpot> g) { return g[0].Kind == "extract"; });
            if (leave != null) route.EndQuest = leave[0];
            List<List<MapTaskSpot>> stops = picks.FindAll(delegate(List<MapTaskSpot> g) { return g[0].Kind != "extract"; });
            List<MapExtractPoint> exits = new List<MapExtractPoint>();
            if (route.EndQuest != null)
            {
                MapExtractPoint wanted = _activeMap.Extracts.Find(delegate(MapExtractPoint e) { return Math.Abs(e.X - route.EndQuest.X) < 1 && Math.Abs(e.Z - route.EndQuest.Z) < 1; });
                if (wanted != null) exits.Add(wanted);
            }
            else if (_selectedExtract != null) exits.Add(_selectedExtract);
            else
            {
                exits = GetFilteredExtracts().FindAll(IsFreeExtract);
                if (exits.Count == 0) exits = GetFilteredExtracts().FindAll(delegate(MapExtractPoint e) { return !IsHostile(e); });
            }

            RoutePlan plan = RoutePlanner.Plan(start, stops.ConvertAll(delegate(List<MapTaskSpot> g) { return g.ConvertAll(delegate(MapTaskSpot t) { return new WorldPoint2D(t.X, t.Z); }); }), exits.ConvertAll(delegate(MapExtractPoint e) { return new WorldPoint2D(e.X, e.Z); }));
            WorldPoint2D? at = start;
            for (int i = 0; i < plan.Order.Count; i++)
            {
                MapTaskSpot stop = stops[plan.Order[i]][plan.Place[i]];
                WorldPoint2D p = new WorldPoint2D(stop.X, stop.Z);
                route.Stops.Add(stop);
                route.Legs.Add(at == null ? -1 : RoutePlanner.Distance(at.Value, p));
                at = p;
            }
            if (plan.End >= 0)
            {
                MapExtractPoint exit = exits[plan.End];
                route.End = new WorldPoint2D(exit.X, exit.Z);
                route.EndName = exit.Name;
                route.EndNote = exit.Note;
            }
            else if (route.EndQuest != null)
            {
                route.End = new WorldPoint2D(route.EndQuest.X, route.EndQuest.Z);
                route.EndName = route.EndQuest.TaskName;
            }
            if (route.End != null) route.Legs.Add(at == null ? -1 : RoutePlanner.Distance(at.Value, route.End.Value));
            foreach (double leg in route.Legs) route.Length += Math.Max(0, leg);
            return route;
        }

        // ==================== LIST ====================

        private Button CreateRouteButton(MapTaskSpot t, MapRoute route)
        {
            bool on = OnRoute(t);
            int stop = route == null ? -1 : route.Stops.FindIndex(delegate(MapTaskSpot o) { return o.UniqueKey == t.UniqueKey; });
            Button b = CreateInlineTextButton(!on ? "+" : stop >= 0 ? (stop + 1).ToString() : "⚑", 13, FontWeights.Bold);
            b.MinWidth = 20;
            b.Padding = new Thickness(3, 0, 3, 0);
            b.Margin = new Thickness(0, 0, 2, 0);
            b.VerticalAlignment = VerticalAlignment.Center;
            b.Foreground = on ? AppleGreenBrush : TextSecondaryBrush;
            b.ToolTip = on ? "Take it off your route" : "Add it to your route and move the quest to the top";
            b.Visibility = t.NoPlace ? Visibility.Hidden : Visibility.Visible;
            b.Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; ToggleRoute(t); };
            return b;
        }

        private void AddRouteList(MapRoute route)
        {
            if (route == null) return;
            DockPanel head = new DockPanel { Margin = new Thickness(8, 4, 8, 3) };
            Button clear = CreateInlineTextButton("Clear route", 11, FontWeights.SemiBold);
            clear.Foreground = TextSecondaryBrush;
            clear.Click += delegate { ClearRoute(); };
            DockPanel.SetDock(clear, Dock.Right);
            head.Children.Add(clear);
            bool known = HasLivePositionOnActiveMap();
            head.Children.Add(new TextBlock { Text = string.Format("YOUR ROUTE · {0:0} m {1}", route.Length, known ? "in straight lines" : "from the first stop"), FontSize = 11, FontWeight = FontWeights.Bold, Foreground = AppleGreenBrush, ToolTip = "The shortest order, measured in straight lines. Walls, fences and minefields are not taken into account." });
            _bottomListPanel.Children.Add(head);

            for (int i = 0; i < route.Stops.Count; i++)
            {
                MapTaskSpot stop = route.Stops[i];
                Button done = CreateInlineTextButton("Done", 11.5, FontWeights.SemiBold);
                done.Foreground = AppleBlueBrush;
                done.ToolTip = "Takes this stop off the route. The quest itself is not changed.";
                done.Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; ToggleRoute(stop); };
                AddRouteLine((i + 1).ToString(), stop.TaskName, stop.ObjectiveText, route.Legs[i], AppleYellowBrush, done);
            }
            string how = route.EndQuest != null ? "For the quest " + route.EndQuest.TaskName : _selectedExtract != null ? "The extract you picked" : "Best extract for this route. To use another one, click it on the map or under Extracts.";
            if (route.End == null) AddItemNote("No extract fits the filter under Extracts.", AppleOrangeBrush);
            else
            {
                Button change = null;
                if (route.EndQuest != null)
                {
                    change = CreateInlineTextButton("Remove", 11.5, FontWeights.SemiBold);
                    change.Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; ToggleRoute(route.EndQuest); };
                }
                else if (_selectedExtract != null)
                {
                    change = CreateInlineTextButton("Best one", 11.5, FontWeights.SemiBold);
                    change.ToolTip = "Let the route choose the extract";
                    change.Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; _selectedExtract = null; RefreshMapAndLists(); };
                }
                if (change != null) change.Foreground = AppleBlueBrush;
                AddRouteLine("⚑", route.EndName, how + (route.EndNote.Length > 0 ? " · " + route.EndNote : ""), route.Legs[route.Legs.Count - 1], AppleGreenBrush, change);
            }
            if (RoutePicks().FindAll(delegate(List<MapTaskSpot> g) { return g[0].Kind == "extract"; }).Count > 1) AddItemNote("You picked more than one extract quest. One raid can only finish one of them.", AppleOrangeBrush);
        }

        private void AddRouteLine(string mark, string name, string about, double leg, Brush color, Button action)
        {
            DockPanel row = new DockPanel { Margin = new Thickness(8, 3, 8, 3) };
            if (action != null)
            {
                action.Margin = new Thickness(10, 0, 0, 0);
                DockPanel.SetDock(action, Dock.Right);
                row.Children.Add(action);
            }
            TextBlock distance = new TextBlock { Text = leg < 0 ? "start" : string.Format("{0:0}m", leg), FontSize = 12, FontWeight = FontWeights.Bold, Foreground = color, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(distance, Dock.Right);
            row.Children.Add(distance);
            TextBlock number = new TextBlock { Text = mark, Width = 20, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = color, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(number, Dock.Left);
            row.Children.Add(number);
            StackPanel text = new StackPanel();
            text.Children.Add(new TextBlock { Text = name, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = TextPrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
            text.Children.Add(new TextBlock { Text = about, ToolTip = about, FontSize = 11, Foreground = TextSecondaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
            row.Children.Add(text);
            _bottomListPanel.Children.Add(row);
        }

        // ==================== BAR ====================

        private void ShowRouteInBar(MapRoute route)
        {
            bool leaving = route.Stops.Count == 0;
            _compactExtractDot.Fill = leaving ? AppleGreenBrush : AppleYellowBrush;
            _compactExtractTitle.Text = leaving ? route.EndName : "1  " + route.Stops[0].TaskName;
            string rest = leaving ? "Last stop: leave here" : route.Stops[0].ObjectiveText;
            if (!leaving) rest = (route.Stops.Count > 1 ? CountText(route.Stops.Count - 1, "more stop") + ", then " : "Then ") + (route.EndName.Length > 0 ? route.EndName : "no extract") + string.Format(" · {0:0} m", route.Length) + " · " + rest;
            _compactExtractSub.Text = rest;
            _compactExtractDist.Text = "";
            WorldPoint2D? next = leaving ? route.End : new WorldPoint2D(route.Stops[0].X, route.Stops[0].Z);
            if (next != null && HasLivePositionOnActiveMap()) _compactExtractDist.Text = string.Format("{0:0}m {1}", route.Legs[0], BearingToCardinal(BearingBetween(_activeMap, _lastLocation.X, _lastLocation.Z, next.Value.X, next.Value.Z)));
        }

        private Button CreateRouteDoneButton()
        {
            _routeDoneBtn = CreateInlineTextButton("Done", 11, FontWeights.SemiBold);
            _routeDoneBtn.Foreground = AppleBlueBrush;
            _routeDoneBtn.Margin = new Thickness(10, 0, 0, 0);
            _routeDoneBtn.ToolTip = "This stop is done: go on to the next one. The quest itself is not changed.";
            _routeDoneBtn.Click += delegate(object s, RoutedEventArgs e)
            {
                e.Handled = true;
                MapRoute route = PlanRoute();
                if (route != null && route.Stops.Count > 0) ToggleRoute(route.Stops[0]);
            };
            return _routeDoneBtn;
        }

        // ==================== MAP ====================

        private void DrawRoute(MapRoute route, Func<double, double, Point> toCanvas, double cw, double ch, double topPad, double bottomPad)
        {
            List<Point> points = new List<Point>();
            if (HasLivePositionOnActiveMap()) points.Add(toCanvas(_lastLocation.X, _lastLocation.Z));
            foreach (MapTaskSpot t in route.Stops) points.Add(toCanvas(t.X, t.Z));
            if (route.End != null) points.Add(toCanvas(route.End.Value.X, route.End.Value.Z));
            foreach (bool outline in new bool[] { true, false })
            {
                for (int i = 1; i < points.Count; i++)
                {
                    bool leaving = route.End != null && i == points.Count - 1;
                    Line line = new Line { X1 = points[i - 1].X, Y1 = points[i - 1].Y, X2 = points[i].X, Y2 = points[i].Y, IsHitTestVisible = false };
                    line.Stroke = outline ? BrushFromHex("#CC000000") : leaving ? AppleGreenBrush : AppleYellowBrush;
                    line.StrokeThickness = outline ? 4.5 : 2.2;
                    if (!outline) line.StrokeDashArray = new DoubleCollection { 4, 3 };
                    _mapCanvas.Children.Add(line);
                }
            }
            // The first stop on top when two are close together
            for (int last = route.Stops.Count - 1, i; last >= 0; last = i - 1)
            {
                // Stops in the same place share one mark
                i = last;
                while (i > 0 && Dist2D(route.Stops[i - 1].X, route.Stops[i - 1].Z, route.Stops[last].X, route.Stops[last].Z) < 15) i--;
                Point p = toCanvas(route.Stops[i].X, route.Stops[i].Z);
                if (p.X < -20 || p.X > cw + 20 || p.Y < -20 || p.Y > ch + 20) continue;
                string name = route.Stops[i].TaskName;
                AddMapLabel((name.Length > 30 ? name.Substring(0, 29) + "…" : name) + (last > i ? " +" + (last - i) : ""), AppleYellowBrush, new Point(p.X + (last > i ? 9 : 4), p.Y), cw, ch, topPad, bottomPad);
                Border badge = new Border
                {
                    Width = last > i ? 30 : 18,
                    Height = 18,
                    CornerRadius = new CornerRadius(9),
                    Background = AppleYellowBrush,
                    BorderBrush = Brushes.Black,
                    BorderThickness = new Thickness(1.5),
                    IsHitTestVisible = false,
                    Child = new TextBlock { Text = (i + 1) + (last > i ? "-" + (last + 1) : ""), FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                };
                Canvas.SetLeft(badge, p.X - badge.Width / 2);
                Canvas.SetTop(badge, p.Y - 9);
                _mapCanvas.Children.Add(badge);
            }
            if (route.End == null) return;
            Point end = toCanvas(route.End.Value.X, route.End.Value.Z);
            if (end.X > -20 && end.X < cw + 20 && end.Y > -20 && end.Y < ch + 20) AddMapLabel("⚑ " + route.EndName, AppleGreenBrush, end, cw, ch, topPad, bottomPad);
        }
    }
}
