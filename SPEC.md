# SPEC.md — Dark-Light

**Технічна специфікація для агента-розробника.**
Версія 1.0 · 25.07.2026 · Обсяг: MVP + v1.0 (фази 0–6 з PLAN.md)

---

## 0. Як користуватись цим документом

Ти реалізуєш застосунок з нуля згідно з цією специфікацією. Порядок роботи — за розділом **§12 План реалізації**. Кожна фаза має бути компільованою і запускною до переходу до наступної. Не додавай функціонал із розділу **§13 Поза обсягом**.

Мова коду, ідентифікаторів, коментарів і commit-меседжів — **англійська**. Мова UI і README — **українська**.

---

## 1. Огляд

**Dark-Light** — легкий Windows-застосунок у системному треї, який дозволяє перемикати світлу/темну тему Windows одним кліком і автоматично міняти її за розкладом.

| Параметр | Значення |
|---|---|
| Назва продукту | Dark-Light |
| Namespace / assembly | `DarkLight` |
| Цільова ОС | Windows 11 (22H2+); сумісність із Windows 10 21H2+ |
| TFM | `net10.0-windows10.0.19041.0` |
| UI-фреймворк | WPF (`UseWPF=true`) |
| Архітектура | x64 (`RuntimeIdentifier=win-x64`) |
| Права | Тільки користувацькі. **Ніколи не вимагати адмін-прав** (`requestedExecutionLevel level="asInvoker"`) |
| Патерн | MVVM + DI (Microsoft.Extensions.DependencyInjection + Hosting) |

### NuGet-залежності

```
H.NotifyIcon.Wpf                          (трей)
CommunityToolkit.Mvvm                     (ObservableObject, RelayCommand, source generators)
Microsoft.Extensions.Hosting              (DI, IHostedService, конфігурація)
Microsoft.Extensions.Logging.Debug
Serilog.Extensions.Hosting + Serilog.Sinks.File   (логування у файл)
```

Не додавай інших залежностей без потреби. `Microsoft.Win32.Registry` уже входить у Windows TFM.

---

## 2. Функціональні вимоги

### 2.1 Ядро теми

| ID | Вимога |
|---|---|
| **FR-1** | Застосунок читає поточну тему з `HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize`, значення `AppsUseLightTheme` (DWORD). `1` = світла, `0` = темна. Якщо ключа немає — вважати світлою. |
| **FR-2** | Застосування теми записує **обидва** значення: `AppsUseLightTheme` і `SystemUsesLightTheme` (DWORD, `0`/`1`). |
| **FR-3** | Після запису — broadcast `WM_SETTINGCHANGE` (`0x001A`) на `HWND_BROADCAST` (`0xFFFF`) з `lParam = "ImmersiveColorSet"` через `SendMessageTimeout` з прапорцем `SMTO_ABORTIFHUNG` і timeout **100 мс**. |
| **FR-4** | Ніколи не перезапускати `explorer.exe`. |
| **FR-5** | `ToggleAsync()` перемикає на протилежну тему від поточної (читаної з реєстру, не з кешу). |
| **FR-6** | Якщо тему змінено ззовні (Параметри Windows, інша програма) — застосунок має це помітити і оновити іконку/віджет протягом ≤ 2 с. **Гарантію ≤ 2 с забезпечує `SystemEvents.UserPreferenceChanged`** (category `General`); опитування реєстру в таймері (30 с) — лише страховка на випадок, якщо подія не прийшла. Перечитування реєстру виконується **на початку кожного тіку таймера, до перевірки `schedule.enabled`** — тобто працює і з вимкненим розкладом. |
| **FR-7** | Виявлення зовнішньої зміни має ігнорувати власні зміни застосунку: на час виконання `Apply()` виставляється прапорець `_applying`, поки він піднятий — обробник `UserPreferenceChanged` не робить нічого. |

### 2.2 Трей

| ID | Вимога |
|---|---|
| **FR-10** | Іконка в треї присутня весь час, поки застосунок запущений. |
| **FR-11** | Іконка відображає **поточну** тему: сонце (☀) коли активна світла, місяць (🌙) коли темна. |
| **FR-12** | **Лівий клік** по іконці — миттєвий toggle теми. Без затримки на подвійний клік. |
| **FR-13** | Tooltip: `Dark-Light — {світла\|темна} тема` + другий рядок `Розклад: {темна о 20:00 \| вимкнено}`. |
| **FR-14** | **Правий клік** — контекстне меню: <br>`☀ Світла тема` (radio) <br>`🌙 Темна тема` (radio) <br>`———` <br>`⏰ Розклад увімкнено` (checkbox) <br>`🪟 Показувати віджет` (checkbox) <br>`———` <br>`⚙ Налаштування…` <br>`🔄 Перевірити оновлення` <br>`ℹ Про програму` <br>`✖ Вихід` |
| **FR-15** | Іконка трею має два комплекти (для світлого і темного трею); вибір за значенням `SystemUsesLightTheme`. |

### 2.3 Розклад

