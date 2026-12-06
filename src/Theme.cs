using System;
using System.Collections.Generic;
using System.Linq;

namespace GameBoost
{
    static class Theme
    {
        // ---------- темы оформления (выбираются в «Настройках»; применяются перезапуском окна) ----------
        public class Pal
        {
            public string Id, Name, Bg, Surface, Surface2, Hover, Stroke, Stroke2, Text, Muted, Accent, OnAccent, G1, G2;
            public bool Light;
        }
        public static readonly Pal[] Palettes =
        {
            new Pal { Id = "green", Name = "Классическая", Bg = "#0D0F14", Surface = "#141720", Surface2 = "#1B1F2A", Hover = "#222735", Stroke = "#252A36", Stroke2 = "#343A4A",
                      Text = "#ECEEF3", Muted = "#8A91A3", Accent = "#3DDC84", OnAccent = "#05200F", G1 = "#4BEA85", G2 = "#1EC9B0" },
            new Pal { Id = "redblack", Name = "Чёрно-красная", Bg = "#0B0B0D", Surface = "#141416", Surface2 = "#1C1C20", Hover = "#26262B", Stroke = "#2A2A30", Stroke2 = "#3A3A42",
                      Text = "#F1F1F3", Muted = "#9A9AA3", Accent = "#FF3B47", OnAccent = "#FFFFFF", G1 = "#FF5A5F", G2 = "#B3122E" },
            new Pal { Id = "yellowwhite", Name = "Жёлто-белая", Light = true, Bg = "#F4F3EE", Surface = "#FFFFFF", Surface2 = "#ECEBE4", Hover = "#E3E2DA", Stroke = "#DAD8CE", Stroke2 = "#C6C3B6",
                      Text = "#17181C", Muted = "#666A74", Accent = "#D99A00", OnAccent = "#1A1400", G1 = "#FFC83D", G2 = "#F59E0B" },
            new Pal { Id = "yellowblack", Name = "Жёлто-чёрная", Bg = "#0C0C0A", Surface = "#151511", Surface2 = "#1D1D18", Hover = "#27271F", Stroke = "#2B2B23", Stroke2 = "#3B3B30",
                      Text = "#F4F2EA", Muted = "#A09D8E", Accent = "#FFD23F", OnAccent = "#1A1400", G1 = "#FFE066", G2 = "#FFB300" },
            new Pal { Id = "bluepurple", Name = "Сине-фиолетовая", Bg = "#0C0D1A", Surface = "#131428", Surface2 = "#1A1C36", Hover = "#232545", Stroke = "#26294A", Stroke2 = "#363A63",
                      Text = "#EEEFFC", Muted = "#9096C0", Accent = "#8B7BFF", OnAccent = "#FFFFFF", G1 = "#3B82F6", G2 = "#8B5CF6" },
        };

        /// Текущая тема (из настроек).
        public static Pal P
        {
            get { var id = AppSettings.Get("theme", "green"); return Palettes.FirstOrDefault(x => x.Id == id) ?? Palettes[0]; }
        }

        static System.Windows.Media.Color C(string hex) { return (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex); }
        public static System.Windows.Media.Color AccentColor { get { return C(P.Accent); } }
        /// Цвет акцента с прозрачностью (рамки выбранных карточек и т.п.).
        public static System.Windows.Media.Color AccentA(byte a) { var c = AccentColor; c.A = a; return c; }

        /// Подставить цвета темы в разметку: стили и места, где цвета записаны прямо в разметке окна.
        public static string Fix(string xaml)
        {
            var g = Palettes[0]; var p = P;
            if (p == g) return xaml;
            return xaml.Replace("#203DDC84", "#20" + p.Accent.Substring(1)).Replace("#3DDC84", p.Accent).Replace("#0D0F14", p.Bg);
        }

