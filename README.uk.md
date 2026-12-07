# Dark-Light

[English](README.md) · **Українська**

[![CI](https://github.com/Kepar1337/Dark-Light/actions/workflows/ci.yml/badge.svg)](https://github.com/Kepar1337/Dark-Light/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/Kepar1337/Dark-Light?label=%D1%80%D0%B5%D0%BB%D1%96%D0%B7)](https://github.com/Kepar1337/Dark-Light/releases/latest)
[![License: GPL v3](https://img.shields.io/badge/%D0%BB%D1%96%D1%86%D0%B5%D0%BD%D0%B7%D1%96%D1%8F-GPLv3-blue)](LICENSE)

Легкий застосунок у системному треї Windows: перемикає світлу й темну тему **одним кліком** і міняє її **за розкладом**. Один процес, один `.exe`, без служб, без адмін-прав, без мережі, доки ви не натиснете «Перевірити оновлення».

**[⬇ Завантажити останню версію](https://github.com/Kepar1337/Dark-Light/releases/latest)**

<p align="center">
  <img src="docs/widget.png" alt="Віджет на робочому столі" width="200">
  &nbsp;&nbsp;
  <img src="docs/menu.png" alt="Контекстне меню" width="200">
</p>

<p align="center">
  <img src="docs/settings.png" alt="Вікно налаштувань" width="380">
</p>

---

## Що вміє

- **Лівий клік по іконці в треї** — миттєве перемикання теми.
- **Іконка показує поточну тему** — сонце для світлої, місяць для темної.
- **Розклад** — «світла з 08:00, темна з 20:00» (час налаштовується). Якщо ПК був вимкнений у момент переходу, потрібна тема застосовується одразу при старті.
- **Ручне перемикання головніше за розклад** — якщо ви перемкнули тему самі, розклад мовчить до наступної точки. Це переживає перезавантаження.
- **Плаваючий віджет** на робочому столі — перемикач із підписом, коли буде наступна зміна. Перетягується мишею, запам'ятовує позицію.
- **Гаряча клавіша** `Ctrl+Alt+D` — працює з будь-якої програми.
- **Автозапуск разом із Windows** — одним чекбоксом.
- **Оновлення на вимогу** — меню трею → «Перевірити оновлення» показує, що змінилось, і встановлює нову версію одним кліком.

---

## Встановлення

1. Завантажте `DarkLight.exe` зі сторінки [Releases](https://github.com/Kepar1337/Dark-Light/releases/latest).
2. Потрібен **.NET 10 Desktop Runtime (x64)** — [dotnet.microsoft.com/download/dotnet/10.0](https://dotnet.microsoft.com/download/dotnet/10.0). Якщо його немає, Windows покаже про це повідомлення при першому запуску.
3. Покладіть `DarkLight.exe` у будь-яку папку (наприклад, `%LOCALAPPDATA%\Programs\DarkLight`) і запустіть.
4. Увімкніть «Запускати разом із Windows» у налаштуваннях, якщо потрібно.

Поруч із `.exe` у релізі лежить `DarkLight.exe.sha256` — контрольна сума, якщо хочете перевірити файл:

```powershell
Get-FileHash DarkLight.exe -Algorithm SHA256
```

Інсталятора немає — це один файл, який нічого не прописує в систему, крім двох ключів реєстру в `HKEY_CURRENT_USER`.

> **SmartScreen.** Файл не підписаний сертифікатом, тому при першому запуску Windows може показати «Систему захисту Windows заблоковано». Натисніть **Докладніше → Виконати в будь-якому разі**.

### Збірка з коду

```
dotnet test
dotnet publish src/DarkLight/DarkLight.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```

Результат — `publish/DarkLight.exe`, близько 2.8 МБ.

---

## Використання

### Трей

| Дія | Результат |
|---|---|
| Лівий клік | Перемкнути тему |
| Наведення | Поточна тема і час наступної зміни за розкладом |
| Правий клік | Меню: тема, розклад, віджет, налаштування, про програму, вихід |

Windows 11 ховає іконки нових програм у переповнення (стрілка `^` біля годинника). Щоб закріпити іконку на панелі: **Параметри → Персоналізація → Панель задач → Інші піктограми в системному треї** → увімкнути `DarkLight`.

### Віджет

- Перетягується за будь-яку точку фону.
- Клік по перемикачу — зміна теми.
- Подвійний клік по фону — налаштування.
- Правий клік — те саме меню, що й у треї.
- `Alt+F4` — сховати (програма продовжує працювати в треї).

### Розклад

Увімкніть «Автоматично міняти тему за розкладом» і задайте два моменти часу у форматі `HH:mm`. Розклад коректно працює через північ — наприклад, «світла з 22:00, темна з 06:00».

Якщо ви перемкнете тему вручну о 21:00, розклад не поверне її назад — він знову візьме керування о 08:00, у наступній точці розкладу.

### Файли

| Що | Де |
|---|---|
| Налаштування | `%APPDATA%\DarkLight\settings.json` |
| Логи | `%APPDATA%\DarkLight\logs\darklight-*.log` (7 днів, до 1 МБ на файл) |
| Автозапуск | `HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run`, значення `DarkLight` |
| Тема Windows | `HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize` |

Щоб повністю видалити програму: вимкніть автозапуск, вийдіть із програми, видаліть `.exe` і папку `%APPDATA%\DarkLight`.

---

## Відомі обмеження

- **Старі програми не перемальовуються.** Windows розсилає повідомлення про зміну теми, але застосунки на старих версіях Win32 його ігнорують. Такі вікна залишаться у попередній темі до перезапуску самої програми. Це поведінка Windows, а не Dark-Light; програма свідомо **не** перезапускає `explorer.exe`, бо це закриває відкриті вікна Провідника.
- **Гаряча клавіша може бути зайнята.** Якщо `Ctrl+Alt+D` уже зареєстрована іншою програмою, у налаштуваннях з'явиться підпис про це — виберіть іншу комбінацію.
- **Один екземпляр на сеанс.** При швидкому перемиканні користувачів або в кількох сеансах RDP кожен сеанс має власний екземпляр — тема в Windows налаштовується для кожного користувача окремо.
- **Акцентний колір і шпалери не змінюються** — свідомо, щоб не ламати ваші налаштування.
- **Тільки українська мова інтерфейсу.**

---

## Технічно

- .NET 10, WPF, x64. MVVM + `Microsoft.Extensions.Hosting`.
- Тема застосовується записом `AppsUseLightTheme` і `SystemUsesLightTheme` та розсилкою `WM_SETTINGCHANGE`/`ImmersiveColorSet` із таймаутом 100 мс.
- Розклад перевіряється раз на 30 секунд, а також після виходу зі сну, зміни системного часу й розблокування сеансу.
- У спокої: близько 26 МБ приватної пам'яті, 0% CPU.
- Жодних мережевих запитів, крім ручної перевірки оновлень, і жодної телеметрії.

Документи проєкту: [PLAN.md](PLAN.md) — задум і пріоритети, [SPEC.md](SPEC.md) — технічна специфікація (розділ 15 — відхилення, зроблені під час реалізації).

---

## Внесок

Баг-репорти й пропозиції — в [Issues](https://github.com/Kepar1337/Dark-Light/issues). До лога помилки додавайте `%APPDATA%\DarkLight\logs\darklight-*.log`.

Перед pull request'ом переконайтесь, що `dotnet build` і `dotnet test` проходять: `TreatWarningsAsErrors` увімкнено, тому будь-яке попередження валить збірку. Мова коду й commit-меседжів — англійська, мова інтерфейсу й документації — українська.

---

## Ліцензія

[GNU General Public License v3.0](LICENSE).

Dark-Light is free software: you can redistribute it and/or modify it under the terms of the GNU General Public License as published by the Free Software Foundation, either version 3 of the License, or (at your option) any later version.

This program is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the GNU General Public License for more details.
