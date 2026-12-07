using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace RagdollClack
{
    internal sealed class KeyStatsSaveData
    {
        // Keyboard stats (100% independent of mouse)
        public long TotalPresses = 0;
        public long TodayPresses = 0;
        public string TodayDate = "";
        public string FirstRecordDate = "";
        public Dictionary<string, long> TotalCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, long> TodayCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

        // Mouse stats (100% independent of keyboard; true screen physical distance from hardware EDID mm)
        public double TotalScreenMeters = 0.0;
        public double TodayScreenMeters = 0.0;
        public double TotalScreenPixels = 0.0;
        public double TodayScreenPixels = 0.0;
        public long TotalMouseClicks = 0;
        public long TodayMouseClicks = 0;
        public long TotalWheelSteps = 0;
        public long TodayWheelSteps = 0;
        public Dictionary<string, long> TotalMouseCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, long> TodayMouseCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
    }

    internal sealed class MonitorPhysicalInfo
    {
        private const int HORZSIZE = 4;        // Physical width in mm (from monitor EDID)
        private const int VERTSIZE = 6;        // Physical height in mm (from monitor EDID)
        private const int HORZRES = 8;
        private const int VERTRES = 10;
        private const int DESKTOPVERTRES = 117; // True physical vertical pixels (DPI-aware)
        private const int DESKTOPHORZRES = 118; // True physical horizontal pixels (DPI-aware)

        [DllImport("gdi32.dll")]
        private static extern int GetDeviceCaps(IntPtr hdc, int nIndex);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        public int WidthMm;
        public int HeightMm;
        public int WidthPx;
        public int HeightPx;
        public double MmPerPxX;
        public double MmPerPxY;
        public bool FromHardwareEdid;

        public double AvgMmPerPx
        {
            get { return 0.5 * (MmPerPxX + MmPerPxY); }
        }

        public static MonitorPhysicalInfo Detect()
        {
            var info = new MonitorPhysicalInfo
            {
                WidthMm = 508,
                HeightMm = 286,
                WidthPx = 1920,
                HeightPx = 1080,
                MmPerPxX = 0.2646,
                MmPerPxY = 0.2646,
                FromHardwareEdid = false
            };

            IntPtr dc = IntPtr.Zero;
            try
            {
                dc = GetDC(IntPtr.Zero);
                if (dc != IntPtr.Zero)
                {
                    int wMm = GetDeviceCaps(dc, HORZSIZE);
                    int hMm = GetDeviceCaps(dc, VERTSIZE);
                    int wPx = GetDeviceCaps(dc, DESKTOPHORZRES);
                    int hPx = GetDeviceCaps(dc, DESKTOPVERTRES);
                    if (wPx <= 0) wPx = GetDeviceCaps(dc, HORZRES);
                    if (hPx <= 0) hPx = GetDeviceCaps(dc, VERTRES);

                    if (wPx > 0 && hPx > 0)
                    {
                        info.WidthPx = wPx;
                        info.HeightPx = hPx;
                    }
                    if (wMm >= 120 && wMm <= 2500 && hMm >= 80 && hMm <= 1600 && wPx >= 640 && hPx >= 480)
                    {
                        double mx = (double)wMm / wPx;
                        double my = (double)hMm / hPx;
                        if (mx >= 0.08 && mx <= 0.80 && my >= 0.08 && my <= 0.80)
                        {
                            info.WidthMm = wMm;
                            info.HeightMm = hMm;
                            info.MmPerPxX = mx;
                            info.MmPerPxY = my;
                            info.FromHardwareEdid = true;
                        }
                    }
                }
            }
            catch { }
            finally
            {
                if (dc != IntPtr.Zero)
                {
                    try { ReleaseDC(IntPtr.Zero, dc); } catch { }
                }
            }
            return info;
        }
    }

    internal sealed class KeyMeta
    {
        public string KeyId;
        public string CapLabel;
        public string DisplayName;
        public string Category; // letter, common, number, symbol, func, numpad, mouse_btn, mouse_wheel

        public KeyMeta(string keyId, string capLabel, string displayName, string category)
        {
            KeyId = keyId;
            CapLabel = capLabel;
            DisplayName = displayName;
            Category = category;
        }
    }

    internal sealed class KeyRankEntry
    {
        public int Rank;
        public string KeyId;
        public string CapLabel;
        public string DisplayName;
        public string Category;
        public string CategoryLabel;
        public long Count;
        public double SharePercent;
        public double BarRatio;
    }

    /// <summary>
    /// Unified Windows Raw Input (WM_INPUT + RIDEV_INPUTSINK) background listener hosted on a dedicated
    /// message-only window (HWND_MESSAGE). Captures global keyboard + all 5 mouse buttons + wheel + relative
    /// motion cleanly even when the pet window is hidden (fullscreen/background mode) or when Windows drops
    /// low-level hooks during cold boot / startup stalls.
    /// </summary>
    internal sealed class RawInputListener : IDisposable
    {
        private const int WM_INPUT = 0x00FF;
        private const uint RID_INPUT = 0x10000003;
        private const uint RIM_TYPEMOUSE = 0;
        private const uint RIM_TYPEKEYBOARD = 1;
        private const uint RIDEV_REMOVE = 0x00000001;
        private const uint RIDEV_INPUTSINK = 0x00000100;

        private const ushort RI_MOUSE_LEFT_BUTTON_DOWN = 0x0001;
        private const ushort RI_MOUSE_LEFT_BUTTON_UP = 0x0002;
        private const ushort RI_MOUSE_RIGHT_BUTTON_DOWN = 0x0004;
        private const ushort RI_MOUSE_RIGHT_BUTTON_UP = 0x0008;
        private const ushort RI_MOUSE_MIDDLE_BUTTON_DOWN = 0x0010;
        private const ushort RI_MOUSE_BUTTON_4_DOWN = 0x0040;
        private const ushort RI_MOUSE_BUTTON_5_DOWN = 0x0100;
        private const ushort RI_MOUSE_WHEEL = 0x0400;
        private const ushort MOUSE_MOVE_ABSOLUTE = 0x0001;

        private const ushort RI_KEY_BREAK = 0x0001;
        private const ushort RI_KEY_E0 = 0x0002;

        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_RBUTTONUP = 0x0205;

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTDEVICE
        {
            public ushort usUsagePage;
            public ushort usUsage;
            public uint dwFlags;
            public IntPtr hwndTarget;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTHEADER
        {
            public uint dwType;
            public uint dwSize;
            public IntPtr hDevice;
            public IntPtr wParam;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct RAWMOUSE
        {
            [FieldOffset(0)] public ushort usFlags;
            [FieldOffset(4)] public ushort usButtonFlags;
            [FieldOffset(6)] public short usButtonData;
            [FieldOffset(8)] public uint ulRawButtons;
            [FieldOffset(12)] public int lLastX;
            [FieldOffset(16)] public int lLastY;
            [FieldOffset(20)] public uint ulExtraInformation;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWKEYBOARD
        {
            public ushort MakeCode;
            public ushort Flags;
            public ushort Reserved;
            public ushort VKey;
            public uint Message;
            public uint ExtraInformation;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] pRawInputDevices, uint uiNumDevices, uint cbSize);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputData(IntPtr hRawInput, uint uiCommand, IntPtr pData, ref uint pcbSize, uint cbSizeHeader);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

        private readonly KeyStatsEngine _engine;
        private readonly Func<bool> _isPaused;
        private readonly Action<int, bool> _onRawKey;
        private readonly Action<int> _onRawMouseButton;
        private readonly Action<int, int> _onRawMouseMove;
        private readonly int _headerSize;
        private readonly int _keyboardMinSize;
        private readonly int _mouseMinSize;
        private HwndSource _source;
        private bool _ownsSource;
        private IntPtr _buf;
        private uint _bufSize;
        private bool _disposed;

        public bool MouseActive { get; private set; }
        public bool KeyboardActive { get; private set; }

        public RawInputListener(
            Window fallbackWindow,
            KeyStatsEngine engine,
            Func<bool> isPaused,
            Action<int, bool> onRawKey,
            Action<int> onRawMouseButton,
            Action<int, int> onRawMouseMove)
        {
            _engine = engine;
            _isPaused = isPaused;
            _onRawKey = onRawKey;
            _onRawMouseButton = onRawMouseButton;
            _onRawMouseMove = onRawMouseMove;
            _headerSize = Marshal.SizeOf(typeof(RAWINPUTHEADER));
            _keyboardMinSize = _headerSize + Marshal.SizeOf(typeof(RAWKEYBOARD));
            _mouseMinSize = _headerSize + 20;
            _bufSize = 256;
            _buf = Marshal.AllocHGlobal((int)_bufSize);

            IntPtr hwnd = IntPtr.Zero;
            try
            {
                // Dedicated message-only HWND stays alive regardless of PetWindow Hide()/Show()!
                var p = new HwndSourceParameters("RagdollClack_RawInputSink")
                {
                    Width = 0,
                    Height = 0,
                    WindowStyle = 0,
                    ParentWindow = new IntPtr(-3) // HWND_MESSAGE
                };
                _source = new HwndSource(p);
                _ownsSource = true;
                hwnd = _source.Handle;
            }
            catch (Exception ex)
            {
                CrashLog.Write("RawInput.CreateMessageWindow", ex);
                _source = null;
                _ownsSource = false;
            }

            if (hwnd == IntPtr.Zero && fallbackWindow != null)
            {
                try
                {
                    var helper = new WindowInteropHelper(fallbackWindow);
                    hwnd = helper.EnsureHandle();
                    _source = HwndSource.FromHwnd(hwnd);
                    _ownsSource = false;
                }
                catch { }
            }

            if (hwnd == IntPtr.Zero || _source == null) return;

            uint devSize = (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE));
            var both = new RAWINPUTDEVICE[2];
            both[0].usUsagePage = 0x01; // Generic Desktop Controls
            both[0].usUsage = 0x02;     // Mouse
            both[0].dwFlags = RIDEV_INPUTSINK;
            both[0].hwndTarget = hwnd;

            both[1].usUsagePage = 0x01; // Generic Desktop Controls
            both[1].usUsage = 0x06;     // Keyboard
            both[1].dwFlags = RIDEV_INPUTSINK;
            both[1].hwndTarget = hwnd;

            if (RegisterRawInputDevices(both, 2, devSize))
            {
                MouseActive = true;
                KeyboardActive = true;
            }
            else
            {
                int errBoth = Marshal.GetLastWin32Error();
                var singleMouse = new[] { both[0] };
                var singleKb = new[] { both[1] };
                MouseActive = RegisterRawInputDevices(singleMouse, 1, devSize);
                int errMouse = MouseActive ? 0 : Marshal.GetLastWin32Error();
                KeyboardActive = RegisterRawInputDevices(singleKb, 1, devSize);
                int errKb = KeyboardActive ? 0 : Marshal.GetLastWin32Error();
                if (!MouseActive || !KeyboardActive)
                {
                    CrashLog.Write("RawInput.Register", new Exception(
                        string.Format("RegisterRawInputDevices partial/failed: bothErr={0}, mouseOk={1}({2}), kbOk={3}({4})",
                            errBoth, MouseActive, errMouse, KeyboardActive, errKb)));
                }
            }

            if (MouseActive || KeyboardActive)
            {
                _source.AddHook(WndProc);
            }
        }

        internal static int NormalizeRawVKey(ushort rawVKey, ushort makeCode, ushort flags)
        {
            if (rawVKey == 0 || rawVKey == 0xFF) return 0;
            bool isE0 = (flags & RI_KEY_E0) != 0;
            if (rawVKey == 0x10) // VK_SHIFT -> VK_LSHIFT / VK_RSHIFT
            {
                uint mapped = makeCode != 0 ? MapVirtualKey(makeCode, 3) : 0; // MAPVK_VSC_TO_VK_EX
                if (mapped == 0xA0 || mapped == 0xA1) return (int)mapped;
                return makeCode == 0x36 ? 0xA1 : 0xA0;
            }
            if (rawVKey == 0x11) // VK_CONTROL -> VK_LCONTROL / VK_RCONTROL
                return isE0 ? 0xA3 : 0xA2;
            if (rawVKey == 0x12) // VK_MENU -> VK_LMENU / VK_RMENU
                return isE0 ? 0xA5 : 0xA4;
            return rawVKey;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_INPUT && !_disposed)
            {
                ProcessRawInput(lParam);
            }
            return IntPtr.Zero;
        }

        private void ProcessRawInput(IntPtr hRawInput)
        {
            uint size = _bufSize;
            uint res = GetRawInputData(hRawInput, RID_INPUT, _buf, ref size, (uint)_headerSize);
            if (res == unchecked((uint)-1))
            {
                uint needed = 0;
                if (GetRawInputData(hRawInput, RID_INPUT, IntPtr.Zero, ref needed, (uint)_headerSize) == 0 && needed > _bufSize && needed <= 4096)
                {
                    Marshal.FreeHGlobal(_buf);
                    _bufSize = needed;
                    _buf = Marshal.AllocHGlobal((int)_bufSize);
                    size = _bufSize;
                    res = GetRawInputData(hRawInput, RID_INPUT, _buf, ref size, (uint)_headerSize);
                }
                else
                {
                    return;
                }
            }
            if (res == unchecked((uint)-1) || res < _headerSize) return;

            var hdr = (RAWINPUTHEADER)Marshal.PtrToStructure(_buf, typeof(RAWINPUTHEADER));
            if (hdr.dwType == RIM_TYPEKEYBOARD)
            {
                if (res < _keyboardMinSize || _onRawKey == null) return;
                IntPtr kbPtr = new IntPtr(_buf.ToInt64() + _headerSize);
                var rk = (RAWKEYBOARD)Marshal.PtrToStructure(kbPtr, typeof(RAWKEYBOARD));
                int vk = NormalizeRawVKey(rk.VKey, rk.MakeCode, rk.Flags);
                if (vk == 0) return;
                bool isKeyUp = (rk.Flags & RI_KEY_BREAK) != 0;
                _onRawKey(vk, isKeyUp);
                return;
            }

            if (hdr.dwType != RIM_TYPEMOUSE || res < _mouseMinSize) return;

            IntPtr mousePtr = new IntPtr(_buf.ToInt64() + _headerSize);
            var rm = (RAWMOUSE)Marshal.PtrToStructure(mousePtr, typeof(RAWMOUSE));
            bool paused = _isPaused != null && _isPaused();

            ushort bf = rm.usButtonFlags;
            if (!paused && _engine != null)
            {
                if ((bf & RI_MOUSE_LEFT_BUTTON_DOWN) != 0) _engine.RecordMouseAction("MouseLeft", 1, true);
                if ((bf & RI_MOUSE_RIGHT_BUTTON_DOWN) != 0) _engine.RecordMouseAction("MouseRight", 1, true);
                if ((bf & RI_MOUSE_MIDDLE_BUTTON_DOWN) != 0) _engine.RecordMouseAction("MouseMiddle", 1, true);
                if ((bf & RI_MOUSE_BUTTON_4_DOWN) != 0) _engine.RecordMouseAction("MouseX1", 1, true);
                if ((bf & RI_MOUSE_BUTTON_5_DOWN) != 0) _engine.RecordMouseAction("MouseX2", 1, true);
                if ((bf & RI_MOUSE_WHEEL) != 0 && rm.usButtonData != 0)
                {
                    int steps = Math.Max(1, (int)Math.Round(Math.Abs((double)rm.usButtonData) / 120.0));
                    _engine.RecordMouseAction(rm.usButtonData > 0 ? "WheelUp" : "WheelDown", steps, false);
                }
            }

            if (_onRawMouseButton != null && bf != 0)
            {
                if (!paused && (bf & RI_MOUSE_LEFT_BUTTON_DOWN) != 0) _onRawMouseButton(WM_LBUTTONDOWN);
                if ((bf & RI_MOUSE_LEFT_BUTTON_UP) != 0) _onRawMouseButton(WM_LBUTTONUP);
                if (!paused && (bf & RI_MOUSE_RIGHT_BUTTON_DOWN) != 0) _onRawMouseButton(WM_RBUTTONDOWN);
                if ((bf & RI_MOUSE_RIGHT_BUTTON_UP) != 0) _onRawMouseButton(WM_RBUTTONUP);
            }

            if (!paused && _onRawMouseMove != null && (rm.usFlags & MOUSE_MOVE_ABSOLUTE) == 0 && (rm.lLastX != 0 || rm.lLastY != 0))
            {
                _onRawMouseMove(rm.lLastX, rm.lLastY);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                uint devSize = (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE));
                var remove = new List<RAWINPUTDEVICE>(2);
                if (MouseActive)
                    remove.Add(new RAWINPUTDEVICE { usUsagePage = 0x01, usUsage = 0x02, dwFlags = RIDEV_REMOVE, hwndTarget = IntPtr.Zero });
                if (KeyboardActive)
                    remove.Add(new RAWINPUTDEVICE { usUsagePage = 0x01, usUsage = 0x06, dwFlags = RIDEV_REMOVE, hwndTarget = IntPtr.Zero });
                if (remove.Count > 0)
                    RegisterRawInputDevices(remove.ToArray(), (uint)remove.Count, devSize);
            }
            catch { }
            MouseActive = false;
            KeyboardActive = false;
            if (_source != null)
            {
                try { _source.RemoveHook(WndProc); } catch { }
                if (_ownsSource)
                {
                    try { _source.Dispose(); } catch { }
                }
                _source = null;
                _ownsSource = false;
            }
            if (_buf != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_buf);
                _buf = IntPtr.Zero;
            }
        }
    }

    internal sealed class KeyStatsEngine
    {
        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };
        private readonly string _savePath;
        private bool _dirty = false;
        private double _dirtyAge = 0;

        public readonly MonitorPhysicalInfo Monitor;
        public KeyStatsSaveData SaveData = new KeyStatsSaveData();
        public bool ReadOnlyMode = false;
        public long Revision { get; private set; }
        public long MouseMoveRevision { get; private set; }
        public long MouseActionRevision { get; private set; }

        private static readonly Dictionary<int, KeyMeta> VkMap = BuildVkMap();
        private static readonly Dictionary<string, KeyMeta> IdMap = BuildIdMap(VkMap);
        private static readonly Dictionary<string, KeyMeta> MouseMetaMap = BuildMouseMetaMap();
        private static readonly string[] OrderedMouseIds = { "MouseLeft", "MouseRight", "MouseMiddle", "MouseX1", "MouseX2", "WheelUp", "WheelDown" };

        public KeyStatsEngine(string baseDir)
        {
            Monitor = MonitorPhysicalInfo.Detect();
            _savePath = System.IO.Path.Combine(baseDir, "key_stats.json");
            LoadSave();
            EnsureTodayDate();
        }

        private static Dictionary<int, KeyMeta> BuildVkMap()
        {
            var m = new Dictionary<int, KeyMeta>();

            for (int vk = 0x41; vk <= 0x5A; vk++)
            {
                string ch = ((char)vk).ToString();
                m[vk] = new KeyMeta(ch, ch, "字母 " + ch, "letter");
            }
            for (int vk = 0x30; vk <= 0x39; vk++)
            {
                string ch = ((char)vk).ToString();
                m[vk] = new KeyMeta(ch, ch, "数字 " + ch, "number");
            }
            for (int d = 0; d <= 9; d++)
            {
                string id = "Num" + d;
                m[0x60 + d] = new KeyMeta(id, "Num" + d, "小键盘 " + d, "numpad");
            }
            m[0x6A] = new KeyMeta("Num*", "Num*", "小键盘 *", "numpad");
            m[0x6B] = new KeyMeta("Num+", "Num+", "小键盘 +", "numpad");
            m[0x6D] = new KeyMeta("Num-", "Num-", "小键盘 -", "numpad");
            m[0x6E] = new KeyMeta("Num.", "Num.", "小键盘 .", "numpad");
            m[0x6F] = new KeyMeta("Num/", "Num/", "小键盘 /", "numpad");
            m[0x90] = new KeyMeta("NumLock", "Num", "小键盘锁", "numpad");

            for (int i = 1; i <= 12; i++)
            {
                string f = "F" + i;
                m[0x70 + (i - 1)] = new KeyMeta(f, f, "功能键 " + f, "func");
            }

            var shift = new KeyMeta("Shift", "Shift", "Shift 上档", "common");
            m[0x10] = shift; m[0xA0] = shift; m[0xA1] = shift;

            var ctrl = new KeyMeta("Ctrl", "Ctrl", "Ctrl 控制", "common");
            m[0x11] = ctrl; m[0xA2] = ctrl; m[0xA3] = ctrl;

            var alt = new KeyMeta("Alt", "Alt", "Alt 切换", "common");
            m[0x12] = alt; m[0xA4] = alt; m[0xA5] = alt;

            var win = new KeyMeta("Win", "Win", "Win 徽标", "common");
            m[0x5B] = win; m[0x5C] = win;

            m[0x20] = new KeyMeta("Space", "Space", "空格", "common");
            m[0x0D] = new KeyMeta("Enter", "Enter", "回车", "common");
            m[0x08] = new KeyMeta("Backspace", "⌫", "退格 Backspace", "common");
            m[0x09] = new KeyMeta("Tab", "Tab", "制表 Tab", "common");
            m[0x1B] = new KeyMeta("Esc", "Esc", "退出 Esc", "common");
            m[0x14] = new KeyMeta("CapsLock", "Caps", "大写锁定", "common");
            m[0x2E] = new KeyMeta("Del", "Del", "删除 Delete", "common");
            m[0x5D] = new KeyMeta("Menu", "Menu", "菜单键", "common");

            m[0x26] = new KeyMeta("Up", "↑", "方向上", "func");
            m[0x28] = new KeyMeta("Down", "↓", "方向下", "func");
            m[0x25] = new KeyMeta("Left", "←", "方向左", "func");
            m[0x27] = new KeyMeta("Right", "→", "方向右", "func");
            m[0x2D] = new KeyMeta("Ins", "Ins", "插入 Insert", "func");
            m[0x24] = new KeyMeta("Home", "Home", "行首 Home", "func");
            m[0x23] = new KeyMeta("End", "End", "行尾 End", "func");
            m[0x21] = new KeyMeta("PgUp", "PgUp", "上一页", "func");
            m[0x22] = new KeyMeta("PgDn", "PgDn", "下一页", "func");
            m[0x2C] = new KeyMeta("PrtSc", "PrtSc", "截屏 PrintScreen", "func");
            m[0x91] = new KeyMeta("ScrLk", "ScrLk", "滚动锁定", "func");
            m[0x13] = new KeyMeta("Pause", "Pause", "暂停键", "func");

            m[0xAD] = new KeyMeta("Mute", "静音", "音量静音", "func");
            m[0xAE] = new KeyMeta("Vol-", "Vol-", "音量减", "func");
            m[0xAF] = new KeyMeta("Vol+", "Vol+", "音量加", "func");
            m[0xB3] = new KeyMeta("Play", "播放", "播放/暂停", "func");
            m[0xB0] = new KeyMeta("Next", "下一首", "媒体下一首", "func");
            m[0xB1] = new KeyMeta("Prev", "上一首", "媒体上一首", "func");

            m[0xC0] = new KeyMeta("`", "`", "反引号 ` ~", "symbol");
            m[0xBD] = new KeyMeta("-", "-", "减号 - _", "symbol");
            m[0xBB] = new KeyMeta("=", "=", "等号 = +", "symbol");
            m[0xDB] = new KeyMeta("[", "[", "左方括号 [ {", "symbol");
            m[0xDD] = new KeyMeta("]", "]", "右方括号 ] }", "symbol");
            m[0xDC] = new KeyMeta("\\", "\\", "反斜杠 \\ |", "symbol");
            m[0xBA] = new KeyMeta(";", ";", "分号 ; :", "symbol");
            m[0xDE] = new KeyMeta("'", "'", "引号 ' \"", "symbol");
            m[0xBC] = new KeyMeta(",", ",", "逗号 , <", "symbol");
            m[0xBE] = new KeyMeta(".", ".", "句号 . >", "symbol");
            m[0xBF] = new KeyMeta("/", "/", "斜杠 / ?", "symbol");

            return m;
        }

        private static Dictionary<string, KeyMeta> BuildIdMap(Dictionary<int, KeyMeta> vkMap)
        {
            var idMap = new Dictionary<string, KeyMeta>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in vkMap)
            {
                if (!idMap.ContainsKey(kv.Value.KeyId))
                {
                    idMap[kv.Value.KeyId] = kv.Value;
                }
            }
            return idMap;
        }

        private static Dictionary<string, KeyMeta> BuildMouseMetaMap()
        {
            return new Dictionary<string, KeyMeta>(StringComparer.OrdinalIgnoreCase)
            {
                { "MouseLeft",   new KeyMeta("MouseLeft",   "左键",   "鼠标左键",       "mouse_btn") },
                { "MouseRight",  new KeyMeta("MouseRight",  "右键",   "鼠标右键",       "mouse_btn") },
                { "MouseMiddle", new KeyMeta("MouseMiddle", "中键",   "滚轮中键",       "mouse_btn") },
                { "MouseX1",     new KeyMeta("MouseX1",     "侧键1",  "后退侧键 (X1)",  "mouse_btn") },
                { "MouseX2",     new KeyMeta("MouseX2",     "侧键2",  "前进侧键 (X2)",  "mouse_btn") },
                { "WheelUp",     new KeyMeta("WheelUp",     "滚轮↑",  "滚轮向上滑动",   "mouse_wheel") },
                { "WheelDown",   new KeyMeta("WheelDown",   "滚轮↓",  "滚轮向下滑动",   "mouse_wheel") }
            };
        }

        public static string GetCategoryLabel(string category)
        {
            if (category == "letter") return "字母";
            if (category == "common") return "常用";
            if (category == "number") return "数字";
            if (category == "symbol") return "符号";
            if (category == "func") return "功能";
            if (category == "numpad") return "小键盘";
            if (category == "mouse_btn") return "鼠标按键";
            if (category == "mouse_wheel") return "鼠标滚轮";
            return "其他";
        }

        public static KeyMeta ResolveVk(int vkCode)
        {
            KeyMeta meta;
            if (VkMap.TryGetValue(vkCode, out meta)) return meta;

            uint ch = MapVirtualKey((uint)vkCode, 2);
            char c = (char)(ch & 0xFFFF);
            if (c >= 0x21 && c <= 0x7E)
            {
                string s = char.ToUpperInvariant(c).ToString();
                if (IdMap.TryGetValue(s, out meta)) return meta;
                return new KeyMeta(s, s, "符号 " + s, "symbol");
            }
            string hex = string.Format("VK_{0:X2}", vkCode);
            return new KeyMeta(hex, hex, "扩展键 " + hex, "func");
        }

        public static KeyMeta ResolveKeyId(string keyId)
        {
            if (string.IsNullOrEmpty(keyId)) return new KeyMeta("?", "?", "未知键", "func");
            KeyMeta meta;
            if (IdMap.TryGetValue(keyId, out meta)) return meta;
            if (MouseMetaMap.TryGetValue(keyId, out meta)) return meta;
            return new KeyMeta(keyId, keyId, keyId, "func");
        }

        public void EnsureTodayDate()
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (string.IsNullOrEmpty(SaveData.FirstRecordDate))
            {
                SaveData.FirstRecordDate = today;
            }
            if (!string.Equals(SaveData.TodayDate, today, StringComparison.Ordinal))
            {
                SaveData.TodayDate = today;
                SaveData.TodayPresses = 0;
                SaveData.TodayScreenMeters = 0.0;
                SaveData.TodayScreenPixels = 0.0;
                SaveData.TodayMouseClicks = 0;
                SaveData.TodayWheelSteps = 0;
                if (SaveData.TodayCounts == null)
                    SaveData.TodayCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                else
                    SaveData.TodayCounts.Clear();
                if (SaveData.TodayMouseCounts == null)
                    SaveData.TodayMouseCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                else
                    SaveData.TodayMouseCounts.Clear();
                _dirty = true;
            }
        }

        public void RecordKeyPress(int vkCode)
        {
            EnsureTodayDate();
            var meta = ResolveVk(vkCode);
            string id = meta.KeyId;

            SaveData.TotalPresses++;
            SaveData.TodayPresses++;

            long cur;
            SaveData.TotalCounts.TryGetValue(id, out cur);
            SaveData.TotalCounts[id] = cur + 1;

            long curToday;
            SaveData.TodayCounts.TryGetValue(id, out curToday);
            SaveData.TodayCounts[id] = curToday + 1;

            _dirty = true;
            Revision++;
        }

        public void RecordScreenMove(int dxPx, int dyPx)
        {
            double distPx = Math.Sqrt((double)dxPx * dxPx + (double)dyPx * dyPx);
            if (distPx <= 0.0 || distPx > 3200.0) return;
            EnsureTodayDate();

            double dxMm = dxPx * Monitor.MmPerPxX;
            double dyMm = dyPx * Monitor.MmPerPxY;
            double distMeters = Math.Sqrt(dxMm * dxMm + dyMm * dyMm) / 1000.0;

            SaveData.TotalScreenPixels += distPx;
            SaveData.TodayScreenPixels += distPx;
            SaveData.TotalScreenMeters += distMeters;
            SaveData.TodayScreenMeters += distMeters;

            _dirty = true;
            MouseMoveRevision++;
        }

        public void RecordMouseAction(string actionId, int count, bool isButtonClick)
        {
            if (count <= 0 || string.IsNullOrEmpty(actionId)) return;
            EnsureTodayDate();
            if (isButtonClick)
            {
                SaveData.TotalMouseClicks += count;
                SaveData.TodayMouseClicks += count;
            }
            else
            {
                SaveData.TotalWheelSteps += count;
                SaveData.TodayWheelSteps += count;
            }

            long cur;
            SaveData.TotalMouseCounts.TryGetValue(actionId, out cur);
            SaveData.TotalMouseCounts[actionId] = cur + count;

            long curToday;
            SaveData.TodayMouseCounts.TryGetValue(actionId, out curToday);
            SaveData.TodayMouseCounts[actionId] = curToday + count;

            _dirty = true;
            MouseActionRevision++;
        }

        public double GetScreenMeters(bool todayOnly)
        {
            EnsureTodayDate();
            return todayOnly ? SaveData.TodayScreenMeters : SaveData.TotalScreenMeters;
        }

        public double GetScreenWidths(bool todayOnly)
        {
            EnsureTodayDate();
            double meters = todayOnly ? SaveData.TodayScreenMeters : SaveData.TotalScreenMeters;
            double screenW = Math.Max(0.15, Monitor.WidthMm / 1000.0);
            return meters / screenW;
        }

        public static string FormatDistance(double meters)
        {
            if (meters < 0.0005) return "0.0 cm";
            if (meters < 1.0) return string.Format("{0:F1} cm", meters * 100.0);
            if (meters < 1000.0) return string.Format("{0:F2} m", meters);
            return string.Format("{0:N2} km", meters / 1000.0);
        }

        public static string FormatFunEquivalence(double meters)
        {
            if (meters < 0.01) return "刚开始热身";
            if (meters < 2.0) return string.Format("约 {0:F1} 张 A4 纸", meters / 0.297);
            if (meters < 40.0) return string.Format("约 {0:F1} 张办公桌", meters / 1.2);
            if (meters < 400.0) return string.Format("约 {0:F1} 个篮球场", meters / 28.0);
            return string.Format("约 {0:F2} 圈操场", meters / 400.0);
        }

        public long GetScopeTotal(bool todayOnly)
        {
            EnsureTodayDate();
            return todayOnly ? SaveData.TodayPresses : SaveData.TotalPresses;
        }

        public int GetScopeUniqueKeyCount(bool todayOnly)
        {
            EnsureTodayDate();
            var dict = todayOnly ? SaveData.TodayCounts : SaveData.TotalCounts;
            int count = 0;
            if (dict != null)
            {
                foreach (var kv in dict)
                {
                    if (kv.Value > 0) count++;
                }
            }
            return count;
        }

        public List<KeyRankEntry> GetRankedEntries(bool todayOnly, string categoryFilter, string searchQuery)
        {
            EnsureTodayDate();
            var dict = todayOnly ? SaveData.TodayCounts : SaveData.TotalCounts;
            long scopeTotal = todayOnly ? SaveData.TodayPresses : SaveData.TotalPresses;

            var list = new List<KeyRankEntry>();
            if (dict == null || dict.Count == 0) return list;

            string q = (searchQuery ?? "").Trim();
            foreach (var kv in dict)
            {
                if (kv.Value <= 0) continue;
                var meta = ResolveKeyId(kv.Key);
                if (!string.IsNullOrEmpty(categoryFilter) && categoryFilter != "all" &&
                    !string.Equals(meta.Category, categoryFilter, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                string catLabel = GetCategoryLabel(meta.Category);
                if (!string.IsNullOrEmpty(q))
                {
                    bool hit =
                        meta.KeyId.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        meta.CapLabel.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        meta.DisplayName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        catLabel.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!hit) continue;
                }

                list.Add(new KeyRankEntry
                {
                    KeyId = meta.KeyId,
                    CapLabel = meta.CapLabel,
                    DisplayName = meta.DisplayName,
                    Category = meta.Category,
                    CategoryLabel = catLabel,
                    Count = kv.Value,
                    SharePercent = scopeTotal > 0 ? (100.0 * kv.Value / scopeTotal) : 0.0
                });
            }

            list.Sort((a, b) =>
            {
                int c = b.Count.CompareTo(a.Count);
                if (c != 0) return c;
                return string.Compare(a.KeyId, b.KeyId, StringComparison.OrdinalIgnoreCase);
            });

            long topCount = list.Count > 0 ? Math.Max(1L, list[0].Count) : 1L;
            for (int i = 0; i < list.Count; i++)
            {
                list[i].Rank = i + 1;
                list[i].BarRatio = (double)list[i].Count / topCount;
            }
            return list;
        }

        public List<KeyRankEntry> GetMouseRankedEntries(bool todayOnly, string searchQuery)
        {
            EnsureTodayDate();
            var dict = todayOnly ? SaveData.TodayMouseCounts : SaveData.TotalMouseCounts;
            long allActions = (todayOnly ? SaveData.TodayMouseClicks : SaveData.TotalMouseClicks)
                            + (todayOnly ? SaveData.TodayWheelSteps : SaveData.TotalWheelSteps);

            var list = new List<KeyRankEntry>();
            string q = (searchQuery ?? "").Trim();

            for (int i = 0; i < OrderedMouseIds.Length; i++)
            {
                string id = OrderedMouseIds[i];
                var meta = MouseMetaMap[id];
                long cnt = 0;
                if (dict != null) dict.TryGetValue(id, out cnt);
                string catLabel = GetCategoryLabel(meta.Category);
                if (!string.IsNullOrEmpty(q))
                {
                    bool hit =
                        meta.KeyId.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        meta.CapLabel.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        meta.DisplayName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        catLabel.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!hit) continue;
                }

                list.Add(new KeyRankEntry
                {
                    KeyId = meta.KeyId,
                    CapLabel = meta.CapLabel,
                    DisplayName = meta.DisplayName,
                    Category = meta.Category,
                    CategoryLabel = catLabel,
                    Count = cnt,
                    SharePercent = allActions > 0 ? (100.0 * cnt / allActions) : 0.0
                });
            }

            list.Sort((a, b) =>
            {
                int c = b.Count.CompareTo(a.Count);
                if (c != 0) return c;
                return Array.IndexOf(OrderedMouseIds, a.KeyId).CompareTo(Array.IndexOf(OrderedMouseIds, b.KeyId));
            });

            long topCount = (list.Count > 0 && list[0].Count > 0) ? list[0].Count : 1L;
            for (int i = 0; i < list.Count; i++)
            {
                list[i].Rank = i + 1;
                list[i].BarRatio = list[i].Count > 0 ? ((double)list[i].Count / topCount) : 0.0;
            }
            return list;
        }

        public void SeedDemoDataForSelftest()
        {
            SaveData = new KeyStatsSaveData
            {
                TodayDate = DateTime.Now.ToString("yyyy-MM-dd"),
                FirstRecordDate = DateTime.Now.ToString("yyyy-MM-dd"),
                TotalScreenMeters = 142.85,
                TodayScreenMeters = 36.42,
                TotalScreenPixels = 537030.0,
                TodayScreenPixels = 136917.0,
                TotalCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
                {
                    { "Space", 1842 },
                    { "Backspace", 1365 },
                    { "E", 1120 },
                    { "Enter", 984 },
                    { "A", 876 },
                    { "Ctrl", 812 },
                    { "S", 745 },
                    { "C", 698 },
                    { "V", 652 },
                    { "N", 610 },
                    { "Shift", 574 },
                    { "I", 538 },
                    { "W", 492 },
                    { "D", 448 },
                    { "Tab", 316 },
                    { "Esc", 228 },
                    { "1", 194 },
                    { ".", 162 },
                    { "Up", 138 },
                    { "F5", 92 }
                },
                TotalMouseCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
                {
                    { "MouseLeft", 2846 },
                    { "WheelDown", 1124 },
                    { "WheelUp", 782 },
                    { "MouseRight", 518 },
                    { "MouseX1", 142 },
                    { "MouseMiddle", 86 },
                    { "MouseX2", 44 }
                }
            };
            long sum = 0;
            foreach (var kv in SaveData.TotalCounts)
            {
                sum += kv.Value;
                long td = Math.Max(1, kv.Value / 4);
                SaveData.TodayCounts[kv.Key] = td;
                SaveData.TodayPresses += td;
            }
            SaveData.TotalPresses = sum;

            foreach (var kv in SaveData.TotalMouseCounts)
            {
                long td = Math.Max(1, kv.Value / 4);
                SaveData.TodayMouseCounts[kv.Key] = td;
                if (kv.Key.StartsWith("Wheel", StringComparison.OrdinalIgnoreCase))
                {
                    SaveData.TotalWheelSteps += kv.Value;
                    SaveData.TodayWheelSteps += td;
                }
                else
                {
                    SaveData.TotalMouseClicks += kv.Value;
                    SaveData.TodayMouseClicks += td;
                }
            }
            Revision++;
            MouseActionRevision++;
            MouseMoveRevision++;
        }

        public void TickAutoSave(double dt)
        {
            if (!_dirty) return;
            _dirtyAge += dt;
            if (_dirtyAge >= 2.5)
            {
                SaveNow();
            }
        }

        public void SaveNow()
        {
            _dirty = false;
            _dirtyAge = 0;
            if (ReadOnlyMode) return;
            AtomicFile.WriteTextAtomic(_savePath, Json.Serialize(SaveData), keepBackup: true);
        }

        private void LoadSave()
        {
            try
            {
                var loaded = AtomicFile.TryReadWithBackup<KeyStatsSaveData>(
                    _savePath,
                    raw => Json.Deserialize<KeyStatsSaveData>(raw));
                if (loaded != null)
                {
                    SaveData = loaded;
                    if (SaveData.TotalCounts == null)
                        SaveData.TotalCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                    else
                        SaveData.TotalCounts = new Dictionary<string, long>(SaveData.TotalCounts, StringComparer.OrdinalIgnoreCase);

                    if (SaveData.TodayCounts == null)
                        SaveData.TodayCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                    else
                        SaveData.TodayCounts = new Dictionary<string, long>(SaveData.TodayCounts, StringComparer.OrdinalIgnoreCase);

                    if (SaveData.TotalMouseCounts == null)
                        SaveData.TotalMouseCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                    else
                        SaveData.TotalMouseCounts = new Dictionary<string, long>(SaveData.TotalMouseCounts, StringComparer.OrdinalIgnoreCase);

                    if (SaveData.TodayMouseCounts == null)
                        SaveData.TodayMouseCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                    else
                        SaveData.TodayMouseCounts = new Dictionary<string, long>(SaveData.TodayMouseCounts, StringComparer.OrdinalIgnoreCase);

                    // Seamless migration from earlier ScreenPixels-only save files using real monitor EDID pitch!
                    if (SaveData.TotalScreenMeters <= 0.0 && SaveData.TotalScreenPixels > 0.0)
                    {
                        SaveData.TotalScreenMeters = SaveData.TotalScreenPixels * Monitor.AvgMmPerPx / 1000.0;
                        SaveData.TodayScreenMeters = SaveData.TodayScreenPixels * Monitor.AvgMmPerPx / 1000.0;
                        _dirty = true;
                    }
                }
            }
            catch
            {
                SaveData = new KeyStatsSaveData();
            }
        }
    }

    internal sealed class KeyStatsUiState
    {
        public string DeviceMode = "kb"; // "kb" or "mouse"
        public bool TodayOnly = false;
        public string CategoryFilter = "all"; // all, letter, common, number, symbol, func, numpad
        public bool ShowAllRows = false;
        public long LastRenderedKeyRev = -1;
        public long LastRenderedMouseActionRev = -1;
        public long LastRenderedMouseMoveRev = -1;

        // Live in-place text refs for flicker-free mouse screen distance updates
        public TextBlock LiveMouseDistTxt;
        public TextBlock LiveMouseScreensTxt;
        public TextBlock LiveMouseFootTxt;
    }

    /// <summary>
    /// Self-contained WPF UI builder for the "▁▄▇ 键鼠排行" tab inside PaletteWindow.
    /// Separates Keyboard Ranking and Mouse True Screen Distance (hardware EDID mm) + Button Stats.
    /// </summary>
    internal static class KeyStatsViewBuilder
    {
        private static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI, Segoe UI");

        private static Brush CardBg(ControlCenterTheme t) { return t.Card; }
        private static Brush CardHoverBg(ControlCenterTheme t) { return t.CardHover; }
        private static Brush CardBorder(ControlCenterTheme t) { return t.CardEdge; }
        private static Brush CardActiveBg(ControlCenterTheme t) { return t.CardSelected; }
        private static Brush CardActiveBorder(ControlCenterTheme t) { return t.SelectedEdge; }
        private static Brush CardCyanActiveBg(ControlCenterTheme t) { return t.Surface(0x2C58D6FF, 0xFFE4F0F8, .62); }
        private static Brush CardCyanActiveBorder(ControlCenterTheme t) { return t.Surface(0xBE58D6FF, 0xFF7CA7C9, .30); }
        private static Brush HeroBg(ControlCenterTheme t) { return t.Surface(0x1EFFFFFF, 0xF8F7F4EE, .76); }
        private static Brush HeroBorder(ControlCenterTheme t) { return t.Surface(0x2EFFFFFF, 0xFFD9DDD4, .44); }
        private static Brush MouseHeroBg(ControlCenterTheme t) { return t.Surface(0x1E58D6FF, 0xF2EEF5FA, .74); }
        private static Brush MouseHeroBorder(ControlCenterTheme t) { return t.Surface(0x5558D6FF, 0xFFBFD4E6, .42); }
        private static Brush ListCardBg(ControlCenterTheme t) { return t.Surface(0x14FFFFFF, 0xF8F9F7F2, .76); }
        private static Brush RowDivider(ControlCenterTheme t) { return t.Surface(0x12FFFFFF, 0xFFE2E0D9, .45); }
        private static Brush KeycapBg(ControlCenterTheme t) { return t.Surface(0x2CFFFFFF, 0xFFFFFEFA, .58); }
        private static Brush KeycapBorder(ControlCenterTheme t) { return t.Surface(0x48FFFFFF, 0xFFC9CEC4, .35); }
        private static Brush BarTrackBg(ControlCenterTheme t) { return t.Surface(0x1AFFFFFF, 0xFFE4E2DC, .48); }

        private static Brush AccentGold(ControlCenterTheme t) { return t.Solid(0xFFFFCE66, 0xFFB07816); }
        private static Brush AccentSilver(ControlCenterTheme t) { return t.Solid(0xFFD2DEF0, 0xFF3E6F9E); }
        private static Brush AccentBronze(ControlCenterTheme t) { return t.Solid(0xFFF2A872, 0xFFB55D2B); }
        private static Brush AccentCyan(ControlCenterTheme t) { return t.Solid(0xFF58D6FF, 0xFF2B7CA8); }
        private static Brush AccentViolet(ControlCenterTheme t) { return t.Solid(0xFFC492FF, 0xFF7B4CA8); }
        private static Brush AccentMint(ControlCenterTheme t) { return t.Solid(0xFF74E8B6, 0xFF2E825E); }
        private static Brush TextPrimary(ControlCenterTheme t) { return t.Text; }
        private static Brush TextSecondary(ControlCenterTheme t) { return t.TextSoft; }
        private static Brush TextMuted(ControlCenterTheme t) { return t.TextMuted; }

        public static FrameworkElement CreateBarChartIcon(Brush fill, double scale = 1.0)
        {
            var sp = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Height = 12.0 * scale
            };
            double[] heights = { 4.8, 8.4, 12.0 };
            for (int i = 0; i < 3; i++)
            {
                sp.Children.Add(new Border
                {
                    Width = 2.8 * scale,
                    Height = heights[i] * scale,
                    CornerRadius = new CornerRadius(1.2 * scale),
                    Background = fill,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, i < 2 ? 1.8 * scale : 0, 0)
                });
            }
            return sp;
        }

        private static Brush MakeBarBrush(int rank, double ratio)
        {
            Color c1, c2;
            if (rank == 1)
            {
                c1 = Color.FromRgb(255, 196, 72);
                c2 = Color.FromRgb(255, 142, 74);
            }
            else if (rank == 2)
            {
                c1 = Color.FromRgb(120, 218, 255);
                c2 = Color.FromRgb(86, 168, 255);
            }
            else if (rank == 3)
            {
                c1 = Color.FromRgb(244, 174, 118);
                c2 = Color.FromRgb(222, 124, 148);
            }
            else
            {
                double t = Math.Max(0.0, Math.Min(1.0, ratio));
                byte r1 = (byte)(126 + (116 - 126) * (1.0 - t));
                byte g1 = (byte)(198 + (152 - 198) * (1.0 - t));
                byte b1 = (byte)(255 + (208 - 255) * (1.0 - t));
                byte r2 = (byte)(174 + (118 - 174) * (1.0 - t));
                byte g2 = (byte)(142 + (136 - 142) * (1.0 - t));
                byte b2 = (byte)(255 + (194 - 255) * (1.0 - t));
                c1 = Color.FromArgb((byte)(185 + 70 * t), r1, g1, b1);
                c2 = Color.FromArgb((byte)(175 + 80 * t), r2, g2, b2);
            }
            var lg = new LinearGradientBrush(c1, c2, 0);
            lg.Freeze();
            return lg;
        }

        private static string FormatMonitorFoot(KeyStatsEngine engine, bool todayOnly)
        {
            double meters = engine.GetScreenMeters(todayOnly);
            var mon = engine.Monitor;
            return string.Format(
                "屏幕实测 {0}×{1}mm（{2:0.000}mm/px）· {3}",
                mon.WidthMm, mon.HeightMm, mon.AvgMmPerPx,
                KeyStatsEngine.FormatFunEquivalence(meters));
        }

        public static void TickLive(KeyStatsEngine engine, KeyStatsUiState ui, Action rebuild)
        {
            if (engine == null || ui == null) return;
            if (ui.DeviceMode == "kb")
            {
                if (ui.LastRenderedKeyRev != engine.Revision)
                {
                    rebuild();
                }
                return;
            }

            if (ui.LastRenderedMouseMoveRev != engine.MouseMoveRevision)
            {
                ui.LastRenderedMouseMoveRev = engine.MouseMoveRevision;
                double meters = engine.GetScreenMeters(ui.TodayOnly);
                if (ui.LiveMouseDistTxt != null) ui.LiveMouseDistTxt.Text = KeyStatsEngine.FormatDistance(meters);
                if (ui.LiveMouseScreensTxt != null) ui.LiveMouseScreensTxt.Text = string.Format("{0:F1} 屏", engine.GetScreenWidths(ui.TodayOnly));
                if (ui.LiveMouseFootTxt != null) ui.LiveMouseFootTxt.Text = FormatMonitorFoot(engine, ui.TodayOnly);
            }

            if (ui.LastRenderedMouseActionRev != engine.MouseActionRevision)
            {
                rebuild();
            }
        }

        public static void Build(
            StackPanel host,
            KeyStatsEngine engine,
            KeyStatsUiState ui,
            string searchQuery,
            Action rebuild,
            ControlCenterTheme theme)
        {
            if (host == null || engine == null || ui == null || theme == null) return;
            ui.LiveMouseDistTxt = null;
            ui.LiveMouseScreensTxt = null;
            ui.LiveMouseFootTxt = null;
            ui.LastRenderedKeyRev = engine.Revision;
            ui.LastRenderedMouseActionRev = engine.MouseActionRevision;
            ui.LastRenderedMouseMoveRev = engine.MouseMoveRevision;

            // TOP DEVICE SWITCH BAR (Keyboard vs Mouse completely separated!)
            var modeBar = new Grid { Margin = new Thickness(0, 2, 0, 8) };
            modeBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            modeBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var devSwitch = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            bool isKb = (ui.DeviceMode != "mouse");
            devSwitch.Children.Add(MakeModeTab(theme, "⌨ 键盘按键排行", isKb, false, () =>
            {
                ui.DeviceMode = "kb";
                rebuild();
            }));
            devSwitch.Children.Add(MakeModeTab(theme, "🖱 鼠标里程与按键", !isKb, true, () =>
            {
                ui.DeviceMode = "mouse";
                rebuild();
            }));
            Grid.SetColumn(devSwitch, 0);
            modeBar.Children.Add(devSwitch);

            var scopeBar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            scopeBar.Children.Add(MakePill(theme, "累计总榜", !ui.TodayOnly, () =>
            {
                ui.TodayOnly = false;
                rebuild();
            }));
            var todayPill = MakePill(theme, "今日排行", ui.TodayOnly, () =>
            {
                ui.TodayOnly = true;
                rebuild();
            });
            todayPill.Margin = new Thickness(0);
            scopeBar.Children.Add(todayPill);
            Grid.SetColumn(scopeBar, 1);
            modeBar.Children.Add(scopeBar);
            host.Children.Add(modeBar);

            if (isKb)
            {
                BuildKeyboardView(host, engine, ui, searchQuery, rebuild, theme);
            }
            else
            {
                BuildMouseView(host, engine, ui, searchQuery, theme);
            }
        }

        private static void BuildKeyboardView(
            StackPanel host,
            KeyStatsEngine engine,
            KeyStatsUiState ui,
            string searchQuery,
            Action rebuild,
            ControlCenterTheme theme)
        {
            long scopeTotal = engine.GetScopeTotal(ui.TodayOnly);
            int uniqueCount = engine.GetScopeUniqueKeyCount(ui.TodayOnly);
            var allInScope = engine.GetRankedEntries(ui.TodayOnly, "all", "");
            var rows = engine.GetRankedEntries(ui.TodayOnly, ui.CategoryFilter, searchQuery);

            string topKeyText = allInScope.Count > 0
                ? string.Format("{0} · {1:N0}", allInScope[0].CapLabel, allInScope[0].Count)
                : "暂无";
            double top3Share = 0;
            for (int i = 0; i < Math.Min(3, allInScope.Count); i++) top3Share += allInScope[i].SharePercent;

            var hero = new Border
            {
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14, 11, 14, 11),
                Margin = new Thickness(0, 0, 0, 10),
                Background = HeroBg(theme),
                BorderBrush = HeroBorder(theme),
                BorderThickness = new Thickness(1)
            };
            var heroStack = new StackPanel();

            var statGrid = new Grid { Margin = new Thickness(0, 0, 0, 9) };
            for (int c = 0; c < 4; c++) statGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            AddStatTile(theme, statGrid, 0, ui.TodayOnly ? "今日敲击" : "累计敲击", scopeTotal.ToString("N0"), AccentGold(theme));
            AddStatTile(theme, statGrid, 1, "已点亮键位", uniqueCount + " 个", AccentCyan(theme));
            AddStatTile(theme, statGrid, 2, "👑 劳模按键", topKeyText, AccentGold(theme));
            AddStatTile(theme, statGrid, 3, "前三占比", allInScope.Count > 0 ? string.Format("{0:0.0}%", top3Share) : "0%", AccentViolet(theme));
            heroStack.Children.Add(statGrid);

            var hintTb = new TextBlock
            {
                Text = "仅统计键盘物理按下次数（自动过滤长按连发，与鼠标完全分开）",
                FontFamily = UiFont,
                FontSize = 11,
                Foreground = TextMuted(theme),
                VerticalAlignment = VerticalAlignment.Center
            };
            heroStack.Children.Add(hintTb);

            hero.Child = heroStack;
            host.Children.Add(hero);

            var filterWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            string[,] cats =
            {
                { "all", "全部分类" },
                { "letter", "字母 A-Z" },
                { "common", "常用/控制" },
                { "number", "数字" },
                { "symbol", "符号" },
                { "func", "方向/功能" },
                { "numpad", "小键盘" }
            };
            for (int i = 0; i < cats.GetLength(0); i++)
            {
                string ck = cats[i, 0];
                string cl = cats[i, 1];
                bool act = (ui.CategoryFilter == ck);
                filterWrap.Children.Add(MakeFilterPill(theme, cl, act, () =>
                {
                    ui.CategoryFilter = ck;
                    ui.ShowAllRows = false;
                    rebuild();
                }));
            }
            host.Children.Add(filterWrap);

            if (rows.Count == 0)
            {
                host.Children.Add(BuildEmptyCard(theme,
                    string.IsNullOrEmpty(searchQuery) ? "⌨ 还没有键盘按键记录" : "🔍 未找到匹配的键盘按键",
                    string.IsNullOrEmpty(searchQuery)
                        ? "像平时一样敲击键盘，桌宠会自动统计每个键的真实按下次数"
                        : "换个键名（如 Space、Ctrl、Enter、A）或切换全部分类试试"));
                return;
            }

            if (string.IsNullOrEmpty(searchQuery) && rows.Count >= 1)
            {
                int podiumCount = Math.Min(3, rows.Count);
                var podiumGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
                for (int c = 0; c < 3; c++) podiumGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                for (int i = 0; i < podiumCount; i++)
                {
                    var card = BuildPodiumCard(theme, rows[i], "次");
                    card.Margin = new Thickness(i == 0 ? 0 : 7, 0, 0, 0);
                    Grid.SetColumn(card, i);
                    podiumGrid.Children.Add(card);
                }
                host.Children.Add(podiumGrid);
            }

            AddSectionHeader(theme, host, "键盘按键频率排行榜", string.Format("共 {0} 个按键 · 按真实按下次数降序", rows.Count));

            var listCard = new Border
            {
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 6),
                Background = ListCardBg(theme),
                BorderBrush = CardBorder(theme),
                BorderThickness = new Thickness(1)
            };
            var listStack = new StackPanel();
            int showLimit = ui.ShowAllRows ? rows.Count : Math.Min(30, rows.Count);
            for (int i = 0; i < showLimit; i++)
            {
                listStack.Children.Add(BuildRankRow(theme, rows[i], i == showLimit - 1, "次"));
            }
            if (!ui.ShowAllRows && rows.Count > 30)
            {
                var moreBtn = MakeFilterPill(theme, string.Format("展开全部 {0} 个按键 ▾", rows.Count), false, () =>
                {
                    ui.ShowAllRows = true;
                    rebuild();
                });
                moreBtn.HorizontalAlignment = HorizontalAlignment.Center;
                moreBtn.Margin = new Thickness(0, 8, 0, 2);
                listStack.Children.Add(moreBtn);
            }
            listCard.Child = listStack;
            host.Children.Add(listCard);
        }

        private static void BuildMouseView(
            StackPanel host,
            KeyStatsEngine engine,
            KeyStatsUiState ui,
            string searchQuery,
            ControlCenterTheme theme)
        {
            double meters = engine.GetScreenMeters(ui.TodayOnly);
            double screens = engine.GetScreenWidths(ui.TodayOnly);
            long clicks = ui.TodayOnly ? engine.SaveData.TodayMouseClicks : engine.SaveData.TotalMouseClicks;
            long wheel = ui.TodayOnly ? engine.SaveData.TodayWheelSteps : engine.SaveData.TotalWheelSteps;
            var rows = engine.GetMouseRankedEntries(ui.TodayOnly, searchQuery);

            // 1. MOUSE HERO CARD (100% Real Hardware EDID Screen Physical Distance — Zero Config!)
            var hero = new Border
            {
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14, 12, 14, 11),
                Margin = new Thickness(0, 0, 0, 12),
                Background = MouseHeroBg(theme),
                BorderBrush = MouseHeroBorder(theme),
                BorderThickness = new Thickness(1)
            };
            var heroStack = new StackPanel();

            var statGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            for (int c = 0; c < 4; c++) statGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ui.LiveMouseDistTxt = AddStatTile(theme, statGrid, 0, ui.TodayOnly ? "今日屏幕里程" : "累计屏幕里程", KeyStatsEngine.FormatDistance(meters), AccentGold(theme));
            ui.LiveMouseScreensTxt = AddStatTile(theme, statGrid, 1, "跨越屏幕宽度", string.Format("{0:F1} 屏", screens), AccentMint(theme));
            AddStatTile(theme, statGrid, 2, "鼠标按键点击", clicks.ToString("N0") + " 次", AccentCyan(theme));
            AddStatTile(theme, statGrid, 3, "滚轮累计滚动", wheel.ToString("N0") + " 格", AccentViolet(theme));
            heroStack.Children.Add(statGrid);

            ui.LiveMouseFootTxt = new TextBlock
            {
                Text = FormatMonitorFoot(engine, ui.TodayOnly),
                FontFamily = UiFont,
                FontSize = 10.5,
                Foreground = TextSecondary(theme),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            heroStack.Children.Add(ui.LiveMouseFootTxt);

            hero.Child = heroStack;
            host.Children.Add(hero);

            // 2. INDEPENDENT MOUSE BUTTONS & WHEEL LEADERBOARD
            AddSectionHeader(theme, host, "鼠标按键与滚轮独立排行", "左右键 / 中键 / 前进后退侧键 / 滚轮上下各自独立计数");

            var listCard = new Border
            {
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 6),
                Background = ListCardBg(theme),
                BorderBrush = CardBorder(theme),
                BorderThickness = new Thickness(1)
            };
            var listStack = new StackPanel();
            for (int i = 0; i < rows.Count; i++)
            {
                string unit = (rows[i].Category == "mouse_wheel") ? "格" : "次";
                listStack.Children.Add(BuildRankRow(theme, rows[i], i == rows.Count - 1, unit));
            }
            listCard.Child = listStack;
            host.Children.Add(listCard);
        }

        private static void AddSectionHeader(ControlCenterTheme theme, StackPanel host, string title, string hint)
        {
            var secGrid = new Grid { Margin = new Thickness(2, 2, 2, 6) };
            secGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            secGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var secTitle = new TextBlock
            {
                Text = title,
                FontFamily = UiFont,
                FontSize = 12.5,
                FontWeight = FontWeights.Bold,
                Foreground = TextPrimary(theme)
            };
            Grid.SetColumn(secTitle, 0);
            secGrid.Children.Add(secTitle);

            var secHint = new TextBlock
            {
                Text = hint,
                FontFamily = UiFont,
                FontSize = 11,
                Foreground = TextMuted(theme),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(secHint, 1);
            secGrid.Children.Add(secHint);
            host.Children.Add(secGrid);
        }

        private static Border BuildEmptyCard(ControlCenterTheme theme, string title, string desc)
        {
            return new Border
            {
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(20, 28, 20, 28),
                Margin = new Thickness(0, 4, 0, 8),
                Background = CardBg(theme),
                BorderBrush = CardBorder(theme),
                BorderThickness = new Thickness(1),
                Child = new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = title,
                            FontFamily = UiFont,
                            FontSize = 15,
                            FontWeight = FontWeights.Bold,
                            Foreground = TextPrimary(theme),
                            HorizontalAlignment = HorizontalAlignment.Center
                        },
                        new TextBlock
                        {
                            Text = desc,
                            FontFamily = UiFont,
                            FontSize = 11.5,
                            Foreground = TextMuted(theme),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            Margin = new Thickness(0, 6, 0, 0)
                        }
                    }
                }
            };
        }

        private static Border BuildPodiumCard(ControlCenterTheme theme, KeyRankEntry r, string unit)
        {
            string medal = r.Rank == 1 ? "🥇 #1" : (r.Rank == 2 ? "🥈 #2" : "🥉 #3");
            Brush accent = r.Rank == 1 ? AccentGold(theme) : (r.Rank == 2 ? AccentSilver(theme) : AccentBronze(theme));
            Brush bg = r.Rank == 1
                ? theme.Surface(0x1AFFCE66, 0xF5FDF5DF, .68)
                : (r.Rank == 2 ? theme.Surface(0x1A78D4FF, 0xF5ECF5FC, .68) : theme.Surface(0x1AF2A872, 0xF5FCF1E8, .68));
            Brush bd = r.Rank == 1
                ? theme.Surface(0x80FFCE66, 0xFFD9BA73, .36)
                : (r.Rank == 2 ? theme.Surface(0x8078D4FF, 0xFF9BC0DE, .36) : theme.Surface(0x80F2A872, 0xFFD8AE8F, .36));
            Brush capBg = r.Rank == 1
                ? theme.Surface(0x2CFFCE66, 0xFFFFFBF0, .52)
                : (r.Rank == 2 ? theme.Surface(0x2C78D4FF, 0xFFF7FBFF, .52) : theme.Surface(0x2CF2A872, 0xFFFFF8F2, .52));

            var card = new Border
            {
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(11, 9, 11, 9),
                Background = bg,
                BorderBrush = bd,
                BorderThickness = new Thickness(1.1)
            };

            var st = new StackPanel();
            var topRow = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var medalTxt = new TextBlock
            {
                Text = medal,
                FontFamily = UiFont,
                FontSize = 11.5,
                FontWeight = FontWeights.Bold,
                Foreground = accent
            };
            Grid.SetColumn(medalTxt, 0);
            topRow.Children.Add(medalTxt);

            var pctTxt = new TextBlock
            {
                Text = string.Format("{0:0.0}%", r.SharePercent),
                FontFamily = UiFont,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = TextSecondary(theme)
            };
            Grid.SetColumn(pctTxt, 1);
            topRow.Children.Add(pctTxt);
            st.Children.Add(topRow);

            var mid = new Grid();
            mid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            mid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var cap = new Border
            {
                MinWidth = 42,
                Height = 32,
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8, 0, 8, 0),
                Background = capBg,
                BorderBrush = bd,
                BorderThickness = new Thickness(1, 1, 1, 3),
                Child = new TextBlock
                {
                    Text = r.CapLabel,
                    FontFamily = UiFont,
                    FontSize = r.CapLabel.Length > 4 ? 11 : 13,
                    FontWeight = FontWeights.Bold,
                    Foreground = TextPrimary(theme),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            Grid.SetColumn(cap, 0);
            mid.Children.Add(cap);

            var info = new StackPanel
            {
                Margin = new Thickness(9, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            info.Children.Add(new TextBlock
            {
                Text = r.Count.ToString("N0") + " " + unit,
                FontFamily = UiFont,
                FontSize = 14.5,
                FontWeight = FontWeights.Bold,
                Foreground = accent,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            info.Children.Add(new TextBlock
            {
                Text = r.DisplayName,
                FontFamily = UiFont,
                FontSize = 10.5,
                Foreground = TextSecondary(theme),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetColumn(info, 1);
            mid.Children.Add(info);

            st.Children.Add(mid);
            card.Child = st;
            return card;
        }

        private static Border BuildRankRow(ControlCenterTheme theme, KeyRankEntry r, bool isLast, string unit)
        {
            var rowWrap = new Border
            {
                Padding = new Thickness(6, 6, 6, 6),
                BorderBrush = isLast ? Brushes.Transparent : RowDivider(theme),
                BorderThickness = new Thickness(0, 0, 0, isLast ? 0 : 1)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(74) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(116) });

            Brush rankBrush = r.Rank == 1 ? AccentGold(theme) : (r.Rank == 2 ? AccentSilver(theme) : (r.Rank == 3 ? AccentBronze(theme) : TextMuted(theme)));
            var rankTb = new TextBlock
            {
                Text = "#" + r.Rank,
                FontFamily = UiFont,
                FontSize = r.Rank <= 3 ? 12.5 : 11.5,
                FontWeight = r.Rank <= 3 ? FontWeights.Bold : FontWeights.SemiBold,
                Foreground = r.Count > 0 ? rankBrush : TextMuted(theme),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(rankTb, 0);
            grid.Children.Add(rankTb);

            var keycap = new Border
            {
                MinWidth = 44,
                MaxWidth = 66,
                Height = 26,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6, 0, 6, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Background = (r.Rank == 1 && r.Count > 0) ? CardActiveBg(theme) : KeycapBg(theme),
                BorderBrush = (r.Rank == 1 && r.Count > 0) ? CardActiveBorder(theme) : KeycapBorder(theme),
                BorderThickness = new Thickness(1, 1, 1, 2.4),
                Child = new TextBlock
                {
                    Text = r.CapLabel,
                    FontFamily = UiFont,
                    FontSize = r.CapLabel.Length > 4 ? 10.5 : 11.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = (r.Rank == 1 && r.Count > 0) ? AccentGold(theme) : TextPrimary(theme),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                }
            };
            Grid.SetColumn(keycap, 1);
            grid.Children.Add(keycap);

            var midStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 12, 0)
            };

            var nameLine = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            nameLine.Children.Add(new TextBlock
            {
                Text = r.DisplayName,
                FontFamily = UiFont,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = r.Count > 0 ? TextPrimary(theme) : TextMuted(theme)
            });
            nameLine.Children.Add(new TextBlock
            {
                Text = " · " + r.CategoryLabel,
                FontFamily = UiFont,
                FontSize = 10.5,
                Foreground = TextMuted(theme),
                VerticalAlignment = VerticalAlignment.Bottom
            });
            midStack.Children.Add(nameLine);

            var track = new Border
            {
                Height = 7,
                CornerRadius = new CornerRadius(3.5),
                Background = BarTrackBg(theme),
                ClipToBounds = true
            };
            if (r.Count > 0)
            {
                double ratio = Math.Max(0.02, Math.Min(1.0, r.BarRatio));
                var barGrid = new Grid();
                barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ratio, GridUnitType.Star) });
                barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0001, 1.0 - ratio), GridUnitType.Star) });
                var fill = new Border
                {
                    CornerRadius = new CornerRadius(3.5),
                    Background = MakeBarBrush(r.Rank, ratio)
                };
                Grid.SetColumn(fill, 0);
                barGrid.Children.Add(fill);
                track.Child = barGrid;
            }
            midStack.Children.Add(track);

            Grid.SetColumn(midStack, 2);
            grid.Children.Add(midStack);

            var rightStack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            rightStack.Children.Add(new TextBlock
            {
                Text = r.Count.ToString("N0") + " " + unit,
                FontFamily = UiFont,
                FontSize = 12.5,
                FontWeight = FontWeights.Bold,
                Foreground = (r.Count > 0 && r.Rank <= 3) ? rankBrush : (r.Count > 0 ? TextPrimary(theme) : TextMuted(theme)),
                HorizontalAlignment = HorizontalAlignment.Right
            });
            rightStack.Children.Add(new TextBlock
            {
                Text = string.Format("占比 {0:0.0}%", r.SharePercent),
                FontFamily = UiFont,
                FontSize = 10,
                Foreground = TextMuted(theme),
                HorizontalAlignment = HorizontalAlignment.Right
            });
            Grid.SetColumn(rightStack, 3);
            grid.Children.Add(rightStack);

            rowWrap.Child = grid;
            return rowWrap;
        }

        private static TextBlock AddStatTile(ControlCenterTheme theme, Grid parent, int col, string label, string val, Brush valBrush)
        {
            var tile = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(col == 0 ? 0 : 6, 0, 0, 0),
                Background = CardBg(theme),
                BorderBrush = CardBorder(theme),
                BorderThickness = new Thickness(1)
            };
            var st = new StackPanel();
            st.Children.Add(new TextBlock { Text = label, FontFamily = UiFont, FontSize = 10.5, Foreground = TextMuted(theme) });
            var valTb = new TextBlock
            {
                Text = val,
                FontFamily = UiFont,
                FontSize = (val != null && val.Length > 12) ? 12.5 : 14.5,
                FontWeight = FontWeights.Bold,
                Foreground = valBrush,
                Margin = new Thickness(0, 2, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            st.Children.Add(valTb);
            tile.Child = st;
            Grid.SetColumn(tile, col);
            parent.Children.Add(tile);
            return valTb;
        }

        private static Border MakeModeTab(ControlCenterTheme theme, string text, bool active, bool cyanTheme, Action onClick)
        {
            Brush actBg = cyanTheme ? CardCyanActiveBg(theme) : CardActiveBg(theme);
            Brush actBd = cyanTheme ? CardCyanActiveBorder(theme) : CardActiveBorder(theme);
            Brush actFg = cyanTheme ? AccentCyan(theme) : theme.Accent;
            var b = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 5.5, 12, 5.5),
                Margin = new Thickness(0, 0, 7, 0),
                Background = active ? actBg : CardBg(theme),
                BorderBrush = active ? actBd : CardBorder(theme),
                BorderThickness = new Thickness(1.1),
                Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = text,
                    FontFamily = UiFont,
                    FontSize = 12,
                    FontWeight = active ? FontWeights.Bold : FontWeights.SemiBold,
                    Foreground = active ? actFg : TextSecondary(theme)
                }
            };
            b.MouseEnter += (s, e) => { if (!active) b.Background = CardHoverBg(theme); };
            b.MouseLeave += (s, e) => { if (!active) b.Background = CardBg(theme); };
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
            return b;
        }

        private static Border MakePill(ControlCenterTheme theme, string text, bool active, Action onClick)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(10, 4.5, 10, 4.5),
                Margin = new Thickness(0, 0, 6, 0),
                Background = active ? CardActiveBg(theme) : CardBg(theme),
                BorderBrush = active ? CardActiveBorder(theme) : CardBorder(theme),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = text,
                    FontFamily = UiFont,
                    FontSize = 11.5,
                    FontWeight = active ? FontWeights.Bold : FontWeights.SemiBold,
                    Foreground = active ? theme.Accent : TextSecondary(theme)
                }
            };
            b.MouseEnter += (s, e) => { if (!active) b.Background = CardHoverBg(theme); };
            b.MouseLeave += (s, e) => { if (!active) b.Background = CardBg(theme); };
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
            return b;
        }

        private static Border MakeFilterPill(ControlCenterTheme theme, string text, bool active, Action onClick)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(9, 3.5, 9, 3.5),
                Margin = new Thickness(0, 0, 6, 4),
                Background = active ? CardActiveBg(theme) : CardBg(theme),
                BorderBrush = active ? CardActiveBorder(theme) : CardBorder(theme),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = text,
                    FontFamily = UiFont,
                    FontSize = 11,
                    FontWeight = active ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = active ? theme.Accent : TextSecondary(theme)
                }
            };
            b.MouseEnter += (s, e) => { if (!active) b.Background = CardHoverBg(theme); };
            b.MouseLeave += (s, e) => { if (!active) b.Background = CardBg(theme); };
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
            return b;
        }
    }
}
