// Gula Fast — что за железо в компьютере: процессор, видеокарта (дискретная, если есть), память, системный диск, ноутбук ли.
// Используется вкладками «Тест ПК» (оценка и советы по замене) и «Пойдёт игра» (сравнение с требованиями игр).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace GameBoost
{
    class GpuAdapter
    {
        public string Name; public uint Vendor; public long VramMb; public IntPtr Ptr;   // Ptr — IDXGIAdapter1 (освобождать после использования)
        public bool Discrete { get { return Vendor == 0x10DE || Vendor == 0x1002; } }      // NVIDIA, AMD
    }

    class HwInfo
    {
        public string Cpu = "", Gpu = "", Disk = "", DiskKind = "", RamType = "";
        public int Cores, Threads, RamGb, RamMhz, RamSticks, RamSlots, VramMb;
        public bool Laptop, OnBattery, HasIgpuToo;
        public string Summary
        {
            get
            {
                return Cpu + " · " + Gpu + (VramMb > 0 ? " (" + Math.Round(VramMb / 1024.0) + " ГБ)" : "") + " · " + RamGb + " ГБ ОЗУ" +
                    (RamMhz > 0 ? " " + RamMhz + " МГц" : "") + " · " + (DiskKind == "" ? "диск" : DiskKind) + (Laptop ? " · ноутбук" : "");
            }
        }
    }

    static class Hardware
    {
        static HwInfo cached;
        public static HwInfo Get() { return cached ?? (cached = Detect()); }

        static IEnumerable<ManagementObject> Q(string scope, string query)
        {
            try { return new ManagementObjectSearcher(scope, query).Get().Cast<ManagementObject>().ToList(); }
            catch { return new ManagementObject[0]; }
        }

        static HwInfo Detect()
        {
            var h = new HwInfo();
            foreach (var o in Q(@"root\cimv2", "SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor"))
            {
                h.Cpu = CleanCpu(Convert.ToString(o["Name"]));
                h.Cores += Convert.ToInt32(o["NumberOfCores"]); h.Threads += Convert.ToInt32(o["NumberOfLogicalProcessors"]);
            }

            // видеокарта: дискретная, если она есть (в ноутбуках рядом всегда есть встроенная Intel/AMD)
            var gpus = Adapters(false);
            var main = gpus.OrderByDescending(g => g.Discrete).ThenByDescending(g => g.VramMb).FirstOrDefault();
            if (main != null) { h.Gpu = CleanGpu(main.Name); h.VramMb = (int)main.VramMb; h.HasIgpuToo = gpus.Count > 1; }

            long ram = 0; var speeds = new List<int>();
            foreach (var o in Q(@"root\cimv2", "SELECT Capacity, ConfiguredClockSpeed, Speed, SMBIOSMemoryType FROM Win32_PhysicalMemory"))
            {
                ram += Convert.ToInt64(o["Capacity"]); h.RamSticks++;
                int sp = 0; try { sp = Convert.ToInt32(o["ConfiguredClockSpeed"] ?? 0); } catch { }
                if (sp == 0) try { sp = Convert.ToInt32(o["Speed"] ?? 0); } catch { }
                if (sp > 0) speeds.Add(sp);
                int t = 0; try { t = Convert.ToInt32(o["SMBIOSMemoryType"] ?? 0); } catch { }
                h.RamType = t == 34 ? "DDR5" : t == 26 ? "DDR4" : t == 24 ? "DDR3" : h.RamType;
            }
            if (ram == 0) { double u, tot; SysInfo.Ram(out u, out tot); ram = (long)(tot * 1073741824.0); }
            h.RamGb = (int)Math.Round(ram / 1073741824.0);
            h.RamMhz = speeds.Count > 0 ? speeds.Min() : 0;
            foreach (var o in Q(@"root\cimv2", "SELECT MemoryDevices FROM Win32_PhysicalMemoryArray")) try { h.RamSlots += Convert.ToInt32(o["MemoryDevices"]); } catch { }

            // системный диск: SSD / NVMe / HDD
            try
            {
                char letter = Environment.GetFolderPath(Environment.SpecialFolder.Windows)[0];
                string num = null;
                foreach (var o in Q(@"root\Microsoft\Windows\Storage", "SELECT DiskNumber FROM MSFT_Partition WHERE DriveLetter='" + letter + "'")) num = Convert.ToString(o["DiskNumber"]);
                foreach (var o in Q(@"root\Microsoft\Windows\Storage", "SELECT DeviceId, FriendlyName, MediaType, BusType FROM MSFT_PhysicalDisk"))
                {
                    if (num != null && Convert.ToString(o["DeviceId"]) != num) continue;
                    int media = Convert.ToInt32(o["MediaType"] ?? 0), bus = Convert.ToInt32(o["BusType"] ?? 0);
                    h.Disk = Convert.ToString(o["FriendlyName"]);
                    h.DiskKind = bus == 17 ? "NVMe SSD" : media == 4 ? "SSD" : media == 3 ? "HDD" : "диск";
                    break;
                }
            }
            catch { }

            // ноутбук: тип корпуса или батарея
            foreach (var o in Q(@"root\cimv2", "SELECT ChassisTypes FROM Win32_SystemEnclosure"))
            {
                var ct = o["ChassisTypes"] as ushort[];
                if (ct != null && ct.Any(c => new ushort[] { 8, 9, 10, 11, 12, 14, 18, 21, 30, 31, 32 }.Contains(c))) h.Laptop = true;
            }
            if (!h.Laptop && Q(@"root\cimv2", "SELECT Name FROM Win32_Battery").Any()) h.Laptop = true;
            try { h.OnBattery = System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline; } catch { }
            return h;
        }

        /// «11th Gen Intel(R) Core(TM) i5-11400H @ 2.70GHz» → «Core i5-11400H».
        public static string CleanCpu(string n)
        {
            n = Regex.Replace(n ?? "", @"\((R|TM|tm|r)\)|®|™|\bCPU\b|@.*$|\d+(th|rd|nd|st) Gen\b|\bProcessor\b|with Radeon.*$|\d+-Core\b|Mobile Gfx", "", RegexOptions.IgnoreCase);
            n = Regex.Replace(n, @"^\s*(Intel|AMD)\s+", "", RegexOptions.IgnoreCase);
            return Regex.Replace(n, @"\s+", " ").Trim();
        }

        /// «NVIDIA GeForce RTX 3050 Laptop GPU» → «GeForce RTX 3050 Laptop GPU».
        public static string CleanGpu(string n)
        {
            n = Regex.Replace(n ?? "", @"\((R|TM)\)|®|™", "", RegexOptions.IgnoreCase);
            n = Regex.Replace(n, @"^\s*(NVIDIA|AMD|ATI|Intel)\s+", "", RegexOptions.IgnoreCase);
            return Regex.Replace(n, @"\s+", " ").Trim();
        }

        // ---------- видеокарты через DXGI (нужно и для стресс-теста: выбрать дискретную, а не встроенную) ----------
        [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr factory);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int EnumAdapters1Fn(IntPtr f, uint i, out IntPtr adapter);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetDesc1Fn(IntPtr a, byte[] desc);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate uint ReleaseFn(IntPtr p);
        static T Fn<T>(IntPtr obj, int index) where T : class
        {
            return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj), index * IntPtr.Size), typeof(T)) as T;
        }
        public static void Release(IntPtr p) { if (p != IntPtr.Zero) Fn<ReleaseFn>(p, 2)(p); }

        /// Физические видеокарты. keep = true — оставить указатели на адаптеры (вызвавший освобождает Release).
        public static List<GpuAdapter> Adapters(bool keep)
        {
            var res = new List<GpuAdapter>();
            var iid = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");   // IDXGIFactory1
            IntPtr f;
            try { if (CreateDXGIFactory1(ref iid, out f) < 0) return res; } catch { return res; }
            try
            {
                var enumA = Fn<EnumAdapters1Fn>(f, 12);
                for (uint i = 0; i < 16; i++)
                {
                    IntPtr a;
                    if (enumA(f, i, out a) < 0) break;
                    var d = new byte[312];
                    Fn<GetDesc1Fn>(a, 10)(a, d);
                    uint flags = BitConverter.ToUInt32(d, 304), vendor = BitConverter.ToUInt32(d, 256);
                    if ((flags & 2) != 0 || vendor == 0x1414) { Release(a); continue; }   // программный адаптер Microsoft
                    var g = new GpuAdapter { Name = System.Text.Encoding.Unicode.GetString(d, 0, 256).TrimEnd('\0').Trim(), Vendor = vendor, VramMb = BitConverter.ToInt64(d, 272) / (1024 * 1024) };
                    if (keep) g.Ptr = a; else Release(a);
                    res.Add(g);
                }
            }
            finally { Release(f); }
            return res;
        }
    }
}
