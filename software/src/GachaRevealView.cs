using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace RagdollClack
{
    internal sealed class GachaRevealView : Grid
    {
        private static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI, Segoe UI");
        private static readonly Brush GiftGold = Solid(249, 202, 126);
        private readonly ControlCenterTheme _theme;
        private readonly Func<List<GachaRollResult>> _open;
        private readonly Action<GachaRollResult> _equip;
        private readonly Func<GachaRollResult, bool> _isEquipped;
        private readonly Action _close;
        private readonly Grid _stage = new Grid { Height = 190, ClipToBounds = true };
        private readonly Grid _footer = new Grid { Height = 38 };
        private readonly Border _stageFrame;
        private readonly TextBlock _phase;
        private readonly TextBlock _title;
        private readonly TextBlock _detail;
        private readonly List<BitmapSource> _previews = new List<BitmapSource>();
        private readonly TranslateTransform _lidOffset = new TranslateTransform();
        private readonly RotateTransform _lidTurn = new RotateTransform(0, 82, 63);
        private Color _currentStageTint = Color.FromRgb(230, 176, 102);
        private bool _isResultStage;
        private Button _primary;
        private List<GachaRollResult> _results;
        private int _index;
        private bool _opening;

        public GachaRevealView(ControlCenterTheme theme, int count, Func<List<GachaRollResult>> open, Action<GachaRollResult> equip,
            Func<GachaRollResult, bool> isEquipped, Action close)
        {
            _theme = theme;
            _open = open;
            _equip = equip;
            _isEquipped = isEquipped;
            _close = close;
            _phase = Label("", 12, _theme.Accent, true);
            _title = Label("", 20, _theme.Text, true);
            _detail = Label("", 12, _theme.TextSoft, false);
            KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
            Children.Add(new Border
            {
                CornerRadius = new CornerRadius(18),
                Background = _theme.Surface(0x520C0C10, 0x3CEAE3F0, 0.50)
            });

            var panel = new Grid();
            foreach (double height in new[] { 31.0, 10, 192, 12, 28, 38, 10, 38 })
                panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(height) });
            var modal = new Border
            {
                Width = 404, Margin = new Thickness(18), Padding = new Thickness(16, 12, 16, 14),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Background = _theme.Surface(0xF21D1C21, 0xF5FFFEFA, 0.24),
                BorderBrush = _theme.CardEdge, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 22, ShadowDepth = 6, Opacity = 0.22 },
                Child = panel
            };
            Children.Add(modal);

            var heading = new Grid();
            heading.Children.Add(_phase);
            var exit = Command("×", "关闭开盒", _close, false, 32);
            exit.HorizontalAlignment = HorizontalAlignment.Right;
            heading.Children.Add(exit);
            Place(panel, heading, 0);
            _stageFrame = new Border { Child = _stage, CornerRadius = new CornerRadius(10), BorderBrush = _theme.CardEdge, BorderThickness = new Thickness(1) };
            Place(panel, _stageFrame, 2);
            Place(panel, _title, 4);
            _detail.TextWrapping = TextWrapping.Wrap;
            _detail.TextTrimming = TextTrimming.CharacterEllipsis;
            _detail.MaxHeight = 36;
            Place(panel, _detail, 5);
            Place(panel, _footer, 7);

            _phase.Text = "盲盒 · " + count + " 盒";
            _title.Text = "待开启";
            RefreshStageTheme();
            var gift = new Viewbox { Width = 164, Height = 160, Child = DrawGift() };
            gift.VerticalAlignment = VerticalAlignment.Center;
            var boxFace = Command("", "打开盒面", Open, false, 210);
            boxFace.Content = gift;
            boxFace.Height = 176;
            boxFace.Foreground = _theme.Accent;
            boxFace.Background = Brushes.Transparent;
            boxFace.BorderBrush = Brushes.Transparent;
            _stage.Children.Add(boxFace);
            var openButton = Command(count == 1 ? "开盒" : "开启 " + count + " 盒", "开盒", Open, true, 140);
            _footer.Children.Add(openButton);
            _primary = openButton;

            _theme.Changed += RefreshStageTheme;
            Unloaded += (s, e) => _theme.Changed -= RefreshStageTheme;
        }

        internal void ShowResultForScreenshot(List<GachaRollResult> results)
        {
            if (results == null || results.Count == 0) return;
            _results = results;
            _previews.Clear();
            foreach (var roll in _results) _previews.Add(null);
            _index = 0;
            _opening = false;
            ShowResult();
        }

        private void RefreshStageTheme()
        {
            _stage.Background = StageFill(_currentStageTint);
            if (_isResultStage)
            {
                Color c = _currentStageTint;
                _stageFrame.BorderBrush = _theme.IsDay
                    ? WithAlpha(135, (byte)(c.R * 0.58 + 56), (byte)(c.G * 0.58 + 56), (byte)(c.B * 0.58 + 56))
                    : WithAlpha(120, c.R, c.G, c.B);
            }
            else
            {
                _stageFrame.BorderBrush = _theme.CardEdge;
            }
        }

        public void FocusAction()
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (IsLoaded && _primary != null) _primary.Focus();
            }));
        }

        public bool HandleKey(Key key)
        {
            if (key == Key.Escape) { _close(); return true; }
            if (_results == null || _opening) return false;
            if (key == Key.Left) { Move(-1); return true; }
            if (key == Key.Right) { Move(1); return true; }
            return false;
        }

        private void Open()
        {
            if (_opening || _results != null) return;
            _opening = true;
            _results = _open();
            if (_results.Count == 0) { _close(); return; }
            foreach (var roll in _results) _previews.Add(null);
            if (!SystemParameters.ClientAreaAnimation) { FinishOpening(); return; }

            _title.Text = "开启中…";
            _stage.IsEnabled = false;
            _primary.IsEnabled = false;
            var lift = Motion(0, -35, 250);
            lift.Completed += (s, e) => { if (IsLoaded) FinishOpening(); };
            _lidOffset.BeginAnimation(TranslateTransform.YProperty, lift);
            _lidTurn.BeginAnimation(RotateTransform.AngleProperty, Motion(0, -13, 250));
        }

        private void FinishOpening()
        {
            _opening = false;
            _stage.IsEnabled = true;
            ShowResult();
        }

        private void Move(int step)
        {
            int next = _index + step;
            if (next < 0 || next >= _results.Count) return;
            _index = next;
            ShowResult();
        }

        private void ShowResult()
        {
            var roll = _results[_index];
            var item = roll.Item;
            var tint = GachaEngine.RarityColors[item.Rarity];
            var tintBrush = _theme.RarityInk(tint);
            _currentStageTint = tint;
            _isResultStage = true;
            _phase.Text = GachaEngine.RarityLabels[item.Rarity] + (roll.IsNew ? "  ·  新获得" : "");
            _phase.Foreground = tintBrush;
            AutomationProperties.SetLiveSetting(_phase, AutomationLiveSetting.Polite);
            _title.Text = item.DisplayName(roll.AppearanceNumber);
            _detail.Text = item.IsWearable ? "可佩戴  ·  已拥有 ×" + roll.NewCount : item.Desc + "  ·  已拥有 ×" + roll.NewCount;
            RefreshStageTheme();
            _stage.Children.Clear();

            var snapshot = _previews[_index] ?? (_previews[_index] = AccessoryArt.GetRevealPreview(item, roll.AppearanceNumber));
            FrameworkElement artwork;
            if (snapshot != null)
            {
                var image = new Image { Source = snapshot, Width = 235, Height = 184, Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                artwork = image;
            }
            else artwork = Label(item.Icon, 76, tintBrush, false);
            artwork.HorizontalAlignment = HorizontalAlignment.Center;
            artwork.VerticalAlignment = VerticalAlignment.Center;
            AutomationProperties.SetName(artwork, _title.Text);
            _stage.Children.Add(artwork);
            if (SystemParameters.ClientAreaAnimation)
            {
                var rise = new TranslateTransform();
                artwork.RenderTransform = rise;
                artwork.BeginAnimation(OpacityProperty, Motion(0.22, 1, 220));
                rise.BeginAnimation(TranslateTransform.YProperty, Motion(9, 0, 240));
            }

            if (_results.Count > 1)
            {
                AddArrow("‹", "上一件", -1, HorizontalAlignment.Left);
                AddArrow("›", "下一件", 1, HorizontalAlignment.Right);
                var position = Label((_index + 1) + " / " + _results.Count, 11, _theme.TextMuted, true);
                position.VerticalAlignment = VerticalAlignment.Bottom;
                position.Margin = new Thickness(0, 0, 0, 6);
                _stage.Children.Add(position);
            }

            BuildResultActions(roll, true);
        }

        private void AddArrow(string glyph, string name, int direction, HorizontalAlignment align)
        {
            var arrow = Command(glyph, name, () => Move(direction), false, 32);
            arrow.FontSize = 21;
            arrow.HorizontalAlignment = align;
            arrow.Margin = new Thickness(8, 0, 8, 0);
            int next = _index + direction;
            arrow.IsEnabled = next >= 0 && next < _results.Count;
            _stage.Children.Add(arrow);
        }

        private void BuildResultActions(GachaRollResult roll, bool focus)
        {
            _footer.Children.Clear();
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            if (roll.Item.IsWearable)
            {
                bool worn = _isEquipped(roll);
                var equip = Command(worn ? "已佩戴" : "立即佩戴", "立即佩戴", () =>
                {
                    _equip(roll);
                    BuildResultActions(roll, true);
                }, !worn, 112);
                equip.IsEnabled = !worn;
                equip.Margin = new Thickness(0, 0, 8, 0);
                actions.Children.Add(equip);
            }
            bool more = _index + 1 < _results.Count;
            _primary = Command(more ? "下一件" : "完成", more ? "下一件奖品" : "完成开盒", () =>
            {
                if (more) Move(1);
                else _close();
            }, !roll.Item.IsWearable || _isEquipped(roll), 112);
            actions.Children.Add(_primary);
            _footer.Children.Add(actions);
            if (focus) FocusAction();
        }

        private Canvas DrawGift()
        {
            var gift = new Canvas { Width = 164, Height = 148, IsHitTestVisible = false };
            var shadow = new Ellipse { Width = 132, Height = 10, Fill = _theme.Surface(0x5009070C, 0x243A322C, 0.45) };
            Canvas.SetLeft(shadow, 16);
            Canvas.SetTop(shadow, 132);
            gift.Children.Add(shadow);
            gift.Children.Add(Shape("M 23,66 L 140,66 L 132,119 Q 131,128 122,130 L 42,130 Q 33,128 32,119 Z",
                new LinearGradientBrush(Color.FromRgb(173, 100, 83), Color.FromRgb(111, 60, 64), 90), WithAlpha(230, 237, 155, 117), 1.4));
            gift.Children.Add(Shape("M 69,67 L 94,67 L 91,129 L 72,129 Z",
                new LinearGradientBrush(Color.FromRgb(252, 203, 128), Color.FromRgb(206, 144, 85), 90), null, 0));
            gift.Children.Add(Shape("M 82,90 L 88,99 L 82,108 L 76,99 Z", Solid(133, 72, 66), null, 0));

            var lid = new Canvas { Width = 164, Height = 148 };
            var transform = new TransformGroup();
            transform.Children.Add(_lidTurn);
            transform.Children.Add(_lidOffset);
            lid.RenderTransform = transform;
            lid.Children.Add(Shape("M 81,53 C 56,53 44,46 46,36 C 49,20 68,29 82,49 C 94,30 114,23 118,36 C 122,47 108,55 82,54 Z",
                Solid(213, 146, 84), GiftGold, 2.0));
            lid.Children.Add(Shape("M 19,54 Q 19,48 25,48 L 139,48 Q 145,48 145,54 L 145,70 Q 145,75 139,75 L 25,75 Q 19,75 19,70 Z",
                new LinearGradientBrush(Color.FromRgb(207, 122, 100), Color.FromRgb(153, 76, 72), 90), WithAlpha(235, 242, 161, 128), 1.4));
            lid.Children.Add(Shape("M 68,49 L 96,49 L 96,74 L 68,74 Z", GiftGold, null, 0));
            lid.Children.Add(Shape("M 25,55 L 64,55 M 100,55 L 139,55", null, WithAlpha(90, 255, 220, 177), 1.2));
            gift.Children.Add(lid);
            return gift;
        }

        private static Path Shape(string geometry, Brush fill, Brush stroke, double thickness)
        {
            return new Path { Data = Geometry.Parse(geometry), Fill = fill, Stroke = stroke, StrokeThickness = thickness, StrokeLineJoin = PenLineJoin.Round };
        }

        private Button Command(string content, string name, Action click, bool bright, double width)
        {
            var border = new FrameworkElementFactory(typeof(Border), "Outline");
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
            presenter.SetValue(VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
            border.AppendChild(presenter);
            var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
            var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BorderBrushProperty, _theme.SelectedEdge, "Outline"));
            template.Triggers.Add(hover);
            var focus = new Trigger { Property = IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, _theme.SelectedEdge, "Outline"));
            template.Triggers.Add(focus);
            var disabled = new Trigger { Property = IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(OpacityProperty, 0.48));
            template.Triggers.Add(disabled);
            var primaryBg = _theme.Surface(0xFFF9CA7E, 0xFF617966, 0.16);
            var secondaryBg = _theme.Surface(0xF2282730, 0xF5F2EEE6, 0.18);
            var button = new Button
            {
                Template = template, Content = content, FontFamily = UiFont, FontSize = 13, FontWeight = FontWeights.SemiBold,
                Width = width, Height = 32, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                Foreground = bright ? _theme.Solid(0xFF2E1F1B, 0xFFFFFFFF) : _theme.Text,
                Background = bright ? primaryBg : secondaryBg,
                BorderBrush = bright ? primaryBg : _theme.CardEdge
            };
            AutomationProperties.SetName(button, name);
            button.ToolTip = name;
            button.Click += (s, e) => click();
            return button;
        }

        private static TextBlock Label(string text, double size, Brush color, bool bold)
        {
            return new TextBlock { Text = text, FontFamily = UiFont, FontSize = size, Foreground = color,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center };
        }

        private Brush StageFill(Color tint)
        {
            double opacity = 1.0 - Math.Max(0, Math.Min(AppSettings.MaxWindowTransparency, _theme.Transparency))
                / (double)AppSettings.MaxWindowTransparency * 0.22;
            byte a = (byte)Math.Round(248 * opacity);
            var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0.8, 1) };
            if (_theme.IsDay)
            {
                brush.GradientStops.Add(new GradientStop(Color.FromArgb(a,
                    (byte)(244 + (tint.R - 244) / 6),
                    (byte)(240 + (tint.G - 240) / 6),
                    (byte)(246 + (tint.B - 246) / 6)), 0));
                brush.GradientStops.Add(new GradientStop(Color.FromArgb(a, 250, 248, 244), 1));
            }
            else
            {
                brush.GradientStops.Add(new GradientStop(Color.FromArgb(a,
                    (byte)(25 + tint.R / 10),
                    (byte)(24 + tint.G / 10),
                    (byte)(31 + tint.B / 10)), 0));
                brush.GradientStops.Add(new GradientStop(Color.FromArgb(a, 24, 23, 28), 1));
            }
            brush.Freeze();
            return brush;
        }

        private static DoubleAnimation Motion(double from, double to, int ms)
        {
            return new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        }

        private static Brush Solid(byte r, byte g, byte b) { return WithAlpha(255, r, g, b); }
        private static Brush WithAlpha(byte a, byte r, byte g, byte b)
        {
            var bsh = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            bsh.Freeze();
            return bsh;
        }

        private static void Place(Grid parent, UIElement element, int row)
        {
            SetRow(element, row);
            parent.Children.Add(element);
        }
    }
}
