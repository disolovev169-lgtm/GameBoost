// Gula Fast — температура процессора на любом ПК (Intel/AMD): через библиотеку LibreHardwareMonitor и драйвер PawnIO.
// Работает только в помощнике (у него права администратора). Библиотека лежит рядом с GulaFastHelper.exe и подключается
// «на лету» — если её нет или драйвер не установлен, температура просто недоступна, всё остальное работает как раньше.
using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace GameBoost
{
    static class CpuTemp
    {
        static object computer;       // LibreHardwareMonitor.Hardware.Computer
        static bool failed;
        static int tries;
        static DateTime lastTry = DateTime.MinValue;
        public static string LastError = "";

        static string Dir { get { return Path.GetDirectoryName(Assembly.GetEntryAssembly() != null ? Assembly.GetEntryAssembly().Location : Assembly.GetExecutingAssembly().Location); } }
        public static bool LibraryPresent { get { return File.Exists(Path.Combine(Dir, "LibreHardwareMonitorLib.dll")); } }

        static bool Open()
        {
            if (computer != null) return true;
            if (failed && (DateTime.UtcNow - lastTry).TotalMinutes < 5) return false;   // драйвер мог быть поставлен позже — пробуем снова раз в 5 минут
            lastTry = DateTime.UtcNow; failed = false; tries++;
            try
            {
                string dll = Path.Combine(Dir, "LibreHardwareMonitorLib.dll");
                if (!File.Exists(dll)) { failed = true; LastError = "нет LibreHardwareMonitorLib.dll"; return false; }
                var dir = Dir;
                ResolveEventHandler h = (s, e) =>
                {
                    var f = Path.Combine(dir, new AssemblyName(e.Name).Name + ".dll");
                    return File.Exists(f) ? Assembly.LoadFrom(f) : null;
                };
                AppDomain.CurrentDomain.AssemblyResolve += h;
                var asm = Assembly.LoadFrom(dll);
                var t = asm.GetType("LibreHardwareMonitor.Hardware.Computer", true);
                var c = Activator.CreateInstance(t);
                t.GetProperty("IsCpuEnabled").SetValue(c, true, null);
                t.GetMethod("Open", Type.EmptyTypes).Invoke(c, null);
                computer = c;
                return true;
            }
            catch (Exception ex) { failed = true; LastError = (ex.InnerException ?? ex).Message; computer = null; return false; }
        }

        /// Свойство/метод объекта: классы библиотеки внутренние, поэтому ищем через публичные интерфейсы.
        static object P(object o, string name)
        {
            foreach (var t in new[] { o.GetType() }.Concat(o.GetType().GetInterfaces()))
            {
                var pi = t.GetProperty(name);
                if (pi != null) return pi.GetValue(o, null);
            }
            return null;
        }
        static void Call(object o, string name)
        {
            foreach (var t in new[] { o.GetType() }.Concat(o.GetType().GetInterfaces()))
            {
                var mi = t.GetMethod(name, Type.EmptyTypes);
                if (mi != null) { mi.Invoke(o, null); return; }
            }
        }

        /// Температура процессора в °C или -1, если считать нечем.
        public static int Read()
        {
            try
            {
                if (!Open()) return -1;
                double best = -1, pkg = -1, tctl = -1, max = -1;
                foreach (object hw in (System.Collections.IEnumerable)P(computer, "Hardware"))
                {
                    if (P(hw, "HardwareType").ToString() != "Cpu") continue;
                    Call(hw, "Update");
                    foreach (object s in (System.Collections.IEnumerable)P(hw, "Sensors"))
                    {
                        if (P(s, "SensorType").ToString() != "Temperature") continue;
                        var val = P(s, "Value") as float?; if (val == null) continue;
                        double v = val.Value; string n = ((string)P(s, "Name") ?? "").ToLowerInvariant();
                        if (v < 10 || v > 125) continue;
                        if (n.Contains("package")) pkg = Math.Max(pkg, v);
                        else if (n.Contains("tctl") || n.Contains("tdie")) tctl = Math.Max(tctl, v);
                        else if (n.Contains("max")) max = Math.Max(max, v);
                        else best = Math.Max(best, v);   // отдельные ядра
                    }
                }
                double r = pkg > 0 ? pkg : tctl > 0 ? tctl : max > 0 ? max : best;
                return r > 0 ? (int)Math.Round(r) : -1;
            }
            catch (Exception ex) { LastError = (ex.InnerException ?? ex).Message; return -1; }
        }

        public static void Close()
        {
            try { if (computer != null) Call(computer, "Close"); } catch { }
            computer = null;
        }
    }
}
