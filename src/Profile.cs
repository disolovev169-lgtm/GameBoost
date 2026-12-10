// Gula Fast — режимы производительности (Эко / Баланс / Игра / Свой) и их применение к железу.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;

namespace GameBoost
{
    public class Profile
    {
        public string Id = "custom", Name = "Свой", Glyph = "", Desc = "";
        // Процессор (схема питания Windows, значения для сети и батареи)
        public int CpuMax = 100;   // PROCTHROTTLEMAX, %; 99 = без турбо
        public int CpuMin = 5;     // PROCTHROTTLEMIN, %
        public int Turbo = 1;      // PERFBOOSTMODE: 0 выкл, 1 вкл, 2 агрессивный, 3 эффективный
        public int Epp = 40;       // PERFEPP: 0 = производительность … 100 = экономия
        public int Park = 50;      // CPMINCORES: минимум активных ядер, %
        public int CpuFreq = 0;    // PROCFREQMAX, МГц; 0 = без ограничения
        // Видеокарта (nvidia-smi)
        public int GpuMax = 0;     // предел частоты ядра, МГц; 0 = без ограничения
        public int MemMax = 0;     // предел частоты видеопамяти, МГц; 0 = без ограничения
        // Вентиляторы (MSI EC): silent / auto / max
        public string Fan = "auto";
        // Экран
        public const int MaxRefresh = 9999;   // «максимальная частота монитора» (определяется на месте)
        public int Refresh = 0;    // Гц; 0 = не менять; MaxRefresh = максимальная из доступных
        public int Brightness = -1; // %; -1 = не менять

        public string Serialize()
        {
            return string.Join(";", new[] {
                "id=" + Id, "cpumax=" + CpuMax, "cpumin=" + CpuMin, "turbo=" + Turbo, "epp=" + Epp, "park=" + Park, "cpufreq=" + CpuFreq,
                "gpumax=" + GpuMax, "memmax=" + MemMax, "fan=" + Fan, "refresh=" + Refresh, "bright=" + Brightness });
        }

        public static Profile Parse(string s)
        {
            var kv = s.Split(';').Select(x => x.Split(new[] { '=' }, 2)).Where(x => x.Length == 2).ToDictionary(x => x[0].Trim(), x => x[1].Trim());
            string id; kv.TryGetValue("id", out id);
            var p = Default(id ?? "custom");
            Func<string, int, int> I = (k, d) => { string v; int r; return kv.TryGetValue(k, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out r) ? r : d; };
            p.CpuMax = Clamp(I("cpumax", p.CpuMax), 5, 100); p.CpuMin = Clamp(I("cpumin", p.CpuMin), 0, 100);
            p.Turbo = Clamp(I("turbo", p.Turbo), 0, 4); p.Epp = Clamp(I("epp", p.Epp), 0, 100); p.Park = Clamp(I("park", p.Park), 0, 100);
            p.CpuFreq = Math.Max(0, I("cpufreq", p.CpuFreq)); p.GpuMax = Math.Max(0, I("gpumax", p.GpuMax)); p.MemMax = Math.Max(0, I("memmax", p.MemMax));
            string f; if (kv.TryGetValue("fan", out f) && (f == "silent" || f == "auto" || f == "max")) p.Fan = f;
            p.Refresh = Math.Max(0, I("refresh", p.Refresh)); p.Brightness = Clamp(I("bright", p.Brightness), -1, 100);
            return p;
        }

        static int Clamp(int v, int a, int b) { return v < a ? a : v > b ? b : v; }

        public Profile Clone() { return Parse(Serialize()); }

