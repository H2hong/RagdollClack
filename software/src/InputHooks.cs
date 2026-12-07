using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace RagdollClack
{
    public partial class PetWindow
    {
        // ===================== Win32 Low-Level Hooks & Cursor =====================
        private const int WH_KEYBOARD_LL = 13;
        private const int WH_MOUSE_LL = 14;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;
        private const int WM_MOUSEMOVE = 0x0200;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_RBUTTONUP = 0x0205;
        private const int WM_MOUSEWHEEL = 0x020A;
        private const int VK_CONTROL = 0x11;
        private const int VK_MENU = 0x12;
        private const int VK_SPACE = 0x20;

        private delegate IntPtr LowLevelProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        private long _lastHookKeyTick = -10000;
        private long _lastHookMouseTick = -10000;
        private long _lastRawKeyTick = -10000;
        private long _lastRawMouseMoveTick = -10000;
        private long _lastHotkeyConsumeTick = -10000;
        private long _lastHookSelfHealTick = -10000;
        private long _rawKeySeenCount = 0;
        private int _rawKeysWithoutHook = 0;
        private int _rawMouseWithoutHook = 0;
        private int _hookKeySeenWithoutRaw = 0;
        private long _firstHookKeyWithoutRawTick = 0;
        private bool _rawKeyFallbackToHook = false;
        private int _startupHookRetries = 0;
        private bool _fullscreenSafetySuspended = false;

        private bool IsRawKeyboardPrimary
        {
            get { return _rawInput != null && _rawInput.KeyboardActive && !_rawKeyFallbackToHook; }
        }

        private bool IsRawMousePrimary
        {
            get { return _rawInput != null && _rawInput.MouseActive; }
        }

        private void EnsureRawInputInstalled()
        {
            if (_selfTest || _keyStats == null || _fullscreenSafetySuspended) return;
            if (_rawInput != null) return;
            try
            {
                _rawInput = new RawInputListener(
                    this,
                    _keyStats,
                    () => _settings.Paused,
                    OnRawKeyEvent,
                    OnRawMouseButtonEvent,
                    OnRawMouseMoveEvent);
            }
            catch (Exception ex)
            {
                CrashLog.Write("RawInput.Init", ex);
            }
        }

        private void ScheduleStartupHooks()
        {
            if (_selfTest) return;
            // Install low-level hooks AFTER the WPF Dispatcher message pump is live (prevents cold-boot
            // LowLevelHooksTimeout silent eviction while PetWindow constructor / Show() is still loading).
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)(() =>
            {
                EnsureRawInputInstalled();
                InstallHooks();
                if (_kbHook == IntPtr.Zero || _msHook == IntPtr.Zero)
                {
                    ScheduleHookStartupRetry();
                }
            }));
        }

        private void ScheduleHookStartupRetry()
        {
            if (_selfTest || _startupHookRetries >= 3) return;
            _startupHookRetries++;
            int delayMs = _startupHookRetries * 2500;
            var retryTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMilliseconds(delayMs)
            };
            retryTimer.Tick += (s, e) =>
            {
                retryTimer.Stop();
                if (_selfTest) return;
                EnsureRawInputInstalled();
                if (_kbHook == IntPtr.Zero || _msHook == IntPtr.Zero)
                {
                    InstallHooks();
                    if (_kbHook == IntPtr.Zero || _msHook == IntPtr.Zero)
                    {
                        ScheduleHookStartupRetry();
                    }
                }
            };
            retryTimer.Start();
        }

        private void InstallHooks()
        {
            UninstallHooks();
            _kbProc = KeyboardHookCallback;
            _msProc = MouseHookCallback;
            IntPtr hMod = GetModuleHandle(null);
            _kbHook = SetWindowsHookEx(WH_KEYBOARD_LL, _kbProc, hMod, 0);
            int kbErr = _kbHook == IntPtr.Zero ? Marshal.GetLastWin32Error() : 0;
            _msHook = SetWindowsHookEx(WH_MOUSE_LL, _msProc, hMod, 0);
            int msErr = _msHook == IntPtr.Zero ? Marshal.GetLastWin32Error() : 0;
            if (_kbHook == IntPtr.Zero || _msHook == IntPtr.Zero)
            {
                CrashLog.Write("InputHooks.Install", new Exception(
                    string.Format("SetWindowsHookEx failed: kbHook={0}(err={1}), msHook={2}(err={3})",
                        _kbHook != IntPtr.Zero, kbErr, _msHook != IntPtr.Zero, msErr)));
            }
            _rawKeysWithoutHook = 0;
            _rawMouseWithoutHook = 0;
        }

        private void UninstallHooks()
        {
            if (_kbHook != IntPtr.Zero) { UnhookWindowsHookEx(_kbHook); _kbHook = IntPtr.Zero; }
            if (_msHook != IntPtr.Zero) { UnhookWindowsHookEx(_msHook); _msHook = IntPtr.Zero; }
        }

        private void ReinstallHooks()
        {
            if (_selfTest || _fullscreenSafetySuspended) return;
            try
            {
                PruneReleasedHeldKeys();
                InstallHooks();
            }
            catch (Exception ex)
            {
                CrashLog.Write("InputHooks.Reinstall", ex);
            }
        }

        private void SetFullscreenSafetySuspended(bool suspended)
        {
            if (_fullscreenSafetySuspended == suspended) return;
            _fullscreenSafetySuspended = suspended;
            if (suspended)
            {
                // Anti-cheat safe mode: completely detach all LL hooks & Raw Input sinks while fullscreen game runs.
                UninstallHooks();
                if (_rawInput != null)
                {
                    try { _rawInput.Dispose(); } catch { }
                    _rawInput = null;
                }
                _heldVks.Clear();
                ClearDesktopInputFeedback();
            }
            else if (!_selfTest)
            {
                _rawKeyFallbackToHook = false;
                _hookKeySeenWithoutRaw = 0;
                EnsureRawInputInstalled();
                ReinstallHooks();
            }
        }

        internal void RefreshInputListeners()
        {
            if (_selfTest || _fullscreenSafetySuspended) return;
            try
            {
                if (_rawInput != null)
                {
                    try { _rawInput.Dispose(); } catch { }
                    _rawInput = null;
                }
                _rawKeyFallbackToHook = false;
                _hookKeySeenWithoutRaw = 0;
                EnsureRawInputInstalled();
                ReinstallHooks();
            }
            catch (Exception ex)
            {
                CrashLog.Write("InputHooks.Refresh", ex);
            }
        }

        private void PruneReleasedHeldKeys()
        {
            if (_heldVks.Count == 0) return;
            var stale = new System.Collections.Generic.List<int>();
            foreach (int vk in _heldVks)
            {
                if ((GetAsyncKeyState(vk) & 0x8000) == 0)
                {
                    stale.Add(vk);
                }
            }
            for (int i = 0; i < stale.Count; i++)
            {
                HandleGlobalKeyUp(stale[i]);
            }
        }

        private void MaybeSelfHealHooks(long nowTick, bool isKeyboard)
        {
            // Never reinstall low-level hooks during fullscreen games/apps (avoids unnecessary hook churn around anti-cheat).
            if (_selfTest || _fullscreenHidden || _fullscreenSafetySuspended) return;
            if (isKeyboard)
            {
                if (nowTick - _lastHookKeyTick > 3000)
                {
                    _rawKeysWithoutHook++;
                    if (_rawKeysWithoutHook >= 3 && nowTick - _lastHookSelfHealTick > 15000)
                    {
                        _lastHookSelfHealTick = nowTick;
                        _rawKeysWithoutHook = 0;
                        Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)ReinstallHooks);
                    }
                }
                else _rawKeysWithoutHook = 0;
            }
            else
            {
                if (nowTick - _lastHookMouseTick > 3000)
                {
                    _rawMouseWithoutHook++;
                    if (_rawMouseWithoutHook >= 3 && nowTick - _lastHookSelfHealTick > 15000)
                    {
                        _lastHookSelfHealTick = nowTick;
                        _rawMouseWithoutHook = 0;
                        Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)ReinstallHooks);
                    }
                }
                else _rawMouseWithoutHook = 0;
            }
        }

        private void OnRawKeyEvent(int vk, bool isKeyUp)
        {
            long nowTick = _clock.ElapsedMilliseconds;
            _rawKeySeenCount++;
            _lastRawKeyTick = nowTick;
            if (_rawKeyFallbackToHook) _rawKeyFallbackToHook = false;

            // Ignore the single Space swallowed by Ctrl+Alt+Space global hotkey
            if (!isKeyUp && vk == VK_SPACE && (nowTick - _lastHotkeyConsumeTick) < 120)
                return;

            if (isKeyUp) HandleGlobalKeyUp(vk);
            else HandleGlobalKeyDown(vk);

            if (!isKeyUp) MaybeSelfHealHooks(nowTick, isKeyboard: true);
        }

        private void OnRawMouseButtonEvent(int msg)
        {
            long nowTick = _clock.ElapsedMilliseconds;
            POINT pt;
            int sx = 0, sy = 0;
            if (GetCursorPos(out pt)) { sx = pt.x; sy = pt.y; }
            HandleGlobalMouseEvent(msg, sx, sy);
            if (msg == WM_LBUTTONDOWN || msg == WM_RBUTTONDOWN)
            {
                MaybeSelfHealHooks(nowTick, isKeyboard: false);
            }
        }

        private void OnRawMouseMoveEvent(int dx, int dy)
        {
            long nowTick = _clock.ElapsedMilliseconds;
            // Only fall back to Raw Input mouse movement when WH_MOUSE_LL is silent (e.g. blocked in fullscreen game)
            if (nowTick - _lastHookMouseTick < 250) return;

            // Record relative distance even when a 3D/FPS game locks cursor position!
            if (_keyStats != null && !_settings.Paused)
            {
                _keyStats.RecordScreenMove(dx, dy);
            }
            if (nowTick - _lastRawMouseMoveTick >= 22)
            {
                _lastRawMouseMoveTick = nowTick;
                POINT pt;
                if (GetCursorPos(out pt))
                {
                    HandleGlobalMouseEvent(WM_MOUSEMOVE, pt.x, pt.y, recordMoveStats: false);
                }
            }
            MaybeSelfHealHooks(nowTick, isKeyboard: false);
        }

        private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                long nowTick = _clock.ElapsedMilliseconds;
                _lastHookKeyTick = nowTick;
                int msg = wParam.ToInt32();
                int vk = Marshal.ReadInt32(lParam);
                if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                {
                    // Global uTools-style hotkey: Ctrl + Alt + Space opens/toggles the translucent command panel!
                    if (vk == VK_SPACE &&
                        (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0 &&
                        (GetAsyncKeyState(VK_MENU) & 0x8000) != 0)
                    {
                        _lastHotkeyConsumeTick = nowTick;
                        Dispatcher.BeginInvoke((Action)TogglePalette);
                        return (IntPtr)1;
                    }

                    // Safeguard for exotic virtual environments where Raw Input registered but never delivers WM_INPUT
                    if (IsRawKeyboardPrimary && _rawKeySeenCount == 0)
                    {
                        if (_hookKeySeenWithoutRaw == 0) _firstHookKeyWithoutRawTick = nowTick;
                        _hookKeySeenWithoutRaw++;
                        if (_hookKeySeenWithoutRaw >= 2 && (nowTick - _firstHookKeyWithoutRawTick) >= 150)
                        {
                            _rawKeyFallbackToHook = true;
                        }
                    }

                    if (!IsRawKeyboardPrimary)
                    {
                        Dispatcher.BeginInvoke((Action)(() => HandleGlobalKeyDown(vk)));
                    }
                }
                else if (msg == WM_KEYUP || msg == WM_SYSKEYUP)
                {
                    if (!IsRawKeyboardPrimary)
                    {
                        Dispatcher.BeginInvoke((Action)(() => HandleGlobalKeyUp(vk)));
                    }
                }
            }
            return CallNextHookEx(_kbHook, nCode, wParam, lParam);
        }

        private long _lastMouseHookTick = -1000;
        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                long nowTick = _clock.ElapsedMilliseconds;
                _lastHookMouseTick = nowTick;
                int msg = wParam.ToInt32();
                if (msg == WM_MOUSEWHEEL)
                {
                    // Ctrl + Mouse Wheel while hovering over the pet -> smooth zoom without scrolling apps behind!
                    if (HasDesktopSurface && !_settings.DodgeMode && (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0)
                    {
                        var info = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
                        if (info.pt.x >= _winPxLeft && info.pt.x <= _winPxRight &&
                            info.pt.y >= _winPxTop && info.pt.y <= _winPxBottom)
                        {
                            int delta = (short)((info.mouseData >> 16) & 0xFFFF);
                            if (delta != 0)
                            {
                                _lastHookZoomTick = nowTick;
                                Dispatcher.BeginInvoke((Action)(() => HandleCtrlWheelZoom(delta)));
                                return (IntPtr)1; // Consume wheel so background app doesn't zoom accidentally
                            }
                        }
                    }
                }
                else if (msg == WM_MOUSEMOVE)
                {
                    if ((nowTick - _lastMouseHookTick) >= 18)
                    {
                        _lastMouseHookTick = nowTick;
                        var info = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
                        int sx = info.pt.x;
                        int sy = info.pt.y;
                        if (_settings.DodgeMode && !_settings.BackgroundMode)
                        {
                            Dispatcher.BeginInvoke(DispatcherPriority.Input, (Action)(() =>
                            {
                                PollDodge(_clock.Elapsed.TotalSeconds);
                                HandleGlobalMouseEvent(msg, sx, sy);
                            }));
                        }
                        else Dispatcher.BeginInvoke((Action)(() => HandleGlobalMouseEvent(msg, sx, sy)));
                    }
                }
                else if (msg == WM_LBUTTONDOWN || msg == WM_LBUTTONUP || msg == WM_RBUTTONDOWN || msg == WM_RBUTTONUP)
                {
                    // Mouse buttons are driven by RawInputListener when active (zero double-counting);
                    // keep WH_MOUSE_LL fallback when Raw Input mouse registration is unavailable.
                    if (!IsRawMousePrimary)
                    {
                        var info = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
                        int sx = info.pt.x;
                        int sy = info.pt.y;
                        Dispatcher.BeginInvoke((Action)(() => HandleGlobalMouseEvent(msg, sx, sy)));
                    }
                }
            }
            return CallNextHookEx(_msHook, nCode, wParam, lParam);
        }

    }
}
