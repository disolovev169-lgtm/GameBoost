<div align="center">

<img src="docs/social-preview.png" alt="GameBoost — бесплатный бустер для игр на Windows 10 и 11" width="820">

# GameBoost

**Бесплатный бустер для игр на Windows 10 и 11:** запуск игр с оптимизацией ПК, точный FPS-оверлей, режимы питания и вентиляторов, моды, заряд мышки и наушников на панели задач.

[![Скачать](https://img.shields.io/github/v/release/disolovev169-lgtm/GameBoost?label=%D0%A1%D0%BA%D0%B0%D1%87%D0%B0%D1%82%D1%8C&color=3ddc84&style=for-the-badge)](../../releases/latest)
[![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?style=for-the-badge&logo=windows)](../../releases/latest)
[![Лицензия MIT](https://img.shields.io/badge/license-MIT-lightgrey?style=for-the-badge)](LICENSE)

**[⬇ Скачать GameBoost-Setup.exe](../../releases/latest)** · [Как установить](README-для-друзей.txt) · [💡 Предложить идею или сообщить об ошибке](../../issues/new/choose) · [English](#english)

</div>

## Скриншоты

| Игры — запуск с оптимизацией | Режимы — процессор, видеокарта, вентиляторы |
|---|---|
| ![Главное окно](docs/screenshots/main.png) | ![Режимы](docs/screenshots/modes.png) |
| **Оверлей FPS поверх игры** | **Проверка точности FPS** |
| ![Оверлей](docs/screenshots/overlay.png) | ![Проверка точности FPS](docs/screenshots/fps-accuracy.png) |
| **Анализ ПК** | **Кастомизация панели задач и заряд мышки/наушников** |
| ![Анализ ПК](docs/screenshots/analyze.png) | ![Кастомизация](docs/screenshots/customize.png) |

## Что умеет

- **Игры.** Находит игры Steam, можно добавить свою (`.exe`). Перед запуском закрывает лишние фоновые программы, а после выхода из игры всё возвращает. Можно сделать ярлык на рабочий стол, который запускает игру сразу с оптимизацией.
- **Режимы «Эко», «Баланс» и «Игра».** Настраивают схему питания, мощность процессора, частоты видеокарты, вентиляторы, частоту и яркость экрана.
- **Оверлей.** Показывает поверх игры FPS, 1% low, время кадра, загрузку и температуру процессора и видеокарты. В игру ничего не внедряется, поэтому оверлей безопасен для античитов.
- **Точный FPS, как в Fraps.** Счёт идёт по моментам вывода кадров, цифры обновляются раз в секунду. Точность можно проверить кнопкой во вкладке «Оверлей»: на ПК автора расхождение не больше 0,2%.
- **Моды.** Ставит моды с Nexus Mods по кнопке «Mod Manager Download». Моды можно включать и выключать, есть резервные копии.
- **Анализ ПК.** Показывает тяжёлые процессы и автозагрузку, проверяет систему. Все изменения возвращаются кнопкой «Вернуть как было».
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
- Без рекламы и без сбора данных. В интернет программа ходит только за обложками и скриншотами игр (Steam), за модами (Nexus, если вы сами подключили) и для проверки связи.
- Цифровой подписи у программы нет: она стоит сотни долларов в год. Поэтому Windows может показать предупреждение SmartScreen («Подробнее» → «Выполнить в любом случае»), а «Интеллектуальное управление приложениями» может программу заблокировать. Что с этим делать, по шагам написано в [инструкции по установке](README-для-друзей.txt).
- Можно убедиться, что вы скачали тот самый файл. SHA-256 установщика **v2.18**:
  `201abbd85347f06f25a0c2bb7617041ca500839871782f70d555985223987138`
  Проверить свой файл: в PowerShell выполните `Get-FileHash GameBoost-Setup.exe`. Тот же хэш можно вставить в поиск на [VirusTotal](https://www.virustotal.com/gui/search/201abbd85347f06f25a0c2bb7617041ca500839871782f70d555985223987138).
- Права администратора нужны только службе-помощнику, которая управляет железом: вентиляторами, частотами и счётчиком FPS. Windows спрашивает разрешение один раз.

## Сборка

Visual Studio не нужна. Собирает компилятор C#, который уже есть в Windows (.NET Framework 4):

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Скрипт собирает `GameBoost.exe`, службу-помощник `GameBoostHelper.exe`, а в папку `dist\` кладёт установщик и архив для отправки.

## Как устроено

- `src/`: программа на C# (WPF).
  - `MainWindow.cs`: окно.
  - `*Page.cs`: вкладки.
  - `Core.cs`: игры и оптимизация.
  - `Agent.cs` и `Helper.cs`: служба-помощник с правами администратора для управления железом.
  - `Etw.cs`: счётчик FPS (события Present через ETW).
  - `FpsBench.cs`: проверка точности FPS.
  - `Battery.cs`, `Hid.cs`, `Headset.cs`: заряд мышки и наушников.
- `setup/Setup.cs`: установщик. Внутри него лежат `GameBoost.exe` и `GameBoostHelper.exe`.
- Настройки пользователя хранятся в `%APPDATA%\GameBoost`.

---

## English

**GameBoost** is a free, open-source game booster for **Windows 10 and 11**. The interface is in Russian.

- **Launch games with PC optimization.** Before a game starts it closes background apps, switches the power plan and sets CPU/GPU limits and fan curves. Everything is restored when you quit. Steam games are detected automatically.
- **Accurate FPS overlay**, measured the way Fraps does it: Present-call timing via ETW, updated once per second. It shows 1% low, frame time, CPU/GPU load and temperatures. Nothing is injected into the game, so it is safe for anti-cheat. A built-in **FPS accuracy test** renders a DirectX 11 window at exact rates and compares the counter with ground truth: error is ≤ 0.2% on the author's PC.
- **Performance modes** (Eco / Balance / Game / Custom): CPU max/min state, turbo, core parking, GPU clock limits, MSI fan control, refresh rate and brightness.
- **Mods**: one-click Nexus Mods installs (“Mod Manager Download”) with enable/disable and backups.
- **PC analysis**: heavy processes, startup apps and system checks, with a one-click undo.
- **Taskbar customization**, plus **wireless mouse and headset battery** icons in the tray. Supported: Bluetooth, BLE GATT battery service, Compx-chipset mice (Redragon, ATK, VXE, VGN, Pulsar, Lamzu…) and Logitech HID++ 2.0.

**[Download the latest release](../../releases/latest)** · [Report a bug / suggest a feature](../../issues/new/choose)

Build from source with no Visual Studio: `powershell -ExecutionPolicy Bypass -File build.ps1` uses the C# compiler bundled with Windows (.NET Framework 4). Licensed under [MIT](LICENSE).