        public static string Styles
        {
            get
            {
                var p = P; var s = BaseStyles;
                Func<string, string, string> set = (key, col) => System.Text.RegularExpressions.Regex.Replace(s, "(x:Key='" + key + "' Color=')#[0-9A-Fa-f]+'", "${1}" + col + "'");
                s = set("Bg", p.Bg); s = set("Surface", p.Surface); s = set("Surface2", p.Surface2); s = set("Hover", p.Hover); s = set("Stroke", p.Stroke); s = set("Stroke2", p.Stroke2);
                s = set("Text", p.Text); s = set("Muted", p.Muted); s = set("Accent", p.Accent); s = set("AccentSoft", "#" + (p.Light ? "33" : "1A") + p.Accent.Substring(1)); s = set("OnAccent", p.OnAccent);
                s = s.Replace("<GradientStop Color='#4BEA85' Offset='0'/><GradientStop Color='#1EC9B0' Offset='1'/>", "<GradientStop Color='" + p.G1 + "' Offset='0'/><GradientStop Color='" + p.G2 + "' Offset='1'/>");
                if (p.Light) s = s.Replace("#26FFFFFF", "#14000000").Replace("#22FFFFFF", "#18000000");   // подсветка при наведении на светлом фоне
                return s;
            }
        }

        public const string NS = "xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";

        const string BaseStyles = @"
<ResourceDictionary " + NS + @">
  <SolidColorBrush x:Key='Bg' Color='#0D0F14'/>
  <SolidColorBrush x:Key='Surface' Color='#141720'/>
  <SolidColorBrush x:Key='Surface2' Color='#1B1F2A'/>
  <SolidColorBrush x:Key='Hover' Color='#222735'/>
  <SolidColorBrush x:Key='Stroke' Color='#252A36'/>
  <SolidColorBrush x:Key='Stroke2' Color='#343A4A'/>
  <SolidColorBrush x:Key='Text' Color='#ECEEF3'/>
  <SolidColorBrush x:Key='Muted' Color='#8A91A3'/>
  <SolidColorBrush x:Key='Accent' Color='#3DDC84'/>
  <SolidColorBrush x:Key='AccentSoft' Color='#1A3DDC84'/>
  <SolidColorBrush x:Key='OnAccent' Color='#05200F'/>
  <SolidColorBrush x:Key='Danger' Color='#FF5D62'/>
  <SolidColorBrush x:Key='Warn' Color='#FFB547'/>
  <LinearGradientBrush x:Key='AccentGrad' StartPoint='0,0' EndPoint='1,1'>
    <GradientStop Color='#4BEA85' Offset='0'/><GradientStop Color='#1EC9B0' Offset='1'/>
  </LinearGradientBrush>
  <FontFamily x:Key='Icons'>Segoe Fluent Icons, Segoe MDL2 Assets</FontFamily>
  <FontFamily x:Key='UI'>Segoe UI Variable Text, Segoe UI</FontFamily>
  <FontFamily x:Key='Display'>Segoe UI Variable Display, Segoe UI</FontFamily>

  <!-- обычная кнопка -->
  <Style x:Key='Btn' TargetType='Button'>
    <Setter Property='Foreground' Value='{StaticResource Text}'/>
    <Setter Property='Background' Value='{StaticResource Surface2}'/>
    <Setter Property='BorderBrush' Value='{StaticResource Stroke}'/>
    <Setter Property='Padding' Value='14,0'/>
    <Setter Property='Height' Value='40'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='RenderTransformOrigin' Value='0.5,0.5'/>
    <Setter Property='RenderTransform'><Setter.Value><ScaleTransform/></Setter.Value></Setter>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='10' Padding='{TemplateBinding Padding}'>
          <ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'>
            <Setter TargetName='b' Property='Background' Value='{StaticResource Hover}'/>
            <Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Stroke2}'/>
          </Trigger>
          <Trigger Property='IsPressed' Value='True'>
            <Setter Property='RenderTransform'><Setter.Value><ScaleTransform ScaleX='0.96' ScaleY='0.96'/></Setter.Value></Setter>
          </Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='IconBtn' TargetType='Button' BasedOn='{StaticResource Btn}'>
    <Setter Property='Width' Value='40'/>
    <Setter Property='Padding' Value='0'/>
    <Setter Property='FontFamily' Value='{StaticResource Icons}'/>
    <Setter Property='FontSize' Value='15'/>
  </Style>
  <Style x:Key='SmallBtn' TargetType='Button' BasedOn='{StaticResource Btn}'>
    <Setter Property='Height' Value='32'/>
    <Setter Property='Padding' Value='12,0'/>
    <Setter Property='FontSize' Value='12.5'/>
  </Style>
  <Style x:Key='AccentSmallBtn' TargetType='Button' BasedOn='{StaticResource SmallBtn}'>
    <Setter Property='Background' Value='{StaticResource AccentGrad}'/>
    <Setter Property='Foreground' Value='{StaticResource OnAccent}'/>
    <Setter Property='BorderBrush' Value='Transparent'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
  </Style>