| ID | Вимога |
|---|---|
| **FR-20** | Розклад має два параметри: `LightStart` (TimeOnly, за замовч. `08:00`) і `DarkStart` (TimeOnly, за замовч. `20:00`). |
| **FR-21** | Розклад підтримує перехід через північ (напр. `DarkStart=22:00`, `LightStart=06:00`). Алгоритм — див. §7.1. |
| **FR-22** | Перевірка виконується таймером кожні **30 секунд**. |
| **FR-23** | **Catch-up при старті:** одразу після запуску виконується **та сама логіка тіку, що описана в §7.2** — включно з перевіркою `manualOverrideUntil`, який відновлюється з `settings.json`. Тобто: якщо користувач вручну поставив світлу о 21:00 і перезапустив ПК — тема лишається світлою до 08:00. Якщо override прострочений або відсутній — застосовується тема за розкладом. |
| **FR-24** | **Manual override:** якщо користувач змінив тему вручну (трей / віджет / гаряча клавіша / ззовні), розклад не змінює тему до наступного **перетину межі** розкладу. Реалізація — див. §7.2. |
| **FR-25** | Пересинхронізація (та сама логіка тіку §7.2, що й catch-up, з урахуванням override) виконується при: <br>• `SystemEvents.PowerModeChanged` → `Resume` <br>• `SystemEvents.TimeChanged` <br>• `SystemEvents.SessionSwitch` → `SessionUnlock` / `SessionLogon` <br>• зміні налаштувань розкладу |
| **FR-26** | Якщо `LightStart == DarkStart` — розклад вважається некоректним, вимикається, у логи пишеться попередження, у UI показується підказка. |

### 2.4 Віджет

| ID | Вимога |
|---|---|
| **FR-30** | Плаваюче безрамкове вікно ~`180×64` DIP, заокруглені кути `12`, тінь, `WindowStyle=None`, `AllowsTransparency=True`, `ResizeMode=NoResize`, `ShowInTaskbar=False`. |
| **FR-31** | Перетягується мишею за будь-яку точку фону (`DragMove()` на `MouseLeftButtonDown`, якщо клік не по перемикачу). |
| **FR-32** | Позиція (`Left`, `Top`) зберігається в налаштуваннях при закритті/переміщенні (debounce 500 мс). |
| **FR-33** | При старті: якщо збережена позиція поза `SystemParameters.VirtualScreen*` — скинути в правий нижній кут з відступом 24 px від краю робочої області. |
| **FR-34** | Вміст: перемикач (toggle) із іконками ☀ / 🌙 + рядок статусу розкладу дрібним шрифтом. Клік по перемикачу = зміна теми. |
| **FR-35** | Видимість керується з меню трею і зберігається в налаштуваннях. Закриття віджета (Alt+F4) = приховування, не вихід із програми. |
| **FR-36** | `Topmost` — опція, за замовчуванням **вимкнена**. |
| **FR-37** | Прозорість — опція `WidgetOpacity` (0.4–1.0, за замовч. `1.0`). |
| **FR-38** | Правий клік по віджету відкриває те саме контекстне меню, що й трей. Подвійний клік по фону — вікно налаштувань. |
| **FR-39** | Віджет сам оформлений у поточній темі Windows (темний фон при темній темі і навпаки), оновлюється разом зі зміною теми. |

### 2.5 Налаштування, автозапуск, система