        public static Profile Default(string id)
        {
            switch (id)
            {
                case "eco":
                    return new Profile { Id = "eco", Name = "Эко", Glyph = "", Desc = "От батареи: тихо, прохладно, дольше работает",
                        CpuMax = 99, CpuMin = 5, Turbo = 0, Epp = 80, Park = 10, CpuFreq = 0, GpuMax = 1200, MemMax = 0, Fan = "silent", Refresh = 60, Brightness = 50 };
                case "balance":
                    return new Profile { Id = "balance", Name = "Баланс", Glyph = "", Desc = "Обычная работа: учёба, браузер, видео",
                        CpuMax = 100, CpuMin = 5, Turbo = 1, Epp = 40, Park = 50, CpuFreq = 0, GpuMax = 0, MemMax = 0, Fan = "auto", Refresh = MaxRefresh, Brightness = -1 };
                case "game":
                    return new Profile { Id = "game", Name = "Игра", Glyph = "", Desc = "Всё на максимум под игры",
                        CpuMax = 100, CpuMin = 100, Turbo = 2, Epp = 0, Park = 100, CpuFreq = 0, GpuMax = 0, MemMax = 0, Fan = "max", Refresh = MaxRefresh, Brightness = -1 };
                default:
                    var c = Default("balance"); c.Id = "custom"; c.Name = "Свой"; c.Glyph = ""; c.Desc = "Ваши собственные настройки";
                    return c;
            }
        }
    }

    static class Profiles
    {
        public static readonly string[] Ids = { "eco", "balance", "game", "custom" };
        static string File_ { get { return Path.Combine(Store.Dir, "profiles.cfg"); } }
        static string ActiveFile { get { return Path.Combine(Store.Dir, "active-profile.cfg"); } }
        static string AutoFile { get { return Path.Combine(Store.Dir, "auto-battery.cfg"); } }

        static Dictionary<string, Profile> cache;

        public static Dictionary<string, Profile> All
        {
            get
            {
                if (cache != null) return cache;
                cache = Ids.ToDictionary(i => i, i => Profile.Default(i));
                try
                {
                    if (File.Exists(File_))
                        foreach (var l in File.ReadAllLines(File_, Encoding.UTF8))
                        {
                            var p = Profile.Parse(l);
                            if (cache.ContainsKey(p.Id)) cache[p.Id] = p;
                        }
                }
                catch { }
                MigrateRefresh();
                return cache;
            }
        }

        /// Раньше по умолчанию стояло ровно 144 Гц; теперь — «максимальная частота монитора». Один раз переносим старое значение по умолчанию.
        static void MigrateRefresh()
        {
            try
            {
                var mark = Path.Combine(Store.Dir, "refresh-max.done");
                if (File.Exists(mark)) return;
                bool changed = false;
                foreach (var id in new[] { "balance", "game", "custom" })
                    if (cache[id].Refresh == 144) { cache[id].Refresh = Profile.MaxRefresh; changed = true; }
                if (changed) Save();
                Directory.CreateDirectory(Store.Dir); File.WriteAllText(mark, "1");
            }
            catch { }
        }

        public static Profile Get(string id) { Profile p; return All.TryGetValue(id ?? "", out p) ? p : null; }

        public static void Save()
        {
            Directory.CreateDirectory(Store.Dir);
            File.WriteAllLines(File_, Ids.Select(i => All[i].Serialize()).ToArray(), Encoding.UTF8);
        }

        public static void Reset(string id) { All[id] = Profile.Default(id); Save(); }

        public static string ActiveId
        {
            get { try { return File.Exists(ActiveFile) ? File.ReadAllText(ActiveFile).Trim() : null; } catch { return null; } }
            set { Directory.CreateDirectory(Store.Dir); if (value == null) File.Delete(ActiveFile); else File.WriteAllText(ActiveFile, value); }
        }

        public static bool AutoBattery
        {
            get { try { return File.Exists(AutoFile) && File.ReadAllText(AutoFile).Trim() == "1"; } catch { return false; } }
            set { Directory.CreateDirectory(Store.Dir); File.WriteAllText(AutoFile, value ? "1" : "0"); }
        }
    }

