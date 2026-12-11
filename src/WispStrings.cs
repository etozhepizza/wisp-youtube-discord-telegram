using System;
using System.IO;

namespace ZapretGUI
{
    public static class WispStrings
    {
        public static bool IsEnglish { get; private set; }

        public static void SetLanguage(bool isEnglish)
        {
            IsEnglish = isEnglish;
        }

        private static string T(string ru, string en)
        {
            return IsEnglish ? en : ru;
        }

        // Splash & Main status captions
        public static string SplashCheckingUpdates { get { return T("Проверка обновлений...", "Checking for updates..."); } }
        public static string ClickToEnable { get { return T("Нажмите, чтобы включить обход", "Click to enable bypass"); } }
        public static string CheckingUpdates { get { return T("Проверка обновлений...", "Checking for updates..."); } }
        public static string ProcessStopped { get { return T("Процесс остановлен", "Process stopped"); } }
        public static string StartFailedCaption { get { return T("Не удалось запустить обход", "Failed to start bypass"); } }
        public static string StartFailedDialog { get { return T("Не удалось запустить обход:\r\n\r\n", "Failed to start bypass:\r\n\r\n"); } }
        public static string ServiceAlreadyRunning { get { return T(
            "Служба Windows \"zapret\" уже запущена.\r\nСначала удалите службу через service.bat (пункт Remove Services), чтобы избежать конфликта.",
            "Windows service \"zapret\" is already running.\r\nRemove the service via service.bat (Remove Services) first to avoid conflicts."); } }

        public static string StatusBypassActive(string profName)
        {
            return string.Format(T("Обход активен \u00B7 {0}", "Bypass active \u00B7 {0}"), profName);
        }

        public static string StatusConnecting(string profName)
        {
            return string.Format(T("Подключение \u00B7 {0}...", "Connecting \u00B7 {0}..."), profName);
        }

        public static string StartupErrorHeader(int? exitCode)
        {
            if (exitCode.HasValue)
            {
                return string.Format(T("Движок обхода завершился с кодом {0}.", "Bypass engine exited with code {0}."), exitCode.Value);
            }
            return T("Движок обхода немедленно завершился.", "Bypass engine exited immediately.");
        }

        public static string StartupErrorAdminHint
        {
            get
            {
                return T(
                    " Убедитесь, что WISP запущен от имени администратора и антивирус не блокирует WinDivert64.sys.",
                    " Make sure WISP is running as Administrator and your antivirus isn't blocking WinDivert64.sys.");
            }
        }

        // Radial Dial
        public static string DialHeaderLabel { get { return T("ПРОФИЛЬ", "PROFILE"); } }
        public static string DialNoProfiles { get { return T("Нет профилей", "No profiles"); } }

        public static string DialModeTitle(int index)
        {
            return string.Format(T("Режим {0}", "Mode {0}"), index);
        }

        public static string ProfileSubtitle(int index, bool notRec)
        {
            return string.Format(T("General \u00B7 Режим {0}", "General \u00B7 Mode {0}"), index);
        }

        // Settings Preferences
        public static string PrefsTheme { get { return T("Тема", "Theme"); } }
        public static string ThemeDark { get { return T("Классика", "Classic"); } }
        public static string ThemeCustom { get { return T("Своя", "Custom"); } }
        public static string ThemeStudioTitle { get { return T("Конструктор темы", "Theme Studio"); } }
        public static string ThemeStudioReset { get { return T("Сброс", "Reset"); } }
        public static string ThemeStudioPresetsLabel { get { return T("Быстрые пресеты", "Quick presets"); } }
        public static string ThemeSlotBg { get { return T("Фон", "Background"); } }
        public static string ThemeSlotCards { get { return T("Карточки", "Cards"); } }
        public static string ThemeSlotOffNeon { get { return T("Неон Выкл", "Off Neon"); } }
        public static string ThemeSlotOnNeon { get { return T("Неон Вкл", "On Neon"); } }
        public static string ThemeStudioCustomizeTip { get { return T("Настроить цвета своей темы", "Customize your theme colors"); } }
        public static string ThemeStudioPreviewLabel { get { return T("Предпросмотр палитры", "Live palette preview"); } }
        public static string PresetAbyss { get { return T("Океан", "Abyss"); } }
        public static string PresetEmber { get { return T("Бронза", "Ember"); } }
        public static string PresetQuartz { get { return T("Кварц", "Quartz"); } }
        public static string PresetCyber { get { return T("Кибер", "Cyber"); } }
        public static string PrefsLanguage { get { return T("Язык", "Language"); } }
        public static string LangRu { get { return "RU"; } }
        public static string LangEn { get { return "EN"; } }
        public static string PrefsSounds { get { return T("Звуки", "Sounds"); } }
        public static string SoundsOn { get { return T("Вкл", "On"); } }
        public static string SoundsOff { get { return T("Выкл", "Off"); } }

