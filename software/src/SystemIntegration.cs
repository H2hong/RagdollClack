using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

namespace RagdollClack
{
    /// <summary>
    /// Release-channel feature switches.
    /// </summary>
    internal static class FeatureFlags
    {
        // static readonly (not const) so disabled branches compile without unreachable-code warnings.
        public static readonly bool EnableCatCreator = false;
    }

    /// <summary>
    /// Appends timestamped crash/exception reports to data/error.log (size-capped) for tester feedback.
    /// </summary>
    internal static class CrashLog
    {
        private static readonly object Sync = new object();
        private const long MaxBytes = 512 * 1024;

        public static void Write(string source, Exception ex)
        {
            try
            {
                lock (Sync)
                {
                    string path = AppPaths.ErrorLogPath;
                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    if (File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                    {
                        string old = path + ".old";
                        try { if (File.Exists(old)) File.Delete(old); File.Move(path, old); } catch { }
                    }
                    var sb = new StringBuilder();
                    sb.AppendLine("==== " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + (source ?? "?") + "] ====");
                    sb.AppendLine("Version: " + Assembly.GetExecutingAssembly().GetName().Version + "  OS: " + Environment.OSVersion + (Environment.Is64BitProcess ? " x64" : " x86") + "  CLR: " + Environment.Version);
                    sb.AppendLine(ex != null ? ex.ToString() : "(no exception object)");
                    sb.AppendLine();
                    File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
                }
            }
            catch { }
        }
    }

    /// <summary>
    /// Portable directory layout resolver.
    /// Supports both the clean separated release layout (InstallRoot/software + InstallRoot/data)
    /// and legacy flat local folders without touching C:\Users\...\AppData.
    /// </summary>
    internal static class AppPaths
    {
        public static readonly string SoftwareDir;
        public static readonly string InstallRootDir;
        public static readonly string DataDir;
        public static readonly string AssetsDir;
        public static readonly string DocsDir;
        public static readonly string BuiltinPacksDir;
        public static readonly string UserPacksDir;
        public static readonly bool IsSeparatedLayout;
        public static readonly string LauncherExePath;

        static AppPaths()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            SoftwareDir = baseDir;
            string folderName = Path.GetFileName(baseDir);
            string parentDir = Path.GetDirectoryName(baseDir);

            bool inSoftwareSubdir = !string.IsNullOrEmpty(parentDir)
                && string.Equals(folderName, "software", StringComparison.OrdinalIgnoreCase);

            if (inSoftwareSubdir)
            {
                IsSeparatedLayout = true;
                InstallRootDir = parentDir;
                DataDir = Path.Combine(InstallRootDir, "data");
                BuiltinPacksDir = Path.Combine(SoftwareDir, "packs");
                UserPacksDir = Path.Combine(DataDir, "packs");
            }
            else
            {
                InstallRootDir = baseDir;
                string localData = Path.Combine(baseDir, "data");
                bool hasLegacyRootSaves =
                    File.Exists(Path.Combine(baseDir, "settings.ini")) ||
                    File.Exists(Path.Combine(baseDir, "gacha_save.json")) ||
                    File.Exists(Path.Combine(baseDir, "key_stats.json"));
                if (Directory.Exists(localData) && !hasLegacyRootSaves)
                {
                    IsSeparatedLayout = true;
                    DataDir = localData;
                    BuiltinPacksDir = Path.Combine(SoftwareDir, "packs");
                    UserPacksDir = Path.Combine(DataDir, "packs");
                }
                else
                {
                    IsSeparatedLayout = false;
                    DataDir = baseDir;
                    BuiltinPacksDir = Path.Combine(SoftwareDir, "packs");
                    UserPacksDir = BuiltinPacksDir;
                }
            }

            AssetsDir = Path.Combine(SoftwareDir, "assets");
            DocsDir = Path.Combine(SoftwareDir, "docs");

            string rootLauncher = Path.Combine(InstallRootDir, "RagdollClack.exe");
            LauncherExePath = (IsSeparatedLayout && File.Exists(rootLauncher))
                ? rootLauncher
                : Path.Combine(SoftwareDir, "RagdollClack.exe");
        }

