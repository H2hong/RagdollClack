using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;
using Drawing2D = System.Drawing.Drawing2D;

namespace RagdollClack
{
    /// <summary>
    /// uTools-style translucent frosted-glass command palette & visual skin hub.
    /// Replaces right-click context menus on the pet with instant search, visual cards,
    /// drag-and-drop .zip/folder import, live toggles, and smooth zoom slider.
    /// </summary>
    internal sealed class PaletteWindow : Window
    {
        private readonly PetWindow _ownerPet;
        private readonly ControlCenterTheme _theme;
        private readonly Border _glassFrame;
        private readonly ScaleTransform _popScale;
        private readonly TextBox _searchBox;
        private readonly TextBlock _searchPlaceholder;
        private readonly StackPanel _tabBar;
        private readonly StackPanel _contentHost;
        private readonly TextBlock _toastText;
        private readonly DispatcherTimer _toastTimer;
        private readonly Border _dropOverlay;
        private readonly Grid _frameGrid;
        private readonly DockPanel _mainStack;
        private GachaRevealView _boxReveal;
        private IInputElement _focusBeforeReveal;

        private string _activeTab = "all"; // all, cat, kb, mouse, gacha, wardrobe, keystats, settings
        private WardrobeView _wardrobe;
        private string _searchQuery = "";
        private string _gachaFilter = "all"; // all, wear, 0, 1, 2, 3, 4
        private readonly KeyStatsUiState _keyStatsUi = new KeyStatsUiState();
        private List<GachaRollResult> _lastRolls = null;
        private TextBlock _gachaTodayTxt;
        private TextBlock _gachaTotalTxt;
        private TextBlock _gachaBoxCountTxt;
        private TextBlock _gachaChargeTxt;
        private Border _gachaChargeFill;
        private bool _hasPositioned = false;
        private bool _allowClose = false;
        private UpdateCheckResult _lastUpdateCheck;
        private bool _isUpdateBusy = false;
        private string _updateStatusText = null;
        private Border _pinBtn;
        private Ellipse _pinDot;
        private readonly Dictionary<string, Border> _tabButtons = new Dictionary<string, Border>();

        private Brush CardBg { get { return _theme.Card; } }
        private Brush CardHoverBg { get { return _theme.CardHover; } }
        private Brush CardActiveBg { get { return _theme.CardSelected; } }
        private Brush CardBorder { get { return _theme.CardEdge; } }
        private Brush CardActiveBorder { get { return _theme.SelectedEdge; } }
        private Brush Accent { get { return _theme.Accent; } }
        private Brush SecondaryAccent { get { return _theme.SecondaryAccent; } }
        private Brush TextPrimary { get { return _theme.Text; } }
        private Brush TextSecondary { get { return _theme.TextSoft; } }
        private Brush TextMuted { get { return _theme.TextMuted; } }
        private Brush DividerBrush { get { return _theme.Solid(0x1AFFFFFF, 0xFFDCD2E8); } }
        private Brush DangerHoverBg { get { return _theme.Solid(0x48EB4852, 0xFFFAE1E7); } }
        private Brush DangerBorder { get { return _theme.Solid(0x82F05860, 0xFFCB8196); } }
        private static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI, Segoe UI");

        private static Brush Freeze(Brush b)
        {
            b.Freeze();
            return b;
        }

        private void ReplaceSurfaceBrushReferences(Brush oldBrush, Brush newBrush)
        {
            // Theme brushes can be captured by controls, template visuals and nested logical
            // content. Walk both trees (with deduplication), replace common brush DPs and every
            // brush-valued local DP, then invalidate so the transparent WPF window repaints now.
            var pending = new Stack<DependencyObject>();
            var visited = new HashSet<DependencyObject>();
            pending.Push(this);
            while (pending.Count > 0)
            {
                var node = pending.Pop();
                if (node == null || !visited.Add(node)) continue;

                var border = node as Border;
                if (border != null)
                {
                    if (ReferenceEquals(border.Background, oldBrush)) border.Background = newBrush;
                    if (ReferenceEquals(border.BorderBrush, oldBrush)) border.BorderBrush = newBrush;
                }
                var control = node as Control;
                if (control != null)
                {
                    if (ReferenceEquals(control.Background, oldBrush)) control.Background = newBrush;
                    if (ReferenceEquals(control.Foreground, oldBrush)) control.Foreground = newBrush;
                }
                var panel = node as Panel;
                if (panel != null && ReferenceEquals(panel.Background, oldBrush)) panel.Background = newBrush;
                var text = node as TextBlock;
                if (text != null && ReferenceEquals(text.Foreground, oldBrush)) text.Foreground = newBrush;
                var shape = node as Shape;
                if (shape != null)
                {
                    if (ReferenceEquals(shape.Fill, oldBrush)) shape.Fill = newBrush;
                    if (ReferenceEquals(shape.Stroke, oldBrush)) shape.Stroke = newBrush;
                }

                var localValues = node.GetLocalValueEnumerator();
                while (localValues.MoveNext())
                {
                    var value = localValues.Current;
                    if (ReferenceEquals(value.Value, oldBrush) && value.Property.ReadOnly == false)
                    {
                        try { node.SetValue(value.Property, newBrush); }
                        catch (InvalidOperationException) { }
                    }
                }

                var resourceHost = node as FrameworkElement;
                if (resourceHost != null) ReplaceResourceBrush(resourceHost.Resources, oldBrush, newBrush);
                var frameworkContent = node as FrameworkContentElement;
                if (frameworkContent != null) ReplaceResourceBrush(frameworkContent.Resources, oldBrush, newBrush);

                int visualCount = 0;
                try { visualCount = VisualTreeHelper.GetChildrenCount(node); }
                catch (InvalidOperationException) { }
                for (int i = 0; i < visualCount; i++) pending.Push(VisualTreeHelper.GetChild(node, i));

                foreach (object child in LogicalTreeHelper.GetChildren(node))
                {
                    var dependencyChild = child as DependencyObject;
                    if (dependencyChild != null) pending.Push(dependencyChild);
                }

                var visual = node as UIElement;
                if (visual != null) visual.InvalidateVisual();
            }
        }

        private static void ReplaceResourceBrush(ResourceDictionary resources, Brush oldBrush, Brush newBrush)
        {
            if (resources == null) return;
            var keys = new List<object>();
            foreach (object key in resources.Keys) keys.Add(key);
            foreach (object key in keys)
            {
                if (ReferenceEquals(resources[key], oldBrush)) resources[key] = newBrush;
                var nested = resources[key] as ResourceDictionary;
                if (nested != null) ReplaceResourceBrush(nested, oldBrush, newBrush);
            }
        }
        public PaletteWindow(PetWindow ownerPet)
        {
            _ownerPet = ownerPet;
            var settings = ownerPet.Settings;
            _theme = new ControlCenterTheme(settings.UseDayTheme, settings.WindowTransparency);
            _theme.AttachEditorResources(this);

            Title = "桌宠控制中心";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = true;
            Topmost = false;
            AllowDrop = true;
            Width = 656;
            SizeToContent = SizeToContent.Height;
            MaxHeight = 940;

            _popScale = new ScaleTransform(0.97, 0.97);
            var rootWrap = new Border
            {
                Padding = new Thickness(20),
                Background = Brushes.Transparent
            };

            _glassFrame = new Border
            {
                Background = _theme.Panel,
                BorderBrush = _theme.Solid(0x44FFFFFF, 0xFFCCBDE0),
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(18),
                RenderTransformOrigin = new Point(0.5, 0.15),
                RenderTransform = _popScale,
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 26,
                    ShadowDepth = 8,
                    Opacity = 0.48
                }
            };

            var frameGrid = _frameGrid = new Grid();
            var mainStack = _mainStack = new DockPanel { LastChildFill = true };

