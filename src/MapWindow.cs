using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace TarkovOverlay
{
    public partial class MapWindow : Window
    {
        // Dynamic Island Design Tokens (matched 1:1 with OverlayWindow.cs)
        private static readonly SolidColorBrush BgOuterFrameBrush = BrushFromHex("#FF0B0D11");
        private static readonly SolidColorBrush BgIslandBrush = BrushFromHex("#F60F1217");
        private static readonly SolidColorBrush BgChipBrush = BrushFromHex("#EE0F1217");
        private static readonly SolidColorBrush BgPopoverItemBrush = BrushFromHex("#0DFFFFFF");
        private static readonly SolidColorBrush BgPopoverHoverBrush = BrushFromHex("#1FFFFFFF");
        private static readonly SolidColorBrush BgRowHoverBrush = BrushFromHex("#0EFFFFFF");
        private static readonly SolidColorBrush BgRowSelectedYellowBrush = BrushFromHex("#1EFFD60A");
        private static readonly SolidColorBrush BgRowSelectedPurpleBrush = BrushFromHex("#1EBF5AF2");
        private static readonly SolidColorBrush BgPillLiveBrush = BrushFromHex("#2A30D158");
        private static readonly SolidColorBrush BgPillStandbyBrush = BrushFromHex("#16FFFFFF");
        private static readonly SolidColorBrush BgSearchBrush = BrushFromHex("#10FFFFFF");

        private static readonly SolidColorBrush DividerHairlineBrush = BrushFromHex("#1AFFFFFF");
        private static readonly SolidColorBrush RowHairlineBrush = BrushFromHex("#12FFFFFF");
        private static readonly SolidColorBrush GrabberPillBrush = BrushFromHex("#44FFFFFF");

        private static readonly SolidColorBrush BorderStandbyBrush = BrushFromHex("#24FFFFFF");
        private static readonly SolidColorBrush BorderChipBrush = BrushFromHex("#1EFFFFFF");
        private static readonly SolidColorBrush BorderYellowBrush = BrushFromHex("#90FFD60A");
        private static readonly SolidColorBrush BorderGreenLiveBrush = BrushFromHex("#7030D158");
        private static readonly SolidColorBrush BorderGreenNotchBrush = BrushFromHex("#9030D158");
        private static readonly SolidColorBrush BorderGreenFlashBrush = BrushFromHex("#FF30D158");
        private static readonly SolidColorBrush BorderPurpleBrush = BrushFromHex("#CCBF5AF2");

        private static readonly SolidColorBrush AppleYellowBrush = BrushFromHex("#FFFFD60A");
        private static readonly SolidColorBrush AppleYellowSoftBrush = BrushFromHex("#FFC9B458");
        private static readonly SolidColorBrush AppleGreenBrush = BrushFromHex("#FF30D158");
        private static readonly SolidColorBrush AppleCyanBrush = BrushFromHex("#FF64D2FF");
        private static readonly SolidColorBrush AppleOrangeBrush = BrushFromHex("#FFFF9F0A");
        private static readonly SolidColorBrush AppleRedBrush = BrushFromHex("#FFFF453A");
        private static readonly SolidColorBrush ApplePurpleBrush = BrushFromHex("#FFBF5AF2");
        private static readonly SolidColorBrush AppleBlueBrush = BrushFromHex("#FF5AC8FA");

        private static readonly SolidColorBrush BgLabelBrush = BrushFromHex("#EE0F1217");  // Names on the map
        private static readonly SolidColorBrush BgPickedBrush = BrushFromHex("#24FFD60A"); // The chosen filter

        private static readonly SolidColorBrush TextPrimaryBrush = BrushFromHex("#FFFFFFFF");
        private static readonly SolidColorBrush TextSecondaryBrush = BrushFromHex("#FFB8BBC4");
        private static readonly SolidColorBrush TextMutedBrush = BrushFromHex("#FF969AA5");
        private static readonly SolidColorBrush TextOffBrush = BrushFromHex("#FF70747E");

        private const double ShellShadowMargin = 16.0;
        private const double CanvasTopSafePad = 66.0;
        private const double CanvasBottomSafePad = 92.0;
        private const double CanvasSideSafePad = 10.0;

        private readonly OverlayState _state;
        private List<TarkovMapData> _maps = new List<TarkovMapData>();
        private TarkovMapData _activeMap;
        private string _liveRaidMapNormalizedName;
        private string _detectReason = "";
        private bool _mapLocked;
        private bool _inRaid;     // Seen in the log or from a screenshot
        private bool _pickedMap;  // Chosen by hand in the menu, so the next screenshot belongs to it
        private Button _unlockBtn;
        private DateTime? _lastPinUtc;
        private ScreenshotLocation _lastLocation;
        private List<ScreenshotLocation> _raidTrail = new List<ScreenshotLocation>();

        private MapExtractPoint _selectedExtract;
        private MapKey _selectedKey;
        internal QuestProgress Quests;
        private bool _showLootLayer;
        private List<string> _lootNearDrawn = new List<string>(); // For the legend
        private Button _lootNearBtn, _scavExtractsBtn;
        private Button _layerLootBtn;
        private Border _legend;
        private StackPanel _legendPanel;
        private bool _showUnLayer;
        private Button _layerUnBtn;
        private static readonly SolidColorBrush UnBlueBrush = BrushFromHex("#FF1E7BE0");
        private static readonly string[] UnKinds = { "response", "soldier", "sniper", "security" };
        private Button _tabLootBtn;
        private TextBlock _tabLootText;
        private Border _tabLootUnderline;
        private StackPanel _lootPanel;
        private Button _lootToggleBtn;
        private static readonly SolidColorBrush LootGoldBrush = BrushFromHex("#FFFFC400");
        private static readonly SolidColorBrush LootLimeBrush = BrushFromHex("#FFB8F34A");
        private static readonly SolidColorBrush LootPinkBrush = BrushFromHex("#FFFF8AC4");
        private static readonly SolidColorBrush LootWhiteBrush = BrushFromHex("#FFE8E8ED");
        private static readonly SolidColorBrush LootTanBrush = BrushFromHex("#FFD2A679");
        private string _keyFilter = "all"; // "all" or "quest"
        private string _keySearchQuery = "";
        private bool _showKeysLayer;
        private Button _layerKeysBtn;
        private StackPanel _keyFilterPanel;
        private Dictionary<string, Button> _keyFilterButtons = new Dictionary<string, Button>();
        private Button _tabKeysBtn;
        private TextBlock _tabKeysText;
        private Border _tabKeysUnderline;
        private MapTaskSpot _selectedTask;

        private string _activeBottomTab = "extracts"; // "extracts", "tasks", "keys", "loot", "items" or "stash"
        private bool _raidTasksOnly;                  // "This raid" is picked: Tasks has only this map and any map
        private string _taskFilterBefore;             // What the Tasks filter was before "This raid"
        private string _extractFilter = "pmc";        // "raid", "pmc", "scav", "all"
        private ExtractListMatch _raidExtracts;       // Read from the in-game list; null until then
        private TarkovMapData _raidExtractsMap;
        private string _taskFilter = "todo";          // "todo", "active", "all", "quest_item", "pinned"
        private string _taskSearchQuery = "";
        private System.Windows.Threading.DispatcherTimer _searchTimer;
        private ScrollViewer _listScroller;
        private int _listRun; // Goes up when the list is made again

        private bool _showTasksLayer; // Tasks and bosses start hidden to keep the map clear
        private bool _showBossesLayer;
        private bool _showHazardsLayer = true;

        // Map view: _viewU/_viewV is the map point (0..1) shown in the middle, _zoom 1 = whole map
        private const double MaxZoom = 8.0;
        private double _zoom = 1.0;
        private double _viewU = 0.5;
        private double _viewV = 0.5;
        private double _drawW, _drawH, _drawLeft, _drawTop;
        private string _viewMapName;
        private bool _panArmed;
        private bool _isPanning;
        private Point _panLast;
        private bool _redrawQueued;
        private bool _isLoadingActiveMapImage;
        private bool _pendingShowOnMapsLoaded;
        private bool _isSheetExpanded;
        private bool _isMapPopoverOpen;
        private bool _isFlashing;
        private bool _hasPositionedOnce;
        private bool _isAdaptingSize;
        private HashSet<string> _pinnedTasks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private DispatcherTimer _flashResetTimer;

        // Outer shell & clipped map layer
        private Border _outerShadowBorder;
        private DropShadowEffect _outerShadow;
        private Grid _clippedContentHost;
        private Border _outerFrameBorder;
        private Canvas _mapCanvas;
        private Border _topDragStrip;
        private Grid _rootShell;
        private Grid _resizeGrips;
        private const double MinMapWidth = 480.0;
        private const double MinMapHeight = 340.0;

        // Layer 1: Top-Center Dynamic Island Notch + Popover
        private Border _topNotchBorder;
        private DropShadowEffect _topNotchShadow;
        private Ellipse _notchStatusDot;
        private DropShadowEffect _notchDotGlow;
        private Button _mapDropdownBtn;
        private TextBlock _mapDropdownLabel;
        private Border _zoomChip;
        private Button _lockChipBtn;
        private TextBlock _notchThreatText;
        private TextBlock _notchSubLeftText;
        private TextBlock _notchSubRightText;

        private Border _popoverBackdrop;
        private Border _mapPopoverBorder;
        private UniformGrid _mapPopoverGrid;

        // Layer 2: Slim Floating Corner Chips
        private Button _autoDeleteBtn;
        private Button _layerTasksBtn;
        private Button _layerBossesBtn;
        private Button _layerHazardsBtn;
        private Button _zoomResetBtn;
        private Button _pricesBtn;

        // Layer 3: Slim Bottom Dynamic Island Dock + Expandable Drawer Sheet
        private Border _bottomDockBorder;
        private DropShadowEffect _bottomDockShadow;
        private Grid _compactDockGrid;
        private DockPanel _sheetTopBar;
        private StackPanel _sheetFilters;
        private Button _sheetArrow;

        // Compact Dock Left Half (Extract)
        private Ellipse _compactExtractDot;
        private TextBlock _compactExtractTitle;
        private TextBlock _compactExtractDist;
        private TextBlock _compactExtractSub;

        // Compact Dock Right Half (Task / Quest)

        // Expanded Sheet Controls
        private Grid _expandedSheetGrid;
        private Button _tabExtractsBtn;
        private TextBlock _tabExtractsText;
        private Border _tabExtractsUnderline;
        private Button _tabTasksBtn;
        private TextBlock _tabTasksText;
        private Border _tabTasksUnderline;
        private StackPanel _extractFilterPanel;
        private StackPanel _taskFilterPanel;
        private Button _meBtn;
        private Button _taskMapsBtn;
        private Button _taskOptionalBtn;
        private Grid _taskSearchContainer;
        private TextBox _taskSearchBox;
        private TextBlock _taskSearchPlaceholder;
        private Button _taskSearchClearBtn;
        private StackPanel _bottomListPanel;

        private Dictionary<string, Button> _extractFilterButtons = new Dictionary<string, Button>();
        private Dictionary<string, Button> _taskFilterButtons = new Dictionary<string, Button>();

        public event Action<bool> AutoDeleteChanged;
        public event Action PriceToggleRequested;

        public MapWindow(OverlayState state)
        {
            _state = state;
            Quests = new QuestProgress(System.IO.Path.Combine(StateStore.GetFolder(), "quests.json"));
            Quests.Changed += delegate { Dispatcher.BeginInvoke(new Action(delegate { UpdateQuestsFromStash(); RefreshMapAndLists(); })); };
            InitStash();
            if (_state.PinnedTasks != null)
            {
                foreach (string k in _state.PinnedTasks)
                {
                    if (!string.IsNullOrEmpty(k)) _pinnedTasks.Add(k);
                }
            }

            Title = "EFT Spawn, Task & Extract Map";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = true; // So a minimized map can be brought back from the taskbar
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            FontFamily = new FontFamily("Segoe UI");

            ApplyDarkScrollBarStyle();
            RestoreButtons();
            BuildUi();
            PositionOnSecondMonitor();

            _flashResetTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1400) };
            _flashResetTimer.Tick += delegate
            {
                _flashResetTimer.Stop();
                _isFlashing = false;
                UpdateLiveIndicatorsAndBanner();
            };

            Closing += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                e.Cancel = true;
                Hide();
            };

            SizeChanged += delegate
            {
                UpdateUiScale();
                UpdateClipGeometry();
                RedrawMapCanvas();
            };
        }

        private static System.Collections.Concurrent.ConcurrentDictionary<string, SolidColorBrush> _brushes;

        private static SolidColorBrush BrushFromHex(string hex)
        {
            // Made on first use: the colours above are filled in before other static fields would be
            if (_brushes == null) System.Threading.Interlocked.CompareExchange(ref _brushes, new System.Collections.Concurrent.ConcurrentDictionary<string, SolidColorBrush>(), null);
            return _brushes.GetOrAdd(hex, MakeBrush);
        }

        private static SolidColorBrush MakeBrush(string hex)
        {
            Color color = (Color)ColorConverter.ConvertFromString(hex);
            SolidColorBrush b = new SolidColorBrush(color);
            b.Freeze();
            return b;
        }

        private static Color ColorFromHex(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }

        private bool IsViewingLiveRaidMap()
        {
            return _activeMap != null &&
                   !string.IsNullOrEmpty(_liveRaidMapNormalizedName) &&
                   string.Equals(_activeMap.NormalizedName, _liveRaidMapNormalizedName, StringComparison.OrdinalIgnoreCase);
        }

        private bool HasLivePositionOnActiveMap()
        {
            return _lastLocation != null && IsViewingLiveRaidMap();
        }

        public void SetMaps(List<TarkovMapData> maps)
        {
            _maps = maps ?? new List<TarkovMapData>();
            if (_maps.Count == 0) return;
            Quests.SetCatalog(_maps[0].Quests);
            _needsByItem = null;
            UpdateQuestsFromStash();

            TarkovMapData chosen = null;
            if (!string.IsNullOrEmpty(_liveRaidMapNormalizedName))
            {
                chosen = FindMapByNorm(_liveRaidMapNormalizedName);
            }
            if (chosen == null && !string.IsNullOrEmpty(_state.SelectedMapName))
            {
                foreach (TarkovMapData m in _maps)
                {
                    if (string.Equals(m.Name, _state.SelectedMapName, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(m.NormalizedName, _state.SelectedMapName, StringComparison.OrdinalIgnoreCase))
                    {
                        chosen = m;
                        break;
                    }
                }
            }
            _activeMap = chosen ?? _maps[0];
            EnsureActiveMapImageLoaded();
            AdaptWindowSizeForActiveMap(!_hasPositionedOnce);
            RebuildMapPopover();
            RefreshMapAndLists();
            if (_pendingShowOnMapsLoaded)
            {
                _pendingShowOnMapsLoaded = false;
                ShowWithoutStealingFocus();
            }
        }

        private TarkovMapData FindMapByNorm(string norm)
        {
            if (_maps == null || string.IsNullOrEmpty(norm)) return null;
            foreach (TarkovMapData m in _maps)
            {
                if (string.Equals(m.NormalizedName, norm, StringComparison.OrdinalIgnoreCase)) return m;
            }
            return null;
        }

        public void EnsureActiveMapImageLoaded()
        {
            if (_activeMap == null) return;
            string norm = _activeMap.NormalizedName;
            if (MapImageService.TryGetCachedInMemory(norm) != null)
            {
                _isLoadingActiveMapImage = false;
                return;
            }

            _isLoadingActiveMapImage = true;
            MapImageService.GetOrLoadMapImageAsync(norm).ContinueWith(delegate(System.Threading.Tasks.Task<BitmapImage> t)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_activeMap != null && string.Equals(_activeMap.NormalizedName, norm, StringComparison.OrdinalIgnoreCase))
                    {
                        _isLoadingActiveMapImage = false;
                        AdaptWindowSizeForActiveMap(false);
                        RedrawMapCanvas();
                    }
                }));
            });
        }

        private void GetTargetScreenWorkArea(out double waLeft, out double waTop, out double waW, out double waH, bool preferCurrentScreen)
        {
            Forms.Screen target = null;
            if (preferCurrentScreen && _hasPositionedOnce && Width > 100 && Height > 100)
            {
                double scaleXInv = 1.0, scaleYInv = 1.0;
                PresentationSource srcInv = PresentationSource.FromVisual(this);
                if (srcInv != null && srcInv.CompositionTarget != null)
                {
                    Matrix mInv = srcInv.CompositionTarget.TransformToDevice;
                    scaleXInv = mInv.M11;
                    scaleYInv = mInv.M22;
                }
                int cx = (int)Math.Round((Left + Width * 0.5) * scaleXInv);
                int cy = (int)Math.Round((Top + Height * 0.5) * scaleYInv);
                target = Forms.Screen.FromPoint(new Drawing.Point(cx, cy));
            }

            if (target == null)
            {
                foreach (Forms.Screen sc in Forms.Screen.AllScreens)
                {
                    if (!sc.Primary)
                    {
                        target = sc;
                        break;
                    }
                }
            }
            if (target == null) target = Forms.Screen.PrimaryScreen;

            Drawing.Rectangle wa = target.WorkingArea;
            double scaleX = 1.0, scaleY = 1.0;
            PresentationSource src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
            {
                Matrix m = src.CompositionTarget.TransformFromDevice;
                scaleX = m.M11;
                scaleY = m.M22;
            }

            waLeft = wa.Left * scaleX;
            waTop = wa.Top * scaleY;
            waW = wa.Width * scaleX;
            waH = wa.Height * scaleY;
        }

        private double ComputeActiveMapAspectRatio()
        {
            if (_activeMap == null) return 0.62;
            BitmapImage bmp = MapImageService.TryGetCachedInMemory(_activeMap.NormalizedName);
            if (bmp != null && bmp.PixelWidth > 0 && bmp.PixelHeight > 0)
            {
                return (double)bmp.PixelHeight / (double)bmp.PixelWidth;
            }
            MapVisualMeta meta = MapImageService.GetMeta(_activeMap.NormalizedName);
            if (meta != null && meta.CropWidth > 1.0 && meta.CropHeight > 1.0)
            {
                return meta.CropHeight / meta.CropWidth;
            }
            return 0.65;
        }

        private void AdaptWindowSizeForActiveMap(bool recenterOnTargetMonitor)
        {
            if (_isAdaptingSize || WindowState == WindowState.Minimized) return;
            _isAdaptingSize = true;
            try
            {
                double waLeft, waTop, waW, waH;
                GetTargetScreenWorkArea(out waLeft, out waTop, out waW, out waH, !recenterOnTargetMonitor);

                double desiredW = Math.Min(920.0, Math.Max(700.0, waW - 40.0));
                desiredW = Math.Min(desiredW, waW - 16.0);

                double innerW = Math.Max(400.0, desiredW - ShellShadowMargin * 2.0);
                double usableMapW = Math.Max(320.0, innerW - CanvasSideSafePad * 2.0);
                double aspect = ComputeActiveMapAspectRatio();

                // Match height cleanly to map aspect ratio + safe padding for top notch & bottom dock
                double idealInnerH = usableMapW * aspect + CanvasTopSafePad + CanvasBottomSafePad;
                double idealTotalH = idealInnerH + ShellShadowMargin * 2.0;

                double maxAllowedH = Math.Min(1220.0, waH - 24.0);
                double minAllowedH = Math.Min(680.0, maxAllowedH);
                double desiredH = Math.Max(minAllowedH, Math.Min(maxAllowedH, Math.Round(idealTotalH)));

                if (_state.MapWidth > 0 && _state.MapHeight > 0)
                {
                    desiredW = Math.Min(waW, Math.Max(MinMapWidth, _state.MapWidth));
                    desiredH = Math.Min(waH, Math.Max(MinMapHeight, _state.MapHeight));
                }

                // A new window's size is NaN, which would make Left/Top NaN and open it on the main monitor
                if (double.IsNaN(Width) || Math.Abs(Width - desiredW) > 1.5) Width = desiredW;
                if (double.IsNaN(Height) || Math.Abs(Height - desiredH) > 1.5) Height = desiredH;

                if (recenterOnTargetMonitor || !_hasPositionedOnce)
                {
                    Left = waLeft + (waW - Width) * 0.5;
                    Top = waTop + Math.Min(36.0, Math.Max(10.0, (waH - Height) * 0.12));
                    _hasPositionedOnce = true;
                }
                else
                {
                    // Keep user's dragged position while clamping safely within the working area
                    if (Left < waLeft) Left = waLeft;
                    if (Left + Width > waLeft + waW) Left = Math.Max(waLeft, waLeft + waW - Width);
                    if (Top < waTop) Top = waTop;
                    if (Top + Height > waTop + waH) Top = Math.Max(waTop, waTop + waH - Height);
                }
            }
            finally
            {
                _isAdaptingSize = false;
            }
        }

        public void PositionOnSecondMonitor()
        {
            AdaptWindowSizeForActiveMap(true);
        }

        public void ShowWithoutStealingFocus()
        {
            if (!_hasPositionedOnce)
            {
                PositionOnSecondMonitor();
            }
            else
            {
                AdaptWindowSizeForActiveMap(false);
            }

            ShowActivated = false;
            if (!IsVisible) Show();
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (WindowState == WindowState.Minimized && hwnd != IntPtr.Zero)
            {
                NativeMethods.ShowWindow(hwnd, NativeMethods.SW_SHOWNOACTIVATE);
            }
            if (hwnd != IntPtr.Zero)
            {
                NativeMethods.SetWindowPos(
                    hwnd,
                    NativeMethods.HWND_TOPMOST,
                    0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
            }
            EnsureActiveMapImageLoaded();
            UpdateClipGeometry();
            RedrawMapCanvas();
        }

        public void ShowWhenReady()
        {
            if (_activeMap != null) ShowWithoutStealingFocus();
            else _pendingShowOnMapsLoaded = true;
        }

        public void ToggleVisible()
        {
            if (IsVisible && WindowState != WindowState.Minimized) Hide();
            else ShowWithoutStealingFocus();
        }

        // Called automatically by TarkovLogWatcher the instant Tarkov loads a map!
        public void ApplyQueuedMapFromLog(string normalizedMapName, bool showOnSecondMonitor)
        {
            if (string.IsNullOrEmpty(normalizedMapName)) return;
            _liveRaidMapNormalizedName = normalizedMapName;
            _mapLocked = true;
            _inRaid = true;
            _pickedMap = false;
            _detectReason = "EFT RAID LOG";

            bool changedMap = false;
            TarkovMapData target = FindMapByNorm(normalizedMapName);
            if (target != null)
            {
                changedMap = (_activeMap == null || !string.Equals(_activeMap.NormalizedName, target.NormalizedName, StringComparison.OrdinalIgnoreCase));
                _activeMap = target;
                _state.SelectedMapName = target.Name;
                StateStore.Save(_state);

                if (changedMap)
                {
                    _selectedKey = null;
                    _selectedExtract = null;
                    _selectedTask = null;
                }
            }

            // Every call is a new raid, so pins from the last one go even if the map is the same
            ClearRaidExtracts();
            _floor = null;
            _lastLocation = null;
            _lastPinUtc = null;
            _raidTrail.Clear();

            EnsureActiveMapImageLoaded();
            if (changedMap) AdaptWindowSizeForActiveMap(false);
            RebuildMapPopover();
            if (showOnSecondMonitor)
            {
                // Loading into a raid does not undo a minimize; taking a screenshot does
                if (WindowState == WindowState.Minimized) { }
                else if (_activeMap != null) ShowWithoutStealingFocus();
                else _pendingShowOnMapsLoaded = true;
            }
            RefreshMapAndLists();
            TriggerLiveFlash();
        }

        // Lines read from the screen or a screenshot. Returns true once every extract in the list is known.
        public bool ApplyExtractList(List<ExtractLine> lines)
        {
            if (_activeMap == null) return false;
            ExtractListMatch match = ExtractListReader.Match(lines, _activeMap);
            if (match == null) return false;

            bool complete = match.Extracts.Count == match.Listed;
            // A list that was partly covered or still fading in does not replace a better one
            if (HasRaidExtracts() && match.Extracts.Count <= _raidExtracts.Extracts.Count)
            {
                // But the red of a hostile extract may only be readable now
                int known = _raidExtracts.Hostile.Count;
                foreach (MapExtractPoint ex in match.Hostile) if (_raidExtracts.Extracts.Contains(ex)) _raidExtracts.Hostile.Add(ex);
                if (_raidExtracts.Hostile.Count > known) RefreshMapAndLists();
                return complete;
            }

            bool first = !HasRaidExtracts();
            if (!first) match.Hostile.UnionWith(_raidExtracts.Hostile);
            _raidExtracts = match;
            _raidExtractsMap = _activeMap;
            if (first) SetExtractFilter("raid"); // Later, more complete readings leave your own choice alone
            if (_selectedExtract != null && _selectedExtract.Faction != "transit" && !match.Extracts.Contains(_selectedExtract)) _selectedExtract = null;
            RefreshMapAndLists();
            return complete;
        }

        private bool HasRaidExtracts()
        {
            return _raidExtracts != null && _raidExtractsMap == _activeMap;
        }

        private void ClearRaidExtracts()
        {
            _raidExtracts = null;
            _raidExtractsMap = null;
            if (_extractFilter == "raid") SetExtractFilter("pmc");
        }

        private bool TasksOfAllMaps
        {
            get { return _state.TasksAllMaps && !_raidTasksOnly; }
        }

        // "This raid" also narrows Tasks to what you can do now: your active quests for this map or any map
        private void SetExtractFilter(string filter)
        {
            _extractFilter = filter;
            if (filter == "raid")
            {
                if (_taskFilterBefore == null) _taskFilterBefore = _taskFilter;
                _taskFilter = "active";
                _raidTasksOnly = true;
                return;
            }
            if (_taskFilterBefore != null && _taskFilter == "active") _taskFilter = _taskFilterBefore;
            _taskFilterBefore = null;
            _raidTasksOnly = false;
        }

        public void OnRaidEndedFromLog()
        {
            ClearRaidExtracts();
            _floor = null;
            _mapLocked = false;
            _inRaid = false;
            _pickedMap = false;
            _liveRaidMapNormalizedName = null;
            _lastLocation = null;
            _lastPinUtc = null;
            _raidTrail.Clear();
            _detectReason = "";
            RebuildMapPopover();
            RefreshMapAndLists();
        }

        public void ApplyScreenshotLocation(ScreenshotLocation loc, bool showWindowOnSecondMonitor)
        {
            if (loc == null) return;

            bool switchedMap = false;
            string reason = "";

            if (_maps != null && _maps.Count > 0)
            {
                TarkovMapData resolved = MapDataService.ResolveMapForScreenshot(
                    _maps, _activeMap, _mapLocked || _pickedMap, _lastPinUtc,
                    loc.X, loc.Y, loc.Z, out switchedMap, out reason);

                if (resolved != null)
                {
                    _activeMap = resolved;
                    _liveRaidMapNormalizedName = resolved.NormalizedName;
                    _detectReason = reason;
                    _inRaid = true;
                    _mapLocked = true; // Lock onto this raid map so moving mid-raid NEVER jumps maps!
                    _state.SelectedMapName = resolved.Name;
                    StateStore.Save(_state);
                }
            }

            if (switchedMap)
            {
                _raidTrail.Clear();
                _selectedKey = null;
                _selectedExtract = null;
                _selectedTask = null;
                AdaptWindowSizeForActiveMap(false);
            }

            _lastLocation = loc;
            _lastPinUtc = DateTime.UtcNow;
            _raidTrail.Add(loc);
            ShowFloorOf(loc.X, loc.Y, loc.Z);
            if (_raidTrail.Count > 40) _raidTrail.RemoveAt(0);
            ZoomToPlayer();

            EnsureActiveMapImageLoaded();
            RebuildMapPopover();

            if (showWindowOnSecondMonitor)
            {
                ShowWithoutStealingFocus();
            }
            RefreshMapAndLists();
            TriggerLiveFlash();
        }

        public void TriggerDemoSpawnPin()
        {
            if (_activeMap == null || _activeMap.PmcSpawns.Count == 0) return;
            MapSpawnPoint sp = _activeMap.PmcSpawns[Math.Min(4, _activeMap.PmcSpawns.Count - 1)];
            ScreenshotLocation loc = new ScreenshotLocation
            {
                X = sp.X + 1.2,
                Y = sp.Y,
                Z = sp.Z - 0.8,
                WorldYawDeg = 135.0,
                TimestampLocal = DateTime.Now
            };
            _raidTrail.Clear();
            _raidTrail.Add(loc);
            _lastLocation = loc;
            _lastPinUtc = DateTime.UtcNow;
            _liveRaidMapNormalizedName = _activeMap.NormalizedName;
            _mapLocked = true;
            _detectReason = "TEST PIN";
            _selectedKey = null;
            _selectedExtract = null;
            _selectedTask = null;
            EnsureActiveMapImageLoaded();
            RebuildMapPopover();
            RefreshMapAndLists();
            TriggerLiveFlash();
        }

        private void TriggerLiveFlash()
        {
            _isFlashing = true;
            if (_outerFrameBorder != null)
            {
                _outerFrameBorder.BorderBrush = BorderGreenFlashBrush;
                _outerFrameBorder.BorderThickness = new Thickness(1.75);
            }
            if (_outerShadow != null)
            {
                _outerShadow.Color = ColorFromHex("#FF30D158");
                _outerShadow.Opacity = 0.34;
            }
            if (_topNotchBorder != null)
            {
                _topNotchBorder.BorderBrush = BorderYellowBrush;
                _topNotchBorder.BorderThickness = new Thickness(1.25);
            }
            if (_topNotchShadow != null)
            {
                _topNotchShadow.Color = ColorFromHex("#FFFFD60A");
                _topNotchShadow.Opacity = 0.28;
            }
            if (_notchStatusDot != null)
            {
                _notchStatusDot.Fill = AppleYellowBrush;
            }
            _flashResetTimer.Stop();
            _flashResetTimer.Start();
        }

        private void SavePinnedTasks()
        {
            _state.PinnedTasks = new List<string>(_pinnedTasks);
            StateStore.Save(_state);
        }

        private void UpdateClipGeometry()
        {
            if (_clippedContentHost == null) return;
            double w = _clippedContentHost.ActualWidth;
            double h = _clippedContentHost.ActualHeight;
            if (w > 2 && h > 2)
            {
                RectangleGeometry clip = new RectangleGeometry(new Rect(0, 0, w, h), 23, 23);
                clip.Freeze();
                _clippedContentHost.Clip = clip;
            }
        }

        private void AnimateFadeIn(UIElement el)
        {
            if (el == null) return;
            DoubleAnimation fade = new DoubleAnimation(0.0, 1.0, new Duration(TimeSpan.FromMilliseconds(110)));
            fade.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            el.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        // ==================== UI CONSTRUCTION (CONCEPT D) ====================

        private void BuildUi()
        {
            Grid rootShell = new Grid
            {
                Margin = new Thickness(ShellShadowMargin),
                SnapsToDevicePixels = true,
                UseLayoutRounding = true
            };

            // Sibling Shadow Border behind the clipped map content (NEVER wraps _mapCanvas!)
            _outerShadow = new DropShadowEffect
            {
                BlurRadius = 22,
                ShadowDepth = 4,
                Direction = 270,
                Color = Colors.Black,
                Opacity = 0.72
            };
            _outerShadowBorder = new Border
            {
                Background = BgOuterFrameBrush,
                CornerRadius = new CornerRadius(24),
                Effect = _outerShadow,
                IsHitTestVisible = false
            };
            rootShell.Children.Add(_outerShadowBorder);

            // Clipped Content Host (Layers 0, 1, 2, 3)
            _clippedContentHost = new Grid
            {
                Background = BgOuterFrameBrush,
                ClipToBounds = true
            };
            _clippedContentHost.SizeChanged += delegate { UpdateClipGeometry(); };

            // Layer 0: Full-Bleed Photo-Realistic Map Canvas
            _mapCanvas = new Canvas
            {
                Background = Brushes.Transparent,
                ClipToBounds = true
            };
            _mapCanvas.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (_isMapPopoverOpen) CloseMapPopover();
                if (_isSheetExpanded && e.OriginalSource == _mapCanvas) SetSheetExpanded(false);
                _panArmed = true;
                _panLast = e.GetPosition(_mapCanvas);
            };
            _mapCanvas.SizeChanged += delegate { QueueRedraw(); };
            _mapCanvas.MouseMove += OnMapMouseMove;
            _mapCanvas.MouseLeftButtonUp += delegate { EndPan(); };
            _mapCanvas.LostMouseCapture += delegate { EndPan(); };
            _mapCanvas.MouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                ZoomAt(e.GetPosition(_mapCanvas), Math.Pow(1.25, e.Delta / 120.0));
                e.Handled = true;
            };
            _clippedContentHost.Children.Add(_mapCanvas);

            // Subtle Top (82px) and Bottom (104px) Gradient Scrims so floating islands pop over bright terrain
            LinearGradientBrush topScrimBrush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            topScrimBrush.GradientStops.Add(new GradientStop(ColorFromHex("#B8000000"), 0.0));
            topScrimBrush.GradientStops.Add(new GradientStop(ColorFromHex("#44000000"), 0.55));
            topScrimBrush.GradientStops.Add(new GradientStop(Colors.Transparent, 1.0));
            topScrimBrush.Freeze();

            Rectangle topScrim = new Rectangle
            {
                Height = 82,
                VerticalAlignment = VerticalAlignment.Top,
                Fill = topScrimBrush,
                IsHitTestVisible = false
            };
            _clippedContentHost.Children.Add(topScrim);

            LinearGradientBrush bottomScrimBrush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 1),
                EndPoint = new Point(0, 0)
            };
            bottomScrimBrush.GradientStops.Add(new GradientStop(ColorFromHex("#B8000000"), 0.0));
            bottomScrimBrush.GradientStops.Add(new GradientStop(ColorFromHex("#48000000"), 0.52));
            bottomScrimBrush.GradientStops.Add(new GradientStop(Colors.Transparent, 1.0));
            bottomScrimBrush.Freeze();

            Rectangle bottomScrim = new Rectangle
            {
                Height = 104,
                VerticalAlignment = VerticalAlignment.Bottom,
                Fill = bottomScrimBrush,
                IsHitTestVisible = false
            };
            _clippedContentHost.Children.Add(bottomScrim);

            // The whole top strip moves the window; the chips and notch above it keep their buttons
            _topDragStrip = new Border
            {
                Background = Brushes.Transparent,
                Height = CanvasTopSafePad,
                VerticalAlignment = VerticalAlignment.Top
            };
            _topDragStrip.MouseLeftButtonDown += DragWindow;
            _clippedContentHost.Children.Add(_topDragStrip);

            // Layer 2: Slim Floating Corner Chips (Top-Left + Top-Right)
            _clippedContentHost.Children.Add(BuildTopLeftChip());
            _clippedContentHost.Children.Add(BuildTopRightLayerRail());
            _clippedContentHost.Children.Add(BuildZoomChip());
            _clippedContentHost.Children.Add(BuildFloorChip());
            _clippedContentHost.Children.Add(BuildLegend());

            // Layer 3: Slim Bottom Dynamic Island Dock + Expandable Drawer Sheet
            _clippedContentHost.Children.Add(BuildBottomDock());

            // Click-away backdrop for Map Selector Popover (below popover, above map/dock)
            _popoverBackdrop = new Border
            {
                Background = Brushes.Transparent,
                Visibility = Visibility.Collapsed
            };
            _popoverBackdrop.MouseLeftButtonDown += delegate { CloseMapPopover(); };
            _clippedContentHost.Children.Add(_popoverBackdrop);

            // Layer 1: Top-Center Floating Dynamic Island Notch + Map Selector Popover
            _clippedContentHost.Children.Add(BuildTopCenterNotch());
            _clippedContentHost.Children.Add(BuildMapSelectorPopover());

            rootShell.Children.Add(_clippedContentHost);

            // Crisp Outer Frame Border Overlay (draws cleanly over clipped corners)
            _outerFrameBorder = new Border
            {
                Background = Brushes.Transparent,
                BorderBrush = BorderStandbyBrush,
                BorderThickness = new Thickness(1.25),
                CornerRadius = new CornerRadius(24),
                IsHitTestVisible = false
            };
            rootShell.Children.Add(_outerFrameBorder);

            _resizeGrips = BuildResizeGrips();
            rootShell.Children.Add(_resizeGrips);

            _rootShell = rootShell;
            Content = rootShell;
        }

        private UIElement BuildTopCenterNotch()
        {
            _topNotchShadow = new DropShadowEffect
            {
                BlurRadius = 20,
                ShadowDepth = 4,
                Direction = 270,
                Color = Colors.Black,
                Opacity = 0.65
            };

            _topNotchBorder = new Border
            {
                Background = BgIslandBrush,
                BorderBrush = BorderStandbyBrush,
                BorderThickness = new Thickness(1.25),
                CornerRadius = new CornerRadius(22),
                Padding = new Thickness(16, 8, 16, 8),
                MinWidth = 340,
                MaxWidth = 460,
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 12, 0, 0),
                Effect = _topNotchShadow,
                Cursor = Cursors.SizeAll,
                ToolTip = "Drag to move map window"
            };

            _topNotchBorder.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (!e.Handled && e.LeftButton == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            StackPanel notchStack = new StackPanel();

            // Row 1: 8x8 glowing status dot + Clickable Map Name ("Customs ▾") + inline LOCKED/AUTO chip | Right: PMC threat / status
            DockPanel row1 = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };

            _notchThreatText = new TextBlock
            {
                Text = "Not in raid",
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = TextMutedBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            DockPanel.SetDock(_notchThreatText, Dock.Right);
            row1.Children.Add(_notchThreatText);

            StackPanel leftRow1 = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            _notchDotGlow = new DropShadowEffect
            {
                BlurRadius = 8,
                ShadowDepth = 0,
                Color = ColorFromHex("#FF30D158"),
                Opacity = 0.0
            };
            _notchStatusDot = new Ellipse
            {
                Width = 8,
                Height = 8,
                Fill = TextMutedBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 1, 8, 0),
                Effect = _notchDotGlow
            };
            leftRow1.Children.Add(_notchStatusDot);

            _mapDropdownLabel = new TextBlock
            {
                Text = "Customs",
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = TextPrimaryBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            StackPanel mapName = new StackPanel { Orientation = Orientation.Horizontal };
            mapName.Children.Add(_mapDropdownLabel);
            GlyphText mapArrow = new GlyphText { Text = "▾", Margin = new Thickness(3, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Documents.TextElement.SetForeground(mapArrow, TextSecondaryBrush);
            mapName.Children.Add(mapArrow);
            _mapDropdownBtn = CreateFlatButton(mapName, new Thickness(2, 0, 4, 0), 8);
            _mapDropdownBtn.ToolTip = "Click to switch Tarkov map";
            _mapDropdownBtn.Click += delegate(object s, RoutedEventArgs e)
            {
                e.Handled = true;
                ToggleMapPopover();
            };
            leftRow1.Children.Add(_mapDropdownBtn);

            _lockChipBtn = CreateChipPillButton("Auto", 9.5);
            _lockChipBtn.Margin = new Thickness(6, 0, 0, 0);
            _lockChipBtn.VerticalAlignment = VerticalAlignment.Center;
            _lockChipBtn.ToolTip = "Locks the current map during your raid so moving mid-raid never switches maps. Click to toggle AUTO.";
            _lockChipBtn.Click += delegate(object s, RoutedEventArgs e)
            {
                e.Handled = true;
                _mapLocked = !_mapLocked;
                if (!_mapLocked)
                {
                    OnRaidEndedFromLog();
                    return;
                }
                UpdateControlsAppearance();
                UpdateLiveIndicatorsAndBanner();
            };
            leftRow1.Children.Add(_lockChipBtn);

            row1.Children.Add(leftRow1);
            notchStack.Children.Add(row1);

            // Row 2: Facing / Coords (left) | Nearest Landmark & Pings (right)
            DockPanel row2 = new DockPanel();

            _notchSubRightText = new TextBlock
            {
                Text = "Loading maps...",
                FontSize = 9.5,
                Foreground = TextSecondaryBrush,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(10, 0, 0, 0),
                MaxWidth = 240
            };
            DockPanel.SetDock(_notchSubRightText, Dock.Right);
            row2.Children.Add(_notchSubRightText);

            _notchSubLeftText = new TextBlock
            {
                Text = "Press screenshot key to pin",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = TextSecondaryBrush,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            row2.Children.Add(_notchSubLeftText);

            notchStack.Children.Add(row2);

            _topNotchBorder.Child = notchStack;
            return _topNotchBorder;
        }

        private UIElement BuildMapSelectorPopover()
        {
            _mapPopoverBorder = new Border
            {
                Background = BgIslandBrush,
                BorderBrush = BorderStandbyBrush,
                BorderThickness = new Thickness(1.0),
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(10, 10, 10, 10),
                Width = 356,
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 72, 0, 0),
                Visibility = Visibility.Collapsed,
                Effect = new DropShadowEffect
                {
                    BlurRadius = 22,
                    ShadowDepth = 6,
                    Direction = 270,
                    Color = Colors.Black,
                    Opacity = 0.78
                }
            };

            StackPanel popStack = new StackPanel();

            DockPanel popHeader = new DockPanel { Margin = new Thickness(4, 0, 4, 8) };
            TextBlock popHint = new TextBlock
            {
                Text = "● = Active Raid",
                FontSize = 9.5,
                Foreground = AppleGreenBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(popHint, Dock.Right);
            popHeader.Children.Add(popHint);

            popHeader.Children.Add(new TextBlock
            {
                Text = "SELECT MAP",
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = TextMutedBrush,
                VerticalAlignment = VerticalAlignment.Center
            });
            popStack.Children.Add(popHeader);

            popStack.Children.Add(new Rectangle
            {
                Height = 1,
                Fill = DividerHairlineBrush,
                Margin = new Thickness(2, 0, 2, 8)
            });

            _mapPopoverGrid = new UniformGrid { Columns = 2 };
            popStack.Children.Add(_mapPopoverGrid);
            _unlockBtn = CreateInlineTextButton("I'm in the main menu: unlock", 11, FontWeights.SemiBold);
            _unlockBtn.Foreground = AppleOrangeBrush;
            _unlockBtn.HorizontalAlignment = HorizontalAlignment.Center;
            _unlockBtn.Margin = new Thickness(0, 7, 0, 0);
            _unlockBtn.ToolTip = "Ends the raid for the map: your position and this raid's extracts go. The next raid locks its map again by itself";
            _unlockBtn.Click += delegate
            {
                OnRaidEndedFromLog();
                CloseMapPopover();
            };
            popStack.Children.Add(_unlockBtn);

            _mapPopoverBorder.Child = popStack;
            return _mapPopoverBorder;
        }

        private UIElement BuildTopLeftChip()
        {
            Border chip = new Border
            {
                Background = BgChipBrush,
                BorderBrush = BorderChipBrush,
                BorderThickness = new Thickness(1.0),
                CornerRadius = new CornerRadius(14),
                Height = 28,
                Padding = new Thickness(9, 0, 9, 0),
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(12, 12, 0, 0),
                Effect = new DropShadowEffect
                {
                    BlurRadius = 14,
                    ShadowDepth = 2,
                    Direction = 270,
                    Color = Colors.Black,
                    Opacity = 0.55
                }
            };

            StackPanel sp = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            sp.Children.Add(new TextBlock
            {
                Text = "↑N",
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = TextSecondaryBrush,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "North-Up map orientation"
            });

            sp.Children.Add(CreateVerticalHairline(7));

            _autoDeleteBtn = CreateInlineTextButton((_state.AutoDeleteScreenshots ? "●" : "○") + " Auto-delete", 10, FontWeights.SemiBold);
            _autoDeleteBtn.Foreground = _state.AutoDeleteScreenshots ? AppleGreenBrush : TextMutedBrush;
            _autoDeleteBtn.ToolTip = "Delete new Tarkov screenshots taken in a raid after reading them. Ones taken in the menus, such as your stash, are kept";
            _autoDeleteBtn.Click += delegate
            {
                _state.AutoDeleteScreenshots = !_state.AutoDeleteScreenshots;
                StateStore.Save(_state);
                _autoDeleteBtn.Content = (_state.AutoDeleteScreenshots ? "●" : "○") + " Auto-delete";
                _autoDeleteBtn.Foreground = _state.AutoDeleteScreenshots ? AppleGreenBrush : TextMutedBrush;
                Action<bool> handler = AutoDeleteChanged;
                if (handler != null) handler(_state.AutoDeleteScreenshots);
            };
            sp.Children.Add(_autoDeleteBtn);

            sp.Children.Add(CreateVerticalHairline(7));

            _pricesBtn = CreateInlineTextButton("", 10, FontWeights.SemiBold);
            _pricesBtn.ToolTip = "Turn item price popups on or off";
            _pricesBtn.Click += delegate
            {
                Action handler = PriceToggleRequested;
                if (handler != null) handler();
            };
            sp.Children.Add(_pricesBtn);
            RefreshPriceButton();

            chip.MouseLeftButtonDown += DragWindow;
            chip.Child = sp;
            return chip;
        }

        private UIElement BuildTopRightLayerRail()
        {
            Border chip = new Border
            {
                Background = BgChipBrush,
                BorderBrush = BorderChipBrush,
                BorderThickness = new Thickness(1.0),
                CornerRadius = new CornerRadius(14),
                Height = 28,
                Padding = new Thickness(5, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 12, 0),
                Effect = new DropShadowEffect
                {
                    BlurRadius = 14,
                    ShadowDepth = 2,
                    Direction = 270,
                    Color = Colors.Black,
                    Opacity = 0.55
                }
            };

            StackPanel sp = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            _layerTasksBtn = CreateInlineTextButton("Tasks", 10, FontWeights.SemiBold);
            _layerTasksBtn.ToolTip = "Toggle Quest Item & Task building highlights";
            _layerTasksBtn.Click += delegate
            {
                _showTasksLayer = !_showTasksLayer;
                UpdateControlsAppearance();
                RedrawMapCanvas();
            };
            sp.Children.Add(_layerTasksBtn);


            _layerBossesBtn = CreateInlineTextButton("Boss", 10, FontWeights.SemiBold);
            _layerBossesBtn.ToolTip = "Toggle Boss spawn zones";
            _layerBossesBtn.Click += delegate
            {
                _showBossesLayer = !_showBossesLayer;
                UpdateControlsAppearance();
                RedrawMapCanvas();
            };
            sp.Children.Add(_layerBossesBtn);


            _layerHazardsBtn = CreateInlineTextButton("Mines", 10, FontWeights.SemiBold);
            _layerHazardsBtn.ToolTip = "Toggle Minefield & Sniper border hazards";
            _layerHazardsBtn.Click += delegate
            {
                _showHazardsLayer = !_showHazardsLayer;
                UpdateControlsAppearance();
                RedrawMapCanvas();
            };
            sp.Children.Add(_layerHazardsBtn);


            _layerUnBtn = CreateInlineTextButton("UN", 10, FontWeights.SemiBold);
            _layerUnBtn.ToolTip = "Show where UN soldiers can appear (PvP season only)";
            _layerUnBtn.Click += delegate
            {
                _showUnLayer = !_showUnLayer;
                UpdateControlsAppearance();
                RedrawMapCanvas();
            };
            sp.Children.Add(_layerUnBtn);


            _layerKeysBtn = CreateInlineTextButton("Keys", 10, FontWeights.SemiBold);
            _layerKeysBtn.ToolTip = "Show every locked door and car (purple = quest key). The Keys list is in the bottom drawer";
            _layerKeysBtn.Click += delegate
            {
                _showKeysLayer = !_showKeysLayer;
                UpdateControlsAppearance();
                RedrawMapCanvas();
            };
            sp.Children.Add(_layerKeysBtn);

            _layerLootBtn = CreateInlineTextButton("Loot", 10, FontWeights.SemiBold);
            _layerLootBtn.ToolTip = "Show loot containers. Choose the kinds in the Loot tab of the bottom drawer";
            _layerLootBtn.Click += delegate { ToggleLootLayer(); };
            sp.Children.Add(_layerLootBtn);
            foreach (Button b in new Button[] { _layerTasksBtn, _layerBossesBtn, _layerHazardsBtn, _layerUnBtn, _layerKeysBtn, _layerLootBtn }) b.Padding = new Thickness(4.5, 2, 4.5, 3);
            SizeChanged += delegate
            {
                // In narrow windows Keys and Loot would push "Tasks" under the title; both lists stay in the drawer.
                // Below 820 the whole window is drawn smaller instead (UpdateUiScale)
                double drawnWidth = ActualWidth / Math.Min(1.0, Math.Min(ActualWidth / 820.0, ActualHeight / 480.0));
                double inside = drawnWidth - 2 * ShellShadowMargin;
                _layerKeysBtn.Visibility = _layerLootBtn.Visibility = Visibility.Visible;
                chip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                if (chip.DesiredSize.Width + 6 > (inside - _topNotchBorder.MinWidth) / 2)
                {
                    _layerKeysBtn.Visibility = _layerLootBtn.Visibility = Visibility.Collapsed;
                    chip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                }
                // The title ends where the buttons begin
                _topNotchBorder.MaxWidth = Math.Max(_topNotchBorder.MinWidth, Math.Min(460, inside - 2 * (chip.DesiredSize.Width + 6)));
            };

            sp.Children.Add(CreateVerticalHairline(4));

            Button minimizeBtn = CreateInlineTextButton("–", 12, FontWeights.Bold);
            minimizeBtn.Foreground = TextSecondaryBrush;
            minimizeBtn.Padding = new Thickness(3, 0, 3, 1);
            minimizeBtn.ToolTip = "Minimize to the taskbar";
            minimizeBtn.Click += delegate { WindowState = WindowState.Minimized; };
            sp.Children.Add(minimizeBtn);

            Button hideBtn = CreateInlineTextButton("×", 12, FontWeights.Bold);
            hideBtn.Foreground = TextSecondaryBrush;
            hideBtn.Padding = new Thickness(3, 0, 2, 1);
            hideBtn.ToolTip = "Hide the map. The tray icon or a new screenshot brings it back";
            hideBtn.Click += delegate { Hide(); };
            sp.Children.Add(hideBtn);

            chip.MouseLeftButtonDown += DragWindow;
            chip.Child = sp;
            return chip;
        }

        // Below this size the buttons would overlap, so everything shrinks together instead
        private const double SheetHeight = 350.0; // The open drawer; more in tall windows

        private void UpdateUiScale()
        {
            if (_rootShell == null) return;
            double k = Math.Min(1.0, Math.Min(ActualWidth / 820.0, ActualHeight / 480.0));
            if (k > 0)
            {
                _expandedSheetGrid.MaxHeight = Math.Max(SheetHeight, Math.Round(ActualHeight / k * 0.45));
                _listScroller.MaxHeight = _expandedSheetGrid.MaxHeight - 60;
            }
            ScaleTransform current = _rootShell.LayoutTransform as ScaleTransform;
            if (k <= 0 || Math.Abs((current != null ? current.ScaleX : 1.0) - k) < 0.001) return;
            _rootShell.LayoutTransform = new ScaleTransform(k, k);
        }

        private Grid BuildResizeGrips()
        {
            Grid grips = new Grid { Margin = new Thickness(-3) };
            FrameworkElementFactory face = new FrameworkElementFactory(typeof(Border));
            face.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            ControlTemplate template = new ControlTemplate(typeof(Thumb)) { VisualTree = face };

            // Edges first, then corners on top of them. dx/dy: -1 = left/top edge, 1 = right/bottom edge
            int[][] sides = new int[][]
            {
                new int[] { -1, 0 }, new int[] { 1, 0 }, new int[] { 0, -1 }, new int[] { 0, 1 },
                new int[] { -1, -1 }, new int[] { 1, 1 }, new int[] { 1, -1 }, new int[] { -1, 1 }
            };
            foreach (int[] side in sides)
            {
                int dx = side[0], dy = side[1];
                bool corner = dx != 0 && dy != 0;
                Thumb grip = new Thumb
                {
                    Template = template,
                    Focusable = false,
                    HorizontalAlignment = dx < 0 ? HorizontalAlignment.Left : (dx > 0 ? HorizontalAlignment.Right : HorizontalAlignment.Stretch),
                    VerticalAlignment = dy < 0 ? VerticalAlignment.Top : (dy > 0 ? VerticalAlignment.Bottom : VerticalAlignment.Stretch),
                    Cursor = corner ? (dx == dy ? Cursors.SizeNWSE : Cursors.SizeNESW) : (dx != 0 ? Cursors.SizeWE : Cursors.SizeNS),
                    ToolTip = "Drag to resize, double-click for automatic size"
                };
                ToolTipService.SetInitialShowDelay(grip, 1200);
                if (dx != 0) grip.Width = corner ? 18 : 10;
                if (dy != 0) grip.Height = corner ? 18 : 10;

                grip.DragDelta += delegate(object s, DragDeltaEventArgs e)
                {
                    // Grip distances are in the scaled-down layout; the window is not scaled
                    ScaleTransform scale = _rootShell.LayoutTransform as ScaleTransform;
                    double k = scale != null ? scale.ScaleX : 1.0;
                    ResizeBy(dx, dy, e.HorizontalChange * k, e.VerticalChange * k);
                };
                grip.DragCompleted += delegate
                {
                    _state.MapWidth = Width;
                    _state.MapHeight = Height;
                    StateStore.Save(_state);
                };
                grip.MouseDoubleClick += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    grip.CancelDrag();
                    // After the click has finished, so its DragCompleted cannot save the old size again
                    Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
                    {
                        _state.MapWidth = 0;
                        _state.MapHeight = 0;
                        StateStore.Save(_state);
                        AdaptWindowSizeForActiveMap(false);
                    }));
                };
                grips.Children.Add(grip);
            }
            return grips;
        }

        private void ResizeBy(int dx, int dy, double moveX, double moveY)
        {
            if (dx != 0)
            {
                double w = Math.Max(MinMapWidth, Width + dx * moveX);
                if (dx < 0) Left += Width - w;
                Width = w;
            }
            if (dy != 0)
            {
                double h = Math.Max(MinMapHeight, Height + dy * moveY);
                if (dy < 0) Top += Height - h;
                Height = h;
            }
        }

        private void DragWindow(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            e.Handled = true;
            try { DragMove(); } catch (InvalidOperationException) { }
        }

        private UIElement BuildZoomChip()
        {
            Border chip = new Border
            {
                Background = BgChipBrush,
                BorderBrush = BorderChipBrush,
                BorderThickness = new Thickness(1.0),
                CornerRadius = new CornerRadius(14),
                Width = 40,
                Padding = new Thickness(0, 5, 0, 5),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 0, 12, 0)
            };
            StackPanel sp = new StackPanel();

            Button zoomIn = CreateInlineTextButton("+", 15, FontWeights.Bold);
            zoomIn.ToolTip = "Zoom in (mouse wheel)";
            zoomIn.Click += delegate { ZoomAt(ViewCenter(), 1.5); };

            _zoomResetBtn = CreateInlineTextButton("1×", 10, FontWeights.Bold);
            _zoomResetBtn.ToolTip = "Show the whole map";
            _zoomResetBtn.Click += delegate
            {
                ResetView();
                RedrawMapCanvas();
            };

            Button zoomOut = CreateInlineTextButton("−", 15, FontWeights.Bold);
            zoomOut.ToolTip = "Zoom out (mouse wheel)";
            zoomOut.Click += delegate { ZoomAt(ViewCenter(), 1.0 / 1.5); };

            _meBtn = CreateInlineTextButton("Me", 10, FontWeights.Bold);
            _meBtn.Click += delegate
            {
                if (!HasLivePositionOnActiveMap()) return;
                ZoomToPlayer();
                RedrawMapCanvas();
            };

            _namesBtn = CreateInlineTextButton("Abc", 10, FontWeights.Bold);
            _namesBtn.Click += delegate
            {
                _state.MapNamesHidden = !_state.MapNamesHidden;
                StateStore.Save(_state);
                RedrawMapCanvas();
            };

            foreach (Button b in new Button[] { zoomIn, _zoomResetBtn, zoomOut, _meBtn, _namesBtn })
            {
                b.Foreground = TextSecondaryBrush;
                b.Padding = new Thickness(4, 3, 4, 3);
                b.HorizontalAlignment = HorizontalAlignment.Center;
                sp.Children.Add(b);
            }
            chip.Child = sp;
            _zoomChip = chip;
            return chip;
        }

        public void RefreshPriceButton()
        {
            if (_pricesBtn == null) return;
            _pricesBtn.Content = (_state.HoverPricesEnabled ? "●" : "○") + " Prices";
            _pricesBtn.Foreground = _state.HoverPricesEnabled ? AppleGreenBrush : TextSecondaryBrush;
        }

        // ==================== MAP DRAG & ZOOM ====================

        private void ResetView()
        {
            _zoom = 1.0;
            _viewU = 0.5;
            _viewV = 0.5;
        }

        private Point ViewCenter()
        {
            return new Point(
                _mapCanvas.ActualWidth * 0.5,
                CanvasTopSafePad + Math.Max(40.0, _mapCanvas.ActualHeight - CanvasTopSafePad - CanvasBottomSafePad) * 0.5);
        }

        // Always the same view, so you know what you get after a screenshot
        private void ZoomToPlayer()
        {
            if (_activeMap == null) return;
            _viewMapName = _activeMap.NormalizedName; // Otherwise the next redraw resets the view for a new map
            _zoom = 3.8;
            CenterOnPlayer();
        }

        private void CenterOnPlayer()
        {
            MapVisualMeta meta = _activeMap != null ? MapImageService.GetMeta(_activeMap.NormalizedName) : null;
            if (meta == null || _lastLocation == null) return;
            meta.WorldToImageUV(_lastLocation.X, _lastLocation.Z, out _viewU, out _viewV);
        }

        // Zooms while keeping the map point under the given position where it is
        private void ZoomAt(Point at, double factor)
        {
            double newZoom = Math.Max(1.0, Math.Min(MaxZoom, _zoom * factor));
            if (_drawW < 1 || _drawH < 1 || Math.Abs(newZoom - _zoom) < 0.0001) return;
            double u = (at.X - _drawLeft) / _drawW;
            double v = (at.Y - _drawTop) / _drawH;
            double ratio = newZoom / _zoom;
            Point center = ViewCenter();
            _viewU = u + (center.X - at.X) / (_drawW * ratio);
            _viewV = v + (center.Y - at.Y) / (_drawH * ratio);
            _zoom = newZoom;
            UpdateMapPlacement(_drawW / _drawH);
            QueueRedraw();
        }

        private void OnMapMouseMove(object sender, MouseEventArgs e)
        {
            if (!_panArmed) return;
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                EndPan();
                return;
            }
            Point now = e.GetPosition(_mapCanvas);
            Vector delta = now - _panLast;
            if (!_isPanning)
            {
                if (delta.Length < 5.0) return; // Still a click on a pin, not a drag
                _isPanning = true;
                _mapCanvas.CaptureMouse();
                _mapCanvas.Cursor = Cursors.SizeAll;
            }
            _panLast = now;
            if (_drawW < 1 || _drawH < 1) return;
            _viewU -= delta.X / _drawW;
            _viewV -= delta.Y / _drawH;
            UpdateMapPlacement(_drawW / _drawH);
            QueueRedraw();
        }

        private void EndPan()
        {
            _panArmed = false;
            if (!_isPanning) return;
            _isPanning = false;
            _mapCanvas.Cursor = null;
            _mapCanvas.ReleaseMouseCapture();
        }

        // Many mouse events can arrive per frame; draw once for all of them
        private void QueueRedraw()
        {
            if (_redrawQueued) return;
            _redrawQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(delegate
            {
                _redrawQueued = false;
                RedrawMapCanvas();
            }));
        }

        // Works out where the map image goes for the current zoom and center. Zoomed in, its edge can come up to the middle, so you can be centered anywhere
        private void UpdateMapPlacement(double aspect)
        {
            double cw = _mapCanvas.ActualWidth;
            double availW = Math.Max(40.0, cw - CanvasSideSafePad * 2.0);
            double availH = Math.Max(40.0, _mapCanvas.ActualHeight - CanvasTopSafePad - CanvasBottomSafePad);
            double fitW = Math.Min(availW, availH * aspect);
            _drawW = fitW * _zoom;
            _drawH = fitW / aspect * _zoom;

            Point center = ViewCenter();
            _drawLeft = PlaceAxis(center.X - _viewU * _drawW, _drawW, CanvasSideSafePad, availW);
            _drawTop = PlaceAxis(center.Y - _viewV * _drawH, _drawH, CanvasTopSafePad, availH);
            _viewU = (center.X - _drawLeft) / _drawW;
            _viewV = (center.Y - _drawTop) / _drawH;
        }

        private static double PlaceAxis(double wanted, double size, double start, double avail)
        {
            if (size <= avail) return start + (avail - size) * 0.5;
            // A few extracts lie just outside the picture, so its edge can go a bit past the middle
            double beyond = Math.Min(avail * 0.65, size - avail);
            return Math.Min(start + beyond, Math.Max(start + avail - size - beyond, wanted));
        }

        private UIElement BuildBottomDock()
        {
            _bottomDockShadow = new DropShadowEffect
            {
                BlurRadius = 20,
                ShadowDepth = 4,
                Direction = 270,
                Color = Colors.Black,
                Opacity = 0.68
            };

            _bottomDockBorder = new Border
            {
                Background = BgIslandBrush,
                BorderBrush = BorderStandbyBrush,
                BorderThickness = new Thickness(1.25),
                CornerRadius = new CornerRadius(22),
                Padding = new Thickness(16, 8, 16, 10),
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(14, 0, 14, 12),
                Effect = _bottomDockShadow
            };

            Grid dockRoot = new Grid();
            dockRoot.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: Grabber Pill
            dockRoot.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1: What you picked, while the drawer is closed
            dockRoot.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 2: Tabs
            dockRoot.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 3: Expanded Drawer Sheet

            // Row 0: Centered Grabber Pill (34x3px, #44FFFFFF)
            Border grabberHitArea = new Border
            {
                Background = Brushes.Transparent,
                Padding = new Thickness(36, 0, 36, 6),
                HorizontalAlignment = HorizontalAlignment.Center,
                Cursor = Cursors.Hand,
                ToolTip = "Open or close the list"
            };
            grabberHitArea.Child = new Border
            {
                Width = 34,
                Height = 3,
                Background = GrabberPillBrush,
                CornerRadius = new CornerRadius(2),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            grabberHitArea.MouseLeftButtonUp += delegate
            {
                SetSheetExpanded(!_isSheetExpanded);
            };
            Grid.SetRow(grabberHitArea, 0);
            dockRoot.Children.Add(grabberHitArea);

            // Row 1: the picked extract, key or task, with a button to clear it
            _compactDockGrid = new Grid { Margin = new Thickness(0, 0, 0, 7), Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = "Open the list", Visibility = Visibility.Collapsed };
            foreach (GridLength width in new GridLength[] { GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto }) _compactDockGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            _compactDockGrid.MouseLeftButtonUp += delegate { OpenBottomTab(_selectedKey != null ? "keys" : _selectedTask != null || RoutePicks().Count > 0 ? "tasks" : "extracts"); };

            _compactExtractDot = new Ellipse { Width = 8, Height = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 8, 0) };
            _compactExtractTitle = new TextBlock { FontSize = 12.5, MaxWidth = 260, FontWeight = FontWeights.SemiBold, Foreground = TextPrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            _compactExtractSub = new TextBlock { FontSize = 10, Foreground = TextSecondaryBrush, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 1, 0, 0) };
            _compactExtractDist = new TextBlock { FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = AppleYellowBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
            Button clearPick = CreateInlineTextButton("×", 13, FontWeights.Bold);
            clearPick.Foreground = TextSecondaryBrush;
            clearPick.Margin = new Thickness(8, 0, 0, 0);
            clearPick.ToolTip = "Clear this route";
            clearPick.Click += delegate(object sender, RoutedEventArgs e)
            {
                e.Handled = true;
                // Something picked on top of a route: back to the route
                bool onTop = _selectedKey != null || _selectedTask != null;
                _selectedKey = null;
                _selectedTask = null;
                if (!onTop || RoutePicks().Count == 0) { _selectedExtract = null; _routePicks.Clear(); }
                RefreshMapAndLists();
            };
            UIElement[] pick = new UIElement[] { _compactExtractDot, _compactExtractTitle, _compactExtractSub, _compactExtractDist, CreateRouteDoneButton(), clearPick };
            for (int i = 0; i < pick.Length; i++)
            {
                Grid.SetColumn(pick[i], i);
                _compactDockGrid.Children.Add(pick[i]);
            }
            Grid.SetRow(_compactDockGrid, 1);
            dockRoot.Children.Add(_compactDockGrid);

            // Row 3: Expanded Sheet State (MaxHeight=350 inside the same #F8000000 CornerRadius=22 dock)
            _expandedSheetGrid = new Grid
            {
                MaxHeight = SheetHeight,
                Visibility = Visibility.Collapsed
            };
            _expandedSheetGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: Hairline
            _expandedSheetGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1: Frameless Search
            _expandedSheetGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 2: Scrollable rows

            // Row 2: Typographic Tabs (left) | Inline Filters + Arrow (right), always in view
            _sheetTopBar = new DockPanel();

            StackPanel sheetRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _sheetFilters = sheetRight;
            _sheetFilters.Visibility = Visibility.Collapsed;
            StackPanel arrowSide = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(arrowSide, Dock.Right);

            // Extract inline text filters: This raid (once read) · PMC · Scav · All
            _extractFilterPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _scavExtractsBtn = CreateFilterButton("Scav on map: ON");
            _scavExtractsBtn.ToolTip = "Show Scav extracts on the map too. The closest extract and routes leave them out";
            _scavExtractsBtn.Margin = new Thickness(0, 0, 10, 0);
            _scavExtractsBtn.Click += delegate
            {
                _state.ScavExtractsOnMap = !_state.ScavExtractsOnMap;
                StateStore.Save(_state);
                RefreshMapAndLists();
            };
            _extractFilterPanel.Children.Add(_scavExtractsBtn);
            string[][] exFilters = new string[][]
            {
                new string[] { "raid", "This raid" },
                new string[] { "pmc", "PMC" },
                new string[] { "scav", "Scav" },
                new string[] { "all", "All" }
            };
            for (int i = 0; i < exFilters.Length; i++)
            {
                string captured = exFilters[i][0];
                Button fb = CreateFilterButton(exFilters[i][1]);
                fb.Click += delegate { SetExtractFilter(captured); RefreshMapAndLists(); };
                _extractFilterButtons[captured] = fb;
                _extractFilterPanel.Children.Add(fb);
            }
            sheetRight.Children.Add(_extractFilterPanel);

            // Task inline text filters: All · Quest Items · ★ Pinned
            _taskFilterPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
            _taskMapsBtn = CreateFilterButton("All maps");
            _taskMapsBtn.Click += delegate
            {
                _state.TasksAllMaps = !TasksOfAllMaps;
                _raidTasksOnly = false;
                StateStore.Save(_state);
                RefreshMapAndLists();
            };
            _taskFilterPanel.Children.Add(_taskMapsBtn);
            _taskFilterPanel.Children.Add(CreateVerticalHairline(4));
            string[][] tFilters = new string[][]
            {
                new string[] { "todo", "To do" },
                new string[] { "active", "Active" },
                new string[] { "all", "All" },
                new string[] { "quest_item", "Quest items" },
                new string[] { "pinned", "★ Pinned" }
            };
            for (int i = 0; i < tFilters.Length; i++)
            {
                string captured = tFilters[i][0];
                Button tb = CreateFilterButton(tFilters[i][1]);
                tb.Click += delegate { _taskFilter = captured; RefreshMapAndLists(); };
                _taskFilterButtons[captured] = tb;
                _taskFilterPanel.Children.Add(tb);
            }
            sheetRight.Children.Add(_taskFilterPanel);

            _keyFilterPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
            foreach (string which in new string[] { "all", "quest" })
            {
                string captured = which;
                Button kb = CreateFilterButton(which == "all" ? "All" : "Quest keys");
                kb.Click += delegate { _keyFilter = captured; RefreshMapAndLists(); };
                _keyFilterButtons[which] = kb;
                _keyFilterPanel.Children.Add(kb);
            }
            sheetRight.Children.Add(_keyFilterPanel);

            _lootPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
            _lootToggleBtn = CreateFilterButton("On map: OFF");
            _lootToggleBtn.Click += delegate { ToggleLootLayer(); };
            _lootNearBtn = CreateFilterButton("Near me: ON");
            _lootNearBtn.ToolTip = "After a raid screenshot, show every kind of loot in the part of the map you are zoomed in on";
            _lootNearBtn.Click += delegate
            {
                _state.LootNearMe = !_state.LootNearMe;
                StateStore.Save(_state);
                RefreshMapAndLists();
            };
            _lootPanel.Children.Add(_lootNearBtn);
            _lootPanel.Children.Add(_lootToggleBtn);
            Button lootAll = CreateFilterButton("All");
            lootAll.Click += delegate
            {
                List<string> types = new List<string>(_state.LootTypes);
                foreach (MapLootGroup g in _activeMap.Loot) if (!types.Contains(g.Name)) types.Add(g.Name);
                SetLootTypes(types);
            };
            _lootPanel.Children.Add(lootAll);
            Button lootNone = CreateFilterButton("None");
            lootNone.Click += delegate { SetLootTypes(new List<string>()); };
            _lootPanel.Children.Add(lootNone);
            sheetRight.Children.Add(_lootPanel);
            sheetRight.Children.Add(BuildItemFilterPanel());

            sheetRight.Children.Add(CreateVerticalHairline(8));

            arrowSide.Children.Add(sheetRight);
            _sheetArrow = CreateInlineTextButton("⌃", 15, FontWeights.Bold);
            _sheetArrow.Foreground = TextSecondaryBrush;
            _sheetArrow.Padding = new Thickness(6, 0, 4, 2);
            _sheetArrow.ToolTip = "Open the list";
            _sheetArrow.Click += delegate { SetSheetExpanded(!_isSheetExpanded); };
            arrowSide.Children.Add(_sheetArrow);

            _sheetTopBar.Children.Add(arrowSide);

            // Typographic Tabs on Left (with 2px active underline)
            StackPanel leftTabs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _tabExtractsBtn = CreateTabButton("Extracts (0)", out _tabExtractsText, out _tabExtractsUnderline);
            _tabExtractsBtn.Click += delegate
            {
                OpenBottomTab("extracts");
            };
            leftTabs.Children.Add(_tabExtractsBtn);

            _tabTasksBtn = CreateTabButton("★ Tasks (0)", out _tabTasksText, out _tabTasksUnderline);
            _tabTasksBtn.Margin = new Thickness(13, 0, 0, 0);
            _tabTasksBtn.Click += delegate
            {
                OpenBottomTab("tasks");
            };
            leftTabs.Children.Add(_tabTasksBtn);

            _tabKeysBtn = CreateTabButton("Keys (0)", out _tabKeysText, out _tabKeysUnderline);
            _tabKeysBtn.Margin = new Thickness(13, 0, 0, 0);
            _tabKeysBtn.Click += delegate
            {
                OpenBottomTab("keys");
            };
            leftTabs.Children.Add(_tabKeysBtn);

            _tabLootBtn = CreateTabButton("Loot", out _tabLootText, out _tabLootUnderline);
            _tabLootBtn.Margin = new Thickness(13, 0, 0, 0);
            _tabLootBtn.Click += delegate
            {
                OpenBottomTab("loot");
            };
            leftTabs.Children.Add(_tabLootBtn);
            leftTabs.Children.Add(BuildItemsTab());
            leftTabs.Children.Add(BuildStashTab());

            _sheetTopBar.Children.Add(leftTabs);
            Grid.SetRow(_sheetTopBar, 2);
            dockRoot.Children.Add(_sheetTopBar);

            // 2.1 Hairline Divider
            Rectangle sheetDivider = new Rectangle
            {
                Height = 1,
                Fill = DividerHairlineBrush,
                Margin = new Thickness(0, 0, 0, 6)
            };
            Grid.SetRow(sheetDivider, 0);
            _expandedSheetGrid.Children.Add(sheetDivider);

            // 2.2 Frameless Search Input (Tasks tab only)
            _taskSearchContainer = new Grid
            {
                Margin = new Thickness(0, 0, 0, 6),
                Visibility = Visibility.Collapsed
            };
            Border searchBg = new Border
            {
                Background = BgSearchBrush,
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(0)
            };
            Grid searchInner = new Grid();

            _taskSearchBox = new TextBox
            {
                Background = Brushes.Transparent,
                Foreground = TextPrimaryBrush,
                CaretBrush = AppleYellowBrush,
                BorderThickness = new Thickness(0),
                FontSize = 11.5,
                Padding = new Thickness(10, 6, 26, 6),
                VerticalContentAlignment = VerticalAlignment.Center,
                ToolTip = "Filter tasks, quest items, or buildings (e.g. dorms, watch, mole, gas)"
            };
            _taskSearchPlaceholder = new TextBlock
            {
                Text = "Search tasks, quest items, or buildings (e.g. dorms, watch, mole, gas)...",
                FontSize = 11,
                Foreground = TextMutedBrush,
                Margin = new Thickness(11, 0, 26, 0),
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            _taskSearchClearBtn = CreateInlineTextButton("×", 12, FontWeights.Bold);
            _taskSearchClearBtn.Foreground = TextMutedBrush;
            _taskSearchClearBtn.HorizontalAlignment = HorizontalAlignment.Right;
            _taskSearchClearBtn.VerticalAlignment = VerticalAlignment.Center;
            _taskSearchClearBtn.Margin = new Thickness(0, 0, 8, 0);
            _taskSearchClearBtn.Visibility = Visibility.Collapsed;
            _taskSearchClearBtn.Click += delegate { _taskSearchBox.Text = ""; };

            _taskSearchBox.TextChanged += delegate
            {
                string typed = (_taskSearchBox.Text ?? "").Trim();
                if (_activeBottomTab == "keys") _keySearchQuery = typed;
                else if (_activeBottomTab == "items") SetItemQuery(typed);
                else if (_activeBottomTab == "stash") _stashSearchQuery = typed;
                else _taskSearchQuery = typed;
                bool empty = string.IsNullOrEmpty(_taskSearchBox.Text);
                _taskSearchPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
                _taskSearchClearBtn.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
                // Once you stop typing for a moment, so that every letter appears at once
                if (_searchTimer == null)
                {
                    _searchTimer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(120) };
                    _searchTimer.Tick += delegate
                    {
                        _searchTimer.Stop();
                        if (_activeBottomTab == "tasks" || _activeBottomTab == "keys") RedrawMapCanvas();
                        if (_activeBottomTab == "tasks" && _tabTasksText != null && _activeMap != null) _tabTasksText.Text = string.Format("★ Tasks ({0})", CountTasks());
                        RebuildBottomList();
                    };
                }
                _searchTimer.Stop();
                _searchTimer.Start();
            };

            searchInner.Children.Add(_taskSearchBox);
            searchInner.Children.Add(_taskSearchPlaceholder);
            searchInner.Children.Add(_taskSearchClearBtn);
            searchBg.Child = searchInner;
            _taskSearchContainer.Children.Add(searchBg);

            Grid.SetRow(_taskSearchContainer, 1);
            _expandedSheetGrid.Children.Add(_taskSearchContainer);

            // 2.3 Scrollable Flat Hairline-Separated Rows
            ScrollViewer scroller = _listScroller = new ScrollViewer
            {
                MaxHeight = SheetHeight - 60,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(0, 0, 4, 0)
            };
            _bottomListPanel = new StackPanel();
            scroller.Content = _bottomListPanel;
            Grid.SetRow(scroller, 2);
            _expandedSheetGrid.Children.Add(scroller);

            Grid.SetRow(_expandedSheetGrid, 3);
            dockRoot.Children.Add(_expandedSheetGrid);

            _bottomDockBorder.Child = dockRoot;
            return _bottomDockBorder;
        }

        private void SetSheetExpanded(bool expanded)
        {
            if (_isSheetExpanded == expanded) return;
            _isSheetExpanded = expanded;

            _expandedSheetGrid.Visibility = _sheetFilters.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            _sheetTopBar.Margin = new Thickness(0, 0, 0, expanded ? 7 : 0);
            _sheetArrow.Content = expanded ? "⌄" : "⌃";
            _sheetArrow.ToolTip = expanded ? "Close the list" : "Open the list";
            UpdateCompactDockSummary();
            if (!expanded) return;
            CloseMapPopover();
            AnimateFadeIn(_expandedSheetGrid);
            RebuildBottomList();
        }

        private void OpenBottomTab(string tab)
        {
            _activeBottomTab = tab;
            SetSheetExpanded(true);
            RefreshMapAndLists();
        }

        private void ToggleMapPopover()
        {
            if (_isMapPopoverOpen) CloseMapPopover();
            else OpenMapPopover();
        }

        private void OpenMapPopover()
        {
            if (_maps == null || _maps.Count == 0) return;
            _isMapPopoverOpen = true;
            RebuildMapPopover();
            _popoverBackdrop.Visibility = Visibility.Visible;
            _mapPopoverBorder.Visibility = Visibility.Visible;
            AnimateFadeIn(_mapPopoverBorder);
        }

        private void CloseMapPopover()
        {
            _isMapPopoverOpen = false;
            if (_popoverBackdrop != null) _popoverBackdrop.Visibility = Visibility.Collapsed;
            if (_mapPopoverBorder != null) _mapPopoverBorder.Visibility = Visibility.Collapsed;
        }

        private void RebuildMapPopover()
        {
            if (_mapPopoverGrid == null) return;
            _mapPopoverGrid.Children.Clear();
            _unlockBtn.Visibility = _mapLocked || _inRaid || !string.IsNullOrEmpty(_liveRaidMapNormalizedName) ? Visibility.Visible : Visibility.Collapsed;

            foreach (TarkovMapData m in _maps)
            {
                TarkovMapData captured = m;
                bool active = (_activeMap != null && string.Equals(m.NormalizedName, _activeMap.NormalizedName, StringComparison.OrdinalIgnoreCase));
                bool isLiveRaidMap = (!string.IsNullOrEmpty(_liveRaidMapNormalizedName) &&
                                      string.Equals(m.NormalizedName, _liveRaidMapNormalizedName, StringComparison.OrdinalIgnoreCase));

                Border item = new Border
                {
                    CornerRadius = new CornerRadius(11),
                    Padding = new Thickness(10, 7, 10, 7),
                    Margin = new Thickness(3),
                    Cursor = Cursors.Hand,
                    BorderThickness = new Thickness(1.0)
                };

                SolidColorBrush restBg;
                if (active && isLiveRaidMap)
                {
                    restBg = BgPillLiveBrush;
                    item.BorderBrush = BorderGreenLiveBrush;
                }
                else if (active)
                {
                    restBg = BgRowSelectedYellowBrush;
                    item.BorderBrush = BorderYellowBrush;
                }
                else if (isLiveRaidMap)
                {
                    restBg = BrushFromHex("#1830D158");
                    item.BorderBrush = BrushFromHex("#5530D158");
                }
                else
                {
                    restBg = BgPopoverItemBrush;
                    item.BorderBrush = Brushes.Transparent;
                }
                item.Background = restBg;

                SolidColorBrush capturedRestBg = restBg;
                item.MouseEnter += delegate { if (!active) item.Background = BgPopoverHoverBrush; };
                item.MouseLeave += delegate { item.Background = capturedRestBg; };

                DockPanel rowDock = new DockPanel();
                TextBlock metaCount = new TextBlock
                {
                    Text = CountText(m.TaskCount, "task"),
                    FontSize = 9,
                    Foreground = TextMutedBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(6, 0, 0, 0)
                };
                DockPanel.SetDock(metaCount, Dock.Right);
                rowDock.Children.Add(metaCount);

                StackPanel nameStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                if (isLiveRaidMap)
                {
                    nameStack.Children.Add(new Ellipse
                    {
                        Width = 7,
                        Height = 7,
                        Fill = AppleGreenBrush,
                        Margin = new Thickness(0, 1, 6, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }
                nameStack.Children.Add(new TextBlock
                {
                    Text = m.Name,
                    FontSize = 11.5,
                    FontWeight = active ? FontWeights.Bold : FontWeights.SemiBold,
                    Foreground = (active && isLiveRaidMap) ? AppleGreenBrush : (active ? AppleYellowBrush : (isLiveRaidMap ? AppleGreenBrush : TextPrimaryBrush)),
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                rowDock.Children.Add(nameStack);
                item.Child = rowDock;

                item.MouseLeftButtonUp += delegate { ShowMap(captured, null); };

                _mapPopoverGrid.Children.Add(item);
            }
        }

        private void ShowMap(TarkovMapData map, MapTaskSpot task)
        {
            bool changed = (_activeMap == null || !string.Equals(_activeMap.NormalizedName, map.NormalizedName, StringComparison.OrdinalIgnoreCase));
            _activeMap = map;
            _mapLocked = _inRaid; // In a raid it stays on that map; in the menu you are only looking
            _pickedMap = !_inRaid;
            _selectedKey = null;
            _selectedExtract = null;
            _selectedTask = task;
            if (task != null) ShowFloorOf(task.X, task.Y, task.Z);
            if (changed && !string.Equals(_liveRaidMapNormalizedName, map.NormalizedName, StringComparison.OrdinalIgnoreCase))
            {
                // User manually switched to a different map -> allow fresh pins on this map
                _liveRaidMapNormalizedName = _inRaid ? map.NormalizedName : null;
                _lastLocation = null;
                _lastPinUtc = null;
                _raidTrail.Clear();
                _detectReason = _inRaid ? "MANUAL LOCK" : "";
            }
            _state.SelectedMapName = map.Name;
            StateStore.Save(_state);
            CloseMapPopover();
            EnsureActiveMapImageLoaded();
            AdaptWindowSizeForActiveMap(false);
            RebuildMapPopover();
            RefreshMapAndLists();
        }

        private void UpdateControlsAppearance()
        {
            if (_lockChipBtn != null)
            {
                _lockChipBtn.Content = _mapLocked ? "Locked" : "Auto";
                _lockChipBtn.Foreground = _mapLocked ? AppleGreenBrush : TextSecondaryBrush;
                _lockChipBtn.Background = _mapLocked ? BgPillLiveBrush : BgPillStandbyBrush;
                _lockChipBtn.BorderBrush = _mapLocked ? BorderGreenLiveBrush : BorderChipBrush;
            }
            if (_autoDeleteBtn != null)
            {
                _autoDeleteBtn.Content = (_state.AutoDeleteScreenshots ? "●" : "○") + " Auto-delete";
                _autoDeleteBtn.Foreground = _state.AutoDeleteScreenshots ? AppleGreenBrush : TextMutedBrush;
            }
            RefreshPriceButton();
            if (_layerTasksBtn != null)
            {
                SetLayer(_layerTasksBtn, _showTasksLayer, ApplePurpleBrush);
            }
            if (_layerBossesBtn != null)
            {
                SetLayer(_layerBossesBtn, _showBossesLayer, AppleRedBrush);
            }
            if (_layerHazardsBtn != null)
            {
                SetLayer(_layerHazardsBtn, _showHazardsLayer, AppleOrangeBrush);
            }

            if (_layerKeysBtn != null)
            {
                SetLayer(_layerKeysBtn, _showKeysLayer, AppleYellowBrush);
            }

            bool onTasksTab = (_activeBottomTab == "tasks");
            bool onKeysTab = (_activeBottomTab == "keys");
            bool onLootTab = (_activeBottomTab == "loot");
            bool onItemsTab = (_activeBottomTab == "items");
            bool onStashTab = (_activeBottomTab == "stash");
            bool onExtractsTab = !onTasksTab && !onKeysTab && !onLootTab && !onItemsTab && !onStashTab;
            SaveButtons();
            RefreshItemsTab(onItemsTab);
            RefreshStashTab(onStashTab);
            RefreshLegend();
            SetLayer(_layerUnBtn, _showUnLayer, AppleBlueBrush);
            SetLayer(_layerLootBtn, _showLootLayer, LootGoldBrush);
            if (_tabLootText != null)
            {
                _tabLootText.Foreground = onLootTab ? TextPrimaryBrush : TextMutedBrush;
                _tabLootUnderline.Background = onLootTab ? AppleYellowBrush : Brushes.Transparent;
                _lootPanel.Visibility = onLootTab ? Visibility.Visible : Visibility.Collapsed;
                _lootNearBtn.Content = _state.LootNearMe ? "Near me: ON" : "Near me: OFF";
                SetPicked(_lootNearBtn, _state.LootNearMe);
                _lootToggleBtn.Content = _showLootLayer ? "On map: ON" : "On map: OFF";
                SetPicked(_lootToggleBtn, _showLootLayer);
            }
            if (_tabKeysText != null)
            {
                _tabKeysText.Text = string.Format("Keys ({0})", _activeMap != null ? _activeMap.Keys.Count : 0);
                _tabKeysText.Foreground = onKeysTab ? TextPrimaryBrush : TextMutedBrush;
                _tabKeysUnderline.Background = onKeysTab ? AppleYellowBrush : Brushes.Transparent;
            }
            if (_keyFilterPanel != null) _keyFilterPanel.Visibility = onKeysTab ? Visibility.Visible : Visibility.Collapsed;
            foreach (KeyValuePair<string, Button> kv in _keyFilterButtons)
            {
                bool active = kv.Key == _keyFilter;
                SetPicked(kv.Value, active);
            }
            if (_taskSearchBox != null && (onTasksTab || onKeysTab || onItemsTab || onStashTab))
            {
                // Tasks, Keys, Items and Stash share the search box, each with its own text
                string query = onKeysTab ? _keySearchQuery : onItemsTab ? _itemSearchQuery : onStashTab ? _stashSearchQuery : _taskSearchQuery;
                if (_taskSearchBox.Text.Trim() != query) _taskSearchBox.Text = query;
                _taskSearchPlaceholder.Text = onKeysTab
                    ? "Search keys, rooms, or quests (e.g. dorm, office, pharmacist)..."
                    : onItemsTab ? "Search any item for its price and quests, or a quest (e.g. bandage, salewa, shortage)..."
                    : onStashTab ? "Search your stash..."
                    : "Search tasks, quest items, or buildings (e.g. dorms, watch, mole, gas)...";
                _taskSearchBox.ToolTip = null;
            }
            int taskCount = (_activeMap != null) ? CountTasks() : 0;
            int exCount = GetFilteredExtracts().Count; // The same ones as in the list; transits are not extracts

            if (_tabExtractsText != null)
            {
                _tabExtractsText.Text = string.Format("Extracts ({0})", exCount);
                _tabExtractsText.Foreground = onExtractsTab ? TextPrimaryBrush : TextMutedBrush;
                _tabExtractsUnderline.Background = onExtractsTab ? AppleYellowBrush : Brushes.Transparent;
            }
            if (_tabTasksText != null)
            {
                _tabTasksText.Text = string.Format("★ Tasks ({0})", taskCount);
                _tabTasksText.Foreground = onTasksTab ? TextPrimaryBrush : TextMutedBrush;
                _tabTasksUnderline.Background = onTasksTab ? AppleYellowBrush : Brushes.Transparent;
            }

            if (_extractFilterPanel != null) _extractFilterPanel.Visibility = onExtractsTab ? Visibility.Visible : Visibility.Collapsed;
            if (_taskFilterPanel != null) _taskFilterPanel.Visibility = onTasksTab ? Visibility.Visible : Visibility.Collapsed;
            if (_taskSearchContainer != null) _taskSearchContainer.Visibility = (onTasksTab || onKeysTab || onItemsTab || onStashTab) ? Visibility.Visible : Visibility.Collapsed;

            if (_scavExtractsBtn != null)
            {
                _scavExtractsBtn.Content = _state.ScavExtractsOnMap ? "Scav on map: ON" : "Scav on map: OFF";
                SetPicked(_scavExtractsBtn, _state.ScavExtractsOnMap);
            }
            foreach (KeyValuePair<string, Button> kv in _extractFilterButtons)
            {
                if (kv.Key == "raid")
                {
                    kv.Value.IsEnabled = HasRaidExtracts();
                    kv.Value.Content = !HasRaidExtracts() ? "This raid"
                        : _raidExtracts.Extracts.Count == _raidExtracts.Listed ? string.Format("This raid ({0})", _raidExtracts.Listed)
                        : string.Format("This raid ({0} of {1} read)", _raidExtracts.Extracts.Count, _raidExtracts.Listed);
                }
                bool active = kv.Key == (_extractFilter == "raid" && !HasRaidExtracts() ? "pmc" : _extractFilter);
                SetPicked(kv.Value, active);
            }
            if (_taskMapsBtn != null)
            {
                _taskMapsBtn.Content = TasksOfAllMaps ? "All maps" : "This map";
                _taskMapsBtn.Foreground = TextPrimaryBrush;
                _taskMapsBtn.ToolTip = TasksOfAllMaps ? "The list has the quests of every map, those of the open map first.\nClick to list only the open map." : "The list has only the quests of the open map.\nClick to list every map.";
            }
            foreach (KeyValuePair<string, Button> kv in _taskFilterButtons)
            {
                bool active = kv.Key == _taskFilter;
                SetPicked(kv.Value, active);
            }
        }

        public void RefreshMapAndLists()
        {
            UpdateControlsAppearance();
            UpdateLiveIndicatorsAndBanner();
            UpdateCompactDockSummary();
            RedrawMapCanvas();
            if (_isSheetExpanded)
            {
                RebuildBottomList();
            }
        }

        // Alias kept for compatibility with external callers
        public void RefreshMapAndExtracts()
        {
            RefreshMapAndLists();
        }

        private void UpdateLiveIndicatorsAndBanner()
        {
            if (_activeMap == null) return;

            bool onLiveMap = IsViewingLiveRaidMap();
            bool hasPos = HasLivePositionOnActiveMap();
            bool hasRoute = (RoutePicks().Count > 0 || _selectedExtract != null || _selectedTask != null || _selectedKey != null);

            if (_mapDropdownLabel != null)
            {
                _mapDropdownLabel.Text = _activeMap.Name;
            }

            // Bottom Dock border highlight when routing
            if (_bottomDockBorder != null)
            {
                _bottomDockBorder.BorderBrush = hasRoute ? BorderYellowBrush : BorderStandbyBrush;
                if (_bottomDockShadow != null)
                {
                    _bottomDockShadow.Color = hasRoute ? ColorFromHex("#FFFFD60A") : Colors.Black;
                    _bottomDockShadow.Opacity = hasRoute ? 0.22 : 0.68;
                }
            }

            if (!hasPos)
            {
                // Outer frame border (unless currently flashing)
                if (!_isFlashing)
                {
                    if (_outerFrameBorder != null)
                    {
                        _outerFrameBorder.BorderBrush = onLiveMap ? BorderGreenLiveBrush : BorderStandbyBrush;
                        _outerFrameBorder.BorderThickness = new Thickness(1.25);
                    }
                    if (_outerShadow != null)
                    {
                        _outerShadow.Color = onLiveMap ? ColorFromHex("#FF30D158") : Colors.Black;
                        _outerShadow.Opacity = onLiveMap ? 0.22 : 0.72;
                    }
                    if (_topNotchBorder != null)
                    {
                        _topNotchBorder.BorderBrush = onLiveMap ? BorderGreenNotchBrush : BorderStandbyBrush;
                    }
                    if (_topNotchShadow != null)
                    {
                        _topNotchShadow.Color = onLiveMap ? ColorFromHex("#FF30D158") : Colors.Black;
                        _topNotchShadow.Opacity = onLiveMap ? 0.22 : 0.65;
                    }
                    if (_notchStatusDot != null)
                    {
                        _notchStatusDot.Fill = onLiveMap ? AppleGreenBrush : TextMutedBrush;
                    }
                    if (_notchDotGlow != null)
                    {
                        _notchDotGlow.Color = ColorFromHex("#FF30D158");
                        _notchDotGlow.Opacity = onLiveMap ? 0.85 : 0.0;
                    }
                }

                if (onLiveMap)
                {
                    _notchThreatText.Text = "In raid";
                    _notchThreatText.Foreground = AppleGreenBrush;
                    _notchSubLeftText.Text = "Raid loaded · Press screenshot key";
                    _notchSubLeftText.Foreground = AppleGreenBrush;
                }
                else
                {
                    _notchThreatText.Text = "Not in raid";
                    _notchThreatText.Foreground = TextMutedBrush;
                    _notchSubLeftText.Text = "Screenshot in a raid to see yourself";
                    _notchSubLeftText.Foreground = TextSecondaryBrush;
                }

                _notchSubRightText.Text = CountText(_activeMap.TaskCount, "task") + " · " + CountText(_activeMap.Extracts.Count, "extract");
                return;
            }

            // Live pinned position on active map
            double bearing = _activeMap.WorldYawToCompassBearing(_lastLocation.WorldYawDeg);
            string compass = BearingToCardinal(bearing);

            MapSpawnPoint closestZone = null;
            double closestZoneDist = double.MaxValue;
            MapSpawnPoint nearestEnemy = null;
            double nearestEnemyDist = double.MaxValue;

            foreach (MapSpawnPoint sp in _activeMap.PmcSpawns)
            {
                double d = Dist2D(_lastLocation.X, _lastLocation.Z, sp.X, sp.Z);
                if (d < closestZoneDist && !string.IsNullOrEmpty(sp.ZoneName))
                {
                    closestZoneDist = d;
                    closestZone = sp;
                }
                if (d > 35.0 && d < nearestEnemyDist)
                {
                    nearestEnemyDist = d;
                    nearestEnemy = sp;
                }
            }

            string zoneLabel;
            if (closestZone != null && closestZoneDist < 90.0 && !string.IsNullOrEmpty(closestZone.ZoneName))
            {
                zoneLabel = "Near " + closestZone.ZoneName;
            }
            else
            {
                MapExtractPoint nearestEx = ClosestExtract(GetFilteredExtracts());
                double nearestExDist = nearestEx == null ? 0.0 : Dist2D(_lastLocation.X, _lastLocation.Z, nearestEx.X, nearestEx.Z);
                zoneLabel = nearestEx != null
                    ? string.Format("{0:0}m to {1}", nearestExDist, nearestEx.Name)
                    : "Pinned";
            }

            bool closeThreat = (nearestEnemy != null && nearestEnemyDist < 100.0);

            if (nearestEnemy != null && nearestEnemyDist < 220.0)
            {
                double enemyBrg = BearingBetween(_activeMap, _lastLocation.X, _lastLocation.Z, nearestEnemy.X, nearestEnemy.Z);
                _notchThreatText.Text = string.Format("PMC {0:0}m {1}", nearestEnemyDist, BearingToCardinal(enemyBrg));
                _notchThreatText.Foreground = closeThreat ? AppleRedBrush : AppleOrangeBrush;
            }
            else
            {
                _notchThreatText.Text = "In raid";
                _notchThreatText.Foreground = AppleGreenBrush;
            }

            _notchSubLeftText.Text = string.Format("Facing {0} ({1:0}°) · ({2:0}, {3:0})",
                compass, bearing, _lastLocation.X, _lastLocation.Z);
            _notchSubLeftText.Foreground = closeThreat ? AppleYellowBrush : AppleGreenBrush;

            if (zoneLabel.Length > 28)
            {
                zoneLabel = zoneLabel.Substring(0, 27).TrimEnd() + "…";
            }
            string pingSuffix = _raidTrail.Count == 1 ? " · 1 ping" : string.Format(" · {0} pings", _raidTrail.Count);
            _notchSubRightText.Text = zoneLabel + pingSuffix;

            if (!_isFlashing)
            {
                if (_outerFrameBorder != null)
                {
                    _outerFrameBorder.BorderBrush = BorderGreenLiveBrush;
                    _outerFrameBorder.BorderThickness = new Thickness(1.25);
                }
                if (_outerShadow != null)
                {
                    _outerShadow.Color = ColorFromHex("#FF30D158");
                    _outerShadow.Opacity = 0.24;
                }
                if (_topNotchBorder != null)
                {
                    _topNotchBorder.BorderBrush = closeThreat ? BorderYellowBrush : BorderGreenNotchBrush;
                }
                if (_topNotchShadow != null)
                {
                    _topNotchShadow.Color = closeThreat ? ColorFromHex("#FFFFD60A") : ColorFromHex("#FF30D158");
                    _topNotchShadow.Opacity = 0.26;
                }
                if (_notchStatusDot != null)
                {
                    _notchStatusDot.Fill = closeThreat ? AppleYellowBrush : AppleGreenBrush;
                }
                if (_notchDotGlow != null)
                {
                    _notchDotGlow.Color = closeThreat ? ColorFromHex("#FFFFD60A") : ColorFromHex("#FF30D158");
                    _notchDotGlow.Opacity = 0.90;
                }
            }
        }

        // The line above the tabs: where you are going, while the drawer is closed
        private void UpdateCompactDockSummary()
        {
            if (_compactDockGrid == null) return;
            MapRoute route = _selectedKey == null && _selectedTask == null ? PlanRoute() : null;
            bool picked = _activeMap != null && (route != null || _selectedKey != null || _selectedExtract != null || _selectedTask != null);
            _compactDockGrid.Visibility = picked && !_isSheetExpanded ? Visibility.Visible : Visibility.Collapsed;
            _routeDoneBtn.Visibility = route != null && route.Stops.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (!picked) return;
            if (route != null) { ShowRouteInBar(route); return; }

            bool hasPos = HasLivePositionOnActiveMap();
            if (_selectedKey != null)
            {
                _compactExtractDot.Fill = KeyNeeded(_selectedKey) ? ApplePurpleBrush : AppleYellowBrush;
                _compactExtractTitle.Text = _selectedKey.Name;
                _compactExtractDist.Text = hasPos ? LockDirectionText(ClosestLock(_selectedKey)) : "";
                _compactExtractSub.Text = KeyNeeded(_selectedKey) ? _selectedKey.QuestText(QuestNeeded) : (_selectedKey.IsQuestKey ? "Quests finished · " : "Not a quest key · ") + _selectedKey.Description;
                return;
            }

            double x, z;
            string about;
            if (_selectedTask != null)
            {
                x = _selectedTask.X;
                z = _selectedTask.Z;
                _compactExtractDot.Fill = _selectedTask.Kind == "quest_item" ? AppleYellowBrush : ApplePurpleBrush;
                _compactExtractTitle.Text = _selectedTask.TaskName;
                about = !string.IsNullOrEmpty(_selectedTask.QuestItemName) ? _selectedTask.QuestItemName : _selectedTask.Kind == "plant_mark" ? "Plant / Mark" : _selectedTask.Kind == "quest_item" ? "Quest item" : _selectedTask.Kind == "extract" ? "Extract" : "Locate";
            }
            else
            {
                x = _selectedExtract.X;
                z = _selectedExtract.Z;
                _compactExtractDot.Fill = ExtractBrush(_selectedExtract);
                _compactExtractTitle.Text = _selectedExtract.Name;
                about = (IsHostile(_selectedExtract) ? "HOSTILE · " : "") + (_selectedExtract.Note.Length > 0 ? _selectedExtract.Note + " · " : "") + _selectedExtract.Faction.ToUpperInvariant();
            }
            _compactExtractDist.Text = "";
            if (hasPos)
            {
                double brg = BearingBetween(_activeMap, _lastLocation.X, _lastLocation.Z, x, z);
                _compactExtractDist.Text = string.Format("{0:0}m {1}", Dist2D(_lastLocation.X, _lastLocation.Z, x, z), BearingToCardinal(brg));
                about += " · " + RelativeTurnText(_activeMap.WorldYawToCompassBearing(_lastLocation.WorldYawDeg), brg);
            }
            _compactExtractSub.Text = about;
        }

        // ==================== MAP CANVAS RENDERING ====================

        private class TaskBuildingCluster
        {
            public double CenterX;
            public double CenterZ;
            public bool HasQuestItem;
            public bool HasPinned;
            public bool HasSelected;
            public List<MapTaskSpot> Spots = new List<MapTaskSpot>();
        }

        private List<MapTaskSpot> GetVisibleTasksForMap()
        {
            return _activeMap == null ? new List<MapTaskSpot>() : FilterTasks(_activeMap.Tasks).FindAll(delegate(MapTaskSpot t) { return !t.NoPlace; });
        }

        private List<MapTaskSpot> FilterTasks(List<MapTaskSpot> tasks)
        {
            List<MapTaskSpot> list = new List<MapTaskSpot>();

            string q = _taskSearchQuery;
            bool hasQuery = !string.IsNullOrEmpty(q);
            bool filterPinned = (_activeBottomTab == "tasks" && _taskFilter == "pinned");
            bool filterQuestItems = (_activeBottomTab == "tasks" && _taskFilter == "quest_item");

            foreach (MapTaskSpot ts in tasks)
            {
                bool isPinned = _pinnedTasks.Contains(ts.UniqueKey);
                if (filterPinned && !isPinned) continue;
                if (ts.Optional && !_state.OptionalQuestSteps && !isPinned) continue;
                string status = Quests.StatusOf(ts.QuestId);
                if (_taskFilter == "active" && status != "active") continue;
                if ((_taskFilter == "todo" || _taskFilter == "pinned") && status == "done") continue;
                if (filterQuestItems && ts.Kind != "quest_item") continue;
                if (hasQuery)
                {
                    bool hit = (ts.TaskName != null && ts.TaskName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                               (ts.ObjectiveText != null && ts.ObjectiveText.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                               (ts.QuestItemName != null && ts.QuestItemName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (!hit) continue;
                }
                list.Add(ts);
            }
            return list;
        }

        private void RedrawMapCanvas()
        {
            if (_mapCanvas == null || _activeMap == null) return;
            _mapCanvas.Children.Clear();

            double cw = _mapCanvas.ActualWidth;
            double ch = _mapCanvas.ActualHeight;
            if (cw < 80 || ch < 80) return;

            bool hasPos = HasLivePositionOnActiveMap();
            _meBtn.Foreground = hasPos ? TextSecondaryBrush : TextOffBrush;
            _meBtn.ToolTip = hasPos ? "Zoom to my last position" : "Your position is not known yet: press your screenshot key in a raid";
            MapVisualMeta meta = MapImageService.GetMeta(_activeMap.NormalizedName);
            BitmapImage mapBmp = MapImageService.TryGetCachedInMemory(_activeMap.NormalizedName);

            RefreshFloorChip();
            MapFloor floor = ShownFloor();
            bool otherFloor = floor != null && !floor.IsBase;
            BitmapImage floorBmp = otherFloor ? MapImageService.TryGetFloorInMemory(floor) : null;
            if (otherFloor && floorBmp == null && _floorFailed != floor) LoadFloor(floor);

            double topPad = CanvasTopSafePad;
            double bottomPad = CanvasBottomSafePad;

            Func<double, double, Point> toCanvas = null;

            if (meta != null)
            {
                double imgW = (mapBmp != null && mapBmp.PixelWidth > 0) ? mapBmp.PixelWidth : meta.CropWidth;
                double imgH = (mapBmp != null && mapBmp.PixelHeight > 0) ? mapBmp.PixelHeight : meta.CropHeight;
                if (imgW < 1) imgW = 1000;
                if (imgH < 1) imgH = 1000;

                if (_viewMapName != _activeMap.NormalizedName)
                {
                    _viewMapName = _activeMap.NormalizedName;
                    ResetView();
                }
                UpdateMapPlacement(imgW / imgH);
                double drawW = _drawW, drawH = _drawH, drawLeft = _drawLeft, drawTop = _drawTop;
                if (_zoomResetBtn != null)
                {
                    _zoomResetBtn.Content = _zoom.ToString("0.#") + "×";
                    _zoomResetBtn.Foreground = _zoom > 1.01 ? AppleYellowBrush : TextSecondaryBrush;
                }

                if (mapBmp != null)
                {
                    Image img = new Image
                    {
                        Source = GetMapSource(mapBmp, drawW, 0),
                        Width = drawW,
                        Height = drawH,
                        Stretch = Stretch.Fill,
                        Opacity = floorBmp != null ? 0.55 : 0.92,
                        IsHitTestVisible = false
                    };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    Canvas.SetLeft(img, drawLeft);
                    Canvas.SetTop(img, drawTop);
                    _mapCanvas.Children.Add(img);

                    if (floorBmp != null)
                    {
                        Rect place = MapImageService.FloorPlace(floor);
                        Image over = new Image
                        {
                            Source = GetMapSource(floorBmp, drawW * place.Width, 1),
                            Width = drawW * place.Width,
                            Height = drawH * place.Height,
                            Stretch = Stretch.Fill,
                            IsHitTestVisible = false,
                            Tag = "floor"
                        };
                        RenderOptions.SetBitmapScalingMode(over, BitmapScalingMode.HighQuality);
                        Canvas.SetLeft(over, drawLeft + drawW * place.X);
                        Canvas.SetTop(over, drawTop + drawH * place.Y);
                        _mapCanvas.Children.Add(over);
                    }

                    Rectangle scrim = new Rectangle
                    {
                        Width = drawW,
                        Height = drawH,
                        Fill = BrushFromHex("#1C000000"),
                        IsHitTestVisible = false
                    };
                    Canvas.SetLeft(scrim, drawLeft);
                    Canvas.SetTop(scrim, drawTop);
                    _mapCanvas.Children.Add(scrim);
                }
                else
                {
                    DrawFallbackGrid(cw, ch);
                }

                double capturedLeft = drawLeft, capturedTop = drawTop, capturedW = drawW, capturedH = drawH;
                toCanvas = delegate(double worldX, double worldZ)
                {
                    double u, v;
                    meta.WorldToImageUV(worldX, worldZ, out u, out v);
                    return new Point(capturedLeft + u * capturedW, capturedTop + v * capturedH);
                };
            }
            else
            {
                DrawFallbackGrid(cw, ch);
                toCanvas = BuildBoundsFallbackProjector(cw, ch, hasPos);
                if (toCanvas == null) return;
            }

            // 1. Minefield & Sniper Hazard Polygons
            if (_showHazardsLayer && _activeMap.Hazards.Count > 0)
            {
                foreach (MapHazardZone hz in _activeMap.Hazards)
                {
                    if (hz.Outline.Count < 3) continue;
                    Polygon poly = new Polygon
                    {
                        Fill = BrushFromHex("#34FF453A"),
                        Stroke = BrushFromHex("#BBFF453A"),
                        StrokeThickness = 1.2,
                        StrokeDashArray = new DoubleCollection { 3, 2 },
                        ToolTip = hz.HazardType == "minefield" ? "LANDMINES — Keep Out!" : "SNIPER BORDER — Keep Out!"
                    };
                    foreach (WorldPoint2D wp in hz.Outline)
                    {
                        poly.Points.Add(toCanvas(wp.X, wp.Z));
                    }
                    _mapCanvas.Children.Add(poly);
                }
            }

            // 2. Task & Quest-Item Building Footprints + Smart Clustered Building Pins
            if ((_showTasksLayer || _selectedTask != null) && _activeMap.Tasks.Count > 0)
            {
                // With the layer off, a task picked from the list is still shown
                List<MapTaskSpot> visibleTasks = _showTasksLayer ? GetVisibleTasksForMap() : new List<MapTaskSpot> { _selectedTask };
                bool focusSubset = (_pinnedTasks.Count > 0 && _taskFilter == "pinned") || !string.IsNullOrEmpty(_taskSearchQuery);

                // Building/room footprint polygons underneath pins (skip >55m sector boxes unless selected/pinned)
                foreach (MapTaskSpot ts in visibleTasks)
                {
                    if (ts.Outline.Count < 3) continue;
                    bool isSel = (_selectedTask == ts);
                    bool isPinned = _pinnedTasks.Contains(ts.UniqueKey);
                    bool isQuestItem = (ts.Kind == "quest_item");

                    if (!isSel && !isPinned)
                    {
                        double ominX = double.MaxValue, omaxX = double.MinValue, ominZ = double.MaxValue, omaxZ = double.MinValue;
                        foreach (WorldPoint2D wp in ts.Outline)
                        {
                            if (wp.X < ominX) ominX = wp.X; if (wp.X > omaxX) omaxX = wp.X;
                            if (wp.Z < ominZ) ominZ = wp.Z; if (wp.Z > omaxZ) omaxZ = wp.Z;
                        }
                        if ((omaxX - ominX) > 55.0 || (omaxZ - ominZ) > 55.0) continue;
                    }

                    Polygon bldgPoly = new Polygon { IsHitTestVisible = false };
                    if (isSel)
                    {
                        bldgPoly.Fill = BrushFromHex("#66FFD60A");
                        bldgPoly.Stroke = AppleYellowBrush;
                        bldgPoly.StrokeThickness = 2.0;
                    }
                    else if (isPinned)
                    {
                        bldgPoly.Fill = isQuestItem ? BrushFromHex("#55FFD60A") : BrushFromHex("#48BF5AF2");
                        bldgPoly.Stroke = isQuestItem ? AppleYellowBrush : ApplePurpleBrush;
                        bldgPoly.StrokeThickness = 1.6;
                    }
                    else
                    {
                        bldgPoly.Fill = isQuestItem ? BrushFromHex("#36FFD60A") : BrushFromHex("#2EBF5AF2");
                        bldgPoly.Stroke = isQuestItem ? BrushFromHex("#AAFFD60A") : BrushFromHex("#99BF5AF2");
                        bldgPoly.StrokeThickness = 1.1;
                    }

                    foreach (WorldPoint2D wp in ts.Outline)
                    {
                        bldgPoly.Points.Add(toCanvas(wp.X, wp.Z));
                    }
                    _mapCanvas.Children.Add(bldgPoly);
                }

                // Cluster task spots within 24m into clean building badges
                List<TaskBuildingCluster> clusters = new List<TaskBuildingCluster>();
                foreach (MapTaskSpot ts in visibleTasks)
                {
                    TaskBuildingCluster matched = null;
                    foreach (TaskBuildingCluster cl in clusters)
                    {
                        if (Dist2D(cl.CenterX, cl.CenterZ, ts.X, ts.Z) <= 24.0)
                        {
                            matched = cl;
                            break;
                        }
                    }
                    if (matched == null)
                    {
                        matched = new TaskBuildingCluster { CenterX = ts.X, CenterZ = ts.Z };
                        clusters.Add(matched);
                    }
                    int same = matched.Spots.FindIndex(delegate(MapTaskSpot o) { return o.UniqueKey == ts.UniqueKey; });
                    if (same < 0) matched.Spots.Add(ts);
                    else if (_selectedTask == ts) matched.Spots[same] = ts;
                    if (ts.Kind == "quest_item") matched.HasQuestItem = true;
                    if (_pinnedTasks.Contains(ts.UniqueKey)) matched.HasPinned = true;
                    if (_selectedTask == ts) matched.HasSelected = true;
                }

                foreach (TaskBuildingCluster cl in clusters)
                {
                    TaskBuildingCluster capturedCluster = cl;
                    Point p = toCanvas(cl.CenterX, cl.CenterZ);
                    if (p.X < -20 || p.X > cw + 20 || p.Y < -20 || p.Y > ch + 20) continue;

                    StringBuilder tip = new StringBuilder();
                    tip.AppendLine(cl.HasQuestItem ? "★ QUEST ITEM / TASK BUILDING" : "◆ TASK BUILDING");
                    int shown = 0;
                    foreach (MapTaskSpot s in cl.Spots)
                    {
                        if (shown >= 8) { tip.AppendLine(string.Format("  ... +{0} more tasks", cl.Spots.Count - shown)); break; }
                        string itemTag = !string.IsNullOrEmpty(s.QuestItemName) ? (" [" + s.QuestItemName + "]") : "";
                        tip.AppendLine("• " + s.TaskName + itemTag);
                        if (!string.IsNullOrEmpty(s.ObjectiveText)) tip.AppendLine("   " + s.ObjectiveText);
                        shown++;
                    }

                    SolidColorBrush badgeBg = cl.HasSelected ? AppleYellowBrush : (cl.HasQuestItem ? BrushFromHex("#E6F5B800") : BrushFromHex("#DCBF5AF2"));
                    SolidColorBrush badgeFg = (cl.HasSelected || cl.HasQuestItem) ? Brushes.Black : Brushes.White;
                    string icon = cl.HasQuestItem ? "★" : "◆";
                    string labelText = cl.Spots.Count > 1 ? (icon + cl.Spots.Count) : icon;
                    MapTaskSpot lead = cl.HasSelected ? _selectedTask : cl.Spots[0];
                    int side = !cl.HasSelected && cl.Spots.Exists(delegate(MapTaskSpot s) { return FloorSide(s.X, s.Y, s.Z) == 0; }) ? 0 : FloorSide(lead.X, lead.Y, lead.Z);

                    Border pin = new Border
                    {
                        Background = badgeBg,
                        BorderBrush = (cl.HasSelected || cl.HasPinned) ? Brushes.White : Brushes.Black,
                        BorderThickness = new Thickness((cl.HasSelected || cl.HasPinned) ? 1.5 : 1.0),
                        CornerRadius = new CornerRadius(7),
                        Padding = new Thickness(cl.Spots.Count > 1 ? 4 : 3.5, 0.5, cl.Spots.Count > 1 ? 4 : 3.5, 0.5),
                        Cursor = Cursors.Hand,
                        ToolTip = tip.ToString().TrimEnd(),
                        Child = new TextBlock
                        {
                            Text = labelText,
                            FontSize = (cl.HasSelected || cl.HasPinned) ? 10.5 : 9,
                            FontWeight = FontWeights.Bold,
                            Foreground = badgeFg
                        }
                    };
                    pin.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                    {
                        e.Handled = true;
                        if (Unselect(_selectedTask != null && capturedCluster.Spots.Contains(_selectedTask))) return;
                        _selectedKey = null;
                        _selectedExtract = null;
                        _selectedTask = capturedCluster.Spots[0];
                        _activeBottomTab = "tasks";
                        RefreshMapAndLists();
                    };
                    MeasureLabel(pin);
                    Canvas.SetLeft(pin, p.X - pin.DesiredSize.Width * 0.5);
                    Canvas.SetTop(pin, p.Y - pin.DesiredSize.Height * 0.5);
                    _mapCanvas.Children.Add(pin);
                    MarkOtherFloor(pin, side, p, pin.DesiredSize.Width * 0.5, badgeBg);

                    if (cl.HasSelected || cl.HasPinned || (focusSubset && clusters.Count <= 12))
                    {
                        MapTaskSpot primarySpot = cl.HasSelected ? _selectedTask : cl.Spots[0];
                        string title = !string.IsNullOrEmpty(primarySpot.QuestItemName)
                            ? (primarySpot.TaskName + " · " + primarySpot.QuestItemName)
                            : primarySpot.TaskName;
                        if (title.Length > 36) title = title.Substring(0, 35) + "…";

                        Border tLbl = new Border
                        {
                            Background = BgLabelBrush,
                            BorderBrush = cl.HasQuestItem ? AppleYellowBrush : ApplePurpleBrush,
                            BorderThickness = new Thickness(1.0),
                            CornerRadius = new CornerRadius(6),
                            Padding = new Thickness(5.5, 1.5, 5.5, 1.5),
                            IsHitTestVisible = false,
                            Child = new TextBlock
                            {
                                Text = title,
                                FontSize = 9.5,
                                FontWeight = FontWeights.Bold,
                                Foreground = cl.HasQuestItem ? AppleYellowBrush : BrushFromHex("#FFE5B8FF")
                            }
                        };
                        MeasureLabel(tLbl);
                        double lx = Math.Max(10, Math.Min(cw - tLbl.DesiredSize.Width - 10, p.X + 9));
                        double ly = Math.Max(topPad + 2, Math.Min(ch - bottomPad - 18, p.Y - 11));
                        Canvas.SetLeft(tLbl, lx);
                        Canvas.SetTop(tLbl, ly);
                        _mapCanvas.Children.Add(tLbl);
                    }
                }
            }

            // 3. Boss Spawn Zones
            if (_showBossesLayer && _activeMap.BossZones.Count > 0)
            {
                foreach (MapBossZone bz in _activeMap.BossZones)
                {
                    Point p = toCanvas(bz.X, bz.Z);
                    if (p.X < -20 || p.X > cw + 20 || p.Y < -20 || p.Y > ch + 20) continue;

                    Ellipse ring = new Ellipse
                    {
                        Width = 22,
                        Height = 22,
                        Fill = BrushFromHex("#24FF453A"),
                        Stroke = BrushFromHex("#BBFF453A"),
                        StrokeThickness = 1.2,
                        StrokeDashArray = new DoubleCollection { 2, 2 },
                        ToolTip = string.Format("Boss Zone: {0} ({1:0}% chance){2}",
                            bz.BossName, bz.SpawnChance * 100.0,
                            string.IsNullOrEmpty(bz.ZoneName) ? "" : (" · " + bz.ZoneName))
                    };
                    Canvas.SetLeft(ring, p.X - 11);
                    Canvas.SetTop(ring, p.Y - 11);
                    _mapCanvas.Children.Add(ring);

                    Border bTag = new Border
                    {
                        Background = BrushFromHex("#D8220808"),
                        BorderBrush = BrushFromHex("#AAFF453A"),
                        BorderThickness = new Thickness(0.8),
                        CornerRadius = new CornerRadius(5),
                        Padding = new Thickness(4, 0.5, 4, 0.5),
                        IsHitTestVisible = false,
                        Child = new TextBlock
                        {
                            Text = string.Format("{0} {1:0}%", bz.BossName, bz.SpawnChance * 100.0),
                            FontSize = 8.5,
                            FontWeight = FontWeights.Bold,
                            Foreground = BrushFromHex("#FFFF6961")
                        }
                    };
                    MeasureLabel(bTag);
                    Canvas.SetLeft(bTag, Math.Max(10, Math.Min(cw - bTag.DesiredSize.Width - 10, p.X - bTag.DesiredSize.Width * 0.5)));
                    Canvas.SetTop(bTag, Math.Max(topPad + 2, Math.Min(ch - bottomPad - 16, p.Y + 11)));
                    _mapCanvas.Children.Add(bTag);
                }
            }

            // 4. PMC Spawns (nearby enemy spawns 35m-180m highlighted in Apple Orange)
            foreach (MapSpawnPoint sp in _activeMap.PmcSpawns)
            {
                Point p = toCanvas(sp.X, sp.Z);
                if (p.X < -20 || p.X > cw + 20 || p.Y < -20 || p.Y > ch + 20) continue;

                double spDist = hasPos ? Dist2D(_lastLocation.X, _lastLocation.Z, sp.X, sp.Z) : 9999.0;
                bool nearDanger = (hasPos && spDist > 35.0 && spDist <= 180.0);

                if (nearDanger)
                {
                    Ellipse dangerHalo = new Ellipse
                    {
                        Width = 15,
                        Height = 15,
                        Fill = BrushFromHex("#38FF9F0A"),
                        Stroke = AppleOrangeBrush,
                        StrokeThickness = 1.0,
                        IsHitTestVisible = false
                    };
                    Canvas.SetLeft(dangerHalo, p.X - 7.5);
                    Canvas.SetTop(dangerHalo, p.Y - 7.5);
                    _mapCanvas.Children.Add(dangerHalo);
                }

                Ellipse dot = new Ellipse
                {
                    Width = nearDanger ? 7.0 : 4.5,
                    Height = nearDanger ? 7.0 : 4.5,
                    Fill = nearDanger ? AppleOrangeBrush : BrushFromHex("#77D1D1D6"),
                    Stroke = Brushes.Black,
                    StrokeThickness = 0.8,
                    ToolTip = string.IsNullOrEmpty(sp.ZoneName) ? "PMC Spawn" : ("PMC Spawn: " + sp.ZoneName)
                };
                Canvas.SetLeft(dot, p.X - dot.Width * 0.5);
                Canvas.SetTop(dot, p.Y - dot.Height * 0.5);
                if (FloorSide(sp.X, sp.Y, sp.Z) != 0) dot.Opacity = OtherFloorOpacity;
                _mapCanvas.Children.Add(dot);
            }

            // 5. Loot, then extracts so that their names stay readable
            DrawLoot(toCanvas, cw, ch);
            DrawUnSpawns(toCanvas, cw, ch);
            DrawNames(toCanvas, cw, ch, topPad, bottomPad);
            List<MapExtractPoint> visibleExtracts = GetFilteredExtracts();
            List<MapExtractPoint> ownExtracts = new List<MapExtractPoint>(visibleExtracts); // The lines never lead to the added Scav ones
            if (HasRaidExtracts()) ownExtracts.RemoveAll(delegate(MapExtractPoint e) { return !_raidExtracts.Extracts.Contains(e); }); // Nor to one that is not yours this raid
            AddScavExtracts(visibleExtracts);
            HashSet<string> labeledNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // Names keep clear of each other where they can
            List<Rect> chips = ChipPlaces(), labels = new List<Rect>(chips);
            if (_extractFilter != "scav") foreach (MapExtractPoint t in _activeMap.Transits)
            {
                Point at = toCanvas(t.X, t.Z);
                labels.Add(new Rect(Math.Min(at.X, cw - 10 - 5.7 * t.Name.Length) - 6, at.Y - 9, 5.7 * t.Name.Length + 24, 18));
            }

            foreach (MapExtractPoint ex in visibleExtracts)
            {
                MapExtractPoint capturedEx = ex;
                Point p = toCanvas(ex.X, ex.Z);
                if (p.X < -30 || p.X > cw + 30 || p.Y < -30 || p.Y > ch + 30) continue;

                bool isSel = (_selectedExtract != null && _selectedExtract == ex);
                SolidColorBrush color = ExtractBrush(ex);

                Ellipse dot = new Ellipse
                {
                    Width = isSel ? 13 : 9,
                    Height = isSel ? 13 : 9,
                    Fill = color,
                    Stroke = isSel ? Brushes.White : Brushes.Black,
                    StrokeThickness = isSel ? 1.8 : 1.2,
                    Cursor = Cursors.Hand,
                    Opacity = HasRaidExtracts() && !_raidExtracts.Extracts.Contains(ex) && !isSel ? 0.55 : 1,
                    ToolTip = ex.Name + " (" + ex.Faction.ToUpperInvariant() + ")" + (IsHostile(ex) ? "\nHostile to you" : "") + (ex.Note.Length > 0 ? "\n" + ex.Note : "") + (isSel ? "\nClick to unselect" : "")
                };
                dot.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    if (Unselect(_selectedExtract == capturedEx)) return;
                    _selectedTask = null;
                    _selectedKey = null;
                    _selectedExtract = capturedEx;
                    _activeBottomTab = "extracts";
                    RefreshMapAndLists();
                };
                Canvas.SetLeft(dot, p.X - dot.Width * 0.5);
                Canvas.SetTop(dot, p.Y - dot.Height * 0.5);
                _mapCanvas.Children.Add(dot);
                int side = FloorSide(ex.X, ex.Y, ex.Z);
                MarkOtherFloor(dot, side, p, dot.Width * 0.5, null);

                if (labeledNames.Add(ex.Name) || isSel)
                {
                    TextBlock label = new TextBlock
                    {
                        FontSize = isSel ? 10.5 : 9,
                        FontWeight = isSel ? FontWeights.Bold : FontWeights.SemiBold,
                        Foreground = isSel ? Brushes.White : color
                    };
                    label.Inlines.Add(new System.Windows.Documents.Run((side > 0 ? "▲ " : side < 0 ? "▼ " : "") + ex.Name));
                    string needs = ExtractRules.TagFor(ex.Note);
                    bool notYours = HasRaidExtracts() && !_raidExtracts.Extracts.Contains(ex);
                    if (IsHostile(ex)) label.Inlines.Add(new System.Windows.Documents.Run("  HOSTILE") { FontWeight = FontWeights.Bold });
                    else if (!HasRaidExtracts() && IsUn(ex)) label.Inlines.Add(new System.Windows.Documents.Run("  HOSTILE?") { Foreground = AppleOrangeBrush, FontWeight = FontWeights.Bold });
                    if (notYours) label.Inlines.Add(new System.Windows.Documents.Run("  NOT YOURS") { Foreground = TextSecondaryBrush, FontWeight = FontWeights.Bold });
                    else if (ex.Faction == "scav") label.Inlines.Add(new System.Windows.Documents.Run("  SCAV") { Foreground = TextSecondaryBrush, FontWeight = FontWeights.Bold });
                    if (needs.Length > 0) label.Inlines.Add(new System.Windows.Documents.Run("  " + needs) { Foreground = AppleYellowBrush, FontWeight = FontWeights.Bold });
                    Border lblBox = new Border
                    {
                        Background = isSel ? BgLabelBrush : BrushFromHex("#D80F1217"),
                        BorderBrush = isSel ? AppleYellowBrush : BrushFromHex("#38FFFFFF"),
                        BorderThickness = new Thickness(isSel ? 1.0 : 0.6),
                        CornerRadius = new CornerRadius(5),
                        Padding = new Thickness(4.5, 1, 4.5, 1),
                        IsHitTestVisible = false,
                        Opacity = notYours && !isSel ? 0.55 : side != 0 && !isSel ? 0.7 : 1,
                        Child = label
                    };
                    MeasureLabel(lblBox);
                    double lx = Math.Max(10, Math.Min(cw - lblBox.DesiredSize.Width - 10, p.X + 7));
                    double ly = Math.Max(topPad + 2, Math.Min(ch - bottomPad - 18, p.Y - 9));
                    double wide = lblBox.DesiredSize.Width, high = lblBox.DesiredSize.Height;
                    bool free = false;
                    double left = p.X - 7 - wide, height = ly;
                    foreach (double down in new double[] { 0, 16, -16, 21, -21, 34, -34 })
                    {
                        foreach (double x in new double[] { lx, left })
                        {
                            Rect r = new Rect(x, height + down, wide, high);
                            if (free || x < 8 || r.Y < topPad + 2 || x + wide > cw - 8 || labels.Exists(delegate(Rect l) { return l.IntersectsWith(r); })) continue;
                            free = true;
                            lx = r.X;
                            ly = r.Y;
                        }
                        if (free) break;
                    }
                    // No free place: at least beside the buttons and the legend, not under them
                    foreach (Rect chip in chips)
                    {
                        if (!chip.IntersectsWith(new Rect(lx, ly, wide, high))) continue;
                        lx = chip.Left < cw / 2 ? chip.Right + 4 : Math.Max(10, chip.Left - wide - 4);
                        foreach (double down in new double[] { 0, 16, -16, 32, -32 })
                        {
                            Rect r = new Rect(lx, ly + down, wide, high);
                            if (labels.Exists(delegate(Rect l) { return l.IntersectsWith(r); })) continue;
                            ly += down;
                            break;
                        }
                    }
                    labels.Add(new Rect(lx, ly, wide, high));
                    Canvas.SetLeft(lblBox, lx);
                    Canvas.SetTop(lblBox, ly);
                    _mapCanvas.Children.Add(lblBox);
                }
            }

            // 6. Transits, switches, locked doors and cars
            DrawTransitsAndSwitches(toCanvas, visibleExtracts, cw, ch, topPad, bottomPad);
            DrawKeyLocks(toCanvas, cw, ch, topPad, bottomPad);

            // 7. Dashed Route Line to Selected Extract, Task Building or Key
            MapRoute route = _selectedTask == null && _selectedKey == null ? PlanRoute() : null;
            if (route != null) DrawRoute(route, toCanvas, cw, ch, topPad, bottomPad);
            if (route == null && hasPos && ownExtracts.Count > 0)
            {
                // Also next to the line to something you picked: green dotted line to the closest extract that needs nothing, orange to one that needs something and is closer
                Point pYou = toCanvas(_lastLocation.X, _lastLocation.Z);
                MapExtractPoint closest = ClosestExtract(ownExtracts);
                MapExtractPoint sooner = ownExtracts.Find(delegate(MapExtractPoint e) { return !IsHostile(e); });
                // Orange only when it is really closer, not when both are in the same place
                bool toSooner = sooner != null && !IsFreeExtract(sooner) && (!IsFreeExtract(closest) || ExtractDistance(sooner) < ExtractDistance(closest) - 1), toClosest = sooner != closest || IsFreeExtract(closest);
                if (sooner == _selectedExtract) toSooner = false; // It has the line of what you picked already
                if (closest == _selectedExtract) toClosest = false;
                if (toSooner) DrawDottedLine(pYou, toCanvas(sooner.X, sooner.Z), AppleOrangeBrush);
                if (toClosest) DrawDottedLine(pYou, toCanvas(closest.X, closest.Z), IsFreeExtract(closest) ? AppleGreenBrush : AppleRedBrush);
                Rect taken = toSooner ? DrawLineName(sooner, pYou, toCanvas(sooner.X, sooner.Z), AppleOrangeBrush, Rect.Empty, cw, ch, topPad, bottomPad) : Rect.Empty;
                if (toClosest) DrawLineName(closest, pYou, toCanvas(closest.X, closest.Z), IsFreeExtract(closest) ? AppleGreenBrush : AppleRedBrush, taken, cw, ch, topPad, bottomPad);
            }
            if (route == null && hasPos && (_selectedExtract != null || _selectedTask != null || _selectedKey != null))
            {
                Point pYou = toCanvas(_lastLocation.X, _lastLocation.Z);
                MapLock keyLock = _selectedKey != null ? ClosestLock(_selectedKey) : null;
                Point pDst = keyLock != null ? toCanvas(keyLock.X, keyLock.Z) : _selectedExtract != null
                    ? toCanvas(_selectedExtract.X, _selectedExtract.Z)
                    : toCanvas(_selectedTask.X, _selectedTask.Z);
                SolidColorBrush routeColor = (_selectedExtract != null || keyLock != null)
                    ? AppleYellowBrush
                    : (_selectedTask.Kind == "quest_item" ? AppleYellowBrush : ApplePurpleBrush);

                _mapCanvas.Children.Add(new Line
                {
                    X1 = pYou.X, Y1 = pYou.Y, X2 = pDst.X, Y2 = pDst.Y,
                    Stroke = BrushFromHex("#CC000000"), StrokeThickness = 4.5, IsHitTestVisible = false
                });
                _mapCanvas.Children.Add(new Line
                {
                    X1 = pYou.X, Y1 = pYou.Y, X2 = pDst.X, Y2 = pDst.Y,
                    Stroke = routeColor, StrokeThickness = 2.2,
                    StrokeDashArray = new DoubleCollection { 4, 3 }, IsHitTestVisible = false
                });
            }

            // 8. Glowing YOU Pin + Exact Projected Vision Cone
            if (hasPos)
            {
                Point pYou = toCanvas(_lastLocation.X, _lastLocation.Z);
                double yawRad = _lastLocation.WorldYawDeg * Math.PI / 180.0;
                Point pAhead = toCanvas(_lastLocation.X + Math.Sin(yawRad) * 14.0, _lastLocation.Z + Math.Cos(yawRad) * 14.0);
                double radCenter = Math.Atan2(pAhead.Y - pYou.Y, pAhead.X - pYou.X);

                double coneLen = 48.0;
                double spread = 24.0 * Math.PI / 180.0;

                Polygon cone = new Polygon
                {
                    Fill = BrushFromHex("#55FFD60A"),
                    Stroke = BrushFromHex("#CCFFD60A"),
                    StrokeThickness = 1.2,
                    IsHitTestVisible = false
                };
                cone.Points.Add(pYou);
                cone.Points.Add(new Point(pYou.X + Math.Cos(radCenter - spread) * coneLen, pYou.Y + Math.Sin(radCenter - spread) * coneLen));
                cone.Points.Add(new Point(pYou.X + Math.Cos(radCenter + spread) * coneLen, pYou.Y + Math.Sin(radCenter + spread) * coneLen));
                _mapCanvas.Children.Add(cone);

                Ellipse outerPulse = new Ellipse
                {
                    Width = 30, Height = 30,
                    Fill = BrushFromHex("#28FFD60A"),
                    Stroke = BrushFromHex("#AAFFD60A"),
                    StrokeThickness = 1.2,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(outerPulse, pYou.X - 15);
                Canvas.SetTop(outerPulse, pYou.Y - 15);
                _mapCanvas.Children.Add(outerPulse);

                Ellipse centerDot = new Ellipse
                {
                    Width = 11, Height = 11,
                    Fill = AppleYellowBrush, Stroke = Brushes.Black, StrokeThickness = 1.8,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(centerDot, pYou.X - 5.5);
                Canvas.SetTop(centerDot, pYou.Y - 5.5);
                _mapCanvas.Children.Add(centerDot);

                Border youBadge = new Border
                {
                    Background = AppleYellowBrush,
                    BorderBrush = Brushes.Black,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(5, 1, 5, 1),
                    IsHitTestVisible = false,
                    Child = new TextBlock { Text = "YOU", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Brushes.Black }
                };
                Canvas.SetLeft(youBadge, pYou.X - 15);
                Canvas.SetTop(youBadge, pYou.Y + 11);
                _mapCanvas.Children.Add(youBadge);
            }

            // 9. Loading Indicator Pill (only while map tiles/SVG are downloading for the first time)
            bool floorMissing = otherFloor && floorBmp == null;
            if ((_isLoadingActiveMapImage && mapBmp == null) || floorMissing)
            {
                Border loadingPill = new Border
                {
                    Background = BgIslandBrush,
                    BorderBrush = BorderYellowBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(14),
                    Padding = new Thickness(14, 7, 14, 7),
                    IsHitTestVisible = false,
                    Child = new TextBlock
                    {
                        Text = mapBmp == null || !floorMissing ? "Downloading " + _activeMap.Name + " map artwork (cached after first load)..."
                            : _floorFailed == floor ? "Could not download " + floor.Name + ". Click its button to try again."
                            : "Loading " + floor.Name + "...",
                        FontSize = 12,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = AppleYellowBrush
                    }
                };
                MeasureLabel(loadingPill);
                Canvas.SetLeft(loadingPill, (cw - loadingPill.DesiredSize.Width) * 0.5);
                Canvas.SetTop(loadingPill, Math.Max(topPad + 16, ch - bottomPad - loadingPill.DesiredSize.Height - 16));
                _mapCanvas.Children.Add(loadingPill);
            }
        }

        private readonly BitmapSource[] _smallMap = new BitmapSource[2]; // Of the map and of the floor over it
        private readonly BitmapImage[] _smallMapFor = new BitmapImage[2];

        // Shrinking the full 4096px image on every frame is slow, so the zoomed-out view uses a smaller copy
        private BitmapSource GetMapSource(BitmapImage full, double drawW, int which)
        {
            const double smallWidth = 1400.0;
            if (full.PixelWidth <= smallWidth || drawW > smallWidth) return full;
            if (_smallMapFor[which] != full)
            {
                double k = smallWidth / full.PixelWidth;
                BitmapSource scaled = new TransformedBitmap(full, new ScaleTransform(k, k));
                _smallMap[which] = new CachedBitmap(scaled, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                _smallMap[which].Freeze();
                _smallMapFor[which] = full;
            }
            return _smallMap[which];
        }

        private void DrawFallbackGrid(double cw, double ch)
        {
            SolidColorBrush gridBrush = BrushFromHex("#14FFFFFF");
            for (double gx = 40; gx < cw; gx += 48)
                _mapCanvas.Children.Add(new Line { X1 = gx, Y1 = 0, X2 = gx, Y2 = ch, Stroke = gridBrush, StrokeThickness = 1, IsHitTestVisible = false });
            for (double gy = 40; gy < ch; gy += 48)
                _mapCanvas.Children.Add(new Line { X1 = 0, Y1 = gy, X2 = cw, Y2 = gy, Stroke = gridBrush, StrokeThickness = 1, IsHitTestVisible = false });
        }

        private Func<double, double, Point> BuildBoundsFallbackProjector(double cw, double ch, bool hasPos)
        {
            double minE = double.MaxValue, maxE = double.MinValue;
            double minN = double.MaxValue, maxN = double.MinValue;
            foreach (MapSpawnPoint sp in _activeMap.PmcSpawns)
            {
                double ex, ny; _activeMap.WorldToNorthUp(sp.X, sp.Z, out ex, out ny);
                if (ex < minE) minE = ex; if (ex > maxE) maxE = ex;
                if (ny < minN) minN = ny; if (ny > maxN) maxN = ny;
            }
            foreach (MapExtractPoint ep in _activeMap.Extracts)
            {
                double ex, ny; _activeMap.WorldToNorthUp(ep.X, ep.Z, out ex, out ny);
                if (ex < minE) minE = ex; if (ex > maxE) maxE = ex;
                if (ny < minN) minN = ny; if (ny > maxN) maxN = ny;
            }
            if (hasPos)
            {
                double ex, ny; _activeMap.WorldToNorthUp(_lastLocation.X, _lastLocation.Z, out ex, out ny);
                if (ex < minE) minE = ex; if (ex > maxE) maxE = ex;
                if (ny < minN) minN = ny; if (ny > maxN) maxN = ny;
            }
            if (minE >= maxE || minN >= maxN) return null;

            double availW = Math.Max(40.0, cw - CanvasSideSafePad * 2.0 - 40.0);
            double availH = Math.Max(40.0, ch - CanvasTopSafePad - CanvasBottomSafePad - 20.0);
            double spanE = Math.Max(40.0, maxE - minE);
            double spanN = Math.Max(40.0, maxN - minN);
            double scale = Math.Min(availW / spanE, availH / spanN);
            double offsetX = (cw - spanE * scale) * 0.5;
            double offsetY = CanvasTopSafePad + (ch - CanvasTopSafePad - CanvasBottomSafePad - spanN * scale) * 0.5;

            return delegate(double worldX, double worldZ)
            {
                double ex, ny; _activeMap.WorldToNorthUp(worldX, worldZ, out ex, out ny);
                return new Point(offsetX + (ex - minE) * scale, offsetY + (maxN - ny) * scale);
            };
        }

        // ==================== EXPANDED SHEET LISTS (EXTRACTS / TASKS) ====================

        // One that is also a PMC extract on the map already is not drawn twice
        private void AddScavExtracts(List<MapExtractPoint> shown)
        {
            if (!_state.ScavExtractsOnMap || HasRaidExtracts()) return; // In a raid only your own extracts matter
            foreach (MapExtractPoint ex in _activeMap.Extracts)
            {
                if (ex.Faction != "scav" || shown.Contains(ex)) continue;
                if (!shown.Exists(delegate(MapExtractPoint o) { return Dist2D(o.X, o.Z, ex.X, ex.Z) < 12 && o.Name == ex.Name; })) shown.Add(ex);
            }
        }

        private List<MapExtractPoint> GetFilteredExtracts()
        {
            List<MapExtractPoint> list = new List<MapExtractPoint>();
            if (_activeMap == null) return list;

            bool raidOnly = _extractFilter == "raid" && HasRaidExtracts();
            foreach (MapExtractPoint ex in raidOnly ? _raidExtracts.Extracts : _activeMap.Extracts)
            {
                if ((_extractFilter == "pmc" || (_extractFilter == "raid" && !raidOnly)) && ex.Faction != "pmc" && ex.Faction != "shared") continue;
                if (_extractFilter == "scav" && ex.Faction != "scav" && ex.Faction != "shared") continue;
                list.Add(ex);
            }

            if (HasLivePositionOnActiveMap())
            {
                list.Sort(delegate(MapExtractPoint a, MapExtractPoint b)
                {
                    double da = Dist2D(_lastLocation.X, _lastLocation.Z, a.X, a.Z);
                    double db = Dist2D(_lastLocation.X, _lastLocation.Z, b.X, b.Z);
                    return da.CompareTo(db);
                });
            }
            return list;
        }

        private void RebuildBottomList()
        {
            if (_bottomListPanel == null) return;
            _bottomListPanel.Children.Clear();
            _listRun++;
            if (_activeMap == null) return;

            if (_activeBottomTab == "tasks")
            {
                RebuildTaskList();
            }
            else if (_activeBottomTab == "loot")
            {
                RebuildLootList();
            }
            else if (_activeBottomTab == "stash")
            {
                RebuildStashList();
            }
            else if (_activeBottomTab == "items")
            {
                RebuildItemList();
            }
            else if (_activeBottomTab == "keys")
            {
                RebuildKeyList();
            }
            else
            {
                RebuildExtractList();
            }
        }

        // ==================== QUEST PROGRESS ====================

        private bool QuestNeeded(QuestInfo q)
        {
            return Quests.StatusOf(q.Id) != "done";
        }

        private bool KeyNeeded(MapKey k)
        {
            return k.OpensForQuests.Exists(QuestNeeded) || k.HandInQuests.Exists(QuestNeeded);
        }

        // The lines that the Tasks list has with the chosen filter
        private int CountTasks()
        {
            HashSet<string> keys = new HashSet<string>();
            foreach (MapTaskSpot ts in FilterTasks(_activeMap.Tasks)) keys.Add(ts.UniqueKey);
            foreach (MapTaskSpot ts in AnyMapTasksToList()) keys.Add(ts.UniqueKey);
            foreach (TarkovMapData m in OtherMapsToList()) foreach (MapTaskSpot ts in FilterTasks(m.Tasks)) keys.Add(ts.UniqueKey);
            return keys.Count;
        }

        private List<TarkovMapData> OtherMapsToList()
        {
            return !TasksOfAllMaps ? new List<TarkovMapData>() : _maps.FindAll(delegate(TarkovMapData m) { return m != _activeMap; });
        }

        // Next to one map's quests, those for any map are listed only while you have them, or when you search for one
        private List<MapTaskSpot> AnyMapTasksToList()
        {
            return FilterTasks(_activeMap.AnyMapTasks).FindAll(delegate(MapTaskSpot t) { return TasksOfAllMaps || _taskSearchQuery.Length > 0 || Quests.StatusOf(t.QuestId) == "active"; });
        }

        private UIElement CreateQuestHeader()
        {
            DockPanel head = new DockPanel { Margin = new Thickness(8, 0, 8, 5) };
            Button reset = CreateInlineTextButton("Reset", 11, FontWeights.SemiBold);
            reset.ToolTip = "Forget this character's quest progress and the items you marked, for example after a wipe";
            reset.Click += delegate
            {
                if ((string)reset.Content == "Reset")
                {
                    reset.Content = "Click again to forget all progress";
                    reset.Foreground = AppleRedBrush;
                }
                else Quests.Reset();
            };
            DockPanel.SetDock(reset, Dock.Right);
            head.Children.Add(reset);
            _taskOptionalBtn = CreateInlineTextButton(_state.OptionalQuestSteps ? "Hide optional" : "Show optional", 11, FontWeights.SemiBold);
            _taskOptionalBtn.Margin = new Thickness(0, 0, 12, 0);
            _taskOptionalBtn.ToolTip = "Steps that a quest can be finished without. Ones you pinned are always shown.";
            _taskOptionalBtn.Click += delegate
            {
                _state.OptionalQuestSteps = !_state.OptionalQuestSteps;
                StateStore.Save(_state);
                RefreshMapAndLists();
            };
            DockPanel.SetDock(_taskOptionalBtn, Dock.Right);
            head.Children.Add(_taskOptionalBtn);
            Button undo = CreateUndoDoneButton();
            if (undo != null)
            {
                DockPanel.SetDock(undo, Dock.Right);
                head.Children.Add(undo);
            }
            head.Children.Add(new TextBlock
            {
                Text = string.Format("{0} character: {1} active, {2} finished, read from Tarkov's logs. Click + for a route or ★ to move quests to the top.", Quests.ProfileLabel, Quests.Count("active"), Quests.Count("done")),
                FontSize = 11,
                Foreground = TextMutedBrush,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            });
            return head;
        }

        private Button CreateQuestStatusButton(string questId)
        {
            string status = Quests.StatusOf(questId);
            Button b = CreateInlineTextButton(status == "done" ? "✓" : status == "active" ? "◐" : "○", 13, FontWeights.Bold);
            b.Foreground = status == "done" ? AppleGreenBrush : status == "active" ? AppleOrangeBrush : TextOffBrush;
            b.Width = 20;
            b.ToolTip = (status == "done" ? "Finished" : status == "active" ? "Active" : "Not started") +
                "\nClick to switch: not started, active, finished. Finishing a quest also finishes the ones before it.";
            string next = status == "open" ? "active" : status == "active" ? "done" : "open";
            b.Click += delegate(object s, RoutedEventArgs e)
            {
                e.Handled = true;
                Quests.SetByHand(questId, next);
            };
            return b;
        }

        // ==================== EXTRACT DETAILS ====================

        private bool IsHostile(MapExtractPoint ex)
        {
            return HasRaidExtracts() && _raidExtracts.Hostile.Contains(ex);
        }

        private SolidColorBrush ExtractBrush(MapExtractPoint ex)
        {
            if (IsHostile(ex)) return AppleRedBrush;
            if (ex.Faction == "transit") return AppleOrangeBrush;
            return ex.Faction == "pmc" ? AppleGreenBrush : (ex.Faction == "scav" ? AppleCyanBrush : AppleYellowBrush);
        }

        private static string CountText(int n, string word)
        {
            return n + " " + word + (n == 1 ? "" : "s");
        }

        // You can simply walk out there: no key, money, partner, flare, switch or fixed time
        private bool IsFreeExtract(MapExtractPoint ex)
        {
            // UN checkpoints can be hostile to you, which only the list of this raid tells
            return !IsHostile(ex) && ex.Note.Length == 0 && (HasRaidExtracts() ? _raidExtracts.Extracts.Contains(ex) : !IsUn(ex));
        }

        private double ExtractDistance(MapExtractPoint ex)
        {
            return Dist2D(_lastLocation.X, _lastLocation.Z, ex.X, ex.Z);
        }

        private static bool IsUn(MapExtractPoint ex)
        {
            return ex.Name.StartsWith("UN ", StringComparison.Ordinal);
        }

        // The list is sorted by distance. One that needs something is used only when there is no other, and a hostile one only when nothing else is left
        private MapExtractPoint ClosestExtract(List<MapExtractPoint> extracts)
        {
            return extracts.Find(IsFreeExtract) ?? extracts.Find(delegate(MapExtractPoint e) { return !IsHostile(e); }) ?? (extracts.Count > 0 ? extracts[0] : null);
        }

        // Says on the visible part of the line where it leads, so you need not zoom out to see its end
        private Rect DrawLineName(MapExtractPoint ex, Point from, Point to, Brush color, Rect taken, double cw, double ch, double topPad, double bottomPad)
        {
            double first = 0, last = 1;
            Rect view = new Rect(8, topPad + 4, Math.Max(1, cw - 16), Math.Max(1, ch - topPad - bottomPad - 8));
            foreach (double[] side in new double[][] { new double[] { from.X, to.X - from.X, view.Left, view.Right }, new double[] { from.Y, to.Y - from.Y, view.Top, view.Bottom } })
            {
                if (Math.Abs(side[1]) < 0.001)
                {
                    if (side[0] < side[2] || side[0] > side[3]) return Rect.Empty;
                    continue;
                }
                double a = (side[2] - side[0]) / side[1], b = (side[3] - side[0]) / side[1];
                first = Math.Max(first, Math.Min(a, b));
                last = Math.Min(last, Math.Max(a, b));
            }
            double length = Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y));
            if ((last - first) * length < 90) return Rect.Empty; // Too short: the name at its end is right there

            Border label = new Border
            {
                Background = BgLabelBrush,
                BorderBrush = color,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6, 1.5, 6, 1.5),
                IsHitTestVisible = false,
                Tag = "line name",
                Child = new TextBlock { Text = string.Format("{0} · {1:0}m", ex.Name, ExtractDistance(ex)), FontSize = 10, FontWeight = FontWeights.Bold, Foreground = color }
            };
            MeasureLabel(label);
            double wide = label.DesiredSize.Width, high = label.DesiredSize.Height;
            Rect place = Rect.Empty;
            foreach (double part in new double[] { 0.5, 0.7, 0.35, 0.85 })
            {
                double t = first + (last - first) * part;
                Point p = new Point(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t);
                place = new Rect(Math.Max(view.Left, Math.Min(view.Right - wide, p.X - wide / 2)), Math.Max(view.Top, Math.Min(view.Bottom - high, p.Y - high / 2)), wide, high);
                if (taken.IsEmpty || !place.IntersectsWith(taken)) break;
            }
            Canvas.SetLeft(label, place.X);
            Canvas.SetTop(label, place.Y);
            _mapCanvas.Children.Add(label);
            return place;
        }

        private void DrawDottedLine(Point from, Point to, Brush color)
        {
            foreach (bool outline in new bool[] { true, false })
            {
                double size = outline ? 6.5 : 4.0;
                _mapCanvas.Children.Add(new Line
                {
                    X1 = from.X, Y1 = from.Y, X2 = to.X, Y2 = to.Y,
                    Stroke = outline ? BrushFromHex("#CC000000") : color, StrokeThickness = size,
                    StrokeDashArray = new DoubleCollection { 0, 9.0 / size }, // Gaps are counted in line widths
                    StrokeDashCap = PenLineCap.Round, IsHitTestVisible = false
                });
            }
        }

        // With the font of the window, which a label only gets once it is on the map
        private void MeasureLabel(FrameworkElement label)
        {
            System.Windows.Documents.TextElement.SetFontFamily(label, FontFamily);
            label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        }

        // Where the floor and zoom buttons and the legend stand over the map
        private List<Rect> ChipPlaces()
        {
            List<Rect> places = new List<Rect>();
            foreach (FrameworkElement chip in new FrameworkElement[] { _floorChip, _zoomChip, _legend })
            {
                if (chip == null || chip.Visibility != Visibility.Visible || chip.ActualWidth < 1) continue;
                Point at = chip.TranslatePoint(new Point(0, 0), _mapCanvas);
                places.Add(new Rect(at.X, at.Y, chip.ActualWidth, chip.ActualHeight));
            }
            return places;
        }

        private void AddMapLabel(string text, Brush border, Point p, double cw, double ch, double topPad, double bottomPad)
        {
            Border label = new Border
            {
                Background = BgLabelBrush,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(4.5, 1, 4.5, 1),
                IsHitTestVisible = false,
                Child = new TextBlock { Text = text, FontSize = 9, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White }
            };
            MeasureLabel(label);
            Rect place = new Rect(Math.Max(10, Math.Min(cw - label.DesiredSize.Width - 10, p.X + 9)), Math.Max(topPad + 2, Math.Min(ch - bottomPad - 18, p.Y - 9)), label.DesiredSize.Width, label.DesiredSize.Height);
            // Beside the floor and zoom buttons, not under them
            foreach (Rect chip in ChipPlaces()) if (chip.Left > cw / 2 && chip.IntersectsWith(place)) place.X = Math.Max(10, chip.Left - place.Width - 4);
            Canvas.SetLeft(label, place.X);
            Canvas.SetTop(label, place.Y);
            _mapCanvas.Children.Add(label);
        }

        private void DrawTransitsAndSwitches(Func<double, double, Point> toCanvas, List<MapExtractPoint> visibleExtracts, double cw, double ch, double topPad, double bottomPad)
        {
            if (_extractFilter != "scav")
            {
                foreach (MapExtractPoint t in _activeMap.Transits)
                {
                    MapExtractPoint captured = t;
                    Point p = toCanvas(t.X, t.Z);
                    if (p.X < -30 || p.X > cw + 30 || p.Y < -30 || p.Y > ch + 30) continue;
                    bool isSel = _selectedExtract == t;
                    double r = isSel ? 8 : 6;
                    Polygon mark = new Polygon
                    {
                        Points = new PointCollection { new Point(p.X, p.Y - r), new Point(p.X + r, p.Y), new Point(p.X, p.Y + r), new Point(p.X - r, p.Y) },
                        Fill = AppleOrangeBrush,
                        Stroke = isSel ? Brushes.White : Brushes.Black,
                        StrokeThickness = 1.2,
                        Cursor = Cursors.Hand,
                        ToolTip = t.Name
                    };
                    mark.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                    {
                        e.Handled = true;
                        if (Unselect(_selectedExtract == captured)) return;
                        _selectedKey = null;
                        _selectedTask = null;
                        _selectedExtract = captured;
                        _activeBottomTab = "extracts";
                        RefreshMapAndLists();
                    };
                    _mapCanvas.Children.Add(mark);
                    AddMapLabel(t.Name, isSel ? AppleYellowBrush : AppleOrangeBrush, p, cw, ch, topPad, bottomPad);
                }
            }

            foreach (MapExtractPoint ex in visibleExtracts)
            {
                foreach (MapSwitch sw in ex.Switches)
                {
                    Point p = toCanvas(sw.X, sw.Z);
                    if (p.X < -30 || p.X > cw + 30 || p.Y < -30 || p.Y > ch + 30) continue;
                    Border mark = new Border
                    {
                        Width = 14,
                        Height = 14,
                        CornerRadius = new CornerRadius(3),
                        Background = AppleBlueBrush,
                        BorderBrush = Brushes.Black,
                        BorderThickness = new Thickness(1),
                        ToolTip = sw.Name + "\nFor " + ex.Name,
                        Child = new TextBlock { Text = "⚡", FontSize = 8, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                    };
                    Canvas.SetLeft(mark, p.X - 7);
                    Canvas.SetTop(mark, p.Y - 7);
                    _mapCanvas.Children.Add(mark);
                    MarkOtherFloor(mark, FloorSide(sw.X, sw.Y, sw.Z), p, 7, AppleBlueBrush);
                    if (_selectedExtract == ex) AddMapLabel(sw.Name, AppleBlueBrush, p, cw, ch, topPad, bottomPad);
                }
            }
        }

        // ==================== LOOT ====================

        private static SolidColorBrush LootBrush(string name)
        {
            string n = name.ToLowerInvariant();
            if (n.Contains("safe") || n.Contains("register")) return LootGoldBrush;
            if (n.Contains("weapon") || n.Contains("ammo") || n.Contains("grenade")) return AppleRedBrush;
            if (n.Contains("med")) return AppleGreenBrush;
            if (n.Contains("cache") || n.Contains("stash")) return LootLimeBrush;
            if (n.Contains("pc block") || n.Contains("technical") || n.Contains("toolbox")) return AppleBlueBrush;
            if (n.Contains("body") || n.Contains("scav")) return LootPinkBrush;
            if (n == "loose loot") return LootWhiteBrush;
            return LootTanBrush;
        }

        private void DrawLoot(Func<double, double, Point> toCanvas, double cw, double ch)
        {
            bool near = LootNearNow();
            MapFloor floor = ShownFloor();
            List<string> drawn = new List<string>();
            double r = _zoom >= 3 ? 4.5 : 3;
            foreach (MapLootGroup g in _activeMap.Loot)
            {
                if (!near && !(_showLootLayer && _state.LootTypes.Contains(g.Name))) continue;
                // One shape per kind, and per side of the floor you look at, keeps dragging smooth with more than a thousand containers
                foreach (int side in new int[] { -1, 1, 0 })
                {
                    int inView = 0;
                    StreamGeometry geo = new StreamGeometry { FillRule = FillRule.Nonzero };
                    using (StreamGeometryContext c = geo.Open())
                    {
                        foreach (LootPlace w in g.Points)
                        {
                            if (MapFloors.Side(floor, w.Floor, w.X, w.Z) != side) continue;
                            Point p = toCanvas(w.X, w.Z);
                            if (p.X < -10 || p.X > cw + 10 || p.Y < -10 || p.Y > ch + 10) continue;
                            inView++;
                            if (side != 0)
                            {
                                c.BeginFigure(new Point(p.X, p.Y - r * side * 1.1), true, true);
                                c.LineTo(new Point(p.X + r, p.Y + r * side * 0.8), true, false);
                                c.LineTo(new Point(p.X - r, p.Y + r * side * 0.8), true, false);
                                continue;
                            }
                            c.BeginFigure(new Point(p.X - r, p.Y), true, true);
                            c.ArcTo(new Point(p.X + r, p.Y), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                            c.ArcTo(new Point(p.X - r, p.Y), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                        }
                    }
                    if (inView == 0) continue;
                    if (!drawn.Contains(g.Name)) drawn.Add(g.Name);
                    geo.Freeze();
                    _mapCanvas.Children.Add(new System.Windows.Shapes.Path
                    {
                        Data = geo,
                        Fill = LootBrush(g.Name),
                        Stroke = Brushes.Black,
                        StrokeThickness = 0.8,
                        Opacity = side == 0 ? 0.9 : OtherFloorOpacity,
                        ToolTip = g.Name + (side > 0 ? " (higher floor)" : side < 0 ? " (lower floor)" : "")
                    });
                }
            }
            if (!near) drawn.Clear();
            if (string.Join("|", drawn) == string.Join("|", _lootNearDrawn)) return;
            _lootNearDrawn = drawn;
            RefreshLegend();
        }

        private bool LootNearNow()
        {
            return _state.LootNearMe && _zoom >= 1.5 && HasLivePositionOnActiveMap();
        }

        private UIElement BuildLegend()
        {
            _legendPanel = new StackPanel();
            _legend = new Border
            {
                Background = BgChipBrush,
                BorderBrush = BorderChipBrush,
                BorderThickness = new Thickness(1.0),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 4, 9, 5),
                MaxWidth = 200,
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(12, 46, 0, 0),
                Visibility = Visibility.Collapsed,
                Child = _legendPanel
            };
            _legend.SizeChanged += delegate { QueueRedraw(); }; // Names move out of its way
            return _legend;
        }

        // One row per colour, because several kinds share one
        private void RefreshLegend()
        {
            if (_legend == null) return;
            _legendPanel.Children.Clear();
            List<SolidColorBrush> colors = new List<SolidColorBrush>();
            List<string> names = new List<string>();
            if (_activeMap != null)
            {
                foreach (MapLootGroup g in _activeMap.Loot)
                {
                    if (!_lootNearDrawn.Contains(g.Name) && !(_showLootLayer && _state.LootTypes.Contains(g.Name))) continue;
                    SolidColorBrush color = LootBrush(g.Name);
                    int i = colors.IndexOf(color);
                    if (i < 0)
                    {
                        colors.Add(color);
                        names.Add(g.Name);
                    }
                    else names[i] += ", " + g.Name.ToLowerInvariant();
                }
            }
            bool un = _showUnLayer && _activeMap != null;
            _legend.Visibility = colors.Count > 0 || un ? Visibility.Visible : Visibility.Collapsed;
            if (colors.Count == 0 && !un) return;

            Button toggle = CreateInlineTextButton(_state.LootLegendHidden ? "Legend ▸" : "Legend ▾", 10, FontWeights.SemiBold);
            toggle.Foreground = TextSecondaryBrush;
            toggle.HorizontalAlignment = HorizontalAlignment.Left;
            toggle.ToolTip = _state.LootLegendHidden ? "Show what the marks mean" : "Hide the legend";
            toggle.Click += delegate
            {
                _state.LootLegendHidden = !_state.LootLegendHidden;
                StateStore.Save(_state);
                RefreshLegend();
            };
            _legendPanel.Children.Add(toggle);
            if (_state.LootLegendHidden) return;

            for (int i = 0; i < colors.Count; i++)
            {
                AddLegendRow(new Ellipse { Width = 8, Height = 8, Fill = colors[i], Margin = new Thickness(1, 3, 7, 0) }, names[i]);
            }
            if (!un) return;
            foreach (string kind in UnKinds)
            {
                if (!_activeMap.UnSpawns.Exists(delegate(MapUnSpawn s) { return s.Kind == kind; })) continue;
                AddLegendRow(CreateUnMark(kind, new List<Point> { new Point(5, 7) }, 4), UnKindName(kind));
            }
            if (_activeMap.UnSpawns.Count == 0) AddLegendRow(null, "No UN spawns known here");
        }

        private void AddLegendRow(FrameworkElement mark, string text)
        {
            DockPanel row = new DockPanel { Margin = new Thickness(0, 2, 0, 0) };
            if (mark != null)
            {
                mark.VerticalAlignment = VerticalAlignment.Top;
                if (mark is System.Windows.Shapes.Path) mark.Width = 16;
                DockPanel.SetDock(mark, Dock.Left);
                row.Children.Add(mark);
            }
            row.Children.Add(new TextBlock { Text = text, FontSize = 10, Foreground = TextPrimaryBrush, TextWrapping = TextWrapping.Wrap });
            _legendPanel.Children.Add(row);
        }

        // ==================== UN SPAWNS ====================

        private static string UnKindName(string kind)
        {
            switch (kind)
            {
                case "response": return "UN response team";
                case "sniper": return "UN sniper";
                case "security": return "UN security";
                default: return "UN soldier";
            }
        }

        // White with a blue edge, so they stand apart from loot; the shape tells the kind
        private static System.Windows.Shapes.Path CreateUnMark(string kind, List<Point> places, double r)
        {
            double[] shape;
            switch (kind)
            {
                case "response": shape = new double[] { 0, -1.2, 1.15, 0.9, -1.15, 0.9 }; break;
                case "sniper": shape = new double[] { -0.4, -1.2, 0.4, -1.2, 0.4, -0.4, 1.2, -0.4, 1.2, 0.4, 0.4, 0.4, 0.4, 1.2, -0.4, 1.2, -0.4, 0.4, -1.2, 0.4, -1.2, -0.4, -0.4, -0.4 }; break;
                case "security": shape = new double[] { -1, -1.1, 1, -1.1, 1, 0.3, 0, 1.3, -1, 0.3 }; break;
                default: shape = new double[] { -0.95, -0.95, 0.95, -0.95, 0.95, 0.95, -0.95, 0.95 }; break;
            }
            StreamGeometry geo = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (StreamGeometryContext c = geo.Open())
            {
                foreach (Point p in places)
                {
                    c.BeginFigure(new Point(p.X + shape[0] * r, p.Y + shape[1] * r), true, true);
                    for (int i = 2; i < shape.Length; i += 2) c.LineTo(new Point(p.X + shape[i] * r, p.Y + shape[i + 1] * r), true, true);
                }
            }
            geo.Freeze();
            return new System.Windows.Shapes.Path { Data = geo, Fill = Brushes.White, Stroke = UnBlueBrush, StrokeThickness = 1.6 };
        }

        private void DrawUnSpawns(Func<double, double, Point> toCanvas, double cw, double ch)
        {
            if (!_showUnLayer) return;
            double r = _zoom >= 3 ? 6 : 4.5;
            List<Point> taken = new List<Point>();
            foreach (string kind in UnKinds)
            {
                List<Point> places = new List<Point>();
                foreach (MapUnSpawn s in _activeMap.UnSpawns)
                {
                    if (s.Kind != kind) continue;
                    Point p = toCanvas(s.X, s.Z);
                    if (p.X < -10 || p.X > cw + 10 || p.Y < -10 || p.Y > ch + 10) continue;
                    // Marks that would cover each other stand side by side
                    while (taken.Exists(delegate(Point t) { return Math.Abs(t.X - p.X) < r * 2.6 && Math.Abs(t.Y - p.Y) < r * 2.6; })) p.X += r * 2.7;
                    taken.Add(p);
                    places.Add(p);
                }
                if (places.Count == 0) continue;
                System.Windows.Shapes.Path mark = CreateUnMark(kind, places, r);
                mark.ToolTip = UnKindName(kind) + " can appear around here (PvP season)" + (_activeMap.NormalizedName == "ground-zero" ? ", level 21+ only" : "");
                _mapCanvas.Children.Add(mark);
            }
        }

        private void SetLootTypes(List<string> types)
        {
            _state.LootTypes = types;
            _showLootLayer = types.Count > 0;
            StateStore.Save(_state);
            RefreshMapAndLists();
        }

        private void RebuildLootList()
        {
            if (_activeMap.Loot.Count == 0)
            {
                _bottomListPanel.Children.Add(new TextBlock { Text = "No loot data for " + _activeMap.Name + ".", FontSize = 12.5, Foreground = TextSecondaryBrush, Margin = new Thickness(8, 12, 8, 8) });
                return;
            }
            _bottomListPanel.Children.Add(new TextBlock
            {
                Text = "Click the kinds you want on the map. These are places where a container can be, not what is inside it. Most are missing in any one raid: a ground or barrel cache is there roughly 1 time in 10, a bag or box about 1 in 3 (older data from Interchange).",
                FontSize = 11,
                Foreground = TextMutedBrush,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(8, 0, 8, 5)
            });
            WrapPanel wrap = new WrapPanel { Margin = new Thickness(4, 0, 4, 4) };
            foreach (MapLootGroup g in _activeMap.Loot)
            {
                string name = g.Name;
                bool on = _state.LootTypes.Contains(name);
                StackPanel content = new StackPanel { Orientation = Orientation.Horizontal };
                content.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = on ? LootBrush(name) : TextOffBrush, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
                content.Children.Add(new TextBlock { Text = name + " (" + g.Points.Count + ")", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = on ? TextPrimaryBrush : TextMutedBrush });
                Border chip = new Border
                {
                    Background = on ? BgRowHoverBrush : Brushes.Transparent,
                    BorderBrush = on ? LootBrush(name) : BorderChipBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(8, 3, 9, 3),
                    Margin = new Thickness(3),
                    Cursor = Cursors.Hand,
                    Tag = name,
                    Child = content
                };
                chip.MouseLeftButtonUp += delegate
                {
                    List<string> types = new List<string>(_state.LootTypes);
                    if (!types.Remove(name)) types.Add(name);
                    SetLootTypes(types);
                };
                wrap.Children.Add(chip);
            }
            _bottomListPanel.Children.Add(wrap);
        }

        // ==================== KEYS ====================

        private void ToggleLootLayer()
        {
            _showLootLayer = !_showLootLayer;
            if (_showLootLayer && _state.LootTypes.Count == 0) _state.LootTypes = new OverlayState().LootTypes;
            RefreshMapAndLists();
        }

        private List<MapKey> GetFilteredKeys()
        {
            List<MapKey> list = new List<MapKey>();
            if (_activeMap == null) return list;
            foreach (MapKey k in _activeMap.Keys)
            {
                if (_keyFilter == "quest" && !KeyNeeded(k)) continue;
                if (_keySearchQuery.Length > 0 &&
                    (k.Name + " " + k.ShortName + " " + k.Description + " " + k.QuestText(delegate { return true; })).IndexOf(_keySearchQuery, StringComparison.OrdinalIgnoreCase) < 0) continue;
                list.Add(k);
            }

            bool hasPos = HasLivePositionOnActiveMap();
            list.Sort(delegate(MapKey a, MapKey b)
            {
                int c = hasPos ? LockDistance(ClosestLock(a)).CompareTo(LockDistance(ClosestLock(b))) : 0;
                return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        private double LockDistance(MapLock l)
        {
            return Dist2D(_lastLocation.X, _lastLocation.Z, l.X, l.Z);
        }

        // The first one while your position is unknown
        private MapLock ClosestLock(MapKey key)
        {
            MapLock best = key.Locks[0];
            if (!HasLivePositionOnActiveMap()) return best;
            foreach (MapLock l in key.Locks)
            {
                if (LockDistance(l) < LockDistance(best)) best = l;
            }
            return best;
        }

        private string LockDirectionText(MapLock l)
        {
            double up = l.Y - _lastLocation.Y;
            return string.Format("{0:0}m {1}{2}", LockDistance(l),
                BearingToCardinal(BearingBetween(_activeMap, _lastLocation.X, _lastLocation.Z, l.X, l.Z)),
                Math.Abs(up) < 2.5 ? "" : string.Format(" · {0:0}m {1}", Math.Abs(up), up > 0 ? "up" : "down"));
        }

        // A click on what is selected already lets go of it: back to the whole map with the lines to the closest extract
        private bool Unselect(bool isSelected)
        {
            if (!isSelected) return false;
            _selectedTask = null;
            _selectedKey = null;
            _selectedExtract = null;
            if (HasLivePositionOnActiveMap()) ShowFloorOf(_lastLocation.X, _lastLocation.Y, _lastLocation.Z);
            else _floor = null;
            ResetView();
            RefreshMapAndLists();
            return true;
        }

        private void SelectKey(MapKey key, bool zoomToLock)
        {
            if (Unselect(_selectedKey == key)) return;
            _selectedExtract = null;
            _selectedTask = null;
            _selectedKey = key;
            MapVisualMeta meta = MapImageService.GetMeta(_activeMap.NormalizedName);
            if (zoomToLock && meta != null)
            {
                MapLock l = ClosestLock(key);
                _viewMapName = _activeMap.NormalizedName;
                if (_zoom < 5) _zoom = 5;
                ShowFloorOf(l.X, l.Y, l.Z);
                meta.WorldToImageUV(l.X, l.Z, out _viewU, out _viewV);
            }
            RefreshMapAndLists();
        }

        private void DrawKeyLocks(Func<double, double, Point> toCanvas, double cw, double ch, double topPad, double bottomPad)
        {
            bool showAll = _showKeysLayer || (_isSheetExpanded && _activeBottomTab == "keys");
            List<MapKey> keys = showAll ? GetFilteredKeys() : new List<MapKey>();
            if (_selectedKey != null)
            {
                keys.Remove(_selectedKey);
                keys.Add(_selectedKey); // Last, so it is on top
            }
            foreach (MapKey key in keys)
            {
                MapKey captured = key;
                bool isSel = key == _selectedKey;
                SolidColorBrush color = KeyNeeded(key) ? ApplePurpleBrush : AppleYellowBrush;
                foreach (MapLock l in key.Locks)
                {
                    Point p = toCanvas(l.X, l.Z);
                    if (p.X < -30 || p.X > cw + 30 || p.Y < -30 || p.Y > ch + 30) continue;
                    double size = isSel ? 12 : 8;
                    Rectangle mark = new Rectangle
                    {
                        Width = size,
                        Height = size,
                        RadiusX = 2,
                        RadiusY = 2,
                        Fill = color,
                        Stroke = isSel ? Brushes.White : Brushes.Black,
                        StrokeThickness = isSel ? 1.8 : 1.2,
                        Cursor = Cursors.Hand,
                        ToolTip = key.Name + (l.IsTrunk ? " (car trunk)" : "") + (KeyNeeded(key) ? "\n" + key.QuestText(QuestNeeded) : "")
                    };
                    mark.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                    {
                        e.Handled = true;
                        _activeBottomTab = "keys";
                        SelectKey(captured, false);
                    };
                    Canvas.SetLeft(mark, p.X - size * 0.5);
                    Canvas.SetTop(mark, p.Y - size * 0.5);
                    _mapCanvas.Children.Add(mark);
                    MarkOtherFloor(mark, FloorSide(l.X, l.Y, l.Z), p, size * 0.5, color);

                    if (!isSel) continue;
                    Border label = new Border
                    {
                        Background = BgLabelBrush,
                        BorderBrush = color,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(5),
                        Padding = new Thickness(4.5, 1, 4.5, 1),
                        IsHitTestVisible = false,
                        Child = new TextBlock { Text = key.Name, FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White }
                    };
                    MeasureLabel(label);
                    Canvas.SetLeft(label, Math.Max(10, Math.Min(cw - label.DesiredSize.Width - 10, p.X + 10)));
                    Canvas.SetTop(label, Math.Max(topPad + 2, Math.Min(ch - bottomPad - 18, p.Y - 9)));
                    _mapCanvas.Children.Add(label);
                }
            }
        }

        private void RebuildKeyList()
        {
            List<MapKey> keys = GetFilteredKeys();
            if (keys.Count == 0)
            {
                _bottomListPanel.Children.Add(new TextBlock
                {
                    Text = _activeMap.Keys.Count == 0 ? "No key data for " + _activeMap.Name + "." : "No matching keys on " + _activeMap.Name + ".",
                    FontSize = 12.5,
                    Foreground = TextSecondaryBrush,
                    Margin = new Thickness(8, 12, 8, 8)
                });
                return;
            }

            bool hasPos = HasLivePositionOnActiveMap();
            foreach (MapKey key in keys)
            {
                MapKey captured = key;
                Brush restBg = key == _selectedKey ? BgRowSelectedYellowBrush : Brushes.Transparent;
                Border row = new Border
                {
                    Background = restBg,
                    BorderBrush = RowHairlineBrush,
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Padding = new Thickness(8, 6, 8, 6),
                    Cursor = Cursors.Hand
                };
                row.MouseEnter += delegate { row.Background = BgRowHoverBrush; };
                row.MouseLeave += delegate { row.Background = restBg; };
                row.MouseLeftButtonUp += delegate
                {
                    SetSheetExpanded(false);
                    SelectKey(captured, true);
                };

                StackPanel stack = new StackPanel();
                DockPanel top = new DockPanel();
                if (hasPos)
                {
                    TextBlock right = new TextBlock
                    {
                        Text = LockDirectionText(ClosestLock(key)),
                        FontSize = 12,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = TextSecondaryBrush,
                        Margin = new Thickness(12, 0, 0, 0)
                    };
                    DockPanel.SetDock(right, Dock.Right);
                    top.Children.Add(right);
                }
                TextBlock title = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = TextPrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis };
                title.Inlines.Add(key.Name);
                if (KeyNeeded(key)) title.Inlines.Add(new System.Windows.Documents.Run("  QUEST") { FontSize = 10.5, Foreground = ApplePurpleBrush });
                if (key.Locks[0].IsTrunk) title.Inlines.Add(new System.Windows.Documents.Run("  CAR TRUNK") { FontSize = 10.5, Foreground = TextMutedBrush });
                if (key.Locks.Count > 1) title.Inlines.Add(new System.Windows.Documents.Run("  " + key.Locks.Count + " LOCKS") { FontSize = 10.5, Foreground = TextMutedBrush });
                top.Children.Add(title);
                stack.Children.Add(top);
                if (key.Description.Length > 0)
                {
                    stack.Children.Add(new TextBlock { Text = key.Description, FontSize = 11.5, Foreground = TextSecondaryBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 0) });
                }
                if (key.IsQuestKey && !KeyNeeded(key))
                {
                    stack.Children.Add(new TextBlock { Text = "Quests finished", FontSize = 11.5, Foreground = TextMutedBrush, Margin = new Thickness(0, 1, 0, 0) });
                }
                if (KeyNeeded(key))
                {
                    stack.Children.Add(new TextBlock { Text = key.QuestText(QuestNeeded), FontSize = 11.5, Foreground = ApplePurpleBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 0) });
                }
                row.Child = stack;
                _bottomListPanel.Children.Add(row);
            }
        }

        private void RebuildExtractList()
        {
            bool hasPos = HasLivePositionOnActiveMap();
            List<MapExtractPoint> items = GetFilteredExtracts();
            if (_extractFilter != "scav") items.AddRange(_activeMap.Transits);
            double myBearing = hasPos ? _activeMap.WorldYawToCompassBearing(_lastLocation.WorldYawDeg) : 0;

            if (items.Count == 0)
            {
                _bottomListPanel.Children.Add(new TextBlock
                {
                    Text = "No matching extracts on " + _activeMap.Name + ".",
                    FontSize = 12.5,
                    Foreground = TextSecondaryBrush,
                    Margin = new Thickness(8, 12, 8, 8)
                });
                return;
            }

            for (int i = 0; i < items.Count; i++)
            {
                MapExtractPoint ex = items[i];
                MapExtractPoint captured = ex;
                bool isSel = (_selectedExtract == ex);
                bool isLast = (i == items.Count - 1);
                SolidColorBrush sideBrush = ExtractBrush(ex);
                SolidColorBrush restBg = isSel ? BgRowSelectedYellowBrush : Brushes.Transparent;

                Border row = new Border
                {
                    Background = restBg,
                    BorderBrush = isLast ? Brushes.Transparent : RowHairlineBrush,
                    BorderThickness = new Thickness(0, 0, 0, isLast ? 0 : 1),
                    Padding = new Thickness(0, 7, 8, 7),
                    Cursor = Cursors.Hand
                };
                SolidColorBrush capturedRestBg = restBg;
                row.MouseEnter += delegate { if (!isSel) row.Background = BgRowHoverBrush; };
                row.MouseLeave += delegate { row.Background = capturedRestBg; };
                row.MouseLeftButtonUp += delegate
                {
                    if (_selectedExtract == captured) SetSheetExpanded(false);
                    if (Unselect(_selectedExtract == captured)) return;
                    _selectedTask = null;
                    _selectedKey = null;
                    _selectedExtract = captured;
                    ShowFloorOf(captured.X, captured.Y, captured.Z);
                    SetSheetExpanded(false);
                    RefreshMapAndLists();
                };

                DockPanel rowHost = new DockPanel();

                // 2.5px Left Accent Bar when selected
                Rectangle accentBar = new Rectangle
                {
                    Width = 2.5,
                    Fill = isSel ? AppleYellowBrush : Brushes.Transparent,
                    Margin = new Thickness(0, -3, 9, -3),
                    RadiusX = 1.25,
                    RadiusY = 1.25
                };
                DockPanel.SetDock(accentBar, Dock.Left);
                rowHost.Children.Add(accentBar);

                DockPanel dock = new DockPanel();
                if (hasPos)
                {
                    double dist = Dist2D(_lastLocation.X, _lastLocation.Z, ex.X, ex.Z);
                    double brg = BearingBetween(_activeMap, _lastLocation.X, _lastLocation.Z, ex.X, ex.Z);
                    string turn = RelativeTurnText(myBearing, brg);

                    TextBlock right = new TextBlock
                    {
                        Text = string.Format("{0:0}m {1} · {2}", dist, BearingToCardinal(brg), turn),
                        FontSize = 12,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = isSel ? AppleYellowBrush : TextSecondaryBrush,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(12, 0, 0, 0)
                    };
                    DockPanel.SetDock(right, Dock.Right);
                    dock.Children.Add(right);
                }

                StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                left.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = sideBrush, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
                left.Children.Add(new TextBlock { Text = ex.Name, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = TextPrimaryBrush });
                left.Children.Add(new TextBlock { Text = "  " + ex.Faction.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = sideBrush, VerticalAlignment = VerticalAlignment.Center });
                if (IsHostile(ex)) left.Children.Add(new TextBlock { Text = "  HOSTILE TO YOU", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = AppleRedBrush, VerticalAlignment = VerticalAlignment.Center });
                StackPanel exCol = new StackPanel();
                exCol.Children.Add(left);
                if (ex.Note.Length > 0) exCol.Children.Add(new TextBlock { Text = ex.Note, FontSize = 11, Foreground = TextSecondaryBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(15, 1, 0, 0) });
                dock.Children.Add(exCol);

                rowHost.Children.Add(dock);
                row.Child = rowHost;
                _bottomListPanel.Children.Add(row);
            }
        }

        // A task with several possible places, or the BEAR and USEC version of one, is one line: an active one first, then the closest
        private List<MapTaskSpot> OnePerTask(List<MapTaskSpot> spots, Dictionary<string, int> places)
        {
            bool hasPos = HasLivePositionOnActiveMap();
            Dictionary<string, List<MapTaskSpot>> groups = new Dictionary<string, List<MapTaskSpot>>();
            List<string> order = new List<string>();
            foreach (MapTaskSpot t in spots)
            {
                if (!groups.ContainsKey(t.UniqueKey))
                {
                    groups[t.UniqueKey] = new List<MapTaskSpot>();
                    order.Add(t.UniqueKey);
                }
                groups[t.UniqueKey].Add(t);
            }
            List<MapTaskSpot> list = new List<MapTaskSpot>();
            foreach (string key in order)
            {
                MapTaskSpot best = null;
                double bestScore = 0;
                List<MapTaskSpot> apart = new List<MapTaskSpot>();
                foreach (MapTaskSpot t in groups[key])
                {
                    if (!apart.Exists(delegate(MapTaskSpot o) { return Dist2D(o.X, o.Z, t.X, t.Z) < 3; })) apart.Add(t);
                    double score = _selectedTask == t ? -2e6 : (Quests.StatusOf(t.QuestId) == "active" ? -1e6 : 0) + (hasPos ? Dist2D(_lastLocation.X, _lastLocation.Z, t.X, t.Z) : 0);
                    if (best != null && score >= bestScore) continue;
                    best = t;
                    bestScore = score;
                }
                places[key] = apart.Count;
                list.Add(best);
            }
            return list;
        }

        private void RebuildTaskList()
        {
            bool hasPos = HasLivePositionOnActiveMap();
            double myBearing = hasPos ? _activeMap.WorldYawToCompassBearing(_lastLocation.WorldYawDeg) : 0;
            Dictionary<string, int> places = new Dictionary<string, int>();
            List<MapTaskSpot> items = OnePerTask(FilterTasks(_activeMap.Tasks), places);
            _bottomListPanel.Children.Add(CreateQuestHeader());
            MapRoute route = PlanRoute();
            AddRouteList(route);

            // Sort: Pinned first, then Distance from YOU (or Quest Items / Alphabetical)
            items.Sort(delegate(MapTaskSpot a, MapTaskSpot b)
            {
                bool pa = _pinnedTasks.Contains(a.UniqueKey);
                bool pb = _pinnedTasks.Contains(b.UniqueKey);
                if (pa != pb) return pb.CompareTo(pa);
                bool aa = Quests.StatusOf(a.QuestId) == "active", ab = Quests.StatusOf(b.QuestId) == "active";
                if (aa != ab) return ab.CompareTo(aa);
                if (a.NoPlace != b.NoPlace) return a.NoPlace.CompareTo(b.NoPlace);
                if (hasPos && !a.NoPlace)
                {
                    double da = Dist2D(_lastLocation.X, _lastLocation.Z, a.X, a.Z);
                    double db = Dist2D(_lastLocation.X, _lastLocation.Z, b.X, b.Z);
                    return da.CompareTo(db);
                }
                bool qa = (a.Kind == "quest_item");
                bool qb = (b.Kind == "quest_item");
                if (qa != qb) return qb.CompareTo(qa);
                return string.Compare(a.TaskName, b.TaskName, StringComparison.OrdinalIgnoreCase);
            });

            List<MapTaskSpot> anywhere = OnePerTask(AnyMapTasksToList(), places);
            Comparison<MapTaskSpot> byName = delegate(MapTaskSpot a, MapTaskSpot b)
            {
                bool pa = _pinnedTasks.Contains(a.UniqueKey), pb = _pinnedTasks.Contains(b.UniqueKey);
                if (pa != pb) return pb.CompareTo(pa);
                bool aa = Quests.StatusOf(a.QuestId) == "active", ab = Quests.StatusOf(b.QuestId) == "active";
                return aa != ab ? ab.CompareTo(aa) : string.Compare(a.TaskName, b.TaskName, StringComparison.OrdinalIgnoreCase);
            };
            anywhere.Sort(byName);
            int here = items.Count;
            items.AddRange(anywhere);
            Dictionary<int, string> headings = new Dictionary<int, string>();
            if (anywhere.Count > 0) headings[here] = "ON ANY MAP";
            Dictionary<MapTaskSpot, TarkovMapData> mapOf = new Dictionary<MapTaskSpot, TarkovMapData>();
            HashSet<string> listed = new HashSet<string>(items.ConvertAll(delegate(MapTaskSpot t) { return t.UniqueKey; }));
            foreach (TarkovMapData m in OtherMapsToList())
            {
                // Something that can be done on several maps is listed once
                List<MapTaskSpot> there = OnePerTask(FilterTasks(m.Tasks).FindAll(delegate(MapTaskSpot t) { return !listed.Contains(t.UniqueKey); }), places);
                if (there.Count == 0) continue;
                there.Sort(byName);
                headings[items.Count] = "ON " + m.Name.ToUpperInvariant();
                foreach (MapTaskSpot t in there)
                {
                    listed.Add(t.UniqueKey);
                    mapOf[t] = m;
                    items.Add(t);
                }
            }
            List<MapTaskSpot> top = SelectedFirst(items, route);
            if ((headings.Count > 0 || top.Count > 0) && here > 0) headings[0] = "ON " + _activeMap.Name.ToUpperInvariant();
            if (top.Count > 0)
            {
                HashSet<MapTaskSpot> onTop = new HashSet<MapTaskSpot>(top);
                List<MapTaskSpot> sorted = new List<MapTaskSpot>(top);
                Dictionary<int, string> moved = new Dictionary<int, string>();
                moved[0] = "SELECTED";
                string section = null;
                for (int i = 0; i < items.Count; i++)
                {
                    string name;
                    if (headings.TryGetValue(i, out name)) section = name;
                    if (onTop.Contains(items[i])) continue;
                    if (section != null) moved[sorted.Count] = section;
                    section = null;
                    sorted.Add(items[i]);
                }
                items = sorted;
                headings = moved;
            }

            if (items.Count == 0)
            {
                _bottomListPanel.Children.Add(new TextBlock
                {
                    Text = "No matching tasks or quest items" + (TasksOfAllMaps ? "" : " on " + _activeMap.Name) + "." + (_taskSearchQuery.Length > 0 && _taskFilter != "all" ? " \"All\" also searches the ones you finished." : ""),
                    FontSize = 12.5,
                    Foreground = TextSecondaryBrush,
                    Margin = new Thickness(8, 12, 8, 8)
                });
                return;
            }

            Action<int> addRow = delegate(int i)
            {
                string heading;
                if (headings.TryGetValue(i, out heading)) AddItemHeading(heading);
                MapTaskSpot ts = items[i];
                TarkovMapData other; // Null for the open map
                mapOf.TryGetValue(ts, out other);
                MapTaskSpot captured = ts;
                bool isSel = (_selectedTask == ts);
                bool isPinned = _pinnedTasks.Contains(ts.UniqueKey);
                bool isQuestItem = (ts.Kind == "quest_item");
                bool isLast = (i == items.Count - 1);
                SolidColorBrush accent = isQuestItem ? AppleYellowBrush : (ts.Kind == "plant_mark" ? ApplePurpleBrush : AppleBlueBrush);
                SolidColorBrush restBg = isSel
                    ? (isQuestItem ? BgRowSelectedYellowBrush : BgRowSelectedPurpleBrush)
                    : Brushes.Transparent;

                Border row = new Border
                {
                    Background = restBg,
                    BorderBrush = isLast ? Brushes.Transparent : RowHairlineBrush,
                    BorderThickness = new Thickness(0, 0, 0, isLast ? 0 : 1),
                    Padding = new Thickness(0, 6.5, 8, 6.5),
                    Cursor = Cursors.Hand,
                    ToolTip = ts.NoPlace ? ts.ObjectiveText : other != null && !_inRaid ? "Click to see it on " + other.Name : null
                };
                SolidColorBrush capturedRestBg = restBg;
                row.MouseEnter += delegate { if (!isSel) row.Background = BgRowHoverBrush; };
                row.MouseLeave += delegate { row.Background = capturedRestBg; };
                row.MouseLeftButtonUp += delegate
                {
                    if (captured.NoPlace || (other != null && _inRaid))
                    {
                        ToggleTaskDetails(captured.UniqueKey);
                        return;
                    }
                    if (other != null)
                    {
                        SetSheetExpanded(false);
                        ShowMap(other, captured);
                        return;
                    }
                    if (_selectedTask == captured) SetSheetExpanded(false);
                    if (Unselect(_selectedTask == captured)) return;
                    _selectedKey = null;
                    _selectedExtract = null;
                    _selectedTask = captured;
                    ShowFloorOf(captured.X, captured.Y, captured.Z);
                    SetSheetExpanded(false);
                    RefreshMapAndLists();
                };

                DockPanel rowHost = new DockPanel();

                // 2.5px Left Accent Bar when selected (or subtle gold bar when pinned)
                Rectangle accentBar = new Rectangle
                {
                    Width = 2.5,
                    Fill = isSel ? accent : (isPinned ? BrushFromHex("#88FFD60A") : Brushes.Transparent),
                    Margin = new Thickness(0, -3, 8, -3),
                    RadiusX = 1.25,
                    RadiusY = 1.25
                };
                DockPanel.SetDock(accentBar, Dock.Left);
                rowHost.Children.Add(accentBar);

                DockPanel dock = new DockPanel();
                Button moreBtn = CreateTaskDetailsButton(ts);
                DockPanel.SetDock(moreBtn, Dock.Right);
                dock.Children.Add(moreBtn);
                if (i < top.Count || Quests.StatusOf(ts.QuestId) == "active")
                {
                    Button doneBtn = CreateQuestDoneButton(ts.QuestId, ts.TaskName);
                    DockPanel.SetDock(doneBtn, Dock.Right);
                    dock.Children.Add(doneBtn);
                }

                // Right side: distance & turn direction from YOU
                if (hasPos && !ts.NoPlace && other == null)
                {
                    double dist = Dist2D(_lastLocation.X, _lastLocation.Z, ts.X, ts.Z);
                    double brg = BearingBetween(_activeMap, _lastLocation.X, _lastLocation.Z, ts.X, ts.Z);
                    string turn = RelativeTurnText(myBearing, brg);

                    TextBlock distText = new TextBlock
                    {
                        Text = string.Format("{0:0}m {1} · {2}", dist, BearingToCardinal(brg), turn),
                        FontSize = 11.5,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = isSel ? accent : TextSecondaryBrush,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(10, 0, 0, 0)
                    };
                    DockPanel.SetDock(distText, Dock.Right);
                    dock.Children.Add(distText);
                }

                // Star pin toggle button
                Button starBtn = CreateInlineTextButton(isPinned ? "★" : "☆", 13, FontWeights.Bold);
                starBtn.Padding = new Thickness(3, 0, 6, 0);
                starBtn.Margin = new Thickness(0, 0, 4, 0);
                starBtn.VerticalAlignment = VerticalAlignment.Center;
                starBtn.Foreground = isPinned ? AppleYellowBrush : TextOffBrush;
                starBtn.ToolTip = "Keep this quest at the top of the list and its building highlighted on the map";
                starBtn.Click += delegate(object s, RoutedEventArgs e)
                {
                    e.Handled = true;
                    if (_pinnedTasks.Contains(captured.UniqueKey)) _pinnedTasks.Remove(captured.UniqueKey);
                    else _pinnedTasks.Add(captured.UniqueKey);
                    SavePinnedTasks();
                    RefreshMapAndLists();
                };
                Button statusBtn = CreateQuestStatusButton(ts.QuestId);
                Button routeBtn = CreateRouteButton(ts, route);
                if (other != null) routeBtn.Visibility = Visibility.Hidden; // A route is for one map
                DockPanel.SetDock(routeBtn, Dock.Left);
                dock.Children.Add(routeBtn);
                DockPanel.SetDock(statusBtn, Dock.Left);
                dock.Children.Add(statusBtn);
                DockPanel.SetDock(starBtn, Dock.Left);
                dock.Children.Add(starBtn);

                StackPanel textCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                StackPanel topLine = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                topLine.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = accent, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
                topLine.Children.Add(new TextBlock { Text = ts.TaskName, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = TextPrimaryBrush });
                QuestInfo info;
                _activeMap.Quests.TryGetValue(ts.QuestId, out info);
                if (info != null && !string.IsNullOrEmpty(info.Trader)) topLine.Children.Add(new TextBlock { Text = "  " + info.Trader, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = AppleGreenBrush, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Gives this quest" });

                if (!string.IsNullOrEmpty(ts.QuestItemName))
                {
                    topLine.Children.Add(new TextBlock
                    {
                        Text = "  ·  " + ts.QuestItemName,
                        FontSize = 11,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = AppleYellowBrush,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }
                else
                {
                    string kindLabel = ts.NoPlace ? (other != null ? "ANYWHERE ON " + other.Name.ToUpperInvariant() : anywhere.Contains(ts) ? "ANY MAP" : "ANYWHERE ON THIS MAP") : ts.Kind == "extract" ? "EXTRACT" : ts.Kind == "plant_mark" ? "PLANT/MARK" : (isQuestItem ? "QUEST ITEM" : "LOCATE");
                    topLine.Children.Add(new TextBlock
                    {
                        Text = "  " + kindLabel,
                        FontSize = 10,
                        Foreground = accent,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }

                string extra = places[ts.UniqueKey] > 1 ? "  " + places[ts.UniqueKey] + " POSSIBLE PLACES" : "";
                if (info != null && !string.IsNullOrEmpty(info.Side) && !(other ?? _activeMap).Tasks.Exists(delegate(MapTaskSpot o) { return o.UniqueKey == captured.UniqueKey && o.QuestId != captured.QuestId; })) extra += "  " + info.Side + " ONLY";
                if (ts.Optional) extra += "  OPTIONAL";
                if (extra.Length > 0) topLine.Children.Add(new TextBlock { Text = extra, FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = TextSecondaryBrush, VerticalAlignment = VerticalAlignment.Center, ToolTip = places[ts.UniqueKey] > 1 ? "You can do this at any of them. Distance and route use the best one." : null });
                if (Quests.StatusOf(ts.QuestId) == "active")
                {
                    topLine.Children.Add(new TextBlock { Text = "  ACTIVE", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = AppleOrangeBrush, VerticalAlignment = VerticalAlignment.Center });
                }
                Button itemsBtn = CreateQuestItemsButton(ts.QuestId, ts.UniqueKey);
                if (itemsBtn != null) topLine.Children.Add(itemsBtn);
                textCol.Children.Add(topLine);
                if (!string.IsNullOrEmpty(ts.ObjectiveText))
                {
                    textCol.Children.Add(new TextBlock
                    {
                        Text = ts.ObjectiveText,
                        FontSize = 11,
                        Foreground = TextSecondaryBrush,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        Margin = new Thickness(12, 1, 0, 0)
                    });
                }
                dock.Children.Add(textCol);

                rowHost.Children.Add(dock);
                StackPanel whole = new StackPanel();
                whole.Children.Add(rowHost);
                if (_openTasks.Contains(ts.UniqueKey)) whole.Children.Add(CreateTaskDetails(ts));
                row.Child = whole;
                _bottomListPanel.Children.Add(row);
            };
            AddRows(0, 22 + (int)(_listScroller.VerticalOffset / 25), items.Count, addRow, _listRun);
        }

        // A long list appears in parts, and typing or clicking goes first
        private void AddRows(int from, int to, int count, Action<int> addRow, int run)
        {
            for (int i = from; i < to && i < count; i++) addRow(i);
            if (to >= count) return;
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(delegate { if (run == _listRun) AddRows(to, to + 25, count, addRow, run); }));
        }

        // ==================== GEOMETRY & COMPASS HELPERS ====================

        private static double Dist2D(double x1, double z1, double x2, double z2)
        {
            double dx = x2 - x1;
            double dz = z2 - z1;
            return Math.Sqrt(dx * dx + dz * dz);
        }

        private static double BearingBetween(TarkovMapData map, double x1, double z1, double x2, double z2)
        {
            double e1, n1, e2, n2;
            map.WorldToNorthUp(x1, z1, out e1, out n1);
            map.WorldToNorthUp(x2, z2, out e2, out n2);
            double deg = Math.Atan2(e2 - e1, n2 - n1) * 180.0 / Math.PI;
            if (deg < 0) deg += 360.0;
            return deg;
        }

        private static string BearingToCardinal(double deg)
        {
            string[] dirs = new string[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            int idx = (int)Math.Round(deg / 45.0) % 8;
            return dirs[idx];
        }

        private static string RelativeTurnText(double facingDeg, double targetDeg)
        {
            double diff = ((targetDeg - facingDeg + 540.0) % 360.0) - 180.0;
            double abs = Math.Abs(diff);
            if (abs <= 25.0) return "Straight Ahead";
            if (abs >= 155.0) return "Behind You";
            return diff > 0 ? string.Format("Right {0:0}°", abs) : string.Format("Left {0:0}°", abs);
        }

        // ==================== COMPACT DYNAMIC ISLAND WIDGET BUILDERS ====================

        private static Rectangle CreateVerticalHairline(double marginX)
        {
            return new Rectangle
            {
                Width = 1,
                Height = 12,
                Fill = DividerHairlineBrush,
                Margin = new Thickness(marginX, 0, marginX, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private static readonly Dictionary<string, ControlTemplate> _buttonLooks = new Dictionary<string, ControlTemplate>();

        // One look for all buttons of a kind; the lists have hundreds of them. "text" also draws signs such as ▾
        private static ControlTemplate ButtonLook(string kind, double cornerRadius)
        {
            string key = kind + cornerRadius;
            lock (_buttonLooks)
            {
                ControlTemplate look;
                if (_buttonLooks.TryGetValue(key, out look)) return look;
                look = new ControlTemplate(typeof(Button));
                FrameworkElementFactory face = new FrameworkElementFactory(typeof(Border), "face");
                face.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
                face.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
                face.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
                face.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
                face.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
                FrameworkElementFactory content = new FrameworkElementFactory(kind == "text" ? typeof(GlyphText) : typeof(ContentPresenter));
                content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
                content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                if (kind == "text") content.SetValue(GlyphText.TextProperty, new TemplateBindingExtension(Button.ContentProperty));
                face.AppendChild(content);
                look.VisualTree = face;
                if (kind == "text")
                {
                    Trigger over = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
                    over.Setters.Add(new Setter(Border.BackgroundProperty, BgPopoverHoverBrush, "face"));
                    look.Triggers.Add(over);
                }
                look.Seal();
                _buttonLooks[key] = look;
                return look;
            }
        }

        // A filter in the drawer: a yellow pill when chosen
        private static void SetPicked(Button b, bool picked)
        {
            b.Foreground = picked ? AppleYellowBrush : TextMutedBrush;
            b.Background = picked ? BgPickedBrush : Brushes.Transparent;
        }

        private Button CreateFilterButton(string text)
        {
            Button b = CreateInlineTextButton(text, 11, FontWeights.SemiBold);
            b.Padding = new Thickness(7, 3, 7, 3);
            return b;
        }

        // A layer button: tinted in the colour its marks have on the map
        private static void SetLayer(Button b, bool on, SolidColorBrush color)
        {
            if (b == null) return;
            b.Foreground = on ? color : TextMutedBrush;
            b.Background = on ? BrushFromHex("#26" + color.Color.ToString().Substring(3)) : Brushes.Transparent;
        }

        private Button CreateFlatButton(object content, Thickness padding, double cornerRadius)
        {
            Button btn = new Button
            {
                Content = content,
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = padding,
                Cursor = Cursors.Hand,
                Focusable = false
            };

            btn.Template = ButtonLook("flat", cornerRadius);

            btn.MouseEnter += delegate { btn.Background = BgRowHoverBrush; };
            btn.MouseLeave += delegate { btn.Background = Brushes.Transparent; };
            return btn;
        }

        private Button CreateInlineTextButton(string text, double fontSize, FontWeight weight)
        {
            Button btn = new Button
            {
                Content = text,
                FontSize = fontSize,
                FontWeight = weight,
                Background = Brushes.Transparent,
                Foreground = TextSecondaryBrush,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(2, 0, 2, 0),
                Cursor = Cursors.Hand,
                Focusable = false,
                VerticalAlignment = VerticalAlignment.Center
            };

            btn.Template = ButtonLook("text", 7);
            return btn;
        }

        private Button CreateChipPillButton(string text, double fontSize)
        {
            Button btn = new Button
            {
                Content = text,
                FontSize = fontSize,
                FontWeight = FontWeights.Bold,
                Background = BgPillStandbyBrush,
                Foreground = TextSecondaryBrush,
                BorderBrush = BorderChipBrush,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6, 1.5, 6, 1.5),
                Cursor = Cursors.Hand,
                Focusable = false
            };

            btn.Template = ButtonLook("text", 8);
            return btn;
        }

        private Button CreateTabButton(string initialText, out TextBlock textBlock, out Border underline)
        {
            StackPanel stack = new StackPanel();
            textBlock = new TextBlock
            {
                Text = initialText,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = TextMutedBrush,
                Margin = new Thickness(0, 0, 0, 4)
            };
            underline = new Border
            {
                Height = 2,
                CornerRadius = new CornerRadius(1),
                Background = Brushes.Transparent
            };
            stack.Children.Add(textBlock);
            stack.Children.Add(underline);

            return CreateFlatButton(stack, new Thickness(2, 1, 2, 0), 6);
        }

        private void ApplyDarkScrollBarStyle()
        {
            string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' " +
                "       TargetType='{x:Type ScrollBar}'>" +
                "  <Setter Property='Width' Value='6'/>" +
                "  <Setter Property='MinWidth' Value='6'/>" +
                "  <Setter Property='Background' Value='Transparent'/>" +
                "  <Setter Property='Template'>" +
                "    <Setter.Value>" +
                "      <ControlTemplate TargetType='{x:Type ScrollBar}'>" +
                "        <Grid Background='Transparent'>" +
                "          <Track x:Name='PART_Track' IsDirectionReversed='True'>" +
                "            <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>" +
                "            <Track.Thumb><Thumb Margin='1,0,1,0'><Thumb.Template><ControlTemplate TargetType='{x:Type Thumb}'><Border Background='#50FFFFFF' CornerRadius='3'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
                "            <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>" +
                "          </Track>" +
                "        </Grid>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";

            Style sbStyle = (Style)System.Windows.Markup.XamlReader.Parse(xaml);
            Resources.Add(typeof(ScrollBar), sbStyle);
        }
    }
}