  <!-- кнопки заголовка окна -->
  <Style x:Key='ChromeBtn' TargetType='Button'>
    <Setter Property='Width' Value='46'/><Setter Property='Height' Value='34'/>
    <Setter Property='Foreground' Value='#D8DBE3'/>
    <Setter Property='FontFamily' Value='{StaticResource Icons}'/>
    <Setter Property='FontSize' Value='10'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Border x:Name='b' Background='Transparent'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='#26FFFFFF'/></Trigger>
          <Trigger Property='Tag' Value='close'><Setter Property='Foreground' Value='#D8DBE3'/></Trigger>
          <MultiTrigger>
            <MultiTrigger.Conditions><Condition Property='IsMouseOver' Value='True'/><Condition Property='Tag' Value='close'/></MultiTrigger.Conditions>
            <Setter TargetName='b' Property='Background' Value='#E81123'/>
          </MultiTrigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <!-- главная кнопка ИГРАТЬ -->
  <Style x:Key='PlayBtn' TargetType='Button'>
    <Setter Property='Foreground' Value='{StaticResource OnAccent}'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='RenderTransformOrigin' Value='0.5,0.5'/>
    <Setter Property='RenderTransform'><Setter.Value><ScaleTransform/></Setter.Value></Setter>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Grid>
          <Border x:Name='glow' CornerRadius='16' Background='{StaticResource AccentGrad}' Opacity='0.55'>
            <Border.Effect><BlurEffect Radius='26'/></Border.Effect>
          </Border>
          <Border x:Name='b' CornerRadius='16' Background='{StaticResource AccentGrad}'>
            <Border x:Name='shine' CornerRadius='16' Background='#00FFFFFF'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
          </Border>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'>
            <Setter TargetName='shine' Property='Background' Value='#22FFFFFF'/>
            <Setter TargetName='glow' Property='Opacity' Value='0.9'/>
          </Trigger>
          <Trigger Property='IsPressed' Value='True'>
            <Setter Property='RenderTransform'><Setter.Value><ScaleTransform ScaleX='0.97' ScaleY='0.97'/></Setter.Value></Setter>
          </Trigger>
          <Trigger Property='IsEnabled' Value='False'>
            <Setter TargetName='b' Property='Background' Value='{StaticResource Surface2}'/>
            <Setter TargetName='glow' Property='Opacity' Value='0'/>
            <Setter Property='Foreground' Value='{StaticResource Accent}'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <!-- переключатель -->
  <Style x:Key='Switch' TargetType='CheckBox'>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='CheckBox'>
        <Grid Width='44' Height='24'>
          <Border x:Name='track' CornerRadius='12' Background='#262B38' BorderBrush='{StaticResource Stroke2}' BorderThickness='1'/>
          <Ellipse x:Name='knob' Width='16' Height='16' Fill='#9AA1B2' HorizontalAlignment='Left' Margin='4,0,0,0'>
            <Ellipse.RenderTransform><TranslateTransform x:Name='tt' X='0'/></Ellipse.RenderTransform>
          </Ellipse>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsChecked' Value='True'>
            <Trigger.EnterActions><BeginStoryboard><Storyboard>
              <DoubleAnimation Storyboard.TargetName='tt' Storyboard.TargetProperty='X' To='20' Duration='0:0:0.18'>
                <DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction>
              </DoubleAnimation>
            </Storyboard></BeginStoryboard></Trigger.EnterActions>
            <Trigger.ExitActions><BeginStoryboard><Storyboard>
              <DoubleAnimation Storyboard.TargetName='tt' Storyboard.TargetProperty='X' To='0' Duration='0:0:0.18'>
                <DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction>
              </DoubleAnimation>
            </Storyboard></BeginStoryboard></Trigger.ExitActions>
            <Setter TargetName='track' Property='Background' Value='{StaticResource AccentGrad}'/>
            <Setter TargetName='track' Property='BorderBrush' Value='Transparent'/>
            <Setter TargetName='knob' Property='Fill' Value='{StaticResource OnAccent}'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <!-- карточки -->
  <Style x:Key='OptCard' TargetType='Border'>
    <Setter Property='Background' Value='{StaticResource Surface}'/>
    <Setter Property='BorderBrush' Value='{StaticResource Stroke}'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='CornerRadius' Value='14'/>
    <Setter Property='Padding' Value='16,14'/>
    <Setter Property='Margin' Value='6'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Style.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter Property='Background' Value='{StaticResource Surface2}'/></Trigger></Style.Triggers>
  </Style>
  <Style x:Key='Panel' TargetType='Border'>
    <Setter Property='Background' Value='{StaticResource Surface}'/>
    <Setter Property='BorderBrush' Value='{StaticResource Stroke}'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='CornerRadius' Value='14'/>
    <Setter Property='Padding' Value='18,16'/>
  </Style>
  <Style x:Key='Section' TargetType='TextBlock'>
    <Setter Property='Foreground' Value='{StaticResource Muted}'/>
    <Setter Property='FontSize' Value='11.5'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
  </Style>

