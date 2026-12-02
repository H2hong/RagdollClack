using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using WinForms = System.Windows.Forms;

namespace RagdollClack
{
    internal sealed class CatCreatorWindow : Window
    {
        private readonly PetWindow _ownerPet;
        private readonly Action _onSavedCallback;
        private readonly ControlCenterTheme _theme;
        private readonly DropShadowEffect _shellShadow;
        private CatRecipe _recipe;
        private readonly Random _rng = new Random();

        private string _previewMode = "open"; // "open", "blink", "happy"
        private string _activeColorSlot = "base"; // "base", "mark", "mark2", "ruff", "eyeL", "eyeR", "nose"

        // Live preview elements (640x640 logical space scaled inside Viewbox)
        private readonly Canvas _stageCanvas;
        private readonly Image _pvBackBody;
        private readonly System.Windows.Shapes.Path _pvArmLStroke;
        private readonly System.Windows.Shapes.Path _pvArmRStroke;
        private readonly System.Windows.Shapes.Path _pvArmL;
        private readonly System.Windows.Shapes.Path _pvArmR;
        private readonly Image _pvPawL;
        private readonly Image _pvPawR;
        private readonly Canvas _pvEyeLayer;
        private readonly Image _pvHead;
        private TranslateTransform _pvPupilL;
        private TranslateTransform _pvPupilR;

        // Photo eyedropper reference
        private BitmapSource _refPhotoBmp;
        private Image _refPhotoImg;
        private TextBlock _refPhotoHint;
        private TextBlock _eyedropTargetLabel;
        private PhotoEyedropperWindow _eyedropWin;

        // Dynamic controls
        private TextBox _nameBox;
        private TextBox _idBox;
        private StackPanel _controlsHost;
        private TextBlock _footerToast;

        private static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI, Segoe UI");
        private Brush ShellBg { get { return _theme.Panel; } }
        private Brush ShellBorder { get { return _theme.Solid(0x44FFFFFF, 0xFFCCBDE0); } }
        private Brush CardBg { get { return _theme.Card; } }
        private Brush CardHoverBg { get { return _theme.CardHover; } }
        private Brush CardActiveBg { get { return _theme.CardSelected; } }
        private Brush CardBorder { get { return _theme.CardEdge; } }
        private Brush CardActiveBorder { get { return _theme.SelectedEdge; } }
        private Brush DividerBrush { get { return _theme.Solid(0x1CFFFFFF, 0xFFDCD2E8); } }
        private Brush TextPrimary { get { return _theme.Text; } }
        private Brush TextSecondary { get { return _theme.TextSoft; } }
        private Brush TextMuted { get { return _theme.TextMuted; } }
        private Brush AccentGold { get { return _theme.Accent; } }
        private Brush AccentCyan { get { return _theme.Solid(0xFF76E0FF, 0xFF28729A); } }
        private Brush DangerText { get { return _theme.Solid(0xFFFF828C, 0xFFB33246); } }
        private Brush FooterBg { get { return _theme.Surface(0x2E000000, 0xDCECE6F0, 0.45); } }
        private Brush InputBg { get { return _theme.Surface(0x3C080A10, 0xEAFFFFFF, 0.40); } }
        private Brush PhotoBoxBg { get { return _theme.Surface(0x6E0A0C12, 0xDCEBE6F0, 0.45); } }
        private Brush UploadBg { get { return _theme.Surface(0x2876E0FF, 0xFFE3EFF7, 0.45); } }
        private Brush UploadBorder { get { return _theme.Solid(0x8C76E0FF, 0xFF7FB3D1); } }
        private Brush PrimaryHoverBg { get { return _theme.Surface(0x42FFCE66, 0xFFD4E4D7, 0.45); } }
        private Brush SwatchEdge { get { return _theme.Solid(0x91FFFFFF, 0xB06B746E); } }
        private Brush CloseHoverBg { get { return _theme.Solid(0x91E04852, 0xFFEBC8CF); } }

        private static readonly Color[] FurSwatches =
        {
            Color.FromRgb(254, 251, 246), // 纯白奶油
            Color.FromRgb(248, 232, 206), // 香草奶黄
            Color.FromRgb(248, 202, 134), // 奶油大橘
            Color.FromRgb(226, 142, 68),  // 深橘姜黄
            Color.FromRgb(186, 126, 84),  // 焦糖奶茶
            Color.FromRgb(126, 100, 84),  // 海豹深棕
            Color.FromRgb(198, 204, 214), // 银渐层灰
            Color.FromRgb(142, 154, 170), // 英短雾蓝
            Color.FromRgb(86, 90, 102),   // 蓝灰深炭
            Color.FromRgb(48, 48, 56),    // 玄猫纯黑
            Color.FromRgb(244, 174, 178), // 樱花粉鼻
            Color.FromRgb(228, 122, 132), // 珊瑚桃粉
            Color.FromRgb(92, 166, 236),  // 宝石蓝瞳
            Color.FromRgb(116, 204, 118), // 翡翠绿瞳
            Color.FromRgb(234, 178, 58),  // 琥珀金瞳
            Color.FromRgb(176, 128, 236)  // 梦幻紫瞳
        };

        private static T Freeze<T>(T f) where T : Freezable { f.Freeze(); return f; }

        public CatCreatorWindow(PetWindow ownerPet, Action onSavedCallback)
        {
            _ownerPet = ownerPet;
            _onSavedCallback = onSavedCallback;
            var st = ownerPet != null ? ownerPet.Settings : null;
            _theme = new ControlCenterTheme(
                st != null && st.UseDayTheme,
                st != null ? st.WindowTransparency : AppSettings.DefaultWindowTransparency);
            _recipe = CatCreatorPresets.GetAll()[0].Recipe.Clone();

            Title = "✨ 捏猫工坊 · 自定义我的专属小猫";
            Width = 890;
            Height = 690;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            ShowInTaskbar = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var shadowHost = new Border
            {
                Padding = new Thickness(20),
                Background = Brushes.Transparent
            };

            _shellShadow = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 26,
                ShadowDepth = 8,
                Opacity = _theme.IsDay ? 0.28 : 0.56
            };
            var shell = new Border
            {
                CornerRadius = new CornerRadius(18),
                Background = ShellBg,
                BorderBrush = ShellBorder,
                BorderThickness = new Thickness(1.1),
                Effect = _shellShadow
            };

            var rootDock = new DockPanel { LastChildFill = true };

