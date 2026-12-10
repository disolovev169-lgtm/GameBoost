// Gula Fast — проверка точности счётчика FPS (вкладка «Оверлей» → «Проверить точность FPS»).
// Отдельный процесс «GulaFast.exe --fpsbench <файл>» открывает окно DirectX 11 и выводит кадры с точно заданным темпом,
// сам запоминая момент каждого кадра (эталон). Параллельно спрашивает у службы-помощника, сколько насчитал Gula Fast,
// и сравнивает. Отдельный процесс — чтобы кадры окна Gula Fast не смешивались с тестовыми.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using WF = System.Windows.Forms;

namespace GameBoost
{
    class BenchPhase
    {
        public string Name; public double Target; public int Seconds; public bool Stutter;
    }

    class BenchResult
    {
        public string Name; public double Target;
        public double TrueFps, GbFps, TrueFt, GbFt, TrueLow, GbLow;
        static double Err(double t, double g) { return t > 0 ? Math.Abs(g - t) / t * 100 : 0; }
        public double ErrFps { get { return Err(TrueFps, GbFps); } }
        // время кадра Gula Fast показывает с одним знаком после запятой — округление (до 0,05 мс) ошибкой не считаем
        public double ErrFt { get { return TrueFt > 0 ? Math.Max(0, Math.Abs(GbFt - TrueFt) - 0.05) / TrueFt * 100 : 0; } }
        public double ErrLow { get { return Err(TrueLow, GbLow); } }
        public double Worst { get { return Math.Max(ErrFps, Math.Max(ErrFt, ErrLow)); } }
    }

    static class FpsBench
    {
        /// Вторая часть теста — «ровно N FPS», где N — максимальная частота монитора (на 60-герцовом мониторе пропускается).
        public static readonly BenchPhase[] Phases = BuildPhases();
        static BenchPhase[] BuildPhases()
        {
            int max = 144;
            try { var r = Display.Rates(); if (r.Length > 0) max = r.Max(); } catch { }
            var l = new System.Collections.Generic.List<BenchPhase> { new BenchPhase { Name = "Ровно 60 FPS", Target = 60, Seconds = 8 } };
            if (max > 65) l.Add(new BenchPhase { Name = "Ровно " + max + " FPS", Target = max, Seconds = 8 });
            l.Add(new BenchPhase { Name = "Ровно 30 FPS", Target = 30, Seconds = 8 });
            l.Add(new BenchPhase { Name = "60 FPS с фризами 50 мс", Target = 60, Seconds = 12, Stutter = true });
            return l.ToArray();
        }
        const double PauseSec = 3.6;   // пауза между частями: служба забывает прошлые кадры через 3 с — части не смешиваются

        public static int TotalSeconds { get { return (int)Math.Ceiling(Phases.Sum(p => p.Seconds) + PauseSec * Phases.Length + 3); } }

        // ---------- DirectX 11: устройство, swapchain и вызовы через таблицу методов COM ----------
        [StructLayout(LayoutKind.Sequential)]
        struct SwapChainDesc
        {
            public uint Width, Height, RefNum, RefDen, Format, Scanline, Scaling;
            public uint SampleCount, SampleQuality, Usage, BufferCount;
            public IntPtr Window; public int Windowed; public uint SwapEffect, Flags;
        }
        [DllImport("d3d11.dll")]
        static extern int D3D11CreateDeviceAndSwapChain(IntPtr adapter, int driverType, IntPtr software, uint flags, IntPtr levels, uint nLevels, uint sdk,
            ref SwapChainDesc desc, out IntPtr swapChain, out IntPtr device, out int level, out IntPtr context);
        [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int PresentFn(IntPtr sc, uint sync, uint flags);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetBufferFn(IntPtr sc, uint i, ref Guid riid, out IntPtr surf);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateRtvFn(IntPtr dev, IntPtr res, IntPtr desc, out IntPtr rtv);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void ClearRtvFn(IntPtr ctx, IntPtr rtv, float[] rgba);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate uint ReleaseFn(IntPtr p);

        static T Fn<T>(IntPtr obj, int index) where T : class
        {
            var vt = Marshal.ReadIntPtr(obj);
            return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(vt, index * IntPtr.Size), typeof(T)) as T;
        }
        static void Release(IntPtr p) { if (p != IntPtr.Zero) Fn<ReleaseFn>(p, 2)(p); }

        static long To100ns(long qpc) { return (long)(qpc * (10000000.0 / Stopwatch.Frequency)); }

