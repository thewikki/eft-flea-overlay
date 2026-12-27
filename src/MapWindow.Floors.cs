using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TarkovOverlay
{
    // The floor buttons, and what is dimmed because it lies on another floor
    public partial class MapWindow
    {
        private const double OtherFloorOpacity = 0.4;

        private MapFloor _floor; // What you look at; null for the map picture itself
        private MapFloor _floorFailed;
        private StackPanel _floorPanel;
        private Border _floorChip;
        private string _floorChipState = "";

        private UIElement BuildFloorChip()
        {
            _floorPanel = new StackPanel();
            _floorChip = new Border
            {
                Background = BgChipBrush,
                BorderBrush = BorderChipBrush,
                BorderThickness = new Thickness(1.0),
                CornerRadius = new CornerRadius(14),
                MinWidth = 40,
                Padding = new Thickness(3, 5, 3, 5),
                Child = _floorPanel
            };
            // Shrinks when the window is too low for all decks of Icebreaker
            return new Viewbox
            {
                Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.DownOnly,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 50, 58, 62),
                Child = _floorChip
            };
        }

        private MapFloor ShownFloor()
        {
            if (_activeMap == null) return null;
            return _floor != null && string.Equals(_floor.Map, _activeMap.NormalizedName, StringComparison.OrdinalIgnoreCase) ? _floor : MapFloors.Base(_activeMap.NormalizedName);
        }

        private void ShowFloorOf(double x, double y, double z)
        {
            if (_activeMap == null) return;
            _floor = MapFloors.At(_activeMap.NormalizedName, x, y, z);
            _floorFailed = null;
        }

        private int FloorSide(double x, double y, double z)
        {
            MapFloor shown = ShownFloor();
            return shown == null ? 0 : MapFloors.Side(shown, MapFloors.At(_activeMap.NormalizedName, x, y, z), x, z);
        }

        private void RefreshFloorChip()
        {
            List<MapFloor> floors = MapFloors.For(_activeMap.NormalizedName);
            MapFloor shown = ShownFloor();
            MapFloor yours = floors.Count > 0 && HasLivePositionOnActiveMap() ? MapFloors.At(_activeMap.NormalizedName, _lastLocation.X, _lastLocation.Y, _lastLocation.Z) : null;
            string state = _activeMap.NormalizedName + "|" + (shown != null ? shown.Label : "") + "|" + (yours != null ? yours.Label : "");
            if (state == _floorChipState) return; // Called for every step of a drag
            _floorChipState = state;
            _floorChip.Visibility = floors.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
            _floorPanel.Children.Clear();
            foreach (MapFloor f in floors)
            {
                MapFloor captured = f;
                Button b = CreateInlineTextButton(f.Label + (f == yours ? " •" : ""), 10, FontWeights.Bold);
                b.Foreground = f == shown ? AppleYellowBrush : TextSecondaryBrush;
                b.Padding = new Thickness(4, 3, 4, 3);
                b.HorizontalAlignment = HorizontalAlignment.Stretch;
                b.ToolTip = f.Name + (f == yours ? ": you are here" : "");
                b.Click += delegate
                {
                    _floor = captured;
                    _floorFailed = null;
                    RedrawMapCanvas();
                };
                _floorPanel.Children.Add(b);
            }
        }

        private void LoadFloor(MapFloor floor)
        {
            System.Threading.Tasks.Task<BitmapImage> task = MapImageService.LoadFloorAsync(floor);
            if (_floorLoading == floor) return;
            _floorLoading = floor;
            task.ContinueWith(delegate(System.Threading.Tasks.Task<BitmapImage> t)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_floorLoading == floor) _floorLoading = null;
                    if (ShownFloor() != floor) return;
                    if (t.Result == null) _floorFailed = floor;
                    RedrawMapCanvas();
                }));
            });
        }

        private MapFloor _floorLoading;

        // Faint, with a small arrow that says whether it is above or below the floor you look at
        private void MarkOtherFloor(UIElement mark, int side, Point at, double halfWidth, Brush arrow)
        {
            if (side == 0) return;
            mark.Opacity = OtherFloorOpacity;
            if (arrow == null) return;
            TextBlock t = new TextBlock { Text = side > 0 ? "▲" : "▼", FontSize = 7, Foreground = arrow, Opacity = 0.75, IsHitTestVisible = false };
            Canvas.SetLeft(t, at.X + halfWidth);
            Canvas.SetTop(t, at.Y - 9);
            _mapCanvas.Children.Add(t);
        }
    }
}
