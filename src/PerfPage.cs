// Gula Fast — страница «Производительность»: датчики, режимы Эко/Баланс/Игра/Свой, тонкая настройка.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Management;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace GameBoost
{
    class PerfPage
    {
        const string Xaml = @"
<Grid " + Theme.NS + @">
  <ScrollViewer x:Name='Scroll' VerticalScrollBarVisibility='Auto' FocusVisualStyle='{x:Null}' Margin='0,36,0,0'>
    <StackPanel Margin='40,0,40,30'>
      <StackPanel Margin='0,0,150,0'>
        <TextBlock Text='Производительность' FontFamily='{StaticResource Display}' FontSize='30' FontWeight='Bold'/>
        <TextBlock x:Name='Sub' Foreground='{StaticResource Muted}' Margin='0,4,0,0'/>
      </StackPanel>

      <Border x:Name='AgentBanner' Style='{StaticResource Panel}' Margin='0,18,0,0' BorderBrush='#55FFB547'>
        <DockPanel>
          <Button x:Name='BtnConnect' DockPanel.Dock='Right' Style='{StaticResource AccentSmallBtn}' Height='36' Padding='16,0' Content='Разрешить' VerticalAlignment='Center'/>
          <TextBlock Text='&#xEA18;' FontFamily='{StaticResource Icons}' Foreground='{StaticResource Warn}' FontSize='20' VerticalAlignment='Center' Margin='0,0,14,0'/>
          <StackPanel VerticalAlignment='Center' Margin='0,0,14,0'>
            <TextBlock Text='Разрешите управление железом — один раз' FontWeight='SemiBold' FontSize='13.5'/>
            <TextBlock Foreground='{StaticResource Muted}' TextWrapping='Wrap' Margin='0,2,0,0'
              Text='Windows спросит подтверждение один раз: Gula Fast установит свою службу-помощника, и больше спрашивать не будет. Убрать разрешение можно кнопкой внизу этой вкладки.'/>
          </StackPanel>
        </DockPanel>
      </Border>

      <TextBlock Text='СЕЙЧАС' Style='{StaticResource Section}' Margin='0,24,0,10'/>
      <UniformGrid x:Name='Tiles' Columns='3' Margin='-6,0'/>

      <TextBlock Text='РЕЖИМЫ' Style='{StaticResource Section}' Margin='0,24,0,10'/>
      <UniformGrid x:Name='Modes' Columns='4' Margin='-6,0'/>

      <DockPanel Margin='0,26,0,12'>
        <StackPanel DockPanel.Dock='Right' Orientation='Horizontal'>
          <Button x:Name='BtnReset' Style='{StaticResource SmallBtn}' Content='Сбросить к стандарту'/>
          <Button x:Name='BtnApply' Style='{StaticResource AccentSmallBtn}' Height='36' Padding='18,0' Margin='10,0,0,0'/>
        </StackPanel>
        <StackPanel VerticalAlignment='Center'>
          <TextBlock x:Name='EditTitle' FontWeight='SemiBold' FontSize='16'/>
          <TextBlock x:Name='EditHint' Foreground='{StaticResource Muted}' Margin='0,2,0,0'/>
        </StackPanel>
      </DockPanel>

      <Grid>
        <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='16'/><ColumnDefinition/></Grid.ColumnDefinitions>
        <Border Style='{StaticResource Panel}'><StackPanel x:Name='CpuPanel'/></Border>
        <StackPanel Grid.Column='2'>
          <Border Style='{StaticResource Panel}'><StackPanel x:Name='GpuPanel'/></Border>
          <Border Style='{StaticResource Panel}' Margin='0,16,0,0'><StackPanel x:Name='FanPanel'/></Border>
          <Border Style='{StaticResource Panel}' Margin='0,16,0,0'><StackPanel x:Name='ScreenPanel'/></Border>
        </StackPanel>
      </Grid>

      <Border Style='{StaticResource Panel}' Margin='0,16,0,0' x:Name='AutoCard' Cursor='Hand'>
        <DockPanel>
          <CheckBox x:Name='AutoSw' DockPanel.Dock='Right' Style='{StaticResource Switch}' VerticalAlignment='Center' IsHitTestVisible='False'/>
          <TextBlock Text='&#xE83F;' FontFamily='{StaticResource Icons}' Foreground='{StaticResource Accent}' FontSize='18' VerticalAlignment='Center' Margin='0,0,14,0'/>
          <StackPanel VerticalAlignment='Center'>
            <TextBlock Text='Автоматически по питанию' FontWeight='SemiBold' FontSize='13.5'/>
            <TextBlock Foreground='{StaticResource Muted}' Text='Отключили зарядку — включается «Эко». Подключили — возвращается прежний режим. Работает, пока открыт Gula Fast.' TextWrapping='Wrap' Margin='0,2,0,0'/>
          </StackPanel>
        </DockPanel>
      </Border>

      <DockPanel Margin='0,16,0,0'>
        <StackPanel DockPanel.Dock='Left'>
          <Button x:Name='BtnDefaults' Style='{StaticResource SmallBtn}' Content='Вернуть всё как в Windows по умолчанию'/>
          <Button x:Name='BtnRevoke' Style='{StaticResource SmallBtn}' Content='Убрать постоянное разрешение' Margin='0,8,0,0' HorizontalAlignment='Left'/>
        </StackPanel>
        <TextBlock Foreground='{StaticResource Muted}' FontSize='12' VerticalAlignment='Center' Margin='14,0,0,0' TextWrapping='Wrap'
          Text='Разгон и частота оперативной памяти здесь не меняются: на ноутбуках они обычно заблокированы в BIOS. Тепловая защита процессора и видеокарты всегда остаётся включённой.'/>
      </DockPanel>
    </StackPanel>
  </ScrollViewer>
</Grid>";

        public FrameworkElement Root;
        readonly Window W;
        readonly Action<string, string, bool> toast;
        readonly Action<string> log;
        readonly Dictionary<string, Border> modeCards = new Dictionary<string, Border>();
        readonly List<Action> refreshers = new List<Action>();
        string editId;
        bool dirty, loading, applying;
        DispatcherTimer timer;
        string lastPowerLine = null, beforeBattery = null;

        Border AgentBanner, AutoCard; TextBlock Sub, EditTitle, EditHint; Button BtnApply, BtnReset, BtnConnect, BtnDefaults;
        UniformGrid Tiles, Modes; StackPanel CpuPanel, GpuPanel, FanPanel, ScreenPanel; CheckBox AutoSw;
        Tile tCpu, tCpuT, tGpu, tGpuT, tRam, tPower;

        static ResourceDictionary R { get { return Application.Current.Resources; } }
        T F<T>(string n) where T : class { return Root.FindName(n) as T; }

        public PerfPage(Window w, Action<string, string, bool> toast, Action<string> log)
        {
            W = w; this.toast = toast; this.log = log;
            Root = (FrameworkElement)XamlReader.Parse(Xaml);
            AgentBanner = F<Border>("AgentBanner"); AutoCard = F<Border>("AutoCard"); Sub = F<TextBlock>("Sub");
            EditTitle = F<TextBlock>("EditTitle"); EditHint = F<TextBlock>("EditHint");
            BtnApply = F<Button>("BtnApply"); BtnReset = F<Button>("BtnReset"); BtnConnect = F<Button>("BtnConnect"); BtnDefaults = F<Button>("BtnDefaults");
            Tiles = F<UniformGrid>("Tiles"); Modes = F<UniformGrid>("Modes");
            CpuPanel = F<StackPanel>("CpuPanel"); GpuPanel = F<StackPanel>("GpuPanel"); FanPanel = F<StackPanel>("FanPanel"); ScreenPanel = F<StackPanel>("ScreenPanel");
            AutoSw = F<CheckBox>("AutoSw");

            tCpu = AddTile("", "Процессор", "МГц");
            tCpuT = AddTile("", "Температура CPU", "°C");
            tGpu = AddTile("", "Видеокарта", "МГц");
            tGpuT = AddTile("", "Температура GPU", "°C");
            tRam = AddTile("", "Оперативная память", "ГБ");
            tPower = AddTile("", "Питание", "");

            foreach (var id in Profiles.Ids) Modes.Children.Add(ModeCard(id));
            BuildEditors();

            BtnConnect.Click += (s, e) => Connect(null);
            BtnApply.Click += (s, e) => Apply(editId, true);
            BtnReset.Click += (s, e) => { Profiles.Reset(editId); Edit(editId); dirty = true; UpdateApplyBtn(); toast("", "Настройки режима «" + Profiles.Get(editId).Name + "» сброшены к стандартным", false); };
            BtnDefaults.Click += (s, e) => RestoreDefaults();
            var BtnRevoke = (Button)Root.FindName("BtnRevoke");
            BtnRevoke.ToolTip = "Удалит службу Gula Fast Helper. Потом при управлении железом Windows снова спросит разрешение.";
            BtnRevoke.Click += (s, e) =>
            {
                BtnRevoke.IsEnabled = false;
                new Thread(() =>
                {
                    bool ok = Agent.Remove();
                    W.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        BtnRevoke.IsEnabled = true; UpdateAgentUi();
                        toast(ok ? "" : "", ok ? "Постоянное разрешение убрано — служба Gula Fast Helper удалена" : "Не удалось: Windows не дала разрешение", !ok);
                    }));
                }) { IsBackground = true }.Start();
            };
            AutoCard.MouseLeftButtonUp += (s, e) => { Profiles.AutoBattery = !Profiles.AutoBattery; AutoSw.IsChecked = Profiles.AutoBattery; if (Profiles.AutoBattery) CheckPowerLine(true); };
            AutoSw.IsChecked = Profiles.AutoBattery;

            Edit(Profiles.ActiveId ?? "game");
            UpdateAgentUi();

            timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            timer.Tick += (s, e) => { CheckPowerLine(false); Poll(); };
            timer.Start();
            Poll();
        }

        // ================= датчики =================
        class Tile { public TextBlock Value, Unit, Sub; public Border Bar; public Border Card; }

        Tile AddTile(string glyph, string title, string unit)
        {
            var x = "<Border " + Theme.NS + " Style='{StaticResource Panel}' Margin='6' Padding='16,14'><StackPanel>" +
                "<StackPanel Orientation='Horizontal'><TextBlock x:Name='G' FontFamily='{StaticResource Icons}' FontSize='13' Foreground='{StaticResource Accent}' VerticalAlignment='Center'/>" +
                "<TextBlock x:Name='T' Foreground='{StaticResource Muted}' FontSize='12' Margin='8,0,0,0' VerticalAlignment='Center'/></StackPanel>" +
                "<StackPanel Orientation='Horizontal' Margin='0,8,0,0'><TextBlock x:Name='V' Text='—' FontFamily='{StaticResource Display}' FontSize='30' FontWeight='Bold'/>" +
                "<TextBlock x:Name='U' Foreground='{StaticResource Muted}' FontSize='14' VerticalAlignment='Bottom' Margin='6,0,0,6'/></StackPanel>" +
                "<TextBlock x:Name='S' Foreground='{StaticResource Muted}' FontSize='12' TextTrimming='CharacterEllipsis'/>" +
                "<Grid Margin='0,10,0,0' Height='4'><Border CornerRadius='2' Background='#262B38'/><Border x:Name='B' CornerRadius='2' HorizontalAlignment='Left' Width='0' Background='{StaticResource AccentGrad}'/></Grid>" +
                "</StackPanel></Border>";
            var card = (Border)XamlReader.Parse(x);
            ((TextBlock)card.FindName("G")).Text = glyph; ((TextBlock)card.FindName("T")).Text = title;
            var t = new Tile { Card = card, Value = (TextBlock)card.FindName("V"), Unit = (TextBlock)card.FindName("U"), Sub = (TextBlock)card.FindName("S"), Bar = (Border)card.FindName("B") };
            t.Unit.Text = unit;
            Tiles.Children.Add(card);
            return t;
        }

        void SetTile(Tile t, string value, string sub, double frac, string color = null)
        {
            t.Value.Text = value; t.Sub.Text = sub;
            var w = Math.Max(0, Math.Min(1, frac)) * Math.Max(0, ((FrameworkElement)t.Bar.Parent).ActualWidth);
            t.Bar.BeginAnimation(FrameworkElement.WidthProperty, new DoubleAnimation(w, TimeSpan.FromMilliseconds(500)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            var br = color == null ? (Brush)R["Text"] : (Brush)R[color];
            t.Value.Foreground = br;
            t.Bar.Background = color == null ? (Brush)R["AccentGrad"] : (Brush)R[color];
        }

        static string TempColor(int t) { return t >= 90 ? "Danger" : t >= 80 ? "Warn" : null; }

        static int baseMhz = 0;
        bool polling;

        public void ScrollToEnd() { ((ScrollViewer)Root.FindName("Scroll")).ScrollToEnd(); }

        public void Poll()
        {
            if (polling || !Root.IsVisible) return;
            polling = true;
            new Thread(() =>
            {
                int load = -1, perf = -1, gT = -1, gMhz = -1, gUtil = -1, gMem = -1; double gW = -1, ramUsed = -1, ramTotal = -1; string ramMhz = "";
                string sensors = null;
                try
                {
                    if (baseMhz == 0)
                        using (var s = new ManagementObjectSearcher("SELECT MaxClockSpeed FROM Win32_Processor"))
                            foreach (ManagementObject o in s.Get()) baseMhz = Convert.ToInt32(o["MaxClockSpeed"]);
                    using (var s = new ManagementObjectSearcher("SELECT PercentProcessorPerformance FROM Win32_PerfFormattedData_Counters_ProcessorInformation WHERE Name='_Total'"))
                        foreach (ManagementObject o in s.Get()) perf = Convert.ToInt32(o["PercentProcessorPerformance"]);
                    load = cpuLoad.Read();
                    SysInfo.Ram(out ramUsed, out ramTotal);
                    if (memSpeed == null)
                        using (var s = new ManagementObjectSearcher("SELECT ConfiguredClockSpeed FROM Win32_PhysicalMemory"))
                            foreach (ManagementObject o in s.Get()) { memSpeed = Convert.ToString(o["ConfiguredClockSpeed"]); break; }
                    ramMhz = memSpeed;
                }
                catch { }
                // видеокарта — напрямую через драйвер NVIDIA (NVML), без запуска nvidia-smi каждые полторы секунды
                var nv = Nvml.Read();
                gT = nv.Temp; gMhz = nv.Mhz; gW = nv.WattsExact; gUtil = nv.Load; gMem = nv.MemMhz;
                if (Agent.Connected) sensors = Agent.Send("SENSORS");
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    polling = false;
                    var sen = (sensors ?? "").Split(';');
                    Func<int, int> S = i => { int v; return sen.Length > i && int.TryParse(sen[i], out v) ? v : -1; };
                    int cT = S(0), cF = S(1), gTe = S(2), gF = S(3);
                    string fanMode = sen.Length > 4 ? sen[4] : "";

                    int mhz = baseMhz > 0 && perf >= 0 ? baseMhz * perf / 100 : -1;
                    SetTile(tCpu, mhz > 0 ? mhz.ToString() : "—", load >= 0 ? "загрузка " + load + "%" : "", load / 100.0);
                    SetTile(tCpuT, cT > 0 ? cT.ToString() : "—", cF >= 0 ? "вентилятор " + cF + "%" + FanWord(fanMode) : !Cooler.Supported || fanMode == "?" ? "нет датчика — переустановите Gula Fast (нужен драйвер)" : "нужно разрешение (кнопка выше)", cT / 100.0, cT > 0 ? TempColor(cT) : null);
                    SetTile(tGpu, gMhz > 0 ? gMhz.ToString() : "—", gUtil >= 0 ? string.Format("загрузка {0}% · {1:0} Вт · память {2} МГц", gUtil, gW, gMem) : "NVIDIA недоступна", gUtil / 100.0);
                    int gt = gTe > 0 ? gTe : gT;
                    SetTile(tGpuT, gt > 0 ? gt.ToString() : "—", gF >= 0 ? "вентилятор " + gF + "%" : "", gt / 100.0, gt > 0 ? TempColor(gt) : null);
                    SetTile(tRam, ramUsed >= 0 ? ramUsed.ToString("0.0") : "—", ramTotal > 0 ? string.Format("из {0:0.0} ГБ · {1} МГц (задаётся BIOS)", ramTotal, ramMhz) : "", ramTotal > 0 ? ramUsed / ramTotal : 0);
                    var ps = System.Windows.Forms.SystemInformation.PowerStatus;
                    bool ac = ps.PowerLineStatus != System.Windows.Forms.PowerLineStatus.Offline;
                    int pct = ps.BatteryLifePercent <= 1 ? (int)(ps.BatteryLifePercent * 100) : -1;
                    SetTile(tPower, ac ? "Сеть" : "Батарея", (pct >= 0 ? "заряд " + pct + "% · " : "") + "режим: " + ActiveName(), pct >= 0 ? pct / 100.0 : 1, !ac && pct < 20 ? "Warn" : null);
                    tPower.Unit.Text = "";
                    UpdateAgentUi();
                    UpdateModeCards();
                }));
            }) { IsBackground = true }.Start();
        }

        static string memSpeed;
        readonly SysInfo.CpuCounter cpuLoad = new SysInfo.CpuCounter();

        static string FanWord(string m)
        {
            return m == "max" ? " · максимум" : m == "silent" ? " · тихий" : m == "auto" ? " · авто" : m == "advanced" ? " · свой (MSI)" : "";
        }

        static string ActiveName() { var p = Profiles.Get(Profiles.ActiveId); return p != null ? p.Name : "Windows"; }

        // ================= режимы =================
        Border ModeCard(string id)
        {
            var p = Profiles.Get(id);
            var x = "<Border " + Theme.NS + " Style='{StaticResource OptCard}' Padding='16,14'><StackPanel>" +
                "<DockPanel><Border x:Name='Badge' DockPanel.Dock='Right' CornerRadius='5' Padding='6,1' Background='{StaticResource AccentSoft}' VerticalAlignment='Top' Visibility='Collapsed'>" +
                "<TextBlock Text='АКТИВЕН' FontSize='10' FontWeight='Bold' Foreground='{StaticResource Accent}'/></Border>" +
                "<Border x:Name='Ic' Width='40' Height='40' CornerRadius='11' Background='{StaticResource Surface2}' HorizontalAlignment='Left'>" +
                "<TextBlock x:Name='G' FontFamily='{StaticResource Icons}' FontSize='18' Foreground='{StaticResource Muted}' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border></DockPanel>" +
                "<TextBlock x:Name='N' FontWeight='SemiBold' FontSize='15' Margin='0,12,0,0'/>" +
                "<TextBlock x:Name='D' Foreground='{StaticResource Muted}' FontSize='12' Margin='0,3,0,0' TextWrapping='Wrap' Height='32'/>" +
                "</StackPanel></Border>";
            var card = (Border)XamlReader.Parse(x);
            ((TextBlock)card.FindName("G")).Text = p.Glyph; ((TextBlock)card.FindName("N")).Text = p.Name; ((TextBlock)card.FindName("D")).Text = p.Desc;
            card.MouseLeftButtonUp += (s, e) => { Edit(id); };
            card.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) Apply(id, true); };
            card.ToolTip = "Клик — открыть настройки режима, двойной клик — сразу применить";
            modeCards[id] = card;
            return card;
        }

        void UpdateModeCards()
        {
            var active = Profiles.ActiveId;
            foreach (var kv in modeCards)
            {
                bool sel = kv.Key == editId, act = kv.Key == active;
                kv.Value.BorderBrush = sel ? (Brush)R["Accent"] : act ? new SolidColorBrush(Theme.AccentA(0x70)) : (Brush)R["Stroke"];
                kv.Value.BorderThickness = new Thickness(sel ? 2 : 1);
                ((Border)kv.Value.FindName("Badge")).Visibility = act ? Visibility.Visible : Visibility.Collapsed;
                ((Border)kv.Value.FindName("Ic")).Background = act || sel ? (Brush)R["AccentSoft"] : (Brush)R["Surface2"];
                ((TextBlock)kv.Value.FindName("G")).Foreground = act || sel ? (Brush)R["Accent"] : (Brush)R["Muted"];
            }
            Sub.Text = "Активный режим: " + ActiveName() + (Profiles.AutoBattery ? " · автопереключение по питанию включено" : "");
        }

        void Edit(string id)
        {
            editId = id;
            var p = Profiles.Get(id);
            EditTitle.Text = "Настройки режима «" + p.Name + "»";
            EditHint.Text = id == "game" ? "Этот режим включается сам, когда вы нажимаете «Играть»" : id == "eco" ? "Включается сам при отключении зарядки, если включено автопереключение" : "Двигайте ползунки, затем нажмите «Применить»";
            loading = true;
            foreach (var r in refreshers) r();
            loading = false;
            dirty = id != Profiles.ActiveId;
            UpdateApplyBtn();
            UpdateModeCards();
        }

        void Changed()
        {
            if (loading) return;
            Profiles.Save();
            dirty = true;
            UpdateApplyBtn();
        }

        void UpdateApplyBtn()
        {
            var p = Profiles.Get(editId);
            BtnApply.Content = dirty || editId != Profiles.ActiveId ? "Применить «" + p.Name + "»" : "✓ Применён";
            BtnApply.IsEnabled = !applying;
        }

        // ================= редакторы =================
        void BuildEditors()
        {
            Header(CpuPanel, "", "Процессор");
            SliderRow(CpuPanel, "Максимальная мощность", "99% и ниже — без турбо: холоднее и тише, но медленнее", 50, 100, 1,
                p => p.CpuMax, (p, v) => p.CpuMax = v, v => v + "%" + (v < 100 ? " · без турбо" : ""));
            SliderRow(CpuPanel, "Минимальная мощность", "100% — частота не опускается даже в простое (быстрее отклик, больше нагрев)", 0, 100, 5,
                p => p.CpuMin, (p, v) => p.CpuMin = v, v => v + "%");
            SegRow(CpuPanel, "Турбо-режим", new[] { "Выкл", "Вкл", "Агрессивный", "Эффективный" }, new[] { 0, 1, 2, 3 }, p => p.Turbo, (p, v) => p.Turbo = v);
            SliderRow(CpuPanel, "Предел частоты", "Жёсткий потолок частоты процессора. Справа — без ограничения", 800, 4600, 100,
                p => p.CpuFreq == 0 ? 4600 : p.CpuFreq, (p, v) => p.CpuFreq = v >= 4600 ? 0 : v, v => v >= 4600 ? "без ограничения" : v + " МГц");
            SliderRow(CpuPanel, "Производительность ↔ экономия", "0 — максимальная скорость, 100 — максимальная экономия батареи", 0, 100, 5,
                p => p.Epp, (p, v) => p.Epp = v, v => v == 0 ? "0 · скорость" : v == 100 ? "100 · экономия" : v.ToString());
            int threads = Environment.ProcessorCount;
            SliderRow(CpuPanel, "Активные ядра (минимум)", "100% — все " + threads + " потоков всегда готовы, меньше — ядра «засыпают» для экономии", 0, 100, 10,
                p => p.Park, (p, v) => p.Park = v, v => v + "%");

            // видеокарта: возможности узнаём у драйвера NVIDIA
            string gName = null; int gMax = 0, mMax = 0;
            try
            {
                var q = Boost.RunCmd("nvidia-smi", "--query-gpu=name,clocks.max.gr,clocks.max.mem --format=csv,noheader,nounits").Trim().Split('\n')[0].Split(',');
                if (q.Length >= 3) { gName = q[0].Trim().Replace("NVIDIA ", "").Replace("GeForce ", ""); int.TryParse(q[1].Trim(), out gMax); int.TryParse(q[2].Trim(), out mMax); }
            }
            catch { }
            if (gName != null && gMax > 600)
            {
                int gTop = gMax / 50 * 50, mTop = mMax / 250 * 250;
                Header(GpuPanel, "", "Видеокарта " + gName);
                SliderRow(GpuPanel, "Предел частоты ядра", "Справа — без ограничения (до " + gMax + " МГц, сколько позволит нагрев)", 600, gTop, 50,
                    p => p.GpuMax == 0 || p.GpuMax > gTop ? gTop : p.GpuMax, (p, v) => p.GpuMax = v >= gTop ? 0 : v, v => v >= gTop ? "без ограничения" : v + " МГц");
                if (mTop > 1000)
                    SliderRow(GpuPanel, "Предел частоты памяти", "Видеопамять. Справа — без ограничения (" + mMax + " МГц)", 1000, mTop, 250,
                        p => p.MemMax == 0 || p.MemMax > mTop ? mTop : p.MemMax, (p, v) => p.MemMax = v >= mTop ? 0 : v, v => v >= mTop ? "без ограничения" : v + " МГц");
            }
            else
            {
                Header(GpuPanel, "", "Видеокарта");
                Hint(GpuPanel, "Управление частотами доступно только для видеокарт NVIDIA с установленным драйвером.");
            }

            Header(FanPanel, "", "Вентиляторы");
            if (Cooler.Supported)
            {
                SegRow(FanPanel, "Режим охлаждения", new[] { "Тихий", "Авто", "Максимум" }, new[] { 0, 1, 2 },
                    p => p.Fan == "silent" ? 0 : p.Fan == "max" ? 2 : 1, (p, v) => p.Fan = v == 0 ? "silent" : v == 2 ? "max" : "auto");
                Hint(FanPanel, "«Максимум» — Cooler Boost: громко, зато процессор держит частоту выше. Работает на ноутбуках MSI с совместимым контроллером.");
            }
            else Hint(FanPanel, "Управление вентиляторами доступно только на ноутбуках MSI. На этом компьютере вентиляторами управляет сама система.");

            Header(ScreenPanel, "", "Экран");
            var rates = new List<int> { 0, Profile.MaxRefresh }; rates.AddRange(Display.Rates().Where(r => r >= 50));
            SegRow(ScreenPanel, "Частота обновления", rates.Select(r => r == 0 ? "Не менять" : r == Profile.MaxRefresh ? "Максимум" : r + " Гц").ToArray(), rates.ToArray(), p => p.Refresh, (p, v) => p.Refresh = v);
            SliderRow(ScreenPanel, "Яркость", "Слева — не менять яркость", 0, 100, 5,
                p => p.Brightness < 0 ? 0 : Math.Max(5, p.Brightness), (p, v) => p.Brightness = v == 0 ? -1 : v, v => v == 0 ? "не менять" : v + "%");
        }

        Profile Cur { get { return Profiles.Get(editId); } }

        static void Header(StackPanel host, string glyph, string title)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            sp.Children.Add(new TextBlock { Text = glyph, FontFamily = (FontFamily)R["Icons"], Foreground = (Brush)R["Accent"], FontSize = 15, VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 14, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            host.Children.Add(sp);
        }

        static void Hint(StackPanel host, string text)
        {
            host.Children.Add(new TextBlock { Text = text, Foreground = (Brush)R["Muted"], FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        }

        void SliderRow(StackPanel host, string title, string hint, int min, int max, int step, Func<Profile, int> get, Action<Profile, int> set, Func<int, string> fmt)
        {
            var g = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var t = new TextBlock { Text = title, FontSize = 13 };
            var val = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = (Brush)R["Accent"], HorizontalAlignment = HorizontalAlignment.Right };
            var sl = new Slider { Style = (Style)R["GSlider"], Minimum = min, Maximum = max, TickFrequency = step, SmallChange = step, LargeChange = step, Margin = new Thickness(0, 6, 0, 0) };
            var h = new TextBlock { Text = hint, Foreground = (Brush)R["Muted"], FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
            Grid.SetRow(sl, 1); Grid.SetRow(h, 2);
            g.Children.Add(t); g.Children.Add(val); g.Children.Add(sl); g.Children.Add(h);
            sl.ValueChanged += (s, e) =>
            {
                int v = (int)Math.Round(sl.Value);
                val.Text = fmt(v);
                if (loading) return;
                set(Cur, v);
                Changed();
            };
            refreshers.Add(() => { sl.Value = get(Cur); val.Text = fmt((int)Math.Round(sl.Value)); });
            host.Children.Add(g);
        }

        int segGroup;
        void SegRow(StackPanel host, string title, string[] labels, int[] values, Func<Profile, int> get, Action<Profile, int> set)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            sp.Children.Add(new TextBlock { Text = title, FontSize = 13, Margin = new Thickness(0, 0, 0, 6) });
            var wrap = new WrapPanel();
            string group = "seg" + (segGroup++);
            var buttons = new List<RadioButton>();
            for (int i = 0; i < labels.Length; i++)
            {
                var rb = new RadioButton { Content = labels[i], GroupName = group, Style = (Style)R["Seg"], Tag = values[i] };
                rb.Checked += (s, e) => { if (loading) return; set(Cur, (int)((RadioButton)s).Tag); Changed(); };
                buttons.Add(rb); wrap.Children.Add(rb);
            }
            sp.Children.Add(wrap);
            refreshers.Add(() => { int v = get(Cur); foreach (var b in buttons) b.IsChecked = (int)b.Tag == v; });
            host.Children.Add(sp);
        }

        // ================= применение =================
        void UpdateAgentUi()
        {
            AgentBanner.Visibility = Agent.Connected ? Visibility.Collapsed : Visibility.Visible;
        }

        void Connect(Action then)
        {
            BtnConnect.IsEnabled = false;
            new Thread(() =>
            {
                bool ok = Agent.Ensure();
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    BtnConnect.IsEnabled = true;
                    UpdateAgentUi();
                    if (ok) { if (then != null) then(); else toast("", "Подключено: датчики и управление железом работают", false); Poll(); }
                    else toast("", "Без разрешения администратора управлять железом нельзя", true);
                }));
            }) { IsBackground = true }.Start();
        }

        public void Apply(string id, bool manual)
        {
            if (applying) return;
            if (!Agent.Connected) { Connect(() => Apply(id, manual)); return; }
            applying = true; UpdateApplyBtn();
            var p = Profiles.Get(id);
            BtnApply.Content = "Применяю…";
            new Thread(() =>
            {
                string r;
                try { r = Agent.Apply(p); } catch (Exception ex) { r = "ERR|" + ex.Message; }   // иначе кнопки режимов «зависали» навсегда
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    applying = false;
                    if (r != null && r.StartsWith("OK"))
                    {
                        Profiles.ActiveId = id;
                        if (manual) beforeBattery = null;
                        log("✔ Режим «" + p.Name + "» применён");
                        foreach (var l in Agent.Lines(r)) log("  " + l);
                        toast(p.Glyph, "Режим «" + p.Name + "» включён", false);
                        if (editId == id) dirty = false;
                    }
                    else toast("", "Не удалось применить режим: " + (r ?? "помощник не отвечает"), true);
                    UpdateApplyBtn(); UpdateModeCards(); Poll();
                }));
            }) { IsBackground = true }.Start();
        }

        void RestoreDefaults()
        {
            if (!Agent.Connected) { Connect(RestoreDefaults); return; }
            if (applying) return;
            // сброс занимает несколько секунд (видеокарта, питание) — в фоне, чтобы окно не замирало
            applying = true; BtnDefaults.IsEnabled = false; UpdateApplyBtn();
            Bg.Run(() =>
            {
                var r = Agent.Send("DEFAULTS");
                W.Dispatcher.BeginInvoke(new Action(() => DefaultsDone(r)));
            });
        }

        void DefaultsDone(string r)
        {
            applying = false; BtnDefaults.IsEnabled = true;
            if (r != null && r.StartsWith("OK"))
            {
                Profiles.ActiveId = null;
                foreach (var l in Agent.Lines(r)) log("↺ " + l);
                toast("", "Всё возвращено к настройкам Windows по умолчанию", false);
            }
            else toast("", "Не получилось: " + (r ?? "помощник не отвечает"), true);
            dirty = true; UpdateApplyBtn(); UpdateModeCards();
        }

        // Автопереключение: батарея → «Эко», сеть → прежний режим
        void CheckPowerLine(bool force)
        {
            var ps = System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus.ToString();
            if (lastPowerLine == null) { lastPowerLine = ps; if (!force) return; }
            if (ps == lastPowerLine && !force) return;
            lastPowerLine = ps;
            if (!Profiles.AutoBattery || !Agent.Connected || applying) return;
            if (ps == "Offline" && Profiles.ActiveId != "eco")
            {
                beforeBattery = Profiles.ActiveId ?? "balance";
                log("… Зарядка отключена — включаю «Эко»");
                Apply("eco", false);
            }
            else if (ps == "Online" && Profiles.ActiveId == "eco" && beforeBattery != null)
            {
                var back = beforeBattery; beforeBattery = null;
                log("… Зарядка подключена — возвращаю «" + Profiles.Get(back).Name + "»");
                Apply(back, false);
            }
        }
    }
}
