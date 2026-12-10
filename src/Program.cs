// Gula Fast — точка входа: окно, тихий запуск по ярлыку, самопроверка, снимок интерфейса.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: System.Reflection.AssemblyTitle("Gula Fast")]
[assembly: System.Reflection.AssemblyProduct("Gula Fast")]
[assembly: System.Reflection.AssemblyCompany("Gula Fast")]
[assembly: System.Reflection.AssemblyDescription("Gula Fast — запуск игр с оптимизацией ПК")]
[assembly: System.Reflection.AssemblyCopyright("© 2026 Gula Fast")]
[assembly: System.Reflection.AssemblyVersion("3.2.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("3.2.0.0")]

namespace GameBoost
{
    /// Замер времени запуска (только если задана переменная GAMEBOOST_TIMING=путь к файлу).
    static class Prof
    {
        static readonly System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
        static readonly string file = Environment.GetEnvironmentVariable("GAMEBOOST_TIMING");
        static long last;
        public static void Mark(string what)
        {
            if (file == null) return;
            long now = (long)(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMilliseconds;
            try { File.AppendAllText(file, string.Format("{0,6} ms  +{1,5}  {2}\r\n", now, now - last, what)); } catch { }
            last = now;
        }
    }

    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Legacy.CopyData();   // программа раньше называлась GameBoost — переносим игры и настройки (один раз)
            Directory.CreateDirectory(Store.Dir);

            int li = Array.IndexOf(args, "--launch");
            if (li >= 0 && li + 1 < args.Length) return Headless(args[li + 1]);
            if (args.Contains("--selftest")) return SelfTest();
            if (args.Contains("--tilestest"))
            {
                // проверка подмены плитки на несуществующей «игре» 999999999: поставить, проверить, вернуть
                var sb = new StringBuilder();
                try
                {
                    using (var bmp = new System.Drawing.Bitmap(60, 90))
                    {
                        sb.AppendLine("grid: " + TileArt.GridDir(false));
                        sb.AppendLine("apply: " + (TileArt.Apply("999999999", TileKind.Cover, bmp) ?? "OK"));
                        var f = TileArt.TargetFile("999999999", TileKind.Cover);
                        sb.AppendLine("файл есть: " + System.IO.File.Exists(f) + ", custom: " + TileArt.IsCustom("999999999", TileKind.Cover));
                        sb.AppendLine("revert: " + (TileArt.Revert("999999999", TileKind.Cover) ?? "OK"));
                        sb.AppendLine("файл удалён: " + !System.IO.File.Exists(f) + ", custom: " + TileArt.IsCustom("999999999", TileKind.Cover));
                    }
                }
                catch (Exception ex) { sb.AppendLine("ОШИБКА " + ex); }
                File.WriteAllText(Path.Combine(Store.Dir, "tilestest.log"), sb.ToString(), Encoding.UTF8); return 0;
            }
            if (args.Contains("--hwtest")) return HwTest();
            if (args.Contains("--fpstest")) return FpsTest();
            if (args.Contains("--canruntest")) return CanRunTest();
            int pti = Array.IndexOf(args, "--pctest");   // нагрузочный тест «Тест ПК» (отдельный процесс): --pctest <cpu|gpu|mem|disk> [параметры] <файл>
            if (pti >= 0 && pti + 2 < args.Length) return PcTest.Run(args.Skip(pti + 1).ToArray());   // «Пойдёт игра» по всем играм, результат в canrun.log
            int fbi = Array.IndexOf(args, "--fpsbench");   // проверка точности FPS: окно DirectX 11 с эталонными кадрами
            if (fbi >= 0 && fbi + 1 < args.Length) return FpsBench.Run(args[fbi + 1]);
            if (args.Contains("--fpsmath"))   // проверка расчёта FPS на искусственных кадрах, результат в fpsmath.log
            {
                int fails; var log = Etw.SelfCheck(out fails);
                File.WriteAllText(Path.Combine(Store.Dir, "fpsmath.log"), log, Encoding.UTF8);
                return fails;
            }
            if (args.Contains("--modtest")) return ModTest();
            if (args.Contains("--gamestest")) return GamesTest();
            if (args.Contains("--analyzetest")) return AnalyzeTest();
            if (args.Contains("--headset")) return Headset.RunTray();       // значок заряда наушников у часов
            if (args.Contains("--headsettest")) return Headset.Test();
            if (args.Contains("--soundtest")) return Sounds.Test();
            int sei = Array.IndexOf(args, "--soundexport"); if (sei >= 0 && sei + 1 < args.Length) return Sounds.Export(args[sei + 1]);
            int ipi = Array.IndexOf(args, "--iconpreview"); if (ipi >= 0 && ipi + 1 < args.Length) { Headset.Preview(args[ipi + 1]); return 0; }
            if (args.Contains("--screentest")) { var ts = new TestScreen("Проверка окна", "подзаголовок", true); ts.Graph.Add(new TestScreen.Series { Name = "GPU °C", Col = TestScreen.Hex("#FF5D62"), Max = 100, Unit = "°" }); ts.Line("Температура", "63 °C"); for (int i = 0; i < 60; i++) ts.Sample("GPU °C", 40 + i / 2.0); var tm = new System.Windows.Forms.Timer { Interval = 3500 }; tm.Tick += (s, e) => ts.Close(); ts.Shown += (s, e) => tm.Start(); System.Windows.Forms.Application.Run(ts); System.IO.File.WriteAllText(System.IO.Path.Combine(Store.Dir, "screentest.log"), "form " + ts.Bounds + " canvas " + ts.Canvas.Bounds + " controls " + string.Join(";", ts.Controls.Cast<System.Windows.Forms.Control>().Select(c => c.GetType().Name + c.Bounds + c.Visible))); return 0; }
            if (args.Contains("--hidprobe")) return HidProbe();
            int tbi = Array.IndexOf(args, "--taskbar");   // для проверки: --taskbar <команда> [значение]
            if (tbi >= 0 && tbi + 1 < args.Length) return TaskbarCmd(args[tbi + 1], tbi + 2 < args.Length ? args[tbi + 2] : "");
            // настройки и список игр удаляются только по явному желанию (окно с вопросом или --purge)
            if (args.Contains("--uninstall")) return Uninstall(args.Contains("--silent"), !args.Contains("--purge"));
            // службу GulaFast.exe больше не устанавливает и не запускает сам — этим занимается отдельный GulaFastHelper.exe

            // ссылка «Mod Manager Download» с сайта Nexus: ставим в очередь; открытый Gula Fast подхватит её сам
            int ni = Array.IndexOf(args, "--nxm");
            if (ni >= 0 && ni + 1 < args.Length)
            {
                Mods.Enqueue(args[ni + 1]);
                Mutex existing;
                if (Mutex.TryOpenExisting("GulaFast_single", out existing)) { existing.Dispose(); return 0; }
                args = new[] { "--mods" };   // Gula Fast не открыт — открываем на вкладке «Моды»
            }
            int ci = Array.IndexOf(args, "--coolerboost");
            if (ci >= 0 && ci + 1 < args.Length) return Cooler.Elevated(args[ci + 1]);

            Prof.Mark("main");
            int thi = Array.IndexOf(args, "--theme");   // для снимков: --theme <green|redblack|yellowwhite|yellowblack|bluepurple>
            if (thi >= 0 && thi + 1 < args.Length) AppSettings.Set("theme", args[thi + 1]);
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            app.Resources = (ResourceDictionary)XamlReader.Parse(Theme.Styles);
            // непредвиденная ошибка в интерфейсе не должна закрывать программу: пишем в журнал и продолжаем
            app.DispatcherUnhandledException += (s, e) =>
            {
                try { File.AppendAllText(Path.Combine(Store.Dir, "crash.log"), DateTime.Now + "  " + e.Exception + Environment.NewLine + Environment.NewLine, Encoding.UTF8); } catch { }
                e.Handled = true;
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                try { File.AppendAllText(Path.Combine(Store.Dir, "crash.log"), DateTime.Now + "  (фоновый поток) " + e.ExceptionObject + Environment.NewLine + Environment.NewLine, Encoding.UTF8); } catch { }
            };

            Prof.Mark("theme");
            // --screenshot <png> [--select <имя>] [--running] [--toast]  — снимок окна для проверки
            int si = Array.IndexOf(args, "--screenshot");
            if (si >= 0 && si + 1 < args.Length) return Screenshot(app, args, args[si + 1]);

            // перезапуск после смены темы: дождаться, пока прежнее окно закроется
            int wpi = Array.IndexOf(args, "--wait-pid"); int wpid;
            if (wpi >= 0 && wpi + 1 < args.Length && int.TryParse(args[wpi + 1], out wpid))
                try { using (var old = System.Diagnostics.Process.GetProcessById(wpid)) old.WaitForExit(8000); } catch { }

            bool first;
            using (var mx = new Mutex(true, "GulaFast_single", out first))
            {
                if (!first) { MessageBox.Show("Gula Fast уже открыт.", "Gula Fast"); return 0; }
                Sounds.Hook();
                var mw = new MainWindow();
                if (args.Contains("--settings")) mw.W.Loaded += (s, e) => mw.OpenSettings();
                if (args.Contains("--overlaydemo")) mw.W.Loaded += (s, e) => { mw.OpenOverlay(); Overlay.Preview(25); };
                if (args.Contains("--mods")) mw.W.Loaded += (s, e) => mw.OpenMods();
                return app.Run(mw.W);
            }
        }

        static int Screenshot(Application app, string[] args, string png)
        {
            var mw = new MainWindow();
            int sel = Array.IndexOf(args, "--select");
            mw.W.Left = 40; mw.W.Top = 40; mw.W.WindowStartupLocation = WindowStartupLocation.Manual;
            if (args.Contains("--tall")) mw.W.Height = 1120;
            mw.W.Loaded += (s, e) =>
            {
                if (sel >= 0 && sel + 1 < args.Length) mw.SelectByName(args[sel + 1]);
                if (args.Contains("--perf")) mw.OpenPerf(args.Contains("--bottom"));
                if (args.Contains("--overlay")) mw.OpenOverlay(args.Contains("--bottom"));
                if (args.Contains("--modspage")) mw.OpenMods();
                if (args.Contains("--analyze")) mw.OpenAnalyze();
                if (args.Contains("--tiles")) mw.OpenTiles();
                if (args.Contains("--testpage")) mw.OpenTest(args.Contains("--bottom"));
                int cri = Array.IndexOf(args, "--search");
                if (args.Contains("--canrun")) mw.OpenCanRun(cri >= 0 && cri + 1 < args.Length ? args[cri + 1] : null);
                if (args.Contains("--settings")) mw.OpenSettings();
                if (args.Contains("--custom")) mw.OpenCustom(args.Contains("--bottom"));
                if (args.Contains("--moddetail")) mw.DemoModDetail();
                Prof.Mark("loaded");
                if (args.Contains("--running")) mw.FakeRunning();
                if (args.Contains("--toast")) mw.FakeToast();
                int di = Array.IndexOf(args, "--delay"); double delay = 1.6;
                if (di >= 0 && di + 1 < args.Length) double.TryParse(args[di + 1], out delay);
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(delay) };
                t.Tick += (s2, e2) =>
                {
                    t.Stop();
                    var root = (FrameworkElement)mw.W.Content;
                    var src = PresentationSource.FromVisual(mw.W);
                    double sx = src != null ? src.CompositionTarget.TransformToDevice.M11 : 1;
                    var rtb = new RenderTargetBitmap((int)(root.ActualWidth * sx), (int)(root.ActualHeight * sx), 96 * sx, 96 * sx, PixelFormats.Pbgra32);
                    var dv = new DrawingVisual();
                    using (var dc = dv.RenderOpen())
                    {
                        dc.DrawRectangle((Brush)app.Resources["Bg"], null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
                        dc.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
                    }
                    rtb.Render(dv);
                    var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
                    using (var fs = File.Create(png)) enc.Save(fs);
                    mw.W.Close();
                };
                t.Start();
            };
            return app.Run(mw.W);
        }

        static int TaskbarCmd(string cmd, string v)
        {
            try
            {
                switch (cmd)
                {
                    case "center": Taskbar.Centered = v != "0"; break;
                    case "light": Taskbar.SetLight(); break;
                    case "dark": Taskbar.SetDark(); break;
                    case "color": Taskbar.SetColor(Convert.ToByte(v.Substring(0, 2), 16), Convert.ToByte(v.Substring(2, 2), 16), Convert.ToByte(v.Substring(4, 2), 16)); break;
                    case "transp": Taskbar.Transparency = v == "1"; break;
                    case "autohide": Taskbar.AutoHide = v == "1"; break;
                    case "search": Taskbar.SearchMode = int.Parse(v); break;
                    case "taskview": Taskbar.TaskView = v == "1"; break;
                    case "widgets": Taskbar.Widgets = v == "1"; break;
                    case "seconds": Taskbar.Seconds = v == "1"; break;
                    case "undo": Taskbar.Undo(); break;
                    case "ttb": Ttb.Accent = v; break;
                    case "pos11": Taskbar.SetWin11Pos(v); break;
                }
                File.WriteAllText(Path.Combine(Store.Dir, "taskbar.log"), "OK style=" + Taskbar.Style + " center=" + Taskbar.Centered + " autohide=" + Taskbar.AutoHide + " transp=" + Taskbar.Transparency + " search=" + Taskbar.SearchMode + " accent=" + Taskbar.AccentRgb.ToString("X6"), Encoding.UTF8);
                return 0;
            }
            catch (Exception ex) { File.WriteAllText(Path.Combine(Store.Dir, "taskbar.log"), "ERR " + ex.Message, Encoding.UTF8); return 1; }
        }

        static int CanRunTest()
        {
            var sb = new StringBuilder();
            var h = Hardware.Get();
            sb.AppendLine("Железо: " + h.Summary + " · слотов ОЗУ " + h.RamSlots + ", планок " + h.RamSticks + (h.HasIgpuToo ? " · есть встроенная видеокарта" : ""));
            CanRun.ResolveHardware(h);
            sb.AppendLine("На сайте: " + (CanRun.SiteGpu != null ? CanRun.SiteGpu.Label : "—") + " / " + (CanRun.SiteCpu != null ? CanRun.SiteCpu.Label : "—"));
            foreach (var g in Store.LoadGames())
            {
                var v = CanRun.Check(g, h);
                sb.AppendLine(string.Format("{0} → {1} [{2}] итог {3}: видео {4}, CPU {5}, ОЗУ {6}{7}{8}", g.Name, v.SiteName ?? "—", v.Source ?? "-", v.Overall, v.Gpu, v.Cpu, v.Ram,
                    v.Fps.Count > 0 ? " · FPS " + string.Join(", ", v.Fps.Select(f => f[0] + " " + f[1])) : "",
                    v.Error != null ? " · ОШИБКА " + v.Error : v.Candidates.Count > 0 ? " · варианты: " + string.Join(" | ", v.Candidates.Take(4)) : ""));
                File.WriteAllText(Path.Combine(Store.Dir, "canrun.log"), sb.ToString(), Encoding.UTF8);
            }
            return 0;
        }

        /// Проверка: что отвечают приёмники мышек Compx (VID 3554). Результат в hidprobe.log.
        static int HidProbe()
        {
            var sb = new StringBuilder();
            foreach (var i in HidDev.Enumerate(v => v == 0x3554 || v == 0x373B))
            {
                sb.AppendLine(i.ToString() + "  " + i.Path);
                if (i.UsagePage < 0xFF00 || i.InLen < 17 || (i.OutLen < 17 && i.FeatLen < 17)) continue;
                using (var d = HidDev.Open(i))
                {
                    if (d == null) { sb.AppendLine("   не открывается"); continue; }
                    sb.AppendLine("   продукт: " + d.Product);
                    var req = new byte[17]; req[0] = 0x08; req[1] = 0x04;
                    int sum = 0; for (int k = 0; k < 16; k++) sum += req[k]; req[16] = (byte)(0x55 - sum);
                    if (i.OutLen >= 17)
                    {
                        // 25 попыток раз в секунду: спящая мышь отвечает, только пока ею двигают
                        for (int t = 0; t < 60; t++)
                        {
                            d.Flush();
                            bool w = t % 2 == 0 ? d.Write(req) : d.SetOutput(req);
                            if (t < 2) sb.AppendLine("   способ " + (t % 2 == 0 ? "WriteFile" : "SetOutputReport") + ": " + w);
                            for (int k = 0; k < 4; k++)
                            {
                                var r = d.Read(250);
                                if (r != null) sb.AppendLine("   " + DateTime.Now.ToString("HH:mm:ss.fff") + " запись " + w + " ответ: " + HidDev.Hex(r, 20));
                            }
                        }
                        sb.AppendLine("   (конец опроса)");
                    }
                    if (i.FeatLen >= 17)
                    {
                        sb.AppendLine("   SetFeature 08 04…: " + d.SetFeature(req));
                        Thread.Sleep(80);
                        sb.AppendLine("   GetFeature 09: " + HidDev.Hex(d.GetFeature(0x09), 20));
                        sb.AppendLine("   GetFeature 08: " + HidDev.Hex(d.GetFeature(0x08), 20));
                    }
                }
            }
            File.WriteAllText(Path.Combine(Store.Dir, "hidprobe.log"), sb.ToString(), Encoding.UTF8);
            return 0;
        }

        static int Headless(string name)
        {
            var g = Store.LoadGames().FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
            File.WriteAllText(Store.LogFile, "", Encoding.UTF8);
            Action<string> log = s => { lock (Store.Dir) File.AppendAllText(Store.LogFile, DateTime.Now.ToString("HH:mm:ss") + "  " + s + Environment.NewLine, Encoding.UTF8); };
            if (g == null)
            {
                log("Игра «" + name + "» не найдена в Gula Fast.");
                System.Windows.Forms.MessageBox.Show("Игра «" + name + "» не найдена в Gula Fast.", "Gula Fast");
                return 2;
            }
            Boost.RecoverInterrupted(log);   // прошлую сессию оборвали — сначала вернуть её настройки
            var tray = new System.Windows.Forms.NotifyIcon { Icon = System.Drawing.SystemIcons.Application, Visible = true };
            tray.Text = "Gula Fast: " + (g.Name.Length > 40 ? g.Name.Substring(0, 40) : g.Name);
            try { tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Shortcut.ExePath); } catch { }
            tray.ShowBalloonTip(4000, "Gula Fast", "Оптимизирую ПК и запускаю " + g.Name, System.Windows.Forms.ToolTipIcon.Info);
            // WPF-приложение без главного окна: нужно, чтобы показывать оверлей поверх игры
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Resources = (ResourceDictionary)XamlReader.Parse(Theme.Styles);
            Overlay.Init();
            Boost.OverlayNeedsAgent = () => Overlay.S.Show != "off" && Overlay.S.NeedsAgent;
            Boost.GameStarted = pid => app.Dispatcher.BeginInvoke(new Action(() => Overlay.GameStarted(pid)));
            Boost.GameEnded = () => app.Dispatcher.BeginInvoke(new Action(Overlay.GameEnded));
            new Thread(() =>
            {
                Boost.Play(g, Store.LoadKill(), log);
                app.Dispatcher.BeginInvoke(new Action(() => { tray.Visible = false; tray.Dispose(); app.Shutdown(); }));
            }) { IsBackground = true }.Start();
            app.Run();
            return 0;
        }

        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\GulaFast";
        public static string InstallDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\GulaFast"); } }

        /// Удаление: вернуть железо → убрать ярлыки, запись в «Приложениях», настройки → удалить папку программы.
        static int Uninstall(bool silent, bool keepSettings)
        {
            if (!silent && System.Windows.Forms.MessageBox.Show(
                    "Удалить Gula Fast с этого компьютера?\n\nСхема питания, частоты видеокарты и вентиляторы вернутся к настройкам Windows.",
                    "Удаление Gula Fast", System.Windows.Forms.MessageBoxButtons.YesNo, System.Windows.Forms.MessageBoxIcon.Question) != System.Windows.Forms.DialogResult.Yes)
                return 1;
            if (!silent)
                keepSettings = System.Windows.Forms.MessageBox.Show(
                    "Сохранить ваш список игр (включая добавленные вручную), режимы и настройки?\n\n«Да» — если поставите Gula Fast снова, всё будет на месте.\n«Нет» — удалить всё полностью.",
                    "Удаление Gula Fast", System.Windows.Forms.MessageBoxButtons.YesNo, System.Windows.Forms.MessageBoxIcon.Question,
                    System.Windows.Forms.MessageBoxDefaultButton.Button1) == System.Windows.Forms.DialogResult.Yes;

            var me = System.Diagnostics.Process.GetCurrentProcess().Id;
            foreach (var p in System.Diagnostics.Process.GetProcessesByName("GulaFast").Concat(System.Diagnostics.Process.GetProcessesByName("GameBoost")))
                if (p.Id != me) { try { p.CloseMainWindow(); if (!p.WaitForExit(3000)) p.Kill(); } catch { } }

            // 1. железо: если Gula Fast что-то менял — вернуть как было
            bool schemeExists = Boost.RunCmd("powercfg", "/list").ToLower().IndexOf(PowerPlan.Guid) >= 0;
            if (Profiles.ActiveId != null && Agent.TryQuiet()) Agent.Send("DEFAULTS");
            if (schemeExists)
            {
                if (Boost.GetActiveScheme() == PowerPlan.Guid) PowerPlan.RestorePrevious();
                Boost.RunCmd("powercfg", "-delete " + PowerPlan.Guid);
            }

            // 2. ярлыки
            var desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var menu = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            foreach (var f in new[] { Path.Combine(desk, "Gula Fast.lnk"), Path.Combine(menu, "Gula Fast.lnk") }) { try { File.Delete(f); } catch { } }
            try { foreach (var f in Directory.GetFiles(desk, "*(Gula Fast).lnk")) File.Delete(f); } catch { }

            // 3. запись в «Приложения и возможности»
            try { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
            Headset.RemoveAutostart();   // индикатор заряда наушников больше не запускать с Windows

            // 4. настройки пользователя (файл может быть кратко занят антивирусом — несколько попыток)
            if (!keepSettings)
            {
                for (int i = 0; i < 5 && Directory.Exists(Store.Dir); i++)
                {
                    try { Directory.Delete(Store.Dir, true); } catch { System.Threading.Thread.Sleep(400); }
                }
            }

            // 5. папка программы — только если это стандартная папка установки (никогда не трогаем другие папки).
            //    Работающий GulaFast.exe нельзя удалить, но можно ПЕРЕМЕСТИТЬ: переносим его во временную папку Windows
            //    (её чистит сама система) и удаляем папку программы. Без скрытых команд и дочерних процессов.
            var dir = Path.GetDirectoryName(Shortcut.ExePath);
            if (string.Equals(dir.TrimEnd('\\'), InstallDir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var trash = Path.Combine(Path.GetTempPath(), "GulaFast-removed-" + DateTime.Now.ToString("yyyyMMddHHmmss"));
                    Directory.CreateDirectory(trash);
                    File.Move(Shortcut.ExePath, Path.Combine(trash, "GulaFast.exe"));
                }
                catch { }
                for (int i = 0; i < 5 && Directory.Exists(dir); i++)
                {
                    try { Directory.Delete(dir, true); } catch { System.Threading.Thread.Sleep(300); }
                }
            }
            if (!silent) System.Windows.Forms.MessageBox.Show("Gula Fast удалён. Спасибо, что попробовали!", "Gula Fast");
            return 0;
        }

        /// Проверка режимов на реальном железе: Эко → Игра → возврат. Результат в hwtest.log.
        static int HwTest()
        {
            var path = Path.Combine(Store.Dir, "hwtest.log");
            var sb = new StringBuilder(); int fails = 0;
            Action<bool, string> check = (ok, msg) => { sb.AppendLine((ok ? "PASS  " : "FAIL  ") + msg); if (!ok) fails++; File.WriteAllText(path, sb.ToString(), Encoding.UTF8); };
            Func<string, int> q = alias =>
            {
                var o = Boost.RunCmd("powercfg", "/qh " + PowerPlan.Guid + " SUB_PROCESSOR " + alias);
                var m = System.Text.RegularExpressions.Regex.Matches(o, @":\s*0x([0-9a-fA-F]{8})\s*$", System.Text.RegularExpressions.RegexOptions.Multiline);
                return m.Count >= 2 ? Convert.ToInt32(m[m.Count - 2].Groups[1].Value, 16) : -1;
            };
            Func<string> smiLock = () => Boost.RunCmd("nvidia-smi", "-q -d CLOCK").Contains("Locked") ? "?" : "";
            int origHz = Display.Current(), origBr = Display.GetBrightness();
            string origScheme = Boost.GetActiveScheme(), origActive = Profiles.ActiveId;
            sb.AppendLine(string.Format("Исходно: экран {0} Гц, яркость {1}%, схема {2}", origHz, origBr, origScheme));
            try
            {
                check(Agent.Ensure(), "Помощник с правами администратора подключён");
                var s0 = Agent.Send("SENSORS"); check(s0 != null && s0.Split(';').Length >= 5, "Датчики: " + s0);

                foreach (var id in new[] { "eco", "game" })
                {
                    var p = Profiles.Get(id);
                    var r = Agent.Apply(p);
                    check(r != null && r.StartsWith("OK"), "Применён «" + p.Name + "»: " + string.Join(" | ", Agent.Lines(r)));
                    System.Threading.Thread.Sleep(1500);
                    check(Boost.GetActiveScheme() == PowerPlan.Guid, "  активна схема Gula Fast");
                    check(q("PROCTHROTTLEMAX") == p.CpuMax, "  макс. мощность CPU = " + q("PROCTHROTTLEMAX") + "% (ждали " + p.CpuMax + ")");
                    check(q("PROCTHROTTLEMIN") == Math.Min(p.CpuMin, p.CpuMax), "  мин. мощность CPU = " + q("PROCTHROTTLEMIN") + "%");
                    check(q("PERFBOOSTMODE") == p.Turbo, "  турбо-режим = " + q("PERFBOOSTMODE") + " (ждали " + p.Turbo + ")");
                    check(q("PERFEPP") == p.Epp, "  EPP = " + q("PERFEPP"));
                    check(q("CPMINCORES") == p.Park, "  активные ядра = " + q("CPMINCORES") + "%");
                    var sen = (Agent.Send("SENSORS") ?? "").Split(';');
                    check(sen.Length >= 5 && sen[4] == p.Fan, "  вентиляторы: " + (sen.Length >= 5 ? sen[4] : "?") + " (ждали " + p.Fan + "), CPU " + (sen.Length > 1 ? sen[1] : "?") + "%, GPU " + (sen.Length > 3 ? sen[3] : "?") + "%");
                    if (p.Refresh > 0) { int want = p.Refresh >= Profile.MaxRefresh ? Display.Rates().DefaultIfEmpty(0).Max() : p.Refresh; check(Display.Current() == want || !Display.Rates().Contains(p.Refresh) && p.Refresh < Profile.MaxRefresh, "  экран " + Display.Current() + " Гц (ждали " + want + ")"); }
                    if (p.Brightness >= 0) check(Math.Abs(Display.GetBrightness() - p.Brightness) <= 2, "  яркость " + Display.GetBrightness() + "% (ждали " + p.Brightness + ")");
                    sb.AppendLine("  GPU сейчас: " + Boost.RunCmd("nvidia-smi", "--query-gpu=clocks.gr,clocks.mem,temperature.gpu --format=csv,noheader").Trim());
                }
            }
            catch (Exception ex) { check(false, "Исключение: " + ex.Message); }
            finally
            {
                var d = Agent.Send("DEFAULTS");
                check(d != null && d.StartsWith("OK"), "Возврат к Windows: " + string.Join(" | ", Agent.Lines(d)));
                Display.SetRefresh(origHz); Display.SetBrightness(origBr);
                check(Display.Current() == origHz, "Экран возвращён: " + Display.Current() + " Гц, яркость " + Display.GetBrightness() + "%");
                if (origScheme != null) { Boost.RunCmd("powercfg", "/setactive " + origScheme); }
                check(Boost.GetActiveScheme() == origScheme, "Схема питания возвращена: " + Boost.GetActiveScheme());
                var sen = (Agent.Send("SENSORS") ?? "").Split(';');
                check(sen.Length >= 5 && sen[4] == "auto", "Вентиляторы снова в авто: " + (sen.Length >= 5 ? sen[4] : "?"));
                Profiles.ActiveId = origActive;
                sb.AppendLine(fails == 0 ? "ИТОГ: ВСЁ OK" : "ИТОГ: ошибок " + fails);
                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            }
            return fails;
        }

        /// Проверка счётчика FPS: какие процессы рисуют кадры и сколько. Результат в fpstest.log.
        static int FpsTest()
        {
            var path = Path.Combine(Store.Dir, "fpstest.log");
            var sb = new StringBuilder();
            if (!Agent.Ensure()) { File.WriteAllText(path, "FAIL помощник не подключён", Encoding.UTF8); return 1; }
            sb.AppendLine("Запуск ETW: " + Agent.Send("FPSDIAG"));
            for (int i = 0; i < 3; i++)
            {
                Thread.Sleep(2000);
                var top = Agent.Send("FPSTOP") ?? "";
                sb.AppendLine("Замер " + (i + 1) + ":");
                foreach (var item in top.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var kv = item.Split(':'); int pid; int.TryParse(kv[0], out pid);
                    string name = "?"; try { name = System.Diagnostics.Process.GetProcessById(pid).ProcessName; } catch { }
                    sb.AppendLine(string.Format("   {0,-22} pid {1,-6} кадров/с {2,-4} → FPS|1%low|кадр мс = {3}", name, pid, kv[1], Agent.Send("FPS|" + pid)));
                }
            }
            sb.AppendLine("Диагностика: " + Agent.Send("FPSDIAG"));
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            return 0;
        }

        /// Проверка анализатора (запускать с GAMEBOOST_DATA=временная папка). Реальные программы и настройки не трогаются.
        static int AnalyzeTest()
        {
            var sb = new StringBuilder(); int fails = 0;
            Action<bool, string> check = (ok, msg) => { sb.AppendLine((ok ? "PASS  " : "FAIL  ") + msg); if (!ok) fails++; };
            const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", Appr = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
            const string TestName = "ZZTest_Overwolf";   // без слова «Gula Fast»: такие записи программа бережёт от отключения
            System.Diagnostics.Process dummy = null;
            try
            {
                // процессы
                dummy = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ping.exe", "-n 120 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false });
                var procs = Analyzer.SampleProcesses(1500);
                check(procs.Count > 20, "Замер процессов: " + procs.Count + " программ, тяжелее всех: " + string.Join(", ", procs.Take(3).Select(p => p.Name + " " + p.Cpu + "% " + p.RamMb + "МБ")));
                foreach (var n in new[] { "explorer", "svchost", "MsMpEng", "csrss", "dwm", "GulaFast" })
                {
                    var g = procs.FirstOrDefault(p => p.Name.Equals(n, StringComparison.OrdinalIgnoreCase));
                    if (g != null) check(!g.CanClose, "Защищён от закрытия: " + n);
                }
                var ping = procs.FirstOrDefault(p => p.Pids.Contains(dummy.Id));
                check(ping != null && ping.CanClose, "Своя программа (тестовый ping) — можно закрыть");
                if (ping != null) { Analyzer.Close(new ProcInfo { Name = ping.Name, CanClose = true, Pids = new System.Collections.Generic.List<int> { dummy.Id } }); }
                check(dummy.WaitForExit(5000), "Закрытие программы работает");

                // автозагрузка на тестовой записи
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey)) k.SetValue(TestName, "\"C:\\Fake\\Overwolf\\OverwolfLauncher.exe\" -silent");
                var st = Analyzer.Startup().FirstOrDefault(s => s.Name == TestName);
                check(st != null && st.Enabled && st.CanChange && st.Suggest, "Автозагрузка: тестовая запись найдена и помечена «можно отключить»");
                Analyzer.DisableStartupRemember(st);
                var st2 = Analyzer.Startup().First(s => s.Name == TestName);
                check(!st2.Enabled, "Отключение автозапуска работает (как в Диспетчере задач)");
                check(Analyzer.HasUndo, "Изменение запомнено для «Вернуть как было»");
                Analyzer.Undo();
                check(Analyzer.Startup().First(s => s.Name == TestName).Enabled && !Analyzer.HasUndo, "«Вернуть как было» включило автозапуск обратно");
                var sec = Analyzer.Startup().FirstOrDefault(s => s.Command.ToLower().Contains("securityhealth"));
                if (sec != null) check(!sec.Suggest, "Защитник Windows в автозагрузке не предлагается к отключению");

                // проверки системы
                var checks = Analyzer.Checks();
                check(checks.Any(c => c.Id == "temp") && checks.Any(c => c.Id == "dvr") && checks.Any(c => c.Id == "ram"), "Проверки системы: " + string.Join(" | ", checks.Select(c => c.Id + "=" + c.Level)));
            }
            catch (Exception ex) { check(false, "Исключение: " + ex); }
            finally
            {
                try { if (dummy != null && !dummy.HasExited) dummy.Kill(); } catch { }
                try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true)) if (k != null) k.DeleteValue(TestName, false); } catch { }
                try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Appr, true)) if (k != null) k.DeleteValue(TestName, false); } catch { }
            }
            sb.AppendLine(fails == 0 ? "ИТОГ: ВСЁ OK" : "ИТОГ: ошибок " + fails);
            File.WriteAllText(Path.Combine(Store.Dir, "analyzetest.log"), sb.ToString(), Encoding.UTF8);
            return fails;
        }

        /// Проверка сохранности списка игр (запускать с GAMEBOOST_DATA=временная папка).
        static int GamesTest()
        {
            var sb = new StringBuilder(); int fails = 0;
            Action<bool, string> check = (ok, msg) => { sb.AppendLine((ok ? "PASS  " : "FAIL  ") + msg); if (!ok) fails++; };
            var file = Path.Combine(Store.Dir, "games.cfg");
            try
            {
                Directory.CreateDirectory(Store.Dir);
                var steam = Enumerable.Range(1, 14).Select(i => new Game { Name = "Steam игра " + i, Exe = @"D:\steam\g" + i + ".exe", AppId = (1000 + i).ToString() }).ToList();
                Store.SaveGames(steam);
                var mc = new Game { Name = "Minecraft", Exe = @"C:\XboxGames\Minecraft for Windows\Content\Minecraft.Windows.exe" };
                Func<bool> hasMc = () => File.ReadAllLines(file, Encoding.UTF8).Any(l => l.StartsWith("Minecraft\t"));

                // 1. два окна: второе добавило игру, первое (со старым списком) сохраняет переключатель
                var win1 = Store.LoadGames(); var win2 = Store.LoadGames();
                win2.Add(mc); Store.SaveGames(win2);
                win1[0].Power = !win1[0].Power; Store.SaveGames(win1);
                check(hasMc(), "Окно со старым списком не затёрло добавленную игру");
                check(Store.LoadGames().Count == 15, "В списке 15 игр (14 Steam + Minecraft)");

                // 2. файл обрезан посреди записи (программу закрыли/убили) — восстановление из копии
                File.WriteAllText(file, "", Encoding.UTF8);
                var after = Store.LoadGames();
                check(after.Any(g => g.Name == "Minecraft") && after.Count == 15, "Пустой/обрезанный файл → список взят из резервной копии (" + after.Count + " игр)");
                Store.SaveGames(Store.LoadGames());   // свежая копия с полным списком
                var half = File.ReadAllLines(file, Encoding.UTF8).Take(8).ToArray();   // заголовок + 7 игр, без итоговой строки
                File.WriteAllLines(file, half, Encoding.UTF8);
                var win3 = Store.LoadGames();   // окно увидело 7 игр (обрезанный файл)
                win3[0].KillBg = !win3[0].KillBg; Store.SaveGames(win3);
                check(Store.LoadGames().Count == 15 && hasMc(), "После сохранения с обрезанным файлом ни одна игра не потерялась");

                // 3. пользователь сам удалил игру — она действительно удаляется
                var win4 = Store.LoadGames(); var g4 = win4.First(g => g.Name == "Minecraft");
                win4.Remove(g4); Store.MarkRemoved(g4); Store.SaveGames(win4);
                check(!hasMc(), "Удалённая пользователем игра удаляется");
                // «Вернуть» после удаления
                win4.Add(g4); Store.Unremove(g4); Store.SaveGames(win4);
                check(hasMc(), "Кнопка «Вернуть» возвращает игру");

                // 4. смена .exe у своей игры — без дубликата
                var win5 = Store.LoadGames(); var g5 = win5.First(g => g.Name == "Minecraft");
                Store.MarkRemoved(g5); g5.Exe = @"C:\Games\Minecraft\Minecraft.exe"; Store.Unremove(g5); Store.SaveGames(win5);
                check(Store.LoadGames().Count(g => g.Name == "Minecraft") == 1, "Смена .exe не создаёт дубликат");
            }
            catch (Exception ex) { check(false, "Исключение: " + ex); }
            sb.AppendLine(fails == 0 ? "ИТОГ: ВСЁ OK" : "ИТОГ: ошибок " + fails);
            File.WriteAllText(Path.Combine(Store.Dir, "gamestest.log"), sb.ToString(), Encoding.UTF8);
            return fails;
        }

        /// Проверка установки модов на макете папки игры (во временной папке, настоящие игры не трогаются).
        static int ModTest()
        {
            var path = Path.Combine(Store.Dir, "modtest.log");
            var sb = new StringBuilder(); int fails = 0;
            Action<bool, string> check = (ok, msg) => { sb.AppendLine((ok ? "PASS  " : "FAIL  ") + msg); if (!ok) fails++; };
            var baseDir = Path.Combine(Path.GetTempPath(), "gameboost-modtest");
            try
            {
                if (Directory.Exists(baseDir)) Directory.Delete(baseDir, true);
                // макет игры: <...>\steamapps\common\FakeKCD\Bin\Win64\KingdomCome.exe + оригинальный user.cfg
                var root = Path.Combine(baseDir, @"lib\steamapps\common\FakeKCD");
                Directory.CreateDirectory(Path.Combine(root, @"Bin\Win64")); Directory.CreateDirectory(Path.Combine(root, "Data"));
                File.WriteAllText(Path.Combine(root, @"Bin\Win64\KingdomCome.exe"), "x");
                File.WriteAllText(Path.Combine(root, "user.cfg"), "ORIGINAL");
                var game = new Game { Name = "Тест KCD", Exe = Path.Combine(root, @"Bin\Win64\KingdomCome.exe") };
                var nx = new NxGame { Id = 2298, Domain = "kingdomcomedeliverance", Name = "Kingdom Come: Deliverance" };
                check(string.Equals(Mods.GameRoot(game), root, StringComparison.OrdinalIgnoreCase), "Папка игры определена: " + Mods.GameRoot(game));

                // архив 1 (zip): «Лишняя обёртка v1.0/BetterHorse/Data/horse.pak + mod.manifest»
                var src1 = Path.Combine(baseDir, @"src1\BetterHorse v1.0\BetterHorse");
                Directory.CreateDirectory(Path.Combine(src1, "Data"));
                File.WriteAllText(Path.Combine(src1, @"Data\horse.pak"), "pak"); File.WriteAllText(Path.Combine(src1, "mod.manifest"), "<kcd_mod/>");
                var zip1 = Path.Combine(baseDir, "BetterHorse.zip");
                System.IO.Compression.ZipFile.CreateFromDirectory(Path.Combine(baseDir, "src1"), zip1);
                var m1 = Mods.Install(game, nx, 100, 1, "Better Horse", "1.0", zip1, s => { });
                check(File.Exists(Path.Combine(root, @"Mods\BetterHorse\Data\horse.pak")) && File.Exists(Path.Combine(root, @"Mods\BetterHorse\mod.manifest")), "KCD: мод лёг в Mods\\BetterHorse (обёртка снята), файлов: " + m1.Files.Count);

                // архив 2 (7z через встроенный tar): заменяет user.cfg в корне игры
                var src2 = Path.Combine(baseDir, "src2"); Directory.CreateDirectory(src2);
                File.WriteAllText(Path.Combine(src2, "user.cfg"), "MODDED");
                var a2 = Path.Combine(baseDir, "Tweaks.7z");
                var tar = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "tar.exe");
                var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(tar, "--format 7zip -cf \"" + a2 + "\" -C \"" + src2 + "\" user.cfg") { UseShellExecute = false, CreateNoWindow = true });
                p.WaitForExit();
                if (!File.Exists(a2)) { a2 = Path.Combine(baseDir, "Tweaks.zip"); System.IO.Compression.ZipFile.CreateFromDirectory(src2, a2); sb.AppendLine("      (7z создать не удалось — проверяю zip)"); }
                var m2 = Mods.Install(game, nx, 200, 2, "Tweaks", "2.0", a2, s => { });
                check(File.ReadAllText(Path.Combine(root, "user.cfg")) == "MODDED" && m2.Backups.Count == 1, "Архив " + Path.GetExtension(a2) + " распакован, user.cfg заменён, оригинал сохранён");

                // выключить → оригинал на месте; включить → снова мод
                Mods.SetEnabled(game, m2, false);
                check(File.ReadAllText(Path.Combine(root, "user.cfg")) == "ORIGINAL", "Выключение: вернулся оригинальный user.cfg");
                Mods.SetEnabled(game, m2, true);
                check(File.ReadAllText(Path.Combine(root, "user.cfg")) == "MODDED", "Включение: снова файл мода");
                Mods.SetEnabled(game, m1, false);
                check(!Directory.Exists(Path.Combine(root, @"Mods\BetterHorse")), "Выключение мода KCD: папка мода убрана из игры");
                Mods.SetEnabled(game, m1, true);
                check(File.Exists(Path.Combine(root, @"Mods\BetterHorse\Data\horse.pak")), "Включение мода KCD: файлы вернулись");

                // вредный архив с «../» — не должен писать за пределы папки игры
                var evil = Path.Combine(baseDir, "evil.zip");
                using (var z = System.IO.Compression.ZipFile.Open(evil, System.IO.Compression.ZipArchiveMode.Create))
                using (var w = new StreamWriter(z.CreateEntry("../../../escaped.txt").Open())) w.Write("bad");
                try { Mods.Install(game, nx, 300, 3, "Evil", "1", evil, s => { }); } catch { }
                check(!File.Exists(Path.Combine(baseDir, "escaped.txt")) && !File.Exists(Path.Combine(baseDir, @"lib\escaped.txt")) && !File.Exists(Path.Combine(Path.GetTempPath(), "escaped.txt")), "Архив с «../» не записал файлов за пределы папки игры");

                // удаление
                Mods.Uninstall(game, m2);
                check(File.ReadAllText(Path.Combine(root, "user.cfg")) == "ORIGINAL", "Удаление: оригинальный user.cfg восстановлен");
                Mods.Uninstall(game, m1);
                check(!Directory.Exists(Path.Combine(root, @"Mods\BetterHorse")) && Directory.Exists(Path.Combine(root, "Mods")), "Удаление: от мода KCD не осталось пустых папок, а сама папка Mods игры осталась");
                check(Mods.Installed(nx.Domain).All(m => m.ModId != 100 && m.ModId != 200), "Записи об удалённых модах убраны");

                // ---------- папки модов ----------
                if (Directory.Exists(Path.Combine(root, "Mods"))) Directory.Delete(Path.Combine(root, "Mods"), true);
                bool made; var mf = Mods.EnsureFolder(game, nx.Domain, out made);
                check(made && Directory.Exists(Path.Combine(root, "Mods")) && mf.EndsWith("Mods"), "KCD: папка Mods создана автоматически (её не было)");
                Mods.EnsureFolder(game, nx.Domain, out made);
                check(!made, "Повторно ничего не создаётся — папка уже есть");

                // игра без отдельной папки модов — корень, ничего лишнего не создаётся
                var groot = Path.Combine(baseDir, @"lib\steamapps\common\FakeDish");
                Directory.CreateDirectory(Path.Combine(groot, "Binaries")); File.WriteAllText(Path.Combine(groot, @"Binaries\Dishonored.exe"), "x");
                var dish = new Game { Name = "Тест Dishonored", Exe = Path.Combine(groot, @"Binaries\Dishonored.exe") };
                var dnx = new NxGame { Id = 1, Domain = "dishonored", Name = "Dishonored" };
                var dmf = Mods.EnsureFolder(dish, dnx.Domain, out made);
                check(!made && string.Equals(dmf, groot, StringComparison.OrdinalIgnoreCase), "Игра без папки модов: моды в корень, лишних папок не создано");

                // своя папка внутри игры
                Mods.SetFolder(dish, Path.Combine(groot, @"MyMods\Active"));
                check(Mods.CustomFolder(dish) && Mods.ModsRel(dish, dnx.Domain) == @"MyMods\Active", "Своя папка запомнена: " + Mods.ModsRel(dish, dnx.Domain));
                var src3 = Path.Combine(baseDir, "src3"); Directory.CreateDirectory(src3); File.WriteAllText(Path.Combine(src3, "texture.upk"), "t");
                var z3 = Path.Combine(baseDir, "Tex.zip"); System.IO.Compression.ZipFile.CreateFromDirectory(src3, z3);
                var m3 = Mods.Install(dish, dnx, 400, 4, "Textures", "1", z3, s => { });
                check(File.Exists(Path.Combine(groot, @"MyMods\Active\texture.upk")), "Мод лёг в свою папку MyMods\\Active (создана сама)");
                Mods.Uninstall(dish, m3);
                check(!File.Exists(Path.Combine(groot, @"MyMods\Active\texture.upk")), "Удаление из своей папки работает");
                bool outsideBlocked = false;
                try { Mods.SetFolder(dish, Path.Combine(baseDir, "Outside")); } catch { outsideBlocked = true; }
                check(outsideBlocked, "Папку за пределами игры выбрать нельзя");
                Mods.SetFolder(dish, null);
                check(!Mods.CustomFolder(dish) && Mods.ModsRel(dish, dnx.Domain) == "", "«Стандартная» возвращает папку по умолчанию");

                // PAYDAY 2: каждый мод в своей подпапке mods\<Мод>; архив с «mods/…» не даёт mods\mods
                var proot = Path.Combine(baseDir, @"lib\steamapps\common\FakePD2");
                Directory.CreateDirectory(proot); File.WriteAllText(Path.Combine(proot, "payday2_win32_release.exe"), "x");
                var pd = new Game { Name = "Тест PAYDAY", Exe = Path.Combine(proot, "payday2_win32_release.exe") };
                var pnx = new NxGame { Id = 2, Domain = "payday2", Name = "PAYDAY 2" };
                var s4 = Path.Combine(baseDir, @"src4\Cool HUD v2\CoolHUD"); Directory.CreateDirectory(s4); File.WriteAllText(Path.Combine(s4, "mod.txt"), "{}");
                var z4 = Path.Combine(baseDir, "hud.zip"); System.IO.Compression.ZipFile.CreateFromDirectory(Path.Combine(baseDir, "src4"), z4);
                var m4 = Mods.Install(pd, pnx, 500, 5, "Cool HUD", "2", z4, s => { });
                check(File.Exists(Path.Combine(proot, @"mods\CoolHUD\mod.txt")), "PAYDAY 2: мод в mods\\CoolHUD (своя подпапка сохранена)");
                var s5 = Path.Combine(baseDir, @"src5\mods\Fast Reload"); Directory.CreateDirectory(s5); File.WriteAllText(Path.Combine(s5, "mod.txt"), "{}");
                var z5 = Path.Combine(baseDir, "fr.zip"); System.IO.Compression.ZipFile.CreateFromDirectory(Path.Combine(baseDir, "src5"), z5);
                var m5 = Mods.Install(pd, pnx, 600, 6, "Fast Reload", "1", z5, s => { });
                check(File.Exists(Path.Combine(proot, @"mods\Fast Reload\mod.txt")) && !Directory.Exists(Path.Combine(proot, @"mods\mods")), "Архив уже с «mods/…» не создаёт mods\\mods");
                Mods.Uninstall(pd, m4); Mods.Uninstall(pd, m5);

                // ссылки nxm
                var l = Nexus.ParseNxm("nxm://kingdomcomedeliverance/mods/1/files/5?key=abc&expires=123&user_id=7");
                check(l != null && l.Domain == "kingdomcomedeliverance" && l.ModId == 1 && l.FileId == 5 && l.Key == "abc" && l.Expires == "123", "Разбор ссылки Mod Manager Download");
                check(Nexus.DomainFromUrl("https://www.nexusmods.com/kingdomcomedeliverance/mods/1?tab=files") == "kingdomcomedeliverance", "Игра из ссылки на страницу Nexus");
                check(Mods.Blocked(null, "Call of Duty") && Mods.Blocked(null, "Counter-Strike 2") && !Mods.Blocked("gta5enhanced", "Grand Theft Auto V Enhanced"), "Онлайн-игры с античитом заблокированы, GTA V (сюжет) — нет");
                try { Nexus.DownloadLink("kingdomcomedeliverance", 1, 5, null, null); check(Nexus.ApiKey != null, "Скачивание без ключа"); }
                catch (Exception ex) { check(Nexus.ApiKey == null && ex.Message.Contains("API-ключ"), "Без ключа понятная ошибка: " + ex.Message); }
            }
            catch (Exception ex) { check(false, "Исключение: " + ex); }
            finally { try { Directory.Delete(baseDir, true); } catch { } }
            sb.AppendLine(fails == 0 ? "ИТОГ: ВСЁ OK" : "ИТОГ: ошибок " + fails);
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            return fails;
        }

        static int SelfTest()
        {
            var path = Path.Combine(Store.Dir, "selftest.log");
            var sb = new StringBuilder();
            int fails = 0;
            Action<bool, string> check = (ok, msg) => { sb.AppendLine((ok ? "PASS  " : "FAIL  ") + msg); if (!ok) fails++; };
            try
            {
                var libs = Steam.Libraries();
                check(libs.Count > 0, "Библиотеки Steam: " + string.Join(" | ", libs));
                var found = Steam.FindGames();
                check(found.Count > 0, "Игр Steam найдено: " + found.Count);
                int withArt = 0;
                foreach (var g in found)
                {
                    var h = Steam.Art(g.AppId, "library_hero.jpg"); var l = Steam.Art(g.AppId, "logo.png"); var hd = Steam.Art(g.AppId, "header.jpg", "library_header.jpg", "capsule_231x87.jpg");
                    if (h != null && hd != null) withArt++;
                    sb.AppendLine(string.Format("      {0,-8} {1,-45} баннер:{2} лого:{3} превью:{4}", g.AppId, g.Name, h != null ? "да" : "нет", l != null ? "да" : "нет", hd != null ? "да" : "нет"));
                }
                check(withArt > 0, "Игр с обложками Steam: " + withArt + " из " + found.Count);
                check(Boost.GetActiveScheme() != null, "Текущая схема питания: " + Boost.GetActiveScheme());
                check(Game.Parse(new Game { Name = "Тест®", Exe = @"C:\x\y.exe", AppId = "1", KillBrowser = true }.Serialize()).KillBrowser, "Сохранение/загрузка настроек игры");
                check(Store.SplitNames("a.exe, b ;c").SequenceEqual(new[] { "a", "b", "c" }), "Разбор списка фоновых программ");
                var old = Game.Parse("A\tB\t\t\t1\t0\t1\t1\t1\t0");
                check(old != null && old.CoolBoost, "Старый формат настроек читается (Cooler Boost по умолчанию вкл.)");
                check(true, "Cooler Boost: ноутбук MSI поддерживается = " + Cooler.Supported);
                // --- тонкая настройка игры ---
                var tg = Game.Parse(new Game { Name = "T", Exe = @"C:\x\y.exe", Cores = true, Eco = false, Timer = true, Ram = true }.Serialize());
                check(tg != null && tg.Cores && !tg.Eco && tg.Timer && tg.Ram, "Новые настройки игры сохраняются и читаются");
                check(old != null && old.Eco && !old.Cores && !old.Timer && !old.Ram, "Старый формат: экономный фон по умолчанию вкл., остальное выкл.");
                ulong fm = Tune.FastCoresMask();
                check(true, "Быстрые ядра: " + (fm == 0 ? "ядра одинаковые, закрепление не нужно" : "маска P-ядер 0x" + fm.ToString("X")));
                check(Tune.IsProtected("explorer", new System.Collections.Generic.HashSet<string>()) && Tune.IsProtected("Discord", Tune.ProtectSet()) && !Tune.IsProtected("onedrive", Tune.ProtectSet()), "Защищённые программы определяются");
                var dummy = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ping", "-n 40 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false });
                try
                {
                    System.Threading.Thread.Sleep(400);
                    var eco = Tune.EcoStart("", s2 => { });
                    check(eco.Any(x => x.Pid == dummy.Id), "Экономный фон включился у пробной программы (всего " + eco.Count + ")");
                    check(!eco.Any(x => x.Name.Equals("explorer", StringComparison.OrdinalIgnoreCase) || x.Name.Equals("GulaFast", StringComparison.OrdinalIgnoreCase)), "Системные программы и сам Gula Fast не затронуты");
                    int back = Tune.EcoRestore(eco);
                    check(back >= 1, "Экономный фон снят: " + back + " из " + eco.Count);
                    int fc; long fmb = Tune.FlushRam("", out fc);
                    check(fc > 0, "Очистка ОЗУ: обработано программ " + fc + ", освобождено ~" + fmb + " МБ");
                }
                finally { try { dummy.Kill(); } catch { } }
                // --- полная сессия по «уже запущенной» игре (автоопределение) ---
                var logs = new System.Collections.Generic.List<string>();
                var fake = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ping", "-n 5 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false });
                var fg = new Game { Name = "Пробная", Exe = Environment.SystemDirectory + @"\PING.EXE", KillBg = false, KillBrowser = false, HighPrio = true, Power = false, FlushDns = false, Quiet = false, Cores = true, Eco = true, Ram = true, Timer = false };
                System.Threading.Thread.Sleep(300);
                Boost.Play(fg, "", l => logs.Add(l), false);
                var all = string.Join("\n", logs);
                check(all.Contains("уже запущена") && !all.Contains("Запуск ") , "Автоопределение: игра не запускается второй раз");
                check(all.Contains("Экономный фон:") && all.Contains("Экономный фон снят"), "Автоопределение: экономный фон включён и снят");
                check(all.Contains("Оперативная память:"), "Автоопределение: память очищена");
                check(all.Contains("Игра закрыта") && all.Contains("Всё вернул"), "Автоопределение: сессия завершилась и всё вернула");
                check(!Boost.SessionActive, "Сессия закрыта (флаг сброшен)");
                try { fake.Kill(); } catch { }
                var r = Boost.Http("http://cp.cloudflare.com/generate_204", 5);
                check(r.Ok, string.Format("HTTP-задержка: {0:0} мс, {1}", r.Median, r.Verdict));
                try { new Application(); Application.Current.Resources = (ResourceDictionary)XamlReader.Parse(Theme.Styles); new MainWindow(); check(true, "Интерфейс собирается без ошибок"); new KillDialog(null); check(true, "Диалог «Фоновые программы» собирается"); new SettingsPage(new Window(), (x, y, z) => { }); check(true, "Страница «Настройки» собирается"); }
                catch (Exception ex) { check(false, "Интерфейс: " + ex.Message); }
            }
            catch (Exception ex) { check(false, "Исключение: " + ex); }
            sb.AppendLine(fails == 0 ? "ИТОГ: ВСЁ OK" : "ИТОГ: ошибок " + fails);
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            return fails;
        }
    }
}
