// Gula Fast — вкладка «Пойдёт игра»: потянет ли этот ПК каждую установленную игру (данные — technical.city, иначе Steam).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GameBoost
{
    class CanRunPage
    {
        const string Xaml = @"
<Grid " + Theme.NS + @">
  <ScrollViewer VerticalScrollBarVisibility='Auto' FocusVisualStyle='{x:Null}' Margin='0,36,0,0'>
    <StackPanel Margin='40,0,40,30'>
      <StackPanel Margin='0,0,150,0'>
        <TextBlock Text='Пойдёт ли игра' FontFamily='{StaticResource Display}' FontSize='30' FontWeight='Bold'/>
        <TextBlock Foreground='{StaticResource Muted}' Margin='0,4,0,0' TextWrapping='Wrap'
          Text='Потянет ли ваш компьютер каждую установленную игру и сколько примерно будет FPS — по данным сайта technical.city.'/>
      </StackPanel>

      <Border Style='{StaticResource Panel}' Margin='0,20,0,0'>
        <StackPanel>
          <DockPanel>
            <Button x:Name='BtnRefresh' DockPanel.Dock='Right' Style='{StaticResource SmallBtn}' VerticalAlignment='Center'/>
            <Button x:Name='BtnHw' DockPanel.Dock='Right' Style='{StaticResource SmallBtn}' VerticalAlignment='Center' Margin='0,0,8,0'/>
            <StackPanel VerticalAlignment='Center' Margin='0,0,14,0'>
              <TextBlock Text='ВАШ КОМПЬЮТЕР' Style='{StaticResource Section}'/>
              <TextBlock x:Name='HwLine' FontSize='13.5' FontWeight='SemiBold' TextWrapping='Wrap' Margin='0,4,0,0'/>
              <TextBlock x:Name='SiteLine' Foreground='{StaticResource Muted}' FontSize='12' TextWrapping='Wrap' Margin='0,3,0,0'/>
            </StackPanel>
          </DockPanel>
          <StackPanel x:Name='HwPick' Visibility='Collapsed' Margin='0,12,0,0'>
            <TextBlock Text='Видеокарта на сайте' FontSize='12.5' Margin='0,0,0,6'/>
            <WrapPanel x:Name='GpuChips'/>
            <TextBlock Text='Процессор на сайте' FontSize='12.5' Margin='0,10,0,6'/>
            <WrapPanel x:Name='CpuChips'/>
          </StackPanel>
        </StackPanel>
      </Border>

      <TextBlock Text='ЛЮБАЯ ИГРА' Style='{StaticResource Section}' Margin='0,22,0,10'/>
      <Grid>
        <TextBox x:Name='SearchBox' Style='{StaticResource Box}' Tag='Найти любую игру — например, Cyberpunk 2077' Padding='34,0,0,0' Height='44'/>
        <TextBlock Text='&#xE721;' FontFamily='{StaticResource Icons}' Foreground='{StaticResource Muted}' FontSize='14' VerticalAlignment='Center' Margin='14,0,0,0' IsHitTestVisible='False'/>
      </Grid>
      <WrapPanel x:Name='Suggest' Margin='0,8,0,0'/>
      <StackPanel x:Name='SearchResult' Margin='0,4,0,0'/>

      <TextBlock x:Name='ListTitle' Text='ВАШИ ИГРЫ' Style='{StaticResource Section}' Margin='0,22,0,10'/>
      <StackPanel x:Name='List'/>

      <TextBlock Foreground='{StaticResource Muted}' FontSize='12' Margin='0,14,0,0' TextWrapping='Wrap'
        Text='Вердикты и прогнозы FPS — с сайта technical.city для вашей видеокарты, процессора и объёма памяти; FPS — примерные средние, в конкретной сцене может быть иначе. Если игры нет на сайте, берутся требования из Steam — такая оценка приблизительная, возможны расхождения. На сайт отправляются только модели процессора и видеокарты и объём памяти. Результаты хранятся 7 дней.'/>
    </StackPanel>
  </ScrollViewer>
</Grid>";

        public FrameworkElement Root;
        readonly Window W;
        readonly Action<string, string, bool> toast;
        static ResourceDictionary R { get { return Application.Current.Resources; } }
        T F<T>(string n) where T : class { return Root.FindName(n) as T; }

        StackPanel List, HwPick; TextBlock HwLine, SiteLine, ListTitle; Button BtnRefresh, BtnHw; WrapPanel GpuChips, CpuChips;
        HwInfo hw;
        readonly Dictionary<string, Border> cards = new Dictionary<string, Border>();
        readonly Queue<Game> queue = new Queue<Game>();
        bool working, started;
        int token;

        public CanRunPage(Window w, Action<string, string, bool> toast)
        {
            W = w; this.toast = toast;
            Root = (FrameworkElement)XamlReader.Parse(Xaml);
            List = F<StackPanel>("List"); HwPick = F<StackPanel>("HwPick"); HwLine = F<TextBlock>("HwLine"); SiteLine = F<TextBlock>("SiteLine");
            ListTitle = F<TextBlock>("ListTitle"); BtnRefresh = F<Button>("BtnRefresh"); BtnHw = F<Button>("BtnHw");
            GpuChips = F<WrapPanel>("GpuChips"); CpuChips = F<WrapPanel>("CpuChips");
            BtnRefresh.Content = IconText("", "Проверить заново");
            BtnHw.Content = IconText("", "Железо определено неверно?");
            HwLine.Text = "Определяю железо…";
            BtnRefresh.Click += (s, e) => { CanRun.ClearVerdicts(); Start(true); };
            BtnHw.Click += (s, e) => ToggleHwPick();
            InitSearch();
        }

        /// Вкладку открыли: показать сохранённое и проверить то, чего ещё нет.
        public void Shown() { if (!started) { started = true; Start(false); } }

        void Start(bool force)
        {
            int my = ++token;
            List.Children.Clear(); cards.Clear(); queue.Clear();
            var games = Store.LoadGames();
            ListTitle.Text = "ВАШИ ИГРЫ · " + games.Count;
            if (games.Count == 0) { List.Children.Add(new TextBlock { Text = "Игр пока нет — добавьте их во вкладке «Игры».", Foreground = (Brush)R["Muted"] }); return; }
            var ready = new List<KeyValuePair<Game, GameVerdict>>();
            foreach (var g in games)
            {
                var c = Card(g); cards[g.Name] = c; List.Children.Add(c);
                var v = force ? null : CanRun.Cached(g);
                if (v != null) ready.Add(new KeyValuePair<Game, GameVerdict>(g, v)); else queue.Enqueue(g);
            }
            Bg.Run(() =>
            {
                if (hw == null) hw = Hardware.Get();   // сначала железо (карточкам нужен объём памяти), потом всё остальное
                string err = null;
                try { CanRun.ResolveHardware(hw); } catch (Exception ex) { err = ex.Message; }
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (my != token) return;
                    ShowHw(err);
                    foreach (var kv in ready) { Border c; if (cards.TryGetValue(kv.Key.Name, out c)) Fill(c, kv.Key, kv.Value); }
                    Pump(my);
                }));
            });
        }

        void ShowHw(string err)
        {
            HwLine.Text = hw.Summary;
            SiteLine.Text = err != null ? "Нет связи с technical.city — проверьте интернет и нажмите «Проверить заново»."
                : "Сравнивается на сайте как: " + (CanRun.SiteGpu != null ? CanRun.SiteGpu.Label : "видеокарта не найдена") + " · " + (CanRun.SiteCpu != null ? CanRun.SiteCpu.Label : "процессор не найден") + " · " + hw.RamGb + " ГБ";
        }

        // по одной игре: сайт не нагружаем, результат появляется по мере готовности
        void Pump(int my)
        {
            if (working || my != token || queue.Count == 0) return;
            working = true;
            var g = queue.Dequeue();
            SetStatus(cards[g.Name], "Проверяю…", (Brush)R["Muted"], null);
            Bg.Run(() =>
            {
                var v = CanRun.Check(g, hw);
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    working = false;
                    if (my != token) return;
                    Border c; if (cards.TryGetValue(g.Name, out c)) Fill(c, g, v);
                    Pump(my);
                }));
            });
        }

        // ---------- поиск любой игры (не только установленной) ----------
        System.Windows.Threading.DispatcherTimer searchTimer; int searchToken;
        void InitSearch()
        {
            var box = F<TextBox>("SearchBox"); var sug = F<WrapPanel>("Suggest");
            searchTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            searchTimer.Tick += (s, e) =>
            {
                searchTimer.Stop();
                var q = box.Text.Trim();
                if (q.Length < 3) { sug.Children.Clear(); return; }
                int my = ++searchToken;
                sug.Children.Clear(); sug.Children.Add(new TextBlock { Text = "Ищу…", Foreground = (Brush)R["Muted"], FontSize = 12.5 });
                Bg.Run(() =>
                {
                    List<string> found; string err = null;
                    try { found = CanRun.SearchGames(q); } catch (Exception ex) { found = new List<string>(); err = ex.Message; }
                    W.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (my != searchToken) return;   // пока искали, запрос поменялся
                        sug.Children.Clear();
                        if (found.Count == 0) { sug.Children.Add(new TextBlock { Text = err != null ? "Нет связи с technical.city" : "На сайте такой игры не нашлось", Foreground = (Brush)R["Muted"], FontSize = 12.5 }); return; }
                        foreach (var name in found)
                        {
                            var b = new Button { Content = name, Style = (Style)R["SmallBtn"], Margin = new Thickness(0, 0, 6, 6) };
                            string n2 = name;
                            b.Click += (s2, e2) => { sug.Children.Clear(); CheckAny(n2); };
                            sug.Children.Add(b);
                        }
                    }));
                });
            };
            box.TextChanged += (s, e) => { searchTimer.Stop(); searchTimer.Start(); };
        }

        /// Проверить игру, найденную поиском: карточка сверху, как у установленных.
        public void CheckAny(string siteName)
        {
            var host = F<StackPanel>("SearchResult"); host.Children.Clear();
            var g = new Game { Name = siteName, AppId = "" };
            CanRun.PickGame(siteName, siteName);
            var card = Card(g); host.Children.Add(card);
            SetStatus(card, "Проверяю…", (Brush)R["Muted"], null);
            Bg.Run(() =>
            {
                if (hw == null) hw = Hardware.Get();
                var v = CanRun.Check(g, hw);
                W.Dispatcher.BeginInvoke(new Action(() => Fill(card, g, v)));
            });
        }

        // ---------- карточка игры ----------
        Border Card(Game g)
        {
            var x = "<Border " + Theme.NS + " Style='{StaticResource OptCard}' Margin='0,0,0,10' Padding='16,14' Cursor='Arrow'><Grid>" +
                "<Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition/></Grid.ColumnDefinitions>" +
                "<Border Width='120' Height='56' CornerRadius='8' ClipToBounds='True' Background='{StaticResource Surface2}' VerticalAlignment='Top' Margin='0,0,16,0'><Image x:Name='Img' Stretch='UniformToFill'/></Border>" +
                "<StackPanel Grid.Column='1'>" +
                "  <DockPanel><Border x:Name='Pill' DockPanel.Dock='Right' CornerRadius='10' Padding='10,3' VerticalAlignment='Top'><TextBlock x:Name='PillText' FontSize='12' FontWeight='SemiBold'/></Border>" +
                "  <TextBlock x:Name='Name' FontWeight='SemiBold' FontSize='15' TextTrimming='CharacterEllipsis' Margin='0,0,10,0'/></DockPanel>" +
                "  <StackPanel x:Name='Body' Margin='0,6,0,0'/>" +
                "</StackPanel></Grid></Border>";
            var card = (Border)XamlReader.Parse(x);
            ((TextBlock)card.FindName("Name")).Text = g.Name;
            var art = Steam.Art(g.AppId, "header.jpg", "capsule_231x87.jpg", "library_hero.jpg");
            if (art != null) try { var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.UriSource = new Uri(art); bi.DecodePixelWidth = 240; bi.EndInit(); ((Image)card.FindName("Img")).Source = bi; } catch { }
            SetStatus(card, "В очереди", (Brush)R["Muted"], null);
            return card;
        }

        static readonly Color Green = Color.FromRgb(0x4B, 0xEA, 0x85), Yellow = Color.FromRgb(0xFF, 0xC4, 0x57), Red = Color.FromRgb(0xFF, 0x5D, 0x62);
        static Color LevelColor(int l) { return l >= 2 ? Green : l == 1 ? Yellow : Red; }

        void SetStatus(Border card, string text, Brush fg, Color? bg)
        {
            var pill = (Border)card.FindName("Pill"); var t = (TextBlock)card.FindName("PillText");
            t.Text = text; t.Foreground = fg;
            pill.Background = bg.HasValue ? new SolidColorBrush(Color.FromArgb(0x26, bg.Value.R, bg.Value.G, bg.Value.B)) : (Brush)R["Surface2"];
        }

        void Fill(Border card, Game g, GameVerdict v)
        {
            var body = (StackPanel)card.FindName("Body"); body.Children.Clear();
            int o = v.Overall;
            if (v.Error != null && v.Candidates.Count == 0) SetStatus(card, "Нет данных", (Brush)R["Muted"], null);
            else if (o < 0 && v.Candidates.Count > 0) SetStatus(card, "Уточните игру", new SolidColorBrush(Yellow), Yellow);
            else if (o < 0) SetStatus(card, v.Source == "steam" ? "Сравните сами" : "Нет оценки", (Brush)R["Muted"], null);
            else SetStatus(card, (o >= 2 ? "Пойдёт" : o == 1 ? "На минимальных" : "Не потянет") + (v.Source == "steam" ? " · примерно" : ""), new SolidColorBrush(LevelColor(o)), LevelColor(o));

            if (v.Error != null && v.Candidates.Count == 0) { Line(body, v.Error, null); }
            Row(body, "Видеокарта", v.Gpu, v.GpuText ?? Req(v.MinGpu, v.RecGpu));
            Row(body, "Процессор", v.Cpu, v.CpuText ?? Req(v.MinCpu, v.RecCpu));
            if (v.MinRam != null || v.RecRam != null)
                Row(body, "Память", v.Ram, hw.RamGb + " ГБ — " + (v.MinRam != null ? "минимум " + v.MinRam : "") + (v.RecRam != null ? (v.MinRam != null ? ", " : "") + "рекомендуется " + v.RecRam : ""));
            if (v.Source == "steam") Line(body, "Игры нет на technical.city — требования из Steam, видеокарту и процессор сравните сами. Оценка приблизительная.", (Brush)R["Muted"]);

            if (v.Fps.Count > 0)
            {
                body.Children.Add(new TextBlock { Text = "Прогноз FPS на вашей видеокарте", FontSize = 12, Foreground = (Brush)R["Muted"], Margin = new Thickness(0, 10, 0, 6) });
                var wp = new WrapPanel();
                foreach (var f in v.Fps)
                {
                    int lo = 0; int.TryParse(new string(f[1].TakeWhile(char.IsDigit).ToArray()), out lo);
                    var col = lo >= 60 ? Green : lo >= 30 ? Yellow : Red;
                    var b = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 8, 8), Background = (Brush)R["Surface2"] };
                    var sp = new StackPanel();
                    sp.Children.Add(new TextBlock { Text = f[0], FontSize = 11, Foreground = (Brush)R["Muted"] });
                    sp.Children.Add(new TextBlock { Text = f[1], FontSize = 15, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(col) });
                    b.Child = sp; wp.Children.Add(b);
                }
                body.Children.Add(wp);
            }

            if (v.Candidates.Count > 0 && v.SiteName == null)
            {
                body.Children.Add(new TextBlock { Text = "На сайте несколько похожих игр — какая ваша?", FontSize = 12.5, Margin = new Thickness(0, 8, 0, 6) });
                var wp = new WrapPanel();
                foreach (var name in v.Candidates)
                {
                    var b = new Button { Content = name, Style = (Style)R["SmallBtn"], Margin = new Thickness(0, 0, 6, 6) };
                    string n2 = name;
                    b.Click += (s, e) => { CanRun.PickGame(g.Name, n2); queue.Enqueue(g); SetStatus(card, "В очереди", (Brush)R["Muted"], null); body.Children.Clear(); Pump(token); };
                    wp.Children.Add(b);
                }
                body.Children.Add(wp);
            }
            else if (v.SiteName != null && v.SiteName != g.Name.Replace("﻿", ""))
                Line(body, "На сайте: «" + v.SiteName + "»", (Brush)R["Muted"]);

            if (v.Url != null)
            {
                var tb = new TextBlock { FontSize = 12, Margin = new Thickness(0, 6, 0, 0) };
                var link = new Hyperlink(new Run(v.Source == "steam" ? "Требования в Steam ↗" : "Подробнее на technical.city ↗")) { Foreground = (Brush)R["Accent"], TextDecorations = null };
                string url = v.Url;
                link.Click += (s, e) => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch { } };
                tb.Inlines.Add(link); body.Children.Add(tb);
            }
        }

        static string Req(string min, string rec)
        {
            if (min == null && rec == null) return null;
            return (min != null ? "минимум: " + min : "") + (rec != null ? (min != null ? " · " : "") + "рекомендуется: " + rec : "");
        }

        void Row(StackPanel host, string what, int level, string text)
        {
            if (text == null) return;
            var dp = new DockPanel { Margin = new Thickness(0, 3, 0, 0) };
            var dot = new TextBlock { Text = level >= 2 ? "✔" : level == 1 ? "◐" : level == 0 ? "✖" : "•", Width = 18, FontWeight = FontWeights.Bold,
                Foreground = level < 0 ? (Brush)R["Muted"] : new SolidColorBrush(LevelColor(level)) };
            dp.Children.Add(dot);
            var tb = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12.5 };
            tb.Inlines.Add(new Run(what + ": ") { FontWeight = FontWeights.SemiBold });
            tb.Inlines.Add(new Run(text));
            dp.Children.Add(tb);
            host.Children.Add(dp);
        }

        static void Line(StackPanel host, string text, Brush fg)
        {
            host.Children.Add(new TextBlock { Text = text, FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = fg ?? (Brush)R["Text"], Margin = new Thickness(0, 4, 0, 0) });
        }

        // ---------- ручной выбор железа на сайте ----------
        void ToggleHwPick()
        {
            if (HwPick.Visibility == Visibility.Visible) { HwPick.Visibility = Visibility.Collapsed; return; }
            HwPick.Visibility = Visibility.Visible;
            GpuChips.Children.Clear(); CpuChips.Children.Clear();
            GpuChips.Children.Add(new TextBlock { Text = "Ищу похожие модели…", Foreground = (Brush)R["Muted"] });
            Bg.Run(() =>
            {
                List<HwChoice> g = new List<HwChoice>(), c = new List<HwChoice>();
                try { if (hw == null) hw = Hardware.Get(); g = CanRun.GpuOptions(hw); c = CanRun.CpuOptions(hw); } catch { }
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    Chips(GpuChips, g, CanRun.SiteGpu, ch => { CanRun.PickGpu(ch); Start(false); });
                    Chips(CpuChips, c, CanRun.SiteCpu, ch => { CanRun.PickCpu(ch); Start(false); });
                }));
            });
        }

        static void Chips(WrapPanel host, List<HwChoice> list, HwChoice cur, Action<HwChoice> pick)
        {
            host.Children.Clear();
            if (list.Count == 0) { host.Children.Add(new TextBlock { Text = "Не удалось загрузить список — нет связи с сайтом.", Foreground = (Brush)R["Muted"] }); return; }
            foreach (var ch in list)
            {
                var rb = new RadioButton { Content = ch.Label, GroupName = host.Name, Style = (Style)R["Seg"], IsChecked = cur != null && cur.Id == ch.Id, Margin = new Thickness(0, 0, 6, 6) };
                var c2 = ch;
                rb.Checked += (s, e) => pick(c2);
                host.Children.Add(rb);
            }
        }

        static FrameworkElement IconText(string glyph, string text)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = glyph, FontFamily = (FontFamily)R["Icons"], FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            return sp;
        }
    }
}
