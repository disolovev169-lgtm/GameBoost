// Gula Fast — помощник управления железом.
// Устанавливается ОДИН раз (с подтверждением Windows) как служба «Gula Fast Helper»:
//   • файл службы лежит в C:\Program Files\Gula Fast (без прав администратора его не подменить);
//   • канал связи доступен только пользователю, который дал разрешение;
//   • служба выполняет только фиксированный список команд (режимы, датчики, FPS, сброс) — никаких произвольных команд.
// Убрать: кнопка «Убрать постоянное разрешение» или удаление Gula Fast.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;

namespace GameBoost
{
    /// Положение панели задач в Windows 11 через моды Windhawk «Vertical Taskbar» и «Taskbar on top».
    /// Их настройки лежат в HKLM (только для администраторов) — поэтому меняет служба-помощник.
    /// Трогаются ТОЛЬКО эти два мода и только их включение и параметр taskbarLocation.
    static class WhTaskbar
    {
        public const string ModsKey = @"SOFTWARE\Windhawk\Engine\Mods";
        public const string Vertical = "taskbar-vertical", Top = "taskbar-on-top";

        static bool Has(string id)
        {
            using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(ModsKey + "\\" + id)) return k != null;
        }

        static void Configure(string id, bool on, string location)
        {
            using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(ModsKey + "\\" + id, true))
            {
                if (k == null) return;
                k.SetValue("Disabled", on ? 0 : 1, Microsoft.Win32.RegistryValueKind.DWord);
                if (location != null)
                    using (var s = k.CreateSubKey("Settings")) s.SetValue("taskbarLocation", location, Microsoft.Win32.RegistryValueKind.String);
                // отметка времени — по ней Windhawk понимает, что настройки поменялись
                k.SetValue("SettingsChangeTime", (int)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds, Microsoft.Win32.RegistryValueKind.DWord);
            }
        }

        /// pos: bottom | left | right | top
        public static string Set(string pos)
        {
            if (pos != "bottom" && pos != "left" && pos != "right" && pos != "top") return "ERR|неизвестное положение";
            bool v = Has(Vertical), t = Has(Top);
            if ((pos == "left" || pos == "right") && !v) return "ERR|нет мода Vertical Taskbar";
            if (pos == "top" && !t) return "ERR|нет мода Taskbar on top";
            // моды не должны быть включены одновременно — сначала выключаем лишний
            if (pos != "top" && t) Configure(Top, false, null);
            if ((pos == "top" || pos == "bottom") && v) Configure(Vertical, false, null);
            if (pos == "left" || pos == "right") Configure(Vertical, true, pos);
            if (pos == "top") Configure(Top, true, null);
            return "OK|" + pos;
        }
    }

    static class Agent
    {
        public const string SvcName = "GulaFastHelper";
        const string SvcPipe = "GulaFast_helper";
        public static string Version { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(); } }
        public static string SvcDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "GulaFast"); } }
        public static string SvcExe { get { return Path.Combine(SvcDir, "GulaFastHelper.exe"); } }

        static bool IsAdmin { get { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); } }

        // ================= сервер =================
        static readonly object execLock = new object();
        static volatile bool stopping;

        static void ServeLoop(SecurityIdentifier user)
        {
            while (!stopping)
            {
                try
                {
                    var sec = new PipeSecurity();
                    sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
                    sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
                    sec.AddAccessRule(new PipeAccessRule(user, PipeAccessRights.ReadWrite, AccessControlType.Allow));
                    var srv = new NamedPipeServerStream(SvcPipe, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                        PipeTransmissionMode.Byte, PipeOptions.None, 4096, 4096, sec);
                    srv.WaitForConnection();
                    var s = srv;
                    new Thread(() => Handle(s)) { IsBackground = true }.Start();
                }
                catch { Thread.Sleep(500); }
            }
        }

        // простой: служба сама закрывается, если к ней 10 минут никто не подключён
        static int clients;
        static DateTime lastActivity = DateTime.Now;

        static void Handle(NamedPipeServerStream s)
        {
            Interlocked.Increment(ref clients); lastActivity = DateTime.Now;
            try
            {
                using (s)
                {
                    var r = new StreamReader(s, Encoding.UTF8);
                    var w = new StreamWriter(s, new UTF8Encoding(false)) { AutoFlush = true };
                    string line;
                    while ((line = r.ReadLine()) != null)
                    {
                        if (line.Length > 2000) break;   // защита от мусора
                        string resp;
                        try { resp = Exec(line); } catch (Exception ex) { resp = "ERR|" + ex.Message; }
                        w.WriteLine(resp.Replace("\r", "").Replace("\n", "¦"));
                        lastActivity = DateTime.Now;
                    }
                }
            }
            catch { }
            finally { Interlocked.Decrement(ref clients); lastActivity = DateTime.Now; }
        }

        [System.Runtime.InteropServices.DllImport("ntdll.dll")] static extern int NtSetTimerResolution(uint desired, bool set, out uint current);

        /// "cpuT;cpuFan;gpuT;gpuFan;режим": MSI — из контроллера ноутбука, температура процессора на остальных ПК — через LibreHardwareMonitor.
        static string AllSensors()
        {
            string s;
            try { s = Cooler.Supported ? Cooler.Sensors() : ";;;;"; } catch { s = ";;;;"; }
            var p = s.Split(';');
            if (p.Length < 5) p = new[] { "", "", "", "", "" };
            if (p[0] == "") { int t = CpuTemp.Read(); if (t > 0) p[0] = t.ToString(); }
            return string.Join(";", p);
        }

        /// Библиотека датчиков и установщик драйвера PawnIO лежат рядом с помощником (кладёт установщик Gula Fast).
        static readonly string[] SensorFiles = { "LibreHardwareMonitorLib.dll", "HidSharp.dll", "DiskInfoToolkit.dll", "RAMSPDToolkit-NDD.dll", "System.Memory.dll", "System.Buffers.dll", "System.Numerics.Vectors.dll", "System.Runtime.CompilerServices.Unsafe.dll" };

        static bool PawnIoInstalled
        {
            get
            {
                try { return System.ServiceProcess.ServiceController.GetServices().Any(x => string.Equals(x.ServiceName, "PawnIO", StringComparison.OrdinalIgnoreCase)); }
                catch { return false; }
            }
        }

        /// Копирует библиотеку датчиков в Program Files и один раз ставит драйвер PawnIO (подписанный, от автора namazso).
        static void InstallSensors()
        {
            try
            {
                var from = Path.GetDirectoryName(Shortcut.ExePath);
                foreach (var f in SensorFiles) { var src = Path.Combine(from, f); if (File.Exists(src)) File.Copy(src, Path.Combine(SvcDir, f), true); }
                var setup = Path.Combine(from, "PawnIO_setup.exe");
                if (!PawnIoInstalled && File.Exists(setup))
                {
                    var p = Process.Start(new ProcessStartInfo(setup, "-install -silent") { UseShellExecute = false, CreateNoWindow = true });
                    p.WaitForExit(120000);
                }
            }
            catch { /* температура процессора останется недоступной — остальное работает */ }
        }

        /// Единственные команды, которые понимает помощник.
        static string Exec(string cmd)
        {
            if (cmd.StartsWith("FPS|")) { int pid; return int.TryParse(cmd.Substring(4), out pid) ? Etw.Stats(pid) : ""; }
            lock (execLock)
            {
                if (cmd == "PING") return "PONG";
                if (cmd == "VERSION") return Version;
                if (cmd == "PROTO") return Shared.ServiceProtocol.ToString();
                if (cmd == "FPSTOP") return Etw.Top();
                if (cmd == "FPSDIAG") return Etw.Diag();
                if (cmd == "SENSORS") return AllSensors();
                if (cmd.StartsWith("APPLY|")) return "OK|" + HwApply.Apply(Profile.Parse(cmd.Substring(6)));   // значения проверяются в Profile.Parse
                if (cmd == "DEFAULTS") return "OK|" + HwApply.Defaults();
                if (cmd == "TIMER|1") { uint cur; NtSetTimerResolution(5000, true, out cur); return "OK|" + cur; }   // 0,5 мс, пока помощник жив
                if (cmd == "TIMER|0") { uint cur; NtSetTimerResolution(5000, false, out cur); return "OK"; }
                if (cmd == "TIMERGLOBAL|1") return "OK|" + Tune.SetTimerGlobal(true);
                if (cmd == "TIMERGLOBAL|0") return "OK|" + Tune.SetTimerGlobal(false);
                if (cmd.StartsWith("TASKBAR|")) return WhTaskbar.Set(cmd.Substring(8));   // только 4 фиксированных значения
                return "ERR|неизвестная команда";
            }
        }

        class HelperService : ServiceBase
        {
            readonly SecurityIdentifier user;
            public HelperService(SecurityIdentifier user) { this.user = user; ServiceName = SvcName; CanStop = true; CanShutdown = true; }
            protected override void OnStart(string[] args)
            {
                new Thread(() => ServeLoop(user)) { IsBackground = true, Name = "pipe" }.Start();
                // самовыключение после 10 минут без подключений — никакого постоянного фонового процесса
                new Thread(() =>
                {
                    while (!stopping)
                    {
                        Thread.Sleep(30000);
                        if (clients == 0 && (DateTime.Now - lastActivity).TotalMinutes >= 10) { try { Stop(); } catch { } return; }
                    }
                }) { IsBackground = true, Name = "idle" }.Start();
            }
            protected override void OnStop() { stopping = true; Etw.Shutdown(); }
            protected override void OnShutdown() { stopping = true; Etw.Shutdown(); }
        }

        /// GulaFastHelper.exe --service &lt;SID пользователя&gt;
        public static int RunService(string sid)
        {
            SecurityIdentifier user;
            try { user = new SecurityIdentifier(sid); } catch { return 2; }
            ServiceBase.Run(new HelperService(user));
            return 0;
        }

        // ================= установка / удаление службы (с правами администратора) =================
        static string Sc(string args) { return Boost.RunCmd("sc.exe", args).Trim(); }

        static void StopAndDelete() { StopAndDelete(SvcName); }
        static void StopAndDelete(string name)
        {
            Sc("stop " + name);
            for (int i = 0; i < 20; i++)
            {
                try { using (var c = new ServiceController(name)) { if (c.Status == ServiceControllerStatus.Stopped) break; } }
                catch { break; }
                Thread.Sleep(250);
            }
            Sc("delete " + name);
        }

        /// Программа раньше называлась GameBoost: её служба и папка в Program Files больше не нужны —
        /// убираем их тем же подтверждением Windows, которым ставится новая служба.
        static void RemoveLegacy()
        {
            try { if (ServiceController.GetServices().Any(x => x.ServiceName == "GameBoostHelper")) StopAndDelete("GameBoostHelper"); } catch { }
            var old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "GameBoost");
            for (int i = 0; i < 10 && Directory.Exists(old); i++) { try { Directory.Delete(old, true); } catch { Thread.Sleep(300); } }
        }

        /// GulaFastHelper.exe --install &lt;SID&gt;: помощник копируется в Program Files (туда без прав администратора
        /// ничего не подменить) и регистрируется службой с ЗАПУСКОМ ПО ТРЕБОВАНИЮ (не вместе с Windows).
        /// Пользователю с этим SID выдаётся право запускать службу — без повторных запросов Windows.
        public static int InstallService(string sid)
        {
            if (!IsAdmin) return 5;
            try { new SecurityIdentifier(sid); } catch { return 2; }
            if (!sid.StartsWith("S-1-5-21-")) return 2;   // только обычная учётная запись пользователя
            StopAndDelete();
            RemoveLegacy();
            Directory.CreateDirectory(SvcDir);
            Exception last = null;
            for (int i = 0; i < 20; i++)
            {
                try { File.Copy(Shortcut.ExePath, SvcExe, true); last = null; break; }
                catch (Exception ex) { last = ex; Thread.Sleep(250); }
            }
            if (last != null) return 6;
            InstallSensors();
            Sc("create " + SvcName + " binPath= \"\\\"" + SvcExe + "\\\" --service " + sid + "\" start= demand DisplayName= \"Gula Fast Helper\"");
            Sc("description " + SvcName + " \"Помощник Gula Fast: режимы питания, частоты видеокарты, вентиляторы MSI, датчики и счётчик FPS. Запускается только когда открыт Gula Fast и закрывается сам. Удаляется вместе с Gula Fast.\"");
            // права: система и администраторы — полные; пользователь, давший разрешение, — только запуск и просмотр состояния
            Sc("sdset " + SvcName + " D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWLOCRRC;;;IU)(A;;CCLCSWRPLOCRRC;;;" + sid + ")");
            Sc("start " + SvcName);
            return Installed ? 0 : 7;
        }

        /// --uninstall-service
        public static int UninstallService()
        {
            if (!IsAdmin) return 5;
            StopAndDelete();
            RemoveLegacy();
            for (int i = 0; i < 10 && Directory.Exists(SvcDir); i++)
            {
                try { Directory.Delete(SvcDir, true); } catch { Thread.Sleep(300); }
            }
            return 0;
        }

        public static bool Installed
        {
            get { try { return ServiceController.GetServices().Any(s => s.ServiceName == SvcName); } catch { return false; } }
        }

        /// Помощник лежит рядом с GulaFast.exe.
        public static string HelperExe { get { return Path.Combine(Path.GetDirectoryName(Shortcut.ExePath), "GulaFastHelper.exe"); } }

        /// Запустить помощника с правами администратора (обычный запрос Windows). false — отказ или нет файла.
        public static bool RunElevated(string args)
        {
            try
            {
                if (!File.Exists(HelperExe)) return false;
                var p = Process.Start(new ProcessStartInfo(HelperExe, args) { Verb = "runas", UseShellExecute = true });
                p.WaitForExit(60000);
                return p.ExitCode == 0;
            }
            catch (Win32Exception) { return false; }
        }

        // ================= клиент =================
        static NamedPipeClientStream cli;
        static StreamReader cr;
        static StreamWriter cw;
        static readonly object cliLock = new object();

        public static bool Connected { get { return cli != null && cli.IsConnected; } }

        static bool TryConnect(int ms)
        {
            lock (cliLock)
            {
                try
                {
                    var c = new NamedPipeClientStream(".", SvcPipe, PipeDirection.InOut);
                    c.Connect(ms);
                    if (cli != null) try { cli.Dispose(); } catch { }   // старое соединение не бросаем открытым
                    cli = c; cr = new StreamReader(c, Encoding.UTF8); cw = new StreamWriter(c, new UTF8Encoding(false)) { AutoFlush = true };
                    cw.WriteLine("PING");
                    if (cr.ReadLine() == "PONG") return true;
                }
                catch { }
                cli = null;
                return false;
            }
        }

        /// Подключиться без запросов (служба уже установлена и той же версии).
        static readonly object quietLock = new object();

        public static bool TryQuiet()
        {
            if (Connected) return true;
            // оверлей, вкладка «Режимы» и запуск окна могут звать это одновременно — подключаемся один раз
            lock (quietLock) return TryQuietCore();
        }

        static bool TryQuietCore()
        {
            if (Connected) return true;
            if (!TryConnect(300))
            {
                // служба установлена, но не запущена (она запускается по требованию) — запускаем без запросов
                if (!StartService()) return false;
                bool ok = false;
                for (int i = 0; i < 20 && !ok; i++) { ok = TryConnect(250); if (!ok) Thread.Sleep(150); }
                if (!ok) return false;
            }
            if (Send("PROTO") == Shared.ServiceProtocol.ToString()) return true;   // служба того же «языка» — обновлять не нужно
            Close();
            return false;
        }

        static void Close() { lock (cliLock) { try { if (cli != null) cli.Dispose(); } catch { } cli = null; } }

        /// Запустить установленную службу (право на запуск выдано при установке). false — службы нет / нет права.
        static bool StartService()
        {
            try
            {
                using (var c = new ServiceController(SvcName))
                {
                    if (c.Status == ServiceControllerStatus.Running) return true;
                    if (c.Status != ServiceControllerStatus.StartPending) c.Start();
                    c.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(8));
                    return c.Status == ServiceControllerStatus.Running;
                }
            }
            catch { return false; }
        }

        /// Подключиться к помощнику. Если службы нет или она старой версии — один раз спросить Windows и установить/обновить.
        public static bool Ensure()
        {
            try
            {
                if (TryQuiet()) return true;
                if (!RunElevated("--install " + WindowsIdentity.GetCurrent().User.Value)) return false;
                for (int i = 0; i < 40; i++)
                {
                    if (TryQuiet()) return true;
                    Thread.Sleep(250);
                }
            }
            catch { }
            return false;
        }

        /// Убрать службу (тоже с подтверждением Windows).
        public static bool Remove()
        {
            Close();
            return RunElevated("--uninstall");
        }

        /// Отправить команду. Возвращает ответ или null, если помощник недоступен.
        public static string Send(string cmd)
        {
            lock (cliLock)
            {
                if (cli == null) return null;
                try { cw.WriteLine(cmd); return cr.ReadLine(); }
                catch { try { cli.Dispose(); } catch { } cli = null; return null; }
            }
        }

        public static string[] Lines(string resp)
        {
            if (resp == null) return new string[0];
            var i = resp.IndexOf('|');
            return (i >= 0 ? resp.Substring(i + 1) : resp).Split(new[] { '¦' }, StringSplitOptions.RemoveEmptyEntries);
        }

        /// Применить режим: железо — через службу, экран — здесь, в сеансе пользователя (служба не видит экран).
        public static string Apply(Profile p)
        {
            var r = Send("APPLY|" + p.Serialize());
            if (r == null || !r.StartsWith("OK")) return r;
            var sb = new StringBuilder(r);
            var hz = Display.SetRefresh(p.Refresh); if (hz != null) sb.Append("¦" + hz);
            var br = Display.SetBrightness(p.Brightness); if (br != null) sb.Append("¦" + br);
            return sb.ToString();
        }
    }
}
