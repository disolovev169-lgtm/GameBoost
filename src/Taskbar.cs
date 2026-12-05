// GameBoost — настройки панели задач Windows (вкладка «Кастомизация»).
// Только штатные настройки Windows в разделе пользователя (HKCU): без прав администратора, без вмешательства в Проводник.
// Перед первым изменением исходные значения сохраняются — кнопка «Вернуть как было» возвращает их.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace GameBoost
{
    static class Taskbar
    {
        const string Adv = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        const string Pers = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        const string Search = @"Software\Microsoft\Windows\CurrentVersion\Search";
        const string Accent = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
        const string Dwm = @"Software\Microsoft\Windows\DWM";
        const string Desk = @"Control Panel\Desktop";

        // ---------- WinAPI ----------
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr wp, string lp, uint flags, uint timeout, out IntPtr result);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct APPBARDATA { public int cbSize; public IntPtr hWnd; public uint msg; public uint edge; public RECT rc; public IntPtr lParam; }
        [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint msg, ref APPBARDATA d);
        const uint ABM_GETSTATE = 4, ABM_SETSTATE = 10, ABS_AUTOHIDE = 1, ABS_ALWAYSONTOP = 2;

        /// Сообщить Windows и Проводнику, что настройки поменялись (применяется сразу, без перезапуска).
        static void Notify(params string[] areas)
        {
            IntPtr r;
            foreach (var a in areas) SendMessageTimeout((IntPtr)0xFFFF, 0x001A /* WM_SETTINGCHANGE */, IntPtr.Zero, a, 0x0002 /* ABORTIFHUNG */, 1500, out r);
        }

        static int GetDword(string key, string name, int def)
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(key)) { var v = k == null ? null : k.GetValue(name); return v is int ? (int)v : def; } }
            catch { return def; }
        }
        static void SetDword(string key, string name, int v)
        {
            Remember(key, name);
            using (var k = Registry.CurrentUser.CreateSubKey(key)) k.SetValue(name, v, RegistryValueKind.DWord);
        }
        static void SetBinary(string key, string name, byte[] v)
        {
            Remember(key, name);
            using (var k = Registry.CurrentUser.CreateSubKey(key)) k.SetValue(name, v, RegistryValueKind.Binary);
        }

        // ---------- «Вернуть как было» ----------
        static string UndoFile { get { return Path.Combine(Store.Dir, "taskbar-undo.cfg"); } }

        /// Запомнить исходное значение (только самое первое — до любых изменений GameBoost).
        static void Remember(string key, string name)
        {
            var id = key + "|" + name;
            var lines = File.Exists(UndoFile) ? File.ReadAllLines(UndoFile, Encoding.UTF8).ToList() : new List<string>();
            if (lines.Any(l => l.StartsWith(id + "|"))) return;
            string val;
            using (var k = Registry.CurrentUser.OpenSubKey(key))
            {
                var v = k == null ? null : k.GetValue(name);
                if (v == null) val = "none";
                else if (v is int) val = "dword:" + (int)v;
                else if (v is byte[]) val = "hex:" + BitConverter.ToString((byte[])v).Replace("-", "");
                else val = "none";   // другие типы не трогаем
            }
            lines.Add(id + "|" + val);
            Directory.CreateDirectory(Store.Dir);
            File.WriteAllLines(UndoFile, lines.ToArray(), Encoding.UTF8);
        }

        /// Положение панели, сохранённое для «Вернуть как было» (3 — снизу, если не сохранено).
        static int EdgeInUndo()
        {
            var l = File.ReadAllLines(UndoFile, Encoding.UTF8).FirstOrDefault(x => x.StartsWith(Stuck + "|Settings|hex:"));
            if (l == null) return 3;
            var h = l.Substring(l.IndexOf("hex:") + 4);
            return h.Length >= 26 ? Convert.ToByte(h.Substring(24, 2), 16) : 3;
        }

        public static bool CanUndo { get { return File.Exists(UndoFile); } }

        public static void Undo()
        {
            bool edge = File.Exists(UndoFile) && File.ReadAllLines(UndoFile, Encoding.UTF8).Any(l => l.StartsWith(Stuck + "|"));
            bool wasEdge = edge && Edge != EdgeInUndo();
            if (File.Exists(UndoFile))
            {
                foreach (var l in File.ReadAllLines(UndoFile, Encoding.UTF8))
                {
                    var p = l.Split('|'); if (p.Length != 3) continue;
                    if (p[0] == "appbar") { if (p[1] == "autohide") SetAutoHideRaw(p[2] == "1"); continue; }
                    try
                    {
                        using (var k = Registry.CurrentUser.CreateSubKey(p[0]))
                        {
                            if (p[2] == "none") k.DeleteValue(p[1], false);
                            else if (p[2].StartsWith("dword:")) k.SetValue(p[1], int.Parse(p[2].Substring(6)), RegistryValueKind.DWord);
                            else if (p[2].StartsWith("hex:"))
                            {
                                var h = p[2].Substring(4); var b = new byte[h.Length / 2];
                                for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(h.Substring(i * 2, 2), 16);
                                k.SetValue(p[1], b, RegistryValueKind.Binary);
                            }
                        }
                    }
                    catch { }
                }
                File.Delete(UndoFile);
            }
            if (wasEdge) RestartExplorer();   // положение панели применяется только перезапуском Проводника
            Notify("ImmersiveColorSet", "TraySettings", "WindowsThemeElement");
        }

        // ---------- версия Windows ----------
        /// Windows 11 — сборка 22000 и новее (Environment.OSVersion для этого ненадёжен).
        public static bool IsWin11
        {
            get
            {
                int b; int.TryParse(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild", "0") as string, out b);
                return b >= 22000;
            }
        }

        // ---------- расположение (только Windows 10: Windows 11 его не поддерживает) ----------
        const string Stuck = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3";

        /// 0 — слева, 1 — сверху, 2 — справа, 3 — снизу.
        public static int Edge
        {
            get
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Stuck))
                {
                    var s = k == null ? null : k.GetValue("Settings") as byte[];
                    return s != null && s.Length > 12 ? s[12] : 3;
                }
            }
        }

        public static void SetEdge(int edge)
        {
            if (IsWin11) throw new Exception("Windows 11 не поддерживает перенос панели");
            byte[] s;
            using (var k = Registry.CurrentUser.OpenSubKey(Stuck)) s = k == null ? null : k.GetValue("Settings") as byte[];
            if (s == null || s.Length <= 12) throw new Exception("не найдены настройки панели задач");
            SetBinary(Stuck, "Settings", s);   // запомнить исходное (значение то же)
            s[12] = (byte)edge;
            using (var k = Registry.CurrentUser.CreateSubKey(Stuck)) k.SetValue("Settings", s, RegistryValueKind.Binary);
            RestartExplorer();
        }

        /// Перезапуск Проводника — панель перечитывает своё положение. Открытые папки закрываются, программы — нет.
        public static void RestartExplorer()
        {
            foreach (var p in System.Diagnostics.Process.GetProcessesByName("explorer")) { try { p.Kill(); p.WaitForExit(3000); } catch { } finally { p.Dispose(); } }
            // Windows сама перезапускает панель задач — ждём её до 8 секунд и только потом запускаем вручную
            // (иначе получился бы второй Проводник — лишнее окно с папками)
            for (int i = 0; i < 32; i++)
            {
                System.Threading.Thread.Sleep(250);
                if (FindWindow("Shell_TrayWnd", null) != IntPtr.Zero) return;
            }
            System.Diagnostics.Process.Start("explorer.exe");
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string name);

        // ---------- расположение в Windows 11 — через моды Windhawk ----------
        const string WhMods = @"SOFTWARE\Windhawk\Engine\Mods";

        public static bool WindhawkInstalled
        {
            get { using (var k = Registry.LocalMachine.OpenSubKey(WhMods)) return k != null; }
        }

        public static bool HasMod(string id)
        {
            using (var k = Registry.LocalMachine.OpenSubKey(WhMods + "\\" + id)) return k != null;
        }

        static bool ModOn(string id)
        {
            using (var k = Registry.LocalMachine.OpenSubKey(WhMods + "\\" + id))
                return k != null && !(k.GetValue("Disabled") is int && (int)k.GetValue("Disabled") != 0);
        }

        /// bottom | left | right | top — по включённым модам.
        public static string Win11Pos
        {
            get
            {
                if (ModOn("taskbar-on-top")) return "top";
                if (ModOn("taskbar-vertical"))
                    using (var s = Registry.LocalMachine.OpenSubKey(WhMods + @"\taskbar-vertical\Settings"))
                        return (s == null ? null : s.GetValue("taskbarLocation") as string) == "right" ? "right" : "left";
                return "bottom";
            }
        }

        /// Переключить моды через службу-помощник (у неё есть права на HKLM). Windows один раз спросит разрешение, если помощник не установлен.
        public static void SetWin11Pos(string pos)
        {
            if (!Agent.Ensure()) throw new Exception("нужно разрешение администратора (помощник GameBoost)");
            var r = Agent.Send("TASKBAR|" + pos);
            if (r == null || !r.StartsWith("OK")) throw new Exception(r == null ? "помощник не отвечает" : r.Substring(r.IndexOf('|') + 1));
        }

        // ---------- выравнивание ----------
        /// true — значки по центру (как в Windows 11 по умолчанию), false — слева (как в Windows 10).
        public static bool Centered
        {
            get { return GetDword(Adv, "TaskbarAl", 1) != 0; }
            set { SetDword(Adv, "TaskbarAl", value ? 1 : 0); Notify("TraySettings"); }
        }

        // ---------- автоскрытие ----------
        public static bool AutoHide
        {
            get { var d = new APPBARDATA { cbSize = Marshal.SizeOf(typeof(APPBARDATA)) }; return ((long)SHAppBarMessage(ABM_GETSTATE, ref d) & ABS_AUTOHIDE) != 0; }
            set
            {
                // это не значение реестра, а состояние панели — исходное запоминаем отдельной строкой
                var lines = File.Exists(UndoFile) ? File.ReadAllLines(UndoFile, Encoding.UTF8).ToList() : new List<string>();
                if (!lines.Any(l => l.StartsWith("appbar|autohide|")))
                {
                    lines.Add("appbar|autohide|" + (AutoHide ? "1" : "0"));
                    Directory.CreateDirectory(Store.Dir);
                    File.WriteAllLines(UndoFile, lines.ToArray(), Encoding.UTF8);
                }
                SetAutoHideRaw(value);
            }
        }
        static void SetAutoHideRaw(bool on)
        {
            var d = new APPBARDATA { cbSize = Marshal.SizeOf(typeof(APPBARDATA)), lParam = (IntPtr)(on ? ABS_AUTOHIDE : ABS_ALWAYSONTOP) };
            SHAppBarMessage(ABM_SETSTATE, ref d);
        }

        // ---------- цвет ----------
        /// "light" — светлая, "dark" — тёмная, "color" — цветная (в цвет акцента).
        public static string Style
        {
            get
            {
                if (GetDword(Pers, "SystemUsesLightTheme", 1) != 0) return "light";
                return GetDword(Pers, "ColorPrevalence", 0) != 0 ? "color" : "dark";
            }
        }

        public static void SetLight() { SetDword(Pers, "ColorPrevalence", 0); SetDword(Pers, "SystemUsesLightTheme", 1); Notify("ImmersiveColorSet"); }
        public static void SetDark() { SetDword(Pers, "ColorPrevalence", 0); SetDword(Pers, "SystemUsesLightTheme", 0); Notify("ImmersiveColorSet"); }

        /// Цветная панель: тёмная тема панели + показывать цвет акцента на «Пуске» и панели задач.
        /// Цвет акцента Windows используется и для выделений в программах — как при выборе цвета в «Параметрах».
        public static void SetColor(byte r, byte g, byte b)
        {
            SetDword(Pers, "SystemUsesLightTheme", 0);
            SetDword(Pers, "ColorPrevalence", 1);
            SetDword(Desk, "AutoColorization", 0);   // иначе Windows сама подберёт цвет по обоям

            // палитра акцента: 3 светлых оттенка, основной, 3 тёмных (Windows красит панель тёмными оттенками)
            var pal = new byte[32];
            double[] mix = { 0.70, 0.45, 0.22, 0, -0.25, -0.50, -0.72 };
            for (int i = 0; i < 7; i++)
            {
                var c = Shade(r, g, b, mix[i]);
                pal[i * 4] = c[0]; pal[i * 4 + 1] = c[1]; pal[i * 4 + 2] = c[2]; pal[i * 4 + 3] = 0;
            }
            byte[] old = null;
            using (var k = Registry.CurrentUser.OpenSubKey(Accent)) old = k == null ? null : k.GetValue("AccentPalette") as byte[];
            if (old != null && old.Length == 32) Array.Copy(old, 28, pal, 28, 4); else { pal[28] = 0xF7; pal[29] = 0x63; pal[30] = 0x0C; }
            SetBinary(Accent, "AccentPalette", pal);
            SetDword(Accent, "AccentColorMenu", Abgr(pal, 3));
            SetDword(Accent, "StartColorMenu", Abgr(pal, 4));
            SetDword(Dwm, "AccentColor", Abgr(pal, 3));
            SetDword(Dwm, "ColorizationColor", unchecked((int)(0xC4000000u | ((uint)r << 16) | ((uint)g << 8) | b)));
            SetDword(Dwm, "ColorizationAfterglow", unchecked((int)(0xC4000000u | ((uint)r << 16) | ((uint)g << 8) | b)));
            Notify("ImmersiveColorSet", "WindowsThemeElement");
        }

        static int Abgr(byte[] pal, int i) { return unchecked((int)(0xFF000000u | ((uint)pal[i * 4 + 2] << 16) | ((uint)pal[i * 4 + 1] << 8) | pal[i * 4])); }

        /// k > 0 — смешать с белым, k < 0 — с чёрным.
        static byte[] Shade(byte r, byte g, byte b, double k)
        {
            Func<byte, byte> f = c => (byte)Math.Round(k >= 0 ? c + (255 - c) * k : c * (1 + k));
            return new[] { f(r), f(g), f(b) };
        }

        /// Текущий цвет акцента (для отметки выбранного образца).
        public static int AccentRgb
        {
            get
            {
                int v = GetDword(Accent, "AccentColorMenu", 0);   // ABGR
                return ((v & 0xFF) << 16) | (v & 0xFF00) | ((v >> 16) & 0xFF);
            }
        }

        // ---------- прозрачность (эффект «акрил» у панели, «Пуска» и окон) ----------
        public static bool Transparency
        {
            get { return GetDword(Pers, "EnableTransparency", 1) != 0; }
            set { SetDword(Pers, "EnableTransparency", value ? 1 : 0); Notify("ImmersiveColorSet"); }
        }

        // ---------- кнопки ----------
        /// Поиск: 0 — скрыт, 1 — значок, 3 — значок и подпись, 2 — поле поиска.
        public static int SearchMode
        {
            get { return GetDword(Search, "SearchboxTaskbarMode", 2); }
            set { SetDword(Search, "SearchboxTaskbarMode", value); Notify("TraySettings"); }
        }
        public static bool TaskView
        {
            get { return GetDword(Adv, "ShowTaskViewButton", 1) != 0; }
            set { SetDword(Adv, "ShowTaskViewButton", value ? 1 : 0); Notify("TraySettings"); }
        }
        public static bool Widgets
        {
            get { return GetDword(Adv, "TaskbarDa", 1) != 0; }
            set { SetDword(Adv, "TaskbarDa", value ? 1 : 0); Notify("TraySettings"); }   // в новых сборках Windows может запретить — тогда будет ошибка
        }
        public static bool SecondsSupported { get { return false; } }
        public static bool Seconds
        {
            get { return GetDword(Adv, "ShowSecondsInSystemClock", 0) != 0; }
            set { SetDword(Adv, "ShowSecondsInSystemClock", value ? 1 : 0); Notify("TraySettings"); }
        }
    }
    /// TranslucentTB — бесплатная программа с открытым кодом из Microsoft Store: полностью прозрачная панель задач
    /// (Windows 10 и 11). GameBoost её только ставит, запускает и меняет её режим в её же файле настроек.
    static class Ttb
    {
        public const string Pfn = "28017CharlesMilette.TranslucentTB_v826wp6bftszj";
        public const string StoreId = "9PF4KZ2VN4W9";
        static readonly System.Web.Script.Serialization.JavaScriptSerializer Json = new System.Web.Script.Serialization.JavaScriptSerializer();
        static string SettingsFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Packages\" + Pfn + @"\RoamingState\settings.json"); } }

        /// Установлен для этого пользователя (запись о пакете Microsoft Store).
        public static bool Installed
        {
            get
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
                        return k != null && k.GetSubKeyNames().Any(n => n.StartsWith("28017CharlesMilette.TranslucentTB_", StringComparison.OrdinalIgnoreCase));
                }
                catch { return false; }
            }
        }

        public static bool Running
        {
            get { var ps = System.Diagnostics.Process.GetProcessesByName("TranslucentTB"); foreach (var p in ps) p.Dispose(); return ps.Length > 0; }
        }

        public static void Start()
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "shell:AppsFolder\\" + Pfn + "!TranslucentTB") { UseShellExecute = true });
        }

        /// Установить из Microsoft Store через winget. false — winget нет (старая Windows 10): тогда открывается страница магазина.
        public static bool Install()
        {
            string winget = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\winget.exe");
            if (!File.Exists(winget))
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-windows-store://pdp/?ProductId=" + StoreId) { UseShellExecute = true });
                return false;
            }
            var psi = new System.Diagnostics.ProcessStartInfo(winget, "install --id " + StoreId + " -s msstore --accept-package-agreements --accept-source-agreements --silent")
            { UseShellExecute = false, CreateNoWindow = true };
            using (var p = System.Diagnostics.Process.Start(psi)) { p.WaitForExit(10 * 60 * 1000); }
            if (!Installed) throw new Exception("Microsoft Store не установил TranslucentTB — попробуйте ещё раз или поставьте его из магазина вручную");
            return true;
        }

        const string Defaults = "{\"$schema\":\"https://TranslucentTB.github.io/settings.schema.json\"," +
            "\"desktop_appearance\":{\"accent\":\"clear\",\"color\":\"#00000000\",\"show_peek\":true,\"show_line\":false}," +
            "\"visible_window_appearance\":{\"enabled\":false,\"accent\":\"clear\",\"color\":\"#00000000\",\"show_peek\":true,\"show_line\":false}," +
            "\"maximized_window_appearance\":{\"enabled\":false,\"accent\":\"acrylic\",\"color\":\"#00000000\",\"show_peek\":true,\"show_line\":false}," +
            "\"start_opened_appearance\":{\"enabled\":false,\"accent\":\"normal\",\"color\":\"#00000000\",\"show_peek\":true,\"show_line\":false}," +
            "\"search_opened_appearance\":{\"enabled\":false,\"accent\":\"normal\",\"color\":\"#00000000\",\"show_peek\":true,\"show_line\":false}," +
            "\"task_view_opened_appearance\":{\"enabled\":false,\"accent\":\"normal\",\"color\":\"#00000000\",\"show_peek\":false,\"show_line\":false}," +
            "\"battery_saver_appearance\":{\"enabled\":false,\"accent\":\"opaque\",\"color\":\"#00000000\",\"show_peek\":true,\"show_line\":false}," +
            "\"hide_tray\":false,\"disable_saving\":false,\"verbosity\":\"warn\"}";

        static Dictionary<string, object> Load()
        {
            if (File.Exists(SettingsFile))
                for (int i = 0; i < 5; i++)
                {
                    string text;
                    try { text = File.ReadAllText(SettingsFile, Encoding.UTF8); }
                    catch (IOException) { System.Threading.Thread.Sleep(150); continue; }   // файл в эту секунду пишет сама TranslucentTB
                    try { var d = Json.DeserializeObject(text) as Dictionary<string, object>; if (d != null) return d; } catch { }
                    break;   // файл испорчен — берём стандартные настройки
                }
            return (Dictionary<string, object>)Json.DeserializeObject(Defaults);
        }

        /// Вид панели: clear — полностью прозрачная, blur — размытие, acrylic — стекло, normal — как в Windows.
        public static string Accent
        {
            get
            {
                try { return Convert.ToString(((Dictionary<string, object>)Load()["desktop_appearance"])["accent"]); } catch { return "clear"; }
            }
            set
            {
                var d = Load();
                object o; Dictionary<string, object> da = d.TryGetValue("desktop_appearance", out o) ? o as Dictionary<string, object> : null;
                if (da == null) { da = new Dictionary<string, object>(); d["desktop_appearance"] = da; }
                da["accent"] = value;
                if (!da.ContainsKey("color")) da["color"] = "#00000000";
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile));
                File.WriteAllText(SettingsFile, Json.Serialize(d), new UTF8Encoding(false));   // TranslucentTB сам замечает изменение файла
                // прозрачная панель работает только при включённых «Эффектах прозрачности» Windows — иначе она чёрная
                if (value != "normal" && !Taskbar.Transparency) Taskbar.Transparency = true;
                if (!Running) Start();
            }
        }
    }
}
