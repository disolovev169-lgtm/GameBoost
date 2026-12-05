// GameBoost — вкладка «Кастомизация»: внешний вид панели задач Windows.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace GameBoost
{
    class CustomizePage
    {
        const string Xaml = @"
<Grid " + Theme.NS + @">
  <ScrollViewer VerticalScrollBarVisibility='Auto' FocusVisualStyle='{x:Null}' Margin='0,36,0,0'>
    <StackPanel Margin='40,0,40,30'>
      <DockPanel Margin='0,0,150,0'>
        <StackPanel>
          <TextBlock Text='Кастомизация' FontFamily='{StaticResource Display}' FontSize='30' FontWeight='Bold'/>
          <TextBlock Foreground='{StaticResource Muted}' Margin='0,4,0,0' TextWrapping='Wrap'
            Text='Внешний вид панели задач Windows. Меняется сразу, без перезагрузки. Всё возвращается одной кнопкой «Вернуть как было».'/>
        </StackPanel>
      </DockPanel>

      <!-- предпросмотр: «рабочий стол» с панелью задач -->
      <Border Margin='0,20,0,0' CornerRadius='14' Height='190' ClipToBounds='True' BorderBrush='{StaticResource Stroke}' BorderThickness='1'>
        <Grid>
          <Grid.Background>
            <LinearGradientBrush StartPoint='0,0' EndPoint='1,1'>
              <GradientStop Color='#2B5876' Offset='0'/><GradientStop Color='#4E4376' Offset='0.55'/><GradientStop Color='#1B1F2A' Offset='1'/>
            </LinearGradientBrush>
          </Grid.Background>
          <Border HorizontalAlignment='Center' VerticalAlignment='Top' Margin='0,18,0,0' Background='#66000000' CornerRadius='8' Padding='12,5'>
            <TextBlock Text='ПРЕДПРОСМОТР' Foreground='#CCFFFFFF' FontWeight='SemiBold' FontSize='12'/>
          </Border>
          <Border x:Name='PBar' Height='46' VerticalAlignment='Bottom'>
            <Grid>
              <StackPanel x:Name='PIcons' Orientation='Horizontal' HorizontalAlignment='Center' VerticalAlignment='Center' Margin='12,0'/>
              <StackPanel HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,16,0'>
                <TextBlock x:Name='PClock' FontSize='11.5' HorizontalAlignment='Right'/>
                <TextBlock x:Name='PDate' FontSize='11.5' HorizontalAlignment='Right'/>
              </StackPanel>
            </Grid>
          </Border>
        </Grid>
      </Border>

      <TextBlock Text='РАСПОЛОЖЕНИЕ' Style='{StaticResource Section}' Margin='0,24,0,10'/>
      <Border Style='{StaticResource Panel}'>
          <StackPanel>
            <TextBlock Text='Где панель' FontSize='13' Margin='0,0,0,6'/>
            <WrapPanel x:Name='PosSeg'/>
            <TextBlock x:Name='PosNote' Foreground='{StaticResource Muted}' FontSize='12' TextWrapping='Wrap' Margin='0,8,0,0'
              Text='Windows 11 не умеет переносить панель наверх или вбок — Microsoft убрала это. Сейчас так можно только сторонними модами Проводника.'/>
          </StackPanel>
      </Border>
      <UniformGrid x:Name='PosCards' Columns='1' Margin='-5,5,-5,0'/>

      <TextBlock Text='ЦВЕТ ПАНЕЛИ' Style='{StaticResource Section}' Margin='0,22,0,10'/>
      <Border Style='{StaticResource Panel}'>
        <StackPanel>
          <WrapPanel x:Name='StyleSeg'/>
          <TextBlock Text='Цвет' FontSize='13' Margin='0,14,0,8'/>
          <WrapPanel x:Name='Swatches'/>
          <TextBlock Foreground='{StaticResource Muted}' FontSize='12' TextWrapping='Wrap' Margin='0,10,0,0'
            Text='Цветная панель берёт цвет акцента Windows — им же подсвечиваются кнопки и выделения в программах (как при выборе цвета в «Параметрах»). Светлая тема программ не меняется.'/>
        </StackPanel>
      </Border>
      <UniformGrid x:Name='ColorCards' Columns='1' Margin='-5,5,-5,0'/>

      <TextBlock Text='ПОЛНОСТЬЮ ПРОЗРАЧНАЯ ПАНЕЛЬ' Style='{StaticResource Section}' Margin='0,22,0,10'/>
      <Border Style='{StaticResource Panel}'>
        <StackPanel>
          <DockPanel>
            <Button x:Name='BtnTtb' DockPanel.Dock='Right' Style='{StaticResource AccentSmallBtn}' Height='36' Padding='16,0' VerticalAlignment='Center'/>
            <StackPanel VerticalAlignment='Center' Margin='0,0,14,0'>
              <TextBlock Text='TranslucentTB' FontWeight='SemiBold' FontSize='14'/>
              <TextBlock x:Name='TtbStatus' Foreground='{StaticResource Muted}' FontSize='12' TextWrapping='Wrap' Margin='0,2,0,0'/>
            </StackPanel>
          </DockPanel>
          <WrapPanel x:Name='TtbSeg' Margin='0,12,0,0'/>
          <TextBlock Foreground='{StaticResource Muted}' FontSize='12' TextWrapping='Wrap' Margin='0,10,0,0'
            Text='Сама Windows не умеет делать панель полностью прозрачной — это делает бесплатная программа TranslucentTB из Microsoft Store (открытый код, Windows 10 и 11). Она запускается вместе с Windows и меняет только панель задач, меню «Пуск» не трогает. Удаляется как обычная программа.'/>
        </StackPanel>
      </Border>

      <TextBlock Text='ЗАРЯД МЫШКИ И НАУШНИКОВ' Style='{StaticResource Section}' Margin='0,22,0,10'/>
      <UniformGrid x:Name='HeadsetCards' Columns='2' Margin='-5,-5,-5,0'/>
      <Border Style='{StaticResource Panel}' Margin='0,5,0,0'>
        <StackPanel>
          <TextBlock x:Name='HeadsetStatus' FontSize='13' TextWrapping='Wrap'/>
          <TextBlock Foreground='{StaticResource Muted}' FontSize='12' TextWrapping='Wrap' Margin='0,8,0,0'
            Text='У часов появляется значок с процентом: круглый — наушники, квадратный — мышь. Зелёный — больше половины, жёлтый — меньше, красный — 20% и меньше (придёт напоминание), синий — заряжается, серый — мышь уснула и показан последний заряд. Работает и при закрытом GameBoost, запускается вместе с Windows.'/>
          <TextBlock Foreground='{StaticResource Muted}' FontSize='12' TextWrapping='Wrap' Margin='0,6,0,0'
            Text='Понимает: любые Bluetooth-наушники и мыши, которые сообщают заряд Windows; мыши с приёмником на чипе Compx (Redragon, ATK, VXE, VGN, Pulsar, Lamzu, Scyrox, Cougar и др.); Logitech (Unifying, Bolt, Lightspeed, гарнитуры G). Фирменные программы Razer, SteelSeries, Corsair и HyperX пока не поддерживаются. Если программа производителя мыши открыта, она может мешать — закройте её.'/>
          <TextBlock Foreground='{StaticResource Muted}' FontSize='12' TextWrapping='Wrap' Margin='0,6,0,0'>
            <Run Text='Windows 11 прячет новые значки под стрелку ^. Чтобы значок был всегда виден:'/>
            <Hyperlink x:Name='HeadsetPin' Foreground='{StaticResource Accent}' TextDecorations='None'><Run Text='открыть настройки значков'/></Hyperlink>
            <Run Text='→ «Другие значки панели задач» → включить GameBoost.'/>
          </TextBlock>
        </StackPanel>
      </Border>

      <DockPanel Margin='0,22,0,0'>
        <Button x:Name='BtnUndo' DockPanel.Dock='Right' Style='{StaticResource Btn}' Height='44' Padding='18,0'/>
        <TextBlock Foreground='{StaticResource Muted}' FontSize='12' TextWrapping='Wrap' VerticalAlignment='Center' Margin='0,0,20,0'
          Text='Меняются только обычные настройки Windows вашего пользователя (как в «Параметрах» → «Персонализация»). Права администратора не нужны.'/>
      </DockPanel>
    </StackPanel>
  </ScrollViewer>
</Grid>";

        public FrameworkElement Root;
        readonly Window W;
        readonly Action<string, string, bool> toast;
        readonly Action<string> log;
        static ResourceDictionary R { get { return Application.Current.Resources; } }
        T F<T>(string n) where T : class { return Root.FindName(n) as T; }

        Border PBar; StackPanel PIcons; TextBlock PClock, PDate, HeadsetStatus; WrapPanel Swatches; Button BtnUndo;
        DateTime headsetRead = DateTime.MinValue; bool headsetBusy;
        readonly List<Action> refresh = new List<Action>();
        bool loading, busy;
        int seg;

        // образцы цветов: название, RGB
        static readonly KeyValuePair<string, int>[] Colors =
        {
            new KeyValuePair<string, int>("Чёрный", 0x000000), new KeyValuePair<string, int>("Графит", 0x3A3F4B),
            new KeyValuePair<string, int>("Синий", 0x0078D4), new KeyValuePair<string, int>("Бирюзовый", 0x00A3A3),
            new KeyValuePair<string, int>("Зелёный", 0x2EB85C), new KeyValuePair<string, int>("Фиолетовый", 0x7A3FE0),
            new KeyValuePair<string, int>("Розовый", 0xD6338A), new KeyValuePair<string, int>("Красный", 0xD13438),
            new KeyValuePair<string, int>("Оранжевый", 0xF7630C), new KeyValuePair<string, int>("Золотой", 0xC9A227),
        };

        public CustomizePage(Window w, Action<string, string, bool> toast, Action<string> log)
        {
            W = w; this.toast = toast; this.log = log;
            Root = (FrameworkElement)XamlReader.Parse(Xaml);
            PBar = F<Border>("PBar"); PIcons = F<StackPanel>("PIcons"); PClock = F<TextBlock>("PClock"); PDate = F<TextBlock>("PDate");
            Swatches = F<WrapPanel>("Swatches"); BtnUndo = F<Button>("BtnUndo");
            loading = true;

            // расположение: Windows 10 умеет любую сторону, Windows 11 — только снизу
            var pos = F<WrapPanel>("PosSeg");
            if (Taskbar.IsWin11)
            {
                // Windows 11 сама не умеет — переносят бесплатные моды Windhawk «Vertical Taskbar» (слева/справа) и «Taskbar on top» (сверху)
                var names = new[] { "Снизу", "Сверху", "Слева", "Справа" }; var vals = new[] { "bottom", "top", "left", "right" };
                var rbs = new List<RadioButton>();
                var note = F<TextBlock>("PosNote");
                for (int i = 0; i < names.Length; i++)
                {
                    var rb = new RadioButton { Content = names[i], GroupName = "tbpos", Style = (Style)R["Seg"], Tag = vals[i] };
                    ToolTipService.SetShowOnDisabled(rb, true);
                    string name = names[i], val = vals[i];
                    rb.Checked += (s, e) =>
                    {
                        if (loading || val == Taskbar.Win11Pos) return;
                        Run(() => { Taskbar.SetWin11Pos(val); System.Threading.Thread.Sleep(1500); }, "Панель задач: " + name.ToLower(), "✔ Кастомизация: панель задач — " + name.ToLower());
                    };
                    pos.Children.Add(rb); rbs.Add(rb);
                }
                refresh.Add(() =>
                {
                    bool wh = Taskbar.WindhawkInstalled, v = wh && Taskbar.HasMod("taskbar-vertical"), t = wh && Taskbar.HasMod("taskbar-on-top");
                    string cur = wh ? Taskbar.Win11Pos : "bottom";
                    foreach (var rb in rbs)
                    {
                        var val = (string)rb.Tag;
                        bool ok = val == "bottom" || (val == "top" ? t : v);
                        rb.IsEnabled = ok; rb.Opacity = ok ? 1 : 0.4;
                        rb.ToolTip = ok ? null : val == "top" ? "Нужен мод Windhawk «Taskbar on top for Windows 11»" : "Нужен мод Windhawk «Vertical Taskbar for Windows 11»";
                        rb.IsChecked = val == cur;
                    }
                    note.Text = !wh
                        ? "Windows 11 сама не умеет переносить панель. Это делают бесплатные моды программы Windhawk: установите Windhawk (windhawk.net), в нём через «Поиск» — моды «Vertical Taskbar for Windows 11» (слева/справа) и «Taskbar on top for Windows 11» (сверху). После этого кнопки здесь заработают."
                        : !v || !t
                        ? "Работает через моды Windhawk. Не хватает мода " + (!v && !t ? "«Vertical Taskbar» и «Taskbar on top»" : !v ? "«Vertical Taskbar for Windows 11» (слева/справа)" : "«Taskbar on top for Windows 11» (сверху)") + " — поставьте его в Windhawk через «Поиск»."
                        : "Работает через моды Windhawk. Меняется сразу; «Пуск» может по-прежнему открываться снизу — особенность модов.";
                });
            }
            else
            {
                F<TextBlock>("PosNote").Text = "Панель переносится перезапуском Проводника: экран мигнёт на пару секунд, открытые папки закроются (программы — нет).";
                var names = new[] { "Снизу", "Сверху", "Слева", "Справа" }; var edges = new[] { 3, 1, 0, 2 };
                var rbs = new List<RadioButton>();
                for (int i = 0; i < names.Length; i++)
                {
                    var rb = new RadioButton { Content = names[i], GroupName = "tbpos", Style = (Style)R["Seg"], Tag = edges[i] };
                    string name = names[i]; int edge = edges[i];
                    rb.Checked += (s, e) =>
                    {
                        if (loading || edge == Taskbar.Edge) return;
                        if (MessageBox.Show(W, "Перенести панель задач: " + name.ToLower() + "?\n\nПроводник перезапустится на пару секунд — открытые папки закроются, программы продолжат работать.",
                            "GameBoost", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) { Refresh(); return; }
                        Run(() => Taskbar.SetEdge(edge), "Панель задач: " + name.ToLower(), "✔ Кастомизация: панель задач — " + name.ToLower());
                    };
                    pos.Children.Add(rb); rbs.Add(rb);
                }
                refresh.Add(() => { int cur = Taskbar.Edge; foreach (var rb in rbs) rb.IsChecked = (int)rb.Tag == cur; });
            }

            // TranslucentTB — полностью прозрачная панель
            var btnTtb = F<Button>("BtnTtb"); var ttbStatus = F<TextBlock>("TtbStatus"); var ttbSeg = F<WrapPanel>("TtbSeg");
            Seg(ttbSeg, new[] { "Полностью прозрачная", "Размытие", "Стекло", "Как в Windows" }, new[] { "clear", "blur", "acrylic", "normal" },
                () => Ttb.Installed ? Ttb.Accent : "", v => Ttb.Accent = v, "Панель задач: {0}");
            refresh.Add(() =>
            {
                bool inst = Ttb.Installed, run = inst && Ttb.Running;
                ttbSeg.IsEnabled = inst; ttbSeg.Opacity = inst ? 1 : 0.45;
                btnTtb.Visibility = inst && run ? Visibility.Collapsed : Visibility.Visible;
                btnTtb.Content = inst ? "Запустить" : "Установить бесплатно";
                ttbStatus.Text = !inst ? "Не установлена. Кнопка справа поставит её из Microsoft Store (1–2 минуты)."
                    : run ? "Работает. Выберите вид панели:" : "Установлена, но не запущена.";
            });
            btnTtb.Click += (s, e) =>
            {
                if (Ttb.Installed) { Run(() => { Ttb.Start(); System.Threading.Thread.Sleep(2500); }, "TranslucentTB запущена", null); return; }
                btnTtb.Content = "Устанавливаю…";
                Run(() =>
                    {
                        if (!Ttb.Install()) throw new Exception("открыл Microsoft Store — нажмите там «Получить», потом вернитесь на эту вкладку");
                        Ttb.Accent = "clear"; System.Threading.Thread.Sleep(2500);
                    },
                    "Готово: панель задач полностью прозрачная", "✔ Кастомизация: установлена TranslucentTB — панель задач прозрачная");
            };

            var posCards = F<UniformGrid>("PosCards");
            posCards.Children.Add(SwitchCard("", "Автоматически скрывать", "Панель прячется и появляется, когда подводите мышь к краю", () => Taskbar.AutoHide, v => Taskbar.AutoHide = v));

            // цвет
            Seg(F<WrapPanel>("StyleSeg"), new[] { "Светлая", "Тёмная", "Цветная" }, new[] { "light", "dark", "color" }, () => Taskbar.Style,
                v => { if (v == "light") Taskbar.SetLight(); else if (v == "dark") Taskbar.SetDark(); else { var c = Taskbar.AccentRgb; Taskbar.SetColor((byte)(c >> 16), (byte)(c >> 8), (byte)c); } },
                "Панель задач: {0}{1}");
            foreach (var c in Colors) Swatches.Children.Add(Swatch(c.Key, c.Value));
            var colorCards = F<UniformGrid>("ColorCards");
            colorCards.Children.Add(SwitchCard("\uE790", "Прозрачность", "Эффект матового стекла у панели, «Пуска» и окон", () => Taskbar.Transparency, v => Taskbar.Transparency = v));

            BtnUndo.Content = IconText("", "Вернуть как было");
            BtnUndo.Click += (s, e) => Run(() => Taskbar.Undo(), "Панель задач возвращена как была", "↺ Кастомизация: панель задач возвращена как была");

            // заряд мышки и наушников на панели задач
            HeadsetStatus = F<TextBlock>("HeadsetStatus");
            var hc = F<UniformGrid>("HeadsetCards");
            hc.Children.Add(SwitchCard("", "Наушники", "Заряд беспроводных наушников — значком у часов",
                () => Headset.ShowsNow(DevKind.Headset), v => { Headset.SetShows(DevKind.Headset, v); System.Threading.Thread.Sleep(1500); headsetRead = DateTime.MinValue; }));
            hc.Children.Add(SwitchCard("", "Мышь", "Заряд беспроводной мышки — значком у часов",
                () => Headset.ShowsNow(DevKind.Mouse), v => { Headset.SetShows(DevKind.Mouse, v); System.Threading.Thread.Sleep(1500); headsetRead = DateTime.MinValue; }));
            F<System.Windows.Documents.Hyperlink>("HeadsetPin").Click += (s, e) =>
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:taskbar") { UseShellExecute = true }); } catch { }
            };

            var clock = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            clock.Tick += (s, e) => { if (Root.IsVisible) UpdateClock(); };
            clock.Start();
            loading = false;
            Refresh();
        }

        /// Вкладку открыли — перечитать настройки (могли поменять в «Параметрах» Windows).
        public void Shown() { Refresh(); }

        void Refresh()
        {
            loading = true;
            foreach (var r in refresh) { try { r(); } catch { } }
            loading = false;
            BtnUndo.IsEnabled = Taskbar.CanUndo && !busy;
            Preview();
            UpdateHeadset();
        }

        /// Строка «сейчас подключено» под переключателями. Если индикатор работает — берём его последний опрос,
        /// иначе опрашиваем сами (в фоне и не чаще раза в 10 секунд: Refresh вызывается и при наведении мыши на образцы цвета).
        void UpdateHeadset()
        {
            if (headsetBusy || (DateTime.Now - headsetRead).TotalSeconds < 10) return;
            headsetBusy = true; headsetRead = DateTime.Now;
            Bg.Run(() =>
            {
                string text;
                try
                {
                    var list = Headset.LoadState() ?? Batteries.ReadAll();
                    text = list.Count == 0
                        ? "Сейчас не найдено беспроводных мышек и наушников, которые сообщают заряд (спящую мышь разбудит движение)."
                        : "Сейчас: " + string.Join(" · ", list.Select(h => h.KindName.ToLower() + " " + h.Name + " — " + h.Percent + "%" + (h.Charging ? ", заряжается" : "") + (h.Stale ? " (уснула, последнее значение)" : "")));
                }
                catch (Exception ex) { text = "Не удалось прочитать заряд: " + ex.Message; }
                W.Dispatcher.BeginInvoke(new Action(() => { HeadsetStatus.Text = text; headsetBusy = false; }));
            });
        }

        // ---------- применение (в фоне: Windows рассылает уведомление всем окнам) ----------
        void Run(Action a, string done, string logLine)
        {
            if (busy) { W.Dispatcher.BeginInvoke(new Action(Refresh)); return; }   // предыдущее ещё применяется — вернуть отметки как есть
            busy = true; BtnUndo.IsEnabled = false; Root.Cursor = Cursors.AppStarting;
            Bg.Run(() =>
            {
                string err = null;
                try { a(); } catch (UnauthorizedAccessException) { err = "Windows запретила менять эту настройку"; } catch (Exception ex) { err = ex.Message; }
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    busy = false; Root.Cursor = null;
                    if (err != null) toast("", "Не получилось: " + err, true);
                    else { toast("", done, false); if (logLine != null) log(logLine); }
                    Refresh();
                }));
            });
        }

        // ---------- элементы ----------
        void Seg(Panel host, string[] labels, string[] values, Func<string> get, Action<string> set, string doneFmt)
        {
            string group = "cz" + (seg++);
            var rbs = new List<RadioButton>();
            for (int i = 0; i < labels.Length; i++)
            {
                var rb = new RadioButton { Content = labels[i], GroupName = group, Style = (Style)R["Seg"], Tag = values[i] };
                string label = labels[i];
                rb.Checked += (s, e) =>
                {
                    if (loading) return;
                    var v = (string)((RadioButton)s).Tag;
                    Run(() => set(v), string.Format(doneFmt, label.ToLower(), TtbHint()), "✔ Кастомизация: " + string.Format(doneFmt, label.ToLower(), ""));
                };
                host.Children.Add(rb); rbs.Add(rb);
            }
            refresh.Add(() => { var cur = get(); foreach (var rb in rbs) rb.IsChecked = (string)rb.Tag == cur; });
        }

        Border SwitchCard(string glyph, string title, string desc, Func<bool> get, Action<bool> set)
        {
            var x = "<Border " + Theme.NS + " Style='{StaticResource OptCard}' Margin='5' Padding='16,14'><Grid>" +
                "<Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
                "<Border x:Name='Ic' Width='38' Height='38' CornerRadius='11' Background='{StaticResource Surface2}' VerticalAlignment='Center'>" +
                "<TextBlock x:Name='G' FontFamily='{StaticResource Icons}' FontSize='16' Foreground='{StaticResource Muted}' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>" +
                "<StackPanel Grid.Column='1' Margin='14,0,10,0' VerticalAlignment='Center'><TextBlock x:Name='T' FontWeight='SemiBold' FontSize='13.5'/>" +
                "<TextBlock x:Name='D' Foreground='{StaticResource Muted}' FontSize='11.5' Margin='0,2,0,0' TextWrapping='Wrap'/></StackPanel>" +
                "<CheckBox x:Name='Sw' Grid.Column='2' Style='{StaticResource Switch}' VerticalAlignment='Center' IsHitTestVisible='False'/>" +
                "</Grid></Border>";
            var card = (Border)XamlReader.Parse(x);
            ((TextBlock)card.FindName("G")).Text = glyph;
            ((TextBlock)card.FindName("T")).Text = title;
            ((TextBlock)card.FindName("D")).Text = desc;
            var sw = (CheckBox)card.FindName("Sw"); var ic = (Border)card.FindName("Ic"); var g = (TextBlock)card.FindName("G");
            Action paint = () =>
            {
                bool on = sw.IsChecked == true;
                card.BorderBrush = on ? new SolidColorBrush(Color.FromArgb(0x70, 0x3D, 0xDC, 0x84)) : (Brush)R["Stroke"];
                ic.Background = on ? (Brush)R["AccentSoft"] : (Brush)R["Surface2"];
                g.Foreground = on ? (Brush)R["Accent"] : (Brush)R["Muted"];
            };
            refresh.Add(() => { sw.IsChecked = get(); paint(); });
            card.MouseLeftButtonUp += (s, e) =>
            {
                if (busy) return;
                bool v = sw.IsChecked != true;
                sw.IsChecked = v; paint();
                Run(() => set(v), title + (v ? ": включено" : ": выключено"), "✔ Кастомизация: " + title.ToLower() + (v ? " — вкл." : " — выкл."));
            };
            return card;
        }

        FrameworkElement Swatch(string name, int rgb)
        {
            var c = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
            var ring = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(2), Margin = new Thickness(0, 0, 10, 8), Cursor = Cursors.Hand, ToolTip = name, Background = Brushes.Transparent };
            var dot = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = new SolidColorBrush(c), BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)), BorderThickness = new Thickness(1) };
            ring.Child = dot;
            refresh.Add(() =>
            {
                bool sel = Taskbar.Style == "color" && Near(Taskbar.AccentRgb, rgb);
                ring.BorderBrush = sel ? (Brush)R["Accent"] : Brushes.Transparent;
            });
            ring.MouseEnter += (s, e) => { if (ring.BorderBrush == Brushes.Transparent) ring.BorderBrush = (Brush)R["Stroke2"]; };
            ring.MouseLeave += (s, e) => Refresh();
            ring.MouseLeftButtonUp += (s, e) => Run(() => Taskbar.SetColor(c.R, c.G, c.B), "Цвет панели: " + name.ToLower() + TtbHint(), "✔ Кастомизация: цвет панели — " + name.ToLower());
            return ring;
        }

        /// Если панель рисует TranslucentTB, цвет Windows на ней не виден — подсказываем, что делать.
        static string TtbHint()
        {
            try { return Ttb.Installed && Ttb.Running && Ttb.Accent != "normal" ? " · сейчас панель рисует TranslucentTB — выберите ниже «Как в Windows», чтобы увидеть цвет" : ""; }
            catch { return ""; }
        }

        static bool Near(int a, int b)
        {
            Func<int, int, int> d = (x, sh) => Math.Abs(((x >> sh) & 0xFF) - ((b >> sh) & 0xFF));
            return d(a, 16) <= 6 && d(a, 8) <= 6 && d(a, 0) <= 6;
        }

        static FrameworkElement IconText(string glyph, string text)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = glyph, FontFamily = (FontFamily)R["Icons"], FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
            sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            return sp;
        }

        // ---------- предпросмотр ----------
        void Preview()
        {
            var style = Taskbar.Style; bool transp = Taskbar.Transparency;
            Color bg, fg;
            if (style == "light") { bg = Color.FromRgb(0xEE, 0xEE, 0xEE); fg = Color.FromRgb(0x1A, 0x1A, 0x1A); }
            else if (style == "dark") { bg = Color.FromRgb(0x1C, 0x1C, 0x1C); fg = Color.FromRgb(0xF2, 0xF2, 0xF2); }
            else
            {
                int a = Taskbar.AccentRgb;   // Windows красит панель тёмным оттенком акцента
                bg = Color.FromRgb((byte)((a >> 16 & 0xFF) * 0.5), (byte)((a >> 8 & 0xFF) * 0.5), (byte)((a & 0xFF) * 0.5));
                fg = Color.FromRgb(0xF2, 0xF2, 0xF2);
            }
            if (transp) bg.A = 0xD0;
            if (Ttb.Installed && Ttb.Running)   // TranslucentTB перекрывает цвет панели
            {
                var a = Ttb.Accent;
                if (a == "clear") bg = Color.FromArgb(0x1E, 0xFF, 0xFF, 0xFF);   // почти прозрачная — но видно, где панель
                else if (a == "blur" || a == "acrylic") bg = Color.FromArgb(0x55, 0x20, 0x20, 0x28);
                if (a != "normal") fg = Color.FromRgb(0xF2, 0xF2, 0xF2);
            }
            PBar.Background = new SolidColorBrush(bg);
            PClock.Foreground = PDate.Foreground = new SolidColorBrush(fg);

            PIcons.HorizontalAlignment = Taskbar.Centered ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            PIcons.Children.Clear();
            Action<string, Color> icon = (g, col) => PIcons.Children.Add(new TextBlock { Text = g, FontFamily = (FontFamily)R["Icons"], FontSize = 17, Foreground = new SolidColorBrush(col), Margin = new Thickness(9, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center });
            // «Пуск» — логотип из четырёх квадратов
            var logo = new UniformGrid { Rows = 2, Columns = 2, Width = 17, Height = 17, Margin = new Thickness(9, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
            for (int i = 0; i < 4; i++) logo.Children.Add(new Border { Background = new SolidColorBrush(Color.FromRgb(0x3B, 0x9C, 0xFF)), Margin = new Thickness(0.8), CornerRadius = new CornerRadius(1) });
            PIcons.Children.Add(logo);
            int sm = Taskbar.SearchMode;
            if (sm == 1) icon("", fg);
            else if (sm == 2 || sm == 3)
            {
                var box = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(10, 4, 14, 4), Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
                    Background = new SolidColorBrush(Color.FromArgb(0x30, fg.R, fg.G, fg.B)) };
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                sp.Children.Add(new TextBlock { Text = "", FontFamily = (FontFamily)R["Icons"], FontSize = 12, Foreground = new SolidColorBrush(fg), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
                sp.Children.Add(new TextBlock { Text = sm == 2 ? "Поиск          " : "Поиск", FontSize = 12, Foreground = new SolidColorBrush(fg) });
                box.Child = sp; PIcons.Children.Add(box);
            }
            if (Taskbar.TaskView) icon("", fg);
            icon("", Color.FromRgb(0xFF, 0xC8, 0x3D));                       // Проводник
            icon("", Color.FromRgb(0x3D, 0xDC, 0x84));                       // браузер
            icon("", Color.FromRgb(0xB0, 0x8C, 0xFF));                       // игра
            PBar.Opacity = Taskbar.AutoHide ? 0.35 : 1;

            // сторона экрана
            string side = "bottom";
            try { side = Taskbar.IsWin11 ? (Taskbar.WindhawkInstalled ? Taskbar.Win11Pos : "bottom") : new[] { "left", "top", "right", "bottom" }[Math.Max(0, Math.Min(3, Taskbar.Edge))]; } catch { }
            bool vert = side == "left" || side == "right";
            PBar.Height = vert ? double.NaN : 46; PBar.Width = vert ? 64 : double.NaN;
            PBar.VerticalAlignment = side == "top" ? VerticalAlignment.Top : vert ? VerticalAlignment.Stretch : VerticalAlignment.Bottom;
            PBar.HorizontalAlignment = side == "left" ? HorizontalAlignment.Left : side == "right" ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
            PIcons.Orientation = vert ? Orientation.Vertical : Orientation.Horizontal;
            if (vert) { PIcons.HorizontalAlignment = HorizontalAlignment.Center; PIcons.VerticalAlignment = VerticalAlignment.Top; PIcons.Margin = new Thickness(0, 12, 0, 0); }
            else { PIcons.VerticalAlignment = VerticalAlignment.Center; PIcons.Margin = new Thickness(12, 0, 12, 0); }
            foreach (FrameworkElement el in PIcons.Children) el.Margin = vert ? new Thickness(0, 4, 0, 4) : new Thickness(9, 0, 9, 0);
            if (vert) { var box = PIcons.Children.OfType<Border>().FirstOrDefault(); if (box != null) { int i = PIcons.Children.IndexOf(box); PIcons.Children.RemoveAt(i); PIcons.Children.Insert(i, new TextBlock { Text = "\uE721", FontFamily = (FontFamily)R["Icons"], FontSize = 17, Foreground = PClock.Foreground, Margin = new Thickness(0, 4, 0, 4), HorizontalAlignment = HorizontalAlignment.Center }); } }
            foreach (FrameworkElement el in PIcons.Children) el.HorizontalAlignment = HorizontalAlignment.Center;
            PDate.Visibility = vert ? Visibility.Collapsed : Visibility.Visible;
            ((FrameworkElement)PClock.Parent).VerticalAlignment = vert ? VerticalAlignment.Bottom : VerticalAlignment.Center;
            ((FrameworkElement)PClock.Parent).HorizontalAlignment = vert ? HorizontalAlignment.Center : HorizontalAlignment.Right;
            ((FrameworkElement)PClock.Parent).Margin = vert ? new Thickness(0, 0, 0, 10) : new Thickness(0, 0, 16, 0);
            UpdateClock();
        }

        void UpdateClock()
        {
            PClock.Text = DateTime.Now.ToString(Taskbar.Seconds ? "HH:mm:ss" : "HH:mm");
            PDate.Text = DateTime.Now.ToString("dd.MM.yyyy");
        }
    }
}
