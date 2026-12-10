// Общее для Gula Fast и установщика.
using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace GameBoost
{
    static class Shared
    {
        /// Версия «языка» службы-помощника. Увеличивать ТОЛЬКО когда меняется код службы
        /// (Agent / HwApply / Etw / Cooler / Profile). Обычные обновления Gula Fast службу не трогают —
        /// и Windows не спрашивает разрешение заново.
        public const int ServiceProtocol = 8;   // 3: отдельный хелпер; 4: команда TASKBAR; 5: FPS по методу Fraps; 6: новое имя Gula Fast (служба GulaFastHelper); 7: команды TIMER / TIMERGLOBAL; 8: температура процессора на любом ПК (LibreHardwareMonitor + драйвер PawnIO)
    }

    /// Программа раньше называлась GameBoost. Перенос на новое имя: настройки, автозапуск, ярлыки, запись в «Приложениях».
    /// Старая папка настроек НЕ удаляется — остаётся как резервная копия.
    static class Legacy
    {
        static string AppData { get { return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); } }
        static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        public static string OldData { get { return Path.Combine(AppData, "GameBoost"); } }
        public static string NewData { get { return Path.Combine(AppData, "GulaFast"); } }
        public static string OldDir { get { return Path.Combine(Local, @"Programs\GameBoost"); } }
        public static string OldExe { get { return Path.Combine(OldDir, "GameBoost.exe"); } }
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string OldUninstall = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\GameBoost";

        /// Перенести список игр и настройки (один раз: если новой папки ещё нет).
        public static void CopyData()
        {
            if (Environment.GetEnvironmentVariable("GAMEBOOST_DATA") != null) return;   // тестовая папка данных — ничего не трогаем
            try
            {
                if (Directory.Exists(NewData) || !Directory.Exists(OldData)) return;
                CopyDir(OldData, NewData);
            }
            catch { }
        }

        static void CopyDir(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from)) { try { File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true); } catch { } }
            foreach (var d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
        }

        /// Есть ли старая установка GameBoost (для установщика: это обновление, а не новая установка).
        public static bool OldInstalled { get { return File.Exists(OldExe); } }

        /// Убрать следы старой программы и перевести всё на новую. newExe — путь к GulaFast.exe.
        public static void Cleanup(string newExe)
        {
            // автозапуск значков заряда: был включён — включаем у новой программы
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                    if (k != null && k.GetValue("GameBoost Headset") != null)
                    {
                        k.SetValue("GulaFast Headset", "\"" + newExe + "\" --headset");
                        k.DeleteValue("GameBoost Headset", false);
                    }
            }
            catch { }

            // ярлыки
            string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), menu = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            foreach (var f in new[] { Path.Combine(desk, "GameBoost.lnk"), Path.Combine(menu, "GameBoost.lnk") }) { try { File.Delete(f); } catch { } }
            // ярлыки игр «Игра (GameBoost).lnk» → «Игра (Gula Fast).lnk», запуск через новую программу
            try
            {
                var t = Type.GetTypeFromProgID("WScript.Shell");
                dynamic sh = Activator.CreateInstance(t);
                foreach (var f in Directory.GetFiles(desk, "*(GameBoost).lnk"))
                {
                    try
                    {
                        dynamic old = sh.CreateShortcut(f);
                        string args = old.Arguments, icon = old.IconLocation, desc = old.Description;
                        var nf = Path.Combine(desk, Path.GetFileName(f).Replace("(GameBoost)", "(Gula Fast)"));
                        dynamic l = sh.CreateShortcut(nf);
                        l.TargetPath = newExe; l.Arguments = args; l.WorkingDirectory = Path.GetDirectoryName(newExe);
                        if (!string.IsNullOrEmpty(icon) && icon.IndexOf("GameBoost.exe", StringComparison.OrdinalIgnoreCase) < 0) l.IconLocation = icon;
                        l.Description = (desc ?? "").Replace("GameBoost", "Gula Fast");
                        l.Save();
                        File.Delete(f);
                    }
                    catch { }
                }
            }
            catch { }

            // ссылки «Mod Manager Download» с Nexus
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\nxm\shell\open\command", true))
                {
                    var v = k == null ? null : k.GetValue("") as string;
                    if (v != null && v.IndexOf("GameBoost.exe", StringComparison.OrdinalIgnoreCase) >= 0)
                        k.SetValue("", "\"" + newExe + "\" --nxm \"%1\"");
                }
            }
            catch { }

            // запись в «Приложениях» и папка старой программы (настройки в AppData остаются копией)
            try { Registry.CurrentUser.DeleteSubKeyTree(OldUninstall, false); } catch { }
            for (int i = 0; i < 8 && Directory.Exists(OldDir); i++)
            {
                try { Directory.Delete(OldDir, true); } catch { System.Threading.Thread.Sleep(300); }
            }
        }
    }
}
