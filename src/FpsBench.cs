// GameBoost — проверка точности счётчика FPS (вкладка «Оверлей» → «Проверить точность FPS»).
// Отдельный процесс «GameBoost.exe --fpsbench <файл>» открывает окно DirectX 11 и выводит кадры с точно заданным темпом,
// сам запоминая момент каждого кадра (эталон). Параллельно спрашивает у службы-помощника, сколько насчитал GameBoost,
// и сравнивает. Отдельный процесс — чтобы кадры окна GameBoost не смешивались с тестовыми.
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
        // время кадра GameBoost показывает с одним знаком после запятой — округление (до 0,05 мс) ошибкой не считаем
        public double ErrFt { get { return TrueFt > 0 ? Math.Max(0, Math.Abs(GbFt - TrueFt) - 0.05) / TrueFt * 100 : 0; } }
        public double ErrLow { get { return Err(TrueLow, GbLow); } }
        public double Worst { get { return Math.Max(ErrFps, Math.Max(ErrFt, ErrLow)); } }
    }

    static class FpsBench
    {
        public static readonly BenchPhase[] Phases =
        {
            new BenchPhase { Name = "Ровно 60 FPS", Target = 60, Seconds = 8 },
            new BenchPhase { Name = "Ровно 144 FPS", Target = 144, Seconds = 8 },
            new BenchPhase { Name = "Ровно 30 FPS", Target = 30, Seconds = 8 },
            new BenchPhase { Name = "60 FPS с фризами 50 мс", Target = 60, Seconds = 12, Stutter = true },
        };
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

        // ---------- процесс проверки ----------
        public static int Run(string outFile)
        {
            var log = new StringBuilder();
            Action<string> put = s => { lock (log) { log.AppendLine(s); try { File.WriteAllText(outFile, log.ToString(), Encoding.UTF8); } catch { } } };
            if (!Agent.TryQuiet()) { put("err|служба-помощник не подключена — нажмите «Разрешить» во вкладке «Оверлей»"); return 1; }

            WF.Application.EnableVisualStyles();
            var form = new WF.Form { Text = "GameBoost — проверка точности FPS", Width = 820, Height = 520, StartPosition = WF.FormStartPosition.CenterScreen,
                BackColor = System.Drawing.Color.FromArgb(13, 15, 20), FormBorderStyle = WF.FormBorderStyle.FixedSingle, MaximizeBox = false, TopMost = true };
            var label = new WF.Label { Dock = WF.DockStyle.Top, Height = 64, ForeColor = System.Drawing.Color.White, BackColor = System.Drawing.Color.FromArgb(22, 26, 34),
                Font = new System.Drawing.Font("Segoe UI", 13f), TextAlign = System.Drawing.ContentAlignment.MiddleCenter, Text = "Подготовка…" };
            var canvas = new WF.Panel { Dock = WF.DockStyle.Fill };
            form.Controls.Add(canvas); form.Controls.Add(label);
            Action<string> say = s => { try { form.BeginInvoke(new Action(() => label.Text = s)); } catch { } };

            int rc = 0;
            form.Shown += (s, e) => new Thread(() =>
            {
                try { rc = Bench(canvas.Handle, canvas.ClientSize.Width, canvas.ClientSize.Height, put, say); }
                catch (Exception ex) { put("err|" + ex.Message); rc = 1; }
                try { form.BeginInvoke(new Action(form.Close)); } catch { }
            }) { IsBackground = true, Name = "bench" }.Start();
            WF.Application.Run(form);
            return rc;
        }

        static int Bench(IntPtr hwnd, int w, int h, Action<string> put, Action<string> say)
        {
            var desc = new SwapChainDesc { Width = (uint)w, Height = (uint)h, Format = 28 /* R8G8B8A8_UNORM */, SampleCount = 1, Usage = 0x20 /* RENDER_TARGET_OUTPUT */,
                BufferCount = 1, Window = hwnd, Windowed = 1, SwapEffect = 0 /* DISCARD */ };
            IntPtr sc, dev, ctx; int lvl;
            int hr = D3D11CreateDeviceAndSwapChain(IntPtr.Zero, 1 /* HARDWARE */, IntPtr.Zero, 0, IntPtr.Zero, 0, 7, ref desc, out sc, out dev, out lvl, out ctx);
            if (hr < 0) hr = D3D11CreateDeviceAndSwapChain(IntPtr.Zero, 5 /* WARP */, IntPtr.Zero, 0, IntPtr.Zero, 0, 7, ref desc, out sc, out dev, out lvl, out ctx);
            if (hr < 0) { put("err|не удалось создать окно DirectX 11 (0x" + hr.ToString("X8") + ")"); return 1; }
            IntPtr tex = IntPtr.Zero, rtv = IntPtr.Zero;
            var iidTex = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");   // ID3D11Texture2D
            if (Fn<GetBufferFn>(sc, 9)(sc, 0, ref iidTex, out tex) < 0 || Fn<CreateRtvFn>(dev, 9)(dev, tex, IntPtr.Zero, out rtv) < 0) rtv = IntPtr.Zero;
            var present = Fn<PresentFn>(sc, 8);
            var clear = rtv != IntPtr.Zero ? Fn<ClearRtvFn>(ctx, 50) : null;

            int pid = Process.GetCurrentProcess().Id;
            timeBeginPeriod(1);
            try
            {
                // разогрев: первые кадры нового окна DirectX выводятся медленнее — до замеров (пауза потом сотрёт их из счётчика)
                say("Подготовка…");
                for (int i = 0; i < 90; i++) { if (clear != null) clear(ctx, rtv, new[] { 0.05f, 0.05f, 0.08f, 1f }); present(sc, 0, 0); Thread.Sleep(10); }
                for (int pi = 0; pi < Phases.Length; pi++)
                {
                    var ph = Phases[pi];
                    say("Часть " + (pi + 1) + " из " + Phases.Length + ": " + ph.Name + "\nНе закрывайте и не сворачивайте окно");
                    put("phase|" + (pi + 1) + "|" + Phases.Length + "|" + ph.Name);

                    // пауза: старые кадры забываются, части не смешиваются
                    var pauseEnd = Stopwatch.GetTimestamp() + (long)(PauseSec * Stopwatch.Frequency);
                    while (Stopwatch.GetTimestamp() < pauseEnd) { Agent.Send("FPS|" + pid); Thread.Sleep(250); }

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
                                lock (readings) readings.Add(new KeyValuePair<long, double[]>(To100ns(Stopwatch.GetTimestamp()), new[] { f, l, t }));
                            Thread.Sleep(250);
                        }
                    }) { IsBackground = true };
                    sampler.Start();

                    // кадры по точному расписанию: короткими снами по 1 мс до 3 мс до срока, остаток — точным ожиданием
                    // (длинный сон Windows может «проспать» на несколько мс — тогда эталонный кадр сам вышел бы неровным)
                    Thread.CurrentThread.Priority = ThreadPriority.Highest;
                    double interval = Stopwatch.Frequency / ph.Target;
                    long start = Stopwatch.GetTimestamp(), end = start + (long)(ph.Seconds * (double)Stopwatch.Frequency);
                    double due = start; int frame = 0;
                    var color = ph.Stutter ? new[] { 0.55f, 0.25f, 0.05f, 1f } : ph.Target >= 100 ? new[] { 0.05f, 0.25f, 0.55f, 1f } : new[] { 0.05f, 0.40f, 0.20f, 1f };
                    while (true)
                    {
                        long now = Stopwatch.GetTimestamp();
                        if (now >= end) break;
                        double left = (due - now) * 1000.0 / Stopwatch.Frequency;
                        if (left > 3) { Thread.Sleep(1); continue; }
                        while (Stopwatch.GetTimestamp() < due) Thread.SpinWait(50);
                        if (clear != null)
                        {
                            float k = 0.6f + 0.4f * (float)Math.Abs(Math.Sin(frame * 0.05));   // плавное мерцание — видно, что кадры идут
                            clear(ctx, rtv, new[] { color[0] * k, color[1] * k, color[2] * k, 1f });
                        }
                        truth.Add(To100ns(Stopwatch.GetTimestamp()));
                        present(sc, 0, 0);
                        frame++;
                        due += interval;
                        if (ph.Stutter && frame % 100 == 0) due += Stopwatch.Frequency * 0.050 - interval;   // каждый 100-й кадр — фриз 50 мс
                        if (Stopwatch.GetTimestamp() - due > Stopwatch.Frequency / 10) due = Stopwatch.GetTimestamp();   // система задержала поток — не догоняем рывком
                    }
                    Thread.Sleep(1600);   // события Windows приходят с задержкой до 1 с — дать службе дочитать последние кадры
                    stop = true; sampler.Join(1000);

                    var res = Compare(ph, truth.ToArray(), readings);
                    put(string.Format(CultureInfo.InvariantCulture, "res|{0}|{1}|{2:0.00}|{3:0.00}|{4:0.000}|{5:0.000}|{6:0.00}|{7:0.00}",
                        ph.Name, ph.Target, res.TrueFps, res.GbFps, res.TrueFt, res.GbFt, res.TrueLow, res.GbLow));
                }
                put("done");
                return 0;
            }
            finally
            {
                timeEndPeriod(1);
                Release(rtv); Release(tex); Release(ctx); Release(sc); Release(dev);
            }
        }

        /// Сравнение за последние 5 секунд части: среднее показаний GameBoost против точного значения по эталонным кадрам.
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
