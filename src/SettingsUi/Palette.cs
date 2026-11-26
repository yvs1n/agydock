using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AgyDock
{
    // Antigravity Design System (ADS 2.4) colors, light or dark, and the control styles built from them.
    class Palette
    {
        public bool Dark;
        public Brush Bg, Side, Card, Raised, RaisedHover, Overlay, Line, Subtle, Strong, Text, Sub, Muted, Ghost, Hover, Sel, Field, Clay, ClayHover, Glow, Off, Thumb, ThumbHover;
        public Color ScreenTop, ScreenBottom;
        public readonly FontFamily Serif = Theme.Font; // ADS interface font (name kept for existing callers)
        readonly Dictionary<string, string> hex = new Dictionary<string, string>();

        public static Palette Current()
        {
            bool dark = false;
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    if (key != null) dark = Convert.ToInt32(key.GetValue("AppsUseLightTheme", 1)) == 0;
            }
            catch { }
            return new Palette(dark);
        }

        // Antigravity Design System â€” Direct match for Google Antigravity Desktop
        Palette(bool dark)
        {
            Dark = dark;
            Bg = Make("BG", dark ? "#070709" : "#F8FAFC");                  // Canvas void (#070709)
            Side = Make("SIDE", dark ? "#111114" : "#F1F5F9");              // Sidebar (#111114)
            Card = Make("CARD", dark ? "#15151B" : "#FFFFFF");              // Card / Omnibar (#15151B)
            Raised = Make("RAISED", dark ? "#202026" : "#E2E8F0");          // Chips & buttons (#202026)
            RaisedHover = Make("RAISEDHOVER", dark ? "#282832" : "#CBD5E1"); // Hover state
            Overlay = Make("OVERLAY", dark ? "#1D1D24" : "#FFFFFF");        // Popovers & menus
            Line = Make("LINE", dark ? "#14FFFFFF" : "#140F172A");          // 1px hairline border
            Subtle = Make("SUBTLE", dark ? "#24FFFFFF" : "#290F172A");      // Subtle border
            Strong = Make("STRONG", dark ? "#38FFFFFF" : "#470F172A");      // Focus / strong border
            Text = Make("TEXT", dark ? "#F4F4F6" : "#0F172A");              // Crisp primary white
            Sub = Make("SUB", dark ? "#9E9EA8" : "#475569");                // Cool silver secondary
            Muted = Make("MUTED", dark ? "#5E5E68" : "#64748B");            // Muted timestamps (#5E5E68)
            Ghost = Make("GHOST", dark ? "#42424C" : "#94A3B8");            // Ghost / disabled (#42424C)
            Hover = Make("HOVER", dark ? "#202026" : "#E2E8F0");            // Row hover
            Sel = Make("SEL", dark ? "#282832" : "#E2E8F0");                // Selected nav row
            Field = Make("FIELD", dark ? "#111114" : "#F1F5F9");            // Input backgrounds
            Clay = Make("CLAY", dark ? "#4E88FF" : "#3B82F6");              // Antigravity / Gemini Blue
            ClayHover = Make("CLAYHOVER", dark ? "#6B9EFF" : "#2563EB");    // Hover state
            Glow = Make("GLOW", dark ? "#384E88FF" : "#264E88FF");          // Soft blue glow
            Off = Make("OFF", dark ? "#32323C" : "#CBD5E1");                // Toggle track off
            Thumb = Make("THUMB", dark ? "#1FFFFFFF" : "#290F172A");        // Scrollbar thumb
            ThumbHover = Make("THUMBHOVER", dark ? "#38FFFFFF" : "#470F172A");
            ScreenTop = (Color)ColorConverter.ConvertFromString(dark ? "#15151B" : "#E2E8F0");
            ScreenBottom = (Color)ColorConverter.ConvertFromString(dark ? "#070709" : "#CBD5E1");
        }
        Brush Make(string token, string color)
        {
            hex[token] = color;
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            b.Freeze();
            return b;
        }

        // Dark or light title bar in the sidebar's color (Windows 11; ignored elsewhere).
        public void ColorTitleBar(IntPtr hwnd)
        {
            try
            {
                int on = Dark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, 20, ref on, 4);
                var c = ((SolidColorBrush)Side).Color;
                int caption = c.R | (c.G << 8) | (c.B << 16);
                DwmSetWindowAttribute(hwnd, 35, ref caption, 4);
                var t = ((SolidColorBrush)Text).Color;
                int text = t.R | (t.G << 8) | (t.B << 16);
                DwmSetWindowAttribute(hwnd, 36, ref text, 4);
            }
            catch { }
        }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        public ResourceDictionary Styles()
        {
            string xaml = StylesXaml;
            foreach (var pair in hex) xaml = xaml.Replace("#" + pair.Key + "'", pair.Value + "'");
            return (ResourceDictionary)XamlReader.Parse(xaml);
        }

        const string StylesXaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <SolidColorBrush x:Key='Text' Color='#TEXT'/>
  <SolidColorBrush x:Key='Sub' Color='#SUB'/>
  <SolidColorBrush x:Key='Muted' Color='#MUTED'/>
  <SolidColorBrush x:Key='Ghost' Color='#GHOST'/>
  <SolidColorBrush x:Key='Card' Color='#CARD'/>
  <SolidColorBrush x:Key='Raised' Color='#RAISED'/>
  <SolidColorBrush x:Key='RaisedHover' Color='#RAISEDHOVER'/>
  <SolidColorBrush x:Key='Overlay' Color='#OVERLAY'/>
  <SolidColorBrush x:Key='Line' Color='#LINE'/>
  <SolidColorBrush x:Key='Subtle' Color='#SUBTLE'/>
  <SolidColorBrush x:Key='Strong' Color='#STRONG'/>
  <SolidColorBrush x:Key='Hover' Color='#HOVER'/>
  <SolidColorBrush x:Key='Sel' Color='#SEL'/>
  <SolidColorBrush x:Key='Field' Color='#FIELD'/>
  <SolidColorBrush x:Key='Clay' Color='#CLAY'/>
  <SolidColorBrush x:Key='ClayHover' Color='#CLAYHOVER'/>
  <SolidColorBrush x:Key='Glow' Color='#GLOW'/>
  <SolidColorBrush x:Key='Off' Color='#OFF'/>
  <SolidColorBrush x:Key='Thumb' Color='#THUMB'/>
  <SolidColorBrush x:Key='ThumbHover' Color='#THUMBHOVER'/>

  <!-- ADS 7.1 secondary button: raised surface, hairline border, 34px tall, 8px radius, scale(0.98) on press -->
  <Style TargetType='Button'>
    <Setter Property='Foreground' Value='{StaticResource Text}'/>
    <Setter Property='Background' Value='{StaticResource Raised}'/>
    <Setter Property='BorderBrush' Value='{StaticResource Line}'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='FontWeight' Value='Medium'/>
    <Setter Property='MinHeight' Value='34'/>
    <Setter Property='Padding' Value='14,0'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='RenderTransformOrigin' Value='0.5,0.5'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Grid>
          <Border x:Name='ring' Margin='-3' CornerRadius='10' BorderThickness='2' BorderBrush='Transparent'/>
          <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='8' Padding='{TemplateBinding Padding}' RenderTransformOrigin='0.5,0.5'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{StaticResource RaisedHover}'/><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Subtle}'/></Trigger>
          <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='RenderTransform'><Setter.Value><ScaleTransform ScaleX='0.98' ScaleY='0.98'/></Setter.Value></Setter></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Clay}'/><Setter TargetName='ring' Property='BorderBrush' Value='{StaticResource Glow}'/></Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <!-- ADS 7.1 primary button: luminous indigo, specular top edge, glow on hover -->
  <Style x:Key='Primary' TargetType='Button'>
    <Setter Property='Foreground' Value='White'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='FontWeight' Value='Medium'/>
    <Setter Property='MinHeight' Value='34'/>
    <Setter Property='Padding' Value='14,0'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Grid>
          <Border x:Name='ring' Margin='-3' CornerRadius='10' BorderThickness='2' BorderBrush='Transparent'/>
          <Border x:Name='b' Background='{StaticResource Clay}' CornerRadius='8' Padding='{TemplateBinding Padding}' BorderThickness='1' BorderBrush='#26FFFFFF' RenderTransformOrigin='0.5,0.5'>
            <Grid>
              <Border Height='1' VerticalAlignment='Top' Background='#40FFFFFF' Margin='4,0' IsHitTestVisible='False'/>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Grid>
          </Border>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{StaticResource ClayHover}'/><Setter TargetName='ring' Property='BorderBrush' Value='{StaticResource Glow}'/></Trigger>
          <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='RenderTransform'><Setter.Value><ScaleTransform ScaleX='0.98' ScaleY='0.98'/></Setter.Value></Setter></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Text}'/><Setter TargetName='ring' Property='BorderBrush' Value='{StaticResource Glow}'/></Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <!-- ADS 7.1 ghost button -->
  <Style x:Key='Link' TargetType='Button'>
    <Setter Property='Foreground' Value='{StaticResource Sub}'/>
    <Setter Property='FontSize' Value='12'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Border x:Name='b' Background='Transparent' BorderBrush='Transparent' BorderThickness='1' CornerRadius='6' Padding='6,5'><ContentPresenter/></Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{StaticResource Raised}'/><Setter Property='Foreground' Value='{StaticResource Text}'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Clay}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <!-- Sidebar nav rows: body-medium 13px, 8px radius, raised on hover, overlay when active -->
  <Style x:Key='Nav' TargetType='RadioButton'>
    <Setter Property='Foreground' Value='{StaticResource Sub}'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='FontWeight' Value='Medium'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Margin' Value='0,1'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='RadioButton'>
        <Border x:Name='b' Background='Transparent' BorderBrush='Transparent' BorderThickness='1' CornerRadius='8' Padding='10,7'><ContentPresenter/></Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{StaticResource Hover}'/><Setter Property='Foreground' Value='{StaticResource Text}'/></Trigger>
          <Trigger Property='IsChecked' Value='True'><Setter TargetName='b' Property='Background' Value='{StaticResource Sel}'/><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Line}'/><Setter Property='Foreground' Value='{StaticResource Text}'/><Setter Property='FontWeight' Value='SemiBold'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Clay}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <Style x:Key='Toggle' TargetType='CheckBox'>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='CheckBox'>
        <Grid>
          <Border x:Name='ring' Margin='-3' CornerRadius='14' BorderThickness='2' BorderBrush='Transparent'/>
          <Border x:Name='track' Width='36' Height='20' CornerRadius='10' Background='{StaticResource Off}' BorderThickness='1' BorderBrush='{StaticResource Line}'>
            <Ellipse x:Name='knob' Width='14' Height='14' Fill='White' HorizontalAlignment='Left' Margin='2,0,0,0'/>
          </Border>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsChecked' Value='True'>
            <Setter TargetName='track' Property='Background' Value='{StaticResource Clay}'/>
            <Setter TargetName='knob' Property='HorizontalAlignment' Value='Right'/>
            <Setter TargetName='knob' Property='Margin' Value='0,0,2,0'/>
          </Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='ring' Property='BorderBrush' Value='{StaticResource Glow}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <!-- ADS 7.2 inputs: 36px, sidebar surface, hairline border, accent border + 2px glow on focus -->
  <Style TargetType='TextBox'>
    <Setter Property='Foreground' Value='{StaticResource Text}'/>
    <Setter Property='Background' Value='{StaticResource Field}'/>
    <Setter Property='BorderBrush' Value='{StaticResource Line}'/>
    <Setter Property='CaretBrush' Value='{StaticResource Text}'/>
    <Setter Property='SelectionBrush' Value='{StaticResource Clay}'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Height' Value='36'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='TextBox'>
        <Grid>
          <Border x:Name='ring' Margin='-2' CornerRadius='10' BorderThickness='2' BorderBrush='Transparent'/>
          <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='8'>
            <ScrollViewer x:Name='PART_ContentHost' VerticalAlignment='Center' Margin='10,0'/>
          </Border>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Subtle}'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Clay}'/><Setter TargetName='ring' Property='BorderBrush' Value='{StaticResource Glow}'/></Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <Style TargetType='PasswordBox'>
    <Setter Property='Foreground' Value='{StaticResource Text}'/>
    <Setter Property='Background' Value='{StaticResource Field}'/>
    <Setter Property='BorderBrush' Value='{StaticResource Line}'/>
    <Setter Property='CaretBrush' Value='{StaticResource Text}'/>
    <Setter Property='SelectionBrush' Value='{StaticResource Clay}'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Height' Value='36'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='PasswordBox'>
        <Grid>
          <Border x:Name='ring' Margin='-2' CornerRadius='10' BorderThickness='2' BorderBrush='Transparent'/>
          <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='8'>
            <ScrollViewer x:Name='PART_ContentHost' VerticalAlignment='Center' Margin='10,0'/>
          </Border>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Subtle}'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Clay}'/><Setter TargetName='ring' Property='BorderBrush' Value='{StaticResource Glow}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <Style TargetType='ComboBoxItem'>
    <Setter Property='Foreground' Value='{StaticResource Text}'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ComboBoxItem'>
        <Border x:Name='b' Background='Transparent' CornerRadius='6' Padding='10,7'><ContentPresenter/></Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='b' Property='Background' Value='{StaticResource Raised}'/></Trigger>
          <Trigger Property='IsSelected' Value='True'><Setter Property='Foreground' Value='{StaticResource Clay}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <Style TargetType='ComboBox'>
    <Setter Property='Foreground' Value='{StaticResource Text}'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Height' Value='36'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ComboBox'>
        <Grid>
          <Border x:Name='glow' Margin='-2' CornerRadius='10' BorderThickness='2' BorderBrush='Transparent' IsHitTestVisible='False'/>
          <ToggleButton x:Name='tb' Focusable='False' ClickMode='Press' Cursor='Hand'
              IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
            <ToggleButton.Template>
              <ControlTemplate TargetType='ToggleButton'>
                <Border x:Name='b' Background='{StaticResource Field}' BorderBrush='{StaticResource Line}' BorderThickness='1' CornerRadius='8'>
                  <TextBlock Text='&#xE70D;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='10' Foreground='{StaticResource Muted}'
                      HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,12,0'/>
                </Border>
                <ControlTemplate.Triggers>
                  <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Subtle}'/></Trigger>
                  <Trigger Property='IsChecked' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Clay}'/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </ToggleButton.Template>
          </ToggleButton>
          <ContentPresenter IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' Margin='12,0,32,0'
              VerticalAlignment='Center' HorizontalAlignment='Left'/>
          <Border x:Name='ring' BorderThickness='1' BorderBrush='Transparent' CornerRadius='8' IsHitTestVisible='False'/>
          <Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' VerticalOffset='4'
              AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>
            <Border Background='{StaticResource Overlay}' BorderBrush='{StaticResource Subtle}' BorderThickness='1' CornerRadius='12' Padding='4'
                MinWidth='{TemplateBinding ActualWidth}' MaxHeight='320'>
              <ScrollViewer HorizontalScrollBarVisibility='Disabled' VerticalScrollBarVisibility='Auto'>
                <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Contained'/>
              </ScrollViewer>
            </Border>
          </Popup>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='ring' Property='BorderBrush' Value='{StaticResource Clay}'/><Setter TargetName='glow' Property='BorderBrush' Value='{StaticResource Glow}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <Style TargetType='Slider'>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Slider'>
        <Grid Height='22' Background='Transparent'>
          <Border Height='4' CornerRadius='2' Background='{StaticResource Off}' VerticalAlignment='Center' Margin='8,0'/>
          <Track x:Name='PART_Track'>
            <Track.DecreaseRepeatButton>
              <RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>
                <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Grid Background='Transparent'><Border Height='4' CornerRadius='2' Background='{StaticResource Clay}' Margin='8,0,0,0'/></Grid></ControlTemplate></RepeatButton.Template>
              </RepeatButton>
            </Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton>
              <RepeatButton Command='Slider.IncreaseLarge' Focusable='False'>
                <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template>
              </RepeatButton>
            </Track.IncreaseRepeatButton>
            <Track.Thumb>
              <Thumb>
                <Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse x:Name='e' Width='16' Height='16' Fill='White' Stroke='{StaticResource Clay}' StrokeThickness='4'/></ControlTemplate></Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </Grid>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <!-- ADS 9 scrollbars: 6px, transparent track, pill thumb -->
  <Style TargetType='ScrollBar'>
    <Setter Property='Width' Value='6'/>
    <Setter Property='MinWidth' Value='6'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ScrollBar'>
        <Track x:Name='PART_Track' IsDirectionReversed='True'>
          <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
          <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>
          <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border x:Name='t' CornerRadius='3' Background='{StaticResource Thumb}'/><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='t' Property='Background' Value='{StaticResource ThumbHover}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
        </Track>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
</ResourceDictionary>";
    }
}
