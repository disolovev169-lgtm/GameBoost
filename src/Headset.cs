// Gula Fast — значки заряда мышки и наушников на панели задач (вкладка «Кастомизация»).
// Индикатор — отдельный маленький процесс «GulaFast.exe --headset» со значками в области уведомлений (у часов):
// отдельный значок для наушников и для мышки. Запускается вместе с Windows (HKCU\...\Run), работает и при закрытом окне Gula Fast.
// Откуда берётся заряд — см. Battery.cs. Права администратора не нужны.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using WF = System.Windows.Forms;

namespace GameBoost
{
    static class Headset
    {
        // ---------- настройки: что показывать ----------
        static string CfgFile { get { return Path.Combine(Store.Dir, "battery.cfg"); } }
        static string StateFile { get { return Path.Combine(Store.Dir, "battery.state"); } }

        static Dictionary<string, string> Cfg()
        {
            var d = new Dictionary<string, string>();
            try { foreach (var l in File.ReadAllLines(CfgFile, Encoding.UTF8)) { var p = l.Split('='); if (p.Length == 2) d[p[0].Trim()] = p[1].Trim(); } } catch { }
            return d;
        }

        /// Показывать ли значок этого вида (по умолчанию — да, если индикатор включён).
        public static bool Shows(DevKind k)
        {
            string v; return !Cfg().TryGetValue(k == DevKind.Mouse ? "mouse" : "headset", out v) || v != "0";
        }

        /// Включить/выключить значок одного вида. Индикатор запускается, если включён хоть один, и выключается, если ни одного.
        public static void SetShows(DevKind k, bool on)
        {
            var d = Cfg();
            bool wasOn = Enabled;
            if (!wasOn) { d["mouse"] = "0"; d["headset"] = "0"; }   // включили впервые — только то, что выбрали
            d[k == DevKind.Mouse ? "mouse" : "headset"] = on ? "1" : "0";
            Directory.CreateDirectory(Store.Dir);
            File.WriteAllLines(CfgFile, d.Select(x => x.Key + "=" + x.Value).ToArray(), Encoding.UTF8);
            bool any = d.Values.Any(v => v == "1");
            if (any && !Enabled) Enabled = true;
            else if (!any && Enabled) Enabled = false;
            else Poke();
        }

        public static bool ShowsNow(DevKind k) { return Enabled && Shows(k); }

        // ---------- включение: автозапуск вместе с Windows + сам процесс-индикатор ----------
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string RunName = "GulaFast Headset";   // со словом «Gula Fast» — «Анализ» не предлагает её отключить
        const string MutexName = "GulaFast_headset", QuitName = "GulaFast_headset_quit", PokeName = "GulaFast_headset_refresh";

