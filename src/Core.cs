// Gula Fast — логика: игры, настройки, оптимизация, Steam.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace GameBoost
{
    public class Game
    {
        public string Name = "", Exe = "", Args = "", AppId = "";
        public bool KillBg = true, KillBrowser = false, HighPrio = true, Power = true, FlushDns = true, NoFso = false, CoolBoost = true, Quiet = true;
        public bool Cores = false, Eco = true, Timer = false, Ram = false;   // быстрые ядра, экономный фон, таймер 1 мс, очистка ОЗУ

        public string ProcName { get { return Path.GetFileNameWithoutExtension(Exe ?? ""); } }

        static string B(bool b) { return b ? "1" : "0"; }
        public string Serialize()
        {
            return string.Join("\t", new[] { Name, Exe, Args, AppId, B(KillBg), B(KillBrowser), B(HighPrio), B(Power), B(FlushDns), B(NoFso), B(CoolBoost), B(Quiet), B(Cores), B(Eco), B(Timer), B(Ram) });
        }
        public static Game Parse(string line)
        {
            var p = line.Split('\t');
            if (p.Length < 10) return null;
            var g = new Game { Name = p[0], Exe = p[1], Args = p[2], AppId = p[3] };
            g.KillBg = p[4] == "1"; g.KillBrowser = p[5] == "1"; g.HighPrio = p[6] == "1";
            g.Power = p[7] == "1"; g.FlushDns = p[8] == "1"; g.NoFso = p[9] == "1";
            if (p.Length > 10) g.CoolBoost = p[10] == "1";
            if (p.Length > 11) g.Quiet = p[11] == "1";
            if (p.Length > 12) g.Cores = p[12] == "1";
            if (p.Length > 13) g.Eco = p[13] == "1";
            if (p.Length > 14) g.Timer = p[14] == "1";
            if (p.Length > 15) g.Ram = p[15] == "1";
            return g;
        }
        public override string ToString() { return Name; }
    }

    static class Store
    {
        // GAMEBOOST_DATA — другая папка данных (для автотестов, чтобы не трогать настоящие настройки)
        public static readonly string Dir = Environment.GetEnvironmentVariable("GAMEBOOST_DATA") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GulaFast");
        static string GamesFile { get { return Path.Combine(Dir, "games.cfg"); } }
        static string KillFile { get { return Path.Combine(Dir, "background.cfg"); } }
        public static string LogFile { get { return Path.Combine(Dir, "last-session.log"); } }

        // Edge не закрывается по умолчанию: у многих это основной браузер (для этого есть «Закрыть браузеры»)
        public const string DefaultKill = "Overwolf, OverwolfBrowser, OverwolfHelper, OverwolfHelper64, OneDrive, browser_assistant, WinStore.App, Widgets, PhoneExperienceHost, YourPhone, GameBar, Cortana";
        public const string Browsers = "opera, chrome, firefox, browser, yandex, msedge";

        // ---------- список игр: надёжное хранение ----------
        // • запись атомарная (через временный файл) + резервная копия games.cfg.bak;
        // • при сохранении список ОБЪЕДИНЯЕТСЯ с тем, что на диске: игру, добавленную другим окном/процессом,
        //   не затрёт устаревшая копия — из файла удаляется только то, что пользователь удалил сам;
        // • если файл повреждён/пуст — список берётся из резервной копии.
        static string GamesBak { get { return GamesFile + ".bak"; } }
        static readonly object gamesLock = new object();
        static readonly HashSet<string> removedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static string Key(Game g)
        {
            return string.IsNullOrEmpty(g.AppId) ? "exe:" + (g.Exe ?? "").Trim().ToLowerInvariant() : "steam:" + g.AppId;
        }

        public static bool GamesFileExists { get { return File.Exists(GamesFile) || File.Exists(GamesBak); } }

        const string Header = "#gameboost-games 2";

        /// Прочитать файл списка. null — файла нет или он повреждён (запись оборвалась на середине).
        static List<Game> ReadFile(string path)
        {
            for (int i = 0; i < 5; i++)
            {
                try
                {
                    if (!File.Exists(path)) return null;
                    var lines = File.ReadAllLines(path, Encoding.UTF8);
                    var games = lines.Where(l => !l.StartsWith("#")).Select(Game.Parse).Where(g => g != null).ToList();
                    if (lines.Length > 0 && lines[0] == Header)
                    {
                        // новый формат: в конце должна быть строка «#end <число игр>»
                        var end = lines.LastOrDefault(l => l.StartsWith("#end\t"));
                        int n;
                        if (end == null || !int.TryParse(end.Substring(5), out n) || n != games.Count) return null;
                    }
                    return games;
                }
                catch (IOException) { System.Threading.Thread.Sleep(100); }   // файл в эту секунду пишет другой процесс
            }
            return null;
        }

        public static List<Game> LoadGames()
        {
            lock (gamesLock)
            {
                var list = ReadFile(GamesFile);
                if (list == null || list.Count == 0)
                {
                    var bak = ReadFile(GamesBak);
                    if (bak != null && bak.Count > 0) return bak;   // основной файл пропал или обрезан — восстанавливаем из копии
                }
                return list ?? new List<Game>();
            }
        }

        /// Пользователь сам убрал игру из списка — только такие игры удаляются из файла.
        public static void MarkRemoved(Game g) { lock (gamesLock) removedKeys.Add(Key(g)); }
        public static void Unremove(Game g) { lock (gamesLock) removedKeys.Remove(Key(g)); }

        /// Сохранить список. Возвращает итоговый список (с играми, которые добавили в других окнах).
        public static List<Game> SaveGames(IEnumerable<Game> games)
        {
            lock (gamesLock)
            {
                Directory.CreateDirectory(Dir);
                var list = games.ToList();
                var keys = new HashSet<string>(list.Select(Key), StringComparer.OrdinalIgnoreCase);
                var disk = ReadFile(GamesFile);
                bool mainOk = disk != null && disk.Count > 0;
                if (!mainOk) disk = ReadFile(GamesBak) ?? new List<Game>();
                foreach (var d in disk)
                    if (!keys.Contains(Key(d)) && !removedKeys.Contains(Key(d))) { list.Add(d); keys.Add(Key(d)); }

                var tmp = GamesFile + ".tmp";
                var lines = new List<string> { Header };
                lines.AddRange(list.Select(g => g.Serialize()));
                lines.Add("#end\t" + list.Count);
                File.WriteAllLines(tmp, lines.ToArray(), Encoding.UTF8);
                // в резервную копию — только ЦЕЛЫЙ прежний файл (повреждённый не должен затереть хорошую копию)
                if (mainOk) File.Copy(GamesFile, GamesBak, true);
                if (File.Exists(GamesFile))
                {
                    try { File.Replace(tmp, GamesFile, null); }          // атомарная замена
                    catch { File.Copy(tmp, GamesFile, true); File.Delete(tmp); }
                }
                else File.Move(tmp, GamesFile);
                if (!File.Exists(GamesBak)) File.Copy(GamesFile, GamesBak, true);
                return list;
            }
        }
        public static string LoadKill()
        {
            return File.Exists(KillFile) ? File.ReadAllText(KillFile, Encoding.UTF8).Trim() : DefaultKill;
        }
        public static void SaveKill(string s)
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(KillFile, s, Encoding.UTF8);
        }
        public static string[] SplitNames(string s)
        {
            return s.Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Trim()).Where(x => x.Length > 0)
                    .Select(x => x.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? x.Substring(0, x.Length - 4) : x).ToArray();
        }
    }

    public class NetResult
    {
        public string Host = "";
        public double Median, Spread;
        public int Fail, Count;
        public bool Ok { get { return Median > 0; } }
        public int Grade { get { return !Ok ? 0 : (Median < 70 && Spread < 40 && Fail == 0) ? 3 : (Median < 130 && Fail <= 1) ? 2 : 1; } } // 3 отлично, 2 норм, 1 плохо
        public string Verdict { get { return new[] { "нет ответа", "плохо", "нормально", "отлично" }[Grade]; } }
    }

    static class Boost
    {
        public const string Ultimate = "c37db817-9c16-4b1a-9c0d-9966b41a365d";
        const string UltimateTemplate = "e9a42b02-d5df-448d-aa00-03f14749eb61";
        static readonly Regex GuidRx = new Regex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");

        public static string RunCmd(string exe, string args)
        {
            var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            using (var p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                return o;
            }
        }

        public static string GetActiveScheme()
        {
            var m = GuidRx.Match(RunCmd("powercfg", "/getactivescheme"));
            return m.Success ? m.Value.ToLower() : null;
        }

        public static void SetScheme(string guid)
        {
            if (guid == Ultimate && RunCmd("powercfg", "/list").ToLower().IndexOf(Ultimate) < 0)
                RunCmd("powercfg", "-duplicatescheme " + UltimateTemplate + " " + Ultimate);
            RunCmd("powercfg", "/setactive " + guid);
        }

        public static string KillList(IEnumerable<string> names, string keep, Action<string> log)
        {
            long freed = 0; int n = 0;
            var protect = Tune.ProtectSet();   // «Не трогать» из диалога «Фоновые программы»
            foreach (var name in names)
            {
                if (string.Equals(name, keep, StringComparison.OrdinalIgnoreCase) || string.Equals(name, "steam", StringComparison.OrdinalIgnoreCase)) continue;
                if (protect.Contains(name)) { log("  не трогаю (защищено): " + name); continue; }
                Process[] ps;
                try { ps = Process.GetProcessesByName(name); } catch { continue; }
                if (ps.Length == 0) continue;
                long mem = 0;
                foreach (var p in ps)
                {
                    try { mem += p.WorkingSet64; p.Kill(); n++; } catch { }
                    finally { p.Dispose(); }
                }
                freed += mem;
                log("  закрыто: " + name + " (" + ps.Length + " проц., " + (mem / 1048576) + " МБ)");
            }
            return n == 0 ? "фоновых программ не найдено" : ("закрыто процессов: " + n + ", освобождено ~" + (freed / 1048576) + " МБ ОЗУ");
        }

        public static void SetGpuPref(string exe)
        {
            if (string.IsNullOrEmpty(exe)) return;
            using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences"))
                k.SetValue(exe, "GpuPreference=2;");
        }

        public static void SetNoFso(string exe, bool on)
        {
            if (string.IsNullOrEmpty(exe)) return;
            using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers"))
            {
                if (on) k.SetValue(exe, "~ DISABLEDXMAXIMIZEDWINDOWEDMODE");
                else if (k.GetValue(exe) as string == "~ DISABLEDXMAXIMIZEDWINDOWEDMODE") k.DeleteValue(exe, false);
            }
        }

        public static string PingTest(string host, int count)
        {
            var times = new List<long>(); int lost = 0;
            using (var ping = new Ping())
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        var r = ping.Send(host, 1500);
                        if (r.Status == IPStatus.Success) times.Add(r.RoundtripTime); else lost++;
                    }
                    catch { lost++; }
                    Thread.Sleep(150);
                }
            if (times.Count == 0) return host + ": нет ответа (потери 100%)";
            double jitter = 0;
            for (int i = 1; i < times.Count; i++) jitter += Math.Abs(times[i] - times[i - 1]);
            if (times.Count > 1) jitter /= (times.Count - 1);
            return string.Format("{0}: пинг {1:0} мс (мин {2}, макс {3}), джиттер {4:0.0} мс, потери {5}%",
                host, times.Average(), times.Min(), times.Max(), jitter, lost * 100 / count);
        }

        /// Реальная задержка через HTTP (работает и через VPN, который подменяет ICMP-пинг).
        public static NetResult Http(string url, int count)
        {
            var res = new NetResult { Host = new Uri(url).Host, Count = count };
            var times = new List<double>();
            for (int i = 0; i < count + 1; i++)
            {
                var sw = Stopwatch.StartNew();
                try
                {
                    var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
                    req.Method = "GET"; req.Timeout = 3000; req.KeepAlive = true; req.UserAgent = "GulaFast";
                    using (var r = req.GetResponse()) { }
                    sw.Stop();
                    if (i > 0) times.Add(sw.Elapsed.TotalMilliseconds); // первый запрос — установка соединения
                }
                catch { if (i > 0) res.Fail++; }
                Thread.Sleep(200);
            }
            if (times.Count > 0)
            {
                times.Sort();
                res.Median = times[times.Count / 2];
                res.Spread = times[times.Count - 1] - times[0];
            }
            return res;
        }

        public static string HttpLatency(string url, int count)
        {
            var r = Http(url, count);
            if (!r.Ok) return r.Host + ": нет ответа";
            return string.Format("{0}: задержка {1:0} мс (разброс {2:0} мс), ошибок {3}/{4} — {5}", r.Host, r.Median, r.Spread, r.Fail, r.Count, r.Verdict);
        }

        public static bool WifiActive()
        {
            return NetworkInterface.GetAllNetworkInterfaces().Any(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);
        }
        public static bool VpnActive()
        {
            return NetworkInterface.GetAllNetworkInterfaces().Any(n => n.OperationalStatus == OperationalStatus.Up && Regex.IsMatch(n.Description + n.Name, "tap|tun|wireguard|vpn|outline", RegexOptions.IgnoreCase));
        }

        /// Сигналы для оверлея: игра появилась (pid) / закрылась.
        public static Action<int> GameStarted;
        public static Action GameEnded;
        /// Нужен ли помощник оверлею (задаёт интерфейс; в службе-помощнике не используется).
        public static Func<bool> OverlayNeedsAgent;

        // ---------- защита от «оборванной» сессии ----------
        // Пока идёт игра, в session.cfg записано, что вернуть. Если Gula Fast закрыли/убили посреди игры,
        // при следующем запуске настройки вернутся сами.
        static int sessions;
        /// Идёт ли сейчас игровая сессия (чтобы автоопределение не запускало вторую).
        public static bool SessionActive { get { return Thread.VolatileRead(ref sessions) == 1; } }
        static readonly ManualResetEvent stopEvt = new ManualResetEvent(false);
        static string SessionFile { get { return Path.Combine(Store.Dir, "session.cfg"); } }

        /// Попросить идущую сессию завершиться (вернуть настройки), не дожидаясь выхода из игры.
        public static void RequestStop() { stopEvt.Set(); }

        static void SaveSession(string plan, string profile, bool gameMode, int toast)
        {
            try { File.WriteAllLines(SessionFile, new[] { "plan=" + (plan ?? ""), "profile=" + (profile ?? ""), "game=" + (gameMode ? "1" : "0"), "toast=" + toast, "pid=" + Process.GetCurrentProcess().Id }, Encoding.UTF8); } catch { }
        }

        /// Вернуть настройки после сессии, которую оборвали (Gula Fast закрыли диспетчером задач, выключили ПК и т.п.).
        public static void RecoverInterrupted(Action<string> log)
        {
            try
            {
                if (!File.Exists(SessionFile)) return;
                var d = File.ReadAllLines(SessionFile, Encoding.UTF8).Select(l => l.Split(new[] { '=' }, 2)).Where(a => a.Length == 2).ToDictionary(a => a[0], a => a[1]);
                string v; int pid;
                // сессия ещё идёт в другом процессе Gula Fast (например, запуск по ярлыку) — не трогаем
                if (d.TryGetValue("pid", out v) && int.TryParse(v, out pid) && pid != Process.GetCurrentProcess().Id)
                {
                    try { using (var p = Process.GetProcessById(pid)) if (p.ProcessName.StartsWith("GulaFast", StringComparison.OrdinalIgnoreCase) && !p.HasExited) return; } catch { }
                }
                File.Delete(SessionFile);
                log("↺ Прошлая игровая сессия оборвалась — возвращаю настройки");
                int toast;
                if (d.TryGetValue("toast", out v) && int.TryParse(v, out toast) && toast != -2) { Toasts.Set(toast); log("  уведомления Windows включены обратно"); }
                if (d.TryGetValue("plan", out v) && v.Length > 0 && v != Ultimate) { try { SetScheme(v); log("  схема питания возвращена"); } catch { } }
                if (d.TryGetValue("game", out v) && v == "1")
                {
                    string prof; d.TryGetValue("profile", out prof);
                    Bg.Run(() =>
                    {
                        if (!Agent.TryQuiet()) return;
                        var back = string.IsNullOrEmpty(prof) ? null : Profiles.Get(prof);
                        var r = back != null ? Agent.Apply(back) : Agent.Send("DEFAULTS");
                        if (r != null && r.StartsWith("OK")) log("  вернул " + (back != null ? "режим «" + back.Name + "»" : "настройки по умолчанию") + " вместо «Игры»");
                    });
                }
            }
            catch { }
        }

        /// Полная игровая сессия: оптимизация → запуск → ожидание выхода → откат.
        /// launch=false: игра уже запущена (автоопределение) — только оптимизируем и ждём выхода.
        public static void Play(Game g, string killList, Action<string> log, bool launch = true)
        {
            stopEvt.Reset(); Interlocked.Exchange(ref sessions, 1);
            // оверлею с FPS нужен помощник — подключаем заранее
            var need = OverlayNeedsAgent;
            if (!g.Power && need != null && need()) Agent.Ensure();
            var started = DateTime.Now;
            log("=== " + g.Name + " ===");
            string prevPlan = null;
            bool gameMode = false; string prevProfile = Profiles.ActiveId;
            int prevToast = -2;
            List<EcoItem> eco = null; bool timerOn = false;
            var pinned = new Dictionary<int, long>();
            try
            {
                if (g.Power)
                {
                    if (Agent.Ensure())
                    {
                        var r = Agent.Apply(Profiles.Get("game"));
                        if (r != null && r.StartsWith("OK"))
                        {
                            gameMode = true;
                            log("✔ Режим «Игра»: процессор, видеокарта и вентиляторы на максимум");
                            foreach (var l in Agent.Lines(r)) log("  " + l);
                        }
                        else log("✖ Режим «Игра» не применился: " + (r ?? "помощник не отвечает"));
                    }
                    if (!gameMode)
                    {
                        prevPlan = GetActiveScheme();
                        SetScheme(Ultimate);
                        log("✔ Питание: «Максимальная производительность» (без прав администратора — видеокарта и вентиляторы не настроены)");
                    }
                }
                if (g.Quiet)
                {
                    prevToast = Toasts.Get();
                    SaveSession(prevPlan, prevProfile, gameMode, prevToast);
                    Toasts.Set(0);
                    log("✔ Уведомления Windows отключены на время игры");
                }
                SaveSession(prevPlan, prevProfile, gameMode, prevToast);
                if (g.KillBg)
                {
                    log("✔ Закрываю фоновые программы");
                    log("  " + KillList(Store.SplitNames(killList), g.ProcName, log));
                }
                if (g.KillBrowser)
                    log("✔ Браузеры: " + KillList(Store.SplitNames(Store.Browsers), g.ProcName, log));
                if (g.Ram)
                {
                    int cnt; long before = Tune.FreeRamMB(); long mb = Tune.FlushRam(g.ProcName, out cnt);
                    log("✔ Оперативная память: освобождено ~" + mb + " МБ у " + cnt + " программ (свободно " + before + " → " + Tune.FreeRamMB() + " МБ)");
                }
                if (g.Eco)
                {
                    eco = Tune.EcoStart(g.ProcName, log);
                    if (!Tune.EcoSupported) log("  Экономный фон: нужна Windows 10 версии 1709 или новее");
                    else log(eco.Count > 0 ? "✔ Экономный фон: " + eco.Count + " программ меньше отбирают процессор (защищённые не тронуты)" : "  Экономный фон: подходящих программ нет");
                }
                if (g.Timer && Tune.TimerMode == 2) log("  Таймер Windows: недоступен на вашей версии Windows 10 (с версии 2004 запрос таймера действует только на свою программу)");
                else if (g.Timer)
                {
                    if (Agent.Ensure() && (Agent.Send("TIMER|1") ?? "").StartsWith("OK"))
                    {
                        timerOn = true;
                        log(Tune.TimerMode == 0 || Tune.TimerGlobalOn ? "✔ Таймер Windows: 0,5 мс" : "✔ Таймер запрошен, но Windows 11 применяет его только к самой службе — включите «Глобальный таймер» в настройках и перезагрузите ПК");
                    }
                    else log("✖ Таймер не включился: помощник не отвечает");
                }
                if (g.FlushDns)
                {
                    RunCmd("ipconfig", "/flushdns");
                    log("✔ DNS-кэш очищен");
                }
                SetGpuPref(g.Exe);
                log("✔ Видеокарта: дискретная, высокая производительность");
                SetNoFso(g.Exe, g.NoFso);
                if (g.NoFso) log("✔ Оптимизация полноэкранного режима отключена");

                if (!launch) log("▶ Игра уже запущена — подключаюсь");
                else if (!string.IsNullOrEmpty(g.AppId))
                {
                    log("▶ Запуск через Steam");
                    Process.Start("steam://rungameid/" + g.AppId);
                }
                else
                {
                    log("▶ Запуск " + Path.GetFileName(g.Exe));
                    Process.Start(new ProcessStartInfo(g.Exe, g.Args ?? "") { WorkingDirectory = Path.GetDirectoryName(g.Exe), UseShellExecute = true });
                }

                string proc = g.ProcName;
                log("… Жду процесс " + proc + ".exe");
                var deadline = DateTime.Now.AddMinutes(5);
                var lastSeen = DateTime.MinValue; bool seen = false;
                var boosted = new HashSet<int>();
                while (true)
                {
                    var ps = Process.GetProcessesByName(proc);
                    if (ps.Length > 0)
                    {
                        if (!seen)
                        {
                            seen = true; log("✔ Игра запущена — удачной катки!");
                            var gs = GameStarted; if (gs != null) gs(ps[0].Id);
                        }
                        lastSeen = DateTime.Now;
                        if (g.Cores)
                            foreach (var p in ps)
                                if (!pinned.ContainsKey(p.Id))
                                {
                                    ulong mask = Tune.FastCoresMask();
                                    if (mask == 0) { pinned[p.Id] = 0; log("  Быстрые ядра: не нужны — у процессора одинаковые ядра"); }
                                    else { long old = Tune.PinToFast(p, mask); pinned[p.Id] = old; log(old != 0 ? "✔ Игра закреплена на быстрых ядрах (P-ядра)" : "  Быстрые ядра: не удалось закрепить"); }
                                }
                        if (g.HighPrio)
                            foreach (var p in ps)
                                if (boosted.Add(p.Id))
                                {
                                    try { p.PriorityClass = ProcessPriorityClass.High; log("✔ Приоритет CPU: высокий"); }
                                    catch (Exception ex) { log("  приоритет не изменён: " + ex.Message); }
                                }
                    }
                    else if (!seen && DateTime.Now > deadline) { log("✖ Игра не запустилась за 5 минут"); break; }
                    else if (seen && (DateTime.Now - lastSeen).TotalSeconds > 20) { log("■ Игра закрыта"); break; }
                    foreach (var p in ps) p.Dispose();
                    if (stopEvt.WaitOne(2000)) { log("■ Gula Fast закрывается — возвращаю настройки (игра продолжит работать)"); break; }
                }
            }
            catch (Exception ex) { log("✖ Ошибка: " + ex.Message); }
            finally
            {
                var ge = GameEnded; if (ge != null) ge();
                if (eco != null && eco.Count > 0) log("↺ Экономный фон снят (" + Tune.EcoRestore(eco) + " программ)");
                if (timerOn) { Agent.Send("TIMER|0"); log("↺ Таймер Windows возвращён"); }
                foreach (var kv in pinned.Where(x => x.Value != 0))
                    try { using (var pr = Process.GetProcessById(kv.Key)) pr.ProcessorAffinity = (IntPtr)kv.Value; } catch { }
                Interlocked.Exchange(ref sessions, 0);
                if (prevPlan != null && prevPlan != Ultimate)
                {
                    try { SetScheme(prevPlan); log("↺ Схема питания возвращена"); } catch { }
                }
                if (gameMode)
                {
                    var back = Profiles.Get(prevProfile);
                    var r = back != null ? Agent.Apply(back) : Agent.Send("DEFAULTS");
                    log(r != null && r.StartsWith("OK")
                        ? "↺ Вернул " + (back != null ? "режим «" + back.Name + "»" : "настройки Windows по умолчанию") + " — вентиляторы и частоты как до игры"
                        : "✖ Не удалось вернуть режим — откройте вкладку «Режимы» и примените нужный");
                }
                if (prevToast != -2)
                {
                    Toasts.Set(prevToast);
                    log("↺ Уведомления Windows включены обратно");
                }
                try { File.Delete(SessionFile); } catch { }
                var dur = DateTime.Now - started;
                log(string.Format("↺ Сессия {0} ч {1:00} мин. Всё вернул как было.", (int)dur.TotalHours, dur.Minutes));
            }
        }
    }

    /// Фоновая задача, ошибка в которой не закрывает программу (в .NET необработанная ошибка в потоке завершает процесс).
    static class Bg
    {
        public static void Run(Action a)
        {
            new Thread(() =>
            {
                try { a(); }
                catch (Exception ex)
                {
                    try { File.AppendAllText(Path.Combine(Store.Dir, "crash.log"), DateTime.Now + "  (фон) " + ex + Environment.NewLine + Environment.NewLine, Encoding.UTF8); } catch { }
                }
            }) { IsBackground = true }.Start();
        }
    }

    /// Всплывающие уведомления Windows (HKCU, без прав администратора).
    static class Toasts
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\PushNotifications";
        public static int Get()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Key))
                return k == null ? -1 : Convert.ToInt32(k.GetValue("ToastEnabled", -1));
        }
        public static void Set(int v)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Key))
            {
                if (v < 0) k.DeleteValue("ToastEnabled", false);
                else k.SetValue("ToastEnabled", v, RegistryValueKind.DWord);
            }
        }
    }

    static class Steam
    {
        static readonly Regex Bad = new Regex(@"crash|setup|install|redist|unins|report|dxsetup|cleaner|broker|attestation|bootstrap|download|easyanticheat|beservice|battleye|^cef|helper|7z|ffmpeg|update|vcredist|dotnet|directx|uplay|quicksfv|unitycrash|vconsole|^eac|benchmark|editor|server|tool", RegexOptions.IgnoreCase);
        static readonly Regex BadDir = new Regex(@"redist|__installer|directx|vcredist|easyanticheat|battleye|support|_commonredist|\.git", RegexOptions.IgnoreCase);

        static string Field(string text, string key)
        {
            var m = Regex.Match(text, "\"" + key + "\"\\s+\"([^\"]*)\"", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Replace("\\\\", "\\") : null;
        }

        public static string Root()
        {
            var root = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            return root == null ? null : root.Replace('/', '\\');
        }

        public static List<string> Libraries()
        {
            var libs = new List<string>();
            var root = Root();
            if (root == null) return libs;
            libs.Add(root);
            var vdf = Path.Combine(root, @"steamapps\libraryfolders.vdf");
            if (File.Exists(vdf))
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf, Encoding.UTF8), "\"path\"\\s+\"([^\"]+)\""))
                {
                    var p = m.Groups[1].Value.Replace("\\\\", "\\");
                    if (!libs.Any(x => string.Equals(x.TrimEnd('\\'), p.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))) libs.Add(p);
                }
            return libs;
        }

        public static List<Game> FindGames()
        {
            var res = new List<Game>();
            foreach (var lib in Libraries())
            {
                var apps = Path.Combine(lib, "steamapps");
                if (!Directory.Exists(apps)) continue;
                foreach (var acf in Directory.GetFiles(apps, "appmanifest_*.acf"))
                {
                    try
                    {
                        var t = File.ReadAllText(acf, Encoding.UTF8);
                        string id = Field(t, "appid"), name = Field(t, "name"), dir = Field(t, "installdir");
                        if (id == null || name == null || dir == null) continue;
                        if (id == "228980" || name.IndexOf("Redistributable", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        var exe = GuessExe(Path.Combine(apps, "common", dir));
                        if (exe == null) continue;
                        name = name.Replace("®", "").Replace("™", "").Trim();
                        res.Add(new Game { Name = name, Exe = exe, AppId = id });
                    }
                    catch { }
                }
            }
            return res;
        }

        public static string GuessExe(string dir)
        {
            if (!Directory.Exists(dir)) return null;
            string best = null; long bestSize = 0;
            var stack = new Stack<Tuple<string, int>>();
            stack.Push(Tuple.Create(dir, 0));
            while (stack.Count > 0)
            {
                var cur = stack.Pop();
                try
                {
                    foreach (var f in Directory.GetFiles(cur.Item1, "*.exe"))
                    {
                        if (Bad.IsMatch(Path.GetFileNameWithoutExtension(f))) continue;
                        long s = new FileInfo(f).Length;
                        if (s > bestSize) { bestSize = s; best = f; }
                    }
                    if (cur.Item2 < 5)
                        foreach (var d in Directory.GetDirectories(cur.Item1))
                            if (!BadDir.IsMatch(Path.GetFileName(d))) stack.Push(Tuple.Create(d, cur.Item2 + 1));
                }
                catch { }
            }
            return best;
        }

        /// Картинки из кэша библиотеки Steam: header (превью), library_hero (баннер), logo (логотип).
        public static string Art(string appId, params string[] names)
        {
            var root = Root();
            if (root == null || string.IsNullOrEmpty(appId)) return null;
            var cache = Path.Combine(root, @"appcache\librarycache");
            var dir = Path.Combine(cache, appId);
            foreach (var n in names)
            {
                if (Directory.Exists(dir))
                {
                    try
                    {
                        var f = Directory.GetFiles(dir, n, SearchOption.AllDirectories).FirstOrDefault();
                        if (f != null) return f;
                    }
                    catch { }
                }
                var flat = Path.Combine(cache, appId + "_" + n);
                if (File.Exists(flat)) return flat;
            }
            return null;
        }
    }

    static class Shortcut
    {
        public static string ExePath { get { return System.Reflection.Assembly.GetExecutingAssembly().Location; } }

        public static string Create(Game g)
        {
            var desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var safe = string.Join("_", (g.Name + " (Gula Fast)").Split(Path.GetInvalidFileNameChars()));
            var path = Path.Combine(desk, safe + ".lnk");
            var t = Type.GetTypeFromProgID("WScript.Shell");
            dynamic sh = Activator.CreateInstance(t);
            dynamic lnk = sh.CreateShortcut(path);
            lnk.TargetPath = ExePath;
            lnk.Arguments = "--launch \"" + g.Name + "\"";
            lnk.WorkingDirectory = Path.GetDirectoryName(ExePath);
            if (File.Exists(g.Exe)) lnk.IconLocation = g.Exe + ",0";
            lnk.Description = "Запуск " + g.Name + " с оптимизацией (Gula Fast)";
            lnk.Save();
            return path;
        }
    }
}
