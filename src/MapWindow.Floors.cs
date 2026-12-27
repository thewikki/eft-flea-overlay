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
        private Button _namesBtn;

        // Shops and buildings: small, over the loot dots but under everything else, only when zoomed in enough, and never over each other
        private void DrawNames(Func<double, double, Point> toCanvas, double cw, double ch, double topPad, double bottomPad)
        {
            List<MapName> names = MapNames.For(_activeMap.NormalizedName);
            _namesBtn.Visibility = names.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            _namesBtn.Foreground = _state.MapNamesHidden ? TextOffBrush : AppleYellowBrush;
            _namesBtn.ToolTip = _state.MapNamesHidden ? "Show the names of shops and buildings" : "Hide the names of shops and buildings (small ones show when you zoom in)";
            if (_state.MapNamesHidden) return;

            MapFloor shown = ShownFloor();
            List<Rect> taken = new List<Rect>();
            foreach (MapName n in names)
            {
                bool shop = n.Size < 80;
                if (_zoom < (shop ? 2.6 : 1.4) || !n.IsOn(shown)) continue;
                Point p = toCanvas(n.X, n.Z);
                if (p.X < 0 || p.X > cw || p.Y < topPad || p.Y > ch - bottomPad) continue;
                TextBlock t = new TextBlock
                {
                    Text = n.Text,
                    FontSize = shop ? 8.5 : 10,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = NameBrush,
                    Background = NameBackBrush,
                    Padding = new Thickness(3, 0, 3, 1),
                    IsHitTestVisible = false,
                    Tag = "name"
                };
                t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Rect place = new Rect(p.X - t.DesiredSize.Width / 2, p.Y - t.DesiredSize.Height / 2, t.DesiredSize.Width, t.DesiredSize.Height);
                if (taken.Exists(delegate(Rect r) { return r.IntersectsWith(place); })) continue;
                taken.Add(place);
                Canvas.SetLeft(t, place.X);
                Canvas.SetTop(t, place.Y);
                _mapCanvas.Children.Add(t);
            }
        }

        private static readonly SolidColorBrush NameBrush = BrushFromHex("#D8FFFFFF");
        private static readonly SolidColorBrush NameBackBrush = BrushFromHex("#60000000");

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
