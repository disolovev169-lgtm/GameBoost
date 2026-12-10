// Gula Fast — главное окно (WPF, разметка собирается из строки XAML во время запуска)
using System;
using System.Collections.Generic;
using System.IO;
using Path = System.IO.Path;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;

namespace GameBoost
{
    public class GameVM : System.ComponentModel.INotifyPropertyChanged
    {
        public string Name { get; set; }
        public string Sub { get; set; }
        ImageSource thumb, icon;
        public ImageSource Thumb { get { return thumb; } set { thumb = value; Changed("Thumb"); } }
        public ImageSource Icon { get { return icon; } set { icon = value; Changed("Icon"); } }
        internal Game G;
        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
        void Changed(string n) { var h = PropertyChanged; if (h != null) h(this, new System.ComponentModel.PropertyChangedEventArgs(n)); }
    }

    class Opt
    {
        public string Glyph, Title, Desc;
        public bool Wide;
        public Func<Game, bool> Get;
        public Action<Game, bool> Set;
        public CheckBox Sw;
        public Border Card, IconBox;
    }

    class MainWindow
    {
        const string MainXaml = @"
<Window " + Theme.NS + @" xmlns:shell='clr-namespace:System.Windows.Shell;assembly=PresentationFramework'
  Title='Gula Fast' Width='1200' Height='800' MinWidth='1020' MinHeight='680' WindowStartupLocation='CenterScreen'
  Background='{StaticResource Bg}' Foreground='{StaticResource Text}' FontFamily='{StaticResource UI}' FontSize='13'
  WindowStyle='None' ResizeMode='CanResize' UseLayoutRounding='True' SnapsToDevicePixels='True'>
  <shell:WindowChrome.WindowChrome>
    <shell:WindowChrome CaptionHeight='36' ResizeBorderThickness='6' GlassFrameThickness='0' CornerRadius='0' UseAeroCaptionButtons='False'/>
  </shell:WindowChrome.WindowChrome>
  <Grid x:Name='Root'>
    <Grid.ColumnDefinitions><ColumnDefinition Width='300'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions>

    <!-- ============ Боковая панель ============ -->
    <Border Background='{StaticResource Surface}' BorderBrush='{StaticResource Stroke}' BorderThickness='0,0,1,0'>
      <DockPanel Margin='14,12,14,14'>
        <DockPanel DockPanel.Dock='Top' Height='40' Margin='6,0,0,12'>
        <Button x:Name='BtnSettings' DockPanel.Dock='Right' Style='{StaticResource IconBtn}' Width='36' Height='36' ToolTip='Настройки' VerticalAlignment='Center'>
          <TextBlock Text='&#xE713;' FontFamily='{StaticResource Icons}' FontSize='15'/>
        </Button>
        <StackPanel Orientation='Horizontal'>
          <Grid Width='30' Height='30'>
            <Border x:Name='AppLogoBox' CornerRadius='9' Background='{StaticResource AccentGrad}'>
              <TextBlock Text='&#xE945;' FontFamily='{StaticResource Icons}' FontSize='15' Foreground='{StaticResource OnAccent}' HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <Image x:Name='AppLogoImg' Stretch='Uniform'/>
          </Grid>
          <TextBlock Text='GULA' FontFamily='{StaticResource Display}' FontWeight='Bold' FontSize='17' Margin='11,0,0,0' VerticalAlignment='Center'/>
          <TextBlock Text='FAST' FontFamily='{StaticResource Display}' FontWeight='Bold' FontSize='17' Foreground='{StaticResource Accent}' VerticalAlignment='Center'/>
        </StackPanel>
        </DockPanel>
        <Grid DockPanel.Dock='Top' Margin='0,0,0,14'>
          <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='6'/><ColumnDefinition/></Grid.ColumnDefinitions>
          <Grid.RowDefinitions><RowDefinition/><RowDefinition Height='6'/><RowDefinition/><RowDefinition Height='6'/><RowDefinition/><RowDefinition Height='6'/><RowDefinition/><RowDefinition Height='6'/><RowDefinition/></Grid.RowDefinitions>
          <RadioButton x:Name='NavAnalyze' Grid.Row='4' Style='{StaticResource Nav}' GroupName='nav'/>
          <RadioButton x:Name='NavCustom' Grid.Row='4' Grid.Column='2' Style='{StaticResource Nav}' GroupName='nav'/>
          <RadioButton x:Name='NavTest' Grid.Row='6' Style='{StaticResource Nav}' GroupName='nav'/>
          <RadioButton x:Name='NavCanRun' Grid.Row='6' Grid.Column='2' Style='{StaticResource Nav}' GroupName='nav'/>
          <RadioButton x:Name='NavTiles' Grid.Row='8' Grid.ColumnSpan='3' Style='{StaticResource Nav}' GroupName='nav'/>
          <RadioButton x:Name='NavGames' Style='{StaticResource Nav}' GroupName='nav' IsChecked='True'/>
          <RadioButton x:Name='NavPerf' Grid.Column='2' Style='{StaticResource Nav}' GroupName='nav'/>
          <RadioButton x:Name='NavOverlay' Grid.Row='2' Style='{StaticResource Nav}' GroupName='nav'/>
          <RadioButton x:Name='NavMods' Grid.Row='2' Grid.Column='2' Style='{StaticResource Nav}' GroupName='nav'/>
        </Grid>
        <Grid DockPanel.Dock='Top' Margin='0,0,0,14'>
          <TextBox x:Name='Search' Style='{StaticResource Box}' Tag='Поиск игры…' Padding='22,0,0,0'/>
          <TextBlock Text='&#xE721;' FontFamily='{StaticResource Icons}' Foreground='{StaticResource Muted}' FontSize='12' VerticalAlignment='Center' Margin='12,0,0,0' IsHitTestVisible='False'/>
        </Grid>
        <DockPanel DockPanel.Dock='Top' Margin='8,0,4,8'>
          <TextBlock x:Name='Count' DockPanel.Dock='Right' Style='{StaticResource Section}'/>
          <TextBlock Text='МОИ ИГРЫ' Style='{StaticResource Section}'/>
        </DockPanel>
        <StackPanel DockPanel.Dock='Bottom' Margin='0,12,0,0'>
          <Button x:Name='BtnSteam' Style='{StaticResource Btn}' HorizontalContentAlignment='Left' Margin='0,0,0,8'/>
          <Button x:Name='BtnAdd' Style='{StaticResource Btn}' HorizontalContentAlignment='Left'/>
        </StackPanel>
        <ListBox x:Name='Games' Background='Transparent' BorderThickness='0' Padding='0' ItemContainerStyle='{StaticResource GameItemStyle}'
                 ItemTemplate='{StaticResource GameItem}' ScrollViewer.HorizontalScrollBarVisibility='Disabled' FocusVisualStyle='{x:Null}'/>
      </DockPanel>
    </Border>

    <!-- ============ Основная часть ============ -->
    <Grid x:Name='GamePage' Grid.Column='1'>
      <Grid.RowDefinitions><RowDefinition Height='280'/><RowDefinition Height='*'/></Grid.RowDefinitions>

      <!-- баннер игры -->
      <Grid ClipToBounds='True'>
        <Border x:Name='HeroFallback'>
          <Border.Background>
            <RadialGradientBrush Center='0.8,0.2' GradientOrigin='0.8,0.2' RadiusX='0.9' RadiusY='1.2'>
              <GradientStop Color='#203DDC84' Offset='0'/><GradientStop Color='#0D0F14' Offset='1'/>
            </RadialGradientBrush>
          </Border.Background>
          <TextBlock x:Name='HeroGlyph' Text='&#xE7FC;' FontFamily='{StaticResource Icons}' FontSize='180' Foreground='#0FFFFFFF' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,60,0'/>
        </Border>
        <Image x:Name='HeroImg' Stretch='UniformToFill' VerticalAlignment='Center'/>
        <Border>
          <Border.Background>
            <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
              <GradientStop Color='#990D0F14' Offset='0'/><GradientStop Color='#200D0F14' Offset='0.35'/>
              <GradientStop Color='#B30D0F14' Offset='0.78'/><GradientStop Color='#FF0D0F14' Offset='1'/>
            </LinearGradientBrush>
          </Border.Background>
        </Border>
        <Border>
          <Border.Background>
            <LinearGradientBrush StartPoint='0,0' EndPoint='1,0'>
              <GradientStop Color='#D90D0F14' Offset='0'/><GradientStop Color='#000D0F14' Offset='0.65'/>
            </LinearGradientBrush>
          </Border.Background>
        </Border>


