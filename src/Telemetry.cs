// Gula Fast — лёгкий сбор показателей для оверлея (без запуска внешних программ во время игры).
using System;
using System.Collections.Generic;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;

namespace GameBoost
{
    /// NVIDIA NVML (nvml.dll ставится вместе с драйвером).
    static class Nvml
    {
        [StructLayout(LayoutKind.Sequential)] struct Util { public uint gpu, memory; }
        [StructLayout(LayoutKind.Sequential)] struct Mem { public ulong total, free, used; }
        [DllImport("nvml.dll", EntryPoint = "nvmlInit_v2")] static extern int Init();
        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetHandleByIndex_v2")] static extern int Handle(uint i, out IntPtr dev);
        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetUtilizationRates")] static extern int GetUtil(IntPtr dev, out Util u);
        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetTemperature")] static extern int GetTemp(IntPtr dev, int sensor, out uint t);
        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetClockInfo")] static extern int GetClock(IntPtr dev, int type, out uint mhz);
        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetMemoryInfo")] static extern int GetMem(IntPtr dev, out Mem m);
        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetPowerUsage")] static extern int GetPower(IntPtr dev, out uint mw);

        static IntPtr dev; static bool? ok; static readonly object initLock = new object();

        public static bool Ready
        {
            get
            {
                lock (initLock)
                {
                    if (ok == null)
                    {
                        try { ok = Init() == 0 && Handle(0, out dev) == 0; } catch { ok = false; }
                    }
                    return ok.Value;
                }
            }
        }

        public class Snap { public int Load = -1, Temp = -1, Mhz = -1, MemMhz = -1, Watts = -1; public double WattsExact = -1, VramUsed = -1, VramTotal = -1; }

        public static Snap Read()
        {
            var s = new Snap();
            if (!Ready) return s;
            try
            {
                Util u; if (GetUtil(dev, out u) == 0) s.Load = (int)u.gpu;
                uint t; if (GetTemp(dev, 0, out t) == 0) s.Temp = (int)t;
                uint c; if (GetClock(dev, 0, out c) == 0) s.Mhz = (int)c;           // NVML_CLOCK_GRAPHICS
                uint mc; if (GetClock(dev, 2, out mc) == 0) s.MemMhz = (int)mc;       // NVML_CLOCK_MEM
                uint w; if (GetPower(dev, out w) == 0) { s.Watts = (int)(w / 1000); s.WattsExact = w / 1000.0; }
                Mem m; if (GetMem(dev, out m) == 0) { s.VramUsed = m.used / 1073741824.0; s.VramTotal = m.total / 1073741824.0; }
            }
            catch { }
            return s;
        }
    }

    static class SysInfo
    {
        [StructLayout(LayoutKind.Sequential)] struct FILETIME { public uint lo, hi; public ulong V { get { return ((ulong)hi << 32) | lo; } } }
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user);
        [StructLayout(LayoutKind.Sequential)]
        class MEMSTATUS { public uint dwLength = (uint)Marshal.SizeOf(typeof(MEMSTATUS)); public uint load; public ulong total, avail, pageTotal, pageAvail, virtTotal, virtAvail, ext; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] MEMSTATUS m);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);

        /// Загрузка процессора в % между вызовами. У каждого «потребителя» свой счётчик —
        /// иначе оверлей и вкладка «Режимы» сбивали бы друг другу интервал измерения.
        public class CpuCounter
        {
            ulong lastIdle, lastTotal;
            public int Read()
            {
                FILETIME i, k, u;
                if (!GetSystemTimes(out i, out k, out u)) return -1;
                ulong idle = i.V, total = k.V + u.V;   // kernel-время уже включает простой
                int r = -1;
                lock (this)
                {
                    if (lastTotal > 0 && total > lastTotal) r = (int)Math.Round(100.0 * (1 - (double)(idle - lastIdle) / (total - lastTotal)));
                    lastIdle = idle; lastTotal = total;
                }
                return r < 0 ? -1 : Math.Min(100, r);
            }
        }

        static readonly CpuCounter overlayCpu = new CpuCounter();
        public static int CpuLoad() { return overlayCpu.Read(); }

        public static void Ram(out double usedGb, out double totalGb)
        {
            var m = new MEMSTATUS();
            usedGb = totalGb = -1;
            if (GlobalMemoryStatusEx(m)) { totalGb = m.total / 1073741824.0; usedGb = (m.total - m.avail) / 1073741824.0; }
        }

        static int baseMhz;
        public static int CpuMhz()
        {
            try
            {
                if (baseMhz == 0)
                    using (var s = new ManagementObjectSearcher("SELECT MaxClockSpeed FROM Win32_Processor"))
                        foreach (ManagementObject o in s.Get()) baseMhz = Convert.ToInt32(o["MaxClockSpeed"]);
                using (var s = new ManagementObjectSearcher("SELECT PercentProcessorPerformance FROM Win32_PerfFormattedData_Counters_ProcessorInformation WHERE Name='_Total'"))
                    foreach (ManagementObject o in s.Get()) return baseMhz * Convert.ToInt32(o["PercentProcessorPerformance"]) / 100;
            }
            catch { }
            return -1;
        }

        public static int ForegroundPid()
        {
            int pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            return pid;
        }
    }
}