        // ---------- процесс проверки: на весь экран, лёгкая живая сцена в цветах программы ----------
        public static int Run(string outFile)
        {
            var log = new StringBuilder();
            Action<string> put = s => { lock (log) { log.AppendLine(s); try { File.WriteAllText(outFile, log.ToString(), Encoding.UTF8); } catch { } } };
            if (!Agent.TryQuiet()) { put("err|служба-помощник не подключена — нажмите «Разрешить» во вкладке «Оверлей»"); return 1; }

            WF.Application.EnableVisualStyles();
            var screen = new TestScreen("Проверка точности FPS", "Подготовка…", false);
            int rc = 0;
            screen.Shown += (s, e) => new Thread(() =>
            {
                try { rc = Bench(screen, put); }
                catch (Exception ex) { put("err|" + ex.Message); rc = 1; }
                try { screen.BeginInvoke(new Action(screen.Close)); } catch { }
            }) { IsBackground = true, Name = "bench" }.Start();
            WF.Application.Run(screen);
            return rc;
        }

        static int Bench(TestScreen screen, Action<string> put)
        {
            IntPtr hwnd = IntPtr.Zero; int w = 0, h = 0;
            screen.Invoke(new Action(() => { hwnd = screen.Canvas.Handle; w = screen.Canvas.ClientSize.Width; h = screen.Canvas.ClientSize.Height; }));
            // сцена лёгкая, но на весь экран: буфер не больше 1920×1080 (Windows растянет)
            double k = Math.Min(1, Math.Min(1920.0 / w, 1080.0 / h)); int bw = (int)(w * k), bh = (int)(h * k);
            int pid = Process.GetCurrentProcess().Id;
            var acc = TestScreen.Hex(Theme.P.Accent);
            using (var scene = new D3DScene(hwnd, bw, bh, true, Scenes.Light))
            {
                timeBeginPeriod(1);
                try
                {
                    var clock = Stopwatch.StartNew();
                    // разогрев: первые кадры нового окна DirectX выводятся медленнее — до замеров (пауза потом сотрёт их из счётчика)
                    for (int i = 0; i < 90; i++) { scene.Draw((float)clock.Elapsed.TotalSeconds); scene.Present(); Thread.Sleep(10); }
                    for (int pi = 0; pi < Phases.Length && !screen.Stopped; pi++)
                    {
                        var ph = Phases[pi];
                        screen.Subtitle("Часть " + (pi + 1) + " из " + Phases.Length + ": " + ph.Name);
                        screen.Line("Задано", ph.Target + " FPS" + (ph.Stutter ? " + фризы" : ""));
                        screen.Line("Gula Fast насчитал", "…", acc);
                        screen.Line("1% low", "…");
                        put("phase|" + (pi + 1) + "|" + Phases.Length + "|" + ph.Name);

                        // пауза: старые кадры забываются, части не смешиваются (сцена стоит)
                        var pauseEnd = Stopwatch.GetTimestamp() + (long)(PauseSec * Stopwatch.Frequency);
                        while (Stopwatch.GetTimestamp() < pauseEnd && !screen.Stopped) { Agent.Send("FPS|" + pid); Thread.Sleep(250); }

                        var truth = new List<long>();
                        var readings = new List<KeyValuePair<long, double[]>>();
                        bool stop = false;
                        var sampler = new Thread(() =>
                        {
                            while (!stop)
                            {
                                var r = Agent.Send("FPS|" + pid);
                                var a = (r ?? "").Split(';'); double f, l, t;
                                if (a.Length >= 3 && double.TryParse(a[0], NumberStyles.Float, CultureInfo.InvariantCulture, out f) &&
                                    double.TryParse(a[1], NumberStyles.Float, CultureInfo.InvariantCulture, out l) && double.TryParse(a[2], NumberStyles.Float, CultureInfo.InvariantCulture, out t))
                                {
                                    lock (readings) readings.Add(new KeyValuePair<long, double[]>(To100ns(Stopwatch.GetTimestamp()), new[] { f, l, t }));
                                    screen.Line("Gula Fast насчитал", Math.Round(f) + " FPS", acc);
                                    screen.Line("1% low", Math.Round(l).ToString());
                                }
                                Thread.Sleep(250);
                            }
                        }) { IsBackground = true };
                        sampler.Start();

                        // кадры по точному расписанию: кадр рисуется заранее, потом ждём срок (короткими снами до 3 мс, остаток — точно)
                        Thread.CurrentThread.Priority = ThreadPriority.Highest;
                        double interval = Stopwatch.Frequency / ph.Target;
                        long start = Stopwatch.GetTimestamp(), end = start + (long)(ph.Seconds * (double)Stopwatch.Frequency);
                        double due = start; int frame = 0;
                        scene.Draw((float)clock.Elapsed.TotalSeconds);
                        while (!screen.Stopped)
                        {
                            long now = Stopwatch.GetTimestamp();
                            if (now >= end) break;
                            double left = (due - now) * 1000.0 / Stopwatch.Frequency;
                            if (left > 3) { Thread.Sleep(1); continue; }
                            while (Stopwatch.GetTimestamp() < due) Thread.SpinWait(50);
                            truth.Add(To100ns(Stopwatch.GetTimestamp()));
                            scene.Present();
                            frame++;
                            due += interval;
                            if (ph.Stutter && frame % 100 == 0) due += Stopwatch.Frequency * 0.050 - interval;   // каждый 100-й кадр — фриз 50 мс
                            if (Stopwatch.GetTimestamp() - due > Stopwatch.Frequency / 10) due = Stopwatch.GetTimestamp();   // система задержала поток — не догоняем рывком
                            scene.Draw((float)clock.Elapsed.TotalSeconds);   // следующий кадр — сразу, пока ждём его срок
                            if (frame % 30 == 0) screen.Line("Выведено кадров", frame.ToString());
                        }
                        Thread.Sleep(1600);   // события Windows приходят с задержкой до 1 с — дать службе дочитать последние кадры
                        stop = true; sampler.Join(1000);
                        if (screen.Stopped) break;

                        var res = Compare(ph, truth.ToArray(), readings);
                        put(string.Format(CultureInfo.InvariantCulture, "res|{0}|{1}|{2:0.00}|{3:0.00}|{4:0.000}|{5:0.000}|{6:0.00}|{7:0.00}",
                            ph.Name, ph.Target, res.TrueFps, res.GbFps, res.TrueFt, res.GbFt, res.TrueLow, res.GbLow));
                    }
                    if (screen.Stopped) { put("err|проверку остановили (Esc)"); return 1; }
                    put("done");
                    return 0;
                }
                finally { timeEndPeriod(1); }
            }
        }