        <Border x:Name='RunBadge' Visibility='Collapsed' HorizontalAlignment='Left' VerticalAlignment='Top' Margin='40,40,0,0'
                Background='#D90E2418' BorderBrush='#663DDC84' BorderThickness='1' CornerRadius='15' Padding='12,6,14,6'>
          <StackPanel Orientation='Horizontal'>
            <Ellipse x:Name='Pulse' Width='9' Height='9' Fill='{StaticResource Accent}' Margin='0,0,9,0' VerticalAlignment='Center'/>
            <TextBlock x:Name='RunText' Foreground='{StaticResource Accent}' FontWeight='SemiBold' FontSize='12.5'/>
          </StackPanel>
        </Border>

        <StackPanel VerticalAlignment='Bottom' Margin='40,0,40,14'>
          <Image x:Name='LogoImg' MaxHeight='104' MaxWidth='400' HorizontalAlignment='Left' Stretch='Uniform' Margin='0,0,0,10'>
            <Image.Effect><DropShadowEffect Color='#FFFFFF' BlurRadius='22' ShadowDepth='0' Opacity='0.28'/></Image.Effect>
          </Image>
          <TextBlock x:Name='TitleText' FontFamily='{StaticResource Display}' FontSize='36' FontWeight='Bold' TextTrimming='CharacterEllipsis'/>
          <StackPanel Orientation='Horizontal' Margin='0,8,0,0'>
            <Border x:Name='SourceChip' Background='#2EFFFFFF' CornerRadius='6' Padding='8,3' Margin='0,0,10,0' VerticalAlignment='Center'>
              <StackPanel Orientation='Horizontal'>
                <TextBlock x:Name='SourceGlyph' FontFamily='{StaticResource Icons}' FontSize='11' VerticalAlignment='Center' Margin='0,0,6,0'/>
                <TextBlock x:Name='SourceText' FontSize='11.5' FontWeight='SemiBold'/>
              </StackPanel>
            </Border>
            <TextBlock x:Name='PathText' Foreground='{StaticResource Muted}' FontSize='12' VerticalAlignment='Center' TextTrimming='CharacterEllipsis' MaxWidth='600'/>
          </StackPanel>
        </StackPanel>
      </Grid>

      <!-- содержимое -->
      <ScrollViewer Grid.Row='1' VerticalScrollBarVisibility='Auto' FocusVisualStyle='{x:Null}'>
        <StackPanel Margin='40,8,40,30'>
          <StackPanel Orientation='Horizontal' Margin='0,0,0,28'>
            <Button x:Name='BtnPlay' Style='{StaticResource PlayBtn}' Width='300' Height='64'/>
            <Button x:Name='BtnShortcut' Style='{StaticResource Btn}' Height='48' Margin='18,0,8,0' ToolTip='Ярлык на рабочем столе: один клик — оптимизация и запуск'/>
            <Button x:Name='BtnExe' Style='{StaticResource IconBtn}' Width='48' Height='48' Content='&#xE8DA;' Margin='0,0,8,0' ToolTip='Сменить .exe игры'/>
            <Button x:Name='BtnRemove' Style='{StaticResource IconBtn}' Width='48' Height='48' Content='&#xE74D;' ToolTip='Убрать из списка'/>
          </StackPanel>

          <DockPanel Margin='0,0,0,4'>
            <Button x:Name='BtnKill' DockPanel.Dock='Right' Style='{StaticResource SmallBtn}' VerticalAlignment='Bottom'/>
            <StackPanel>
              <TextBlock Text='ОПТИМИЗАЦИЯ НА ВРЕМЯ ИГРЫ' Style='{StaticResource Section}'/>
              <TextBlock Text='Включается при запуске и сама возвращается, когда вы выходите из игры.' Foreground='{StaticResource Muted}' Margin='0,4,0,0'/>
            </StackPanel>
          </DockPanel>
          <Border x:Name='CoolerHost' Margin='-6,10,-6,0'/>
          <UniformGrid x:Name='Options' Columns='3' Margin='-6,6,-6,0'/>

          <Grid Margin='0,22,0,0'>
            <Grid.ColumnDefinitions><ColumnDefinition Width='330'/><ColumnDefinition Width='16'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions>
            <Border Style='{StaticResource Panel}'>
              <StackPanel>
                <DockPanel>
                  <Button x:Name='BtnNet' DockPanel.Dock='Right' Style='{StaticResource AccentSmallBtn}' Content='Проверить'/>
                  <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
                    <TextBlock Text='&#xE701;' FontFamily='{StaticResource Icons}' Foreground='{StaticResource Accent}' FontSize='15' VerticalAlignment='Center'/>
                    <TextBlock Text='Интернет' FontWeight='SemiBold' FontSize='14' Margin='10,0,0,0' VerticalAlignment='Center'/>
                  </StackPanel>
                </DockPanel>
                <StackPanel Orientation='Horizontal' Margin='0,14,0,0'>
                  <TextBlock x:Name='NetMs' Text='—' FontFamily='{StaticResource Display}' FontSize='44' FontWeight='Bold'/>
                  <TextBlock Text='мс' Foreground='{StaticResource Muted}' FontSize='16' VerticalAlignment='Bottom' Margin='6,0,0,10'/>
                  <Border x:Name='NetBadge' CornerRadius='6' Padding='8,3' Margin='14,0,0,12' VerticalAlignment='Bottom' Visibility='Collapsed'>
                    <TextBlock x:Name='NetBadgeText' FontWeight='SemiBold' FontSize='12'/>
                  </Border>
                </StackPanel>
                <TextBlock x:Name='NetInfo' Text='Реальная задержка до серверов — работает даже через VPN.' Foreground='{StaticResource Muted}' TextWrapping='Wrap'/>
                <TextBlock x:Name='NetHints' Foreground='{StaticResource Warn}' TextWrapping='Wrap' FontSize='12.5' Margin='0,8,0,0'/>
              </StackPanel>
            </Border>
            <Border Grid.Column='2' Style='{StaticResource Panel}'>
              <DockPanel>
                <StackPanel DockPanel.Dock='Top' Orientation='Horizontal'>
                  <TextBlock Text='&#xE81C;' FontFamily='{StaticResource Icons}' Foreground='{StaticResource Accent}' FontSize='15' VerticalAlignment='Center'/>
                  <TextBlock Text='Журнал' FontWeight='SemiBold' FontSize='14' Margin='10,0,0,0' VerticalAlignment='Center'/>
                </StackPanel>
                <ScrollViewer x:Name='LogScroll' Height='176' Margin='0,10,0,0' VerticalScrollBarVisibility='Auto'>
                  <StackPanel x:Name='LogList'/>
                </ScrollViewer>
              </DockPanel>
            </Border>
          </Grid>
        </StackPanel>
      </ScrollViewer>
    </Grid>

    <Grid x:Name='PerfHost' Grid.Column='1' Visibility='Collapsed'/>
    <Grid x:Name='OverlayHost' Grid.Column='1' Visibility='Collapsed'/>
    <Grid x:Name='ModsHost' Grid.Column='1' Visibility='Collapsed'/>
    <Grid x:Name='AnalyzeHost' Grid.Column='1' Visibility='Collapsed'/>
    <Grid x:Name='CustomHost' Grid.Column='1' Visibility='Collapsed'/>
    <Grid x:Name='TestHost' Grid.Column='1' Visibility='Collapsed'/>
    <Grid x:Name='CanRunHost' Grid.Column='1' Visibility='Collapsed'/>
    <Grid x:Name='TilesHost' Grid.Column='1' Visibility='Collapsed'/>
    <Grid x:Name='SettingsHost' Grid.Column='1' Visibility='Collapsed'/>

    <StackPanel Grid.Column='1' Orientation='Horizontal' HorizontalAlignment='Right' VerticalAlignment='Top' Panel.ZIndex='20'>
      <Button x:Name='BtnMin' Style='{StaticResource ChromeBtn}' Content='&#xE921;' shell:WindowChrome.IsHitTestVisibleInChrome='True' ToolTip='Свернуть'/>
      <Button x:Name='BtnMax' Style='{StaticResource ChromeBtn}' Content='&#xE922;' shell:WindowChrome.IsHitTestVisibleInChrome='True' ToolTip='Развернуть'/>
      <Button x:Name='BtnClose' Style='{StaticResource ChromeBtn}' Tag='close' Content='&#xE8BB;' shell:WindowChrome.IsHitTestVisibleInChrome='True' ToolTip='Закрыть'/>
    </StackPanel>

