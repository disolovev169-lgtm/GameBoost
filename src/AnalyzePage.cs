// Gula Fast — вкладка «Анализ ПК»: что нагружает компьютер и кнопка «Оптимизировать».
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace GameBoost
{
    class AnalyzePage
    {
        const string Xaml = @"
<Grid " + Theme.NS + @">
  <ScrollViewer VerticalScrollBarVisibility='Auto' FocusVisualStyle='{x:Null}' Margin='0,36,0,0'>
    <StackPanel Margin='40,0,40,30'>
      <DockPanel Margin='0,0,150,0'>
        <StackPanel>
          <TextBlock Text='Анализ ПК' FontFamily='{StaticResource Display}' FontSize='30' FontWeight='Bold'/>
          <TextBlock x:Name='Sub' Foreground='{StaticResource Muted}' Margin='0,4,0,0' TextWrapping='Wrap'
            Text='Что нагружает компьютер прямо сейчас и что можно безопасно выключить.'/>
        </StackPanel>
      </DockPanel>

      <!-- итог и кнопка -->
      <Border Style='{StaticResource Panel}' Margin='0,18,0,0' Padding='22,18'>
        <DockPanel>
          <StackPanel DockPanel.Dock='Right' VerticalAlignment='Center'>
            <Button x:Name='BtnOpt' Style='{StaticResource PlayBtn}' Width='280' Height='58'/>
            <StackPanel Orientation='Horizontal' HorizontalAlignment='Right' Margin='0,10,0,0'>
              <Button x:Name='BtnUndo' Style='{StaticResource SmallBtn}' Content='Вернуть как было' Margin='0,0,8,0'/>
              <Button x:Name='BtnRescan' Style='{StaticResource SmallBtn}' Content='Проверить снова'/>
            </StackPanel>
          </StackPanel>
          <Border x:Name='ScoreRing' Width='64' Height='64' CornerRadius='32' BorderThickness='4' VerticalAlignment='Center' Margin='0,0,18,0'>
            <TextBlock x:Name='ScoreGlyph' FontFamily='{StaticResource Icons}' FontSize='26' HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <StackPanel VerticalAlignment='Center' Margin='0,0,18,0'>
            <TextBlock x:Name='ScoreTitle' FontFamily='{StaticResource Display}' FontSize='20' FontWeight='SemiBold' TextWrapping='Wrap'/>
            <TextBlock x:Name='ScoreText' Foreground='{StaticResource Muted}' Margin='0,4,0,0' TextWrapping='Wrap'/>
          </StackPanel>
        </DockPanel>
      </Border>

      <TextBlock Text='СЕЙЧАС НАГРУЖАЮТ СИСТЕМУ' Style='{StaticResource Section}' Margin='0,24,0,4'/>
      <TextBlock Foreground='{StaticResource Muted}' FontSize='12' Margin='0,0,0,10' Text='Замер за 2 секунды. Системные процессы, антивирус, драйверы и Steam закрыть нельзя — они нужны Windows.'/>
      <StackPanel x:Name='Procs'/>

      <TextBlock Text='СИСТЕМА' Style='{StaticResource Section}' Margin='0,24,0,10'/>
      <StackPanel x:Name='ChecksPanel'/>

      <TextBlock Text='АВТОЗАГРУЗКА' Style='{StaticResource Section}' Margin='0,24,0,4'/>
      <TextBlock Foreground='{StaticResource Muted}' FontSize='12' Margin='0,0,0,10' TextWrapping='Wrap'
        Text='Программы, которые стартуют вместе с Windows. Отключение не удаляет программу — просто она не будет запускаться сама.'/>
      <StackPanel x:Name='StartupPanel'/>
    </StackPanel>
  </ScrollViewer>
</Grid>";

        public FrameworkElement Root;
        readonly Window W;
        readonly Action<string, string, bool> toast;
        readonly Action<string> log;
        readonly Action openModes;
        static ResourceDictionary R { get { return Application.Current.Resources; } }
        T F<T>(string n) where T : class { return Root.FindName(n) as T; }

        StackPanel Procs, ChecksPanel, StartupPanel; Button BtnOpt, BtnUndo, BtnRescan;
        List<ProcInfo> procs = new List<ProcInfo>(); List<StartupItem> startup = new List<StartupItem>(); List<Check> checks = new List<Check>();
        bool scanning, scannedOnce;

        public AnalyzePage(Window w, Action<string, string, bool> toast, Action<string> log, Action openModes)
        {
            W = w; this.toast = toast; this.log = log; this.openModes = openModes;
            Root = (FrameworkElement)XamlReader.Parse(Xaml);
            Procs = F<StackPanel>("Procs"); ChecksPanel = F<StackPanel>("ChecksPanel"); StartupPanel = F<StackPanel>("StartupPanel");
            BtnOpt = F<Button>("BtnOpt"); BtnUndo = F<Button>("BtnUndo"); BtnRescan = F<Button>("BtnRescan");
            SetOptContent("ОПТИМИЗИРОВАТЬ", "сначала покажу, что будет сделано", "");
            BtnOpt.Click += (s, e) => Optimize();
            BtnRescan.Click += (s, e) => Scan();
            BtnUndo.Click += (s, e) =>
            {
                int n = Analyzer.Undo();
                toast("", n > 0 ? "Вернул как было: " + n + " изменений (автозагрузка и настройки)" : "Возвращать нечего", false);
                log("↺ Оптимизация отменена: " + n + " изменений");
                Scan();
            };
        }

        /// Вызывается при открытии вкладки — первый анализ запускается сам.
        public void Shown() { if (!scannedOnce) Scan(); }

        void SetOptContent(string title, string sub, string glyph)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = glyph, FontFamily = (FontFamily)R["Icons"], FontSize = 20, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) });
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(new TextBlock { Text = title, FontFamily = (FontFamily)R["Display"], FontSize = 18, FontWeight = FontWeights.Black });
            t.Children.Add(new TextBlock { Text = sub, FontSize = 11.5, Opacity = 0.75 });
            sp.Children.Add(t);
            BtnOpt.Content = sp;
        }

        // ---------- анализ ----------
        void Scan()
        {
            if (scanning) return;
            scanning = true; scannedOnce = true;
            BtnOpt.IsEnabled = false; BtnRescan.IsEnabled = false;
            Score("", "Muted", "Анализирую компьютер…", "Замеряю нагрузку программ, проверяю автозагрузку, диски и настройки Windows.");
            new Thread(() =>
            {
                List<ProcInfo> p = null; List<StartupItem> s = null; List<Check> c = null; string err = null;
                try { p = Analyzer.SampleProcesses(2000); s = Analyzer.Startup(); c = Analyzer.Checks(); }
                catch (Exception ex) { err = ex.Message; }
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    scanning = false; BtnOpt.IsEnabled = true; BtnRescan.IsEnabled = true;
                    if (err != null) { Score("", "Danger", "Не удалось проанализировать", err); return; }
                    procs = p; startup = s; checks = c;
                    Render();
                }));
            }) { IsBackground = true }.Start();
        }

        void Score(string glyph, string color, string title, string text)
        {
            var c = ((SolidColorBrush)R[color]).Color;
            F<Border>("ScoreRing").BorderBrush = new SolidColorBrush(c);
            F<Border>("ScoreRing").Background = new SolidColorBrush(Color.FromArgb(0x1A, c.R, c.G, c.B));
            F<TextBlock>("ScoreGlyph").Text = glyph; F<TextBlock>("ScoreGlyph").Foreground = new SolidColorBrush(c);
            F<TextBlock>("ScoreTitle").Text = title; F<TextBlock>("ScoreText").Text = text;
        }

        void Render()
        {
            // итог
            var bgProcs = procs.Where(x => x.Suggest).ToList();
            var bgStart = startup.Where(x => x.Suggest).ToList();
            var fixes = checks.Where(x => x.Suggest && x.Fix != "").ToList();
            int problems = checks.Count(x => x.Level == 2) + (bgProcs.Count > 0 ? 1 : 0);
            long ramFree = bgProcs.Sum(x => x.RamMb);
            int todo = bgProcs.Count + bgStart.Count + fixes.Count;
            if (problems == 0 && todo == 0) Score("", "Accent", "Всё в порядке", "Ничего лишнего не нашёл — компьютер готов к игре.");
            else Score(problems > 0 ? "" : "", problems > 0 ? "Warn" : "Accent",
                (problems > 0 ? "Найдено проблем: " + problems : "Есть что улучшить"),
                string.Join(" · ", new[] {
                    checks.Any(x => x.Level == 2) ? "в системе: " + string.Join(", ", checks.Where(x => x.Level == 2).Select(x => x.Id.StartsWith("disk") ? "мало места на " + x.Id.Substring(4) + ":" : x.Id == "ram" ? "мало памяти" : x.Id == "temp" ? "много мусора" : x.Id == "dvr" ? "фоновая запись Xbox" : x.Id == "power" ? "экономичное питание" : x.Title)) : null,
                    bgProcs.Count > 0 ? "лишних программ в фоне: " + bgProcs.Count + " (~" + (ramFree >= 1024 ? (ramFree / 1024.0).ToString("0.0") + " ГБ" : ramFree + " МБ") + " памяти)" : null,
                    bgStart.Count > 0 ? "можно убрать из автозагрузки: " + bgStart.Count : null,
                    fixes.Count > 0 ? "настроек исправить: " + fixes.Count : null }.Where(x => x != null)));
            SetOptContent(todo > 0 ? "ОПТИМИЗИРОВАТЬ" : "ВСЁ ОПТИМАЛЬНО", todo > 0 ? todo + " действий · сначала покажу список" : "нечего выключать", "");
            BtnOpt.IsEnabled = todo > 0;
            BtnUndo.Visibility = Analyzer.HasUndo ? Visibility.Visible : Visibility.Collapsed;

            // процессы: 10 самых тяжёлых (системные — для понимания, без кнопки)
            Procs.Children.Clear();
            double maxCpu = Math.Max(10, procs.Take(10).Select(x => x.Cpu).DefaultIfEmpty(0).Max());
            foreach (var p in procs.Where(x => x.Cpu >= 0.3 || x.RamMb >= 150).Take(10)) Procs.Children.Add(ProcRow(p, maxCpu));
            if (Procs.Children.Count == 0) Procs.Children.Add(new TextBlock { Text = "Сейчас ничего заметно не нагружает систему.", Foreground = (Brush)R["Muted"] });

            // проверки
            ChecksPanel.Children.Clear();
            foreach (var c in checks) ChecksPanel.Children.Add(CheckRow(c));

            // автозагрузка
            StartupPanel.Children.Clear();
            foreach (var s in startup) StartupPanel.Children.Add(StartupRow(s));
            if (startup.Count == 0) StartupPanel.Children.Add(new TextBlock { Text = "Автозагрузка пуста.", Foreground = (Brush)R["Muted"] });
        }

        static ImageSource Icon(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return null;
                using (var ic = System.Drawing.Icon.ExtractAssociatedIcon(path))
                { var s = Imaging.CreateBitmapSourceFromHIcon(ic.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); s.Freeze(); return s; }
            }
            catch { return null; }
        }

        Border Badge(string text, string color)
        {
            var c = ((SolidColorBrush)R[color]).Color;
            return new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Color.FromArgb(0x26, c.R, c.G, c.B)), Child = new TextBlock { Text = text, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = (Brush)R[color] } };
        }

        FrameworkElement ProcRow(ProcInfo p, double maxCpu)
        {
            var row = new Border { Style = (Style)R["Panel"], Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(14, 10, 14, 10) };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            var ic = new Image { Source = Icon(p.Path), Width = 26, Height = 26, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(ic);
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            var t = new StackPanel { Orientation = Orientation.Horizontal };
            t.Children.Add(new TextBlock { Text = p.Title, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 360 });
            if (p.Suggest) t.Children.Add(Badge("ЛИШНЕЕ В ФОНЕ", "Warn"));
            if (p.Pids.Count > 1) t.Children.Add(new TextBlock { Text = "  ×" + p.Pids.Count, Foreground = (Brush)R["Muted"], FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
            info.Children.Add(t);
            info.Children.Add(new TextBlock { Text = p.Name + ".exe · " + p.Tip, Foreground = (Brush)R["Muted"], FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) });
            Grid.SetColumn(info, 1); g.Children.Add(info);
            // нагрузка
            var load = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            var lt = new DockPanel();
            var ram = new TextBlock { Text = p.RamMb >= 1024 ? (p.RamMb / 1024.0).ToString("0.0") + " ГБ" : p.RamMb + " МБ", Foreground = (Brush)R["Muted"], FontSize = 12 };
            DockPanel.SetDock(ram, Dock.Right); lt.Children.Add(ram);
            lt.Children.Add(new TextBlock { Text = "CPU " + p.Cpu.ToString("0.#") + "%", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = (Brush)R[p.Cpu >= 25 ? "Warn" : "Text"] });
            load.Children.Add(lt);
            var bar = new Grid { Height = 4, Margin = new Thickness(0, 6, 0, 0) };
            bar.Children.Add(new Border { CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Color.FromRgb(0x26, 0x2B, 0x38)) });
            bar.Children.Add(new Border { CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(2, 150 * Math.Min(1, p.Cpu / maxCpu)), Background = (Brush)R[p.Cpu >= 25 ? "Warn" : "AccentGrad"] });
            load.Children.Add(bar);
            Grid.SetColumn(load, 2); g.Children.Add(load);
            if (p.CanClose)
            {
                var btn = new Button { Style = (Style)R["SmallBtn"], Content = "Закрыть", VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
                btn.Click += (s, e) =>
                {
                    if (!Confirm("Закрыть «" + p.Title + "»?", "Программа закроется (" + p.Pids.Count + " проц., " + p.RamMb + " МБ памяти). Несохранённые данные в ней могут пропасть.", "Закрыть")) return;
                    int n = Analyzer.Close(p);
                    toast("", "«" + p.Title + "» закрыта", false); log("✔ Закрыта программа «" + p.Title + "» (" + n + " проц.)");
                    Scan();
                };
                Grid.SetColumn(btn, 3); g.Children.Add(btn);
            }
            else
            {
                var lk = new TextBlock { Text = "", FontFamily = (FontFamily)R["Icons"], Foreground = (Brush)R["Muted"], HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Нужно Windows — не трогаем" };
                Grid.SetColumn(lk, 3); g.Children.Add(lk);
            }
            row.Child = g;
            return row;
        }

        FrameworkElement CheckRow(Check c)
        {
            var color = c.Level == 2 ? "Danger" : c.Level == 1 ? "Warn" : "Accent";
            var row = new Border { Style = (Style)R["Panel"], Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(14, 10, 14, 10) };
            var dp = new DockPanel();
            if (c.Fix != "")
            {
                var btn = new Button { Style = (Style)R[c.Level == 2 ? "AccentSmallBtn" : "SmallBtn"], Content = c.Fix, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
                DockPanel.SetDock(btn, Dock.Right);
                btn.Click += (s, e) =>
                {
                    if (c.Id == "power") { openModes(); return; }
                    var r = Analyzer.Fix(c.Id);
                    if (r != null) { toast("", "Готово: " + r, false); log("✔ Анализ ПК: " + r); }
                    Scan();
                };
                dp.Children.Add(btn);
            }
            dp.Children.Add(new TextBlock { Text = c.Level == 0 ? "" : "", FontFamily = (FontFamily)R["Icons"], Foreground = (Brush)R[color], FontSize = 16, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) });
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = c.Title, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(new TextBlock { Text = c.Detail, Foreground = (Brush)R["Muted"], FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
            dp.Children.Add(sp);
            row.Child = dp;
            return row;
        }

        FrameworkElement StartupRow(StartupItem s)
        {
            var row = new Border { Style = (Style)R["Panel"], Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(14, 10, 14, 10) };
            var dp = new DockPanel();
            if (s.CanChange)
            {
                var sw = new CheckBox { Style = (Style)R["Switch"], IsChecked = s.Enabled, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), ToolTip = "Запускать вместе с Windows" };
                sw.Click += (o, e) =>
                {
                    Analyzer.SetStartup(s, sw.IsChecked == true);
                    toast(sw.IsChecked == true ? "" : "", "«" + s.Name + "» " + (s.Enabled ? "будет запускаться с Windows" : "больше не запускается с Windows"), false);
                    log((s.Enabled ? "✔ Автозагрузка включена: " : "✔ Автозагрузка отключена: ") + s.Name);
                };
                DockPanel.SetDock(sw, Dock.Right); dp.Children.Add(sw);
            }
            else
            {
                var lk = new TextBlock { Text = s.Enabled ? "вкл." : "выкл.", Foreground = (Brush)R["Muted"], VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
                DockPanel.SetDock(lk, Dock.Right); dp.Children.Add(lk);
            }
            var exe = ExtractExe(s.Command);
            dp.Children.Add(new Image { Source = Icon(exe), Width = 22, Height = 22, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) });
            var sp = new StackPanel();
            var t = new StackPanel { Orientation = Orientation.Horizontal };
            t.Children.Add(new TextBlock { Text = s.Name, FontWeight = FontWeights.SemiBold, Opacity = s.Enabled ? 1 : 0.55, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 420 });
            if (s.Suggest) t.Children.Add(Badge("МОЖНО ОТКЛЮЧИТЬ", "Warn"));
            sp.Children.Add(t);
            sp.Children.Add(new TextBlock { Text = s.Location + " · " + s.Tip, Foreground = (Brush)R["Muted"], FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) });
            dp.Children.Add(sp);
            row.Child = dp;
            return row;
        }

        static string ExtractExe(string cmd)
        {
            if (string.IsNullOrEmpty(cmd)) return null;
            cmd = Environment.ExpandEnvironmentVariables(cmd.Trim());
            if (cmd.StartsWith("\"")) { var i = cmd.IndexOf('"', 1); return i > 1 ? cmd.Substring(1, i - 1) : null; }
            var e = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            return e > 0 ? cmd.Substring(0, e + 4) : cmd.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? null : cmd;
        }

        // ---------- оптимизация ----------
        void Optimize()
        {
            var bgProcs = procs.Where(x => x.Suggest).ToList();
            var bgStart = startup.Where(x => x.Suggest && x.Enabled).ToList();
            var fixes = checks.Where(x => x.Suggest && x.Fix != "" && x.Id != "power").ToList();
            if (bgProcs.Count + bgStart.Count + fixes.Count == 0) { toast("", "Нечего оптимизировать — всё уже хорошо", false); return; }
            var lines = new List<string>();
            if (bgProcs.Count > 0) { lines.Add("Закрыть лишние программы в фоне:"); lines.AddRange(bgProcs.Select(p => "   • " + p.Title + "  (" + p.RamMb + " МБ)")); }
            if (bgStart.Count > 0) { lines.Add("Убрать из автозагрузки (программы останутся, просто не будут стартовать сами):"); lines.AddRange(bgStart.Select(s => "   • " + s.Name)); }
            if (fixes.Count > 0) { lines.Add("Исправить настройки:"); lines.AddRange(fixes.Select(c => "   • " + c.Title)); }
            lines.Add("");
            lines.Add("Системные процессы, антивирус, драйверы, Steam, Discord и Spotify не трогаются. Автозагрузку и настройки можно вернуть кнопкой «Вернуть как было».");
            if (!Confirm("Оптимизировать компьютер?", string.Join("\n", lines), "Оптимизировать")) return;

            BtnOpt.IsEnabled = false;
            SetOptContent("ОПТИМИЗИРУЮ…", "закрываю лишнее и применяю настройки", "");
            new Thread(() =>
            {
                var done = new List<string>(); long freed = 0;
                foreach (var p in bgProcs) { try { if (Analyzer.Close(p) > 0) { done.Add("закрыта «" + p.Title + "»"); freed += p.RamMb; } } catch { } }
                foreach (var s in bgStart) { try { Analyzer.DisableStartupRemember(s); done.Add("из автозагрузки убрана «" + s.Name + "»"); } catch { } }
                foreach (var c in fixes) { try { var r = Analyzer.Fix(c.Id); if (r != null) done.Add(r); } catch { } }
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    log("✔ Оптимизация ПК: " + done.Count + " действий" + (freed > 0 ? ", освобождено ~" + freed + " МБ памяти" : ""));
                    foreach (var d in done) log("  " + d);
                    toast("", "Готово: " + done.Count + " действий" + (freed > 0 ? " · освобождено ~" + (freed >= 1024 ? (freed / 1024.0).ToString("0.0") + " ГБ" : freed + " МБ") + " памяти" : ""), false);
                    Scan();
                }));
            }) { IsBackground = true }.Start();
        }

        /// Окно подтверждения в стиле Gula Fast.
        bool Confirm(string title, string text, string ok)
        {
            var x = @"<Window " + Theme.NS + @" xmlns:shell='clr-namespace:System.Windows.Shell;assembly=PresentationFramework'
  Width='580' SizeToContent='Height' MaxHeight='720' WindowStartupLocation='CenterOwner' WindowStyle='None' ResizeMode='NoResize' ShowInTaskbar='False'
  Background='{StaticResource Surface}' Foreground='{StaticResource Text}' FontFamily='{StaticResource UI}' FontSize='13'>
  <shell:WindowChrome.WindowChrome><shell:WindowChrome CaptionHeight='40' GlassFrameThickness='0' ResizeBorderThickness='0'/></shell:WindowChrome.WindowChrome>
  <Border BorderBrush='{StaticResource Stroke2}' BorderThickness='1'>
    <DockPanel Margin='24,20,24,20'>
      <TextBlock x:Name='T' DockPanel.Dock='Top' FontFamily='{StaticResource Display}' FontSize='20' FontWeight='SemiBold' TextWrapping='Wrap'/>
      <StackPanel DockPanel.Dock='Bottom' Orientation='Horizontal' HorizontalAlignment='Right' Margin='0,18,0,0'>
        <Button x:Name='Cancel' Style='{StaticResource Btn}' Content='Отмена'/>
        <Button x:Name='Ok' Style='{StaticResource AccentSmallBtn}' Height='40' Padding='20,0' Margin='10,0,0,0'/>
      </StackPanel>
      <ScrollViewer VerticalScrollBarVisibility='Auto' Margin='0,10,0,0'><TextBlock x:Name='B' TextWrapping='Wrap' Foreground='{StaticResource Text}' LineHeight='20'/></ScrollViewer>
    </DockPanel>
  </Border>
</Window>";
            var w = (Window)XamlReader.Parse(x);
            w.Owner = W;
            ((TextBlock)w.FindName("T")).Text = title; ((TextBlock)w.FindName("B")).Text = text;
            ((Button)w.FindName("Ok")).Content = ok;
            ((Button)w.FindName("Cancel")).Click += (s, e) => w.DialogResult = false;
            ((Button)w.FindName("Ok")).Click += (s, e) => w.DialogResult = true;
            w.KeyDown += (s, e) => { if (e.Key == Key.Escape) w.DialogResult = false; };
            return w.ShowDialog() == true;
        }
    }
}