            // ===== 1. TITLE BAR =====
            var titleBar = new Border
            {
                Padding = new Thickness(18, 12, 14, 10),
                BorderBrush = DividerBrush,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Background = Brushes.Transparent
            };
            titleBar.MouseLeftButtonDown += (s, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed) { try { DragMove(); } catch { } }
            };
            var titleGrid = new Grid();
            titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new TextBlock
            {
                Text = "✦ 捏猫工坊",
                FontFamily = UiFont, FontSize = 15, FontWeight = FontWeights.Bold,
                Foreground = AccentGold, VerticalAlignment = VerticalAlignment.Center
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = " · 100% 官方统一画风 · 支持上传照片吸色 · 生成标准皮肤包 & 导出 .zip",
                FontFamily = UiFont, FontSize = 11.5,
                Foreground = TextMuted, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 1, 0, 0)
            });
            Grid.SetColumn(titleStack, 0);
            titleGrid.Children.Add(titleStack);

            var closeBtn = new Border
            {
                Width = 28, Height = 26, CornerRadius = new CornerRadius(8),
                Background = Brushes.Transparent, Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = "✕", FontFamily = UiFont, FontSize = 12.5, Foreground = TextSecondary,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                }
            };
            closeBtn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            closeBtn.MouseEnter += (s, e) => closeBtn.Background = CloseHoverBg;
            closeBtn.MouseLeave += (s, e) => closeBtn.Background = Brushes.Transparent;
            closeBtn.MouseLeftButtonUp += (s, e) => { e.Handled = true; Close(); };
            Grid.SetColumn(closeBtn, 1);
            titleGrid.Children.Add(closeBtn);

            titleBar.Child = titleGrid;
            DockPanel.SetDock(titleBar, Dock.Top);
            rootDock.Children.Add(titleBar);

            // ===== 2. BOTTOM ACTION FOOTER =====
            var footer = new Border
            {
                Padding = new Thickness(18, 10, 18, 12),
                BorderBrush = DividerBrush,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Background = FooterBg,
                CornerRadius = new CornerRadius(0, 0, 18, 18)
            };
            var footGrid = new Grid();
            footGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _footerToast = new TextBlock
            {
                Text = "提示：在左侧移动鼠标可测试 360° 活眼追随；捏完可直接保存启用或导出 .zip 分享",
                FontFamily = UiFont, FontSize = 11.5, Foreground = TextMuted,
                VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(_footerToast, 0);
            footGrid.Children.Add(_footerToast);

            var footBtns = new StackPanel { Orientation = Orientation.Horizontal };
            var zipBtn = MakeActionBtn("📦 导出 .zip 分享包", false, OnExportZipClick);
            zipBtn.Margin = new Thickness(10, 0, 8, 0);
            var saveBtn = MakeActionBtn("💾 保存并立即启用", true, OnSaveAndApplyClick);
            footBtns.Children.Add(zipBtn);
            footBtns.Children.Add(saveBtn);
            Grid.SetColumn(footBtns, 1);
            footGrid.Children.Add(footBtns);

            footer.Child = footGrid;
            DockPanel.SetDock(footer, Dock.Bottom);
            rootDock.Children.Add(footer);

            // ===== 3. MAIN 2-COLUMN BODY =====
            var bodyGrid = new Grid { Margin = new Thickness(16, 12, 16, 10) };
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(334) });
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // --- LEFT COLUMN: LIVE STAGE + EYEDROPPER ---
            var leftStack = new StackPanel();

            var stageFrame = new Border
            {
                Width = 330, Height = 330, CornerRadius = new CornerRadius(16),
                Background = _theme.Preview,
                BorderBrush = CardBorder, BorderThickness = new Thickness(1),
                ClipToBounds = true
            };

            _stageCanvas = new Canvas { Width = 640, Height = 640 };
            _pvBackBody = new Image { Width = 640, Height = 640 };
            RenderOptions.SetBitmapScalingMode(_pvBackBody, BitmapScalingMode.HighQuality);
            _stageCanvas.Children.Add(_pvBackBody);

            // Subtle reference keyboard outline at Y=525..625
            var kbPoly = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(175, 525), new Point(544, 525), new Point(566, 625), new Point(153, 625)
                },
                Fill = _theme.Solid(0xC3242832, 0xB8DED7E6),
                Stroke = _theme.Solid(0x5FFFFFFF, 0xFF9C91AD),
                StrokeThickness = 2
            };
            _stageCanvas.Children.Add(kbPoly);

            _pvArmLStroke = new System.Windows.Shapes.Path { StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            _pvArmRStroke = new System.Windows.Shapes.Path { StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            _pvArmL = new System.Windows.Shapes.Path { StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            _pvArmR = new System.Windows.Shapes.Path { StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            _stageCanvas.Children.Add(_pvArmLStroke);
            _stageCanvas.Children.Add(_pvArmRStroke);
            _stageCanvas.Children.Add(_pvArmL);
            _stageCanvas.Children.Add(_pvArmR);

            _pvPawL = new Image();
            _pvPawR = new Image();
            RenderOptions.SetBitmapScalingMode(_pvPawL, BitmapScalingMode.HighQuality);
            RenderOptions.SetBitmapScalingMode(_pvPawR, BitmapScalingMode.HighQuality);
            _stageCanvas.Children.Add(_pvPawL);
            _stageCanvas.Children.Add(_pvPawR);

            _pvEyeLayer = new Canvas { Width = 640, Height = 640, IsHitTestVisible = false };
            _stageCanvas.Children.Add(_pvEyeLayer);

            _pvHead = new Image { Width = 640, Height = 640 };
            RenderOptions.SetBitmapScalingMode(_pvHead, BitmapScalingMode.HighQuality);
            _stageCanvas.Children.Add(_pvHead);

            var vb = new Viewbox { Child = _stageCanvas, Stretch = Stretch.Uniform };
            stageFrame.Child = vb;
            stageFrame.MouseMove += OnStageMouseMove;
            leftStack.Children.Add(stageFrame);

            // Preview expression toggle bar
            var pvBar = new Grid { Margin = new Thickness(0, 8, 0, 10) };
            for (int i = 0; i < 4; i++) pvBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            AddSmallStageBtn(pvBar, 0, "睁眼", () => { _previewMode = "open"; RefreshPreview(); });
            AddSmallStageBtn(pvBar, 1, "眨眼", () => { _previewMode = "blink"; RefreshPreview(); });
            AddSmallStageBtn(pvBar, 2, "开心", () => { _previewMode = "happy"; RefreshPreview(); });
            AddSmallStageBtn(pvBar, 3, "🎲 随机", RandomizeRecipe);
            leftStack.Children.Add(pvBar);

            // Photo Reference & Eyedropper Card
            var photoCard = new Border
            {
                CornerRadius = new CornerRadius(13),
                Background = CardBg,
                BorderBrush = CardBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 8, 10, 8)
            };
            var pStack = new StackPanel();
            var pHead = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            pHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _eyedropTargetLabel = new TextBlock
            {
                Text = "照片吸色 → 目标：底毛色",
                FontFamily = UiFont, FontSize = 11.5, FontWeight = FontWeights.SemiBold,
                Foreground = AccentCyan, VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_eyedropTargetLabel, 0);
            pHead.Children.Add(_eyedropTargetLabel);

            var pBtns = new StackPanel { Orientation = Orientation.Horizontal };
            var zoomBtn = new Border
            {
                CornerRadius = new CornerRadius(7), Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 5, 0),
                Background = CardActiveBg,
                BorderBrush = CardActiveBorder,
                BorderThickness = new Thickness(1), Cursor = Cursors.Hand,
                Child = new TextBlock { Text = "🔍 放大吸色", FontFamily = UiFont, FontSize = 11, Foreground = AccentGold, FontWeight = FontWeights.Bold }
            };
            zoomBtn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            zoomBtn.MouseLeftButtonUp += (s, e) => { e.Handled = true; OpenPhotoEyedropper(); };
            pBtns.Children.Add(zoomBtn);

            var uploadBtn = new Border
            {
                CornerRadius = new CornerRadius(7), Padding = new Thickness(8, 3, 8, 3),
                Background = UploadBg,
                BorderBrush = UploadBorder,
                BorderThickness = new Thickness(1), Cursor = Cursors.Hand,
                Child = new TextBlock { Text = "上传猫照片", FontFamily = UiFont, FontSize = 11, Foreground = AccentCyan, FontWeight = FontWeights.SemiBold }
            };
            uploadBtn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            uploadBtn.MouseLeftButtonUp += (s, e) => { e.Handled = true; OnUploadPhotoClick(); };
            pBtns.Children.Add(uploadBtn);
            Grid.SetColumn(pBtns, 1);
            pHead.Children.Add(pBtns);
            pStack.Children.Add(pHead);

            var photoBox = new Border
            {
                Height = 128, CornerRadius = new CornerRadius(9),
                Background = PhotoBoxBg,
                BorderBrush = DividerBrush, BorderThickness = new Thickness(1),
                ClipToBounds = true, Cursor = Cursors.Hand
            };
            var photoGrid = new Grid();
            _refPhotoHint = new TextBlock
            {
                Text = "点击「上传猫照片」\n载入后可点击照片打开【放大吸色窗口】滚轮放大精准取色",
                FontFamily = UiFont, FontSize = 11, Foreground = TextMuted,
                TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _refPhotoImg = new Image { Stretch = Stretch.Uniform, Visibility = Visibility.Collapsed };
            photoGrid.Children.Add(_refPhotoHint);
            photoGrid.Children.Add(_refPhotoImg);
            photoBox.Child = photoGrid;
            photoBox.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            photoBox.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                if (_refPhotoBmp == null) OnUploadPhotoClick();
                else OpenPhotoEyedropper();
            };
            pStack.Children.Add(photoBox);
            photoCard.Child = pStack;
            leftStack.Children.Add(photoCard);

            Closed += (s, e) =>
            {
                if (_eyedropWin != null) { try { _eyedropWin.Close(); } catch { } _eyedropWin = null; }
            };

            Grid.SetColumn(leftStack, 0);
            bodyGrid.Children.Add(leftStack);

            // --- RIGHT COLUMN: SCROLLABLE CONTROLS ---
            var rightHost = new Grid();
            var scroller = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(0, 0, 2, 18)
            };
            _controlsHost = new StackPanel();
            scroller.Content = _controlsHost;
            rightHost.Children.Add(scroller);

            var bottomFade = new Border
            {
                Height = 24, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
                Background = _theme.ScrollFade,
                Child = new TextBlock
                {
                    Text = "▾ 滚轮下滑调整更多细节", FontFamily = UiFont, FontSize = 10, Foreground = TextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, 2)
                }
            };
            scroller.ScrollChanged += (s, e) =>
            {
                bool hasMore = scroller.ScrollableHeight > 4 && (scroller.VerticalOffset < scroller.ScrollableHeight - 4);
                bottomFade.Visibility = hasMore ? Visibility.Visible : Visibility.Collapsed;
            };
            rightHost.Children.Add(bottomFade);

            Grid.SetColumn(rightHost, 2);
            bodyGrid.Children.Add(rightHost);

            rootDock.Children.Add(bodyGrid);
            shell.Child = rootDock;
            shadowHost.Child = shell;
            Content = shadowHost;

            RebuildControls();
            RefreshPreview();
        }

        private void AddSmallStageBtn(Grid g, int col, string label, Action onClick)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(8), Padding = new Thickness(0, 5, 0, 5),
                Margin = new Thickness(col == 0 ? 0 : 6, 0, 0, 0),
                Background = CardBg, BorderBrush = CardBorder, BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = label, FontFamily = UiFont, FontSize = 11.5, FontWeight = FontWeights.SemiBold,
                    Foreground = TextPrimary, HorizontalAlignment = HorizontalAlignment.Center
                }
            };
            b.MouseEnter += (s, e) => b.Background = CardHoverBg;
            b.MouseLeave += (s, e) => b.Background = CardBg;
            b.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
            Grid.SetColumn(b, col);
            g.Children.Add(b);
        }

        private Border MakeActionBtn(string text, bool primary, Action onClick)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 7, 14, 7),
                Background = primary ? CardActiveBg : CardBg,
                BorderBrush = primary ? CardActiveBorder : CardBorder,
                BorderThickness = new Thickness(primary ? 1.3 : 1.0),
                Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = text, FontFamily = UiFont, FontSize = 12.5,
                    FontWeight = primary ? FontWeights.Bold : FontWeights.SemiBold,
                    Foreground = primary ? AccentGold : TextPrimary
                }
            };
            b.MouseEnter += (s, e) => b.Background = primary ? PrimaryHoverBg : CardHoverBg;
            b.MouseLeave += (s, e) => b.Background = primary ? CardActiveBg : CardBg;
            b.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
            return b;
        }

        private void AddSectionTitle(string title, string sub)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 5) };
            sp.Children.Add(new TextBlock
            {
                Text = title, FontFamily = UiFont, FontSize = 12.5, FontWeight = FontWeights.Bold,
                Foreground = TextPrimary
            });
            if (!string.IsNullOrEmpty(sub))
            {
                sp.Children.Add(new TextBlock
                {
                    Text = "  " + sub, FontFamily = UiFont, FontSize = 10.5,
                    Foreground = TextMuted, VerticalAlignment = VerticalAlignment.Bottom
                });
            }
            _controlsHost.Children.Add(sp);
        }

        private void RebuildControls()
        {
            _controlsHost.Children.Clear();

            // 1. One-click 8 Popular Presets
            AddSectionTitle("一键热门模板", "点一下秒换经典猫，再自由微调");
            var presetWrap = new WrapPanel { Orientation = Orientation.Horizontal };
            var presets = CatCreatorPresets.GetAll();
            for (int i = 0; i < presets.Count; i++)
            {
                var pr = presets[i];
                var chip = new Border
                {
                    CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 5, 10, 5),
                    Margin = new Thickness(0, 0, 7, 6),
                    Background = CardBg, BorderBrush = CardBorder, BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand,
                    Child = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Children =
                        {
                            new Ellipse { Width = 10, Height = 10, Fill = Freeze(new SolidColorBrush(pr.Recipe.BaseColor)), Stroke = Freeze(new SolidColorBrush(pr.Recipe.MarkColor)), StrokeThickness = 1.6, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center },
                            new TextBlock { Text = pr.Label, FontFamily = UiFont, FontSize = 11.5, Foreground = TextPrimary, VerticalAlignment = VerticalAlignment.Center }
                        }
                    }
                };
                chip.MouseEnter += (s, e) => chip.Background = CardHoverBg;
                chip.MouseLeave += (s, e) => chip.Background = CardBg;
                chip.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                chip.MouseLeftButtonUp += (s, e) =>
                {
                    e.Handled = true;
                    _recipe = pr.Recipe.Clone();
                    RebuildControls();
                    RefreshPreview();
                    SetFooterToast("已载入模板：" + pr.Label + "（可继续微调花色、耳型或吸色）", true);
                };
                presetWrap.Children.Add(chip);
            }
            _controlsHost.Children.Add(presetWrap);

            // 2. Name & Pack ID
            AddSectionTitle("猫咪名称与皮肤 ID", "保存后会显示在控制中心猫咪列表");
            var nameGrid = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            nameGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            nameGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            nameGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border nameCard = MakeInputBox("猫咪名字", _recipe.Name, v => _recipe.Name = v, out _nameBox);
            Border idCard = MakeInputBox("英文 ID (如 my_mimi)", _recipe.Id, v => _recipe.Id = v, out _idBox);
            Grid.SetColumn(nameCard, 0);
            Grid.SetColumn(idCard, 2);
            nameGrid.Children.Add(nameCard);
            nameGrid.Children.Add(idCard);
            _controlsHost.Children.Add(nameGrid);

            // 3. Art Style + Body / Ears / Tail
            AddSectionTitle("画风 · 体型 · 耳型 · 尾巴", "3 种画风 × 3 档真实胖瘦比例");
            AddOptionRow("画风", new string[,] { { "cel", "2D 赛璐璐" }, { "pastel", "奶油厚涂" }, { "journal", "手账线条" } },
                _recipe.ArtStyle, v => { _recipe.ArtStyle = v; RebuildControls(); RefreshPreview(); });
            AddOptionRow("体型", new string[,] { { "chubby", "圆润胖猫" }, { "standard", "标准匀称" }, { "slender", "清瘦修长" } },
                _recipe.BodyType, v => { _recipe.BodyType = v; RebuildControls(); RefreshPreview(); });
            AddOptionRow("耳型", new string[,] { { "upright", "经典立耳" }, { "lynx", "缅因尖耳簇" }, { "fold", "软萌折耳" } },
                _recipe.EarType, v => { _recipe.EarType = v; RebuildControls(); RefreshPreview(); });
            AddOptionRow("尾巴", new string[,] { { "fluffy", "蓬松大尾" }, { "curved", "优雅弯尾" }, { "bobtail", "圆滚短尾" } },
                _recipe.TailType, v => { _recipe.TailType = v; RebuildControls(); RefreshPreview(); });

            // 4. Coat Pattern
            AddSectionTitle("毛色花纹", "可与下方颜色槽自由搭配");
            var patWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 2) };
            string[,] pats =
            {
                { "solid", "纯色" }, { "bicolor", "双色开脸" }, { "point", "重点色" },
                { "tabby", "虎斑 M 纹" }, { "calico", "三花斑块" }, { "tuxedo", "礼服白围脖" }, { "bangs", "俏皮刘海" }
            };
            for (int i = 0; i < pats.GetLength(0); i++)
            {
                string key = pats[i, 0];
                string lbl = pats[i, 1];
                bool act = (_recipe.Pattern == key);
                var p = MakeToggleChip(lbl, act, () => { _recipe.Pattern = key; RebuildControls(); RefreshPreview(); });
                p.Margin = new Thickness(0, 0, 6, 6);
                patWrap.Children.Add(p);
            }
            _controlsHost.Children.Add(patWrap);

            // 5. Detail Switches
            var swWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 4) };
            var sw1 = MakeToggleChip("白手套 / 白猫爪", _recipe.WhitePaws, () => { _recipe.WhitePaws = !_recipe.WhitePaws; RebuildControls(); RefreshPreview(); });
            var sw2 = MakeToggleChip("软萌腮红", _recipe.ShowBlush, () => { _recipe.ShowBlush = !_recipe.ShowBlush; RebuildControls(); RefreshPreview(); });
            var sw3 = MakeToggleChip("左右异瞳", _recipe.Heterochromia, () =>
            {
                _recipe.Heterochromia = !_recipe.Heterochromia;
                if (_recipe.Heterochromia && _recipe.RightEyeColor == _recipe.LeftEyeColor)
                    _recipe.RightEyeColor = Color.FromRgb(230, 178, 62);
                RebuildControls(); RefreshPreview();
            });
            sw1.Margin = new Thickness(0, 0, 6, 4);
            sw2.Margin = new Thickness(0, 0, 6, 4);
            sw3.Margin = new Thickness(0, 0, 6, 4);
            swWrap.Children.Add(sw1);
            swWrap.Children.Add(sw2);
            swWrap.Children.Add(sw3);
            _controlsHost.Children.Add(swWrap);

            // 6. Color Slots + Swatches + Full System Color Picker
            AddSectionTitle("自定义调色", "先选目标部位，再点下方色块、调色盘或左侧照片吸色");
            var slotWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            AddColorSlotChip(slotWrap, "base", "底毛色", _recipe.BaseColor);
            AddColorSlotChip(slotWrap, "mark", "花纹主色", _recipe.MarkColor);
            if (_recipe.Pattern == "calico") AddColorSlotChip(slotWrap, "mark2", "三花副色", _recipe.MarkColor2);
            AddColorSlotChip(slotWrap, "ruff", "胸毛围脖", _recipe.RuffColor);
            AddColorSlotChip(slotWrap, "eyeL", _recipe.Heterochromia ? "左眼瞳色" : "双瞳颜色", _recipe.LeftEyeColor);
            if (_recipe.Heterochromia) AddColorSlotChip(slotWrap, "eyeR", "右眼瞳色", _recipe.RightEyeColor);
            AddColorSlotChip(slotWrap, "nose", "鼻头/耳内", _recipe.NoseColor);
            _controlsHost.Children.Add(slotWrap);

            // Quick swatches grid + custom color dialog button
            var swGrid = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            for (int i = 0; i < FurSwatches.Length; i++)
            {
                Color col = FurSwatches[i];
                var dot = new Border
                {
                    Width = 22, Height = 22, CornerRadius = new CornerRadius(11),
                    Margin = new Thickness(0, 0, 6, 6),
                    Background = Freeze(new SolidColorBrush(col)),
                    BorderBrush = SwatchEdge,
                    BorderThickness = new Thickness(1.2),
                    Cursor = Cursors.Hand
                };
                dot.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                dot.MouseLeftButtonUp += (s, e) => { e.Handled = true; ApplyColorToActiveSlot(col); };
                swGrid.Children.Add(dot);
            }
            var customColBtn = new Border
            {
                Height = 24, CornerRadius = new CornerRadius(8), Padding = new Thickness(9, 0, 9, 0),
                Margin = new Thickness(2, 0, 0, 6),
                Background = CardBg, BorderBrush = CardActiveBorder, BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = "🎨 更多颜色...", FontFamily = UiFont, FontSize = 11, Foreground = AccentGold,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            customColBtn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            customColBtn.MouseLeftButtonUp += (s, e) => { e.Handled = true; OpenColorDialog(); };
            swGrid.Children.Add(customColBtn);
            _controlsHost.Children.Add(swGrid);

            UpdateEyedropperLabel();
        }

        private Border MakeInputBox(string caption, string val, Action<string> onChanged, out TextBox tb)
        {
            var host = new Border
            {
                CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 5, 9, 5),
                Background = InputBg,
                BorderBrush = CardBorder, BorderThickness = new Thickness(1)
            };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = caption, FontFamily = UiFont, FontSize = 9.5, Foreground = TextMuted });
            var box = new TextBox
            {
                Text = val ?? "",
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Foreground = TextPrimary, CaretBrush = AccentGold,
                FontFamily = UiFont, FontSize = 12.5, Margin = new Thickness(0, 1, 0, 0)
            };
            box.TextChanged += (s, e) => onChanged(box.Text);
            sp.Children.Add(box);
            host.Child = sp;
            tb = box;
            return host;
        }

        private void AddOptionRow(string label, string[,] opts, string current, Action<string> onPick)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var lbl = new TextBlock
            {
                Text = label, FontFamily = UiFont, FontSize = 11.5, Foreground = TextSecondary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(lbl, 0);
            row.Children.Add(lbl);

            var g = new Grid();
            int n = opts.GetLength(0);
            for (int i = 0; i < n; i++)
            {
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                string key = opts[i, 0];
                string text = opts[i, 1];
                var chip = MakeToggleChip(text, current == key, () => onPick(key));
                chip.Margin = new Thickness(i == 0 ? 0 : 6, 0, 0, 0);
                Grid.SetColumn(chip, i);
                g.Children.Add(chip);
            }
            Grid.SetColumn(g, 1);
            row.Children.Add(g);
            _controlsHost.Children.Add(row);
        }

        private Border MakeToggleChip(string text, bool active, Action onClick)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(8), Padding = new Thickness(9, 4, 9, 4),
                Background = active ? CardActiveBg : CardBg,
                BorderBrush = active ? CardActiveBorder : CardBorder,
                BorderThickness = new Thickness(1), Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = text, FontFamily = UiFont, FontSize = 11.5,
                    FontWeight = active ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = active ? AccentGold : TextSecondary,
                    HorizontalAlignment = HorizontalAlignment.Center
                }
            };
            b.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
            return b;
        }

        private void AddColorSlotChip(WrapPanel parent, string slotKey, string label, Color c)
        {
            bool active = (_activeColorSlot == slotKey);
            var b = new Border
            {
                CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 4, 9, 4),
                Margin = new Thickness(0, 0, 6, 6),
                Background = active ? CardActiveBg : CardBg,
                BorderBrush = active ? CardActiveBorder : CardBorder,
                BorderThickness = new Thickness(active ? 1.4 : 1.0),
                Cursor = Cursors.Hand,
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        new Ellipse { Width = 12, Height = 12, Fill = Freeze(new SolidColorBrush(c)), Stroke = SwatchEdge, StrokeThickness = 1.1, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center },
                        new TextBlock { Text = label, FontFamily = UiFont, FontSize = 11, FontWeight = active ? FontWeights.Bold : FontWeights.Normal, Foreground = active ? AccentGold : TextPrimary, VerticalAlignment = VerticalAlignment.Center }
                    }
                }
            };
            b.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            b.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                _activeColorSlot = slotKey;
                RebuildControls();
            };
            parent.Children.Add(b);
        }

        private string GetSlotChineseName(string slot)
        {
            if (slot == "mark") return "花纹主色";
            if (slot == "mark2") return "三花副色";
            if (slot == "ruff") return "胸毛围脖";
            if (slot == "eyeL") return _recipe.Heterochromia ? "左眼瞳色" : "双瞳颜色";
            if (slot == "eyeR") return "右眼瞳色";
            if (slot == "nose") return "鼻头/耳内";
            return "底毛色";
        }

        private void UpdateEyedropperLabel()
        {
            if (_eyedropTargetLabel != null)
                _eyedropTargetLabel.Text = "照片吸色 → 目标：" + GetSlotChineseName(_activeColorSlot);
        }

        private Color GetActiveSlotColor()
        {
            if (_activeColorSlot == "mark") return _recipe.MarkColor;
            if (_activeColorSlot == "mark2") return _recipe.MarkColor2;
            if (_activeColorSlot == "ruff") return _recipe.RuffColor;
            if (_activeColorSlot == "eyeL") return _recipe.LeftEyeColor;
            if (_activeColorSlot == "eyeR") return _recipe.RightEyeColor;
            if (_activeColorSlot == "nose") return _recipe.NoseColor;
            return _recipe.BaseColor;
        }

        private void ApplyColorToActiveSlot(Color col)
        {
            if (_activeColorSlot == "mark") _recipe.MarkColor = col;
            else if (_activeColorSlot == "mark2") _recipe.MarkColor2 = col;
            else if (_activeColorSlot == "ruff") _recipe.RuffColor = col;
            else if (_activeColorSlot == "eyeL")
            {
                _recipe.LeftEyeColor = col;
                if (!_recipe.Heterochromia) _recipe.RightEyeColor = col;
            }
            else if (_activeColorSlot == "eyeR") _recipe.RightEyeColor = col;
            else if (_activeColorSlot == "nose") _recipe.NoseColor = col;
            else _recipe.BaseColor = col;

            RebuildControls();
            RefreshPreview();
        }

        private void OpenColorDialog()
        {
            using (var dlg = new WinForms.ColorDialog())
            {
                Color cur = GetActiveSlotColor();
                dlg.Color = System.Drawing.Color.FromArgb(cur.R, cur.G, cur.B);
                dlg.FullOpen = true;
                if (dlg.ShowDialog() == WinForms.DialogResult.OK)
                {
                    ApplyColorToActiveSlot(Color.FromRgb(dlg.Color.R, dlg.Color.G, dlg.Color.B));
                }
            }
            Activate();
        }

        private void OnUploadPhotoClick()
        {
            using (var dlg = new WinForms.OpenFileDialog())
            {
                dlg.Title = "选择你的猫咪照片（仅用于本地对照与吸色，不会上传到任何服务器）";
                dlg.Filter = "图片文件 (*.jpg;*.jpeg;*.png;*.bmp;*.webp)|*.jpg;*.jpeg;*.png;*.bmp;*.webp|所有文件 (*.*)|*.*";
                if (dlg.ShowDialog() == WinForms.DialogResult.OK)
                {
                    try
                    {
                        var bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.UriSource = new Uri(dlg.FileName, UriKind.Absolute);
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.EndInit();
                        bmp.Freeze();
                        _refPhotoBmp = new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0);
                        _refPhotoBmp.Freeze();
                        _refPhotoImg.Source = _refPhotoBmp;
                        _refPhotoImg.Visibility = Visibility.Visible;
                        _refPhotoHint.Visibility = Visibility.Collapsed;
                        SetFooterToast("照片已载入！已为您打开放大吸色窗口，滚轮可放大到 24 倍精准取色", true);
                        OpenPhotoEyedropper();
                    }
                    catch (Exception ex)
                    {
                        SetFooterToast("读取照片失败：" + ex.Message, false);
                    }
                }
            }
            Activate();
        }

        internal void OpenPhotoEyedropper()
        {
            if (_refPhotoBmp == null)
            {
                OnUploadPhotoClick();
                return;
            }
            if (_eyedropWin == null || !_eyedropWin.IsLoaded)
            {
                _eyedropWin = new PhotoEyedropperWindow(
                    _theme,
                    _refPhotoBmp,
                    () => _recipe,
                    () => _activeColorSlot,
                    slot => { _activeColorSlot = slot; RebuildControls(); },
                    (slot, picked) =>
                    {
                        _activeColorSlot = slot;
                        ApplyColorToActiveSlot(picked);
                        SetFooterToast(string.Format("已从放大照片吸取 #{0:X2}{1:X2}{2:X2} 到「{3}」", picked.R, picked.G, picked.B, GetSlotChineseName(slot)), true);
                    });
                _eyedropWin.Closed += (s, e) => { _eyedropWin = null; };
            }
            else
            {
                _eyedropWin.UpdatePhoto(_refPhotoBmp);
            }
            _eyedropWin.Show();
            _eyedropWin.Activate();
        }

        private void RandomizeRecipe()
        {
            string[] styles = { "cel", "pastel", "journal" };
            string[] bodies = { "chubby", "standard", "slender" };
            string[] ears = { "upright", "lynx", "fold" };
            string[] tails = { "fluffy", "curved", "bobtail" };
            string[] pats = { "solid", "bicolor", "point", "tabby", "calico", "tuxedo", "bangs" };
            Color[] bases = { FurSwatches[0], FurSwatches[1], FurSwatches[2], FurSwatches[6], FurSwatches[7], FurSwatches[9] };
            Color[] marks = { FurSwatches[3], FurSwatches[4], FurSwatches[5], FurSwatches[8], FurSwatches[9] };
            Color[] eyes = { FurSwatches[12], FurSwatches[13], FurSwatches[14], FurSwatches[15] };

            _recipe.ArtStyle = styles[_rng.Next(styles.Length)];
            _recipe.BodyType = bodies[_rng.Next(bodies.Length)];
            _recipe.EarType = ears[_rng.Next(ears.Length)];
            _recipe.TailType = tails[_rng.Next(tails.Length)];
            _recipe.Pattern = pats[_rng.Next(pats.Length)];
            _recipe.BaseColor = bases[_rng.Next(bases.Length)];
            _recipe.MarkColor = marks[_rng.Next(marks.Length)];
            _recipe.MarkColor2 = marks[_rng.Next(marks.Length)];
            _recipe.RuffColor = FurSwatches[0];
            _recipe.LeftEyeColor = eyes[_rng.Next(eyes.Length)];
            _recipe.Heterochromia = (_rng.Next(4) == 0);
            _recipe.RightEyeColor = _recipe.Heterochromia ? eyes[_rng.Next(eyes.Length)] : _recipe.LeftEyeColor;
            _recipe.NoseColor = (_rng.Next(3) == 0) ? Color.FromRgb(98, 86, 92) : FurSwatches[10];
            _recipe.WhitePaws = (_rng.Next(3) != 0);
            _recipe.Id = "cat_" + _rng.Next(100, 999);
            _recipe.Name = "随机小猫" + _rng.Next(10, 99);

            RebuildControls();
            RefreshPreview();
            SetFooterToast("已随机摇出一只小猫！不满意可以继续摇或微调细节", true);
        }

        private void RefreshPreview()
        {
            var manifest = CatCreatorRenderer.BuildManifestDict(_recipe);
            var eyesDict = (Dictionary<string, object>)manifest["eyes"];
            var leftEye = (Dictionary<string, object>)eyesDict["left"];
            var rightEye = (Dictionary<string, object>)eyesDict["right"];
            var arms = (Dictionary<string, object>)manifest["arms"];

            _pvBackBody.Source = CatCreatorRenderer.RenderBackBody(_recipe);
            _pvHead.Source = CatCreatorRenderer.RenderHead(_recipe, _previewMode);

            var pawL = CatCreatorRenderer.RenderPaw(_recipe, true);
            var pawR = CatCreatorRenderer.RenderPaw(_recipe, false);
            double pw = Convert.ToDouble(arms["pawWidth"]);
            double ph = Convert.ToDouble(arms["pawHeight"]);
            double lsx = Convert.ToDouble(arms["leftShoulderX"]);
            double rsx = Convert.ToDouble(arms["rightShoulderX"]);
            double sy = Convert.ToDouble(arms["shoulderY"]);
            double lrx = Convert.ToDouble(arms["leftRestX"]);
            double rrx = Convert.ToDouble(arms["rightRestX"]);
            double ry = Convert.ToDouble(arms["restY"]);
            double armW = Convert.ToDouble(arms["halfWUpper"]) * 1.65;

            Color furMid = (Color)ColorConverter.ConvertFromString((string)arms["furMid"]);
            Color strokeCol = (Color)ColorConverter.ConvertFromString((string)arms["strokeColor"]);

            Action<System.Windows.Shapes.Path, System.Windows.Shapes.Path, double, double> setArm = (pst, p, sx, rx) =>
            {
                var line = new LineGeometry(new Point(sx, sy), new Point(rx, ry));
                pst.Stroke = Freeze(new SolidColorBrush(strokeCol));
                pst.StrokeThickness = armW + 7.5;
                pst.Data = line;
                p.Stroke = Freeze(new SolidColorBrush(furMid));
                p.StrokeThickness = armW;
                p.Data = line;
            };
            setArm(_pvArmLStroke, _pvArmL, lsx, lrx);
            setArm(_pvArmRStroke, _pvArmR, rsx, rrx);

            _pvPawL.Source = pawL; _pvPawL.Width = pw; _pvPawL.Height = ph;
            Canvas.SetLeft(_pvPawL, lrx - pw * 0.5); Canvas.SetTop(_pvPawL, ry - ph * 0.5);
            _pvPawR.Source = pawR; _pvPawR.Width = pw; _pvPawR.Height = ph;
            Canvas.SetLeft(_pvPawR, rrx - pw * 0.5); Canvas.SetTop(_pvPawR, ry - ph * 0.5);

            // Rebuild live preview eyes
            _pvEyeLayer.Children.Clear();
            if (_previewMode == "open")
            {
                _pvEyeLayer.Visibility = Visibility.Visible;
                _pvPupilL = AddPreviewEye(leftEye);
                _pvPupilR = AddPreviewEye(rightEye);
            }
            else
            {
                _pvEyeLayer.Visibility = Visibility.Hidden;
                _pvPupilL = null;
                _pvPupilR = null;
            }
        }

        private TranslateTransform AddPreviewEye(Dictionary<string, object> e)
        {
            double cx = Convert.ToDouble(e["cx"]);
            double cy = Convert.ToDouble(e["cy"]);
            double rx = Convert.ToDouble(e["clipRx"]);
            double ry = Convert.ToDouble(e["clipRy"]);
            double pd = Convert.ToDouble(e["pupilDiam"]);
            Color cIn = (Color)ColorConverter.ConvertFromString((string)e["irisInner"]);
            Color cMid = (Color)ColorConverter.ConvertFromString((string)e["irisMid"]);
            Color cOut = (Color)ColorConverter.ConvertFromString((string)e["irisOuter"]);

            var clipHost = new Canvas
            {
                Width = 640, Height = 640,
                Clip = new EllipseGeometry(new Point(cx, cy), rx + 1.5, ry + 1.5)
            };

            var bg = new Ellipse
            {
                Width = rx * 2.4, Height = ry * 2.4,
                Fill = Freeze(new RadialGradientBrush
                {
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(cIn, 0.0), new GradientStop(cMid, 0.55), new GradientStop(cOut, 1.0)
                    }
                })
            };
            Canvas.SetLeft(bg, cx - rx * 1.2);
            Canvas.SetTop(bg, cy - ry * 1.2);
            clipHost.Children.Add(bg);

            var tf = new TranslateTransform(0, 0);
            var pupilGroup = new Canvas { RenderTransform = tf };
            var pupil = new Ellipse
            {
                Width = pd, Height = pd,
                Fill = Freeze(new SolidColorBrush(Color.FromRgb(22, 16, 14)))
            };
            Canvas.SetLeft(pupil, cx - pd * 0.5);
            Canvas.SetTop(pupil, cy - pd * 0.5);
            pupilGroup.Children.Add(pupil);

            var hl = new Ellipse { Width = 9, Height = 9, Fill = Brushes.White };
            Canvas.SetLeft(hl, cx - pd * 0.34);
            Canvas.SetTop(hl, cy - pd * 0.34);
            pupilGroup.Children.Add(hl);

            var hl2 = new Ellipse { Width = 4.5, Height = 4.5, Fill = Freeze(new SolidColorBrush(Color.FromArgb(190, 255, 255, 255))) };
            Canvas.SetLeft(hl2, cx + pd * 0.14);
            Canvas.SetTop(hl2, cy + pd * 0.14);
            pupilGroup.Children.Add(hl2);

            clipHost.Children.Add(pupilGroup);
            _pvEyeLayer.Children.Add(clipHost);
            return tf;
        }

        private void OnStageMouseMove(object sender, MouseEventArgs e)
        {
            if (_pvPupilL == null || _pvPupilR == null) return;
            var el = sender as FrameworkElement;
            if (el == null || el.ActualWidth < 1) return;
            Point p = e.GetPosition(el);
            double nx = (p.X / el.ActualWidth - 0.5) * 2.0;
            double ny = (p.Y / el.ActualHeight - 0.35) * 2.0;
            double len = Math.Sqrt(nx * nx + ny * ny);
            if (len > 1.0) { nx /= len; ny /= len; }
            _pvPupilL.X = nx * 7.2; _pvPupilL.Y = ny * 4.8;
            _pvPupilR.X = nx * 7.2; _pvPupilR.Y = ny * 4.8;
        }

        private void OnSaveAndApplyClick()
        {
            try
            {
                string catsDir = System.IO.Path.Combine(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "packs"), "cats");
                string savedId = CatCreatorRenderer.SaveToPackDirectory(_recipe, catsDir);
                _ownerPet.ReloadAllPacksAndActivateCat(savedId);
                if (_onSavedCallback != null) _onSavedCallback();
                SetFooterToast("保存成功！已生成标准皮肤包 packs/cats/" + savedId + " 并立即换上桌宠", true);
            }
            catch (Exception ex)
            {
                SetFooterToast("保存失败：" + ex.Message, false);
            }
        }

        private void OnExportZipClick()
        {
            try
            {
                string id = CatCreatorRenderer.SanitizeId(_recipe.Id);
                using (var dlg = new WinForms.SaveFileDialog())
                {
                    dlg.Title = "导出标准猫咪皮肤压缩包 (.zip) — 可直接拖入桌宠导入或分享给好友";
                    dlg.Filter = "桌宠皮肤压缩包 (*.zip)|*.zip";
                    dlg.FileName = id + ".zip";
                    dlg.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    if (dlg.ShowDialog() == WinForms.DialogResult.OK)
                    {
                        CatCreatorRenderer.ExportToZip(_recipe, dlg.FileName);
                        SetFooterToast("已导出标准分享包：" + System.IO.Path.GetFileName(dlg.FileName) + "（拖进控制中心即可导入）", true);
                    }
                }
            }
            catch (Exception ex)
            {
                SetFooterToast("导出失败：" + ex.Message, false);
            }
            Activate();
        }

        private void SetFooterToast(string text, bool ok)
        {
            _footerToast.Text = text;
            _footerToast.Foreground = ok ? AccentGold : DangerText;
        }

        internal void ApplyTheme(bool day, int transparency)
        {
            _theme.Apply(day, transparency);
            if (_shellShadow != null) _shellShadow.Opacity = day ? 0.28 : 0.56;
            if (_eyedropWin != null && _eyedropWin.IsLoaded) _eyedropWin.SyncShadow(day);
        }

        public void ShowForScreenshot(CatRecipe customRecipe = null)
        {
            if (customRecipe != null)
            {
                _recipe = customRecipe.Clone();
                RebuildControls();
                RefreshPreview();
            }
            ShowInTaskbar = false;
            Left = -2400;
            Top = 80;
            Show();
            UpdateLayout();
        }
    }

    // ===================== ZOOMABLE PHOTO EYEDROPPER STUDIO (0.3x ~ 24x + 11x11 PIXEL LOUPE) =====================
    internal sealed class PhotoEyedropperWindow : Window
    {
        private readonly ControlCenterTheme _theme;
        private readonly DropShadowEffect _shellShadow;
        private BitmapSource _photo;
        private readonly Func<CatRecipe> _getRecipe;
        private readonly Func<string> _getActiveSlot;
        private readonly Action<string> _onSelectSlot;
        private readonly Action<string, Color> _onPickColor;

        private readonly Border _viewport;
        private readonly Canvas _imgCanvas;
        private readonly Image _photoImg;
        private readonly ScaleTransform _zoomTf = new ScaleTransform(1.0, 1.0);
        private readonly TranslateTransform _panTf = new TranslateTransform(0.0, 0.0);

        private double _zoom = 1.0;
        private bool _sampleAvg3x3 = true;
        private bool _isDragging = false;
        private bool _dragMoved = false;
        private Point _dragStartPt;
        private double _dragStartPanX;
        private double _dragStartPanY;

        private TextBlock _zoomLabel;
        private TextBlock _sampleModeLabel;
        private Image _loupeImg;
        private Border _liveSwatch;
        private TextBlock _liveHex;
        private TextBlock _liveCoord;
        private StackPanel _slotsPanel;

        private static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI, Segoe UI");
        private Brush ShellBg { get { return _theme.Panel; } }
        private Brush ShellBorder { get { return _theme.Solid(0x44FFFFFF, 0xFFCCBDE0); } }
        private Brush CardBg { get { return _theme.Card; } }
        private Brush CardHoverBg { get { return _theme.CardHover; } }
        private Brush CardActiveBg { get { return _theme.CardSelected; } }
        private Brush CardBorder { get { return _theme.CardEdge; } }
        private Brush CardActiveBorder { get { return _theme.SelectedEdge; } }
        private Brush DividerBrush { get { return _theme.Solid(0x1CFFFFFF, 0xFFDCD2E8); } }
        private Brush TextPrimary { get { return _theme.Text; } }
        private Brush TextSecondary { get { return _theme.TextSoft; } }
        private Brush TextMuted { get { return _theme.TextMuted; } }
        private Brush AccentGold { get { return _theme.Accent; } }
        private Brush AccentCyan { get { return _theme.Solid(0xFF76E0FF, 0xFF28729A); } }
        private Brush ModeBtnBg { get { return _theme.Surface(0x2376E0FF, 0xFFE3EFF7, 0.45); } }
        private Brush ModeBtnBorder { get { return _theme.Solid(0x8276E0FF, 0xFF7FB3D1); } }
        private Brush ViewportBg { get { return _theme.Solid(0xFF0E1017, 0xFFE7E2EC); } }
        private Brush LoupeBg { get { return _theme.Solid(0xFF0C0E14, 0xFFE2DCE9); } }

        private static T Freeze<T>(T f) where T : Freezable { f.Freeze(); return f; }

        public PhotoEyedropperWindow(
            ControlCenterTheme theme,
            BitmapSource photo,
            Func<CatRecipe> getRecipe,
            Func<string> getActiveSlot,
            Action<string> onSelectSlot,
            Action<string, Color> onPickColor)
        {
            _theme = theme ?? new ControlCenterTheme(false, AppSettings.DefaultWindowTransparency);
            _photo = photo;
            _getRecipe = getRecipe;
            _getActiveSlot = getActiveSlot;
            _onSelectSlot = onSelectSlot;
            _onPickColor = onPickColor;

            Title = "🔍 照片放大吸色器";
            Width = 860;
            Height = 640;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var shadowHost = new Border { Padding = new Thickness(20), Background = Brushes.Transparent };
            _shellShadow = new DropShadowEffect { Color = Colors.Black, BlurRadius = 26, ShadowDepth = 8, Opacity = _theme.IsDay ? 0.28 : 0.58 };
            var shell = new Border
            {
                CornerRadius = new CornerRadius(18),
                Background = ShellBg,
                BorderBrush = ShellBorder,
                BorderThickness = new Thickness(1.1),
                Effect = _shellShadow
            };
            var dock = new DockPanel { LastChildFill = true };

            // 1. Top Toolbar
            var topBar = new Border
            {
                Padding = new Thickness(16, 10, 14, 10),
                BorderBrush = DividerBrush,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Background = Brushes.Transparent
            };
            topBar.MouseLeftButtonDown += (s, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed) { try { DragMove(); } catch { } }
            };
            var topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleSp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleSp.Children.Add(new TextBlock
            {
                Text = "🔍 照片放大吸色器", FontFamily = UiFont, FontSize = 14.5, FontWeight = FontWeights.Bold,
                Foreground = AccentGold, VerticalAlignment = VerticalAlignment.Center
            });
            titleSp.Children.Add(new TextBlock
            {
                Text = " · 滚轮缩放 · 拖拽平移 · 单击吸色（实时同步小猫）",
                FontFamily = UiFont, FontSize = 11.5, Foreground = TextMuted,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 1, 0, 0)
            });
            Grid.SetColumn(titleSp, 0);
            topGrid.Children.Add(titleSp);

            var tools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            tools.Children.Add(MakeToolPill("－", () => ZoomAtViewportCenter(1.0 / 1.35)));
            _zoomLabel = new TextBlock
            {
                Text = "100%", FontFamily = UiFont, FontSize = 11.5, FontWeight = FontWeights.Bold,
                Foreground = TextPrimary, Width = 46, TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            tools.Children.Add(_zoomLabel);
            tools.Children.Add(MakeToolPill("＋", () => ZoomAtViewportCenter(1.35)));
            var fitBtn = MakeToolPill("适配窗口", FitToViewport);
            fitBtn.Margin = new Thickness(6, 0, 6, 0);
            tools.Children.Add(fitBtn);

            _sampleModeLabel = new TextBlock { Text = "3×3 柔光平均", FontFamily = UiFont, FontSize = 11, Foreground = AccentCyan, VerticalAlignment = VerticalAlignment.Center };
            var modeBtn = new Border
            {
                CornerRadius = new CornerRadius(7), Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 0, 8, 0),
                Background = ModeBtnBg,
                BorderBrush = ModeBtnBorder,
                BorderThickness = new Thickness(1), Cursor = Cursors.Hand,
                Child = _sampleModeLabel
            };
            modeBtn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            modeBtn.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                _sampleAvg3x3 = !_sampleAvg3x3;
                _sampleModeLabel.Text = _sampleAvg3x3 ? "3×3 柔光平均" : "1×1 单像素";
            };
            tools.Children.Add(modeBtn);

            var closeBtn = MakeToolPill("✕", () => Close());
            tools.Children.Add(closeBtn);
            Grid.SetColumn(tools, 1);
            topGrid.Children.Add(tools);
            topBar.Child = topGrid;
            DockPanel.SetDock(topBar, Dock.Top);
            dock.Children.Add(topBar);

            // 2. Main Body (Left Zoomable Photo Viewport + Right Loupe & Color Slots)
            var body = new Grid { Margin = new Thickness(14) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(216) });

            _viewport = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = ViewportBg,
                BorderBrush = CardBorder,
                BorderThickness = new Thickness(1),
                ClipToBounds = true,
                Cursor = Cursors.Cross
            };
            _imgCanvas = new Canvas { Background = Brushes.Transparent };
            var tfGroup = new TransformGroup();
            tfGroup.Children.Add(_zoomTf);
            tfGroup.Children.Add(_panTf);

            _photoImg = new Image
            {
                Source = _photo,
                Width = _photo != null ? _photo.PixelWidth : 100,
                Height = _photo != null ? _photo.PixelHeight : 100,
                RenderTransform = tfGroup
            };
            RenderOptions.SetBitmapScalingMode(_photoImg, BitmapScalingMode.HighQuality);
            _imgCanvas.Children.Add(_photoImg);
            _viewport.Child = _imgCanvas;

            _viewport.MouseWheel += OnViewportWheel;
            _viewport.MouseLeftButtonDown += OnViewportMouseDown;
            _viewport.MouseMove += OnViewportMouseMove;
            _viewport.MouseLeftButtonUp += OnViewportMouseUp;
            _viewport.Loaded += (s, e) => FitToViewport();

            Grid.SetColumn(_viewport, 0);
            body.Children.Add(_viewport);

            // Right Sidebar: 11x11 Live Pixel Loupe + Color Slots
            var sideDock = new DockPanel { LastChildFill = true };

            var doneBtn = new Border
            {
                CornerRadius = new CornerRadius(10), Padding = new Thickness(0, 8, 0, 8),
                Margin = new Thickness(0, 8, 0, 0),
                Background = CardActiveBg, BorderBrush = CardActiveBorder, BorderThickness = new Thickness(1.2),
                Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = "✓ 完成吸色", FontFamily = UiFont, FontSize = 12.5, FontWeight = FontWeights.Bold,
                    Foreground = AccentGold, HorizontalAlignment = HorizontalAlignment.Center
                }
            };
            doneBtn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            doneBtn.MouseLeftButtonUp += (s, e) => { e.Handled = true; Close(); };
            DockPanel.SetDock(doneBtn, Dock.Bottom);
            sideDock.Children.Add(doneBtn);

            // Loupe Card
            var loupeCard = new Border
            {
                CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 10),
                Background = CardBg, BorderBrush = CardBorder, BorderThickness = new Thickness(1)
            };
            var lStack = new StackPanel();
            lStack.Children.Add(new TextBlock
            {
                Text = "实时像素放大镜 (11×11)", FontFamily = UiFont, FontSize = 11, FontWeight = FontWeights.SemiBold,
                Foreground = TextSecondary, Margin = new Thickness(0, 0, 0, 6)
            });

            var loupeBox = new Border
            {
                Width = 132, Height = 132, CornerRadius = new CornerRadius(10),
                Background = LoupeBg,
                BorderBrush = CardActiveBorder, BorderThickness = new Thickness(1.2),
                HorizontalAlignment = HorizontalAlignment.Center, ClipToBounds = true
            };
            var loupeGrid = new Grid();
            _loupeImg = new Image { Width = 132, Height = 132, Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(_loupeImg, BitmapScalingMode.NearestNeighbor);
            loupeGrid.Children.Add(_loupeImg);

            // Center 12x12 pixel target crosshair box
            var crossBox = new Border
            {
                Width = 14, Height = 14, BorderBrush = AccentGold, BorderThickness = new Thickness(1.6),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            loupeGrid.Children.Add(crossBox);
            loupeBox.Child = loupeGrid;
            lStack.Children.Add(loupeBox);

            var readRow = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            _liveSwatch = new Border
            {
                Width = 34, Height = 28, CornerRadius = new CornerRadius(7),
                Background = Freeze(new SolidColorBrush(Color.FromRgb(248, 206, 146))),
                BorderBrush = ShellBorder, BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 8, 0)
            };
            DockPanel.SetDock(_liveSwatch, Dock.Left);
            readRow.Children.Add(_liveSwatch);
            var readTxt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _liveHex = new TextBlock { Text = "#F8CE92", FontFamily = UiFont, FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = TextPrimary };
            _liveCoord = new TextBlock { Text = "移动鼠标预览颜色", FontFamily = UiFont, FontSize = 10, Foreground = TextMuted };
            readTxt.Children.Add(_liveHex);
            readTxt.Children.Add(_liveCoord);
            readRow.Children.Add(readTxt);
            lStack.Children.Add(readRow);
            loupeCard.Child = lStack;
            DockPanel.SetDock(loupeCard, Dock.Top);
            sideDock.Children.Add(loupeCard);

            // Color Slots Selector Card
            var slotsCard = new Border
            {
                CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 8, 10, 8),
                Background = CardBg, BorderBrush = CardBorder, BorderThickness = new Thickness(1)
            };
            var sc = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
            _slotsPanel = new StackPanel();
            sc.Content = _slotsPanel;
            slotsCard.Child = sc;
            sideDock.Children.Add(slotsCard);

            Grid.SetColumn(sideDock, 2);
            body.Children.Add(sideDock);

            dock.Children.Add(body);
            shell.Child = dock;
            shadowHost.Child = shell;
            Content = shadowHost;

            RebuildSlotList();
        }

        private Border MakeToolPill(string text, Action onClick)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(7), Padding = new Thickness(9, 4, 9, 4),
                Background = CardBg, BorderBrush = CardBorder, BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Child = new TextBlock { Text = text, FontFamily = UiFont, FontSize = 11.5, Foreground = TextPrimary }
            };
            b.MouseEnter += (s, e) => b.Background = CardHoverBg;
            b.MouseLeave += (s, e) => b.Background = CardBg;
            b.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
            return b;
        }

        public void SyncShadow(bool day)
        {
            if (_shellShadow != null) _shellShadow.Opacity = day ? 0.28 : 0.58;
        }

        public void UpdatePhoto(BitmapSource photo)
        {
            _photo = photo;
            _photoImg.Source = _photo;
            _photoImg.Width = _photo != null ? _photo.PixelWidth : 100;
            _photoImg.Height = _photo != null ? _photo.PixelHeight : 100;
            FitToViewport();
            RebuildSlotList();
        }

        private void FitToViewport()
        {
            if (_photo == null || _viewport.ActualWidth < 10 || _viewport.ActualHeight < 10) return;
            double sx = (_viewport.ActualWidth - 20) / Math.Max(1, _photo.PixelWidth);
            double sy = (_viewport.ActualHeight - 20) / Math.Max(1, _photo.PixelHeight);
            _zoom = Math.Max(0.2, Math.Min(8.0, Math.Min(sx, sy)));
            _panTf.X = (_viewport.ActualWidth - _photo.PixelWidth * _zoom) * 0.5;
            _panTf.Y = (_viewport.ActualHeight - _photo.PixelHeight * _zoom) * 0.5;
            ApplyZoomVisuals();
        }

        private void ZoomAtViewportCenter(double factor)
        {
            ZoomAtPoint(new Point(_viewport.ActualWidth * 0.5, _viewport.ActualHeight * 0.5), factor);
        }

        private void ZoomAtPoint(Point vpPt, double factor)
        {
            if (_photo == null) return;
            double oldZoom = _zoom;
            double newZoom = Math.Max(0.25, Math.Min(24.0, oldZoom * factor));
            double imgX = (vpPt.X - _panTf.X) / oldZoom;
            double imgY = (vpPt.Y - _panTf.Y) / oldZoom;
            _zoom = newZoom;
            _panTf.X = vpPt.X - imgX * newZoom;
            _panTf.Y = vpPt.Y - imgY * newZoom;
            ApplyZoomVisuals();
        }

        private void ApplyZoomVisuals()
        {
            _zoomTf.ScaleX = _zoom;
            _zoomTf.ScaleY = _zoom;
            RenderOptions.SetBitmapScalingMode(_photoImg, _zoom >= 3.0 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
            if (_zoomLabel != null) _zoomLabel.Text = string.Format("{0:0}%", _zoom * 100.0);
        }

        private void OnViewportWheel(object sender, MouseWheelEventArgs e)
        {
            Point pt = e.GetPosition(_viewport);
            double factor = (e.Delta > 0) ? 1.24 : (1.0 / 1.24);
            ZoomAtPoint(pt, factor);
            e.Handled = true;
        }

        private void OnViewportMouseDown(object sender, MouseButtonEventArgs e)
        {
            _isDragging = true;
            _dragMoved = false;
            _dragStartPt = e.GetPosition(_viewport);
            _dragStartPanX = _panTf.X;
            _dragStartPanY = _panTf.Y;
            _viewport.CaptureMouse();
            e.Handled = true;
        }

        private void OnViewportMouseMove(object sender, MouseEventArgs e)
        {
            Point pt = e.GetPosition(_viewport);
            if (_isDragging)
            {
                double dx = pt.X - _dragStartPt.X;
                double dy = pt.Y - _dragStartPt.Y;
                if (Math.Abs(dx) > 4 || Math.Abs(dy) > 4) _dragMoved = true;
                if (_dragMoved)
                {
                    _panTf.X = _dragStartPanX + dx;
                    _panTf.Y = _dragStartPanY + dy;
                }
            }
            UpdateLoupeAt(pt);
        }

        private void OnViewportMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDragging) return;
            _isDragging = false;
            _viewport.ReleaseMouseCapture();
            if (!_dragMoved)
            {
                Point pt = e.GetPosition(_viewport);
                Color col;
                int ix, iy;
                if (TrySampleAtViewport(pt, out col, out ix, out iy))
                {
                    string slot = _getActiveSlot();
                    _onPickColor(slot, col);
                    RebuildSlotList();
                }
            }
            e.Handled = true;
        }

        private bool TrySampleAtViewport(Point vpPt, out Color sampled, out int ix, out int iy)
        {
            sampled = Colors.White;
            ix = 0; iy = 0;
            if (_photo == null) return false;
            ix = (int)Math.Floor((vpPt.X - _panTf.X) / _zoom);
            iy = (int)Math.Floor((vpPt.Y - _panTf.Y) / _zoom);
            if (ix < 0 || iy < 0 || ix >= _photo.PixelWidth || iy >= _photo.PixelHeight) return false;

            if (!_sampleAvg3x3)
            {
                byte[] buf = new byte[4];
                _photo.CopyPixels(new Int32Rect(ix, iy, 1, 1), buf, 4, 0);
                sampled = Color.FromRgb(buf[2], buf[1], buf[0]);
                return true;
            }

            int x0 = Math.Max(0, ix - 1);
            int y0 = Math.Max(0, iy - 1);
            int x1 = Math.Min(_photo.PixelWidth - 1, ix + 1);
            int y1 = Math.Min(_photo.PixelHeight - 1, iy + 1);
            int w = x1 - x0 + 1;
            int h = y1 - y0 + 1;
            int stride = w * 4;
            byte[] data = new byte[stride * h];
            _photo.CopyPixels(new Int32Rect(x0, y0, w, h), data, stride, 0);
            int sr = 0, sg = 0, sb = 0, cnt = 0;
            for (int row = 0; row < h; row++)
            {
                for (int col = 0; col < w; col++)
                {
                    int idx = row * stride + col * 4;
                    sb += data[idx]; sg += data[idx + 1]; sr += data[idx + 2]; cnt++;
                }
            }
            sampled = Color.FromRgb((byte)(sr / cnt), (byte)(sg / cnt), (byte)(sb / cnt));
            return true;
        }

        private void UpdateLoupeAt(Point vpPt)
        {
            Color c;
            int ix, iy;
            if (!TrySampleAtViewport(vpPt, out c, out ix, out iy)) return;

            _liveSwatch.Background = Freeze(new SolidColorBrush(c));
            _liveHex.Text = string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
            _liveCoord.Text = string.Format("像素 ({0}, {1})", ix, iy);

            // Render crisp 11x11 pixel patch around (ix, iy)
            const int half = 5;
            const int sz = 11;
            byte[] patch = new byte[sz * sz * 4];
            int sx0 = Math.Max(0, ix - half);
            int sy0 = Math.Max(0, iy - half);
            int sx1 = Math.Min(_photo.PixelWidth - 1, ix + half);
            int sy1 = Math.Min(_photo.PixelHeight - 1, iy + half);
            int sw = sx1 - sx0 + 1;
            int sh = sy1 - sy0 + 1;
            byte[] src = new byte[sw * sh * 4];
            _photo.CopyPixels(new Int32Rect(sx0, sy0, sw, sh), src, sw * 4, 0);

            for (int dy = 0; dy < sh; dy++)
            {
                int ty = (sy0 + dy) - (iy - half);
                for (int dx = 0; dx < sw; dx++)
                {
                    int tx = (sx0 + dx) - (ix - half);
                    int si = (dy * sw + dx) * 4;
                    int di = (ty * sz + tx) * 4;
                    patch[di] = src[si];
                    patch[di + 1] = src[si + 1];
                    patch[di + 2] = src[si + 2];
                    patch[di + 3] = 255;
                }
            }
            var wb = BitmapSource.Create(sz, sz, 96, 96, PixelFormats.Bgra32, null, patch, sz * 4);
            wb.Freeze();
            _loupeImg.Source = wb;
        }

        private void RebuildSlotList()
        {
            _slotsPanel.Children.Clear();
            _slotsPanel.Children.Add(new TextBlock
            {
                Text = "点选要吸色的目标部位", FontFamily = UiFont, FontSize = 11, FontWeight = FontWeights.SemiBold,
                Foreground = TextSecondary, Margin = new Thickness(0, 0, 0, 6)
            });

            var r = _getRecipe();
            string active = _getActiveSlot();
            AddSlotRow("base", "底毛色", r.BaseColor, active);
            AddSlotRow("mark", "花纹主色", r.MarkColor, active);
            if (r.Pattern == "calico") AddSlotRow("mark2", "三花副色", r.MarkColor2, active);
            AddSlotRow("ruff", "胸毛围脖", r.RuffColor, active);
            AddSlotRow("eyeL", r.Heterochromia ? "左眼瞳色" : "双瞳颜色", r.LeftEyeColor, active);
            if (r.Heterochromia) AddSlotRow("eyeR", "右眼瞳色", r.RightEyeColor, active);
            AddSlotRow("nose", "鼻头 / 耳内", r.NoseColor, active);
        }

        private void AddSlotRow(string key, string label, Color c, string activeKey)
        {
            bool act = (key == activeKey);
            var row = new Border
            {
                CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(0, 0, 0, 5),
                Background = act ? CardActiveBg : Brushes.Transparent,
                BorderBrush = act ? CardActiveBorder : DividerBrush,
                BorderThickness = new Thickness(act ? 1.2 : 1.0),
                Cursor = Cursors.Hand,
                Child = new DockPanel
                {
                    Children =
                    {
                        new Border
                        {
                            Width = 16, Height = 16, CornerRadius = new CornerRadius(8),
                            Background = Freeze(new SolidColorBrush(c)),
                            BorderBrush = ShellBorder, BorderThickness = new Thickness(1),
                            Margin = new Thickness(0, 0, 8, 0)
                        },
                        new TextBlock
                        {
                            Text = label, FontFamily = UiFont, FontSize = 11.5,
                            FontWeight = act ? FontWeights.Bold : FontWeights.Normal,
                            Foreground = act ? AccentGold : TextPrimary,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    }
                }
            };
            row.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            row.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                _onSelectSlot(key);
                RebuildSlotList();
            };
            _slotsPanel.Children.Add(row);
        }

        public void ShowForScreenshot(double presetZoom)
        {
            ShowInTaskbar = false;
            Left = -2400;
            Top = 80;
            Show();
            UpdateLayout();
            FitToViewport();
            if (presetZoom > 0)
            {
                ZoomAtViewportCenter(presetZoom);
                UpdateLoupeAt(new Point(_viewport.ActualWidth * 0.5, _viewport.ActualHeight * 0.42));
            }
            UpdateLayout();
        }
    }
}