    <!-- всплывающее уведомление -->
    <Border x:Name='Toast' Grid.ColumnSpan='2' HorizontalAlignment='Center' VerticalAlignment='Bottom' Margin='300,0,0,26'
            Background='#F2222735' BorderBrush='{StaticResource Stroke2}' BorderThickness='1' CornerRadius='12' Padding='16,10' Opacity='0' Visibility='Collapsed'>
      <Border.Effect><DropShadowEffect BlurRadius='24' ShadowDepth='4' Opacity='0.5' Color='Black'/></Border.Effect>
      <StackPanel Orientation='Horizontal'>
        <TextBlock x:Name='ToastIcon' FontFamily='{StaticResource Icons}' Foreground='{StaticResource Accent}' FontSize='15' VerticalAlignment='Center' Margin='0,0,10,0'/>
        <TextBlock x:Name='ToastText' VerticalAlignment='Center' FontSize='13'/>
        <Button x:Name='ToastBtn' Style='{StaticResource SmallBtn}' Margin='16,0,0,0' Visibility='Collapsed'/>
      </StackPanel>
    </Border>
  </Grid>
</Window>";

        public Window W;
        List<Game> games;
        GameWatcher watcher;
        Game cur;
        bool loading, running;
        DateTime runStart;
        DispatcherTimer runTimer, toastTimer;
        Action toastAction;
        readonly List<Opt> opts = new List<Opt>();
        readonly Dictionary<Game, GameVM> vms = new Dictionary<Game, GameVM>();

        // элементы
        ListBox Games; TextBox Search; TextBlock Count, TitleText, PathText, SourceText, SourceGlyph, RunText, NetMs, NetInfo, NetHints, NetBadgeText, ToastIcon, ToastText, HeroGlyph;
        Image HeroImg, LogoImg; Border HeroFallback, RunBadge, NetBadge, Toast, SourceChip; Ellipse Pulse;
        Button BtnPlay, BtnSteam, BtnAdd, BtnShortcut, BtnExe, BtnRemove, BtnKill, BtnNet, BtnMin, BtnMax, BtnClose, ToastBtn;
        UniformGrid Options; Border CoolerHost; StackPanel LogList; ScrollViewer LogScroll; Grid Root, GamePage, PerfHost;
        RadioButton NavGames, NavPerf, NavOverlay, NavMods, NavAnalyze;
        Grid OverlayHost, ModsHost, AnalyzeHost;
        AnalyzePage analyzePage;
        CustomizePage customPage;
        RadioButton NavCustom; Grid CustomHost;
        RadioButton NavTest, NavCanRun; Grid TestHost, CanRunHost; PcTestPage testPage; CanRunPage canRunPage;
        Grid SettingsHost; SettingsPage settingsPage;
        RadioButton NavTiles; Grid TilesHost; TilesPage tilesPage;
        ModsPage modsPage;
        PerfPage perf;
        OverlayPage overlayPage;

        T F<T>(string name) where T : class { return W.FindName(name) as T; }

