// GameBoost — нагрузочные тесты для вкладки «Тест ПК». Каждый тест — отдельный процесс «GameBoost.exe --pctest <тест> …»:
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
        // Видеокарта: окно DirectX 11 на ДИСКРЕТНОЙ видеокарте, тяжёлый пиксельный шейдер в 720p или 1080p.
        // =====================================================================
        [StructLayout(LayoutKind.Sequential)]
        struct SwapChainDesc
        {
            public uint Width, Height, RefNum, RefDen, Format, Scanline, Scaling;
            public uint SampleCount, SampleQuality, Usage, BufferCount;
            public IntPtr Window; public int Windowed; public uint SwapEffect, Flags;
        }
        [StructLayout(LayoutKind.Sequential)] struct BufferDesc { public uint ByteWidth, Usage, BindFlags, CPUAccessFlags, MiscFlags, StructureByteStride; }
        [StructLayout(LayoutKind.Sequential)] struct Viewport { public float X, Y, W, H, MinD, MaxD; }

        [DllImport("d3d11.dll")]
        static extern int D3D11CreateDeviceAndSwapChain(IntPtr adapter, int driverType, IntPtr software, uint flags, IntPtr levels, uint nLevels, uint sdk,
            ref SwapChainDesc desc, out IntPtr swapChain, out IntPtr device, out int level, out IntPtr context);
        [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)]
        static extern int D3DCompile(byte[] src, UIntPtr size, string name, IntPtr defines, IntPtr include, string entry, string target, uint f1, uint f2, out IntPtr code, out IntPtr errors);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int PresentFn(IntPtr sc, uint sync, uint flags);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetBufferFn(IntPtr sc, uint i, ref Guid riid, out IntPtr surf);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateRtvFn(IntPtr dev, IntPtr res, IntPtr desc, out IntPtr rtv);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateBufferFn(IntPtr dev, ref BufferDesc d, IntPtr init, out IntPtr buf);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateShaderFn(IntPtr dev, IntPtr code, UIntPtr len, IntPtr linkage, out IntPtr shader);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void SetShaderFn(IntPtr ctx, IntPtr shader, IntPtr inst, uint n);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void DrawFn(IntPtr ctx, uint count, uint start);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void SetCbFn(IntPtr ctx, uint slot, uint n, IntPtr[] bufs);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void TopologyFn(IntPtr ctx, uint topo);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void SetRtFn(IntPtr ctx, uint n, IntPtr[] rtvs, IntPtr dsv);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void ViewportsFn(IntPtr ctx, uint n, Viewport[] vp);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void UpdateFn(IntPtr ctx, IntPtr res, uint sub, IntPtr box, float[] data, uint row, uint depth);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr BlobPtrFn(IntPtr blob);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate UIntPtr BlobSizeFn(IntPtr blob);

        static T Fn<T>(IntPtr obj, int index) where T : class
        {
            return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj), index * IntPtr.Size), typeof(T)) as T;
        }

        // Пиксельный шейдер «живой туман»: много слоёв шума на каждый пиксель — нагружает вычислительные блоки видеокарты.
        const string Hlsl = @"
cbuffer C : register(b0) { float T; float W; float H; float P; };
float4 VS(uint id : SV_VertexID) : SV_Position { float2 p = float2((id << 1) & 2, id & 2); return float4(p * float2(2, -2) + float2(-1, 1), 0, 1); }
float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float noise(float2 p) { float2 i = floor(p), f = frac(p); float2 u = f * f * (3 - 2 * f);
  return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x), lerp(hash(i + float2(0, 1)), hash(i + 1), u.x), u.y); }