  <!-- поле поиска / ввода -->
  <Style x:Key='Box' TargetType='TextBox'>
    <Setter Property='Foreground' Value='{StaticResource Text}'/>
    <Setter Property='CaretBrush' Value='{StaticResource Accent}'/>
    <Setter Property='SelectionBrush' Value='{StaticResource Accent}'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Padding' Value='0'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='TextBox'>
        <Border x:Name='b' Background='{StaticResource Bg}' BorderBrush='{StaticResource Stroke}' BorderThickness='1' CornerRadius='10' Padding='10,9'>
          <Grid>
            <TextBlock x:Name='ph' Text='{TemplateBinding Tag}' Foreground='{StaticResource Muted}' Visibility='Collapsed' Margin='{TemplateBinding Padding}' Padding='2,0,0,0'/>
            <ScrollViewer x:Name='PART_ContentHost' Margin='0'/>
          </Grid>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='Text' Value=''><Setter TargetName='ph' Property='Visibility' Value='Visible'/></Trigger>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Stroke2}'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Accent}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <!-- список игр -->
  <Style x:Key='GameItemStyle' TargetType='ListBoxItem'>
    <Setter Property='Margin' Value='0,0,0,3'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Foreground' Value='{StaticResource Text}'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ListBoxItem'>
        <Border x:Name='b' CornerRadius='10' Background='Transparent' Padding='8,6'>
          <Grid>
            <Border x:Name='bar' Width='3' CornerRadius='2' HorizontalAlignment='Left' Margin='-8,8,0,8' Background='{StaticResource AccentGrad}' Visibility='Hidden'/>
            <ContentPresenter/>
          </Grid>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{StaticResource Hover}'/></Trigger>
          <Trigger Property='IsSelected' Value='True'>
            <Setter TargetName='b' Property='Background' Value='{StaticResource Surface2}'/>
            <Setter TargetName='bar' Property='Visibility' Value='Visible'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <DataTemplate x:Key='GameItem'>
    <Grid Height='44'>
      <Grid.ColumnDefinitions><ColumnDefinition Width='94'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions>
      <Border Width='86' Height='40' CornerRadius='7' HorizontalAlignment='Left' Background='#232836'>
        <Grid>
          <Border CornerRadius='7'><Border.Background><ImageBrush ImageSource='{Binding Thumb}' Stretch='UniformToFill'/></Border.Background></Border>
          <Image Source='{Binding Icon}' Width='24' Height='24'/>
        </Grid>
      </Border>
      <StackPanel Grid.Column='1' VerticalAlignment='Center'>
        <TextBlock Text='{Binding Name}' FontWeight='SemiBold' FontSize='13' TextTrimming='CharacterEllipsis'/>
        <TextBlock Text='{Binding Sub}' Foreground='{StaticResource Muted}' FontSize='11.5' Margin='0,2,0,0'/>
      </StackPanel>
    </Grid>
  </DataTemplate>

  <!-- тонкий скроллбар -->
  <Style TargetType='ScrollBar'>
    <Setter Property='Width' Value='8'/>
    <Setter Property='MinWidth' Value='8'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ScrollBar'>
        <Track x:Name='PART_Track' IsDirectionReversed='True'>
          <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>
            <Border CornerRadius='3' Background='#3A4152' Margin='2,0'/>
          </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
        </Track>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <!-- ползунок -->
  <Style x:Key='GSlider' TargetType='Slider'>
    <Setter Property='IsMoveToPointEnabled' Value='True'/>
    <Setter Property='IsSnapToTickEnabled' Value='True'/>
    <Setter Property='Height' Value='24'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Slider'>
        <Grid VerticalAlignment='Center'>
          <Border Height='6' CornerRadius='3' Background='#262B38'/>
          <Track x:Name='PART_Track'>
            <Track.DecreaseRepeatButton>
              <RepeatButton Focusable='False' IsTabStop='False'>
                <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Height='6' CornerRadius='3' Background='{StaticResource AccentGrad}'/></ControlTemplate></RepeatButton.Template>
              </RepeatButton>
            </Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton>
              <RepeatButton Focusable='False' IsTabStop='False'>
                <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template>
              </RepeatButton>
            </Track.IncreaseRepeatButton>
            <Track.Thumb>
              <Thumb>
                <Thumb.Template><ControlTemplate TargetType='Thumb'>
                  <Grid Width='20' Height='20' Background='Transparent'>
                    <Ellipse x:Name='o' Fill='#ECEEF3'/>
                    <Ellipse Width='8' Height='8' Fill='{StaticResource Accent}'/>
                  </Grid>
                  <ControlTemplate.Triggers>
                    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='o' Property='Fill' Value='#FFFFFF'/></Trigger>
                    <Trigger Property='IsDragging' Value='True'><Setter TargetName='o' Property='Fill' Value='{StaticResource Accent}'/></Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate></Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <!-- кнопки-переключатели (сегменты) -->
  <Style x:Key='Seg' TargetType='RadioButton'>
    <Setter Property='Foreground' Value='{StaticResource Muted}'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Margin' Value='0,0,6,6'/>
    <Setter Property='FontSize' Value='12.5'/>
    <Setter Property='Padding' Value='12,6'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='RadioButton'>
        <Border x:Name='b' CornerRadius='8' Padding='{TemplateBinding Padding}' Background='{StaticResource Surface2}' BorderBrush='{StaticResource Stroke}' BorderThickness='1'>
          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{StaticResource Hover}'/></Trigger>
          <Trigger Property='IsChecked' Value='True'>
            <Setter TargetName='b' Property='Background' Value='{StaticResource AccentSoft}'/>
            <Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Accent}'/>
            <Setter Property='Foreground' Value='{StaticResource Accent}'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='Nav' TargetType='RadioButton' BasedOn='{StaticResource Seg}'>
    <Setter Property='Margin' Value='0'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
    <Setter Property='Height' Value='36'/>
    <Setter Property='Padding' Value='2,6'/>
  </Style>

  <Style TargetType='ToolTip'>
    <Setter Property='Background' Value='#F0222735'/>
    <Setter Property='Foreground' Value='{StaticResource Text}'/>
    <Setter Property='BorderBrush' Value='{StaticResource Stroke2}'/>
    <Setter Property='Padding' Value='10,6'/>
    <Setter Property='FontSize' Value='12'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ToolTip'>
        <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='8' Padding='{TemplateBinding Padding}'>
          <ContentPresenter/>
        </Border>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