        public static bool Enabled
        {
            get
            {
                try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(RunName) != null; }
                catch { return false; }
            }
            set
            {
                if (value)
                {
                    using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) k.SetValue(RunName, "\"" + Shortcut.ExePath + "\" --headset");
                    if (!Running) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Shortcut.ExePath, "--headset") { UseShellExecute = false });
                }
                else
                {
                    RemoveAutostart();
                    Stop();
                }
            }
        }

        public static void RemoveAutostart()
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true)) if (k != null) k.DeleteValue(RunName, false); } catch { }
        }

        public static bool Running
        {
            get { Mutex m; if (Mutex.TryOpenExisting(MutexName, out m)) { m.Dispose(); return true; } return false; }
        }

        public static void Stop() { Signal(QuitName); }
        /// Попросить индикатор перечитать настройки и заряд прямо сейчас.
        public static void Poke() { Signal(PokeName); }
        static void Signal(string name)
        {
            EventWaitHandle e;
            if (EventWaitHandle.TryOpenExisting(name, out e)) { using (e) e.Set(); }
        }

        // ---------- последнее состояние: индикатор пишет, вкладка читает (чтобы не опрашивать приёмники дважды) ----------
        static void SaveState(List<DevBattery> list)
        {
            try
            {
                File.WriteAllLines(StateFile, new[] { DateTime.Now.Ticks.ToString() }.Concat(list.Select(b =>
                    string.Join("\t", b.Kind.ToString(), b.Percent.ToString(), b.Charging ? "1" : "0", b.Stale ? "1" : "0", b.Source, b.Name.Replace("\t", " ")))).ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        /// Свежее состояние от работающего индикатора; null — индикатор не работает или давно не обновлял.
        public static List<DevBattery> LoadState()
        {
            try
            {
                if (!Running || !File.Exists(StateFile)) return null;
                var lines = File.ReadAllLines(StateFile, Encoding.UTF8);
                if (lines.Length == 0 || (DateTime.Now - new DateTime(long.Parse(lines[0]))).TotalSeconds > 90) return null;
                return lines.Skip(1).Select(l => l.Split('\t')).Where(p => p.Length >= 6).Select(p => new DevBattery
                {
                    Kind = p[0] == "Mouse" ? DevKind.Mouse : DevKind.Headset, Percent = int.Parse(p[1]), Charging = p[2] == "1", Stale = p[3] == "1", Source = p[4], Name = p[5]
                }).ToList();
            }
            catch { return null; }
        }

        // ---------- процесс-индикатор ----------
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

        class Tray
        {
            public WF.NotifyIcon Icon; public IntPtr Handle; public int Shown = -2; public bool ShownChg, ShownStale;
        }

        public static int RunTray()
        {
            bool first;
            using (var mx = new Mutex(true, MutexName, out first))
            using (var quit = new EventWaitHandle(false, EventResetMode.AutoReset, QuitName))
            using (var poke = new EventWaitHandle(false, EventResetMode.AutoReset, PokeName))
            {
                if (!first) return 0;
                WF.Application.EnableVisualStyles();
                var ui = new WF.Control(); ui.CreateControl();   // чтобы вернуть результат опроса из фонового потока

                var menu = new WF.ContextMenuStrip();
                var trays = new Dictionary<DevKind, Tray>();
                var warned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                bool polling = false;

                Action<List<DevBattery>> show = list =>
                {
                    SaveState(list);
                    foreach (DevKind k in new[] { DevKind.Headset, DevKind.Mouse })
                    {
                        Tray t;
                        if (!trays.TryGetValue(k, out t)) { t = new Tray { Icon = new WF.NotifyIcon { ContextMenuStrip = menu } }; trays[k] = t; }
                        var mine = Shows(k) ? list.Where(x => x.Kind == k).ToList() : new List<DevBattery>();
                        if (mine.Count == 0) { t.Icon.Visible = false; t.Shown = -2; continue; }
                        var main = mine.OrderBy(x => x.Stale).ThenBy(x => x.Percent).First();   // на значке — самое разряженное из тех, что на связи
                        if (t.Shown != main.Percent || t.ShownChg != main.Charging || t.ShownStale != main.Stale)
                        {
                            var ico = Draw(main.Percent, k, main.Charging, main.Stale);
                            var old = t.Icon.Icon; t.Icon.Icon = ico;
                            if (old != null) old.Dispose();
                            if (t.Handle != IntPtr.Zero) DestroyIcon(t.Handle);
                            t.Handle = ico.Handle; t.Shown = main.Percent; t.ShownChg = main.Charging; t.ShownStale = main.Stale;
                        }
                        var tip = string.Join("\n", mine.Select(x => x.Name + ": " + x.Percent + "%" + (x.Charging ? " ⚡" : "") + (x.Stale ? " (спит)" : "")));
                        t.Icon.Text = tip.Length > 63 ? tip.Substring(0, 62) + "…" : tip;   // Windows обрезает подсказку значка до 63 символов
                        t.Icon.Visible = true;
                        PromoteIcons();

                        foreach (var h in mine.Where(x => !x.Stale))
                        {
                            string id = k + h.Name;
                            if (h.Percent <= 20 && !h.Charging && warned.Add(id))
                                t.Icon.ShowBalloonTip(5000, (k == DevKind.Mouse ? "Мышь" : "Наушники") + " садятся",
                                    h.Name + ": осталось " + h.Percent + "%. Пора поставить на зарядку.", WF.ToolTipIcon.Warning);
                            else if (h.Percent >= 30 || h.Charging) warned.Remove(id);
                        }
                    }
                };

                // опрос приёмников может занять секунду-две — в фоне, чтобы меню значка не подвисало
                Action update = () =>
                {
                    if (polling) return;
                    polling = true;
                    new Thread(() =>
                    {
                        List<DevBattery> list;
                        try { list = Batteries.ReadAll(); } catch { list = new List<DevBattery>(); }
                        try { ui.BeginInvoke(new Action(() => { polling = false; show(list); })); } catch { }
                    }) { IsBackground = true }.Start();
                };

                menu.Items.Add("Обновить", null, (s, e) => update());
                menu.Items.Add("Открыть Gula Fast", null, (s, e) =>
                {
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Shortcut.ExePath) { UseShellExecute = false }); } catch { }
                });
                menu.Items.Add(new WF.ToolStripSeparator());
                menu.Items.Add("Убрать с панели задач", null, (s, e) => { RemoveAutostart(); WF.Application.Exit(); });

                // заряд меняется медленно; раз в 30 с — чтобы и подключение устройств замечалось быстро
                var poll = new WF.Timer { Interval = 30 * 1000 };
                poll.Tick += (s, e) => update();
                var watch = new WF.Timer { Interval = 700 };
                watch.Tick += (s, e) =>
                {
                    if (quit.WaitOne(0)) WF.Application.Exit();
                    else if (poke.WaitOne(0)) update();   // переключили во вкладке «Кастомизация»
                };

                update();
                poll.Start(); watch.Start();
                WF.Application.Run();

                poll.Dispose(); watch.Dispose();
                foreach (var t in trays.Values) { t.Icon.Visible = false; t.Icon.Dispose(); if (t.Handle != IntPtr.Zero) DestroyIcon(t.Handle); }
                try { File.Delete(StateFile); } catch { }
            }
            return 0;
        }

        /// Windows 11 прячет новые значки под стрелку ^ — тогда заряда не видно. Пользователь сам включил индикатор,
        /// поэтому показываем наши значки на панели («Параметры» → «Другие значки панели задач» → Gula Fast — вкл.).
        /// Если пользователь потом сам спрятал значок (IsPromoted = 0), его выбор не трогаем.
        static void PromoteIcons()
        {
            try
            {
                using (var root = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings"))
                {
                    if (root == null) return;   // Windows 10 — там значки управляются иначе
                    foreach (var name in root.GetSubKeyNames())
                        using (var k = root.OpenSubKey(name, true))
                        {
                            if (k == null || k.GetValue("IsPromoted") != null) continue;
                            if (string.Equals(k.GetValue("ExecutablePath") as string, Shortcut.ExePath, StringComparison.OrdinalIgnoreCase))
                                k.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
                        }
                }
            }
            catch { }
        }

        /// Значок: нарисованная мышь (или наушники) и рядом вертикальная батарейка, заполненная по заряду.
        /// Цвет заполнения: зелёный > 50%, жёлтый > 20%, красный ≤ 20%, синий — заряжается, серый — мышь уснула. Процент — в подсказке.
        static Icon Draw(int pct, DevKind kind, bool charging, bool stale)
        {
            int s = previewSize > 0 ? previewSize : WF.SystemInformation.SmallIconSize.Width;   // 16 при 100%, 20–24 при большем масштабе
            using (var bmp = new Bitmap(s, s))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                g.ScaleTransform(s / 32f, s / 32f);   // рисуем в сетке 32×32
                // на светлой панели задач — тёмный рисунок, на тёмной — светлый
                bool light = false; try { light = Taskbar.Style == "light"; } catch { }
                Color ink = light ? Color.FromArgb(30, 30, 34) : Color.FromArgb(240, 242, 246);
                using (var pen = new Pen(ink, 2.6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                using (var fill = new SolidBrush(ink))
                {
                    if (kind == DevKind.Mouse)
                    {
                        using (var body = RoundRect(2.3f, 2.5f, 15.4f, 27f, 7.6f)) g.DrawPath(pen, body);
                        g.DrawLine(pen, 2.6f, 12.5f, 17.4f, 12.5f);          // граница кнопок
                        g.DrawLine(pen, 10f, 3f, 10f, 12.5f);                 // между кнопками
                        using (var wheel = RoundRect(8.6f, 6f, 2.8f, 4.6f, 1.4f)) g.FillPath(fill, wheel);
                    }
                    else
                    {
                        g.DrawArc(pen, 2.4f, 4f, 15.2f, 22f, 180, 180);        // дужка
                        using (var l = RoundRect(1.2f, 16.5f, 5.6f, 11.5f, 2.2f)) g.FillPath(fill, l);
                        using (var r = RoundRect(13.2f, 16.5f, 5.6f, 11.5f, 2.2f)) g.FillPath(fill, r);
                    }
                    // батарейка
                    Color lvl = stale ? Color.FromArgb(150, 156, 168) : charging ? Color.FromArgb(77, 166, 255)
                        : pct > 50 ? Color.FromArgb(61, 220, 132) : pct > 20 ? Color.FromArgb(255, 196, 61) : Color.FromArgb(240, 72, 72);
                    using (var cap = RoundRect(23.4f, 2.2f, 5.2f, 3.2f, 1f)) g.FillPath(fill, cap);
                    using (var shell = RoundRect(21.4f, 5.2f, 9.2f, 24.6f, 2.4f)) g.DrawPath(new Pen(ink, 2.2f), shell);
                    float inner = 20.6f, h = Math.Max(2.2f, inner * Math.Max(0, Math.Min(100, pct)) / 100f);
                    using (var lv = RoundRect(23.6f, 7.4f + inner - h, 4.8f, h, 1.2f)) using (var b = new SolidBrush(lvl)) g.FillPath(b, lv);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
        {
            var p = new GraphicsPath(); float d = Math.Min(r * 2, Math.Min(w, h));
            p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }

        /// Для проверки: нарисовать значки во всех вариантах крупно (PNG), чтобы посмотреть глазами.
        public static void Preview(string png)
        {
            int[] sizes = { 16, 20, 24 }; int[] pcts = { 90, 45, 12 };
            using (var sheet = new Bitmap(620, 260))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(28, 30, 36)); g.InterpolationMode = InterpolationMode.NearestNeighbor;
                int x = 10;
                foreach (DevKind k in new[] { DevKind.Mouse, DevKind.Headset })
                    foreach (var p in pcts)
                    {
                        int y = 10;
                        foreach (var sz in sizes)
                            using (var ico = DrawAt(sz, p, k, false, false)) { g.DrawImage(ico, x, y, sz * 3, sz * 3); y += sz * 3 + 8; }
                        x += 100;
                    }
                sheet.Save(png, System.Drawing.Imaging.ImageFormat.Png);
            }
        }
        static Bitmap DrawAt(int size, int pct, DevKind kind, bool ch, bool st)
        {
            var saved = previewSize; previewSize = size;
            try { using (var i = Draw(pct, kind, ch, st)) return i.ToBitmap(); } finally { previewSize = saved; }
        }
        static int previewSize;

        /// Проверка: что видит Gula Fast. Результат в headset.log.
        public static int Test()
        {
            var sb = new StringBuilder();
            int rc = 0;
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var list = Batteries.ReadAll(s => sb.AppendLine(s));
                sb.AppendLine("Итого за " + sw.ElapsedMilliseconds + " мс, устройств: " + list.Count);
                foreach (var h in list) sb.AppendLine("  " + h + "  [" + h.Source + "]");
                sw.Restart(); Batteries.ReadAll();
                sb.AppendLine("Повторный опрос: " + sw.ElapsedMilliseconds + " мс");
                foreach (var p in new[] { 100, 75, 35, 8 })
                    foreach (DevKind k in new[] { DevKind.Headset, DevKind.Mouse })
                        using (var i = Draw(p, k, false, false)) { if (i.Width < 16) rc = 1; }
                sb.AppendLine("Значки рисуются. Автозапуск: " + Enabled + ", индикатор запущен: " + Running);
            }
            catch (Exception ex) { sb.AppendLine("ОШИБКА " + ex); rc = 1; }
            File.WriteAllText(Path.Combine(Store.Dir, "headset.log"), sb.ToString(), Encoding.UTF8);
            return rc;
        }
    }
}
