// GameBoost — MSI Cooler Boost (вентиляторы на максимум) через официальный WMI-интерфейс MSI_ACPI.
// Регистр EC 0x98, бит 7 — так же делает MSI Center (лог: "set_IsCoolerBoost sData(98,..)").
// Запись в EC требует прав администратора: при включении и при возврате Windows показывает запрос UAC.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace GameBoost
{
    static class Cooler
    {
        const byte Reg = 0x98, Bit = 0x80, Expected = 0x06;

        static string StateFile { get { return Path.Combine(Store.Dir, "cooler.state"); } }     // было ли включено до игры
        static string ResultFile { get { return Path.Combine(Store.Dir, "cooler.result"); } }   // результат последней операции
        public static string LogFile { get { return Path.Combine(Store.Dir, "cooler.log"); } }

        static bool? supported;
        /// Ноутбук MSI с интерфейсом MSI_ACPI (проверка без прав администратора).
        public static bool Supported
        {
            get
            {
                if (supported == null)
                {
                    try
                    {
                        bool msi = false;
                        using (var s = new ManagementObjectSearcher("SELECT Manufacturer FROM Win32_ComputerSystem"))
                            foreach (ManagementObject o in s.Get()) msi |= ((o["Manufacturer"] as string) ?? "").IndexOf("Micro-Star", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (msi) { var c = new ManagementClass(@"root\WMI", "MSI_ACPI", null); c.Get(); }
                        supported = msi;
                    }
                    catch { supported = false; }
                }
                return supported.Value;
            }
        }

        /// Из обычного процесса: "on" — включить, запомнив прежнее состояние; "restore" — вернуть прежнее.
        /// Каждый раз Windows спрашивает подтверждение (UAC). Возвращает итоговое состояние или null при отказе/ошибке.
        public static bool? Run(string mode)
        {
            try { File.Delete(ResultFile); } catch { }
            try
            {
                var p = Process.Start(new ProcessStartInfo(Shortcut.ExePath, "--coolerboost " + mode) { Verb = "runas", UseShellExecute = true });
                p.WaitForExit(30000);
            }
            catch (Win32Exception) { return null; }   // пользователь нажал «Нет» в окне UAC
            try
            {
                var t = File.ReadAllText(ResultFile).Trim();
                if (t == "1") return true;
                if (t == "0") return false;
            }
            catch { }
            return null;
        }

        // ================= Ниже — код, который работает с правами администратора =================

        static bool IsAdmin { get { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); } }

        static void Log(string s)
        {
            try { File.AppendAllText(LogFile, DateTime.Now.ToString("dd.MM HH:mm:ss") + "  " + s + Environment.NewLine, Encoding.UTF8); } catch { }
        }

        static ManagementObject Acpi()
        {
            using (var s = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM MSI_ACPI"))
                foreach (ManagementObject o in s.Get()) return o;
            throw new Exception("MSI_ACPI не найден");
        }

        static ManagementBaseObject Pkg(byte[] b)
        {
            var buf = new byte[32];
            Array.Copy(b, buf, b.Length);
            var cls = new ManagementClass(@"root\WMI", "Package_32", null);
            var pkg = cls.CreateInstance();
            pkg["Bytes"] = buf;
            return pkg;
        }

        static byte[] Call(ManagementObject acpi, string method, byte[] data)
        {
            var inP = acpi.GetMethodParameters(method);
            inP["Data"] = Pkg(data);
            var outP = acpi.InvokeMethod(method, inP, null);
            if (outP == null || outP["Data"] == null) return null;
            return (byte[])((ManagementBaseObject)outP["Data"])["Bytes"];
        }

        // Регистры EC (проверены на этом ноутбуке: температура GPU из EC совпала с NVIDIA)
        const byte CpuTemp = 0x68, CpuFan = 0x71, GpuTemp = 0x80, GpuFan = 0x89, FanMode = 0xD4;
        const byte ModeAuto = 0x0D, ModeSilent = 0x4D, ModeAdvanced = 0x8D;   // значения из логов MSI Center

        static int Read(ManagementObject acpi, byte reg)
        {
            var r = Call(acpi, "Get_Data", new[] { reg });
            return r != null && r[0] == 1 ? r[1] : -1;
        }

        /// Датчики: "cpuT;cpuFan;gpuT;gpuFan;fanMode;coolerBoost" (только чтение).
        public static string Sensors()
        {
            var a = Acpi();
            if (!Compatible(a)) return ";;;;?";   // другая модель MSI — адреса датчиков могут отличаться
            int ct = Read(a, CpuTemp), cf = Read(a, CpuFan), gt = Read(a, GpuTemp), gf = Read(a, GpuFan), fm = Read(a, FanMode), cb = Read(a, Reg);
            string mode = fm == ModeSilent ? "silent" : fm == ModeAuto ? "auto" : fm == ModeAdvanced ? "advanced" : "?";
            if (cb >= 0 && (cb & Bit) != 0) mode = "max";
            Func<int, int, int, string> ok = (v, lo, hi) => v >= lo && v <= hi ? v.ToString() : "";
            return string.Join(";", new[] { ok(ct, 10, 110), ok(cf, 0, 150), ok(gt, 10, 110), ok(gf, 0, 150), mode });
        }

        /// «Подпись» контроллера, проверенная на MSI GF63 Thin 11UC: режим вентиляторов 0x0D/0x4D/0x8D и 0x98 = 0x06/0x86.
        /// На других моделях адреса могут значить другое — тогда GameBoost ничего не читает и не пишет.
        static bool Compatible(ManagementObject a)
        {
            int d4 = Read(a, FanMode), cb = Read(a, Reg);
            return (d4 == ModeAuto || d4 == ModeSilent || d4 == ModeAdvanced) && cb >= 0 && (cb & 0x7F) == Expected;
        }

        /// Режим вентиляторов: silent / auto / max (max = авто + Cooler Boost). Пишет только при ожидаемых значениях.
        public static string SetFan(string mode)
        {
            var a = Acpi();
            var d4 = Call(a, "Get_Data", new[] { FanMode });
            var cb = Call(a, "Get_Data", new[] { Reg });
            if (d4 == null || cb == null || d4[0] != 1 || cb[0] != 1 ||
                (d4[1] != ModeAuto && d4[1] != ModeSilent && d4[1] != ModeAdvanced) || (cb[1] & 0x7F) != Expected)
            {
                Log(string.Format("SetFan СТОП: D4={0}, 98={1}", d4 == null ? "?" : d4[1].ToString("X2"), cb == null ? "?" : cb[1].ToString("X2")));
                return "вентиляторы: не изменены (неожиданное состояние контроллера)";
            }
            byte wantMode = mode == "silent" ? ModeSilent : ModeAuto;
            bool wantBoost = mode == "max";
            if (d4[1] != wantMode) Call(a, "Set_Data", new[] { FanMode, wantMode });
            if (((cb[1] & Bit) != 0) != wantBoost) Call(a, "Set_Data", new[] { Reg, (byte)(wantBoost ? (cb[1] | Bit) : (cb[1] & ~Bit)) });
            int nm = Read(a, FanMode), nb = Read(a, Reg);
            if (nm != wantMode)
            {
                Call(a, "Set_Data", new[] { FanMode, ModeAuto });   // контроллер не принял режим — возвращаем авто
                Log("SetFan: режим " + mode + " не принят (D4=" + nm.ToString("X2") + "), возвращено авто");
                return "вентиляторы: режим «" + mode + "» не поддерживается, оставлено авто";
            }
            Log(string.Format("SetFan {0}: D4={1:X2}, 98={2:X2}", mode, nm, nb));
            return "вентиляторы: " + (mode == "silent" ? "тихий режим" : mode == "max" ? "максимум (Cooler Boost)" : "авто");
        }

        /// --coolerboost on|restore|off|read  (выполняется в процессе с правами администратора)
        public static int Elevated(string mode)
        {
            string result = "err";
            try
            {
                if (!IsAdmin) { Log("нет прав администратора"); return 5; }
                var acpi = Acpi();
                var r = Call(acpi, "Get_Data", new[] { Reg });
                if (r == null || r[0] != 1 || (r[1] & 0x7F) != Expected)
                {
                    Log(string.Format("СТОП: неожиданное значение регистра ({0}). Ничего не записываю.", r == null ? "null" : BitConverter.ToString(r, 0, 4)));
                    return 4;
                }
                bool cur = (r[1] & Bit) != 0, target;
                if (mode == "on") { File.WriteAllText(StateFile, cur ? "1" : "0"); target = true; }
                else if (mode == "restore") target = File.Exists(StateFile) && File.ReadAllText(StateFile).Trim() == "1";
                else if (mode == "off") target = false;
                else target = cur;
                if (target != cur)
                    Call(acpi, "Set_Data", new[] { Reg, (byte)(target ? (r[1] | Bit) : (r[1] & ~Bit)) });
                var r2 = Call(acpi, "Get_Data", new[] { Reg });
                bool now = r2 != null && (r2[1] & Bit) != 0;
                Log(string.Format("{0}: было {1}, стало {2} (0x{3:X2})", mode, cur ? "ВКЛ" : "ВЫКЛ", now ? "ВКЛ" : "ВЫКЛ", r2 == null ? 0 : r2[1]));
                result = now ? "1" : "0";
                return 0;
            }
            catch (Exception ex) { Log("ошибка: " + ex.Message); return 6; }
            finally { try { File.WriteAllText(ResultFile, result); } catch { } }
        }
    }
}
