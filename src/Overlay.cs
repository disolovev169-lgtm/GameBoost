// GameBoost — оверлей поверх игры: FPS и датчики. Отдельное прозрачное окно, сквозь которое проходят клики.
// В игру ничего не внедряется (безопасно для античитов).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace GameBoost
{
    class OverlaySettings
    {
        public string Show = "game";        // game — во время игры, always — всегда, off — выключен
        public int Corner = 0;              // 0 ↖, 1 ↗, 2 ↙, 3 ↘
        public int Size = 1;                // 0 маленький, 1 средний, 2 крупный
        public int Opacity = 70;            // фон, %
        public bool Vertical = false;
        public HashSet<string> On = new HashSet<string> { "fps", "low", "cpu", "cput", "gpu", "gput", "ram" };

        public static readonly string[][] Metrics =
        {
            new[] { "fps", "FPS", "Кадры в секунду" },
            new[] { "low", "1% LOW", "Самые медленные кадры — показывает фризы" },
            new[] { "ft", "КАДР", "Время кадра, мс" },
            new[] { "cpu", "CPU", "Загрузка процессора" },
            new[] { "cpuf", "CPU МГц", "Частота процессора" },
            new[] { "cput", "CPU °C", "Температура процессора (MSI)" },
            new[] { "gpu", "GPU", "Загрузка видеокарты" },
            new[] { "gpuf", "GPU МГц", "Частота видеокарты" },
            new[] { "gput", "GPU °C", "Температура видеокарты" },
            new[] { "gpuw", "GPU Вт", "Мощность видеокарты" },
            new[] { "vram", "VRAM", "Видеопамять" },
            new[] { "ram", "RAM", "Оперативная память" },
            new[] { "fan", "ВЕНТ.", "Обороты вентиляторов (MSI)" },
            new[] { "time", "ВРЕМЯ", "Часы" },
        };

        static string FileP { get { return Path.Combine(Store.Dir, "overlay.cfg"); } }

        public static OverlaySettings Load()
        {
            var s = new OverlaySettings();
            try
            {
                if (!File.Exists(FileP)) return s;
                foreach (var l in File.ReadAllLines(FileP, Encoding.UTF8))
                {
                    var kv = l.Split(new[] { '=' }, 2); if (kv.Length < 2) continue;
                    int n; int.TryParse(kv[1], out n);
                    switch (kv[0])
                    {
                        case "show": s.Show = kv[1]; break;
                        case "corner": s.Corner = n; break;
                        case "size": s.Size = n; break;
                        case "opacity": s.Opacity = n; break;
                        case "vertical": s.Vertical = kv[1] == "1"; break;
                        case "on": s.On = new HashSet<string>(kv[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)); break;
                    }
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            Directory.CreateDirectory(Store.Dir);
            File.WriteAllLines(FileP, new[] { "show=" + Show, "corner=" + Corner, "size=" + Size, "opacity=" + Opacity, "vertical=" + (Vertical ? "1" : "0"), "on=" + string.Join(",", On) }, Encoding.UTF8);
        }

        public bool NeedsAgent { get { return On.Contains("fps") || On.Contains("low") || On.Contains("ft") || On.Contains("cput") || On.Contains("fan"); } }
    }

    /// Значение показателя: текст + цвет.
    class MVal { public string Text; public Color Color; public MVal(string t, Color c) { Text = t; Color = c; } }

    static class OverlayView
    {
        public static readonly Color White = Color.FromRgb(0xF2, 0xF4, 0xF8), Green = Color.FromRgb(0x4B, 0xEA, 0x85),
            Yellow = Color.FromRgb(0xFF, 0xC4, 0x57), Red = Color.FromRgb(0xFF, 0x5D, 0x62), Dim = Color.FromRgb(0x9A, 0xA1, 0xB2);

        public static Color Temp(int t) { return t >= 90 ? Red : t >= 80 ? Yellow : White; }
        public static Color Fps(int f) { return f >= 60 ? Green : f >= 30 ? Yellow : Red; }

        /// Нарисовать панель оверлея по настройкам и значениям.
        public static FrameworkElement Build(OverlaySettings s, Dictionary<string, MVal> v)
        {
            double fs = new[] { 11.0, 13.5, 17.0 }[Math.Max(0, Math.Min(2, s.Size))];
            var font = new FontFamily("Segoe UI Variable Display, Segoe UI");
            var panel = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb((byte)(255 * s.Opacity / 100.0), 0x0A, 0x0C, 0x10)),
                CornerRadius = new CornerRadius(fs * 0.6),
                Padding = new Thickness(fs * 0.8, fs * 0.45, fs * 0.8, fs * 0.45),
            };
            Panel host;
            if (s.Vertical)
            {
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                host = g;
            }
            else host = new StackPanel { Orientation = Orientation.Horizontal };
            panel.Child = host;

            int row = 0;
            var values = new Dictionary<string, TextBlock>();
            foreach (var m in OverlaySettings.Metrics)
            {
                if (!s.On.Contains(m[0])) continue;
                MVal val; if (!v.TryGetValue(m[0], out val)) val = new MVal("—", Dim);
                var label = new TextBlock { Text = m[1], FontFamily = font, FontSize = fs * 0.72, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Dim), VerticalAlignment = VerticalAlignment.Center };
                var value = new TextBlock { Text = val.Text, FontFamily = font, FontSize = m[0] == "fps" ? fs * 1.25 : fs, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(val.Color), VerticalAlignment = VerticalAlignment.Center };
                System.Windows.Documents.Typography.SetNumeralAlignment(value, FontNumeralAlignment.Tabular);
                values[m[0]] = value;
                foreach (var tb in new[] { label, value })
                    tb.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 3, ShadowDepth = 1, Opacity = 0.8, Color = Colors.Black };
                if (s.Vertical)
                {
                    var g = (Grid)host;
                    g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    label.Margin = new Thickness(0, 1, fs, 1); value.HorizontalAlignment = HorizontalAlignment.Right;
                    Grid.SetRow(label, row); Grid.SetRow(value, row); Grid.SetColumn(value, 1);
                    g.Children.Add(label); g.Children.Add(value);
                }
                else
                {
                    var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(row == 0 ? 0 : fs * 0.9, 0, 0, 0) };
                    label.Margin = new Thickness(0, 0, fs * 0.35, 0);
                    sp.Children.Add(label); sp.Children.Add(value);
                    host.Children.Add(sp);
                }
                row++;
            }
            if (row == 0) host.Children.Add(new TextBlock { Text = "Выберите показатели", FontFamily = font, FontSize = fs, Foreground = new SolidColorBrush(Dim) });
            panel.Tag = new Built { Key = KeyOf(s), Values = values };
            return panel;
        }

        /// Что нарисовано в панели: настройки (чтобы понять, можно ли просто обновить цифры) и поля значений.
        class Built { public string Key; public Dictionary<string, TextBlock> Values; }

        static string KeyOf(OverlaySettings s)
        {
            return s.Size + "|" + s.Opacity + "|" + s.Vertical + "|" + string.Join(",", OverlaySettings.Metrics.Select(m => m[0]).Where(s.On.Contains));
        }

        /// Обновить цифры в уже нарисованной панели. false — настройки поменялись, панель надо собрать заново.
        public static bool Update(object view, OverlaySettings s, Dictionary<string, MVal> v)
        {
            var fe = view as FrameworkElement; var b = fe == null ? null : fe.Tag as Built;
            if (b == null || b.Key != KeyOf(s)) return false;
            foreach (var kv in b.Values)
            {
                MVal val; if (!v.TryGetValue(kv.Key, out val)) val = new MVal("—", Dim);
                if (kv.Value.Text != val.Text) kv.Value.Text = val.Text;
                var br = kv.Value.Foreground as SolidColorBrush;
                if (br == null || br.Color != val.Color) kv.Value.Foreground = new SolidColorBrush(val.Color);
            }
            return true;
        }

        /// Примерные значения для предпросмотра.
        public static Dictionary<string, MVal> Sample()
        {
            return new Dictionary<string, MVal>
            {
                { "fps", new MVal("144", Green) }, { "low", new MVal("97", Green) }, { "ft", new MVal("6.9", White) },
                { "cpu", new MVal("54%", White) }, { "cpuf", new MVal("4020", White) }, { "cput", new MVal("78°", White) },
                { "gpu", new MVal("97%", White) }, { "gpuf", new MVal("1785", White) }, { "gput", new MVal("71°", White) },
                { "gpuw", new MVal("40", White) }, { "vram", new MVal("3.6/4", White) }, { "ram", new MVal("9.8", White) },
                { "fan", new MVal("72%", White) }, { "time", new MVal(DateTime.Now.ToString("HH:mm"), White) },
            };
        }
    }

    /// Окно оверлея и сбор данных. Живёт в UI-потоке GameBoost (и в тихом режиме запуска по ярлыку).
    static class Overlay
    {
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        const int GWL_EXSTYLE = -20, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x8000000;
        static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        public static OverlaySettings S = OverlaySettings.Load();
        static Window win;
        static DispatcherTimer timer;
        static bool gameRunning, hotkeyHidden, forceShow, busy;
        static DateTime forceUntil;
        static int gamePidHint;
        static Dictionary<string, MVal> values = new Dictionary<string, MVal>();
        static DateTime lastSlow = DateTime.MinValue;
        static string sensors;
        static int cpuMhz = -1;
        public static event Action Changed;

        public static void Init()
        {
            if (win != null) return;
            win = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, Topmost = true,
                ShowInTaskbar = false, ShowActivated = false, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
                Focusable = false, Title = "GameBoost Overlay", Left = -10000, Top = -10000
            };
            win.SourceInitialized += (s, e) =>
            {
                var h = new WindowInteropHelper(win).Handle;
                SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_LAYERED | WS_EX_NOACTIVATE);
                // Ctrl+Shift+F — показать/скрыть
                RegisterHotKey(h, 0x4742, 0x0002 | 0x0004 | 0x4000, 0x46);
                HwndSource.FromHwnd(h).AddHook((IntPtr hw, int msg, IntPtr wp, IntPtr lp, ref bool handled) =>
                {
                    if (msg == 0x0312 && wp.ToInt32() == 0x4742) { hotkeyHidden = !hotkeyHidden; if (forceShow) { forceShow = false; hotkeyHidden = false; } Tick(); handled = true; }
                    return IntPtr.Zero;
                });
            };
            win.SizeChanged += (s, e) => Place();
            win.Show(); win.Hide();
            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            timer.Tick += (s, e) => Tick();
            timer.Start();
        }

        public static void GameStarted(int pid) { gameRunning = true; gamePidHint = pid; hotkeyHidden = false; Tick(); }
        public static void GameEnded() { gameRunning = false; gamePidHint = 0; Tick(); }

        /// Показать на несколько секунд для проверки (кнопка в настройках).
        public static void Preview(int seconds) { forceShow = true; forceUntil = DateTime.Now.AddSeconds(seconds); hotkeyHidden = false; Tick(); }

        public static void Apply() { S.Save(); var h = Changed; if (h != null) h(); Tick(); }

        static bool ShouldShow
        {
            get
            {
                if (forceShow && DateTime.Now < forceUntil) return true;
                forceShow = false;
                if (hotkeyHidden || S.Show == "off") return false;
                return S.Show == "always" || gameRunning || FullscreenGame();
            }
        }

        // ---- распознавание игры, запущенной не через GameBoost (Steam, ярлык игры и т.п.) ----
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder sb, int n);
        static readonly HashSet<string> NotGames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer", "GameBoost", "opera", "chrome", "msedge", "firefox", "browser", "yandex", "vlc", "mpc-hc64", "mpc-be64", "PotPlayerMini64",
            "Telegram", "Discord", "steamwebhelper", "ApplicationFrameHost", "TextInputHost", "ShellExperienceHost", "SearchHost", "LockApp"
        };
        static IntPtr lastFg; static bool lastFgGame; static int fgGamePid;

        /// Окно на переднем плане занимает весь экран и это не рабочий стол/браузер/плеер — считаем, что идёт игра.
        static bool FullscreenGame()
        {
            var h = GetForegroundWindow();
            if (h == IntPtr.Zero) return false;
            RECT r; if (!GetWindowRect(h, out r)) return false;
            var scr = System.Windows.Forms.Screen.FromHandle(h).Bounds;
            bool full = r.L <= scr.Left && r.T <= scr.Top && r.R >= scr.Right && r.B >= scr.Bottom;
            if (!full) return false;
            if (h == lastFg) return lastFgGame;
            lastFg = h; lastFgGame = false; fgGamePid = 0;
            var cls = new System.Text.StringBuilder(64); GetClassName(h, cls, 64);
            if (cls.ToString() == "Progman" || cls.ToString() == "WorkerW") return false;
            int pid = SysInfo.ForegroundPid();
            var name = ProcName(pid);
            if (name == null || NotGames.Contains(name)) return false;
            fgGamePid = pid; lastFgGame = true;
            return true;
        }

        static void Place()
        {
            if (win == null) return;
            var wa = SystemParameters.WorkArea;
            double m = 12;
            double w = win.ActualWidth, h = win.ActualHeight;
            var area = new Rect(0, 0, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);   // игры обычно на весь экран
            win.Left = S.Corner == 1 || S.Corner == 3 ? area.Right - w - m : area.Left + m;
            win.Top = S.Corner >= 2 ? area.Bottom - h - m - (wa.Bottom < area.Bottom && !gameRunning && !lastFgGame ? area.Bottom - wa.Bottom : 0) : area.Top + m;
        }

        static void Tick()
        {
            if (win == null) return;
            bool show = ShouldShow;
            if (!show) { if (win.IsVisible) win.Hide(); return; }
            if (busy) return;
            busy = true;
            var s = S;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Dictionary<string, MVal> v;
                try { v = Collect(s); } catch { v = new Dictionary<string, MVal>(); }
                win.Dispatcher.BeginInvoke(new Action(() =>
                {
                    busy = false;
                    values = v;
                    // обычно меняются только цифры — панель не пересобираем (меньше работы в каждом кадре игры)
                    if (!OverlayView.Update(win.Content, S, values)) win.Content = OverlayView.Build(S, values);
                    if (!win.IsVisible) win.Show();
                    var h = new WindowInteropHelper(win).Handle;
                    SetWindowPos(h, HWND_TOPMOST, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);   // NOSIZE|NOMOVE|NOACTIVATE — держим поверх игры
                    Place();
                }));
            });
        }

        static DateTime lastReconnect = DateTime.MinValue;
        static readonly int SelfPid = System.Diagnostics.Process.GetCurrentProcess().Id;

        static string ProcName(int pid)
        {
            try { using (var p = System.Diagnostics.Process.GetProcessById(pid)) return p.ProcessName; } catch { return null; }
        }

        /// Кадры может рисовать не процесс окна, а «родственный» процесс с тем же именем (браузеры, некоторые игры и лаунчеры).
        static string SiblingFps(int pid)
        {
            string name = ProcName(pid);
            if (name == null) return null;
            var top = Agent.Send("FPSTOP") ?? "";
            foreach (var item in top.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int p2; if (!int.TryParse(item.Split(':')[0], out p2) || p2 == pid) continue;
                if (!string.Equals(ProcName(p2), name, StringComparison.OrdinalIgnoreCase)) continue;
                var r = Agent.Send("FPS|" + p2);
                if (!string.IsNullOrEmpty(r)) return r;
            }
            return null;
        }

        static Dictionary<string, MVal> Collect(OverlaySettings s)
        {
            var v = new Dictionary<string, MVal>();
            var W = OverlayView.White;
            bool slow = (DateTime.Now - lastSlow).TotalMilliseconds >= 1000;
            // связь со службой могла оборваться (перезапуск/обновление) — тихо переподключаемся, без запросов Windows
            if (s.NeedsAgent && !Agent.Connected && (DateTime.Now - lastReconnect).TotalSeconds >= 5)
            {
                lastReconnect = DateTime.Now;
                Agent.TryQuiet();
            }

            // FPS — у окна на переднем плане (обычно это игра)
            if (s.On.Contains("fps") || s.On.Contains("low") || s.On.Contains("ft"))
            {
                string r = null;
                if (Agent.Connected)
                {
                    int self = SelfPid;
                    int pid = SysInfo.ForegroundPid();
                    if (pid == self && gamePidHint > 0) pid = gamePidHint;
                    r = Agent.Send("FPS|" + pid);
                    if (string.IsNullOrEmpty(r) && gamePidHint > 0 && gamePidHint != pid) r = Agent.Send("FPS|" + gamePidHint);
                    if (string.IsNullOrEmpty(r)) r = SiblingFps(pid);
                }
                var a = (r ?? "").Split(';');
                int fps; double low, ft;
                if (a.Length >= 3 && int.TryParse(a[0], out fps) &&
                    double.TryParse(a[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out low) &&
                    double.TryParse(a[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ft))
                {
                    v["fps"] = new MVal(fps.ToString(), OverlayView.Fps(fps));
                    v["low"] = new MVal(((int)low).ToString(), OverlayView.Fps((int)low));
                    v["ft"] = new MVal(ft.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), W);
                }
            }
            if (s.On.Contains("cpu")) { int c = SysInfo.CpuLoad(); if (c >= 0) v["cpu"] = new MVal(c + "%", c >= 95 ? OverlayView.Yellow : W); }
            if (s.On.Contains("cpuf") && slow) cpuMhz = SysInfo.CpuMhz();
            if (s.On.Contains("cpuf") && cpuMhz > 0) v["cpuf"] = new MVal(cpuMhz.ToString(), W);
            if (s.On.Contains("ram")) { double u, t; SysInfo.Ram(out u, out t); if (u >= 0) v["ram"] = new MVal(u.ToString("0.0"), u / t > 0.9 ? OverlayView.Yellow : W); }
            if (s.On.Contains("gpu") || s.On.Contains("gpuf") || s.On.Contains("gput") || s.On.Contains("vram") || s.On.Contains("gpuw"))
            {
                var g = Nvml.Read();
                if (g.Load >= 0) v["gpu"] = new MVal(g.Load + "%", W);
                if (g.Mhz > 0) v["gpuf"] = new MVal(g.Mhz.ToString(), W);
                if (g.Temp > 0) v["gput"] = new MVal(g.Temp + "°", OverlayView.Temp(g.Temp));
                if (g.Watts >= 0) v["gpuw"] = new MVal(g.Watts.ToString(), W);
                if (g.VramTotal > 0) v["vram"] = new MVal(g.VramUsed.ToString("0.0") + "/" + Math.Round(g.VramTotal), g.VramUsed / g.VramTotal > 0.92 ? OverlayView.Yellow : W);
            }
            if ((s.On.Contains("cput") || s.On.Contains("fan")) && Agent.Connected)
            {
                if (slow) sensors = Agent.Send("SENSORS");
                var a = (sensors ?? "").Split(';'); int ct, cf;
                if (a.Length > 0 && int.TryParse(a[0], out ct)) v["cput"] = new MVal(ct + "°", OverlayView.Temp(ct));
                if (a.Length > 1 && int.TryParse(a[1], out cf)) v["fan"] = new MVal(cf + "%" + (a.Length > 4 && a[4] == "max" ? " ↑" : ""), W);
            }
            if (s.On.Contains("time")) v["time"] = new MVal(DateTime.Now.ToString("HH:mm"), W);
            if (slow) lastSlow = DateTime.Now;
            return v;
        }
    }
}