float fbm(float2 p) { float v = 0, a = 0.5; [loop] for (int i = 0; i < 8; i++) { v += a * noise(p); p = p * 2.03 + float2(1.7, 9.2); a *= 0.5; } return v; }
float4 PS(float4 pos : SV_Position) : SV_Target {
  float2 uv = pos.xy / H;
  float2 q = float2(fbm(uv * 3 + T * 0.1), fbm(uv * 3 + 5.2));
  float2 r = float2(fbm(uv * 3 + 4 * q + float2(1.7, 9.2) + T * 0.15), fbm(uv * 3 + 4 * q + float2(8.3, 2.8) + T * 0.126));
  float f = fbm(uv * 3 + 4 * r);
  float acc = 0; [loop] for (int k = 0; k < ITER; k++) acc += fbm(uv * (4 + k * 0.37) + r * k + T * 0.05);
  float3 col = lerp(float3(0.10, 0.62, 0.36), float3(0.03, 0.06, 0.12), saturate(f * f * 2));
  col = lerp(col, float3(0.30, 0.92, 0.60), saturate(length(q) * 0.6));
  col *= 0.75 + 0.25 * frac(acc);
  return float4(col, 1);
}";
        public const int GpuIter = 10;

        static IntPtr Compile(string src, string entry, string target)
        {
            IntPtr code, err;
            var b = Encoding.ASCII.GetBytes(src);
            int hr = D3DCompile(b, (UIntPtr)b.Length, "gb", IntPtr.Zero, IntPtr.Zero, entry, target, 1u << 15 /* OPTIMIZATION_LEVEL3 */, 0, out code, out err);
            if (hr < 0)
            {
                string msg = err != IntPtr.Zero ? Marshal.PtrToStringAnsi(Fn<BlobPtrFn>(err, 3)(err)) : "0x" + hr.ToString("X8");
                throw new Exception("шейдер не собрался: " + msg);
            }
            return code;
        }

        static void Gpu(int res, int seconds)
        {
            int bw = res >= 1080 ? 1920 : 1280, bh = res >= 1080 ? 1080 : 720;
            var form = new WF.Form { Text = "GameBoost — тест видеокарты " + bh + "p", ClientSize = new System.Drawing.Size(960, 540), StartPosition = WF.FormStartPosition.CenterScreen,
                FormBorderStyle = WF.FormBorderStyle.FixedSingle, MaximizeBox = false, BackColor = System.Drawing.Color.Black, TopMost = true };
            Exception fail = null;
            form.Shown += (s, e) => new Thread(() =>
            {
                try { GpuLoop(form.Handle, bw, bh, seconds); } catch (Exception ex) { fail = ex; }
                try { form.BeginInvoke(new Action(form.Close)); } catch { }
            }) { IsBackground = true }.Start();
            WF.Application.Run(form);
            if (fail != null) throw fail;
        }

        static void GpuLoop(IntPtr hwnd, int bw, int bh, int seconds)
        {
            // дискретная видеокарта (в ноутбуках иначе тест ушёл бы на встроенную Intel)
            var ads = Hardware.Adapters(true);
            var pick = ads.OrderByDescending(a => a.Discrete).ThenByDescending(a => a.VramMb).FirstOrDefault();
            foreach (var a in ads) if (a != pick) Hardware.Release(a.Ptr);
            Put("v|gpuname|" + (pick != null ? Hardware.CleanGpu(pick.Name) : "?"));

            var desc = new SwapChainDesc { Width = (uint)bw, Height = (uint)bh, Format = 28, SampleCount = 1, Usage = 0x20, BufferCount = 1, Window = hwnd, Windowed = 1, SwapEffect = 0 };
            IntPtr sc, dev, ctx; int lvl;
            int hr = pick != null
                ? D3D11CreateDeviceAndSwapChain(pick.Ptr, 0 /* UNKNOWN — с явной видеокартой */, IntPtr.Zero, 0, IntPtr.Zero, 0, 7, ref desc, out sc, out dev, out lvl, out ctx)
                : D3D11CreateDeviceAndSwapChain(IntPtr.Zero, 1, IntPtr.Zero, 0, IntPtr.Zero, 0, 7, ref desc, out sc, out dev, out lvl, out ctx);
            if (pick != null) Hardware.Release(pick.Ptr);
            if (hr < 0) throw new Exception("не удалось запустить DirectX 11 (0x" + hr.ToString("X8") + ")");

            var objs = new List<IntPtr> { ctx, sc, dev };
            try
            {
                IntPtr tex, rtv;
                var iidTex = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
                if (Fn<GetBufferFn>(sc, 9)(sc, 0, ref iidTex, out tex) < 0) throw new Exception("нет буфера кадра");
                objs.Add(tex);
                if (Fn<CreateRtvFn>(dev, 9)(dev, tex, IntPtr.Zero, out rtv) < 0) throw new Exception("нет цели рендера");
                objs.Add(rtv);

                var src = Hlsl.Replace("ITER", GpuIter.ToString());
                IntPtr vsb = Compile(src, "VS", "vs_5_0"), psb = Compile(src, "PS", "ps_5_0");
                objs.Add(vsb); objs.Add(psb);
                IntPtr vs, ps;
                if (Fn<CreateShaderFn>(dev, 12)(dev, Fn<BlobPtrFn>(vsb, 3)(vsb), Fn<BlobSizeFn>(vsb, 4)(vsb), IntPtr.Zero, out vs) < 0) throw new Exception("вершинный шейдер");
                objs.Add(vs);
                if (Fn<CreateShaderFn>(dev, 15)(dev, Fn<BlobPtrFn>(psb, 3)(psb), Fn<BlobSizeFn>(psb, 4)(psb), IntPtr.Zero, out ps) < 0) throw new Exception("пиксельный шейдер");
                objs.Add(ps);
                var bd = new BufferDesc { ByteWidth = 16, Usage = 0, BindFlags = 4 /* CONSTANT_BUFFER */ };
                IntPtr cb;
                if (Fn<CreateBufferFn>(dev, 3)(dev, ref bd, IntPtr.Zero, out cb) < 0) throw new Exception("буфер констант");
                objs.Add(cb);

                var present = Fn<PresentFn>(sc, 8);
                var setVs = Fn<SetShaderFn>(ctx, 11); var setPs = Fn<SetShaderFn>(ctx, 9);
                var draw = Fn<DrawFn>(ctx, 13); var setCb = Fn<SetCbFn>(ctx, 16); var topo = Fn<TopologyFn>(ctx, 24);
                var setRt = Fn<SetRtFn>(ctx, 33); var vp = Fn<ViewportsFn>(ctx, 44); var upd = Fn<UpdateFn>(ctx, 48);

                setVs(ctx, vs, IntPtr.Zero, 0); setPs(ctx, ps, IntPtr.Zero, 0);
                topo(ctx, 4 /* TRIANGLELIST */);
                setRt(ctx, 1, new[] { rtv }, IntPtr.Zero);
                vp(ctx, 1, new[] { new Viewport { W = bw, H = bh, MaxD = 1 } });
                setCb(ctx, 0, 1, new[] { cb });

                Put("p|Видеокарта, " + bh + "p");
                var sw = Stopwatch.StartNew(); int frames = 0, sec = 1; var per = new List<double>();
                double lastMark = 0;
                while (sec <= seconds)
                {
                    upd(ctx, cb, 0, IntPtr.Zero, new[] { (float)sw.Elapsed.TotalSeconds, bw, bh, 0f }, 0, 0);
                    draw(ctx, 3, 0);
                    present(sc, 0, 0);
                    frames++;
                    double t = sw.Elapsed.TotalSeconds;
                    if (t >= sec)
                    {
                        double fps = frames / (t - lastMark);
                        per.Add(fps); Put("s|" + sec + "|" + F(fps));
                        frames = 0; lastMark = t; sec++;
                    }
                }
                Put("v|gpufps|" + F(per.Skip(3).DefaultIfEmpty(per.Average()).Average()));   // первые 3 с — разгон и компиляция
                Put("v|gpures|" + bh);
            }
            finally { for (int i = objs.Count - 1; i >= 0; i--) Hardware.Release(objs[i]); }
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
            string file = Path.Combine(dir, "GameBoost-disktest-" + Process.GetCurrentProcess().Id + ".tmp");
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