        public MainWindow()
        {
            W = (Window)XamlReader.Parse(Theme.Fix(MainXaml));
            Root = F<Grid>("Root"); Games = F<ListBox>("Games"); Search = F<TextBox>("Search"); Count = F<TextBlock>("Count");
            TitleText = F<TextBlock>("TitleText"); PathText = F<TextBlock>("PathText"); SourceText = F<TextBlock>("SourceText"); SourceGlyph = F<TextBlock>("SourceGlyph");
            RunText = F<TextBlock>("RunText"); NetMs = F<TextBlock>("NetMs"); NetInfo = F<TextBlock>("NetInfo"); NetHints = F<TextBlock>("NetHints"); NetBadgeText = F<TextBlock>("NetBadgeText");
            ToastIcon = F<TextBlock>("ToastIcon"); ToastText = F<TextBlock>("ToastText"); HeroGlyph = F<TextBlock>("HeroGlyph");
            HeroImg = F<Image>("HeroImg"); LogoImg = F<Image>("LogoImg"); HeroFallback = F<Border>("HeroFallback"); RunBadge = F<Border>("RunBadge");
            NetBadge = F<Border>("NetBadge"); Toast = F<Border>("Toast"); SourceChip = F<Border>("SourceChip"); Pulse = F<Ellipse>("Pulse");
            BtnPlay = F<Button>("BtnPlay"); BtnSteam = F<Button>("BtnSteam"); BtnAdd = F<Button>("BtnAdd"); BtnShortcut = F<Button>("BtnShortcut");
            BtnExe = F<Button>("BtnExe"); BtnRemove = F<Button>("BtnRemove"); BtnKill = F<Button>("BtnKill"); BtnNet = F<Button>("BtnNet");
            BtnMin = F<Button>("BtnMin"); BtnMax = F<Button>("BtnMax"); BtnClose = F<Button>("BtnClose"); ToastBtn = F<Button>("ToastBtn");
            Options = F<UniformGrid>("Options"); CoolerHost = F<Border>("CoolerHost"); LogList = F<StackPanel>("LogList"); LogScroll = F<ScrollViewer>("LogScroll");

            BtnSteam.Content = IconText("", "Найти игры Steam");
            BtnAdd.Content = IconText("", "Добавить свою игру (.exe)");
            BtnShortcut.Content = IconText("", "Ярлык на рабочий стол");
            BtnKill.Content = IconText("", "Фоновые программы");
            SetPlayContent(false);

            // окно
            BtnMin.Click += (s, e) => W.WindowState = WindowState.Minimized;
            BtnMax.Click += (s, e) => W.WindowState = W.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            BtnClose.Click += (s, e) => W.Close();
            W.StateChanged += (s, e) =>
            {
                bool max = W.WindowState == WindowState.Maximized;
                Root.Margin = new Thickness(max ? 7 : 0);
                BtnMax.Content = max ? "" : "";
            };
            W.KeyDown += (s, e) => { if (e.Key == Key.Enter && !(Keyboard.FocusedElement is TextBox)) Play(); };

            // действия
            BtnPlay.Click += (s, e) => Play();
            BtnSteam.Click += (s, e) => FindSteam(true);
            BtnAdd.Click += (s, e) => AddExe();
            BtnShortcut.Click += (s, e) => MakeShortcut();
            BtnExe.Click += (s, e) => ChangeExe();
            BtnRemove.Click += (s, e) => RemoveGame();
            BtnKill.Click += (s, e) => EditKill();
            BtnNet.Click += (s, e) => NetTest();
            ToastBtn.Click += (s, e) => { var a = toastAction; HideToast(); if (a != null) a(); };
            Games.SelectionChanged += (s, e) => { var vm = Games.SelectedItem as GameVM; if (vm != null) ShowGame(vm.G); };
            Search.TextChanged += (s, e) => RefreshList(cur);

            BuildOptions();

            // вкладки «Игры» / «Производительность»
            GamePage = F<Grid>("GamePage"); PerfHost = F<Grid>("PerfHost");
            NavGames = F<RadioButton>("NavGames"); NavPerf = F<RadioButton>("NavPerf");
            NavOverlay = F<RadioButton>("NavOverlay"); OverlayHost = F<Grid>("OverlayHost");
            NavGames.Content = NavText("", "Игры");
            NavPerf.Content = NavText("", "Режимы");
            NavOverlay.Content = NavText("", "Оверлей");
            NavMods = F<RadioButton>("NavMods"); ModsHost = F<Grid>("ModsHost");
            NavMods.Content = NavText("", "Моды");
            NavAnalyze = F<RadioButton>("NavAnalyze"); AnalyzeHost = F<Grid>("AnalyzeHost");
            NavAnalyze.Content = NavText("", "Анализ ПК");
            NavGames.Checked += (s, e) => ShowPage(0);
            NavPerf.Checked += (s, e) => ShowPage(1);
            NavOverlay.Checked += (s, e) => ShowPage(2);
            NavMods.Checked += (s, e) => ShowPage(3);
            NavAnalyze.Checked += (s, e) => ShowPage(4);
            NavCustom = F<RadioButton>("NavCustom"); CustomHost = F<Grid>("CustomHost");
            NavCustom.Content = NavText("\uE771", "Кастомизация");
            NavCustom.Checked += (s, e) => ShowPage(5);
            NavTest = F<RadioButton>("NavTest"); TestHost = F<Grid>("TestHost");
            NavTest.Content = NavText("", "Тест ПК");
            NavTest.Checked += (s, e) => ShowPage(6);
            NavCanRun = F<RadioButton>("NavCanRun"); CanRunHost = F<Grid>("CanRunHost");
            NavCanRun.Content = NavText("", "Пойдёт игра");
            NavCanRun.Checked += (s, e) => ShowPage(7);
            NavTiles = F<RadioButton>("NavTiles"); TilesHost = F<Grid>("TilesHost");
            NavTiles.Content = NavText("", "Плитки Steam");
            NavTiles.Checked += (s, e) => ShowPage(9);
            SettingsHost = F<Grid>("SettingsHost");
            F<Button>("BtnSettings").Click += (s, e) => OpenSettings();
            try { var logo = Branding.LogoImage(); if (logo != null) { F<Image>("AppLogoImg").Source = logo; F<Border>("AppLogoBox").Visibility = Visibility.Collapsed; } } catch { }
            // остальные вкладки и окно оверлея собираются ПОСЛЕ показа окна — так Gula Fast открывается быстрее
            // (если на вкладку нажали раньше — она соберётся сразу, см. EnsurePage)
            W.ContentRendered += (s, e) =>
            {
                Prof.Mark("rendered");
                int[] order = { 1, 2, 3, 4, 5 };
                Action<int> next = null;
                next = i =>
                {
                    if (i >= order.Length) return;
                    EnsurePage(order[i]);
                    W.Dispatcher.BeginInvoke(new Action(() => next(i + 1)), DispatcherPriority.Background);
                };
                W.Dispatcher.BeginInvoke(new Action(() => next(0)), DispatcherPriority.Background);
            };
            // на «Модах» выбор игры слева переключает моды этой игры, на «Оверлее» — фон предпросмотра; на остальных — ведёт к игре
            Games.PreviewMouseLeftButtonDown += (s, e) => { if (NavGames.IsChecked != true && NavMods.IsChecked != true && NavOverlay.IsChecked != true) NavGames.IsChecked = true; };
            Games.SelectionChanged += (s, e) => { var vm = Games.SelectedItem as GameVM; if (vm != null && NavMods.IsChecked == true && modsPage != null) modsPage.SetGame(vm.G); if (vm != null && NavOverlay.IsChecked == true && overlayPage != null) overlayPage.SetGame(vm.G); };
            // если разрешение уже давали — подключаемся к службе молча, без запросов
            new Thread(() => Agent.TryQuiet()) { IsBackground = true }.Start();
            Boost.OverlayNeedsAgent = () => Overlay.S.Show != "off" && Overlay.S.NeedsAgent;
            Boost.GameStarted = pid => W.Dispatcher.BeginInvoke(new Action(() => Overlay.GameStarted(pid)));
            Boost.GameEnded = () => W.Dispatcher.BeginInvoke(new Action(Overlay.GameEnded));

            // мигающая точка «игра запущена»: анимация идёт только пока плашку видно
            // (бесконечная анимация на скрытом элементе всё равно заставляет WPF перерисовываться 60 раз в секунду)
            var pulse = new DoubleAnimation(1, 0.25, TimeSpan.FromSeconds(0.8)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
            RunBadge.IsVisibleChanged += (s, e) => Pulse.BeginAnimation(UIElement.OpacityProperty, RunBadge.IsVisible ? pulse : null);
            runTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            runTimer.Tick += (s, e) => UpdateRunText();

            games = Store.LoadGames();
            RefreshList(null);
            // Steam сканируем сами только при самом первом запуске (файла со списком ещё нет вообще)
            if (!Store.GamesFileExists) W.Loaded += (s, e) => FindSteam(false);
            WatchGamesFile();
            Log("Gula Fast готов. Выберите игру и нажмите «Играть».");
            Boost.RecoverInterrupted(Log);
            watcher = new GameWatcher(() => games == null ? new List<Game>() : games.ToList(), () => running || Boost.SessionActive, AutoAttach);
            watcher.Start();

            // закрытие окна посреди игры: сначала вернуть настройки (раньше они так и оставались изменёнными)
            W.Closing += (s, e) =>
            {
                if (!running || playThread == null) return;
                var ans = MessageBox.Show(W, "Игра ещё идёт.\n\nЕсли закрыть Gula Fast, оптимизация выключится и настройки вернутся как были. Сама игра продолжит работать.\n\nЗакрыть Gula Fast?",
                    "Gula Fast", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (ans != MessageBoxResult.Yes) { e.Cancel = true; return; }
                W.Cursor = Cursors.Wait; closing = true;
                Boost.RequestStop();
                playThread.Join(TimeSpan.FromSeconds(20));
            };
        }

        Thread playThread;
        bool closing;

        // ---------- сохранение списка игр ----------
        /// Сохранить и подтянуть игры, добавленные в других окнах/процессах (ничего не теряется).
        void Persist()
        {
            var merged = Store.SaveGames(games);
            bool added = false;
            foreach (var g in merged)
                if (!games.Any(x => Store.Key(x) == Store.Key(g))) { games.Add(g); added = true; }
            if (added) RefreshList(cur);
        }

        FileSystemWatcher gamesWatcher;
        DispatcherTimer gamesReload;

        /// Если список игр изменил другой процесс Gula Fast — подхватываем новые игры, ничего не удаляя.
        void WatchGamesFile()
        {
            try
            {
                Directory.CreateDirectory(Store.Dir);
                gamesReload = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
                gamesReload.Tick += (s, e) =>
                {
                    gamesReload.Stop();
                    bool added = false;
                    foreach (var g in Store.LoadGames())
                        if (!games.Any(x => Store.Key(x) == Store.Key(g))) { games.Add(g); added = true; }
                    if (added) RefreshList(cur);
                };
                gamesWatcher = new FileSystemWatcher(Store.Dir, "games.cfg") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
                FileSystemEventHandler h = (s, e) => W.Dispatcher.BeginInvoke(new Action(() => { gamesReload.Stop(); gamesReload.Start(); }));
                gamesWatcher.Changed += h; gamesWatcher.Created += h;
                gamesWatcher.Renamed += (s, e) => h(s, null);
                gamesWatcher.EnableRaisingEvents = true;
            }
            catch { }
        }

        /// Собрать вкладку, если её ещё нет (1 Режимы, 2 Оверлей, 3 Моды, 4 Анализ).
        void EnsurePage(int page)
        {
            Action<string, string, bool> t = (g, x, err) => ShowToast(g, x, null, null, err);
            switch (page)
            {
                case 1:
                    if (perf != null) return;
                    perf = new PerfPage(W, t, Log); PerfHost.Children.Add(perf.Root); Prof.Mark("perf");
                    break;
                case 2:
                    if (overlayPage != null) return;
                    Overlay.Init();
                    overlayPage = new OverlayPage(W, t); OverlayHost.Children.Add(overlayPage.Root); Prof.Mark("overlayPage");
                    break;
                case 3:
                    if (modsPage != null) return;
                    modsPage = new ModsPage(W, t, Log); modsPage.OnSelectGame = g => RefreshList(g); ModsHost.Children.Add(modsPage.Root); Prof.Mark("mods");
                    break;
                case 4:
                    if (analyzePage != null) return;
                    analyzePage = new AnalyzePage(W, t, Log, () => NavPerf.IsChecked = true); AnalyzeHost.Children.Add(analyzePage.Root); Prof.Mark("analyze");
                    break;
                case 5:
                    if (customPage != null) return;
                    customPage = new CustomizePage(W, t, Log); CustomHost.Children.Add(customPage.Root); Prof.Mark("customize");
                    break;
                case 6:
                    if (testPage != null) return;
                    testPage = new PcTestPage(W, t, Log); TestHost.Children.Add(testPage.Root);
                    break;
                case 8:
                    if (settingsPage != null) return;
                    settingsPage = new SettingsPage(W, t); SettingsHost.Children.Add(settingsPage.Root);
                    break;
                case 9:
                    if (tilesPage != null) return;
                    tilesPage = new TilesPage(W, t); TilesHost.Children.Add(tilesPage.Root);
                    break;
                case 7:
                    if (canRunPage != null) return;
                    canRunPage = new CanRunPage(W, t); CanRunHost.Children.Add(canRunPage.Root);
                    break;
            }
        }

        void ShowPage(int page)
        {
            var pages = new UIElement[] { GamePage, PerfHost, OverlayHost, ModsHost, AnalyzeHost, CustomHost, TestHost, CanRunHost, SettingsHost, TilesHost };
            EnsurePage(page);
            if (page == 3) modsPage.SetGame(cur);
            if (page == 2) overlayPage.SetGame(cur);
            if (page == 4) analyzePage.Shown();
            if (page == 5) customPage.Shown();
            if (page == 6) testPage.Shown();
            if (page == 7) canRunPage.Shown();
            if (page == 9) tilesPage.Shown();
            for (int i = 0; i < pages.Length; i++) pages[i].Visibility = i == page ? Visibility.Visible : Visibility.Collapsed;
            pages[page].BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
            if (page == 1) W.Dispatcher.BeginInvoke(new Action(perf.Poll), DispatcherPriority.Loaded);
        }

        static FrameworkElement NavText(string glyph, string text)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = glyph, FontFamily = (FontFamily)Application.Current.Resources["Icons"], FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, FontSize = 12.5 });
            return sp;
        }