        public static string SettingsPath { get { return Path.Combine(DataDir, "settings.ini"); } }
        public static string GachaSavePath { get { return Path.Combine(DataDir, "gacha_save.json"); } }
        public static string KeyStatsSavePath { get { return Path.Combine(DataDir, "key_stats.json"); } }
        public static string ErrorLogPath { get { return Path.Combine(DataDir, "error.log"); } }

        public static void EnsureDataDirs()
        {
            try
            {
                if (!Directory.Exists(DataDir)) Directory.CreateDirectory(DataDir);
                if (!Directory.Exists(UserPacksDir)) Directory.CreateDirectory(UserPacksDir);
            }
            catch { }
        }
    }

    /// <summary>
    /// Atomic temp-file write with optional .bak shadow backup and automatic fallback recovery on read.
    /// Prevents truncated/corrupted settings or JSON saves on power loss or forced termination.
    /// </summary>
    internal static class AtomicFile
    {
        public static bool WriteTextAtomic(string path, string content, bool keepBackup)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            string backup = keepBackup ? (path + ".bak") : null;
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(pending, content ?? "", Encoding.UTF8);
                if (File.Exists(path))
                {
                    File.Replace(pending, path, backup, ignoreMetadataErrors: true);
                }
                else
                {
                    File.Move(pending, path);
                }
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                try { if (File.Exists(pending)) File.Delete(pending); } catch { }
            }
        }

        public static bool WriteLinesAtomic(string path, string[] lines, bool keepBackup)
        {
            return WriteTextAtomic(path, string.Join(Environment.NewLine, lines ?? new string[0]) + Environment.NewLine, keepBackup);
        }

        public static T TryReadWithBackup<T>(string path, Func<string, T> parser) where T : class
        {
            if (string.IsNullOrEmpty(path) || parser == null) return null;
            string[] candidates = new[] { path, path + ".bak" };
            for (int i = 0; i < candidates.Length; i++)
            {
                string candidate = candidates[i];
                if (!File.Exists(candidate)) continue;
                try
                {
                    string raw = File.ReadAllText(candidate, Encoding.UTF8);
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    T parsed = parser(raw);
                    if (parsed != null) return parsed;
                }
                catch { }
            }
            return null;
        }
    }

    internal class AppSettings
    {
        public const int DefaultWindowTransparency = 22;
        public const int MaxWindowTransparency = 35;

        public string CatBreed = "agou"; // Any pack id under packs/cats/
        public string KeyboardSkin = "cream_retro"; // Any pack id under packs/keyboards/
        public string KeyboardLayout = "68"; // "60", "68", "87", "108"
        public string MouseSkin = "cream_wireless"; // Any pack id under packs/mice/
        public bool HandoverAnimation = true;
        public bool IdleSleep = true;
        public double Scale = 1.0;
        public bool Topmost = true;
        public bool UseDayTheme = false;
        public int WindowTransparency = DefaultWindowTransparency;
        public bool PrivacyMode = false;
        public bool BackgroundMode = false;
        public bool DodgeMode = false;
        public bool HideOnFullscreen = true;
        public bool PauseOnFullscreen = false;
        public bool Paused = false;
        public bool InteractionSound = true;
        public bool TypingSound = false;
        public string TypingSoundProfile = "mahjong"; // "mahjong", "blue", "red", "topre"
        public int TypingSoundVolume = 70;            // 0..100
        public bool TypingKeyUpSound = true;
        public bool MouseClickSound = false;
        public double Left = double.NaN;
        public double Top = double.NaN;
        public bool ReadOnlyMode = false;

        private static string SettingsPath
        {
            get { return AppPaths.SettingsPath; }
        }

        public static AppSettings Load()
        {
            var loaded = AtomicFile.TryReadWithBackup<AppSettings>(SettingsPath, ParseIni);
            return loaded ?? new AppSettings();
        }

        private static AppSettings ParseIni(string rawText)
        {
            var s = new AppSettings();
            int validPairs = 0;
            string[] lines = rawText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string raw = lines[i];
                int eq = raw.IndexOf('=');
                if (eq <= 0) continue;
                string k = raw.Substring(0, eq).Trim();
                string v = raw.Substring(eq + 1).Trim();
                double d;
                bool b;
                int n;
                validPairs++;
                switch (k)
                {
                    case "CatBreed": if (!string.IsNullOrEmpty(v)) s.CatBreed = v; break;
                    case "KeyboardSkin": if (!string.IsNullOrEmpty(v)) s.KeyboardSkin = v; break;
                    case "KeyboardLayout": if (v == "60" || v == "68" || v == "87" || v == "108") s.KeyboardLayout = v; break;
                    case "MouseSkin": if (!string.IsNullOrEmpty(v)) s.MouseSkin = v; break;
                    case "HandoverAnimation": if (bool.TryParse(v, out b)) s.HandoverAnimation = b; break;
                    case "IdleSleep": if (bool.TryParse(v, out b)) s.IdleSleep = b; break;
                    case "Scale": if (double.TryParse(v, out d) && d >= 0.30 && d <= 2.20) s.Scale = d; break;
                    case "Topmost": if (bool.TryParse(v, out b)) s.Topmost = b; break;
                    case "ControlCenterTheme": s.UseDayTheme = string.Equals(v, "Day", StringComparison.OrdinalIgnoreCase); break;
                    case "ControlCenterTransparency":
                        if (int.TryParse(v, out n)) s.WindowTransparency = Math.Max(0, Math.Min(MaxWindowTransparency, n));
                        break;
                    case "PrivacyMode": if (bool.TryParse(v, out b)) s.PrivacyMode = b; break;
                    case "BackgroundMode": if (bool.TryParse(v, out b)) s.BackgroundMode = b; break;
                    case "DodgeMode": if (bool.TryParse(v, out b)) s.DodgeMode = b; break;
                    case "HideOnFullscreen": if (bool.TryParse(v, out b)) s.HideOnFullscreen = b; break;
                    case "PauseOnFullscreen": if (bool.TryParse(v, out b)) s.PauseOnFullscreen = b; break;
                    case "Paused": if (bool.TryParse(v, out b)) s.Paused = b; break;
                    case "InteractionSound": if (bool.TryParse(v, out b)) s.InteractionSound = b; break;
                    case "TypingSound": if (bool.TryParse(v, out b)) s.TypingSound = b; break;
                    case "TypingSoundProfile": if (!string.IsNullOrEmpty(v)) s.TypingSoundProfile = KeyboardAudioEngine.NormalizeProfileId(v); break;
                    case "TypingSoundVolume": if (int.TryParse(v, out n)) s.TypingSoundVolume = Math.Max(0, Math.Min(100, n)); break;
                    case "TypingKeyUpSound": if (bool.TryParse(v, out b)) s.TypingKeyUpSound = b; break;
                    case "MouseClickSound": if (bool.TryParse(v, out b)) s.MouseClickSound = b; break;
                    case "Left": if (double.TryParse(v, out d)) s.Left = d; break;
                    case "Top": if (double.TryParse(v, out d)) s.Top = d; break;
                }
            }
            return validPairs > 0 ? s : null;
        }

        public void Save()
        {
            if (ReadOnlyMode) return;
            var lines = new[]
            {
                "CatBreed=" + CatBreed,
                "KeyboardSkin=" + KeyboardSkin,
                "KeyboardLayout=" + KeyboardLayout,
                "MouseSkin=" + MouseSkin,
                "HandoverAnimation=" + HandoverAnimation,
                "IdleSleep=" + IdleSleep,
                "Scale=" + Scale.ToString("F2"),
                "Topmost=" + Topmost,
                "ControlCenterTheme=" + (UseDayTheme ? "Day" : "Night"),
                "ControlCenterTransparency=" + WindowTransparency,
                "PrivacyMode=" + PrivacyMode,
                "BackgroundMode=" + BackgroundMode,
                "DodgeMode=" + DodgeMode,
                "HideOnFullscreen=" + HideOnFullscreen,
                "PauseOnFullscreen=" + PauseOnFullscreen,
                "Paused=" + Paused,
                "InteractionSound=" + InteractionSound,
                "TypingSound=" + TypingSound,
                "TypingSoundProfile=" + KeyboardAudioEngine.NormalizeProfileId(TypingSoundProfile),
                "TypingSoundVolume=" + Math.Max(0, Math.Min(100, TypingSoundVolume)),
                "TypingKeyUpSound=" + TypingKeyUpSound,
                "MouseClickSound=" + MouseClickSound,
                "Left=" + (double.IsNaN(Left) ? "" : Left.ToString("F0")),
                "Top=" + (double.IsNaN(Top) ? "" : Top.ToString("F0")),
            };
            AtomicFile.WriteLinesAtomic(SettingsPath, lines, keepBackup: true);
        }
    }

    /// <summary>
    /// Named Mutex single-instance protection with IPC wake-up signal so launching a second
    /// copy brings the existing instance's control center forward instead of spawning duplicate pets.
    /// </summary>
    internal sealed class SingleInstanceGuard : IDisposable
    {
        private const string MutexName = @"Local\RagdollClack_SingleInstance_v1";
        private const string WakeupEventName = @"Local\RagdollClack_Wakeup_v1";

        private Mutex _mutex;
        private bool _ownsMutex;
        private EventWaitHandle _wakeupEvent;
        private ManualResetEvent _stopEvent;
        private Thread _listenerThread;

        public bool TryAcquire()
        {
            try
            {
                bool createdNew;
                _mutex = new Mutex(true, MutexName, out createdNew);
                if (!createdNew)
                {
                    SignalExistingInstance();
                    _mutex.Dispose();
                    _mutex = null;
                    return false;
                }
                _ownsMutex = true;
                _wakeupEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WakeupEventName);
                _stopEvent = new ManualResetEvent(false);
                return true;
            }
            catch
            {
                return true;
            }
        }

        public void StartWakeupListener(Action onWakeup)
        {
            if (!_ownsMutex || _wakeupEvent == null || _stopEvent == null || onWakeup == null) return;
            _listenerThread = new Thread(() =>
            {
                var handles = new WaitHandle[] { _stopEvent, _wakeupEvent };
                while (true)
                {
                    try
                    {
                        int signaled = WaitHandle.WaitAny(handles);
                        if (signaled == 0) break;
                        if (signaled == 1) onWakeup();
                    }
                    catch
                    {
                        break;
                    }
                }
            })
            {
                IsBackground = true,
                Name = "RagdollClack_WakeupListener"
            };
            _listenerThread.Start();
        }

        private static void SignalExistingInstance()
        {
            try
            {
                EventWaitHandle existing;
                if (EventWaitHandle.TryOpenExisting(WakeupEventName, out existing))
                {
                    using (existing) existing.Set();
                }
            }
            catch { }
        }

        public void Dispose()
        {
            try { if (_stopEvent != null) _stopEvent.Set(); } catch { }
            try { if (_listenerThread != null && _listenerThread.IsAlive) _listenerThread.Join(200); } catch { }
            try { if (_wakeupEvent != null) _wakeupEvent.Dispose(); } catch { }
            try { if (_stopEvent != null) _stopEvent.Dispose(); } catch { }
            if (_mutex != null)
            {
                try { if (_ownsMutex) _mutex.ReleaseMutex(); } catch { }
                try { _mutex.Dispose(); } catch { }
                _mutex = null;
            }
            _ownsMutex = false;
        }
    }

    /// <summary>
    /// Windows privilege inspection helper (used to explain/enable compatibility with elevated fullscreen games).
    /// </summary>
    internal static class ElevationHelper
    {
        public static bool IsRunningAsAdministrator()
        {
            try
            {
                using (var identity = WindowsIdentity.GetCurrent())
                {
                    if (identity == null) return false;
                    var principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Per-user Windows startup integration (HKCU\Software\Microsoft\Windows\CurrentVersion\Run).
    /// </summary>
    internal static class StartupManager
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "RagdollClack";

        private static string GetExecutablePath()
        {
            if (File.Exists(AppPaths.LauncherExePath)) return AppPaths.LauncherExePath;
            try
            {
                using (var proc = Process.GetCurrentProcess())
                {
                    if (proc.MainModule != null && !string.IsNullOrEmpty(proc.MainModule.FileName))
                        return proc.MainModule.FileName;
                }
            }
            catch { }
            return Assembly.GetExecutingAssembly().Location;
        }

        public static bool IsEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false))
                {
                    if (key == null) return false;
                    var raw = key.GetValue(ValueName) as string;
                    if (string.IsNullOrWhiteSpace(raw)) return false;
                    string cleaned = raw.Trim().Trim('"');
                    string current = GetExecutablePath();
                    return string.Equals(cleaned, current, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool SetEnabled(bool enabled, bool readOnlyMode)
        {
            if (readOnlyMode) return enabled;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true))
                {
                    if (key == null) return false;
                    if (enabled)
                    {
                        key.SetValue(ValueName, "\"" + GetExecutablePath() + "\"", RegistryValueKind.String);
                    }
                    else
                    {
                        key.DeleteValue(ValueName, throwOnMissingValue: false);
                    }
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Detects genuine fullscreen games/videos/presentations on the pet's monitor without false
    /// positives from desktop shells, taskbars, or ordinary maximized windows.
    /// </summary>
    internal static class FullscreenDetector
    {
        private const int GWL_STYLE = -16;
        private const uint WS_CAPTION = 0x00C00000;

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);

        [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
        private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        private static uint GetWindowStyle(IntPtr hWnd)
        {
            if (IntPtr.Size == 8) return unchecked((uint)GetWindowLongPtr64(hWnd, GWL_STYLE).ToInt64());
            return unchecked((uint)GetWindowLong32(hWnd, GWL_STYLE));
        }

        private static readonly HashSet<string> ExcludedShellClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Progman",
            "WorkerW",
            "Shell_TrayWnd",
            "Shell_SecondaryTrayWnd",
            "NotifyIconOverflowWindow",
            "DV2ControlHost",
            "TopLevelWindowForOverflowXamlIsland",
            "Windows.UI.Core.CoreWindow"
        };

        public static bool IsFullscreenAppOnPetMonitor(IntPtr petHwnd, int selfProcessId)
        {
            bool anyFullscreen, onPetMonitor;
            DetectFullscreen(petHwnd, selfProcessId, out anyFullscreen, out onPetMonitor);
            return onPetMonitor;
        }

        public static void DetectFullscreen(IntPtr petHwnd, int selfProcessId, out bool anyFullscreen, out bool onPetMonitor)
        {
            anyFullscreen = false;
            onPetMonitor = false;
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero || !IsWindowVisible(fg) || IsIconic(fg)) return;

                uint fgPid;
                GetWindowThreadProcessId(fg, out fgPid);
                if (fgPid == (uint)selfProcessId) return;

                var cls = new StringBuilder(128);
                if (GetClassName(fg, cls, cls.Capacity) > 0 && ExcludedShellClasses.Contains(cls.ToString()))
                    return;

                NativeRect rect;
                if (!GetWindowRect(fg, out rect)) return;

                var fgScreen = WinForms.Screen.FromHandle(fg);
                if (fgScreen == null) return;

                var b = fgScreen.Bounds;
                bool coversFullBounds =
                    rect.Left <= b.Left + 2 &&
                    rect.Top <= b.Top + 2 &&
                    rect.Right >= b.Right - 2 &&
                    rect.Bottom >= b.Bottom - 2;
                if (!coversFullBounds) return;

                var w = fgScreen.WorkingArea;
                bool taskbarTakesSpace =
                    Math.Abs(b.Height - w.Height) > 4 ||
                    Math.Abs(b.Width - w.Width) > 4;
                if (!taskbarTakesSpace)
                {
                    // When taskbar is auto-hidden, distinguish true borderless fullscreen from a normal maximized window.
                    uint style = GetWindowStyle(fg);
                    if ((style & WS_CAPTION) != 0) return;
                }

                anyFullscreen = true;
                var petScreen = petHwnd != IntPtr.Zero ? WinForms.Screen.FromHandle(petHwnd) : WinForms.Screen.PrimaryScreen;
                onPetMonitor = petScreen != null &&
                    string.Equals(fgScreen.DeviceName, petScreen.DeviceName, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                anyFullscreen = false;
                onPetMonitor = false;
            }
        }
    }
}
