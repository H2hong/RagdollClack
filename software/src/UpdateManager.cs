using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace RagdollClack
{
    internal sealed class UpdateCheckResult
    {
        public bool Success;
        public bool HasUpdate;
        public string CurrentVersion;
        public string LatestVersion;
        public string DownloadUrl;
        public string ReleaseUrl;
        public string Summary;
    }

    internal sealed class UpdateZipValidation
    {
        public bool IsUpdatePackage;
        public bool IsValid;
        public bool HasSeparatedSoftwareDir;
        public bool HasRootLauncher;
        public string PrefixRoot;
        public string PackageVersion;
        public string ErrorMessage;
    }

    /// <summary>
    /// Handles online version checks (GitHub Releases) AND offline drag-and-drop / file-picker
    /// .zip update validation and safe software-only upgrades that never touch user data/.
    /// </summary>
    internal static class UpdateManager
    {
        public const string RepoOwner = "H2hong";
        public const string RepoName = "RagdollClack";
        public const string LatestApiUrl = "https://api.github.com/repos/H2hong/RagdollClack/releases/latest";
        public const string ReleasesPageUrl = "https://github.com/H2hong/RagdollClack/releases";

        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };

        public static string CurrentVersion
        {
            get
            {
                Version v = typeof(Program).Assembly.GetName().Version;
                return v != null ? v.ToString(3) : "1.1.2";
            }
        }

        private static void EnsureTls12()
        {
            try
            {
                // 3072 = SecurityProtocolType.Tls12 on .NET Framework 4.x
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            }
            catch { }
        }

        public static int CompareVersions(string a, string b)
        {
            Version va = ParseSemVer(a);
            Version vb = ParseSemVer(b);
            return va.CompareTo(vb);
        }

        private static Version ParseSemVer(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return new Version(0, 0, 0);
            string s = raw.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            int dash = s.IndexOf('-');
            if (dash > 0) s = s.Substring(0, dash);
            string[] parts = s.Split('.');
            int major = 0, minor = 0, build = 0;
            if (parts.Length > 0) int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out major);
            if (parts.Length > 1) int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out minor);
            if (parts.Length > 2) int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out build);
            return new Version(Math.Max(0, major), Math.Max(0, minor), Math.Max(0, build));
        }

        public static void CheckLatestAsync(Action<UpdateCheckResult> onCompleted)
        {
            var t = new Thread(() =>
            {
                var res = CheckLatestSync();
                if (onCompleted != null) onCompleted(res);
            })
            {
                IsBackground = true,
                Name = "RagdollClack_UpdateCheck"
            };
            t.Start();
        }

        private static UpdateCheckResult CheckLatestSync()
        {
            string cur = CurrentVersion;
            try
            {
                EnsureTls12();
                var req = (HttpWebRequest)WebRequest.Create(LatestApiUrl);
                req.Method = "GET";
                req.UserAgent = "RagdollClack/" + cur;
                req.Accept = "application/vnd.github+json";
                req.Timeout = 8000;
                req.ReadWriteTimeout = 8000;

                string body;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var stream = resp.GetResponseStream())
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    body = reader.ReadToEnd();
                }

                var root = Json.Deserialize<Dictionary<string, object>>(body);
                if (root == null)
                {
                    return new UpdateCheckResult
                    {
                        Success = false,
                        CurrentVersion = cur,
                        ReleaseUrl = ReleasesPageUrl,
                        Summary = "检测失败：版本信息解析异常"
                    };
                }

                string tag = GetStr(root, "tag_name", "");
                string latest = ParseSemVer(tag).ToString(3);
                string htmlUrl = GetStr(root, "html_url", ReleasesPageUrl);
                string downloadUrl = FindZipAssetUrl(root);
                bool hasNew = !string.IsNullOrEmpty(tag) && CompareVersions(latest, cur) > 0;

                return new UpdateCheckResult
                {
                    Success = true,
                    HasUpdate = hasNew,
                    CurrentVersion = cur,
                    LatestVersion = latest,
                    DownloadUrl = downloadUrl,
                    ReleaseUrl = htmlUrl,
                    Summary = hasNew
                        ? string.Format("发现新版本 v{0}（当前 v{1}），可点击「更新版本」直接升级", latest, cur)
                        : string.Format("当前已是最新版本 v{0}", cur)
                };
            }
            catch
            {
                return new UpdateCheckResult
                {
                    Success = false,
                    CurrentVersion = cur,
                    ReleaseUrl = ReleasesPageUrl,
                    Summary = "无法连接 GitHub（未翻墙属正常现象，可直接把新版 .zip 拖入窗口或点「更新版本」选本地包）"
                };
            }
        }

        private static string FindZipAssetUrl(Dictionary<string, object> root)
        {
            object assetsObj;
            if (!root.TryGetValue("assets", out assetsObj)) return null;
            var list = assetsObj as IList;
            if (list == null) return null;
            string fallback = null;
            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i] as Dictionary<string, object>;
                if (item == null) continue;
                string name = GetStr(item, "name", "");
                string url = GetStr(item, "browser_download_url", "");
                if (string.IsNullOrEmpty(url) || !name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
                if (name.IndexOf("win64", StringComparison.OrdinalIgnoreCase) >= 0) return url;
                if (fallback == null) fallback = url;
            }
            return fallback;
        }

        private static string GetStr(Dictionary<string, object> map, string key, string fallback)
        {
            object v;
            if (map != null && map.TryGetValue(key, out v) && v != null)
            {
                string s = Convert.ToString(v, CultureInfo.InvariantCulture);
                if (!string.IsNullOrEmpty(s)) return s;
            }
            return fallback;
        }

        public static void DownloadZipAsync(string downloadUrl, Action<int> onProgress, Action<string, string> onDone)
        {
            var t = new Thread(() =>
            {
                string tempZip = Path.Combine(Path.GetTempPath(), "RagdollClack_DL_" + Guid.NewGuid().ToString("N") + ".zip");
                try
                {
                    EnsureTls12();
                    var req = (HttpWebRequest)WebRequest.Create(downloadUrl);
                    req.Method = "GET";
                    req.UserAgent = "RagdollClack/" + CurrentVersion;
                    req.Timeout = 20000;
                    req.ReadWriteTimeout = 30000;

                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var src = resp.GetResponseStream())
                    using (var dst = File.Create(tempZip))
                    {
                        long total = resp.ContentLength;
                        long done = 0;
                        int lastPct = -1;
                        byte[] buf = new byte[32768];
                        int read;
                        while ((read = src.Read(buf, 0, buf.Length)) > 0)
                        {
                            dst.Write(buf, 0, read);
                            done += read;
                            if (total > 0 && onProgress != null)
                            {
                                int pct = (int)Math.Min(100, (done * 100L) / total);
                                if (pct != lastPct)
                                {
                                    lastPct = pct;
                                    onProgress(pct);
                                }
                            }
                        }
                    }
                    if (onDone != null) onDone(tempZip, null);
                }
                catch
                {
                    try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
                    if (onDone != null) onDone(null, "在线下载更新包失败，建议改用本地 .zip 拖入窗口完成离线更新");
                }
            })
            {
                IsBackground = true,
                Name = "RagdollClack_UpdateDownload"
            };
            t.Start();
        }

        /// <summary>
        /// Inspects any .zip file to determine whether it is a RagdollClack software update package
        /// (vs a skin pack) and verifies structural & PE executable integrity before extracting.
        /// </summary>
        public static UpdateZipValidation InspectZipForUpdate(string zipPath)
        {
            var res = new UpdateZipValidation();
            if (string.IsNullOrEmpty(zipPath) || !File.Exists(zipPath) || !zipPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                return res;
            }

            try
            {
                using (var archive = ZipFile.OpenRead(zipPath))
                {
                    var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
                    var topSegments = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    bool hasPathTraversal = false;

                    for (int i = 0; i < archive.Entries.Count; i++)
                    {
                        var e = archive.Entries[i];
                        string norm = (e.FullName ?? "").Replace('\\', '/').TrimStart('/');
                        if (string.IsNullOrEmpty(norm)) continue;
                        if (norm.Contains("../") || norm.StartsWith("..", StringComparison.Ordinal) || norm.Contains(":"))
                        {
                            hasPathTraversal = true;
                            break;
                        }
                        if (norm.EndsWith("/", StringComparison.Ordinal)) continue;
                        entries[norm] = e;
                        int slash = norm.IndexOf('/');
                        topSegments.Add(slash > 0 ? norm.Substring(0, slash) : norm);
                    }

                    if (hasPathTraversal)
                    {
                        res.IsUpdatePackage = true;
                        res.IsValid = false;
                        res.ErrorMessage = "压缩包路径校验不通过（包含非法相对路径），已拒绝安装";
                        return res;
                    }

                    // Handle optional single wrapper folder (e.g., "RagdollClack/software/RagdollClack.exe")
                    string prefix = "";
                    if (topSegments.Count == 1)
                    {
                        string only = null;
                        foreach (var s in topSegments) { only = s; break; }
                        if (!string.IsNullOrEmpty(only)
                            && !string.Equals(only, "software", StringComparison.OrdinalIgnoreCase)
                            && !string.Equals(only, "packs", StringComparison.OrdinalIgnoreCase)
                            && !string.Equals(only, "assets", StringComparison.OrdinalIgnoreCase)
                            && (entries.ContainsKey(only + "/software/RagdollClack.exe") || entries.ContainsKey(only + "/RagdollClack.exe")))
                        {
                            prefix = only + "/";
                        }
                    }

                    ZipArchiveEntry sepMain = null;
                    ZipArchiveEntry rootExe = null;
                    entries.TryGetValue(prefix + "software/RagdollClack.exe", out sepMain);
                    entries.TryGetValue(prefix + "RagdollClack.exe", out rootExe);

                    bool isSeparated = sepMain != null;
                    ZipArchiveEntry mainExe = isSeparated ? sepMain : rootExe;
                    if (mainExe == null)
                    {
                        // Not a software update zip (likely a skin pack zip!)
                        res.IsUpdatePackage = false;
                        return res;
                    }

                    res.IsUpdatePackage = true;
                    res.PrefixRoot = prefix;
                    res.HasSeparatedSoftwareDir = isSeparated;
                    res.HasRootLauncher = isSeparated && rootExe != null;

                    // Validate main executable size (> 80 KB) and MZ header
                    if (mainExe.Length < 80 * 1024)
                    {
                        res.IsValid = false;
                        res.ErrorMessage = "更新包校验失败：主程序 RagdollClack.exe 体积异常或损坏";
                        return res;
                    }

                    byte[] hdr = new byte[2];
                    using (var es = mainExe.Open())
                    {
                        if (es.Read(hdr, 0, 2) < 2 || hdr[0] != (byte)'M' || hdr[1] != (byte)'Z')
                        {
                            res.IsValid = false;
                            res.ErrorMessage = "更新包校验失败：RagdollClack.exe 不是有效的 Windows 可执行文件";
                            return res;
                        }
                    }

                    // Validate core runtime assets exist inside the package
                    string baseRel = prefix + (isSeparated ? "software/" : "");
                    bool hasPool = entries.ContainsKey(baseRel + "packs/gacha/pool.json");
                    bool hasIcon = entries.ContainsKey(baseRel + "assets/tray_icon.ico");
                    if (!hasPool || !hasIcon)
                    {
                        res.IsValid = false;
                        res.ErrorMessage = "更新包不完整：缺少必要的内置资源（packs/gacha/pool.json 或 assets/tray_icon.ico）";
                        return res;
                    }

                    // Extract main exe to temp briefly to read embedded FileVersion accurately
                    string ver = ReadExeVersionFromEntry(mainExe);
                    if (string.IsNullOrEmpty(ver)) ver = ExtractVersionFromFilename(zipPath);
                    res.PackageVersion = string.IsNullOrEmpty(ver) ? "未知版本" : ver;
                    res.IsValid = true;
                    return res;
                }
            }
            catch
            {
                res.IsUpdatePackage = true;
                res.IsValid = false;
                res.ErrorMessage = "压缩包已损坏或无法读取，请重新下载后再试";
                return res;
            }
        }

        private static string ReadExeVersionFromEntry(ZipArchiveEntry entry)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "RagdollClack_Ver_" + Guid.NewGuid().ToString("N") + ".exe");
            try
            {
                entry.ExtractToFile(tmp, true);
                var fvi = FileVersionInfo.GetVersionInfo(tmp);
                string raw = !string.IsNullOrEmpty(fvi.FileVersion) ? fvi.FileVersion : fvi.ProductVersion;
                if (!string.IsNullOrEmpty(raw))
                {
                    Version v = ParseSemVer(raw);
                    if (v.Major > 0 || v.Minor > 0 || v.Build > 0) return v.ToString(3);
                }
            }
            catch { }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
            return null;
        }

        private static string ExtractVersionFromFilename(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path) ?? "";
            int idx = name.IndexOf("-v", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0 && idx + 2 < name.Length)
            {
                string tail = name.Substring(idx + 2);
                int end = tail.IndexOf('-');
                if (end > 0) tail = tail.Substring(0, end);
                Version v = ParseSemVer(tail);
                if (v.Major > 0 || v.Minor > 0 || v.Build > 0) return v.ToString(3);
            }
            return null;
        }

        /// <summary>
        /// Stages the validated update zip into %TEMP%, spawns a detached PowerShell updater that
        /// waits for the current process to exit, replaces ONLY program/builtin files (leaving data/
        /// and custom user packs 100% untouched), and restarts the pet automatically.
        /// </summary>
        public static bool StageAndLaunchUpgrade(string zipPath, UpdateZipValidation info, Action saveAndExitApp, out string error, string tempZipToDelete = null)
        {
            error = null;
            if (info == null || !info.IsValid)
            {
                error = (info != null && !string.IsNullOrEmpty(info.ErrorMessage)) ? info.ErrorMessage : "更新包校验未通过";
                return false;
            }

            string workDir = Path.Combine(Path.GetTempPath(), "RagdollClack_Upgrade_" + Guid.NewGuid().ToString("N"));
            string extractDir = Path.Combine(workDir, "pkg");
            try
            {
                Directory.CreateDirectory(extractDir);
                ZipFile.ExtractToDirectory(zipPath, extractDir);

                string pkgRoot = string.IsNullOrEmpty(info.PrefixRoot)
                    ? extractDir
                    : Path.Combine(extractDir, info.PrefixRoot.TrimEnd('/'));
                string srcSoftware = info.HasSeparatedSoftwareDir
                    ? Path.Combine(pkgRoot, "software")
                    : pkgRoot;
                string srcLauncher = info.HasRootLauncher
                    ? Path.Combine(pkgRoot, "RagdollClack.exe")
                    : "";

                if (!File.Exists(Path.Combine(srcSoftware, "RagdollClack.exe")))
                {
                    error = "解包校验失败：未找到主程序 RagdollClack.exe";
                    try { Directory.Delete(workDir, true); } catch { }
                    return false;
                }

                string scriptPath = Path.Combine(workDir, "apply_update.ps1");
                int pid = Process.GetCurrentProcess().Id;
                string targetSoftware = AppPaths.SoftwareDir;
                string targetRoot = AppPaths.InstallRootDir;
                bool isSeparated = AppPaths.IsSeparatedLayout;
                string relaunchExe = AppPaths.LauncherExePath;

                var sb = new StringBuilder();
                sb.AppendLine("$ErrorActionPreference = 'Stop'");
                sb.AppendLine("$pidWait = " + pid);
                sb.AppendLine("$deadline = (Get-Date).AddSeconds(20)");
                sb.AppendLine("while ((Get-Date) -lt $deadline) {");
                sb.AppendLine("    if (-not (Get-Process -Id $pidWait -ErrorAction SilentlyContinue)) { break }");
                sb.AppendLine("    Start-Sleep -Milliseconds 200");
                sb.AppendLine("}");
                sb.AppendLine("Start-Sleep -Milliseconds 350");
                sb.AppendLine("$srcSoftware = " + PsQuote(srcSoftware));
                sb.AppendLine("$srcRoot = " + PsQuote(pkgRoot));
                sb.AppendLine("$srcLauncher = " + PsQuote(srcLauncher));
                sb.AppendLine("$targetSoftware = " + PsQuote(targetSoftware));
                sb.AppendLine("$targetRoot = " + PsQuote(targetRoot));
                sb.AppendLine("$dataDir = " + PsQuote(AppPaths.DataDir));
                sb.AppendLine("$tempZip = " + PsQuote(tempZipToDelete ?? ""));
                sb.AppendLine("$isSeparated = $" + (isSeparated ? "true" : "false"));
                sb.AppendLine("$updateErrors = New-Object System.Collections.Generic.List[string]");
                sb.AppendLine("function Copy-FileRetry($from, $to, $retries = 8, $delayMs = 400) {");
                sb.AppendLine("    if (-not (Test-Path $from)) { return $true }");
                sb.AppendLine("    $dir = Split-Path $to -Parent");
                sb.AppendLine("    if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }");
                sb.AppendLine("    for ($i = 1; $i -le $retries; $i++) {");
                sb.AppendLine("        try {");
                sb.AppendLine("            Copy-Item -LiteralPath $from -Destination $to -Force -ErrorAction Stop");
                sb.AppendLine("            return $true");
                sb.AppendLine("        } catch {");
                sb.AppendLine("            if ($i -eq $retries) { $updateErrors.Add(($to + ': ' + $_.Exception.Message)); return $false }");
                sb.AppendLine("            Start-Sleep -Milliseconds $delayMs");
                sb.AppendLine("        }");
                sb.AppendLine("    }");
                sb.AppendLine("    return $false");
                sb.AppendLine("}");
                sb.AppendLine("function Copy-Tree($from, $to) {");
                sb.AppendLine("    if (-not (Test-Path $from)) { return }");
                sb.AppendLine("    if (-not (Test-Path $to)) { New-Item -ItemType Directory -Path $to -Force | Out-Null }");
                sb.AppendLine("    try {");
                sb.AppendLine("        Copy-Item -Path (Join-Path $from '*') -Destination $to -Recurse -Force -ErrorAction Stop");
                sb.AppendLine("    } catch {");
                sb.AppendLine("        $updateErrors.Add(($to + ': ' + $_.Exception.Message))");
                sb.AppendLine("    }");
                sb.AppendLine("}");
                sb.AppendLine("# Replace ONLY software/builtin files; NEVER touch data/, saves, or user custom cats!");
                sb.AppendLine("Copy-FileRetry (Join-Path $srcSoftware 'RagdollClack.exe') (Join-Path $targetSoftware 'RagdollClack.exe') | Out-Null");
                sb.AppendLine("Copy-Tree (Join-Path $srcSoftware 'assets') (Join-Path $targetSoftware 'assets')");
                sb.AppendLine("Copy-Tree (Join-Path $srcSoftware 'docs') (Join-Path $targetSoftware 'docs')");
                sb.AppendLine("foreach ($doc in @('README.md', 'LICENSE')) {");
                sb.AppendLine("    $ps = Join-Path $srcSoftware $doc");
                sb.AppendLine("    if (Test-Path $ps) { Copy-FileRetry $ps (Join-Path $targetSoftware $doc) 3 250 | Out-Null }");
                sb.AppendLine("}");
                sb.AppendLine("if ($isSeparated) {");
                sb.AppendLine("    Copy-Tree (Join-Path $srcSoftware 'packs') (Join-Path $targetSoftware 'packs')");
                sb.AppendLine("    if ($srcLauncher -and (Test-Path $srcLauncher)) {");
                sb.AppendLine("        Copy-FileRetry $srcLauncher (Join-Path $targetRoot 'RagdollClack.exe') | Out-Null");
                sb.AppendLine("    }");
                sb.AppendLine("    foreach ($doc in @('README.md', 'LICENSE')) {");
                sb.AppendLine("        $p = Join-Path $srcRoot $doc");
                sb.AppendLine("        if (Test-Path $p) { Copy-FileRetry $p (Join-Path $targetRoot $doc) 3 250 | Out-Null }");
                sb.AppendLine("    }");
                sb.AppendLine("} else {");
                sb.AppendLine("    foreach ($sub in @('gacha', 'keyboards', 'mice')) {");
                sb.AppendLine("        Copy-Tree (Join-Path $srcSoftware ('packs\\' + $sub)) (Join-Path $targetSoftware ('packs\\' + $sub))");
                sb.AppendLine("    }");
                sb.AppendLine("    foreach ($cat in @('agou', 'chenpi', '_template')) {");
                sb.AppendLine("        Copy-Tree (Join-Path $srcSoftware ('packs\\cats\\' + $cat)) (Join-Path $targetSoftware ('packs\\cats\\' + $cat))");
                sb.AppendLine("    }");
                sb.AppendLine("}");
                sb.AppendLine("if ($updateErrors.Count -gt 0) {");
                sb.AppendLine("    try {");
                sb.AppendLine("        if (-not (Test-Path $dataDir)) { New-Item -ItemType Directory -Path $dataDir -Force | Out-Null }");
                sb.AppendLine("        $logPath = Join-Path $dataDir 'update_error.log'");
                sb.AppendLine("        ((Get-Date).ToString('yyyy-MM-dd HH:mm:ss') + \"`r`n\" + ($updateErrors -join \"`r`n\")) | Set-Content -Path $logPath -Encoding UTF8");
                sb.AppendLine("        Add-Type -AssemblyName System.Windows.Forms");
                sb.AppendLine("        [System.Windows.Forms.MessageBox]::Show(\"部分更新文件替换失败（可能被安全软件短暂占用或目录缺少写入权限）：`r`n`r`n\" + $updateErrors[0] + \"`r`n`r`n详情已记录到 data\\update_error.log，请关闭占用后重试或手动覆盖 software 文件夹。\", 'RagdollClack 更新提示', [System.Windows.Forms.MessageBoxButtons]::OK, [System.Windows.Forms.MessageBoxIcon]::Warning) | Out-Null");
                sb.AppendLine("    } catch { }");
                sb.AppendLine("}");
                sb.AppendLine("$launch = " + PsQuote(relaunchExe));
                sb.AppendLine("if (-not (Test-Path $launch)) { $launch = Join-Path $targetSoftware 'RagdollClack.exe' }");
                sb.AppendLine("try { Start-Process -FilePath $launch -WorkingDirectory (Split-Path $launch -Parent) } catch { }");
                sb.AppendLine("Start-Sleep -Seconds 1");
                sb.AppendLine("if ($tempZip -and (Test-Path $tempZip)) { Remove-Item -LiteralPath $tempZip -Force -ErrorAction SilentlyContinue }");
                sb.AppendLine("Remove-Item -LiteralPath " + PsQuote(workDir) + " -Recurse -Force -ErrorAction SilentlyContinue");

                File.WriteAllText(scriptPath, sb.ToString(), new UTF8Encoding(true));

                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + scriptPath + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                Process.Start(psi);

                if (saveAndExitApp != null) saveAndExitApp();
                return true;
            }
            catch (Exception ex)
            {
                error = "准备更新失败：" + ex.Message;
                try { if (Directory.Exists(workDir)) Directory.Delete(workDir, true); } catch { }
                return false;
            }
        }

        private static string PsQuote(string s)
        {
            return "'" + (s ?? "").Replace("'", "''") + "'";
        }
    }
}