</ResourceDictionary>";
    }

    /// Настройки оформления и звука: файл settings.cfg в папке данных (читают и программа, и установщик).
    static class AppSettings
    {
        static string FileP
        {
            get
            {
                var dir = Environment.GetEnvironmentVariable("GAMEBOOST_DATA") ?? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GulaFast");
                return System.IO.Path.Combine(dir, "settings.cfg");
            }
        }
        static Dictionary<string, string> Load()
        {
            var d = new Dictionary<string, string>();
            try { foreach (var l in System.IO.File.ReadAllLines(FileP, System.Text.Encoding.UTF8)) { var i = l.IndexOf('='); if (i > 0) d[l.Substring(0, i).Trim()] = l.Substring(i + 1).Trim(); } } catch { }
            return d;
        }
        public static string Get(string key, string def) { string v; return Load().TryGetValue(key, out v) ? v : def; }
        public static int GetInt(string key, int def) { int v; return int.TryParse(Get(key, ""), out v) ? v : def; }
        public static void Set(string key, string val)
        {
            var d = Load(); d[key] = val;
            try { System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FileP)); System.IO.File.WriteAllLines(FileP, d.Select(x => x.Key + "=" + x.Value).ToArray(), System.Text.Encoding.UTF8); } catch { }
        }
    }
}
