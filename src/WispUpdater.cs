using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

[assembly: AssemblyVersion("1.0.1.0")]
[assembly: AssemblyFileVersion("1.0.1.0")]

namespace ZapretGUI
{
    public enum UpdateComponentKind
    {
        WispApp = 0,
        ZapretCore = 1,
        TgWsProxy = 2
    }

    public enum UpdateCheckStatus
    {
        UpToDate = 0,
        UpdateAvailable = 1,
        Offline = 2,
        NotPublished = 3
    }

    public class ComponentUpdateInfo
    {
        public UpdateComponentKind Kind { get; set; }
        public string RepoSlug { get; set; }
        public string LocalVersion { get; set; }
        public string RemoteVersion { get; set; }
        public string ReleaseUrl { get; set; }
        public string AssetDownloadUrl { get; set; }
        public string AssetFileName { get; set; }
        public UpdateCheckStatus Status { get; set; }

        public bool HasUpdate
        {
            get { return Status == UpdateCheckStatus.UpdateAvailable; }
        }
    }

    public class MultiUpdateReport
    {
        public ComponentUpdateInfo Wisp { get; set; }
        public ComponentUpdateInfo Zapret { get; set; }
        public ComponentUpdateInfo TgWs { get; set; }
        public DateTime CheckedUtc { get; set; }

        public bool HasAnyUpdate
        {
            get
            {
                return (Wisp != null && Wisp.HasUpdate) ||
                       (Zapret != null && Zapret.HasUpdate) ||
                       (TgWs != null && TgWs.HasUpdate);
            }
        }

        public bool HasDownloadableAutoUpdate
        {
            get
            {
                return (Wisp != null && Wisp.HasUpdate && !string.IsNullOrEmpty(Wisp.AssetDownloadUrl)) ||
                       (Zapret != null && Zapret.HasUpdate && !string.IsNullOrEmpty(Zapret.AssetDownloadUrl));
            }
        }
    }

    public static class WispUpdater
    {
        public const string AppVersion = "1.0.1";
        public const string DefaultAppRepo = "etozhepizza/wisp-youtube-discord-telegram";
        public const string ZapretRepo = "Flowseal/zapret-discord-youtube";
        public const string TgWsRepo = "Flowseal/tg-ws-proxy";
        public const string EmbeddedTgWsVersion = "1.12.0";

        private const long MaxDownloadBytes = 80L * 1024L * 1024L;
        private static readonly Regex RepoSlugRegex = new Regex(@"^[A-Za-z0-9_.-]{1,40}/[A-Za-z0-9_.-]{1,64}$");

        public static bool IsValidRepoSlug(string slug)
        {
            if (string.IsNullOrEmpty(slug)) return false;
            return RepoSlugRegex.IsMatch(slug.Trim());
        }

        public static string ResolveAppRepo(ZapretSettings settings)
        {
            if (settings != null && IsValidRepoSlug(settings.AppRepo))
            {
                return settings.AppRepo.Trim();
            }
            return DefaultAppRepo;
        }