        // Collapsible Lists Card
        public static string ListsCardTitle { get { return T("Списки (lists)", "Lists (lists)"); } }
        public static string ListsEntrySubtitle(int count)
        {
            return string.Format(T("{0} файлов \u00B7 Открыть редактор", "{0} files \u00B7 Open editor"), count);
        }
        public static string ListsChipShortName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return string.Empty;
            string lower = fileName.Trim().ToLowerInvariant();
            if (lower == "list-general-user.txt") return T("Мои домены", "My domains");
            if (lower == "list-exclude-user.txt") return T("Мои исключения", "My exclusions");
            if (lower == "ipset-exclude-user.txt") return T("Мои IP-искл.", "My IP excl.");
            if (lower == "list-general.txt") return T("Основные", "Main domains");
            if (lower == "list-google.txt") return "Google / YT";
            if (lower == "list-exclude.txt") return T("Искл. доменов", "Domain excl.");
            if (lower == "ipset-all.txt") return T("IP обхода", "Bypass IPs");
            if (lower == "ipset-exclude.txt") return T("Искл. IP", "IP excl.");
            return lower.EndsWith(".txt") ? fileName.Substring(0, fileName.Length - 4) : fileName;
        }
        public static string ListsFolderLink { get { return T("Папка", "Folder"); } }
        public static string ListsWarningBanner { get { return T("Только для опытных: правки могут нарушить обход", "Advanced only: edits may break bypass"); } }
        public static string ListsSaveButton { get { return T("Сохранить", "Save"); } }
        public static string ListsNoneFound { get { return T("Файлы списков не найдены", "No list files found"); } }
        public static string ListsNoneAvailable { get { return T("Нет доступных списков", "No lists available"); } }
        public static string ListsSaved { get { return T("Сохранено \u2713", "Saved \u2713"); } }
        public static string ListsUnsaved { get { return T("Есть несохранённые изменения", "Unsaved changes"); } }
        public static string ListsReadErrorPrefix { get { return T("Ошибка чтения: ", "Read error: "); } }
        public static string ListsSaveErrorPrefix { get { return T("Не удалось сохранить список:\r\n", "Failed to save list:\r\n"); } }

        public static string ListsFileCount(int count)
        {
            return string.Format(T("{0} файлов", "{0} files"), count);
        }

        public static string ListsLinesCount(int lines)
        {
            return string.Format(T("Строк: {0}", "Lines: {0}"), lines);
        }

