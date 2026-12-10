// Gula Fast — вкладка «Тест ПК»: нагрузочные тесты, температуры и стабильность под нагрузкой, оценка в баллах и советы по замене деталей.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;

namespace GameBoost
{
    class TestRun
    {
        public long When;
        public int Ver;        // 2 — новая сцена теста видеокарты (Gula Fast 3.0); у старых результатов 0
        public string Hw;
        public Dictionary<string, double> V = new Dictionary<string, double>();   // cpu1, cpuN, gpufps, gpures, memcopy, memlat, diskread, diskwrite, disk4k
        public string GpuName, DiskDrive;
        public Stab Cpu, Gpu;
        public List<string> Skipped = new List<string>();
    }
    class Stab { public double Drop, ClockDrop; public int MaxTemp = -1, StartMhz, EndMhz; public bool Overheat, Stopped; public string Note; }
    class Advice { public int Level; public string Part, Text; }

    static class PcScore
    {
        // Шкала Gula Fast: 1000 баллов — игровой ноутбук 2021 года (Core i5-11400H, GeForce RTX 3050 Laptop 4 ГБ, 16 ГБ DDR4-3200 в два канала, NVMe SSD).
        // Это значения этих тестов на нём; больше — быстрее во столько же раз.
        public const double Cpu1 = 6850, CpuN = 65700, Gpu720 = 482, Gpu1080 = 225, MemCopy = 19.2, MemLat = 108, DiskRead = 2430, Disk4k = 12850;
        const double OldGpu720 = 329, OldGpu1080 = 148;   // сцена теста видеокарты до версии 3.0 — для старых сохранённых результатов
        public const string Scale = "4 звезды — примерно игровой ноутбук 2021 года (Core i5-11400H, RTX 3050 Laptop, 16 ГБ DDR4-3200, NVMe SSD). 5 звёзд — топовый игровой ПК. Это оценка Gula Fast, а не других бенчмарков.";

        static double G(TestRun r, string k) { double v; return r.V.TryGetValue(k, out v) ? v : -1; }

        public static int CpuPts(TestRun r) { double a = G(r, "cpu1"), b = G(r, "cpuN"); return a <= 0 || b <= 0 ? -1 : (int)Math.Round(1000 * (0.3 * a / Cpu1 + 0.7 * b / CpuN)); }
        public static int GpuPts(TestRun r)
        {
            double f = G(r, "gpufps"), res = G(r, "gpures");
            bool v2 = r.Ver >= 2;
            return f <= 0 ? -1 : (int)Math.Round(1000 * f / (res >= 1080 ? (v2 ? Gpu1080 : OldGpu1080) : (v2 ? Gpu720 : OldGpu720)));
        }
        public static int RamPts(TestRun r) { double c = G(r, "memcopy"), l = G(r, "memlat"); return c <= 0 || l <= 0 ? -1 : (int)Math.Round(1000 * (0.7 * c / MemCopy + 0.3 * MemLat / l)); }
        public static int DiskPts(TestRun r) { double a = G(r, "diskread"), b = G(r, "disk4k"); return a <= 0 || b <= 0 ? -1 : (int)Math.Round(1000 * (0.5 * a / DiskRead + 0.5 * b / Disk4k)); }

        /// Итог: взвешенное среднее геометрическое по пройденным тестам (видеокарта 40%, процессор 30%, память 15%, диск 15%).
        public static int Total(TestRun r)
        {
            var parts = new[] { Tuple.Create(GpuPts(r), 0.40), Tuple.Create(CpuPts(r), 0.30), Tuple.Create(RamPts(r), 0.15), Tuple.Create(DiskPts(r), 0.15) }.Where(p => p.Item1 > 0).ToList();
            if (parts.Count == 0) return -1;
            double w = parts.Sum(p => p.Item2), lg = parts.Sum(p => p.Item2 * Math.Log(p.Item1));
            return (int)Math.Round(Math.Exp(lg / w));
        }

        /// Звёзды из баллов: от 1 до 5 с шагом в ползвезды (границы согласованы с подписями ниже).
        public static double Stars(int pts)
        {
            int[] edge = { 200, 350, 500, 650, 800, 950, 1100, 1600 };
            double[] st = { 1, 1.5, 2, 2.5, 3, 3.5, 4, 4.5 };
            for (int i = 0; i < edge.Length; i++) if (pts < edge[i]) return st[i];
            return 5;
        }
        public static string StarsText(int pts) { return Stars(pts).ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("ru-RU")) + " из 5"; }

        public static string Label(int pts)
        {
            return pts >= 1600 ? "Топовый игровой ПК" : pts >= 1100 ? "Мощный игровой ПК" : pts >= 800 ? "Хороший игровой ПК" : pts >= 500 ? "Средний: новые игры на низких–средних" : "Слабый для современных игр";
        }

        /// «в 2 из 13 игр — только минимальные настройки» / «во всех 13 проверенных играх — рекомендуемые».
        static string GamesPhrase(int min, int no, int total)
        {
            if (min == 0 && no == 0) return "во всех " + total + " проверенных играх тянет рекомендуемые настройки";
            var p = new List<string>();
            if (no > 0) p.Add("не тянет " + no + " из " + total + " игр");
            if (min > 0) p.Add("в " + min + " из " + total + " игр — только минимальные настройки");
            return string.Join(", ", p);
        }

