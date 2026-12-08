// Gula Fast — тонкая настройка на время игры: быстрые ядра, экономный фон (EcoQoS), очистка ОЗУ, автоопределение игр.
// Всё откатывается после игры. Без внедрения в процессы игр — безопасно для античитов.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace GameBoost
{
    /// Процесс, которому на время игры включён экономный режим.
    class EcoItem { public int Pid; public DateTime Start; public string Name; }

    static class Tune
    {
        // ---------- WinAPI ----------
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetSystemCpuSetInformation(IntPtr info, uint len, out uint returned, IntPtr process, uint flags);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetProcessInformation(IntPtr h, int cls, ref PowerThrottle info, int size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetProcessInformation(IntPtr h, int cls, ref PowerThrottle info, int size);
        [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder sb, ref int size);

        [StructLayout(LayoutKind.Sequential)] struct PowerThrottle { public uint Version, ControlMask, StateMask; }
        [StructLayout(LayoutKind.Sequential)]
        struct MemStatus { public uint Length, Load; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirt, AvailVirt, AvailExt; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemStatus m);

        const uint QUERY_LIMITED = 0x1000, SET_INFO = 0x0200, SET_QUOTA = 0x0100;
        const int ProcessPowerThrottling = 4;

        // ---------- что нельзя трогать ----------
        // Системное, звук/голос, стрим, античиты, драйверы видеокарты — их не замедляем и не «чистим» никогда.
        public const string DefaultProtect = "discord, obs, obs64, streamlabs, telegram, teamspeak, ts3client, mumble, zoom, teams, skype";
        static readonly Regex Always = new Regex(
            @"^(idle|system|registry|smss|csrss|wininit|winlogon|services|lsass|svchost|dwm|explorer|sihost|ctfmon|fontdrvhost|audiodg|taskhostw|runtimebroker|searchhost|startmenuexperiencehost|shellexperiencehost|textinputhost|securityhealth.*|msmpeng|nissrv|steam|steamservice|gulafast.*|nv.*|amd.*|radeon.*|rtss.*|msiafterburner|easyanticheat.*|eac.*|beservice|battleye.*|vgc|vgtray|faceit.*|esea.*|gamingservices.*|xbox.*)$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        static string ProtectFile { get { return Path.Combine(Store.Dir, "protect.cfg"); } }
        public static string LoadProtect()
        {
            try { return File.Exists(ProtectFile) ? File.ReadAllText(ProtectFile, Encoding.UTF8).Trim() : DefaultProtect; } catch { return DefaultProtect; }
        }
        public static void SaveProtect(string s)
        {
            try { Directory.CreateDirectory(Store.Dir); File.WriteAllText(ProtectFile, s, Encoding.UTF8); } catch { }
        }
        public static HashSet<string> ProtectSet()
        {
            return new HashSet<string>(Store.SplitNames(LoadProtect()), StringComparer.OrdinalIgnoreCase);
        }
        public static bool IsProtected(string name, HashSet<string> protect) { return Always.IsMatch(name) || protect.Contains(name); }

        static readonly int mySession = Process.GetCurrentProcess().SessionId;

        /// Обычные программы пользователя в текущем сеансе (без защищённых, без игры).
        static List<Process> UserProcs(string gameProc)
        {
            var protect = ProtectSet(); var res = new List<Process>();
            foreach (var p in Process.GetProcesses())
            {
                bool ok = false;
                try
                {
                    ok = p.SessionId == mySession && p.Id != Process.GetCurrentProcess().Id
                         && !string.Equals(p.ProcessName, gameProc, StringComparison.OrdinalIgnoreCase)
                         && !IsProtected(p.ProcessName, protect);
                }
                catch { }
                if (ok) res.Add(p); else p.Dispose();
            }
            return res;
        }

        // ---------- 1. быстрые ядра (гибридные процессоры) ----------
        /// Маска «больших» ядер (P-cores) у гибридного процессора (Intel 12-го поколения и новее). 0 — ядра одинаковые, ничего делать не нужно.
        public static ulong FastCoresMask()
        {
            try
            {
                uint need; GetSystemCpuSetInformation(IntPtr.Zero, 0, out need, IntPtr.Zero, 0);
                if (need == 0) return 0;
                var buf = Marshal.AllocHGlobal((int)need);
                try
                {
                    if (!GetSystemCpuSetInformation(buf, need, out need, IntPtr.Zero, 0)) return 0;
                    var eff = new List<KeyValuePair<int, int>>();   // (логический номер, класс эффективности)
                    for (int off = 0; off < need;)
                    {
                        int size = Marshal.ReadInt32(buf, off), type = Marshal.ReadInt32(buf, off + 4);
                        if (size <= 0) break;
                        if (type == 0)
                        {
                            int group = Marshal.ReadInt16(buf, off + 12);
                            int logical = Marshal.ReadByte(buf, off + 14), cls = Marshal.ReadByte(buf, off + 18);
                            if (group == 0) eff.Add(new KeyValuePair<int, int>(logical, cls));
                        }
                        off += size;
                    }
                    if (eff.Select(e => e.Value).Distinct().Count() < 2) return 0;
                    int best = eff.Max(e => e.Value);
                    ulong mask = 0;
                    foreach (var e in eff) if (e.Value == best && e.Key < 64) mask |= 1UL << e.Key;
                    return mask;
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
            catch { return 0; }
        }

        /// Закрепить игру на быстрых ядрах. Возвращает прежнюю маску (для отката) или 0, если не применилось.
        public static long PinToFast(Process p, ulong mask)
        {
            try
            {
                long old = (long)p.ProcessorAffinity;
                p.ProcessorAffinity = (IntPtr)(long)mask;
                return old;
            }
            catch { return 0; }
        }

        // ---------- 2. экономный фон (EcoQoS) ----------
        /// Переводит остальные программы пользователя в энергосберегающий режим: они меньше отбирают процессор у игры.
        public static List<EcoItem> EcoStart(string gameProc, Action<string> log)
        {
            var list = new List<EcoItem>();
            if (!EcoSupported) return list;
            foreach (var p in UserProcs(gameProc))
            {
                IntPtr h = IntPtr.Zero;
                try
                {
                    h = OpenProcess(QUERY_LIMITED | SET_INFO, false, p.Id);
                    if (h == IntPtr.Zero) continue;
                    var cur = new PowerThrottle { Version = 1 };
                    if (GetProcessInformation(h, ProcessPowerThrottling, ref cur, 12) && cur.ControlMask != 0) continue;   // уже настроен системой/программой — не трогаем
                    var st = new PowerThrottle { Version = 1, ControlMask = 1, StateMask = 1 };
                    if (SetProcessInformation(h, ProcessPowerThrottling, ref st, 12)) list.Add(new EcoItem { Pid = p.Id, Start = p.StartTime, Name = p.ProcessName });
                }
                catch { }
                finally { if (h != IntPtr.Zero) CloseHandle(h); p.Dispose(); }
            }
            return list;
        }

        /// Вернуть всё как было (режим «по решению системы»).
        public static int EcoRestore(List<EcoItem> list)
        {
            int n = 0;
            foreach (var it in list)
            {
                IntPtr h = IntPtr.Zero;
                try
                {
                    using (var p = Process.GetProcessById(it.Pid))
                    {
                        if (p.StartTime != it.Start) continue;   // номер уже занят другой программой
                        h = OpenProcess(QUERY_LIMITED | SET_INFO, false, it.Pid);
                        if (h == IntPtr.Zero) continue;
                        var st = new PowerThrottle { Version = 1, ControlMask = 0, StateMask = 0 };
                        if (SetProcessInformation(h, ProcessPowerThrottling, ref st, 12)) n++;
                    }
                }
                catch { }
                finally { if (h != IntPtr.Zero) CloseHandle(h); }
            }
            return n;
        }

        // ---------- 3. очистка оперативной памяти ----------
        public static long FreeRamMB()
        {
            var m = new MemStatus { Length = (uint)Marshal.SizeOf(typeof(MemStatus)) };
            return GlobalMemoryStatusEx(ref m) ? (long)(m.AvailPhys / 1048576) : 0;
        }

        /// Просит Windows убрать из памяти данные, которые программы сейчас не используют. Ничего не закрывается.
        /// Возвращает, сколько МБ освобождено (по занятой программами памяти).
        public static long FlushRam(string gameProc, out int count)
        {
            long before = 0, after = 0; count = 0;
            foreach (var p in UserProcs(gameProc))
            {
                IntPtr h = IntPtr.Zero;
                try
                {
                    long ws = p.WorkingSet64;
                    h = OpenProcess(QUERY_LIMITED | SET_QUOTA, false, p.Id);
                    if (h == IntPtr.Zero || !EmptyWorkingSet(h)) continue;
                    p.Refresh(); before += ws; after += p.WorkingSet64; count++;
                }
                catch { }
                finally { if (h != IntPtr.Zero) CloseHandle(h); p.Dispose(); }
            }
            return Math.Max(0, (before - after) / 1048576);
        }

        // ---------- 4. таймер Windows ----------
        /// Номер сборки Windows (Windows 10 — 10240…19045, Windows 11 — 22000 и новее).
        public static int Build
        {
            get { int b; int.TryParse(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild", "0") as string, out b); return b; }
        }
        /// Экономный фон (EcoQoS) есть в Windows 10 версии 1709 (сборка 16299) и новее.
        public static bool EcoSupported { get { return Build >= 16299; } }
        /// 0 — запрос таймера уже действует на всю систему (Windows 10 до версии 2004); 1 — нужен «глобальный таймер» (Windows 11);
        /// 2 — недоступно (Windows 10 версии 2004–22H2: запрос действует только на свою программу, а переключателя в системе нет).
        public static int TimerMode { get { int b = Build; return b < 19041 ? 0 : b >= 22000 ? 1 : 2; } }

        const string KernelKey = @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel";
        /// Включён ли «глобальный» таймер: без него Windows 11 не применяет запрос одной программы к остальным.
        public static bool TimerGlobalOn
        {
            get { try { using (var k = Registry.LocalMachine.OpenSubKey(KernelKey)) return k != null && Convert.ToInt32(k.GetValue("GlobalTimerResolutionRequests", 0)) == 1; } catch { return false; } }
        }
        /// Только в службе-помощнике (права администратора).
        public static string SetTimerGlobal(bool on)
        {
            using (var k = Registry.LocalMachine.CreateSubKey(KernelKey))
            {
                if (on) k.SetValue("GlobalTimerResolutionRequests", 1, RegistryValueKind.DWord);
                else k.DeleteValue("GlobalTimerResolutionRequests", false);
            }
            return on ? "включён (нужна перезагрузка)" : "выключен (нужна перезагрузка)";
        }

        // ---------- 5. автоопределение запуска игры ----------
        /// Имена процессов, запущенных в этом сеансе (для сравнения «что появилось»).
        public static HashSet<string> RunningNames()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Process.GetProcesses()) { try { set.Add(p.ProcessName); } catch { } finally { p.Dispose(); } }
            return set;
        }
    }
}
