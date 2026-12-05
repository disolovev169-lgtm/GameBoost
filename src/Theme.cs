namespace GameBoost
{
    static class Theme
    {
        public const string NS = "xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";

        public static readonly string Styles = @"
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
}
