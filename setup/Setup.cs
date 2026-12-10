// Gula Fast Setup — установщик и обновлятор. Внутри (как ресурс) лежит GulaFast.exe.
// Ставит программу для текущего пользователя (без прав администратора):
//   %LOCALAPPDATA%\Programs\GulaFast, ярлыки в «Пуске» и на рабочем столе, запись в «Приложения и возможности».
// Если Gula Fast уже установлен — сам понимает это: «Обновить 2.2 → 2.3», показывает что нового,
// сохраняет игры/настройки и выбор ярлыка, обновляет службу-помощника.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: AssemblyTitle("Gula Fast Setup")]
[assembly: AssemblyProduct("Gula Fast")]
[assembly: AssemblyCompany("Gula Fast")]
[assembly: AssemblyCopyright("© 2026 Gula Fast")]
[assembly: AssemblyDescription("Установщик Gula Fast")]
[assembly: AssemblyVersion("3.2.0.0")]
[assembly: AssemblyFileVersion("3.2.0.0")]

namespace GameBoostSetup
{
    static class Installer
    {
        public static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\GulaFast"); } }
        public static string Exe { get { return Path.Combine(Dir, "GulaFast.exe"); } }
        static string DeskLnk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Gula Fast.lnk"); } }
        static string MenuLnk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Gula Fast.lnk"); } }
        static string SvcExe { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"GulaFast\GulaFastHelper.exe"); } }
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\GulaFast";

        public static string HelperExe { get { return Path.Combine(Dir, "GulaFastHelper.exe"); } }

        static byte[] Res(string name)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
        }
        static byte[] payload, helper;
        static byte[] Payload { get { return payload ?? (payload = Res("GulaFast.exe")); } }
        static byte[] HelperPayload { get { return helper ?? (helper = Res("GulaFastHelper.exe")); } }

        /// Версия программы внутри установщика (берётся из самого GulaFast.exe — не может разойтись).
        public static Version NewVersion
        {
            get { try { return Assembly.ReflectionOnlyLoad(Payload).GetName().Version; } catch { return Assembly.GetExecutingAssembly().GetName().Version; } }
        }

        /// Установленная версия или null.
        public static Version InstalledVersion
        {
            get
            {
                try
                {
                    if (File.Exists(Exe)) { var fv = FileVersionInfo.GetVersionInfo(Exe).FileVersion; Version v; if (Version.TryParse(fv, out v)) return v; }
                    // стоит ещё под старым именем GameBoost — это обновление, а не новая установка
                    if (GameBoost.Legacy.OldInstalled) { Version v; if (Version.TryParse(FileVersionInfo.GetVersionInfo(GameBoost.Legacy.OldExe).FileVersion, out v)) return v; }
                    using (var k = Registry.CurrentUser.OpenSubKey(Key))
                    {
                        Version v; var s = k == null ? null : k.GetValue("DisplayVersion") as string;
                        if (s != null && File.Exists(Exe) && Version.TryParse(s, out v)) return v;
                    }
                }
                catch { }
                return null;
            }
        }

        public static bool DesktopShortcutExists { get { return File.Exists(DeskLnk) || File.Exists(Path.Combine(Path.GetDirectoryName(DeskLnk), "GameBoost.lnk")); } }
        public static bool ServiceInstalled { get { return File.Exists(SvcExe); } }
        /// Служба установлена, но говорит на старом «языке» — тогда её нужно обновить (одно подтверждение Windows).
        public static bool ServiceOutdated
        {
            get
            {
                if (!ServiceInstalled) return false;
                try
                {
                    using (var c = new System.IO.Pipes.NamedPipeClientStream(".", "GulaFast_helper", System.IO.Pipes.PipeDirection.InOut))
                    {
                        c.Connect(1000);
                        var w = new StreamWriter(c) { AutoFlush = true }; var r = new StreamReader(c);
                        w.WriteLine("PROTO");
                        return r.ReadLine() != GameBoost.Shared.ServiceProtocol.ToString();
                    }
                }
                catch { return false; }   // служба не запущена — программа сама разберётся при первом обращении
            }
        }

        public static string Short(Version v) { return v == null ? "" : v.Build > 0 ? v.ToString(3) : v.ToString(2); }

        /// Что нового: версия → список изменений.
        public static readonly KeyValuePair<Version, string[]>[] Changelog =
        {
            new KeyValuePair<Version, string[]>(new Version(3, 2), new[] {
                "Температура процессора теперь на любом ПК (Intel и AMD), а не только на ноутбуках MSI: показывается в «Тесте ПК», на вкладке «Производительность» и в оверлее",
                "Для этого ставится маленький подписанный драйвер PawnIO (один запрос Windows при установке или обновлении службы-помощника)",
                "Новая вкладка «Плитки Steam»: свои или подобранные обложки, широкие плитки, фоны и логотипы игр в библиотеке Steam — одним кликом, с кнопкой «Вернуть как было»",
                "Частота экрана по умолчанию — максимальная для вашего монитора (а не жёсткие 144 Гц); тест точности FPS тоже берёт максимальную частоту монитора" }),
            new KeyValuePair<Version, string[]>(new Version(3, 1), new[] {
                "Игра на быстрых ядрах: у гибридных процессоров Intel (P- и E-ядра) игра закрепляется на мощных ядрах и после выхода открепляется",
                "Экономный фон: остальные программы переводятся в энергосберегающий режим Windows 11 (EcoQoS) и меньше отбирают процессор; после игры всё возвращается",
                "Таймер Windows 0,5 мс на время игры — ровнее кадры; в Настройках есть «Глобальный таймер» для Windows 11 (нужна перезагрузка). Всё работает и на Windows 10: экономный фон — с версии 1709, таймер — до версии 2004",
                "Очистка оперативной памяти: перед игрой и кнопкой в Настройках; ничего не закрывается",
                "Автоопределение игр: запустили игру из Steam, лаунчера или ярлыка — оптимизация включится сама (включается в Настройках)",
                "«Фоновые программы»: список «Не трогать никогда» (Discord, OBS и др.) и кнопка «Что закроется сейчас» с занимаемой памятью",
                "Служба-помощник обновится — Windows один раз спросит разрешение" }),
            new KeyValuePair<Version, string[]>(new Version(3, 0), new[] {
                "GameBoost теперь называется Gula Fast — игры, режимы и настройки переносятся сами, ярлыки игр обновляются",
                "Настройки (шестерёнка рядом с названием): 5 тем оформления — классическая, чёрно-красная, жёлто-белая, жёлто-чёрная, сине-фиолетовая",
                "Звук нажатий на кнопки с регулировкой громкости; в настройках видно, где установлена программа",
                "Тест видеокарты на весь экран: тяжёлая 3D-сцена, температура, загрузка, частота, мощность и график; тест процессора — живые графики как в AIDA64",
                "Проверка точности FPS — на весь экран, с живой сценой и счётчиком Gula Fast прямо на экране",
                "«Пойдёт игра»: поиск любой игры, не только установленной",
                "Значки заряда у часов: нарисованная мышь или наушники и вертикальная батарейка",
                "Служба-помощник переименована — Windows один раз спросит разрешение" }),
            new KeyValuePair<Version, string[]>(new Version(2, 19), new[] {
                "Новая вкладка «Тест ПК»: нагрузка на процессор и видеокарту (720p или 1080p) с температурами, скорость памяти и диска",
                "Стабильность под нагрузкой: держатся ли частоты, нет ли перегрева; тест сам останавливается при опасной температуре",
                "Итоговая оценка ПК в баллах и советы: что стоит заменить, о чём задуматься, что в порядке (с учётом ноутбука)",
                "Новая вкладка «Пойдёт игра»: потянет ли ПК каждую установленную игру и сколько будет FPS — по данным technical.city",
                "Установщик сразу запрашивает все нужные разрешения — потом программа ничего не спрашивает" }),
            new KeyValuePair<Version, string[]>(new Version(2, 18), new[] {
                "«Оверлей» → «Проверка точности FPS»: Gula Fast сам проверяет свой счётчик",
                "Тестовое окно DirectX 11 выводит кадры с точно заданной частотой (60, 144, 30 FPS и 60 с фризами), а Gula Fast сравнивает с тем, что насчитал",
                "Таблица «на деле → Gula Fast» для FPS, времени кадра и 1% low и итоговое расхождение в процентах; результат сохраняется" }),
            new KeyValuePair<Version, string[]>(new Version(2, 17), new[] {
                "Оверлей: FPS считается точнее — по методу Fraps, цифры обновляются ровно раз в секунду и больше не скачут",
                "FPS — точное среднее за последнюю секунду (без ошибки ±1–2 кадра), время кадра — настоящее, а не пересчитанное из FPS",
                "1% low — по самым медленным кадрам за 10 секунд: точнее показывает фризы",
                "Не считаются «пробные» кадры и второстепенные окна игры; добавлены игры на DirectX 9",
                "Служба-помощник обновится — Windows один раз спросит разрешение" }),
            new KeyValuePair<Version, string[]>(new Version(2, 16), new[] {
                "«Кастомизация»: теперь и заряд беспроводной мышки — отдельный значок у часов (квадратный; наушники — круглый)",
                "Мыши с приёмником на чипе Compx: Redragon, ATK, VXE, VGN, Pulsar, Lamzu, Scyrox, Cougar и другие — без фирменной программы",
                "Logitech (Unifying, Bolt, Lightspeed, гарнитуры G) и Bluetooth LE-устройства",
                "Синий значок — заряжается, серый — мышь уснула (показан последний заряд)" }),
            new KeyValuePair<Version, string[]>(new Version(2, 15), new[] {
                "«Кастомизация»: заряд беспроводных наушников на панели задач — значок с процентом рядом с часами",
                "Цвет значка по заряду: зелёный, жёлтый, красный; при 20% и меньше — напоминание поставить на зарядку",
                "Работает и при закрытом Gula Fast, запускается вместе с Windows, включается и выключается одним переключателем" }),
            new KeyValuePair<Version, string[]>(new Version(2, 14), new[] {
                "Исправлено: на Windows 10 после переноса панели иногда открывалось лишнее окно Проводника",
                "Исправлено: кадры оверлея без интернета не подгружались повторно при новом выборе игры",
                "Подсказка, если цвет панели не виден, потому что её рисует TranslucentTB",
                "Мелкие исправления надёжности во вкладке «Кастомизация»" }),
            new KeyValuePair<Version, string[]>(new Version(2, 13), new[] {
                "Windows 11: панель задач слева, справа или сверху — через бесплатные моды Windhawk, переключается кнопками в «Кастомизации»",
                "Предпросмотр показывает панель на выбранной стороне экрана",
                "Служба-помощник обновится — Windows один раз спросит разрешение" }),
            new KeyValuePair<Version, string[]>(new Version(2, 12), new[] {
                "«Кастомизация»: полностью прозрачная панель задач — через бесплатную программу TranslucentTB (ставится одной кнопкой из Microsoft Store)",
                "Виды панели: полностью прозрачная, размытие, стекло или как в Windows — переключаются сразу",
                "Windows 10: панель задач можно перенести наверх, влево или вправо" }),
            new KeyValuePair<Version, string[]>(new Version(2, 11), new[] {
                "Оверлей: фон предпросмотра — настоящий кадр из выбранной игры (из магазина Steam), а не всегда Call of Duty",
                "Выберите игру в списке слева прямо на вкладке «Оверлей»; кнопка «Другой кадр» листает скриншоты",
                "Кадры скачиваются один раз и потом показываются без интернета" }),
            new KeyValuePair<Version, string[]>(new Version(2, 10), new[] {
                "Новая вкладка «Кастомизация»: внешний вид панели задач Windows",
                "Цвет панели: светлая, тёмная или цветная — чёрная, фиолетовая, синяя и ещё 7 цветов",
                "Прозрачность панели (эффект стекла) и автоскрытие",
                "Всё меняется сразу, без перезагрузки, и возвращается кнопкой «Вернуть как было»" }),
            new KeyValuePair<Version, string[]>(new Version(2, 9), new[] {
                "Gula Fast открывается примерно вдвое быстрее: вкладки собираются уже после показа окна, обложки игр грузятся в фоне",
                "Вкладка «Режимы» больше не запускает nvidia-smi каждые полторы секунды — данные видеокарты берутся напрямую из драйвера",
                "Оверлей в игре обновляет только цифры, а не перерисовывает себя целиком — меньше нагрузки во время игры",
                "Проверка интернета вдвое быстрее: оба сервера проверяются одновременно",
                "Исправлено: если закрыть Gula Fast во время игры, уведомления и режим «Игра» оставались включёнными — теперь всё возвращается",
                "Исправлено: если Gula Fast закрыли принудительно, настройки вернутся при следующем запуске",
                "Исправлено: «Вернуть по умолчанию» больше не замораживает окно; ошибка при смене режима не блокирует кнопки" }),
            new KeyValuePair<Version, string[]>(new Version(2, 8), new[] {
                "Новая вкладка «Анализ ПК»: что нагружает компьютер прямо сейчас — процессор и память по каждой программе",
                "Кнопка «Оптимизировать»: закрывает лишнее в фоне, чистит автозагрузку и мусор, исправляет настройки — сначала показывает список",
                "Системные процессы, антивирус, драйверы, Steam, Discord и Spotify не трогаются никогда",
                "«Вернуть как было» отменяет изменения автозагрузки и настроек" }),
            new KeyValuePair<Version, string[]>(new Version(2, 7), new[] {
                "Служба-помощник больше не запускается вместе с Windows: только когда открыт Gula Fast, и сама закрывается",
                "Помощник стал отдельной маленькой программой GulaFastHelper — без копирования Gula Fast в систему",
                "Удаление без скрытых команд; у программ появились описание и манифест Windows",
                "Всё это — чтобы антивирус не путал Gula Fast с вредоносным ПО" }),
            new KeyValuePair<Version, string[]>(new Version(2, 6), new[] {
                "Папка модов для каждой игры: Gula Fast знает, где игра ищет моды, и сам создаёт папку, если её нет",
                "Можно выбрать свою папку модов (внутри папки игры) и вернуть стандартную одной кнопкой",
                "PAYDAY 2: каждый мод ставится в свою подпапку mods, как нужно игре",
                "Удаление последнего мода больше не удаляет саму папку модов игры" }),
            new KeyValuePair<Version, string[]>(new Version(2, 5), new[] {
                "Исправлено: игры, добавленные вручную (не из Steam), больше не пропадают из списка",
                "Список игр сохраняется надёжно: с резервной копией и защитой от обрыва записи",
                "При удалении Gula Fast можно сохранить список игр и настройки",
                "Обновления Gula Fast больше не просят каждый раз разрешение Windows для службы" }),
            new KeyValuePair<Version, string[]>(new Version(2, 4), new[] {
                "Новая вкладка «Моды»: каталог Nexus Mods для ваших игр с поиском и картинками",
                "Установка модов в один клик, включение/выключение и удаление без следа — оригинальные файлы игры возвращаются",
                "Кнопка «Mod Manager Download» на сайте Nexus открывает Gula Fast и ставит мод сама",
                "Для онлайн-игр с античитом моды заблокированы — чтобы не получить бан" }),
            new KeyValuePair<Version, string[]>(new Version(2, 3), new[] {
                "Оверлей сам появляется в полноэкранной игре — даже если запустить её из Steam или с ярлыка",
                "FPS считается и у игр, где кадры рисует отдельный процесс",
                "Оверлей сам восстанавливает связь со службой — без прочерков вместо FPS",
                "Установщик понимает обновления и показывает, что нового" }),
            new KeyValuePair<Version, string[]>(new Version(2, 2), new[] {
                "Оверлей в игре: FPS, 1% low, температуры, загрузка — каждый пункт отдельно",
                "Разрешение на управление железом спрашивается один раз" }),
            new KeyValuePair<Version, string[]>(new Version(2, 1), new[] {
                "Режимы Эко · Баланс · Игра · Свой с тонкой настройкой",
                "Установщик и удаление через «Приложения»" }),
        };

        /// Библиотека датчиков процессора и установщик драйвера PawnIO — рядом с помощником (помощник сам перенесёт их в Program Files).
        static readonly string[] SensorFiles = { "LibreHardwareMonitorLib.dll", "HidSharp.dll", "DiskInfoToolkit.dll", "RAMSPDToolkit-NDD.dll", "System.Memory.dll", "System.Buffers.dll", "System.Numerics.Vectors.dll", "System.Runtime.CompilerServices.Unsafe.dll", "PawnIO_setup.exe" };
        static void WriteSensorFiles()
        {
            foreach (var f in SensorFiles)
            {
                try { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(f)) { if (s == null) continue; using (var m = new MemoryStream()) { s.CopyTo(m); File.WriteAllBytes(Path.Combine(Dir, f), m.ToArray()); } } }
                catch { /* температура процессора на не-MSI останется недоступной */ }
            }
        }

        public static void Install(bool desktop, bool updateService, Action<string> step)
        {
            step("Закрываю Gula Fast, если он открыт…");
            foreach (var p in Process.GetProcessesByName("GulaFast").Concat(Process.GetProcessesByName("GameBoost")))
            {
                try { p.CloseMainWindow(); if (!p.WaitForExit(3000)) p.Kill(); } catch { }
            }

            step("Копирую файлы…");
            Directory.CreateDirectory(Dir);
            Exception last = null;
            for (int i = 0; i < 40; i++)
            {
                try { File.WriteAllBytes(Exe, Payload); File.WriteAllBytes(HelperExe, HelperPayload); WriteSensorFiles(); last = null; break; }
                catch (Exception ex) { last = ex; Thread.Sleep(250); }
            }
            if (last != null) throw new Exception("Не удалось записать файл: " + last.Message);

            step("Обновляю ярлыки…");
            Shortcut(MenuLnk);
            if (desktop) Shortcut(DeskLnk);
            else if (File.Exists(DeskLnk)) { try { File.Delete(DeskLnk); } catch { } }

            step("Переношу настройки со старой версии (GameBoost)…");
            GameBoost.Legacy.CopyData();
            GameBoost.Legacy.Cleanup(Exe);

            step("Регистрирую в «Приложениях»…");
            using (var k = Registry.CurrentUser.CreateSubKey(Key))
            {
                k.SetValue("DisplayName", "Gula Fast");
                k.SetValue("DisplayVersion", Short(NewVersion));
                k.SetValue("Publisher", "Gula Fast");
                k.SetValue("DisplayIcon", Exe + ",0");
                k.SetValue("InstallLocation", Dir);
                k.SetValue("UninstallString", "\"" + Exe + "\" --uninstall");
                k.SetValue("QuietUninstallString", "\"" + Exe + "\" --uninstall --silent");
                k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                k.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024), RegistryValueKind.DWord);
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }

            // все разрешения — сразу при установке: служба-помощник (FPS, датчики, вентиляторы, режимы) ставится или обновляется сейчас,
            // одним подтверждением Windows, чтобы программа потом ничего не спрашивала. Тихая установка (--silent) этот шаг пропускает.
            if (updateService && (!ServiceInstalled || ServiceOutdated))
            {
                step(ServiceInstalled ? "Обновляю службу-помощника — подтвердите запрос Windows…" : "Устанавливаю службу-помощника — подтвердите запрос Windows (один раз)…");
                try
                {
                    var p = Process.Start(new ProcessStartInfo(HelperExe, "--install " + WindowsIdentity.GetCurrent().User.Value) { Verb = "runas", UseShellExecute = true });
                    p.WaitForExit(60000);
                }
                catch (System.ComponentModel.Win32Exception) { /* отказались — программа спросит позже сама */ }
            }
            step("Готово");
        }

        static void Shortcut(string path)
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            dynamic sh = Activator.CreateInstance(t);
            dynamic l = sh.CreateShortcut(path);
            l.TargetPath = Exe; l.WorkingDirectory = Dir; l.IconLocation = Exe + ",0";
            l.Description = "Gula Fast — запуск игр с оптимизацией";
            l.Save();
        }
    }

    class SetupWindow
    {
        const string Xaml = @"
<Window " + GameBoost.Theme.NS + @" xmlns:shell='clr-namespace:System.Windows.Shell;assembly=PresentationFramework'
  Title='Установка Gula Fast' Width='560' Height='640' WindowStartupLocation='CenterScreen' ResizeMode='NoResize' WindowStyle='None'
  Background='{StaticResource Bg}' Foreground='{StaticResource Text}' FontFamily='{StaticResource UI}' FontSize='13' UseLayoutRounding='True'>
  <shell:WindowChrome.WindowChrome><shell:WindowChrome CaptionHeight='40' ResizeBorderThickness='0' GlassFrameThickness='0'/></shell:WindowChrome.WindowChrome>
  <Border BorderBrush='{StaticResource Stroke2}' BorderThickness='1'>
    <Grid>
      <Border Height='230' VerticalAlignment='Top'>
        <Border.Background>
          <RadialGradientBrush Center='0.85,0' GradientOrigin='0.85,0' RadiusX='0.9' RadiusY='1.1'>
            <GradientStop Color='#333DDC84' Offset='0'/><GradientStop Color='#000D0F14' Offset='1'/>
          </RadialGradientBrush>
        </Border.Background>
      </Border>
      <Button x:Name='Close' Style='{StaticResource ChromeBtn}' Tag='close' Content='&#xE8BB;' HorizontalAlignment='Right' VerticalAlignment='Top' shell:WindowChrome.IsHitTestVisibleInChrome='True'/>

      <DockPanel Margin='40,46,40,26' LastChildFill='True'>
        <!-- шапка -->
        <StackPanel DockPanel.Dock='Top' Orientation='Horizontal'>
          <Grid Width='64' Height='64'>
          <Border x:Name='LogoTile' CornerRadius='18' Background='{StaticResource AccentGrad}'>
            <Border.Effect><DropShadowEffect Color='#3DDC84' BlurRadius='30' ShadowDepth='0' Opacity='0.5'/></Border.Effect>
            <TextBlock Text='&#xE945;' FontFamily='{StaticResource Icons}' FontSize='30' Foreground='{StaticResource OnAccent}' HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <Image x:Name='LogoPic' Stretch='Uniform'/>
          </Grid>
          <StackPanel Margin='18,0,0,0' VerticalAlignment='Center'>
            <StackPanel Orientation='Horizontal'>
              <TextBlock Text='GULA' FontFamily='{StaticResource Display}' FontWeight='Bold' FontSize='28'/>
              <TextBlock Text='FAST' FontFamily='{StaticResource Display}' FontWeight='Bold' FontSize='28' Foreground='{StaticResource Accent}'/>
            </StackPanel>
            <StackPanel Orientation='Horizontal' Margin='0,2,0,0'>
              <TextBlock x:Name='Ver' Foreground='{StaticResource Muted}' VerticalAlignment='Center'/>
              <Border x:Name='Badge' CornerRadius='6' Padding='8,2' Margin='10,0,0,0' Visibility='Collapsed' VerticalAlignment='Center'>
                <TextBlock x:Name='BadgeText' FontSize='11' FontWeight='Bold'/>
              </Border>
            </StackPanel>
          </StackPanel>
        </StackPanel>

        <DockPanel DockPanel.Dock='Top' Margin='0,24,0,10'>
          <TextBlock x:Name='ScrollHint' DockPanel.Dock='Right' Foreground='{StaticResource Muted}' FontSize='11.5' Visibility='Collapsed' VerticalAlignment='Bottom'
                     Text='прокрутите колёсиком ↓'/>
          <TextBlock x:Name='ListTitle' Style='{StaticResource Section}' VerticalAlignment='Bottom'/>
        </DockPanel>

        <!-- низ: всегда виден -->
        <StackPanel DockPanel.Dock='Bottom'>
        <Border Style='{StaticResource Panel}' Margin='0,14,0,0' Padding='16,12'>
          <StackPanel>
            <DockPanel x:Name='OptDesk' Cursor='Hand' Background='Transparent'>
              <CheckBox x:Name='SwDesk' DockPanel.Dock='Right' Style='{StaticResource Switch}' IsChecked='True' IsHitTestVisible='False'/>
              <TextBlock Text='Ярлык на рабочем столе' VerticalAlignment='Center'/>
            </DockPanel>
            <DockPanel x:Name='OptRun' Cursor='Hand' Background='Transparent' Margin='0,12,0,0'>
              <CheckBox x:Name='SwRun' DockPanel.Dock='Right' Style='{StaticResource Switch}' IsChecked='True' IsHitTestVisible='False'/>
              <TextBlock x:Name='RunText' Text='Запустить Gula Fast после установки' VerticalAlignment='Center'/>
            </DockPanel>
          </StackPanel>
        </Border>

        <Button x:Name='Go' Style='{StaticResource PlayBtn}' Height='58' Margin='0,18,0,0'/>
        <TextBlock x:Name='Status' Foreground='{StaticResource Muted}' HorizontalAlignment='Center' Margin='0,12,0,0' TextWrapping='Wrap' TextAlignment='Center'/>
        </StackPanel>

        <!-- середина: список «Что нового» прокручивается колёсиком -->
        <Grid>
          <ScrollViewer x:Name='ListScroll' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' FocusVisualStyle='{x:Null}' Padding='0,0,6,0'>
            <StackPanel x:Name='Features'/>
          </ScrollViewer>
          <Border x:Name='Fade' Height='36' VerticalAlignment='Bottom' IsHitTestVisible='False' Visibility='Collapsed'>
            <Border.Background>
              <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'><GradientStop Color='#000D0F14' Offset='0'/><GradientStop Color='#FF0D0F14' Offset='1'/></LinearGradientBrush>
            </Border.Background>
          </Border>
        </Grid>
      </DockPanel>
    </Grid>
  </Border>
</Window>";

        public Window W;
        public static Version PreviewFrom;   // только для проверки внешнего вида (--preview)
        Button Go; TextBlock Status; CheckBox SwDesk, SwRun;
        bool done;
        enum Mode { Fresh, Upgrade, Same, Downgrade }
        Mode mode;
        static ResourceDictionary R { get { return Application.Current.Resources; } }

        public SetupWindow()
        {
            W = (Window)XamlReader.Parse(GameBoost.Theme.Fix(Xaml));
            Go = (Button)W.FindName("Go"); Status = (TextBlock)W.FindName("Status");
            SwDesk = (CheckBox)W.FindName("SwDesk"); SwRun = (CheckBox)W.FindName("SwRun");
            ((Button)W.FindName("Close")).Click += (s, e) => W.Close();
            ((FrameworkElement)W.FindName("OptDesk")).MouseLeftButtonUp += (s, e) => SwDesk.IsChecked = SwDesk.IsChecked != true;
            ((FrameworkElement)W.FindName("OptRun")).MouseLeftButtonUp += (s, e) => SwRun.IsChecked = SwRun.IsChecked != true;

            var nv = Installer.NewVersion; var iv = PreviewFrom ?? Installer.InstalledVersion;
            string N = Installer.Short(nv), I = Installer.Short(iv);
            mode = iv == null ? Mode.Fresh : iv < nv ? Mode.Upgrade : iv == nv ? Mode.Same : Mode.Downgrade;

            // иконка программы (если при сборке был icon.png — встроена ресурсом logo.png)
            try
            {
                var ls = typeof(SetupWindow).Assembly.GetManifestResourceStream("logo.png");
                if (ls != null)
                {
                    var bi = new System.Windows.Media.Imaging.BitmapImage(); bi.BeginInit(); bi.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; bi.StreamSource = ls; bi.EndInit();
                    ((Image)W.FindName("LogoPic")).Source = bi; ((Border)W.FindName("LogoTile")).Visibility = Visibility.Collapsed;
                }
            }
            catch { }
            var ver = (TextBlock)W.FindName("Ver"); var badge = (Border)W.FindName("Badge"); var badgeText = (TextBlock)W.FindName("BadgeText");
            var listTitle = (TextBlock)W.FindName("ListTitle"); var f = (StackPanel)W.FindName("Features");
            Action<string, string> Badge = (text, color) =>
            {
                badge.Visibility = Visibility.Visible; badgeText.Text = text;
                var c = ((SolidColorBrush)R[color]).Color;
                badge.Background = new SolidColorBrush(Color.FromArgb(0x26, c.R, c.G, c.B)); badgeText.Foreground = (Brush)R[color];
            };

            if (mode != Mode.Fresh) SwDesk.IsChecked = Installer.DesktopShortcutExists;   // уважаем прежний выбор
            ((TextBlock)W.FindName("RunText")).Text = mode == Mode.Fresh ? "Запустить Gula Fast после установки" : "Открыть Gula Fast после обновления";

            switch (mode)
            {
                case Mode.Fresh:
                    ver.Text = "Версия " + N;
                    listTitle.Text = "ЧТО УМЕЕТ";
                    Feature(f, "", "Запуск игр в один клик", "Находит игры Steam сам, обложки, ярлыки на рабочий стол");
                    Feature(f, "", "Режимы Эко · Баланс · Игра", "Процессор, видеокарта NVIDIA, экран — с тонкой настройкой");
                    Feature(f, "", "Оверлей в игре", "FPS, 1% low, загрузка и температуры — каждый показатель отдельно");
                    Feature(f, "", "Моды с Nexus Mods", "Каталог, установка в один клик, выключение и удаление без следа");
                    Feature(f, "", "Всё возвращается само", "После игры настройки компьютера становятся как были");
                    Feature(f, "", "Тест ПК и «Пойдёт игра»", "Оценка компьютера, советы по замене деталей и прогноз FPS в ваших играх");
                    SetGo("УСТАНОВИТЬ", "для этого пользователя Windows", "");
                    Status.Text = "Папка: " + Installer.Dir + "\nWindows один раз спросит разрешение для службы-помощника (FPS, датчики, вентиляторы) — больше программа ничего спрашивать не будет.";
                    break;
                case Mode.Upgrade:
                    ver.Text = "Установлена " + I;
                    Badge("ОБНОВЛЕНИЕ " + I + " → " + N, "Accent");
                    listTitle.Text = "ЧТО НОВОГО";
                    foreach (var kv in Installer.Changelog.Where(c => c.Key > Norm(iv) && c.Key <= Norm(nv)))
                    {
                        VersionHeader(f, Installer.Short(kv.Key), kv.Key == Norm(nv));
                        foreach (var item in kv.Value) Item(f, item);
                    }
                    if (f.Children.Count == 0) { VersionHeader(f, N, true); Item(f, "Исправления и улучшения"); }
                    SetGo("ОБНОВИТЬ", I + " → " + N + "  ·  игры и настройки сохранятся", "");
                    Status.Text = Installer.ServiceOutdated || !Installer.ServiceInstalled ? "Служба-помощник тоже обновится — Windows один раз спросит подтверждение, и больше программа ничего спрашивать не будет." : "Ваши игры, режимы и настройки останутся на месте.";
                    break;
                case Mode.Same:
                    ver.Text = "Версия " + N;
                    Badge("УЖЕ УСТАНОВЛЕНА", "Accent");
                    listTitle.Text = "ЭТА ВЕРСИЯ";
                    VersionHeader(f, N, true);
                    foreach (var item in Installer.Changelog.Where(c => c.Key == Norm(nv)).SelectMany(c => c.Value)) Item(f, item);
                    SetGo("ПЕРЕУСТАНОВИТЬ", "если что-то работает не так  ·  настройки сохранятся", "");
                    Status.Text = "У вас уже последняя версия — переустанавливать не обязательно.";
                    break;
                case Mode.Downgrade:
                    ver.Text = "В установщике " + N;
                    Badge("УСТАНОВЛЕНА НОВЕЕ: " + I, "Warn");
                    listTitle.Text = "ВНИМАНИЕ";
                    Feature(f, "", "У вас стоит более новая версия " + I, "Этот установщик заменит её более старой " + N + ". Обычно это не нужно.");
                    SetGo("УСТАНОВИТЬ " + N, "вместо " + I + "  ·  настройки сохранятся", "");
                    Status.Text = "Лучше закрыть это окно и пользоваться версией " + I + ".";
                    Status.Foreground = (Brush)R["Warn"];
                    break;
            }
            // окно не выше экрана; если список длиннее — подсказка и затухание внизу
            W.Height = Math.Min(W.Height, SystemParameters.WorkArea.Height - 40);
            var scroll = (ScrollViewer)W.FindName("ListScroll"); var hint = (FrameworkElement)W.FindName("ScrollHint"); var fade = (FrameworkElement)W.FindName("Fade");
            scroll.ScrollChanged += (s, e) =>
            {
                bool more = scroll.ScrollableHeight > 1;
                hint.Visibility = more && scroll.VerticalOffset < 1 ? Visibility.Visible : Visibility.Collapsed;
                fade.Visibility = more && scroll.VerticalOffset < scroll.ScrollableHeight - 1 ? Visibility.Visible : Visibility.Collapsed;
            };
            Go.Click += (s, e) => { if (done) Finish(); else Install(); };
            W.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed && e.GetPosition(W).Y < 40) try { W.DragMove(); } catch { } };
        }

        /// 2.3.0.0 → 2.3 (для сравнения со списком изменений)
        static Version Norm(Version v) { return v == null ? new Version(0, 0) : new Version(v.Major, v.Minor); }

        static void Feature(StackPanel host, string glyph, string title, string desc)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var ic = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(9), Background = (Brush)R["AccentSoft"], HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            ic.Child = new TextBlock { Text = glyph, FontFamily = (FontFamily)R["Icons"], FontSize = 14, Foreground = (Brush)R["Accent"], HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(new TextBlock { Text = desc, Foreground = (Brush)R["Muted"], FontSize = 12, TextWrapping = TextWrapping.Wrap });
            Grid.SetColumn(sp, 1);
            g.Children.Add(ic); g.Children.Add(sp);
            host.Children.Add(g);
        }

        /// «ВЕРСИЯ 2.8» — заголовок группы в списке изменений
        static void VersionHeader(StackPanel host, string ver, bool latest)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, host.Children.Count == 0 ? 0 : 10, 0, 8) };
            sp.Children.Add(new TextBlock { Text = "ВЕРСИЯ " + ver, FontWeight = FontWeights.Bold, FontSize = 12.5, Foreground = (Brush)R["Accent"], VerticalAlignment = VerticalAlignment.Center });
            if (latest)
            {
                var c = ((SolidColorBrush)R["Accent"]).Color;
                var b = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 1, 7, 2), Margin = new Thickness(10, 0, 0, 0), Background = new SolidColorBrush(Color.FromArgb(0x26, c.R, c.G, c.B)), VerticalAlignment = VerticalAlignment.Center };
                b.Child = new TextBlock { Text = "новая", FontSize = 11, Foreground = (Brush)R["Accent"] };
                sp.Children.Add(b);
            }
            host.Children.Add(sp);
        }

        /// пункт списка изменений: галочка + текст
        static void Item(StackPanel host, string text)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(new TextBlock { Text = "", FontFamily = (FontFamily)R["Icons"], FontSize = 12, Foreground = (Brush)R["Accent"], Margin = new Thickness(2, 3, 0, 0) });
            var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
            Grid.SetColumn(t, 1); g.Children.Add(t);
            host.Children.Add(g);
        }

        void SetGo(string title, string sub, string glyph)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = glyph, FontFamily = (FontFamily)R["Icons"], FontSize = 20, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) });
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(new TextBlock { Text = title, FontFamily = (FontFamily)R["Display"], FontSize = 18, FontWeight = FontWeights.Black });
            t.Children.Add(new TextBlock { Text = sub, FontSize = 11.5, Opacity = 0.75 });
            sp.Children.Add(t);
            Go.Content = sp;
        }

        void Install()
        {
            Go.IsEnabled = false;
            bool desk = SwDesk.IsChecked == true;
            new Thread(() =>
            {
                string error = null;
                try { Installer.Install(desk, true, s => W.Dispatcher.BeginInvoke(new Action(() => { Status.Text = s; Status.Foreground = (Brush)R["Muted"]; }))); }
                catch (Exception ex) { error = ex.Message; }
                W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    Go.IsEnabled = true;
                    if (error != null) { Status.Text = "Ошибка: " + error; Status.Foreground = (Brush)R["Danger"]; return; }
                    done = true;
                    bool upd = mode != Mode.Fresh;
                    SetGo(SwRun.IsChecked == true ? "ОТКРЫТЬ GAMEBOOST" : "ГОТОВО", upd ? "обновлено до " + Installer.Short(Installer.NewVersion) : "установка завершена", "");
                    Status.Text = upd ? "Gula Fast обновлён. Игры и настройки на месте." : "Gula Fast установлен. Удалить можно в «Параметры → Приложения».";
                    Status.Foreground = (Brush)R["Accent"];
                    Go.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.4, 1, TimeSpan.FromMilliseconds(300)));
                }));
            }) { IsBackground = true }.Start();
        }

        void Finish()
        {
            if (SwRun.IsChecked == true) { try { Process.Start(new ProcessStartInfo(Installer.Exe) { WorkingDirectory = Installer.Dir }); } catch { } }
            W.Close();
        }
    }

    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Contains("--silent"))   // тихая установка/обновление (служба обновится позже, при первом запуске программы)
            {
                bool desk = args.Contains("--no-desktop") ? false : (Installer.InstalledVersion == null || Installer.DesktopShortcutExists);
                try { Installer.Install(desk, false, s => { }); return 0; } catch { return 1; }
            }
            if (args.Contains("--info"))      // для проверки: что видит установщик
            {
                var iv = Installer.InstalledVersion;
                File.WriteAllText(Path.Combine(Path.GetTempPath(), "gameboost-setup-info.txt"),
                    "new=" + Installer.NewVersion + "\ninstalled=" + (iv == null ? "нет" : iv.ToString()) + "\ndesktop=" + Installer.DesktopShortcutExists +
                    "\nservice=" + Installer.ServiceInstalled + "\nserviceOutdated=" + Installer.ServiceOutdated);
                return 0;
            }
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            app.Resources = (ResourceDictionary)XamlReader.Parse(GameBoost.Theme.Styles);
            int pi = Array.IndexOf(args, "--preview");   // --preview 2.3 out.png [scroll] — снимок окна, ничего не устанавливает
            if (pi >= 0 && args.Length > pi + 2)
            {
                SetupWindow.PreviewFrom = Version.Parse(args[pi + 1]);
                var pw = new SetupWindow(); string png = args[pi + 2]; bool down = args.Length > pi + 3;
                pw.W.ContentRendered += (s, e) => pw.W.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (down) ((ScrollViewer)pw.W.FindName("ListScroll")).ScrollToEnd();
                    pw.W.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        var root = (FrameworkElement)pw.W.Content;
                        var bmp = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                        var dv = new DrawingVisual();
                        using (var dc = dv.RenderOpen()) dc.DrawRectangle(pw.W.Background, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
                        bmp.Render(dv); bmp.Render(root);
                        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
                        using (var fs = File.Create(png)) enc.Save(fs);
                        pw.W.Close();
                    }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                return app.Run(pw.W);
            }
            var w = new SetupWindow();
            return app.Run(w.W);
        }
    }
}
