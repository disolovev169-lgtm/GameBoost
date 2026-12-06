// Gula Fast — анализ компьютера: что нагружает систему и что можно безопасно выключить.
// Все действия обратимы (автозагрузка, настройки) или требуют подтверждения (закрытие программ).
// Системные процессы, антивирус, драйверы, Steam и сам Gula Fast не трогаются никогда.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace GameBoost
{
    public class ProcInfo
    {
        public string Name = "", Title = "", Path = "", Tip = "";
        public List<int> Pids = new List<int>();
        public double Cpu; public long RamMb;
        public bool CanClose;      // пользовательская программа — можно закрыть
        public bool Suggest;       // известная лишняя фоновая программа — предлагаем закрыть при оптимизации
    }

    public class StartupItem
    {
        public string Name = "", Command = "", Location = "", Tip = "";
        public bool Enabled, CanChange, Suggest;
        internal string ApprovedKey, ApprovedName;   // HKCU ...\StartupApproved\Run | StartupFolder
    }

    public class Check
    {
        public string Id = "", Title = "", Detail = "", Fix = "";   // Fix — текст кнопки; "" — только совет
        public int Level;            // 0 — всё хорошо, 1 — совет, 2 — проблема
        public bool Suggest;         // включить в «Оптимизировать»
    }

    static class Analyzer
    {
        // ---------- что нельзя трогать никогда ----------
        static readonly HashSet<string> Protected = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System", "Idle", "Registry", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "lsaiso", "svchost", "fontdrvhost",
            "dwm", "explorer", "sihost", "ctfmon", "taskhostw", "RuntimeBroker", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost",
            "SearchIndexer", "SearchApp", "TextInputHost", "ApplicationFrameHost", "SecurityHealthService", "SecurityHealthSystray", "MsMpEng",
            "MpDefenderCoreService", "NisSrv", "smartscreen", "audiodg", "conhost", "dllhost", "spoolsv", "WmiPrvSE", "Memory Compression",
            "LockApp", "WUDFHost", "dasHost", "SgrmBroker", "MsMpEngCP", "NVDisplay.Container", "nvcontainer", "RtkAudUService64",
            "IntelGraphicsSoftware", "igfxEM", "MSI.CentralServer", "MSI_Central_Service", "MSI.TerminalServer", "MSIAPService", "DCv2",
            "GulaFast", "GulaFastHelper", "GameBoost", "GameBoostHelper", "steam", "steamservice", "steamwebhelper", "OneDrive.Sync.Service", "CompPkgSrv", "WindowsTerminal",
            "powershell", "pwsh", "cmd", "claude", "Claude", "node", "msiexec", "TrustedInstaller", "TiWorker", "MoUsoCoreWorker", "usocoreworker",
            "msedgewebview2", "WebViewHost", "CrossDeviceService", "AggregatorHost", "backgroundTaskHost", "SystemSettings", "UserOOBEBroker"
        };

        /// Известные «лишние в фоне» программы: имя процесса → пояснение. Закрывать при оптимизации безопасно.
        static readonly Dictionary<string, string> Background = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Overwolf", "Оверлей для игр: держит в памяти браузер и фоновые службы" }, { "OverwolfBrowser", "часть Overwolf" },
            { "OverwolfHelper", "часть Overwolf" }, { "OverwolfHelper64", "часть Overwolf" },
            { "OneDrive", "Синхронизация OneDrive — в игре можно поставить на паузу" },
            { "msedge", "Microsoft Edge (часто работает в фоне, даже когда окна закрыты)" },
            { "Teams", "Microsoft Teams" }, { "ms-teams", "Microsoft Teams" }, { "Skype", "Skype" },
            { "Widgets", "Виджеты Windows" }, { "WidgetService", "Виджеты Windows" },
            { "PhoneExperienceHost", "«Связь с телефоном»" }, { "YourPhone", "«Связь с телефоном»" },
            { "browser_assistant", "Помощник Opera GX" }, { "EpicGamesLauncher", "Лаунчер Epic Games" },
            { "EADesktop", "Лаунчер EA" }, { "Battle.net", "Лаунчер Battle.net" }, { "upc", "Лаунчер Ubisoft Connect" },
            { "AdobeARM", "Обновлятор Adobe" }, { "AcroCEF", "Adobe Acrobat" }, { "CCXProcess", "Adobe Creative Cloud" },
            { "Creative Cloud", "Adobe Creative Cloud" }, { "GoogleDriveFS", "Google Диск" }, { "Dropbox", "Dropbox" },
            { "YandexDisk2", "Яндекс Диск" }, { "WinStore.App", "Microsoft Store" }, { "GameBar", "Игровая панель Xbox" },
            { "GameBarFTServer", "Игровая панель Xbox" }, { "Cortana", "Кортана" }, { "MicrosoftEdgeUpdate", "Обновлятор Edge" }
        };
        /// Голос/музыка — не закрываем без явного выбора.
        static readonly HashSet<string> Personal = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "Discord", "Spotify", "Telegram", "WhatsApp", "TeamSpeak3", "ts3client_win64", "Viber" };

        static readonly string[] Browsers = { "opera", "chrome", "firefox", "browser", "yandex", "brave", "vivaldi" };

        // ---------- процессы ----------
        /// Замерить нагрузку процессов за ms миллисекунд. Возвращает группы по имени программы, самые тяжёлые сверху.
        public static List<ProcInfo> SampleProcesses(int ms)
        {
            int session = Process.GetCurrentProcess().SessionId;
            var first = new Dictionary<int, TimeSpan>();
            foreach (var p in Process.GetProcesses())
            {
                try { first[p.Id] = p.TotalProcessorTime; } catch { }
            }
            var sw = Stopwatch.StartNew();
            Thread.Sleep(ms);
            double elapsed = sw.Elapsed.TotalMilliseconds * Environment.ProcessorCount;

            var groups = new Dictionary<string, ProcInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    var name = p.ProcessName;
                    ProcInfo g;
                    if (!groups.TryGetValue(name, out g)) { g = new ProcInfo { Name = name }; groups[name] = g; }
                    g.Pids.Add(p.Id);
                    g.RamMb += p.WorkingSet64 / 1048576;
                    TimeSpan t0;
                    if (first.TryGetValue(p.Id, out t0)) { try { g.Cpu += (p.TotalProcessorTime - t0).TotalMilliseconds / elapsed * 100; } catch { } }
                    if (string.IsNullOrEmpty(g.Path)) { try { g.Path = p.MainModule.FileName; } catch { } }
                    bool mine = false; try { mine = p.SessionId == session && session != 0; } catch { }
                    if (mine && !Protected.Contains(name) && !g.CanClose) g.CanClose = true;
                }
                catch { }
            }
            foreach (var g in groups.Values)
            {
                if (Protected.Contains(g.Name)) g.CanClose = false;
                try { if (!string.IsNullOrEmpty(g.Path)) { var fv = FileVersionInfo.GetVersionInfo(g.Path); g.Title = (fv.FileDescription ?? "").Trim(); } } catch { }
                if (string.IsNullOrEmpty(g.Title)) g.Title = g.Name;
                string tip;
                if (Background.TryGetValue(g.Name, out tip)) { g.Tip = tip; g.Suggest = g.CanClose; }
                else if (Personal.Contains(g.Name)) g.Tip = "Голос / музыка — закрывайте, только если сейчас не нужно";
                else if (Browsers.Any(b => g.Name.Equals(b, StringComparison.OrdinalIgnoreCase))) g.Tip = "Браузер: открытые вкладки едят память и процессор";
                else if ((g.Name.StartsWith("GulaFast", StringComparison.OrdinalIgnoreCase) || g.Name.StartsWith("GameBoost", StringComparison.OrdinalIgnoreCase))) g.Tip = "Это Gula Fast";
                else if (g.Name.Equals("msedgewebview2", StringComparison.OrdinalIgnoreCase)) g.Tip = "Движок окон других программ (виджеты, лаунчеры) — закрывать нельзя";
                else if (g.Name.StartsWith("steam", StringComparison.OrdinalIgnoreCase)) g.Tip = "Steam — нужен для запуска игр, не трогаем";
                else if (new[] { "claude", "powershell", "pwsh", "cmd", "node", "WindowsTerminal", "conhost" }.Any(x => g.Name.Equals(x, StringComparison.OrdinalIgnoreCase))) g.Tip = "Рабочая программа — не трогаем";
                else if (g.Name.StartsWith("MSI", StringComparison.OrdinalIgnoreCase) || g.Name == "DCv2" || g.Name.StartsWith("NVDisplay") || g.Name.StartsWith("nvcontainer") || g.Name.StartsWith("Rtk") || g.Name.StartsWith("Intel") || g.Name.StartsWith("igfx")) g.Tip = "Драйвер или служба ноутбука — не трогаем";
                else if (g.Name == "MsMpEng" || g.Name.StartsWith("SecurityHealth") || g.Name == "NisSrv" || g.Name.StartsWith("MpDefender")) g.Tip = "Антивирус Windows — не трогаем";
                else if (Protected.Contains(g.Name)) g.Tip = "Системный процесс Windows — не трогаем";
                else if (g.CanClose) g.Tip = "Ваша программа";
                else g.Tip = "Служба Windows или драйвера";
                g.Cpu = Math.Round(Math.Max(0, g.Cpu), 1);
            }
            return groups.Values.Where(g => g.Name != "Idle").OrderByDescending(g => g.Cpu * 40 + g.RamMb / 25.0).ToList();
        }

        /// Закрыть программу: сначала вежливо (как крестиком), через 3 секунды — принудительно.
        public static int Close(ProcInfo g)
        {
            if (!g.CanClose || Protected.Contains(g.Name)) return 0;
            int closed = 0;
            var ps = g.Pids.Select(id => { try { return Process.GetProcessById(id); } catch { return null; } }).Where(p => p != null).ToList();
            foreach (var p in ps) { try { if (p.MainWindowHandle != IntPtr.Zero) p.CloseMainWindow(); } catch { } }
            foreach (var p in ps)
            {
                try
                {
                    if (!p.WaitForExit(p.MainWindowHandle != IntPtr.Zero ? 3000 : 0)) p.Kill();
                    closed++;
                }
                catch { }
            }
            return closed;
        }

        // ---------- автозагрузка ----------
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ApprovedRun = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        const string ApprovedFolder = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";

        /// Можно отключить без последствий (по имени записи/команды).
        static readonly string[] SafeToDisable = { "overwolf", "onedrive", "msedge", "microsoftedgeautolaunch", "teams", "skype", "discord", "spotify",
            "epicgames", "eadesktop", "battle.net", "upc", "ubisoft", "opera gx browser assistant", "browser_assistant", "adobe", "ccxprocess", "googledrive",
            "dropbox", "yandexdisk", "steam", "telegram", "whatsapp", "viber", "cortana", "yourphone", "phoneexperiencehost" };
        /// Не предлагаем отключать (драйверы, защита, MSI, VPN).
        static readonly string[] Keep = { "securityhealth", "rtk", "realtek", "nvidia", "nv", "igfx", "intel", "msi", "dragon center", "vpn", "outline", "gameboost", "gulafast", "gula fast", "defender" };

        static bool Approved(RegistryKey root, string key, string name, out bool exists)
        {
            exists = false;
            using (var k = root.OpenSubKey(key))
            {
                var b = k == null ? null : k.GetValue(name) as byte[];
                if (b == null || b.Length == 0) return true;
                exists = true;
                return (b[0] & 1) == 0;   // 02/06 — включено, 03/07 — выключено
            }
        }

        public static List<StartupItem> Startup()
        {
            var list = new List<StartupItem>();
            Action<RegistryKey, string, string, bool> fromRun = (root, key, where, changeable) =>
            {
                using (var k = root.OpenSubKey(key))
                {
                    if (k == null) return;
                    foreach (var n in k.GetValueNames())
                    {
                        if (string.IsNullOrEmpty(n)) continue;
                        bool ex; var on = Approved(root, root == Registry.CurrentUser ? ApprovedRun : ApprovedRun, n, out ex);
                        list.Add(new StartupItem { Name = n, Command = Convert.ToString(k.GetValue(n)), Location = where, Enabled = on, CanChange = changeable, ApprovedKey = ApprovedRun, ApprovedName = n });
                    }
                }
            };
            fromRun(Registry.CurrentUser, RunKey, "Для вас", true);
            fromRun(Registry.LocalMachine, RunKey, "Для всех пользователей", false);
            try
            {
                using (var lm32 = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32))
                using (var k = lm32.OpenSubKey(RunKey))
                    if (k != null)
                        foreach (var n in k.GetValueNames())
                            if (!string.IsNullOrEmpty(n) && !list.Any(x => x.Name == n))
                                list.Add(new StartupItem { Name = n, Command = Convert.ToString(k.GetValue(n)), Location = "Для всех пользователей", Enabled = true, CanChange = false });
            }
            catch { }
            var folder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            if (Directory.Exists(folder))
                foreach (var f in Directory.GetFiles(folder).Where(f => !f.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)))
                {
                    bool ex; var on = Approved(Registry.CurrentUser, ApprovedFolder, Path.GetFileName(f), out ex);
                    list.Add(new StartupItem { Name = Path.GetFileNameWithoutExtension(f), Command = f, Location = "Папка «Автозагрузка»", Enabled = on, CanChange = true, ApprovedKey = ApprovedFolder, ApprovedName = Path.GetFileName(f) });
                }
            foreach (var s in list)
            {
                var hay = (s.Name + " " + s.Command).ToLowerInvariant();
                bool keep = Keep.Any(x => hay.Contains(x));
                s.Suggest = s.CanChange && s.Enabled && !keep && SafeToDisable.Any(x => hay.Contains(x));
                s.Tip = keep ? "Драйвер, защита или важная служба — лучше оставить"
                      : s.Suggest ? "Можно отключить: запустите вручную, когда понадобится"
                      : !s.CanChange ? "Общая для всех пользователей — меняется в «Диспетчере задач»"
                      : "Ваша программа";
            }
            return list.OrderByDescending(s => s.Enabled).ThenByDescending(s => s.Suggest).ThenBy(s => s.Name).ToList();
        }

        /// Включить/выключить автозапуск (как переключатель в «Диспетчере задач»; программа не удаляется).
        public static void SetStartup(StartupItem s, bool on)
        {
            if (!s.CanChange || s.ApprovedKey == null) return;
            using (var k = Registry.CurrentUser.CreateSubKey(s.ApprovedKey))
            {
                var b = new byte[12];
                b[0] = (byte)(on ? 2 : 3);
                if (!on) BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(b, 4);
                k.SetValue(s.ApprovedName, b, RegistryValueKind.Binary);
            }
            s.Enabled = on;
        }

        // ---------- проверки системы ----------
        const string DvrKey = @"System\GameConfigStore", CaptureKey = @"Software\Microsoft\Windows\CurrentVersion\GameDVR", GameBarKey = @"Software\Microsoft\GameBar";

        static int RegInt(string key, string name, int def)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(key)) { var v = k == null ? null : k.GetValue(name); return v == null ? def : Convert.ToInt32(v); }
        }

        public static long TempBytes(out int files)
        {
            long sum = 0; files = 0;
            var cutoff = DateTime.Now.AddDays(-1);
            try
            {
                foreach (var f in new DirectoryInfo(Path.GetTempPath()).EnumerateFiles("*", SearchOption.AllDirectories))
                {
                    try { if (f.LastWriteTime < cutoff) { sum += f.Length; files++; } } catch { }
                }
            }
            catch { }
            return sum;
        }

        public static List<Check> Checks()
        {
            var c = new List<Check>();
            // память
            double used, total; SysInfo.Ram(out used, out total);
            if (total > 0)
            {
                var pct = used / total * 100;
                c.Add(new Check { Id = "ram", Level = pct > 85 ? 2 : pct > 70 ? 1 : 0, Title = "Оперативная память: занято " + used.ToString("0.0") + " из " + total.ToString("0.0") + " ГБ (" + (int)pct + "%)",
                    Detail = pct > 85 ? "Памяти почти не осталось — игры будут подтормаживать. Закройте тяжёлые программы из списка выше." : pct > 70 ? "Памяти занято много — перед игрой стоит закрыть лишнее." : "Свободной памяти достаточно." });
            }
            // диски
            foreach (var d in DriveInfo.GetDrives().Where(x => x.DriveType == DriveType.Fixed && x.IsReady))
            {
                var free = d.AvailableFreeSpace * 100.0 / d.TotalSize;
                if (free < 15)
                    c.Add(new Check { Id = "disk" + d.Name[0], Level = free < 8 ? 2 : 1, Title = "Диск " + d.Name.TrimEnd('\\') + ": свободно " + (d.AvailableFreeSpace / 1073741824.0).ToString("0") + " ГБ (" + (int)free + "%)",
                        Detail = "SSD сильно замедляется, когда заполнен почти полностью, а игры не смогут скачать обновления. Освободите хотя бы 15% (удалите ненужные игры и файлы)." });
            }
            // временные файлы
            int tf; var tb = TempBytes(out tf);
            c.Add(new Check { Id = "temp", Level = tb > 1073741824 ? 2 : tb > 300 * 1048576 ? 1 : 0, Suggest = tb > 100 * 1048576,
                Title = "Временные файлы: " + (tb / 1048576) + " МБ (" + tf + " файлов старше суток)",
                Detail = tb > 100 * 1048576 ? "Мусор от установщиков и программ. Удаляются только файлы старше суток, занятые пропускаются." : "Мусора почти нет.",
                Fix = tb > 100 * 1048576 ? "Очистить" : "" });
            // аптайм
            var up = TimeSpan.FromMilliseconds(Environment.TickCount & int.MaxValue);
            if (up.TotalDays >= 3)
                c.Add(new Check { Id = "uptime", Level = 1, Title = "Компьютер работает без перезагрузки " + (int)up.TotalDays + " дн.",
                    Detail = "За долгое время копятся утечки памяти и зависшие процессы. Перезагрузите компьютер через «Пуск → Выключение → Перезагрузка» (обычное «Завершение работы» при быстром запуске этого не делает)." });
            // фоновая запись Xbox
            bool dvr = RegInt(DvrKey, "GameDVR_Enabled", 1) == 1 || RegInt(CaptureKey, "AppCaptureEnabled", 0) == 1;
            c.Add(new Check { Id = "dvr", Level = dvr ? 2 : 0, Suggest = dvr, Fix = dvr ? "Выключить" : "",
                Title = "Фоновая запись игр Xbox: " + (dvr ? "включена" : "выключена"),
                Detail = dvr ? "Постоянно пишет последние минуты игры на диск и отнимает FPS. Нажмите, чтобы выключить (запись по кнопке Win+Alt+R останется)." : "Не мешает играм." });
            // игровой режим
            bool gm = RegInt(GameBarKey, "AutoGameModeEnabled", 1) == 1;
            c.Add(new Check { Id = "gamemode", Level = gm ? 0 : 1, Suggest = !gm, Fix = gm ? "" : "Включить",
                Title = "Игровой режим Windows: " + (gm ? "включён" : "выключен"),
                Detail = gm ? "Windows отдаёт игре приоритет и не ставит обновления во время игры." : "Включите — Windows будет отдавать приоритет игре." });
            // питание
            var ps = System.Windows.Forms.SystemInformation.PowerStatus;
            var scheme = Boost.GetActiveScheme() ?? "";
            bool saver = scheme == "a1841308-3541-4fab-bc81-f71556f20b4a";   // «Экономия энергии»
            bool onAc = ps.PowerLineStatus != System.Windows.Forms.PowerLineStatus.Offline;
            if (saver && onAc)
                c.Add(new Check { Id = "power", Level = 2, Fix = "Режимы", Title = "Схема питания «Экономия энергии» при подключённой зарядке",
                    Detail = "Процессор и видеокарта работают вполсилы. Включите режим «Баланс» или «Игра» во вкладке «Режимы»." });
            // много автозагрузки
            int startOn = Startup().Count(s => s.Enabled);
            if (startOn >= 8)
                c.Add(new Check { Id = "startup", Level = 1, Title = "В автозагрузке " + startOn + " программ", Detail = "Каждая замедляет включение компьютера и висит в фоне. Отключите лишние в списке ниже." });
            return c.OrderByDescending(x => x.Level).ToList();
        }

        // ---------- исправления (с запоминанием для отката) ----------
        static string UndoFile { get { return Path.Combine(Store.Dir, "optimizer-undo.cfg"); } }

        static void Remember(string line)
        {
            Directory.CreateDirectory(Store.Dir);
            File.AppendAllText(UndoFile, line + Environment.NewLine, Encoding.UTF8);
        }

        public static bool HasUndo { get { return File.Exists(UndoFile) && File.ReadAllLines(UndoFile).Any(l => l.Trim().Length > 0); } }

        /// Исправить пункт проверки. Возвращает описание сделанного.
        public static string Fix(string id)
        {
            switch (id)
            {
                case "temp":
                    long freed = 0; int n = 0; var cutoff = DateTime.Now.AddDays(-1);
                    foreach (var f in new DirectoryInfo(Path.GetTempPath()).EnumerateFiles("*", SearchOption.AllDirectories).ToList())
                    {
                        try { if (f.LastWriteTime < cutoff && f.FullName.IndexOf(@"\claude\", StringComparison.OrdinalIgnoreCase) < 0) { var l = f.Length; f.Delete(); freed += l; n++; } } catch { }
                    }
                    return "временные файлы: удалено " + n + " (" + (freed / 1048576) + " МБ)";
                case "dvr":
                    Remember("reg|" + DvrKey + "|GameDVR_Enabled|" + RegInt(DvrKey, "GameDVR_Enabled", 1));
                    Remember("reg|" + CaptureKey + "|AppCaptureEnabled|" + RegInt(CaptureKey, "AppCaptureEnabled", 0));
                    using (var k = Registry.CurrentUser.CreateSubKey(DvrKey)) k.SetValue("GameDVR_Enabled", 0, RegistryValueKind.DWord);
                    using (var k = Registry.CurrentUser.CreateSubKey(CaptureKey)) k.SetValue("AppCaptureEnabled", 0, RegistryValueKind.DWord);
                    return "фоновая запись Xbox выключена";
                case "gamemode":
                    Remember("reg|" + GameBarKey + "|AutoGameModeEnabled|" + RegInt(GameBarKey, "AutoGameModeEnabled", 1));
                    using (var k = Registry.CurrentUser.CreateSubKey(GameBarKey)) k.SetValue("AutoGameModeEnabled", 1, RegistryValueKind.DWord);
                    return "игровой режим Windows включён";
            }
            return null;
        }

        public static void DisableStartupRemember(StartupItem s)
        {
            if (!s.CanChange || !s.Enabled) return;
            Remember("startup|" + s.ApprovedKey + "|" + s.ApprovedName);
            SetStartup(s, false);
        }

        /// Вернуть всё, что меняла оптимизация (автозагрузка и настройки). Закрытые программы просто запускаются снова вручную.
        public static int Undo()
        {
            if (!File.Exists(UndoFile)) return 0;
            int n = 0;
            foreach (var l in File.ReadAllLines(UndoFile, Encoding.UTF8).Reverse())
            {
                var p = l.Split('|');
                try
                {
                    if (p[0] == "startup" && p.Length >= 3)
                    {
                        using (var k = Registry.CurrentUser.CreateSubKey(p[1])) { var b = new byte[12]; b[0] = 2; k.SetValue(p[2], b, RegistryValueKind.Binary); }
                        n++;
                    }
                    else if (p[0] == "reg" && p.Length >= 4)
                    {
                        using (var k = Registry.CurrentUser.CreateSubKey(p[1])) k.SetValue(p[2], int.Parse(p[3]), RegistryValueKind.DWord);
                        n++;
                    }
                }
                catch { }
            }
            File.Delete(UndoFile);
            return n;
        }
    }
}