        public void OpenOverlay(bool scrollEnd = false)
        {
            NavOverlay.IsChecked = true;
            if (scrollEnd) W.Dispatcher.BeginInvoke(new Action(() => { var sv = FindScroll(overlayPage.Root); if (sv != null) sv.ScrollToEnd(); }), DispatcherPriority.ContextIdle);
        }
        public void OpenMods() { NavMods.IsChecked = true; }
        public void OpenAnalyze() { NavAnalyze.IsChecked = true; }
        public void OpenTiles() { NavTiles.IsChecked = true; }
        /// Настройки — не вкладка меню: снимаем выделение со всех вкладок (иначе повторный щелчок по ней не сработает).
        public void OpenSettings()
        {
            foreach (var rb in new[] { NavGames, NavPerf, NavOverlay, NavMods, NavAnalyze, NavCustom, NavTest, NavCanRun, NavTiles }) rb.IsChecked = false;
            ShowPage(8);
        }
        public void OpenTest(bool scrollEnd = false)
        {
            NavTest.IsChecked = true;
            if (scrollEnd) W.Dispatcher.BeginInvoke(new Action(() => { var sv = FindScroll(testPage.Root); if (sv != null) sv.ScrollToEnd(); }), DispatcherPriority.ContextIdle);
        }
        public void OpenCanRun(string search = null) { NavCanRun.IsChecked = true; if (search != null) canRunPage.CheckAny(search); }
        public void OpenCustom(bool scrollEnd = false)
        {
            NavCustom.IsChecked = true;
            if (scrollEnd) W.Dispatcher.BeginInvoke(new Action(() => { var sv = FindScroll(customPage.Root); if (sv != null) sv.ScrollToEnd(); }), DispatcherPriority.ContextIdle);
        }
        static ScrollViewer FindScroll(DependencyObject d)
        {
            if (d is ScrollViewer) return (ScrollViewer)d;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) { var r = FindScroll(VisualTreeHelper.GetChild(d, i)); if (r != null) return r; }
            return null;
        }
        public void DemoModDetail() { EnsurePage(3); modsPage.DemoDetail(); }
        public void SelectGame(string name) { SelectByName(name); }

        public void OpenPerf(bool scrollEnd = false)
        {
            NavPerf.IsChecked = true;
            EnsurePage(1);
            if (scrollEnd) W.Dispatcher.BeginInvoke(new Action(perf.ScrollToEnd), DispatcherPriority.ContextIdle);
        }

        // ---------- элементы интерфейса ----------
        static FrameworkElement IconText(string glyph, string text)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = glyph, FontFamily = (FontFamily)Application.Current.Resources["Icons"], FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
            sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            return sp;
        }

        void SetPlayContent(bool isRunning)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = isRunning ? "" : "", FontFamily = (FontFamily)Application.Current.Resources["Icons"], FontSize = 22, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) });
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(new TextBlock { Text = isRunning ? "ИГРА ИДЁТ" : "ИГРАТЬ", FontFamily = (FontFamily)Application.Current.Resources["Display"], FontSize = 20, FontWeight = FontWeights.Black });
            t.Children.Add(new TextBlock { Text = isRunning ? "оптимизация активна" : "с оптимизацией ПК", FontSize = 12, Opacity = 0.75 });
            sp.Children.Add(t);
            BtnPlay.Content = sp;
        }

        void BuildOptions()
        {
            opts.Add(new Opt { Glyph = "", Title = "Закрыть фоновые программы", Desc = "Overwolf, OneDrive, виджеты и др.", Get = g => g.KillBg, Set = (g, v) => g.KillBg = v });
            opts.Add(new Opt { Glyph = "", Title = "Приоритет процессора", Desc = "Игра получает CPU первой", Get = g => g.HighPrio, Set = (g, v) => g.HighPrio = v });
            opts.Add(new Opt { Glyph = "", Title = "Очистить DNS-кэш", Desc = "Свежие адреса игровых серверов", Get = g => g.FlushDns, Set = (g, v) => g.FlushDns = v });
            opts.Add(new Opt { Glyph = "", Title = "Закрыть браузеры", Desc = "Opera, Chrome, Edge, Firefox, Яндекс", Get = g => g.KillBrowser, Set = (g, v) => g.KillBrowser = v });
            opts.Add(new Opt { Glyph = "", Title = "Честный полный экран", Desc = "Откл. оптимизацию Windows", Get = g => g.NoFso, Set = (g, v) => g.NoFso = v });
            opts.Add(new Opt { Glyph = "\uE7ED", Title = "Без уведомлений", Desc = "Всплывашки Windows не мешают игре", Get = g => g.Quiet, Set = (g, v) => g.Quiet = v });

            opts.Add(new Opt { Glyph = "", Title = "Игра на быстрых ядрах", Desc = "Гибридные Intel: только P-ядра", Get = g => g.Cores, Set = (g, v) => g.Cores = v });
            opts.Add(new Opt { Glyph = "", Title = "Экономный фон", Desc = "Остальные программы не мешают игре", Get = g => g.Eco, Set = (g, v) => g.Eco = v });
            opts.Add(new Opt { Glyph = "", Title = "Таймер Windows 0,5 мс", Desc = "Ровнее кадры (см. Настройки)", Get = g => g.Timer, Set = (g, v) => g.Timer = v });
            opts.Add(new Opt { Glyph = "", Title = "Очистка ОЗУ перед игрой", Desc = "Освободить неиспользуемую память", Get = g => g.Ram, Set = (g, v) => g.Ram = v });

            opts.Insert(0, new Opt { Wide = true, Glyph = "\uEC4A", Title = "Игровой режим на время игры", Desc = "Процессор, видеокарта и вентиляторы на максимум по настройкам режима «Игра» (вкладка «Режимы»). После игры вернётся ваш режим.", Get = g => g.Power, Set = (g, v) => g.Power = v });

            foreach (var o in opts)
            {
                var xaml = o.Wide
                  ? "<Border " + Theme.NS + " Style='{StaticResource OptCard}' Padding='16,14'><Grid>" +
                    "<Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
                    "<Border x:Name='Ic' Width='44' Height='44' CornerRadius='12' Background='{StaticResource Surface2}' VerticalAlignment='Center'>" +
                    "<TextBlock x:Name='G' FontFamily='{StaticResource Icons}' FontSize='20' Foreground='{StaticResource Muted}' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>" +
                    "<StackPanel Grid.Column='1' Margin='16,0,16,0' VerticalAlignment='Center'>" +
                    "<StackPanel Orientation='Horizontal'><TextBlock x:Name='T' FontWeight='SemiBold' FontSize='14.5'/>" +
                    "<Border Background='{StaticResource AccentSoft}' CornerRadius='5' Padding='6,1' Margin='10,0,0,0' VerticalAlignment='Center'><TextBlock Text='ВСЁ НА МАКСИМУМ' FontSize='10.5' FontWeight='Bold' Foreground='{StaticResource Accent}'/></Border></StackPanel>" +
                    "<TextBlock x:Name='D' Foreground='{StaticResource Muted}' FontSize='12' Margin='0,3,0,0' TextWrapping='Wrap'/></StackPanel>" +
                    "<CheckBox x:Name='Sw' Grid.Column='2' Style='{StaticResource Switch}' VerticalAlignment='Center' IsHitTestVisible='False'/>" +
                    "</Grid></Border>"
                  : "<Border " + Theme.NS + " Style='{StaticResource OptCard}'><Grid>" +
                    "<Grid.RowDefinitions><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/></Grid.RowDefinitions>" +
                    "<Border x:Name='Ic' Width='38' Height='38' CornerRadius='11' Background='{StaticResource Surface2}' HorizontalAlignment='Left'>" +
                    "<TextBlock x:Name='G' FontFamily='{StaticResource Icons}' FontSize='17' Foreground='{StaticResource Muted}' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>" +
                    "<CheckBox x:Name='Sw' Style='{StaticResource Switch}' HorizontalAlignment='Right' VerticalAlignment='Top' IsHitTestVisible='False'/>" +
                    "<TextBlock x:Name='T' Grid.Row='1' FontWeight='SemiBold' FontSize='13.5' Margin='0,12,0,0' TextTrimming='CharacterEllipsis'/>" +
                    "<TextBlock x:Name='D' Grid.Row='2' Foreground='{StaticResource Muted}' FontSize='12' Margin='0,3,0,0' TextTrimming='CharacterEllipsis'/>" +
                    "</Grid></Border>";
                var card = (Border)XamlReader.Parse(xaml);
                o.Card = card; o.IconBox = (Border)card.FindName("Ic"); o.Sw = (CheckBox)card.FindName("Sw");
                ((TextBlock)card.FindName("G")).Text = o.Glyph;
                ((TextBlock)card.FindName("T")).Text = o.Title;
                ((TextBlock)card.FindName("D")).Text = o.Desc;
                var oo = o;
                card.MouseLeftButtonUp += (s, e) =>
                {
                    if (cur == null || running) return;
                    oo.Sw.IsChecked = oo.Sw.IsChecked != true;
                };
                o.Sw.Checked += (s, e) => OptChanged(oo);
                o.Sw.Unchecked += (s, e) => OptChanged(oo);
                if (o.Wide) CoolerHost.Child = card; else Options.Children.Add(card);
            }
        }

        void OptChanged(Opt o)
        {
            bool on = o.Sw.IsChecked == true;
            var accent = (Brush)Application.Current.Resources["Accent"];
            o.Card.BorderBrush = on ? new SolidColorBrush(Theme.AccentA(0x70)) : (Brush)Application.Current.Resources["Stroke"];
            o.IconBox.Background = on ? (Brush)Application.Current.Resources["AccentSoft"] : (Brush)Application.Current.Resources["Surface2"];
            ((TextBlock)o.Card.FindName("G")).Foreground = on ? accent : (Brush)Application.Current.Resources["Muted"];
            if (loading || cur == null) return;
            o.Set(cur, on);
            Persist();
            if (o.Wide && on) ShowToast("\uEC4A", "При запуске игры Windows один раз попросит подтверждение — для управления железом");
        }

        // ---------- список игр ----------
        GameVM VM(Game g)
        {
            GameVM vm;
            if (vms.TryGetValue(g, out vm)) return vm;
            vm = new GameVM { Name = g.Name, G = g, Sub = string.IsNullOrEmpty(g.AppId) ? "Своя игра" : "Steam" };
            vms[g] = vm;
            // обложки читаются с диска в фоне — список появляется сразу, картинки подгружаются следом
            var v = vm; string appId = g.AppId, exe = g.Exe;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                ImageSource th = null, ic = null;
                var header = Steam.Art(appId, "header.jpg", "library_header.jpg", "capsule_231x87.jpg");
                if (header != null) th = LoadImage(header, 180);
                if (th == null) ic = ExeIcon(exe);
                if (th != null || ic != null)
                    W.Dispatcher.BeginInvoke(new Action(() => { if (th != null) v.Thumb = th; else v.Icon = ic; }), DispatcherPriority.Background);
            });
            return vm;
        }

        void RefreshList(Game select)
        {
            var q = (Search.Text ?? "").Trim();
            var shown = games.Where(g => q.Length == 0 || g.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).OrderBy(g => g.Name).ToList();
            Games.Items.Clear();
            foreach (var g in shown) Games.Items.Add(VM(g));
            Count.Text = games.Count.ToString();
            var target = select != null && shown.Contains(select) ? VM(select) : (Games.Items.Count > 0 ? (GameVM)Games.Items[0] : null);
            if (target != null) { Games.SelectedItem = target; Games.ScrollIntoView(target); }
            else if (q.Length == 0) ShowGame(null);
        }

        void ShowGame(Game g)
        {
            cur = g; loading = true;
            bool has = g != null;
            TitleText.Text = has ? g.Name : "Добавьте игру";
            PathText.Text = has ? g.Exe : "Нажмите «Найти игры Steam» или добавьте .exe вручную";
            SourceChip.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
            if (has)
            {
                bool steam = !string.IsNullOrEmpty(g.AppId);
                SourceText.Text = steam ? "STEAM" : "СВОЯ ИГРА";
                SourceGlyph.Text = steam ? "" : "";
            }

            // баннер и логотип: из памяти сразу, иначе — читаем в фоне (крупные картинки не тормозят переключение игр)
            int token = ++artToken;
            Art cached = null;
            if (has && !string.IsNullOrEmpty(g.AppId) && !artCache.TryGetValue(g.AppId, out cached))
            {
                string appId = g.AppId;
                ShowArt(null, null, false);
                TitleText.Visibility = Visibility.Hidden;   // пока грузится логотип — без мигания названия
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    var a = new Art();
                    var h = Steam.Art(appId, "library_hero.jpg"); if (h != null) a.Hero = LoadImage(h, 1800);
                    var l = Steam.Art(appId, "logo.png"); if (l != null) a.Logo = LoadImage(l, 800);
                    W.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        artCache[appId] = a;
                        if (token == artToken) ShowArt(a.Hero, a.Logo, true);
                    }));
                });
            }
            else if (has && !string.IsNullOrEmpty(g.AppId)) ShowArt(cached.Hero, cached.Logo, true);
            else ShowArt(null, null, false);

            foreach (var o in opts) { o.Sw.IsChecked = has && o.Get(g); OptChanged(o); }
            Options.IsEnabled = CoolerHost.IsEnabled = has && !running;
            Options.Opacity = CoolerHost.Opacity = has ? 1 : 0.5;
            BtnPlay.IsEnabled = has && !running;
            BtnShortcut.IsEnabled = BtnExe.IsEnabled = BtnRemove.IsEnabled = has;
            loading = false;
        }

        class Art { public ImageSource Hero, Logo; }
        readonly Dictionary<string, Art> artCache = new Dictionary<string, Art>();
        int artToken;

        void ShowArt(ImageSource hero, ImageSource logo, bool animate)
        {
            HeroImg.Source = hero;
            HeroFallback.Visibility = hero == null ? Visibility.Visible : Visibility.Collapsed;
            LogoImg.Source = logo;
            LogoImg.Visibility = logo != null ? Visibility.Visible : Visibility.Collapsed;
            TitleText.Visibility = logo != null ? Visibility.Collapsed : Visibility.Visible;
            if (!animate) return;
            if (hero != null) HeroImg.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(350)));
            if (logo != null)
            {
                var tt = new TranslateTransform(); LogoImg.RenderTransform = tt;
                tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(350)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
                LogoImg.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(350)));
            }
        }

        static ImageSource LoadImage(string path, int width)
        {
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.UriSource = new Uri(path);
                if (width > 0) bi.DecodePixelWidth = width;
                bi.EndInit(); bi.Freeze();
                return bi;
            }
            catch { return null; }
        }

        static ImageSource ExeIcon(string exe)
        {
            try
            {
                if (!File.Exists(exe)) return null;
                using (var ic = System.Drawing.Icon.ExtractAssociatedIcon(exe))
                {
                    var s = Imaging.CreateBitmapSourceFromHIcon(ic.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    s.Freeze(); return s;
                }
            }
            catch { return null; }
        }

        // ---------- журнал и уведомления ----------
        public void Log(string s)
        {
            if (!W.Dispatcher.CheckAccess()) { W.Dispatcher.BeginInvoke(new Action<string>(Log), s); return; }
            var res = Application.Current.Resources;
            string glyph = "", text = s; Brush br = (Brush)res["Muted"]; bool sub = false, head = false;
            if (s.StartsWith("===")) { head = true; text = s.Trim('=', ' '); glyph = ""; br = (Brush)res["Accent"]; }
            else if (s.StartsWith("  ")) { sub = true; text = s.Trim(); glyph = ""; }
            else if (s.Length > 0 && "✔✖▶↺■…".IndexOf(s[0]) >= 0)
            {
                text = s.Substring(1).Trim();
                switch (s[0])
                {
                    case '✔': glyph = ""; br = (Brush)res["Accent"]; break;
                    case '✖': glyph = ""; br = (Brush)res["Danger"]; break;
                    case '▶': glyph = ""; br = (Brush)res["Accent"]; break;
                    case '↺': glyph = ""; br = (Brush)res["Muted"]; break;
                    case '■': glyph = ""; br = (Brush)res["Warn"]; break;
                    case '…': glyph = ""; br = (Brush)res["Muted"]; break;
                }
            }
            var row = new Grid { Margin = new Thickness(sub ? 18 : 0, head ? 8 : 0, 0, 5) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.Children.Add(new TextBlock { Text = glyph, FontFamily = (FontFamily)res["Icons"], FontSize = sub ? 9 : 12, Foreground = br, VerticalAlignment = VerticalAlignment.Center });
            var time = new TextBlock { Text = DateTime.Now.ToString("HH:mm"), Foreground = (Brush)res["Muted"], FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.7 };
            Grid.SetColumn(time, 1); row.Children.Add(time);
            var tb = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = sub ? 12 : 12.5, FontWeight = head ? FontWeights.SemiBold : FontWeights.Normal, Foreground = sub ? (Brush)res["Muted"] : (Brush)res["Text"] };
            Grid.SetColumn(tb, 2); row.Children.Add(tb);
            LogList.Children.Add(row);
            while (LogList.Children.Count > 300) LogList.Children.RemoveAt(0);
            row.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(250)));
            LogScroll.ScrollToEnd();
        }

        void ShowToast(string glyph, string text, string action = null, Action onAction = null, bool error = false)
        {
            ToastIcon.Text = glyph;
            ToastIcon.Foreground = (Brush)Application.Current.Resources[error ? "Danger" : "Accent"];
            ToastText.Text = text;
            toastAction = onAction;
            ToastBtn.Visibility = action != null ? Visibility.Visible : Visibility.Collapsed;
            ToastBtn.Content = action;
            Toast.Visibility = Visibility.Visible;
            var tt = new TranslateTransform(); Toast.RenderTransform = tt;
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(16, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            Toast.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(220)));
            if (toastTimer != null) toastTimer.Stop();
            toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(action != null ? 6 : 3.5) };
            toastTimer.Tick += (s, e) => HideToast();
            toastTimer.Start();
        }

        void HideToast()
        {
            if (toastTimer != null) toastTimer.Stop();
            toastAction = null;
            var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(200));
            a.Completed += (s, e) => { if (Toast.Opacity == 0) Toast.Visibility = Visibility.Collapsed; };
            Toast.BeginAnimation(UIElement.OpacityProperty, a);
        }

        // ---------- действия ----------
        void FindSteam(bool manual)
        {
            W.Cursor = Cursors.Wait;
            var found = Steam.FindGames();
            int added = 0;
            foreach (var f in found)
                if (!games.Any(x => x.AppId == f.AppId || string.Equals(x.Exe, f.Exe, StringComparison.OrdinalIgnoreCase)))
                { games.Add(f); added++; }
            Persist();
            W.Cursor = null;
            Log("Steam: найдено игр " + found.Count + ", добавлено новых " + added);
            RefreshList(cur);
            if (manual || added > 0)
                ShowToast("", added > 0 ? "Добавлено игр из Steam: " + added : "Новых игр в Steam не найдено");
        }

        void AddExe()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = "Игра (*.exe)|*.exe", Title = "Выберите .exe игры" };
            if (d.ShowDialog(W) != true) return;
            var g = new Game { Name = Path.GetFileNameWithoutExtension(d.FileName), Exe = d.FileName };
            try
            {
                var fv = System.Diagnostics.FileVersionInfo.GetVersionInfo(d.FileName);
                if (!string.IsNullOrWhiteSpace(fv.ProductName)) g.Name = fv.ProductName.Trim();
            }
            catch { }
            games.Add(g); Store.Unremove(g); Persist();
            Search.Text = "";
            RefreshList(g);
            ShowToast("", "Добавлена игра: " + g.Name);
        }

        void ChangeExe()
        {
            var g = cur; if (g == null) return;
            var d = new Microsoft.Win32.OpenFileDialog { Filter = "Игра (*.exe)|*.exe", Title = "Основной .exe игры — его процесс получит ускорение" };
            try { d.InitialDirectory = Path.GetDirectoryName(g.Exe); } catch { }
            if (d.ShowDialog(W) != true) return;
            Store.MarkRemoved(g); g.Exe = d.FileName; Store.Unremove(g); vms.Remove(g); Persist();
            RefreshList(g);
            ShowToast("", "Новый .exe: " + Path.GetFileName(g.Exe));
        }

        void RemoveGame()
        {
            var g = cur; if (g == null || running) return;
            int idx = games.IndexOf(g);
            games.Remove(g); Store.MarkRemoved(g); Persist();
            RefreshList(null);
            ShowToast("", "«" + g.Name + "» убрана из списка", "Вернуть", () =>
            {
                games.Insert(Math.Min(idx, games.Count), g); Store.Unremove(g); Persist(); RefreshList(g);
            });
        }

        void MakeShortcut()
        {
            var g = cur; if (g == null) return;
            try { Shortcut.Create(g); ShowToast("", "Ярлык «" + g.Name + "» на рабочем столе"); }
            catch (Exception ex) { ShowToast("", "Не удалось создать ярлык: " + ex.Message, null, null, true); }
        }

        void EditKill()
        {
            var dlg = new KillDialog(W);
            if (dlg.Show()) ShowToast("", "Список фоновых программ сохранён");
        }

        void NetTest()
        {
            BtnNet.IsEnabled = false; BtnNet.Content = "Измеряю…";
            NetMs.Text = "…"; NetBadge.Visibility = Visibility.Collapsed; NetHints.Text = "";
            NetInfo.Text = "Отправляю 10 запросов к серверам Cloudflare и Google…";
            new Thread(() =>
            {
                // оба сервера проверяются одновременно — результат вдвое быстрее
                NetResult a = null, b = null;
                var tb = new Thread(() => b = Boost.Http("http://www.gstatic.com/generate_204", 10)) { IsBackground = true };
                tb.Start();
                a = Boost.Http("http://cp.cloudflare.com/generate_204", 10);
                tb.Join();
                bool wifi = Boost.WifiActive(), vpn = Boost.VpnActive();
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    var best = (a.Ok && (!b.Ok || a.Median <= b.Median)) ? a : b;
                    var res = Application.Current.Resources;
                    NetMs.Text = best.Ok ? best.Median.ToString("0") : "—";
                    var color = new[] { "Danger", "Danger", "Warn", "Accent" }[best.Grade];
                    var brush = (SolidColorBrush)res[color];
                    NetMs.Foreground = brush;
                    NetBadge.Visibility = Visibility.Visible;
                    NetBadge.Background = new SolidColorBrush(Color.FromArgb(0x26, brush.Color.R, brush.Color.G, brush.Color.B));
                    NetBadgeText.Foreground = brush;
                    NetBadgeText.Text = best.Verdict.ToUpper();
                    NetInfo.Text = best.Ok ? string.Format("Разброс {0:0} мс · ошибок {1} из {2}. Для шутеров хорошо до 60 мс.", best.Spread, best.Fail, best.Count) : "Серверы не ответили — проверьте подключение.";
                    var hints = new List<string>();
                    if (vpn) hints.Add("Включён VPN — выключите его на время игры, он добавляет задержку.");
                    if (wifi) hints.Add("Вы по Wi-Fi — кабель даст стабильнее пинг.");
                    NetHints.Text = string.Join("\n", hints);
                    Log((best.Grade >= 2 ? "✔ " : "✖ ") + "Интернет: " + NetMs.Text + " мс — " + best.Verdict + (vpn ? " (через VPN)" : ""));
                    BtnNet.IsEnabled = true; BtnNet.Content = "Ещё раз";
                }));
            }) { IsBackground = true }.Start();
        }

        void Play() { PlayGame(cur, true); }

        /// Автоопределение: игру запустили без Gula Fast (ярлык, Steam, лаунчер) — включаем оптимизацию.
        void AutoAttach(Game found)
        {
            W.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (running || closing || Boost.SessionActive) return;
                var g = games.FirstOrDefault(x => Store.Key(x) == Store.Key(found)) ?? found;
                SelectByName(g.Name);
                ShowToast("", "Обнаружена игра «" + g.Name + "» — включаю оптимизацию");
                PlayGame(g, false);
            }));
        }

        void PlayGame(Game g, bool launch)
        {
            if (g == null || running) return;
            running = true; runStart = DateTime.Now;
            BtnPlay.IsEnabled = false; SetPlayContent(true);
            Options.IsEnabled = CoolerHost.IsEnabled = false; BtnRemove.IsEnabled = false;
            RunBadge.Visibility = Visibility.Visible; UpdateRunText(); runTimer.Start();
            string kill = Store.LoadKill();
            playThread = new Thread(() =>
            {
                Boost.Play(g, kill, Log, launch);
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    running = false; runTimer.Stop();
                    RunBadge.Visibility = Visibility.Collapsed;
                    SetPlayContent(false); ShowGame(cur);
                    if (W.WindowState == WindowState.Minimized) W.WindowState = WindowState.Normal;
                    W.Activate();
                    playThread = null;
                    if (closing) return;
                    ShowToast("", "Сессия завершена — все настройки возвращены");
                }));
            }) { IsBackground = true };
            playThread.Start();
            if (launch) W.WindowState = WindowState.Minimized;
        }

        void UpdateRunText()
        {
            var d = DateTime.Now - runStart;
            RunText.Text = "ИГРА ЗАПУЩЕНА · " + string.Format("{0:00}:{1:00}:{2:00}", (int)d.TotalHours, d.Minutes, d.Seconds);
        }

        // для автоматической проверки интерфейса
        public void SelectByName(string name)
        {
            var g = games.FirstOrDefault(x => x.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
            if (g != null) RefreshList(g);
        }
        public void FakeRunning()
        {
            running = true; runStart = DateTime.Now.AddMinutes(-23).AddSeconds(-17);
            BtnPlay.IsEnabled = false; SetPlayContent(true); Options.IsEnabled = false;
            RunBadge.Visibility = Visibility.Visible; UpdateRunText();
            Log("=== " + (cur != null ? cur.Name : "") + " ===");
            Log("✔ Питание: «Максимальная производительность»");
            Log("  закрыто: Overwolf (1 проц., 210 МБ)");
            Log("✔ Игра запущена — удачной катки!");
        }
        public void FakeToast() { ShowToast("", "Сессия завершена — все настройки возвращены"); }
    }

    /// Диалог «Фоновые программы»
    class KillDialog
    {
        const string Xaml = @"
<Window " + Theme.NS + @" xmlns:shell='clr-namespace:System.Windows.Shell;assembly=PresentationFramework'
  Width='560' Height='600' WindowStartupLocation='CenterOwner' WindowStyle='None' ResizeMode='NoResize' ShowInTaskbar='False'
  Background='{StaticResource Surface}' Foreground='{StaticResource Text}' FontFamily='{StaticResource UI}' FontSize='13'>
  <shell:WindowChrome.WindowChrome><shell:WindowChrome CaptionHeight='48' GlassFrameThickness='0' ResizeBorderThickness='0'/></shell:WindowChrome.WindowChrome>
  <Border BorderBrush='{StaticResource Stroke2}' BorderThickness='1'>
    <DockPanel Margin='24,18,24,20'>
      <StackPanel DockPanel.Dock='Top' Orientation='Horizontal' Margin='0,0,0,6'>
        <TextBlock Text='&#xE713;' FontFamily='{StaticResource Icons}' Foreground='{StaticResource Accent}' FontSize='18' VerticalAlignment='Center'/>
        <TextBlock Text='Фоновые программы' FontFamily='{StaticResource Display}' FontSize='20' FontWeight='SemiBold' Margin='12,0,0,0'/>
      </StackPanel>
      <TextBlock DockPanel.Dock='Top' Foreground='{StaticResource Muted}' TextWrapping='Wrap' Margin='0,0,0,14'
        Text='Эти процессы закрываются перед игрой. Пишите имена через запятую, как в Диспетчере задач. Steam и сама игра не закрываются никогда.'/>
      <StackPanel DockPanel.Dock='Bottom' Orientation='Horizontal' HorizontalAlignment='Right' Margin='0,16,0,0'>
        <Button x:Name='Reset' Style='{StaticResource Btn}' Content='По умолчанию' Margin='0,0,auto,0'/>
        <Button x:Name='Cancel' Style='{StaticResource Btn}' Content='Отмена' Margin='10,0,0,0'/>
        <Button x:Name='Ok' Style='{StaticResource AccentSmallBtn}' Height='40' Padding='20,0' Content='Сохранить' Margin='10,0,0,0'/>
      </StackPanel>
      <StackPanel DockPanel.Dock='Bottom' Margin='0,12,0,0'>
        <TextBlock Text='Не трогать никогда' FontWeight='SemiBold'/>
        <TextBlock Foreground='{StaticResource Muted}' FontSize='12' Margin='0,2,0,6' TextWrapping='Wrap'
          Text='Эти программы не закрываются, не очищаются и не переводятся в экономный режим — даже если есть в списке выше (Discord, OBS и т.п.).'/>
        <TextBox x:Name='Prot' Style='{StaticResource Box}' Height='62' AcceptsReturn='True' TextWrapping='Wrap' VerticalScrollBarVisibility='Auto' FontFamily='Consolas' VerticalContentAlignment='Top'/>
        <DockPanel Margin='0,10,0,0'>
          <Button x:Name='Preview' DockPanel.Dock='Left' Style='{StaticResource Btn}' Content='Что закроется сейчас'/>
          <TextBlock x:Name='PrevText' Foreground='{StaticResource Muted}' FontSize='12' Margin='12,0,0,0' TextWrapping='Wrap' VerticalAlignment='Center'/>
        </DockPanel>
      </StackPanel>
      <TextBox x:Name='Box' Style='{StaticResource Box}' AcceptsReturn='True' TextWrapping='Wrap' VerticalScrollBarVisibility='Auto' FontFamily='Consolas' VerticalContentAlignment='Top'/>
    </DockPanel>
  </Border>
</Window>";
        Window w;
        public KillDialog(Window owner)
        {
            w = (Window)XamlReader.Parse(Xaml.Replace("Margin='0,0,auto,0'", ""));
            w.Owner = owner;
            var box = (TextBox)w.FindName("Box");
            box.Text = Store.LoadKill();
            var prot = (TextBox)w.FindName("Prot"); prot.Text = Tune.LoadProtect();
            var prev = (TextBlock)w.FindName("PrevText");
            ((Button)w.FindName("Preview")).Click += (s, e) =>
            {
                var protect = new System.Collections.Generic.HashSet<string>(Store.SplitNames(prot.Text), StringComparer.OrdinalIgnoreCase);
                var found = new System.Collections.Generic.List<string>(); var guarded = new System.Collections.Generic.List<string>(); long mem = 0;
                foreach (var n in Store.SplitNames(box.Text))
                {
                    if (string.Equals(n, "steam", StringComparison.OrdinalIgnoreCase)) continue;
                    var ps = System.Diagnostics.Process.GetProcessesByName(n);
                    if (ps.Length == 0) continue;
                    long m = 0; foreach (var p in ps) { try { m += p.WorkingSet64; } catch { } p.Dispose(); }
                    if (protect.Contains(n)) { guarded.Add(n); continue; }
                    found.Add(n + " (" + m / 1048576 + " МБ)"); mem += m;
                }
                prev.Text = (found.Count == 0 ? "Из списка сейчас ничего не запущено." : "Закроется: " + string.Join(", ", found) + " — всего ~" + mem / 1048576 + " МБ.")
                            + (guarded.Count > 0 ? " Защищено: " + string.Join(", ", guarded) + "." : "");
            };
            ((Button)w.FindName("Reset")).Click += (s, e) => { box.Text = Store.DefaultKill; prot.Text = Tune.DefaultProtect; };
            ((Button)w.FindName("Cancel")).Click += (s, e) => w.DialogResult = false;
            ((Button)w.FindName("Ok")).Click += (s, e) => { Store.SaveKill(box.Text); Tune.SaveProtect(prot.Text); w.DialogResult = true; };
            w.KeyDown += (s, e) => { if (e.Key == Key.Escape) w.DialogResult = false; };
        }
        public bool Show() { return w.ShowDialog() == true; }
    }
}