    /// Собственная схема питания «Gula Fast» — остальные схемы Windows не трогаются.
    static class PowerPlan
    {
        public const string Guid = "9d3a6b2e-6a7b-4c1f-9b5e-67616d65626f";
        const string Balanced = "381b4222-f694-41f0-9685-ff5bb260df2e";
        static string PrevFile { get { return Path.Combine(Store.Dir, "prev-scheme.cfg"); } }

        public static void Ensure()
        {
            if (Boost.RunCmd("powercfg", "/list").ToLower().IndexOf(Guid) < 0)
            {
                Boost.RunCmd("powercfg", "-duplicatescheme " + Balanced + " " + Guid);
                Boost.RunCmd("powercfg", "-changename " + Guid + " \"Gula Fast\" \"Режимы Gula Fast\"");
            }
        }

        public static void Set(string alias, int v)
        {
            Boost.RunCmd("powercfg", "/setacvalueindex " + Guid + " SUB_PROCESSOR " + alias + " " + v);
            Boost.RunCmd("powercfg", "/setdcvalueindex " + Guid + " SUB_PROCESSOR " + alias + " " + v);
        }

        public static void Activate()
        {
            var cur = Boost.GetActiveScheme();
            if (cur != null && cur != Guid && !File.Exists(PrevFile)) File.WriteAllText(PrevFile, cur);
            Boost.RunCmd("powercfg", "/setactive " + Guid);
        }

        /// Вернуть схему, которая была до Gula Fast.
        public static string RestorePrevious()
        {
            string prev = File.Exists(PrevFile) ? File.ReadAllText(PrevFile).Trim() : Boost.Ultimate;
            if (Boost.RunCmd("powercfg", "/list").ToLower().IndexOf(prev) < 0) prev = Balanced;
            Boost.RunCmd("powercfg", "/setactive " + prev);
            try { File.Delete(PrevFile); } catch { }
            return prev;
        }
    }