        /// Сравнение за последние 5 секунд части: среднее показаний Gula Fast против точного значения по эталонным кадрам.
        static BenchResult Compare(BenchPhase ph, long[] t, List<KeyValuePair<long, double[]>> readings)
        {
            var r = new BenchResult { Name = ph.Name, Target = ph.Target };
            if (t.Length < 10) return r;
            long last = t[t.Length - 1], from = last - 5 * 10000000L;
            var win = t.Where(x => x >= from).ToArray();
            double span = (win[win.Length - 1] - win[0]) / 10000.0;
            r.TrueFt = span / (win.Length - 1);
            r.TrueFps = 1000.0 / r.TrueFt;
            var parts = Etw.Compute(t, last).Split(';');
            r.TrueLow = double.Parse(parts[1], CultureInfo.InvariantCulture);
            List<KeyValuePair<long, double[]>> rd;
            lock (readings) rd = readings.ToList();
            // показания службы отстают до ~1 с (Windows отдаёт события пачками) — берём окно со сдвигом
            var use = rd.Where(x => x.Key >= from + 10000000L && x.Key <= last + 15000000L).ToList();
            if (use.Count == 0) use = rd.Skip(Math.Max(0, rd.Count - 8)).ToList();
            if (use.Count == 0) return r;
            r.GbFps = use.Average(x => x.Value[0]);
            r.GbFt = use.Average(x => x.Value[2]);
            r.GbLow = rd[rd.Count - 1].Value[1];
            return r;
        }

        /// Разобрать файл, который пишет процесс проверки.
        public static void Parse(string text, out string phase, out List<BenchResult> results, out string error, out bool done)
        {
            phase = null; error = null; done = false; results = new List<BenchResult>();
            foreach (var l in (text ?? "").Split('\n').Select(x => x.Trim()))
            {
                var p = l.Split('|');
                if (p[0] == "phase" && p.Length >= 4) phase = "Часть " + p[1] + " из " + p[2] + ": " + p[3];
                else if (p[0] == "err" && p.Length >= 2) error = p[1];
                else if (p[0] == "done") done = true;
                else if (p[0] == "res" && p.Length >= 9)
                {
                    Func<int, double> d = i => double.Parse(p[i], CultureInfo.InvariantCulture);
                    results.Add(new BenchResult { Name = p[1], Target = d(2), TrueFps = d(3), GbFps = d(4), TrueFt = d(5), GbFt = d(6), TrueLow = d(7), GbLow = d(8) });
                }
            }
        }
    }
}
