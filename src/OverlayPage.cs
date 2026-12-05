// GameBoost — вкладка «Оверлей»: какие показатели показывать поверх игры и как.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GameBoost
{
    /// Скриншоты игр из магазина Steam — фон для предпросмотра оверлея. Скачиваются один раз и хранятся в %APPDATA%\GameBoost\shots.
    static class GameShots
    {
        static readonly System.Web.Script.Serialization.JavaScriptSerializer Json = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        static string Dir { get { return System.IO.Path.Combine(Store.Dir, "shots"); } }
        static readonly object lk = new object();

        static GameShots() { System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072; }   // TLS 1.2

        static string Http(string url)
        {
            var r = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
            r.Timeout = 12000; r.ReadWriteTimeout = 20000; r.UserAgent = "GameBoost";
            r.AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate;
            using (var resp = r.GetResponse())
            using (var sr = new System.IO.StreamReader(resp.GetResponseStream(), System.Text.Encoding.UTF8)) return sr.ReadToEnd();
        }

        static string Norm(string s)
        {
            return new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        }

        /// Номер игры в Steam: у игр Steam он уже есть, для своих — ищем в магазине по ТОЧНОМУ названию
        /// (иначе на «Minecraft» нашлась бы «Minecraft Dungeons»). "" — в Steam такой игры нет.
        static string AppId(Game g)
        {
            if (!string.IsNullOrEmpty(g.AppId)) return g.AppId;
            var idFile = System.IO.Path.Combine(Dir, "ids.cfg");
            var key = Norm(g.Name);
            lock (lk)
            {
                if (System.IO.File.Exists(idFile))
                    foreach (var l in System.IO.File.ReadAllLines(idFile, System.Text.Encoding.UTF8))
                    {
                        var p = l.Split('\t'); if (p.Length == 2 && p[0] == key) return p[1];
                    }
            }
            string found = "";
            var d = Json.DeserializeObject(Http("https://store.steampowered.com/api/storesearch/?l=english&cc=US&term=" + Uri.EscapeDataString(g.Name))) as Dictionary<string, object>;
            var items = d != null && d.ContainsKey("items") ? d["items"] as object[] : null;
            if (items != null)
                foreach (Dictionary<string, object> it in items.OfType<Dictionary<string, object>>())
                    if (Norm(Convert.ToString(it["name"])) == key) { found = Convert.ToString(it["id"]); break; }
            lock (lk)
            {
                System.IO.Directory.CreateDirectory(Dir);
                System.IO.File.AppendAllText(idFile, key + "\t" + found + Environment.NewLine, System.Text.Encoding.UTF8);
            }
            return found;
        }

        /// Ссылки на скриншоты игры (до 10). Пустой список — скриншотов нет или нет интернета.
        public static List<string> List(Game g)
        {
            var res = new List<string>();
            var id = AppId(g);
            if (id == "") return res;
            var cache = System.IO.Path.Combine(Dir, id + ".list");
            if (System.IO.File.Exists(cache) && (DateTime.Now - System.IO.File.GetLastWriteTime(cache)).TotalDays < 30)
                return System.IO.File.ReadAllLines(cache).Where(l => l.Length > 0).ToList();
            var d = Json.DeserializeObject(Http("https://store.steampowered.com/api/appdetails?filters=screenshots&appids=" + id)) as Dictionary<string, object>;
            try
            {
                var data = (Dictionary<string, object>)((Dictionary<string, object>)d[id])["data"];
                foreach (Dictionary<string, object> s in ((object[])data["screenshots"]).OfType<Dictionary<string, object>>().Take(10))
                    res.Add(Convert.ToString(s["path_full"]));
            }
            catch { }
            System.IO.Directory.CreateDirectory(Dir);
            System.IO.File.WriteAllLines(cache, res.ToArray());
            return res;
        }

        /// Скачать скриншот (один раз) и вернуть путь к файлу.
        public static string File(string url)
        {
            var name = url.Split('?')[0]; name = name.Substring(name.LastIndexOf('/') + 1);
            var path = System.IO.Path.Combine(Dir, name);
            if (System.IO.File.Exists(path) && new System.IO.FileInfo(path).Length > 0) return path;
            System.IO.Directory.CreateDirectory(Dir);
            var tmp = path + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";   // два одновременных скачивания не мешают друг другу
            using (var wc = new System.Net.WebClient()) { wc.Headers["User-Agent"] = "GameBoost"; wc.DownloadFile(url, tmp); }
            try
            {
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
                System.IO.File.Move(tmp, path);
            }
            catch (System.IO.IOException) { try { System.IO.File.Delete(tmp); } catch { } }   // этот кадр уже скачал соседний поток
            return path;
        }
    }

    class OverlayPage
    {
        const string Xaml = @"
<Grid " + Theme.NS + @">
  <ScrollViewer VerticalScrollBarVisibility='Auto' FocusVisualStyle='{x:Null}' Margin='0,36,0,0'>
    <StackPanel Margin='40,0,40,30'>
      <StackPanel Margin='0,0,150,0'>
        <TextBlock Text='Оверлей в игре' FontFamily='{StaticResource Display}' FontSize='30' FontWeight='Bold'/>
        <TextBlock Foreground='{StaticResource Muted}' Margin='0,4,0,0' TextWrapping='Wrap'
          Text='FPS и датчики поверх игры. «Во время игры» — сам появляется в полноэкранной игре, как бы вы её ни запустили (GameBoost, Steam, ярлык). Показать или скрыть прямо в игре — Ctrl + Shift + F.'/>
      </StackPanel>

      <Border x:Name='AgentBanner' Style='{StaticResource Panel}' Margin='0,18,0,0' BorderBrush='#55FFB547'>
        <DockPanel>
          <Button x:Name='BtnConnect' DockPanel.Dock='Right' Style='{StaticResource AccentSmallBtn}' Height='36' Padding='16,0' Content='Разрешить' VerticalAlignment='Center'/>
          <TextBlock Text='&#xEA18;' FontFamily='{StaticResource Icons}' Foreground='{StaticResource Warn}' FontSize='20' VerticalAlignment='Center' Margin='0,0,14,0'/>
          <TextBlock Foreground='{StaticResource Muted}' TextWrapping='Wrap' VerticalAlignment='Center' Margin='0,0,14,0'
            Text='Чтобы считать FPS и читать температуру процессора, нужно разрешение. Windows спросит один раз — после этого больше не будет.'/>
        </DockPanel>
      </Border>

      <Border Margin='0,20,0,0' CornerRadius='14' Height='250' ClipToBounds='True' BorderBrush='{StaticResource Stroke}' BorderThickness='1'>
        <Grid>
          <Grid.Background>
            <LinearGradientBrush StartPoint='0,0' EndPoint='1,1'><GradientStop Color='#1C2433' Offset='0'/><GradientStop Color='#0D0F14' Offset='1'/></LinearGradientBrush>
          </Grid.Background>
          <Image x:Name='PreviewImg' Stretch='UniformToFill'/>
          <Border Background='#33000000'/>
          <Border x:Name='PreviewSlot' Margin='14'/>
          <Border HorizontalAlignment='Center' VerticalAlignment='Center' Background='#99000000' CornerRadius='8' Padding='12,6'>
            <TextBlock Text='ПРЕДПРОСМОТР' Foreground='#CCFFFFFF' FontWeight='SemiBold' FontSize='12'/>
          </Border>
        </Grid>
      </Border>
      <DockPanel Margin='2,10,0,0'>
        <Button x:Name='BtnShot' DockPanel.Dock='Right' Style='{StaticResource SmallBtn}' VerticalAlignment='Center'/>
        <TextBlock x:Name='ShotInfo' Foreground='{StaticResource Muted}' FontSize='12' VerticalAlignment='Center' TextTrimming='CharacterEllipsis'/>
      </DockPanel>

      <DockPanel Margin='0,24,0,10'>
        <Button x:Name='BtnTest' DockPanel.Dock='Right' Style='{StaticResource SmallBtn}' VerticalAlignment='Bottom'/>
        <TextBlock Text='КОГДА ПОКАЗЫВАТЬ' Style='{StaticResource Section}' VerticalAlignment='Bottom'/>
      </DockPanel>
      <WrapPanel x:Name='ShowSeg'/>

      <TextBlock Text='ПОКАЗАТЕЛИ — ВКЛЮЧАЙТЕ ЛЮБЫЕ' Style='{StaticResource Section}' Margin='0,22,0,10'/>
      <UniformGrid x:Name='Metrics' Columns='4' Margin='-5,0'/>

      <TextBlock Text='ВНЕШНИЙ ВИД' Style='{StaticResource Section}' Margin='0,22,0,10'/>
      <Border Style='{StaticResource Panel}'>
        <Grid>
          <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='24'/><ColumnDefinition/></Grid.ColumnDefinitions>
          <StackPanel x:Name='LookLeft'/>
          <StackPanel x:Name='LookRight' Grid.Column='2'/>
        </Grid>
      </Border>

      <TextBlock Text='ПРОВЕРКА ТОЧНОСТИ FPS' Style='{StaticResource Section}' Margin='0,22,0,10'/>
      <Border Style='{StaticResource Panel}'>
        <StackPanel>
          <DockPanel>
            <Button x:Name='BtnBench' DockPanel.Dock='Right' Style='{StaticResource AccentSmallBtn}' Height='36' Padding='16,0' VerticalAlignment='Center'/>
            <TextBlock x:Name='BenchInfo' Foreground='{StaticResource Muted}' FontSize='12.5' TextWrapping='Wrap' VerticalAlignment='Center' Margin='0,0,14,0'/>
          </DockPanel>
          <Grid x:Name='BenchTable' Margin='0,14,0,0' Visibility='Collapsed'/>
          <TextBlock x:Name='BenchVerdict' FontWeight='SemiBold' FontSize='13.5' Margin='0,12,0,0' TextWrapping='Wrap' Visibility='Collapsed'/>
        </StackPanel>
      </Border>

      <TextBlock Foreground='{StaticResource Muted}' FontSize='12' Margin='0,14,0,0' TextWrapping='Wrap'
        Text='Оверлей — отдельное прозрачное окно поверх игры, в саму игру ничего не внедряется (безопасно для античитов). Виден в оконном режиме и в режиме «Полный экран без рамки». В эксклюзивном полноэкранном режиме некоторых игр может быть не виден. FPS считается как в Fraps — по моментам вывода кадров, цифры обновляются раз в секунду; для игр на DirectX 9, 10, 11 и 12.'/>
    </StackPanel>
  </ScrollViewer>
</Grid>";

        public FrameworkElement Root;
        readonly Window W;
        readonly Action<string, string, bool> toast;
        Border PreviewSlot, AgentBanner; Image PreviewImg; Button BtnTest, BtnConnect;
        UniformGrid Metrics; WrapPanel ShowSeg; StackPanel LookLeft, LookRight;
        static ResourceDictionary R { get { return Application.Current.Resources; } }
        OverlaySettings S { get { return Overlay.S; } }
        int seg;

        public OverlayPage(Window w, Action<string, string, bool> toast)
        {
            W = w; this.toast = toast;
            Root = (FrameworkElement)XamlReader.Parse(Xaml);
            PreviewSlot = (Border)Root.FindName("PreviewSlot"); PreviewImg = (Image)Root.FindName("PreviewImg");
            AgentBanner = (Border)Root.FindName("AgentBanner"); BtnTest = (Button)Root.FindName("BtnTest"); BtnConnect = (Button)Root.FindName("BtnConnect");
            Metrics = (UniformGrid)Root.FindName("Metrics"); ShowSeg = (WrapPanel)Root.FindName("ShowSeg");
            LookLeft = (StackPanel)Root.FindName("LookLeft"); LookRight = (StackPanel)Root.FindName("LookRight");

            // фон предпросмотра — скриншот выбранной игры (см. SetGame)
            ShotInfo = (TextBlock)Root.FindName("ShotInfo"); BtnShot = (Button)Root.FindName("BtnShot");
            BtnShot.Content = IconText("", "Другой кадр");
            BtnShot.Click += (s, e) => { if (shots.Count > 1) { shotIdx = (shotIdx + 1) % shots.Count; ShowShot(); } };
            BtnShot.Visibility = Visibility.Collapsed;
            ShotInfo.Text = "Выберите игру слева — фоном станет кадр из неё";

            Seg(ShowSeg, new[] { "Во время игры", "Всегда", "Выключен" }, new[] { "game", "always", "off" }, () => S.Show, v => S.Show = v, false);

            foreach (var m in OverlaySettings.Metrics) Metrics.Children.Add(MetricCard(m[0], m[1], m[2]));

            Label(LookLeft, "Угол экрана");
            var cornerPanel = new WrapPanel(); LookLeft.Children.Add(cornerPanel);
            Seg(cornerPanel, new[] { "↖ Слева сверху", "↗ Справа сверху", "↙ Слева снизу", "↘ Справа снизу" }, new[] { "0", "1", "2", "3" }, () => S.Corner.ToString(), v => S.Corner = int.Parse(v), true);
            Label(LookLeft, "Расположение", 12);
            var layout = new WrapPanel(); LookLeft.Children.Add(layout);
            Seg(layout, new[] { "В строку", "Столбиком" }, new[] { "0", "1" }, () => S.Vertical ? "1" : "0", v => S.Vertical = v == "1", true);

            Label(LookRight, "Размер");
            var size = new WrapPanel(); LookRight.Children.Add(size);
            Seg(size, new[] { "Маленький", "Средний", "Крупный" }, new[] { "0", "1", "2" }, () => S.Size.ToString(), v => S.Size = int.Parse(v), true);
            var op = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            var opVal = new TextBlock { Foreground = (Brush)R["Accent"], FontWeight = FontWeights.SemiBold };
            DockPanel.SetDock(opVal, Dock.Right); op.Children.Add(opVal);
            op.Children.Add(new TextBlock { Text = "Затемнение фона", FontSize = 13 });
            LookRight.Children.Add(op);
            var sl = new Slider { Style = (Style)R["GSlider"], Minimum = 0, Maximum = 100, TickFrequency = 5, Value = S.Opacity, Margin = new Thickness(0, 6, 0, 0) };
            opVal.Text = S.Opacity + "%";
            sl.ValueChanged += (s, e) => { S.Opacity = (int)sl.Value; opVal.Text = S.Opacity + "%"; Changed(); };
            LookRight.Children.Add(sl);

            BtnTest.Content = IconText("", "Показать на экране 10 секунд");
            BtnTest.Click += (s, e) =>
            {
                Overlay.Preview(10);
                toast("", "Оверлей показан в углу экрана на 10 секунд", false);
            };
            BtnConnect.Click += (s, e) =>
            {
                BtnConnect.IsEnabled = false;
                new Thread(() =>
                {
                    bool ok = Agent.Ensure();
                    W.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        BtnConnect.IsEnabled = true; UpdateBanner();
                        toast(ok ? "" : "", ok ? "Подключено: FPS и температуры работают" : "Без разрешения FPS считать нельзя", !ok);
                    }));
                }) { IsBackground = true }.Start();
            };
            InitBench();
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            t.Tick += (s, e) => UpdateBanner();
            t.Start();
            UpdateBanner();
            Refresh();
        }

        // ---------- проверка точности FPS ----------
        Button BtnBench; TextBlock BenchInfo, BenchVerdict; Grid BenchTable;
        System.Diagnostics.Process bench; System.Windows.Threading.DispatcherTimer benchTimer; DateTime benchStart;
        static string BenchFile { get { return System.IO.Path.Combine(Store.Dir, "fpsbench.result"); } }
        const string BenchHint = "GameBoost откроет тестовое окно DirectX 11, которое выводит кадры с точно заданной частотой, и сравнит, сколько кадров было на самом деле, с тем, что насчитал счётчик. ";

        void InitBench()
        {
            BtnBench = (Button)Root.FindName("BtnBench"); BenchInfo = (TextBlock)Root.FindName("BenchInfo");
            BenchVerdict = (TextBlock)Root.FindName("BenchVerdict"); BenchTable = (Grid)Root.FindName("BenchTable");
            BtnBench.Content = IconText("", "Проверить точность FPS");
            BenchInfo.Text = BenchHint + "Займёт около " + FpsBench.TotalSeconds + " секунд.";
            // результат прошлой проверки
            try
            {
                if (System.IO.File.Exists(BenchFile))
                {
                    string ph, err; bool done; List<BenchResult> res;
                    FpsBench.Parse(System.IO.File.ReadAllText(BenchFile), out ph, out res, out err, out done);
                    if (done && res.Count > 0) { ShowBench(res); BenchInfo.Text = "Последняя проверка: " + System.IO.File.GetLastWriteTime(BenchFile).ToString("dd.MM.yyyy HH:mm") + ". Можно повторить, например, после обновления драйверов."; }
                }
            }
            catch { }
            BtnBench.Click += (s, e) => StartBench();
        }

        void StartBench()
        {
            if (bench != null) return;
            if (!Agent.Connected) { toast("", "Сначала нажмите «Разрешить» вверху — без службы-помощника FPS не считается", true); return; }
            try { System.IO.File.Delete(BenchFile); } catch { }
            try { bench = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Shortcut.ExePath, "--fpsbench \"" + BenchFile + "\"") { UseShellExecute = false }); }
            catch (Exception ex) { toast("", "Не удалось запустить проверку: " + ex.Message, true); return; }
            benchStart = DateTime.Now;
            BtnBench.IsEnabled = false; BenchTable.Visibility = BenchVerdict.Visibility = Visibility.Collapsed;
            BenchInfo.Text = "Запускаю тестовое окно…";
            benchTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            benchTimer.Tick += (s, e) => PollBench();
            benchTimer.Start();
        }

        void PollBench()
        {
            string text = null;
            try { if (System.IO.File.Exists(BenchFile)) using (var fs = new System.IO.FileStream(BenchFile, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete)) using (var sr = new System.IO.StreamReader(fs)) text = sr.ReadToEnd(); } catch { }
            string ph, err; bool done; List<BenchResult> res;
            FpsBench.Parse(text, out ph, out res, out err, out done);
            int left = Math.Max(0, FpsBench.TotalSeconds - (int)(DateTime.Now - benchStart).TotalSeconds);
            if (ph != null) BenchInfo.Text = ph + " · осталось около " + left + " с. Не закрывайте тестовое окно.";
            if (res.Count > 0) ShowBench(res);
            bool exited = bench.HasExited;
            if (!exited && !done && err == null) return;
            benchTimer.Stop(); bench.Dispose(); bench = null; BtnBench.IsEnabled = true;
            if (err != null) { BenchInfo.Text = "Проверка не прошла: " + err; toast("", "Проверка точности: " + err, true); return; }
            if (!done) { BenchInfo.Text = "Проверку прервали (окно закрыли). Можно запустить снова."; return; }
            BenchInfo.Text = "Готово · " + DateTime.Now.ToString("HH:mm") + ". " + BenchHint;
            toast("", "Проверка точности FPS завершена", false);
        }

        void ShowBench(List<BenchResult> res)
        {
            var g = BenchTable; g.Children.Clear(); g.ColumnDefinitions.Clear(); g.RowDefinitions.Clear();
            foreach (var w in new[] { 1.6, 1.3, 1.3, 1.3, 1.0 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });
            Action<int, int, string, Brush, bool> cell = (row, col, text, brush, bold) =>
            {
                var tb = new TextBlock { Text = text, FontSize = 12.5, Margin = new Thickness(0, 5, 8, 5), TextWrapping = TextWrapping.Wrap,
                    Foreground = brush ?? (Brush)R["Text"], FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };
                Grid.SetRow(tb, row); Grid.SetColumn(tb, col); g.Children.Add(tb);
            };
            g.RowDefinitions.Add(new RowDefinition());
            var head = new[] { "Тест", "FPS: на деле → GameBoost", "Кадр, мс", "1% low", "Расхождение" };
            for (int i = 0; i < head.Length; i++) cell(0, i, head[i], (Brush)R["Muted"], false);
            var ci = CultureInfo.InvariantCulture;
            for (int r = 0; r < res.Count; r++)
            {
                var x = res[r]; int row = r + 1;
                g.RowDefinitions.Add(new RowDefinition());
                cell(row, 0, x.Name, null, true);
                cell(row, 1, x.TrueFps.ToString("0.0", ci) + " → " + x.GbFps.ToString("0.0", ci), null, false);
                cell(row, 2, x.TrueFt.ToString("0.00", ci) + " → " + x.GbFt.ToString("0.00", ci), null, false);
                cell(row, 3, x.TrueLow.ToString("0", ci) + " → " + x.GbLow.ToString("0", ci), null, false);
                double wst = x.Worst;
                cell(row, 4, (x.GbFps <= 0 ? "нет данных" : wst.ToString("0.0", ci) + "%"), new SolidColorBrush(x.GbFps <= 0 || wst > 5 ? OverlayView.Red : wst > 2 ? OverlayView.Yellow : OverlayView.Green), true);
            }
            g.Visibility = Visibility.Visible;
            if (res.Count < FpsBench.Phases.Length) { BenchVerdict.Visibility = Visibility.Collapsed; return; }
            double worst = res.Max(x => x.GbFps <= 0 ? 100 : x.Worst);
            BenchVerdict.Text = worst <= 2 ? "✔ Точность отличная: расхождение со счётом настоящих кадров не больше " + worst.ToString("0.0", ci) + "%."
                : worst <= 5 ? "Точность хорошая: расхождение до " + worst.ToString("0.0", ci) + "%. Обычно так бывает, если во время проверки компьютер был занят чем-то ещё."
                : "Расхождение " + worst.ToString("0", ci) + "% — больше нормы. Закройте тяжёлые программы и повторите; если не поможет — напишите в «Ошибки» на GitHub.";
            BenchVerdict.Foreground = new SolidColorBrush(worst <= 2 ? OverlayView.Green : worst <= 5 ? OverlayView.Yellow : OverlayView.Red);
            BenchVerdict.Visibility = Visibility.Visible;
        }

        // ---------- фон предпросмотра: кадр из выбранной игры ----------
        TextBlock ShotInfo; Button BtnShot;
        Game shotGame; List<string> shots = new List<string>(); int shotIdx, shotToken;

        static ImageSource LoadImg(string path)
        {
            try { var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.UriSource = new Uri(path); bi.DecodePixelWidth = 1400; bi.EndInit(); bi.Freeze(); return bi; }
            catch { return null; }
        }

        /// Выбрали игру (в списке слева) — показать её кадр. Без интернета — обложка из Steam, если она есть.
        public void SetGame(Game g)
        {
            if (g == null || (g == shotGame && shots.Count > 0)) return;   // без кадров (не было интернета) — пробуем снова
            shotGame = g; shots = new List<string>(); shotIdx = 0;
            int token = ++shotToken;
            BtnShot.Visibility = Visibility.Collapsed;
            ShotInfo.Text = "Ищу кадры из «" + g.Name + "»…";
            var hero = Steam.Art(g.AppId, "library_hero.jpg");
            Bg.Run(() =>
            {
                var local = hero == null ? null : LoadImg(hero);
                W.Dispatcher.BeginInvoke(new Action(() => { if (token == shotToken) SetImg(local); }));
                List<string> list = null;
                try { list = GameShots.List(g); } catch { }
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (token != shotToken) return;
                    if (list != null && list.Count > 0) { shots = list; ShowShot(); }
                    else ShotInfo.Text = list == null
                        ? "«" + g.Name + "»: нет интернета — " + (local != null ? "показана обложка" : "кадры появятся, когда он будет")
                        : "«" + g.Name + "»: скриншотов в Steam нет — " + (local != null ? "показана обложка" : "показан простой фон");
                }));
            });
        }

        void ShowShot()
        {
            int token = shotToken, idx = shotIdx; var url = shots[idx]; var g = shotGame;
            BtnShot.Visibility = shots.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
            ShotInfo.Text = "Пример: «" + g.Name + "» · кадр " + (idx + 1) + " из " + shots.Count + " · загружаю…";
            Bg.Run(() =>
            {
                ImageSource img = null;
                try { img = LoadImg(GameShots.File(url)); } catch { }
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (token != shotToken || idx != shotIdx) return;
                    if (img != null) SetImg(img);
                    ShotInfo.Text = "Пример: «" + g.Name + "» · кадр " + (idx + 1) + " из " + shots.Count + (img == null ? " · не загрузился" : "");
                }));
            });
        }

        void SetImg(ImageSource img)
        {
            PreviewImg.Source = img;
            if (img != null) PreviewImg.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300)));
        }

        void UpdateBanner() { AgentBanner.Visibility = Agent.Connected || !S.NeedsAgent ? Visibility.Collapsed : Visibility.Visible; }

        void Changed() { Overlay.Apply(); Refresh(); UpdateBanner(); }

        void Refresh()
        {
            var view = OverlayView.Build(S, OverlayView.Sample());
            view.HorizontalAlignment = S.Corner == 1 || S.Corner == 3 ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            view.VerticalAlignment = S.Corner >= 2 ? VerticalAlignment.Bottom : VerticalAlignment.Top;
            PreviewSlot.Child = view;
        }

        static FrameworkElement IconText(string glyph, string text)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = glyph, FontFamily = (FontFamily)R["Icons"], FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            return sp;
        }

        static void Label(StackPanel host, string text, double top = 0)
        {
            host.Children.Add(new TextBlock { Text = text, FontSize = 13, Margin = new Thickness(0, top, 0, 6) });
        }

        void Seg(Panel host, string[] labels, string[] values, Func<string> get, Action<string> set, bool small)
        {
            string group = "ov" + (seg++);
            for (int i = 0; i < labels.Length; i++)
            {
                var rb = new RadioButton { Content = labels[i], GroupName = group, Style = (Style)R["Seg"], Tag = values[i], IsChecked = get() == values[i] };
                if (!small) { rb.Padding = new Thickness(6, 2, 6, 2); rb.FontSize = 13; }
                rb.Checked += (s, e) => { set((string)((RadioButton)s).Tag); Changed(); };
                host.Children.Add(rb);
            }
        }

        Border MetricCard(string id, string title, string desc)
        {
            var x = "<Border " + Theme.NS + " Style='{StaticResource OptCard}' Margin='5' Padding='14,12'><Grid>" +
                "<Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
                "<StackPanel Margin='0,0,10,0'><TextBlock x:Name='T' FontWeight='SemiBold' FontSize='13.5'/>" +
                "<TextBlock x:Name='D' Foreground='{StaticResource Muted}' FontSize='11.5' Margin='0,2,0,0' TextWrapping='Wrap'/></StackPanel>" +
                "<CheckBox x:Name='Sw' Grid.Column='1' Style='{StaticResource Switch}' VerticalAlignment='Top' IsHitTestVisible='False'/>" +
                "</Grid></Border>";
            var card = (Border)XamlReader.Parse(x);
            ((TextBlock)card.FindName("T")).Text = title;
            ((TextBlock)card.FindName("D")).Text = desc;
            var sw = (CheckBox)card.FindName("Sw");
            sw.IsChecked = S.On.Contains(id);
            Action paint = () => card.BorderBrush = sw.IsChecked == true ? new SolidColorBrush(Color.FromArgb(0x70, 0x3D, 0xDC, 0x84)) : (Brush)R["Stroke"];
            paint();
            card.MouseLeftButtonUp += (s, e) =>
            {
                sw.IsChecked = sw.IsChecked != true;
                if (sw.IsChecked == true) S.On.Add(id); else S.On.Remove(id);
                paint(); Changed();
            };
            return card;
        }
    }
}