        /// Советы: что заменить, о чём задуматься, что в порядке.
        public static List<Advice> Advise(TestRun r, HwInfo h)
        {
            var a = new List<Advice>();
            int cpu = CpuPts(r), gpu = GpuPts(r), ram = RamPts(r), disk = DiskPts(r);
            // что говорят проверки игр во вкладке «Пойдёт игра»
            var verdicts = Store.LoadGames().Select(CanRun.Cached).Where(v => v != null && v.Source == "tc").ToList();
            int gMin = verdicts.Count(v => v.Gpu == 1), gNo = verdicts.Count(v => v.Gpu == 0), cMin = verdicts.Count(v => v.Cpu == 1), cNo = verdicts.Count(v => v.Cpu == 0), rLow = verdicts.Count(v => v.Ram >= 0 && v.Ram < 2);
            string games = verdicts.Count > 0 ? " (по проверке ваших игр: " : null;

            // видеокарта
            if (gpu > 0 || verdicts.Count > 0)
            {
                int lvl = gNo > 0 || (gpu > 0 && gpu < 500) ? 2 : gMin > 0 || (gpu > 0 && gpu < 850) ? 1 : 0;
                string why = (gpu > 0 ? "тест: " + StarsText(gpu) : "") + (verdicts.Count > 0 ? (gpu > 0 ? "; " : "") + GamesPhrase(gMin, gNo, verdicts.Count) : "");
                a.Add(new Advice { Level = lvl, Part = "Видеокарта " + h.Gpu, Text = lvl == 0 ? "Справляется со всеми проверенными играми (" + why + ")."
                    : (lvl == 2 ? "Главное слабое место для игр" : "Новым тяжёлым играм уже не хватает") + " (" + why + "). " +
                      (h.Laptop ? "В ноутбуке видеокарту не заменить: играйте на средних/низких настройках с DLSS/FSR, а для апгрейда — только новый ноутбук." : "Замена видеокарты даст самый большой прирост FPS.") });
            }
            // процессор
            if (cpu > 0 || verdicts.Count > 0)
            {
                bool neck = cpu > 0 && gpu > 0 && cpu < 0.65 * gpu;
                int lvl = cNo > 0 || (cpu > 0 && cpu < 500) ? 2 : cMin > 0 || neck || (cpu > 0 && cpu < 800) ? 1 : 0;
                string why = (cpu > 0 ? "тест: " + StarsText(cpu) : "") + (verdicts.Count > 0 ? (cpu > 0 ? "; " : "") + GamesPhrase(cMin, cNo, verdicts.Count) : "");
                a.Add(new Advice { Level = lvl, Part = "Процессор " + h.Cpu, Text = lvl == 0 ? "Мощности хватает (" + why + ")."
                    : (neck ? "Слабее видеокарты — будет её ограничивать в играх" : "Начинает не хватать в новых играх") + " (" + why + "). " +
                      (h.Laptop ? "В ноутбуке процессор не заменить; помогает режим «Игра» и закрытие фоновых программ." : "Можно заменить процессор (проверьте совместимость с материнской платой).") });
            }
            // память
            if (h.RamGb > 0)
            {
                if (h.RamGb < 16) a.Add(new Advice { Level = 2, Part = "Оперативная память " + h.RamGb + " ГБ", Text = "Для современных игр нужно 16 ГБ — добавьте память: это недорого и сильно уменьшает фризы." });
                else if (h.RamSticks == 1 && h.RamSlots >= 2) a.Add(new Advice { Level = 2, Part = "Оперативная память: одна планка", Text = "Память работает в одноканальном режиме. Вторая такая же планка в свободный слот даёт до +20–30% FPS в играх, упирающихся в процессор." });
                else if (h.RamGb < 32 && rLow > 0) a.Add(new Advice { Level = 1, Part = "Оперативная память " + h.RamGb + " ГБ", Text = "В " + rLow + " играх рекомендуют больше памяти — задумайтесь о 32 ГБ." + (h.RamSlots > h.RamSticks ? " Есть свободный слот." : " Слоты заняты — менять придётся комплект.") });
                else a.Add(new Advice { Level = 0, Part = "Оперативная память " + h.RamGb + " ГБ" + (h.RamMhz > 0 ? " " + h.RamMhz + " МГц" : ""), Text = "Объёма хватает" + (h.RamSticks >= 2 ? ", работает в двухканальном режиме" : "") + (ram > 0 ? " (тест: " + StarsText(ram) + ")." : ".") });
            }
            // диск
            if (h.DiskKind == "HDD") a.Add(new Advice { Level = 2, Part = "Системный диск — HDD", Text = "Обычный жёсткий диск — главная причина долгих загрузок и подтормаживаний. Замена на SSD — самый заметный апгрейд за свои деньги." });
            else if (disk > 0 && disk < 250) a.Add(new Advice { Level = 1, Part = "Системный диск " + h.DiskKind, Text = "Диск медленный для игр (тест: " + StarsText(disk) + ") — задумайтесь о NVMe SSD для игр." });
            else if (h.DiskKind != "") a.Add(new Advice { Level = 0, Part = "Системный диск " + h.DiskKind, Text = "Быстрый — загрузки не тормозят" + (disk > 0 ? " (тест: " + StarsText(disk) + ")." : ".") });
            // охлаждение
            var hot = new[] { r.Cpu, r.Gpu }.Where(s => s != null && (s.Overheat || s.Drop >= 0.07 || s.Stopped)).ToList();
            if (hot.Count > 0)
                a.Add(new Advice { Level = hot.Any(s => s.Stopped || s.Overheat) ? 2 : 1, Part = "Охлаждение", Text = "Под нагрузкой " + string.Join("; ", hot.Select(s => s.Note)) + ". " +
                    (h.Laptop ? "Почистите ноутбук от пыли и замените термопасту, ставьте его на твёрдую поверхность или охлаждающую подставку; в играх включайте режим «Игра» (вентиляторы на максимум)."
                              : "Почистите корпус и кулеры от пыли, замените термопасту, проверьте вентиляторы корпуса.") });
            else if (r.Cpu != null || r.Gpu != null)
                a.Add(new Advice { Level = 0, Part = "Охлаждение", Text = "Под нагрузкой частоты держатся, перегрева нет." });
            return a.OrderByDescending(x => x.Level).ToList();
        }
    }

    class PcTestPage
    {
        const string Xaml = @"
<Grid " + Theme.NS + @">
  <ScrollViewer x:Name='Scroll' VerticalScrollBarVisibility='Auto' FocusVisualStyle='{x:Null}' Margin='0,36,0,0'>
    <StackPanel Margin='40,0,40,30'>
      <StackPanel Margin='0,0,150,0'>
        <TextBlock Text='Тест ПК' FontFamily='{StaticResource Display}' FontSize='30' FontWeight='Bold'/>
        <TextBlock Foreground='{StaticResource Muted}' Margin='0,4,0,0' TextWrapping='Wrap'
          Text='Нагрузочный тест процессора и видеокарты с температурами, скорость памяти и диска, стабильность под нагрузкой и итоговая оценка — с советами, что стоит заменить.'/>
      </StackPanel>

      <TextBlock Text='ЧТО ПРОВЕРИТЬ' Style='{StaticResource Section}' Margin='0,22,0,10'/>
      <UniformGrid x:Name='Picks' Columns='3' Margin='-5,0'/>
      <Border Style='{StaticResource Panel}' Margin='0,10,0,0'>
        <StackPanel>
          <Grid>
            <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='24'/><ColumnDefinition/></Grid.ColumnDefinitions>
            <StackPanel><TextBlock Text='Качество теста видеокарты' FontSize='13' Margin='0,0,0,6'/><WrapPanel x:Name='ResSeg'/></StackPanel>
            <StackPanel Grid.Column='2'><TextBlock Text='Длительность нагрузки' FontSize='13' Margin='0,0,0,6'/><WrapPanel x:Name='DurSeg'/></StackPanel>
          </Grid>
          <TextBlock x:Name='Warn' Foreground='{StaticResource Muted}' FontSize='12' TextWrapping='Wrap' Margin='0,12,0,0'/>
          <DockPanel Margin='0,14,0,0'>
            <Button x:Name='BtnStart' DockPanel.Dock='Left' Style='{StaticResource AccentSmallBtn}' Height='40' Padding='22,0'/>
            <TextBlock x:Name='StartInfo' Foreground='{StaticResource Muted}' FontSize='12.5' VerticalAlignment='Center' Margin='14,0,0,0' TextWrapping='Wrap'/>
          </DockPanel>
        </StackPanel>
      </Border>

      <Border x:Name='Live' Style='{StaticResource Panel}' Margin='0,14,0,0' Visibility='Collapsed'>
        <StackPanel>
          <DockPanel><TextBlock x:Name='LiveSec' DockPanel.Dock='Right' Foreground='{StaticResource Muted}'/><TextBlock x:Name='LiveStep' FontWeight='SemiBold' FontSize='14'/></DockPanel>
          <ProgressBar x:Name='LiveBar' Height='6' Margin='0,10,0,12' Maximum='1' Foreground='{StaticResource Accent}' Background='{StaticResource Surface2}' BorderThickness='0'/>
          <UniformGrid x:Name='LiveTiles' Columns='5'/>
          <WrapPanel x:Name='GraphLegend' Margin='0,14,0,6'/>
          <Border Height='190' CornerRadius='10' Background='{StaticResource Surface2}' ClipToBounds='True'>
            <Grid x:Name='GraphHost' Margin='10'/>
          </Border>
        </StackPanel>
      </Border>

      <ContentControl x:Name='PeriphHost'/>
      <StackPanel x:Name='Results' Visibility='Collapsed'>
        <TextBlock Text='РЕЗУЛЬТАТ' Style='{StaticResource Section}' Margin='0,22,0,10'/>
        <Border Style='{StaticResource Panel}'>
          <StackPanel>
            <DockPanel>
              <StackPanel DockPanel.Dock='Left' Margin='0,0,24,0'>
                <ContentControl x:Name='Total'/>
                <TextBlock x:Name='TotalNum' Foreground='{StaticResource Muted}' FontSize='12' Margin='2,2,0,0'/>
              </StackPanel>
              <StackPanel VerticalAlignment='Center'>
                <TextBlock x:Name='TotalLabel' FontSize='18' FontWeight='SemiBold'/>
                <TextBlock x:Name='TotalHw' Foreground='{StaticResource Muted}' FontSize='12' TextWrapping='Wrap' Margin='0,4,0,0'/>
              </StackPanel>
            </DockPanel>
            <StackPanel x:Name='Parts' Margin='0,16,0,0'/>
            <TextBlock x:Name='ScaleNote' Foreground='{StaticResource Muted}' FontSize='11.5' TextWrapping='Wrap' Margin='0,10,0,0'/>
          </StackPanel>
        </Border>
        <TextBlock Text='СТАБИЛЬНОСТЬ ПОД НАГРУЗКОЙ' Style='{StaticResource Section}' Margin='0,22,0,10'/>
        <StackPanel x:Name='Stability'/>
        <TextBlock Text='ЧТО СТОИТ ЗАМЕНИТЬ' Style='{StaticResource Section}' Margin='0,22,0,10'/>
        <StackPanel x:Name='AdviceList'/>
      </StackPanel>
    </StackPanel>
  </ScrollViewer>
</Grid>";

        public FrameworkElement Root;
        readonly Window W;
        readonly Action<string, string, bool> toast;
        readonly Action<string> log;
        static ResourceDictionary R { get { return Application.Current.Resources; } }
        T F<T>(string n) where T : class { return Root.FindName(n) as T; }
        static string LastFile { get { return Path.Combine(Store.Dir, "pctest.json"); } }
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

        bool doCpu = true, doGpu = true, doMem = true; int res = 1080, dur = 60;
        Button BtnStart; TextBlock StartInfo, Warn, LiveStep, LiveSec; ProgressBar LiveBar; UniformGrid LiveTiles; Border Live; StackPanel Results;
        volatile bool running, cancel;
        System.Diagnostics.Process child;
        readonly Dictionary<string, TextBlock> tiles = new Dictionary<string, TextBlock>();
        // живой график под нагрузкой (как в AIDA64): загрузка, температура и частота процессора по секундам
        readonly List<double[]> hist = new List<double[]>();   // загрузка %, °C, МГц, GPU °C, GPU загрузка %

        // предел температуры: тест останавливается сам (переменная GAMEBOOST_TEST_TEMP_LIMIT — для проверки защиты)
        static int CpuLimit { get { int v; return int.TryParse(Environment.GetEnvironmentVariable("GAMEBOOST_TEST_TEMP_LIMIT"), out v) ? v : 98; } }
        static int GpuLimit { get { int v; return int.TryParse(Environment.GetEnvironmentVariable("GAMEBOOST_TEST_TEMP_LIMIT"), out v) ? v : 90; } }

        public PcTestPage(Window w, Action<string, string, bool> toast, Action<string> log)
        {
            W = w; this.toast = toast; this.log = log;
            Root = (FrameworkElement)XamlReader.Parse(Xaml);
            BtnStart = F<Button>("BtnStart"); StartInfo = F<TextBlock>("StartInfo"); Warn = F<TextBlock>("Warn");
            Live = F<Border>("Live"); LiveStep = F<TextBlock>("LiveStep"); LiveSec = F<TextBlock>("LiveSec"); LiveBar = F<ProgressBar>("LiveBar"); LiveTiles = F<UniformGrid>("LiveTiles");
            Results = F<StackPanel>("Results");
            F<ContentControl>("PeriphHost").Content = new PeriphTest(w).Root;

            var picks = F<UniformGrid>("Picks");
            picks.Children.Add(Pick("", "Процессор", "Нагрузка на все ядра, температура и частоты", () => doCpu, v => doCpu = v));
            picks.Children.Add(Pick("", "Видеокарта", "3D-нагрузка в выбранном качестве, температура", () => doGpu, v => doGpu = v));
            picks.Children.Add(Pick("", "Память и диск", "Скорость ОЗУ и системного диска", () => doMem, v => doMem = v));
            Seg(F<WrapPanel>("ResSeg"), new[] { "720p", "1080p" }, new[] { 720, 1080 }, () => res, v => res = v);
            Seg(F<WrapPanel>("DurSeg"), new[] { "Быстрый · 1 мин", "Стабильность · 5 мин" }, new[] { 60, 300 }, () => dur, v => dur = v);

            foreach (var k in new[] { "CPU °C", "CPU МГц", "GPU °C", "GPU МГц", "Сейчас" })
            {
                var b = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
                b.Children.Add(new TextBlock { Text = k, Foreground = (Brush)R["Muted"], FontSize = 11.5 });
                var v = new TextBlock { Text = "—", FontSize = 20, FontWeight = FontWeights.Bold };
                b.Children.Add(v); tiles[k] = v; LiveTiles.Children.Add(b);
            }
            BtnStart.Click += (s, e) => { if (running) Stop(); else Start(); };
            // для проверки: GAMEBOOST_TEST_DUR — длительность нагрузки в секундах, GAMEBOOST_TEST_AUTORUN=1 — запустить сразу
            int d; if (int.TryParse(Environment.GetEnvironmentVariable("GAMEBOOST_TEST_DUR"), out d) && d >= 10) dur = d;
            if (Environment.GetEnvironmentVariable("GAMEBOOST_TEST_AUTORUN") == "1") Root.Loaded += (s, e) => { if (!running) Start(); };
            UpdateStart();
            try { if (File.Exists(LastFile)) ShowResult(Json.Deserialize<TestRun>(File.ReadAllText(LastFile)), true); } catch { }
        }

        public void Shown()
        {
            Bg.Run(() =>
            {
                var h = Hardware.Get();
                bool batt; try { batt = System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline; } catch { batt = false; }
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    Warn.Text = (batt ? "⚠ Ноутбук работает от батареи — подключите зарядку, иначе результаты будут занижены. " : "") +
                        "Во время теста компьютер будет шуметь и греться — это нормально. Тест сам остановится, если процессор нагреется до " + CpuLimit + " °C или видеокарта до " + GpuLimit + " °C." +
                        (Cooler.Supported ? "" : " Температура процессора может быть недоступна, если не установлен драйвер датчиков — обновите Gula Fast.");
                    Warn.Foreground = batt ? new SolidColorBrush(Color.FromRgb(0xFF, 0xC4, 0x57)) : (Brush)R["Muted"];
                }));
            });
        }

        void UpdateStart()
        {
            BtnStart.Content = running ? "Остановить" : "Начать тест";
            int n = (doCpu ? 1 : 0) + (doGpu ? 1 : 0);
            int total = n * dur + (doMem ? 25 : 0) + 5;
            StartInfo.Text = running ? "Можно остановить в любой момент — нагрузка снимется сразу." : !doCpu && !doGpu && !doMem ? "Выберите хотя бы один тест." : "Займёт около " + (total >= 90 ? Math.Round(total / 60.0, 1).ToString(CultureInfo.InvariantCulture).Replace('.', ',') + " мин" : total + " с") + ".";
            BtnStart.IsEnabled = running || doCpu || doGpu || doMem;
        }

        // ---------- запуск ----------
        void Start()
        {
            running = true; cancel = false; UpdateStart();
            Live.Visibility = Visibility.Visible;
            foreach (var t in tiles.Values) t.Text = "—";
            var steps = new List<string>();
            if (doCpu) steps.Add("cpu"); if (doGpu) steps.Add("gpu"); if (doMem) { steps.Add("mem"); steps.Add("disk"); }
            int myRes = res, myDur = dur;
            log("▶ Тест ПК: " + string.Join(", ", steps) + ", " + myDur + " с, " + myRes + "p");
            new Thread(() =>
            {
                var r = new TestRun { When = DateTime.Now.Ticks, Ver = 2 };
                var h = Hardware.Get(); r.Hw = h.Summary;
                Agent.TryQuiet();   // температура процессора — через службу-помощник (без вопросов Windows)
                for (int i = 0; i < steps.Count && !cancel; i++)
                {
                    try { RunStep(steps[i], i, steps.Count, myRes, myDur, r); }
                    catch (Exception ex) { r.Skipped.Add(steps[i] + ": " + ex.Message); }
                }
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    running = false; UpdateStart(); Live.Visibility = Visibility.Collapsed;
                    if (cancel && r.V.Count == 0) { toast("", "Тест остановлен", false); return; }
                    try { File.WriteAllText(LastFile, Json.Serialize(r)); } catch { }
                    ShowResult(r, false);
                    int t = PcScore.Total(r);
                    toast("", cancel ? "Тест остановлен — показан результат пройденных частей" : "Тест ПК готов: " + (t > 0 ? PcScore.StarsText(t) : "есть результаты"), false);
                    log("✔ Тест ПК: " + (t > 0 ? PcScore.StarsText(t) : "без итога"));
                    var sv = F<ScrollViewer>("Scroll"); var top = Results.TranslatePoint(new Point(0, 0), (UIElement)sv.Content);
                    sv.ScrollToVerticalOffset(top.Y - 10);
                }));
            }) { IsBackground = true }.Start();
        }

        void Stop() { cancel = true; try { if (child != null && !child.HasExited) child.Kill(); } catch { } }

        void Ui(Action a) { W.Dispatcher.BeginInvoke(a); }

        /// Один тест: отдельный процесс + замер датчиков каждую секунду + защита от перегрева.
        void RunStep(string kind, int idx, int count, int myRes, int myDur, TestRun r)
        {
            string file = Path.Combine(Store.Dir, "pctest-" + kind + ".txt");
            try { File.Delete(file); } catch { }
            string args = kind == "cpu" ? "cpu " + myDur : kind == "gpu" ? "gpu " + myRes + " " + myDur : kind;
            string title = kind == "cpu" ? "Процессор" : kind == "gpu" ? "Видеокарта " + myRes + "p" : kind == "mem" ? "Память" : "Диск";
            int expect = kind == "cpu" || kind == "gpu" ? myDur + 3 : kind == "mem" ? 15 : 12;
            child = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Shortcut.ExePath, "--pctest " + args + " \"" + file + "\"") { UseShellExecute = false });
            var samples = new List<double[]>();   // секунда, оценка, CPU °C, CPU МГц, GPU °C, GPU МГц
            var sw = System.Diagnostics.Stopwatch.StartNew();
            bool stress = kind == "cpu" || kind == "gpu";
            Stab st = stress ? new Stab() : null;
            lock (hist) hist.Clear();
            double lastScore = -1; int seenS = 0;
            while (!child.HasExited)
            {
                Thread.Sleep(1000);
                int ct = -1, cm = -1, gt = -1, gm = -1, cl = -1, gl = -1;
                if (stress)
                {
                    try { var a = (Agent.Connected ? Agent.Send("SENSORS") ?? "" : "").Split(';'); if (a.Length > 0) int.TryParse(a[0], out ct); } catch { }
                    try { cm = SysInfo.CpuMhz(); } catch { }
                    try { cl = SysInfo.CpuLoad(); } catch { }
                    try { var g = Nvml.Read(); gt = g.Temp; gm = g.Mhz; gl = g.Load; } catch { }
                    lock (hist) hist.Add(new double[] { cl, ct, cm, gt, gl });
                }
                var lines = ReadLines(file);
                foreach (var l in lines.Skip(seenS)) { var p = l.Split('|'); double v; if (p[0] == "s" && p.Length >= 3 && double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out v)) lastScore = v; }
                seenS = lines.Count;
                string step = lines.Where(l => l.StartsWith("p|")).Select(l => l.Substring(2)).LastOrDefault() ?? title;
                double sec = sw.Elapsed.TotalSeconds;
                if (stress) samples.Add(new double[] { sec, lastScore, ct, cm, gt, gm });
                int ct2 = ct, cm2 = cm, gt2 = gt, gm2 = gm; double ls = lastScore;
                Ui(() =>
                {
                    LiveStep.Text = "Шаг " + (idx + 1) + " из " + count + " · " + step;
                    LiveSec.Text = (int)sec + " с из ~" + expect;
                    LiveBar.Value = Math.Min(1, (idx + Math.Min(1, sec / expect)) / count);
                    tiles["CPU °C"].Text = ct2 > 0 ? ct2 + "°" : "—"; tiles["CPU °C"].Foreground = new SolidColorBrush(OverlayView.Temp(ct2));
                    tiles["CPU МГц"].Text = cm2 > 0 ? cm2.ToString() : "—";
                    tiles["GPU °C"].Text = gt2 > 0 ? gt2 + "°" : "—"; tiles["GPU °C"].Foreground = new SolidColorBrush(OverlayView.Temp(gt2));
                    tiles["GPU МГц"].Text = gm2 > 0 ? gm2.ToString() : "—";
                    tiles["Сейчас"].Text = ls < 0 ? "…" : kind == "gpu" ? ((int)ls) + " FPS" : kind == "cpu" ? (ls / 1000).ToString("0.0", CultureInfo.InvariantCulture) + "k/с" : "…";
                    if (stress) DrawGraph(kind);
                });
                // защита от перегрева
                if (stress && ((ct > 0 && ct >= CpuLimit) || (gt > 0 && gt >= GpuLimit)))
                {
                    st.Stopped = true; st.Overheat = true;
                    st.Note = (ct >= CpuLimit ? "процессор нагрелся до " + ct + " °C" : "видеокарта нагрелась до " + gt + " °C") + " — тест остановлен для безопасности";
                    try { child.Kill(); } catch { }
                    break;
                }
                if (cancel) { try { child.Kill(); } catch { } break; }
                if (sec > expect + 90) { try { child.Kill(); } catch { } throw new Exception("тест завис и был остановлен"); }
            }
            child.WaitForExit(3000);
            foreach (var l in ReadLines(file))
            {
                var p = l.Split('|');
                double v;
                if (p[0] == "v" && p.Length >= 3)
                {
                    if (p[1] == "gpuname") r.GpuName = p[2];
                    else if (p[1] == "diskdrive") r.DiskDrive = p[2];
                    else if (double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out v)) r.V[p[1]] = v;
                }
                else if (p[0] == "err" && p.Length >= 2) r.Skipped.Add(title + ": " + p[1]);
            }
            if (stress) { Analyze(st, samples, kind); if (kind == "cpu") r.Cpu = st; else r.Gpu = st; }
        }

        /// Живой график: линии по секундам. Процессор — загрузка (%), температура (°C) и частота (МГц, по своей шкале);
        /// видеокарта — её загрузка и температура (видно, если окно теста свернуть).
        void DrawGraph(string kind)
        {
            var host = F<Grid>("GraphHost"); var legend = F<WrapPanel>("GraphLegend");
            List<double[]> h; lock (hist) h = hist.ToList();
            host.Children.Clear(); legend.Children.Clear();
            double w = host.ActualWidth, ht = host.ActualHeight;
            if (w < 20 || ht < 20) return;
            for (int i = 1; i < 4; i++) host.Children.Add(new System.Windows.Shapes.Line { X1 = 0, X2 = w, Y1 = ht * i / 4, Y2 = ht * i / 4, Stroke = (Brush)R["Stroke"], StrokeThickness = 1 });
            bool cpu = kind == "cpu";
            double maxMhz = Math.Max(1000, h.Count > 0 ? h.Max(x => x[2]) * 1.1 : 1000);
            var lines = cpu
                ? new[] { Tuple.Create(0, "Загрузка CPU", "%", 100.0, Theme.AccentColor), Tuple.Create(1, "Температура CPU", "°", 100.0, Color.FromRgb(0xFF, 0x5D, 0x62)), Tuple.Create(2, "Частота CPU", " МГц", maxMhz, (Color)ColorConverter.ConvertFromString("#9AA1B2")) }
                : new[] { Tuple.Create(4, "Загрузка GPU", "%", 100.0, Theme.AccentColor), Tuple.Create(3, "Температура GPU", "°", 100.0, Color.FromRgb(0xFF, 0x5D, 0x62)) };
            int span = Math.Max(30, (cpu ? 0 : 0) + h.Count);
            foreach (var l in lines)
            {
                var pts = new PointCollection();
                for (int i = 0; i < h.Count; i++) { var v = h[i][l.Item1]; if (v < 0) continue; pts.Add(new Point(w * i / Math.Max(1, span - 1), ht - ht * Math.Min(1, v / l.Item4))); }
                var br = new SolidColorBrush(l.Item5);
                if (pts.Count > 1) host.Children.Add(new System.Windows.Shapes.Polyline { Points = pts, Stroke = br, StrokeThickness = 2.2, StrokeLineJoin = PenLineJoin.Round });
                var last = h.Where(x => x[l.Item1] >= 0).Select(x => x[l.Item1]).LastOrDefault();
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 18, 0) };
                sp.Children.Add(new Border { Width = 12, Height = 4, CornerRadius = new CornerRadius(2), Background = br, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
                sp.Children.Add(new TextBlock { Text = l.Item2 + (last > 0 ? ": " + Math.Round(last) + l.Item3 : ": —"), FontSize = 12, Foreground = br });
                legend.Children.Add(sp);
            }
        }

        static List<string> ReadLines(string file)
        {
            try
            {
                using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var sr = new StreamReader(fs)) return sr.ReadToEnd().Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            }
            catch { return new List<string>(); }
        }

        /// Стабильность: падение производительности и частот к концу нагрузки, максимальная температура.
        static void Analyze(Stab st, List<double[]> s, string kind)
        {
            int ti = kind == "cpu" ? 2 : 4, mi = kind == "cpu" ? 3 : 5;
            var ok = s.Where(x => x[1] > 0).ToList();
            if (ok.Count >= 8)
            {
                int q = Math.Max(2, ok.Count / 4);
                var first = ok.Skip(2).Take(q).ToList(); var lastQ = ok.Skip(ok.Count - q).ToList();
                double a = first.Average(x => x[1]), b = lastQ.Average(x => x[1]);
                st.Drop = a > 0 ? Math.Max(0, 1 - b / a) : 0;
                var fm = first.Where(x => x[mi] > 0).ToList(); var lm = lastQ.Where(x => x[mi] > 0).ToList();
                if (fm.Count > 0 && lm.Count > 0) { st.StartMhz = (int)fm.Average(x => x[mi]); st.EndMhz = (int)lm.Average(x => x[mi]); st.ClockDrop = st.StartMhz > 0 ? Math.Max(0, 1 - (double)st.EndMhz / st.StartMhz) : 0; }
            }
            var temps = s.Where(x => x[ti] > 0).Select(x => (int)x[ti]).ToList();
            if (temps.Count > 0) st.MaxTemp = temps.Max();
            string who = kind == "cpu" ? "процессор" : "видеокарта";
            if (!st.Stopped)
            {
                st.Overheat = st.MaxTemp >= (kind == "cpu" ? 95 : 87);
                if (st.Drop >= 0.07) st.Note = who + " теряет " + Math.Round(st.Drop * 100) + "% производительности к концу нагрузки" + (st.MaxTemp > 0 ? " (до " + st.MaxTemp + " °C)" : "") + " — троттлинг";
                else if (st.Overheat) st.Note = who + " нагревается до " + st.MaxTemp + " °C — на пределе, хотя частоты пока держатся";
            }
        }

        // ---------- результат ----------
        void ShowResult(TestRun r, bool old)
        {
            Results.Visibility = Visibility.Visible;
            var h = Hardware.Get();
            int total = PcScore.Total(r);
            F<ContentControl>("Total").Content = total > 0 ? StarRow(PcScore.Stars(total), 34) : (object)new TextBlock { Text = "—", FontSize = 34 };
            F<TextBlock>("TotalNum").Text = total > 0 ? PcScore.StarsText(total) : "";
            F<TextBlock>("TotalLabel").Text = total > 0 ? PcScore.Label(total) : "Недостаточно данных для оценки";
            F<TextBlock>("TotalHw").Text = (old ? "Последний тест: " + new DateTime(r.When).ToString("dd.MM.yyyy HH:mm") + " · " : "") + r.Hw;
            F<TextBlock>("ScaleNote").Text = PcScore.Scale + (r.Skipped.Count > 0 ? "\nНе выполнено: " + string.Join("; ", r.Skipped) : "");

            var parts = F<StackPanel>("Parts"); parts.Children.Clear();
            Func<string, double> V = k => { double v; return r.V.TryGetValue(k, out v) ? v : -1; };
            var ci = CultureInfo.InvariantCulture;
            PartRow(parts, "Процессор", PcScore.CpuPts(r), V("cpu1") > 0 ? "одно ядро " + (V("cpu1") / 1000).ToString("0.0", ci) + "k/с · все ядра " + (V("cpuN") / 1000).ToString("0.0", ci) + "k/с" : null);
            PartRow(parts, "Видеокарта", PcScore.GpuPts(r), V("gpufps") > 0 ? (r.GpuName ?? "") + " · " + Math.Round(V("gpufps")) + " FPS в " + (int)V("gpures") + "p" : null);
            PartRow(parts, "Память", PcScore.RamPts(r), V("memcopy") > 0 ? V("memcopy").ToString("0.0", ci) + " ГБ/с · задержка " + Math.Round(V("memlat")) + " нс" : null);
            PartRow(parts, "Диск " + (r.DiskDrive ?? ""), PcScore.DiskPts(r), V("diskread") > 0 ? "чтение " + Math.Round(V("diskread")) + " МБ/с · запись " + Math.Round(V("diskwrite")) + " МБ/с · случайное 4 КБ " + Math.Round(V("disk4k")) + " оп/с" : null);

            var stab = F<StackPanel>("Stability"); stab.Children.Clear();
            StabRow(stab, "Процессор", r.Cpu);
            StabRow(stab, "Видеокарта", r.Gpu);
            if (r.Cpu == null && r.Gpu == null) stab.Children.Add(new TextBlock { Text = "Проверяется во время нагрузки на процессор или видеокарту.", Foreground = (Brush)R["Muted"] });

            var adv = F<StackPanel>("AdviceList"); adv.Children.Clear();
            foreach (var a in PcScore.Advise(r, h)) AdviceRow(adv, a);
        }

        /// Пять звёзд, заполненных на v (шаг 0,5): серые снизу, золотые сверху с обрезкой по ширине.
        static FrameworkElement StarRow(double v, double size)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
            var gold = new SolidColorBrush(Color.FromRgb(0xFF, 0xC4, 0x57));
            for (int i = 0; i < 5; i++)
            {
                double fill = Math.Max(0, Math.Min(1, v - i));
                var star = new Grid { Width = size * 0.95, Height = size * 1.15 };
                star.Children.Add(new TextBlock { Text = "★", FontFamily = new FontFamily("Segoe UI Symbol"), FontSize = size, Foreground = (Brush)R["Surface2"], HorizontalAlignment = HorizontalAlignment.Center });
                if (fill > 0)
                {
                    var top = new TextBlock { Text = "★", FontFamily = new FontFamily("Segoe UI Symbol"), FontSize = size, Foreground = gold, HorizontalAlignment = HorizontalAlignment.Center };
                    star.Children.Add(new Border { Width = size * 0.95 * fill, HorizontalAlignment = HorizontalAlignment.Left, ClipToBounds = true,
                        Child = new Grid { Width = size * 0.95, HorizontalAlignment = HorizontalAlignment.Left, Children = { top } } });
                }
                row.Children.Add(star);
            }
            return row;
        }

        void PartRow(StackPanel host, string name, int pts, string detail)
        {
            if (pts <= 0) return;
            var g = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            var n = new StackPanel(); n.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.SemiBold });
            g.Children.Add(n);
            var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var track = new Border { Height = 8, CornerRadius = new CornerRadius(4), Background = (Brush)R["Surface2"] };
            var fill = new Border { Height = 8, CornerRadius = new CornerRadius(4), Background = (Brush)R["AccentGrad"], HorizontalAlignment = HorizontalAlignment.Left };
            var tg = new Grid(); tg.Children.Add(track); tg.Children.Add(fill);
            tg.SizeChanged += (s, e) => fill.Width = Math.Max(6, Math.Min(1, pts / 2000.0) * tg.ActualWidth);
            right.Children.Add(tg);
            if (detail != null) right.Children.Add(new TextBlock { Text = detail, Foreground = (Brush)R["Muted"], FontSize = 11.5, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap });
            Grid.SetColumn(right, 1); g.Children.Add(right);
            var p = StarRow(PcScore.Stars(pts), 15); p.HorizontalAlignment = HorizontalAlignment.Right; p.VerticalAlignment = VerticalAlignment.Center; p.ToolTip = PcScore.StarsText(pts);
            Grid.SetColumn(p, 2); g.Children.Add(p);
            host.Children.Add(g);
        }

        void StabRow(StackPanel host, string name, Stab s)
        {
            if (s == null) return;
            bool bad = s.Stopped || s.Drop >= 0.07, warn = !bad && s.Overheat;
            var col = bad ? Color.FromRgb(0xFF, 0x5D, 0x62) : warn ? Color.FromRgb(0xFF, 0xC4, 0x57) : Color.FromRgb(0x4B, 0xEA, 0x85);
            string text = s.Note ?? "Стабильно: производительность держится" + (s.Drop > 0.005 ? " (−" + Math.Round(s.Drop * 100, 1).ToString(CultureInfo.InvariantCulture) + "%)" : "") + (s.MaxTemp > 0 ? ", максимум " + s.MaxTemp + " °C" : "");
            if (s.StartMhz > 0) text += " · частота " + s.StartMhz + " → " + s.EndMhz + " МГц";
            if (s.MaxTemp < 0 && s.Note == null) text += " · температура недоступна (нужен драйвер датчиков)";
            AdviceRow(host, new Advice { Level = bad ? 2 : warn ? 1 : 0, Part = name, Text = text }, col);
        }

        void AdviceRow(StackPanel host, Advice a, Color? forced = null)
        {
            var col = forced ?? (a.Level >= 2 ? Color.FromRgb(0xFF, 0x5D, 0x62) : a.Level == 1 ? Color.FromRgb(0xFF, 0xC4, 0x57) : Color.FromRgb(0x4B, 0xEA, 0x85));
            var b = new Border { Style = (Style)R["OptCard"], Padding = new Thickness(16, 12, 16, 12), Margin = new Thickness(0, 0, 0, 8), BorderBrush = new SolidColorBrush(Color.FromArgb(0x70, col.R, col.G, col.B)) };
            var dp = new DockPanel();
            var tag = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top,
                Background = new SolidColorBrush(Color.FromArgb(0x26, col.R, col.G, col.B)),
                Child = new TextBlock { Text = forced != null ? (a.Level >= 2 ? "Проблема" : a.Level == 1 ? "На пределе" : "Стабильно") : a.Level >= 2 ? "Стоит заменить" : a.Level == 1 ? "Стоит задуматься" : "В порядке", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(col) } };
            DockPanel.SetDock(tag, Dock.Right); dp.Children.Add(tag);
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = a.Part, FontWeight = FontWeights.SemiBold, FontSize = 13.5, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(new TextBlock { Text = a.Text, Foreground = (Brush)R["Muted"], FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) });
            dp.Children.Add(sp);
            b.Child = dp; host.Children.Add(b);
        }

        // ---------- элементы ----------
        Border Pick(string glyph, string title, string desc, Func<bool> get, Action<bool> set)
        {
            var x = "<Border " + Theme.NS + " Style='{StaticResource OptCard}' Margin='5' Padding='16,14'><Grid>" +
                "<Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
                "<Border x:Name='Ic' Width='38' Height='38' CornerRadius='11' VerticalAlignment='Center'><TextBlock x:Name='G' FontFamily='{StaticResource Icons}' FontSize='16' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>" +
                "<StackPanel Grid.Column='1' Margin='14,0,10,0' VerticalAlignment='Center'><TextBlock x:Name='T' FontWeight='SemiBold' FontSize='13.5'/>" +
                "<TextBlock x:Name='D' Foreground='{StaticResource Muted}' FontSize='11.5' Margin='0,2,0,0' TextWrapping='Wrap'/></StackPanel>" +
                "<CheckBox x:Name='Sw' Grid.Column='2' Style='{StaticResource Switch}' VerticalAlignment='Center' IsHitTestVisible='False'/></Grid></Border>";
            var card = (Border)XamlReader.Parse(x);
            ((TextBlock)card.FindName("G")).Text = glyph; ((TextBlock)card.FindName("T")).Text = title; ((TextBlock)card.FindName("D")).Text = desc;
            var sw = (CheckBox)card.FindName("Sw"); var ic = (Border)card.FindName("Ic"); var g = (TextBlock)card.FindName("G");
            Action paint = () =>
            {
                bool on = sw.IsChecked == true;
                card.BorderBrush = on ? new SolidColorBrush(Theme.AccentA(0x70)) : (Brush)R["Stroke"];
                ic.Background = on ? (Brush)R["AccentSoft"] : (Brush)R["Surface2"]; g.Foreground = on ? (Brush)R["Accent"] : (Brush)R["Muted"];
            };
            sw.IsChecked = get(); paint();
            card.MouseLeftButtonUp += (s, e) => { if (running) return; sw.IsChecked = sw.IsChecked != true; set(sw.IsChecked == true); paint(); UpdateStart(); };
            return card;
        }

        int seg;
        void Seg(Panel host, string[] labels, int[] values, Func<int> get, Action<int> set)
        {
            string group = "pt" + (seg++);
            for (int i = 0; i < labels.Length; i++)
            {
                var rb = new RadioButton { Content = labels[i], GroupName = group, Style = (Style)R["Seg"], Tag = values[i], IsChecked = get() == values[i] };
                rb.Checked += (s, e) => { if (running) return; set((int)((RadioButton)s).Tag); UpdateStart(); };
                host.Children.Add(rb);
            }
        }
    }
}
