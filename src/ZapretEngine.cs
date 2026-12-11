using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace ZapretGUI
{
    public class ZapretProfile
    {
        public int Index { get; set; }
        public string DisplayName { get; set; }
        public string ShortCode { get; set; }
        public string Subtitle { get; set; }
        public string FileName { get; set; }
        public string FullPath { get; set; }
        public bool IsNotRecommended { get; set; }

        public override string ToString()
        {
            return DisplayName;
        }
    }

    public class ZapretSettings
    {
        public int SelectedProfile { get; set; }
        public string ZapretDir { get; set; }
        public bool IsLightTheme { get; set; }
        public string ThemeName { get; set; }
        public bool IsEnglish { get; set; }
        public bool SoundEnabled { get; set; }
        public string TgProxySecret { get; set; }
        public string EquippedCosmetic { get; set; }
        public int TotalUsageSec { get; set; }
        public string Achievements { get; set; }
        public string CustomBg { get; set; }
        public string CustomSurface { get; set; }
        public string CustomOffNeon { get; set; }
        public string CustomOnNeon { get; set; }
        public WispNamedPreset[] SavedPresets { get; set; }
        public string AppRepo { get; set; }

        public ZapretSettings()
        {
            SelectedProfile = 1;
            ZapretDir = string.Empty;
            IsLightTheme = false;
            ThemeName = "classic";
            IsEnglish = false;
            SoundEnabled = true;
            TgProxySecret = string.Empty;
            EquippedCosmetic = "none";
            TotalUsageSec = 0;
            Achievements = string.Empty;
            WispCustomPalette def = WispCustomPalette.CreateDefault();
            CustomBg = WispCustomPalette.ToHex(def.Background);
            CustomSurface = WispCustomPalette.ToHex(def.Surface);
            CustomOffNeon = WispCustomPalette.ToHex(def.OfflineNeon);
            CustomOnNeon = WispCustomPalette.ToHex(def.OnlineNeon);
            SavedPresets = new WispNamedPreset[4];
            AppRepo = string.Empty;
        }
    }

    public class UpdateCheckResult
    {
        public bool Success { get; set; }
        public bool HasUpdate { get; set; }
        public string LocalVersion { get; set; }
        public string RemoteVersion { get; set; }
        public string ReleaseUrl { get; set; }
    }

    public class ZapretListFile
    {
        public string FileName { get; set; }
        public string DisplayName { get; set; }
        public string FullPath { get; set; }
        public bool IsUserList { get; set; }

        public override string ToString()
        {
            return DisplayName;
        }
    }

    public class ServiceProbeResult
    {
        public bool IsReachable { get; set; }
        public int LatencyMs { get; set; }
        public string Endpoint { get; set; }
    }

    public class GameFilterConfig
    {
        public string Mode { get; set; }
        public string GameFilter { get; set; }
        public string GameFilterTCP { get; set; }
        public string GameFilterUDP { get; set; }
    }

    public class YoutubeWSConfig
    {
        public string Mode { get; set; }
        public string Options { get; set; }
        public string Profile { get; set; }
    }

    public class ZapretEngine : IDisposable
    {
        private readonly object _sync = new object();
        private readonly List<string> _outputLines = new List<string>();
        private const int MaxOutputLines = 40;

        private Process _process;
        private bool _tcpTimestampsChecked;
        private bool _intentionalStop;

        public event EventHandler ProcessExitedUnexpectedly;

        public string ZapretRoot { get; private set; }
        public List<ZapretProfile> Profiles { get; private set; }
        public ZapretProfile ActiveProfile { get; private set; }

        public ZapretEngine(string zapretRoot)
        {
            ZapretRoot = zapretRoot;
            Profiles = DiscoverAltProfiles(zapretRoot);
        }

        public void ReloadProfiles()
        {
            Profiles = DiscoverAltProfiles(ZapretRoot);
        }

        public static string SettingsFilePath
        {
            get
            {
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wisp.ini");
            }
        }

        private static string LegacySettingsFilePath
        {
            get
            {
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "zapret_gui.ini");
            }
        }

        private static string FallbackSettingsFilePath
        {
            get
            {
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(Path.Combine(localApp, "WISP"), "wisp.ini");
            }
        }

        public static bool IsValidZapretRoot(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            try
            {
                string winws2Path = Path.Combine(Path.Combine(path, "bin"), "winws2.exe");
                return File.Exists(winws2Path);
            }
            catch
            {
                return false;
            }
        }

        public static string ResolveZapretRoot()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            string coreDir = Path.Combine(baseDir, "core");
            if (IsValidZapretRoot(coreDir))
            {
                return coreDir;
            }
            if (IsValidZapretRoot(baseDir))
            {
                return baseDir;
            }

            try
            {
                DirectoryInfo parent = Directory.GetParent(baseDir);
                if (parent != null && IsValidZapretRoot(parent.FullName))
                {
                    return parent.FullName;
                }
            }
            catch
            {
            }

            ZapretSettings settings = LoadSettings();
            if (!string.IsNullOrEmpty(settings.ZapretDir) && IsValidZapretRoot(settings.ZapretDir))
            {
                return settings.ZapretDir;
            }

            return null;
        }

        public static ZapretSettings LoadSettings()
        {
            ZapretSettings settings = new ZapretSettings();
            string path = SettingsFilePath;
            if (!File.Exists(path))
            {
                path = LegacySettingsFilePath;
                if (!File.Exists(path))
                {
                    path = FallbackSettingsFilePath;
                    if (!File.Exists(path))
                    {
                        return settings;
                    }
                }
            }

            try
            {
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";"))
                    {
                        continue;
                    }

                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                    {
                        continue;
                    }

                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();

                    if (string.Equals(key, "SelectedProfile", StringComparison.OrdinalIgnoreCase))
                    {
                        int parsed;
                        if (int.TryParse(val, out parsed) && parsed >= 1)
                        {
                            settings.SelectedProfile = parsed;
                        }
                    }
                    else if (string.Equals(key, "ZapretDir", StringComparison.OrdinalIgnoreCase))
                    {
                        settings.ZapretDir = val;
                    }
                    else if (string.Equals(key, "Theme", StringComparison.OrdinalIgnoreCase))
                    {
                        WispThemeId tid = UiTheme.ParseThemeName(val);
                        settings.ThemeName = UiTheme.ToThemeName(tid);
                        settings.IsLightTheme = false;
                    }
                    else if (string.Equals(key, "CustomBg", StringComparison.OrdinalIgnoreCase))
                    {
                        settings.CustomBg = WispCustomPalette.ToHex(WispCustomPalette.ParseHex(val, WispCustomPalette.CreateDefault().Background));
                    }
                    else if (string.Equals(key, "CustomSurface", StringComparison.OrdinalIgnoreCase))
                    {
                        settings.CustomSurface = WispCustomPalette.ToHex(WispCustomPalette.ParseHex(val, WispCustomPalette.CreateDefault().Surface));
                    }
                    else if (string.Equals(key, "CustomOffNeon", StringComparison.OrdinalIgnoreCase))
                    {
                        settings.CustomOffNeon = WispCustomPalette.ToHex(WispCustomPalette.ParseHex(val, WispCustomPalette.CreateDefault().OfflineNeon));
                    }
                    else if (string.Equals(key, "CustomOnNeon", StringComparison.OrdinalIgnoreCase))
                    {
                        settings.CustomOnNeon = WispCustomPalette.ToHex(WispCustomPalette.ParseHex(val, WispCustomPalette.CreateDefault().OnlineNeon));
                    }
                    else if (string.Equals(key, "Language", StringComparison.OrdinalIgnoreCase))
                    {
                        settings.IsEnglish = string.Equals(val, "en", StringComparison.OrdinalIgnoreCase);
                    }
                    else if (string.Equals(key, "Sound", StringComparison.OrdinalIgnoreCase))
                    {
                        settings.SoundEnabled = !string.Equals(val, "off", StringComparison.OrdinalIgnoreCase) &&
                                                !string.Equals(val, "false", StringComparison.OrdinalIgnoreCase) &&
                                                val != "0";
                    }
                    else if (string.Equals(key, "TgProxySecret", StringComparison.OrdinalIgnoreCase))
                    {
                        if (TgWsProxyServer.IsValidSecretHex(val))
                        {
                            settings.TgProxySecret = val.ToLowerInvariant();
                        }
                    }
                    else if (string.Equals(key, "EquippedCosmetic", StringComparison.OrdinalIgnoreCase))
                    {
                        settings.EquippedCosmetic = WispProgressState.ToKey(WispProgressState.ParseCosmeticKey(val));
                    }
                    else if (string.Equals(key, "TotalUsageSec", StringComparison.OrdinalIgnoreCase))
                    {
                        int sec;
                        if (int.TryParse(val, out sec) && sec >= 0)
                        {
                            settings.TotalUsageSec = sec;
                        }
                    }
                    else if (string.Equals(key, "Achievements", StringComparison.OrdinalIgnoreCase))
                    {
                        settings.Achievements = val;
                    }
                    else if (string.Equals(key, "AppRepo", StringComparison.OrdinalIgnoreCase))
                    {
                        if (WispUpdater.IsValidRepoSlug(val))
                        {
                            settings.AppRepo = val.Trim();
                        }
                    }
                    else if (key.StartsWith("CustomPreset", StringComparison.OrdinalIgnoreCase))
                    {
                        int slotIdx;
                        if (int.TryParse(key.Substring("CustomPreset".Length), out slotIdx) && slotIdx >= 0 && slotIdx < 4)
                        {
                            WispNamedPreset parsed = WispNamedPreset.Deserialize(val);
                            if (parsed != null)
                            {
                                settings.SavedPresets[slotIdx] = parsed;
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            return settings;
        }

        public static void SaveSettings(ZapretSettings settings)
        {
            if (settings == null)
            {
                return;
            }

            StringBuilder sb = new StringBuilder();
            string themeOut = !string.IsNullOrEmpty(settings.ThemeName)
                ? UiTheme.ToThemeName(UiTheme.ParseThemeName(settings.ThemeName))
                : (settings.IsLightTheme ? "light" : "dark");
            sb.AppendLine(string.Format("SelectedProfile={0}", settings.SelectedProfile));
            sb.AppendLine(string.Format("Theme={0}", themeOut));
            sb.AppendLine(string.Format("Language={0}", settings.IsEnglish ? "en" : "ru"));
            sb.AppendLine(string.Format("Sound={0}", settings.SoundEnabled ? "on" : "off"));
            sb.AppendLine(string.Format("EquippedCosmetic={0}", string.IsNullOrEmpty(settings.EquippedCosmetic) ? "none" : settings.EquippedCosmetic));
            sb.AppendLine(string.Format("TotalUsageSec={0}", settings.TotalUsageSec));
            if (!string.IsNullOrEmpty(settings.CustomBg)) sb.AppendLine(string.Format("CustomBg={0}", settings.CustomBg));
            if (!string.IsNullOrEmpty(settings.CustomSurface)) sb.AppendLine(string.Format("CustomSurface={0}", settings.CustomSurface));
            if (!string.IsNullOrEmpty(settings.CustomOffNeon)) sb.AppendLine(string.Format("CustomOffNeon={0}", settings.CustomOffNeon));
            if (!string.IsNullOrEmpty(settings.CustomOnNeon)) sb.AppendLine(string.Format("CustomOnNeon={0}", settings.CustomOnNeon));
            if (settings.SavedPresets != null)
            {
                for (int i = 0; i < Math.Min(4, settings.SavedPresets.Length); i++)
                {
                    if (settings.SavedPresets[i] != null)
                    {
                        sb.AppendLine(string.Format("CustomPreset{0}={1}", i, settings.SavedPresets[i].Serialize()));
                    }
                }
            }
            if (!string.IsNullOrEmpty(settings.AppRepo) && WispUpdater.IsValidRepoSlug(settings.AppRepo))
            {
                sb.AppendLine(string.Format("AppRepo={0}", settings.AppRepo.Trim()));
            }
            if (!string.IsNullOrEmpty(settings.Achievements))
            {
                sb.AppendLine(string.Format("Achievements={0}", settings.Achievements));
            }
            if (TgWsProxyServer.IsValidSecretHex(settings.TgProxySecret))
            {
                sb.AppendLine(string.Format("TgProxySecret={0}", settings.TgProxySecret.ToLowerInvariant()));
            }
            if (!string.IsNullOrEmpty(settings.ZapretDir))
            {
                sb.AppendLine(string.Format("ZapretDir={0}", settings.ZapretDir));
            }
            string payload = sb.ToString();
            UTF8Encoding utf8 = new UTF8Encoding(false);

            try
            {
                File.WriteAllText(SettingsFilePath, payload, utf8);
                return;
            }
            catch
            {
            }

            try
            {
                string fbPath = FallbackSettingsFilePath;
                string fbDir = Path.GetDirectoryName(fbPath);
                if (!string.IsNullOrEmpty(fbDir) && !Directory.Exists(fbDir))
                {
                    Directory.CreateDirectory(fbDir);
                }
                File.WriteAllText(fbPath, payload, utf8);
            }
            catch
            {
            }
        }

        public static List<ZapretProfile> DiscoverAltProfiles(string zapretRoot)
        {
            List<ZapretProfile> list = new List<ZapretProfile>();
            if (string.IsNullOrEmpty(zapretRoot) || !Directory.Exists(zapretRoot))
            {
                return list;
            }

            string profilesSub = Path.Combine(zapretRoot, "profiles");
            string searchDir = Directory.Exists(profilesSub) ? profilesSub : zapretRoot;

            Regex rxCompact = new Regex(@"^ALT0*(\d+)\.bat$", RegexOptions.IgnoreCase);
            Regex rxLegacy = new Regex(@"^general \(ALT(\d*)\)\.bat$", RegexOptions.IgnoreCase);
            string[] files = Directory.GetFiles(searchDir, "*.bat", SearchOption.TopDirectoryOnly);

            for (int i = 0; i < files.Length; i++)
            {
                string fullPath = files[i];
                string fileName = Path.GetFileName(fullPath);
                int index = 1;
                Match mc = rxCompact.Match(fileName);
                if (mc.Success)
                {
                    if (!int.TryParse(mc.Groups[1].Value, out index)) continue;
                }
                else
                {
                    Match m = rxLegacy.Match(fileName);
                    if (!m.Success) continue;
                    string numGroup = m.Groups[1].Value;
                    if (!string.IsNullOrEmpty(numGroup))
                    {
                        if (!int.TryParse(numGroup, out index)) continue;
                    }
                }

                ZapretProfile profile = new ZapretProfile();
                profile.Index = index;
                profile.DisplayName = string.Format("ALT {0}", index);
                profile.ShortCode = string.Format("{0:00}", index);
                profile.Subtitle = string.Format("General \u00B7 Режим {0}", index);
                profile.FileName = fileName;
                profile.FullPath = fullPath;
                profile.IsNotRecommended = false;
                list.Add(profile);
            }

            list.Sort(delegate(ZapretProfile a, ZapretProfile b)
            {
                return a.Index.CompareTo(b.Index);
            });

            return list;
        }

        public void EnsureUserLists()
        {
            string listsDir = Path.Combine(ZapretRoot, "lists");
            try
            {
                if (!Directory.Exists(listsDir))
                {
                    Directory.CreateDirectory(listsDir);
                }

                string ipsetExcludeUser = Path.Combine(listsDir, "ipset-exclude-user.txt");
                if (!File.Exists(ipsetExcludeUser))
                {
                    File.WriteAllText(ipsetExcludeUser, "203.0.113.113/32" + Environment.NewLine, new UTF8Encoding(false));
                }

                string listGeneralUser = Path.Combine(listsDir, "list-general-user.txt");
                if (!File.Exists(listGeneralUser))
                {
                    File.WriteAllText(
                        listGeneralUser,
                        "# Never leave this file empty" + Environment.NewLine + "domain.example.abc" + Environment.NewLine,
                        new UTF8Encoding(false));
                }

                string listExcludeUser = Path.Combine(listsDir, "list-exclude-user.txt");
                if (!File.Exists(listExcludeUser))
                {
                    File.WriteAllText(listExcludeUser, "domain.example.abc" + Environment.NewLine, new UTF8Encoding(false));
                }
            }
            catch
            {
            }
        }

        public GameFilterConfig LoadGameFilter()
        {
            GameFilterConfig cfg = new GameFilterConfig();
            cfg.Mode = "disabled";
            cfg.GameFilter = "12";
            cfg.GameFilterTCP = "12";
            cfg.GameFilterUDP = "12";

            string tcpRange = "1024-65535";
            string udpRange = "1024-65535";
            string tcpCandidate = null;
            string udpCandidate = null;

            string flagFile = Path.Combine(Path.Combine(ZapretRoot, "utils"), "game_filter.enabled");
            if (!File.Exists(flagFile))
            {
                return cfg;
            }

            try
            {
                string[] lines = File.ReadAllLines(flagFile, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string raw = lines[i].Trim();
                    if (raw.Length == 0)
                    {
                        continue;
                    }

                    int eq = raw.IndexOf('=');
                    string key = eq >= 0 ? raw.Substring(0, eq).Trim() : raw;
                    string val = eq >= 0 ? raw.Substring(eq + 1).Trim() : string.Empty;

                    if (string.Equals(key, "mode", StringComparison.OrdinalIgnoreCase))
                    {
                        cfg.Mode = val;
                    }
                    else if (string.Equals(key, "all", StringComparison.OrdinalIgnoreCase))
                    {
                        cfg.Mode = "all";
                    }
                    else if (string.Equals(key, "udp", StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.IsNullOrEmpty(val))
                        {
                            cfg.Mode = "udp";
                        }
                        else
                        {
                            udpCandidate = val;
                        }
                    }
                    else if (string.Equals(key, "tcp", StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.IsNullOrEmpty(val))
                        {
                            cfg.Mode = "tcp";
                        }
                        else
                        {
                            tcpCandidate = val;
                        }
                    }
                }
            }
            catch
            {
            }

            string validTcp = ValidateGameFilterRange(tcpCandidate);
            if (!string.IsNullOrEmpty(validTcp))
            {
                tcpRange = validTcp;
            }

            string validUdp = ValidateGameFilterRange(udpCandidate);
            if (!string.IsNullOrEmpty(validUdp))
            {
                udpRange = validUdp;
            }

            if (string.Equals(cfg.Mode, "all", StringComparison.OrdinalIgnoreCase))
            {
                cfg.Mode = "all";
                cfg.GameFilter = tcpRange;
                cfg.GameFilterTCP = tcpRange;
                cfg.GameFilterUDP = udpRange;
            }
            else if (string.Equals(cfg.Mode, "tcp", StringComparison.OrdinalIgnoreCase))
            {
                cfg.Mode = "tcp";
                cfg.GameFilter = tcpRange;
                cfg.GameFilterTCP = tcpRange;
                cfg.GameFilterUDP = "12";
            }
            else if (string.Equals(cfg.Mode, "udp", StringComparison.OrdinalIgnoreCase))
            {
                cfg.Mode = "udp";
                cfg.GameFilter = udpRange;
                cfg.GameFilterTCP = "12";
                cfg.GameFilterUDP = udpRange;
            }
            else
            {
                cfg.Mode = "disabled";
                cfg.GameFilter = "12";
                cfg.GameFilterTCP = "12";
                cfg.GameFilterUDP = "12";
            }

            return cfg;
        }

        private static string ValidateGameFilterRange(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return null;
            }

            string cleaned = input.Replace(" ", string.Empty).Trim();
            if (cleaned.Length == 0)
            {
                return null;
            }

            string[] parts = cleaned.Split(',');
            Regex itemRx = new Regex(@"^([1-9][0-9]*)(?:-([1-9][0-9]*))?$");
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                Match m = itemRx.Match(part);
                if (!m.Success)
                {
                    return null;
                }

                string s1 = m.Groups[1].Value;
                string s2 = m.Groups[2].Success ? m.Groups[2].Value : s1;
                if (s1.Length > 5 || s2.Length > 5)
                {
                    return null;
                }

                int p1;
                int p2;
                if (!int.TryParse(s1, out p1) || !int.TryParse(s2, out p2))
                {
                    return null;
                }

                if (p1 < 1 || p1 > 65535 || p2 < 1 || p2 > 65535 || p1 > p2)
                {
                    return null;
                }
            }

            return cleaned;
        }

        public YoutubeWSConfig LoadYoutubeWS()
        {
            string utilsDir = Path.Combine(ZapretRoot, "utils");
            string flagFile = Path.Combine(utilsDir, "youtube_ws.enabled");

            string requestedMode = null;
            if (!File.Exists(flagFile))
            {
                requestedMode = "ws-disorder";
                try
                {
                    if (!Directory.Exists(utilsDir))
                    {
                        Directory.CreateDirectory(utilsDir);
                    }
                    File.WriteAllText(flagFile, "mode=ws-disorder" + Environment.NewLine, new UTF8Encoding(false));
                }
                catch
                {
                }
            }
            else
            {
                try
                {
                    Regex rx = new Regex(@"^mode=([a-z][a-z0-9-]*)$", RegexOptions.IgnoreCase);
                    string[] lines = File.ReadAllLines(flagFile, Encoding.UTF8);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        Match m = rx.Match(lines[i].Trim());
                        if (m.Success)
                        {
                            requestedMode = m.Groups[1].Value;
                        }
                    }
                }
                catch
                {
                }
            }

            string selectedMode = "disabled";
            string actions = string.Empty;
            string extra = string.Empty;

            if (string.Equals(requestedMode, "ws-fake", StringComparison.OrdinalIgnoreCase))
            {
                selectedMode = "ws-fake";
                actions = "--lua-desync=fake:blob=gz:tcp_seq=-10000:tcp_ack=-66000:ip_id=zero:repeats=5 --lua-desync=multidisorder:pos=1,midsld:ip_id=zero";
                extra = "--blob=gz:0x00000000";
            }
            else if (string.Equals(requestedMode, "ws-disorder", StringComparison.OrdinalIgnoreCase))
            {
                selectedMode = "ws-disorder";
                actions = "--lua-desync=multidisorder:pos=1,midsld-1:ip_id=zero";
            }
            else if (string.Equals(requestedMode, "ws-disorder2", StringComparison.OrdinalIgnoreCase))
            {
                selectedMode = "ws-disorder2";
                actions = "--lua-desync=multidisorder:pos=1,sld+2,midsld+2,endhost-3:ip_id=zero";
            }

            YoutubeWSConfig cfg = new YoutubeWSConfig();
            cfg.Mode = selectedMode;
            cfg.Options = string.Empty;
            cfg.Profile = string.Empty;

            if (!string.Equals(selectedMode, "disabled", StringComparison.OrdinalIgnoreCase))
            {
                string opts = "--wf-tcp-empty=1 --ipcache-hostname=1 --lua-init=@\"..\\lua\\wssize-compensate.lua\" --lua-init=@\"..\\lua\\wssize-retry.lua\"";
                if (!string.IsNullOrEmpty(extra))
                {
                    opts = opts + " " + extra;
                }
                cfg.Options = opts;
                cfg.Profile = "--name=GooglevideoWS --filter-tcp=443 --hostlist-domains=googlevideo.com --payload=all --in-range=-s1 --lua-desync=wssize_first_retry --lua-desync=wssize_compensate --in-range=x --lua-desync=wssize:wsize=1:scale=1 --payload=tls_client_hello " + actions + " --new";
            }

            return cfg;
        }

        public string ParseBatArguments(string batPath)
        {
            if (string.IsNullOrEmpty(batPath) || !File.Exists(batPath))
            {
                throw new FileNotFoundException("Файл профиля не найден.", batPath);
            }

            GameFilterConfig gf = LoadGameFilter();
            YoutubeWSConfig yws = LoadYoutubeWS();

            string binDir = Path.Combine(ZapretRoot, "bin") + "\\";
            string listsDir = Path.Combine(ZapretRoot, "lists") + "\\";
            string luaDir = Path.Combine(ZapretRoot, "lua") + "\\";

            string[] lines = File.ReadAllLines(batPath, Encoding.UTF8);
            StringBuilder args = new StringBuilder();
            int capture = 0;

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];

                if (capture == 0)
                {
                    string trimmedStart = line.TrimStart();
                    if (trimmedStart.StartsWith("start ", StringComparison.OrdinalIgnoreCase))
                    {
                        int idx = trimmedStart.IndexOf("winws2.exe\"", StringComparison.OrdinalIgnoreCase);
                        if (idx >= 0)
                        {
                            line = trimmedStart.Substring(idx + "winws2.exe\"".Length);
                            capture = 1;
                        }
                    }
                }

                if (capture == 1)
                {
                    string trimmed = line.Trim();
                    if (trimmed.Length == 0)
                    {
                        continue;
                    }

                    if (trimmed.EndsWith("^"))
                    {
                        trimmed = trimmed.Substring(0, trimmed.Length - 1).Trim();
                    }
                    else
                    {
                        capture = 2;
                    }

                    if (trimmed.Length > 0)
                    {
                        if (args.Length > 0)
                        {
                            args.Append(' ');
                        }
                        args.Append(trimmed);
                    }
                }
                else if (capture == 2)
                {
                    break;
                }
            }

            if (capture != 2)
            {
                throw new InvalidOperationException("Не удалось разобрать параметры winws2.exe из файла: " + Path.GetFileName(batPath));
            }

            string result = args.ToString();
            result = ReplaceIgnoreCase(result, "%BIN%", binDir);
            result = ReplaceIgnoreCase(result, "%LISTS%", listsDir);
            result = ReplaceIgnoreCase(result, "%LUA%", luaDir);
            result = ReplaceIgnoreCase(result, "%GameFilterTCP%", gf.GameFilterTCP);
            result = ReplaceIgnoreCase(result, "%GameFilterUDP%", gf.GameFilterUDP);
            result = ReplaceIgnoreCase(result, "%GameFilter%", gf.GameFilter);
            result = ReplaceIgnoreCase(result, "%YoutubeWSOptions%", yws.Options);
            result = ReplaceIgnoreCase(result, "%YoutubeWSProfile%", yws.Profile);

            return result;
        }

        private static string ReplaceIgnoreCase(string source, string oldValue, string newValue)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(oldValue))
            {
                return source;
            }
            return Regex.Replace(
                source,
                Regex.Escape(oldValue),
                delegate(Match m) { return newValue ?? string.Empty; },
                RegexOptions.IgnoreCase);
        }

        public void EnsureTcpTimestamps()
        {
            if (_tcpTimestampsChecked)
            {
                return;
            }
            _tcpTimestampsChecked = true;

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = Path.Combine(Environment.SystemDirectory, "netsh.exe");
                psi.Arguments = "interface tcp set global timestamps=enabled";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;

                using (Process p = Process.Start(psi))
                {
                    if (p != null)
                    {
                        p.WaitForExit(3000);
                    }
                }
            }
            catch
            {
            }
        }

        public bool IsZapretServiceRunning()
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = Path.Combine(Environment.SystemDirectory, "sc.exe");
                psi.Arguments = "query zapret";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;

                using (Process p = Process.Start(psi))
                {
                    if (p == null)
                    {
                        return false;
                    }
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(3000);
                    return output.IndexOf("RUNNING", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch
            {
                return false;
            }
        }

        public bool IsRunning
        {
            get
            {
                lock (_sync)
                {
                    if (_process == null)
                    {
                        return false;
                    }

                    try
                    {
                        return !_process.HasExited;
                    }
                    catch
                    {
                        return false;
                    }
                }
            }
        }

        public int? ExitCode
        {
            get
            {
                lock (_sync)
                {
                    if (_process == null)
                    {
                        return null;
                    }
                    try
                    {
                        if (_process.HasExited)
                        {
                            return _process.ExitCode;
                        }
                    }
                    catch
                    {
                    }
                    return null;
                }
            }
        }

        public void StartProfile(ZapretProfile profile)
        {
            if (profile == null)
            {
                throw new ArgumentNullException("profile");
            }

            EnsureUserLists();
            EnsureTcpTimestamps();

            string arguments = ParseBatArguments(profile.FullPath);
            string binDir = Path.Combine(ZapretRoot, "bin");
            string exePath = Path.Combine(binDir, "winws2.exe");

            if (!File.Exists(exePath))
            {
                throw new FileNotFoundException("Не найден winws2.exe", exePath);
            }

            Stop(false);

            lock (_sync)
            {
                _intentionalStop = false;
                _outputLines.Clear();
                ActiveProfile = profile;

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = exePath;
                psi.Arguments = arguments;
                psi.WorkingDirectory = binDir;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;

                Process proc = new Process();
                proc.StartInfo = psi;
                proc.EnableRaisingEvents = true;
                proc.OutputDataReceived += OnProcessOutput;
                proc.ErrorDataReceived += OnProcessOutput;
                proc.Exited += OnProcessExited;

                proc.Start();
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
                _process = proc;
            }
        }

        private void OnProcessExited(object sender, EventArgs e)
        {
            bool unexpected = false;
            lock (_sync)
            {
                if (!_intentionalStop && object.ReferenceEquals(sender, _process))
                {
                    unexpected = true;
                }
            }

            if (unexpected)
            {
                EventHandler handler = ProcessExitedUnexpectedly;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }
        }

        private void OnProcessOutput(object sender, DataReceivedEventArgs e)
        {
            if (string.IsNullOrEmpty(e.Data))
            {
                return;
            }

            lock (_sync)
            {
                _outputLines.Add(e.Data);
                if (_outputLines.Count > MaxOutputLines)
                {
                    _outputLines.RemoveAt(0);
                }
            }
        }

        public string GetLastOutput()
        {
            lock (_sync)
            {
                if (_outputLines.Count == 0)
                {
                    return string.Empty;
                }
                return string.Join(Environment.NewLine, _outputLines.ToArray());
            }
        }

        public void Stop(bool stopWinDivert)
        {
            lock (_sync)
            {
                _intentionalStop = true;
                if (_process != null)
                {
                    try
                    {
                        _process.Exited -= OnProcessExited;
                        if (!_process.HasExited)
                        {
                            _process.Kill();
                            _process.WaitForExit(2000);
                        }
                    }
                    catch
                    {
                    }
                    finally
                    {
                        try
                        {
                            _process.OutputDataReceived -= OnProcessOutput;
                            _process.ErrorDataReceived -= OnProcessOutput;
                            _process.Dispose();
                        }
                        catch
                        {
                        }
                        _process = null;
                    }
                }
            }

            KillProcessesByName("winws2");
            KillProcessesByName("winws");

            if (stopWinDivert)
            {
                StopServiceQuietly("WinDivert");
                StopServiceQuietly("WinDivert14");
            }
        }

        private static void KillProcessesByName(string processName)
        {
            try
            {
                Process[] procs = Process.GetProcessesByName(processName);
                for (int i = 0; i < procs.Length; i++)
                {
                    using (Process p = procs[i])
                    {
                        try
                        {
                            if (!p.HasExited)
                            {
                                p.Kill();
                                p.WaitForExit(2000);
                            }
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static void StopServiceQuietly(string serviceName)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = Path.Combine(Environment.SystemDirectory, "sc.exe");
                psi.Arguments = "stop " + serviceName;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;

                using (Process p = Process.Start(psi))
                {
                    if (p != null)
                    {
                        p.WaitForExit(3000);
                    }
                }
            }
            catch
            {
            }
        }

        public string GetLocalZapretVersion()
        {
            try
            {
                string verPath = Path.Combine(ZapretRoot, "version.txt");
                if (File.Exists(verPath))
                {
                    string v = File.ReadAllText(verPath, Encoding.UTF8).Trim();
                    if (!string.IsNullOrEmpty(v)) return v;
                }

                string serviceBat = Path.Combine(ZapretRoot, "service.bat");
                if (File.Exists(serviceBat))
                {
                    string content = File.ReadAllText(serviceBat, Encoding.UTF8);
                    Match m = Regex.Match(content, @"LOCAL_VERSION=([0-9]+(?:\.[0-9]+)*)", RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        return m.Groups[1].Value.Trim();
                    }
                }
            }
            catch
            {
            }
            return "2.0.0";
        }

        public static int CompareVersions(string remote, string local)
        {
            int[] rParts = ParseVersionParts(remote);
            int[] lParts = ParseVersionParts(local);
            int len = Math.Max(rParts.Length, lParts.Length);
            for (int i = 0; i < len; i++)
            {
                int rv = i < rParts.Length ? rParts[i] : 0;
                int lv = i < lParts.Length ? lParts[i] : 0;
                if (rv > lv) return 1;
                if (rv < lv) return -1;
            }
            return 0;
        }

        private static int[] ParseVersionParts(string version)
        {
            if (string.IsNullOrEmpty(version))
            {
                return new int[] { 0 };
            }

            string cleaned = version.Trim();
            if (cleaned.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring(1);
            }
            Match m = Regex.Match(cleaned, @"^([0-9]+(?:\.[0-9]+)*)");
            if (!m.Success)
            {
                return new int[] { 0 };
            }

            string[] tokens = m.Groups[1].Value.Split('.');
            int[] parts = new int[tokens.Length];
            for (int i = 0; i < tokens.Length; i++)
            {
                int num;
                if (int.TryParse(tokens[i], out num))
                {
                    parts[i] = num;
                }
            }
            return parts;
        }

        public static bool IsAllowedReleaseUrl(string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                return false;
            }
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri))
            {
                return false;
            }
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            if (!string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            return uri.AbsolutePath.StartsWith("/Flowseal/zapret-discord-youtube/releases", StringComparison.OrdinalIgnoreCase);
        }

        public bool IsSafeListFilePath(string fullPath)
        {
            if (string.IsNullOrEmpty(ZapretRoot) || string.IsNullOrEmpty(fullPath))
            {
                return false;
            }
            try
            {
                string listsDir = Path.GetFullPath(Path.Combine(ZapretRoot, "lists"));
                if (!listsDir.EndsWith(Path.DirectorySeparatorChar.ToString()))
                {
                    listsDir += Path.DirectorySeparatorChar;
                }
                string candidate = Path.GetFullPath(fullPath);
                if (!candidate.StartsWith(listsDir, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
                return candidate.EndsWith(".txt", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public UpdateCheckResult CheckForZapretUpdate(int timeoutMs)
        {
            string localVer = GetLocalZapretVersion();
            UpdateCheckResult res = new UpdateCheckResult();
            res.LocalVersion = localVer;
            res.RemoteVersion = localVer;
            res.ReleaseUrl = "https://github.com/Flowseal/zapret-discord-youtube/releases/latest";
            res.Success = false;
            res.HasUpdate = false;

            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)3072;
            }
            catch
            {
                try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; } catch { }
            }

            // Primary: GitHub Releases API
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/Flowseal/zapret-discord-youtube/releases/latest");
                req.Method = "GET";
                req.UserAgent = "WISP-App";
                req.Accept = "application/vnd.github+json";
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    Match tagMatch = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                    if (tagMatch.Success)
                    {
                        string tag = tagMatch.Groups[1].Value.Trim();
                        if (tag.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                        {
                            tag = tag.Substring(1);
                        }
                        Match urlMatch = Regex.Match(json, "\"html_url\"\\s*:\\s*\"(https://github\\.com/[^\"]+)\"");
                        if (urlMatch.Success && IsAllowedReleaseUrl(urlMatch.Groups[1].Value))
                        {
                            res.ReleaseUrl = urlMatch.Groups[1].Value;
                        }
                        res.RemoteVersion = tag;
                        res.Success = true;
                        res.HasUpdate = CompareVersions(tag, localVer) > 0;
                        return res;
                    }
                }
            }
            catch
            {
            }

            // Fallback: raw version.txt from repo
            try
            {
                HttpWebRequest req2 = (HttpWebRequest)WebRequest.Create("https://raw.githubusercontent.com/Flowseal/zapret-discord-youtube/main/.service/version.txt");
                req2.Method = "GET";
                req2.UserAgent = "WISP-App";
                req2.Timeout = timeoutMs;
                req2.ReadWriteTimeout = timeoutMs;

                using (HttpWebResponse resp2 = (HttpWebResponse)req2.GetResponse())
                using (StreamReader sr2 = new StreamReader(resp2.GetResponseStream(), Encoding.UTF8))
                {
                    string remoteVer = sr2.ReadToEnd().Trim();
                    if (!string.IsNullOrEmpty(remoteVer))
                    {
                        if (remoteVer.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                        {
                            remoteVer = remoteVer.Substring(1);
                        }
                        res.RemoteVersion = remoteVer;
                        res.Success = true;
                        res.HasUpdate = CompareVersions(remoteVer, localVer) > 0;
                        return res;
                    }
                }
            }
            catch
            {
            }

            return res;
        }

        public List<ZapretListFile> GetListFiles()
        {
            EnsureUserLists();
            List<ZapretListFile> list = new List<ZapretListFile>();
            string listsDir = Path.Combine(ZapretRoot, "lists");
            if (!Directory.Exists(listsDir))
            {
                return list;
            }

            string[] files = Directory.GetFiles(listsDir, "*.txt", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < files.Length; i++)
            {
                string fullPath = files[i];
                string fileName = Path.GetFileName(fullPath);
                string lower = fileName.ToLowerInvariant();
                bool isUser = lower.EndsWith("-user.txt");

                ZapretListFile item = new ZapretListFile();
                item.FileName = fileName;
                item.FullPath = fullPath;
                item.IsUserList = isUser;
                item.DisplayName = GetFriendlyListName(fileName);
                list.Add(item);
            }

            list.Sort(delegate(ZapretListFile a, ZapretListFile b)
            {
                int pa = GetListSortOrder(a.FileName);
                int pb = GetListSortOrder(b.FileName);
                if (pa != pb) return pa.CompareTo(pb);
                return string.Compare(a.FileName, b.FileName, StringComparison.OrdinalIgnoreCase);
            });

            return list;
        }

        private static int GetListSortOrder(string fileName)
        {
            string lower = fileName.ToLowerInvariant();
            if (lower == "list-general-user.txt") return 1;
            if (lower == "list-exclude-user.txt") return 2;
            if (lower == "ipset-exclude-user.txt") return 3;
            if (lower == "list-general.txt") return 4;
            if (lower == "list-google.txt") return 5;
            if (lower == "list-exclude.txt") return 6;
            if (lower == "ipset-all.txt") return 7;
            if (lower == "ipset-exclude.txt") return 8;
            return lower.EndsWith("-user.txt") ? 9 : 10;
        }

        private static string GetFriendlyListName(string fileName)
        {
            return WispStrings.GetFriendlyListName(fileName);
        }

        public static void RefreshListDisplayNames(List<ZapretListFile> files)
        {
            if (files == null) return;
            for (int i = 0; i < files.Count; i++)
            {
                files[i].DisplayName = WispStrings.GetFriendlyListName(files[i].FileName);
            }
        }

        public string ReadListFile(string fullPath)
        {
            if (!IsSafeListFilePath(fullPath) || !File.Exists(fullPath))
            {
                return string.Empty;
            }
            return File.ReadAllText(fullPath, Encoding.UTF8);
        }

        public void WriteListFile(string fullPath, string content)
        {
            if (string.IsNullOrEmpty(fullPath))
            {
                throw new ArgumentNullException("fullPath");
            }
            if (!IsSafeListFilePath(fullPath))
            {
                throw new UnauthorizedAccessException("Недопустимый путь к файлу списка.");
            }
            string normalized = (content ?? string.Empty).Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
            File.WriteAllText(fullPath, normalized, new UTF8Encoding(false));
        }

        public static ServiceProbeResult ProbeDiscord(int timeoutMs)
        {
            return ProbeService(new string[]
            {
                "https://discord.com",
                "https://gateway.discord.gg"
            }, timeoutMs);
        }

        public static ServiceProbeResult ProbeYouTube(int timeoutMs)
        {
            return ProbeService(new string[]
            {
                "https://www.youtube.com",
                "https://i.ytimg.com"
            }, timeoutMs);
        }

        public static ServiceProbeResult ProbeService(string[] urls, int timeoutMs)
        {
            ServiceProbeResult result = new ServiceProbeResult();
            result.IsReachable = false;
            result.LatencyMs = 0;
            result.Endpoint = string.Empty;

            if (urls == null || urls.Length == 0)
            {
                return result;
            }

            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)3072;
            }
            catch
            {
                try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; } catch { }
            }

            for (int i = 0; i < urls.Length; i++)
            {
                string url = urls[i];
                Stopwatch sw = Stopwatch.StartNew();
                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "HEAD";
                    req.AllowAutoRedirect = false;
                    req.KeepAlive = false;
                    req.UserAgent = "Mozilla/5.0";
                    req.Timeout = timeoutMs;
                    req.ReadWriteTimeout = timeoutMs;

                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    {
                        sw.Stop();
                        result.IsReachable = true;
                        result.LatencyMs = (int)Math.Max(1, sw.ElapsedMilliseconds);
                        result.Endpoint = url;
                        return result;
                    }
                }
                catch (WebException wex)
                {
                    sw.Stop();
                    if (wex.Response != null)
                    {
                        try { wex.Response.Close(); } catch { }
                        result.IsReachable = true;
                        result.LatencyMs = (int)Math.Max(1, sw.ElapsedMilliseconds);
                        result.Endpoint = url;
                        return result;
                    }
                }
                catch
                {
                }
            }

            return result;
        }

        public void Dispose()
        {
            Stop(true);
        }
    }
}