        public static string GetFriendlyListName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return string.Empty;
            string lower = fileName.ToLowerInvariant();
            if (lower == "list-general-user.txt") return T("Мои домены (list-general-user)", "My domains (list-general-user)");
            if (lower == "list-exclude-user.txt") return T("Мои исключения доменов (list-exclude-user)", "My excluded domains (list-exclude-user)");
            if (lower == "ipset-exclude-user.txt") return T("Мои исключения IP (ipset-exclude-user)", "My excluded IPs (ipset-exclude-user)");
            if (lower == "list-general.txt") return T("Основные домены (list-general)", "Main domains (list-general)");
            if (lower == "list-google.txt") return T("Google / YouTube (list-google)", "Google / YouTube (list-google)");
            if (lower == "list-exclude.txt") return T("Исключения доменов (list-exclude)", "Excluded domains (list-exclude)");
            if (lower == "ipset-all.txt") return T("IP-адреса обхода (ipset-all)", "Bypass IPs (ipset-all)");
            if (lower == "ipset-exclude.txt") return T("Исключения IP (ipset-exclude)", "Excluded IPs (ipset-exclude)");
            return Path.GetFileNameWithoutExtension(fileName);
        }

        // Tray Menu & Balloon
        public static string TrayOpen { get { return T("Открыть WISP", "Open WISP"); } }
        public static string TrayEnable { get { return T("Включить", "Enable"); } }
        public static string TrayDisable { get { return T("Выключить", "Disable"); } }
        public static string TrayProfile { get { return T("Профиль", "Profile"); } }
        public static string TrayTgEnable { get { return T("Включить Telegram прокси", "Enable Telegram proxy"); } }
        public static string TrayTgDisable { get { return T("Выключить Telegram прокси", "Disable Telegram proxy"); } }
        public static string TgProxyLinkCopied { get { return T("Ссылка TG-прокси скопирована", "TG proxy link copied"); } }
        public static string TgAutoHintTitle { get { return T("Telegram отдельно \u2726", "Standalone Telegram \u2726"); } }
        public static string TgAutoHintBody { get { return T("Хочешь, чтобы заработал Telegram? Нажми на кнопку Telegram — прокси запустится сам, даже без общего обхода.", "Want Telegram to work? Click the Telegram button — the proxy starts on its own, even without main bypass."); } }
        public static string TrayExit { get { return T("Выход (остановить)", "Exit (stop)"); } }
        public static string TrayBalloonTitle { get { return T("WISP свернут в трей", "WISP minimized to tray"); } }
        public static string TrayBalloonActive { get { return T("Обход продолжает работать в фоновом режиме.", "Bypass continues running in the background."); } }
        public static string TrayBalloonIdle { get { return T("Нажмите на призрака в трее, чтобы вернуть окно.", "Click the ghost in the tray to restore the window."); } }

        public static string TrayTooltip(int mode, string profName)
        {
            if (mode == 2) return string.Format(T("WISP \u2014 Обход активен ({0})", "WISP \u2014 Bypass active ({0})"), profName);
            if (mode == 1) return string.Format(T("WISP \u2014 Подключение ({0})", "WISP \u2014 Connecting ({0})"), profName);
            return T("WISP \u2014 Отключено", "WISP \u2014 Disconnected");
        }

        // Close Choice Dialog
        public static string CloseDialogCaption { get { return T("Закрыть WISP", "Close WISP"); } }
        public static string CloseDialogTitle { get { return T("Закрыть WISP?", "Close WISP?"); } }
        public static string CloseDialogSubIdle { get { return T("Свернуть приложение в системный трей или завершить работу?", "Minimize app to system tray or exit completely?"); } }
        public static string CloseDialogMinBtn { get { return T("Свернуть в трей", "Minimize to tray"); } }
        public static string CloseDialogExitBtn { get { return T("Выйти и остановить", "Exit and stop"); } }
        public static string CloseDialogCancelBtn { get { return T("Отмена", "Cancel"); } }

        public static string CloseDialogSubRunning(string profileLabel)
        {
            return string.Format(
                T("Обход активен ({0}) и продолжит работать в фоне при сворачивании.", "Bypass is active ({0}) and will keep running in the background if minimized."),
                profileLabel);
        }

        // Update Prompt Dialog & Multi-Source Update Center
        public static string UpdateDialogCaption { get { return T("Обновления WISP", "WISP Updates"); } }
        public static string UpdateDialogTitleAvailable { get { return T("Доступны обновления", "Updates available"); } }
        public static string UpdateDialogTitleUpToDate { get { return T("Всё актуально", "All up to date"); } }
        public static string UpdateCompWisp { get { return "WISP App"; } }
        public static string UpdateCompZapret { get { return "Zapret (Discord / YT)"; } }
        public static string UpdateCompTgWs { get { return "TG-WS (Telegram)"; } }
        public static string UpdateStatusUpToDate { get { return T("Актуальна", "Up to date"); } }
        public static string UpdateStatusOffline { get { return T("Нет сети", "Offline"); } }
        public static string UpdateStatusUnpublished { get { return T("Не опубликован", "Not published"); } }
        public static string UpdateActionAuto { get { return T("Обновить", "Update"); } }
        public static string UpdateActionOpenGitHub { get { return T("Обновить TG / GitHub", "Update TG / GitHub"); } }
        public static string UpdateActionClose { get { return T("Отлично", "Done"); } }
        public static string UpdateDialogNoBtn { get { return T("Позже", "Later"); } }
        public static string UpdateDialogCloseBtn { get { return T("Закрыть", "Close"); } }
        public static string UpdateProgressDownloading { get { return T("Скачивание с GitHub...", "Downloading from GitHub..."); } }
        public static string UpdateProgressExtracting { get { return T("Распаковка файлов...", "Extracting archive..."); } }
        public static string UpdateProgressApplying { get { return T("Установка обновления...", "Applying update..."); } }
        public static string UpdateProgressDone { get { return T("Обновление завершено!", "Update completed!"); } }
        public static string UpdateProgressRestarting { get { return T("Перезапуск WISP...", "Restarting WISP..."); } }
        public static string UpdateErrorPrefix { get { return T("Ошибка: ", "Error: "); } }
        public static string UpdateTgRefreshedNote { get { return T("Релеи Telegram обновлены. Открываю GitHub релиз...", "Telegram relays refreshed. Opening GitHub release..."); } }
        public static string SettingsUpdatesBtn { get { return T("Обновления", "Updates"); } }
        public static string SettingsCheckingBtn { get { return T("Проверка...", "Checking..."); } }
        public static string TipUpdatesBtnTitle { get { return T("Центр обновлений", "Update Center"); } }
        public static string TipUpdatesBtnBody { get { return T("Проверить обновления WISP, Zapret (Discord/YouTube) и TG-WS Proxy (Telegram) на GitHub.", "Check GitHub releases for WISP, Zapret (Discord/YouTube), and TG-WS Proxy (Telegram)."); } }
        public static string SettingsShortcutBtn { get { return T("Ярлык", "Shortcut"); } }
        public static string SettingsShortcutDone { get { return T("Готово \u2713", "Done \u2713"); } }
        public static string TipShortcutBtnTitle { get { return T("Ярлыки WISP", "WISP Shortcuts"); } }
        public static string TipShortcutBtnBody { get { return T("Создаст ярлыки запуска WISP на Рабочем столе и в меню Пуск.", "Creates WISP launch shortcuts on your Desktop and in the Start Menu."); } }

        public static string UpdateStatusAvailable(string ver)
        {
            return string.Format("\u2192 v{0}", ver);
        }

        // Saved Custom Theme Presets
        public static string ThemeStudioSavedPresetsLabel { get { return T("Мои пресеты", "Saved presets"); } }
        public static string ThemeStudioSavePresetBtn { get { return T("+ Сохранить", "+ Save"); } }
        public static string ThemeStudioSaveSlotEmpty(int index) { return string.Format(T("Слот {0}", "Slot {0}"), index); }
        public static string ThemeStudioPresetDefaultName(int index) { return string.Format(T("Своя {0}", "Custom {0}"), index); }
        public static string PresetDialogTitle { get { return T("Сохранить пресет", "Save preset"); } }
        public static string PresetDialogHint { get { return T("Название темы (до 14 символов):", "Theme name (up to 14 chars):"); } }
        public static string PresetDialogSave { get { return T("Сохранить", "Save"); } }
        public static string PresetDialogCancel { get { return T("Отмена", "Cancel"); } }
        public static string TipSavedPresetsTitle { get { return T("Сохранённые пресеты", "Saved presets"); } }
        public static string TipSavedPresetsBody
        {
            get
            {
                return T(
                    "ЛКМ по пустому слоту — сохранить текущую палитру.\r\nЛКМ по готовому — применить, ПКМ — перезаписать, \u00D7 — удалить.",
                    "Click an empty slot to save current colors.\r\nClick a saved slot to apply, right-click to overwrite, \u00D7 to delete.");
            }
        }

        // Tooltips
        public static string TipDialTitle { get { return T("Выбор стратегии (ALT)", "Strategy selector (ALT)"); } }
        public static string TipDialBody
        {
            get
            {
                return T(
                    "Крутите колесо мыши, потяните барабан или нажмите на нужный ALT.\r\n\r\n" +
                    "У разных провайдеров срабатывают разные стратегии — перебирайте ALT-профили, пока оба индикатора Discord и YouTube выше не станут зелёными.",
                    "Scroll the wheel, drag the dial, or click any ALT.\r\n\r\n" +
                    "Different ISPs respond to different strategies — cycle through ALT profiles until both Discord and YouTube indicators above turn green.");
            }
        }

        public static string TipSettingsTitle { get { return T("Настройки", "Settings"); } }
        public static string TipSettingsBody { get { return T("Тема, язык и редактор текстовых списков доменов и IP (папка lists).", "Theme, language, and domain/IP lists editor (lists folder)."); } }

        public static string TipMinTitle { get { return T("Свернуть окно", "Minimize window"); } }
        public static string TipMinBody { get { return T("Сворачивает окно на панель задач, не останавливая обход.", "Minimizes the window to the taskbar without stopping bypass."); } }

        public static string TipCloseTitle { get { return T("Закрыть или свернуть в трей", "Close or minimize to tray"); } }
        public static string TipCloseBody { get { return T("Предложит свернуть WISP в системный трей (обход продолжит работать в фоне) или полностью выйти.", "Lets you minimize WISP to the system tray (keeping bypass running) or exit completely."); } }

        public static string TipBackTitle { get { return T("Назад", "Back"); } }
        public static string TipBackBody { get { return T("Вернуться на главный экран WISP.", "Return to the main WISP screen."); } }

        public static string TipListsToggleTitle { get { return T("Списки доменов и IP", "Domain & IP lists"); } }
        public static string TipListsToggleBody { get { return T("Нажмите, чтобы развернуть или свернуть встроенный редактор файлов из папки lists.", "Click to expand or collapse the built-in editor for files in the lists folder."); } }

        public static string TipBannerTitle { get { return T("Памятка по инструкции Flowseal", "Flowseal guide & tips"); } }
        public static string TipBannerBody
        {
            get
            {
                return T(
                    "\u2022 Не размещайте папку WISP по пути с кириллицей или пробелами.\r\n" +
                    "\u2022 Для своих доменов редактируйте файлы *-user.txt (не затираются при обновлении).\r\n" +
                    "\u2022 Не оставляйте list-general-user.txt полностью пустым.\r\n" +
                    "\u2022 Для стабильного обхода включите Secure DNS (DoH) в браузере или Windows.",
                    "\u2022 Avoid non-ASCII characters or spaces in the WISP folder path.\r\n" +
                    "\u2022 Edit *-user.txt files for custom domains (preserved across updates).\r\n" +
                    "\u2022 Never leave list-general-user.txt completely empty.\r\n" +
                    "\u2022 Enable Secure DNS (DoH) in your browser or Windows for reliable bypass.");
            }
        }

        public static string TipFolderTitle { get { return T("Открыть папку lists", "Open lists folder"); } }
        public static string TipFolderBody { get { return T("Откроет папку со всеми текстовыми списками доменов и IP в Проводнике Windows.", "Opens the folder containing all domain and IP list files in Windows Explorer."); } }

        public static string TipSaveTitle { get { return T("Сохранить список", "Save list"); } }
        public static string TipSaveBody { get { return T("Записывает изменения в выбранный .txt файл и автоматически перезапускает обход, если он активен.", "Writes changes to the selected .txt file and restarts bypass automatically if active."); } }

        public static void LampTooltip(string serviceName, bool isOnline, bool isChecking, bool isFailed, int latencyMs, out string title, out string body)
        {
            if (isOnline)
            {
                title = string.Format(T("{0} доступен", "{0} reachable"), serviceName);
                body = T("Обход работает корректно. Нажмите на индикатор, чтобы перепроверить вручную.", "Bypass is working properly. Click the indicator to re-check manually.");
                return;
            }
            if (isChecking)
            {
                title = string.Format(T("Проверка {0}...", "Checking {0}..."), serviceName);
                body = T("Выполняется безопасный HTTPS-запрос для проверки доступности сервиса.", "Sending a safe HTTPS probe to verify connectivity.");
                return;
            }
            if (isFailed)
            {
                title = string.Format(T("{0} не отвечает", "{0} unreachable"), serviceName);
                body = T(
                    "Текущий ALT не обходит блокировку. Переключите колесо на следующий ALT, убедитесь что включён Secure DNS (DoH), и нажмите для повторной проверки.",
                    "Current ALT profile didn't unblock this service. Switch the wheel to the next ALT, ensure Secure DNS (DoH) is enabled, and click to retry.");
                return;
            }
            title = string.Format(T("Индикатор {0}", "{0} indicator"), serviceName);
            body = T(
                "После включения обхода автоматически проверяет доступность по HTTPS. Когда индикаторы зелёные — выбранный ALT подходит.",
                "Automatically checks HTTPS connectivity once bypass starts. When the lamps turn green, the selected ALT works.");
        }

        public static void TelegramLampTooltip(bool isOnline, bool isChecking, bool isFailed, int latencyMs, int port, bool proxyRunning, out string title, out string body)
        {
            if (isOnline && proxyRunning)
            {
                title = string.Format(T("Telegram прокси включён (:{0})", "Telegram proxy ON (:{0})"), port);
                body = T(
                    "Независимый MTProto WS прокси активен (127.0.0.1:" + port + ").\r\nЛКМ — выключить прокси.\r\nПКМ — скопировать tg://proxy ссылку.",
                    "Standalone MTProto WS proxy is active (127.0.0.1:" + port + ").\r\nLeft-click — turn proxy OFF.\r\nRight-click — copy tg://proxy link.");
                return;
            }
            if (isChecking)
            {
                title = T("Запуск Telegram прокси...", "Starting Telegram proxy...");
                body = T("Поднимается локальный WS-прокси и проверяется соединение с Telegram.", "Starting local WS proxy and checking Telegram connectivity.");
                return;
            }
            if (isFailed)
            {
                title = proxyRunning
                    ? string.Format(T("Telegram прокси :{0} (резерв CF)", "Telegram proxy :{0} (CF fallback)"), port)
                    : T("Не удалось запустить TG прокси", "Failed to start TG proxy");
                body = proxyRunning
                    ? T("Прокси запущен и готов к работе через резервный маршрут. ЛКМ — выключить, ПКМ — скопировать ссылку.", "Proxy is running via Cloudflare fallback route. Left-click — turn OFF, right-click — copy link.")
                    : T("Нажмите ещё раз, чтобы повторить запуск прокси.", "Click again to retry starting the proxy.");
                return;
            }
            title = T("Telegram прокси (выключен)", "Telegram proxy (OFF)");
            body = T(
                "Работает независимо от общего обхода!\r\nЛКМ — включить прокси и сразу подключить Telegram в 1 клик.\r\nПКМ — скопировать tg://proxy ссылку.",
                "Works independently from main bypass!\r\nLeft-click — turn proxy ON & connect Telegram in 1 click.\r\nRight-click — copy tg://proxy link.");
        }

        public static void ListSelectorTooltip(string fileName, string fallbackDisplay, out string title, out string body)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                title = T("Списки доменов и IP", "Domain & IP lists");
                body = T("Выберите текстовый список из папки lists для просмотра или редактирования.", "Pick a list file from the lists folder to view or edit.");
                return;
            }

            string lower = fileName.ToLowerInvariant();
            if (lower == "list-general-user.txt")
            {
                title = T("Мои домены (list-general-user)", "My domains (list-general-user)");
                body = T(
                    "Добавляйте сюда нужные вам сайты по одному домену в строке. Файлы *-user.txt сохраняются при обновлении zapret. Не оставляйте файл пустым.",
                    "Add custom websites here, one domain per line. *-user.txt files are preserved across zapret updates. Never leave empty.");
                return;
            }
            if (lower == "list-exclude-user.txt")
            {
                title = T("Мои исключения доменов (list-exclude-user)", "My excluded domains (list-exclude-user)");
                body = T(
                    "Добавьте домен сюда, если сайт перестал нормально открываться при включённом обходе.",
                    "Add a domain here if a site breaks while bypass is active.");
                return;
            }
            if (lower == "ipset-exclude-user.txt")
            {
                title = T("Мои исключения IP (ipset-exclude-user)", "My excluded IPs (ipset-exclude-user)");
                body = T(
                    "IP-адреса и подсети (CIDR), которые движок не будет перехватывать.",
                    "IP addresses and subnets (CIDR) excluded from packet interception.");
                return;
            }
            if (lower == "list-general.txt")
            {
                title = T("Основные домены (list-general)", "Main domains (list-general)");
                body = T(
                    "Базовый список сервисов (Discord, YouTube и др.), трафик которых обрабатывается выбранной ALT-стратегией.",
                    "Core service domains (Discord, YouTube, etc.) routed through the active ALT strategy.");
                return;
            }
            if (lower == "list-google.txt")
            {
                title = T("Google / YouTube (list-google)", "Google / YouTube (list-google)");
                body = T(
                    "Домены Google и YouTube (включая googlevideo.com) для обхода замедления и блокировок.",
                    "Google and YouTube domains (including googlevideo.com) for throttling bypass.");
                return;
            }
            if (lower == "list-exclude.txt")
            {
                title = T("Исключения доменов (list-exclude)", "Excluded domains (list-exclude)");
                body = T(
                    "Стандартные исключения — домены, трафик которых всегда идёт напрямую без модификации.",
                    "Default exclusions — domains whose traffic always passes through untouched.");
                return;
            }
            if (lower == "ipset-all.txt")
            {
                title = T("IP-адреса обхода (ipset-all)", "Bypass IPs (ipset-all)");
                body = T(
                    "Резервный список IP-диапазонов заблокированных сервисов для фильтрации на сетевом уровне (IPSet Filter).",
                    "Fallback IP ranges for network-level filtering (IPSet Filter).");
                return;
            }
            if (lower == "ipset-exclude.txt")
            {
                title = T("Исключения IP (ipset-exclude)", "Excluded IPs (ipset-exclude)");
                body = T(
                    "Базовые IP-исключения, которые не обрабатываются фильтром.",
                    "Default IP exclusions bypassed by the packet filter.");
                return;
            }

            title = fallbackDisplay ?? fileName;
            body = T(
                "Текстовый список фильтрации из папки lists (по одному домену или IP-адресу в строке).",
                "Plain-text filter list from the lists folder (one domain or IP per line).");
        }

        // Extended themes, Beta Wardrobe & Version footer
        public static string ThemeAbyss { get { return T("Океан", "Abyss"); } }
        public static string ThemeEmber { get { return T("Бронза", "Ember"); } }

        public static string WardrobeCardTitle { get { return T("Гардероб призрака", "Ghost Wardrobe"); } }
        public static string WardrobeBetaTag { get { return "BETA"; } }
        public static string WardrobeExclusiveTag { get { return "EXCLUSIVE"; } }
        public static string WardrobeGitHubSubtitle { get { return T("Особая шапка \u00B7 GitHub Edition", "Special hat \u00B7 GitHub Edition"); } }

        public static string WardrobeUnlockedCount(int unlocked, int total)
        {
            return string.Format("{0}/{1}", unlocked, total);
        }

        public static string CosmeticName(GhostCosmeticId id)
        {
            switch (id)
            {
                case GhostCosmeticId.Horns: return T("Рожки", "Horns");
                case GhostCosmeticId.Halo: return T("Нимб", "Halo");
                case GhostCosmeticId.Bucket: return T("Ведро", "Bucket");
                case GhostCosmeticId.Banana: return T("Банан", "Banana");
                case GhostCosmeticId.Cone: return T("Конус", "Cone");
                case GhostCosmeticId.StrawHat: return "Luffy Hat";
                case GhostCosmeticId.Duck: return T("Уточка", "Duck");
                case GhostCosmeticId.GitHub: return "GitHub";
                default: return T("Обычный", "None");
            }
        }

        public static string MysteryHatTitle { get { return "???"; } }
        public static string MysteryHatBody { get { return "???"; } }

        public static void CosmeticTooltip(GhostCosmeticId id, bool unlocked, int totalUsageSec, out string title, out string body)
        {
            string name = CosmeticName(id);
            if (unlocked)
            {
                title = name + T(" — открыто", " — unlocked");
                switch (id)
                {
                    case GhostCosmeticId.Horns:
                        body = T("Миниатюрные дьявольские рожки. Нажмите, чтобы надеть.", "Compact devil horns. Click to equip.");
                        return;
                    case GhostCosmeticId.Halo:
                        body = T("Награда за первый запуск обхода Zapret. Нажмите, чтобы надеть.", "Reward for your first Zapret bypass launch. Click to equip.");
                        return;
                    case GhostCosmeticId.Bucket:
                        body = T("Металлическое ведёрко с дужкой. Нажмите, чтобы надеть.", "Galvanized bucket with chin handle. Click to equip.");
                        return;
                    case GhostCosmeticId.Banana:
                        body = T("Банановая кожура на макушке. Нажмите, чтобы надеть.", "Banana peel hat. Click to equip.");
                        return;
                    case GhostCosmeticId.Cone:
                        body = T("Дорожный конус с полосками. Нажмите, чтобы надеть.", "Striped traffic cone. Click to equip.");
                        return;
                    case GhostCosmeticId.StrawHat:
                        body = T("Знаменитая соломенная шляпа Луффи из One Piece с красной лентой. Нажмите, чтобы надеть.", "Luffy's iconic straw hat from One Piece with a red band. Click to equip.");
                        return;
                    case GhostCosmeticId.Duck:
                        body = T("Бесплатная стартовая шапка — резиновая уточка на голове. Нажмите, чтобы надеть.", "Free starter hat — cute rubber ducky perched on top. Click to equip.");
                        return;
                    case GhostCosmeticId.GitHub:
                        title = "GitHub Cap \u2014 " + T("эксклюзив", "exclusive");
                        body = T("Эксклюзивная кепка разработчика с эмблемой GitHub и голографическим козырьком. Нажмите, чтобы надеть.", "Exclusive developer snapback cap with glowing GitHub emblem and holographic visor. Click to equip.");
                        return;
                    default:
                        body = T("Классический облик призрака без аксессуаров.", "Classic ghost look without accessories.");
                        return;
                }
            }

            title = name + T(" — закрыто", " — locked");
            switch (id)
            {
                case GhostCosmeticId.Halo:
                    body = T("Достижение «Первый запуск»: включите основной обход Zapret 1 раз.", "Achievement \"First Launch\": enable main Zapret bypass once.");
                    return;
                case GhostCosmeticId.Horns:
                    body = T("Достижение «Свой стиль»: настройте свою тему или сохраните пресет в Конструкторе темы.", "Achievement \"Custom Style\": customize your theme or save a preset in Theme Studio.");
                    return;
                case GhostCosmeticId.Bucket:
                    body = T("Достижение «Телеграм на связи»: включите независимый Telegram прокси 1 раз.", "Achievement \"Telegram Online\": enable standalone Telegram proxy once.");
                    return;
                case GhostCosmeticId.Banana:
                    body = T("Достижение «Крути барабан»: переключите стратегию на колесе ALT 3 раза.", "Achievement \"Spin the Wheel\": switch ALT strategies on the dial 3 times.");
                    return;
                case GhostCosmeticId.Cone:
                    body = T("Достижение «Дорожные работы»: откройте редактор списков (lists) в настройках.", "Achievement \"Road Work\": open the Lists editor in Settings.");
                    return;
                case GhostCosmeticId.StrawHat:
                    body = T("Достижение «Выход в Гранд Лайн»: получите зелёные индикаторы Discord и YouTube одновременно.", "Achievement \"Into the Grand Line\": get both Discord and YouTube indicators green at the same time.");
                    return;
                case GhostCosmeticId.GitHub:
                    title = "GitHub Cap" + T(" — закрыто", " — locked");
                    body = T("Достижение «Open Source»: откройте ссылку на GitHub внизу приложения или нажмите «Обновления».", "Achievement \"Open Source\": click a GitHub link in the footer or click \"Updates\".");
                    return;
                default:
                    body = T("Доступно по умолчанию.", "Available by default.");
                    return;
            }
        }

        public static string AchievementUnlockedTitle { get { return T("Новое достижение!", "Achievement unlocked!"); } }

        public static string AchievementUnlockedBody(GhostCosmeticId reward)
        {
            return string.Format(
                T("Открыт предмет «{0}» для призрака — выберите его в Настройках → Гардероб.", "Unlocked \"{0}\" for your ghost — equip it in Settings → Wardrobe."),
                CosmeticName(reward));
        }

        public static string SettingsVersionText(string appVer, string zapretVer)
        {
            if (string.IsNullOrEmpty(zapretVer))
                return string.Format("WISP v{0}", appVer);
            return string.Format("v{0} \u00B7 zapret {1}", appVer, zapretVer);
        }
    }
}
