using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace RagdollClack
{
    internal sealed class WardrobeView : Grid
    {
        private static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI, Segoe UI, Segoe UI Emoji");
        private readonly ControlCenterTheme _theme;
        private Brush Card { get { return _theme.EditorCard; } }
        private Brush Edge { get { return _theme.EditorEdge; } }
        private Brush Text { get { return _theme.EditorText; } }
        private Brush Muted { get { return _theme.EditorMuted; } }
        private Brush Accent { get { return _theme.Accent; } }

        private enum DragMode { None, Move, ResizeN, ResizeS, ResizeW, ResizeE, ResizeNW, ResizeNE, ResizeSW, ResizeSE }

        private sealed class WornHitTarget
        {
            public string Id;
            public int AppearanceNumber;
            public AccessoryPlacement Placement;
            public Rect LocalBounds;
        }

        private readonly GachaEngine _gacha;
        private readonly Action _refreshPet;
        private readonly Action<string, bool> _notify;
        private readonly Action _openGacha;

        // Left stage
        private readonly TextBlock _stageWornPillText;
        private readonly Border _stageWornPill;
        private readonly Canvas _stage;
        private readonly Canvas _behindBelowLayer;
        private readonly Canvas _behindArtLayer;
        private readonly Canvas _behindAboveLayer;
        private readonly Canvas _belowEquippedLayer;
        private readonly Canvas _artLayer;
        private readonly Canvas _aboveEquippedLayer;
        private readonly Canvas _overlayLayer;
        private readonly Canvas _transformBox;
        private readonly RotateTransform _boxRotate;
        private readonly Rectangle _outline;
        private readonly Rectangle[] _handles = new Rectangle[8];
        private readonly Ellipse _pawMarker;
        private readonly TextBlock _stageHint;

        // Right contextual studio panel: Browse (Bag / Layers) vs Inspector (Edit selected)
        private readonly Grid _browsePanel;
        private readonly Button _tabBagBtn;
        private readonly Button _tabLayersBtn;
        private readonly Button _removeAll;
        private readonly Grid _bagView;
        private readonly Border _layersView;
        private readonly ListBox _items;
        private readonly StackPanel _layerList;
        private bool _showLayersTab;

        // Contextual Inspector (shown ONLY when an accessory is selected)
        private readonly Grid _inspectorPanel;
        private readonly TextBlock _inspectorStatusText;
        private readonly Border _inspectorStatusPill;
        private readonly TextBlock _inspectorTitle;
        private readonly TextBlock _inspectorStretchBadge;
        private readonly ComboBox _appearancePicker;
        private readonly ComboBox _anchor;
        private readonly Slider _rotation;
        private readonly TextBox _rotationInput;
        private readonly Slider _scale;
        private readonly TextBox _scaleInput;
        private readonly Grid _inspectorLayerRow;
        private readonly TextBlock _inspectorLayerInfo;
        private readonly Button _inspectorLayerUp;
        private readonly Button _inspectorLayerDown;
        private readonly Button _save;
        private readonly Button _reset;
        private readonly Button _remove;

        private readonly Dictionary<string, Border> _equippedBadges = new Dictionary<string, Border>(StringComparer.OrdinalIgnoreCase);
        private readonly List<WornHitTarget> _wornHits = new List<WornHitTarget>();

        private int _appearanceNumber = 1;
        private GachaItem _item;
        private GachaItem _appearanceItem;
        private AccessoryPlacement _draft;
        private Canvas _visual;
        private Rect _localBounds = Rect.Empty;
        private bool _syncing;
        private bool _dragging;
        private DragMode _dragMode = DragMode.None;
        private DragMode _hoverMode = DragMode.None;
        private bool _hoverWornItem;
        private AccessoryPlacement _dragStartDraft;
        private Vector _grabOffset;
        private Vector _resizeGrabBias;

        public CatPack Cat { get; private set; }

        public WardrobeView(CatPack cat, GachaEngine gacha, Action refreshPet, Action<string, bool> notify, Action openGacha, ControlCenterTheme theme)
        {
            _theme = theme;
            _theme.AttachEditorResources(this);
            AttachSlimScrollBarStyle();
            Cat = cat;
            _gacha = gacha;
            _refreshPet = refreshPet;
            _notify = notify;
            _openGacha = openGacha;

            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.00, GridUnitType.Star) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.06, GridUnitType.Star) });

            // ==================== LEFT COLUMN: PURE CAT SHOWCASE STAGE ====================
            var previewCol = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };
            var stageHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 8), Height = 26 };
            _stageWornPillText = Label("", 11, Accent, true);
            _stageWornPill = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 2, 9, 2),
                Background = _theme.EditorSelected,
                BorderBrush = _theme.SelectedEdge,
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center,
                Child = _stageWornPillText
            };
            DockPanel.SetDock(_stageWornPill, Dock.Right);
            stageHeader.Children.Add(_stageWornPill);
            var catHeading = Label(cat.Name + " · 穿戴预览", 13, Text, true);
            catHeading.VerticalAlignment = VerticalAlignment.Center;
            stageHeader.Children.Add(catHeading);
            previewCol.Children.Add(stageHeader);

            double size = AccessoryPlacement.CanvasSize;
            _stage = new Canvas
            {
                Width = size, Height = size, ClipToBounds = true, Focusable = true,
                Background = _theme.Preview,
                ToolTip = "点击猫咪身上的饰品开始编辑；拖四边拉宽/拉高，拖四角等比缩放；点空白处退出编辑。"
            };
            AutomationProperties.SetName(_stage, "配件放置画布");
            AutomationProperties.SetHelpText(_stage, "点击饰品进入编辑，方向键微调，按 Esc 或点空白处取消选中。");
            _behindBelowLayer = new Canvas { Width = size, Height = size, IsHitTestVisible = false, RenderTransform = PetWindow.CatPreviewScale(cat) };
            _stage.Children.Add(_behindBelowLayer);
            _behindArtLayer = new Canvas { Width = size, Height = size, IsHitTestVisible = false, RenderTransform = PetWindow.CatPreviewScale(cat) };
            _stage.Children.Add(_behindArtLayer);
            _behindAboveLayer = new Canvas { Width = size, Height = size, IsHitTestVisible = false, RenderTransform = PetWindow.CatPreviewScale(cat) };
            _stage.Children.Add(_behindAboveLayer);
            _stage.Children.Add(PetWindow.BuildRestingCatPreview(cat));

            _pawMarker = new Ellipse
            {
                Width = 30, Height = 30, Stroke = Accent, StrokeThickness = 2, Fill = _theme.Solid(0xFF5A4423, 0xFFCBABEF),
                Opacity = 0.65, IsHitTestVisible = false, Visibility = Visibility.Collapsed
            };
            _stage.Children.Add(_pawMarker);

            _belowEquippedLayer = new Canvas { Width = size, Height = size, IsHitTestVisible = false, RenderTransform = PetWindow.CatPreviewScale(cat) };
            _stage.Children.Add(_belowEquippedLayer);
            _artLayer = new Canvas { Width = size, Height = size, IsHitTestVisible = false, RenderTransform = PetWindow.CatPreviewScale(cat) };
            _stage.Children.Add(_artLayer);
            _aboveEquippedLayer = new Canvas { Width = size, Height = size, IsHitTestVisible = false, RenderTransform = PetWindow.CatPreviewScale(cat) };
            _stage.Children.Add(_aboveEquippedLayer);
            _overlayLayer = new Canvas { Width = size, Height = size, IsHitTestVisible = false, RenderTransform = PetWindow.CatPreviewScale(cat) };
            _stage.Children.Add(_overlayLayer);

            _boxRotate = new RotateTransform(0);
            _transformBox = new Canvas { IsHitTestVisible = false, RenderTransform = _boxRotate, Visibility = Visibility.Collapsed };
            _overlayLayer.Children.Add(_transformBox);
            _outline = new Rectangle
            {
                Stroke = Accent, StrokeThickness = 2.2, StrokeDashArray = new DoubleCollection { 3, 3 },
                RadiusX = 6, RadiusY = 6
            };
            _transformBox.Children.Add(_outline);
            Brush handleFill = new SolidColorBrush(Colors.White);
            handleFill.Freeze();
            for (int hi = 0; hi < 8; hi++)
            {
                bool isCorner = hi < 4;
                bool isHorizEdge = (hi == 4 || hi == 5);
                var h = new Rectangle
                {
                    Width = isCorner ? 16 : (isHorizEdge ? 28 : 10),
                    Height = isCorner ? 16 : (isHorizEdge ? 10 : 28),
                    RadiusX = isCorner ? 4.5 : 5,
                    RadiusY = isCorner ? 4.5 : 5,
                    Fill = handleFill,
                    Stroke = Accent,
                    StrokeThickness = 2.4
                };
                _handles[hi] = h;
                _transformBox.Children.Add(h);
            }

            _stage.MouseLeftButtonDown += BeginDrag;
            _stage.MouseMove += MoveDrag;
            _stage.MouseLeave += (s, e) => { if (!_dragging) { _hoverMode = DragMode.None; _hoverWornItem = false; SetCursor(); } };
            _stage.MouseLeftButtonUp += (s, e) =>
            {
                if (!_dragging) return;
                EndDrag();
                e.Handled = true;
            };
            _stage.LostMouseCapture += (s, e) => { _dragging = false; _dragMode = DragMode.None; SetCursor(); };
            _stage.KeyDown += Nudge;

            previewCol.Children.Add(new Border
            {
                BorderBrush = Edge, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
                Background = Card, Padding = new Thickness(6),
                Child = new Viewbox { Stretch = Stretch.Uniform, Child = _stage }
            });

            _stageHint = Label("", 11, Muted);
            _stageHint.Margin = new Thickness(2, 7, 2, 0);
            previewCol.Children.Add(_stageHint);
            Children.Add(previewCol);

            // ==================== RIGHT COLUMN: CONTEXTUAL STUDIO PANEL ====================
            var rightHost = new Grid();
            SetColumn(rightHost, 1);
            Children.Add(rightHost);

            // ---------- 1. BROWSE PANEL (Spacious Accessory Shelf + Optional Layers Tab) ----------
            _browsePanel = new Grid();
            _browsePanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _browsePanel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var browseHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 8), Height = 26 };
            _removeAll = MakeGhostButton("全部卸下", RemoveAllAccessories);
            _removeAll.ToolTip = "一键卸下当前所有已佩戴饰品";
            DockPanel.SetDock(_removeAll, Dock.Right);
            browseHeader.Children.Add(_removeAll);

            var segWrap = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(2),
                Background = _theme.Surface(0x18FFFFFF, 0xFFF0EAF4, 0.55),
                BorderBrush = Edge,
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            var segStack = new StackPanel { Orientation = Orientation.Horizontal };
            _tabBagBtn = MakeSegmentButton("配件背包", () => SetBrowseTab(false));
            _tabLayersBtn = MakeSegmentButton("图层", () => SetBrowseTab(true));
            segStack.Children.Add(_tabBagBtn);
            segStack.Children.Add(_tabLayersBtn);
            segWrap.Child = segStack;
            browseHeader.Children.Add(segWrap);
            SetRow(browseHeader, 0);
            _browsePanel.Children.Add(browseHeader);

            // Bag view (HUGE spacious 4-column tile shelf!)
            _bagView = new Grid();
            var bagPanel = new FrameworkElementFactory(typeof(UniformGrid));
            bagPanel.SetValue(UniformGrid.ColumnsProperty, 4);
            bagPanel.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Top);
            _items = new ListBox
            {
                Height = 292,
                Padding = new Thickness(5),
                Background = _theme.Surface(0xCC171B26, 0xF5F6F1FA, 0.62),
                BorderBrush = Edge,
                BorderThickness = new Thickness(1),
                ItemsPanel = new ItemsPanelTemplate(bagPanel),
                ItemContainerStyle = ListItemStyle(),
                Template = RoundedListBoxTemplate()
            };
            AutomationProperties.SetName(_items, "已解锁配件背包");
            ScrollViewer.SetHorizontalScrollBarVisibility(_items, ScrollBarVisibility.Disabled);
            ScrollViewer.SetVerticalScrollBarVisibility(_items, ScrollBarVisibility.Auto);
            foreach (var item in _gacha.Pool)
            {
                if (!item.IsWearable || _gacha.GetCount(item.Id) <= 0) continue;
                _items.Items.Add(CreateBagTile(item));
            }
            _items.SelectionChanged += (s, e) => { if (!_syncing) SelectVisual(); };
            _bagView.Children.Add(_items);

            if (_items.Items.Count == 0)
            {
                _items.Visibility = Visibility.Collapsed;
                var emptyBox = new Border
                {
                    Height = 292,
                    CornerRadius = new CornerRadius(12),
                    Background = Card,
                    BorderBrush = Edge,
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(18)
                };
                var emptyStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                var emptyText = Label("背包里还没有可佩戴饰品\n去盲盒图鉴开启几个吧", 12, Muted);
                emptyText.TextAlignment = TextAlignment.Center;
                emptyText.Margin = new Thickness(0, 0, 0, 12);
                emptyStack.Children.Add(emptyText);
                emptyStack.Children.Add(MakeButton("打开盲盒图鉴", openGacha, true));
                emptyBox.Child = emptyStack;
                _bagView.Children.Add(emptyBox);
            }
            SetRow(_bagView, 1);
            _browsePanel.Children.Add(_bagView);

            // Layers view (ONLY visible when user switches to 图层 tab)
            var layersInner = new DockPanel { LastChildFill = true };
            var layersSubHead = Label("越靠上显示在越前面 · 点击任意行可微调", 10.5, Muted);
            layersSubHead.Margin = new Thickness(2, 0, 2, 6);
            DockPanel.SetDock(layersSubHead, Dock.Top);
            layersInner.Children.Add(layersSubHead);
            _layerList = new StackPanel();
            var layersScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = _layerList
            };
            layersInner.Children.Add(layersScroll);
            _layersView = new Border
            {
                Height = 292,
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(9, 8, 9, 8),
                Background = _theme.Surface(0xCC171B26, 0xF5F6F1FA, 0.62),
                BorderBrush = Edge,
                BorderThickness = new Thickness(1),
                Visibility = Visibility.Collapsed,
                Child = layersInner
            };
            SetRow(_layersView, 1);
            _browsePanel.Children.Add(_layersView);
            rightHost.Children.Add(_browsePanel);

            // ---------- 2. CONTEXTUAL INSPECTOR PANEL (Shown ONLY when an accessory is selected) ----------
            _inspectorPanel = new Grid { Visibility = Visibility.Collapsed };
            _inspectorPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _inspectorPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _inspectorPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var inspHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 8), Height = 26 };
            var backBtn = MakeGhostButton("← 返回配件库", ClearSelection);
            backBtn.ToolTip = "退出编辑并隐藏虚线框 (Esc)";
            DockPanel.SetDock(backBtn, Dock.Left);
            inspHeader.Children.Add(backBtn);

            _inspectorStatusText = Label("", 10.5, Accent, true);
            _inspectorStatusPill = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(8, 2, 8, 2),
                Background = _theme.EditorSelected,
                BorderBrush = _theme.SelectedEdge,
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                Child = _inspectorStatusText
            };
            DockPanel.SetDock(_inspectorStatusPill, Dock.Right);
            inspHeader.Children.Add(_inspectorStatusPill);
            SetRow(inspHeader, 0);
            _inspectorPanel.Children.Add(inspHeader);

            // Grouped settings card
            var inspStack = new StackPanel();
            var titleDock = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            _inspectorStretchBadge = Label("", 10.5, Muted);
            _inspectorStretchBadge.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(_inspectorStretchBadge, Dock.Right);
            titleDock.Children.Add(_inspectorStretchBadge);
            _inspectorTitle = Label("", 13.5, Text, true);
            _inspectorTitle.VerticalAlignment = VerticalAlignment.Center;
            titleDock.Children.Add(_inspectorTitle);
            inspStack.Children.Add(titleDock);

            var appearanceRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var appearanceLabel = Label("外观", 12, Text, true);
            appearanceLabel.VerticalAlignment = VerticalAlignment.Center;
            appearanceLabel.Width = 38;
            appearanceRow.Children.Add(appearanceLabel);
            _appearancePicker = new ComboBox { Style = ControlCenterTheme.EditorStyle("AnchorPicker"), FontFamily = UiFont, FontSize = 12, MinWidth = 110 };
            _appearancePicker.SelectionChanged += (s, e) =>
            {
                var choice = _appearancePicker.SelectedItem as ComboBoxItem;
                if (!_syncing && choice != null) { _appearanceNumber = (int)choice.Tag; SelectVisual(); }
            };
            appearanceRow.Children.Add(_appearancePicker);
            inspStack.Children.Add(appearanceRow);

            var anchorRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var anchorLabel = Label("跟随", 12, Text, true);
            anchorLabel.VerticalAlignment = VerticalAlignment.Center;
            anchorLabel.Width = 38;
            anchorRow.Children.Add(anchorLabel);
            _anchor = new ComboBox
            {
                Style = ControlCenterTheme.EditorStyle("AnchorPicker"), FontFamily = UiFont, FontSize = 12, MaxDropDownHeight = 180,
                ToolTip = "左爪、右爪按画面位置命名。选中后预览会标出对应的爪子，配件位置仍可自由调整。"
            };
            AddAnchorChoice("头部", AccessoryAnchor.Head);
            AddAnchorChoice("身体（胸前）", AccessoryAnchor.Body);
            AddAnchorChoice("身后（猫图层后）", AccessoryAnchor.BehindBody);
            AddAnchorChoice("左爪（画面左侧）", AccessoryAnchor.LeftPaw);
            AddAnchorChoice("右爪（画面右侧）", AccessoryAnchor.RightPaw);
            _anchor.SelectedValuePath = "Tag";
            AutomationProperties.SetName(_anchor, "配件的跟随部位");
            _anchor.SelectionChanged += (s, e) =>
            {
                if (!_syncing && _draft != null && _anchor.SelectedValue is AccessoryAnchor)
                    ChangeAnchor((AccessoryAnchor)_anchor.SelectedValue);
            };
            anchorRow.Children.Add(_anchor);
            inspStack.Children.Add(anchorRow);

            _rotation = AddAdjustment(inspStack, "旋转", "°", "配件旋转角度", -180, 180, 0, out _rotationInput);
            _rotation.ValueChanged += (s, e) => ChangeRotation(e.NewValue);
            _scale = AddAdjustment(inspStack, "缩放", "%", "配件缩放百分比",
                AccessoryPlacement.MinScale * 100, AccessoryPlacement.MaxScale * 100, AccessoryPlacement.DefaultScale * 100, out _scaleInput);
            _scale.ValueChanged += (s, e) => ChangeScale(e.NewValue / 100);

            // Quick inline layer adjustment row (only visible when worn & total worn > 1)
            _inspectorLayerRow = new Grid { Margin = new Thickness(0, 4, 0, 0), Visibility = Visibility.Collapsed };
            _inspectorLayerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
            _inspectorLayerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _inspectorLayerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var layerLbl = Label("图层", 12, Text, true);
            layerLbl.VerticalAlignment = VerticalAlignment.Center;
            _inspectorLayerRow.Children.Add(layerLbl);
            _inspectorLayerInfo = Label("", 11.5, Muted);
            _inspectorLayerInfo.VerticalAlignment = VerticalAlignment.Center;
            SetColumn(_inspectorLayerInfo, 1);
            _inspectorLayerRow.Children.Add(_inspectorLayerInfo);
            var quickLayerBtns = new StackPanel { Orientation = Orientation.Horizontal };
            _inspectorLayerUp = MakeMiniLayerButton("↑", "上移一层（更靠前）", true, () => { if (_item != null) MoveLayer(_item.Id, +1); });
            _inspectorLayerDown = MakeMiniLayerButton("↓", "下移一层（更靠后）", true, () => { if (_item != null) MoveLayer(_item.Id, -1); });
            _inspectorLayerUp.Margin = new Thickness(0, 0, 4, 0);
            quickLayerBtns.Children.Add(_inspectorLayerUp);
            quickLayerBtns.Children.Add(_inspectorLayerDown);
            SetColumn(quickLayerBtns, 2);
            _inspectorLayerRow.Children.Add(quickLayerBtns);
            inspStack.Children.Add(_inspectorLayerRow);

            var inspCard = new Border
            {
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 11, 12, 11),
                Background = Card,
                BorderBrush = Edge,
                BorderThickness = new Thickness(1),
                Child = inspStack
            };
            SetRow(inspCard, 1);
            _inspectorPanel.Children.Add(inspCard);

            // Action buttons footer
            var actionFooter = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            _save = MakeButton("✦ 保存并佩戴", SavePlacement, true);
            _save.Margin = new Thickness(0, 0, 0, 7);
            actionFooter.Children.Add(_save);
            var secondaryRow = new UniformGrid { Columns = 2 };
            _reset = MakeButton("恢复默认", ResetPlacement);
            _reset.ToolTip = "恢复配件的默认位置、角度、大小和跟随方式。";
            _reset.Margin = new Thickness(0, 0, 4, 0);
            _remove = MakeButton("卸下此件", RemoveAccessory);
            _remove.Margin = new Thickness(4, 0, 0, 0);
            secondaryRow.Children.Add(_reset);
            secondaryRow.Children.Add(_remove);
            actionFooter.Children.Add(secondaryRow);
            SetRow(actionFooter, 2);
            _inspectorPanel.Children.Add(actionFooter);

            rightHost.Children.Add(_inspectorPanel);

            // Esc exits edit mode cleanly back to pure preview
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape && _item != null)
                {
                    ClearSelection();
                    e.Handled = true;
                }
            };

            // Start in pure unobstructed preview mode (nothing selected!)
            ClearSelection();
        }

        public void ClearSelection()
        {
            EndDrag();
            _syncing = true;
            _items.SelectedItem = null;
            _syncing = false;
            _item = null;
            _appearanceItem = null;
            _visual = null;
            _draft = null;
            _localBounds = Rect.Empty;
            _artLayer.Children.Clear();
            _behindArtLayer.Children.Clear();
            _transformBox.Visibility = Visibility.Collapsed;
            _pawMarker.Visibility = Visibility.Collapsed;
            _hoverMode = DragMode.None;
            RefreshOtherEquippedVisuals();
            UpdateControls();
        }

        internal void ShowLayersTabForScreenshot()
        {
            ClearSelection();
            SetBrowseTab(true);
        }

        private void SetBrowseTab(bool showLayers)
        {
            _showLayersTab = showLayers;
            _bagView.Visibility = showLayers ? Visibility.Collapsed : Visibility.Visible;
            _layersView.Visibility = showLayers ? Visibility.Visible : Visibility.Collapsed;
            UpdateTabButtonVisuals();
        }

        private void UpdateTabButtonVisuals()
        {
            ApplySegmentStyle(_tabBagBtn, !_showLayersTab);
            ApplySegmentStyle(_tabLayersBtn, _showLayersTab);
        }

        private void ApplySegmentStyle(Button btn, bool active)
        {
            btn.Background = active ? _theme.EditorSelected : Brushes.Transparent;
            btn.BorderBrush = active ? _theme.SelectedEdge : Brushes.Transparent;
            btn.Foreground = active ? Accent : Muted;
            btn.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
        }

        public void SelectAccessory(string itemId, int? appearanceNumber = null)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            foreach (ListBoxItem row in _items.Items)
            {
                if (!string.Equals(((GachaItem)row.Tag).Id, itemId, StringComparison.OrdinalIgnoreCase)) continue;
                bool sameRow = (_items.SelectedItem == row);
                _items.SelectedItem = row;
                _items.ScrollIntoView(row);
                if (appearanceNumber.HasValue)
                {
                    int targetNum = appearanceNumber.Value;
                    foreach (ComboBoxItem ci in _appearancePicker.Items)
                    {
                        if (ci.Tag is int && (int)ci.Tag == targetNum)
                        {
                            _syncing = true;
                            _appearancePicker.SelectedItem = ci;
                            _appearanceNumber = targetNum;
                            _syncing = false;
                            SelectVisual();
                            break;
                        }
                    }
                }
                else if (sameRow)
                {
                    SelectVisual();
                }
                break;
            }
        }

        private void SelectVisual()
        {
            EndDrag();
            var row = _items.SelectedItem as ListBoxItem;
            _item = row == null ? null : (GachaItem)row.Tag;
            _artLayer.Children.Clear();
            _behindArtLayer.Children.Clear();
            _localBounds = Rect.Empty;
            if (_item != null && _appearanceItem != _item)
            {
                _appearanceItem = _item;
                int wornApp = _gacha.GetEquippedAppearance(_item.Id, Cat.Id);
                _appearanceNumber = wornApp > 0 ? wornApp : 1;
                _syncing = true;
                _appearancePicker.Items.Clear();
                foreach (int appearance in _item.Variants == null ? new int[] { 1 } : _item.Variants.Numbers)
                {
                    int count = _gacha.GetAppearanceCount(_item.Id, appearance);
                    if (count <= 0) continue;
                    string label = appearance == 1
                        ? string.Format("#{0}（原版）  ×{1}", appearance, count)
                        : string.Format("#{0}  ×{1}", appearance, count);
                    var choice = new ComboBoxItem { Content = label, Tag = appearance };
                    _appearancePicker.Items.Add(choice);
                    if (appearance == _appearanceNumber) _appearancePicker.SelectedItem = choice;
                }
                if (_appearancePicker.SelectedIndex < 0 && _appearancePicker.Items.Count > 0)
                { _appearancePicker.SelectedIndex = 0; _appearanceNumber = (int)((ComboBoxItem)_appearancePicker.SelectedItem).Tag; }
                _appearancePicker.IsEnabled = _appearancePicker.Items.Count > 0;
                _syncing = false;
            }
            else if (_item == null)
            {
                _appearanceItem = null;
                _appearancePicker.Items.Clear();
                _appearancePicker.IsEnabled = false;
                _appearanceNumber = 1;
            }

            RefreshOtherEquippedVisuals();
            _visual = AccessoryArt.CreateVisual(_item, Cat, _appearanceNumber);
            _draft = null;
            if (_visual != null)
            {
                var initialPlacement = _gacha.GetAccessoryPlacement(Cat.Id, _item.Id) ?? AccessoryArt.DefaultPlacement(_item, Cat);
                PlaceActiveVisualInLayer(initialPlacement.Anchor);
                ApplyDraft(initialPlacement, true);
                var visual = _visual;
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)(() =>
                {
                    if (visual != _visual) return;
                    _localBounds = VisualTreeHelper.GetDescendantBounds(visual);
                    ApplyDraft(_draft);
                }));
            }
            else
            {
                _transformBox.Visibility = Visibility.Collapsed;
            }
            UpdateControls();
        }

        private Rect BaseUnscaledBounds()
        {
            var b = _localBounds;
            if (b.IsEmpty || b.Width < 4 || b.Height < 4) b = new Rect(-24, -24, 48, 48);
            return b;
        }

        private static Rect ScaledBoxFor(Rect baseBounds, AccessoryPlacement p)
        {
            double left = baseBounds.Left * p.ScaleX - 8;
            double right = baseBounds.Right * p.ScaleX + 8;
            double top = baseBounds.Top * p.ScaleY - 8;
            double bottom = baseBounds.Bottom * p.ScaleY + 8;
            if (right - left < 32) { double mid = (left + right) * 0.5; left = mid - 16; right = mid + 16; }
            if (bottom - top < 32) { double mid = (top + bottom) * 0.5; top = mid - 16; bottom = mid + 16; }
            return new Rect(left, top, right - left, bottom - top);
        }

        private Rect ScaledLocalBox(AccessoryPlacement p)
        {
            return ScaledBoxFor(BaseUnscaledBounds(), p);
        }

        private static Point ToLocalFrame(Point stagePoint, double cx, double cy, double angleDeg)
        {
            double dx = stagePoint.X - cx;
            double dy = stagePoint.Y - cy;
            double rad = -angleDeg * Math.PI / 180.0;
            double c = Math.Cos(rad), s = Math.Sin(rad);
            return new Point(dx * c - dy * s, dx * s + dy * c);
        }

        private static Vector FromLocalOffset(double lx, double ly, double angleDeg)
        {
            double rad = angleDeg * Math.PI / 180.0;
            double c = Math.Cos(rad), s = Math.Sin(rad);
            return new Vector(lx * c - ly * s, lx * s + ly * c);
        }

        private DragMode HitTestHandle(Point stagePoint)
        {
            if (_draft == null || _visual == null) return DragMode.None;
            Point m = ToLocalFrame(stagePoint, _draft.X, _draft.Y, _draft.Angle);
            Rect box = ScaledLocalBox(_draft);
            const double cornerR = 18.0;
            const double edgeR = 13.0;

            if (Math.Abs(m.X - box.Left) <= cornerR && Math.Abs(m.Y - box.Top) <= cornerR) return DragMode.ResizeNW;
            if (Math.Abs(m.X - box.Right) <= cornerR && Math.Abs(m.Y - box.Top) <= cornerR) return DragMode.ResizeNE;
            if (Math.Abs(m.X - box.Left) <= cornerR && Math.Abs(m.Y - box.Bottom) <= cornerR) return DragMode.ResizeSW;
            if (Math.Abs(m.X - box.Right) <= cornerR && Math.Abs(m.Y - box.Bottom) <= cornerR) return DragMode.ResizeSE;

            if (m.X >= box.Left - edgeR && m.X <= box.Right + edgeR && Math.Abs(m.Y - box.Top) <= edgeR) return DragMode.ResizeN;
            if (m.X >= box.Left - edgeR && m.X <= box.Right + edgeR && Math.Abs(m.Y - box.Bottom) <= edgeR) return DragMode.ResizeS;
            if (m.Y >= box.Top - edgeR && m.Y <= box.Bottom + edgeR && Math.Abs(m.X - box.Left) <= edgeR) return DragMode.ResizeW;
            if (m.Y >= box.Top - edgeR && m.Y <= box.Bottom + edgeR && Math.Abs(m.X - box.Right) <= edgeR) return DragMode.ResizeE;

            if (box.Contains(m)) return DragMode.Move;
            return DragMode.None;
        }

        private WornHitTarget HitTestWornAccessory(Point stagePoint)
        {
            for (int i = _wornHits.Count - 1; i >= 0; i--)
            {
                var t = _wornHits[i];
                Point m = ToLocalFrame(stagePoint, t.Placement.X, t.Placement.Y, t.Placement.Angle);
                Rect box = ScaledBoxFor(t.LocalBounds, t.Placement);
                if (box.Contains(m)) return t;
            }
            return null;
        }

        private static Cursor CursorForMode(DragMode mode, double angleDeg)
        {
            if (mode == DragMode.Move) return Cursors.SizeAll;
            if (mode == DragMode.None) return Cursors.Arrow;
            double baseDeg = 0;
            switch (mode)
            {
                case DragMode.ResizeE:
                case DragMode.ResizeW: baseDeg = 0; break;
                case DragMode.ResizeSE:
                case DragMode.ResizeNW: baseDeg = 45; break;
                case DragMode.ResizeS:
                case DragMode.ResizeN: baseDeg = 90; break;
                case DragMode.ResizeSW:
                case DragMode.ResizeNE: baseDeg = 135; break;
            }
            double deg = ((baseDeg + angleDeg) % 180.0 + 180.0) % 180.0;
            if (deg < 22.5 || deg >= 157.5) return Cursors.SizeWE;
            if (deg < 67.5) return Cursors.SizeNWSE;
            if (deg < 112.5) return Cursors.SizeNS;
            return Cursors.SizeNESW;
        }

        private void PlaceHandle(int index, double cx, double cy)
        {
            var h = _handles[index];
            Canvas.SetLeft(h, cx - h.Width * 0.5);
            Canvas.SetTop(h, cy - h.Height * 0.5);
        }

        private void PlaceActiveVisualInLayer(AccessoryAnchor anchor)
        {
            if (_visual == null) return;
            var target = (anchor == AccessoryAnchor.BehindBody) ? _behindArtLayer : _artLayer;
            var other = (anchor == AccessoryAnchor.BehindBody) ? _artLayer : _behindArtLayer;
            if (other.Children.Contains(_visual)) other.Children.Remove(_visual);
            if (!target.Children.Contains(_visual)) target.Children.Add(_visual);
        }

        private void ApplyDraft(AccessoryPlacement placement, bool refreshInput = false)
        {
            _draft = placement;
            PlaceActiveVisualInLayer(placement.Anchor);
            AccessoryArt.PositionVisual(_visual, placement);

            Rect box = ScaledLocalBox(placement);
            Canvas.SetLeft(_transformBox, placement.X);
            Canvas.SetTop(_transformBox, placement.Y);
            _boxRotate.Angle = placement.Angle;
            Canvas.SetLeft(_outline, box.Left);
            Canvas.SetTop(_outline, box.Top);
            _outline.Width = box.Width;
            _outline.Height = box.Height;

            double midX = box.Left + box.Width * 0.5;
            double midY = box.Top + box.Height * 0.5;
            PlaceHandle(0, box.Left, box.Top);
            PlaceHandle(1, box.Right, box.Top);
            PlaceHandle(2, box.Left, box.Bottom);
            PlaceHandle(3, box.Right, box.Bottom);
            PlaceHandle(4, midX, box.Top);
            PlaceHandle(5, midX, box.Bottom);
            PlaceHandle(6, box.Left, midY);
            PlaceHandle(7, box.Right, midY);
            _transformBox.Visibility = Visibility.Visible;

            _syncing = true;
            _anchor.SelectedValue = placement.Anchor;
            _rotation.Value = placement.Angle;
            _scale.Value = placement.Scale * 100;
            if (refreshInput || !_rotationInput.IsKeyboardFocused) WriteAdjustment(_rotationInput, _rotation.Value);
            if (refreshInput || !_scaleInput.IsKeyboardFocused) WriteAdjustment(_scaleInput, _scale.Value);
            _syncing = false;
            UpdateInspectorHeader();
            UpdatePawMarker();
        }

        private void BeginDrag(object sender, MouseButtonEventArgs e)
        {
            _stage.Focus();
            var p = e.GetPosition(_artLayer);

            if (_visual != null && _draft != null)
            {
                DragMode hit = HitTestHandle(p);
                if (hit != DragMode.None)
                {
                    _dragStartDraft = _draft;
                    if (hit == DragMode.Move)
                    {
                        _dragMode = DragMode.Move;
                        _grabOffset = p - new Point(_draft.X, _draft.Y);
                        _dragging = _stage.CaptureMouse();
                    }
                    else
                    {
                        _dragMode = hit;
                        Point m0 = ToLocalFrame(p, _draft.X, _draft.Y, _draft.Angle);
                        var b = BaseUnscaledBounds();
                        double L0 = b.Left * _draft.ScaleX, R0 = b.Right * _draft.ScaleX;
                        double T0 = b.Top * _draft.ScaleY, B0 = b.Bottom * _draft.ScaleY;
                        double bx = 0, by = 0;
                        if (hit == DragMode.ResizeE || hit == DragMode.ResizeNE || hit == DragMode.ResizeSE) bx = m0.X - R0;
                        else if (hit == DragMode.ResizeW || hit == DragMode.ResizeNW || hit == DragMode.ResizeSW) bx = m0.X - L0;
                        if (hit == DragMode.ResizeS || hit == DragMode.ResizeSE || hit == DragMode.ResizeSW) by = m0.Y - B0;
                        else if (hit == DragMode.ResizeN || hit == DragMode.ResizeNE || hit == DragMode.ResizeNW) by = m0.Y - T0;
                        _resizeGrabBias = new Vector(bx, by);
                        _dragging = _stage.CaptureMouse();
                    }
                    SetCursor();
                    e.Handled = true;
                    return;
                }
            }

            // Clicked outside current selection (or nothing selected): pick worn accessory under cursor, or deselect!
            var wornHit = HitTestWornAccessory(p);
            if (wornHit != null)
            {
                SelectAccessory(wornHit.Id, wornHit.AppearanceNumber);
                if (_draft != null)
                {
                    _dragStartDraft = _draft;
                    _dragMode = DragMode.Move;
                    _grabOffset = p - new Point(_draft.X, _draft.Y);
                    _dragging = _stage.CaptureMouse();
                    SetCursor();
                }
                e.Handled = true;
                return;
            }

            // Clicked empty canvas space -> cleanly cancel selection so preview is unobstructed!
            if (_item != null)
            {
                ClearSelection();
                e.Handled = true;
            }
        }

        private void MoveDrag(object sender, MouseEventArgs e)
        {
            var p = e.GetPosition(_artLayer);
            if (!_dragging)
            {
                DragMode nextHover = (_visual != null && _draft != null) ? HitTestHandle(p) : DragMode.None;
                bool nextWorn = (nextHover == DragMode.None) && (HitTestWornAccessory(p) != null);
                if (nextHover != _hoverMode || nextWorn != _hoverWornItem)
                {
                    _hoverMode = nextHover;
                    _hoverWornItem = nextWorn;
                    SetCursor();
                }
                return;
            }
            if (_visual == null || _draft == null) { EndDrag(); return; }
            if (e.LeftButton != MouseButtonState.Pressed) { EndDrag(); return; }
            if (_dragMode == DragMode.Move) MoveTo(p - _grabOffset);
            else ResizeTo(p);
            e.Handled = true;
        }

        private void ResizeTo(Point stagePoint)
        {
            var s0 = _dragStartDraft;
            if (s0 == null) return;
            var b = BaseUnscaledBounds();
            double bw = Math.Max(8.0, b.Width);
            double bh = Math.Max(8.0, b.Height);
            double L0 = b.Left * s0.ScaleX, R0 = b.Right * s0.ScaleX;
            double T0 = b.Top * s0.ScaleY, B0 = b.Bottom * s0.ScaleY;
            Point m = ToLocalFrame(stagePoint, s0.X, s0.Y, s0.Angle) - _resizeGrabBias;

            double newSx = s0.ScaleX;
            double newSy = s0.ScaleY;
            double dLocalX = 0;
            double dLocalY = 0;

            switch (_dragMode)
            {
                case DragMode.ResizeE:
                    newSx = ClampScale((m.X - L0) / bw);
                    dLocalX = L0 - b.Left * newSx;
                    break;
                case DragMode.ResizeW:
                    newSx = ClampScale((R0 - m.X) / bw);
                    dLocalX = R0 - b.Right * newSx;
                    break;
                case DragMode.ResizeS:
                    newSy = ClampScale((m.Y - T0) / bh);
                    dLocalY = T0 - b.Top * newSy;
                    break;
                case DragMode.ResizeN:
                    newSy = ClampScale((B0 - m.Y) / bh);
                    dLocalY = B0 - b.Bottom * newSy;
                    break;
                case DragMode.ResizeSE:
                case DragMode.ResizeSW:
                case DragMode.ResizeNE:
                case DragMode.ResizeNW:
                {
                    bool east = (_dragMode == DragMode.ResizeSE || _dragMode == DragMode.ResizeNE);
                    bool south = (_dragMode == DragMode.ResizeSE || _dragMode == DragMode.ResizeSW);
                    double origW = Math.Max(8.0, R0 - L0);
                    double origH = Math.Max(8.0, B0 - T0);
                    double vx = east ? (m.X - L0) : (R0 - m.X);
                    double vy = south ? (m.Y - T0) : (B0 - m.Y);
                    double k = (vx * origW + vy * origH) / (origW * origW + origH * origH);
                    double minK = Math.Max(AccessoryPlacement.MinScale / s0.ScaleX, AccessoryPlacement.MinScale / s0.ScaleY);
                    double maxK = Math.Min(AccessoryPlacement.MaxScale / s0.ScaleX, AccessoryPlacement.MaxScale / s0.ScaleY);
                    k = Math.Max(minK, Math.Min(maxK, k));
                    newSx = ClampScale(s0.ScaleX * k);
                    newSy = ClampScale(s0.ScaleY * k);
                    dLocalX = east ? (L0 - b.Left * newSx) : (R0 - b.Right * newSx);
                    dLocalY = south ? (T0 - b.Top * newSy) : (B0 - b.Bottom * newSy);
                    break;
                }
            }

            Vector worldDelta = FromLocalOffset(dLocalX, dLocalY, s0.Angle);
            ApplyDraft(new AccessoryPlacement(s0.X + worldDelta.X, s0.Y + worldDelta.Y, s0.Anchor, s0.Angle, (newSx + newSy) * 0.5, newSx, newSy));
        }

        private static double ClampScale(double s)
        {
            if (double.IsNaN(s) || double.IsInfinity(s)) return AccessoryPlacement.DefaultScale;
            return Math.Max(AccessoryPlacement.MinScale, Math.Min(AccessoryPlacement.MaxScale, s));
        }

        private void EndDrag()
        {
            if (_dragging && _stage.IsMouseCaptured) _stage.ReleaseMouseCapture();
            _dragging = false;
            _dragMode = DragMode.None;
            SetCursor();
        }

        private void SetCursor()
        {
            if (_visual != null && _draft != null)
            {
                DragMode active = _dragging ? _dragMode : _hoverMode;
                if (active != DragMode.None) { _stage.Cursor = CursorForMode(active, _draft.Angle); return; }
            }
            _stage.Cursor = _hoverWornItem ? Cursors.Hand : Cursors.Arrow;
        }

        private void MoveTo(Point local)
        {
            var tf = _artLayer.RenderTransform;
            var inverse = tf.Inverse;
            if (inverse != null)
            {
                Point p = tf.Transform(local);
                double max = AccessoryPlacement.CanvasSize - 8;
                local = inverse.Transform(new Point(Math.Max(8, Math.Min(max, p.X)), Math.Max(8, Math.Min(max, p.Y))));
            }
            ApplyDraft(new AccessoryPlacement(local.X, local.Y, _draft.Anchor, _draft.Angle, _draft.Scale, _draft.ScaleX, _draft.ScaleY));
        }

        private void Nudge(object sender, KeyEventArgs e)
        {
            if (_draft == null) return;
            double step = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 12 : 2;
            var next = new Point(_draft.X, _draft.Y);
            switch (e.Key)
            {
                case Key.Left: next.X -= step; break;
                case Key.Right: next.X += step; break;
                case Key.Up: next.Y -= step; break;
                case Key.Down: next.Y += step; break;
                default: return;
            }
            MoveTo(next);
            e.Handled = true;
        }

        private void ChangeAnchor(AccessoryAnchor anchor)
        {
            if (!_syncing && _draft != null) ApplyDraft(new AccessoryPlacement(_draft.X, _draft.Y, anchor, _draft.Angle, _draft.Scale, _draft.ScaleX, _draft.ScaleY));
        }

        private void ChangeRotation(double angle)
        {
            if (!_syncing && _draft != null) ApplyDraft(new AccessoryPlacement(_draft.X, _draft.Y, _draft.Anchor, angle, _draft.Scale, _draft.ScaleX, _draft.ScaleY));
        }

        private void ChangeScale(double scale)
        {
            if (_syncing || _draft == null) return;
            if (Math.Abs(_draft.ScaleX - _draft.ScaleY) < 0.005)
            {
                ApplyDraft(new AccessoryPlacement(_draft.X, _draft.Y, _draft.Anchor, _draft.Angle, scale, scale, scale));
                return;
            }
            double oldAvg = Math.Max(0.01, (_draft.ScaleX + _draft.ScaleY) * 0.5);
            double ratio = scale / oldAvg;
            double minK = Math.Max(AccessoryPlacement.MinScale / _draft.ScaleX, AccessoryPlacement.MinScale / _draft.ScaleY);
            double maxK = Math.Min(AccessoryPlacement.MaxScale / _draft.ScaleX, AccessoryPlacement.MaxScale / _draft.ScaleY);
            ratio = Math.Max(minK, Math.Min(maxK, ratio));
            double sx = ClampScale(_draft.ScaleX * ratio);
            double sy = ClampScale(_draft.ScaleY * ratio);
            ApplyDraft(new AccessoryPlacement(_draft.X, _draft.Y, _draft.Anchor, _draft.Angle, (sx + sy) * 0.5, sx, sy));
        }

        private void ResetPlacement()
        {
            if (_visual != null) ApplyDraft(AccessoryArt.DefaultPlacement(_item, Cat), true);
        }

        private void RefreshOtherEquippedVisuals()
        {
            _behindBelowLayer.Children.Clear();
            _behindAboveLayer.Children.Clear();
            _belowEquippedLayer.Children.Clear();
            _aboveEquippedLayer.Children.Clear();
            _wornHits.Clear();

            var worn = _gacha.GetEquippedEntries(Cat.Id);
            int selectedIdx = -1;
            if (_item != null)
            {
                for (int i = 0; i < worn.Count; i++)
                {
                    if (string.Equals(worn[i].Id, _item.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        selectedIdx = i;
                        break;
                    }
                }
            }

            for (int i = 0; i < worn.Count; i++)
            {
                var entry = worn[i];
                if (i == selectedIdx) continue;
                GachaItem otherItem;
                if (!_gacha.ById.TryGetValue(entry.Id, out otherItem)) continue;
                var otherVisual = AccessoryArt.CreateVisual(otherItem, Cat, entry.AppearanceNumber);
                if (otherVisual == null) continue;
                var placement = _gacha.GetAccessoryPlacement(Cat.Id, otherItem.Id) ?? AccessoryArt.DefaultPlacement(otherItem, Cat);
                AccessoryArt.PositionVisual(otherVisual, placement);
                bool above = (selectedIdx >= 0 && i > selectedIdx);
                var targetLayer = (placement.Anchor == AccessoryAnchor.BehindBody)
                    ? (above ? _behindAboveLayer : _behindBelowLayer)
                    : (above ? _aboveEquippedLayer : _belowEquippedLayer);
                targetLayer.Children.Add(otherVisual);

                var hitTarget = new WornHitTarget
                {
                    Id = entry.Id,
                    AppearanceNumber = entry.AppearanceNumber,
                    Placement = placement,
                    LocalBounds = new Rect(-26, -26, 52, 52)
                };
                _wornHits.Add(hitTarget);
                var capturedVisual = otherVisual;
                var capturedTarget = hitTarget;
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)(() =>
                {
                    var b = VisualTreeHelper.GetDescendantBounds(capturedVisual);
                    if (!b.IsEmpty && b.Width >= 4 && b.Height >= 4) capturedTarget.LocalBounds = b;
                }));
            }
        }

        private void MoveLayer(string itemId, int delta)
        {
            if (!_gacha.MoveEquippedLayer(itemId, delta, Cat.Id)) return;
            _refreshPet();
            RefreshOtherEquippedVisuals();
            UpdateControls();
        }

        private void UnequipFromLayer(string itemId)
        {
            if (!_gacha.UnequipAccessory(itemId, Cat.Id)) { _notify("卸下失败，请检查存档文件是否可写。", false); return; }
            _refreshPet();
            RefreshOtherEquippedVisuals();
            UpdateControls();
        }

        private void RebuildLayerList(List<EquippedAccessoryEntry> worn)
        {
            _layerList.Children.Clear();
            if (worn.Count == 0)
            {
                var emptyStack = new StackPanel { Margin = new Thickness(0, 56, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
                var empty = Label("当前未佩戴任何饰品", 12, Muted);
                empty.TextAlignment = TextAlignment.Center;
                empty.Margin = new Thickness(0, 0, 0, 10);
                emptyStack.Children.Add(empty);
                emptyStack.Children.Add(MakeButton("去配件背包挑一件", () => SetBrowseTab(false), true));
                _layerList.Children.Add(emptyStack);
                return;
            }

            for (int i = worn.Count - 1; i >= 0; i--)
            {
                var entry = worn[i];
                GachaItem wi;
                if (!_gacha.ById.TryGetValue(entry.Id, out wi)) continue;
                bool canMoveUp = (i < worn.Count - 1);
                bool canMoveDown = (i > 0);
                int layerRank = worn.Count - i;

                var rowCard = new Border
                {
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(9, 7, 7, 7),
                    Margin = new Thickness(0, 0, 0, 6),
                    Background = Card,
                    BorderBrush = layerRank == 1 && worn.Count > 1 ? _theme.SelectedEdge : Edge,
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand
                };
                var rowDock = new DockPanel { LastChildFill = true };

                var btnRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                string capturedId = entry.Id;
                int capturedApp = entry.AppearanceNumber;
                var upBtn = MakeMiniLayerButton("↑", "上移一层（更靠前）", canMoveUp, () => MoveLayer(capturedId, +1));
                var downBtn = MakeMiniLayerButton("↓", "下移一层（更靠后）", canMoveDown, () => MoveLayer(capturedId, -1));
                var delBtn = MakeMiniLayerButton("✕", "卸下此饰品", true, () => UnequipFromLayer(capturedId));
                upBtn.Margin = new Thickness(4, 0, 3, 0);
                downBtn.Margin = new Thickness(0, 0, 3, 0);
                btnRow.Children.Add(upBtn);
                btnRow.Children.Add(downBtn);
                btnRow.Children.Add(delBtn);
                DockPanel.SetDock(btnRow, Dock.Right);
                rowDock.Children.Add(btnRow);

                var info = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var rankBadge = new Border
                {
                    MinWidth = 20, Height = 20, CornerRadius = new CornerRadius(6),
                    Margin = new Thickness(0, 0, 7, 0),
                    Background = layerRank == 1 ? _theme.EditorSelected : _theme.Card,
                    BorderBrush = layerRank == 1 ? _theme.SelectedEdge : Edge,
                    BorderThickness = new Thickness(1),
                    Child = new TextBlock
                    {
                        Text = layerRank == 1 && worn.Count > 1 ? "顶" : layerRank.ToString(CultureInfo.InvariantCulture),
                        FontFamily = UiFont, FontSize = 10, FontWeight = FontWeights.Bold,
                        Foreground = layerRank == 1 ? Accent : Muted,
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                    }
                };
                info.Children.Add(rankBadge);
                var nameTb = new TextBlock
                {
                    Text = wi.Icon + " " + wi.Name,
                    FontFamily = UiFont, FontSize = 12, FontWeight = FontWeights.SemiBold,
                    Foreground = Text, VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                info.Children.Add(nameTb);
                var codeTb = Label("#" + entry.AppearanceNumber, 10.5, Muted);
                codeTb.Margin = new Thickness(5, 0, 0, 0);
                codeTb.VerticalAlignment = VerticalAlignment.Center;
                info.Children.Add(codeTb);
                rowDock.Children.Add(info);

                rowCard.Child = rowDock;
                rowCard.MouseEnter += (s, e) => rowCard.Background = _theme.EditorHover;
                rowCard.MouseLeave += (s, e) => rowCard.Background = Card;
                rowCard.MouseLeftButtonUp += (s, e) =>
                {
                    if (e.OriginalSource is DependencyObject)
                    {
                        DependencyObject cur = (DependencyObject)e.OriginalSource;
                        while (cur != null && cur != rowCard)
                        {
                            if (cur is Button) return;
                            cur = VisualTreeHelper.GetParent(cur);
                        }
                    }
                    SelectAccessory(capturedId, capturedApp);
                };
                _layerList.Children.Add(rowCard);
            }
        }

        private void SavePlacement()
        {
            if (_visual == null || _draft == null) return;
            CommitInput(_rotationInput, _rotation);
            CommitInput(_scaleInput, _scale);
            if (!_gacha.EquipAccessory(_item.Id, _appearanceNumber, Cat.Id, _draft))
            {
                _notify("穿戴未保存，请检查存档文件是否可写。", false);
                return;
            }
            _refreshPet();
            RefreshOtherEquippedVisuals();
            UpdateControls();
            _notify("已保存「" + Cat.Name + "」的" + _item.Name + "（#" + _appearanceNumber + "）。", true);
        }

        private void RemoveAccessory()
        {
            if (_item == null || !_gacha.IsEquipped(_item.Id, Cat.Id)) return;
            string removedName = _item.Name;
            if (!_gacha.UnequipAccessory(_item.Id, Cat.Id)) { _notify("卸下失败，请检查存档文件是否可写。", false); return; }
            _refreshPet();
            ClearSelection();
            _notify("已卸下「" + Cat.Name + "」的「" + removedName + "」，位置与大小已保留。", true);
        }

        private void RemoveAllAccessories()
        {
            if (_gacha.GetEquippedEntries(Cat.Id).Count == 0) return;
            if (!_gacha.UnequipAllAccessories(Cat.Id)) { _notify("卸下失败，请检查存档文件是否可写。", false); return; }
            _refreshPet();
            ClearSelection();
            _notify("已卸下「" + Cat.Name + "」的全部已佩戴饰品。", true);
        }

        private void UpdateInspectorHeader()
        {
            if (_item == null) return;
            int wornApp = _gacha.GetEquippedAppearance(_item.Id, Cat.Id);
            _inspectorTitle.Text = _item.Icon + " " + _item.Name;
            _inspectorStatusText.Text = wornApp > 0 ? "已佩戴 #" + wornApp : "预览中 · 未佩戴";
            _inspectorStatusText.Foreground = wornApp > 0 ? Accent : Muted;
            _inspectorStatusPill.Background = wornApp > 0 ? _theme.EditorSelected : _theme.Card;
            _inspectorStatusPill.BorderBrush = wornApp > 0 ? _theme.SelectedEdge : Edge;
            if (_draft != null && Math.Abs(_draft.ScaleX - _draft.ScaleY) >= 0.01)
            {
                _inspectorStretchBadge.Text = string.Format("宽 {0:0}% × 高 {1:0}%", _draft.ScaleX * 100, _draft.ScaleY * 100);
                _inspectorStretchBadge.Visibility = Visibility.Visible;
            }
            else
            {
                _inspectorStretchBadge.Text = "";
                _inspectorStretchBadge.Visibility = Visibility.Collapsed;
            }
            _save.Content = wornApp > 0 ? "✦ 保存修改" : "✦ 保存并佩戴";
        }

        private void UpdateControls()
        {
            var worn = _gacha.GetEquippedEntries(Cat.Id);
            bool editing = (_item != null && _visual != null);

            // Switch right column cleanly between Browse (Bag/Layers) and Contextual Edit Inspector
            _browsePanel.Visibility = editing ? Visibility.Collapsed : Visibility.Visible;
            _inspectorPanel.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;

            // Left stage header pill & contextual micro-hint
            _stageWornPillText.Text = worn.Count > 0 ? "已佩戴 " + worn.Count + " 件" : "未佩戴";
            _stageWornPillText.Foreground = worn.Count > 0 ? Accent : Muted;
            _stageWornPill.Background = worn.Count > 0 ? _theme.EditorSelected : Card;
            _stageWornPill.BorderBrush = worn.Count > 0 ? _theme.SelectedEdge : Edge;
            _stageHint.Text = editing
                ? "拖四边拉宽/拉高 · 拖四角等比缩放 · 点空白处或按 Esc 退出编辑"
                : (worn.Count > 0 ? "点击猫咪身上的饰品直接微调，或在右侧配件库挑选" : "从右侧配件背包点选一件饰品开始搭配");

            // Browse panel tabs & clear-all button
            _tabBagBtn.Content = "配件背包 (" + _items.Items.Count + ")";
            _tabLayersBtn.Content = worn.Count > 0 ? "图层 (" + worn.Count + ")" : "图层";
            _removeAll.Visibility = worn.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateTabButtonVisuals();
            RebuildLayerList(worn);

            // Update bag worn badges
            foreach (var badge in _equippedBadges)
                badge.Value.Visibility = _gacha.IsEquipped(badge.Key, Cat.Id) ? Visibility.Visible : Visibility.Collapsed;

            // Update Inspector controls when editing
            _save.IsEnabled = _reset.IsEnabled = _anchor.IsEnabled = _rotation.IsEnabled = _scale.IsEnabled = editing;
            _rotationInput.IsEnabled = _scaleInput.IsEnabled = editing;
            if (editing)
            {
                int selectedWornApp = _gacha.GetEquippedAppearance(_item.Id, Cat.Id);
                _remove.IsEnabled = selectedWornApp > 0;
                UpdateInspectorHeader();

                // Show inline layer up/down row only when editing a worn item among multiple worn items
                int idx = -1;
                for (int i = 0; i < worn.Count; i++)
                    if (string.Equals(worn[i].Id, _item.Id, StringComparison.OrdinalIgnoreCase)) { idx = i; break; }
                if (idx >= 0 && worn.Count > 1)
                {
                    int rank = worn.Count - idx;
                    _inspectorLayerInfo.Text = rank == 1
                        ? string.Format("第 1 / {0} 层（最前）", worn.Count)
                        : string.Format("第 {0} / {1} 层", rank, worn.Count);
                    _inspectorLayerUp.IsEnabled = (idx < worn.Count - 1);
                    _inspectorLayerDown.IsEnabled = (idx > 0);
                    _inspectorLayerRow.Visibility = Visibility.Visible;
                }
                else
                {
                    _inspectorLayerRow.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                _remove.IsEnabled = false;
                _inspectorLayerRow.Visibility = Visibility.Collapsed;
                _pawMarker.Visibility = Visibility.Collapsed;
            }
            SetCursor();
        }

        private void AddAnchorChoice(string label, AccessoryAnchor anchor)
        {
            _anchor.Items.Add(new ComboBoxItem { Style = ControlCenterTheme.EditorStyle("AnchorOption"), Content = label, Tag = anchor });
        }

        private void UpdatePawMarker()
        {
            if (_draft == null) { _pawMarker.Visibility = Visibility.Collapsed; return; }
            bool left = _draft.Anchor == AccessoryAnchor.LeftPaw;
            if (!left && _draft.Anchor != AccessoryAnchor.RightPaw)
            {
                _pawMarker.Visibility = Visibility.Collapsed;
                return;
            }
            Point pivot;
            double ignored;
            PetWindow.GetRestingPawPose(Cat, left, out pivot, out ignored);
            Canvas.SetLeft(_pawMarker, pivot.X - _pawMarker.Width * 0.5);
            Canvas.SetTop(_pawMarker, pivot.Y - _pawMarker.Height * 0.5);
            _pawMarker.Visibility = Visibility.Visible;
        }

        private ListBoxItem CreateBagTile(GachaItem item)
        {
            var tile = new Grid { Height = 64 };
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(2, 4, 2, 3) };
            var icon = MakeThumbnail(item);
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            stack.Children.Add(icon);
            var shortName = new TextBlock
            {
                Text = item.Name,
                FontFamily = UiFont, FontSize = 9.5, Foreground = Muted,
                TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 58, Margin = new Thickness(0, 2, 0, 0)
            };
            stack.Children.Add(shortName);
            tile.Children.Add(stack);

            Color color = GachaEngine.RarityColors[Math.Max(0, Math.Min(GachaEngine.RarityColors.Length - 1, item.Rarity))];
            tile.Children.Add(new Ellipse
            {
                Width = 5, Height = 5, Fill = new SolidColorBrush(color), Margin = new Thickness(5, 5, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top
            });
            var badge = new Border
            {
                Width = 15, Height = 15, CornerRadius = new CornerRadius(7.5),
                Margin = new Thickness(0, 3, 3, 0),
                Background = _theme.EditorSelected,
                BorderBrush = _theme.SelectedEdge,
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Visibility = Visibility.Collapsed,
                Child = new TextBlock
                {
                    Text = "✓", FontFamily = UiFont, FontSize = 9, FontWeight = FontWeights.Bold, Foreground = Accent,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                }
            };
            tile.Children.Add(badge);
            _equippedBadges[item.Id] = badge;

            var row = new ListBoxItem { Content = tile, Tag = item, ToolTip = item.Name + "\n" + item.Desc };
            AutomationProperties.SetName(row, item.Name);
            return row;
        }

        private FrameworkElement MakeThumbnail(GachaItem item)
        {
            const double size = 36;
            int wornApp = _gacha.GetEquippedAppearance(item.Id, Cat.Id);
            var art = AccessoryArt.CreateVisual(item, Cat, wornApp > 0 ? wornApp : 1);
            if (art != null)
            {
                var icon = new Canvas { Width = size, Height = size, IsHitTestVisible = false, ClipToBounds = true };
                icon.Children.Add(art);
                icon.Measure(new Size(size, size));
                icon.Arrange(new Rect(0, 0, size, size));
                Rect bounds = VisualTreeHelper.GetDescendantBounds(art);
                if (!bounds.IsEmpty && bounds.Width > 0 && bounds.Height > 0)
                {
                    double s = (size - 2) / Math.Max(bounds.Width, bounds.Height);
                    ((MatrixTransform)art.RenderTransform).Matrix = new Matrix(s, 0, 0, s,
                        size / 2 - (bounds.Left + bounds.Width / 2) * s, size / 2 - (bounds.Top + bounds.Height / 2) * s);
                    return icon;
                }
            }
            return Label(string.IsNullOrEmpty(item.Icon) ? "✦" : item.Icon, 22, Text);
        }

        private Slider AddAdjustment(StackPanel panel, string label, string unit, string name,
            double min, double max, double initial, out TextBox input)
        {
            var row = new Grid { Margin = new Thickness(0, 2, 0, 7) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            var title = Label(label, 12, Text, true);
            title.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(title);
            var slider = new Slider
            {
                Style = ControlCenterTheme.EditorStyle("AdjustmentSlider"),
                Minimum = min, Maximum = max, Value = initial, TickFrequency = 1, IsSnapToTickEnabled = true,
                SmallChange = 1, LargeChange = 15, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 8, 0)
            };
            SetColumn(slider, 1);
            AutomationProperties.SetName(slider, name + "滑杆");
            row.Children.Add(slider);
            var box = new TextBox
            {
                Style = ControlCenterTheme.EditorStyle("AdjustmentInput"), Width = 58, FontFamily = UiFont, FontSize = 12,
                Foreground = Accent, Background = Card, BorderBrush = Edge, CaretBrush = Accent,
                Padding = new Thickness(6, 0, 6, 0), VerticalContentAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Right,
                ToolTip = "输入 " + min + " 到 " + max + "，可用小数。按 Enter 确认。"
            };
            SetColumn(box, 2);
            AutomationProperties.SetName(box, name + "输入框");
            box.TextChanged += (s, e) =>
            {
                double value;
                if (!_syncing && _draft != null && TryReadAdjustment(box.Text, out value) &&
                    value >= slider.Minimum && value <= slider.Maximum)
                    slider.Value = RoundInput(value);
            };
            box.LostKeyboardFocus += (s, e) => CommitInput(box, slider);
            box.KeyDown += (s, e) =>
            {
                if (e.Key != Key.Enter) return;
                CommitInput(box, slider);
                e.Handled = true;
            };
            row.Children.Add(box);
            var suffix = Label(unit, 12, Muted);
            suffix.Margin = new Thickness(4, 0, 0, 0);
            suffix.VerticalAlignment = VerticalAlignment.Center;
            SetColumn(suffix, 3);
            row.Children.Add(suffix);
            panel.Children.Add(row);
            input = box;
            return slider;
        }

        private void CommitInput(TextBox input, Slider slider)
        {
            if (_syncing || _draft == null) return;
            double value;
            if (input.Text != FormatAdjustment(slider.Value) && TryReadAdjustment(input.Text, out value))
                slider.Value = RoundInput(Math.Max(slider.Minimum, Math.Min(slider.Maximum, value)));
            WriteAdjustment(input, slider.Value);
        }

        private static bool TryReadAdjustment(string text, out double value)
        {
            text = text.Trim().TrimEnd('°', '%', '％').Trim().Replace('−', '-');
            return (double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value) ||
                double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) &&
                !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static double RoundInput(double value) { return Math.Round(value, 2, MidpointRounding.AwayFromZero); }
        private static string FormatAdjustment(double value) { return RoundInput(value).ToString("0.##", CultureInfo.CurrentCulture); }
        private void WriteAdjustment(TextBox input, double value)
        {
            string text = FormatAdjustment(value);
            if (input.Text == text) return;
            bool wasSyncing = _syncing;
            _syncing = true;
            input.Text = text;
            if (input.IsKeyboardFocused) input.CaretIndex = text.Length;
            _syncing = wasSyncing;
        }

        private static TextBlock Label(string text, double size, Brush color, bool bold = false)
        {
            return new TextBlock
            {
                Text = text, FontFamily = UiFont, FontSize = size, Foreground = color,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap
            };
        }

        private Button MakeButton(string text, Action click, bool accent = false)
        {
            var button = new Button
            {
                Content = text, FontFamily = UiFont, FontSize = 12, FontWeight = FontWeights.SemiBold,
                Foreground = accent ? Accent : Text, Background = accent ? _theme.EditorSelected : Card,
                BorderBrush = accent ? Accent : Edge, Cursor = Cursors.Hand, MinHeight = 32,
                Template = Chrome(typeof(Button), false)
            };
            button.Click += (s, e) => click();
            return button;
        }

        private Button MakeGhostButton(string text, Action click)
        {
            var button = new Button
            {
                Content = text, FontFamily = UiFont, FontSize = 11.5, FontWeight = FontWeights.SemiBold,
                Foreground = Muted, Background = Card, BorderBrush = Edge,
                Cursor = Cursors.Hand, Height = 26, MinHeight = 26,
                Template = CompactChrome(7, new Thickness(9, 0, 9, 0))
            };
            button.Click += (s, e) => click();
            return button;
        }

        private Button MakeSegmentButton(string text, Action click)
        {
            var button = new Button
            {
                Content = text, FontFamily = UiFont, FontSize = 11.5,
                Foreground = Muted, Background = Brushes.Transparent, BorderBrush = Brushes.Transparent,
                Cursor = Cursors.Hand, Height = 22, MinHeight = 22,
                Template = CompactChrome(7, new Thickness(9, 0, 9, 0))
            };
            button.Click += (s, e) => click();
            return button;
        }

        private Button MakeMiniLayerButton(string glyph, string tip, bool enabled, Action onClick)
        {
            var btn = new Button
            {
                Content = new TextBlock
                {
                    Text = glyph, FontFamily = UiFont, FontSize = 10.5, FontWeight = FontWeights.Bold,
                    Foreground = Text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                },
                Width = 22, Height = 22, MinHeight = 22,
                Foreground = Text, Background = Card, BorderBrush = Edge,
                Cursor = Cursors.Hand, IsEnabled = enabled, ToolTip = tip,
                Template = Chrome(typeof(Button), true)
            };
            btn.Click += (s, e) => { e.Handled = true; onClick(); };
            return btn;
        }

        private static ControlTemplate CompactChrome(double radius, Thickness padding)
        {
            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border), "Chrome");
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            border.SetValue(Border.PaddingProperty, padding);
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background")
            { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush")
            { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(ContentPresenter.ContentSourceProperty, "Content");
            content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            content.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            border.AppendChild(content);
            template.VisualTree = border;
            var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("Appearance.Hover"), "Chrome"));
            template.Triggers.Add(hover);
            var disabled = new Trigger { Property = IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(OpacityProperty, 0.38, "Chrome"));
            template.Triggers.Add(disabled);
            return template;
        }

        private static ControlTemplate RoundedListBoxTemplate()
        {
            var template = new ControlTemplate(typeof(ListBox));
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background")
            { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush")
            { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            border.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding")
            { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            var scroll = new FrameworkElementFactory(typeof(ScrollViewer));
            scroll.SetValue(ScrollViewer.FocusableProperty, false);
            var items = new FrameworkElementFactory(typeof(ItemsPresenter));
            scroll.AppendChild(items);
            border.AppendChild(scroll);
            template.VisualTree = border;
            return template;
        }

        private void AttachSlimScrollBarStyle()
        {
            const string xaml = @"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='ScrollBar'>
  <Setter Property='Width' Value='6'/>
  <Setter Property='MinWidth' Value='6'/>
  <Setter Property='Background' Value='Transparent'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ScrollBar'>
        <Grid Background='Transparent' Margin='1,2,0,2'>
          <Track x:Name='PART_Track' IsDirectionReversed='True'>
            <Track.DecreaseRepeatButton>
              <RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/>
            </Track.DecreaseRepeatButton>
            <Track.Thumb>
              <Thumb>
                <Thumb.Template>
                  <ControlTemplate TargetType='Thumb'>
                    <Border CornerRadius='3' Background='{DynamicResource Appearance.Edge}' Opacity='0.85'/>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
            <Track.IncreaseRepeatButton>
              <RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/>
            </Track.IncreaseRepeatButton>
          </Track>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";
            try
            {
                var sbStyle = (Style)XamlReader.Parse(xaml);
                Resources[typeof(ScrollBar)] = sbStyle;
            }
            catch { }
        }

        private static Style ListItemStyle()
        {
            var style = new Style(typeof(ListBoxItem));
            style.Setters.Add(new Setter(Control.FontFamilyProperty, UiFont));
            style.Setters.Add(new Setter(Control.FontSizeProperty, 12.0));
            style.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("Appearance.Text")));
            style.Setters.Add(new Setter(MarginProperty, new Thickness(3)));
            style.Setters.Add(new Setter(BackgroundProperty, new DynamicResourceExtension("Appearance.Field")));
            style.Setters.Add(new Setter(Control.BorderBrushProperty, new DynamicResourceExtension("Appearance.Edge")));
            style.Setters.Add(new Setter(CursorProperty, Cursors.Hand));
            style.Setters.Add(new Setter(Control.TemplateProperty, Chrome(typeof(ListBoxItem), true)));
            return style;
        }

        private static ControlTemplate Chrome(Type target, bool isListItem)
        {
            var template = new ControlTemplate(target);
            var border = new FrameworkElementFactory(typeof(Border), "Chrome");
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(isListItem ? 9 : 8));
            border.SetValue(Border.PaddingProperty, isListItem ? new Thickness(0) : new Thickness(9, 5, 9, 5));
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background")
            { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush")
            { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(ContentPresenter.ContentSourceProperty, "Content");
            content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            content.SetValue(HorizontalAlignmentProperty, isListItem ? HorizontalAlignment.Stretch : HorizontalAlignment.Center);
            border.AppendChild(content);
            template.VisualTree = border;
            var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("Appearance.Hover"), "Chrome"));
            template.Triggers.Add(hover);
            if (isListItem)
            {
                var selected = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
                selected.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("Appearance.Selected"), "Chrome"));
                selected.Setters.Add(new Setter(Border.BorderBrushProperty, new DynamicResourceExtension("Appearance.Accent"), "Chrome"));
                template.Triggers.Add(selected);
            }
            var disabled = new Trigger { Property = IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(OpacityProperty, 0.38, "Chrome"));
            template.Triggers.Add(disabled);
            return template;
        }
    }
}
