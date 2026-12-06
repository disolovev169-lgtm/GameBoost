// Gula Fast — нагрузочные тесты для вкладки «Тест ПК». Каждый тест — отдельный процесс «GulaFast.exe --pctest <тест> …»:
// если что-то пошло не так (перегрев, зависание, окно закрыли), вкладка просто завершает процесс — нагрузка снимается сразу.
// Процесс пишет в файл строки: «s|секунда|значение» (замер каждую секунду), «v|ключ|значение» (итог), «p|текст», «err|текст», «done».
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
    static class PcTest
    {
        static string outFile;
        static readonly object wl = new object();
        static void Put(string s)
        {
            lock (wl) { try { File.AppendAllText(outFile, s + "\n", Encoding.UTF8); } catch { } }
        }
        static string F(double d) { return d.ToString("0.###", CultureInfo.InvariantCulture); }

        /// args: тест, параметры…, файл результата (последним).
        public static int Run(string[] a)
        {
            outFile = a[a.Length - 1];
            try { File.WriteAllText(outFile, "", Encoding.UTF8); } catch { }
            try
            {
                switch (a[0])
                {
                    case "cpu": Cpu(int.Parse(a[1])); break;
                    case "gpu": Gpu(int.Parse(a[1]), int.Parse(a[2])); break;
                    case "mem": Mem(); break;
                    case "disk": Disk(); break;
                    default: Put("err|неизвестный тест"); return 1;
                }
                Put("done");
                return 0;
            }
            catch (Exception ex) { Put("err|" + ex.Message); return 1; }
        }

        // =====================================================================
        // Процессор: сначала одно ядро (8 с), потом все потоки до конца времени. Счёт — «единиц работы» в секунду.
        // =====================================================================
        static long sink;
        static long Work()   // одна «единица»: смесь вычислений с плавающей точкой и целочисленных — как в играх
        {
            double x = 1.0001, y = 0.5; long h = 1469598103934665603;
            for (int i = 0; i < 20000; i++)
            {
                x = x * 1.0000001 + y / (x + 1.5); y = Math.Sqrt(y + i * 0.25) - Math.Floor(y);
                h = (h ^ i) * 1099511628211; h ^= h >> 29;
            }
            return h ^ (long)(x * 1000) ^ (long)(y * 1000);
        }

        static void Cpu(int seconds)
        {
            Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;   // окно и мышь остаются отзывчивыми
            int threads = Environment.ProcessorCount;
            // 1) одно ядро
            Put("p|Одно ядро");
            long units = 0; var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 8000) { sink ^= Work(); units++; }
            double single = units / sw.Elapsed.TotalSeconds;
            Put("v|cpu1|" + F(single));
            // 2) все потоки: каждую секунду — сколько сделано
            Put("p|Все ядра (" + threads + " потоков)");
            long total = 0; bool stop = false;
            var ts = new List<Thread>();
            for (int i = 0; i < threads; i++)
            {
                var t = new Thread(() => { long local = 0; while (!Volatile.Read(ref stop)) { local ^= Work(); Interlocked.Increment(ref total); } Interlocked.Exchange(ref sink, local); }) { IsBackground = true };
                t.Start(); ts.Add(t);
            }
            var start = Stopwatch.StartNew(); long prev = 0; var per = new List<double>();
            int multiSec = Math.Max(10, seconds - 8);
            for (int s = 1; s <= multiSec; s++)
            {
                while (start.ElapsedMilliseconds < s * 1000) Thread.Sleep(20);
                long now = Interlocked.Read(ref total); per.Add(now - prev); prev = now;
                Put("s|" + s + "|" + F(per[per.Count - 1]));
            }
            Volatile.Write(ref stop, true);
            foreach (var t in ts) t.Join(2000);
            Put("v|cpuN|" + F(per.Skip(2).DefaultIfEmpty(per.Average()).Average()));   // первые 2 с — разгон, не считаем
        }

        // =====================================================================
        // Видеокарта: на весь экран — тяжёлая 3D-сцена на ДИСКРЕТНОЙ видеокарте в 720p или 1080p,
        // в углу — FPS, температура, загрузка, частота и мощность, внизу — график. Esc — остановить.
        // =====================================================================
        static void Gpu(int res, int seconds)
        {
            int bw = res >= 1080 ? 1920 : 1280, bh = res >= 1080 ? 1080 : 720;
            var screen = new TestScreen("Тест видеокарты · " + bh + "p", "Подготовка…", true);
            screen.Graph.Add(new TestScreen.Series { Name = "GPU °C", Col = TestScreen.Hex("#FF5D62"), Max = 100, Unit = "°" });
            screen.Graph.Add(new TestScreen.Series { Name = "Загрузка", Col = TestScreen.Hex(Theme.P.Accent), Max = 100, Unit = "%" });
            screen.Graph.Add(new TestScreen.Series { Name = "FPS", Col = TestScreen.Hex("#F2F4F8"), Max = 200, Unit = "" });
            Exception fail = null;
            screen.Shown += (s, e) => new Thread(() =>
            {
                try { GpuLoop(screen, bw, bh, seconds); } catch (Exception ex) { fail = ex; }
                try { screen.BeginInvoke(new Action(screen.Close)); } catch { }
            }) { IsBackground = true }.Start();
            WF.Application.Run(screen);
            if (fail != null) throw fail;
            if (screen.Stopped && !finished) throw new Exception("тест остановлен (Esc)");
        }
        static volatile bool finished;

        static void GpuLoop(TestScreen screen, int bw, int bh, int seconds)
        {
            IntPtr hwnd = IntPtr.Zero;
            screen.Invoke(new Action(() => hwnd = screen.Canvas.Handle));
            using (var scene = new D3DScene(hwnd, bw, bh, true, Scenes.Stress))
            {
                Put("v|gpuname|" + (scene.AdapterName ?? "?"));
                screen.Subtitle((scene.AdapterName ?? "Видеокарта") + " · " + bh + "p");
                Agent.TryQuiet();
                // датчики раз в секунду — в отдельном потоке
                bool stop = false;
                double fpsNow = 0;
                var sensors = new Thread(() =>
                {
                    while (!stop)
                    {
                        try
                        {
                            var g = Nvml.Read();
                            if (g.Temp > 0) { screen.Line("Температура", g.Temp + " °C", TestScreen.Hex(g.Temp >= 87 ? "#FF5D62" : g.Temp >= 80 ? "#FFC457" : Theme.P.Text)); screen.Sample("GPU °C", g.Temp); }
                            if (g.Load >= 0) { screen.Line("Загрузка", g.Load + " %"); screen.Sample("Загрузка", g.Load); }
                            if (g.Mhz > 0) screen.Line("Частота", g.Mhz + " МГц");
                            if (g.Watts >= 0) screen.Line("Мощность", g.Watts + " Вт");
                            var a = (Agent.Connected ? Agent.Send("SENSORS") ?? "" : "").Split(';'); int ct;
                            if (a.Length > 0 && int.TryParse(a[0], out ct)) screen.Line("Процессор", ct + " °C");
                        }
                        catch { }
                        screen.Sample("FPS", fpsNow);
                        Thread.Sleep(1000);
                    }
                }) { IsBackground = true };
                sensors.Start();

                Put("p|Видеокарта, " + bh + "p");
                var sw = Stopwatch.StartNew(); int frames = 0, sec = 1; var per = new List<double>(); double lastMark = 0;
                try
                {
                    while (sec <= seconds && !screen.Stopped)
                    {
                        scene.Draw((float)sw.Elapsed.TotalSeconds);
                        scene.Present();
                        frames++;
                        double t = sw.Elapsed.TotalSeconds;
                        if (t >= sec)
                        {
                            double fps = frames / (t - lastMark);
                            per.Add(fps); fpsNow = fps; Put("s|" + sec + "|" + F(fps));
                            screen.Line("FPS", ((int)Math.Round(fps)).ToString(), TestScreen.Hex(Theme.P.Accent));
                            screen.Line("Осталось", (seconds - sec) + " с");
                            frames = 0; lastMark = t; sec++;
                        }
                    }
                }
                finally { stop = true; }
                if (per.Count == 0) return;
                Put("v|gpufps|" + F(per.Skip(3).DefaultIfEmpty(per.Average()).Average()));   // первые 3 с — разгон и компиляция
                Put("v|gpures|" + bh);
                finished = sec > seconds;
            }
        }

        // =====================================================================
        // Память: скорость копирования (ГБ/с) и задержка случайного доступа (нс).
        // =====================================================================
        [StructLayout(LayoutKind.Sequential)] class MemStatus { public uint len = 64, load; public ulong total, avail, tp, ap, tv, av, ae; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] MemStatus m);

        static void Mem()
        {
            var ms = new MemStatus(); GlobalMemoryStatusEx(ms);
            long avail = (long)ms.avail;
            int mb = (int)Math.Max(64, Math.Min(512, avail / 4 / (1024 * 1024)));   // не больше четверти свободной памяти — без подкачки
            Put("p|Скорость памяти (" + mb * 2 + " МБ)");
            var a = new byte[mb * 1024L * 1024]; var b = new byte[a.Length];
            new Random(1).NextBytes(a);
            int threads = Math.Min(Environment.ProcessorCount, 8); int chunk = a.Length / threads;
            Buffer.BlockCopy(a, 0, b, 0, a.Length);   // разогрев: страницы памяти выделены
            long bytes = 0; var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 3000)
            {
                Parallel(threads, i => Buffer.BlockCopy(a, i * chunk, b, i * chunk, chunk));
                Parallel(threads, i => Buffer.BlockCopy(b, i * chunk, a, i * chunk, chunk));
                bytes += 2L * chunk * threads;
            }
            Put("v|memcopy|" + F(bytes / sw.Elapsed.TotalSeconds / 1e9));   // скопировано ГБ/с (чтение + запись одновременно)
            a = b = null; GC.Collect();

            Put("p|Задержка памяти");
            int n = 32 * 1024 * 1024;   // 128 МБ — больше любого кэша процессора
            var next = new int[n]; var order = Enumerable.Range(0, n).ToArray(); var rnd = new Random(7);
            for (int i = n - 1; i > 0; i--) { int j = rnd.Next(i + 1); int t = order[i]; order[i] = order[j]; order[j] = t; }
            for (int i = 0; i < n; i++) next[order[i]] = order[(i + 1) % n];
            int p = 0; const int steps = 20000000; sw.Restart();
            for (int i = 0; i < steps; i++) p = next[p];
            Put("v|memlat|" + F(sw.Elapsed.TotalMilliseconds * 1e6 / steps) + "|" + p % 2);
        }

        static void Parallel(int n, Action<int> f)
        {
            var ts = new Thread[n];
            for (int i = 0; i < n; i++) { int k = i; ts[i] = new Thread(() => f(k)); ts[i].Start(); }
            foreach (var t in ts) t.Join();
        }

        // =====================================================================
        // Диск (системный): последовательная запись и чтение мимо кэша Windows, случайное чтение блоками 4 КБ.
        // =====================================================================
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr tmpl);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(Microsoft.Win32.SafeHandles.SafeFileHandle h, IntPtr buf, int len, out int written, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadFile(Microsoft.Win32.SafeHandles.SafeFileHandle h, IntPtr buf, int len, out int read, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetFilePointerEx(Microsoft.Win32.SafeHandles.SafeFileHandle h, long dist, out long np, int method);
        [DllImport("kernel32.dll")] static extern IntPtr VirtualAlloc(IntPtr a, UIntPtr size, uint type, uint prot);
        [DllImport("kernel32.dll")] static extern bool VirtualFree(IntPtr a, UIntPtr size, uint type);
        const uint NO_BUFFERING = 0x20000000, WRITE_THROUGH = 0x80000000, DELETE_ON_CLOSE = 0x04000000;

        static void Disk()
        {
            string dir = Path.GetTempPath();
            var drive = new DriveInfo(Path.GetPathRoot(dir));
            long free = drive.AvailableFreeSpace;
            if (free < 1024L * 1024 * 1024) throw new Exception("на диске " + drive.Name + " меньше 1 ГБ свободного места — тест диска пропущен");
            long size = free > 8L * 1024 * 1024 * 1024 ? 1024L * 1024 * 1024 : 256L * 1024 * 1024;   // 1 ГБ (или 256 МБ, если места мало)
            Put("v|diskdrive|" + drive.Name.TrimEnd('\\'));
            string file = Path.Combine(dir, "GulaFast-disktest-" + Process.GetCurrentProcess().Id + ".tmp");
            const int block = 4 * 1024 * 1024;
            IntPtr buf = VirtualAlloc(IntPtr.Zero, (UIntPtr)block, 0x3000, 0x04);   // выровнено по странице — нужно для работы мимо кэша
            try
            {
                var rnd = new byte[block]; new Random(3).NextBytes(rnd); Marshal.Copy(rnd, 0, buf, block);   // случайные данные — диск не сожмёт
                // запись
                Put("p|Диск: запись " + size / (1024 * 1024) + " МБ");
                var sw = Stopwatch.StartNew();
                using (var h = CreateFileW(file, 0xC0000000, 0, IntPtr.Zero, 2 /* CREATE_ALWAYS */, NO_BUFFERING | WRITE_THROUGH, IntPtr.Zero))
                {
                    if (h.IsInvalid) throw new Exception("не удалось создать тестовый файл");
                    for (long done = 0; done < size; done += block) { int w; if (!WriteFile(h, buf, block, out w, IntPtr.Zero)) throw new Exception("ошибка записи"); }
                }
                Put("v|diskwrite|" + F(size / sw.Elapsed.TotalSeconds / 1048576));
                // чтение
                Put("p|Диск: чтение");
                sw.Restart();
                using (var h = CreateFileW(file, 0x80000000, 1, IntPtr.Zero, 3, NO_BUFFERING, IntPtr.Zero))
                {
                    if (h.IsInvalid) throw new Exception("не удалось открыть тестовый файл");
                    for (long done = 0; done < size; done += block) { int r; if (!ReadFile(h, buf, block, out r, IntPtr.Zero) || r == 0) break; }
                }
                Put("v|diskread|" + F(size / sw.Elapsed.TotalSeconds / 1048576));
                // случайное чтение 4 КБ (так грузятся игры и Windows)
                Put("p|Диск: случайное чтение");
                long ops = 0; var r2 = new Random(5); sw.Restart();
                using (var h = CreateFileW(file, 0x80000000, 1, IntPtr.Zero, 3, NO_BUFFERING | DELETE_ON_CLOSE, IntPtr.Zero))
                {
                    long blocks4k = size / 4096;
                    while (sw.ElapsedMilliseconds < 4000)
                    {
                        long np; SetFilePointerEx(h, (long)(r2.NextDouble() * blocks4k) * 4096, out np, 0);
                        int r; if (!ReadFile(h, buf, 4096, out r, IntPtr.Zero)) break;
                        ops++;
                    }
                }
                Put("v|disk4k|" + F(ops / sw.Elapsed.TotalSeconds));
            }
            finally
            {
                VirtualFree(buf, UIntPtr.Zero, 0x8000);
                try { if (File.Exists(file)) File.Delete(file); } catch { }
            }
        }
    }
}
