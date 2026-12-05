// GameBoost — заряд беспроводных мышек и наушников из всех источников, которые удалось проверить:
//   1) Bluetooth (обычный) — заряд, который знает сама Windows (как в «Параметрах» → «Bluetooth и устройства»);
//   2) Bluetooth LE — стандартный «сервис батареи» (GATT 0x180F);
//   3) мыши на чипе Compx через их 2.4 ГГц приёмник (Redragon, ATK, VXE, VGN, Pulsar, Lamzu, Scyrox, Cougar…);
//   4) Logitech (приёмники Unifying / Bolt / Lightspeed, проводные и гарнитуры) — протокол HID++ 2.0.
// Протоколы Compx и Logitech — по открытым проектам HeyOkay/HaloBattery и iGeTT/wireless-battery.
// Устройствам отправляются только запросы чтения заряда и только в служебные (vendor) коллекции нужных производителей.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace GameBoost
{
    enum DevKind { Headset, Mouse }

    class DevBattery
    {
        public string Name;
        public DevKind Kind;
        public int Percent;
        public bool Charging;
        public bool Stale;        // мышь уснула — показываем последнее известное значение
        public string Source;     // bt / ble / compx / logitech
        public string Key;        // для склейки дублей
        public string KindName { get { return Kind == DevKind.Mouse ? "Мышь" : "Наушники"; } }
        public override string ToString() { return KindName + " " + Name + ": " + Percent + "%" + (Charging ? " (заряжается)" : "") + (Stale ? " (спит)" : ""); }
    }

    static class Batteries
    {
        static readonly object gate = new object();

        /// Все найденные устройства. diag — подробный журнал для проверки (может быть null).
        public static List<DevBattery> ReadAll(Action<string> diag = null)
        {
            lock (gate)   // один опрос за раз: приёмники не любят перемешанных запросов
            {
                var all = new List<DevBattery>();
                Action<string, Func<List<DevBattery>>> run = (what, f) =>
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    try { var r = f(); all.AddRange(r); if (diag != null) diag(what + ": " + r.Count + " за " + sw.ElapsedMilliseconds + " мс"); }
                    catch (Exception ex) { if (diag != null) diag(what + ": ОШИБКА " + ex.Message); }
                };
                var pnp = Pnp.Snapshot(diag);
                run("Bluetooth", () => Pnp.Bluetooth(pnp, diag));
                run("Bluetooth LE", () => Ble.Read(pnp, diag));
                run("Compx", () => Compx.Read(diag));
                run("Logitech", () => Logi.Read(diag));
                // одно устройство могло найтись двумя способами — оставляем первое
                var res = new List<DevBattery>();
                foreach (var d in all)
                    if (!res.Any(x => x.Key == d.Key || (x.Kind == d.Kind && string.Equals(x.Name, d.Name, StringComparison.OrdinalIgnoreCase)))) res.Add(d);
                return res;
            }
        }

        // ---------- общее: таблица «напряжение → процент» для Li-ion (Logitech, по iGeTT) ----------
        static readonly int[] Mv = { 4102, 4046, 3993, 3950, 3915, 3877, 3838, 3809, 3789, 3772, 3758, 3747, 3736, 3722, 3707, 3687, 3661, 3644, 3548, 3426, 3293 };
        public static int VoltagePercent(int mv)
        {
            if (mv >= Mv[0]) return 100;
            if (mv <= Mv[Mv.Length - 1]) return 0;
            for (int i = 1; i < Mv.Length; i++)
                if (mv >= Mv[i]) return (int)Math.Round(100 - (i - 1) * 5 - 5.0 * (Mv[i - 1] - mv) / (Mv[i - 1] - Mv[i]));
            return 0;
        }
    }

    // =====================================================================================
    // Свойства устройств Windows (SetupAPI / cfgmgr32)
    // =====================================================================================
    static class Pnp
    {
        [StructLayout(LayoutKind.Sequential)] internal struct SP_DEVINFO_DATA { public uint cbSize; public Guid ClassGuid; public uint DevInst; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)] internal struct DEVPROPKEY { public Guid fmtid; public uint pid; public DEVPROPKEY(string g, uint p) { fmtid = new Guid(g); pid = p; } }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevsW(IntPtr g, string e, IntPtr w, uint f);
        [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInfo(IntPtr s, uint i, ref SP_DEVINFO_DATA d);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInstanceIdW(IntPtr s, ref SP_DEVINFO_DATA d, StringBuilder id, int size, out int req);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_DevNode_PropertyW(uint inst, ref DEVPROPKEY key, out uint type, byte[] buf, ref uint size, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_DevNode_Status(out uint status, out uint problem, uint inst, uint flags);

        internal const uint T_BYTE = 3, T_BOOL = 0x11, T_STRING = 0x12, T_GUID = 0x0D;
        internal static DEVPROPKEY KBattery = new DEVPROPKEY("104EA319-6EE2-4701-BD47-8DDBF425BBE5", 2);    // DEVPKEY_Bluetooth_Battery
        internal static DEVPROPKEY KConnected = new DEVPROPKEY("83DA6326-97A6-4088-9453-A1923F573B29", 15); // устройство сейчас на связи
        internal static DEVPROPKEY KFriendly = new DEVPROPKEY("a45c254e-df1c-4efd-8020-67d146a850e0", 14);
        internal static DEVPROPKEY KDesc = new DEVPROPKEY("a45c254e-df1c-4efd-8020-67d146a850e0", 2);
        internal static DEVPROPKEY KContainer = new DEVPROPKEY("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c", 2);

        internal static byte[] Prop(uint inst, DEVPROPKEY key, out uint type)
        {
            var buf = new byte[512]; uint size = (uint)buf.Length;
            if (CM_Get_DevNode_PropertyW(inst, ref key, out type, buf, ref size, 0) != 0) return null;
            Array.Resize(ref buf, (int)size);
            return buf;
        }
        internal static string Str(uint inst, DEVPROPKEY key)
        {
            uint t; var b = Prop(inst, key, out t);
            return b == null || t != T_STRING ? null : Encoding.Unicode.GetString(b).TrimEnd('\0').Trim();
        }
        internal static Guid? GuidProp(uint inst, DEVPROPKEY key)
        {
            uint t; var b = Prop(inst, key, out t);
            return b == null || t != T_GUID || b.Length < 16 ? (Guid?)null : new Guid(b.Take(16).ToArray());
        }

        internal class Node { public uint Inst; public string Id, Name; public Guid Class, Container; public int Battery = -1; public bool? Connected; public bool Started; }

        /// Один проход по всем подключённым устройствам: класс, «контейнер» (физическое устройство), заряд, связь.
        internal static List<Node> Snapshot(Action<string> diag)
        {
            var res = new List<Node>();
            IntPtr set = SetupDiGetClassDevsW(IntPtr.Zero, null, IntPtr.Zero, 0x2 | 0x4 /* PRESENT | ALLCLASSES */);
            if (set == IntPtr.Zero || set == new IntPtr(-1)) return res;
            try
            {
                var d = new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) };
                var sb = new StringBuilder(512);
                for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref d); i++)
                {
                    int req; sb.Length = 0;
                    string id = SetupDiGetDeviceInstanceIdW(set, ref d, sb, sb.Capacity, out req) ? sb.ToString() : "";
                    var n = new Node { Inst = d.DevInst, Id = id, Class = d.ClassGuid };
                    var c = GuidProp(d.DevInst, KContainer); if (c.HasValue) n.Container = c.Value;
                    uint t; var b = Prop(d.DevInst, KBattery, out t);
                    if (b != null && t == T_BYTE && b.Length > 0 && b[0] <= 100) n.Battery = b[0];
                    var cn = Prop(d.DevInst, KConnected, out t);
                    if (cn != null && t == T_BOOL && cn.Length > 0) n.Connected = cn[0] != 0;
                    uint st, pr; n.Started = CM_Get_DevNode_Status(out st, out pr, d.DevInst, 0) == 0 && (st & 0x8) != 0;
                    if (n.Battery >= 0 || n.Connected.HasValue || id.StartsWith("BTH", StringComparison.OrdinalIgnoreCase))
                        n.Name = Str(d.DevInst, KFriendly) ?? Str(d.DevInst, KDesc);
                    res.Add(n);
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return res;
        }

        static readonly Guid ClsMouse = new Guid("4d36e96f-e325-11ce-bfc1-08002be10318");
        static readonly Guid ClsKeyboard = new Guid("4d36e96b-e325-11ce-bfc1-08002be10318");
        static readonly Guid ClsMedia = new Guid("4d36e96c-e325-11ce-bfc1-08002be10318");
        static readonly Guid ClsAudioEndpoint = new Guid("c166523c-fe0c-4a94-a586-f1a80cfbbf3e");

        /// Что это за устройство — по тому, какие ещё «части» есть у него в Windows. null — не мышь и не наушники (клавиатура, геймпад…).
        internal static DevKind? KindOf(List<Node> all, Guid container, string name)
        {
            var parts = all.Where(x => x.Container == container && container != Guid.Empty).ToList();
            if (parts.Any(x => x.Class == ClsMouse)) return DevKind.Mouse;
            if (parts.Any(x => x.Class == ClsMedia || x.Class == ClsAudioEndpoint)) return DevKind.Headset;
            if (parts.Any(x => x.Class == ClsKeyboard)) return null;
            var n = (name ?? "").ToLowerInvariant();
            if (Regex.IsMatch(n, "mouse|мыш")) return DevKind.Mouse;
            if (Regex.IsMatch(n, "keyboard|клавиат|controller|gamepad|геймпад|pen|stylus")) return null;
            return DevKind.Headset;   // заряд через Bluetooth почти всегда сообщают аудиоустройства
        }

        /// На связи ли физическое устройство: Windows помнит заряд и у отключённых, их не показываем.
        internal static bool IsConnected(List<Node> all, Guid container, Node self)
        {
            var flags = all.Where(x => x.Container == container && container != Guid.Empty && x.Connected.HasValue).Select(x => x.Connected.Value).ToList();
            if (self.Connected.HasValue) flags.Add(self.Connected.Value);
            return flags.Count == 0 ? self.Started : flags.Any(f => f);
        }

        /// Название физического устройства: у главной записи Bluetooth оно без «Hands-Free», «AVRCP» и т.п.
        internal static string NameOf(List<Node> all, Guid container, string fallback)
        {
            var main = all.FirstOrDefault(x => x.Container == container && container != Guid.Empty && x.Name != null &&
                (x.Id.StartsWith(@"BTHENUM\DEV_", StringComparison.OrdinalIgnoreCase) || x.Id.StartsWith(@"BTHLE\DEV_", StringComparison.OrdinalIgnoreCase)));
            return Clean(main != null ? main.Name : fallback);
        }

        internal static string Clean(string n)
        {
            n = Regex.Replace(n ?? "", @"\s*[\(\[]?\s*(Hands-?Free( AG)?( Audio)?|Avrcp Transport|A2DP( SNK)?|Stereo)\s*[\)\]]?\s*$", "", RegexOptions.IgnoreCase).Trim();
            n = Regex.Replace(n, @"^(Транспорт AVRCP|Головной телефон|Наушники)\s*\(?", "").TrimEnd(')').Trim();
            return n.Length == 0 ? "Bluetooth" : n;
        }

        internal static List<DevBattery> Bluetooth(List<Node> all, Action<string> diag)
        {
            var res = new List<DevBattery>();
            foreach (var n in all.Where(x => x.Battery >= 0))
            {
                bool on = IsConnected(all, n.Container, n);
                var kind = KindOf(all, n.Container, n.Name);
                if (diag != null) diag("  " + n.Name + " = " + n.Battery + "%, на связи " + on + ", вид " + (kind.HasValue ? kind.ToString() : "—") + "  [" + n.Id + "]");
                if (!on || !kind.HasValue) continue;
                res.Add(new DevBattery { Name = NameOf(all, n.Container, n.Name), Kind = kind.Value, Percent = n.Battery, Source = "bt", Key = "c:" + n.Container });
            }
            return res;
        }
    }

    // =====================================================================================
    // Bluetooth LE: стандартный сервис батареи (0x180F), характеристика «уровень заряда» (0x2A19)
    // =====================================================================================
    static class Ble
    {
        [StructLayout(LayoutKind.Sequential)] struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid InterfaceClassGuid; public int Flags; public IntPtr Reserved; }
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevsW(ref Guid g, string e, IntPtr w, uint f);
        [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, uint i, ref SP_DEVICE_INTERFACE_DATA data);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr s, ref SP_DEVICE_INTERFACE_DATA d, IntPtr detail, int size, out int req, ref Pnp.SP_DEVINFO_DATA info);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr tmpl);
        [DllImport("BluetoothApis.dll")] static extern int BluetoothGATTGetCharacteristics(SafeFileHandle h, IntPtr service, ushort count, byte[] buf, out ushort actual, uint flags);
        [DllImport("BluetoothApis.dll")] static extern int BluetoothGATTGetCharacteristicValue(SafeFileHandle h, byte[] ch, uint size, byte[] value, out ushort req, uint flags);

        static readonly Guid BatteryService = new Guid("0000180F-0000-1000-8000-00805F9B34FB");
        static readonly Guid BatteryLevel = new Guid("00002A19-0000-1000-8000-00805F9B34FB");
        const int CharSize = 36;   // sizeof(BTH_LE_GATT_CHARACTERISTIC)

        public static List<DevBattery> Read(List<Pnp.Node> all, Action<string> diag)
        {
            var res = new List<DevBattery>();
            var g = BatteryService;
            IntPtr set = SetupDiGetClassDevsW(ref g, null, IntPtr.Zero, 0x2 | 0x10);
            if (set == IntPtr.Zero || set == new IntPtr(-1)) return res;
            try
            {
                var d = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA)) };
                for (uint i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d); i++)
                {
                    var info = new Pnp.SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf(typeof(Pnp.SP_DEVINFO_DATA)) };
                    int req; SetupDiGetDeviceInterfaceDetailW(set, ref d, IntPtr.Zero, 0, out req, ref info);
                    if (req <= 0) continue;
                    IntPtr buf = Marshal.AllocHGlobal(req); string path;
                    try
                    {
                        Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetailW(set, ref d, buf, req, out req, ref info)) continue;
                        path = Marshal.PtrToStringUni(buf + 4);
                    }
                    finally { Marshal.FreeHGlobal(buf); }

                    var cont = Pnp.GuidProp(info.DevInst, Pnp.KContainer) ?? Guid.Empty;
                    var self = all.FirstOrDefault(x => x.Inst == info.DevInst) ?? new Pnp.Node { Started = true };
                    string rawName = Pnp.NameOf(all, cont, Pnp.Str(info.DevInst, Pnp.KFriendly));
                    bool on = Pnp.IsConnected(all, cont, self);
                    var kind = Pnp.KindOf(all, cont, rawName);
                    int pct = on && kind.HasValue ? Level(path) : -1;
                    if (diag != null) diag("  " + rawName + ": на связи " + on + ", вид " + (kind.HasValue ? kind.ToString() : "—") + ", заряд " + pct);
                    if (pct < 0) continue;
                    res.Add(new DevBattery { Name = rawName, Kind = kind.Value, Percent = pct, Source = "ble", Key = "c:" + cont });
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return res;
        }

        /// Прочитать уровень заряда из кэша Windows (устройство не будится, мгновенно). -1 — не получилось.
        static int Level(string path)
        {
            using (var h = CreateFileW(path, 0x80000000 /* GENERIC_READ */, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (h.IsInvalid) return -1;
                ushort n;
                BluetoothGATTGetCharacteristics(h, IntPtr.Zero, 0, null, out n, 0);
                if (n == 0 || n > 64) return -1;
                var chars = new byte[n * CharSize];
                if (BluetoothGATTGetCharacteristics(h, IntPtr.Zero, n, chars, out n, 0) != 0) return -1;
                for (int k = 0; k < n; k++)
                {
                    var ch = new byte[CharSize]; Array.Copy(chars, k * CharSize, ch, 0, CharSize);
                    bool isShort = ch[4] != 0;
                    bool match = isShort ? BitConverter.ToUInt16(ch, 8) == 0x2A19 : new Guid(ch.Skip(8).Take(16).ToArray()) == BatteryLevel;
                    if (!match) continue;
                    var val = new byte[16]; ushort r;
                    if (BluetoothGATTGetCharacteristicValue(h, ch, (uint)val.Length, val, out r, 0) != 0) return -1;
                    int size = BitConverter.ToInt32(val, 0);
                    return size >= 1 && val[4] <= 100 ? val[4] : -1;
                }
            }
            return -1;
        }
    }

    // =====================================================================================
    // Compx (VID 3554 и родственные): приёмники 2.4 ГГц мышек Redragon, ATK, VXE, VGN, Pulsar, Lamzu…
    // Запрос — выходной отчёт 08 04 00…00 <контрольная сумма>, ответ — входной отчёт 08 04 … :
    // байт 6 — заряд %, байт 7 — на проводе/заряжается. Спящая мышь не отвечает — тогда держим последнее значение.
    // =====================================================================================
    static class Compx
    {
        static readonly ushort[] Vids = { 0x3554, 0x373B, 0x3710, 0x3770, 0x33E4, 0x35BB };
        static readonly HashSet<int> Keyboards = new HashSet<int> { 0x3554 << 16 | 0xFA09 };

        static readonly Dictionary<int, string> Names = new Dictionary<int, string>
        {
            { 0x3554 << 16 | 0xF5D5, "Redragon M991 / K1NG Max" }, { 0x3554 << 16 | 0xF55E, "Redragon M991" }, { 0x3554 << 16 | 0xF55D, "Redragon M916 Pro / M913" },
            { 0x3554 << 16 | 0xF58A, "VXE R1 Pro" }, { 0x3554 << 16 | 0xF58C, "VXE R1 Pro Max" }, { 0x3554 << 16 | 0xF58E, "VXE R1 SE+" }, { 0x3554 << 16 | 0xF58F, "ATK VXE R1 SE+" },
            { 0x3554 << 16 | 0xF505, "VGN Dragonfly 4K" }, { 0x3554 << 16 | 0xF506, "VGN Dragonfly 4K" },
            { 0x3554 << 16 | 0xF508, "Pulsar X2 V2 Mini" }, { 0x3554 << 16 | 0xF507, "Pulsar X2 V2 Mini" }, { 0x3554 << 16 | 0xF50D, "Lamzu Atlantis V2" },
            { 0x3554 << 16 | 0xF5F7, "Scyrox" }, { 0x3554 << 16 | 0xF5F6, "Scyrox" },
            { 0x3554 << 16 | 0xF5DF, "Cougar Revenger Pro 4K" }, { 0x3554 << 16 | 0xF5DE, "Cougar Revenger Pro 4K" }, { 0x3554 << 16 | 0xF5DC, "Cougar Revenger Pro" },
            { 0x3554 << 16 | 0xF520, "Teevolution Terra Pro" }, { 0x3554 << 16 | 0xF523, "Teevolution Terra Pro" },
            { 0x3554 << 16 | 0xF526, "Zaopin Z2 4K" }, { 0x3554 << 16 | 0xF527, "Zaopin Z2 4K" },
        };

        class Last { public DevBattery B; public DateTime When; }
        static readonly Dictionary<string, Last> last = new Dictionary<string, Last>();

        static byte Sum(byte[] f) { int s = 0; for (int i = 0; i < 16; i++) s += f[i]; return (byte)(0x55 - s); }

        public static List<DevBattery> Read(Action<string> diag)
        {
            var res = new List<DevBattery>();
            var cols = HidDev.Enumerate(v => Vids.Contains(v))
                // только служебная коллекция с 17-байтными отчётами; клавиатуры Compx не трогаем
                .Where(i => i.UsagePage >= 0xFF00 && i.OutLen == 17 && i.InLen >= 17 && !Keyboards.Contains(i.Vid << 16 | i.Pid))
                .OrderBy(i => i.UsagePage == 0xFF02 && i.Usage == 0x0002 ? 0 : 1).ToList();
            var seen = new HashSet<int>();
            foreach (var i in cols)
            {
                int id = i.Vid << 16 | i.Pid;
                if (seen.Contains(id)) continue;   // у приёмника одна служебная коллекция — второй раз не спрашиваем
                var b = Query(i, diag);
                string key = "compx:" + i.Path;
                if (b != null) { seen.Add(id); last[key] = new Last { B = b, When = DateTime.Now }; res.Add(b); continue; }
                Last l;
                if (last.TryGetValue(key, out l) && (DateTime.Now - l.When).TotalHours < 12)
                {
                    seen.Add(id);
                    res.Add(new DevBattery { Name = l.B.Name, Kind = DevKind.Mouse, Percent = l.B.Percent, Charging = false, Stale = true, Source = "compx", Key = l.B.Key });
                }
            }
            return res;
        }

        static DevBattery Query(HidInfo i, Action<string> diag)
        {
            using (var d = HidDev.Open(i))
            {
                if (d == null) { if (diag != null) diag("  " + i + ": не открывается"); return null; }
                var req = new byte[17]; req[0] = 0x08; req[1] = 0x04; req[16] = Sum(req);
                d.Flush();
                if (!d.Write(req)) { if (diag != null) diag("  " + i + ": запись не прошла"); return null; }
                var until = DateTime.Now.AddMilliseconds(1000);
                while (DateTime.Now < until)
                {
                    var r = d.Read(250);
                    if (r == null) continue;
                    if (diag != null) diag("  " + i + " ← " + HidDev.Hex(r, 17));
                    if (r.Length >= 17 && r[0] == 0x08 && r[1] == 0x04 && r[16] == Sum(r) && r[6] <= 100)
                    {
                        string name;
                        if (!Names.TryGetValue(i.Vid << 16 | i.Pid, out name)) name = d.Product ?? "Мышь";
                        if (Regex.IsMatch(name, "receiver|wireless|dongle", RegexOptions.IgnoreCase)) name = "Мышь (" + name + ")";
                        return new DevBattery { Name = name, Kind = DevKind.Mouse, Percent = r[6], Charging = r[7] != 0, Source = "compx", Key = "compx:" + i.Path };
                    }
                }
                if (diag != null) diag("  " + i + ": нет ответа (мышь спит?)");
                return null;
            }
        }
    }

    // =====================================================================================
    // Logitech HID++ 2.0: мыши через приёмники и напрямую, гарнитуры G Pro X / G733 и т.п.
    // Функции: 0x0000 корень (найти номер функции), 0x0005 имя и тип, 0x1004 / 0x1000 заряд %, 0x1001 / 0x1F20 напряжение.
    // =====================================================================================
    static class Logi
    {
        const byte SwId = 0x0A;

        class Info { public byte Feat, Fn; public ushort FeatId; public string Name; public DevKind? Kind; }
        static readonly Dictionary<string, Info> known = new Dictionary<string, Info>();        // путь|индекс → что нашли
        static readonly Dictionary<string, DateTime> missing = new Dictionary<string, DateTime>(); // путь|индекс → когда не ответил

        public static List<DevBattery> Read(Action<string> diag)
        {
            var res = new List<DevBattery>();
            var cols = HidDev.Enumerate(v => v == 0x046D)
                .Where(i => ((i.UsagePage == 0xFF00 && i.Usage == 0x0002) || i.UsagePage == 0xFF43) && i.OutLen == 20 && i.InLen >= 20).ToList();
            foreach (var i in cols)
            {
                using (var d = HidDev.Open(i))
                {
                    if (d == null) continue;
                    // 0xFF — само устройство (провод, Bluetooth, гарнитура); 1…6 — устройства за приёмником
                    foreach (byte idx in new byte[] { 0xFF, 1, 2, 3, 4, 5, 6 })
                    {
                        string key = i.Path + "|" + idx;
                        DateTime miss;
                        if (missing.TryGetValue(key, out miss) && (DateTime.Now - miss).TotalMinutes < 5) continue;
                        try
                        {
                            var b = One(d, idx, key, diag);
                            if (b != null) res.Add(b); else missing[key] = DateTime.Now;
                        }
                        catch (Exception ex) { if (diag != null) diag("  " + key + ": " + ex.Message); missing[key] = DateTime.Now; }
                    }
                }
            }
            return res;
        }

        /// Запрос и ответ HID++ 2.0. null — ошибка или нет ответа.
        static byte[] Call(HidDev d, byte idx, byte feat, byte fn, params byte[] args)
        {
            var q = new byte[20]; q[0] = 0x11; q[1] = idx; q[2] = feat; q[3] = (byte)(fn << 4 | SwId);
            Array.Copy(args, 0, q, 4, Math.Min(args.Length, 16));
            d.Flush();
            if (!d.Write(q, 300)) return null;
            var until = DateTime.Now.AddMilliseconds(400);
            while (DateTime.Now < until)
            {
                var r = d.Read(200);
                if (r == null || r.Length < 7 || r[1] != idx) continue;
                if (r[2] == feat && r[3] == q[3]) return r.Skip(4).ToArray();
                if ((r[2] == 0xFF || r[2] == 0x8F) && r[3] == feat) return null;   // ошибка: нет такой функции / устройства нет
            }
            return null;
        }

        static byte FeatureIndex(HidDev d, byte idx, ushort id)
        {
            var r = Call(d, idx, 0x00, 0, (byte)(id >> 8), (byte)id);
            return r == null ? (byte)0 : r[0];
        }

        static DevBattery One(HidDev d, byte idx, string key, Action<string> diag)
        {
            Info inf;
            if (!known.TryGetValue(key, out inf))
            {
                inf = new Info();
                foreach (var f in new ushort[] { 0x1004, 0x1000, 0x1001, 0x1F20 })
                {
                    byte fi = FeatureIndex(d, idx, f);
                    if (fi != 0) { inf.Feat = fi; inf.FeatId = f; inf.Fn = (byte)(f == 0x1004 ? 1 : 0); break; }
                }
                if (inf.Feat == 0) return null;
                byte nf = FeatureIndex(d, idx, 0x0005);
                if (nf != 0)
                {
                    var cnt = Call(d, idx, nf, 0);
                    if (cnt != null && cnt[0] > 0)
                    {
                        var sb = new StringBuilder();
                        while (sb.Length < cnt[0])
                        {
                            var part = Call(d, idx, nf, 1, (byte)sb.Length);
                            if (part == null) break;
                            var s = Encoding.ASCII.GetString(part).TrimEnd('\0');
                            if (s.Length == 0) break;
                            sb.Append(s);
                        }
                        inf.Name = sb.ToString().Substring(0, Math.Min(sb.Length, cnt[0])).Trim();
                    }
                    var t = Call(d, idx, nf, 2);
                    if (t != null) inf.Kind = t[0] == 3 || t[0] == 4 || t[0] == 5 ? DevKind.Mouse : t[0] == 8 ? DevKind.Headset : (DevKind?)null;
                }
                else inf.Kind = d.Info.UsagePage == 0xFF43 ? DevKind.Headset : DevKind.Mouse;
                if (string.IsNullOrEmpty(inf.Name)) inf.Name = d.Product ?? "Logitech";
                if (!inf.Name.StartsWith("Logitech", StringComparison.OrdinalIgnoreCase) && !inf.Name.StartsWith("G ", StringComparison.Ordinal)) inf.Name = "Logitech " + inf.Name;
                known[key] = inf;
                if (diag != null) diag("  " + key + ": " + inf.Name + ", функция 0x" + inf.FeatId.ToString("X4") + ", вид " + inf.Kind);
            }
            if (!inf.Kind.HasValue) return null;   // клавиатура, пульт и т.п.

            var p = Call(d, idx, inf.Feat, inf.Fn);
            if (p == null) { known.Remove(key); return null; }   // устройство выключено или уснуло
            int pct; bool chg;
            switch (inf.FeatId)
            {
                case 0x1004: pct = p[0]; chg = p[2] >= 1 && p[2] <= 3; break;
                case 0x1000: pct = p[0]; chg = p[2] >= 1 && p[2] <= 4; break;
                case 0x1001: pct = Batteries.VoltagePercent(p[0] << 8 | p[1]); chg = (p[2] & 0x80) != 0; break;
                default:
                    int mv = p[0] << 8 | p[1];
                    if (mv < 2500 || mv > 5000) return null;
                    pct = Batteries.VoltagePercent(mv); chg = p[2] == 3; break;
            }
            if (pct < 0 || pct > 100) return null;
            return new DevBattery { Name = inf.Name, Kind = inf.Kind.Value, Percent = pct, Charging = chg, Source = "logitech", Key = key };
        }
    }
}
