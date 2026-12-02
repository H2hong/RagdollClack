using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace RagdollClack
{
    // Brushes are scoped to the control center and updated in place, so switching appearance
    // does not rebuild views, reset focus or discard in-progress edits.
    internal sealed class ControlCenterTheme
    {
        private readonly Dictionary<ulong, SolidColorBrush> _colors = new Dictionary<ulong, SolidColorBrush>();
        private readonly Dictionary<ulong, List<string>> _editorResourceKeys = new Dictionary<ulong, List<string>>();
        private readonly Dictionary<string, SurfaceEntry> _surfaces = new Dictionary<string, SurfaceEntry>();
        private ResourceDictionary _editorResources;
        private readonly List<Action<bool>> _gradients = new List<Action<bool>>();
        private bool _day;
        private int _transparency = AppSettings.DefaultWindowTransparency;
        public bool IsDay { get { return _day; } }
        public int Transparency { get { return _transparency; } }
        public Action<Brush, Brush> ReplaceSurfaceReferences;
        public event Action Changed;

        // Surfaces follow the window transparency, but at graduated rates: large cards
        // reveal more of the desktop than compact controls so buttons remain easy to read.
        public Brush Card { get { return Surface(0x18FFFFFF, 0xF7F5F1EA, .82); } }
        public Brush CardHover { get { return Surface(0x2EFFFFFF, 0xFFF1F3EE, .70); } }
        public Brush CardSelected { get { return Surface(0x30FFC65C, 0xFFE4ECE5, .62); } }
        public Brush CardEdge { get { return Surface(0x1CFFFFFF, 0xFFDBDED6, .48); } }
        public Brush SelectedEdge { get { return Surface(0xD7FFCC60, 0xFF91A393, .30); } }
        public Brush Accent { get { return Solid(0xFFFFCE66, 0xFF617966); } }
        public Brush SecondaryAccent { get { return Solid(0xFF58D6FF, 0xFF9A806A); } }
        public Brush Text { get { return Solid(0xFFF5F7FC, 0xFF343B35); } }
        public Brush TextSoft { get { return Solid(0xAFD6DCEA, 0xFF59645B); } }
        public Brush TextMuted { get { return Solid(0x80C4CCDC, 0xFF73776F); } }

        public readonly LinearGradientBrush Panel;
        public readonly LinearGradientBrush ScrollFade;
        public readonly LinearGradientBrush ChargeFill;
        public readonly RadialGradientBrush Preview;

        public ControlCenterTheme(bool day, int transparency)
        {
            Panel = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(.25, 1) };
            Panel.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
            Panel.GradientStops.Add(new GradientStop(Colors.Transparent, .55));
            Panel.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
            ScrollFade = new LinearGradientBrush(Colors.Transparent, Colors.Transparent, 90);
            TrackGradient(ScrollFade, 0x0011141D, 0xEB11141D, 0x00F5F0F5, 0xEBF5F0F5);
            ChargeFill = new LinearGradientBrush(Colors.Transparent, Colors.Transparent, 0);
            TrackGradient(ChargeFill, 0xFFFFC248, 0xFFFF76A8, 0xFFB79A72, 0xFF927A9D);
            Preview = new RadialGradientBrush(Colors.Transparent, Colors.Transparent);
            TrackGradient(Preview, 0xFF393E4E, 0xFF181B25, 0xFFE9E1EA, 0xFFF8F4EC);
            Apply(day, transparency);
        }

        public void Apply(bool day, int transparency)
        {
            if (_day != day)
            {
                _day = day;
                foreach (var key in new List<ulong>(_colors.Keys))
                {
                    var brush = _colors[key];
                    var color = Decode(day ? (uint)key : (uint)(key >> 32));
                    if (brush.IsFrozen)
                    {
                        // Frozen brushes cannot be recolored. Replace every existing reference,
                        // not just editor resources, so built controls update immediately.
                        var previous = brush;
                        brush = new SolidColorBrush(color);
                        _colors[key] = brush;
                        List<string> resourceKeys;
                        if (_editorResources != null && _editorResourceKeys.TryGetValue(key, out resourceKeys))
                            foreach (var resourceKey in resourceKeys) _editorResources[resourceKey] = brush;
                        if (ReplaceSurfaceReferences != null) ReplaceSurfaceReferences(previous, brush);
                    }
                    else brush.Color = color;
                }
            }
            foreach (var set in _gradients) set(day);
            // Theme changes must also recalculate the panel glass opacity; otherwise
            // the old theme gradient remains until the transparency slider fires.
            SetTransparency(transparency);
        }

        public void SetTransparency(int transparency)
        {
            int clamped = Math.Max(0, Math.Min(AppSettings.MaxWindowTransparency, transparency));
            _transparency = clamped;
            RefreshSurfaces(clamped);
            double shift = (AppSettings.DefaultWindowTransparency - clamped) / 100.0;
            if (_day)
            {
                SetPanelStop(0, 0xFFFFFEFA, 199, shift);
                SetPanelStop(1, 0xFFF4F0F5, 199, shift);
                SetPanelStop(2, 0xFFEDE7F1, 199, shift);
            }
            else
            {
                // Retain the original black glass alpha at the default setting.
                SetPanelStop(0, 0xFF1C202A, 202, shift);
                SetPanelStop(1, 0xFF141720, 192, shift);
                SetPanelStop(2, 0xFF10131A, 198, shift);
            }
            var changed = Changed;
            if (changed != null) changed();
        }

        private void SetPanelStop(int index, uint color, int defaultAlpha, double shift)
        {
            var value = Decode(color);
            value.A = (byte)Math.Round(defaultAlpha + (shift > 0
                ? (255 - defaultAlpha) * shift / (AppSettings.DefaultWindowTransparency / 100.0)
                : 255 * shift));
            Panel.GradientStops[index].Color = value;
        }

        public Brush Solid(uint night, uint day)
        {
            ulong key = ((ulong)night << 32) | day;
            SolidColorBrush brush;
            if (!_colors.TryGetValue(key, out brush))
            {
                brush = new SolidColorBrush(Decode(_day ? day : night));
                _colors.Add(key, brush);
            }
            return brush;
        }


        public Brush Surface(uint night, uint day, double sensitivity)
        {
            // Include sensitivity in the key so the same palette color can be used for
            // a card, a button and a fine outline without coupling their opacity.
            string key = night.ToString("X8") + day.ToString("X8") + sensitivity.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
            SurfaceEntry entry;
            if (!_surfaces.TryGetValue(key, out entry))
            {
                entry = new SurfaceEntry { Night = night, Day = day, Sensitivity = sensitivity, Brush = new SolidColorBrush() };
                _surfaces.Add(key, entry);
                UpdateSurface(entry, _transparency);
            }
            return entry.Brush;
        }

        private void RefreshSurfaces(int transparency)
        {
            foreach (var entry in _surfaces.Values) UpdateSurface(entry, transparency);
        }

        private void UpdateSurface(SurfaceEntry entry, int transparency)
        {
            var color = Decode(_day ? entry.Day : entry.Night);
            double opacity = 1.0 - Math.Max(0, Math.Min(AppSettings.MaxWindowTransparency, transparency)) / (double)AppSettings.MaxWindowTransparency * entry.Sensitivity;
            color.A = (byte)Math.Round(color.A * opacity);
            if (entry.Brush.IsFrozen)
            {
                var previous = entry.Brush;
                entry.Brush = new SolidColorBrush(color);
                if (_editorResources != null)
                {
                    var resourceKeys = new List<object>();
                    foreach (object resourceKey in _editorResources.Keys) resourceKeys.Add(resourceKey);
                    foreach (var resourceKey in resourceKeys)
                        if (ReferenceEquals(_editorResources[resourceKey], previous)) _editorResources[resourceKey] = entry.Brush;
                }
                if (ReplaceSurfaceReferences != null) ReplaceSurfaceReferences(previous, entry.Brush);
            }
            else entry.Brush.Color = color;
        }

        private sealed class SurfaceEntry
        {
            public uint Night;
            public uint Day;
            public double Sensitivity;
            public SolidColorBrush Brush;
        }

        public Brush RarityInk(Color color)
        {
            // Keep rarity hues, with a darker equivalent for small type on a light card.
            uint rgb = ((uint)color.R << 16) | ((uint)color.G << 8) | color.B;
            uint dark = ((uint)(color.R * .45 + 26) << 16) | ((uint)(color.G * .45 + 19) << 8) | (uint)(color.B * .45 + 32);
            return Solid(0xFF000000 | rgb, 0xFF000000 | dark);
        }

        private static Color Decode(uint argb)
        {
            return Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
        }

        private void TrackGradient(GradientBrush brush, uint n1, uint n2, uint d1, uint d2)
        {
            _gradients.Add(day =>
            {
                brush.GradientStops[0].Color = Decode(day ? d1 : n1);
                brush.GradientStops[1].Color = Decode(day ? d2 : n2);
            });
        }

        public Brush EditorCard { get { return Surface(0xFF1F2430, 0xFFFFFEFA, .68); } }
        public Brush EditorHover { get { return Surface(0xFF2E3545, 0xFFF1F3EE, .58); } }
        public Brush EditorEdge { get { return Surface(0xFF424B5E, 0xFFD9DED6, .38); } }
        public Brush EditorText { get { return Solid(0xFFF0F3FB, 0xFF343B35); } }
        public Brush EditorMuted { get { return Solid(0xFFADB8CC, 0xFF73776F); } }
        public Brush EditorSelected { get { return Surface(0xFF483825, 0xFFE4ECE5, .58); } }

        public void AttachEditorResources(FrameworkElement host)
        {
            var r = host.Resources;
            _editorResources = r;
            r["Appearance.Field"] = EditorCard;
            r["Appearance.Hover"] = EditorHover;
            r["Appearance.Edge"] = EditorEdge;
            r["Appearance.Text"] = EditorText;
            r["Appearance.Accent"] = Accent;
            r["Appearance.Selected"] = EditorSelected;
            r["Appearance.Focus"] = Surface(0xFFA18248, 0xFF91A393, .30);
            r["Appearance.Fill"] = Surface(0xFFCEAA61, 0xFF91A393, .32);
            r["Appearance.Popup"] = Surface(0xFF191E29, 0xFFFFFEFA, .50);
            r["Appearance.GripHover"] = Surface(0xFFFFE6A9, 0xFF78917D, .28);
            r["Appearance.Field"] = EditorCard;
            r["Appearance.Hover"] = EditorHover;
            r["Appearance.Edge"] = EditorEdge;
            r["Appearance.Selected"] = EditorSelected;

            RegisterEditorResource("Appearance.Text", 0xFFF0F3FB, 0xFF343B35);
            RegisterEditorResource("Appearance.Accent", 0xFFFFCE66, 0xFF617966);

            r["Appearance.Popup"] = Surface(0xFF191E29, 0xFFFFFEFA, .50);
        }

        private void RegisterEditorResource(string name, uint night, uint day)
        {
            ulong key = ((ulong)night << 32) | day;
            List<string> names;
            if (!_editorResourceKeys.TryGetValue(key, out names))
            {
                names = new List<string>();
                _editorResourceKeys.Add(key, names);
            }
            names.Add(name);
            _editorResources[name] = Solid(night, day);
        }

        private static ResourceDictionary _editorStyles;

        public static Style EditorStyle(string key)
        {
            if (_editorStyles == null)
                _editorStyles = (ResourceDictionary)XamlReader.Parse(EditorControlTheme);
            return (Style)_editorStyles[key];
        }

        // Scoped to the control center; keep the native WPF template parts for mouse, keyboard and automation.
        private const string EditorControlTheme = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>

    <Style x:Key='AnchorPicker' TargetType='ComboBox'>
        <Setter Property='Foreground' Value='{DynamicResource Appearance.Text}'/>
        <Setter Property='MinHeight' Value='30'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ComboBox'>
                    <Grid x:Name='Picker' SnapsToDevicePixels='True'>
                        <Border x:Name='Field' CornerRadius='7' BorderThickness='1'
                                Background='{DynamicResource Appearance.Field}' BorderBrush='{DynamicResource Appearance.Edge}'/>
                        <ToggleButton Focusable='False' IsTabStop='False' ClickMode='Press' Cursor='Hand'
                                      IsChecked='{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}'>
                            <ToggleButton.Template>
                                <ControlTemplate TargetType='ToggleButton'>
                                    <Grid Background='Transparent'>
                                        <Path x:Name='Chevron' Data='M 0,0 L 4,4 L 8,0' Width='10' Height='6' Stretch='Uniform'
                                              HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,11,0'
                                              Stroke='{DynamicResource Appearance.Accent}' StrokeThickness='1.5'
                                              StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'/>
                                    </Grid>
                                    <ControlTemplate.Triggers>
                                        <Trigger Property='IsChecked' Value='True'>
                                            <Setter TargetName='Chevron' Property='Data' Value='M 0,4 L 4,0 L 8,4'/>
                                        </Trigger>
                                    </ControlTemplate.Triggers>
                                </ControlTemplate>
                            </ToggleButton.Template>
                        </ToggleButton>
                        <ContentPresenter Content='{TemplateBinding SelectionBoxItem}'
                                          ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'
                                          ContentTemplateSelector='{TemplateBinding ItemTemplateSelector}'
                                          Margin='10,0,29,0' VerticalAlignment='Center' IsHitTestVisible='False'/>
                        <Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' Focusable='False'
                               Placement='Bottom' VerticalOffset='4' AllowsTransparency='True' PopupAnimation='Fade'>
                            <Border CornerRadius='8' Background='{DynamicResource Appearance.Popup}' BorderBrush='{DynamicResource Appearance.Focus}'
                                    BorderThickness='1' Padding='4' MinWidth='{TemplateBinding ActualWidth}'>
                                <ScrollViewer MaxHeight='{TemplateBinding MaxDropDownHeight}' CanContentScroll='True'>
                                    <ItemsPresenter x:Name='ItemsPresenter' KeyboardNavigation.DirectionalNavigation='Contained'/>
                                </ScrollViewer>
                            </Border>
                        </Popup>
                    </Grid>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='Field' Property='Background' Value='{DynamicResource Appearance.Hover}'/>
                            <Setter TargetName='Field' Property='BorderBrush' Value='{DynamicResource Appearance.Focus}'/>
                        </Trigger>
                        <Trigger Property='IsKeyboardFocusWithin' Value='True'>
                            <Setter TargetName='Field' Property='BorderBrush' Value='{DynamicResource Appearance.Accent}'/>
                        </Trigger>
                        <Trigger Property='IsDropDownOpen' Value='True'>
                            <Setter TargetName='Field' Property='BorderBrush' Value='{DynamicResource Appearance.Accent}'/>
                        </Trigger>
                        <Trigger Property='IsEnabled' Value='False'>
                            <Setter TargetName='Picker' Property='Opacity' Value='0.45'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style x:Key='AnchorOption' TargetType='ComboBoxItem'>
        <Setter Property='Foreground' Value='{DynamicResource Appearance.Text}'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ComboBoxItem'>
                    <Border x:Name='Option' CornerRadius='5' Background='Transparent'
                            BorderBrush='Transparent' BorderThickness='1' Padding='8,4' MinHeight='27'>
                        <ContentPresenter VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsSelected' Value='True'>
                            <Setter TargetName='Option' Property='Background' Value='{DynamicResource Appearance.Selected}'/>
                            <Setter Property='Foreground' Value='{DynamicResource Appearance.Accent}'/>
                        </Trigger>
                        <Trigger Property='IsHighlighted' Value='True'>
                            <Setter TargetName='Option' Property='Background' Value='{DynamicResource Appearance.Hover}'/>
                            <Setter TargetName='Option' Property='BorderBrush' Value='{DynamicResource Appearance.Focus}'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <ControlTemplate x:Key='SliderSegment' TargetType='RepeatButton'>
        <Grid Background='Transparent'>
            <Border Height='5' CornerRadius='2.5' Background='{TemplateBinding Background}'/>
        </Grid>
    </ControlTemplate>
    <ControlTemplate x:Key='SliderGrip' TargetType='Thumb'>
        <Grid Background='Transparent' Cursor='SizeWE'>
            <Border x:Name='Grip' Width='13' Height='13' CornerRadius='7' Background='{DynamicResource Appearance.Accent}'
                    BorderBrush='{DynamicResource Appearance.Focus}' BorderThickness='1'/>
        </Grid>
        <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='Grip' Property='Background' Value='{DynamicResource Appearance.GripHover}'/>
            </Trigger>
            <Trigger Property='IsDragging' Value='True'>
                <Setter TargetName='Grip' Property='Background' Value='{DynamicResource Appearance.GripHover}'/>
            </Trigger>
        </ControlTemplate.Triggers>
    </ControlTemplate>
    <Style x:Key='AdjustmentSlider' TargetType='Slider'>
        <Setter Property='MinHeight' Value='26'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Slider'>
                    <Grid x:Name='SliderFrame' Background='Transparent' SnapsToDevicePixels='True'>
                        <Border x:Name='SliderFocus' BorderBrush='Transparent' BorderThickness='1' CornerRadius='6'/>
                        <Border Height='5' CornerRadius='2.5' Background='{DynamicResource Appearance.Edge}'/>
                        <Track x:Name='PART_Track' IsDirectionReversed='{TemplateBinding IsDirectionReversed}'>
                            <Track.DecreaseRepeatButton>
                                <RepeatButton Focusable='False' IsTabStop='False' Command='{x:Static Slider.DecreaseLarge}'
                                              Background='{DynamicResource Appearance.Fill}' Template='{StaticResource SliderSegment}'/>
                            </Track.DecreaseRepeatButton>
                            <Track.Thumb>
                                <Thumb Width='16' Template='{StaticResource SliderGrip}'/>
                            </Track.Thumb>
                            <Track.IncreaseRepeatButton>
                                <RepeatButton Focusable='False' IsTabStop='False' Command='{x:Static Slider.IncreaseLarge}'
                                              Background='Transparent' Template='{StaticResource SliderSegment}'/>
                            </Track.IncreaseRepeatButton>
                        </Track>
                    </Grid>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsKeyboardFocusWithin' Value='True'>
                            <Setter TargetName='SliderFocus' Property='BorderBrush' Value='{DynamicResource Appearance.Focus}'/>
                        </Trigger>
                        <Trigger Property='IsEnabled' Value='False'>
                            <Setter TargetName='SliderFrame' Property='Opacity' Value='0.45'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style x:Key='AdjustmentInput' TargetType='TextBox'>
        <Setter Property='MinHeight' Value='27'/>
        <Setter Property='SelectionBrush' Value='{DynamicResource Appearance.Fill}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='TextBox'>
                    <Border x:Name='NumberField' CornerRadius='6' BorderThickness='1' SnapsToDevicePixels='True'
                            Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                            Padding='{TemplateBinding Padding}'>
                        <ScrollViewer x:Name='PART_ContentHost' Focusable='False' VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='NumberField' Property='BorderBrush' Value='{DynamicResource Appearance.Focus}'/>
                        </Trigger>
                        <Trigger Property='IsKeyboardFocused' Value='True'>
                            <Setter TargetName='NumberField' Property='BorderBrush' Value='{DynamicResource Appearance.Accent}'/>
                        </Trigger>
                        <Trigger Property='IsEnabled' Value='False'>
                            <Setter TargetName='NumberField' Property='Opacity' Value='0.45'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style x:Key='ThemeChoice' TargetType='RadioButton'>
        <Setter Property='MinHeight' Value='30'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='Foreground' Value='{DynamicResource Appearance.Text}'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='RadioButton'>
                    <Border x:Name='Option' CornerRadius='7' Padding='11,4' BorderThickness='1'
                            Background='{DynamicResource Appearance.Field}' BorderBrush='{DynamicResource Appearance.Edge}'>
                        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='Option' Property='Background' Value='{DynamicResource Appearance.Hover}'/>
                        </Trigger>
                        <Trigger Property='IsChecked' Value='True'>
                            <Setter Property='Foreground' Value='{DynamicResource Appearance.Accent}'/>
                            <Setter TargetName='Option' Property='Background' Value='{DynamicResource Appearance.Selected}'/>
                            <Setter TargetName='Option' Property='BorderBrush' Value='{DynamicResource Appearance.Focus}'/>
                        </Trigger>
                        <Trigger Property='IsPressed' Value='True'>
                            <Setter TargetName='Option' Property='Background' Value='{DynamicResource Appearance.Selected}'/>
                            <Setter TargetName='Option' Property='BorderBrush' Value='{DynamicResource Appearance.Focus}'/>
                        </Trigger>
                        <Trigger Property='IsKeyboardFocused' Value='True'>
                            <Setter TargetName='Option' Property='BorderBrush' Value='{DynamicResource Appearance.Accent}'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
</ResourceDictionary>";
    }
}
