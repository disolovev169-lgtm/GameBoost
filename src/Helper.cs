// GameBoostHelper.exe — отдельная маленькая служба управления железом для GameBoost (без интерфейса).
// Собирается из: Helper.cs, Agent.cs, Core.cs, Shared.cs, Cooler.cs, Profile.cs, Etw.cs.
//   GameBoostHelper.exe --install <SID>   — (с правами администратора) скопироваться в Program Files и зарегистрировать службу
//   GameBoostHelper.exe --uninstall       — (с правами администратора) удалить службу
//   GameBoostHelper.exe --service <SID>   — режим службы (запускает Windows)
// Служба НЕ стартует вместе с Windows: её запускает GameBoost, когда нужно, и она сама закрывается после 10 минут простоя.
using System;
using System.Linq;
using System.Reflection;

[assembly: AssemblyTitle("GameBoost Helper")]
[assembly: AssemblyDescription("Служба GameBoost: режимы питания, частоты видеокарты, вентиляторы MSI, датчики и счётчик FPS")]
[assembly: AssemblyCompany("GameBoost")]
[assembly: AssemblyProduct("GameBoost")]
[assembly: AssemblyCopyright("© 2026 GameBoost")]
[assembly: AssemblyVersion("2.16.0.0")]
[assembly: AssemblyFileVersion("2.16.0.0")]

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
