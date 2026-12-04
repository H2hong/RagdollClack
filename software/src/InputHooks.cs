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

        private void InstallHooks()
        {
            UninstallHooks();
            _kbProc = KeyboardHookCallback;
            _msProc = MouseHookCallback;
            using (var proc = Process.GetCurrentProcess())
            using (var mod = proc.MainModule)
            {
                IntPtr hMod = GetModuleHandle(mod.ModuleName);
                _kbHook = SetWindowsHookEx(WH_KEYBOARD_LL, _kbProc, hMod, 0);
                _msHook = SetWindowsHookEx(WH_MOUSE_LL, _msProc, hMod, 0);
            }
        }

        private void UninstallHooks()
        {
            if (_kbHook != IntPtr.Zero) { UnhookWindowsHookEx(_kbHook); _kbHook = IntPtr.Zero; }
            if (_msHook != IntPtr.Zero) { UnhookWindowsHookEx(_msHook); _msHook = IntPtr.Zero; }
        }

        private void ReinstallHooks()
        {
            if (_selfTest) return;
            try { InstallHooks(); } catch { }
        }

        private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                int vk = Marshal.ReadInt32(lParam);
                if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                {
                    // Global uTools-style hotkey: Ctrl + Alt + Space opens/toggles the translucent command panel!
                    if (vk == VK_SPACE &&
                        (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0 &&
                        (GetAsyncKeyState(VK_MENU) & 0x8000) != 0)
                    {
                        Dispatcher.BeginInvoke((Action)TogglePalette);
                        return (IntPtr)1;
                    }
                    Dispatcher.BeginInvoke((Action)(() => HandleGlobalKeyDown(vk)));
                }
                else if (msg == WM_KEYUP || msg == WM_SYSKEYUP)
                {
                    Dispatcher.BeginInvoke((Action)(() => HandleGlobalKeyUp(vk)));
                }
            }
            return CallNextHookEx(_kbHook, nCode, wParam, lParam);
        }

        private long _lastMouseHookTick = -1000;
        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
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
                                _lastHookZoomTick = _clock.ElapsedMilliseconds;
                                Dispatcher.BeginInvoke((Action)(() => HandleCtrlWheelZoom(delta)));
                                return (IntPtr)1; // Consume wheel so background app doesn't zoom accidentally
                            }
                        }
                    }
                }
                else if (msg == WM_MOUSEMOVE || msg == WM_LBUTTONDOWN || msg == WM_LBUTTONUP || msg == WM_RBUTTONDOWN || msg == WM_RBUTTONUP)
                {
                    long nowTick = _clock.ElapsedMilliseconds;
                    if (msg != WM_MOUSEMOVE || (nowTick - _lastMouseHookTick) >= 18)
                    {
                        _lastMouseHookTick = nowTick;
                        var info = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
                        int sx = info.pt.x;
                        int sy = info.pt.y;
                        if (_settings.DodgeMode && !_settings.BackgroundMode && msg == WM_MOUSEMOVE)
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
            }
            return CallNextHookEx(_msHook, nCode, wParam, lParam);
        }

    }
}
