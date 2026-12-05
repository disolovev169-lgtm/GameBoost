// GameBoost — доступ к HID-устройствам (приёмники мышек и гарнитур) через hid.dll: перечисление, чтение и запись отчётов с тайм-аутом.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace GameBoost
{
    class HidInfo
    {
        public string Path;
        public ushort Vid, Pid;
        public ushort UsagePage, Usage;
        public int InLen, OutLen, FeatLen;
        public override string ToString()
        {
            return string.Format("{0:X4}:{1:X4} page {2:X4} usage {3:X4} in {4} out {5} feat {6}", Vid, Pid, UsagePage, Usage, InLen, OutLen, FeatLen);
        }
    }

    sealed class HidDev : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid InterfaceClassGuid; public int Flags; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)] struct HIDD_ATTRIBUTES { public int Size; public ushort VendorID, ProductID, VersionNumber; }
        [StructLayout(LayoutKind.Sequential)]
        struct HIDP_CAPS
        {
            public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices,
                NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices, NumberFeatureButtonCaps, NumberFeatureValueCaps, NumberFeatureDataIndices;
        }

        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle h, ref HIDD_ATTRIBUTES a);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, ref HIDP_CAPS c);
        [DllImport("hid.dll")] static extern bool HidD_FlushQueue(SafeFileHandle h);
        [DllImport("hid.dll")] static extern bool HidD_SetFeature(SafeFileHandle h, byte[] b, int len);
        [DllImport("hid.dll")] static extern bool HidD_GetFeature(SafeFileHandle h, byte[] b, int len);
        [DllImport("hid.dll", CharSet = CharSet.Unicode)] static extern bool HidD_GetProductString(SafeFileHandle h, StringBuilder b, int len);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevsW(ref Guid g, string e, IntPtr w, uint f);
        [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, uint i, ref SP_DEVICE_INTERFACE_DATA data);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr s, ref SP_DEVICE_INTERFACE_DATA d, IntPtr detail, int size, out int req, IntPtr info);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr tmpl);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadFile(SafeFileHandle h, IntPtr buf, int len, IntPtr read, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(SafeFileHandle h, IntPtr buf, int len, IntPtr written, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetOverlappedResult(SafeFileHandle h, IntPtr ov, out int n, bool wait);
        [DllImport("kernel32.dll")] static extern bool CancelIoEx(SafeFileHandle h, IntPtr ov);

        const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000, SHARE_RW = 3, OPEN_EXISTING = 3, FILE_FLAG_OVERLAPPED = 0x40000000;
        const int ERROR_IO_PENDING = 997;

        /// Все HID-коллекции, у которых можно прочитать описание (без открытия на чтение/запись — ничего не отправляется).
        public static List<HidInfo> Enumerate(Func<ushort, bool> vidFilter)
        {
            var res = new List<HidInfo>();
            Guid g; HidD_GetHidGuid(out g);
            IntPtr set = SetupDiGetClassDevsW(ref g, null, IntPtr.Zero, 0x2 | 0x10 /* PRESENT | DEVICEINTERFACE */);
            if (set == IntPtr.Zero || set == new IntPtr(-1)) return res;
            try
            {
                var d = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA)) };
                for (uint i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d); i++)
                {
                    int req; SetupDiGetDeviceInterfaceDetailW(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
                    if (req <= 0) continue;
                    IntPtr buf = Marshal.AllocHGlobal(req);
                    string path;
                    try
                    {
                        Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);   // cbSize структуры SP_DEVICE_INTERFACE_DETAIL_DATA_W
                        if (!SetupDiGetDeviceInterfaceDetailW(set, ref d, buf, req, out req, IntPtr.Zero)) continue;
                        path = Marshal.PtrToStringUni(buf + 4);
                    }
                    finally { Marshal.FreeHGlobal(buf); }

                    using (var h = CreateFileW(path, 0, SHARE_RW, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero))
                    {
                        if (h.IsInvalid) continue;
                        var a = new HIDD_ATTRIBUTES { Size = Marshal.SizeOf(typeof(HIDD_ATTRIBUTES)) };
                        if (!HidD_GetAttributes(h, ref a) || !vidFilter(a.VendorID)) continue;
                        IntPtr pp; if (!HidD_GetPreparsedData(h, out pp)) continue;
                        var c = new HIDP_CAPS();
                        try { HidP_GetCaps(pp, ref c); } finally { HidD_FreePreparsedData(pp); }
                        res.Add(new HidInfo { Path = path, Vid = a.VendorID, Pid = a.ProductID, UsagePage = c.UsagePage, Usage = c.Usage,
                            InLen = c.InputReportByteLength, OutLen = c.OutputReportByteLength, FeatLen = c.FeatureReportByteLength });
                    }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return res;
        }

        public readonly HidInfo Info;
        readonly SafeFileHandle h;

        HidDev(HidInfo i, SafeFileHandle h) { Info = i; this.h = h; }

        /// null — открыть не удалось (коллекцию держит Windows или другая программа).
        public static HidDev Open(HidInfo i)
        {
            var h = CreateFileW(i.Path, GENERIC_READ | GENERIC_WRITE, SHARE_RW, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (h.IsInvalid) { h.Dispose(); return null; }
            return new HidDev(i, h);
        }

        public string Product
        {
            get { var sb = new StringBuilder(128); return HidD_GetProductString(h, sb, sb.Capacity * 2) ? sb.ToString().Trim() : null; }
        }

        public void Flush() { HidD_FlushQueue(h); }

        /// Ввод-вывод с тайм-аутом: Windows не даёт тайм-аута у ReadFile для HID, поэтому — асинхронно и отмена по времени.
        int Io(bool write, byte[] data, int len, int timeoutMs)
        {
            IntPtr buf = Marshal.AllocHGlobal(len);
            IntPtr ov = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NativeOverlapped)));
            using (var ev = new ManualResetEvent(false))
            {
                try
                {
                    var o = new NativeOverlapped { EventHandle = ev.SafeWaitHandle.DangerousGetHandle() };
                    Marshal.StructureToPtr(o, ov, false);
                    if (write) Marshal.Copy(data, 0, buf, len);
                    bool ok = write ? WriteFile(h, buf, len, IntPtr.Zero, ov) : ReadFile(h, buf, len, IntPtr.Zero, ov);
                    if (!ok && Marshal.GetLastWin32Error() != ERROR_IO_PENDING) return -1;
                    int n;
                    if (!ev.WaitOne(timeoutMs))
                    {
                        CancelIoEx(h, ov);
                        GetOverlappedResult(h, ov, out n, true);   // дождаться отмены, прежде чем освобождать буферы
                        return -1;
                    }
                    if (!GetOverlappedResult(h, ov, out n, false)) return -1;
                    if (!write) Marshal.Copy(buf, data, 0, Math.Min(n, data.Length));
                    return n;
                }
                finally { Marshal.FreeHGlobal(buf); Marshal.FreeHGlobal(ov); }
            }
        }

        /// Отправить выходной отчёт (первый байт — номер отчёта). Дополняется нулями до длины отчёта устройства.
        public bool Write(byte[] report, int timeoutMs = 500)
        {
            var b = new byte[Math.Max(Info.OutLen, report.Length)];
            Array.Copy(report, b, report.Length);
            return Io(true, b, b.Length, timeoutMs) > 0;
        }

        /// Прочитать входной отчёт; null — за отведённое время ничего не пришло.
        public byte[] Read(int timeoutMs)
        {
            var b = new byte[Math.Max(Info.InLen, 64)];
            int n = Io(false, b, b.Length, timeoutMs);
            if (n <= 0) return null;
            Array.Resize(ref b, n);
            return b;
        }

        [DllImport("hid.dll")] static extern bool HidD_SetOutputReport(SafeFileHandle h, byte[] b, int len);

        /// Выходной отчёт через управляющий канал USB (SET_REPORT) — часть приёмников понимает только так.
        public bool SetOutput(byte[] report)
        {
            var b = new byte[Math.Max(Info.OutLen, report.Length)];
            Array.Copy(report, b, report.Length);
            return HidD_SetOutputReport(h, b, b.Length);
        }

        public bool SetFeature(byte[] report)
        {
            var b = new byte[Math.Max(Info.FeatLen, report.Length)];
            Array.Copy(report, b, report.Length);
            return HidD_SetFeature(h, b, b.Length);
        }

        public byte[] GetFeature(byte reportId)
        {
            var b = new byte[Math.Max(Info.FeatLen, 1)]; b[0] = reportId;
            return HidD_GetFeature(h, b, b.Length) ? b : null;
        }

        public void Dispose() { h.Dispose(); }

        public static string Hex(byte[] b, int max = 24)
        {
            if (b == null) return "—";
            var sb = new StringBuilder();
            for (int i = 0; i < Math.Min(b.Length, max); i++) sb.Append(b[i].ToString("X2")).Append(' ');
            return sb.ToString().Trim();
        }
    }
}