    /// Частота обновления и яркость экрана.
    static class Display
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }
        [DllImport("user32.dll", CharSet = CharSet.Ansi)] static extern bool EnumDisplaySettingsA(string dev, int mode, ref DEVMODE dm);
        [DllImport("user32.dll", CharSet = CharSet.Ansi)] static extern int ChangeDisplaySettingsExA(string dev, ref DEVMODE dm, IntPtr hwnd, int flags, IntPtr lp);
        const int ENUM_CURRENT = -1, DM_FREQ = 0x400000, CDS_UPDATEREGISTRY = 1;

        static DEVMODE New() { var d = new DEVMODE(); d.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)); return d; }

        public static int Current() { var d = New(); return EnumDisplaySettingsA(null, ENUM_CURRENT, ref d) ? d.dmDisplayFrequency : 0; }

        public static int[] Rates()
        {
            var cur = New(); if (!EnumDisplaySettingsA(null, ENUM_CURRENT, ref cur)) return new int[0];
            var set = new SortedSet<int>();
            for (int i = 0; ; i++)
            {
                var d = New();
                if (!EnumDisplaySettingsA(null, i, ref d)) break;
                if (d.dmPelsWidth == cur.dmPelsWidth && d.dmPelsHeight == cur.dmPelsHeight && d.dmBitsPerPel == cur.dmBitsPerPel && d.dmDisplayFrequency > 1) set.Add(d.dmDisplayFrequency);
            }
            return set.ToArray();
        }

        public static string SetRefresh(int hz)
        {
            if (hz <= 0) return null;
            var rates = Rates();
            if (rates.Length == 0) return "экран: частоты обновления недоступны";
            if (hz >= Profile.MaxRefresh) hz = rates.Max();   // «максимальная»: берём самую высокую, которую поддерживает монитор в текущем разрешении
            if (!rates.Contains(hz))
            {
                // нет такой частоты: для «быстрых» режимов берём максимальную, для экономных — минимальную
                int alt = hz >= 100 ? rates.Max() : rates.Where(x => x >= 50).DefaultIfEmpty(rates.Min()).Min();
                if (alt == hz) return null;
                hz = alt;
            }
            if (Current() == hz) return "экран: " + hz + " Гц";
            var d = New(); EnumDisplaySettingsA(null, ENUM_CURRENT, ref d);
            d.dmDisplayFrequency = hz; d.dmFields = DM_FREQ;
            int r = ChangeDisplaySettingsExA(null, ref d, IntPtr.Zero, CDS_UPDATEREGISTRY, IntPtr.Zero);
            return r == 0 ? "экран: " + hz + " Гц" : "экран: не удалось сменить частоту (код " + r + ")";
        }

        public static int GetBrightness()
        {
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                    foreach (ManagementObject o in s.Get()) return Convert.ToInt32(o["CurrentBrightness"]);
            }
            catch { }
            return -1;
        }

        public static string SetBrightness(int pct)
        {
            if (pct < 0) return null;
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods"))
                    foreach (ManagementObject o in s.Get()) { o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)pct }); return "яркость " + pct + "%"; }
            }
            catch (Exception ex) { return "яркость: " + ex.Message; }
            return "яркость: не поддерживается";
        }
    }

    /// Применение режима к железу. Выполняется в помощнике с правами администратора.
    static class HwApply
    {
        static string Smi { get { var p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "nvidia-smi.exe"); return File.Exists(p) ? p : null; } }

        public static string Apply(Profile p)
        {
            var log = new List<string>();
            // Процессор
            PowerPlan.Ensure();
            PowerPlan.Set("PROCTHROTTLEMAX", p.CpuMax);
            PowerPlan.Set("PROCTHROTTLEMIN", Math.Min(p.CpuMin, p.CpuMax));
            PowerPlan.Set("PERFBOOSTMODE", p.Turbo);
            PowerPlan.Set("PERFEPP", p.Epp);
            PowerPlan.Set("CPMINCORES", p.Park);
            PowerPlan.Set("PROCFREQMAX", p.CpuFreq);
            PowerPlan.Set("SYSCOOLPOL", p.Fan == "silent" ? 0 : 1);
            PowerPlan.Activate();
            log.Add(string.Format("процессор: макс {0}%, мин {1}%, турбо {2}, {3}", p.CpuMax, Math.Min(p.CpuMin, p.CpuMax),
                new[] { "выкл", "вкл", "агрессивный", "эффективный", "эфф. агрессивный" }[p.Turbo], p.CpuFreq > 0 ? "предел " + p.CpuFreq + " МГц" : "без предела частоты"));
            // Видеокарта
            var smi = Smi;
            if (smi != null)
            {
                Boost.RunCmd(smi, p.GpuMax > 0 ? "-lgc 210," + p.GpuMax : "-rgc");
                Boost.RunCmd(smi, p.MemMax > 0 ? "-lmc 405," + p.MemMax : "-rmc");
                log.Add("видеокарта: " + (p.GpuMax > 0 ? "ядро до " + p.GpuMax + " МГц" : "ядро без ограничений") + ", " + (p.MemMax > 0 ? "память до " + p.MemMax + " МГц" : "память без ограничений"));
            }
            // Вентиляторы
            if (Cooler.Supported) log.Add(Cooler.SetFan(p.Fan));
            // Экран меняется на стороне программы (Agent.Apply): служба не имеет доступа к экрану пользователя
            return string.Join("\n", log);
        }

        /// Вернуть всё как было до Gula Fast.
        public static string Defaults()
        {
            var log = new List<string>();
            var prev = PowerPlan.RestorePrevious();
            log.Add("схема питания Windows возвращена");
            var smi = Smi;
            if (smi != null) { Boost.RunCmd(smi, "-rgc"); Boost.RunCmd(smi, "-rmc"); log.Add("видеокарта: ограничения сняты"); }
            if (Cooler.Supported) log.Add(Cooler.SetFan("auto"));
            return string.Join("\n", log);
        }
    }
}