| ID | Вимога |
|---|---|
| **FR-40** | Налаштування зберігаються в `%APPDATA%\DarkLight\settings.json` (UTF-8, indented). Модель — §6. |
| **FR-41** | Запис — атомарний: писати в `settings.json.tmp`, потім `File.Move(overwrite: true)`. |
| **FR-42** | Пошкоджений/нечитабельний JSON → лог помилки, використати дефолти, перейменувати битий файл у `settings.corrupt.json`. |
| **FR-43** | Автозапуск через `HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run`, значення `DarkLight` = `"<повний шлях до exe>" --minimized`. Шлях брати **тільки з `Environment.ProcessPath`** — `Assembly.Location` порожній у single-file збірці (NFR-8), а `AppContext.BaseDirectory` вказує на каталог розпакування. Увімкнення/вимкнення — з UI. |
| **FR-44** | Запуск **без аргументів** (користувач сам клікнув по .exe) → показати `SettingsWindow`. Запуск із `--minimized` (автозапуск) → жодного вікна, тільки трей + віджет згідно з налаштуванням. |
| **FR-45** | **Single instance:** `Mutex` з іменем `Local\DarkLight.SingleInstance` (**саме `Local\`, не `Global\`** — тема per-user, при fast user switching / RDP кожен сеанс має мати власний екземпляр). Другий екземпляр сигналить першому через `EventWaitHandle` (`Local\DarkLight.ShowWidget`) і завершується з кодом 0. Перший — показує віджет і виводить його на передній план. |
| **FR-46** | Глобальна гаряча клавіша (за замовч. `Ctrl+Alt+D`) через `RegisterHotKey`. **Обов'язково додавати `MOD_NOREPEAT` (0x4000) до `fsModifiers`** — інакше утримання клавіші дає лавину `WM_HOTKEY` і десятки записів у реєстр за секунду. Парсинг рядка `"Ctrl+Alt+D"`: split по `+`, модифікатори → `MOD_*`, остання частина → `Enum.Parse<Key>` → `KeyInterop.VirtualKeyFromKey`. Якщо реєстрація не вдалась (клавіша зайнята) — лог `Warning` + підпис у налаштуваннях, застосунок продовжує працювати. |
| **FR-47** | Логування у `%APPDATA%\DarkLight\logs\darklight-.log` (rolling daily, зберігати 7 файлів, ліміт 1 МБ на файл). Рівень: `Information` у релізі, `Debug` у Debug-збірці. |
| **FR-48** | Вихід через меню — коректно знімає іконку трею, відписується від `SystemEvents`, знімає hotkey, зберігає налаштування. |

### 2.6 Вікно налаштувань

| ID | Вимога |
|---|---|
| **FR-50** | Одне вікно, `400×520`, не в панелі задач, по центру екрана, `ResizeMode=NoResize`. Повторний виклик активує наявне вікно, а не створює нове. |
| **FR-51** | Групи: **Тема** (2 радіо + кнопка «Перемкнути зараз»), **Розклад** (checkbox + два поля часу), **Віджет** (3 контроли), **Система** (автозапуск, гаряча клавіша, кнопка «Відкрити папку логів»). |
| **FR-52** | Зміни застосовуються **миттєво** (без кнопки «OK»). Кнопка внизу — `Закрити`. |
| **FR-53** | Поля часу приймають формат `HH:mm`; некоректне значення підсвічується, налаштування не зберігається. |

### 2.7 Оновлення

| ID | Вимога |
|---|---|
| **FR-60** | Перевірка оновлень — лише за явною дією: пункт меню трею «Перевірити оновлення» або однойменна кнопка у вікні «Про програму». Відкриття вікна оновлення і є запитом; більше мережа ніде не використовується. |
| **FR-61** | Джерело — `GET https://api.github.com/repos/Kepar1337/Dark-Light/releases?per_page=20`. Ігноруються draft, prerelease, релізи без асетів `DarkLight.exe` і `DarkLight.exe.sha256` і теги, що не є версією. Версії порівнюються за `Major.Minor.Build`. |
| **FR-62** | Вікно показує нотатки всіх новіших версій, від новішої до старішої. Нотатки — частина тексту релізу до маркера `<!-- notes-end -->`; без маркера — «Опис змін недоступний.». |
| **FR-63** | «Оновити» завантажує `DarkLight.exe` у `DarkLight.exe.new` з прогресом, звіряє SHA-256 із `DarkLight.exe.sha256`, перейменовує поточний exe на `.old`, `.new` — на його місце, запускає його з `--minimized --updated` і завершує поточну копію. |
| **FR-64** | Копія з `--updated` чекає мьютекс single-instance до 10 с замість сигналу першій копії. На кожному старті видаляються залишки `.old` і `.new`. |
| **FR-65** | Помилки (немає мережі, ліміт GitHub, неочікувана відповідь, хеш не збігся, папка недоступна на запис, збій заміни) показуються українською з кнопкою «Відкрити сторінку релізу» і не змінюють встановлену версію. Закриття вікна скасовує завантаження. |
| **FR-66** | Release workflow бере розділ `## [X.Y.Z]` з `CHANGELOG.md` для тегу `vX.Y.Z` і ставить його в текст релізу перед маркером. Немає розділу — реліз не створюється. |

---

## 3. Нефункціональні вимоги

| ID | Вимога |
|---|---|
| **NFR-1** | Час від кліку до зміни теми ≤ 300 мс. |
| **NFR-2** | RAM у спокої ≤ 40 МБ (private working set). |
| **NFR-3** | CPU між тіками таймера — 0% (жодних busy-loop, жодного polling частіше ніж 30 с). |
| **NFR-4** | Час холодного старту ≤ 1.5 с до появи іконки в треї. |
| **NFR-5** | Мережеві запити — **лише** за явною дією користувача «Перевірити оновлення» (FR-60). Жодних фонових чи автоматичних запитів. |
| **NFR-6** | Жодної телеметрії. |
| **NFR-7** | DPI-awareness `PerMonitorV2` (в `app.manifest`). UI коректний на 100/125/150/200%. |
| **NFR-8** | Публікація: `dotnet publish -c Release -r win-x64 -p:PublishSingleFile=true -p:SelfContained=false` → один `DarkLight.exe`. |
| **NFR-9** | Обробка винятків: <br>• `Application.DispatcherUnhandledException` → лог `Fatal`, `e.Handled = true`, застосунок **продовжує роботу**; <br>• `TaskScheduler.UnobservedTaskException` → лог + `e.SetObserved()`; <br>• `AppDomain.CurrentDomain.UnhandledException` → **тільки** лог + `Log.CloseAndFlush()`. На .NET 5+ цю подію не можна «погасити» — процес усе одно завершиться; вимога «продовжити» до неї не застосовується. |

---

## 4. Структура проєкту

```
Dark-Light/
├── DarkLight.sln
├── README.md
├── SPEC.md
├── CHANGELOG.md                           # джерело приміток до релізу (CI)
├── PLAN.md
├── .gitignore
├── .editorconfig
├── Directory.Build.props                  # LangVersion=latest, Nullable=enable, TreatWarningsAsErrors
│
├── src/
│   └── DarkLight/
│       ├── DarkLight.csproj
│       ├── app.manifest                   # asInvoker, PerMonitorV2, supportedOS Win10/11
│       ├── App.xaml
│       ├── App.xaml.cs                    # host builder, DI, single-instance, global exception handlers
│       │
│       ├── Assets/
│       │   ├── tray-light-sun.ico
│       │   ├── tray-light-moon.ico
│       │   ├── tray-dark-sun.ico
│       │   ├── tray-dark-moon.ico
│       │   └── app.ico
│       │
│       ├── Core/
│       │   ├── ThemeMode.cs               # enum { Light, Dark }
│       │   ├── AppSettings.cs             # POCO, див. §6
│       │   ├── ScheduleSettings.cs
│       │   ├── ReleaseInfo.cs             # реліз GitHub для вікна оновлення
│       │   ├── WidgetSettings.cs
│       │   └── ThemeChangedEventArgs.cs
│       │
│       ├── Interop/
│       │   ├── NativeMethods.cs           # P/Invoke, див. §5
│       │   └── HotKeyManager.cs           # RegisterHotKey/UnregisterHotKey + HwndSource hook
│       │
│       ├── Services/
│       │   ├── IThemeService.cs
│       │   ├── ThemeService.cs            # FR-1..FR-6
│       │   ├── ISettingsService.cs
│       │   ├── SettingsService.cs         # FR-40..FR-42
│       │   ├── IScheduleService.cs
│       │   ├── ScheduleService.cs         # FR-20..FR-26, IHostedService
│       │   ├── ScheduleCalculator.cs      # чиста статична логіка, покрита тестами
│       │   ├── IAutostartService.cs
│       │   ├── AutostartService.cs        # FR-43
│       │   ├── SingleInstanceGuard.cs     # FR-45
│       │   ├── IUpdateService.cs
│       │   ├── UpdateService.cs           # FR-60..FR-65, єдине місце з мережею
│       │   ├── UpdateModels.cs            # UpdateOptions, UpdateCheckResult, UpdateError
│       │   ├── ReleaseFeedParser.cs       # розбір відповіді GitHub Releases
│       │   ├── ReleaseNotesParser.cs      # примітки релізу → блоки для UI
│       │   └── ExeReplacer.cs             # підміна .exe через .old/.new
│       │
│       ├── ViewModels/
│       │   ├── TrayViewModel.cs
│       │   ├── WidgetViewModel.cs
│       │   ├── SettingsViewModel.cs
│       │   └── UpdateViewModel.cs
│       │
│       ├── Views/
│       │   ├── TrayIconView.xaml(.cs)     # H.NotifyIcon TaskbarIcon + ContextMenu
│       │   ├── WidgetWindow.xaml(.cs)     # FR-30..FR-39
│       │   ├── SettingsWindow.xaml(.cs)   # FR-50..FR-53
│       │   ├── AboutWindow.xaml(.cs)
│       │   └── UpdateWindow.xaml(.cs)     # FR-60..FR-65
│       │
│       └── Themes/
│           ├── Colors.xaml                # DynamicResource-словники Light/Dark
│           ├── Controls.xaml              # стилі кнопок, toggle, TimePicker
│           └── ThemeResourceManager.cs    # підміна словника при зміні теми (FR-39)
│
└── tests/
    └── DarkLight.Tests/
        ├── DarkLight.Tests.csproj         # xUnit
        ├── ScheduleCalculatorTests.cs
        └── SettingsServiceTests.cs
```

---

## 5. Interop (`NativeMethods.cs`)

```csharp
internal static class NativeMethods
{
    internal const int    WM_SETTINGCHANGE   = 0x001A;
    internal static readonly IntPtr HWND_BROADCAST = new(0xFFFF);
    internal const uint   SMTO_ABORTIFHUNG   = 0x0002;
    internal const string ImmersiveColorSet  = "ImmersiveColorSet";

    internal const int  WM_HOTKEY    = 0x0312;
    internal const uint MOD_ALT      = 0x0001;
    internal const uint MOD_CONTROL  = 0x0002;
    internal const uint MOD_SHIFT    = 0x0004;
    internal const uint MOD_WIN      = 0x0008;
    internal const uint MOD_NOREPEAT = 0x4000;   // обов'язковий, див. FR-46

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    internal static extern IntPtr SendMessageTimeout(
        IntPtr hWnd, uint Msg, IntPtr wParam, string lParam,
        uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    // Опційно, тільки якщо відмовитись від AllowsTransparency (див. примітку нижче):
    [DllImport("dwmapi.dll")]
    internal static extern int DwmSetWindowAttribute(
        IntPtr hwnd, int attribute, ref int pvAttribute, int cbAttribute);
    // DWMWA_WINDOW_CORNER_PREFERENCE = 33 (DWMWCP_ROUND = 2)
    // DWMWA_SYSTEMBACKDROP_TYPE      = 38 (Mica = 2)
}
```

> **Важливо про Mica.** `AllowsTransparency=True` (FR-30) робить вікно layered (`WS_EX_LAYERED`), а DWM-backdrop'и на layered-вікнах не композитяться — Mica там просто не працює. Тому за замовчуванням віджет використовує `AllowsTransparency=True` + власний `Border` із заокругленням і тінню, **без Mica**. Якщо колись знадобиться Mica — треба прибрати `AllowsTransparency`, втратити FR-37 (прозорість) і робити кути через `DWMWA_WINDOW_CORNER_PREFERENCE`. У поточній ітерації Mica **не реалізовується**.

Виклик broadcast має бути обгорнутий у try/catch і **не** блокувати UI-потік довше ніж на timeout.

---

## 6. Модель налаштувань

`%APPDATA%\DarkLight\settings.json`:

```json
{
  "version": 1,
  "schedule": {
    "enabled": false,
    "lightStart": "08:00",
    "darkStart": "20:00"
  },
  "widget": {
    "visible": true,
    "left": null,
    "top": null,
    "topmost": false,
    "opacity": 1.0
  },
  "system": {
    "autostart": false,
    "hotkeyEnabled": true,
    "hotkey": "Ctrl+Alt+D"
  },
  "state": {
    "manualOverrideUntilUtc": null,
    "lastAppliedByScheduleUtc": null
  }
}
```

**Правила:**

- `version` — для майбутніх міграцій; якщо `version > 1`, читати best-effort і не падати.
- `lightStart` / `darkStart` серіалізуються як `"HH:mm"`, парсяться в `TimeOnly` з `CultureInfo.InvariantCulture`.
- `left` / `top` — `double?`; `null` = позиція ще не задана → правий нижній кут.
- `state` — службова секція, користувач її не бачить у UI.
- Запис у файл — debounce 500 мс, щоб не бити диск при перетягуванні віджета.

---

## 7. Алгоритми

### 7.1 Яка тема має бути зараз

`ScheduleCalculator` — чистий статичний клас без залежностей (повністю покривається тестами).

```csharp
/// Повертає тему, яка має бути активною в момент `now`.
public static ThemeMode GetExpectedTheme(TimeOnly now, TimeOnly lightStart, TimeOnly darkStart);
```

Логіка:

- Якщо `lightStart == darkStart` → кинути `ArgumentException` (обробляється як FR-26).
- Якщо `lightStart < darkStart` (звичайний день): `now >= lightStart && now < darkStart` → `Light`, інакше `Dark`.
- Якщо `lightStart > darkStart` (світлий період перетинає північ — напр. світла з 22:00, темна з 06:00): `now >= lightStart || now < darkStart` → `Light`, інакше `Dark`.

> Звичайний користувацький випадок (`lightStart=08:00`, `darkStart=20:00`) — це перша гілка; темний період там сам перетинає північ і покривається гілкою `else`.

```csharp
/// Повертає час наступної межі розкладу після `now` (UTC-агностично, локальний час).
public static DateTime GetNextBoundary(DateTime now, TimeOnly lightStart, TimeOnly darkStart);
```

Береться найближчий у майбутньому з двох кандидатів: сьогоднішній `lightStart`/`darkStart`, інакше завтрашній.

**Обов'язкові тест-кейси** (`ScheduleCalculatorTests`):

| now | lightStart | darkStart | очікувано |
|---|---|---|---|
| 09:00 | 08:00 | 20:00 | Light |
| 21:00 | 08:00 | 20:00 | Dark |
| 07:59 | 08:00 | 20:00 | Dark |
| 08:00 | 08:00 | 20:00 | Light (межа включно) |
| 20:00 | 08:00 | 20:00 | Dark (межа включно) |
| 23:30 | 22:00 | 06:00 | Light |
| 03:00 | 22:00 | 06:00 | Light |
| 07:00 | 22:00 | 06:00 | Dark |
| 00:00 | 08:00 | 20:00 | Dark |
| будь-який | 08:00 | 08:00 | `ArgumentException` |

Плюс тести на `GetNextBoundary` для тих самих випадків.

### 7.2 Manual override

```
При ручній зміні теми (трей / віджет / hotkey / зовнішня зміна):
    manualOverrideUntil = ScheduleCalculator.GetNextBoundary(DateTime.Now, lightStart, darkStart)
    зберегти в settings.state.manualOverrideUntilUtc (у UTC)

Тік (кожні 30 с; ТА САМА процедура викликається при старті — FR-23,
      і при resume / time change / session unlock — FR-25):

    // 1. Синхронізація стану — виконується ЗАВЖДИ, навіть із вимкненим розкладом (FR-6)
    actual = themeService.ReadFromRegistry();
    if (actual != _lastKnownTheme)
        OnExternalThemeChange(actual);      // оновити іконку/віджет + виставити override

    // 2. Власне розклад
    if (!schedule.enabled) return;
    if (manualOverrideUntil != null && DateTime.UtcNow < manualOverrideUntil) return;   // мовчимо
    manualOverrideUntil = null;                                                          // прострочився
    expected = ScheduleCalculator.GetExpectedTheme(TimeOnly.FromDateTime(DateTime.Now), ...);
    if (expected != actual)
        themeService.Apply(expected, source: ApplySource.Schedule);
```

`manualOverrideUntil` **персистується** в `settings.state.manualOverrideUntilUtc` і відновлюється при старті — саме тому catch-up (FR-23) поважає override, який пережив перезавантаження.

**Критично:** `ThemeService.Apply` має розрізняти джерело (`ApplySource.User` / `ApplySource.Schedule`), щоб застосування розкладом **не** ставило новий override. Подія `ThemeChanged` несе `Source` у своїх args.

Зовнішня зміна теми (`UserPreferenceChanged`, тема в реєстрі ≠ остання відома) трактується як `ApplySource.User` → ставить override.

### 7.3 Послідовність застосування теми

```
Apply(mode, source):
  0. _applying = true                        // guard, див. нижче
  1. Записати AppsUseLightTheme    = (mode == Light) ? 1 : 0
  2. Записати SystemUsesLightTheme = (mode == Light) ? 1 : 0
  3. Оновити _lastKnownTheme = mode          // ДО broadcast!
  4. SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, 0, "ImmersiveColorSet",
                        SMTO_ABORTIFHUNG, 100, out _)
  5. Якщо source == User → виставити manualOverrideUntil, зберегти налаштування
  6. Підняти ThemeChanged(mode, source)
  7. Лог: Information "Theme applied: {Mode} (source: {Source})"
  8. finally: _applying = false
```

> **Чому порядок саме такий (критично).** `SendMessageTimeout` на `HWND_BROADCAST` доходить до прихованого вікна `SystemEvents` ще поки виклик не повернувся, і `UserPreferenceChanged` спрацьовує синхронно. Якщо на цей момент `_lastKnownTheme` ще старий, обробник вирішить, що тему змінив «хтось ззовні», трактує це як `ApplySource.User` і виставить `manualOverrideUntil` — навіть коли тему щойно застосував **розклад**. Результат: розклад замовкає назавжди після першого ж спрацювання. Тому `_lastKnownTheme` оновлюється до broadcast (крок 3) **і** додатково стоїть прапорець `_applying` (FR-7), за яким обробник зовнішніх змін виходить одразу.

Кроки 1–4 мають виконуватися в `try/catch/finally`; помилка запису в реєстр логується як `Error` і показується повідомлення в UI, але не валить процес. `_applying = false` — обов'язково у `finally`.

---

## 8. Життєвий цикл застосунку

```
App.OnStartup
 ├─ SingleInstanceGuard.TryAcquire()  →  якщо false: сигнал першому + Shutdown(0)
 ├─ Побудова Host (DI): Serilog, ISettingsService, IThemeService,
 │                      IScheduleService (як IHostedService), IAutostartService
 ├─ SettingsService.Load()
 ├─ Реєстрація глобальних обробників винятків
 ├─ Створення TrayIconView (іконка з'являється тут — має бути якомога раніше)
 ├─ Підписки: SystemEvents.PowerModeChanged / TimeChanged / SessionSwitch / UserPreferenceChanged
 ├─ HotKeyManager.Register(settings.system.hotkey)
 ├─ ScheduleService.StartAsync()  →  негайний catch-up (FR-23)
 ├─ Якщо settings.widget.visible → показати WidgetWindow
 └─ ShutdownMode = OnExplicitShutdown   ← обов'язково, інакше закриття вікна вб'є процес

App.OnExit
 ├─ SettingsService.SaveNow()   (без debounce)
 ├─ HotKeyManager.Unregister()
 ├─ Відписки від SystemEvents
 ├─ TrayIcon.Dispose()
 └─ Host.StopAsync() + Dispose, Serilog.CloseAndFlush()
```

---

## 9. UI-специфікація

### 9.1 Кольори (`Themes/Colors.xaml`)

Два `ResourceDictionary` із однаковими ключами; `ThemeResourceManager` підміняє активний у `Application.Current.Resources.MergedDictionaries` при `ThemeChanged`.

| Ключ | Light | Dark |
|---|---|---|
| `SurfaceBrush` | `#FFFFFFFF` | `#FF202020` |
| `SurfaceAltBrush` | `#FFF3F3F3` | `#FF2B2B2B` |
| `TextPrimaryBrush` | `#FF1A1A1A` | `#FFF0F0F0` |
| `TextSecondaryBrush` | `#FF6B6B6B` | `#FFA0A0A0` |
| `AccentBrush` | `#FF0067C0` | `#FF4CC2FF` |
| `BorderBrush` | `#22000000` | `#22FFFFFF` |

Шрифт — `Segoe UI Variable Text` з fallback на `Segoe UI`. Іконки в UI — `Segoe Fluent Icons`: сонце `&#xE706;`, місяць `&#xE708;`, годинник `&#xE823;`, шестерня `&#xE713;`.

### 9.2 Віджет — розмітка

```
┌─────────────────────────────────────┐  180×64, CornerRadius=12
│                                     │  Background = SurfaceBrush
│   ☀     [ ──●── ]     🌙            │  ряд 1: 3 колонки, висота 36
│   Розклад: 🌙 о 20:00               │  ряд 2: TextSecondaryBrush, 10pt, центр
│                                     │
└─────────────────────────────────────┘
```

- Активна іконка (☀ або 🌙) фарбується `AccentBrush`, неактивна — `TextSecondaryBrush`.
- Рядок 2 приховується (`Visibility=Collapsed`) коли розклад вимкнено; вікно тоді 180×44.
- Анімація перемикача: `ThicknessAnimation` 150 мс, `CubicEase`.

### 9.3 Вікно налаштувань — макет

```
Dark-Light — Налаштування                          [✖]

  ТЕМА
  ( ) ☀ Світла        (•) 🌙 Темна
  [ Перемкнути зараз ]

  РОЗКЛАД
  [✓] Автоматично міняти тему за розкладом
      Світла тема з:  [ 08:00 ]
      Темна тема з:   [ 20:00 ]
      ⓘ Ручне перемикання діє до наступної точки розкладу

  ВІДЖЕТ
  [✓] Показувати віджет на робочому столі
  [ ] Поверх усіх вікон
      Прозорість:  ●────────────  100%

  СИСТЕМА
  [✓] Запускати разом із Windows
  [✓] Гаряча клавіша:  [ Ctrl+Alt+D ]
      Відкрити папку логів

                                   [ Закрити ]
```

---

## 10. Обробка помилок

| Ситуація | Поведінка |
|---|---|
| Немає доступу до `HKCU\...\Personalize` | Лог `Error`, показати повідомлення «Не вдалося змінити тему», не падати |
| `settings.json` пошкоджений | Перейменувати в `settings.corrupt.json`, використати дефолти, лог `Warning` |
| Не вдалося зареєструвати hotkey | Лог `Warning`, у налаштуваннях підпис «клавіша зайнята іншою програмою» |
| Не вдалося записати ключ автозапуску | Відкотити чекбокс у UI, показати помилку |
| Broadcast `SendMessageTimeout` повернув `0` | Лог `Debug` (це не помилка — просто хтось не відповів), нічого не робити |
| Необроблений виняток у UI-потоці | Лог `Fatal` зі стеком, `e.Handled = true`, продовжити |

---

## 11. Приймальні критерії

Реалізація вважається завершеною, коли всі пункти виконуються на чистій Windows 11:

- [ ] `dotnet build` і `dotnet test` проходять без warning'ів (при `TreatWarningsAsErrors=true`).
- [ ] Усі тести `ScheduleCalculatorTests` (таблиця §7.1) зелені.
- [ ] Лівий клік по іконці трею перемикає тему; панель задач і Провідник перемальовуються ≤ 300 мс.
- [ ] Іконка трею змінюється відповідно до активної теми.
- [ ] Зміна теми через Параметри Windows оновлює іконку застосунку ≤ 2 с.
- [ ] Розклад `light 08:00 / dark 20:00`: змінити системний час на 19:59 → через ≤ 30 с після 20:00 тема стає темною.
- [ ] Перезапуск застосунку о 21:00 (розклад увімкнено, тема була світлою) → тема одразу темна.
- [ ] Ручне перемикання на світлу о 21:00 → тема лишається світлою до 08:00 (перевірити зміною системного часу).
- [ ] Розклад продовжує працювати після свого першого спрацювання (регрес на §7.3: застосування розкладом **не** ставить manual override).
- [ ] Ручне перемикання о 21:00 → перезапуск застосунку → тема все ще світла (override пережив рестарт).
- [ ] Утримання `Ctrl+Alt+D` дає **одне** перемикання, не лавину (`MOD_NOREPEAT`).
- [ ] Вихід зі сну через межу розкладу → тема пересинхронізована.
- [ ] Віджет перетягується, позиція зберігається після перезапуску.
- [ ] Віджет із позицією за межами екрана скидається в правий нижній кут.
- [ ] Другий запуск .exe не створює другу іконку в треї, а показує віджет.
- [ ] Автозапуск створює/видаляє коректний ключ у `HKCU\...\Run`.
- [ ] `Ctrl+Alt+D` перемикає тему з будь-якого застосунку.
- [ ] Застосунок не вимагає UAC.
- [ ] RAM у спокої ≤ 40 МБ, CPU 0%.
- [ ] `dotnet publish` дає один робочий `DarkLight.exe`.
- [ ] UI коректний на масштабі 100%, 150%, 200%.
- [ ] README.md описує встановлення, використання і відомі обмеження.

---

## 12. План реалізації (порядок роботи агента)

**Фаза 0 — каркас**
1. `dotnet new sln`, проєкт `src/DarkLight`, тестовий проєкт `tests/DarkLight.Tests`.
2. `Directory.Build.props`, `.editorconfig`, `.gitignore`, `app.manifest`.
3. `App.xaml.cs` з Host + DI + Serilog + глобальні хендлери винятків. `ShutdownMode=OnExplicitShutdown`.
4. `SingleInstanceGuard`.
5. **Комміт:** `chore: project scaffold with DI, logging and single-instance guard`

**Фаза 1 — ядро теми**
6. `NativeMethods`, `ThemeMode`, `ThemeChangedEventArgs`, `IThemeService` + `ThemeService` (FR-1…FR-6).
7. Тимчасова перевірка: у `OnStartup` викликати `Toggle()` і переконатися, що тема міняється. Прибрати після перевірки.
8. **Комміт:** `feat: theme service with registry write and broadcast`

**Фаза 2 — трей (MVP-1)**
9. Іконки в `Assets/` (4 .ico). Якщо малювати нема з чого — згенерувати простими геометричними фігурами.
10. `TrayViewModel`, `TrayIconView.xaml` з H.NotifyIcon: лівий клік → `ToggleCommand`, меню за FR-14, tooltip FR-13.
11. Підписка на `UserPreferenceChanged` → оновлення іконки.
12. **Комміт:** `feat: tray icon with one-click toggle and context menu`
13. ✅ **Тут MVP-1 працює — можна показати користувачу.**

**Фаза 3 — налаштування + розклад (MVP-2)**
14. `AppSettings` + `SettingsService` (FR-40…FR-42, debounce, атомарний запис).
15. `ScheduleCalculator` **разом із тестами** (§7.1) — тести пишуться до або одночасно з кодом.
16. `ScheduleService` як `IHostedService`: таймер 30 с, catch-up, override (§7.2), підписки на `SystemEvents` (FR-25).
17. **Комміт:** `feat: schedule service with catch-up and manual override`
18. ✅ **MVP-2 працює.**

**Фаза 4 — віджет**
19. `WidgetWindow.xaml` + `WidgetViewModel` (FR-30…FR-39).
20. `Themes/Colors.xaml`, `Controls.xaml`, `ThemeResourceManager` (FR-39).
21. Збереження позиції, перевірка меж екрана.
22. **Комміт:** `feat: floating desktop widget`

**Фаза 5 — налаштування UI + автозапуск + hotkey**
23. `SettingsWindow` + `SettingsViewModel` (FR-50…FR-53).
24. `AutostartService` (FR-43), `HotKeyManager` (FR-46).
25. `AboutWindow`.
26. **Комміт:** `feat: settings window, autostart and global hotkey`

**Фаза 6 — поліш і випуск**
27. Анімації перемикача, вирівнювання UI на 125/150/200% DPI, іконки. (Mica **не** робимо — див. примітку в §5.)
28. Перевірка всіх пунктів §11.
29. `README.md` українською: що це, як запустити, як налаштувати, відомі обмеження (legacy-застосунки не перемальовуються без перезапуску; SmartScreen на непідписаному .exe).
30. `dotnet publish` + перевірка одного .exe.
31. **Комміт:** `chore: polish, README and release build`

---

## 13. Поза обсягом (не реалізовувати)

- Зміна акцентного кольору Windows.
- Зміна шпалер робочого столу.
- Застосування `.theme`-файлів Windows.
- Розклад за заходом/сходом сонця (закладено в архітектуру, але **не** реалізовується в цій ітерації — `ScheduleSettings` має поле `mode` тільки якщо це не ускладнює код).
- Windows-служба, робота до входу в систему.
- Фонова або автоматична перевірка оновлень, телеметрія.
- Інсталятор, MSIX, публікація в Store.
- Локалізація (тільки українська в цій ітерації).
- Підтримка macOS/Linux.

---

## 14. Довідкові матеріали

- Ключі реєстру теми: `HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize` — [Microsoft Q&A: What APIs does Windows provide to change System Color Mode](https://learn.microsoft.com/en-us/answers/questions/1133032/what-apis-does-windows-provide-to-change-system-co)
- Референс поведінки: [PowerToys Light Switch](https://mintlify.wiki/microsoft/powertoys/utilities/light-switch), [Auto Dark Mode](https://github.com/AutoDarkMode/Windows-Auto-Night-Mode)
- Трей у WPF: [H.NotifyIcon.WPF](https://github.com/LeeMinWoo81/H.NotifyIcon.WPF)
- Політика підтримки .NET: [dotnet.microsoft.com/platform/support/policy](https://dotnet.microsoft.com/en-us/platform/support/policy)

---

## 15. Відхилення від специфікації, зроблені під час реалізації

Список свідомих відступів від розділів вище. Усе інше реалізовано як описано.

| # | Розділ | Що змінено | Чому |
|---|---|---|---|
| 1 | §1 TFM | `net10.0-windows` замість `net10.0-windows10.0.19041.0` | Версійний TFM тягне в збірку `Microsoft.Windows.SDK.NET.dll` (24.9 МБ) з проєкціями WinRT, які застосунок не викликає жодного разу. Single-file `.exe` через це важив 28 МБ замість 2.8 МБ. Мінімальна версія ОС далі декларується в `app.manifest`; DPI-awareness і `asInvoker` не постраждали |
| 2 | §4 | `Colors.xaml` розділено на `Colors.Light.xaml` і `Colors.Dark.xaml` | `ThemeResourceManager` підміняє словник цілком; палітра ключів не змінилась |
| 3 | §4 | Додано `Themes/AppMenu.xaml` — одне визначення `ContextMenu` з `x:Shared="False"` | FR-38 вимагає однакове меню в треї і у віджеті. Обидва хости віддають `MenuContext`, тому прив'язки резолвляться в обох випадках |
| 4 | §4, §6 | Додано `SystemSettings.cs` і `AppStateSettings.cs` | §6 описує секції `system` і `state`, але §4 не перелічувала для них класи |
| 5 | §4 | Додано `Core/SettingsFileLocation.cs` | Шлях до `settings.json` інжектується, інакше `SettingsServiceTests` писали б у справжній `%APPDATA%` |
| 6 | §12 | `SettingsService` і `ScheduleCalculator` (з тестами) зроблено у фазі 2, а не 3 | Tooltip трею (FR-13) називає час наступної зміни, тобто потребує і налаштувань, і калькулятора |
| 7 | §7.3 крок 5 | `manualOverrideUntil` виставляє `ScheduleService`, підписаний на `ThemeChanged`, а не сам `ThemeService.Apply` | Поведінка ідентична (джерело несеться в аргументах події), але `ThemeService` не мусить знати про розклад і налаштування |
| 8 | FR-46 | `HotKeyManager` створює власне message-only вікно (`HWND_MESSAGE`) | Спека казала «HwndSource hook», не вказуючи власника. Віджет можна сховати або закрити, а в іконки трею немає придатного HWND |
| 9 | FR-53 | Поля часу — звичайні `TextBox` із валідацією `HH:mm` і червоною рамкою | У WPF немає вбудованого `TimePicker`, а сторонні залежності заборонені §1 |
| 10 | FR-44/FR-45 | Другий екземпляр показує віджет, а якщо віджет вимкнено — вікно налаштувань | Спека не визначала поведінку для випадку `widget.visible = false` |
| 11 | §5, §9 | Додано `DwmSetWindowAttribute(DWMWA_USE_IMMERSIVE_DARK_MODE)` для вікон налаштувань і «Про програму» | Без цього світле вікно отримувало темний заголовок. Mica, як і домовлялись, не реалізовано |
| 12 | §9 | Додано `Themes/Menu.xaml` — власні шаблони `ContextMenu`, `MenuItem` і роздільника | Системний стиль WPF завжди світлий, тому при темній темі меню лишалося білим. Активний пункт позначається акцентною смужкою і акцентним гліфом замість того, щоб підміняти іконку галочкою |
| 13 | NFR-2 | У `.csproj` вимкнено фоновий і серверний GC | Без цього приватний робочий набір у спокої був 41 МБ при ліміті 40 МБ; після — 26 МБ |
| 14 | FR-25, §7.3 | Після `Resume`, `SessionUnlock`/`SessionLogon` і «запізнілого» тіку таймера (інтервал між тіками > 60 с, тобто ПК спав) `ScheduleService` через 10 с повторює broadcast `ImmersiveColorSet` (`IThemeService.Rebroadcast`), навіть якщо тема не змінювалась | Прострочений таймер спрацьовує в перші секунди після пробудження, ще до `Resume`. Broadcast у цей момент Провідник пропускав: у реєстрі нова тема, на екрані стара. Наступні тіки цього не помічали, бо тема вже «збігалась» із розкладом. Реєстр Провідник сам не перечитує, тому потрібен повторний broadcast |
| 15 | NFR-5, §13 | Додано ручну перевірку й встановлення оновлень (§2.7, FR-60…FR-66) | Користувачі не дізнавались про виправлення (1.0.1). Мережа — лише за кнопкою, без фонових запитів; SHA-256 захищає від пошкодженого завантаження, але не від компрометації релізу |

### Не перевірено автоматично

- **UI на масштабах 125 / 150 / 200 %** (NFR-7, §11) — потребує зміни масштабу дисплея й візуальної перевірки людиною. У коді немає жодного жорсткого піксельного розміру поза DIP, увімкнено `PerMonitorV2`, іконка трею береться під поточний DPI.
- **Утримання `Ctrl+Alt+D` дає одне перемикання** (§11) — синтетичний ввід через `SendInput` не відтворює апаратний auto-repeat, на якому і базується `MOD_NOREPEAT`. Наявність прапорця покрита тестом `HotKeyParsingTests`, але поведінку при реальному утриманні клавіші має підтвердити людина.
