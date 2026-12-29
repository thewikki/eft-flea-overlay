using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace TarkovOverlay
{
    // The bottom panel: its size, which maps' quests it lists, and keeping a picked place in view beside it
    public partial class MapWindow
    {
        // ==================== SIZE ====================

        private const double MinSheetHeight = 160.0;
        private const double MinDockWidth = 760.0; // The tabs and filters need this much
        private const double DockSideMargin = 14.0;

        private Grid _dockHost;
        private readonly List<Border> _sheetGrips = new List<Border>();

        private UIElement WrapDock(Border dock)
        {
            _dockHost = new Grid { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(DockSideMargin, 0, DockSideMargin, 12) };
            _dockHost.Children.Add(dock);
            foreach (int side in new int[] { 0, -1, 1 }) // The top, left and right edge
            {
                Border grip = new Border
                {
                    Background = Brushes.Transparent,
                    Cursor = side == 0 ? Cursors.SizeNS : Cursors.SizeWE,
                    HorizontalAlignment = side == 0 ? HorizontalAlignment.Stretch : side < 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right,
                    VerticalAlignment = side == 0 ? VerticalAlignment.Top : VerticalAlignment.Stretch,
                    Margin = side == 0 ? new Thickness(22, -3, 22, 0) : new Thickness(-3, 22, -3, 22),
                    ToolTip = "Drag to resize, double-click for automatic size",
                    Visibility = Visibility.Collapsed
                };
                if (side == 0) grip.Height = 9;
                else grip.Width = 9;
                ToolTipService.SetInitialShowDelay(grip, 1200);
                MakeSheetDrag(grip, side, false);
                _sheetGrips.Add(grip);
                _dockHost.Children.Add(grip);
            }
            return _dockHost;
        }

        // side: 0 = height, -1 = left edge, 1 = right edge. A click without a drag can open or close the panel
        private void MakeSheetDrag(FrameworkElement grip, int side, bool clickToggles)
        {
            bool down = false, dragged = false;
            Point from = new Point();
            double height = 0, left = 0, right = 0;
            grip.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (!clickToggles && e.ClickCount == 2)
                {
                    if (side == 0) _state.SheetHeight = 0;
                    else _state.SheetLeft = _state.SheetRight = 0;
                    StateStore.Save(_state);
                    UpdateSheetSize();
                    return;
                }
                from = e.GetPosition(_clippedContentHost);
                height = _expandedSheetGrid.ActualHeight;
                left = _dockHost.Margin.Left - DockSideMargin;
                right = _dockHost.Margin.Right - DockSideMargin;
                dragged = false;
                down = grip.CaptureMouse();
            };
            grip.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!down || !_isSheetExpanded) return;
                Vector moved = e.GetPosition(_clippedContentHost) - from;
                if (!dragged && Math.Abs(side == 0 ? moved.Y : moved.X) < 4) return;
                dragged = true;
                if (side == 0) _state.SheetHeight = Math.Max(MinSheetHeight, Math.Min(MaxSheetHeight(), height - moved.Y));
                else
                {
                    double room = Math.Max(0, _clippedContentHost.ActualWidth - 2 * DockSideMargin - MinDockWidth);
                    if (side < 0) _state.SheetLeft = Math.Max(0, Math.Min(room - right, left + moved.X));
                    else _state.SheetRight = Math.Max(0, Math.Min(room - left, right - moved.X));
                }
                UpdateSheetSize();
            };
            grip.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (!down) return;
                e.Handled = true;
                bool click = !dragged;
                grip.ReleaseMouseCapture();
                if (click && clickToggles) SetSheetExpanded(!_isSheetExpanded);
            };
            grip.LostMouseCapture += delegate
            {
                if (down && dragged) StateStore.Save(_state);
                down = false;
            };
        }

        // The title and the tabs always stay in view
        private double MaxSheetHeight()
        {
            return Math.Max(MinSheetHeight, _clippedContentHost.ActualHeight - CanvasTopSafePad - CanvasBottomSafePad);
        }

        private void UpdateSheetSize()
        {
            if (_dockHost == null || _clippedContentHost.ActualHeight < 1) return;
            // A size you chose stays the same however long the list is; otherwise the panel fits its list
            bool own = _state.SheetHeight > 0;
            double k = Math.Min(1.0, Math.Min(ActualWidth / 820.0, ActualHeight / 480.0));
            double h = own ? Math.Max(MinSheetHeight, Math.Min(MaxSheetHeight(), _state.SheetHeight)) : Math.Max(SheetHeight, Math.Round(ActualHeight / k * 0.45));
            _expandedSheetGrid.MaxHeight = h;
            _expandedSheetGrid.Height = own ? h : double.NaN;
            _listScroller.MaxHeight = h;

            double room = Math.Max(0, _clippedContentHost.ActualWidth - 2 * DockSideMargin - MinDockWidth);
            double left = Math.Max(0, _state.SheetLeft), right = Math.Max(0, _state.SheetRight);
            double shrink = left + right > room ? room / (left + right) : 1.0; // A smaller window than when you chose it
            _dockHost.Margin = new Thickness(DockSideMargin + left * shrink, 0, DockSideMargin + right * shrink, 12);
        }

        // ==================== A PICKED PLACE STAYS IN VIEW ====================

        // The panel stays open when you pick something in it, so the map moves if the place would be behind it
        private void RevealOnMap(double x, double z)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                MapVisualMeta meta = _activeMap != null ? MapImageService.GetMeta(_activeMap.NormalizedName) : null;
                if (meta == null || !_isSheetExpanded || _drawW < 1 || _drawH < 1) return;
                Point dock = _dockHost.TranslatePoint(new Point(0, 0), _mapCanvas);
                if (dock.Y < CanvasTopSafePad + 80) return; // No map left to show it on
                double u, v;
                meta.WorldToImageUV(x, z, out u, out v);
                Point at = new Point(_drawLeft + u * _drawW, _drawTop + v * _drawH);
                bool onScreen = at.X > 20 && at.X < _mapCanvas.ActualWidth - 20 && at.Y > CanvasTopSafePad && at.Y < _mapCanvas.ActualHeight - 20;
                bool behind = at.Y > dock.Y - 20 && at.X > dock.X - 20 && at.X < dock.X + _dockHost.ActualWidth + 20;
                if (onScreen && !behind) return;

                double zoom = Math.Max(_zoom, 2.5); // At less the map cannot be moved far enough
                double drawH = _drawH * zoom / _zoom;
                _zoom = zoom;
                _viewU = u;
                _viewV = v + (ViewCenter().Y - (CanvasTopSafePad + dock.Y) * 0.5) / drawH;
                QueueRedraw();
            }));
        }

        // ==================== WHICH MAPS' QUESTS ====================

        private const string TaskMapsAll = "all", TaskMapsOwn = "auto", TaskMapsNone = "none";

        private WrapPanel _taskMapPanel;
        private string _taskMapPanelShows;
        private bool _raidOwnMap; // A raid lists its own map until you pick something else, and what you had comes back after it

        private List<string> TaskMaps
        {
            get
            {
                if (_raidTasksOnly || _raidOwnMap) return new List<string> { TaskMapsOwn };
                if (_state.TaskMaps != null && _state.TaskMaps.Count > 0) return _state.TaskMaps;
                return new List<string> { _state.TasksAllMaps ? TaskMapsAll : TaskMapsOwn }; // As chosen before there was a list of maps
            }
        }

        private bool TasksOfAllMaps
        {
            get { return TaskMaps.Contains(TaskMapsAll); }
        }

        private bool ListsTasksOf(TarkovMapData m)
        {
            List<string> picked = TaskMaps;
            return picked.Contains(TaskMapsAll) || (m == _activeMap && picked.Contains(TaskMapsOwn)) || picked.Contains(m.NormalizedName);
        }

        private void PickTaskMap(string which)
        {
            List<string> picked = new List<string>(TaskMaps);
            _raidOwnMap = false;
            _raidTasksOnly = false;
            if (which == TaskMapsAll || which == TaskMapsOwn) picked = new List<string> { which };
            else
            {
                picked.Remove(TaskMapsAll);
                picked.Remove(TaskMapsOwn);
                if (!picked.Remove(which)) picked.Add(which);
                if (picked.Count == 0) picked.Add(TaskMapsAll);
            }
            _state.TaskMaps = picked;
            StateStore.Save(_state);
            _listScroller.ScrollToTop();
            RefreshMapAndLists();
        }

        private UIElement BuildTaskMapPanel()
        {
            _taskMapPanel = new WrapPanel { Margin = new Thickness(1, 0, 0, 6), Visibility = Visibility.Collapsed };
            return _taskMapPanel;
        }

        private void RefreshTaskMapPanel(bool onTasksTab)
        {
            if (_taskMapPanel == null) return;
            _taskMapPanel.Visibility = onTasksTab ? Visibility.Visible : Visibility.Collapsed;
            if (!onTasksTab || _activeMap == null) return;
            List<string> picked = TaskMaps;
            string shows = _activeMap.Name + "|" + _maps.Count + "|" + string.Join(",", picked);
            if (shows == _taskMapPanelShows) return;
            _taskMapPanelShows = shows;

            _taskMapPanel.Children.Clear();
            AddTaskMapButton("Current map (" + _activeMap.Name + ")", TaskMapsOwn, picked, "The map that is open, also when it changes. Quests for any map are listed while you have them.");
            AddTaskMapButton("All maps", TaskMapsAll, picked, "Every quest, those of the open map first");
            _taskMapPanel.Children.Add(CreateVerticalHairline(4));
            AddTaskMapButton("No map", TaskMapsNone, picked, "Quests that are not tied to a map");
            foreach (TarkovMapData m in _maps)
            {
                if (m.Tasks.Count > 0) AddTaskMapButton(m.Name, m.NormalizedName, picked, "Click more maps to list them together");
            }
        }

        private void AddTaskMapButton(string text, string which, List<string> picked, string tip)
        {
            Button b = CreateFilterButton(text);
            b.ToolTip = tip;
            SetPicked(b, picked.Contains(which));
            b.Click += delegate { PickTaskMap(which); };
            _taskMapPanel.Children.Add(b);
        }

        // ==================== WITH AND WITHOUT A KEY OR ITEM ====================

        // Puts what you can just go and do first, keeping the order within both groups. Returns how many those are
        private static int FreeFirst(List<MapTaskSpot> spots)
        {
            List<MapTaskSpot> free = spots.FindAll(delegate(MapTaskSpot t) { return t.Needs.Count == 0; });
            List<MapTaskSpot> rest = spots.FindAll(delegate(MapTaskSpot t) { return t.Needs.Count > 0; });
            spots.Clear();
            spots.AddRange(free);
            spots.AddRange(rest);
            return free.Count;
        }

        private static void AddGroupHeadings(Dictionary<int, string> headings, int from, int count, int free, string map)
        {
            string on = "ON " + map.ToUpperInvariant();
            if (free > 0) headings[from] = on + "  ·  NOTHING NEEDED";
            if (free < count) headings[from + free] = on + "  ·  BRING A KEY OR ITEM";
        }
    }
}
