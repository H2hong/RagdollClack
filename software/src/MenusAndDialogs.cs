using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace RagdollClack
{
    internal static class PetMenuTheme
    {
        public static LinearGradientBrush MakeGlassBrush(AppSettings s)
        {
            bool isDay = s != null && s.UseDayTheme;
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0.25, 1) };
            if (isDay)
            {
                g.GradientStops.Add(new GradientStop(WithPanelAlpha(s, 0xFFFEFA, 199), 0.0));
                g.GradientStops.Add(new GradientStop(WithPanelAlpha(s, 0xF4F0F5, 199), 0.55));
                g.GradientStops.Add(new GradientStop(WithPanelAlpha(s, 0xEDE7F1, 199), 1.0));
            }
            else
            {
                g.GradientStops.Add(new GradientStop(WithPanelAlpha(s, 0x1C202A, 202), 0.0));
                g.GradientStops.Add(new GradientStop(WithPanelAlpha(s, 0x141720, 192), 0.55));
                g.GradientStops.Add(new GradientStop(WithPanelAlpha(s, 0x10131A, 198), 1.0));
            }
            g.Freeze();
            return g;
        }

        public static Color SurfaceTop(AppSettings s)
        {
            bool isDay = s != null && s.UseDayTheme;
            return isDay ? WithPanelAlpha(s, 0xFFFEFA, 199) : WithPanelAlpha(s, 0x1C202A, 202);
        }

        public static Color SurfaceBottom(AppSettings s)
        {
            bool isDay = s != null && s.UseDayTheme;
            return isDay ? WithPanelAlpha(s, 0xEDE7F1, 199) : WithPanelAlpha(s, 0x10131A, 198);
        }

        public static Color Text(AppSettings s) { return Pick(s, Color.FromRgb(245, 247, 252), Color.FromRgb(52, 59, 53)); }
        public static Color Muted(AppSettings s) { return Pick(s, Color.FromArgb(184, 196, 204, 222), Color.FromRgb(110, 116, 111)); }
        public static Color Gold(AppSettings s) { return Pick(s, Color.FromRgb(255, 206, 102), Color.FromRgb(97, 121, 102)); }
        public static Color Danger(AppSettings s) { return Pick(s, Color.FromRgb(255, 132, 140), Color.FromRgb(190, 83, 83)); }
        public static Color Status(AppSettings s) { return Pick(s, Color.FromRgb(88, 214, 255), Color.FromRgb(97, 121, 102)); }
        public static Color Border(AppSettings s) { return Pick(s, Color.FromArgb(0x44, 255, 255, 255), Color.FromArgb(0xEE, 204, 189, 224)); }
        public static Color Divider(AppSettings s) { return Pick(s, Color.FromArgb(0x22, 255, 255, 255), Color.FromArgb(0xC8, 220, 210, 232)); }
        public static Color Hover(AppSettings s) { return Pick(s, Color.FromArgb(0x28, 255, 255, 255), Color.FromArgb(0xD8, 228, 236, 229)); }
        public static Color DangerHover(AppSettings s) { return Pick(s, Color.FromArgb(0x46, 235, 72, 82), Color.FromArgb(0xE8, 250, 225, 231)); }
        public static double ShadowOpacity(AppSettings s) { return (s != null && s.UseDayTheme) ? 0.24 : 0.46; }

        private static Color Pick(AppSettings s, Color night, Color day)
        {
            return (s != null && s.UseDayTheme) ? day : night;
        }

        private static Color WithPanelAlpha(AppSettings s, uint rgb, int defaultAlpha)
        {
            int transparency = s == null
                ? AppSettings.DefaultWindowTransparency
                : Math.Max(0, Math.Min(AppSettings.MaxWindowTransparency, s.WindowTransparency));
            double shift = (AppSettings.DefaultWindowTransparency - transparency) / 100.0;
            double alpha = defaultAlpha + (shift > 0
                ? (255 - defaultAlpha) * shift / (AppSettings.DefaultWindowTransparency / 100.0)
                : 255 * shift);
            byte a = (byte)Math.Max(0, Math.Min(255, Math.Round(alpha)));
            return Color.FromArgb(a, (byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF));
        }
    }

    /// <summary>
    /// Frosted-glass WPF tray context menu that shares the Control Center's exact Day/Night palette and window transparency.
    /// </summary>
    internal sealed class TrayContextWindow : Window
    {
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private const string ShortcutHint = "Ctrl+Alt+Space";
        private const double ShadowPad = 14.0;
        private static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI, Segoe UI");

        private readonly PetWindow _ownerPet;
        private readonly Action _openAction;
        private readonly Action _toggleBackgroundAction;
        private readonly Action _toggleDodgeAction;
        private readonly Action _exitAction;
        private readonly StackPanel _itemsPanel;
        private readonly Border _menuCard;
        private readonly ScaleTransform _popScale;
        private readonly DropShadowEffect _shadow;
        private readonly List<MenuEntry> _entries = new List<MenuEntry>();
        private int _selectedIndex = -1;
        private bool _allowClose = false;
        private bool _suppressAutoClose = false;

        private Brush _hoverBg, _dangerHoverBg, _accentGold, _accentStatus, _textPrimary, _textMuted, _inactiveDot, _dangerText, _dividerBrush;

        private sealed class MenuEntry
        {
            public Border Container;
            public bool IsDanger;
            public Action Invoke;
        }

        private static Brush Freeze(Brush b) { b.Freeze(); return b; }

        public TrayContextWindow(PetWindow ownerPet, Action open, Action toggleBackground, Action toggleDodge, Action exit)
        {
            _ownerPet = ownerPet;
            _openAction = open;
            _toggleBackgroundAction = toggleBackground;
            _toggleDodgeAction = toggleDodge;
            _exitAction = exit;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            Width = 258;
            SizeToContent = SizeToContent.Height;

            _popScale = new ScaleTransform(0.95, 0.95);
            _shadow = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 20,
                ShadowDepth = 6,
                Opacity = 0.42
            };

            _itemsPanel = new StackPanel();
            _menuCard = new Border
            {
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(6, 7, 6, 7),
                RenderTransformOrigin = new Point(0.5, 0.92),
                RenderTransform = _popScale,
                Child = _itemsPanel,
                Effect = _shadow
            };

            Content = new Border
            {
                Padding = new Thickness(ShadowPad),
                Background = Brushes.Transparent,
                Child = _menuCard
            };

            ApplyMenuTheme();

            PreviewKeyDown += OnMenuKeyDown;
            Deactivated += (s, e) =>
            {
                if (!_suppressAutoClose && IsVisible) Hide();
            };
            Closing += (s, e) =>
            {
                if (!_allowClose) { e.Cancel = true; Hide(); }
            };
        }

        public void ForceClose()
        {
            _allowClose = true;
            Close();
        }

        private void ApplyMenuTheme()
        {
            var settings = _ownerPet.Settings;
            _menuCard.Background = PetMenuTheme.MakeGlassBrush(settings);
            _menuCard.BorderBrush = Freeze(new SolidColorBrush(PetMenuTheme.Border(settings)));
            _shadow.Opacity = PetMenuTheme.ShadowOpacity(settings);

            _hoverBg = Freeze(new SolidColorBrush(PetMenuTheme.Hover(settings)));
            _dangerHoverBg = Freeze(new SolidColorBrush(PetMenuTheme.DangerHover(settings)));
            _accentGold = Freeze(new SolidColorBrush(PetMenuTheme.Gold(settings)));
            _accentStatus = Freeze(new SolidColorBrush(PetMenuTheme.Status(settings)));
            _textPrimary = Freeze(new SolidColorBrush(PetMenuTheme.Text(settings)));
            Color muted = PetMenuTheme.Muted(settings);
            _textMuted = Freeze(new SolidColorBrush(muted));
            _inactiveDot = Freeze(new SolidColorBrush(Color.FromArgb(135, muted.R, muted.G, muted.B)));
            _dangerText = Freeze(new SolidColorBrush(PetMenuTheme.Danger(settings)));
            _dividerBrush = Freeze(new SolidColorBrush(PetMenuTheme.Divider(settings)));
        }

        private void RebuildItems()
        {
            ApplyMenuTheme();
            _itemsPanel.Children.Clear();
            _entries.Clear();
            _selectedIndex = -1;

            var st = _ownerPet.Settings;
            AddActionItem(MakeStarIcon(_accentGold), "打开控制中心", ShortcutHint, false, () =>
            {
                Hide();
                if (_openAction != null) _openAction();
            });
            AddToggleItem(
                st.BackgroundMode ? "显示桌宠（退出后台）" : "隐藏桌宠（后台模式）",
                st.BackgroundMode,
                () =>
                {
                    Hide();
                    if (_toggleBackgroundAction != null) _toggleBackgroundAction();
                });
            AddToggleItem(
                st.DodgeMode ? "关闭躲避模式" : "开启躲避模式",
                st.DodgeMode,
                () =>
                {
                    Hide();
                    if (_toggleDodgeAction != null) _toggleDodgeAction();
                });

            _itemsPanel.Children.Add(new Border
            {
                Height = 1,
                Background = _dividerBrush,
                Margin = new Thickness(8, 5, 8, 5)
            });

            AddActionItem(MakePowerIcon(_dangerText), "退出桌宠", null, true, () =>
            {
                Hide();
                if (_exitAction != null) _exitAction();
            });
        }

        private static FrameworkElement MakeStarIcon(Brush fill)
        {
            var icon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 7,0.5 L 8.9,5.1 L 13.5,7 L 8.9,8.9 L 7,13.5 L 5.1,8.9 L 0.5,7 L 5.1,5.1 Z"),
                Fill = fill,
                Width = 14,
                Height = 14,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var host = new Grid { Width = 20, Height = 16, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            host.Children.Add(icon);
            return host;
        }

        private static FrameworkElement MakePowerIcon(Brush stroke)
        {
            var arc = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 9.6,3.2 A 5,5 0 1 1 4.4,3.2 M 7,1.4 L 7,6.4"),
                Stroke = stroke,
                StrokeThickness = 1.6,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = 14,
                Height = 14,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var host = new Grid { Width = 20, Height = 16, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            host.Children.Add(arc);
            return host;
        }

        private void AddActionItem(FrameworkElement iconElem, string label, string hint, bool isDanger, Action onClick)
        {
            var row = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(iconElem, Dock.Left);
            row.Children.Add(iconElem);

            if (!string.IsNullOrEmpty(hint))
            {
                var h = new TextBlock
                {
                    Text = hint,
                    FontFamily = UiFont,
                    FontSize = 10,
                    Foreground = _textMuted,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 0, 2, 0)
                };
                DockPanel.SetDock(h, Dock.Right);
                row.Children.Add(h);
            }

            row.Children.Add(new TextBlock
            {
                Text = label,
                FontFamily = UiFont,
                FontSize = 12.5,
                FontWeight = isDanger ? FontWeights.Medium : FontWeights.Normal,
                Foreground = isDanger ? _dangerText : _textPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });

            RegisterItem(row, isDanger, onClick);
        }

        private void AddToggleItem(string label, bool isOn, Action onClick)
        {
            var row = new DockPanel { LastChildFill = true };
            var dotWrap = new Grid { Width = 20, Height = 16, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            dotWrap.Children.Add(new Ellipse
            {
                Width = 7,
                Height = 7,
                Fill = isOn ? _accentStatus : _inactiveDot,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(dotWrap, Dock.Left);
            row.Children.Add(dotWrap);

            if (isOn)
            {
                var stateTxt = new TextBlock
                {
                    Text = "已开启",
                    FontFamily = UiFont,
                    FontSize = 10,
                    Foreground = _accentStatus,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 0, 2, 0)
                };
                DockPanel.SetDock(stateTxt, Dock.Right);
                row.Children.Add(stateTxt);
            }

            row.Children.Add(new TextBlock
            {
                Text = label,
                FontFamily = UiFont,
                FontSize = 12.5,
                Foreground = _textPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });

            RegisterItem(row, false, onClick);
        }

        private void RegisterItem(UIElement content, bool isDanger, Action onClick)
        {
            int idx = _entries.Count;
            var item = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8, 7, 8, 7),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = content
            };
            var entry = new MenuEntry { Container = item, IsDanger = isDanger, Invoke = onClick };
            _entries.Add(entry);
            item.MouseEnter += (s, e) => SetSelectedIndex(idx);
            item.MouseLeave += (s, e) =>
            {
                if (_selectedIndex == idx) SetSelectedIndex(-1);
            };
            item.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                if (onClick != null) onClick();
            };
            _itemsPanel.Children.Add(item);
        }

        private void SetSelectedIndex(int idx)
        {
            if (_selectedIndex >= 0 && _selectedIndex < _entries.Count)
            {
                _entries[_selectedIndex].Container.Background = Brushes.Transparent;
            }
            _selectedIndex = idx;
            if (_selectedIndex >= 0 && _selectedIndex < _entries.Count)
            {
                var cur = _entries[_selectedIndex];
                cur.Container.Background = cur.IsDanger ? _dangerHoverBg : _hoverBg;
            }
        }

        private void OnMenuKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Hide();
            }
            else if (e.Key == Key.Down && _entries.Count > 0)
            {
                e.Handled = true;
                SetSelectedIndex((_selectedIndex + 1) % _entries.Count);
            }
            else if (e.Key == Key.Up && _entries.Count > 0)
            {
                e.Handled = true;
                SetSelectedIndex(_selectedIndex <= 0 ? _entries.Count - 1 : _selectedIndex - 1);
            }
            else if ((e.Key == Key.Enter || e.Key == Key.Space) && _selectedIndex >= 0 && _selectedIndex < _entries.Count)
            {
                e.Handled = true;
                var action = _entries[_selectedIndex].Invoke;
                if (action != null) action();
            }
        }

        public void ShowAtScreenPixel(Drawing.Point physCursor)
        {
            _suppressAutoClose = false;
            RebuildItems();
            Measure(new Size(Width, double.PositiveInfinity));

            // First show at opacity 0 if needed so PresentationSource has exact monitor DPI.
            PositionNearPixel(physCursor);
            Opacity = 0;
            _popScale.ScaleX = 0.95;
            _popScale.ScaleY = 0.95;
            Show();
            UpdateLayout();
            PositionNearPixel(physCursor);

            try
            {
                var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero) SetForegroundWindow(hwnd);
            }
            catch { }
            Activate();
            Focus();

            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(110))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            var sx = new DoubleAnimation(0.95, 1.0, TimeSpan.FromMilliseconds(120))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            var sy = new DoubleAnimation(0.95, 1.0, TimeSpan.FromMilliseconds(120))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            BeginAnimation(OpacityProperty, fade);
            _popScale.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
            _popScale.BeginAnimation(ScaleTransform.ScaleYProperty, sy);
        }

        private void PositionNearPixel(Drawing.Point physCursor)
        {
            double scaleX = 1.0, scaleY = 1.0;
            var src = PresentationSource.FromVisual(this) ?? PresentationSource.FromVisual(_ownerPet);
            if (src != null && src.CompositionTarget != null)
            {
                var m = src.CompositionTarget.TransformFromDevice;
                scaleX = m.M11;
                scaleY = m.M22;
            }

            var screen = WinForms.Screen.FromPoint(physCursor);
            Rect bounds = new Rect(
                screen.Bounds.Left * scaleX,
                screen.Bounds.Top * scaleY,
                screen.Bounds.Width * scaleX,
                screen.Bounds.Height * scaleY);
            Rect work = new Rect(
                screen.WorkingArea.Left * scaleX,
                screen.WorkingArea.Top * scaleY,
                screen.WorkingArea.Width * scaleX,
                screen.WorkingArea.Height * scaleY);

            double cursorX = physCursor.X * scaleX;
            double cursorY = physCursor.Y * scaleY;
            double totalW = ActualWidth > 1 ? ActualWidth : Width;
            double totalH = ActualHeight > 1 ? ActualHeight : Math.Max(150.0, DesiredSize.Height);
            double cardW = Math.Max(120.0, totalW - ShadowPad * 2.0);
            double cardH = Math.Max(100.0, totalH - ShadowPad * 2.0);

            double cardLeft = (cursorX + cardW <= bounds.Right - 6.0)
                ? (cursorX - 4.0)
                : (cursorX - cardW + 4.0);
            cardLeft = Math.Max(bounds.Left + 6.0, Math.Min(cardLeft, bounds.Right - cardW - 6.0));

            bool openAbove = cursorY >= bounds.Top + bounds.Height * 0.5;
            double cardTop;
            if (openAbove)
            {
                cardTop = cursorY - cardH - 6.0;
                if (cursorY >= work.Bottom - 2.0)
                {
                    cardTop = Math.Min(cardTop, work.Bottom - cardH - 6.0);
                }
                _menuCard.RenderTransformOrigin = new Point(0.5, 0.94);
            }
            else
            {
                cardTop = cursorY + 6.0;
                if (cursorY <= work.Top + 2.0)
                {
                    cardTop = Math.Max(cardTop, work.Top + 6.0);
                }
                _menuCard.RenderTransformOrigin = new Point(0.5, 0.06);
            }
            cardTop = Math.Max(bounds.Top + 6.0, Math.Min(cardTop, bounds.Bottom - cardH - 6.0));

            Left = cardLeft - ShadowPad;
            Top = cardTop - ShadowPad;
        }

        public void ShowForScreenshot()
        {
            _suppressAutoClose = true;
            RebuildItems();
            var work = SystemParameters.WorkArea;
            Left = work.Left + 160;
            Top = work.Top + 160;
            Opacity = 1.0;
            _popScale.ScaleX = 1.0;
            _popScale.ScaleY = 1.0;
            Show();
            UpdateLayout();
        }
    }

    /// <summary>
    /// Sleek frosted-glass right-click quick menu on the pet (modern replacement for WinForms ContextMenuStrip).
    /// </summary>
    internal sealed class QuickContextWindow : Window
    {
        private readonly PetWindow _ownerPet;
        private readonly StackPanel _itemsPanel;
        private readonly ScaleTransform _popScale;
        private Border _menuCard;
        private bool _allowClose = false;
        private bool _suppressAutoClose = false;

        private Brush GlassBg, GlassBorder, HoverBg, DangerHoverBg, AccentGold, AccentCyan, TextPrimary, TextMuted, DividerBrush;
        private Brush InactiveDot;
        private Brush DangerText;

        private static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI, Segoe UI");

        private static Brush Freeze(Brush b) { b.Freeze(); return b; }

        private static Color WithAlpha(Color color, byte alpha)
        {
            return Color.FromArgb(alpha, color.R, color.G, color.B);
        }

        private static Brush MakeSurface(AppSettings settings)
        {
            return PetMenuTheme.MakeGlassBrush(settings);
        }

        private void ApplyMenuTheme()
        {
            var settings = _ownerPet.Settings;
            GlassBg = MakeSurface(settings);
            GlassBorder = Freeze(new SolidColorBrush(PetMenuTheme.Border(settings)));
            HoverBg = Freeze(new SolidColorBrush(PetMenuTheme.Hover(settings)));
            DangerHoverBg = Freeze(new SolidColorBrush(PetMenuTheme.DangerHover(settings)));
            AccentGold = Freeze(new SolidColorBrush(PetMenuTheme.Gold(settings)));
            AccentCyan = Freeze(new SolidColorBrush(PetMenuTheme.Status(settings)));
            TextPrimary = Freeze(new SolidColorBrush(PetMenuTheme.Text(settings)));
            TextMuted = Freeze(new SolidColorBrush(PetMenuTheme.Muted(settings)));
            DividerBrush = Freeze(new SolidColorBrush(PetMenuTheme.Divider(settings)));
            InactiveDot = Freeze(new SolidColorBrush(WithAlpha(PetMenuTheme.Muted(settings), 135)));
            DangerText = Freeze(new SolidColorBrush(PetMenuTheme.Danger(settings)));

            // The menu window is reused; update its existing surface, not only cached theme fields.
            if (_menuCard != null)
            {
                _menuCard.Background = GlassBg;
                _menuCard.BorderBrush = GlassBorder;
                var eff = _menuCard.Effect as DropShadowEffect;
                if (eff != null) eff.Opacity = PetMenuTheme.ShadowOpacity(settings);
            }
        }

        public QuickContextWindow(PetWindow ownerPet)
        {
            _ownerPet = ownerPet;
            ApplyMenuTheme();
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            Width = 248;
            SizeToContent = SizeToContent.Height;

            _popScale = new ScaleTransform(0.95, 0.95);
            var rootWrap = new Border
            {
                Padding = new Thickness(14),
                Background = Brushes.Transparent
            };

            _itemsPanel = new StackPanel();
            _menuCard = new Border
            {
                Background = GlassBg,
                BorderBrush = GlassBorder,
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(6, 7, 6, 7),
                RenderTransformOrigin = new Point(0.2, 0.05),
                RenderTransform = _popScale,
                Child = _itemsPanel,
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 20,
                    ShadowDepth = 6,
                    Opacity = 0.46
                }
            };
            rootWrap.Child = _menuCard;
            Content = rootWrap;

            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { e.Handled = true; Hide(); }
            };
            Deactivated += (s, e) =>
            {
                if (!_suppressAutoClose && IsVisible) Hide();
            };
            Closing += (s, e) =>
            {
                if (!_allowClose) { e.Cancel = true; Hide(); }
            };
        }

        public void ForceClose()
        {
            _allowClose = true;
            Close();
        }

        public void ShowAt(Point dipScreenPos)
        {
            _suppressAutoClose = false;
            RebuildItems();
            Measure(new Size(Width, double.PositiveInfinity));
            double estH = Math.Max(220.0, DesiredSize.Height);

            var work = SystemParameters.WorkArea;
            double x = dipScreenPos.X - 10.0;
            double y = dipScreenPos.Y - 10.0;
            if (x + Width > work.Right) x = Math.Max(work.Left, dipScreenPos.X - Width + 14.0);
            if (y + estH > work.Bottom) y = Math.Max(work.Top, work.Bottom - estH);
            Left = x;
            Top = y;

            Opacity = 0;
            _popScale.ScaleX = 0.94;
            _popScale.ScaleY = 0.94;
            Show();
            Activate();

            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(110))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            var sx = new DoubleAnimation(0.94, 1.0, TimeSpan.FromMilliseconds(120))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            var sy = new DoubleAnimation(0.94, 1.0, TimeSpan.FromMilliseconds(120))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            BeginAnimation(OpacityProperty, fade);
            _popScale.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
            _popScale.BeginAnimation(ScaleTransform.ScaleYProperty, sy);
        }

        public void ShowForScreenshot()
        {
            _suppressAutoClose = true;
            RebuildItems();
            var work = SystemParameters.WorkArea;
            Left = work.Left + 120;
            Top = work.Top + 120;
            Opacity = 1.0;
            _popScale.ScaleX = 1.0;
            _popScale.ScaleY = 1.0;
            Show();
            UpdateLayout();
        }

        private void RebuildItems()
        {
            ApplyMenuTheme();
            _itemsPanel.Children.Clear();
            var st = _ownerPet.Settings;

            AddItem("✦", AccentGold, "打开控制中心", "Ctrl+Alt+Space", false, () =>
            {
                Hide();
                _ownerPet.OpenPalette();
            });
            int waitBoxes = (_ownerPet.Gacha != null) ? _ownerPet.Gacha.SaveData.UnopenedBoxes : 0;
            AddItem("🎁", AccentGold, "盲盒与图鉴", waitBoxes > 0 ? ("待开 ×" + waitBoxes) : null, false, () =>
            {
                Hide();
                _ownerPet.OpenPaletteToTab("gacha");
            });
            AddItem("✦", AccentGold, "配件穿戴", null, false, () =>
            {
                Hide();
                _ownerPet.OpenPaletteToTab("wardrobe");
            });
            if (FeatureFlags.EnableCatCreator)
            {
                AddItem("✦", AccentGold, "捏猫工坊（自定义小猫）", null, false, () =>
                {
                    Hide();
                    _ownerPet.OpenCatCreator();
                });
            }
            long ksTotal = (_ownerPet.KeyStats != null) ? (_ownerPet.KeyStats.SaveData.TotalPresses + _ownerPet.KeyStats.SaveData.TotalMouseClicks) : 0;
            AddItem("__BAR_CHART__", AccentCyan, "键鼠排行", ksTotal > 0 ? (ksTotal.ToString("N0") + " 次") : null, false, () =>
            {
                Hide();
                _ownerPet.OpenPaletteToTab("keystats");
            });
            AddItem("♥", AccentGold, "摸摸头", null, false, () =>
            {
                Hide();
                _ownerPet.TriggerPet(true);
            });
            bool sleepingNow = _ownerPet.IsSleepingOrDrowsy;
            AddItem("☾", AccentCyan, sleepingNow ? "叫醒小猫" : "趴下睡觉", null, false, () =>
            {
                Hide();
                _ownerPet.ToggleManualSleep();
            });

            AddDivider();

            AddToggleItem("打字音效", st.TypingSound, () =>
            {
                st.TypingSound = !st.TypingSound;
                st.Save();
                if (st.TypingSound) _ownerPet.PreviewTypingSwitch(st.TypingSoundProfile);
                _ownerPet.RefreshPaletteIfVisible();
                Hide();
            });
            AddToggleItem("鼠标点击音效", st.MouseClickSound, () =>
            {
                st.MouseClickSound = !st.MouseClickSound;
                st.Save();
                if (st.MouseClickSound) _ownerPet.PreviewMouseClick();
                _ownerPet.RefreshPaletteIfVisible();
                Hide();
            });
            AddToggleItem("待机自动趴睡", st.IdleSleep, () =>
            {
                st.IdleSleep = !st.IdleSleep;
                _ownerPet.SetIdleSleepEnabled(st.IdleSleep);
                st.Save();
                _ownerPet.RefreshPaletteIfVisible();
                Hide();
            });

            AddToggleItem("置顶显示", st.Topmost, () =>
            {
                st.Topmost = !st.Topmost;
                _ownerPet.Topmost = st.Topmost;
                st.Save();
                _ownerPet.RefreshPaletteIfVisible();
                Hide();
            });
            AddToggleItem("隐私模式", st.PrivacyMode, () =>
            {
                st.PrivacyMode = !st.PrivacyMode;
                st.Save();
                _ownerPet.RefreshPaletteIfVisible();
                Hide();
            });
            AddToggleItem("后台模式", st.BackgroundMode, () =>
            {
                Hide();
                _ownerPet.SetBackgroundMode(!st.BackgroundMode);
            });
            AddToggleItem("躲避模式", st.DodgeMode, () =>
            {
                Hide();
                _ownerPet.SetDodgeMode(!st.DodgeMode);
            });
            AddToggleItem("全屏自动隐藏", st.HideOnFullscreen, () =>
            {
                Hide();
                _ownerPet.SetHideOnFullscreen(!st.HideOnFullscreen);
            });
            AddToggleItem("全屏防误报", st.PauseOnFullscreen, () =>
            {
                Hide();
                _ownerPet.SetPauseOnFullscreen(!st.PauseOnFullscreen);
            });
            AddToggleItem("暂停键鼠同步", st.Paused, () =>
            {
                st.Paused = !st.Paused;
                st.Save();
                _ownerPet.RefreshPaletteIfVisible();
                Hide();
            });

            AddDivider();

            AddItem("⏻", DangerText, "退出桌宠", null, true, () =>
            {
                Hide();
                _ownerPet.QuitApp();
            });
        }

        private void AddDivider()
        {
            _itemsPanel.Children.Add(new Border
            {
                Height = 1,
                Background = DividerBrush,
                Margin = new Thickness(8, 4, 8, 4)
            });
        }

        private void AddItem(string icon, Brush iconBrush, string label, string hint, bool isDanger, Action onClick)
        {
            var row = new DockPanel { LastChildFill = true };
            FrameworkElement ic;
            if (icon == "__BAR_CHART__")
            {
                var holder = new Grid { Width = 22, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
                holder.Children.Add(KeyStatsViewBuilder.CreateBarChartIcon(iconBrush, 1.05));
                ic = holder;
            }
            else
            {
                ic = new TextBlock
                {
                    Text = icon,
                    FontFamily = UiFont,
                    FontSize = 13.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = iconBrush,
                    Width = 22,
                    TextAlignment = TextAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 6, 0)
                };
            }
            DockPanel.SetDock(ic, Dock.Left);
            row.Children.Add(ic);

            if (!string.IsNullOrEmpty(hint))
            {
                var h = new TextBlock
                {
                    Text = hint,
                    FontFamily = UiFont,
                    FontSize = 10,
                    Foreground = TextMuted,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(6, 0, 2, 0)
                };
                DockPanel.SetDock(h, Dock.Right);
                row.Children.Add(h);
            }

            row.Children.Add(new TextBlock
            {
                Text = label,
                FontFamily = UiFont,
                FontSize = 12.5,
                FontWeight = FontWeights.Medium,
                Foreground = isDanger ? DangerText : TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });

            var item = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8, 7, 8, 7),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = row
            };
            item.MouseEnter += (s, e) => item.Background = isDanger ? DangerHoverBg : HoverBg;
            item.MouseLeave += (s, e) => item.Background = Brushes.Transparent;
            item.MouseLeftButtonUp += (s, e) => onClick();
            _itemsPanel.Children.Add(item);
        }

        private void AddToggleItem(string label, bool isOn, Action onToggle)
        {
            var row = new DockPanel { LastChildFill = true };
            var dotWrap = new Grid { Width = 22, Margin = new Thickness(0, 0, 6, 0) };
            dotWrap.Children.Add(new Ellipse
            {
                Width = 7.5,
                Height = 7.5,
                Fill = isOn ? AccentCyan : InactiveDot,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(dotWrap, Dock.Left);
            row.Children.Add(dotWrap);

            var stateTxt = new TextBlock
            {
                Text = isOn ? "已开启" : "关闭",
                FontFamily = UiFont,
                FontSize = 10.5,
                Foreground = isOn ? AccentCyan : TextMuted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 2, 0)
            };
            DockPanel.SetDock(stateTxt, Dock.Right);
            row.Children.Add(stateTxt);

            row.Children.Add(new TextBlock
            {
                Text = label,
                FontFamily = UiFont,
                FontSize = 12.5,
                Foreground = TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });

            var item = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8, 7, 8, 7),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = row
            };
            item.MouseEnter += (s, e) => item.Background = HoverBg;
            item.MouseLeave += (s, e) => item.Background = Brushes.Transparent;
            item.MouseLeftButtonUp += (s, e) => onToggle();
            _itemsPanel.Children.Add(item);
        }
    }

    // ===================== SLEEK FROSTED-GLASS CONFIRM DIALOG =====================
    internal sealed class FrostedConfirmDialog : Window
    {
        private bool _confirmed = false;

        private static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI, Segoe UI");

        private FrostedConfirmDialog(Window owner, ControlCenterTheme theme, string title, string message, string confirmText, string cancelText)
        {
            if (theme == null) theme = new ControlCenterTheme(false, AppSettings.DefaultWindowTransparency);

            Title = title;
            Width = 420;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = owner != null && owner.Topmost;
            if (owner != null && owner.IsLoaded)
            {
                Owner = owner;
                WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { _confirmed = false; Close(); }
                else if (e.Key == Key.Enter) { _confirmed = true; Close(); }
            };

            Brush shellBorder = theme.Solid(0x52FFFFFF, 0xFFCCBDE0);
            Brush warnBg = theme.Surface(0x2AFFCE66, 0xFFEFE6D4, 0.35);
            Brush warnBorder = theme.Solid(0x91FFCE66, 0xFFD4B57E);
            Brush warnInk = theme.Solid(0xFFFFD06C, 0xFF9B6A12);
            Brush dangerBg = theme.Surface(0x34EC4C58, 0xFFFCE6EA, 0.35);
            Brush dangerHover = theme.Surface(0x60EC4C58, 0xFFF6D2D9, 0.30);
            Brush dangerBorder = theme.Solid(0xBEFF6C76, 0xFFD47686);
            Brush dangerText = theme.Solid(0xFFFF98A0, 0xFFB33246);

            var shadowHost = new Border { Padding = new Thickness(18), Background = Brushes.Transparent };
            var shell = new Border
            {
                CornerRadius = new CornerRadius(16),
                Background = theme.Panel,
                BorderBrush = shellBorder,
                BorderThickness = new Thickness(1.15),
                Padding = new Thickness(18, 16, 18, 16),
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 24,
                    ShadowDepth = 8,
                    Opacity = theme.IsDay ? 0.28 : 0.56
                }
            };
            shell.MouseLeftButtonDown += (s, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed) { try { DragMove(); } catch { } }
            };

            var root = new StackPanel();

            // Header row with themed warning icon + title
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var iconBadge = new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(9),
                Margin = new Thickness(0, 0, 10, 0),
                Background = warnBg,
                BorderBrush = warnBorder,
                BorderThickness = new Thickness(1),
                Child = new TextBlock
                {
                    Text = "!", FontFamily = UiFont, FontSize = 15, FontWeight = FontWeights.Bold,
                    Foreground = warnInk, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                }
            };
            DockPanel.SetDock(iconBadge, Dock.Left);
            head.Children.Add(iconBadge);
            head.Children.Add(new TextBlock
            {
                Text = title, FontFamily = UiFont, FontSize = 14.5, FontWeight = FontWeights.Bold,
                Foreground = theme.Text, VerticalAlignment = VerticalAlignment.Center
            });
            root.Children.Add(head);

            // Body message
            root.Children.Add(new TextBlock
            {
                Text = message,
                FontFamily = UiFont,
                FontSize = 12.5,
                Foreground = theme.TextSoft,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 20,
                Margin = new Thickness(40, 0, 4, 16)
            });

            // Action buttons row
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

            var cancelBtn = MakeBtn(cancelText, false, theme.Card, theme.CardHover, theme.CardEdge, theme.Text, () => { _confirmed = false; Close(); });
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);
            var okBtn = MakeBtn(confirmText, true, dangerBg, dangerHover, dangerBorder, dangerText, () => { _confirmed = true; Close(); });
            btns.Children.Add(cancelBtn);
            btns.Children.Add(okBtn);
            root.Children.Add(btns);

            shell.Child = root;
            shadowHost.Child = shell;
            Content = shadowHost;
        }

        private static Border MakeBtn(string text, bool isDanger, Brush bg, Brush hoverBg, Brush border, Brush fg, Action onClick)
        {
            var b = new Border
            {
                MinWidth = 78,
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(14, 6, 14, 6),
                Background = bg,
                BorderBrush = border,
                BorderThickness = new Thickness(isDanger ? 1.2 : 1.0),
                Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = text, FontFamily = UiFont, FontSize = 12,
                    FontWeight = isDanger ? FontWeights.Bold : FontWeights.SemiBold,
                    Foreground = fg,
                    HorizontalAlignment = HorizontalAlignment.Center
                }
            };
            b.MouseEnter += (s, e) => b.Background = hoverBg;
            b.MouseLeave += (s, e) => b.Background = bg;
            b.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
            return b;
        }

        public static bool ShowConfirm(Window owner, ControlCenterTheme theme, string title, string message, string confirmText, string cancelText)
        {
            var dlg = new FrostedConfirmDialog(owner, theme, title, message, confirmText, cancelText);
            dlg.ShowDialog();
            return dlg._confirmed;
        }

        internal static FrostedConfirmDialog CreateForScreenshot(ControlCenterTheme theme, string title, string message, string confirmText, string cancelText)
        {
            return new FrostedConfirmDialog(null, theme, title, message, confirmText, cancelText);
        }

        internal void ShowForScreenshot()
        {
            ShowInTaskbar = false;
            Owner = null;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = -2400;
            Top = 80;
            Show();
            UpdateLayout();
        }
    }

    // ===================== ACCESSORY UNLOCKED TEMPLATES DIALOG =====================
    internal sealed class AccessoryTemplatesDialog : Window
    {
        private static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI, Segoe UI");

        public AccessoryTemplatesDialog(Window owner, ControlCenterTheme theme, GachaEngine gacha, GachaItem item, Action<int> onWearTemplate)
        {
            Title = item.Name + " · 已解锁模板";
            Width = 540;
            MaxHeight = 560;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = owner != null && owner.Topmost;
            if (owner != null && owner.IsLoaded)
            {
                Owner = owner;
                WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };

            // Collect ONLY unlocked templates (locked templates remain hidden!)
            var unlockedNumbers = new List<int>();
            foreach (int num in item.Variants == null ? new int[] { 1 } : item.Variants.Numbers)
            {
                if (gacha.GetAppearanceCount(item.Id, num) > 0) unlockedNumbers.Add(num);
            }
            if (unlockedNumbers.Count == 0 && gacha.GetCount(item.Id) > 0)
            {
                unlockedNumbers.Add(1);
            }

            int equippedApp = gacha.GetEquippedAppearance(item.Id);
            if (equippedApp <= 0) equippedApp = -1;
            Color rarityCol = GachaEngine.RarityColors[item.Rarity];

            var shadowHost = new Border { Padding = new Thickness(18), Background = Brushes.Transparent };
            var shell = new Border
            {
                CornerRadius = new CornerRadius(18),
                Background = theme.Panel,
                BorderBrush = theme.CardEdge,
                BorderThickness = new Thickness(1.1),
                Padding = new Thickness(18, 15, 18, 16),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 24, ShadowDepth = 8, Opacity = 0.45 }
            };
            shell.MouseLeftButtonDown += (s, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed) { try { DragMove(); } catch { } }
            };

            var root = new StackPanel();

            // Header row
            var head = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel();
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            titleRow.Children.Add(new TextBlock
            {
                Text = item.Icon + " " + item.Name,
                FontFamily = UiFont, FontSize = 15.5, FontWeight = FontWeights.Bold,
                Foreground = theme.Text, VerticalAlignment = VerticalAlignment.Center
            });
            titleRow.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(8, 0, 0, 0),
                Background = theme.CardSelected,
                BorderBrush = theme.SelectedEdge,
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = GachaEngine.RarityShort[item.Rarity],
                    FontFamily = UiFont, FontSize = 10.5, FontWeight = FontWeights.Bold,
                    Foreground = theme.RarityInk(rarityCol)
                }
            });
            titleStack.Children.Add(titleRow);
            titleStack.Children.Add(new TextBlock
            {
                Text = string.Format("已解锁 {0} 个模板", unlockedNumbers.Count),
                FontFamily = UiFont, FontSize = 11.5, Foreground = theme.TextMuted,
                Margin = new Thickness(0, 4, 0, 0)
            });
            Grid.SetColumn(titleStack, 0);
            head.Children.Add(titleStack);

            var closeBtn = new Border
            {
                Width = 28, Height = 26, CornerRadius = new CornerRadius(8),
                Background = Brushes.Transparent, Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock
                {
                    Text = "✕", FontFamily = UiFont, FontSize = 12, Foreground = theme.TextSoft,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                }
            };
            closeBtn.MouseEnter += (s, e) => closeBtn.Background = theme.CardHover;
            closeBtn.MouseLeave += (s, e) => closeBtn.Background = Brushes.Transparent;
            closeBtn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            closeBtn.MouseLeftButtonUp += (s, e) => { e.Handled = true; Close(); };
            Grid.SetColumn(closeBtn, 1);
            head.Children.Add(closeBtn);
            root.Children.Add(head);

            // Unlocked templates grid
            var scroller = new ScrollViewer
            {
                MaxHeight = 360,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            var wrap = new WrapPanel { Orientation = Orientation.Horizontal };

            for (int i = 0; i < unlockedNumbers.Count; i++)
            {
                int num = unlockedNumbers[i];
                int ownedCount = Math.Max(1, gacha.GetAppearanceCount(item.Id, num));
                bool isWorn = (num == equippedApp);

                var card = new Border
                {
                    Width = 144,
                    Margin = new Thickness(0, 0, 10, 10),
                    Padding = new Thickness(10, 10, 10, 10),
                    CornerRadius = new CornerRadius(13),
                    Background = isWorn ? theme.CardSelected : theme.Card,
                    BorderBrush = isWorn ? theme.SelectedEdge : theme.CardEdge,
                    BorderThickness = new Thickness(isWorn ? 1.5 : 1.0),
                    Cursor = Cursors.Hand
                };
                var cs = new StackPanel();

                // Preview box with live rendered accessory template
                var pvBox = new Border
                {
                    Width = 120, Height = 92, CornerRadius = new CornerRadius(10),
                    Background = theme.Preview,
                    BorderBrush = theme.CardEdge, BorderThickness = new Thickness(1),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    ClipToBounds = true
                };
                var previewBmp = AccessoryArt.GetRevealPreview(item, num);
                if (previewBmp != null)
                {
                    var img = new Image { Source = previewBmp, Width = 88, Height = 88, Stretch = Stretch.Uniform };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    pvBox.Child = img;
                }
                else
                {
                    pvBox.Child = new TextBlock
                    {
                        Text = item.Icon, FontFamily = UiFont, FontSize = 30, Foreground = theme.RarityInk(rarityCol),
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                    };
                }
                cs.Children.Add(pvBox);

                // Template code row (ALWAYS shows 模板码 #N, even for #1!)
                var codeRow = new DockPanel { Margin = new Thickness(0, 8, 0, 2) };
                var countTb = new TextBlock
                {
                    Text = "×" + ownedCount, FontFamily = UiFont, FontSize = 11, FontWeight = FontWeights.SemiBold,
                    Foreground = theme.TextMuted, VerticalAlignment = VerticalAlignment.Center
                };
                DockPanel.SetDock(countTb, Dock.Right);
                codeRow.Children.Add(countTb);
                codeRow.Children.Add(new TextBlock
                {
                    Text = "#" + num,
                    FontFamily = UiFont, FontSize = 12.5, FontWeight = FontWeights.Bold,
                    Foreground = isWorn ? theme.Accent : theme.Text,
                    VerticalAlignment = VerticalAlignment.Center
                });
                cs.Children.Add(codeRow);

                cs.Children.Add(new TextBlock
                {
                    Text = isWorn ? (num == 1 ? "原版 · 当前佩戴 ✓" : "当前佩戴 ✓") : (num == 1 ? "原版外观 · 点去穿戴" : "稀有变体 · 点去穿戴"),
                    FontFamily = UiFont, FontSize = 10.5,
                    Foreground = isWorn ? theme.Accent : theme.TextSoft,
                    Margin = new Thickness(0, 1, 0, 0)
                });

                card.Child = cs;
                card.MouseEnter += (s, e) => { if (!isWorn) card.Background = theme.CardHover; };
                card.MouseLeave += (s, e) => { if (!isWorn) card.Background = theme.Card; };
                card.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                int capturedNum = num;
                card.MouseLeftButtonUp += (s, e) =>
                {
                    e.Handled = true;
                    Close();
                    if (onWearTemplate != null) onWearTemplate(capturedNum);
                };
                wrap.Children.Add(card);
            }

            scroller.Content = wrap;
            root.Children.Add(scroller);

            // Bottom footer row
            var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
            var okBtn = new Border
            {
                CornerRadius = new CornerRadius(9), Padding = new Thickness(14, 6, 14, 6),
                Background = theme.CardSelected, BorderBrush = theme.SelectedEdge, BorderThickness = new Thickness(1.1),
                Cursor = Cursors.Hand,
                Child = new TextBlock { Text = "✦ 打开穿戴页", FontFamily = UiFont, FontSize = 12, FontWeight = FontWeights.Bold, Foreground = theme.Accent }
            };
            okBtn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            okBtn.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                Close();
                if (onWearTemplate != null) onWearTemplate(unlockedNumbers.Count > 0 ? unlockedNumbers[0] : 1);
            };
            footer.Children.Add(okBtn);
            root.Children.Add(footer);

            shell.Child = root;
            shadowHost.Child = shell;
            Content = shadowHost;
        }

        public void ShowForScreenshot()
        {
            ShowInTaskbar = false;
            Owner = null;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = -2400;
            Top = 80;
            Show();
            UpdateLayout();
        }
    }
}
