// Gula Fast — отдельный слот во вкладке «Тест»: проверка клавиатуры, мыши и наушников.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GameBoost
{
    class PeriphTest
    {
        static ResourceDictionary R { get { return Application.Current.Resources; } }
        readonly Window W;
        public readonly Border Root;
        readonly StackPanel body = new StackPanel();
        readonly List<RadioButton> tabs = new List<RadioButton>();
        int mode = -1;

        public PeriphTest(Window w)
        {
            W = w;
            var host = new StackPanel();
            host.Children.Add(new TextBlock { Text = "КЛАВИАТУРА, МЫШЬ И НАУШНИКИ", Style = (Style)R["Section"], Margin = new Thickness(0, 22, 0, 10) });
            var panel = new Border { Style = (Style)R["Panel"] };
            var inner = new StackPanel();
            var seg = new WrapPanel();
            string[] names = { "Клавиатура", "Мышь", "Наушники" };
            for (int i = 0; i < 3; i++)
            {
                int ii = i;
                var rb = new RadioButton { Content = names[i], GroupName = "periph", Style = (Style)R["Seg"] };
                rb.Checked += (s, e) => Open(ii);
                tabs.Add(rb); seg.Children.Add(rb);
            }
            inner.Children.Add(seg);
            inner.Children.Add(body);
            body.Margin = new Thickness(0, 14, 0, 0);
            panel.Child = inner;
            host.Children.Add(panel);
            Root = new Border { Child = host };
            Show(new TextBlock { Text = "Выберите, что проверить. Каждый тест работает только пока открыта его вкладка.", Foreground = (Brush)R["Muted"], TextWrapping = TextWrapping.Wrap });
            W.PreviewKeyDown += OnKey; W.PreviewKeyUp += OnKeyUp;
        }

        void Show(UIElement e) { body.Children.Clear(); body.Children.Add(e); }

        void Open(int m)
        {
            StopSound(); mode = m;
            if (m == 0) Show(BuildKeyboard()); else if (m == 1) Show(BuildMouse()); else Show(BuildAudio());
        }

        static TextBlock Muted(string t) { return new TextBlock { Text = t, Foreground = (Brush)R["Muted"], FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) }; }

        // ===== Клавиатура =====
        readonly Dictionary<Key, Border> keyCells = new Dictionary<Key, Border>();
        readonly HashSet<Key> seen = new HashSet<Key>();
        TextBlock keyInfo; int keyTotal;
        static readonly Brush OkBrush = new SolidColorBrush(Color.FromRgb(0x2E, 0xA0, 0x5B));
        static readonly Brush DownBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xC4, 0x57));

        FrameworkElement BuildKeyboard()
        {
            keyCells.Clear(); seen.Clear(); keyTotal = 0;
            var sp = new StackPanel();
            sp.Children.Add(Muted("Нажимайте любые клавиши: нажатая подсветится жёлтым, а проверенная останется зелёной. Если клавиша не загорается, она не работает. Пока открыта эта вкладка, клавиши не попадают в остальную программу."));
            string[][] rows = {
              new[] { "Esc|Escape|1", "F1|F1|1", "F2|F2|1", "F3|F3|1", "F4|F4|1", "F5|F5|1", "F6|F6|1", "F7|F7|1", "F8|F8|1", "F9|F9|1", "F10|F10|1", "F11|F11|1", "F12|F12|1", "Del|Delete|1.2" },
              new[] { "`|Oem3|1", "1|D1|1", "2|D2|1", "3|D3|1", "4|D4|1", "5|D5|1", "6|D6|1", "7|D7|1", "8|D8|1", "9|D9|1", "0|D0|1", "-|OemMinus|1", "=|OemPlus|1", "Backspace|Back|2" },
              new[] { "Tab|Tab|1.5", "Q|Q|1", "W|W|1", "E|E|1", "R|R|1", "T|T|1", "Y|Y|1", "U|U|1", "I|I|1", "O|O|1", "P|P|1", "[|OemOpenBrackets|1", "]|Oem6|1", "\\|Oem5|1.5" },
              new[] { "Caps|CapsLock|1.8", "A|A|1", "S|S|1", "D|D|1", "F|F|1", "G|G|1", "H|H|1", "J|J|1", "K|K|1", "L|L|1", ";|Oem1|1", "'|OemQuotes|1", "Enter|Return|2.2" },
              new[] { "Shift|LeftShift|2.3", "Z|Z|1", "X|X|1", "C|C|1", "V|V|1", "B|B|1", "N|N|1", "M|M|1", ",|OemComma|1", ".|OemPeriod|1", "/|OemQuestion|1", "Shift|RightShift|2.7" },
              new[] { "Ctrl|LeftCtrl|1.4", "Win|LWin|1.2", "Alt|LeftAlt|1.2", "Пробел|Space|6", "Alt|RightAlt|1.2", "Win|RWin|1.2", "Ctrl|RightCtrl|1.4", "←|Left|1", "↑|Up|1", "↓|Down|1", "→|Right|1" }
            };
            foreach (var row in rows)
            {
                var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
                foreach (var spec in row)
                {
                    var p = spec.Split('|'); Key k; if (!Enum.TryParse(p[1], out k)) continue;
                    double wd = double.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture) * 34;
                    var cell = new Border { Width = wd, Height = 32, Margin = new Thickness(0, 0, 4, 0), CornerRadius = new CornerRadius(6), Background = (Brush)R["Surface2"] };
                    cell.Child = new TextBlock { Text = p[0], FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                    if (!keyCells.ContainsKey(k)) keyCells[k] = cell;
                    line.Children.Add(cell);
                }
                sp.Children.Add(line);
            }
            keyInfo = new TextBlock { Margin = new Thickness(0, 10, 0, 0), Foreground = (Brush)R["Muted"], Text = "Проверено клавиш: 0" };
            sp.Children.Add(keyInfo);
            var reset = new Button { Content = "Сбросить", Style = (Style)R["SmallBtn"], HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
            reset.Click += (s, e) => Open(0);
            sp.Children.Add(reset);
            var sc = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = sp };
            return sc;
        }

        static Key Real(KeyEventArgs e) { return e.Key == Key.System ? e.SystemKey : e.Key == Key.ImeProcessed ? e.ImeProcessedKey : e.Key; }

        void OnKey(object s, KeyEventArgs e)
        {
            if (mode != 0 || Root.Visibility != Visibility.Visible || !Root.IsVisible) return;
            var k = Real(e); Border c;
            if (!keyCells.TryGetValue(k, out c)) { if (k == Key.None) return; keyInfo.Text = "Нажата клавиша без значка на схеме: " + k + ". Проверено клавиш: " + seen.Count; e.Handled = true; return; }
            c.Background = DownBrush; ((TextBlock)c.Child).Foreground = Brushes.Black;
            if (seen.Add(k)) keyTotal++;
            keyInfo.Text = "Проверено клавиш: " + seen.Count + " из " + keyCells.Count;
            e.Handled = true;
        }
        void OnKeyUp(object s, KeyEventArgs e)
        {
            if (mode != 0 || !Root.IsVisible) return;
            Border c; if (keyCells.TryGetValue(Real(e), out c)) { c.Background = OkBrush; ((TextBlock)c.Child).Foreground = Brushes.White; e.Handled = true; }
        }

        // ===== Мышь =====
        TextBlock mInfo, mHz, mClicks, mWheel; Border mArea; readonly Dictionary<string, Border> mBtn = new Dictionary<string, Border>();
        int clickCount, wheelUp, wheelDown, dblCount; double hzPeak; long lastTick; int moves; readonly Stopwatch sw = Stopwatch.StartNew(); long winStart;

        FrameworkElement BuildMouse()
        {
            mBtn.Clear(); clickCount = wheelUp = wheelDown = dblCount = 0; hzPeak = 0; moves = 0; winStart = 0;
            var sp = new StackPanel();
            sp.Children.Add(Muted("Нажимайте все кнопки мыши и крутите колесо внутри рамки. Двигайте мышь быстро, чтобы измерить частоту опроса (примерно, зависит от загрузки программы). Если кнопка не загорается или клик «двоится» (счётчик двойных кликов растёт при одиночных нажатиях), мышь изнашивается."));
            var buttons = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            foreach (var n in new[] { "Левая", "Средняя", "Правая", "Назад", "Вперёд" })
            {
                var b = new Border { Width = 86, Height = 34, CornerRadius = new CornerRadius(8), Background = (Brush)R["Surface2"], Margin = new Thickness(0, 0, 8, 0), Child = new TextBlock { Text = n, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                mBtn[n] = b; buttons.Children.Add(b);
            }
            sp.Children.Add(buttons);
            mInfo = new TextBlock { Text = "Наведите мышь на рамку", Foreground = (Brush)R["Muted"], HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            mArea = new Border { Height = 170, CornerRadius = new CornerRadius(10), BorderBrush = (Brush)R["Accent"], BorderThickness = new Thickness(1.5), Background = Brushes.Transparent, Child = mInfo };
            mArea.MouseDown += (s, e) => { Press(e.ChangedButton, true); if (e.ClickCount == 2) dblCount++; clickCount++; UpdMouse(); e.Handled = true; };
            mArea.MouseUp += (s, e) => { Press(e.ChangedButton, false); e.Handled = true; };
            mArea.MouseWheel += (s, e) => { if (e.Delta > 0) wheelUp++; else wheelDown++; UpdMouse(); e.Handled = true; };
            mArea.MouseMove += (s, e) =>
            {
                long t = sw.ElapsedTicks; if (winStart == 0) winStart = t;
                moves++;
                double secs = (double)(t - winStart) / Stopwatch.Frequency;
                if (secs >= 0.5) { double hz = moves / secs; if (hz > hzPeak) hzPeak = hz; moves = 0; winStart = t; UpdMouse(); }
                lastTick = t;
            };
            mArea.MouseLeave += (s, e) => { moves = 0; winStart = 0; };
            sp.Children.Add(mArea);
            mClicks = new TextBlock { Margin = new Thickness(0, 10, 0, 0) }; mWheel = new TextBlock { Margin = new Thickness(0, 2, 0, 0) }; mHz = new TextBlock { Margin = new Thickness(0, 2, 0, 0) };
            sp.Children.Add(mClicks); sp.Children.Add(mWheel); sp.Children.Add(mHz);
            var reset = new Button { Content = "Сбросить", Style = (Style)R["SmallBtn"], HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
            reset.Click += (s, e) => Open(1);
            sp.Children.Add(reset);
            UpdMouse();
            return sp;
        }

        void Press(MouseButton b, bool down)
        {
            string n = b == MouseButton.Left ? "Левая" : b == MouseButton.Middle ? "Средняя" : b == MouseButton.Right ? "Правая" : b == MouseButton.XButton1 ? "Назад" : "Вперёд";
            Border c; if (!mBtn.TryGetValue(n, out c)) return;
            c.Background = down ? DownBrush : OkBrush; ((TextBlock)c.Child).Foreground = down ? Brushes.Black : Brushes.White;
        }

        void UpdMouse()
        {
            if (mClicks == null) return;
            mClicks.Text = "Нажатий: " + clickCount + " · двойных кликов: " + dblCount;
            mWheel.Text = "Колесо: вверх " + wheelUp + ", вниз " + wheelDown;
            mHz.Text = "Частота событий движения (пик): " + (hzPeak > 0 ? Math.Round(hzPeak) + " Гц" : "—");
        }

        // ===== Наушники =====
        MemoryStream wav; System.Media.SoundPlayer player; TextBlock aState;

        FrameworkElement BuildAudio()
        {
            var sp = new StackPanel();
            sp.Children.Add(Muted("Наденьте наушники и сделайте звук умеренным. Левый и правый каналы проверяют, не перепутаны ли они и не пропадает ли один, свип от низких до высоких частот показывает, где звук выпадает или хрипит."));
            var wp = new WrapPanel();
            AddAudioBtn(wp, "Левый канал", () => Tone(1, 0, 440, 440, 2.5));
            AddAudioBtn(wp, "Правый канал", () => Tone(0, 1, 440, 440, 2.5));
            AddAudioBtn(wp, "Оба канала", () => Tone(1, 1, 440, 440, 2.5));
            AddAudioBtn(wp, "Бас 40–120 Гц", () => Tone(1, 1, 40, 120, 6));
            AddAudioBtn(wp, "Свип 20 Гц – 20 кГц", () => Tone(1, 1, 20, 20000, 12));
            AddAudioBtn(wp, "Слева направо", () => Pan(6));
            sp.Children.Add(wp);
            var stop = new Button { Content = "Стоп", Style = (Style)R["SmallBtn"], HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0) };
            stop.Click += (s, e) => { StopSound(); aState.Text = ""; };
            sp.Children.Add(stop);
            aState = new TextBlock { Margin = new Thickness(0, 10, 0, 0), Foreground = (Brush)R["Muted"], TextWrapping = TextWrapping.Wrap };
            sp.Children.Add(aState);
            return sp;
        }

        void AddAudioBtn(Panel host, string text, Action a)
        {
            var b = new Button { Content = text, Style = (Style)R["SmallBtn"], Margin = new Thickness(0, 0, 8, 8) };
            b.Click += (s, e) => { try { a(); aState.Text = "Играет: " + text; } catch (Exception ex) { aState.Text = "Не получилось воспроизвести: " + ex.Message; } };
            host.Children.Add(b);
        }

        void StopSound()
        {
            try { if (player != null) player.Stop(); } catch { }
            player = null; if (wav != null) { wav.Dispose(); wav = null; }
        }

        // тон (или свип от f0 до f1 по логарифму) с громкостью по каналам
        void Tone(double l, double r, double f0, double f1, double secs)
        {
            Play(secs, (t, n) => { double f = f0 == f1 ? f0 : f0 * Math.Pow(f1 / f0, t / secs); return new[] { l, r }; }, f0, f1);
        }
        void Pan(double secs)
        {
            Play(secs, (t, n) => { double p = t / secs; return new[] { 1 - p, p }; }, 440, 440);
        }

        void Play(double secs, Func<double, int, double[]> gain, double f0, double f1)
        {
            StopSound();
            const int rate = 44100; int n = (int)(secs * rate);
            var ms = new MemoryStream(); var bw = new BinaryWriter(ms);
            bw.Write(new[] { 'R', 'I', 'F', 'F' }); bw.Write(36 + n * 4); bw.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            bw.Write(16); bw.Write((short)1); bw.Write((short)2); bw.Write(rate); bw.Write(rate * 4); bw.Write((short)4); bw.Write((short)16);
            bw.Write(new[] { 'd', 'a', 't', 'a' }); bw.Write(n * 4);
            double phase = 0, amp = 0.28 * short.MaxValue;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate;
                double f = f0 == f1 ? f0 : f0 * Math.Pow(f1 / f0, t / secs);
                phase += 2 * Math.PI * f / rate;
                double fade = Math.Min(1, Math.Min(t / 0.05, (secs - t) / 0.05));
                var g = gain(t, i); double s = Math.Sin(phase) * amp * fade;
                bw.Write((short)(s * g[0])); bw.Write((short)(s * g[1]));
            }
            bw.Flush(); ms.Position = 0; wav = ms;
            player = new System.Media.SoundPlayer(ms); player.Play();
        }
    }
}
