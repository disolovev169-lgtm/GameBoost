// GulaFastHelper.exe — отдельная маленькая служба управления железом для Gula Fast (без интерфейса).
// Собирается из: Helper.cs, Agent.cs, Core.cs, Shared.cs, Cooler.cs, Profile.cs, Etw.cs.
//   GulaFastHelper.exe --install <SID>   — (с правами администратора) скопироваться в Program Files и зарегистрировать службу
//   GulaFastHelper.exe --uninstall       — (с правами администратора) удалить службу
//   GulaFastHelper.exe --service <SID>   — режим службы (запускает Windows)
// Служба НЕ стартует вместе с Windows: её запускает Gula Fast, когда нужно, и она сама закрывается после 10 минут простоя.
using System;
using System.Linq;
using System.Reflection;

[assembly: AssemblyTitle("Gula Fast Helper")]
[assembly: AssemblyDescription("Служба Gula Fast: режимы питания, частоты видеокарты, вентиляторы MSI, датчики и счётчик FPS")]
[assembly: AssemblyCompany("Gula Fast")]
[assembly: AssemblyProduct("Gula Fast")]
[assembly: AssemblyCopyright("© 2026 Gula Fast")]
[assembly: AssemblyVersion("3.0.0.0")]
[assembly: AssemblyFileVersion("3.0.0.0")]

namespace GameBoost
{
    static class HelperProgram
    {
        static int Main(string[] args)
        {
            int i = Array.IndexOf(args, "--service");
            if (i >= 0 && i + 1 < args.Length) return Agent.RunService(args[i + 1]);
            i = Array.IndexOf(args, "--install");
            if (i >= 0 && i + 1 < args.Length) return Agent.InstallService(args[i + 1]);
            if (args.Contains("--uninstall")) return Agent.UninstallService();
            return 2;
        }
    }
}
