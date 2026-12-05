// GameBoost — вкладка «Моды»: каталог Nexus Mods для выбранной игры, установка, включение/выключение, удаление.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace GameBoost
{
    class ModsPage
    {
        const string Xaml = @"
<Grid " + Theme.NS + @">
  <ScrollViewer x:Name='Scroll' VerticalScrollBarVisibility='Auto' FocusVisualStyle='{x:Null}' Margin='0,36,0,0'>
    <StackPanel Margin='40,0,40,30'>
      <DockPanel Margin='0,0,150,0'>
        <StackPanel>
          <TextBlock x:Name='Title' Text='Моды' FontFamily='{StaticResource Display}' FontSize='30' FontWeight='Bold' TextTrimming='CharacterEllipsis'/>
          <TextBlock x:Name='Sub' Foreground='{StaticResource Muted}' Margin='0,4,0,0' TextWrapping='Wrap'/>
        </StackPanel>
      </DockPanel>

      <!-- аккаунт Nexus -->
      <Border Style='{StaticResource Panel}' Margin='0,16,0,0' Padding='16,12'>
        <DockPanel>
          <StackPanel DockPanel.Dock='Right' Orientation='Horizontal' VerticalAlignment='Center'>
            <Button x:Name='BtnKeyHelp' Style='{StaticResource SmallBtn}' Content='Где взять ключ' Margin='0,0,8,0'/>
            <Button x:Name='BtnKey' Style='{StaticResource AccentSmallBtn}'/>
          </StackPanel>
          <TextBlock Text='&#xE77B;' FontFamily='{StaticResource Icons}' Foreground='{StaticResource Accent}' FontSize='18' VerticalAlignment='Center' Margin='0,0,12,0'/>
          <StackPanel VerticalAlignment='Center' Margin='0,0,12,0'>
            <TextBlock x:Name='AccTitle' FontWeight='SemiBold' FontSize='13.5'/>
            <TextBlock x:Name='AccSub' Foreground='{StaticResource Muted}' FontSize='12' TextWrapping='Wrap' Margin='0,2,0,0'/>
          </StackPanel>
        </DockPanel>
      </Border>
      <DockPanel x:Name='NxmRow' Margin='2,10,0,0' Cursor='Hand' Background='Transparent'>
        <CheckBox x:Name='NxmSw' DockPanel.Dock='Left' Style='{StaticResource Switch}' IsHitTestVisible='False' VerticalAlignment='Center'/>
        <TextBlock x:Name='NxmText' Foreground='{StaticResource Muted}' Margin='12,0,0,0' VerticalAlignment='Center' TextWrapping='Wrap'/>
      </DockPanel>

      <!-- предупреждения / нет игры -->
      <Border x:Name='Banner' Style='{StaticResource Panel}' Margin='0,16,0,0' Visibility='Collapsed' BorderBrush='#55FFB547'>
        <DockPanel>
          <Button x:Name='BannerBtn' DockPanel.Dock='Right' Style='{StaticResource SmallBtn}' VerticalAlignment='Center' Visibility='Collapsed'/>
          <TextBlock x:Name='BannerIcon' Text='&#xE7BA;' FontFamily='{StaticResource Icons}' Foreground='{StaticResource Warn}' FontSize='18' VerticalAlignment='Center' Margin='0,0,12,0'/>
          <TextBlock x:Name='BannerText' TextWrapping='Wrap' VerticalAlignment='Center' Margin='0,0,12,0'/>
        </DockPanel>
      </Border>

      <StackPanel x:Name='Body'>
        <!-- папка модов в игре -->
        <Border x:Name='FolderCard' Style='{StaticResource Panel}' Margin='0,20,0,0' Padding='16,12'>
          <DockPanel>
            <StackPanel DockPanel.Dock='Right' Orientation='Horizontal' VerticalAlignment='Center'>
              <Button x:Name='FOpen' Style='{StaticResource SmallBtn}' Content='Открыть' Margin='0,0,8,0'/>
              <Button x:Name='FChange' Style='{StaticResource SmallBtn}' Content='Изменить' Margin='0,0,8,0'/>
              <Button x:Name='FReset' Style='{StaticResource SmallBtn}' Content='Стандартная'/>
            </StackPanel>
            <TextBlock Text='&#xE8B7;' FontFamily='{StaticResource Icons}' Foreground='{StaticResource Accent}' FontSize='18' VerticalAlignment='Center' Margin='0,0,12,0'/>
            <StackPanel VerticalAlignment='Center' Margin='0,0,12,0'>
              <StackPanel Orientation='Horizontal'>
                <TextBlock Text='Папка модов' FontWeight='SemiBold' FontSize='13.5' VerticalAlignment='Center'/>
                <Border x:Name='FBadge' CornerRadius='5' Padding='6,1' Margin='10,0,0,0' VerticalAlignment='Center'>
                  <TextBlock x:Name='FBadgeText' FontSize='10' FontWeight='Bold'/>
                </Border>
              </StackPanel>
              <TextBlock x:Name='FPath' Margin='0,3,0,0' TextWrapping='Wrap' FontSize='12.5'/>
              <TextBlock x:Name='FNote' Foreground='{StaticResource Muted}' FontSize='12' Margin='0,3,0,0' TextWrapping='Wrap'/>
            </StackPanel>
          </DockPanel>
        </Border>

        <DockPanel Margin='0,20,0,12'>
          <WrapPanel x:Name='Tabs' DockPanel.Dock='Left' VerticalAlignment='Center'/>
          <Button x:Name='BtnFolder' DockPanel.Dock='Right' Style='{StaticResource SmallBtn}' Content='Папка игры' VerticalAlignment='Center'/>
          <Button x:Name='BtnLink' DockPanel.Dock='Right' Style='{StaticResource SmallBtn}' Content='Не та игра?' Margin='0,0,8,0' VerticalAlignment='Center'/>
          <Border/>
        </DockPanel>

        <!-- каталог -->
        <StackPanel x:Name='Catalog'>
          <DockPanel Margin='0,0,0,12'>
            <WrapPanel x:Name='Sort' DockPanel.Dock='Right' VerticalAlignment='Center' Margin='12,6,0,0'/>
            <Grid>
              <TextBox x:Name='Search' Style='{StaticResource Box}' Tag='Поиск мода по названию…' Padding='22,0,0,0'/>
              <TextBlock Text='&#xE721;' FontFamily='{StaticResource Icons}' Foreground='{StaticResource Muted}' FontSize='12' VerticalAlignment='Center' Margin='12,0,0,0' IsHitTestVisible='False'/>
            </Grid>
          </DockPanel>
          <TextBlock x:Name='Count' Foreground='{StaticResource Muted}' FontSize='12' Margin='2,0,0,8'/>
          <UniformGrid x:Name='Grid' Columns='3' Margin='-6,0'/>
          <Button x:Name='BtnMore' Style='{StaticResource Btn}' Content='Показать ещё' HorizontalAlignment='Center' Margin='0,14,0,0' Padding='24,0'/>
        </StackPanel>

        <!-- установленные -->
        <StackPanel x:Name='InstalledPanel' Visibility='Collapsed'/>
      </StackPanel>
    </StackPanel>
  </ScrollViewer>

  <!-- карточка мода (поверх) -->
  <Grid x:Name='Detail' Visibility='Collapsed' Background='#CC07090D'>
    <Border Style='{StaticResource Panel}' Margin='60,70,60,40' Padding='0' MaxWidth='900' Background='{StaticResource Surface}'>
      <Grid>
        <Grid.RowDefinitions><RowDefinition Height='220'/><RowDefinition/></Grid.RowDefinitions>
        <Border CornerRadius='14,14,0,0' ClipToBounds='True'>
          <Grid>
            <Image x:Name='DImg' Stretch='UniformToFill'/>
            <Border><Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='0,1'><GradientStop Color='#000D0F14' Offset='0.3'/><GradientStop Color='#FF141720' Offset='1'/></LinearGradientBrush></Border.Background></Border>
            <Button x:Name='DClose' Style='{StaticResource IconBtn}' Content='&#xE8BB;' HorizontalAlignment='Right' VerticalAlignment='Top' Margin='14' FontSize='12'/>
            <StackPanel VerticalAlignment='Bottom' Margin='24,0,24,10'>
              <TextBlock x:Name='DName' FontFamily='{StaticResource Display}' FontSize='24' FontWeight='Bold' TextWrapping='Wrap'/>
              <TextBlock x:Name='DMeta' Foreground='{StaticResource Muted}' Margin='0,4,0,0'/>
            </StackPanel>
          </Grid>
        </Border>
        <ScrollViewer Grid.Row='1' VerticalScrollBarVisibility='Auto'>
          <StackPanel Margin='24,8,24,20'>
            <TextBlock x:Name='DSummary' TextWrapping='Wrap' Foreground='{StaticResource Text}' FontSize='13.5'/>
            <DockPanel Margin='0,18,0,8'>
              <Button x:Name='DPage' DockPanel.Dock='Right' Style='{StaticResource SmallBtn}' Content='Открыть на Nexus'/>
              <TextBlock Text='ФАЙЛЫ' Style='{StaticResource Section}' VerticalAlignment='Center'/>
            </DockPanel>
            <StackPanel x:Name='DFiles'/>
          </StackPanel>
        </ScrollViewer>
      </Grid>
    </Border>
  </Grid>

  <!-- прогресс -->
  <Border x:Name='Progress' VerticalAlignment='Bottom' Margin='40,0,40,22' Visibility='Collapsed' Background='#F2222735' BorderBrush='{StaticResource Stroke2}' BorderThickness='1' CornerRadius='12' Padding='16,12'>
    <StackPanel>
      <TextBlock x:Name='ProgText' FontSize='13'/>
      <Grid Margin='0,8,0,0' Height='6'><Border CornerRadius='3' Background='#262B38'/><Border x:Name='ProgBar' CornerRadius='3' HorizontalAlignment='Left' Width='0' Background='{StaticResource AccentGrad}'/></Grid>
    </StackPanel>
  </Border>
</Grid>";

        public FrameworkElement Root;
        readonly Window W;
        readonly Action<string, string, bool> toast;
        readonly Action<string> log;
        static ResourceDictionary R { get { return Application.Current.Resources; } }
        T F<T>(string n) where T : class { return Root.FindName(n) as T; }

        TextBlock Title, Sub, AccTitle, AccSub, NxmText, BannerText, BannerIcon, Count, DName, DMeta, DSummary, ProgText;
        Button BtnKey, BtnKeyHelp, BtnMore, BtnFolder, BtnLink, BannerBtn, DClose, DPage;
        Border Banner, Progress, ProgBar; CheckBox NxmSw; StackPanel Body, Catalog, InstalledPanel, DFiles; UniformGrid ModGrid;
        WrapPanel Tabs, Sort; TextBox Search; Grid Detail; Image DImg; ScrollViewer Scroll;

        Game game; NxGame nx; NxUser user;
        string sort = "endorsements"; int offset; bool loading, busy;
        RadioButton tabCatalog, tabInstalled;
        System.Windows.Threading.DispatcherTimer searchTimer, queueTimer;

        public ModsPage(Window w, Action<string, string, bool> toast, Action<string> log)
        {
            W = w; this.toast = toast; this.log = log;
            Root = (FrameworkElement)XamlReader.Parse(Xaml);
            Title = F<TextBlock>("Title"); Sub = F<TextBlock>("Sub"); AccTitle = F<TextBlock>("AccTitle"); AccSub = F<TextBlock>("AccSub");
            NxmText = F<TextBlock>("NxmText"); BannerText = F<TextBlock>("BannerText"); BannerIcon = F<TextBlock>("BannerIcon"); Count = F<TextBlock>("Count");
            DName = F<TextBlock>("DName"); DMeta = F<TextBlock>("DMeta"); DSummary = F<TextBlock>("DSummary"); ProgText = F<TextBlock>("ProgText");
            BtnKey = F<Button>("BtnKey"); BtnKeyHelp = F<Button>("BtnKeyHelp"); BtnMore = F<Button>("BtnMore"); BtnFolder = F<Button>("BtnFolder"); BtnLink = F<Button>("BtnLink");
            BannerBtn = F<Button>("BannerBtn"); DClose = F<Button>("DClose"); DPage = F<Button>("DPage");
            Banner = F<Border>("Banner"); Progress = F<Border>("Progress"); ProgBar = F<Border>("ProgBar"); NxmSw = F<CheckBox>("NxmSw");
            Body = F<StackPanel>("Body"); Catalog = F<StackPanel>("Catalog"); InstalledPanel = F<StackPanel>("InstalledPanel"); DFiles = F<StackPanel>("DFiles");
            ModGrid = F<UniformGrid>("Grid"); Tabs = F<WrapPanel>("Tabs"); Sort = F<WrapPanel>("Sort"); Search = F<TextBox>("Search");
            Detail = F<Grid>("Detail"); DImg = F<Image>("DImg"); Scroll = F<ScrollViewer>("Scroll");

            tabCatalog = Seg(Tabs, "Каталог Nexus", "tabs", true, () => ShowTab(false));
            tabInstalled = Seg(Tabs, "Установленные", "tabs", false, () => ShowTab(true));
            foreach (var s in new[] { new[] { "endorsements", "Популярные" }, new[] { "downloads", "Скачиваемые" }, new[] { "createdAt", "Новые" }, new[] { "updatedAt", "Обновлённые" } })
            {
                var key = s[0];
                Seg(Sort, s[1], "sort", key == sort, () => { sort = key; Reload(); });
            }

            BtnKey.Click += (s, e) => KeyDialog();
            BtnKeyHelp.Click += (s, e) => Open("https://www.nexusmods.com/users/myaccount?tab=api");
            F<FrameworkElement>("NxmRow").MouseLeftButtonUp += (s, e) =>
            {
                bool on = !Mods.NxmIsOurs;
                Mods.RegisterNxm(on); UpdateAccount();
                toast(on ? "" : "", on ? "Кнопка «Mod Manager Download» на Nexus теперь открывает GameBoost" : "Ссылки Nexus больше не открываются в GameBoost", false);
            };
            BtnMore.Click += (s, e) => { offset += 24; Load(true); };
            BtnFolder.Click += (s, e) => { var r = Mods.GameRoot(game); if (r != null) Open(r); };
            BtnLink.Click += (s, e) => LinkDialog();
            DClose.Click += (s, e) => CloseDetail();
            Detail.MouseLeftButtonDown += (s, e) => { if (e.OriginalSource == Detail) CloseDetail(); };
            Root.KeyDown += (s, e) => { if (e.Key == Key.Escape) CloseDetail(); };

            searchTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            searchTimer.Tick += (s, e) => { searchTimer.Stop(); Reload(); };
            Search.TextChanged += (s, e) => { searchTimer.Stop(); searchTimer.Start(); };

            // очередь ссылок nxm:// (кнопка «Mod Manager Download» на сайте)
            queueTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            queueTimer.Tick += (s, e) => { if (!busy) foreach (var u in Mods.Dequeue()) HandleNxm(u); };
            queueTimer.Start();

            F<Button>("FOpen").Click += (s, e) => { bool c; var p = Mods.EnsureFolder(game, nx == null ? null : nx.Domain, out c); if (p != null) Open(p); };
            F<Button>("FChange").Click += (s, e) => ChangeFolder();
            F<Button>("FReset").Click += (s, e) => { Mods.SetFolder(game, null); UpdateFolder(); toast("", "Папка модов: снова стандартная для игры", false); };

            UpdateAccount();
            new Thread(() => { try { var u = string.IsNullOrEmpty(Nexus.ApiKey) ? null : Nexus.Validate(); W.Dispatcher.BeginInvoke(new Action(() => { user = u; UpdateAccount(); })); } catch { } }) { IsBackground = true }.Start();
        }

        // ---------- общие элементы ----------
        RadioButton Seg(Panel host, string text, string group, bool on, Action click)
        {
            var rb = new RadioButton { Content = text, GroupName = group + GetHashCode(), Style = (Style)R["Seg"], IsChecked = on };
            rb.Checked += (s, e) => { if (!loading) click(); };
            host.Children.Add(rb);
            return rb;
        }

        static void Open(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { } }

        static string Num(long n) { return n >= 1000000 ? (n / 1000000.0).ToString("0.#") + " млн" : n >= 1000 ? (n / 1000.0).ToString("0.#") + " тыс" : n.ToString(); }
        static string Size(long b) { return b >= 1073741824 ? (b / 1073741824.0).ToString("0.0") + " ГБ" : b >= 1048576 ? (b / 1048576.0).ToString("0.0") + " МБ" : Math.Max(1, b / 1024) + " КБ"; }

        static ImageSource Img(string url, int width)
        {
            if (string.IsNullOrEmpty(url)) return null;
            try { var bi = new BitmapImage(); bi.BeginInit(); bi.UriSource = new Uri(url); bi.DecodePixelWidth = width; bi.CacheOption = BitmapCacheOption.OnLoad; bi.EndInit(); return bi; }
            catch { return null; }
        }

        void ShowBanner(string glyph, string text, string btn, Action click, bool warn)
        {
            Banner.Visibility = Visibility.Visible;
            BannerIcon.Text = glyph; BannerIcon.Foreground = (Brush)R[warn ? "Warn" : "Accent"];
            Banner.BorderBrush = warn ? new SolidColorBrush(Color.FromArgb(0x55, 0xFF, 0xB5, 0x47)) : (Brush)R["Stroke"];
            BannerText.Text = text;
            BannerBtn.Visibility = btn != null ? Visibility.Visible : Visibility.Collapsed;
            BannerBtn.Content = btn;
            BannerBtn.Click -= BannerClick; bannerAction = click; BannerBtn.Click += BannerClick;
        }
        Action bannerAction; void BannerClick(object s, RoutedEventArgs e) { if (bannerAction != null) bannerAction(); }

        void UpdateAccount()
        {
            var key = Nexus.ApiKey;
            if (string.IsNullOrEmpty(key)) { AccTitle.Text = "Аккаунт Nexus не подключён"; AccSub.Text = "Смотреть моды можно и так. Чтобы скачивать и ставить их, добавьте свой API-ключ Nexus (бесплатный аккаунт подходит)."; BtnKey.Content = "Добавить ключ"; }
            else if (user == null) { AccTitle.Text = "Ключ Nexus добавлен"; AccSub.Text = "Проверяю аккаунт…"; BtnKey.Content = "Изменить ключ"; }
            else
            {
                AccTitle.Text = "Nexus: " + user.Name + (user.Premium ? " · Premium" : " · бесплатный аккаунт");
                AccSub.Text = user.Premium ? "Premium: GameBoost скачивает и ставит моды сам, в один клик." : "Бесплатный аккаунт: кнопка «Установить» откроет страницу мода, там нажмите «Mod Manager Download» — дальше GameBoost всё сделает сам.";
                BtnKey.Content = "Изменить ключ";
            }
            NxmSw.IsChecked = Mods.NxmIsOurs;
            var other = Mods.NxmHandler;
            NxmText.Text = "Открывать ссылки «Mod Manager Download» с сайта Nexus в GameBoost" +
                (!Mods.NxmIsOurs && !string.IsNullOrEmpty(other) ? "  (сейчас их открывает другая программа — например, Vortex)" : "");
        }

        // ---------- выбор игры ----------
        public void SetGame(Game g)
        {
            game = g; nx = null; offset = 0;
            CloseDetail();
            ModGrid.Children.Clear(); InstalledPanel.Children.Clear();
            Banner.Visibility = Visibility.Collapsed; Body.Visibility = Visibility.Collapsed;
            if (g == null) { Title.Text = "Моды"; Sub.Text = "Выберите игру слева"; return; }
            Title.Text = "Моды · " + g.Name;
            if (Mods.Blocked(null, g.Name))
            {
                Sub.Text = "";
                ShowBanner("", "Для «" + g.Name + "» моды не ставим: это онлайн-игра с античитом, за изменённые файлы банят аккаунт.", null, null, true);
                return;
            }
            var linked = Mods.Linked(g);
            if (linked != null) { UseGame(linked); return; }
            if (Mods.Searched(g)) { NoMatch(); return; }
            Sub.Text = "Ищу игру на Nexus Mods…";
            Bg.Run(() =>
            {
                NxGame r = null;
                try { r = Mods.AutoLink(g); } catch { }
                W.Dispatcher.BeginInvoke(new Action(() => { if (game != g) return; if (r != null) UseGame(r); else NoMatch(); }));
            });
        }

        void NoMatch()
        {
            Sub.Text = "";
            ShowBanner("", "Не нашёл «" + game.Name + "» на Nexus Mods автоматически. Откройте страницу игры на nexusmods.com и вставьте ссылку.", "Указать ссылку", LinkDialog, false);
        }

        void UseGame(NxGame g)
        {
            nx = g;
            Sub.Text = "Каталог Nexus Mods: " + g.Name;
            if (Mods.Blocked(g.Domain, g.Name))
            {
                ShowBanner("", "Для этой игры моды не ставим: онлайн с античитом — за изменённые файлы банят.", null, null, true);
                return;
            }
            var warn = Mods.Warning(g.Domain);
            if (warn != null) ShowBanner("", warn, null, null, true); else Banner.Visibility = Visibility.Collapsed;
            Body.Visibility = Visibility.Visible;
            UpdateFolder();
            loading = true; tabCatalog.IsChecked = true; loading = false;
            ShowTab(false);
            Reload();
        }

        // ---------- папка модов ----------
        /// Показать папку модов игры; если игре нужна отдельная папка и её нет — создать.
        void UpdateFolder()
        {
            var card = F<Border>("FolderCard");
            if (game == null || nx == null) { card.Visibility = Visibility.Collapsed; return; }
            bool created; string full;
            try { full = Mods.EnsureFolder(game, nx.Domain, out created); }
            catch (Exception ex) { card.Visibility = Visibility.Visible; F<TextBlock>("FPath").Text = "Не удалось создать папку: " + ex.Message; return; }
            if (full == null) { card.Visibility = Visibility.Collapsed; return; }
            card.Visibility = Visibility.Visible;
            var rule = Mods.Rule(nx.Domain);
            bool custom = Mods.CustomFolder(game), isRoot = Mods.ModsRel(game, nx.Domain) == "";
            F<TextBlock>("FPath").Text = full;
            F<TextBlock>("FNote").Text = custom ? "Своя папка: моды этой игры ставятся сюда. " + rule.Note : rule.Note;
            F<Button>("FReset").Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
            string badge, color;
            if (created) { badge = "СОЗДАНА СЕЙЧАС"; color = "Accent"; }
            else if (custom) { badge = "СВОЯ ПАПКА"; color = "Warn"; }
            else if (isRoot) { badge = "КОРЕНЬ ИГРЫ"; color = "Muted"; }
            else { badge = "ГОТОВА"; color = "Accent"; }
            var c = ((SolidColorBrush)R[color]).Color;
            F<Border>("FBadge").Background = new SolidColorBrush(Color.FromArgb(0x26, c.R, c.G, c.B));
            F<TextBlock>("FBadgeText").Foreground = (Brush)R[color];
            F<TextBlock>("FBadgeText").Text = badge;
            if (created)
            {
                log("✔ Создал папку модов для «" + game.Name + "»: " + full);
                toast("", "В игре создана папка для модов: " + Mods.ModsRel(game, nx.Domain), false);
            }
        }

        void ChangeFolder()
        {
            if (game == null || nx == null) return;
            var root = Mods.GameRoot(game);
            bool c; var current = Mods.EnsureFolder(game, nx.Domain, out c);
            using (var d = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Папка, куда ставить моды «" + game.Name + "». Она должна быть внутри папки игры.\n" +
                              "Меняйте, только если знаете, что игра (или загрузчик модов) берёт моды именно оттуда.",
                SelectedPath = current ?? root, ShowNewFolderButton = true
            })
            {
                if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                try
                {
                    Mods.SetFolder(game, d.SelectedPath);
                    UpdateFolder();
                    toast("", "Моды «" + game.Name + "» теперь ставятся в: " + d.SelectedPath, false);
                }
                catch (Exception ex) { toast("", ex.Message.Replace("\n", " "), true); }
            }
        }

        void ShowTab(bool installed)
        {
            Catalog.Visibility = installed ? Visibility.Collapsed : Visibility.Visible;
            InstalledPanel.Visibility = installed ? Visibility.Visible : Visibility.Collapsed;
            if (installed) RenderInstalled();
        }

        // ---------- каталог ----------
        void Reload() { offset = 0; ModGrid.Children.Clear(); Load(false); }

        void Load(bool append)
        {
            if (nx == null) return;
            var g = nx; var srt = sort; var q = Search.Text; var off = offset;
            Count.Text = "Загружаю…"; BtnMore.Visibility = Visibility.Collapsed;
            new Thread(() =>
            {
                List<NxMod> list = null; int total = 0; string err = null;
                try { list = Nexus.Mods(g.Domain, srt, q, off, 24, out total); } catch (Exception ex) { err = ex.Message; }
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (nx != g) return;
                    if (err != null) { Count.Text = err; return; }
                    foreach (var m in list) ModGrid.Children.Add(Card(m));
                    Count.Text = total == 0 ? "Ничего не найдено" : "Модов: " + total.ToString("N0");
                    BtnMore.Visibility = off + list.Count < total ? Visibility.Visible : Visibility.Collapsed;
                }));
            }) { IsBackground = true }.Start();
        }

        Border Card(NxMod m)
        {
            var x = "<Border " + Theme.NS + " Style='{StaticResource OptCard}' Padding='0' Margin='6'><StackPanel>" +
                "<Border Height='130' CornerRadius='14,14,0,0' Background='#1B1F2A' ClipToBounds='True'><Image x:Name='I' Stretch='UniformToFill'/></Border>" +
                "<StackPanel Margin='14,10,14,12'>" +
                "<TextBlock x:Name='N' FontWeight='SemiBold' FontSize='13.5' TextWrapping='Wrap' MaxHeight='38' TextTrimming='CharacterEllipsis'/>" +
                "<TextBlock x:Name='A' Foreground='{StaticResource Muted}' FontSize='11.5' Margin='0,2,0,0' TextTrimming='CharacterEllipsis'/>" +
                "<TextBlock x:Name='S' Foreground='{StaticResource Muted}' FontSize='12' Margin='0,6,0,0' TextWrapping='Wrap' Height='48' TextTrimming='CharacterEllipsis'/>" +
                "<StackPanel Orientation='Horizontal' Margin='0,8,0,0'>" +
                "<TextBlock Text='&#xE896;' FontFamily='{StaticResource Icons}' FontSize='11' Foreground='{StaticResource Accent}' VerticalAlignment='Center'/>" +
                "<TextBlock x:Name='D' FontSize='12' Margin='5,0,14,0' VerticalAlignment='Center'/>" +
                "<TextBlock Text='&#xE8E1;' FontFamily='{StaticResource Icons}' FontSize='11' Foreground='{StaticResource Accent}' VerticalAlignment='Center'/>" +
                "<TextBlock x:Name='E' FontSize='12' Margin='5,0,0,0' VerticalAlignment='Center'/></StackPanel>" +
                "</StackPanel></StackPanel></Border>";
            var c = (Border)XamlReader.Parse(x);
            ((Image)c.FindName("I")).Source = Img(m.Thumb, 420);
            ((TextBlock)c.FindName("N")).Text = m.Name;
            ((TextBlock)c.FindName("A")).Text = "автор: " + m.Author + (string.IsNullOrEmpty(m.Version) ? "" : " · v" + m.Version);
            ((TextBlock)c.FindName("S")).Text = m.Summary;
            ((TextBlock)c.FindName("D")).Text = Num(m.Downloads);
            ((TextBlock)c.FindName("E")).Text = Num(m.Endorsements);
            if (Mods.Installed(nx.Domain).Any(i => i.ModId == m.ModId))
                ((TextBlock)c.FindName("A")).Text += "  ·  ✓ установлен";
            c.MouseLeftButtonUp += (s, e) => ShowDetail(m);
            return c;
        }

        // ---------- карточка мода ----------
        void ShowDetail(NxMod m)
        {
            Detail.Visibility = Visibility.Visible;
            Detail.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
            DImg.Source = Img(string.IsNullOrEmpty(m.Picture) ? m.Thumb : m.Picture, 1400);
            DName.Text = m.Name;
            DMeta.Text = "автор: " + m.Author + "  ·  скачиваний " + Num(m.Downloads) + "  ·  одобрений " + Num(m.Endorsements) + (m.Updated > DateTime.MinValue ? "  ·  обновлён " + m.Updated.ToString("dd.MM.yyyy") : "");
            DSummary.Text = m.Summary;
            if (pageClick != null) DPage.Click -= pageClick;
            var domain = nx.Domain;
            pageClick = (s, e) => Open(Nexus.ModUrl(domain, m.ModId, false));
            DPage.Click += pageClick;
            DFiles.Children.Clear();
            DFiles.Children.Add(new TextBlock { Text = "Загружаю список файлов…", Foreground = (Brush)R["Muted"] });
            var g = nx;
            new Thread(() =>
            {
                List<NxFile> files = null; string err = null;
                try { files = Nexus.Files(g.Id, m.ModId); } catch (Exception ex) { err = ex.Message; }
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    DFiles.Children.Clear();
                    if (err != null) { DFiles.Children.Add(new TextBlock { Text = err, Foreground = (Brush)R["Danger"], TextWrapping = TextWrapping.Wrap }); return; }
                    if (files.Count == 0) { DFiles.Children.Add(new TextBlock { Text = "У мода нет доступных файлов", Foreground = (Brush)R["Muted"] }); return; }
                    var inst = Mods.Installed(g.Domain).FirstOrDefault(i => i.ModId == m.ModId);
                    foreach (var f in files) DFiles.Children.Add(FileRow(m, f, inst));
                }));
            }) { IsBackground = true }.Start();
        }
        RoutedEventHandler pageClick;

        void CloseDetail() { Detail.Visibility = Visibility.Collapsed; }

        /// для проверки интерфейса: открыть карточку самого популярного мода
        public void DemoDetail()
        {
            new Thread(() =>
            {
                for (int i = 0; i < 40 && nx == null; i++) Thread.Sleep(200);
                if (nx == null) return;
                int t; NxMod m = null;
                try { m = Nexus.Mods(nx.Domain, "endorsements", null, 0, 1, out t).FirstOrDefault(); } catch { }
                if (m != null) W.Dispatcher.BeginInvoke(new Action(() => ShowDetail(m)));
            }) { IsBackground = true }.Start();
        }

        FrameworkElement FileRow(NxMod m, NxFile f, InstalledMod inst)
        {
            var row = new Border { Style = (Style)R["Panel"], Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(14, 10, 14, 10) };
            var dp = new DockPanel();
            bool isThis = inst != null && inst.FileId == f.FileId;
            var btn = new Button { Style = (Style)R[isThis ? "SmallBtn" : "AccentSmallBtn"], Content = isThis ? "✓ Установлен" : inst != null ? "Поставить вместо текущего" : "Установить", VerticalAlignment = VerticalAlignment.Center, IsEnabled = !isThis };
            DockPanel.SetDock(btn, Dock.Right);
            btn.Click += (s, e) => InstallClick(m, f);
            dp.Children.Add(btn);
            var sp = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            var t = new StackPanel { Orientation = Orientation.Horizontal };
            t.Children.Add(new TextBlock { Text = f.Name, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, MaxWidth = 460 });
            var cat = f.Main ? "ОСНОВНОЙ" : f.Category == "OPTIONAL" ? "ДОПОЛНИТЕЛЬНЫЙ" : f.Category == "UPDATE" ? "ОБНОВЛЕНИЕ" : "ПРОЧЕЕ";
            t.Children.Add(new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Background = (Brush)R[f.Main ? "AccentSoft" : "Surface2"], Child = new TextBlock { Text = cat, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = (Brush)R[f.Main ? "Accent" : "Muted"] } });
            sp.Children.Add(t);
            sp.Children.Add(new TextBlock { Text = (string.IsNullOrEmpty(f.Version) ? "" : "v" + f.Version + "  ·  ") + Size(f.Bytes) + "  ·  " + f.Date.ToString("dd.MM.yyyy") + "  ·  " + f.FileName, Foreground = (Brush)R["Muted"], FontSize = 12, Margin = new Thickness(0, 3, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
            dp.Children.Add(sp);
            row.Child = dp;
            return row;
        }

        // ---------- установка ----------
        void InstallClick(NxMod m, NxFile f)
        {
            if (busy) return;
            if (string.IsNullOrEmpty(Nexus.ApiKey)) { KeyDialog(); return; }
            if (user != null && user.Premium) { Run(nx, m.ModId, f.FileId, m.Name, f.Version, f.FileName, null, null); return; }
            // бесплатный аккаунт: скачать можно только по кнопке на сайте
            if (!Mods.NxmIsOurs) Mods.RegisterNxm(true);
            UpdateAccount();
            Open(Nexus.ModUrl(nx.Domain, m.ModId, true));
            toast("", "Открыл страницу мода: у нужного файла нажмите «Mod Manager Download» — GameBoost скачает и установит сам", false);
        }

        void HandleNxm(string url)
        {
            var l = Nexus.ParseNxm(url);
            if (l == null) { toast("", "Непонятная ссылка Nexus: " + url, true); return; }
            // найти игру библиотеки, связанную с этим доменом Nexus
            var games = Store.LoadGames();
            var g = games.FirstOrDefault(x => { var n = Mods.Linked(x); return n != null && n.Domain == l.Domain; });
            if (g == null) { toast("", "Игра «" + l.Domain + "» не найдена в GameBoost. Добавьте игру и откройте её во вкладке «Моды».", true); return; }
            var ng = Mods.Linked(g);
            if (game == null || game.Name != g.Name) { var mw = OnSelectGame; if (mw != null) mw(g); }
            new Thread(() =>
            {
                string name = "мод " + l.ModId, ver = "", fname = null;
                try
                {
                    var f = Nexus.Files(ng.Id, l.ModId).FirstOrDefault(x => x.FileId == l.FileId);
                    if (f != null) { ver = f.Version; fname = f.FileName; name = f.Name; }
                }
                catch { }
                try { var n2 = Nexus.ModName(ng.Id, l.ModId); if (!string.IsNullOrEmpty(n2)) name = n2; } catch { }
                W.Dispatcher.BeginInvoke(new Action(() => Run(ng, l.ModId, l.FileId, name, ver, fname, l.Key, l.Expires, g)));
            }) { IsBackground = true }.Start();
        }

        public Action<Game> OnSelectGame;

        void Run(NxGame g, int modId, int fileId, string modName, string version, string fileName, string key, string expires, Game forGame = null)
        {
            var target = forGame ?? game;
            busy = true;
            Progress.Visibility = Visibility.Visible; ProgText.Text = "Получаю ссылку на файл…"; ProgBar.Width = 0;
            Action<string> step = s => W.Dispatcher.BeginInvoke(new Action(() => ProgText.Text = s));
            new Thread(() =>
            {
                string err = null; InstalledMod im = null;
                try
                {
                    var uri = Nexus.DownloadLink(g.Domain, modId, fileId, key, expires);
                    step("Скачиваю " + (fileName ?? modName) + "…");
                    var path = Nexus.Download(uri, g.Domain, fileName, p => W.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        ProgText.Text = "Скачиваю " + (fileName ?? modName) + " — " + (int)(p * 100) + "%";
                        ProgBar.Width = Math.Max(0, ((FrameworkElement)ProgBar.Parent).ActualWidth * p);
                    })));
                    im = Mods.Install(target, g, modId, fileId, modName, version, path, step);
                }
                catch (Exception ex) { err = ex.Message; }
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    busy = false; Progress.Visibility = Visibility.Collapsed;
                    if (err != null) { toast("", err, true); log("✖ Мод не установлен: " + err); return; }
                    toast("", "Мод «" + modName + "» установлен (" + im.Files.Count + " файлов)", false);
                    log("✔ Мод «" + modName + "» установлен в " + target.Name + " (" + im.Files.Count + " файлов" + (im.Backups.Count > 0 ? ", оригиналов сохранено: " + im.Backups.Count : "") + ")");
                    CloseDetail();
                    if (tabInstalled.IsChecked == true) RenderInstalled();
                }));
            }) { IsBackground = true }.Start();
        }

        // ---------- установленные ----------
        void RenderInstalled()
        {
            InstalledPanel.Children.Clear();
            if (nx == null) return;
            var list = Mods.Installed(nx.Domain);
            tabInstalled.Content = "Установленные" + (list.Count > 0 ? " (" + list.Count + ")" : "");
            if (list.Count == 0)
            {
                InstalledPanel.Children.Add(new TextBlock { Text = "Пока ничего не установлено. Откройте «Каталог Nexus», выберите мод и нажмите «Установить».", Foreground = (Brush)R["Muted"], TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 6, 0, 0) });
                return;
            }
            foreach (var m in list)
            {
                var mm = m;
                var row = new Border { Style = (Style)R["Panel"], Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(16, 12, 16, 12) };
                var dp = new DockPanel();
                var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(right, Dock.Right);
                var sw = new CheckBox { Style = (Style)R["Switch"], IsChecked = m.Enabled, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0), ToolTip = "Включить / выключить мод" };
                sw.Click += (s, e) =>
                {
                    try { Mods.SetEnabled(game, mm, sw.IsChecked == true); toast("", "«" + mm.Name + "» " + (mm.Enabled ? "включён" : "выключен"), false); }
                    catch (Exception ex) { toast("", ex.Message, true); }
                    RenderInstalled();
                };
                var page = new Button { Style = (Style)R["IconBtn"], Content = "", ToolTip = "Страница на Nexus", Margin = new Thickness(0, 0, 8, 0), Height = 34, Width = 34 };
                page.Click += (s, e) => Open(Nexus.ModUrl(mm.Domain, mm.ModId, false));
                var del = new Button { Style = (Style)R["IconBtn"], Content = "", ToolTip = "Удалить мод (оригинальные файлы игры вернутся)", Height = 34, Width = 34 };
                del.Click += (s, e) =>
                {
                    try { Mods.Uninstall(game, mm); toast("", "«" + mm.Name + "» удалён, файлы игры восстановлены", false); log("↺ Мод «" + mm.Name + "» удалён"); }
                    catch (Exception ex) { toast("", ex.Message, true); }
                    RenderInstalled();
                };
                right.Children.Add(sw); right.Children.Add(page); right.Children.Add(del);
                dp.Children.Add(right);
                var sp = new StackPanel();
                sp.Children.Add(new TextBlock { Text = m.Name, FontWeight = FontWeights.SemiBold, FontSize = 13.5, Opacity = m.Enabled ? 1 : 0.55, TextTrimming = TextTrimming.CharacterEllipsis });
                sp.Children.Add(new TextBlock
                {
                    Text = (string.IsNullOrEmpty(m.Version) ? "" : "v" + m.Version + "  ·  ") + m.Files.Count + " файлов" + (m.Backups.Count > 0 ? " · заменяет " + m.Backups.Count + " файлов игры (оригиналы сохранены)" : "") + "  ·  " + m.Date.ToLocalTime().ToString("dd.MM.yyyy") + (m.Enabled ? "" : "  ·  выключен"),
                    Foreground = (Brush)R["Muted"], FontSize = 12, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap
                });
                dp.Children.Add(sp);
                row.Child = dp;
                InstalledPanel.Children.Add(row);
            }
        }

        // ---------- диалоги ----------
        Window Dialog(string title, string hint, out TextBox box, out PasswordBox pass, bool secret, string okText)
        {
            var x = @"<Window " + Theme.NS + @" xmlns:shell='clr-namespace:System.Windows.Shell;assembly=PresentationFramework'
  Width='560' SizeToContent='Height' WindowStartupLocation='CenterOwner' WindowStyle='None' ResizeMode='NoResize' ShowInTaskbar='False'
  Background='{StaticResource Surface}' Foreground='{StaticResource Text}' FontFamily='{StaticResource UI}' FontSize='13'>
  <shell:WindowChrome.WindowChrome><shell:WindowChrome CaptionHeight='40' GlassFrameThickness='0' ResizeBorderThickness='0'/></shell:WindowChrome.WindowChrome>
  <Border BorderBrush='{StaticResource Stroke2}' BorderThickness='1'>
    <StackPanel Margin='24,20,24,20'>
      <TextBlock x:Name='T' FontFamily='{StaticResource Display}' FontSize='20' FontWeight='SemiBold'/>
      <TextBlock x:Name='H' Foreground='{StaticResource Muted}' TextWrapping='Wrap' Margin='0,8,0,14'/>
      <TextBox x:Name='Box' Style='{StaticResource Box}'/>
      <Border x:Name='PassWrap' Background='{StaticResource Bg}' BorderBrush='{StaticResource Stroke}' BorderThickness='1' CornerRadius='10' Padding='10,8'>
        <PasswordBox x:Name='Pass' Background='Transparent' BorderThickness='0' Foreground='{StaticResource Text}' CaretBrush='{StaticResource Accent}'/>
      </Border>
      <StackPanel Orientation='Horizontal' HorizontalAlignment='Right' Margin='0,18,0,0'>
        <Button x:Name='Cancel' Style='{StaticResource Btn}' Content='Отмена'/>
        <Button x:Name='Ok' Style='{StaticResource AccentSmallBtn}' Height='40' Padding='20,0' Margin='10,0,0,0'/>
      </StackPanel>
    </StackPanel>
  </Border>
</Window>";
            var w = (Window)XamlReader.Parse(x);
            w.Owner = W;
            ((TextBlock)w.FindName("T")).Text = title; ((TextBlock)w.FindName("H")).Text = hint;
            box = (TextBox)w.FindName("Box"); pass = (PasswordBox)w.FindName("Pass");
            box.Visibility = secret ? Visibility.Collapsed : Visibility.Visible;
            ((Border)w.FindName("PassWrap")).Visibility = secret ? Visibility.Visible : Visibility.Collapsed;
            ((Button)w.FindName("Ok")).Content = okText;
            ((Button)w.FindName("Cancel")).Click += (s, e) => w.DialogResult = false;
            ((Button)w.FindName("Ok")).Click += (s, e) => w.DialogResult = true;
            w.KeyDown += (s, e) => { if (e.Key == Key.Escape) w.DialogResult = false; if (e.Key == Key.Enter) w.DialogResult = true; };
            var b = box; var p = pass; w.Loaded += (s, e) => { if (secret) p.Focus(); else b.Focus(); };
            return w;
        }

        void KeyDialog()
        {
            TextBox box; PasswordBox pass;
            var w = Dialog("API-ключ Nexus Mods",
                "Ключ нужен, чтобы GameBoost мог скачивать моды с вашего аккаунта. Возьмите его на nexusmods.com → Мой аккаунт → вкладка «API Keys» → «Personal API Key», скопируйте и вставьте сюда. " +
                "Ключ хранится только на этом компьютере в зашифрованном виде. Оставьте поле пустым, чтобы удалить ключ.",
                out box, out pass, true, "Сохранить");
            if (w.ShowDialog() != true) return;
            Nexus.ApiKey = pass.Password;
            user = null; UpdateAccount();
            if (string.IsNullOrWhiteSpace(pass.Password)) { toast("", "Ключ Nexus удалён", false); return; }
            new Thread(() =>
            {
                NxUser u = null; string err = null;
                try { u = Nexus.Validate(); } catch (Exception ex) { err = ex.Message; }
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    user = u; UpdateAccount();
                    if (err != null) toast("", err, true);
                    else
                    {
                        toast("", "Nexus подключён: " + u.Name + (u.Premium ? " (Premium)" : ""), false);
                        if (!Mods.NxmIsOurs && string.IsNullOrEmpty(Mods.NxmHandler)) { Mods.RegisterNxm(true); UpdateAccount(); }
                    }
                }));
            }) { IsBackground = true }.Start();
        }

        void LinkDialog()
        {
            if (game == null) return;
            TextBox box; PasswordBox pass;
            var w = Dialog("Игра на Nexus Mods", "Откройте страницу игры на nexusmods.com (например, https://www.nexusmods.com/kingdomcomedeliverance) и вставьте ссылку. Подойдёт и ссылка на любой мод этой игры.",
                out box, out pass, false, "Готово");
            box.Tag = "https://www.nexusmods.com/…";
            if (w.ShowDialog() != true) return;
            var domain = Nexus.DomainFromUrl(box.Text);
            if (domain == null) { toast("", "Это не похоже на ссылку Nexus Mods", true); return; }
            var g = game;
            new Thread(() =>
            {
                NxGame ng = null; string err = null;
                try { ng = Nexus.GameByDomain(domain); } catch (Exception ex) { err = ex.Message; }
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (ng == null) { toast("", err ?? "Игра не найдена на Nexus", true); return; }
                    Mods.Link(g, ng);
                    toast("", "«" + g.Name + "» связана с Nexus: " + ng.Name, false);
                    if (game == g) UseGame(ng);
                }));
            }) { IsBackground = true }.Start();
        }
    }
}
