<div align="center">

<img src="docs/social-preview.png" alt="Gula Fast — бесплатный бустер для игр на Windows 10 и 11" width="820">

# Gula Fast

**Бесплатный бустер для игр на Windows 10 и 11:** запуск игр с оптимизацией ПК, точный FPS-оверлей, режимы питания и вентиляторов, моды, заряд мышки и наушников на панели задач.

[![Скачать](https://img.shields.io/github/v/release/disolovev169-lgtm/GulaFast?label=%D0%A1%D0%BA%D0%B0%D1%87%D0%B0%D1%82%D1%8C&color=3ddc84&style=for-the-badge)](../../releases/latest)
[![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?style=for-the-badge&logo=windows)](../../releases/latest)
[![Лицензия MIT](https://img.shields.io/badge/license-MIT-lightgrey?style=for-the-badge)](LICENSE)

**[⬇ Скачать GulaFast-Setup.exe](../../releases/latest)** · [Как установить](README-для-друзей.txt) · [💡 Предложить идею или сообщить об ошибке](../../issues/new/choose) · [English](#english)

</div>

## Скриншоты

<p align="center"><img src="docs/demo.gif" alt="Gula Fast — обзор программы" width="820"></p>

| Игры — запуск с оптимизацией | Режимы — процессор, видеокарта, вентиляторы |
|---|---|
| ![Главное окно](docs/screenshots/main.png) | ![Режимы](docs/screenshots/modes.png) |
| **Оверлей FPS поверх игры** | **Проверка точности FPS** |
| ![Оверлей](docs/screenshots/overlay.png) | ![Проверка точности FPS](docs/screenshots/fps-accuracy.png) |
| **Анализ ПК** | **Кастомизация панели задач и заряд мышки/наушников** |
| ![Анализ ПК](docs/screenshots/analyze.png) | ![Кастомизация](docs/screenshots/customize.png) |
| **Тест ПК: оценка и что заменить** | **Пойдёт ли игра** |
| ![Тест ПК](docs/screenshots/pc-test.png) | ![Пойдёт ли игра](docs/screenshots/can-run.png) |
| **Настройки: 5 тем и звуки** | |
| ![Настройки](docs/screenshots/settings.png) | |

> Раньше программа называлась GameBoost. При обновлении игры и настройки переносятся сами.

## Что умеет

- **Игры.** Находит игры Steam, можно добавить свою (`.exe`). Перед запуском закрывает лишние фоновые программы, а после выхода из игры всё возвращает. Можно сделать ярлык на рабочий стол, который запускает игру сразу с оптимизацией.
- **Режимы «Эко», «Баланс» и «Игра».** Настраивают схему питания, мощность процессора, частоты видеокарты, вентиляторы, частоту и яркость экрана.
- **Тонкая настройка на время игры.** Игра на быстрых ядрах (у гибридных Intel — только P-ядра), экономный фон (остальные программы переводятся в энергосберегающий режим Windows 11 и меньше отбирают процессор), таймер Windows 0,5 мс, очистка оперативной памяти. После игры всё возвращается. Программы из списка «Не трогать никогда» (Discord, OBS…) не затрагиваются.
- **Автоопределение игр.** Запустили игру из Steam, лаунчера или ярлыка — оптимизация включается сама (включается в настройках).
- **Оверлей.** Показывает поверх игры FPS, 1% low, время кадра, загрузку и температуру процессора и видеокарты. В игру ничего не внедряется, поэтому оверлей безопасен для античитов.
- **Точный FPS, как в Fraps.** Счёт идёт по моментам вывода кадров, цифры обновляются раз в секунду. Точность можно проверить кнопкой во вкладке «Оверлей»: на ПК автора расхождение не больше 0,2%.
- **Моды.** Ставит моды с Nexus Mods по кнопке «Mod Manager Download». Моды можно включать и выключать, есть резервные копии.
- **Анализ ПК.** Показывает тяжёлые процессы и автозагрузку, проверяет систему. Все изменения возвращаются кнопкой «Вернуть как было».
- **Тест ПК.** Нагружает процессор (с живыми графиками) и видеокарту на весь экран (3D-сцена, качество 720p или 1080p) и следит за температурой, проверяет скорость памяти и диска и стабильность под нагрузкой: держатся ли частоты, нет ли перегрева. При опасной температуре тест останавливается сам. В итоге — оценка в баллах и советы: что стоит заменить, о чём задуматься, что в порядке.
- **Пойдёт ли игра.** Для каждой установленной игры показывает, потянет ли её компьютер и сколько примерно будет FPS на разных настройках. Данные — с [technical.city](https://technical.city/ru/can-i-run-it); если игры там нет, берутся требования из Steam (оценка приблизительная).
- **Настройки.** Шестерёнка рядом с названием: 5 тем оформления (классическая, чёрно-красная, жёлто-белая, жёлто-чёрная, сине-фиолетовая), мягкие звуки нажатий с выбором и громкостью, путь установки.
- **Тест клавиатуры, мыши и наушников.** Отдельный блок во вкладке «Тест ПК»: схема клавиш, кнопки и колесо мыши, каналы и частоты наушников.
- **Плитки Steam.** Меняет обложки, широкие плитки, фоны и логотипы игр в библиотеке Steam: своей картинкой или одним из подобранных вариантов (официальные картинки и кадры из игры, афиша, название в рамке). Оригинал не трогается, есть кнопка «Вернуть как было».
- **Кастомизация.** Меняет панель задач: расположение, цвет, прозрачность. **Заряд беспроводной мышки и наушников** выводится значком у часов.

### Заряд мышки и наушников

| Устройства | Откуда берётся заряд |
|---|---|
| Bluetooth-наушники и мыши | из Windows, как в «Параметрах» → «Bluetooth и устройства» |
| Bluetooth LE | стандартный сервис батареи (GATT 0x180F) |
| Мыши с приёмником на чипе Compx: Redragon, ATK, VXE, VGN, Pulsar, Lamzu, Scyrox, Cougar и др. | запрос `08 04` к служебной коллекции приёмника |
| Logitech: Unifying, Bolt, Lightspeed, гарнитуры G | HID++ 2.0, функции 0x1004 / 0x1000 / 0x1001 / 0x1F20 |

Протоколы Compx и Logitech описаны по открытым проектам [HeyOkay/HaloBattery](https://github.com/HeyOkay/HaloBattery) и [iGeTT/wireless-battery](https://github.com/iGeTT/wireless-battery).

## Безопасно ли это?

- **Весь исходный код открыт** и лежит в этом репозитории. Его можно прочитать и собрать самому (см. «Сборка»).
- Без рекламы и без сбора данных. В интернет программа ходит только за обложками и скриншотами игр (Steam), за модами (Nexus, если вы сами подключили), во вкладке «Пойдёт игра» — на technical.city (отправляются только модели процессора и видеокарты и объём памяти) и для проверки связи.
- Цифровой подписи у программы нет: она стоит сотни долларов в год. Поэтому Windows может показать предупреждение SmartScreen («Подробнее» → «Выполнить в любом случае»), а «Интеллектуальное управление приложениями» может программу заблокировать. Что с этим делать, по шагам написано в [инструкции по установке](README-для-друзей.txt).
- Можно убедиться, что вы скачали тот самый файл. SHA-256 установщика **v3.2**:
  `b3387a47c943814028b59dce384c78cac2b83834866467048fef1d7d01b37169`
  Проверить свой файл: в PowerShell выполните `Get-FileHash GulaFast-Setup.exe`. Тот же хэш можно вставить в поиск на [VirusTotal](https://www.virustotal.com/gui/search/e6b1b049ab041d9ae2c8a9c7e53b664975d04bde54e68fb688044296c30a510f).
- Температура процессора на ПК без контроллера MSI читается библиотекой [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) (MPL-2.0) через подписанный драйвер [PawnIO](https://pawnio.eu) (ставится при установке службы-помощника; удаляется через «Приложения» → PawnIO).
- Права администратора нужны только службе-помощнику, которая управляет железом: вентиляторами, частотами и счётчиком FPS. Windows спрашивает разрешение один раз.

## Сборка

Библиотеки датчиков лежат в `third_party`. Установщик драйвера `PawnIO_setup.exe` в репозиторий не входит (`*.exe` игнорируется): скачайте его с [официальной страницы релизов](https://github.com/namazso/PawnIO.Setup/releases) и положите в `third_party`, иначе температура процессора на не-MSI не заработает.


Visual Studio не нужна. Собирает компилятор C#, который уже есть в Windows (.NET Framework 4):

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Скрипт собирает `GulaFast.exe`, службу-помощник `GulaFastHelper.exe`, а в папку `dist\` кладёт установщик и архив для отправки.

## Как устроено

- `src/`: программа на C# (WPF).
  - `MainWindow.cs`: окно.
  - `*Page.cs`: вкладки.
  - `Core.cs`: игры и оптимизация.
  - `Agent.cs` и `Helper.cs`: служба-помощник с правами администратора для управления железом.
  - `Etw.cs`: счётчик FPS (события Present через ETW).
  - `FpsBench.cs`: проверка точности FPS.
  - `Battery.cs`, `Hid.cs`, `Headset.cs`: заряд мышки и наушников.
  - `Render.cs`: общее окно и 3D-сцены полноэкранных тестов; `SettingsPage.cs`, `Sounds.cs`: настройки и звуки.
  - `PcTest.cs`, `PcTestPage.cs`: «Тест ПК» (каждый тест — отдельный процесс `--pctest`), `Hardware.cs`: определение железа.
  - `CanRun.cs`, `CanRunPage.cs`: «Пойдёт ли игра».
- `setup/Setup.cs`: установщик. Внутри него лежат `GulaFast.exe` и `GulaFastHelper.exe`.
- Настройки пользователя хранятся в `%APPDATA%\GulaFast`.

---

## English

**Gula Fast** is a free, open-source game booster for **Windows 10 and 11**. The interface is in Russian.

- **Launch games with PC optimization.** Before a game starts it closes background apps, switches the power plan and sets CPU/GPU limits and fan curves. Everything is restored when you quit. Steam games are detected automatically.
- **Per-game tuning**: pin the game to the fast cores on hybrid Intel CPUs, EcoQoS for background apps, 0.5 ms timer, RAM trim — all reverted after the game. A "never touch" list (Discord, OBS…) is respected. Optional **auto-detect**: start a game from Steam or any launcher and Gula Fast optimizes it automatically.
- **Accurate FPS overlay**, measured the way Fraps does it: Present-call timing via ETW, updated once per second. It shows 1% low, frame time, CPU/GPU load and temperatures. Nothing is injected into the game, so it is safe for anti-cheat. A built-in **FPS accuracy test** renders a DirectX 11 window at exact rates and compares the counter with ground truth: error is ≤ 0.2% on the author's PC.
- **Performance modes** (Eco / Balance / Game / Custom): CPU max/min state, turbo, core parking, GPU clock limits, MSI fan control, refresh rate and brightness.
- **Mods**: one-click Nexus Mods installs (“Mod Manager Download”) with enable/disable and backups.
- **PC analysis**: heavy processes, startup apps and system checks, with a one-click undo.
- **PC test**: CPU and GPU stress (720p/1080p) with temperatures, RAM and disk speed, stability under load (throttling/overheat, auto-stop at a safe limit), a score and upgrade advice (laptop-aware).
- **Can I run it**: for every installed game — whether this PC runs it and the expected FPS per preset, using data from technical.city (Steam requirements as an approximate fallback).
- **Taskbar customization**, plus **wireless mouse and headset battery** icons in the tray. Supported: Bluetooth, BLE GATT battery service, Compx-chipset mice (Redragon, ATK, VXE, VGN, Pulsar, Lamzu…) and Logitech HID++ 2.0.

**[Download the latest release](../../releases/latest)** · [Report a bug / suggest a feature](../../issues/new/choose)

Build from source with no Visual Studio: `powershell -ExecutionPolicy Bypass -File build.ps1` uses the C# compiler bundled with Windows (.NET Framework 4). Licensed under [MIT](LICENSE).
