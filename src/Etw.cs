// GameBoost — счётчик FPS через ETW (событие Present провайдера Microsoft-Windows-DXGI).
// Так же работают PresentMon и встроенные счётчики: в игру ничего не внедряется.
// Требует прав администратора — работает внутри помощника (Agent).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace GameBoost
{
    static class Etw
    {
        const string SessionName = "GameBoost-FPS";
        static readonly Guid DxgiProvider = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
        static readonly Guid D3D9Provider = new Guid("783ACA0A-790E-4D7F-8451-AA850511C6B9");
        const ushort PresentStart = 42, PresentMpoStart = 55, D3D9PresentStart = 1;
        const uint DXGI_PRESENT_TEST = 0x1;   // «пробный» Present: игра проверяет, видно ли окно, кадр не выводится

        // ---- WinAPI ----
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern uint StartTrace(out ulong handle, string name, IntPtr props);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern uint ControlTrace(ulong handle, string name, IntPtr props, uint code);
        [DllImport("advapi32.dll")] static extern uint EnableTraceEx2(ulong handle, ref Guid provider, uint control, byte level, ulong any, ulong all, uint timeout, IntPtr param);
        [DllImport("advapi32.dll")] static extern ulong OpenTraceW(IntPtr logfile);
        [DllImport("advapi32.dll")] static extern uint ProcessTrace(ulong[] handles, uint count, IntPtr start, IntPtr end);
        [DllImport("advapi32.dll")] static extern uint CloseTrace(ulong handle);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void RecordCallback(IntPtr record);

        // EVENT_TRACE_PROPERTIES (x64): WNODE_HEADER 48 + 72 = 120 байт
        const int PropsSize = 120, PropsTotal = PropsSize + 2 * 1024;
        // EVENT_TRACE_LOGFILEW (x64) = 448 байт
        const int LogfileSize = 448;

        static ulong session, trace;
        static RecordCallback cb;           // держим ссылку, чтобы сборщик мусора не удалил
        static Thread worker;
        static volatile bool running;
        public static string Error;

        // Кадры по процессам и их «цепочкам показа» (swapchain): у игры бывает несколько окон/цепочек
        // (лаунчер, видео-заставка, второе окно) — FPS считаем только у главной, как Fraps считает у перехваченной.
        class Chain { public long Sc; public readonly Queue<long> T = new Queue<long>(); public long Last; }
        static readonly Dictionary<int, List<Chain>> frames = new Dictionary<int, List<Chain>>();
        static readonly object fl = new object();
        const long Sec = 10000000;          // 1 с в 100-нс единицах
        const long Keep = 10 * Sec;         // для 1% low храним 10 секунд кадров

        static IntPtr Props()
        {
            var p = Marshal.AllocHGlobal(PropsTotal);
            for (int i = 0; i < PropsTotal; i++) Marshal.WriteByte(p, i, 0);
            Marshal.WriteInt32(p, 0, PropsTotal);            // Wnode.BufferSize
            Marshal.WriteInt32(p, 40, 1);                     // Wnode.ClientContext = QPC
            Marshal.WriteInt32(p, 44, 0x00020000);            // Wnode.Flags = WNODE_FLAG_TRACED_GUID
            Marshal.WriteInt32(p, 48, 64);                    // BufferSize, КБ
            Marshal.WriteInt32(p, 52, 4);                     // MinimumBuffers
            Marshal.WriteInt32(p, 56, 32);                    // MaximumBuffers
            Marshal.WriteInt32(p, 64, 0x00000100);            // LogFileMode = EVENT_TRACE_REAL_TIME_MODE
            Marshal.WriteInt32(p, 68, 1);                     // FlushTimer = 1 с
            Marshal.WriteInt32(p, 116, PropsSize);            // LoggerNameOffset
            return p;
        }

        public static void StopSession()
        {
            var p = Props();
            try { ControlTrace(0, SessionName, p, 1 /* STOP */); } catch { }
            finally { Marshal.FreeHGlobal(p); }
        }

        /// Запустить (один раз). Возвращает true, если сессия работает.
        public static bool Ensure()
        {
            if (running) return true;
            if (IntPtr.Size != 8) { Error = "нужна 64-битная Windows"; return false; }
            lock (fl)
            {
                if (running) return true;
                StopSession();   // остаток от прошлого запуска
                var p = Props();
                uint r = StartTrace(out session, SessionName, p);
                Marshal.FreeHGlobal(p);
                if (r != 0) { Error = "StartTrace " + r; return false; }
                var g = DxgiProvider;
                r = EnableTraceEx2(session, ref g, 1 /* ENABLE */, 4 /* INFO */, ulong.MaxValue, 0, 0, IntPtr.Zero);
                if (r != 0) { Error = "EnableTrace " + r; StopSession(); return false; }
                var g9 = D3D9Provider;   // старые игры на DirectX 9 (Fraps их тоже считал); если не включится — не страшно
                EnableTraceEx2(session, ref g9, 1, 4, ulong.MaxValue, 0, 0, IntPtr.Zero);

                cb = OnEvent;
                var lf = Marshal.AllocHGlobal(LogfileSize);
                for (int i = 0; i < LogfileSize; i++) Marshal.WriteByte(lf, i, 0);
                var name = Marshal.StringToHGlobalUni(SessionName);
                Marshal.WriteIntPtr(lf, 8, name);                                    // LoggerName
                Marshal.WriteInt32(lf, 28, 0x00000100 | 0x10000000);                 // PROCESS_TRACE_MODE_REAL_TIME | EVENT_RECORD
                Marshal.WriteIntPtr(lf, 424, Marshal.GetFunctionPointerForDelegate(cb)); // EventRecordCallback
                trace = OpenTraceW(lf);
                if (trace == ulong.MaxValue) { Error = "OpenTrace " + Marshal.GetLastWin32Error(); StopSession(); return false; }
                running = true;
                worker = new Thread(() =>
                {
                    try { uint pr = ProcessTrace(new[] { trace }, 1, IntPtr.Zero, IntPtr.Zero); Error = "ProcessTrace завершился: " + pr; }
                    catch (Exception ex) { Error = "ProcessTrace: " + ex.Message; }
                    running = false;
                }) { IsBackground = true, Name = "ETW" };
                worker.Start();
                AppDomain.CurrentDomain.ProcessExit += (s, e) => Shutdown();
                return true;
            }
        }

        public static void Shutdown()
        {
            if (!running) { return; }
            running = false;
            try { CloseTrace(trace); } catch { }
            StopSession();
        }

        // Отметки времени приходят либо в тиках QPC, либо в системном времени — определяем по первому событию
        // и приводим всё к 100-нс единицам в той же шкале, что и Now().
        static int clock;   // 0 — ещё не знаем, 1 — QPC, 2 — системное время
        static long To100ns(long raw)
        {
            if (clock == 0)
            {
                long q = System.Diagnostics.Stopwatch.GetTimestamp(), f = DateTime.UtcNow.ToFileTimeUtc();
                clock = Math.Abs(raw - q) < Math.Abs(raw - f) ? 1 : 2;
            }
            return clock == 1 ? (long)(raw * (10000000.0 / System.Diagnostics.Stopwatch.Frequency)) : raw;
        }
        static long Now()
        {
            return clock == 2 ? DateTime.UtcNow.ToFileTimeUtc() : (long)(System.Diagnostics.Stopwatch.GetTimestamp() * (10000000.0 / System.Diagnostics.Stopwatch.Frequency));
        }

        static long total;
        static readonly Dictionary<string, int> seenIds = new Dictionary<string, int>();

        static void OnEvent(IntPtr rec)
        {
            // EVENT_HEADER: ProcessId @12, TimeStamp @16, ProviderId @24, EventDescriptor.Id @40
            Interlocked.Increment(ref total);
            ushort id = (ushort)Marshal.ReadInt16(rec, 40);
            if (diag)
            {
                var gb0 = new byte[16]; Marshal.Copy(rec + 24, gb0, 0, 16);
                var key = new Guid(gb0).ToString().Substring(0, 8) + "#" + id;
                lock (seenIds) { int n; seenIds.TryGetValue(key, out n); seenIds[key] = n + 1; }
            }
            bool dxgi = id == PresentStart || id == PresentMpoStart, d3d9 = id == D3D9PresentStart;
            if (!dxgi && !d3d9) return;
            // GUID провайдера сравниваем двумя числами — без выделения памяти на каждый кадр
            long lo = Marshal.ReadInt64(rec, 24), hi = Marshal.ReadInt64(rec, 32);
            if (dxgi ? (lo != DxgiLo || hi != DxgiHi) : (lo != D9Lo || hi != D9Hi)) return;

            // данные события (EVENT_RECORD: UserDataLength @86, UserData @96): указатель на swapchain, затем Flags
            long sc = 0;
            int len = Marshal.ReadInt16(rec, 86);
            IntPtr ud = Marshal.ReadIntPtr(rec, 96);
            if (ud != IntPtr.Zero && len >= 8)
            {
                sc = Marshal.ReadInt64(ud, 0);
                if (dxgi && len >= 12 && ((uint)Marshal.ReadInt32(ud, 8) & DXGI_PRESENT_TEST) != 0) return;   // кадр не выводится — не считаем
            }
            Add(Marshal.ReadInt32(rec, 12), sc, To100ns(Marshal.ReadInt64(rec, 16)));
        }

        static void Add(int pid, long sc, long ts)
        {
            lock (fl)
            {
                List<Chain> l;
                if (!frames.TryGetValue(pid, out l)) { l = new List<Chain>(); frames[pid] = l; }
                Chain c = null;
                for (int i = 0; i < l.Count; i++) if (l[i].Sc == sc) { c = l[i]; break; }
                if (c == null) { c = new Chain { Sc = sc }; l.Add(c); }
                c.T.Enqueue(ts); c.Last = ts;
                while (c.T.Count > 0 && ts - c.T.Peek() > Keep) c.T.Dequeue();
            }
        }

        static readonly long DxgiLo = BitConverter.ToInt64(DxgiProvider.ToByteArray(), 0), DxgiHi = BitConverter.ToInt64(DxgiProvider.ToByteArray(), 8);
        static readonly long D9Lo = BitConverter.ToInt64(D3D9Provider.ToByteArray(), 0), D9Hi = BitConverter.ToInt64(D3D9Provider.ToByteArray(), 8);

        // Как в Fraps: цифры обновляются раз в секунду, а не скачут на каждом опросе оверлея
        class Shown { public long At; public string Text; }
        static readonly Dictionary<int, Shown> shown = new Dictionary<int, Shown>();

        /// "fps;1%low;время кадра мс" для процесса или пусто, если кадров нет.
        public static string Stats(int pid)
        {
            if (!Ensure()) return "";
            long now = Now();
            long[] t;
            lock (fl)
            {
                // убрать молчащие процессы и цепочки
                foreach (var k in frames.Keys.ToList())
                {
                    frames[k].RemoveAll(c => c.T.Count == 0 || now - c.Last > 3 * Sec);
                    if (frames[k].Count == 0) { frames.Remove(k); shown.Remove(k); }
                }
                Shown s;
                if (shown.TryGetValue(pid, out s) && now - s.At < Sec && frames.ContainsKey(pid)) return s.Text;
                List<Chain> l;
                if (!frames.TryGetValue(pid, out l)) return "";
                // главная цепочка — та, что показала больше всего кадров за последнюю секунду
                var main = l.OrderByDescending(c => c.T.Count(x => c.Last - x <= Sec)).First();
                t = main.T.ToArray();
            }
            if (t.Length < 3 || now - t[t.Length - 1] > 25000000) return "";   // кадров не было 2,5 с — игра на паузе/свёрнута
            var text = Compute(t, now);
            lock (fl) shown[pid] = new Shown { At = now, Text = text };
            return text;
        }

        /// Расчёт по времени кадров (моменты вызова Present, 100-нс единицы, по возрастанию). Отдельно — чтобы проверять на синтетике.
        ///   FPS        — кадров за последнюю секунду, точно: число интервалов / их суммарная длительность
        ///                (без ошибки ±1 кадр, когда граница секунды попадает между кадрами);
        ///   кадр, мс   — среднее время кадра за ту же секунду;
        ///   1% low     — FPS по самым медленным 1% кадров за последние 10 секунд (среднее их времени, не одна точка).
        internal static string Compute(long[] t, long now)
        {
            long end = Math.Min(now, t[t.Length - 1]);
            int i0 = t.Length - 1;
            while (i0 > 0 && end - t[i0 - 1] < Sec) i0--;         // первый кадр, попавший в последнюю секунду
            if (i0 > 0) i0--;                                       // интервал, пересекающий начало секунды, тоже считается
            int n = t.Length - 1 - i0;
            double span = (t[t.Length - 1] - t[i0]) / 10000.0;      // мс
            double ft = n > 0 ? span / n : 0;
            double fps = ft > 0 ? 1000.0 / ft : 0;

            var d = new double[t.Length - 1];
            for (int i = 1; i < t.Length; i++) d[i - 1] = (t[i] - t[i - 1]) / 10000.0;
            Array.Sort(d);
            int k = Math.Max(1, d.Length / 100);
            double slow = 0; for (int i = d.Length - k; i < d.Length; i++) slow += d[i];
            slow /= k;
            double low = slow > 0 ? Math.Min(fps, 1000.0 / slow) : 0;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0};{1:0};{2:0.0}", fps, low, ft);
        }

        /// Проверка расчёта на искусственных кадрах (без ETW и прав администратора). Возвращает журнал; fails — число ошибок.
        public static string SelfCheck(out int fails)
        {
            var sb = new System.Text.StringBuilder(); int f = 0;
            Func<double[], long[]> build = ms =>
            {
                var r = new long[ms.Length + 1]; long x = 1000 * Sec;
                r[0] = x; for (int i = 0; i < ms.Length; i++) { x += (long)Math.Round(ms[i] * 10000); r[i + 1] = x; }
                return r;
            };
            Action<string, double[], double, double, double> check = (name, ms, eFps, eLow, eFt) =>
            {
                var t = build(ms);
                var p = Compute(t, t[t.Length - 1]).Split(';');
                double fps = double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), low = double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), ft = double.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture);
                bool ok = Math.Abs(fps - eFps) <= 1 && Math.Abs(low - eLow) <= 1 && Math.Abs(ft - eFt) <= 0.15;
                if (!ok) f++;
                sb.AppendLine((ok ? "PASS  " : "FAIL  ") + name + ": FPS " + p[0] + " (ждали " + eFps + "), 1% low " + p[1] + " (ждали " + eLow + "), кадр " + p[2] + " мс (ждали " + eFt + ")");
            };
            Func<int, double, double[]> same = (n, ms) => Enumerable.Repeat(ms, n).ToArray();
            check("ровные 144 Гц", same(1500, 1000.0 / 144), 144, 144, 6.9);
            check("ровные 60 Гц", same(700, 1000.0 / 60), 60, 60, 16.7);
            // 60 FPS, но каждый 100-й кадр — фриз 50 мс: в последней секунде один фриз и 57 обычных кадров → 58 FPS, 1% low падает до 20
            var st = same(700, 1000.0 / 60); for (int i = 99; i < st.Length; i += 100) st[i] = 50;
            check("60 с фризами 50 мс", st, 58, 20, 17.2);
            // неровная доставка 8/25 мс по очереди: средний FPS 61, но 1% low — 40
            var jit = new double[800]; for (int i = 0; i < jit.Length; i++) jit[i] = i % 2 == 0 ? 8 : 25;
            check("чередование 8/25 мс", jit, 61, 40, 16.5);
            fails = f;
            return sb.ToString();
        }

        static bool diag;
        public static string Diag()
        {
            diag = true;
            if (!Ensure()) return "ERR " + Error;
            string ids; lock (seenIds) ids = string.Join(" ", seenIds.OrderByDescending(k => k.Value).Take(8).Select(k => k.Key + "=" + k.Value));
            return "running=" + running + " total=" + Interlocked.Read(ref total) + " err=" + Error + " ids: " + ids;
        }

        /// Для проверки: самые «рисующие» процессы за последнюю секунду.
        public static string Top()
        {
            if (!Ensure()) return "ERR " + Error;
            lock (fl)
            {
                var now = Now();
                return string.Join(",", frames.Select(kv => new { kv.Key, N = kv.Value.Where(c => now - c.Last <= 25000000).Select(c => c.T.Count(x => c.Last - x <= Sec)).DefaultIfEmpty(0).Max() })
                    .Where(x => x.N > 0).OrderByDescending(x => x.N).Take(5).Select(x => x.Key + ":" + x.N));
            }
        }
    }
}