            // ========== 0. PERSISTENT WINDOW TITLE BAR (Draggable, Pin / Minimize / Close) ==========
            var titleBar = new Border
            {
                Padding = new Thickness(18, 12, 14, 10),
                Background = Brushes.Transparent
            };
            titleBar.MouseLeftButtonDown += (s, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };
            var titleRow = new Grid();
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleLeft = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            var iconBadge = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(8),
                Background = _theme.Surface(0x2CFFCE66, 0xFFEDE1FC, .55),
                BorderBrush = _theme.Solid(0x78FFCE66, 0xFFC3A4E7),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 10, 0),
                Child = new TextBlock
                {
                    Text = "✦",
                    FontSize = 15,
                    FontWeight = FontWeights.Bold,
                    Foreground = Accent,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            titleLeft.Children.Add(iconBadge);
            titleLeft.Children.Add(new TextBlock
            {
                Text = "桌宠控制中心",
                FontFamily = UiFont,
                FontSize = 14.5,
                FontWeight = FontWeights.Bold,
                Foreground = TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });
            titleLeft.Children.Add(new TextBlock
            {
                Text = "· 自由切换皮肤与设置",
                FontFamily = UiFont,
                FontSize = 11.5,
                Foreground = TextMuted,
                Margin = new Thickness(8, 1, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            Grid.SetColumn(titleLeft, 0);
            titleRow.Children.Add(titleLeft);

            // Window chrome buttons: Pin Topmost, Minimize, Close (strictly right-aligned!)
            var winTools = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            _pinDot = new Ellipse
            {
                Width = 6.5,
                Height = 6.5,
                Fill = _theme.Solid(0x6EB4BED2, 0xFF9380AF),
                Margin = new Thickness(0, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _pinBtn = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8, 3, 9, 3),
                Margin = new Thickness(0, 0, 8, 0),
                Background = CardBg,
                BorderBrush = CardBorder,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = "切换控制窗口置顶",
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        _pinDot,
                        new TextBlock
                        {
                            Text = "置顶",
                            FontFamily = UiFont,
                            FontSize = 11,
                            Foreground = TextSecondary,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    }
                }
            };
            _pinBtn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            _pinBtn.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                Topmost = !Topmost;
                UpdatePinVisual();
                SetToast(Topmost ? "控制窗口已置顶" : "已取消控制窗口置顶", true);
            };
            winTools.Children.Add(_pinBtn);

            var minBtn = MakeChromeButton("—", false, () => { WindowState = WindowState.Minimized; });
            minBtn.Margin = new Thickness(0, 0, 4, 0);
            winTools.Children.Add(minBtn);

            var closeBtn = MakeChromeButton("✕", true, () => { HidePalette(); });
            winTools.Children.Add(closeBtn);

            Grid.SetColumn(winTools, 1);
            titleRow.Children.Add(winTools);
            titleBar.Child = titleRow;
            DockPanel.SetDock(titleBar, Dock.Top);
            mainStack.Children.Add(titleBar);

            // ========== 1. uTools-STYLE TRANSLUCENT SEARCH BAR ==========
            var headerBorder = new Border
            {
                Padding = new Thickness(16, 0, 16, 10),
                BorderBrush = DividerBrush,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Background = Brushes.Transparent
            };
            var searchPill = new Border
            {
                Background = _theme.Surface(0x2A080A10, 0xFAF4EEFD, .80),
                BorderBrush = _theme.Surface(0x28FFFFFF, 0xFFDCD0EC, .42),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(12, 7, 10, 7)
            };
            var searchRow = new DockPanel { LastChildFill = true };
            var searchIcon = new TextBlock
            {
                Text = "⌕",
                FontFamily = UiFont,
                FontSize = 16,
                Foreground = TextMuted,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(searchIcon, Dock.Left);
            searchRow.Children.Add(searchIcon);

            var clearSearchBtn = new TextBlock
            {
                Text = "✕",
                FontFamily = UiFont,
                FontSize = 11.5,
                Foreground = TextMuted,
                Margin = new Thickness(8, 0, 2, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                Visibility = Visibility.Collapsed
            };
            clearSearchBtn.MouseLeftButtonUp += (s, e) => { _searchBox.Text = ""; _searchBox.Focus(); };
            DockPanel.SetDock(clearSearchBtn, Dock.Right);
            searchRow.Children.Add(clearSearchBtn);

            var searchGrid = new Grid { VerticalAlignment = VerticalAlignment.Center };
            _searchPlaceholder = new TextBlock
            {
                Text = "搜索猫咪、键盘、鼠标、功能，或直接拖入皮肤包 / 更新包 .zip...",
                FontFamily = UiFont,
                FontSize = 13.5,
                Foreground = TextMuted,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                Margin = new Thickness(2, 0, 0, 0)
            };
            _searchBox = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = TextPrimary,
                CaretBrush = Accent,
                FontFamily = UiFont,
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _searchBox.TextChanged += (s, e) =>
            {
                _searchQuery = (_searchBox.Text ?? "").Trim();
                bool empty = string.IsNullOrEmpty(_searchQuery);
                _searchPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
                clearSearchBtn.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
                RebuildContent();
            };
            searchGrid.Children.Add(_searchPlaceholder);
            searchGrid.Children.Add(_searchBox);
            searchRow.Children.Add(searchGrid);

            searchPill.Child = searchRow;
            headerBorder.Child = searchPill;
            DockPanel.SetDock(headerBorder, Dock.Top);
            mainStack.Children.Add(headerBorder);

            // ========== 2. CATEGORY PILL TABS ==========
            var tabContainer = new Border
            {
                Padding = new Thickness(16, 9, 16, 9),
                BorderBrush = DividerBrush,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Background = Brushes.Transparent
            };
            tabContainer.MouseLeftButtonDown += (s, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed && (e.OriginalSource == tabContainer || e.OriginalSource == _tabBar))
                {
                    try { DragMove(); } catch { }
                }
            };
            _tabBar = new StackPanel { Orientation = Orientation.Horizontal };
            AddTabPill("all", "全部");
            AddTabPill("cat", "猫咪");
            AddTabPill("kb", "键盘");
            AddTabPill("mouse", "鼠标");
            AddTabPill("gacha", "盲盒图鉴");
            AddTabPill("wardrobe", "穿戴");
            AddTabPill("keystats", "键鼠排行");
            AddTabPill("settings", "互动与设置");
            tabContainer.Child = _tabBar;
            DockPanel.SetDock(tabContainer, Dock.Top);
            mainStack.Children.Add(tabContainer);

            // ========== 3. BOTTOM STATUS / TOAST FOOTER ==========
            var footer = new Border
            {
                Padding = new Thickness(18, 8, 18, 10),
                BorderBrush = DividerBrush,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Background = _theme.Surface(0x28000000, 0xEBF6F0FD, .65),
                CornerRadius = new CornerRadius(0, 0, 18, 18)
            };
            var footerRow = new Grid();
            footerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footerRow.ColumnDefinitions.Add(new ColumnDefinition());
            footerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footerRow.Children.Add(FooterText("v" + typeof(Program).Assembly.GetName().Version.ToString(3)));
            _toastText = FooterText("");
            _toastText.TextAlignment = TextAlignment.Center;
            _toastText.TextTrimming = TextTrimming.CharacterEllipsis;
            _toastText.Margin = new Thickness(12, 0, 12, 0);
            Grid.SetColumn(_toastText, 1);
            footerRow.Children.Add(_toastText);
            var shortcut = FooterText("快捷键 Ctrl+Alt+Space");
            Grid.SetColumn(shortcut, 2);
            footerRow.Children.Add(shortcut);
            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
            _toastTimer.Tick += (s, e) => ResetToast();
            Closed += (s, e) => _toastTimer.Stop();
            footer.Child = footerRow;
            DockPanel.SetDock(footer, Dock.Bottom);
            mainStack.Children.Add(footer);

            // ========== 4. SCROLLABLE VISUAL CONTENT BODY ==========
            var bodyHost = new Grid();
            var scroller = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = 760,
                Padding = new Thickness(16, 8, 16, 16)
            };
            _contentHost = new StackPanel();
            scroller.Content = _contentHost;
            bodyHost.Children.Add(scroller);

            var bottomFade = new Border
            {
                Height = 28,
                VerticalAlignment = VerticalAlignment.Bottom,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
                Background = _theme.ScrollFade,
                Child = new TextBlock
                {
                    Text = "▾ 滚轮下滑查看更多",
                    FontFamily = UiFont,
                    FontSize = 10,
                    Foreground = TextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, 3)
                }
            };
            scroller.ScrollChanged += (s, e) =>
            {
                bool hasMore = scroller.ScrollableHeight > 4 && (scroller.VerticalOffset < scroller.ScrollableHeight - 4);
                bottomFade.Visibility = hasMore ? Visibility.Visible : Visibility.Collapsed;
            };
            bodyHost.Children.Add(bottomFade);
            mainStack.Children.Add(bodyHost);

            frameGrid.Children.Add(mainStack);

            // ========== 5. DRAG & DROP OVERLAY ==========
            _dropOverlay = new Border
            {
                Background = _theme.Surface(0xD7161C26, 0xF3F8F0FE, .38),
                BorderBrush = Accent,
                BorderThickness = new Thickness(2.2),
                CornerRadius = new CornerRadius(18),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Child = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = "📦 松手即可自动识别导入或更新",
                            FontFamily = UiFont,
                            FontSize = 20,
                            FontWeight = FontWeights.Bold,
                            Foreground = Accent,
                            HorizontalAlignment = HorizontalAlignment.Center
                        },
                        new TextBlock
                        {
                            Text = "支持皮肤包 .zip（猫咪 / 键盘 / 鼠标）与软件更新包 .zip（自动校验并保留 data 存档）",
                            FontFamily = UiFont,
                            FontSize = 12.5,
                            Foreground = TextSecondary,
                            Margin = new Thickness(0, 8, 0, 0),
                            HorizontalAlignment = HorizontalAlignment.Center
                        }
                    }
                }
            };
            frameGrid.Children.Add(_dropOverlay);

            _glassFrame.Child = frameGrid;
            rootWrap.Child = _glassFrame;
            Content = rootWrap;
            _theme.ReplaceSurfaceReferences = ReplaceSurfaceBrushReferences;

            // Persistent window behavior: does NOT auto-close when clicking outside!
            // ESC clears search query when typing; Alt+F4 or X hides cleanly so it can be reopened instantly.
            PreviewKeyDown += (s, e) =>
            {
                if (_boxReveal != null)
                {
                    e.Handled = _boxReveal.HandleKey(e.Key);
                    return;
                }
                if (e.Key == Key.Escape && !string.IsNullOrEmpty(_searchBox.Text))
                {
                    e.Handled = true;
                    _searchBox.Text = "";
                }
                else if (e.Key == Key.Escape && _activeTab == "wardrobe" && _wardrobe != null)
                {
                    _wardrobe.ClearSelection();
                    e.Handled = true;
                }
            };
            Closing += (s, e) =>
            {
                if (!_allowClose)
                {
                    e.Cancel = true;
                    HidePalette();
                }
            };
            PreviewDragEnter += OnDragEnterOver;
            PreviewDragOver += OnDragEnterOver;
            PreviewDragLeave += (s, e) => _dropOverlay.Visibility = Visibility.Collapsed;
            PreviewDrop += OnDropPack;
        }

        private Border MakeChromeButton(string glyph, bool isClose, Action onClick)
        {
            var btn = new Border
            {
                Width = 28,
                Height = 26,
                CornerRadius = new CornerRadius(7),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = glyph,
                    FontFamily = UiFont,
                    FontSize = 12.5,
                    Foreground = TextSecondary,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            btn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            btn.MouseEnter += (s, e) => btn.Background = isClose ? DangerHoverBg : CardHoverBg;
            btn.MouseLeave += (s, e) => btn.Background = Brushes.Transparent;
            btn.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
            return btn;
        }

        private void UpdatePinVisual()
        {
            if (_pinBtn == null || _pinDot == null) return;
            _pinDot.Fill = Topmost ? SecondaryAccent : _theme.Solid(0x6EB4BED2, 0xFF9380AF);
            _pinBtn.Background = Topmost ? _theme.Surface(0x2658D6FF, 0xFFEFE6FA, .58) : CardBg;
            _pinBtn.BorderBrush = Topmost ? _theme.Solid(0x9158D6FF, 0xFFB390DB) : CardBorder;
        }

        public void ForceClose()
        {
            _allowClose = true;
            Close();
        }

        private void AddTabPill(string key, string label)
        {
            var pill = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9.5, 5, 9.5, 5),
                Margin = new Thickness(0, 0, 6, 0),
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(1),
                Child = new TextBlock
                {
                    Text = label,
                    FontFamily = UiFont,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold
                }
            };
            pill.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
            };
            pill.MouseEnter += (s, e) =>
            {
                if (_activeTab != key) pill.Background = CardHoverBg;
            };
            pill.MouseLeave += (s, e) =>
            {
                if (_activeTab != key) pill.Background = CardBg;
            };
            pill.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                SelectTab(key);
            };
            _tabButtons[key] = pill;
            _tabBar.Children.Add(pill);
        }

        public void SelectTab(string tabKey)
        {
            if (string.IsNullOrEmpty(tabKey)) return;
            _activeTab = tabKey;
            if (tabKey == "wardrobe") _searchBox.Text = "";
            else _wardrobe = null;
            UpdateTabStyles();
            RebuildContent();
        }

        private void OpenWardrobe(string itemId = null, int? appearanceNumber = null)
        {
            SelectTab("wardrobe");
            if (_wardrobe != null) _wardrobe.SelectAccessory(itemId, appearanceNumber);
        }

        private void OpenAccessoryTemplates(GachaItem item)
        {
            if (item == null || !item.IsWearable || _ownerPet.Gacha == null) return;
            var dlg = new AccessoryTemplatesDialog(this, _theme, _ownerPet.Gacha, item, num =>
            {
                OpenWardrobe(item.Id, num);
            });
            dlg.ShowDialog();
            Activate();
        }

        internal AccessoryTemplatesDialog CreateTemplatesDialogForScreenshot(GachaItem item)
        {
            return new AccessoryTemplatesDialog(this, _theme, _ownerPet.Gacha, item, num => { });
        }

        public void NotifyWardrobeCatChanged()
        {
            if (_wardrobe == null || _wardrobe.Cat == _ownerPet.ActiveCat) return;
            _wardrobe = null;
            if (_activeTab == "wardrobe" && string.IsNullOrEmpty(_searchQuery)) RebuildContent();
        }

        public void NotifyGachaChanged()
        {
            UpdateTabStyles();
            if (_activeTab == "gacha") RebuildContent();
        }

        public void TickLiveGachaCounters()
        {
            UpdateTabStyles();
            if (_activeTab != "gacha" || _ownerPet.Gacha == null) return;
            var g = _ownerPet.Gacha;
            if (_gachaTodayTxt != null) _gachaTodayTxt.Text = g.SaveData.TodayCount.ToString("N0");
            if (_gachaTotalTxt != null) _gachaTotalTxt.Text = g.TotalAllInputs.ToString("N0");
            if (_gachaBoxCountTxt != null) _gachaBoxCountTxt.Text = g.SaveData.UnopenedBoxes.ToString();
            if (_gachaChargeTxt != null) _gachaChargeTxt.Text = FormatGachaCharge(g);
            if (_gachaChargeFill != null)
            {
                double pct = Math.Max(0.0, Math.Min(1.0, (double)g.SaveData.ChargeProgress / Math.Max(1, g.CurrentDropLimit)));
                _gachaChargeFill.Width = Math.Max(4.0, 540.0 * pct);
            }
        }

        public void TickLiveKeyStats()
        {
            if (_activeTab != "keystats" || _ownerPet.KeyStats == null) return;
            KeyStatsViewBuilder.TickLive(_ownerPet.KeyStats, _keyStatsUi, RebuildContent);
        }

        private void UpdateTabStyles()
        {
            int boxes = (_ownerPet.Gacha != null) ? _ownerPet.Gacha.SaveData.UnopenedBoxes : 0;
            foreach (var kv in _tabButtons)
            {
                bool active = (kv.Key == _activeTab);
                kv.Value.Background = active ? CardActiveBg : CardBg;
                kv.Value.BorderBrush = active ? CardActiveBorder : CardBorder;
                Brush fg = active ? Accent : (kv.Key == "gacha" && boxes > 0 ? Accent : TextSecondary);

                if (kv.Key == "keystats")
                {
                    var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    var icon = KeyStatsViewBuilder.CreateBarChartIcon(fg, 0.96);
                    icon.Margin = new Thickness(0, 0, 5, 0);
                    row.Children.Add(icon);
                    row.Children.Add(new TextBlock
                    {
                        Text = "键鼠排行",
                        FontFamily = UiFont,
                        FontSize = 12,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = fg,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                    kv.Value.Child = row;
                    continue;
                }

                var tb = kv.Value.Child as TextBlock;
                if (tb != null)
                {
                    if (kv.Key == "gacha")
                    {
                        tb.Text = boxes > 0 ? ("🎁 盲盒 (" + boxes + ")") : "🎁 盲盒";
                    }
                    tb.Foreground = fg;
                }
            }
        }

        public void ShowPalette(bool focusSearch = false)
        {
            UpdateTabStyles();
            UpdatePinVisual();
            RebuildContent();
            ResetToast();

            if (!_hasPositioned)
            {
                var work = SystemParameters.WorkArea;
                Left = work.Left + (work.Width - Width) * 0.5;
                Top = work.Top + Math.Max(42.0, work.Height * 0.14);
                _hasPositioned = true;
            }

            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            if (!IsVisible)
            {
                Opacity = 0;
                _popScale.ScaleX = 0.96;
                _popScale.ScaleY = 0.96;
                Show();
                var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                var sx = new DoubleAnimation(0.96, 1.0, TimeSpan.FromMilliseconds(150))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                var sy = new DoubleAnimation(0.96, 1.0, TimeSpan.FromMilliseconds(150))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                BeginAnimation(OpacityProperty, fade);
                _popScale.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
                _popScale.BeginAnimation(ScaleTransform.ScaleYProperty, sy);
            }
            Activate();
            if (_boxReveal != null) _boxReveal.FocusAction();
            else if (focusSearch)
            {
                _searchBox.Focus();
                Keyboard.Focus(_searchBox);
            }
        }

        public void ShowForScreenshot(string query = "")
        {
            _activeTab = "all";
            _searchBox.Text = query ?? "";
            _searchQuery = (query ?? "").Trim();
            _searchPlaceholder.Visibility = string.IsNullOrEmpty(_searchQuery) ? Visibility.Visible : Visibility.Collapsed;
            UpdateTabStyles();
            UpdatePinVisual();
            RebuildContent();
            var work = SystemParameters.WorkArea;
            Left = work.Left + (work.Width - Width) * 0.5;
            Top = work.Top + 60;
            Opacity = 1.0;
            _popScale.ScaleX = 1.0;
            _popScale.ScaleY = 1.0;
            Show();
            UpdateLayout();
        }

        public void ShowGachaForScreenshot()
        {
            _activeTab = "gacha";
            _searchBox.Text = "";
            _searchQuery = "";
            _searchPlaceholder.Visibility = Visibility.Visible;
            if (_ownerPet.Gacha != null && _ownerPet.Gacha.ById.ContainsKey("acc_crown"))
            {
                _lastRolls = new List<GachaRollResult>
                {
                    new GachaRollResult { Item = _ownerPet.Gacha.ById["acc_crown"], IsNew = true, NewCount = 1 },
                    new GachaRollResult { Item = _ownerPet.Gacha.ById["acc_glasses"], IsNew = false, NewCount = 2 }
                };
            }
            UpdateTabStyles();
            UpdatePinVisual();
            RebuildContent();
            var work = SystemParameters.WorkArea;
            Left = work.Left + (work.Width - Width) * 0.5;
            Top = work.Top + 40;
            Opacity = 1.0;
            _popScale.ScaleX = 1.0;
            _popScale.ScaleY = 1.0;
            Show();
            UpdateLayout();
        }

        public void ShowWardrobeForScreenshot(string itemId = null, bool showLayersTab = false)
        {
            _activeTab = "wardrobe";
            _searchBox.Text = "";
            _searchQuery = "";
            _searchPlaceholder.Visibility = Visibility.Visible;
            UpdateTabStyles();
            UpdatePinVisual();
            RebuildContent();
            if (_wardrobe != null)
            {
                if (showLayersTab) _wardrobe.ShowLayersTabForScreenshot();
                else if (!string.IsNullOrEmpty(itemId)) _wardrobe.SelectAccessory(itemId);
                else _wardrobe.ClearSelection();
            }
            var work = SystemParameters.WorkArea;
            Left = work.Left + (work.Width - Width) * 0.5;
            Top = work.Top + 40;
            Opacity = 1.0;
            _popScale.ScaleX = 1.0;
            _popScale.ScaleY = 1.0;
            Show();
            UpdateLayout();
            Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ContextIdle, new Action(() => { }));
            UpdateLayout();
        }

        public void ShowKeyStatsForScreenshot(string deviceMode = "kb")
        {
            _activeTab = "keystats";
            _searchBox.Text = "";
            _searchQuery = "";
            _searchPlaceholder.Visibility = Visibility.Visible;
            _keyStatsUi.DeviceMode = string.IsNullOrEmpty(deviceMode) ? "kb" : deviceMode;
            _keyStatsUi.TodayOnly = false;
            _keyStatsUi.CategoryFilter = "all";
            _keyStatsUi.ShowAllRows = false;
            UpdateTabStyles();
            UpdatePinVisual();
            RebuildContent();
            var work = SystemParameters.WorkArea;
            Left = work.Left + (work.Width - Width) * 0.5;
            Top = work.Top + 40;
            Opacity = 1.0;
            _popScale.ScaleX = 1.0;
            _popScale.ScaleY = 1.0;
            Show();
            UpdateLayout();
        }

        public void ShowSettingsForScreenshot()
        {
            _activeTab = "settings";
            _searchBox.Text = "";
            _searchQuery = "";
            _searchPlaceholder.Visibility = Visibility.Visible;
            UpdateTabStyles();
            UpdatePinVisual();
            RebuildContent();
            var work = SystemParameters.WorkArea;
            Left = work.Left + (work.Width - Width) * 0.5;
            Top = work.Top + 40;
            Opacity = 1.0;
            _popScale.ScaleX = 1.0;
            _popScale.ScaleY = 1.0;
            Show();
            UpdateLayout();
        }

        public void HidePalette()
        {
            CloseBoxReveal(false);
            _dropOverlay.Visibility = Visibility.Collapsed;
            if (IsVisible) Hide();
            if (_contentHost != null) _contentHost.Children.Clear();
            _wardrobe = null;
            _gachaTodayTxt = null;
            _gachaTotalTxt = null;
            _gachaBoxCountTxt = null;
            _gachaChargeTxt = null;
            _gachaChargeFill = null;
        }

        private TextBlock FooterText(string text)
        {
            return new TextBlock { Text = text, FontFamily = UiFont, FontSize = 11.5,
                Foreground = TextMuted, VerticalAlignment = VerticalAlignment.Center };
        }

        private void SetToast(string message, bool isAccent)
        {
            _toastText.Text = message;
            _toastText.ToolTip = message;
            _toastText.Foreground = isAccent ? Accent : TextSecondary;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private void ResetToast()
        {
            _toastTimer.Stop();
            _toastText.Text = "";
            _toastText.ToolTip = null;
        }

        private bool MatchesQuery(params string[] keywords)
        {
            if (string.IsNullOrEmpty(_searchQuery)) return true;
            for (int i = 0; i < keywords.Length; i++)
            {
                if (!string.IsNullOrEmpty(keywords[i]) &&
                    keywords[i].IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        public void RebuildContent()
        {
            _contentHost.Children.Clear();
            _gachaTodayTxt = null;
            _gachaTotalTxt = null;
            _gachaBoxCountTxt = null;
            _gachaChargeTxt = null;
            _gachaChargeFill = null;

            bool searching = !string.IsNullOrEmpty(_searchQuery);
            int totalRendered = 0;

            if (_activeTab == "keystats")
            {
                KeyStatsViewBuilder.Build(_contentHost, _ownerPet.KeyStats, _keyStatsUi, _searchQuery, RebuildContent, _theme);
                return;
            }

            if (!searching && _activeTab == "gacha")
            {
                BuildGachaTab();
                return;
            }
            if (!searching && _activeTab == "wardrobe")
            {
                var cat = _ownerPet.ActiveCat;
                if (cat == null) AddSectionHeader("穿戴", "请先选择一只猫咪");
                else
                {
                    if (_wardrobe == null || _wardrobe.Cat != cat)
                        _wardrobe = new WardrobeView(cat, _ownerPet.Gacha, _ownerPet.RefreshAccessoryVisual, SetToast,
                            () => SelectTab("gacha"), _theme);
                    _contentHost.Children.Add(_wardrobe);
                }
                return;
            }
            if (searching && MatchesQuery("穿戴", "背包", "配件", "饰品", "位置", "缩放", "旋转", "手部", "爪子", "wardrobe"))
            {
                AddSectionHeader("穿戴", "从配件背包选择饰品，调整位置、大小和跟随部位");
                var links = new WrapPanel();
                links.Children.Add(BuildHighlightPill("✦", "打开穿戴页", () => OpenWardrobe()));
                _contentHost.Children.Add(links);
                totalRendered++;
            }

            if (searching && _ownerPet.KeyStats != null && MatchesQuery("排行", "按键排行", "键鼠排行", "鼠标", "里程", "DPI", "统计", "次数", "rank", "stats", "key", "mouse"))
            {
                var jumpWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
                jumpWrap.Children.Add(BuildActionPill("✦", "查看键鼠统计与里程排行", () =>
                {
                    _searchBox.Text = "";
                    SelectTab("keystats");
                }, false));
                AddSectionHeader("键鼠排行与鼠标里程", "键盘按键与鼠标点击/物理里程独立记录");
                _contentHost.Children.Add(jumpWrap);
                totalRendered++;
            }

            // 1. CATS SECTION
            if (searching || _activeTab == "all" || _activeTab == "cat")
            {
                var catsWrap = new WrapPanel { Orientation = Orientation.Horizontal };
                var cats = _ownerPet.PackLib.Cats;
                int count = 0;
                for (int i = 0; i < cats.Count; i++)
                {
                    var cat = cats[i];
                    if (!MatchesQuery(cat.Name, cat.Id, "猫咪", "换猫", "cat")) continue;
                    catsWrap.Children.Add(BuildCatCard(cat));
                    count++;
                }
                if (count > 0)
                {
                    AddSectionHeader("猫咪皮肤", string.Format("共 {0} 只 · 点击即切换", count));
                    _contentHost.Children.Add(catsWrap);
                    if (FeatureFlags.EnableCatCreator && (_activeTab == "cat" || (!searching && _activeTab == "all")))
                    {
                        var studioBar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 4) };
                        studioBar.Children.Add(BuildHighlightPill("✦", "捏一只我的猫（捏猫工坊 · 零成本统一画风）", () => _ownerPet.OpenCatCreator()));
                        _contentHost.Children.Add(studioBar);
                    }
                    totalRendered += count;
                }
            }

            // 2. KEYBOARDS SECTION (Layout selector + Color themes!)
            if (searching || _activeTab == "all" || _activeTab == "kb")
            {
                var layoutWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
                string[,] layouts = new string[,]
                {
                    { "60", "60% 紧凑" },
                    { "68", "68 键（65%）" },
                    { "87", "87 键（TKL）" },
                    { "108", "108 键全尺寸" }
                };
                int layCount = 0;
                for (int i = 0; i < layouts.GetLength(0); i++)
                {
                    string lid = layouts[i, 0];
                    string lname = layouts[i, 1];
                    if (!MatchesQuery(lid, lname, "配列", "键盘", "keyboard", "小键盘")) continue;
                    bool isSel = string.Equals(_ownerPet.Settings.KeyboardLayout, lid, StringComparison.OrdinalIgnoreCase);
                    layoutWrap.Children.Add(BuildLayoutPill(lid, lname, isSel));
                    layCount++;
                }

                var kbWrap = new WrapPanel { Orientation = Orientation.Horizontal };
                var kbs = _ownerPet.PackLib.Keyboards;
                int count = 0;
                for (int i = 0; i < kbs.Count; i++)
                {
                    var kb = kbs[i];
                    if (!MatchesQuery(kb.Name, kb.Id, "键盘", "keyboard", "键帽")) continue;
                    kbWrap.Children.Add(BuildKeyboardCard(kb));
                    count++;
                }
                if (layCount > 0 || count > 0)
                {
                    AddSectionHeader("机械键盘（配列 & 主题）", "60 / 68 / 87 / 108 自由搭配所有配色");
                    if (layCount > 0) _contentHost.Children.Add(layoutWrap);
                    if (count > 0) _contentHost.Children.Add(kbWrap);
                    totalRendered += layCount + count;
                }
            }

            // 3. MICE SECTION
            if (searching || _activeTab == "all" || _activeTab == "mouse")
            {
                var msWrap = new WrapPanel { Orientation = Orientation.Horizontal };
                var mice = _ownerPet.PackLib.Mice;
                int count = 0;
                for (int i = 0; i < mice.Count; i++)
                {
                    var ms = mice[i];
                    if (!MatchesQuery(ms.Name, ms.Id, "鼠标", "mouse")) continue;
                    msWrap.Children.Add(BuildMouseCard(ms));
                    count++;
                }
                if (count > 0)
                {
                    AddSectionHeader("桌面鼠标皮肤", "随屏幕指针实时 2D 滑动");
                    _contentHost.Children.Add(msWrap);
                    totalRendered += count;
                }
            }

            // 4. IMPORT & EXTENSIONS SECTION (5 compact pills fit cleanly on ONE balanced row!)
            if (searching || _activeTab == "all" || _activeTab == "cat" || _activeTab == "kb" || _activeTab == "mouse")
            {
                var extWrap = new WrapPanel { Orientation = Orientation.Horizontal };
                int count = 0;
                if (MatchesQuery("导入皮肤包", "zip", "压缩包", "import", "皮肤"))
                {
                    extWrap.Children.Add(BuildActionPill("＋", "导入 .zip", ImportZipClick, false));
                    count++;
                }
                if (MatchesQuery("导入文件夹", "folder", "import", "皮肤"))
                {
                    extWrap.Children.Add(BuildActionPill("⊞", "导入文件夹", ImportFolderClick, false));
                    count++;
                }
                if (MatchesQuery("热重载", "刷新", "reload", "皮肤"))
                {
                    extWrap.Children.Add(BuildActionPill("↻", "热重载", () =>
                    {
                        string msg = _ownerPet.ReloadAllPacks(showToast: false);
                        RebuildContent();
                        SetToast(msg, true);
                    }, false));
                    count++;
                }
                if (MatchesQuery("打开目录", "packs", "文件夹"))
                {
                    extWrap.Children.Add(BuildActionPill("↗", "打开 packs", () =>
                    {
                        try { Directory.CreateDirectory(_ownerPet.PacksDir); Process.Start("explorer.exe", _ownerPet.PacksDir); } catch { }
                    }, false));
                    count++;
                }
                if (MatchesQuery("指南", "文档", "SKIN_GUIDE", "帮助", "格式"))
                {
                    extWrap.Children.Add(BuildActionPill("≡", "制作指南", () =>
                    {
                        try
                        {
                            string guide = System.IO.Path.Combine(AppPaths.DocsDir, "SKIN_GUIDE.md");
                            if (File.Exists(guide)) Process.Start(guide);
                        }
                        catch { }
                    }, false));
                    count++;
                }
                if (count > 0)
                {
                    AddSectionHeader("皮肤扩展与导入", "支持直接拖入 .zip 或文件夹");
                    _contentHost.Children.Add(extWrap);
                    totalRendered += count;
                }

                // AI Custom Cat Kit V2 + Built-in Cat Creator Studio
                var aiWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
                int aiCount = 0;
                if (FeatureFlags.EnableCatCreator && MatchesQuery("捏猫", "捏脸", "工坊", "自定义猫", "配色", "creator"))
                {
                    aiWrap.Children.Add(BuildHighlightPill("✦", "打开捏猫工坊", () => _ownerPet.OpenCatCreator()));
                    aiCount++;
                }
                if (MatchesQuery("AI", "造猫", "提示词", "复制", "prompt", "自定义猫", "生成"))
                {
                    aiWrap.Children.Add(BuildActionPill("✦", "复制 AI 造猫提示词 V2", CopyAiPromptClick, false));
                    aiCount++;
                }
                if (MatchesQuery("导出", "AI", "提示词", "文件", "md", "参考图", "工具包", "下载"))
                {
                    aiWrap.Children.Add(BuildActionPill("⇣", "导出 AI 造猫工具包 (提示词+参考图)", ExportAiPromptClick, false));
                    aiCount++;
                }
                if (aiCount > 0)
                {
                    if (count == 0) AddSectionHeader("AI 定制我的猫咪", "发给任意 AI + 猫照片 → 直接生成 .zip 与预览网页");
                    _contentHost.Children.Add(aiWrap);
                    totalRendered += aiCount;
                }
            }

            // 5. INTERACTIONS, SETTINGS & ZOOM SLIDER
            if (searching || _activeTab == "all" || _activeTab == "settings")
            {
                var actWrap = new WrapPanel { Orientation = Orientation.Horizontal };
                int actCount = 0;
                if (MatchesQuery("摸摸头", "互动", "pet", "爱心"))
                {
                    actWrap.Children.Add(BuildActionPill("♥", "摸摸头", () =>
                    {
                        _ownerPet.TriggerPet(true);
                        SetToast("已摸摸头 ♥", true);
                    }, false));
                    actCount++;
                }
                if (MatchesQuery("重置位置", "右下角", "reset"))
                {
                    actWrap.Children.Add(BuildActionPill("↘", "重置右下角", () =>
                    {
                        _ownerPet.ResetToBottomRight();
                        SetToast("已将桌宠重置到屏幕右下角", true);
                    }, false));
                    actCount++;
                }
                if (MatchesQuery("重连", "监听", "键盘", "修复", "hook", "rawinput"))
                {
                    actWrap.Children.Add(BuildActionPill("↻", "重连键鼠监听", () =>
                    {
                        _ownerPet.RefreshInputListeners();
                        SetToast("已重新注册 Raw Input 与全局键鼠钩子。", true);
                    }, false));
                    actCount++;
                }
                if (MatchesQuery("管理员", "全屏", "游戏", "兼容", "权限", "admin", "uac"))
                {
                    bool isAdmin = ElevationHelper.IsRunningAsAdministrator();
                    var adminPill = BuildActionPill(
                        isAdmin ? "✓" : "⚡",
                        isAdmin ? "管理员模式运行中" : "管理员重启(兼容全屏游戏)",
                        () =>
                        {
                            if (ElevationHelper.IsRunningAsAdministrator())
                            {
                                _ownerPet.RefreshInputListeners();
                                SetToast("当前已以管理员身份运行，可监听高权限全屏游戏键鼠。", true);
                                return;
                            }
                            string err;
                            if (!_ownerPet.RestartAsAdministrator(out err) && !string.IsNullOrEmpty(err))
                            {
                                SetToast(err, false);
                            }
                        },
                        false);
                    adminPill.ToolTip = isAdmin
                        ? "当前拥有管理员权限，可直接监听以管理员运行的全屏游戏键鼠输入（打强反作弊竞技网游建议改用普通权限并开启「全屏防误报」）。"
                        : "仅适合单机/非强反作弊高权限游戏；若打无畏契约、三角洲、英雄联盟等强反作弊网游，建议保持普通权限并开启下方「全屏防误报」。";
                    actWrap.Children.Add(adminPill);
                    actCount++;
                }
                if (MatchesQuery("退出", "关闭", "quit", "exit"))
                {
                    actWrap.Children.Add(BuildActionPill("⏻", "退出桌宠", () =>
                    {
                        _ownerPet.QuitApp();
                    }, true));
                    actCount++;
                }

                var togWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
                int togCount = 0;
                var st = _ownerPet.Settings;
                if (MatchesQuery("换猫动画", "过场", "骨骼", "handover"))
                {
                    togWrap.Children.Add(BuildTogglePill("换猫过场动画", st.HandoverAnimation, () =>
                    {
                        st.HandoverAnimation = !st.HandoverAnimation;
                        st.Save();
                        RebuildContent();
                    }));
                    togCount++;
                }
                if (MatchesQuery("置顶", "topmost", "悬浮"))
                {
                    togWrap.Children.Add(BuildTogglePill("置顶显示", st.Topmost, () =>
                    {
                        st.Topmost = !st.Topmost;
                        _ownerPet.Topmost = st.Topmost;
                        st.Save();
                        RebuildContent();
                    }));
                    togCount++;
                }
                if (MatchesQuery("隐私模式", "隐藏", "privacy", "键名"))
                {
                    togWrap.Children.Add(BuildTogglePill("隐私模式", st.PrivacyMode, () =>
                    {
                        st.PrivacyMode = !st.PrivacyMode;
                        st.Save();
                        RebuildContent();
                    }));
                    togCount++;
                }
                if (MatchesQuery("后台模式", "隐藏桌宠", "后台统计", "background"))
                {
                    togWrap.Children.Add(BuildTogglePill("后台模式", st.BackgroundMode, () =>
                    {
                        _ownerPet.SetBackgroundMode(!st.BackgroundMode);
                        string hint = !st.BackgroundMode ? "桌宠已恢复显示。" : st.Paused
                            ? "桌宠已隐藏；键鼠同步仍处于暂停状态。"
                            : "桌宠已隐藏，键鼠统计和盲盒照常记录；从托盘可恢复显示。";
                        SetToast(hint, true);
                    }, "隐藏猫咪、键盘和鼠标动画，保留键鼠统计与盲盒进度。"));
                    togCount++;
                }
                if (MatchesQuery("躲避模式", "避让", "遮挡", "dodge"))
                {
                    togWrap.Children.Add(BuildTogglePill("躲避模式", st.DodgeMode, () =>
                    {
                        _ownerPet.SetDodgeMode(!st.DodgeMode);
                        SetToast(st.DodgeMode ? "光标靠近桌宠时会让开，离开原位置后自动返回。" : "桌宠不再自动避让。", true);
                    }, "靠近时移开，离开原位置后返回；可在托盘关闭。"));
                    togCount++;
                }
                if (MatchesQuery("全屏", "全屏自动隐藏", "游戏", "视频", "fullscreen"))
                {
                    togWrap.Children.Add(BuildTogglePill("全屏自动隐藏", st.HideOnFullscreen, () =>
                    {
                        _ownerPet.SetHideOnFullscreen(!st.HideOnFullscreen);
                        SetToast(st.HideOnFullscreen ? "检测到同屏全屏游戏或视频时将自动避让隐藏，退出全屏后恢复。" : "已关闭全屏自动隐藏。", true);
                    }, "同屏运行全屏游戏/视频时自动临时隐藏并降频。"));
                    togCount++;
                }
                if (MatchesQuery("防误报", "反作弊", "全屏", "安全", "游戏", "anticheat", "safe", "pause"))
                {
                    togWrap.Children.Add(BuildTogglePill("全屏防误报", st.PauseOnFullscreen, () =>
                    {
                        _ownerPet.SetPauseOnFullscreen(!st.PauseOnFullscreen);
                        SetToast(st.PauseOnFullscreen
                            ? "已开启全屏防误报：检测到全屏游戏时将自动暂停监听并彻底卸载钩子与 Raw Input，退出全屏后无缝恢复。"
                            : "已关闭全屏防误报：全屏期间将保持后台监听。", true);
                    }, "检测到任意屏幕运行全屏游戏时，彻底卸载键鼠钩子与 Raw Input（适合强反作弊网游，零误报风险），退出全屏后自动恢复。"));
                    togCount++;
                }
                if (MatchesQuery("开机", "自启", "自启动", "startup", "boot"))
                {
                    bool startupOn = StartupManager.IsEnabled();
                    togWrap.Children.Add(BuildTogglePill("开机自启动", startupOn, () =>
                    {
                        bool next = !StartupManager.IsEnabled();
                        bool ok = StartupManager.SetEnabled(next, st.ReadOnlyMode);
                        RebuildContent();
                        SetToast(ok
                            ? (next ? "已开启开机自启动，下次登录 Windows 将自动启动桌宠。" : "已取消开机自启动。")
                            : "修改开机自启动失败，请检查系统安全软件拦截。", ok);
                    }, "写入当前用户启动项，登录 Windows 时自动静默陪伴。"));
                    togCount++;
                }
                if (MatchesQuery("暂停", "同步", "pause"))
                {
                    togWrap.Children.Add(BuildTogglePill("暂停键鼠同步", st.Paused, () =>
                    {
                        st.Paused = !st.Paused;
                        st.Save();
                        RebuildContent();
                    }));
                    togCount++;
                }
                if (MatchesQuery("互动音效", "音效", "摸头", "sound"))
                {
                    togWrap.Children.Add(BuildTogglePill("互动音效", st.InteractionSound, () =>
                    {
                        st.InteractionSound = !st.InteractionSound;
                        st.Save();
                        RebuildContent();
                    }));
                    togCount++;
                }
                if (_ownerPet.Gacha != null && MatchesQuery("计数", "盲盒", "counter", "桌面计数"))
                {
                    togWrap.Children.Add(BuildTogglePill("桌面迷你计数", _ownerPet.Gacha.SaveData.ShowMiniCounter, () =>
                    {
                        _ownerPet.Gacha.SaveData.ShowMiniCounter = !_ownerPet.Gacha.SaveData.ShowMiniCounter;
                        _ownerPet.Gacha.SaveNow();
                        _ownerPet.UpdateGachaHud();
                        RebuildContent();
                    }));
                    togCount++;
                }

                if ((_activeTab == "settings" || searching) &&
                    MatchesQuery("音效", "打字", "轴体", "麻将", "青轴", "红轴", "静电容", "鼠标", "点击", "音量", "回弹", "sound", "clack", "audio", "switch"))
                {
                    AddSectionHeader("键盘与鼠标音效", "多声道混音 · 按下/回弹双段音 · 点击轴体即刻试听");
                    _contentHost.Children.Add(BuildAudioControl(st));
                    totalRendered++;
                }

                if ((_activeTab == "settings" || searching) &&
                    MatchesQuery("主题", "外观", "白天", "夜晚", "透明度", "theme", "appearance", "opacity", "transparency"))
                {
                    AddSectionHeader("主题与透明度", "控制中心与全部弹窗同步");
                    _contentHost.Children.Add(BuildAppearanceControl(st));
                    totalRendered++;
                }

                bool showScale = MatchesQuery("大小", "缩放", "尺寸", "scale", "zoom");
                if (actCount > 0 || togCount > 0 || showScale)
                {
                    AddSectionHeader("快捷互动与偏好设置", "Ctrl+Alt+Space 或悬停点击「✦ 面板」呼出");
                    if (actCount > 0) _contentHost.Children.Add(actWrap);
                    if (togCount > 0) _contentHost.Children.Add(togWrap);
                    if (showScale) _contentHost.Children.Add(BuildScaleControl());
                    totalRendered += actCount + togCount + (showScale ? 1 : 0);
                }

                if ((_activeTab == "settings" || searching) &&
                    MatchesQuery("版本", "更新", "检测版本", "更新版本", "数据目录", "update", "version", "data"))
                {
                    AddSectionHeader("版本与更新", "当前 v" + UpdateManager.CurrentVersion + (AppPaths.IsSeparatedLayout ? " · software / data 独立隔离" : " · 本地便携模式"));
                    _contentHost.Children.Add(BuildVersionUpdateCard());
                    totalRendered++;
                }
            }

            if (totalRendered == 0)
            {
                _contentHost.Children.Add(new TextBlock
                {
                    Text = "未找到匹配「" + _searchQuery + "」的皮肤或功能",
                    FontFamily = UiFont,
                    FontSize = 13.5,
                    Foreground = TextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 32, 0, 32)
                });
            }
        }

        // ===================== KEYBOARD FARM BLIND-BOX & COLLECTION TAB =====================
        private static string FormatGachaCharge(GachaEngine g)
        {
            return string.Format("{0}：{1:N0} / {2:N0}", g.IsStarterBoost ? "新手充能" : "掉落保底进度",
                g.SaveData.ChargeProgress, g.CurrentDropLimit);
        }

        private void BuildGachaTab()
        {
            var g = _ownerPet.Gacha;
            if (g == null) return;
            var sd = g.SaveData;

            // 1. Hero Stats + Charge Bar + Open Actions
            var hero = new Border
            {
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 2, 0, 10),
                Background = _theme.Surface(0x2E0C101A, 0xEAF2EAFB, .72),
                BorderBrush = CardBorder,
                BorderThickness = new Thickness(1)
            };
            var heroStack = new StackPanel();

            var statGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            for (int c = 0; c < 4; c++) statGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _gachaTodayTxt = AddStatTile(statGrid, 0, "今日敲击/点击", sd.TodayCount.ToString("N0"), TextPrimary);
            _gachaTotalTxt = AddStatTile(statGrid, 1, "累计总敲击", g.TotalAllInputs.ToString("N0"), TextPrimary);
            _gachaBoxCountTxt = AddStatTile(statGrid, 2, "待开启盲盒", sd.UnopenedBoxes.ToString(), sd.UnopenedBoxes > 0 ? Accent : TextSecondary);
            AddStatTile(statGrid, 3, "图鉴收集度", g.CollectedUniqueCount + " / " + g.Pool.Count, SecondaryAccent);
            heroStack.Children.Add(statGrid);

            var barHeader = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            barHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            barHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _gachaChargeTxt = new TextBlock
            {
                Text = FormatGachaCharge(g),
                FontFamily = UiFont,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Accent
            };
            Grid.SetColumn(_gachaChargeTxt, 0);
            barHeader.Children.Add(_gachaChargeTxt);

            int toSr = Math.Max(1, g.PitySrLimit - sd.PitySr);
            int toSsr = Math.Max(1, g.PitySsrLimit - sd.PitySsr);
            var pityTxt = new TextBlock
            {
                Text = string.Format("开盒保底：SR+ 还差 {0} 盒 · SSR+ 还差 {1} 盒", toSr, toSsr),
                FontFamily = UiFont,
                FontSize = 10.5,
                Foreground = TextMuted
            };
            Grid.SetColumn(pityTxt, 1);
            barHeader.Children.Add(pityTxt);
            heroStack.Children.Add(barHeader);

            double pct = Math.Max(0.0, Math.Min(1.0, (double)sd.ChargeProgress / Math.Max(1, g.CurrentDropLimit)));
            var barTrack = new Border
            {
                Height = 9,
                CornerRadius = new CornerRadius(4.5),
                Background = _theme.Surface(0x28FFFFFF, 0xFFDCD0EC, .42),
                Margin = new Thickness(0, 0, 0, g.IsStarterBoost ? 12 : 6),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            var fillGrad = _theme.ChargeFill;
            _gachaChargeFill = new Border
            {
                Height = 9,
                Width = Math.Max(4.0, 540.0 * pct),
                HorizontalAlignment = HorizontalAlignment.Left,
                CornerRadius = new CornerRadius(4.5),
                Background = fillGrad
            };
            barTrack.Child = _gachaChargeFill;
            heroStack.Children.Add(barTrack);
            if (!g.IsStarterBoost)
            {
                heroStack.Children.Add(new TextBlock
                {
                    Text = string.Format("每次有效按键或点击独立有 {0} 概率掉盒，第 {1:N0} 次必掉；掉落后重新计数。",
                        g.DropChanceText, g.CurrentDropLimit),
                    FontFamily = UiFont,
                    FontSize = 11,
                    Foreground = TextSecondary,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 9)
                });
            }

            var btnRow = new WrapPanel { Orientation = Orientation.Horizontal };
            if (sd.UnopenedBoxes > 0)
            {
                btnRow.Children.Add(BuildHighlightPill("🎁", "开启 1 盒", () => OpenBlindBoxes(1)));
                if (sd.UnopenedBoxes >= 2)
                {
                    int multi = Math.Min(10, sd.UnopenedBoxes);
                    btnRow.Children.Add(BuildHighlightPill("✨", string.Format("连开 {0} 盒", multi), () => OpenBlindBoxes(multi)));
                }
            }

            btnRow.Children.Add(BuildActionPill("✦", "打开穿戴页", () => OpenWardrobe(), false));

            heroStack.Children.Add(btnRow);
            hero.Child = heroStack;
            _contentHost.Children.Add(hero);

            // 2. Reveal Showcase Banner
            if (_lastRolls != null && _lastRolls.Count > 0)
            {
                int topRarity = 0;
                for (int i = 0; i < _lastRolls.Count; i++)
                {
                    if (_lastRolls[i].Item != null && _lastRolls[i].Item.Rarity > topRarity) topRarity = _lastRolls[i].Item.Rarity;
                }
                Color rc = GachaEngine.RarityColors[topRarity];
                var revealCard = new Border
                {
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(12, 9, 12, 9),
                    Margin = new Thickness(0, 0, 0, 10),
                    Background = Freeze(new SolidColorBrush(Color.FromArgb(38, rc.R, rc.G, rc.B))),
                    BorderBrush = Freeze(new SolidColorBrush(Color.FromArgb(190, rc.R, rc.G, rc.B))),
                    BorderThickness = new Thickness(1.3)
                };
                var revStack = new StackPanel();
                var revHead = new Grid { Margin = new Thickness(0, 0, 0, 6) };
                revHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                revHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var revTitle = new TextBlock
                {
                    Text = "✨ 本次盲盒开出结果（共 " + _lastRolls.Count + " 件）",
                    FontFamily = UiFont,
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = _theme.RarityInk(rc)
                };
                Grid.SetColumn(revTitle, 0);
                revHead.Children.Add(revTitle);
                var hideRev = new TextBlock
                {
                    Text = "收起",
                    FontFamily = UiFont,
                    FontSize = 11,
                    Foreground = TextMuted,
                    Cursor = Cursors.Hand
                };
                hideRev.MouseLeftButtonUp += (s, e) => { _lastRolls = null; RebuildContent(); };
                Grid.SetColumn(hideRev, 1);
                revHead.Children.Add(hideRev);
                revStack.Children.Add(revHead);

                var revWrap = new WrapPanel { Orientation = Orientation.Horizontal };
                for (int i = 0; i < _lastRolls.Count; i++)
                {
                    var rr = _lastRolls[i];
                    if (rr.Item == null) continue;
                    Color ic = GachaEngine.RarityColors[rr.Item.Rarity];
                    var capturedItem = rr.Item;
                    var chip = new Border
                    {
                        CornerRadius = new CornerRadius(9),
                        Padding = new Thickness(9, 5, 9, 5),
                        Margin = new Thickness(0, 0, 7, 6),
                        Background = _theme.Surface(0x8710131C, 0xFFF5EFFD, .58),
                        BorderBrush = Freeze(new SolidColorBrush(Color.FromArgb(175, ic.R, ic.G, ic.B))),
                        BorderThickness = new Thickness(1),
                        Cursor = capturedItem.IsWearable ? Cursors.Hand : Cursors.Arrow,
                        ToolTip = capturedItem.IsWearable ? (rr.AppearanceNumber > 1 ? "已获得外观 #" + rr.AppearanceNumber + " · 点击打开穿戴页，可在背包切换已拥有外观" : "点击立即给猫咪戴上！") : capturedItem.Desc,
                        Child = new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Children =
                            {
                                new TextBlock { Text = capturedItem.Icon, FontFamily = UiFont, FontSize = 14, Foreground = _theme.RarityInk(ic), Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center },
                                new TextBlock
                                {
                                    Text = capturedItem.DisplayName(rr.AppearanceNumber),
                                    FontFamily = UiFont, FontSize = 12, FontWeight = FontWeights.SemiBold,
                                    Foreground = TextPrimary, VerticalAlignment = VerticalAlignment.Center
                                },
                                new TextBlock
                                {
                                    Text = " [" + GachaEngine.RarityShort[capturedItem.Rarity] + "]" + (rr.IsNew ? " NEW!" : ""),
                                    FontFamily = UiFont, FontSize = 10.5, FontWeight = FontWeights.Bold,
                                    Foreground = _theme.RarityInk(ic), VerticalAlignment = VerticalAlignment.Center
                                }
                            }
                        }
                    };
                    if (capturedItem.IsWearable)
                    {
                        int capturedApp = rr.AppearanceNumber;
                        chip.MouseLeftButtonUp += (s, e) => OpenWardrobe(capturedItem.Id, capturedApp);
                    }
                    revWrap.Children.Add(chip);
                }
                revStack.Children.Add(revWrap);
                revealCard.Child = revStack;
                _contentHost.Children.Add(revealCard);
            }

            // 3. Filterable Collection Gallery (show ONLY unlocked items)
            AddSectionHeader("收藏品与可佩戴饰品图鉴", "仅展示已解锁条目 · 点击饰品查看已解锁模板");
            var filterWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            string[,] filters = new string[,]
            {
                { "all", "全部" }, { "wear", "可佩戴饰品" },
                { "4", "UR" }, { "3", "SSR" }, { "2", "SR" }, { "1", "R" }, { "0", "N" }
            };
            for (int i = 0; i < filters.GetLength(0); i++)
            {
                string fk = filters[i, 0];
                string fl = filters[i, 1];
                bool act = (_gachaFilter == fk);
                var fp = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(9, 3, 9, 3),
                    Margin = new Thickness(0, 0, 6, 4),
                    Background = act ? CardActiveBg : CardBg,
                    BorderBrush = act ? CardActiveBorder : CardBorder,
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand,
                    Child = new TextBlock
                    {
                        Text = fl,
                        FontFamily = UiFont,
                        FontSize = 11,
                        FontWeight = act ? FontWeights.Bold : FontWeights.Normal,
                        Foreground = act ? Accent : TextSecondary
                    }
                };
                fp.MouseLeftButtonUp += (s, e) => { _gachaFilter = fk; RebuildContent(); };
                filterWrap.Children.Add(fp);
            }
            _contentHost.Children.Add(filterWrap);

            var galleryWrap = new WrapPanel { Orientation = Orientation.Horizontal };
            var sorted = new List<GachaItem>(g.Pool);
            sorted.Sort((a, b) =>
            {
                int rc = b.Rarity.CompareTo(a.Rarity);
                if (rc != 0) return rc;
                return b.IsWearable.CompareTo(a.IsWearable);
            });

            for (int i = 0; i < sorted.Count; i++)
            {
                var item = sorted[i];
                if (_gachaFilter == "wear" && !item.IsWearable) continue;
                if (_gachaFilter != "all" && _gachaFilter != "wear" && item.Rarity.ToString() != _gachaFilter) continue;

                int owned = g.GetCount(item.Id);
                if (owned <= 0) continue;
                bool worn = item.IsWearable && g.IsEquipped(item.Id);
                galleryWrap.Children.Add(BuildGachaItemCard(item, owned, worn));
            }
            if (galleryWrap.Children.Count == 0)
            {
                _contentHost.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(16, 18, 16, 18),
                    Margin = new Thickness(0, 2, 0, 8),
                    Background = CardBg,
                    BorderBrush = CardBorder,
                    BorderThickness = new Thickness(1),
                    Child = new TextBlock
                    {
                        Text = "该分类下暂无已解锁条目，继续敲击键鼠开启盲盒解锁吧",
                        FontFamily = UiFont,
                        FontSize = 12,
                        Foreground = TextMuted,
                        HorizontalAlignment = HorizontalAlignment.Center
                    }
                });
            }
            else
            {
                _contentHost.Children.Add(galleryWrap);
            }
        }

        private TextBlock AddStatTile(Grid parent, int col, string label, string val, Brush valBrush)
        {
            var tile = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(col == 0 ? 0 : 6, 0, 0, 0),
                Background = CardBg,
                BorderBrush = CardBorder,
                BorderThickness = new Thickness(1)
            };
            var st = new StackPanel();
            st.Children.Add(new TextBlock { Text = label, FontFamily = UiFont, FontSize = 10.5, Foreground = TextMuted });
            var valTb = new TextBlock
            {
                Text = val,
                FontFamily = UiFont,
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = valBrush,
                Margin = new Thickness(0, 2, 0, 0)
            };
            st.Children.Add(valTb);
            tile.Child = st;
            Grid.SetColumn(tile, col);
            parent.Children.Add(tile);
            return valTb;
        }

        private Border BuildGachaItemCard(GachaItem item, int owned, bool worn)
        {
            bool unlocked = (owned > 0);
            Color rc = GachaEngine.RarityColors[item.Rarity];
            var card = new Border
            {
                Width = 178,
                Height = 62,
                Margin = new Thickness(0, 0, 10, 8),
                Padding = new Thickness(9, 7, 9, 7),
                CornerRadius = new CornerRadius(11),
                Background = worn ? CardActiveBg : (unlocked ? Freeze(new SolidColorBrush(Color.FromArgb(26, rc.R, rc.G, rc.B))) : _theme.Surface(0x0EFFFFFF, 0xEAF9F5FE, .62)),
                BorderBrush = worn ? CardActiveBorder : (unlocked ? Freeze(new SolidColorBrush(Color.FromArgb(145, rc.R, rc.G, rc.B))) : CardBorder),
                BorderThickness = new Thickness(worn ? 1.5 : 1.0),
                Cursor = (unlocked && item.IsWearable) ? Cursors.Hand : Cursors.Arrow,
                ToolTip = unlocked ? item.Desc : ("尚未解锁 · " + GachaEngine.RarityLabels[item.Rarity] + (item.IsWearable ? "（可佩戴饰品）" : ""))
            };

            var row = new DockPanel { LastChildFill = true };
            var iconBox = new Border
            {
                Width = 38,
                Height = 38,
                CornerRadius = new CornerRadius(9),
                Background = _theme.Solid(0x870E1119, 0xFFEDE3F7),
                Margin = new Thickness(0, 0, 9, 0),
                Child = new TextBlock
                {
                    Text = unlocked ? item.Icon : "?",
                    FontFamily = UiFont,
                    FontSize = unlocked ? 19 : 16,
                    FontWeight = FontWeights.Bold,
                    Foreground = unlocked ? _theme.RarityInk(rc) : TextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            DockPanel.SetDock(iconBox, Dock.Left);
            row.Children.Add(iconBox);

            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock
            {
                Text = unlocked ? item.Name : "？？？",
                FontFamily = UiFont,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = worn ? Accent : (unlocked ? TextPrimary : TextMuted),
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            string sub = GachaEngine.RarityShort[item.Rarity];
            var gachaRef = _ownerPet.Gacha;
            if (unlocked)
            {
                sub += " · ×" + owned;
                if (item.IsWearable && gachaRef != null)
                {
                    int tplCount = 0;
                    foreach (int num in item.Variants == null ? new int[] { 1 } : item.Variants.Numbers)
                    {
                        if (gachaRef.GetAppearanceCount(item.Id, num) > 0) tplCount++;
                    }
                    int wornApp = gachaRef.GetEquippedAppearance(item.Id);
                    if (worn && wornApp > 0) sub += " · #" + wornApp + " ✓";
                    else sub += " · " + Math.Max(1, tplCount) + " 模板";
                }
            }
            else if (item.IsWearable)
            {
                sub += " · 可佩戴";
            }
            info.Children.Add(new TextBlock
            {
                Text = sub,
                FontFamily = UiFont,
                FontSize = 10,
                Foreground = unlocked ? _theme.RarityInk(rc) : TextMuted,
                Margin = new Thickness(0, 3, 0, 0)
            });
            row.Children.Add(info);
            card.Child = row;

            if (unlocked && item.IsWearable)
            {
                var captured = item;
                card.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                card.MouseLeftButtonUp += (s, e) => { e.Handled = true; OpenAccessoryTemplates(captured); };
            }
            return card;
        }

        private void OpenBlindBoxes(int count)
        {
            var g = _ownerPet.Gacha;
            if (_boxReveal != null || g == null || g.Pool.Count == 0 || count <= 0 || g.SaveData.UnopenedBoxes <= 0) return;
            int amount = Math.Min(count, g.SaveData.UnopenedBoxes);
            _focusBeforeReveal = Keyboard.FocusedElement;
            _dropOverlay.Visibility = Visibility.Collapsed;
            UpdateLayout();
            Height = Math.Max(ActualHeight, 440);
            SizeToContent = SizeToContent.Manual;

            _boxReveal = new GachaRevealView(_theme, amount, () =>
            {
                var rolls = g.OpenBoxes(amount);
                if (rolls.Count != 0)
                {
                    _lastRolls = rolls;
                    _ownerPet.UpdateGachaHud();
                    UpdateTabStyles();
                    RebuildContent();
                }
                else SetToast("未能开启盲盒。", false);
                return rolls;
            }, roll =>
            {
                if (!g.EquipAccessory(roll.Item.Id, roll.AppearanceNumber)) return;
                _ownerPet.RefreshAccessoryVisual();
                RebuildContent();
                }, roll => g.IsEquipped(roll.Item.Id, roll.AppearanceNumber),
                () => CloseBoxReveal(true));
            _mainStack.IsEnabled = false;
            _mainStack.Visibility = Visibility.Hidden;
            _frameGrid.Children.Add(_boxReveal);
            _boxReveal.FocusAction();
        }

        internal void ShowRevealForScreenshot(List<GachaRollResult> sampleRolls, bool showOpened)
        {
            CloseBoxReveal(false);
            ShowGachaForScreenshot();
            Height = Math.Max(ActualHeight, 440);
            SizeToContent = SizeToContent.Manual;
            var g = _ownerPet.Gacha;
            _boxReveal = new GachaRevealView(_theme, sampleRolls != null ? sampleRolls.Count : 1,
                () => sampleRolls ?? new List<GachaRollResult>(),
                roll => { },
                roll => g != null && g.IsEquipped(roll.Item.Id, roll.AppearanceNumber),
                () => CloseBoxReveal(false));
            _mainStack.IsEnabled = false;
            _mainStack.Visibility = Visibility.Hidden;
            _frameGrid.Children.Add(_boxReveal);
            if (showOpened && sampleRolls != null && sampleRolls.Count > 0)
            {
                _boxReveal.ShowResultForScreenshot(sampleRolls);
            }
            UpdateLayout();
        }

        internal void CloseRevealForScreenshot()
        {
            CloseBoxReveal(false);
            UpdateLayout();
        }

        private void CloseBoxReveal(bool restoreFocus)
        {
            if (_boxReveal == null) return;
            _frameGrid.Children.Remove(_boxReveal);
            _boxReveal = null;
            _mainStack.Visibility = Visibility.Visible;
            _mainStack.IsEnabled = true;
            Height = double.NaN;
            SizeToContent = SizeToContent.Height;
            var previous = _focusBeforeReveal as UIElement;
            _focusBeforeReveal = null;
            if (restoreFocus && (previous == null || !previous.IsVisible || !previous.Focus())) _searchBox.Focus();
        }

        private void AddSectionHeader(string title, string subtitle)
        {
            var row = new DockPanel
            {
                Margin = new Thickness(2, _contentHost.Children.Count == 0 ? 2 : 9, 2, 6)
            };
            var t = new TextBlock
            {
                Text = title,
                FontFamily = UiFont,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = TextSecondary
            };
            DockPanel.SetDock(t, Dock.Left);
            row.Children.Add(t);

            var sub = new TextBlock
            {
                Text = subtitle,
                FontFamily = UiFont,
                FontSize = 11,
                Foreground = TextMuted,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            row.Children.Add(sub);
            _contentHost.Children.Add(row);
        }

        private Border BuildCatCard(CatPack cat)
        {
            bool active = string.Equals(_ownerPet.SelectedCatId, cat.Id, StringComparison.OrdinalIgnoreCase);

            var card = new Border
            {
                Width = 178,
                Height = 68,
                Margin = new Thickness(0, 0, 10, 8),
                Padding = new Thickness(10, 8, 10, 8),
                CornerRadius = new CornerRadius(12),
                Background = active ? CardActiveBg : CardBg,
                BorderBrush = active ? CardActiveBorder : CardBorder,
                BorderThickness = new Thickness(active ? 1.4 : 1.0),
                Cursor = Cursors.Hand
            };

            var row = new DockPanel { LastChildFill = true };

            // Miniature cat portrait preview inside consistent dark frosted avatar well
            var avatarBox = new Border
            {
                Width = 46,
                Height = 46,
                CornerRadius = new CornerRadius(11),
                Background = _theme.Solid(0xA50E1118, 0xFFEDE3F7),
                BorderBrush = _theme.Solid(0x2EFFFFFF, 0xFFD8CBE9),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 10, 0),
                ClipToBounds = true
            };
            double thumbSz = 66.0 * Math.Max(1.0, cat.Scale);
            double thumbLeft = (46.0 - thumbSz) * 0.5;
            double thumbTop = (cat.Scale > 1.03) ? -2.0 : -4.0;
            var thumbCanvas = new Canvas { Width = 46, Height = 46 };
            var bodyThumb = new Image
            {
                Source = cat.ThumbBackBody ?? cat.BackBody,
                Width = thumbSz,
                Height = thumbSz,
                Stretch = Stretch.Uniform
            };
            Canvas.SetLeft(bodyThumb, thumbLeft);
            Canvas.SetTop(bodyThumb, thumbTop);
            var headThumb = new Image
            {
                Source = cat.ThumbHead ?? cat.HeadHappy ?? cat.HeadBlink ?? cat.HeadOpen,
                Width = thumbSz,
                Height = thumbSz,
                Stretch = Stretch.Uniform
            };
            Canvas.SetLeft(headThumb, thumbLeft);
            Canvas.SetTop(headThumb, thumbTop);
            RenderOptions.SetBitmapScalingMode(bodyThumb, BitmapScalingMode.HighQuality);
            RenderOptions.SetBitmapScalingMode(headThumb, BitmapScalingMode.HighQuality);
            thumbCanvas.Children.Add(bodyThumb);
            thumbCanvas.Children.Add(headThumb);
            avatarBox.Child = thumbCanvas;
            DockPanel.SetDock(avatarBox, Dock.Left);
            row.Children.Add(avatarBox);

            bool isCustom = !string.Equals(cat.Id, "agou", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(cat.Id, "chenpi", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(cat.Id, "kafei", StringComparison.OrdinalIgnoreCase);

            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock
            {
                Text = cat.Name + (active ? " ✓" : ""),
                FontFamily = UiFont,
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = active ? Accent : TextPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, isCustom ? 16 : 0, 0)
            });
            row.Children.Add(info);

            var cardGrid = new Grid();
            cardGrid.Children.Add(row);

            if (isCustom)
            {
                var delBtn = new Border
                {
                    Width = 18,
                    Height = 18,
                    CornerRadius = new CornerRadius(6),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, -3, -3, 0),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    ToolTip = "删除此自定义猫咪皮肤",
                    Child = new TextBlock
                    {
                        Text = "✕",
                        FontFamily = UiFont,
                        FontSize = 10,
                        Foreground = TextMuted,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                delBtn.MouseEnter += (s, e) =>
                {
                    delBtn.Background = DangerHoverBg;
                    var tb = delBtn.Child as TextBlock;
                    if (tb != null) tb.Foreground = TextPrimary;
                };
                delBtn.MouseLeave += (s, e) =>
                {
                    delBtn.Background = Brushes.Transparent;
                    var tb = delBtn.Child as TextBlock;
                    if (tb != null) tb.Foreground = TextMuted;
                };
                delBtn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                delBtn.MouseLeftButtonUp += (s, e) =>
                {
                    e.Handled = true;
                    bool confirmed = FrostedConfirmDialog.ShowConfirm(
                        this,
                        _theme,
                        "确认删除猫咪皮肤",
                        "确定要删除自定义猫咪皮肤「" + cat.Name + "」（" + cat.Id + "）吗？\n删除后将移除该皮肤文件夹且无法恢复。",
                        "确认删除",
                        "取消");
                    if (confirmed)
                    {
                        string msg;
                        bool ok = _ownerPet.DeleteCustomCatPack(cat.Id, out msg);
                        RebuildContent();
                        SetToast(msg, ok);
                    }
                    Activate();
                };
                cardGrid.Children.Add(delBtn);
            }

            card.Child = cardGrid;
            card.MouseEnter += (s, e) => { if (!active) card.Background = CardHoverBg; };
            card.MouseLeave += (s, e) => { if (!active) card.Background = CardBg; };
            card.MouseLeftButtonUp += (s, e) =>
            {
                _ownerPet.SwitchCatPack(cat.Id);
                RebuildContent();
                SetToast("已切换猫咪：" + cat.Name, true);
            };
            return card;
        }

        private Border BuildLayoutPill(string layoutId, string label, bool active)
        {
            var pill = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(11, 5, 11, 5),
                Margin = new Thickness(0, 0, 8, 6),
                Background = active ? CardActiveBg : CardBg,
                BorderBrush = active ? CardActiveBorder : CardBorder,
                BorderThickness = new Thickness(active ? 1.3 : 1.0),
                Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = label + (active ? " ✓" : ""),
                    FontFamily = UiFont,
                    FontSize = 11.5,
                    FontWeight = active ? FontWeights.Bold : FontWeights.Medium,
                    Foreground = active ? Accent : TextSecondary
                }
            };
            pill.MouseEnter += (s, e) => { if (!active) pill.Background = CardHoverBg; };
            pill.MouseLeave += (s, e) => { if (!active) pill.Background = CardBg; };
            pill.MouseLeftButtonUp += (s, e) =>
            {
                _ownerPet.ApplyKeyboardLayout(layoutId, saveSetting: true);
                RebuildContent();
                SetToast("已切换键盘配列：" + label, true);
            };
            return pill;
        }

        private Border BuildKeyboardCard(KeyboardPack kb)
        {
            bool active = (_ownerPet.ActiveKeyboard != null &&
                string.Equals(_ownerPet.ActiveKeyboard.Id, kb.Id, StringComparison.OrdinalIgnoreCase));

            var card = new Border
            {
                Width = 178,
                Height = 60,
                Margin = new Thickness(0, 0, 10, 8),
                Padding = new Thickness(10, 8, 10, 8),
                CornerRadius = new CornerRadius(12),
                Background = active ? CardActiveBg : CardBg,
                BorderBrush = active ? CardActiveBorder : CardBorder,
                BorderThickness = new Thickness(active ? 1.4 : 1.0),
                Cursor = Cursors.Hand
            };

            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };

            // Mini keyboard visual color swatch!
            var swatchFrame = new Border
            {
                Height = 18,
                CornerRadius = new CornerRadius(5),
                Background = Freeze(new SolidColorBrush(kb.BaseFill)),
                BorderBrush = Freeze(new SolidColorBrush(kb.BaseStroke)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(3, 2, 3, 2),
                Margin = new Thickness(0, 0, 0, 6)
            };
            var keysRow = new StackPanel { Orientation = Orientation.Horizontal };
            keysRow.Children.Add(MakeMiniKeyCap(kb.AccentBg, 18));
            keysRow.Children.Add(MakeMiniKeyCap(kb.KeyBg, 16));
            keysRow.Children.Add(MakeMiniKeyCap(kb.KeyBg, 16));
            keysRow.Children.Add(MakeMiniKeyCap(kb.LitBg, 22));
            keysRow.Children.Add(MakeMiniKeyCap(kb.KeyBg, 16));
            keysRow.Children.Add(MakeMiniKeyCap(kb.KeyBg, 16));
            keysRow.Children.Add(MakeMiniKeyCap(kb.AccentBg, 26));
            swatchFrame.Child = keysRow;
            stack.Children.Add(swatchFrame);

            stack.Children.Add(new TextBlock
            {
                Text = kb.Name + (active ? " ✓" : ""),
                FontFamily = UiFont,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = active ? Accent : TextPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            card.Child = stack;
            card.MouseEnter += (s, e) => { if (!active) card.Background = CardHoverBg; };
            card.MouseLeave += (s, e) => { if (!active) card.Background = CardBg; };
            card.MouseLeftButtonUp += (s, e) =>
            {
                _ownerPet.ApplyKeyboardPack(kb, saveSetting: true);
                RebuildContent();
                SetToast("已切换键盘主题：" + kb.Name, true);
            };
            return card;
        }

        private static Border MakeMiniKeyCap(Color c, double w)
        {
            return new Border
            {
                Width = w,
                Height = 11,
                CornerRadius = new CornerRadius(2.5),
                Background = Freeze(new SolidColorBrush(c)),
                Margin = new Thickness(0, 0, 3, 0)
            };
        }

        private Border BuildMouseCard(MousePack ms)
        {
            bool active = (_ownerPet.ActiveMouse != null &&
                string.Equals(_ownerPet.ActiveMouse.Id, ms.Id, StringComparison.OrdinalIgnoreCase));

            var card = new Border
            {
                Width = 178,
                Height = 56,
                Margin = new Thickness(0, 0, 10, 8),
                Padding = new Thickness(10, 6, 10, 6),
                CornerRadius = new CornerRadius(12),
                Background = active ? CardActiveBg : CardBg,
                BorderBrush = active ? CardActiveBorder : CardBorder,
                BorderThickness = new Thickness(active ? 1.4 : 1.0),
                Cursor = Cursors.Hand
            };

            var row = new DockPanel { LastChildFill = true };
            var imgBox = new Border
            {
                Width = 38,
                Height = 38,
                CornerRadius = new CornerRadius(9),
                Background = _theme.Surface(0x1EFFFFFF, 0xFFEDE4F6, .58),
                Margin = new Thickness(0, 0, 10, 0),
                Child = new Image
                {
                    Source = ms.Sprite,
                    Width = 32,
                    Height = 32,
                    Stretch = Stretch.Uniform
                }
            };
            RenderOptions.SetBitmapScalingMode(imgBox.Child, BitmapScalingMode.HighQuality);
            DockPanel.SetDock(imgBox, Dock.Left);
            row.Children.Add(imgBox);

            row.Children.Add(new TextBlock
            {
                Text = ms.Name + (active ? " ✓" : ""),
                FontFamily = UiFont,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = active ? Accent : TextPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            card.Child = row;
            card.MouseEnter += (s, e) => { if (!active) card.Background = CardHoverBg; };
            card.MouseLeave += (s, e) => { if (!active) card.Background = CardBg; };
            card.MouseLeftButtonUp += (s, e) =>
            {
                _ownerPet.ApplyMousePack(ms, saveSetting: true);
                RebuildContent();
                SetToast("已切换鼠标皮肤：" + ms.Name, true);
            };
            return card;
        }

        private Border BuildHighlightPill(string icon, string label, Action onClick)
        {
            var bg = _theme.Solid(0x2EFFCE66, 0xFFF0E4FD);
            var hover = _theme.Solid(0x4AFFCE66, 0xFFE6D5FA);
            var pill = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 7, 13, 7),
                Margin = new Thickness(0, 0, 8, 8),
                Background = bg,
                BorderBrush = CardActiveBorder,
                BorderThickness = new Thickness(1.2),
                Cursor = Cursors.Hand,
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = icon,
                            FontFamily = UiFont,
                            FontSize = 13,
                            FontWeight = FontWeights.Bold,
                            Foreground = Accent,
                            Margin = new Thickness(0, 0, 6, 0),
                            VerticalAlignment = VerticalAlignment.Center
                        },
                        new TextBlock
                        {
                            Text = label,
                            FontFamily = UiFont,
                            FontSize = 12.5,
                            FontWeight = FontWeights.Bold,
                            Foreground = Accent,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    }
                }
            };
            pill.MouseEnter += (s, e) => pill.Background = hover;
            pill.MouseLeave += (s, e) => pill.Background = bg;
            pill.MouseLeftButtonUp += (s, e) => onClick();
            return pill;
        }

        private Border BuildActionPill(string icon, string label, Action onClick, bool isDanger)
        {
            var pill = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(11, 7, 12, 7),
                Margin = new Thickness(0, 0, 8, 8),
                Background = CardBg,
                BorderBrush = isDanger ? DangerBorder : CardBorder,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = icon,
                            FontFamily = UiFont,
                            FontSize = 13,
                            FontWeight = FontWeights.Bold,
                            Foreground = isDanger ? _theme.Solid(0xFFFF848C, 0xFFA32247) : Accent,
                            Margin = new Thickness(0, 0, 6, 0),
                            VerticalAlignment = VerticalAlignment.Center
                        },
                        new TextBlock
                        {
                            Text = label,
                            FontFamily = UiFont,
                            FontSize = 12.5,
                            FontWeight = FontWeights.Medium,
                            Foreground = isDanger ? _theme.Solid(0xFFFF949A, 0xFF92324A) : TextPrimary,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    }
                }
            };
            pill.MouseEnter += (s, e) => pill.Background = isDanger ? DangerHoverBg : CardHoverBg;
            pill.MouseLeave += (s, e) => pill.Background = CardBg;
            pill.MouseLeftButtonUp += (s, e) => onClick();
            return pill;
        }

        private Border BuildTogglePill(string label, bool isOn, Action onToggle, string description = null)
        {
            var dot = new Ellipse
            {
                Width = 8,
                Height = 8,
                Fill = isOn ? SecondaryAccent : _theme.Solid(0x5AB4BED2, 0xFF9B87B2),
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var pill = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 6, 12, 6),
                Margin = new Thickness(0, 0, 8, 8),
                Background = isOn ? _theme.Surface(0x2658D6FF, 0xFFEFE6FA, .58) : CardBg,
                BorderBrush = isOn ? _theme.Solid(0x9158D6FF, 0xFFB390DB) : CardBorder,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        dot,
                        new TextBlock
                        {
                            Text = label,
                            FontFamily = UiFont,
                            FontSize = 12,
                            Foreground = isOn ? TextPrimary : TextSecondary,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    }
                }
            };
            pill.MouseEnter += (s, e) => { if (!isOn) pill.Background = CardHoverBg; };
            pill.MouseLeave += (s, e) => { if (!isOn) pill.Background = CardBg; };
            if (description != null) pill.ToolTip = description;
            pill.MouseLeftButtonUp += (s, e) => onToggle();
            return pill;
        }

        private Border BuildAudioControl(AppSettings settings)
        {
            var box = new Border
            {
                CornerRadius = new CornerRadius(11), Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 10), Background = CardBg,
                BorderBrush = CardBorder, BorderThickness = new Thickness(1)
            };
            var panel = new StackPanel();

            // Row 1: Independent sound toggles
            var toggleRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            toggleRow.Children.Add(BuildTogglePill("键盘打字音效", settings.TypingSound, () =>
            {
                settings.TypingSound = !settings.TypingSound;
                settings.Save();
                if (settings.TypingSound) _ownerPet.PreviewTypingSwitch(settings.TypingSoundProfile);
                RebuildContent();
            }));
            toggleRow.Children.Add(BuildTogglePill("抬键回弹音", settings.TypingKeyUpSound, () =>
            {
                settings.TypingKeyUpSound = !settings.TypingKeyUpSound;
                settings.Save();
                RebuildContent();
            }));
            toggleRow.Children.Add(BuildTogglePill("鼠标微动音效", settings.MouseClickSound, () =>
            {
                settings.MouseClickSound = !settings.MouseClickSound;
                settings.Save();
                if (settings.MouseClickSound) _ownerPet.PreviewMouseClick();
                RebuildContent();
            }));
            panel.Children.Add(toggleRow);

            // Row 2: 4 Classic Mechanical Switch presets (click to switch & preview immediately!)
            var switchGrid = new Grid { Margin = new Thickness(0, 2, 0, 8) };
            for (int i = 0; i < KeyboardAudioEngine.Profiles.Length; i++)
            {
                switchGrid.ColumnDefinitions.Add(new ColumnDefinition());
            }
            string activeId = KeyboardAudioEngine.NormalizeProfileId(settings.TypingSoundProfile);
            for (int i = 0; i < KeyboardAudioEngine.Profiles.Length; i++)
            {
                var prof = KeyboardAudioEngine.Profiles[i];
                var chipStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                chipStack.Children.Add(new TextBlock
                {
                    Text = prof.Name,
                    FontFamily = UiFont,
                    FontSize = 11.8,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                chipStack.Children.Add(new TextBlock
                {
                    Text = prof.Tagline,
                    FontFamily = UiFont,
                    FontSize = 9.5,
                    Opacity = 0.72,
                    Margin = new Thickness(0, 1, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Center
                });

                var rb = new RadioButton
                {
                    Style = ControlCenterTheme.EditorStyle("ThemeChoice"),
                    Content = chipStack,
                    IsChecked = (prof.Id == activeId),
                    GroupName = "TypingSwitchProfile",
                    Padding = new Thickness(6, 6, 6, 6),
                    Margin = new Thickness(i == 0 ? 0 : 3, 0, i == KeyboardAudioEngine.Profiles.Length - 1 ? 0 : 3, 0),
                    ToolTip = prof.Name + " — " + prof.Tagline + "（点击切换并试听）"
                };
                string capturedId = prof.Id;
                rb.Checked += (s, e) =>
                {
                    settings.TypingSoundProfile = capturedId;
                    settings.Save();
                    _ownerPet.PreviewTypingSwitch(capturedId);
                };
                rb.PreviewMouseLeftButtonDown += (s, e) =>
                {
                    if (rb.IsChecked == true)
                    {
                        _ownerPet.PreviewTypingSwitch(capturedId);
                    }
                };
                Grid.SetColumn(rb, i);
                switchGrid.Children.Add(rb);
            }
            panel.Children.Add(switchGrid);

            // Row 3: Master volume slider + preview button
            var volRow = new DockPanel();
            var label = new TextBlock
            {
                Text = "键鼠音量", FontFamily = UiFont, FontSize = 12,
                Foreground = TextSecondary, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            volRow.Children.Add(label);

            var previewBtn = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(9, 4, 9, 4),
                Margin = new Thickness(8, 0, 0, 0),
                Background = CardActiveBg,
                BorderBrush = CardActiveBorder,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "试听", FontFamily = UiFont, FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold, Foreground = Accent
                }
            };
            previewBtn.MouseLeftButtonUp += (s, e) =>
            {
                _ownerPet.PreviewTypingSwitch(settings.TypingSoundProfile);
                e.Handled = true;
            };
            DockPanel.SetDock(previewBtn, Dock.Right);
            volRow.Children.Add(previewBtn);

            var valText = new TextBlock
            {
                Text = settings.TypingSoundVolume + "%", FontFamily = UiFont, FontSize = 12.5,
                FontWeight = FontWeights.Bold, Foreground = Accent, Width = 38,
                TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(valText, Dock.Right);
            volRow.Children.Add(valText);

            var slider = new Slider
            {
                Style = ControlCenterTheme.EditorStyle("AdjustmentSlider"),
                Minimum = 0, Maximum = 100, Value = settings.TypingSoundVolume,
                IsSnapToTickEnabled = true, TickFrequency = 1, SmallChange = 2, LargeChange = 10,
                IsMoveToPointEnabled = true, ToolTip = "调节键盘打字音效与鼠标微动音效的音量"
            };
            AutomationProperties.SetName(slider, "键鼠音效音量");
            slider.ValueChanged += (s, e) =>
            {
                settings.TypingSoundVolume = (int)Math.Round(e.NewValue);
                valText.Text = settings.TypingSoundVolume + "%";
                _ownerPet.ApplyAudioSettings();
                settings.Save();
            };
            volRow.Children.Add(slider);
            panel.Children.Add(volRow);

            box.Child = panel;
            return box;
        }

        private Border BuildAppearanceControl(AppSettings settings)
        {
            var box = new Border
            {
                CornerRadius = new CornerRadius(11), Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 10), Background = CardBg,
                BorderBrush = CardBorder, BorderThickness = new Thickness(1)
            };
            var panel = new StackPanel();
            var themes = new Grid();
            themes.ColumnDefinitions.Add(new ColumnDefinition());
            themes.ColumnDefinitions.Add(new ColumnDefinition());
            var day = BuildThemeChoice("☀  白天", settings.UseDayTheme);
            day.Margin = new Thickness(0, 0, 4, 0);
            var night = BuildThemeChoice("☾  夜晚", !settings.UseDayTheme);
            night.Margin = new Thickness(4, 0, 0, 0);
            Grid.SetColumn(night, 1);
            themes.Children.Add(day);
            themes.Children.Add(night);
            day.Checked += (s, e) => SetDayTheme(true);
            night.Checked += (s, e) => SetDayTheme(false);
            panel.Children.Add(themes);

            var row = new DockPanel { Margin = new Thickness(0, 7, 0, 0) };
            var label = new TextBlock { Text = "窗口透明度", FontFamily = UiFont, FontSize = 12,
                Foreground = TextSecondary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            row.Children.Add(label);
            var value = new TextBlock { Text = settings.WindowTransparency + "%", FontFamily = UiFont, FontSize = 12.5,
                FontWeight = FontWeights.Bold, Foreground = Accent, Width = 40, TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(value, Dock.Right);
            row.Children.Add(value);
            var slider = new Slider
            {
                Style = ControlCenterTheme.EditorStyle("AdjustmentSlider"), Minimum = 0,
                Maximum = AppSettings.MaxWindowTransparency, Value = settings.WindowTransparency,
                IsSnapToTickEnabled = true, TickFrequency = 1, SmallChange = 1, LargeChange = 5,
                IsMoveToPointEnabled = true, ToolTip = "0% 为不透明；数值越高，越能看到后面的窗口。"
            };
            AutomationProperties.SetName(slider, "控制中心透明度");
            slider.ValueChanged += (s, e) =>
            {
                settings.WindowTransparency = (int)Math.Round(e.NewValue);
                _theme.SetTransparency(settings.WindowTransparency);
                value.Text = settings.WindowTransparency + "%";
                _ownerPet.SyncSecondaryWindowThemes();
                settings.Save();
            };
            row.Children.Add(slider);
            panel.Children.Add(row);
            box.Child = panel;
            return box;
        }

        private RadioButton BuildThemeChoice(string label, bool selected)
        {
            return new RadioButton
            {
                Style = ControlCenterTheme.EditorStyle("ThemeChoice"), Content = label, IsChecked = selected,
                GroupName = "ControlCenterAppearance", FontFamily = UiFont, FontSize = 12, FontWeight = FontWeights.SemiBold
            };
        }

        private void SetDayTheme(bool day)
        {
            var settings = _ownerPet.Settings;
            if (settings.UseDayTheme == day) return;
            settings.UseDayTheme = day;
            _theme.Apply(day, settings.WindowTransparency);
            _ownerPet.SyncSecondaryWindowThemes();
            settings.Save();
        }

        private Border BuildScaleControl()
        {
            var box = new Border
            {
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 4, 0, 2),
                Background = CardBg,
                BorderBrush = CardBorder,
                BorderThickness = new Thickness(1)
            };
            var row = new DockPanel { LastChildFill = true };

            var valText = new TextBlock
            {
                Text = Math.Round(_ownerPet.Settings.Scale * 100.0) + "%",
                FontFamily = UiFont,
                FontSize = 12.5,
                FontWeight = FontWeights.Bold,
                Foreground = Accent,
                Width = 44,
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };

            var title = new TextBlock
            {
                Text = "桌宠尺寸",
                FontFamily = UiFont,
                FontSize = 12,
                Foreground = TextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            DockPanel.SetDock(title, Dock.Left);
            row.Children.Add(title);

            // Quick preset buttons
            var presets = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 0, 0) };
            double[] presetVals = { 0.30, 0.75, 1.0, 1.25 };
            Slider slider = null;
            for (int i = 0; i < presetVals.Length; i++)
            {
                double pv = presetVals[i];
                var b = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(7, 3, 7, 3),
                    Margin = new Thickness(4, 0, 0, 0),
                    Background = _theme.Surface(0x18FFFFFF, 0xFFE8EEE7, .44),
                    Cursor = Cursors.Hand,
                    Child = new TextBlock
                    {
                        Text = Math.Round(pv * 100) + "%",
                        FontFamily = UiFont,
                        FontSize = 11,
                        Foreground = TextSecondary
                    }
                };
                b.MouseEnter += (s, e) => b.Background = CardHoverBg;
                b.MouseLeave += (s, e) => b.Background = _theme.Surface(0x18FFFFFF, 0xFFE8EEE7, .44);
                b.MouseLeftButtonUp += (s, e) =>
                {
                    _ownerPet.SetScale(pv, anchorBottomCenter: true, showBadge: true);
                    if (slider != null) slider.Value = pv;
                    valText.Text = Math.Round(pv * 100) + "%";
                };
                presets.Children.Add(b);
            }
            DockPanel.SetDock(presets, Dock.Right);
            row.Children.Add(presets);

            DockPanel.SetDock(valText, Dock.Right);
            row.Children.Add(valText);

            slider = new Slider
            {
                Style = ControlCenterTheme.EditorStyle("AdjustmentSlider"),
                Minimum = 0.30,
                Maximum = 2.20,
                Value = _ownerPet.Settings.Scale,
                SmallChange = 0.05,
                LargeChange = 0.15,
                VerticalAlignment = VerticalAlignment.Center
            };
            slider.ValueChanged += (s, e) =>
            {
                if (!slider.IsLoaded) return;
                double v = Math.Round(e.NewValue, 2);
                valText.Text = Math.Round(v * 100) + "%";
                _ownerPet.SetScale(v, anchorBottomCenter: true, showBadge: true);
            };
            row.Children.Add(slider);

            box.Child = row;
            return box;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool OpenClipboard(IntPtr hWndNewOwner);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseClipboard();

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EmptyClipboard();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GlobalLock(IntPtr hMem);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalUnlock(IntPtr hMem);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GlobalFree(IntPtr hMem);

        private static bool TrySetClipboardTextRobust(string text)
        {
            // 1. Try WinForms Clipboard with built-in retry (handles transient locks from uTools/WeChat/RDP)
            try
            {
                WinForms.Clipboard.SetDataObject(text, true, 8, 35);
                return true;
            }
            catch { }

            // 2. Fallback: raw Win32 CF_UNICODETEXT with retry (bypasses OLE CLIPBRD_E_CANT_OPEN!)
            const uint CF_UNICODETEXT = 13;
            const uint GMEM_MOVEABLE = 0x0002;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                if (OpenClipboard(IntPtr.Zero))
                {
                    IntPtr hGlobal = IntPtr.Zero;
                    try
                    {
                        EmptyClipboard();
                        int bytes = (text.Length + 1) * 2;
                        hGlobal = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)bytes);
                        if (hGlobal != IntPtr.Zero)
                        {
                            IntPtr ptr = GlobalLock(hGlobal);
                            if (ptr != IntPtr.Zero)
                            {
                                try { Marshal.Copy(text.ToCharArray(), 0, ptr, text.Length); Marshal.WriteInt16(ptr, text.Length * 2, 0); }
                                finally { GlobalUnlock(hGlobal); }
                                if (SetClipboardData(CF_UNICODETEXT, hGlobal) != IntPtr.Zero)
                                {
                                    hGlobal = IntPtr.Zero; // Owned by OS now
                                    return true;
                                }
                            }
                        }
                    }
                    finally
                    {
                        if (hGlobal != IntPtr.Zero) GlobalFree(hGlobal);
                        CloseClipboard();
                    }
                }
                Thread.Sleep(35);
            }
            return false;
        }

        private void CopyAiPromptClick()
        {
            try
            {
                string promptPath = System.IO.Path.Combine(AppPaths.DocsDir, "AI_CAT_PROMPT.md");
                if (!File.Exists(promptPath))
                {
                    SetToast("未找到 AI_CAT_PROMPT.md 文件", false);
                    return;
                }
                string text = File.ReadAllText(promptPath, System.Text.Encoding.UTF8);
                if (TrySetClipboardTextRobust(text))
                {
                    SetToast("已复制 V2 造猫提示词！建议点右侧「导出工具包」把参考图与猫照片一起发给豆包/GPT", true);
                }
                else
                {
                    SetToast("剪贴板正被其他软件持续占用，请点右侧「导出 AI 造猫工具包」直接发送文件", false);
                }
            }
            catch (Exception ex)
            {
                SetToast("复制失败：" + ex.Message, false);
            }
        }

        private void ExportAiPromptClick()
        {
            try
            {
                string promptPath = System.IO.Path.Combine(AppPaths.DocsDir, "AI_CAT_PROMPT.md");
                string refPath = System.IO.Path.Combine(AppPaths.DocsDir, "AI_STYLE_REFERENCE.png");
                if (!File.Exists(promptPath))
                {
                    SetToast("未找到 AI_CAT_PROMPT.md 文件", false);
                    return;
                }
                using (var dlg = new WinForms.FolderBrowserDialog())
                {
                    dlg.Description = "选择保存位置（将自动创建「AI_造猫工具包」文件夹，含 V2 提示词 + 官方视觉参考图）";
                    dlg.SelectedPath = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    if (dlg.ShowDialog() == WinForms.DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
                    {
                        string kitDir = System.IO.Path.Combine(dlg.SelectedPath, "AI_造猫工具包");
                        Directory.CreateDirectory(kitDir);
                        File.Copy(promptPath, System.IO.Path.Combine(kitDir, "AI_CAT_PROMPT.md"), true);
                        bool hasRef = File.Exists(refPath);
                        if (hasRef)
                        {
                            File.Copy(refPath, System.IO.Path.Combine(kitDir, "AI_STYLE_REFERENCE.png"), true);
                        }
                        try { Process.Start("explorer.exe", "\"" + kitDir + "\""); } catch { }
                        SetToast(hasRef
                            ? "已导出「AI_造猫工具包」(提示词 + 参考图)！把这 2 个文件 + 猫照片一起发给 AI 即可"
                            : "已导出提示词到「AI_造猫工具包」！把文件 + 猫照片一起发给 AI 即可", true);
                    }
                }
            }
            catch (Exception ex)
            {
                SetToast("导出失败：" + ex.Message, false);
            }
            Activate();
        }

        private void ImportZipClick()
        {
            using (var dlg = new WinForms.OpenFileDialog())
            {
                dlg.Title = "选择要导入的猫咪 / 键盘 / 鼠标皮肤压缩包 (.zip)";
                dlg.Filter = "皮肤压缩包 (*.zip)|*.zip|所有文件 (*.*)|*.*";
                if (dlg.ShowDialog() == WinForms.DialogResult.OK)
                {
                    RunImport(dlg.FileName);
                }
            }
            Activate();
        }

        private void ImportFolderClick()
        {
            using (var dlg = new WinForms.FolderBrowserDialog())
            {
                dlg.Description = "选择包含 cat.json / keyboard.json / mouse.json 的皮肤文件夹";
                if (dlg.ShowDialog() == WinForms.DialogResult.OK)
                {
                    RunImport(dlg.SelectedPath);
                }
            }
            Activate();
        }

        private void OnDragEnterOver(object sender, DragEventArgs e)
        {
            if (_boxReveal != null)
            {
                e.Effects = DragDropEffects.None;
                e.Handled = true;
                return;
            }
            if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                _dropOverlay.Visibility = Visibility.Visible;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        }

        private void OnDropPack(object sender, DragEventArgs e)
        {
            _dropOverlay.Visibility = Visibility.Collapsed;
            e.Handled = true;
            if (_boxReveal != null || e.Data == null || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null || paths.Length == 0) return;
            for (int i = 0; i < paths.Length; i++)
            {
                RunImport(paths[i]);
            }
        }

        private Border BuildVersionUpdateCard()
        {
            var box = new Border
            {
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 2, 0, 8),
                Background = CardBg,
                BorderBrush = CardBorder,
                BorderThickness = new Thickness(1)
            };
            var stack = new StackPanel();

            string status = !string.IsNullOrEmpty(_updateStatusText)
                ? _updateStatusText
                : (_lastUpdateCheck != null && !string.IsNullOrEmpty(_lastUpdateCheck.Summary)
                    ? _lastUpdateCheck.Summary
                    : "可将新版 .zip 直接拖入窗口自动校验升级，或点下方按钮检测/选择本地更新包（个人 data 数据 100% 保留）。");

            stack.Children.Add(new TextBlock
            {
                Text = status,
                FontFamily = UiFont,
                FontSize = 11.5,
                Foreground = (_lastUpdateCheck != null && _lastUpdateCheck.HasUpdate) ? Accent : TextSecondary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            });

            var btnRow = new WrapPanel { Orientation = Orientation.Horizontal };
            btnRow.Children.Add(BuildActionPill("🔍", _isUpdateBusy ? "处理中..." : "检测版本", OnCheckVersionClick, false));

            bool hasOnlineUpdate = _lastUpdateCheck != null && _lastUpdateCheck.HasUpdate && !string.IsNullOrEmpty(_lastUpdateCheck.DownloadUrl);
            btnRow.Children.Add(BuildHighlightPill("⬆", hasOnlineUpdate ? ("更新到 v" + _lastUpdateCheck.LatestVersion) : "更新版本（选 .zip）", OnUpdateVersionClick));

            btnRow.Children.Add(BuildActionPill("📂", "打开数据目录", () =>
            {
                try
                {
                    AppPaths.EnsureDataDirs();
                    Process.Start("explorer.exe", AppPaths.DataDir);
                }
                catch { }
            }, false));

            stack.Children.Add(btnRow);
            box.Child = stack;
            return box;
        }

        private void OnCheckVersionClick()
        {
            if (_isUpdateBusy) return;
            _isUpdateBusy = true;
            _updateStatusText = "正在检测最新版本...";
            RebuildContent();
            SetToast("正在检测最新发行版...", true);

            UpdateManager.CheckLatestAsync(res =>
            {
                Dispatcher.BeginInvoke((Action)(() =>
                {
                    _isUpdateBusy = false;
                    _lastUpdateCheck = res;
                    _updateStatusText = null;
                    RebuildContent();
                    SetToast(res.Summary, res.Success);
                }));
            });
        }

        private void OnUpdateVersionClick()
        {
            if (_isUpdateBusy) return;

            bool hasOnline = _lastUpdateCheck != null && _lastUpdateCheck.HasUpdate && !string.IsNullOrEmpty(_lastUpdateCheck.DownloadUrl);
            if (hasOnline)
            {
                bool useOnline = FrostedConfirmDialog.ShowConfirm(
                    this,
                    _theme,
                    "发现新版本 v" + _lastUpdateCheck.LatestVersion,
                    "检测到新版本 v" + _lastUpdateCheck.LatestVersion + "（当前 v" + UpdateManager.CurrentVersion + "）。\n点击「在线下载更新」将自动下载校验并仅替换 software 程序目录，data 中的个人存档与自制皮肤 100% 保留。\n（如未翻墙下载不便，可点取消并直接把本地新版 .zip 拖入窗口升级）",
                    "在线下载更新",
                    "选择本地 .zip");
                if (useOnline)
                {
                    StartOnlineUpdateDownload(_lastUpdateCheck.DownloadUrl, _lastUpdateCheck.LatestVersion);
                    return;
                }
            }

            // Pick a local .zip update package (works 100% offline without VPN!)
            using (var dlg = new WinForms.OpenFileDialog())
            {
                dlg.Title = "选择 RagdollClack 更新包 (.zip)";
                dlg.Filter = "更新压缩包 (*.zip)|*.zip|所有文件 (*.*)|*.*";
                dlg.CheckFileExists = true;
                if (dlg.ShowDialog() == WinForms.DialogResult.OK)
                {
                    var upd = UpdateManager.InspectZipForUpdate(dlg.FileName);
                    if (!upd.IsUpdatePackage)
                    {
                        SetToast("该 .zip 不是软件更新包（如为皮肤包，可直接拖入窗口导入）", false);
                    }
                    else
                    {
                        HandleUpdateZip(dlg.FileName, upd, deleteZipOnFinish: false);
                    }
                }
            }
            Activate();
        }

        private void StartOnlineUpdateDownload(string url, string targetVer)
        {
            _isUpdateBusy = true;
            _updateStatusText = "正在下载 v" + targetVer + " 更新包（0%）...";
            RebuildContent();
            SetToast("正在下载更新包 v" + targetVer + "...", true);

            UpdateManager.DownloadZipAsync(
                url,
                pct =>
                {
                    Dispatcher.BeginInvoke((Action)(() =>
                    {
                        _updateStatusText = "正在下载 v" + targetVer + " 更新包（" + pct + "%）...";
                        SetToast(_updateStatusText, true);
                    }));
                },
                (zipPath, err) =>
                {
                    Dispatcher.BeginInvoke((Action)(() =>
                    {
                        _isUpdateBusy = false;
                        _updateStatusText = null;
                        RebuildContent();
                        if (!string.IsNullOrEmpty(err) || string.IsNullOrEmpty(zipPath))
                        {
                            SetToast(err ?? "在线下载更新失败", false);
                            return;
                        }
                        var upd = UpdateManager.InspectZipForUpdate(zipPath);
                        HandleUpdateZip(zipPath, upd, deleteZipOnFinish: true);
                    }));
                });
        }

        private void HandleUpdateZip(string zipPath, UpdateZipValidation upd, bool deleteZipOnFinish)
        {
            if (upd == null || !upd.IsValid)
            {
                string msg = (upd != null && !string.IsNullOrEmpty(upd.ErrorMessage)) ? upd.ErrorMessage : "更新包校验失败";
                SetToast(msg, false);
                if (deleteZipOnFinish) { try { File.Delete(zipPath); } catch { } }
                return;
            }

            string curVer = UpdateManager.CurrentVersion;
            string pkgVer = upd.PackageVersion ?? "未知版本";
            int cmp = UpdateManager.CompareVersions(pkgVer, curVer);
            string verHint = cmp > 0
                ? string.Format("v{0} → v{1}（新版本）", curVer, pkgVer)
                : (cmp == 0
                    ? string.Format("v{0} → v{1}（同版本修复/重装）", curVer, pkgVer)
                    : string.Format("v{0} → v{1}（版本低于当前）", curVer, pkgVer));

            bool confirmed = FrostedConfirmDialog.ShowConfirm(
                this,
                _theme,
                "更新包校验通过 · 确认升级",
                "已验证为完整的 RagdollClack 程序更新包：" + verHint + "\n\n即将自动替换 software 程序与内置资源并重启桌宠。\ndata 目录中的个人配置、盲盒收集、键鼠统计与自制猫咪将 100% 保留。",
                "立即无损升级",
                "取消");
            if (!confirmed)
            {
                if (deleteZipOnFinish) { try { File.Delete(zipPath); } catch { } }
                SetToast("已取消版本更新", true);
                return;
            }

            string err;
            bool ok = UpdateManager.StageAndLaunchUpgrade(zipPath, upd, _ownerPet.QuitApp, out err, deleteZipOnFinish ? zipPath : null);
            if (!ok)
            {
                SetToast(err ?? "启动更新器失败", false);
                if (deleteZipOnFinish) { try { File.Delete(zipPath); } catch { } }
            }
        }

        private void RunImport(string path)
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path) && path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                var upd = UpdateManager.InspectZipForUpdate(path);
                if (upd.IsUpdatePackage)
                {
                    HandleUpdateZip(path, upd, deleteZipOnFinish: false);
                    return;
                }
            }
            var res = _ownerPet.ImportPackPath(path, showDialog: false);
            if (res == null) return;
            RebuildContent();
            SetToast(res.Message, res.Success);
        }
    }
}
