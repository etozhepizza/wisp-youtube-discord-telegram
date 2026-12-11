<div align="center">

<img src="docs/media/hero_showcase.png" alt="WISP — клиент для обхода DPI и Telegram" width="100%" />

</div>

<br />

# WISP — простой доступ к Discord, YouTube и Telegram

**WISP** — бесплатная программа для Windows, которая помогает вернуть стабильный доступ к **Discord**, **YouTube** и **Telegram**, если они перестали открываться или тормозят. Всё работает в одном аккуратном окне: без чёрных консолей, ручной правки скриптов и сложных настроек.

Нажмите одну кнопку для обхода **Discord и YouTube**, а если нужен **Telegram** — его прокси включается отдельно прямо на главном экране.

<p>
  <a href="https://github.com/etozhepizza/wisp-youtube-discord-telegram/releases/download/v1.0.0/WISP-v1.0.0.zip">
    <img src="docs/media/btn_download.png" width="360" alt="Скачать WISP (ZIP)" />
  </a>
  <br />
  <a href="#установка-и-запуск">
    <img src="docs/media/btn_install.png" width="320" alt="Как запустить" />
  </a>
  <br />
  <a href="#как-подобрать-рабочий-режим">
    <img src="docs/media/btn_modes.png" width="320" alt="Как подобрать режим" />
  </a>
</p>

- [Все релизы и SHA-256](https://github.com/etozhepizza/wisp-youtube-discord-telegram/releases) · [Поставить звезду проекту](#поддержать-проект) · [Частые вопросы](docs/FAQ.md) · [Авторы и благодарности](#авторы-и-использованные-проекты)

---

## Как это выглядит в работе

<div align="center">
  <img src="docs/media/banner_live_demo.gif" alt="Запуск, включение и подбор режима в WISP" width="100%" />
  <br /><br />
  <img src="docs/media/banner_theme_demo.gif" alt="Настройка цветов и неонового свечения" width="100%" />
</div>

---

## Установка и запуск

1. [**Скачайте WISP-v1.0.0.zip**](https://github.com/etozhepizza/wisp-youtube-discord-telegram/releases/download/v1.0.0/WISP-v1.0.0.zip) — загрузка начнётся сразу, файл сохранится в папку **Загрузки**.
2. **Распакуйте архив** в любую удобную папку (например, `C:\WISP\`). *Не запускайте программу прямо изнутри ZIP-архива.*
3. **Запустите `WISP.exe` от имени администратора** — это нужно для работы сетевого драйвера `WinDivert`, который обрабатывает трафик.

> Чтобы не искать папку каждый раз, откройте настройки в правом верхнем углу (шестерёнка) и нажмите **«Ярлык»** — программа сама создаст ярлык на Рабочем столе и в меню Пуск.

---

## Как подобрать рабочий режим

У разных провайдеров и в разных регионах срабатывают разные способы обхода. Чтобы всё заработало, сделайте так:

1. Нажмите на большую кнопку с призраком в центре окна — обход включится.
2. Посмотрите на индикаторы **Discord** и **YouTube** под кнопкой:
   - **Зелёный** — сервис отвечает и должен открываться.
   - **Серый / не горит** — текущий режим не подошёл вашему провайдеру.
3. Покрутите колесо выбора режима в нижней карточке (или нажмите на стрелки) на следующий вариант, пока **оба индикатора** не станут зелёными. Выбранный режим сохранится автоматически.
4. Для **Telegram** есть отдельная кнопка справа — нажмите на неё, чтобы включить встроенный локальный прокси и применить его в приложении Telegram. Она работает независимо от основного обхода.

---

## Кастомизация и списки

<div align="center">
  <img src="docs/media/customization_showcase.png" alt="Настройки оформления WISP" width="100%" />
  <br /><br />
  <img src="docs/media/features_showcase.png" alt="Редактор списков и обновления WISP" width="100%" />
</div>

---

## Обновления

При каждом запуске WISP сам проверяет актуальность:
- самого приложения **WISP**;
- стратегий обхода **zapret-discord-youtube**;
- встроенного прокси **tg-ws-proxy**.

Проверить обновления вручную можно в любой момент: откройте настройки и нажмите **«Обновления»** внизу справа. Ваши личные настройки и пользовательские списки при обновлении не теряются.

---

## Поддержать проект

WISP оказался полезен и всё заработало? Поставьте звёздочку на GitHub — это очень мотивирует развивать проект дальше:

<p>
  <a href="https://github.com/etozhepizza/wisp-youtube-discord-telegram">
    <img src="docs/media/btn_star.png" width="320" alt="Поставить звезду на GitHub" />
  </a>
</p>

---

## Нужна помощь?

<p>
  <a href="https://github.com/etozhepizza/wisp-youtube-discord-telegram/issues/new/choose">
    <img src="docs/media/btn_bug.png" width="320" alt="Сообщить о проблеме" />
  </a>
  <br />
  <a href="docs/FAQ.md">
    <img src="docs/media/btn_faq.png" width="320" alt="Частые вопросы" />
  </a>
  <br />
  <a href="#обновления">
    <img src="docs/media/btn_update.png" width="320" alt="Как обновлять WISP" />
  </a>
</p>

---

## Сборка из исходников

Для разработчиков: требуется Windows 10/11 (x64) с .NET Framework 4.8 (`csc.exe` уже встроен в Windows, внешние пакеты не нужны).

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -PackageZip
```

Подробнее о структуре кода и участии в разработке — в файле [CONTRIBUTING.md](CONTRIBUTING.md).

---

## Авторы и использованные проекты

WISP создан на основе открытого кода и наработок следующих авторов:

| Автор | Репозиторий | Вклад в проект | Лицензия |
| :--- | :--- | :--- | :--- |
| **bol-van** | [bol-van/zapret](https://github.com/bol-van/zapret) | Движок обхода DPI (`winws2.exe`, Lua-скрипты) | MIT |
| **Flowseal** | [Flowseal/zapret-discord-youtube](https://github.com/Flowseal/zapret-discord-youtube) | Рабочие стратегии и списки доменов/IP | MIT |
| **Flowseal** | [Flowseal/tg-ws-proxy](https://github.com/Flowseal/tg-ws-proxy) | Протокол и логика Telegram WS-прокси (портировано на C#) | MIT |
| **basil00** | [basil00/WinDivert](https://github.com/basil00/WinDivert) | Сетевой драйвер `WinDivert64.sys` / `WinDivert.dll` | LGPLv3 / GPLv2 |
| **etozhepizza** | [etozhepizza](https://github.com/etozhepizza) | Интерфейс WISP, анимации, звук, апдейтер и C#-порт прокси | MIT |

---

## Безопасность и лицензия

- В программе нет рекламы, телеметрии, аналитики или скрытых фоновых служб.
- Апдейтер загружает обновления только с официальных HTTPS-адресов GitHub и проверяет целостность архивов. Подробнее — в [SECURITY.md](SECURITY.md).
- Код WISP открыт и распространяется по лицензии [MIT](LICENSE). Компоненты `zapret` и `WinDivert` поставляются на условиях их оригинальных лицензий.
