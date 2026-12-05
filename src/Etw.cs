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
        const ushort PresentStart = 42, PresentMpoStart = 55;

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

        // pid -> время кадров (в 100-нс единицах, время Windows)
        static readonly Dictionary<int, Queue<long>> frames = new Dictionary<int, Queue<long>>();
        static readonly object fl = new object();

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
            if (id != PresentStart && id != PresentMpoStart) return;
            // GUID провайдера сравниваем двумя числами — без выделения памяти на каждый кадр
            if (Marshal.ReadInt64(rec, 24) != DxgiLo || Marshal.ReadInt64(rec, 32) != DxgiHi) return;
            int pid = Marshal.ReadInt32(rec, 12);
            long ts = To100ns(Marshal.ReadInt64(rec, 16));
            lock (fl)
            {
                Queue<long> q;
                if (!frames.TryGetValue(pid, out q)) { q = new Queue<long>(); frames[pid] = q; }
                q.Enqueue(ts);
                lastTs[pid] = ts;
                while (q.Count > 0 && ts - q.Peek() > 50000000) q.Dequeue();   // держим 5 секунд
            }
        }

        static readonly long DxgiLo = BitConverter.ToInt64(DxgiProvider.ToByteArray(), 0), DxgiHi = BitConverter.ToInt64(DxgiProvider.ToByteArray(), 8);
        static readonly Dictionary<int, long> lastTs = new Dictionary<int, long>();   // время последнего кадра процесса

        /// "fps;1%low;время кадра мс" для процесса или пусто, если кадров нет.
        public static string Stats(int pid)
        {
            if (!Ensure()) return "";
            long[] t;
            lock (fl)
            {
                // убрать молчащие процессы
                var now = Now();
                foreach (var k in frames.Keys.ToList())
                    if (frames[k].Count == 0 || now - lastTs[k] > 30000000) { frames.Remove(k); lastTs.Remove(k); }
                Queue<long> q;
                if (!frames.TryGetValue(pid, out q) || q.Count < 3) return "";
                t = q.ToArray();
            }
            long last = t[t.Length - 1];
            var now2 = Now();
            if (now2 - last > 25000000) return "";                         // кадров не было 2,5 с — игра на паузе/свёрнута
            int inSec = t.Count(x => last - x <= 10000000);
            var ft = new List<double>();
            for (int i = 1; i < t.Length; i++) ft.Add((t[i] - t[i - 1]) / 10000.0);
            ft.Sort();
            double p99 = ft[Math.Min(ft.Count - 1, (int)(ft.Count * 0.99))];
            double recentFt = inSec > 1 ? 1000.0 / inSec : 0;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0};{1:0};{2:0.0}", inSec, p99 > 0 ? 1000.0 / p99 : 0, recentFt);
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
                return string.Join(",", frames.Where(kv => kv.Value.Count > 0 && now - lastTs[kv.Key] <= 25000000).Select(kv => new { kv.Key, N = kv.Value.Count(x => lastTs[kv.Key] - x <= 10000000) })
                    .Where(x => x.N > 0).OrderByDescending(x => x.N).Take(5).Select(x => x.Key + ":" + x.N));
            }
        }
    }
}