        public static bool IsAllowedRepoReleaseUrl(string url, string repoSlug)
        {
            if (string.IsNullOrEmpty(url) || !IsValidRepoSlug(repoSlug)) return false;
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri)) return false;
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
            if (!string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase)) return false;
            string expectedPrefix = "/" + repoSlug.Trim() + "/releases";
            return uri.AbsolutePath.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsAllowedAssetUrl(string url, string repoSlug)
        {
            if (string.IsNullOrEmpty(url) || !IsValidRepoSlug(repoSlug)) return false;
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri)) return false;
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;

            string host = uri.Host.ToLowerInvariant();
            if (host == "github.com")
            {
                string prefix = "/" + repoSlug.Trim() + "/releases/download/";
                return uri.AbsolutePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
            }
            if (host == "objects.githubusercontent.com" ||
                host == "release-assets.githubusercontent.com" ||
                host.EndsWith(".githubusercontent.com"))
            {
                return true;
            }
            return false;
        }

        public static bool IsSafeZipEntryDestination(string extractRootFull, string targetFull)
        {
            if (string.IsNullOrEmpty(extractRootFull) || string.IsNullOrEmpty(targetFull)) return false;
            try
            {
                string root = Path.GetFullPath(extractRootFull);
                if (!root.EndsWith(Path.DirectorySeparatorChar.ToString()))
                {
                    root += Path.DirectorySeparatorChar;
                }
                string dest = Path.GetFullPath(targetFull);
                return dest.StartsWith(root, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static void EnsureTls12()
        {
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)3072;
            }
            catch
            {
                try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; } catch { }
            }
        }

        public static MultiUpdateReport CheckAllUpdates(ZapretEngine engine, ZapretSettings settings, int timeoutMs)
        {
            EnsureTls12();

            string appRepo = ResolveAppRepo(settings);
            string localZapretVer = (engine != null) ? engine.GetLocalZapretVersion() : "2.0.0";

            ComponentUpdateInfo wispInfo = null;
            ComponentUpdateInfo zapretInfo = null;
            ComponentUpdateInfo tgwsInfo = null;

            int remaining = 3;
            using (ManualResetEvent done = new ManualResetEvent(false))
            {
                ThreadPool.QueueUserWorkItem(delegate(object s)
                {
                    try
                    {
                        wispInfo = CheckGitHubRelease(UpdateComponentKind.WispApp, appRepo, AppVersion, null, SelectWispAsset, timeoutMs);
                    }
                    catch
                    {
                        wispInfo = CreateFallbackInfo(UpdateComponentKind.WispApp, appRepo, AppVersion, UpdateCheckStatus.Offline);
                    }
                    finally
                    {
                        if (Interlocked.Decrement(ref remaining) == 0) done.Set();
                    }
                });

                ThreadPool.QueueUserWorkItem(delegate(object s)
                {
                    try
                    {
                        zapretInfo = CheckGitHubRelease(
                            UpdateComponentKind.ZapretCore,
                            ZapretRepo,
                            localZapretVer,
                            "https://raw.githubusercontent.com/Flowseal/zapret-discord-youtube/main/.service/version.txt",
                            SelectZapretAsset,
                            timeoutMs);
                    }
                    catch
                    {
                        zapretInfo = CreateFallbackInfo(UpdateComponentKind.ZapretCore, ZapretRepo, localZapretVer, UpdateCheckStatus.Offline);
                    }
                    finally
                    {
                        if (Interlocked.Decrement(ref remaining) == 0) done.Set();
                    }
                });

                ThreadPool.QueueUserWorkItem(delegate(object s)
                {
                    try
                    {
                        tgwsInfo = CheckGitHubRelease(UpdateComponentKind.TgWsProxy, TgWsRepo, EmbeddedTgWsVersion, null, null, timeoutMs);
                    }
                    catch
                    {
                        tgwsInfo = CreateFallbackInfo(UpdateComponentKind.TgWsProxy, TgWsRepo, EmbeddedTgWsVersion, UpdateCheckStatus.Offline);
                    }
                    finally
                    {
                        if (Interlocked.Decrement(ref remaining) == 0) done.Set();
                    }
                });

                done.WaitOne(timeoutMs + 1500);
            }

            if (wispInfo == null) wispInfo = CreateFallbackInfo(UpdateComponentKind.WispApp, appRepo, AppVersion, UpdateCheckStatus.Offline);
            if (zapretInfo == null) zapretInfo = CreateFallbackInfo(UpdateComponentKind.ZapretCore, ZapretRepo, localZapretVer, UpdateCheckStatus.Offline);
            if (tgwsInfo == null) tgwsInfo = CreateFallbackInfo(UpdateComponentKind.TgWsProxy, TgWsRepo, EmbeddedTgWsVersion, UpdateCheckStatus.Offline);

            MultiUpdateReport report = new MultiUpdateReport();
            report.Wisp = wispInfo;
            report.Zapret = zapretInfo;
            report.TgWs = tgwsInfo;
            report.CheckedUtc = DateTime.UtcNow;
            return report;
        }

        private static ComponentUpdateInfo CreateFallbackInfo(UpdateComponentKind kind, string repoSlug, string localVer, UpdateCheckStatus status)
        {
            ComponentUpdateInfo info = new ComponentUpdateInfo();
            info.Kind = kind;
            info.RepoSlug = repoSlug;
            info.LocalVersion = localVer;
            info.RemoteVersion = localVer;
            info.ReleaseUrl = "https://github.com/" + repoSlug + "/releases/latest";
            info.AssetDownloadUrl = string.Empty;
            info.AssetFileName = string.Empty;
            info.Status = status;
            return info;
        }

        private delegate void AssetSelector(List<string> assetUrls, string repoSlug, out string selectedUrl, out string selectedName);

        private static void SelectWispAsset(List<string> assetUrls, string repoSlug, out string selectedUrl, out string selectedName)
        {
            selectedUrl = string.Empty;
            selectedName = string.Empty;
            if (assetUrls == null || assetUrls.Count == 0) return;

            string firstZip = null;
            string firstExe = null;
            for (int i = 0; i < assetUrls.Count; i++)
            {
                string u = assetUrls[i];
                if (!IsAllowedAssetUrl(u, repoSlug)) continue;
                string name = Path.GetFileName(u).ToLowerInvariant();
                if (name.EndsWith(".zip"))
                {
                    if (name.IndexOf("wisp") >= 0)
                    {
                        selectedUrl = u;
                        selectedName = Path.GetFileName(u);
                        return;
                    }
                    if (firstZip == null) firstZip = u;
                }
                else if (name.EndsWith(".exe"))
                {
                    if (name.IndexOf("wisp") >= 0 && firstExe == null) firstExe = u;
                }
            }
            if (firstZip != null)
            {
                selectedUrl = firstZip;
                selectedName = Path.GetFileName(firstZip);
            }
            else if (firstExe != null)
            {
                selectedUrl = firstExe;
                selectedName = Path.GetFileName(firstExe);
            }
        }

        private static void SelectZapretAsset(List<string> assetUrls, string repoSlug, out string selectedUrl, out string selectedName)
        {
            selectedUrl = string.Empty;
            selectedName = string.Empty;
            if (assetUrls == null || assetUrls.Count == 0) return;

            for (int i = 0; i < assetUrls.Count; i++)
            {
                string u = assetUrls[i];
                if (!IsAllowedAssetUrl(u, repoSlug)) continue;
                string name = Path.GetFileName(u).ToLowerInvariant();
                if (name.EndsWith(".zip"))
                {
                    selectedUrl = u;
                    selectedName = Path.GetFileName(u);
                    return;
                }
            }
        }

        private static ComponentUpdateInfo CheckGitHubRelease(
            UpdateComponentKind kind,
            string repoSlug,
            string localVersion,
            string rawVersionFallbackUrl,
            AssetSelector assetSelector,
            int timeoutMs)
        {
            ComponentUpdateInfo info = CreateFallbackInfo(kind, repoSlug, localVersion, UpdateCheckStatus.Offline);

            try
            {
                string apiUrl = "https://api.github.com/repos/" + repoSlug + "/releases/latest";
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(apiUrl);
                req.Method = "GET";
                req.UserAgent = "WISP-App/" + AppVersion;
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
                        string tag = NormalizeVersionTag(tagMatch.Groups[1].Value);
                        Match urlMatch = Regex.Match(json, "\"html_url\"\\s*:\\s*\"(https://github\\.com/[^\"]+)\"");
                        if (urlMatch.Success && IsAllowedRepoReleaseUrl(urlMatch.Groups[1].Value, repoSlug))
                        {
                            info.ReleaseUrl = urlMatch.Groups[1].Value;
                        }

                        if (assetSelector != null)
                        {
                            MatchCollection assetMatches = Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"(https://[^\"]+)\"");
                            List<string> urls = new List<string>();
                            for (int i = 0; i < assetMatches.Count; i++)
                            {
                                urls.Add(assetMatches[i].Groups[1].Value);
                            }
                            string chosenUrl;
                            string chosenName;
                            assetSelector(urls, repoSlug, out chosenUrl, out chosenName);
                            info.AssetDownloadUrl = chosenUrl ?? string.Empty;
                            info.AssetFileName = chosenName ?? string.Empty;
                        }

                        info.RemoteVersion = tag;
                        info.Status = (ZapretEngine.CompareVersions(tag, localVersion) > 0)
                            ? UpdateCheckStatus.UpdateAvailable
                            : UpdateCheckStatus.UpToDate;
                        return info;
                    }
                }
            }
            catch (WebException wex)
            {
                HttpWebResponse errResp = wex.Response as HttpWebResponse;
                if (errResp != null && errResp.StatusCode == HttpStatusCode.NotFound)
                {
                    info.Status = UpdateCheckStatus.NotPublished;
                    try { errResp.Close(); } catch { }
                    return info;
                }
                if (errResp != null)
                {
                    try { errResp.Close(); } catch { }
                }
            }
            catch
            {
            }

            if (!string.IsNullOrEmpty(rawVersionFallbackUrl))
            {
                try
                {
                    HttpWebRequest req2 = (HttpWebRequest)WebRequest.Create(rawVersionFallbackUrl);
                    req2.Method = "GET";
                    req2.UserAgent = "WISP-App/" + AppVersion;
                    req2.Timeout = timeoutMs;
                    req2.ReadWriteTimeout = timeoutMs;

                    using (HttpWebResponse resp2 = (HttpWebResponse)req2.GetResponse())
                    using (StreamReader sr2 = new StreamReader(resp2.GetResponseStream(), Encoding.UTF8))
                    {
                        string remoteVer = NormalizeVersionTag(sr2.ReadToEnd());
                        if (!string.IsNullOrEmpty(remoteVer))
                        {
                            info.RemoteVersion = remoteVer;
                            info.Status = (ZapretEngine.CompareVersions(remoteVer, localVersion) > 0)
                                ? UpdateCheckStatus.UpdateAvailable
                                : UpdateCheckStatus.UpToDate;
                            return info;
                        }
                    }
                }
                catch
                {
                }
            }

            return info;
        }

        private static string NormalizeVersionTag(string raw)
        {
            string s = (raw ?? string.Empty).Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(1);
            }
            return s;
        }

        public static void DownloadFileVerified(string url, string repoSlug, string destPath, Action<int, string> progress)
        {
            if (!IsAllowedAssetUrl(url, repoSlug))
            {
                throw new InvalidOperationException("Blocked untrusted download URL.");
            }
            EnsureTls12();

            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.UserAgent = "WISP-App/" + AppVersion;
            req.AllowAutoRedirect = true;
            req.Timeout = 15000;
            req.ReadWriteTimeout = 30000;

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            {
                string finalUrl = resp.ResponseUri != null ? resp.ResponseUri.AbsoluteUri : url;
                if (!IsAllowedAssetUrl(finalUrl, repoSlug))
                {
                    throw new InvalidOperationException("Blocked untrusted redirect URL.");
                }

                long total = resp.ContentLength;
                if (total > MaxDownloadBytes)
                {
                    throw new InvalidOperationException("Asset exceeds maximum allowed size.");
                }

                string dir = Path.GetDirectoryName(destPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                byte[] buf = new byte[16384];
                long received = 0;
                using (Stream src = resp.GetResponseStream())
                using (FileStream dst = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    int read;
                    while ((read = src.Read(buf, 0, buf.Length)) > 0)
                    {
                        received += read;
                        if (received > MaxDownloadBytes)
                        {
                            throw new InvalidOperationException("Asset exceeds maximum allowed size.");
                        }
                        dst.Write(buf, 0, read);
                        if (progress != null)
                        {
                            int pct = (total > 0) ? (int)Math.Min(100, (received * 100L) / total) : 50;
                            progress(pct, WispStrings.UpdateProgressDownloading);
                        }
                    }
                }
            }

            FileInfo fi = new FileInfo(destPath);
            if (!fi.Exists || fi.Length < 16384)
            {
                throw new InvalidDataException("Downloaded asset is too small.");
            }

            byte[] magic = new byte[4];
            using (FileStream fs = File.OpenRead(destPath))
            {
                fs.Read(magic, 0, 4);
            }

            if (destPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                if (!(magic[0] == 0x50 && magic[1] == 0x4B))
                {
                    throw new InvalidDataException("Downloaded file is not a valid ZIP archive.");
                }
            }
            else if (destPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                if (!(magic[0] == 0x4D && magic[1] == 0x5A))
                {
                    throw new InvalidDataException("Downloaded file is not a valid Windows executable.");
                }
            }
        }

        public static void SafeExtractZip(string zipPath, string destDir)
        {
            if (Directory.Exists(destDir))
            {
                Directory.Delete(destDir, true);
            }
            Directory.CreateDirectory(destDir);

            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                for (int i = 0; i < archive.Entries.Count; i++)
                {
                    ZipArchiveEntry entry = archive.Entries[i];
                    string target = Path.Combine(destDir, entry.FullName);
                    if (!IsSafeZipEntryDestination(destDir, target))
                    {
                        throw new UnauthorizedAccessException("Blocked unsafe ZIP entry path: " + entry.FullName);
                    }

                    if (string.IsNullOrEmpty(entry.Name))
                    {
                        Directory.CreateDirectory(target);
                        continue;
                    }

                    string parent = Path.GetDirectoryName(target);
                    if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent))
                    {
                        Directory.CreateDirectory(parent);
                    }
                    entry.ExtractToFile(target, true);
                }
            }
        }

        public static void ApplyZapretCoreUpdate(ComponentUpdateInfo info, ZapretEngine engine, Action<int, string> progress)
        {
            if (info == null || engine == null || string.IsNullOrEmpty(info.AssetDownloadUrl))
            {
                throw new InvalidOperationException("No Zapret update package available.");
            }

            string tempRoot = Path.Combine(Path.GetTempPath(), "WISP_Update_Zapret");
            try
            {
                if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
                Directory.CreateDirectory(tempRoot);

                string zipPath = Path.Combine(tempRoot, "zapret.zip");
                DownloadFileVerified(info.AssetDownloadUrl, info.RepoSlug, zipPath, delegate(int pct, string msg)
                {
                    if (progress != null) progress((int)(pct * 0.60), msg);
                });

                if (progress != null) progress(65, WispStrings.UpdateProgressExtracting);
                string extDir = Path.Combine(tempRoot, "extracted");
                SafeExtractZip(zipPath, extDir);

                string sourceRoot = FindZapretExtractedRoot(extDir);
                if (string.IsNullOrEmpty(sourceRoot))
                {
                    throw new InvalidDataException("Invalid Zapret archive structure (bin\\winws2.exe missing).");
                }

                if (progress != null) progress(80, WispStrings.UpdateProgressApplying);
                engine.Stop(true);

                // Preserve user lists (*-user.txt) & utils/*.enabled flags
                Dictionary<string, byte[]> preservedUserLists = CaptureFiles(Path.Combine(engine.ZapretRoot, "lists"), "*-user.txt");
                Dictionary<string, byte[]> preservedFlags = CaptureFiles(Path.Combine(engine.ZapretRoot, "utils"), "*.enabled");

                string[] subdirs = new string[] { "bin", "lists", "lua", "utils" };
                for (int i = 0; i < subdirs.Length; i++)
                {
                    string srcSub = Path.Combine(sourceRoot, subdirs[i]);
                    if (!Directory.Exists(srcSub)) continue;
                    string dstSub = Path.Combine(engine.ZapretRoot, subdirs[i]);
                    CopyDirectoryRecursive(srcSub, dstSub);
                }

                RestoreFiles(Path.Combine(engine.ZapretRoot, "lists"), preservedUserLists);
                RestoreFiles(Path.Combine(engine.ZapretRoot, "utils"), preservedFlags);

                // Rebuild core\profiles\ALT01..ALTxx.bat if profiles folder is used
                string profilesDir = Path.Combine(engine.ZapretRoot, "profiles");
                if (Directory.Exists(profilesDir))
                {
                    Regex rxLegacy = new Regex(@"^general \(ALT(\d*)\)\.bat$", RegexOptions.IgnoreCase);
                    string[] bats = Directory.GetFiles(sourceRoot, "general (ALT*).bat", SearchOption.TopDirectoryOnly);
                    for (int i = 0; i < bats.Length; i++)
                    {
                        string name = Path.GetFileName(bats[i]);
                        Match m = rxLegacy.Match(name);
                        if (!m.Success) continue;
                        int num = 1;
                        if (!string.IsNullOrEmpty(m.Groups[1].Value)) int.TryParse(m.Groups[1].Value, out num);
                        string destName = string.Format("ALT{0:00}.bat", num);
                        File.Copy(bats[i], Path.Combine(profilesDir, destName), true);
                    }
                }

                if (!string.IsNullOrEmpty(info.RemoteVersion))
                {
                    File.WriteAllText(Path.Combine(engine.ZapretRoot, "version.txt"), info.RemoteVersion, new UTF8Encoding(false));
                }

                engine.ReloadProfiles();
                if (progress != null) progress(100, WispStrings.UpdateProgressDone);
            }
            finally
            {
                try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
            }
        }

        public static bool StageAndLaunchWispSelfUpdate(ComponentUpdateInfo info, Action<int, string> progress)
        {
            if (info == null || string.IsNullOrEmpty(info.AssetDownloadUrl))
            {
                return false;
            }

            string tempRoot = Path.Combine(Path.GetTempPath(), "WISP_Update_Self");
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
            Directory.CreateDirectory(tempRoot);

            string assetName = string.IsNullOrEmpty(info.AssetFileName) ? "wisp_update.zip" : info.AssetFileName;
            string downloadPath = Path.Combine(tempRoot, assetName);

            DownloadFileVerified(info.AssetDownloadUrl, info.RepoSlug, downloadPath, delegate(int pct, string msg)
            {
                if (progress != null) progress((int)(pct * 0.70), msg);
            });

            string stagedAppDir = null;
            if (downloadPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                if (progress != null) progress(78, WispStrings.UpdateProgressExtracting);
                string extDir = Path.Combine(tempRoot, "extracted");
                SafeExtractZip(downloadPath, extDir);
                stagedAppDir = FindWispExeDir(extDir);
                if (string.IsNullOrEmpty(stagedAppDir))
                {
                    throw new InvalidDataException("WISP.exe not found inside update archive.");
                }
            }
            else if (downloadPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                stagedAppDir = Path.Combine(tempRoot, "staged");
                Directory.CreateDirectory(stagedAppDir);
                File.Copy(downloadPath, Path.Combine(stagedAppDir, "WISP.exe"), true);
            }
            else
            {
                throw new InvalidDataException("Unsupported update asset format.");
            }

            if (progress != null) progress(92, WispStrings.UpdateProgressRestarting);

            string appDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            int currentPid = Process.GetCurrentProcess().Id;
            string scriptPath = Path.Combine(tempRoot, "apply_update.ps1");

            StringBuilder ps = new StringBuilder();
            ps.AppendLine("$ErrorActionPreference = 'SilentlyContinue'");
            ps.AppendLine(string.Format("$parentPid = {0}", currentPid));
            ps.AppendLine(string.Format("$srcDir = '{0}'", EscapePsSingleQuoted(stagedAppDir)));
            ps.AppendLine(string.Format("$dstDir = '{0}'", EscapePsSingleQuoted(appDir)));
            ps.AppendLine(string.Format("$tempRoot = '{0}'", EscapePsSingleQuoted(tempRoot)));
            ps.AppendLine("for ($i = 0; $i -lt 60; $i++) {");
            ps.AppendLine("    if (-not (Get-Process -Id $parentPid -ErrorAction SilentlyContinue)) { break }");
            ps.AppendLine("    Start-Sleep -Milliseconds 250");
            ps.AppendLine("}");
            ps.AppendLine("Start-Sleep -Milliseconds 250");
            ps.AppendLine("Get-Process -Name 'winws2' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue");
            ps.AppendLine("Start-Sleep -Milliseconds 150");
            ps.AppendLine("$srcExe = Join-Path $srcDir 'WISP.exe'");
            ps.AppendLine("$dstExe = Join-Path $dstDir 'WISP.exe'");
            ps.AppendLine("for ($r = 0; $r -lt 10; $r++) {");
            ps.AppendLine("    try { Copy-Item -Path $srcExe -Destination $dstExe -Force; break } catch { Start-Sleep -Milliseconds 300 }");
            ps.AppendLine("}");
            ps.AppendLine("$srcLic = Join-Path $srcDir 'LICENSE'");
            ps.AppendLine("if (Test-Path $srcLic) { Copy-Item -Path $srcLic -Destination (Join-Path $dstDir 'LICENSE') -Force }");
            ps.AppendLine("$srcCore = Join-Path $srcDir 'core'");
            ps.AppendLine("$dstCore = Join-Path $dstDir 'core'");
            ps.AppendLine("if ((Test-Path $srcCore) -and (Test-Path $dstCore)) {");
            ps.AppendLine("    $keepLists = @{}");
            ps.AppendLine("    $listsPath = Join-Path $dstCore 'lists'");
            ps.AppendLine("    if (Test-Path $listsPath) { Get-ChildItem -Path $listsPath -Filter '*-user.txt' -File | ForEach-Object { $keepLists[$_.Name] = [System.IO.File]::ReadAllBytes($_.FullName) } }");
            ps.AppendLine("    foreach ($sub in @('bin','lists','lua','utils','profiles')) {");
            ps.AppendLine("        $s = Join-Path $srcCore $sub");
            ps.AppendLine("        if (Test-Path $s) { Copy-Item -Path $s -Destination $dstCore -Recurse -Force }");
            ps.AppendLine("    }");
            ps.AppendLine("    $v = Join-Path $srcCore 'version.txt'");
            ps.AppendLine("    if (Test-Path $v) { Copy-Item -Path $v -Destination (Join-Path $dstCore 'version.txt') -Force }");
            ps.AppendLine("    $tv = Join-Path $srcCore 'tgws-version.txt'");
            ps.AppendLine("    if (Test-Path $tv) { Copy-Item -Path $tv -Destination (Join-Path $dstCore 'tgws-version.txt') -Force }");
            ps.AppendLine("    foreach ($k in $keepLists.Keys) { [System.IO.File]::WriteAllBytes((Join-Path $listsPath $k), $keepLists[$k]) }");
            ps.AppendLine("}");
            ps.AppendLine("if (Test-Path $dstExe) { Start-Process -FilePath $dstExe -WorkingDirectory $dstDir }");
            ps.AppendLine("Remove-Item -Path $tempRoot -Recurse -Force");

            File.WriteAllText(scriptPath, ps.ToString(), new UTF8Encoding(true));

            string psExe = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = File.Exists(psExe) ? psExe : "powershell.exe";
            psi.Arguments = "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \"" + scriptPath + "\"";
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            Process.Start(psi);
            return true;
        }

        private static string EscapePsSingleQuoted(string value)
        {
            return (value ?? string.Empty).Replace("'", "''");
        }

        private static string FindZapretExtractedRoot(string dir)
        {
            if (ZapretEngine.IsValidZapretRoot(dir)) return dir;
            string[] subdirs = Directory.GetDirectories(dir);
            for (int i = 0; i < subdirs.Length; i++)
            {
                if (ZapretEngine.IsValidZapretRoot(subdirs[i])) return subdirs[i];
            }
            return null;
        }

        private static string FindWispExeDir(string dir)
        {
            if (File.Exists(Path.Combine(dir, "WISP.exe"))) return dir;
            string[] subdirs = Directory.GetDirectories(dir);
            for (int i = 0; i < subdirs.Length; i++)
            {
                if (File.Exists(Path.Combine(subdirs[i], "WISP.exe"))) return subdirs[i];
            }
            return null;
        }

        private static Dictionary<string, byte[]> CaptureFiles(string dir, string pattern)
        {
            Dictionary<string, byte[]> map = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            if (!Directory.Exists(dir)) return map;
            string[] files = Directory.GetFiles(dir, pattern, SearchOption.TopDirectoryOnly);
            for (int i = 0; i < files.Length; i++)
            {
                try { map[Path.GetFileName(files[i])] = File.ReadAllBytes(files[i]); } catch { }
            }
            return map;
        }

        private static void RestoreFiles(string dir, Dictionary<string, byte[]> map)
        {
            if (map == null || map.Count == 0) return;
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            foreach (KeyValuePair<string, byte[]> kv in map)
            {
                try { File.WriteAllBytes(Path.Combine(dir, kv.Key), kv.Value); } catch { }
            }
        }

        private static void CopyDirectoryRecursive(string srcDir, string dstDir)
        {
            if (!Directory.Exists(dstDir)) Directory.CreateDirectory(dstDir);
            string[] files = Directory.GetFiles(srcDir, "*", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < files.Length; i++)
            {
                string destFile = Path.Combine(dstDir, Path.GetFileName(files[i]));
                File.Copy(files[i], destFile, true);
            }
            string[] dirs = Directory.GetDirectories(srcDir);
            for (int i = 0; i < dirs.Length; i++)
            {
                CopyDirectoryRecursive(dirs[i], Path.Combine(dstDir, Path.GetFileName(dirs[i])));
            }
        }
    }
}
