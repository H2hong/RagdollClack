using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;

[assembly: AssemblyTitle("RagdollClack")]
[assembly: AssemblyDescription("RagdollClack - Windows desktop pet with keyboard & mouse sync")]
[assembly: AssemblyCompany("RagdollClack")]
[assembly: AssemblyProduct("RagdollClack")]
[assembly: AssemblyCopyright("Copyright (c) 2026 RagdollClack (MIT License)")]
[assembly: AssemblyVersion("1.1.2.0")]
[assembly: AssemblyFileVersion("1.1.2.0")]

namespace RagdollClack
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            bool selfTest = args != null && args.Length > 0 && args[0] == "--selftest";
            string previewCatId = null;
            string previewOutDir = null;
            if (args != null && args.Length >= 3 && string.Equals(args[0], "--preview-cat", StringComparison.OrdinalIgnoreCase))
            {
                selfTest = true;
                previewCatId = args[1];
                previewOutDir = args[2];
            }
            if (!selfTest && args != null)
            {
                for (int i = 0; i < args.Length - 1; i++)
                {
                    if (string.Equals(args[i], "--wait-pid", StringComparison.OrdinalIgnoreCase))
                    {
                        int waitPid;
                        if (int.TryParse(args[i + 1], out waitPid) && waitPid > 0)
                        {
                            try
                            {
                                using (var oldProc = Process.GetProcessById(waitPid))
                                {
                                    oldProc.WaitForExit(4000);
                                }
                            }
                            catch { }
                        }
                        break;
                    }
                }
            }
            SingleInstanceGuard singleInstance = null;
            try
            {
                if (!selfTest)
                {
                    singleInstance = new SingleInstanceGuard();
                    if (!singleInstance.TryAcquire()) return;
                }
                AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                {
                    CrashLog.Write("AppDomain" + (e.IsTerminating ? " (terminating)" : ""), e.ExceptionObject as Exception);
                };
                var app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                int uiErrorCount = 0;
                long uiErrorWindowStart = 0;
                var uiErrorClock = Stopwatch.StartNew();
                app.DispatcherUnhandledException += (s, e) =>
                {
                    CrashLog.Write("Dispatcher", e.Exception);
                    long now = uiErrorClock.ElapsedMilliseconds;
                    if (now - uiErrorWindowStart > 10000) { uiErrorWindowStart = now; uiErrorCount = 0; }
                    uiErrorCount++;
                    // Keep the pet alive on isolated glitches; bail out only on a tight error storm.
                    e.Handled = selfTest || uiErrorCount < 8;
                    if (!e.Handled)
                    {
                        MessageBox.Show("程序遇到连续异常，即将退出。\n错误日志已保存到：\n" + AppPaths.ErrorLogPath + "\n\n可将该文件发给作者协助排查。", "Ragdoll Clack", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                };
                var window = new PetWindow(selfTest, previewCatId, previewOutDir);
                if (singleInstance != null)
                {
                    singleInstance.StartWakeupListener(() =>
                    {
                        try { window.Dispatcher.BeginInvoke((Action)window.HandleExternalWakeup); } catch { }
                    });
                }
                window.StartPetWindow();
                app.Run();
            }
            catch (Exception ex)
            {
                CrashLog.Write("Startup", ex);
                if (!selfTest)
                {
                    MessageBox.Show("启动失败：\n" + ex.Message + "\n\n错误日志：" + AppPaths.ErrorLogPath, "Ragdoll Clack", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            finally
            {
                if (singleInstance != null) singleInstance.Dispose();
            }
        }
    }

    internal class KeyDef
    {
        public int[] VkCodes;
        public string CapLabel;
        public string PopupLabel;
        public double Weight;
        public bool IsAccent;
        public bool IsGap;
        public int RowSpan = 1;
        public Border Visual;
        public TextBlock LabelText;
        public double CenterX;
        public double CenterY;
        public double BaseTop;
        public double GlowLevel; // 0..1
        public double LastRenderedGlow = -1.0;
        public bool IsHeld;
    }

    internal class KeycapPopup
    {
        public Border Visual;
        public int VkCode;
        public bool IsHeld;
        public double HoldElapsed;
        public double X;
        public double Y;
        public double Age;
        public double Duration = 0.65;
    }

    internal class HeartParticle
    {
        public TextBlock Visual;
        public double X;
        public double Y;
        public double Vx;
        public double Vy;
        public double Age;
        public double Duration;
    }

    internal class SleepZzzParticle
    {
        public TextBlock Visual;
        public ScaleTransform Scale;
        public double BaseX;
        public double Y;
        public double Phase;
        public double DriftX;
        public double Vy;
        public double Age;
        public double Duration;
    }

    internal class PawRig
    {
        public bool IsLeft;
        public double BaseShoulderX;
        public double ShoulderX;
        public double ShoulderY;
        public double RestX;
        public double RestY;
        public double CurX;
        public double CurY;
        public double TargetX;
        public double TargetY;
        public double ArcLift;     // Current upward tap arc
        public double ActiveTimer; // Time remaining at key target before returning to rest
        public System.Windows.Shapes.Path ArmFillPath;
        public System.Windows.Shapes.Path ArmStrokePath;
        public Image PawCapImg;
        public RotateTransform PawCapRotate;
        public MatrixTransform AccessoryMotion;
        public Point AccessoryRestPivot;
        public double AccessoryRestAngle;

        // Reusable WPF path geometry & dirty-check cache (zero per-frame geometry allocation!)
        internal PathGeometry FillGeo;
        internal PathFigure FillFig;
        internal BezierSegment FillOuterSeg;
        internal LineSegment FillWristSeg;
        internal BezierSegment FillInnerSeg;
        internal PathGeometry StrokeGeo;
        internal PathFigure StrokeOutFig;
        internal BezierSegment StrokeOutSeg;
        internal PathFigure StrokeInFig;
        internal BezierSegment StrokeInSeg;
        internal double LastSx = double.NaN;
        internal double LastSy;
        internal double LastPx;
        internal double LastPy;
        internal double LastPawW;
        internal double LastPawH;

        public void InvalidateArmCache()
        {
            LastSx = double.NaN;
        }

        public void EnsureArmGeometries()
        {
            if (FillGeo != null) return;
            FillOuterSeg = new BezierSegment();
            FillWristSeg = new LineSegment();
            FillInnerSeg = new BezierSegment();
            FillFig = new PathFigure { IsClosed = true };
            FillFig.Segments.Add(FillOuterSeg);
            FillFig.Segments.Add(FillWristSeg);
            FillFig.Segments.Add(FillInnerSeg);
            FillGeo = new PathGeometry();
            FillGeo.Figures.Add(FillFig);
            if (ArmFillPath != null) ArmFillPath.Data = FillGeo;

            StrokeOutSeg = new BezierSegment();
            StrokeOutFig = new PathFigure { IsClosed = false };
            StrokeOutFig.Segments.Add(StrokeOutSeg);
            StrokeInSeg = new BezierSegment();
            StrokeInFig = new PathFigure { IsClosed = false };
            StrokeInFig.Segments.Add(StrokeInSeg);
            StrokeGeo = new PathGeometry();
            StrokeGeo.Figures.Add(StrokeOutFig);
            StrokeGeo.Figures.Add(StrokeInFig);
            if (ArmStrokePath != null) ArmStrokePath.Data = StrokeGeo;
        }

        public void UpdateAccessoryMotion()
        {
            if (AccessoryMotion == null) return;
            double x = Canvas.GetLeft(PawCapImg) + PawCapRotate.CenterX;
            double y = Canvas.GetTop(PawCapImg) + PawCapRotate.CenterY;
            var matrix = Matrix.Identity;
            matrix.RotateAt(PawCapRotate.Angle - AccessoryRestAngle, AccessoryRestPivot.X, AccessoryRestPivot.Y);
            matrix.Translate(x - AccessoryRestPivot.X, y - AccessoryRestPivot.Y);
            AccessoryMotion.Matrix = matrix;
        }
    }

    public partial class PetWindow : Window
    {
        // All coordinates live in crisp 640 x 656 art space, scaled uniformly by BaseRenderScale * _settings.Scale!
        private const double LogicalW = 640.0;
        private const double LogicalH = 656.0;
        private const double BaseRenderScale = 0.55; // 640 * 0.55 = 352 px default desktop width

        private readonly string _assetsDir;
        private readonly string _packsDir;
        private readonly string _userPacksDir;
        private readonly AppSettings _settings;
        private readonly bool _selfTest;

        // Modular skin pack library & keyboard farm gacha engine
        private PackLibrary _packLib;
        private CatPack _activeCat;
        private KeyboardPack _activeKeyboard;
        private MousePack _activeMouse;
        private readonly GachaEngine _gacha;
        private readonly KeyStatsEngine _keyStats;
        private RawInputListener _rawInput;
        private bool _hasLastScreenCursor = false;
        private int _lastScreenCursorX = 0;
        private int _lastScreenCursorY = 0;
        private double _lastScreenMoveTime = 0;
        private double _keyStatsUiSyncAge = 0;
        private readonly HashSet<int> _heldVks = new HashSet<int>();
        private PaletteWindow _paletteWin;
        private QuickContextWindow _quickMenuWin;
        private TrayContextWindow _trayMenuWin;

        internal PackLibrary PackLib { get { return _packLib; } }
        internal CatPack ActiveCat { get { return _activeCat; } }
        internal GachaEngine Gacha { get { return _gacha; } }
        internal KeyStatsEngine KeyStats { get { return _keyStats; } }
        internal string SelectedCatId
        {
            get
            {
                return (_switchActive && _switchTargetCat != null)
                    ? _switchTargetCat.Id
                    : (_activeCat != null ? _activeCat.Id : _settings.CatBreed);
            }
        }
        internal KeyboardPack ActiveKeyboard { get { return _activeKeyboard; } }
        internal MousePack ActiveMouse { get { return _activeMouse; } }
        internal AppSettings Settings { get { return _settings; } }
        internal string PacksDir { get { return _packsDir; } }
        internal string UserPacksDir { get { return _userPacksDir; } }

        // Active cat sprites (swapped cleanly by ApplyCatPack)
        private BitmapImage _imgBackBody;
        private BitmapImage _imgHeadOpen;
        private BitmapImage _imgHeadBlink;
        private BitmapImage _imgHeadHappy;
        private BitmapImage _imgPawLeft;
        private BitmapImage _imgPawRight;

        // Active breed limb tuning

        // Sound players & low-latency polyphonic keyboard/mouse mixer
        private SoundPlayer _sndClack;
        private SoundPlayer _sndPet;
        private KeyboardAudioEngine _audioEngine;

        // Visual hierarchy (Z-ordered cleanly so keyboard NEVER moves!)
        private readonly Canvas _rootCanvas;
        private readonly ScaleTransform _rootScale;

        // Z0: Back body + tail + optional full-body scruff-hang sprite, wagging tail & mapped accessories
        private readonly Image _backBodyImg;
        private readonly Canvas _scruffBehindAccLayer;
        private readonly LiveTailMeshView _scruffTailView;
        private readonly Image _scruffHangImg;
        private readonly Canvas _scruffFrontAccLayer;
        private readonly ScaleTransform _scruffHangScale;
        private readonly RotateTransform _scruffPendulumRotate;
        private readonly TranslateTransform _scruffHangTranslate;
        private readonly ScaleTransform _bodyBreedScale;
        private readonly ScaleTransform _bodyBreathScale;
        private readonly SkewTransform _bodyLeanSkew;
        private readonly RotateTransform _bodyLeanRotate;
        private readonly TranslateTransform _bodyTranslate;
        private static readonly RectangleGeometry RestingDeskBodyClip = CreateFrozenRectClip(-120, -180, 880, 552 + 180);

        private static RectangleGeometry CreateFrozenRectClip(double x, double y, double w, double h)
        {
            var g = new RectangleGeometry(new Rect(x, y, w, h));
            g.Freeze();
            return g;
        }

        // Z1: ROCK-SOLID FIXED interactive keyboard (theme hot-swappable via KeyboardPack!)
        private readonly Canvas _keyboardLayer;
        private Polygon _kbBasePoly;
        private Polygon _kbWellPoly;
        private readonly Dictionary<int, KeyDef> _vkToKey = new Dictionary<int, KeyDef>();
        private readonly Dictionary<int, string> _vkPopupOverrides = new Dictionary<int, string>();
        private readonly List<KeyDef> _allKeys = new List<KeyDef>();
        private KeyDef _fallbackKey;

        // Z2: Dynamically sliding wireless mouse + L/R click button glow (hot-swappable via MousePack!)
        private readonly Canvas _mouseLayer;
        private readonly Image _mouseImg;
        private readonly Ellipse _mouseShadow;
        private readonly System.Windows.Shapes.Path _mouseLeftGlow;
        private readonly System.Windows.Shapes.Path _mouseRightGlow;
        private double _mouseSpriteW = 82.0;
        private double _mouseSpriteH = 80.0;
        private double _mousePadCenterX = 128.0;
        private double _mousePadCenterY = 552.0;
        private double _mousePadRangeX = 32.0;
        private double _mousePadRangeY = 40.0;
        private double _mousePosX = 128.0;
        private double _mousePosY = 552.0;
        private double _mouseTargetX = 128.0;
        private double _mouseTargetY = 552.0;
        private double _mouseLeftClickGlow = 0;
        private double _mouseRightClickGlow = 0;
        private double _mouseReachBlend = 0; // Smooth 0..1 lean/shoulder blend when reaching for mouse
        private double _bodyLeanAngle = 0;   // Unified full-body lean angle around hip pivot (320, 545)
        private double _bodyLeanShiftX = 0;  // Unified full-body weight shift X
        private double _breedScaleVal = 1.0;

        // Z0: Centered GPU-skinned live tail + behind-body accessories + seated body (hosted in clip container for desk-duck handover!)
        private readonly Canvas _bodyClipHost;
        private readonly Canvas _armsClipHost;
        private readonly Canvas _headClipHost;
        private readonly LiveTailMeshView _liveTailView;
        private readonly LiveHeadEarMeshView _headEarMesh;

        // Z3: Articulated IK Left & Right fluffy arms + paws
        private readonly Canvas _armsLayer;
        private readonly TranslateTransform _armsTranslate;
        private PawRig _leftPaw;
        private PawRig _rightPaw;

        // Z4: Fluffy chest ruff + head + live 360-degree tracking eyes (dynamically rebuilt per CatPack!)
        private readonly Canvas _headGroup;
        private readonly ScaleTransform _headBreedScale;
        private readonly RotateTransform _headRotate;
        private readonly RotateTransform _headBodyLeanRotate;
        private readonly TranslateTransform _headTranslate;
        private readonly Canvas _liveEyesLayer;
        private readonly Canvas _autoBlinkLayer;
        private readonly Canvas _autoHappyLidLayer;
        private readonly Canvas _autoHappyBlushLayer;
        private TranslateTransform _leftPupilOffset;
        private TranslateTransform _rightPupilOffset;
        private ScaleTransform _leftPupilScale;
        private ScaleTransform _rightPupilScale;
        private readonly Image _headImg;
        private readonly Canvas _accessoryLayer;
        private readonly Canvas _behindBodyAccessoryLayer;
        private readonly Canvas _bodyAccessoryLayer;
        private readonly Canvas _bodyAccClipHost;
        private readonly Canvas _pawAccessoryLayer;
        private readonly Canvas _pawAccHost;
        private Geometry _sleepDeskClip5Row;
        private Geometry _sleepDeskClip6Row;

        // Startled / shocked handover expression overlay + bouncy red exclamation mark (!)
        private readonly Canvas _shockFaceLayer;
        private readonly System.Windows.Shapes.Path _shockBrowL;
        private readonly System.Windows.Shapes.Path _shockBrowR;
        private readonly Ellipse _shockMouth;
        private readonly System.Windows.Shapes.Path _shockLines;
        private readonly Canvas _shockExclamation;
        private readonly ScaleTransform _shockExclScale;
        private readonly RotateTransform _shockExclRotate;
        private readonly Brush _runFadeBottomMask;

        // Cat switch handover & direct clip animation layer (supports PNG sequence/GIF/sheet + 60 FPS Spine-2D + fallback!)
        private readonly SpineHandoverView _spineHandoverView;
        private readonly SpineShockFxView _spineShockFxView;
        private readonly Image _clipAnimImg;
        private readonly ScaleTransform _clipAnimScale;
        private readonly TranslateTransform _clipAnimTranslate;
        private bool _switchActive = false;
        private double _switchElapsed = 0;
        private CatPack _switchOutgoingCat = null;
        private CatPack _switchTargetCat = null;
        private bool _switchSwapped = false;
        private const double SwitchShockDur = 0.65;   // Look LEFT + startled jump & tremble + red '!'
        private const double SwitchRunOutDur = 1.15;  // Turn launch (_1) -> 60 FPS Spine-2D gallop RIGHT (0.65..1.80)
        private const double SwitchWaitDur = 1.00;    // Exact 1.0s empty desk pause (1.80..2.80)
        private const double SwitchWalkInDur = 1.12;  // 60 FPS Spine-2D 4-beat feline walk IN from LEFT (2.80..3.92)
        private const double SwitchSitDur = 0.88;     // 60 FPS hind-leg fold -> 3/4 sit (_6) -> live seated settle (3.92..4.80)

        // Active breed limb & eye tuning
        private double _pawWidth = 82.0;
        private double _pawHeight = 54.0;
        private double _eyeMaxLookX = 7.8;
        private double _eyeMaxLookY = 5.2;
        private double _activeEyeCy = 193.0;

        // Z5: Floating keycap popups, hearts, zoom badge & subtle hover control-panel pill
        private readonly Canvas _effectsCanvas;
        private readonly Border _zoomBadge;
        private readonly TextBlock _zoomBadgeText;
        private double _zoomBadgeTimer = 0;
        private readonly Border _panelHoverBtn;
        private bool _petHovered = false;
        private double _panelHoverOpacity = 0;
        private readonly Border _boxNotifyPill;
        private readonly TextBlock _boxNotifyText;
        private readonly TranslateTransform _boxNotifyBounce;
        private readonly Border _miniCounterPill;
        private readonly TextBlock _miniCounterText;
        private double _gachaUiSyncAge = 0;

        // Cached physical-pixel screen bounds for fast lock-free Ctrl+Wheel hit test in WH_MOUSE_LL
        private volatile int _winPxLeft = 0;
        private volatile int _winPxTop = 0;
        private volatile int _winPxRight = 0;
        private volatile int _winPxBottom = 0;

        private const double DodgeReturnDelay = 0.40;
        private const int DodgeApproachPadding = 8;
        private const int DodgeReturnPadding = 20;
        private readonly Random _dodgeRandom = new Random();
        private Drawing.Rectangle? _dodgeHome;
        private bool _dodgeHidden;
        private double _dodgeClearSince = -1;

        private readonly int _selfProcessId = Process.GetCurrentProcess().Id;
        private bool _fullscreenHidden = false;
        private double _fullscreenPollAge = 0.0;
        private double _lastActivitySec = 0.0;
        private bool _isIdleFps = false;
        private int _currentTimerMs = 16;
        private double _lastMouseVisX = double.NaN;
        private double _lastMouseVisY = double.NaN;
        private static readonly DropShadowEffect PopupShadow = CreateFrozenPopupShadow();
        private static readonly FontFamily PopupFont = new FontFamily("Microsoft YaHei UI, Segoe UI");

        private static DropShadowEffect CreateFrozenPopupShadow()
        {
            var e = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 8,
                ShadowDepth = 3,
                Opacity = 0.2
            };
            e.Freeze();
            return e;
        }

        private bool HasDesktopSurface { get { return !_settings.BackgroundMode && !_dodgeHidden && !_fullscreenHidden && IsVisible; } }
        private long _lastHookZoomTick = -1000;
        private Microsoft.Win32.PowerModeChangedEventHandler _powerModeHandler;
        private Microsoft.Win32.SessionSwitchEventHandler _sessionSwitchHandler;
        private Microsoft.Win32.SessionEndingEventHandler _sessionEndingHandler;
        private EventHandler _displaySettingsHandler;
        private bool _isFirstRun;

        // Tray icon
        private WinForms.NotifyIcon _trayIcon;

        // Global Hooks
        private IntPtr _kbHook = IntPtr.Zero;
        private IntPtr _msHook = IntPtr.Zero;
        private LowLevelProc _kbProc;
        private LowLevelProc _msProc;

        // Animation State
        private readonly DispatcherTimer _timer;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly Random _rng = new Random();
        private double _lastTime = 0;

        // Live eye tracking (tracks typed key while typing, returns to mouse cursor when idle/using mouse!)
        private double _eyeLookX = 0;
        private double _eyeLookY = 0;
        private double _eyeTargetX = 0;
        private double _eyeTargetY = 0;
        private double _typingEyeTimer = 0;
        private double _typingEyeTargetX = 320.0;
        private double _typingEyeTargetY = 575.0;
        private bool _forceTestEyeLook = false;
        private double _eyeInputIdleTimer = 0;
        private double _idleGlanceDelay = 2.0;
        private double _idleGlanceTimer = 0;
        private double _idleGlanceX = 0;
        private double _idleGlanceY = 0;
        private bool _idleGlanceActive = false;
        private bool _eyeInputFromKeyboard = false;

        // Mouse sync state
        private bool _mouseActive = false;
        private double _mouseIdleTimer = 0;
        private double _mouseClickTap = 0;

        // Blink state
        private bool _isBlinking = false;
        private double _blinkTimer = 0;
        private double _nextBlinkIn = 3.2;

        // Petting state
        private double _petTimer = 0;
        private double _petAnimElapsed = 0;
        private double _heartSpawnCooldown = 0;
        private Point _lastHeadHoverPos = new Point(-999, -999);
        private double _rubDistance = 0;

        // Dragging & scruff-lift spring physics state
        private bool _isDragging = false;
        private bool _dragMoved = false;
        private Point _dragStartMouse;
        private double _dragStartLeft;
        private double _dragStartTop;
        private double _dragLiftBlend = 0.0;
        private double _dragLastLeft = 0.0;
        private double _dragLastTop = 0.0;
        private double _dragVelX = 0.0;
        private double _dragVelY = 0.0;
        private double _dragSwingAngle = 0.0;
        private double _dragSwingVel = 0.0;
        private double _dragBounceY = 0.0;
        private double _dragBounceVel = 0.0;
        private double _dragHipTrailX = 0.0;
        private double _dragLiftY = 0.0;

        // Probabilistic feline idle sleep state machine:
        // Awake (periodic random dice roll starting 1.5~3s after idle; might doze off immediately OR stay wide awake indefinitely!)
        //   -> Drowsy (sits with closed eyes nodding off for random 6~14s)
        //   -> Sleeping (lies down on paws + Zzz; 50% chance wakes itself up after 20~65s, 50% stays asleep until user wakes it!)
        private enum IdleSleepPhase { Awake = 0, Drowsy = 1, Sleeping = 2 }
        private const double DrowsyRollChance = 0.12;       // ~12% per 2.5~4s check -> sometimes nods off in 2s, sometimes never!
        private const double DrowsyDurationMinSec = 6.0;
        private const double DrowsyDurationMaxSec = 14.0;
        private const double SelfWakeChance = 0.50;         // 50% wakes up naturally after a nap; 50% heavy sleeper until woken!
        private const double SelfWakeMinSec = 20.0;
        private const double SelfWakeMaxSec = 65.0;

        private IdleSleepPhase _sleepPhase = IdleSleepPhase.Awake;
        private double _sleepPhaseElapsed = 0.0;
        private double _drowsyCheckTimer = 2.0;
        private double _drowsyDurationSec = 9.0;
        private double _selfWakeDurationSec = double.PositiveInfinity;
        private double _nextSleepTiltDeg = 9.5;
        private bool _manualSleep = false;
        private double _manualSleepGrace = 0.0;
        private double _sleepBlend = 0.0;       // 0 = awake sitting, 1 = peacefully lying down on paws
        private double _drowsyNodY = 0.0;
        private double _drowsyTilt = 0.0;
        private bool _drowsyEyesClosed = false;
        private double _sleepBreathPhase = 0.0;
        private double _zzzSpawnCooldown = 0.4;
        private LinearGradientBrush _sleepManeMask;
        private GradientStop _sleepManeStopOpaque;
        private GradientStop _sleepManeStopClear;
        private readonly List<SleepZzzParticle> _sleepZzz = new List<SleepZzzParticle>();
        private static readonly FontFamily SleepZzzFont = new FontFamily("Segoe Print, Comic Sans MS, Microsoft YaHei UI");

        internal bool IsSleepingOrDrowsy { get { return _manualSleep || _sleepPhase != IdleSleepPhase.Awake || _sleepBlend > 0.15; } }

        // Typing Combo Focus state (fast typing -> alert perked ears + dilated pupils + livelier tail + soft focus sparks!)
        private readonly Queue<double> _recentKeyTimes = new Queue<double>();
        private double _comboFocusLevel = 0.0;
        private double _focusSparkCooldown = 0.4;

        // Particles
        private readonly List<KeycapPopup> _popups = new List<KeycapPopup>();
        private readonly List<HeartParticle> _hearts = new List<HeartParticle>();

        // Dynamic keyboard theme brushes (updated cleanly by ApplyKeyboardPack!)
        private Brush _keyNormalBg = FreezeBrush(new SolidColorBrush(Color.FromRgb(247, 244, 236)));
        private Brush _keyAccentBg = FreezeBrush(new SolidColorBrush(Color.FromRgb(230, 184, 82)));
        private Brush _keyLitBg = FreezeBrush(new SolidColorBrush(Color.FromRgb(255, 208, 72)));
        private Brush _keyNormalBorder = FreezeBrush(new SolidColorBrush(Color.FromRgb(184, 178, 168)));
        private Brush _keyAccentBorder = FreezeBrush(new SolidColorBrush(Color.FromRgb(186, 138, 46)));
        private Brush _keyLitBorder = FreezeBrush(new SolidColorBrush(Color.FromRgb(255, 136, 18)));
        private Brush _keyTextBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(78, 72, 66)));
        private Brush _keyAccentTextBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(78, 72, 66)));
        private Brush _keyLitTextBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(58, 40, 16)));
        private Brush _popupBg = FreezeBrush(new SolidColorBrush(Color.FromRgb(253, 250, 244)));
        private Brush _popupBorder = FreezeBrush(new SolidColorBrush(Color.FromRgb(126, 118, 108)));
        private Brush _popupText = FreezeBrush(new SolidColorBrush(Color.FromRgb(56, 52, 48)));
        private DropShadowEffect _keyGlowEffect = CreateKeyGlowEffect(Color.FromRgb(255, 178, 36));

        private static DropShadowEffect CreateKeyGlowEffect(Color color)
        {
            var e = new DropShadowEffect
            {
                Color = color,
                BlurRadius = 14,
                ShadowDepth = 0,
                Opacity = 0.95
            };
            e.Freeze();
            return e;
        }

        private static Brush FreezeBrush(Brush b)
        {
            b.Freeze();
            return b;
        }

        public PetWindow(bool selfTest, string previewCatId = null, string previewOutDir = null)
        {
            _selfTest = selfTest;
            _assetsDir = AppPaths.AssetsDir;
            _packsDir = AppPaths.BuiltinPacksDir;
            _userPacksDir = AppPaths.UserPacksDir;
            if (!_selfTest) AppPaths.EnsureDataDirs();
            _isFirstRun = !_selfTest && !File.Exists(AppPaths.SettingsPath) && !File.Exists(AppPaths.SettingsPath + ".bak");
            _settings = AppSettings.Load();
            if (_selfTest) _settings.ReadOnlyMode = true;
            _gacha = new GachaEngine(AppPaths.SoftwareDir, AppPaths.DataDir);
            if (_selfTest) _gacha.ReadOnlyMode = true;
            _keyStats = new KeyStatsEngine(AppPaths.DataDir);
            if (_selfTest) _keyStats.ReadOnlyMode = true;

            Title = "RagdollClack";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = _settings.Topmost;

            LoadAssets();

            double effScale = BaseRenderScale * _settings.Scale;
            _rootScale = new ScaleTransform(effScale, effScale);
            _rootCanvas = new Canvas
            {
                Width = LogicalW,
                Height = LogicalH,
                Background = Brushes.Transparent,
                RenderTransform = _rootScale
            };

            // ========== Z0: Back Body & Tail ==========
            _scruffPendulumRotate = new RotateTransform(0, 320, 56);
            _scruffHangScale = new ScaleTransform(1.0, 1.0, 320, 56);
            _scruffHangTranslate = new TranslateTransform(0, 0);
            _bodyBreedScale = new ScaleTransform(1.0, 1.0, 320, 550);
            _bodyBreathScale = new ScaleTransform(1.0, 1.0, 320, 550);
            _bodyLeanSkew = new SkewTransform(0, 0, 320, 545);
            _bodyLeanRotate = new RotateTransform(0, 320, 545);
            _bodyTranslate = new TranslateTransform(0, 0);
            var bodyTf = new TransformGroup();
            bodyTf.Children.Add(_bodyBreedScale);
            bodyTf.Children.Add(_bodyBreathScale);
            bodyTf.Children.Add(_bodyLeanSkew);
            bodyTf.Children.Add(_bodyLeanRotate);
            bodyTf.Children.Add(_bodyTranslate);
            _backBodyImg = new Image
            {
                Source = _imgBackBody,
                Width = 640,
                Height = 640,
                RenderTransform = bodyTf
            };
            RenderOptions.SetBitmapScalingMode(_backBodyImg, BitmapScalingMode.HighQuality);

            _behindBodyAccessoryLayer = new Canvas { Width = 640, Height = 640, RenderTransform = bodyTf, IsHitTestVisible = false };
            _behindBodyAccessoryLayer.SetBinding(OpacityProperty, new System.Windows.Data.Binding("Opacity") { Source = _backBodyImg });
            _liveTailView = new LiveTailMeshView();
            _liveTailView.SetBinding(OpacityProperty, new System.Windows.Data.Binding("Opacity") { Source = _backBodyImg });
            _bodyClipHost = new Canvas { Width = LogicalW, Height = LogicalH, Clip = RestingDeskBodyClip, RenderTransform = _scruffPendulumRotate };
            _bodyClipHost.Children.Add(_liveTailView);
            _bodyClipHost.Children.Add(_behindBodyAccessoryLayer);
            _bodyClipHost.Children.Add(_backBodyImg);
            _rootCanvas.Children.Add(_bodyClipHost);

            // ========== Z0.5: HANDOVER & DIRECT CLIP ANIMATION LAYER (strictly behind keyboard & mouse!) ==========
            _spineHandoverView = new SpineHandoverView
            {
                Width = LogicalW,
                Height = LogicalH,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            _rootCanvas.Children.Add(_spineHandoverView);

            _clipAnimScale = new ScaleTransform(1.0, 1.0, 320, 550);
            _clipAnimTranslate = new TranslateTransform(0, 0);
            var clipTf = new TransformGroup();
            clipTf.Children.Add(_clipAnimScale);
            clipTf.Children.Add(_clipAnimTranslate);
            _clipAnimImg = new Image
            {
                Width = 640,
                Height = 640,
                Stretch = Stretch.Uniform,
                RenderTransform = clipTf,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(_clipAnimImg, BitmapScalingMode.HighQuality);
            _rootCanvas.Children.Add(_clipAnimImg);

            // ========== Z1: ROCK-SOLID FIXED INTERACTIVE VECTOR KEYBOARD ==========
            _keyboardLayer = new Canvas
            {
                Width = LogicalW,
                Height = LogicalH,
                IsHitTestVisible = true
            };
            BuildInteractiveKeyboard(_settings.KeyboardLayout);
            _rootCanvas.Children.Add(_keyboardLayer);

            // ========== Z2: DYNAMIC SLIDING WIRELESS MOUSE ==========
            _mouseLayer = new Canvas
            {
                Width = LogicalW,
                Height = LogicalH,
                IsHitTestVisible = false
            };
            _mouseShadow = new Ellipse
            {
                Width = 84,
                Height = 32,
                Fill = new RadialGradientBrush(Color.FromArgb(65, 35, 30, 28), Color.FromArgb(0, 35, 30, 28))
            };
            _mouseLayer.Children.Add(_mouseShadow);

            _mouseImg = new Image
            {
                Source = _activeMouse.Sprite,
                Width = _activeMouse.Width,
                Height = _activeMouse.Height,
                Stretch = Stretch.Uniform
            };
            RenderOptions.SetBitmapScalingMode(_mouseImg, BitmapScalingMode.HighQuality);
            _mouseLayer.Children.Add(_mouseImg);

            // Subtle click glow patches matching left & right mouse buttons
            _mouseLeftGlow = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 10,36 C 14,12 36,4 44,6 L 38,34 Z"),
                Fill = FreezeBrush(new SolidColorBrush(Color.FromArgb(190, 255, 206, 86))),
                Opacity = 0
            };
            _mouseRightGlow = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 48,7 C 68,12 76,26 74,40 L 42,35 Z"),
                Fill = FreezeBrush(new SolidColorBrush(Color.FromArgb(190, 255, 206, 86))),
                Opacity = 0
            };
            _mouseLayer.Children.Add(_mouseLeftGlow);
            _mouseLayer.Children.Add(_mouseRightGlow);
            PositionMouseVisual(_mousePosX, _mousePosY);
            _rootCanvas.Children.Add(_mouseLayer);

            // ========== Z3: ARTICULATED IK LEFT & RIGHT FLUFFY ARMS + PAWS ==========
            _armsTranslate = new TranslateTransform(0, 0);
            _armsLayer = new Canvas
            {
                Width = LogicalW,
                Height = LogicalH,
                RenderTransform = _armsTranslate,
                IsHitTestVisible = false
            };
            _leftPaw = CreatePawRig(shoulderX: 248, shoulderY: 370, restX: 256, restY: 524, pawImg: _imgPawLeft, isLeft: true);
            _rightPaw = CreatePawRig(shoulderX: 392, shoulderY: 370, restX: 384, restY: 524, pawImg: _imgPawRight, isLeft: false);
            _armsClipHost = new Canvas { Width = LogicalW, Height = LogicalH, IsHitTestVisible = false, RenderTransform = _scruffPendulumRotate };
            _armsClipHost.Children.Add(_armsLayer);
            _rootCanvas.Children.Add(_armsClipHost);

            // ========== Z4: HEAD + FLUFFY CHEST RUFF + LIVE 360-DEGREE TRACKING EYES ==========
            _headBreedScale = new ScaleTransform(1.0, 1.0, 320, 550);
            _headRotate = new RotateTransform(0, 320, 380);
            _headBodyLeanRotate = new RotateTransform(0, 320, 545);
            _headTranslate = new TranslateTransform(0, 0);
            var headTf = new TransformGroup();
            headTf.Children.Add(_headBreedScale);
            headTf.Children.Add(_headRotate);
            headTf.Children.Add(_headBodyLeanRotate);
            headTf.Children.Add(_headTranslate);

            _headGroup = new Canvas
            {
                Width = 640,
                Height = 640,
                RenderTransform = headTf,
                IsHitTestVisible = true
            };

            // Dynamic live eyes container (rebuilt cleanly whenever switching CatPack!)
            _liveEyesLayer = new Canvas { Width = 640, Height = 640, IsHitTestVisible = false };
            _headGroup.Children.Add(_liveEyesLayer);

            // Built-in procedural smooth eyelid fallback (for custom AI cat packs that omit head_blink / head_happy!)
            // Placed right under _headImg so head_open.png's own eye cutout clips the eyelid seamlessly with zero seams.
            _autoBlinkLayer = new Canvas { Width = 640, Height = 640, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
            _headGroup.Children.Add(_autoBlinkLayer);

            _autoHappyLidLayer = new Canvas { Width = 640, Height = 640, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
            _headGroup.Children.Add(_autoHappyLidLayer);

            _headImg = new Image
            {
                Source = _imgHeadOpen,
                Width = 640,
                Height = 640
            };
            RenderOptions.SetBitmapScalingMode(_headImg, BitmapScalingMode.HighQuality);
            _headGroup.Children.Add(_headImg);

            // Live2D-style GPU ArtMesh ear deformer (strictly isolated to ears above eyes — zero face/accessory warp!)
            _headEarMesh = new LiveHeadEarMeshView();
            _headGroup.Children.Add(_headEarMesh);

            _autoHappyBlushLayer = new Canvas { Width = 640, Height = 640, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
            _headGroup.Children.Add(_autoHappyBlushLayer);

            // Head-anchored accessories share all of the head transforms.
            _accessoryLayer = new Canvas
            {
                Width = 640,
                Height = 640,
                IsHitTestVisible = false
            };
            _headGroup.Children.Add(_accessoryLayer);

            // Startled / shocked facial overlay (raised surprised brows + shocked "O" mouth + cartoon shock rays!)
            _shockFaceLayer = new Canvas
            {
                Width = 640,
                Height = 640,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            var browBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(92, 66, 52)));
            _shockBrowL = new System.Windows.Shapes.Path
            {
                Stroke = browBrush,
                StrokeThickness = 3.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            _shockBrowR = new System.Windows.Shapes.Path
            {
                Stroke = browBrush,
                StrokeThickness = 3.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            _shockMouth = new Ellipse
            {
                Width = 19,
                Height = 23,
                Fill = FreezeBrush(new SolidColorBrush(Color.FromRgb(236, 126, 136))),
                Stroke = browBrush,
                StrokeThickness = 2.6
            };
            _shockLines = new System.Windows.Shapes.Path
            {
                Stroke = FreezeBrush(new SolidColorBrush(Color.FromRgb(235, 58, 52))),
                StrokeThickness = 3.2,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            _shockFaceLayer.Children.Add(_shockBrowL);
            _shockFaceLayer.Children.Add(_shockBrowR);
            _shockFaceLayer.Children.Add(_shockMouth);
            _shockFaceLayer.Children.Add(_shockLines);
            _headGroup.Children.Add(_shockFaceLayer);

            // Bouncy bright RED exclamation mark (!) popping right above the startled cat!
            _shockExclScale = new ScaleTransform(1.0, 1.0, 32, 74);
            _shockExclRotate = new RotateTransform(-10.0, 32, 74);
            var exclTf = new TransformGroup();
            exclTf.Children.Add(_shockExclScale);
            exclTf.Children.Add(_shockExclRotate);
            _shockExclamation = new Canvas
            {
                Width = 64,
                Height = 86,
                RenderTransform = exclTf,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Effect = new DropShadowEffect
                {
                    Color = Color.FromRgb(120, 18, 18),
                    BlurRadius = 10,
                    ShadowDepth = 2,
                    Opacity = 0.35
                }
            };
            var exclBar = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 23,12 C 23,5 41,5 41,12 L 37,50 C 36.5,55 27.5,55 27,50 Z"),
                Fill = FreezeBrush(new SolidColorBrush(Color.FromRgb(236, 36, 36))),
                Stroke = Brushes.White,
                StrokeThickness = 4.5,
                StrokeLineJoin = PenLineJoin.Round
            };
            var exclDot = new Ellipse
            {
                Width = 17,
                Height = 17,
                Fill = FreezeBrush(new SolidColorBrush(Color.FromRgb(236, 36, 36))),
                Stroke = Brushes.White,
                StrokeThickness = 4.0
            };
            Canvas.SetLeft(exclDot, 23.5);
            Canvas.SetTop(exclDot, 60.0);
            _shockExclamation.Children.Add(exclBar);
            _shockExclamation.Children.Add(exclDot);
            Canvas.SetLeft(_shockExclamation, 212);
            Canvas.SetTop(_shockExclamation, 12);
            _headGroup.Children.Add(_shockExclamation);

            // Soft bottom fade mask applied ONLY while running out/in so the lower torso crop never shows past the keyboard edge!
            var runMask = new LinearGradientBrush
            {
                StartPoint = new Point(0.5, 0.0),
                EndPoint = new Point(0.5, 1.0)
            };
            runMask.GradientStops.Add(new GradientStop(Color.FromArgb(255, 0, 0, 0), 0.0));
            runMask.GradientStops.Add(new GradientStop(Color.FromArgb(255, 0, 0, 0), 0.78));
            runMask.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.87));
            runMask.Freeze();
            _runFadeBottomMask = runMask;

            _headClipHost = new Canvas { Width = LogicalW, Height = LogicalH, RenderTransform = _scruffPendulumRotate };
            _headClipHost.Children.Add(_headGroup);
            _rootCanvas.Children.Add(_headClipHost);

            // Body anchors use the torso transform, wrapped in a stationary clip host so ties/scarves clip cleanly at keyboard rim during sleep & handover!
            _bodyAccessoryLayer = new Canvas { Width = 640, Height = 640, RenderTransform = bodyTf, IsHitTestVisible = false };
            _bodyAccessoryLayer.SetBinding(OpacityProperty, new System.Windows.Data.Binding("Opacity") { Source = _headGroup });
            _bodyAccClipHost = new Canvas { Width = LogicalW, Height = LogicalH, IsHitTestVisible = false, RenderTransform = _scruffPendulumRotate };
            _bodyAccClipHost.Children.Add(_bodyAccessoryLayer);
            _rootCanvas.Children.Add(_bodyAccClipHost);

            // Dedicated full-body scruff-lifted stack (behind accessories -> live wagging tail -> cat body -> front accessories!)
            var scruffHangTf = new TransformGroup();
            scruffHangTf.Children.Add(_scruffHangScale);
            scruffHangTf.Children.Add(_scruffPendulumRotate);
            scruffHangTf.Children.Add(_scruffHangTranslate);

            _scruffBehindAccLayer = new Canvas
            {
                Width = 640,
                Height = 640,
                RenderTransform = scruffHangTf,
                Opacity = 0.0,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            _rootCanvas.Children.Add(_scruffBehindAccLayer);

            _scruffTailView = new LiveTailMeshView
            {
                RenderTransform = scruffHangTf,
                Opacity = 0.0,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            _rootCanvas.Children.Add(_scruffTailView);

            _scruffHangImg = new Image
            {
                Width = 640,
                Height = 640,
                Stretch = Stretch.Uniform,
                RenderTransform = scruffHangTf,
                Opacity = 0.0,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(_scruffHangImg, BitmapScalingMode.HighQuality);
            _rootCanvas.Children.Add(_scruffHangImg);

            _scruffFrontAccLayer = new Canvas
            {
                Width = 640,
                Height = 640,
                RenderTransform = scruffHangTf,
                Opacity = 0.0,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            _rootCanvas.Children.Add(_scruffFrontAccLayer);

            // Paw attachments need the same opacity and slide as the live arms, but draw above the chest.
            _pawAccessoryLayer = new Canvas { Width = 640, Height = 640, RenderTransform = _armsTranslate, IsHitTestVisible = false };
            _pawAccessoryLayer.SetBinding(OpacityProperty, new System.Windows.Data.Binding("Opacity") { Source = _armsLayer });
            _pawAccHost = new Canvas { Width = LogicalW, Height = LogicalH, IsHitTestVisible = false, RenderTransform = _scruffPendulumRotate };
            _pawAccHost.Children.Add(_pawAccessoryLayer);
            _rootCanvas.Children.Add(_pawAccHost);

            // ========== Z5: FLOATING KEYCAP POPUPS & PETTING HEARTS ==========
            _effectsCanvas = new Canvas
            {
                Width = LogicalW,
                Height = LogicalH,
                IsHitTestVisible = false
            };
            _rootCanvas.Children.Add(_effectsCanvas);

            // Crisp top-layer red exclamation mark '!' + shock sparks for Spine-2D handover
            _spineShockFxView = new SpineShockFxView
            {
                Width = LogicalW,
                Height = LogicalH,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            _rootCanvas.Children.Add(_spineShockFxView);

            // Subtle zoom percentage badge shown briefly during Ctrl+Wheel resizing
            _zoomBadgeText = new TextBlock
            {
                Text = "100%",
                FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI"),
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(255, 250, 242))
            };
            _zoomBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(205, 58, 50, 44)),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14, 5, 14, 5),
                Child = _zoomBadgeText,
                Opacity = 0,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(_zoomBadge, LogicalW * 0.5 - 42);
            Canvas.SetTop(_zoomBadge, 18);
            _rootCanvas.Children.Add(_zoomBadge);

            // Crisp frosted-glass launcher pill that fades in ONLY while hovering the pet (sized cleanly for 0.55x render scale!)
            _panelHoverBtn = new Border
            {
                Background = FreezeBrush(new SolidColorBrush(Color.FromArgb(206, 22, 26, 36))),
                BorderBrush = FreezeBrush(new SolidColorBrush(Color.FromArgb(115, 255, 255, 255))),
                BorderThickness = new Thickness(2.0),
                CornerRadius = new CornerRadius(22),
                Padding = new Thickness(18, 9, 20, 9),
                Opacity = 0,
                Cursor = Cursors.Hand,
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = "✦",
                            FontSize = 24,
                            FontWeight = FontWeights.Bold,
                            Foreground = FreezeBrush(new SolidColorBrush(Color.FromRgb(255, 208, 102))),
                            Margin = new Thickness(0, 0, 7, 0),
                            VerticalAlignment = VerticalAlignment.Center
                        },
                        new TextBlock
                        {
                            Text = "面板",
                            FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                            FontSize = 24,
                            FontWeight = FontWeights.Bold,
                            Foreground = FreezeBrush(new SolidColorBrush(Color.FromRgb(248, 250, 255))),
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    }
                },
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 14,
                    ShadowDepth = 2,
                    Opacity = 0.28
                }
            };
            _panelHoverBtn.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
            };
            _panelHoverBtn.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                OpenPalette();
            };
            Canvas.SetLeft(_panelHoverBtn, LogicalW - 142);
            Canvas.SetTop(_panelHoverBtn, 16);
            _rootCanvas.Children.Add(_panelHoverBtn);

            // Bouncy glowing blind-box pill (appears ONLY when user has unopened blind boxes!)
            _boxNotifyBounce = new TranslateTransform(0, 0);
            _boxNotifyText = new TextBlock
            {
                Text = "🎁 ×1",
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 23,
                FontWeight = FontWeights.Bold,
                Foreground = FreezeBrush(new SolidColorBrush(Color.FromRgb(255, 222, 118))),
                VerticalAlignment = VerticalAlignment.Center
            };
            _boxNotifyPill = new Border
            {
                Background = FreezeBrush(new SolidColorBrush(Color.FromArgb(218, 28, 26, 36))),
                BorderBrush = FreezeBrush(new SolidColorBrush(Color.FromArgb(215, 255, 204, 88))),
                BorderThickness = new Thickness(2.2),
                CornerRadius = new CornerRadius(22),
                Padding = new Thickness(16, 8, 18, 8),
                Cursor = Cursors.Hand,
                Visibility = Visibility.Collapsed,
                RenderTransform = _boxNotifyBounce,
                Child = _boxNotifyText,
                Effect = new DropShadowEffect
                {
                    Color = Color.FromRgb(255, 196, 66),
                    BlurRadius = 16,
                    ShadowDepth = 0,
                    Opacity = 0.55
                }
            };
            _boxNotifyPill.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            _boxNotifyPill.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                OpenPaletteToTab("gacha");
            };
            Canvas.SetLeft(_boxNotifyPill, 16);
            Canvas.SetTop(_boxNotifyPill, 16);
            _rootCanvas.Children.Add(_boxNotifyPill);

            // Optional minimalist desktop tap counter pill (hidden by default; toggled in Control Window!)
            _miniCounterText = new TextBlock
            {
                Text = "🐾 0/100",
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                Foreground = FreezeBrush(new SolidColorBrush(Color.FromRgb(236, 240, 250))),
                VerticalAlignment = VerticalAlignment.Center
            };
            _miniCounterPill = new Border
            {
                Background = FreezeBrush(new SolidColorBrush(Color.FromArgb(186, 22, 26, 36))),
                BorderBrush = FreezeBrush(new SolidColorBrush(Color.FromArgb(80, 255, 255, 255))),
                BorderThickness = new Thickness(1.6),
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(14, 6, 15, 6),
                Cursor = Cursors.Hand,
                Visibility = Visibility.Collapsed,
                Child = _miniCounterText
            };
            _miniCounterPill.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            _miniCounterPill.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                OpenPaletteToTab("gacha");
            };
            Canvas.SetLeft(_miniCounterPill, 16);
            Canvas.SetTop(_miniCounterPill, 16);
            _rootCanvas.Children.Add(_miniCounterPill);

            Content = _rootCanvas;
            ApplyKeyboardPack(_activeKeyboard, saveSetting: false);
            ApplyMousePack(_activeMouse, saveSetting: false);
            ApplyCatPack(_activeCat, saveSetting: false);
            UpdateGachaHud();
            ApplyScaleAndBounds(preservePosition: !double.IsNaN(_settings.Left) && !double.IsNaN(_settings.Top));

            MouseLeftButtonDown += OnWindowMouseDown;
            MouseMove += OnWindowMouseMove;
            MouseLeftButtonUp += OnWindowMouseUp;
            MouseRightButtonUp += OnWindowRightClick;
            MouseEnter += (s, e) => { _petHovered = true; };
            MouseLeave += (s, e) => { _petHovered = false; };
            PreviewMouseWheel += OnWindowPreviewMouseWheel;
            Loaded += (s, e) => UpdateCachedScreenRect();
            LocationChanged += (s, e) => UpdateCachedScreenRect();
            SizeChanged += (s, e) => UpdateCachedScreenRect();

            SourceInitialized += (s, e) =>
            {
                EnsureRawInputInstalled();
            };
            if (!_selfTest)
            {
                SetupTrayIcon();
                ScheduleStartupHooks();
                RegisterSystemEvents();
                if (_isFirstRun)
                {
                    _settings.Save();
                    Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, (Action)ShowFirstRunHint);
                }
            }

            _currentTimerMs = _settings.BackgroundMode && !_selfTest ? 500 : 16;
            _timer = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(_currentTimerMs)
            };
            _timer.Tick += OnTick;
            _timer.Start();

            Closed += (s, e) => Cleanup();

            if (_selfTest)
            {
                if (!string.IsNullOrEmpty(previewCatId) && !string.IsNullOrEmpty(previewOutDir))
                    RunCatPreview(previewCatId, previewOutDir);
                else
                    RunSelfTest();
            }
        }

        internal void StartPetWindow()
        {
            if (_settings.BackgroundMode && !_selfTest)
            {
                // Keep a HWND for Raw Input without ever showing the pet surface.
                new System.Windows.Interop.WindowInteropHelper(this).EnsureHandle();
            }
            else Show();
        }

        private static TranslateTransform BuildLiveEye(
            Canvas parentLayer,
            double cx, double cy,
            double clipRx, double clipRy,
            double pupilDiam,
            Color irisInner, Color irisMid, Color irisOuter,
            Color pupilCenter, Color pupilEdge,
            double hlSize, byte hlAlpha,
            out ScaleTransform pupilScale)
        {
            var eyeClip = new EllipseGeometry(new Point(cx, cy), clipRx, clipRy);
            var eyeContainer = new Canvas
            {
                Width = 640,
                Height = 640,
                Clip = eyeClip
            };

            var irisBrush = new RadialGradientBrush
            {
                GradientOrigin = new Point(0.5, 0.72),
                Center = new Point(0.5, 0.58),
                RadiusX = 0.65,
                RadiusY = 0.65
            };
            irisBrush.GradientStops.Add(new GradientStop(irisInner, 0.0));
            irisBrush.GradientStops.Add(new GradientStop(irisMid, 0.62));
            irisBrush.GradientStops.Add(new GradientStop(irisOuter, 1.0));
            irisBrush.Freeze();

            var iris = new Ellipse
            {
                Width = clipRx * 2.12,
                Height = clipRy * 2.12,
                Fill = irisBrush
            };
            Canvas.SetLeft(iris, cx - iris.Width * 0.5);
            Canvas.SetTop(iris, cy - iris.Height * 0.5);
            eyeContainer.Children.Add(iris);

            pupilScale = new ScaleTransform(1.0, 1.0, cx, cy);
            var pupilOffset = new TranslateTransform(0, 0);
            var pupilTf = new TransformGroup();
            pupilTf.Children.Add(pupilScale);
            pupilTf.Children.Add(pupilOffset);
            var pupilGroup = new Canvas
            {
                Width = 640,
                Height = 640,
                RenderTransform = pupilTf
            };

            var pupilBrush = new RadialGradientBrush
            {
                GradientOrigin = new Point(0.42, 0.42),
                Center = new Point(0.5, 0.5),
                RadiusX = 0.55,
                RadiusY = 0.55
            };
            pupilBrush.GradientStops.Add(new GradientStop(pupilCenter, 0.0));
            pupilBrush.GradientStops.Add(new GradientStop(pupilEdge, 1.0));
            pupilBrush.Freeze();

            var pupil = new Ellipse
            {
                Width = pupilDiam,
                Height = pupilDiam * 0.97,
                Fill = pupilBrush
            };
            Canvas.SetLeft(pupil, cx - pupil.Width * 0.5);
            Canvas.SetTop(pupil, cy - pupil.Height * 0.5);
            pupilGroup.Children.Add(pupil);

            var hl1 = new Ellipse
            {
                Width = hlSize,
                Height = hlSize,
                Fill = new SolidColorBrush(Color.FromArgb(hlAlpha, 255, 255, 255))
            };
            Canvas.SetLeft(hl1, cx - pupilDiam * 0.30);
            Canvas.SetTop(hl1, cy - pupilDiam * 0.32);
            pupilGroup.Children.Add(hl1);

            var hl2 = new Ellipse
            {
                Width = hlSize * 0.42,
                Height = hlSize * 0.42,
                Fill = new SolidColorBrush(Color.FromArgb((byte)(hlAlpha * 0.72), 255, 255, 255))
            };
            Canvas.SetLeft(hl2, cx + pupilDiam * 0.18);
            Canvas.SetTop(hl2, cy + pupilDiam * 0.16);
            pupilGroup.Children.Add(hl2);

            eyeContainer.Children.Add(pupilGroup);
            parentLayer.Children.Add(eyeContainer);
            return pupilOffset;
        }

        private PawRig CreatePawRig(double shoulderX, double shoulderY, double restX, double restY, BitmapImage pawImg, bool isLeft)
        {
            var armsCfg = (_activeCat != null && _activeCat.Arms != null) ? _activeCat.Arms : new CatArmsConfig();
            return CreatePawRig(_armsLayer, armsCfg, shoulderX, shoulderY, restX, restY, pawImg, isLeft);
        }

        private static PawRig CreatePawRig(Canvas layer, CatArmsConfig armsCfg, double shoulderX, double shoulderY,
            double restX, double restY, BitmapImage pawImg, bool isLeft)
        {
            var armBrush = MakeArmBrush(armsCfg, isLeft);
            var strokeBrush = MakeArmStrokeBrush(armsCfg);

            var fillPath = new System.Windows.Shapes.Path
            {
                Fill = armBrush,
                IsHitTestVisible = false
            };
            var strokePath = new System.Windows.Shapes.Path
            {
                Stroke = strokeBrush,
                StrokeThickness = 2.0,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                IsHitTestVisible = false
            };

            var rot = new RotateTransform(0, 41, 27);
            var cap = new Image
            {
                Source = pawImg,
                Width = 82,
                Height = 54,
                RenderTransform = rot,
                IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(cap, BitmapScalingMode.HighQuality);

            layer.Children.Add(fillPath);
            layer.Children.Add(strokePath);
            layer.Children.Add(cap);

            return new PawRig
            {
                IsLeft = isLeft,
                BaseShoulderX = shoulderX,
                ShoulderX = shoulderX,
                ShoulderY = shoulderY,
                RestX = restX,
                RestY = restY,
                CurX = restX,
                CurY = restY,
                TargetX = restX,
                TargetY = restY,
                ArcLift = 0,
                ActiveTimer = 0,
                ArmFillPath = fillPath,
                ArmStrokePath = strokePath,
                PawCapImg = cap,
                PawCapRotate = rot
            };
        }

        private void UpdateArmGeometry(PawRig rig)
        {
            // TRUE high anatomical shoulder driven directly by active CatPack's Arms config!
            var arms = (_activeCat != null && _activeCat.Arms != null) ? _activeCat.Arms : new CatArmsConfig();
            double baseSx = 320.0 + (rig.BaseShoulderX - 320.0) * _breedScaleVal;
            double baseSy = 550.0 + (rig.ShoulderY - 550.0) * _breedScaleVal + _sleepBlend * 112.0;

            double rad = _bodyLeanAngle * (1.0 - _sleepBlend) * Math.PI / 180.0;
            double cosA = Math.Cos(rad);
            double sinA = Math.Sin(rad);
            double rdx = baseSx - 320.0;
            double rdy = baseSy - 545.0;
            double sx = 320.0 + rdx * cosA - rdy * sinA + (_bodyLeanShiftX + _dragHipTrailX * 0.45) * (1.0 - _sleepBlend);
            double sy = 545.0 + rdx * sinA + rdy * cosA + _dragLiftY;
            rig.ShoulderX = sx;
            DrawArmGeometry(rig, arms, sx, sy, _pawWidth, _pawHeight);
            double sCurve = _sleepBlend * _sleepBlend * (3.0 - 2.0 * _sleepBlend);
            if (sCurve > 0.001 || _dragLiftBlend > 0.01)
            {
                double baseAngle = PawAngle(LimitPawReach(rig.CurX, sx, arms) - sx, (rig.CurY - rig.ArcLift) - sy);
                double dangleTilt = (_dragSwingAngle * 0.85 + (rig.IsLeft ? 10.0 : -10.0)) * _dragLiftBlend;
                rig.PawCapRotate.Angle = baseAngle + (rig.IsLeft ? 13.0 : -13.0) * sCurve + dangleTilt;
            }
            double armTubeOpacity = 1.0 - Math.Max(0.0, Math.Min(1.0, (sCurve - 0.36) / 0.48));
            rig.ArmFillPath.Opacity = armTubeOpacity;
            rig.ArmStrokePath.Opacity = armTubeOpacity;
        }

        private static double LimitPawReach(double x, double shoulderX, CatArmsConfig arms)
        {
            double delta = x - shoulderX;
            return Math.Abs(delta) > arms.MaxSideReach ? shoulderX + Math.Sign(delta) * arms.MaxSideReach : x;
        }

        private static double PawAngle(double dx, double dy)
        {
            double angle = Math.Atan2(dx, Math.Max(60.0, dy)) * (-180.0 / Math.PI) * 0.28;
            return Math.Max(-16.0, Math.Min(16.0, angle));
        }

        private static void DrawArmGeometry(PawRig rig, CatArmsConfig arms, double sx, double sy, double pawWidth, double pawHeight)
        {
            double px = LimitPawReach(rig.CurX, sx, arms);
            double py = rig.CurY - rig.ArcLift;

            if (!double.IsNaN(rig.LastSx)
                && Math.Abs(sx - rig.LastSx) < 0.01
                && Math.Abs(sy - rig.LastSy) < 0.01
                && Math.Abs(px - rig.LastPx) < 0.01
                && Math.Abs(py - rig.LastPy) < 0.01
                && Math.Abs(pawWidth - rig.LastPawW) < 0.01
                && Math.Abs(pawHeight - rig.LastPawH) < 0.01)
            {
                return;
            }
            rig.LastSx = sx;
            rig.LastSy = sy;
            rig.LastPx = px;
            rig.LastPy = py;
            rig.LastPawW = pawWidth;
            rig.LastPawH = pawHeight;

            double dx = px - sx;
            double dy = py - sy;
            double len = Math.Max(24.0, Math.Sqrt(dx * dx + dy * dy));
            double ux = dx / len;
            double uy = dy / len;
            double nx = uy;
            double ny = -ux;

            double halfWUpper = arms.HalfWUpper;
            double halfWWrist = arms.HalfWWrist;
            double outSign = rig.IsLeft ? -1.0 : 1.0;

            Point sOut = new Point(sx + nx * outSign * halfWUpper, sy + ny * outSign * halfWUpper);
            Point sIn = new Point(sx - nx * outSign * (halfWUpper * 0.90), sy - ny * outSign * (halfWUpper * 0.90));

            double wristBack = 5.0;
            double wx = px - ux * wristBack;
            double wy = py - uy * wristBack;
            Point wOut = new Point(wx + nx * outSign * halfWWrist, wy + ny * outSign * halfWWrist);
            Point wIn = new Point(wx - nx * outSign * halfWWrist, wy - ny * outSign * halfWWrist);

            // Natural gently curved feline foreleg emerging directly from behind the chest ruff!
            double sideStretch = Math.Min(1.0, Math.Abs(dx) / 140.0);
            double outerBulge = arms.OuterBulge + sideStretch * arms.OuterBulgeStretch;
            double innerPinch = arms.InnerPinch + sideStretch * arms.InnerPinchStretch;

            Point cOut1 = new Point(
                sOut.X + (wOut.X - sOut.X) * 0.34 + nx * outSign * outerBulge,
                sOut.Y + (wOut.Y - sOut.Y) * 0.34 + ny * outSign * outerBulge);
            Point cOut2 = new Point(
                sOut.X + (wOut.X - sOut.X) * 0.72 + nx * outSign * (outerBulge * 0.22),
                sOut.Y + (wOut.Y - sOut.Y) * 0.72 + ny * outSign * (outerBulge * 0.22));

            Point cIn1 = new Point(
                sIn.X + (wIn.X - sIn.X) * 0.34 - nx * outSign * innerPinch,
                sIn.Y + (wIn.Y - sIn.Y) * 0.34 - ny * outSign * innerPinch);
            Point cIn2 = new Point(
                sIn.X + (wIn.X - sIn.X) * 0.72 + nx * outSign * arms.InnerCurveEnd,
                sIn.Y + (wIn.Y - sIn.Y) * 0.72 + ny * outSign * arms.InnerCurveEnd);

            rig.EnsureArmGeometries();
            rig.FillFig.StartPoint = sOut;
            rig.FillOuterSeg.Point1 = cOut1;
            rig.FillOuterSeg.Point2 = cOut2;
            rig.FillOuterSeg.Point3 = wOut;
            rig.FillWristSeg.Point = wIn;
            rig.FillInnerSeg.Point1 = cIn2;
            rig.FillInnerSeg.Point2 = cIn1;
            rig.FillInnerSeg.Point3 = sIn;

            rig.StrokeOutFig.StartPoint = sOut;
            rig.StrokeOutSeg.Point1 = cOut1;
            rig.StrokeOutSeg.Point2 = cOut2;
            rig.StrokeOutSeg.Point3 = wOut;
            rig.StrokeInFig.StartPoint = sIn;
            rig.StrokeInSeg.Point1 = cIn1;
            rig.StrokeInSeg.Point2 = cIn2;
            rig.StrokeInSeg.Point3 = wIn;

            rig.PawCapRotate.Angle = PawAngle(dx, dy);
            rig.PawCapRotate.CenterX = pawWidth * 0.5;
            rig.PawCapRotate.CenterY = pawHeight * 0.5;
            Canvas.SetLeft(rig.PawCapImg, px - pawWidth * 0.5);
            Canvas.SetTop(rig.PawCapImg, py - pawHeight * 0.48);
            rig.UpdateAccessoryMotion();
        }

        internal void ApplyKeyboardLayout(string layout, bool saveSetting)
        {
            if (layout != "60" && layout != "68" && layout != "87" && layout != "108") layout = "68";
            _settings.KeyboardLayout = layout;
            BuildInteractiveKeyboard(layout);
            if (_activeKeyboard != null) ApplyKeyboardPack(_activeKeyboard, saveSetting: false);
            if (saveSetting) _settings.Save();
            RefreshPaletteIfVisible();
        }

        private void BuildInteractiveKeyboard(string layout)
        {
            _keyboardLayer.Children.Clear();
            _vkToKey.Clear();
            _vkPopupOverrides.Clear();
            _allKeys.Clear();
            _fallbackKey = null;

            bool is6Row = (layout == "87" || layout == "108");
            double topY = is6Row ? 517.0 : 525.0;
            double botY = is6Row ? 632.0 : 625.0;
            double topL, topR, botL, botR;
            double gapX, fontScale;
            KeyDef[][] rows;

            if (layout == "60")
            {
                topL = 176.0; topR = 516.0; botL = 152.0; botR = 540.0;
                gapX = 2.2; fontScale = 1.0;
                rows = BuildRows60();
            }
            else if (layout == "87")
            {
                topL = 174.0; topR = 576.0; botL = 156.0; botR = 596.0;
                gapX = 1.8; fontScale = 0.86;
                rows = BuildRows87();
            }
            else if (layout == "108")
            {
                topL = 174.0; topR = 612.0; botL = 158.0; botR = 628.0;
                gapX = 1.45; fontScale = 0.76;
                rows = BuildRows108();
            }
            else // "68" (65% 68-key mechanical layout!)
            {
                topL = 175.0; topR = 544.0; botL = 153.0; botR = 566.0;
                gapX = 2.0; fontScale = 0.94;
                rows = BuildRows68();
            }

            var kbShadow = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(topL - 2, topY + 5), new Point(topR + 2, topY + 5),
                    new Point(botR + 4, botY + 3), new Point(botL - 4, botY + 3)
                },
                Fill = new SolidColorBrush(Color.FromArgb(46, 20, 18, 16))
            };
            _keyboardLayer.Children.Add(kbShadow);

            _kbBasePoly = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(topL, topY), new Point(topR, topY),
                    new Point(botR, botY), new Point(botL, botY)
                },
                Fill = FreezeBrush(new SolidColorBrush(Color.FromRgb(40, 42, 46))),
                Stroke = FreezeBrush(new SolidColorBrush(Color.FromRgb(26, 28, 31))),
                StrokeThickness = 2
            };
            _keyboardLayer.Children.Add(_kbBasePoly);

            _kbWellPoly = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(topL + 6, topY + 4), new Point(topR - 6, topY + 4),
                    new Point(botR - 8, botY - 8), new Point(botL + 8, botY - 8)
                },
                Fill = FreezeBrush(new SolidColorBrush(Color.FromRgb(56, 58, 64)))
            };
            _keyboardLayer.Children.Add(_kbWellPoly);

            int rowCount = rows.Length;
            double innerTopY = topY + 6.0;
            double innerBotY = botY - 10.0;
            double rowStep = (innerBotY - innerTopY) / rowCount;
            double baseKeyH = Math.Max(11.5, rowStep - 2.4);
            double rowGap = rowStep - baseKeyH;

            for (int r = 0; r < rowCount; r++)
            {
                double t = (rowCount > 1) ? (r / (double)(rowCount - 1)) : 0.0;
                double rowLeft = (topL + 9.0) + t * ((botL + 11.0) - (topL + 9.0));
                double rowRight = (topR - 9.0) + t * ((botR - 11.0) - (topR - 9.0));
                double rowY = innerTopY + r * rowStep;

                var rowKeys = rows[r];
                double totalWeight = 0;
                int visibleUnits = 0;
                for (int i = 0; i < rowKeys.Length; i++)
                {
                    totalWeight += rowKeys[i].Weight;
                    visibleUnits++;
                }
                double availW = (rowRight - rowLeft) - gapX * Math.Max(0, visibleUnits - 1);

                double curX = rowLeft;
                for (int i = 0; i < rowKeys.Length; i++)
                {
                    var k = rowKeys[i];
                    double kw = availW * (k.Weight / totalWeight);
                    if (k.IsGap)
                    {
                        curX += kw + gapX;
                        continue;
                    }

                    double keyH = baseKeyH * k.RowSpan + (k.RowSpan > 1 ? rowGap * (k.RowSpan - 1) : 0.0);
                    double baseFs = (k.CapLabel.Length > 3) ? 6.4 : ((k.CapLabel.Length > 2) ? 7.2 : 8.6);
                    var tb = new TextBlock
                    {
                        Text = k.CapLabel,
                        FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI"),
                        FontSize = Math.Max(5.8, baseFs * fontScale),
                        FontWeight = FontWeights.SemiBold,
                        Foreground = k.IsAccent ? _keyAccentTextBrush : _keyTextBrush,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    var border = new Border
                    {
                        Width = Math.Max(6.0, kw),
                        Height = keyH,
                        Background = k.IsAccent ? _keyAccentBg : _keyNormalBg,
                        BorderBrush = k.IsAccent ? _keyAccentBorder : _keyNormalBorder,
                        BorderThickness = new Thickness(0.85, 0.85, 0.85, 2.0),
                        CornerRadius = new CornerRadius(2.4),
                        Child = tb
                    };
                    Canvas.SetLeft(border, curX);
                    Canvas.SetTop(border, rowY);
                    _keyboardLayer.Children.Add(border);

                    k.Visual = border;
                    k.LabelText = tb;
                    k.CenterX = curX + kw * 0.5;
                    k.CenterY = rowY + keyH * 0.5;
                    k.BaseTop = rowY;
                    _allKeys.Add(k);
                    if (k.VkCodes != null)
                    {
                        foreach (int vk in k.VkCodes)
                        {
                            _vkToKey[vk] = k;
                        }
                    }
                    if (k.PopupLabel == "空格") _fallbackKey = k;
                    curX += kw + gapX;
                }
            }

            // Smart fallback mappings: ONLY map keys not already physically present on this layout!
            int[] numVks = { 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x30, 0xBD, 0xBB };
            for (int i = 0; i < 24; i++)
            {
                int fvk = 0x70 + i;
                if (!_vkToKey.ContainsKey(fvk))
                {
                    KeyDef target;
                    if (_vkToKey.TryGetValue(numVks[i % 12], out target))
                    {
                        _vkToKey[fvk] = target;
                        _vkPopupOverrides[fvk] = "F" + (i + 1);
                    }
                }
            }

            for (int d = 0; d <= 9; d++)
            {
                int nvk = 0x60 + d;
                if (!_vkToKey.ContainsKey(nvk))
                {
                    KeyDef numKey;
                    if (_vkToKey.TryGetValue(0x30 + d, out numKey))
                    {
                        _vkToKey[nvk] = numKey;
                        _vkPopupOverrides[nvk] = d.ToString();
                    }
                }
            }

            MapExtraKeyIfMissing(0x6A, 0x38, "*");       // Numpad *
            MapExtraKeyIfMissing(0x6B, 0xBB, "+");       // Numpad +
            MapExtraKeyIfMissing(0x6C, 0x0D, "回车");     // Numpad Separator
            MapExtraKeyIfMissing(0x6D, 0xBD, "-");       // Numpad -
            MapExtraKeyIfMissing(0x6E, 0xBE, ".");       // Numpad .
            MapExtraKeyIfMissing(0x6F, 0xBF, "/");       // Numpad /
            MapExtraKeyIfMissing(0x0C, 0x65, "5");       // VK_CLEAR (Numpad 5 when NumLock off)
            MapExtraKeyIfMissing(0x90, 0x09, "Num");     // NumLock
            MapExtraKeyIfMissing(0x2D, 0x08, "Ins");     // Insert
            MapExtraKeyIfMissing(0x2E, 0x08, "Del");     // Delete
            MapExtraKeyIfMissing(0x24, 0x25, "Home");    // Home
            MapExtraKeyIfMissing(0x23, 0x27, "End");     // End
            MapExtraKeyIfMissing(0x21, 0x26, "PgUp");    // PageUp
            MapExtraKeyIfMissing(0x22, 0x28, "PgDn");    // PageDown
            MapExtraKeyIfMissing(0x2C, 0x1B, "PrtSc");   // PrintScreen
            MapExtraKeyIfMissing(0x91, 0x1B, "ScrLk");   // ScrollLock
            MapExtraKeyIfMissing(0x13, 0x1B, "Pause");   // Pause/Break
            MapExtraKeyIfMissing(0x5D, 0xA4, "Menu");    // Apps/Context Menu
            MapExtraKeyIfMissing(0xC0, 0x31, "`");       // Backtick / Tilde
            MapExtraKeyIfMissing(0xE2, 0xDC, "\\");      // OEM_102
            MapExtraKeyIfMissing(0xAD, 0x1B, "静音");     // Volume Mute
            MapExtraKeyIfMissing(0xAE, 0xBD, "Vol-");    // Volume Down
            MapExtraKeyIfMissing(0xAF, 0xBB, "Vol+");    // Volume Up
            MapExtraKeyIfMissing(0xB0, 0x27, "下一首");   // Media Next
            MapExtraKeyIfMissing(0xB1, 0x25, "上一首");   // Media Prev
            MapExtraKeyIfMissing(0xB2, 0x1B, "停止");     // Media Stop
            MapExtraKeyIfMissing(0xB3, 0x20, "播放");     // Media Play/Pause
        }

        private static KeyDef[][] BuildRows60()
        {
            return new KeyDef[][]
            {
                new[]
                {
                    MakeKey(new[] { 0xA3 }, "Ctrl", "Ctrl", 1.25),
                    MakeKey(new[] { 0xA5 }, "Alt", "Alt", 1.1),
                    MakeKey(new[] { 0x25 }, "←", "←", 0.9),
                    MakeKey(new[] { 0x28 }, "↓", "↓", 0.9),
                    MakeKey(new[] { 0x26 }, "↑", "↑", 0.9),
                    MakeKey(new[] { 0x27 }, "→", "→", 0.9),
                    MakeKey(new[] { 0x20 }, "", "空格", 5.2),
                    MakeKey(new[] { 0x5B, 0x5C }, "Win", "Win", 1.15),
                    MakeKey(new[] { 0xA4, 0x12 }, "Alt", "Alt", 1.15),
                    MakeKey(new[] { 0xA2, 0x11 }, "Ctrl", "Ctrl", 1.35),
                },
                new[]
                {
                    MakeKey(new[] { 0xA1 }, "Shift", "Shift", 2.2),
                    MakeKey(new[] { 0xBF }, "/", "/", 1.0),
                    MakeKey(new[] { 0xBE }, ".", ".", 1.0),
                    MakeKey(new[] { 0xBC }, ",", ",", 1.0),
                    MakeKey(new[] { 0x4D }, "M", "M", 1.0),
                    MakeKey(new[] { 0x4E }, "N", "N", 1.0),
                    MakeKey(new[] { 0x42 }, "B", "B", 1.0),
                    MakeKey(new[] { 0x56 }, "V", "V", 1.0),
                    MakeKey(new[] { 0x43 }, "C", "C", 1.0),
                    MakeKey(new[] { 0x58 }, "X", "X", 1.0),
                    MakeKey(new[] { 0x5A }, "Z", "Z", 1.0),
                    MakeKey(new[] { 0xA0, 0x10 }, "Shift", "Shift", 2.1),
                },
                new[]
                {
                    MakeKey(new[] { 0x0D }, "↵", "回车", 2.15, isAccent: true),
                    MakeKey(new[] { 0xDE }, "'", "'", 1.0),
                    MakeKey(new[] { 0xBA }, ";", ";", 1.0),
                    MakeKey(new[] { 0x4C }, "L", "L", 1.0),
                    MakeKey(new[] { 0x4B }, "K", "K", 1.0),
                    MakeKey(new[] { 0x4A }, "J", "J", 1.0),
                    MakeKey(new[] { 0x48 }, "H", "H", 1.0),
                    MakeKey(new[] { 0x47 }, "G", "G", 1.0),
                    MakeKey(new[] { 0x46 }, "F", "F", 1.0),
                    MakeKey(new[] { 0x44 }, "D", "D", 1.0),
                    MakeKey(new[] { 0x53 }, "S", "S", 1.0),
                    MakeKey(new[] { 0x41 }, "A", "A", 1.0),
                    MakeKey(new[] { 0x14 }, "Caps", "Caps", 1.65),
                },
                new[]
                {
                    MakeKey(new[] { 0xDC }, "\\", "\\", 1.45),
                    MakeKey(new[] { 0xDD }, "]", "]", 1.0),
                    MakeKey(new[] { 0xDB }, "[", "[", 1.0),
                    MakeKey(new[] { 0x50 }, "P", "P", 1.0),
                    MakeKey(new[] { 0x4F }, "O", "O", 1.0),
                    MakeKey(new[] { 0x49 }, "I", "I", 1.0),
                    MakeKey(new[] { 0x55 }, "U", "U", 1.0),
                    MakeKey(new[] { 0x59 }, "Y", "Y", 1.0),
                    MakeKey(new[] { 0x54 }, "T", "T", 1.0),
                    MakeKey(new[] { 0x52 }, "R", "R", 1.0),
                    MakeKey(new[] { 0x45 }, "E", "E", 1.0),
                    MakeKey(new[] { 0x57 }, "W", "W", 1.0),
                    MakeKey(new[] { 0x51 }, "Q", "Q", 1.0),
                    MakeKey(new[] { 0x09 }, "Tab", "Tab", 1.45),
                },
                new[]
                {
                    MakeKey(new[] { 0x08 }, "⌫", "退格", 1.85),
                    MakeKey(new[] { 0xBB }, "=", "=", 1.0),
                    MakeKey(new[] { 0xBD }, "-", "-", 1.0),
                    MakeKey(new[] { 0x30 }, "0", "0", 1.0),
                    MakeKey(new[] { 0x39 }, "9", "9", 1.0),
                    MakeKey(new[] { 0x38 }, "8", "8", 1.0),
                    MakeKey(new[] { 0x37 }, "7", "7", 1.0),
                    MakeKey(new[] { 0x36 }, "6", "6", 1.0),
                    MakeKey(new[] { 0x35 }, "5", "5", 1.0),
                    MakeKey(new[] { 0x34 }, "4", "4", 1.0),
                    MakeKey(new[] { 0x33 }, "3", "3", 1.0),
                    MakeKey(new[] { 0x32 }, "2", "2", 1.0),
                    MakeKey(new[] { 0x31, 0xC0 }, "1", "1", 1.0),
                    MakeKey(new[] { 0x1B }, "Esc", "Esc", 1.35, isAccent: true),
                },
            };
        }

        private static KeyDef[][] BuildRows68()
        {
            // Authentic 65% / 68-key layout (16.0u wide, exact 68 keys, facing the cat!)
            return new KeyDef[][]
            {
                // Row 0 (10 keys)
                new[]
                {
                    MakeKey(new[] { 0x27 }, "→", "→", 1.0),
                    MakeKey(new[] { 0x28 }, "↓", "↓", 1.0),
                    MakeKey(new[] { 0x25 }, "←", "←", 1.0),
                    MakeKey(new[] { 0xA3 }, "Ctrl", "Ctrl", 1.0),
                    MakeKey(new[] { 0x5D }, "Fn", "Fn", 1.0),
                    MakeKey(new[] { 0xA5 }, "Alt", "Alt", 1.0),
                    MakeKey(new[] { 0x20 }, "", "空格", 6.25),
                    MakeKey(new[] { 0xA4, 0x12 }, "Alt", "Alt", 1.25),
                    MakeKey(new[] { 0x5B, 0x5C }, "Win", "Win", 1.25),
                    MakeKey(new[] { 0xA2, 0x11 }, "Ctrl", "Ctrl", 1.25),
                },
                // Row 1 (14 keys: PgDn + Up arrow + 1.75u RShift)
                new[]
                {
                    MakeKey(new[] { 0x22 }, "PgDn", "PgDn", 1.0),
                    MakeKey(new[] { 0x26 }, "↑", "↑", 1.0),
                    MakeKey(new[] { 0xA1 }, "Shift", "Shift", 1.75),
                    MakeKey(new[] { 0xBF }, "/", "/", 1.0),
                    MakeKey(new[] { 0xBE }, ".", ".", 1.0),
                    MakeKey(new[] { 0xBC }, ",", ",", 1.0),
                    MakeKey(new[] { 0x4D }, "M", "M", 1.0),
                    MakeKey(new[] { 0x4E }, "N", "N", 1.0),
                    MakeKey(new[] { 0x42 }, "B", "B", 1.0),
                    MakeKey(new[] { 0x56 }, "V", "V", 1.0),
                    MakeKey(new[] { 0x43 }, "C", "C", 1.0),
                    MakeKey(new[] { 0x58 }, "X", "X", 1.0),
                    MakeKey(new[] { 0x5A }, "Z", "Z", 1.0),
                    MakeKey(new[] { 0xA0, 0x10 }, "Shift", "Shift", 2.25),
                },
                // Row 2 (14 keys: PgUp + Enter)
                new[]
                {
                    MakeKey(new[] { 0x21 }, "PgUp", "PgUp", 1.0),
                    MakeKey(new[] { 0x0D }, "↵", "回车", 2.25, isAccent: true),
                    MakeKey(new[] { 0xDE }, "'", "'", 1.0),
                    MakeKey(new[] { 0xBA }, ";", ";", 1.0),
                    MakeKey(new[] { 0x4C }, "L", "L", 1.0),
                    MakeKey(new[] { 0x4B }, "K", "K", 1.0),
                    MakeKey(new[] { 0x4A }, "J", "J", 1.0),
                    MakeKey(new[] { 0x48 }, "H", "H", 1.0),
                    MakeKey(new[] { 0x47 }, "G", "G", 1.0),
                    MakeKey(new[] { 0x46 }, "F", "F", 1.0),
                    MakeKey(new[] { 0x44 }, "D", "D", 1.0),
                    MakeKey(new[] { 0x53 }, "S", "S", 1.0),
                    MakeKey(new[] { 0x41 }, "A", "A", 1.0),
                    MakeKey(new[] { 0x14 }, "Caps", "Caps", 1.75),
                },
                // Row 3 (15 keys: Del + \)
                new[]
                {
                    MakeKey(new[] { 0x2E }, "Del", "Del", 1.0),
                    MakeKey(new[] { 0xDC }, "\\", "\\", 1.5),
                    MakeKey(new[] { 0xDD }, "]", "]", 1.0),
                    MakeKey(new[] { 0xDB }, "[", "[", 1.0),
                    MakeKey(new[] { 0x50 }, "P", "P", 1.0),
                    MakeKey(new[] { 0x4F }, "O", "O", 1.0),
                    MakeKey(new[] { 0x49 }, "I", "I", 1.0),
                    MakeKey(new[] { 0x55 }, "U", "U", 1.0),
                    MakeKey(new[] { 0x59 }, "Y", "Y", 1.0),
                    MakeKey(new[] { 0x54 }, "T", "T", 1.0),
                    MakeKey(new[] { 0x52 }, "R", "R", 1.0),
                    MakeKey(new[] { 0x45 }, "E", "E", 1.0),
                    MakeKey(new[] { 0x57 }, "W", "W", 1.0),
                    MakeKey(new[] { 0x51 }, "Q", "Q", 1.0),
                    MakeKey(new[] { 0x09 }, "Tab", "Tab", 1.5),
                },
                // Row 4 (15 keys: Home + Backspace + 1..0 + Esc)
                new[]
                {
                    MakeKey(new[] { 0x24 }, "Home", "Home", 1.0),
                    MakeKey(new[] { 0x08 }, "⌫", "退格", 2.0),
                    MakeKey(new[] { 0xBB }, "=", "=", 1.0),
                    MakeKey(new[] { 0xBD }, "-", "-", 1.0),
                    MakeKey(new[] { 0x30 }, "0", "0", 1.0),
                    MakeKey(new[] { 0x39 }, "9", "9", 1.0),
                    MakeKey(new[] { 0x38 }, "8", "8", 1.0),
                    MakeKey(new[] { 0x37 }, "7", "7", 1.0),
                    MakeKey(new[] { 0x36 }, "6", "6", 1.0),
                    MakeKey(new[] { 0x35 }, "5", "5", 1.0),
                    MakeKey(new[] { 0x34 }, "4", "4", 1.0),
                    MakeKey(new[] { 0x33 }, "3", "3", 1.0),
                    MakeKey(new[] { 0x32 }, "2", "2", 1.0),
                    MakeKey(new[] { 0x31, 0xC0 }, "1", "1", 1.0),
                    MakeKey(new[] { 0x1B }, "Esc", "Esc", 1.0, isAccent: true),
                },
            };
        }

        private static KeyDef[][] BuildRows87()
        {
            // Authentic 80% / 87-key TKL layout (18.25u wide, exact 87 keys with real F-row & nav cluster gaps!)
            return new KeyDef[][]
            {
                // Row 0 (11 keys)
                new[]
                {
                    MakeKey(new[] { 0x27 }, "→", "→", 1.0),
                    MakeKey(new[] { 0x28 }, "↓", "↓", 1.0),
                    MakeKey(new[] { 0x25 }, "←", "←", 1.0),
                    MakeGap(0.35),
                    MakeKey(new[] { 0xA3 }, "Ctrl", "Ctrl", 1.25),
                    MakeKey(new[] { 0x5D }, "Menu", "Menu", 1.25),
                    MakeKey(new[] { 0x5C }, "Win", "Win", 1.25),
                    MakeKey(new[] { 0xA5 }, "Alt", "Alt", 1.25),
                    MakeKey(new[] { 0x20 }, "", "空格", 6.25),
                    MakeKey(new[] { 0xA4, 0x12 }, "Alt", "Alt", 1.25),
                    MakeKey(new[] { 0x5B }, "Win", "Win", 1.25),
                    MakeKey(new[] { 0xA2, 0x11 }, "Ctrl", "Ctrl", 1.25),
                },
                // Row 1 (13 keys)
                new[]
                {
                    MakeGap(1.0),
                    MakeKey(new[] { 0x26 }, "↑", "↑", 1.0),
                    MakeGap(1.0),
                    MakeGap(0.35),
                    MakeKey(new[] { 0xA1 }, "Shift", "Shift", 2.75),
                    MakeKey(new[] { 0xBF }, "/", "/", 1.0),
                    MakeKey(new[] { 0xBE }, ".", ".", 1.0),
                    MakeKey(new[] { 0xBC }, ",", ",", 1.0),
                    MakeKey(new[] { 0x4D }, "M", "M", 1.0),
                    MakeKey(new[] { 0x4E }, "N", "N", 1.0),
                    MakeKey(new[] { 0x42 }, "B", "B", 1.0),
                    MakeKey(new[] { 0x56 }, "V", "V", 1.0),
                    MakeKey(new[] { 0x43 }, "C", "C", 1.0),
                    MakeKey(new[] { 0x58 }, "X", "X", 1.0),
                    MakeKey(new[] { 0x5A }, "Z", "Z", 1.0),
                    MakeKey(new[] { 0xA0, 0x10 }, "Shift", "Shift", 2.25),
                },
                // Row 2 (13 keys)
                new[]
                {
                    MakeGap(3.35),
                    MakeKey(new[] { 0x0D }, "↵", "回车", 2.25, isAccent: true),
                    MakeKey(new[] { 0xDE }, "'", "'", 1.0),
                    MakeKey(new[] { 0xBA }, ";", ";", 1.0),
                    MakeKey(new[] { 0x4C }, "L", "L", 1.0),
                    MakeKey(new[] { 0x4B }, "K", "K", 1.0),
                    MakeKey(new[] { 0x4A }, "J", "J", 1.0),
                    MakeKey(new[] { 0x48 }, "H", "H", 1.0),
                    MakeKey(new[] { 0x47 }, "G", "G", 1.0),
                    MakeKey(new[] { 0x46 }, "F", "F", 1.0),
                    MakeKey(new[] { 0x44 }, "D", "D", 1.0),
                    MakeKey(new[] { 0x53 }, "S", "S", 1.0),
                    MakeKey(new[] { 0x41 }, "A", "A", 1.0),
                    MakeKey(new[] { 0x14 }, "Caps", "Caps", 1.75),
                },
                // Row 3 (17 keys)
                new[]
                {
                    MakeKey(new[] { 0x22 }, "PgDn", "PgDn", 1.0),
                    MakeKey(new[] { 0x23 }, "End", "End", 1.0),
                    MakeKey(new[] { 0x2E }, "Del", "Del", 1.0),
                    MakeGap(0.35),
                    MakeKey(new[] { 0xDC }, "\\", "\\", 1.5),
                    MakeKey(new[] { 0xDD }, "]", "]", 1.0),
                    MakeKey(new[] { 0xDB }, "[", "[", 1.0),
                    MakeKey(new[] { 0x50 }, "P", "P", 1.0),
                    MakeKey(new[] { 0x4F }, "O", "O", 1.0),
                    MakeKey(new[] { 0x49 }, "I", "I", 1.0),
                    MakeKey(new[] { 0x55 }, "U", "U", 1.0),
                    MakeKey(new[] { 0x59 }, "Y", "Y", 1.0),
                    MakeKey(new[] { 0x54 }, "T", "T", 1.0),
                    MakeKey(new[] { 0x52 }, "R", "R", 1.0),
                    MakeKey(new[] { 0x45 }, "E", "E", 1.0),
                    MakeKey(new[] { 0x57 }, "W", "W", 1.0),
                    MakeKey(new[] { 0x51 }, "Q", "Q", 1.0),
                    MakeKey(new[] { 0x09 }, "Tab", "Tab", 1.5),
                },
                // Row 4 (17 keys)
                new[]
                {
                    MakeKey(new[] { 0x21 }, "PgUp", "PgUp", 1.0),
                    MakeKey(new[] { 0x24 }, "Home", "Home", 1.0),
                    MakeKey(new[] { 0x2D }, "Ins", "Ins", 1.0),
                    MakeGap(0.35),
                    MakeKey(new[] { 0x08 }, "⌫", "退格", 2.0),
                    MakeKey(new[] { 0xBB }, "=", "=", 1.0),
                    MakeKey(new[] { 0xBD }, "-", "-", 1.0),
                    MakeKey(new[] { 0x30 }, "0", "0", 1.0),
                    MakeKey(new[] { 0x39 }, "9", "9", 1.0),
                    MakeKey(new[] { 0x38 }, "8", "8", 1.0),
                    MakeKey(new[] { 0x37 }, "7", "7", 1.0),
                    MakeKey(new[] { 0x36 }, "6", "6", 1.0),
                    MakeKey(new[] { 0x35 }, "5", "5", 1.0),
                    MakeKey(new[] { 0x34 }, "4", "4", 1.0),
                    MakeKey(new[] { 0x33 }, "3", "3", 1.0),
                    MakeKey(new[] { 0x32 }, "2", "2", 1.0),
                    MakeKey(new[] { 0x31 }, "1", "1", 1.0),
                    MakeKey(new[] { 0xC0 }, "`", "`", 1.0),
                },
                // Row 5: F-Row (16 keys)
                new[]
                {
                    MakeKey(new[] { 0x13 }, "Pau", "Pause", 1.0),
                    MakeKey(new[] { 0x91 }, "Scr", "ScrLk", 1.0),
                    MakeKey(new[] { 0x2C }, "Prt", "PrtSc", 1.0),
                    MakeGap(0.35),
                    MakeKey(new[] { 0x7B }, "F12", "F12", 1.0),
                    MakeKey(new[] { 0x7A }, "F11", "F11", 1.0),
                    MakeKey(new[] { 0x79 }, "F10", "F10", 1.0),
                    MakeKey(new[] { 0x78 }, "F9", "F9", 1.0),
                    MakeGap(0.5),
                    MakeKey(new[] { 0x77 }, "F8", "F8", 1.0),
                    MakeKey(new[] { 0x76 }, "F7", "F7", 1.0),
                    MakeKey(new[] { 0x75 }, "F6", "F6", 1.0),
                    MakeKey(new[] { 0x74 }, "F5", "F5", 1.0),
                    MakeGap(0.5),
                    MakeKey(new[] { 0x73 }, "F4", "F4", 1.0),
                    MakeKey(new[] { 0x72 }, "F3", "F3", 1.0),
                    MakeKey(new[] { 0x71 }, "F2", "F2", 1.0),
                    MakeKey(new[] { 0x70 }, "F1", "F1", 1.0),
                    MakeGap(1.0),
                    MakeKey(new[] { 0x1B }, "Esc", "Esc", 1.0, isAccent: true),
                },
            };
        }

        private static KeyDef[][] BuildRows108()
        {
            // Authentic 100% / 108-key Full-Size layout (exact 108 keys: 87 TKL + 17 Numpad with 2u tall Enter/+ + 4 Media keys!)
            var base87 = BuildRows87();
            var numRows = new KeyDef[][]
            {
                // Row 0: 2u tall NumEnter + . + 2u 0
                new[]
                {
                    MakeKey(new[] { 0x6C }, "↵", "回车", 1.0, isAccent: true, rowSpan: 2),
                    MakeKey(new[] { 0x6E }, ".", ".", 1.0),
                    MakeKey(new[] { 0x60 }, "0", "0", 2.0),
                    MakeGap(0.35),
                },
                // Row 1: (gap under 2u tall NumEnter) + 3, 2, 1
                new[]
                {
                    MakeGap(1.0),
                    MakeKey(new[] { 0x63 }, "3", "3", 1.0),
                    MakeKey(new[] { 0x62 }, "2", "2", 1.0),
                    MakeKey(new[] { 0x61 }, "1", "1", 1.0),
                    MakeGap(0.35),
                },
                // Row 2: 2u tall Num+ + 6, 5, 4
                new[]
                {
                    MakeKey(new[] { 0x6B }, "+", "+", 1.0, rowSpan: 2),
                    MakeKey(new[] { 0x66 }, "6", "6", 1.0),
                    MakeKey(new[] { 0x65, 0x0C }, "5", "5", 1.0),
                    MakeKey(new[] { 0x64 }, "4", "4", 1.0),
                    MakeGap(0.35),
                },
                // Row 3: (gap under 2u tall Num+) + 9, 8, 7
                new[]
                {
                    MakeGap(1.0),
                    MakeKey(new[] { 0x69 }, "9", "9", 1.0),
                    MakeKey(new[] { 0x68 }, "8", "8", 1.0),
                    MakeKey(new[] { 0x67 }, "7", "7", 1.0),
                    MakeGap(0.35),
                },
                // Row 4: -, *, /, NumLock
                new[]
                {
                    MakeKey(new[] { 0x6D }, "-", "-", 1.0),
                    MakeKey(new[] { 0x6A }, "*", "*", 1.0),
                    MakeKey(new[] { 0x6F }, "/", "/", 1.0),
                    MakeKey(new[] { 0x90 }, "Num", "Num", 1.0),
                    MakeGap(0.35),
                },
                // Row 5: 4 Media shortcuts above numpad (Play, Vol+, Vol-, Mute)
                new[]
                {
                    MakeKey(new[] { 0xB3 }, "▶", "播放", 1.0),
                    MakeKey(new[] { 0xAF }, "V+", "Vol+", 1.0),
                    MakeKey(new[] { 0xAE }, "V-", "Vol-", 1.0),
                    MakeKey(new[] { 0xAD }, "🔇", "静音", 1.0),
                    MakeGap(0.35),
                },
            };

            var combined = new KeyDef[6][];
            for (int r = 0; r < 6; r++)
            {
                var list = new List<KeyDef>(numRows[r].Length + base87[r].Length);
                list.AddRange(numRows[r]);
                list.AddRange(base87[r]);
                combined[r] = list.ToArray();
            }
            return combined;
        }

        private void MapExtraKeyIfMissing(int vkCode, int visualHostVk, string popupLabel)
        {
            if (_vkToKey.ContainsKey(vkCode)) return;
            KeyDef host;
            if (_vkToKey.TryGetValue(visualHostVk, out host))
            {
                _vkToKey[vkCode] = host;
            }
            _vkPopupOverrides[vkCode] = popupLabel;
        }

        private static KeyDef MakeGap(double weight)
        {
            return new KeyDef { IsGap = true, Weight = weight, CapLabel = "", PopupLabel = "" };
        }

        private static KeyDef MakeKey(int[] vks, string cap, string popup, double weight, bool isAccent = false, int rowSpan = 1)
        {
            return new KeyDef
            {
                VkCodes = vks,
                CapLabel = cap,
                PopupLabel = popup,
                Weight = weight,
                IsAccent = isAccent,
                RowSpan = rowSpan
            };
        }

        private void PositionMouseVisual(double cx, double cy, bool force = false)
        {
            if (!force && !double.IsNaN(_lastMouseVisX)
                && Math.Abs(cx - _lastMouseVisX) < 0.01
                && Math.Abs(cy - _lastMouseVisY) < 0.01)
            {
                return;
            }
            _lastMouseVisX = cx;
            _lastMouseVisY = cy;
            double left = cx - _mouseSpriteW * 0.5;
            double top = cy - _mouseSpriteH * 0.5;
            Canvas.SetLeft(_mouseShadow, left - 1);
            Canvas.SetTop(_mouseShadow, top + _mouseSpriteH * 0.675);
            Canvas.SetLeft(_mouseImg, left);
            Canvas.SetTop(_mouseImg, top);
            Canvas.SetLeft(_mouseLeftGlow, left);
            Canvas.SetTop(_mouseLeftGlow, top);
            Canvas.SetLeft(_mouseRightGlow, left);
            Canvas.SetTop(_mouseRightGlow, top);
        }

        private BitmapImage LoadBitmap(string name)
        {
            string path = System.IO.Path.Combine(_assetsDir, name);
            if (!File.Exists(path)) return null;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }

        private SoundPlayer LoadSound(string name)
        {
            try
            {
                string path = System.IO.Path.Combine(_assetsDir, name);
                if (!File.Exists(path)) return null;
                var sp = new SoundPlayer(path);
                sp.LoadAsync();
                return sp;
            }
            catch { return null; }
        }

        private void LoadAssets()
        {
            _packLib = PackManager.LoadAll(_packsDir, _userPacksDir);
            _activeCat = _packLib.FindCat(_settings.CatBreed);
            if (_activeCat == null)
            {
                throw new InvalidOperationException("未在 packs/cats/ 目录找到有效的猫咪皮肤包！请确认 packs 文件夹完整。");
            }

            _activeKeyboard = _packLib.FindKeyboard(_settings.KeyboardSkin);
            if (_activeKeyboard == null)
            {
                _activeKeyboard = new KeyboardPack { Id = "cream_retro", Name = "复古奶油 60%" };
                _packLib.Keyboards.Add(_activeKeyboard);
            }

            _activeMouse = _packLib.FindMouse(_settings.MouseSkin);
            if (_activeMouse == null)
            {
                _activeMouse = new MousePack { Id = "cream_wireless", Name = "复古奶油无线鼠", Sprite = LoadBitmap("desk_mouse.png") };
                _packLib.Mice.Add(_activeMouse);
            }

            // Lazy-load full-resolution sprites ONLY for the active cat!
            _activeCat.EnsureFullLoaded();
            _imgBackBody = _activeCat.BackBody;
            _imgHeadOpen = _activeCat.HeadOpen;
            _imgHeadBlink = _activeCat.HeadBlink;
            _imgHeadHappy = _activeCat.HeadHappy;
            _imgPawLeft = _activeCat.PawLeft;
            _imgPawRight = _activeCat.PawRight;

            // Sound effects
            _sndClack = LoadSound("clack.wav");
            _sndPet = LoadSound("pet.wav");
            _audioEngine = new KeyboardAudioEngine(startAudioOutput: !_selfTest);
            ApplyAudioSettings();
        }

        internal void ApplyAudioSettings()
        {
            if (_audioEngine != null)
            {
                _audioEngine.Configure(_settings.TypingSoundProfile, _settings.TypingSoundVolume);
            }
        }

        internal void PreviewTypingSwitch(string profileId)
        {
            if (_audioEngine != null)
            {
                _audioEngine.Configure(profileId, _settings.TypingSoundVolume);
                _audioEngine.PlayPreview(profileId);
            }
        }

        internal void PreviewMouseClick()
        {
            if (_audioEngine != null)
            {
                _audioEngine.Configure(_settings.TypingSoundProfile, _settings.TypingSoundVolume);
                _audioEngine.PlayMouseClick(isRightButton: false, isUp: false);
            }
        }

        private void ApplyCatPack(CatPack cat, bool saveSetting)
        {
            if (cat == null) return;
            var prevCat = _activeCat;
            cat.EnsureFullLoaded();
            _activeCat = cat;
            _settings.CatBreed = cat.Id;

            _imgBackBody = cat.HasLiveTail ? cat.BackBodyNoTail : cat.BackBody;
            _imgHeadOpen = cat.HeadOpen;
            _imgHeadBlink = cat.HeadBlink ?? cat.HeadOpen;
            _imgHeadHappy = cat.HeadHappy ?? _imgHeadBlink;
            _imgPawLeft = cat.PawLeft;
            _imgPawRight = cat.PawRight;

            _backBodyImg.Source = _imgBackBody;
            _headImg.Source = _imgHeadOpen;
            if (_scruffHangImg != null)
            {
                _scruffHangImg.Source = cat.HasScruffLiveTail ? cat.ScruffHangNoTail : cat.ScruffHang;
                if (!cat.HasScruffHang)
                {
                    _scruffHangImg.Opacity = 0.0;
                    _scruffHangImg.Visibility = Visibility.Collapsed;
                }
            }
            if (_scruffTailView != null)
            {
                var sc = cat.ScruffConfig ?? new ScruffHangConfig();
                _scruffTailView.ConfigureForScruffHang(
                    cat.HasScruffLiveTail ? cat.TailStraight : null,
                    sc.TailRootX, sc.TailRootY, sc.TailLength, sc.TailWidth);
                _scruffTailView.Opacity = 0.0;
                _scruffTailView.Visibility = Visibility.Collapsed;
            }

            // Per-pack body scale
            _breedScaleVal = cat.Scale;
            _bodyBreedScale.ScaleX = _breedScaleVal;
            _bodyBreedScale.ScaleY = _breedScaleVal;
            _headBreedScale.ScaleX = _breedScaleVal;
            _headBreedScale.ScaleY = _breedScaleVal;
            if (_liveTailView != null)
            {
                _liveTailView.ConfigureForCat(
                    cat.HasLiveTail ? cat.TailStraight : null,
                    cat.Id,
                    _breedScaleVal,
                    cat.HasTailConfig ? cat.TailRootX : 0.0,
                    cat.HasTailConfig ? cat.TailRootY : 0.0,
                    cat.HasTailConfig ? cat.TailLength : 0.0,
                    cat.HasTailConfig ? cat.TailWidth : 0.0);
            }
            if (_headEarMesh != null)
            {
                _headEarMesh.ConfigureForCat(cat, _imgHeadOpen, _imgHeadBlink, _imgHeadHappy);
                _headEarMesh.Visibility = Visibility.Collapsed;
                _headImg.Opacity = 1.0;
            }

            // Rebuild live tracking eyes dynamically from CatPack's EyeSpec!
            var eyes = cat.Eyes ?? new CatEyesConfig();
            _liveEyesLayer.Children.Clear();
            _leftPupilOffset = BuildLiveEye(
                _liveEyesLayer,
                eyes.Left.Cx, eyes.Left.Cy, eyes.Left.ClipRx, eyes.Left.ClipRy, eyes.Left.PupilDiam,
                eyes.Left.IrisInner, eyes.Left.IrisMid, eyes.Left.IrisOuter,
                eyes.Left.PupilCenter, eyes.Left.PupilEdge, eyes.Left.HlSize, eyes.Left.HlAlpha,
                out _leftPupilScale);
            _rightPupilOffset = BuildLiveEye(
                _liveEyesLayer,
                eyes.Right.Cx, eyes.Right.Cy, eyes.Right.ClipRx, eyes.Right.ClipRy, eyes.Right.PupilDiam,
                eyes.Right.IrisInner, eyes.Right.IrisMid, eyes.Right.IrisOuter,
                eyes.Right.PupilCenter, eyes.Right.PupilEdge, eyes.Right.HlSize, eyes.Right.HlAlpha,
                out _rightPupilScale);

            double avgEyeCy = (eyes.Left.Cy + eyes.Right.Cy) * 0.5;
            _activeEyeCy = 550.0 + (avgEyeCy - 550.0) * _breedScaleVal;
            _eyeMaxLookX = eyes.MaxLookX;
            _eyeMaxLookY = eyes.MaxLookY;

            RebuildAutoExpressionLayers(cat);

            // Per-pack articulated arms & paws
            var arms = cat.Arms ?? new CatArmsConfig();
            _pawWidth = arms.PawWidth;
            _pawHeight = arms.PawHeight;

            _leftPaw.BaseShoulderX = arms.LeftShoulderX;
            _leftPaw.ShoulderY = arms.ShoulderY;
            _leftPaw.RestX = arms.LeftRestX;
            _leftPaw.RestY = arms.RestY;
            _leftPaw.PawCapImg.Source = _imgPawLeft;
            _leftPaw.PawCapImg.Width = _pawWidth;
            _leftPaw.PawCapImg.Height = _pawHeight;

            _rightPaw.BaseShoulderX = arms.RightShoulderX;
            _rightPaw.ShoulderY = arms.ShoulderY;
            _rightPaw.RestX = arms.RightRestX;
            _rightPaw.RestY = arms.RestY;
            _rightPaw.PawCapImg.Source = _imgPawRight;
            _rightPaw.PawCapImg.Width = _pawWidth;
            _rightPaw.PawCapImg.Height = _pawHeight;

            _leftPaw.ArmFillPath.Fill = MakeArmBrush(arms, true);
            _rightPaw.ArmFillPath.Fill = MakeArmBrush(arms, false);
            var strokeBrush = MakeArmStrokeBrush(arms);
            _leftPaw.ArmStrokePath.Stroke = strokeBrush;
            _rightPaw.ArmStrokePath.Stroke = strokeBrush;

            _leftPaw.CurX = _leftPaw.RestX; _leftPaw.CurY = _leftPaw.RestY;
            _rightPaw.CurX = _rightPaw.RestX; _rightPaw.CurY = _rightPaw.RestY;
            _leftPaw.InvalidateArmCache();
            _rightPaw.InvalidateArmCache();
            UpdateArmGeometry(_leftPaw);
            UpdateArmGeometry(_rightPaw);
            if (prevCat != null && prevCat != cat && prevCat != _switchOutgoingCat && prevCat != _switchTargetCat)
            {
                prevCat.UnloadHeavyAssets();
            }

            // Auto-position fallback startled facial overlay & red '!' from eye/shock coordinates
            double lx = eyes.Left.Cx, ly = eyes.Left.Cy;
            double rx = eyes.Right.Cx, ry = eyes.Right.Cy;
            double midX = (lx + rx) * 0.5;
            double browLift = Math.Max(20.0, eyes.Left.ClipRy + 9.0);
            double browHalf = Math.Max(15.0, eyes.Left.ClipRx * 0.85);
            _shockBrowL.Data = Geometry.Parse(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "M {0:F1},{1:F1} Q {2:F1},{3:F1} {4:F1},{5:F1}",
                lx - browHalf, ly - browLift + 4, lx, ly - browLift - 7, lx + browHalf * 0.9, ly - browLift + 1));
            _shockBrowR.Data = Geometry.Parse(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "M {0:F1},{1:F1} Q {2:F1},{3:F1} {4:F1},{5:F1}",
                rx - browHalf * 0.9, ry - browLift + 1, rx, ry - browLift - 7, rx + browHalf, ry - browLift + 4));
            double mouthW = Math.Max(14.0, eyes.Left.ClipRx * 0.78);
            double mouthH = mouthW * 1.22;
            _shockMouth.Width = mouthW;
            _shockMouth.Height = mouthH;
            Canvas.SetLeft(_shockMouth, midX - mouthW * 0.5);
            Canvas.SetTop(_shockMouth, avgEyeCy + eyes.Left.ClipRy * 2.2);
            double rayX = rx + eyes.Right.ClipRx * 2.2 + 54.0;
            _shockLines.Data = Geometry.Parse(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "M {0:F1},{1:F1} L {2:F1},{3:F1} M {4:F1},{5:F1} L {6:F1},{7:F1} M {8:F1},{9:F1} L {10:F1},{11:F1}",
                rayX, avgEyeCy - 20, rayX + 20, avgEyeCy - 30,
                rayX + 6, avgEyeCy, rayX + 28, avgEyeCy - 2,
                rayX, avgEyeCy + 20, rayX + 20, avgEyeCy + 30));
            Canvas.SetLeft(_shockExclamation, Math.Min(546.0, rx + eyes.Right.ClipRx + 50.0));
            Canvas.SetTop(_shockExclamation, Math.Max(34.0, avgEyeCy - 140.0));

            if (_gacha != null && cat != null) _gacha.SetActiveCatId(cat.Id);
            RefreshAccessoryVisual();
            if (_paletteWin != null) _paletteWin.NotifyWardrobeCatChanged();
            UpdateMenuCheckmarks();
            if (saveSetting) _settings.Save();
        }

        private void RebuildAutoExpressionLayers(CatPack cat)
        {
            if (_autoBlinkLayer == null || _autoHappyLidLayer == null || _autoHappyBlushLayer == null) return;
            _autoBlinkLayer.Children.Clear();
            _autoHappyLidLayer.Children.Clear();
            _autoHappyBlushLayer.Children.Clear();
            _autoBlinkLayer.Visibility = Visibility.Collapsed;
            _autoHappyLidLayer.Visibility = Visibility.Collapsed;
            _autoHappyBlushLayer.Visibility = Visibility.Collapsed;
            if (cat == null) return;

            var eyes = cat.Eyes ?? new CatEyesConfig();
            var arms = cat.Arms ?? new CatArmsConfig();
            Color furBase = arms.FurTop;
            Color furShade = Color.FromRgb(
                (byte)Math.Max(0, furBase.R - 20),
                (byte)Math.Max(0, furBase.G - 22),
                (byte)Math.Max(0, furBase.B - 24));
            var lidBrush = FreezeBrush(new LinearGradientBrush(furBase, furShade, 90));

            // Deepen stroke color slightly so closed-eye lashes always stay crisp on pale fur
            Color st = arms.StrokeColor;
            Color lashColor = Color.FromRgb(
                (byte)((st.R + 62) / 2),
                (byte)((st.G + 46) / 2),
                (byte)((st.B + 38) / 2));
            var lashBrush = FreezeBrush(new SolidColorBrush(lashColor));

            var blushBrush = FreezeBrush(new RadialGradientBrush
            {
                GradientStops = new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(130, 255, 132, 160), 0.0),
                    new GradientStop(Color.FromArgb(65, 255, 152, 176), 0.55),
                    new GradientStop(Color.FromArgb(0, 255, 165, 185), 1.0)
                }
            });

            EyeSpec[] pair = new[] { eyes.Left, eyes.Right };
            for (int i = 0; i < 2; i++)
            {
                var e = pair[i];
                bool isLeft = (i == 0);
                double padRx = e.ClipRx + 5.0;
                double padRy = e.ClipRy + 5.0;

                // 1. Blink eyelid fill + natural downward curve (⌣)
                var blinkBg = new Ellipse { Width = padRx * 2.0, Height = padRy * 2.0, Fill = lidBrush };
                Canvas.SetLeft(blinkBg, e.Cx - padRx);
                Canvas.SetTop(blinkBg, e.Cy - padRy);
                _autoBlinkLayer.Children.Add(blinkBg);

                double arcHalfW = e.ClipRx * 0.72;
                double bY0 = e.Cy - e.ClipRy * 0.06;
                double bYCtrl = e.Cy + e.ClipRy * 0.62;
                var blinkArc = new System.Windows.Shapes.Path
                {
                    Stroke = lashBrush,
                    StrokeThickness = Math.Max(3.4, e.ClipRx * 0.16),
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    Data = Geometry.Parse(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "M {0:F1},{1:F1} Q {2:F1},{3:F1} {4:F1},{5:F1}",
                        e.Cx - arcHalfW, bY0, e.Cx, bYCtrl, e.Cx + arcHalfW, bY0))
                };
                _autoBlinkLayer.Children.Add(blinkArc);

                // 2. Happy eyelid fill + joyful upward smile curve (⌒)
                var happyBg = new Ellipse { Width = padRx * 2.0, Height = padRy * 2.0, Fill = lidBrush };
                Canvas.SetLeft(happyBg, e.Cx - padRx);
                Canvas.SetTop(happyBg, e.Cy - padRy);
                _autoHappyLidLayer.Children.Add(happyBg);

                double hY0 = e.Cy + e.ClipRy * 0.24;
                double hYCtrl = e.Cy - e.ClipRy * 0.56;
                var happyArc = new System.Windows.Shapes.Path
                {
                    Stroke = lashBrush,
                    StrokeThickness = Math.Max(3.6, e.ClipRx * 0.17),
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    Data = Geometry.Parse(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "M {0:F1},{1:F1} Q {2:F1},{3:F1} {4:F1},{5:F1}",
                        e.Cx - arcHalfW, hY0, e.Cx, hYCtrl, e.Cx + arcHalfW, hY0))
                };
                _autoHappyLidLayer.Children.Add(happyArc);

                // 3. Soft rosy cheek blush right below outer eye corner
                double blushW = Math.Max(34.0, e.ClipRx * 1.45);
                double blushH = blushW * 0.52;
                double bx = e.Cx + (isLeft ? -e.ClipRx * 0.78 : e.ClipRx * 0.78);
                double by = e.Cy + e.ClipRy + 10.0;
                var blush = new Ellipse { Width = blushW, Height = blushH, Fill = blushBrush };
                Canvas.SetLeft(blush, bx - blushW * 0.5);
                Canvas.SetTop(blush, by - blushH * 0.5);
                _autoHappyBlushLayer.Children.Add(blush);
            }
        }

        internal void RefreshAccessoryVisual()
        {
            _accessoryLayer.Children.Clear();
            _behindBodyAccessoryLayer.Children.Clear();
            _bodyAccessoryLayer.Children.Clear();
            _pawAccessoryLayer.Children.Clear();
            if (_scruffBehindAccLayer != null) _scruffBehindAccLayer.Children.Clear();
            if (_scruffFrontAccLayer != null) _scruffFrontAccLayer.Children.Clear();
            _leftPaw.AccessoryMotion = _rightPaw.AccessoryMotion = null;
            var worn = _gacha.GetEquippedEntries(_activeCat != null ? _activeCat.Id : null);
            if (worn.Count == 0) return;

            bool buildScruffAcc = _activeCat != null && _activeCat.HasScruffHang && _scruffFrontAccLayer != null && _scruffBehindAccLayer != null;
            var scEyes = (_activeCat != null && _activeCat.Eyes != null) ? _activeCat.Eyes : new CatEyesConfig();
            double sHeadMidX = (scEyes.Left.Cx + scEyes.Right.Cx) * 0.5;
            double sHeadMidY = (scEyes.Left.Cy + scEyes.Right.Cy) * 0.5;
            double sEyeSpan = Math.Max(52.0, Math.Abs(scEyes.Right.Cx - scEyes.Left.Cx));
            double sBodyX = sHeadMidX;
            double sBodyY = sHeadMidY + sEyeSpan * 1.12;
            double sBehindX = sHeadMidX;
            double sBehindY = sHeadMidY + sEyeSpan * 0.58;
            var scCfg = (_activeCat != null && _activeCat.ScruffConfig != null) ? _activeCat.ScruffConfig : new ScruffHangConfig();
            double hHeadMidX = (scCfg.LeftEyeX + scCfg.RightEyeX) * 0.5;
            double hHeadMidY = (scCfg.LeftEyeY + scCfg.RightEyeY) * 0.5;
            double hEyeDx = scCfg.RightEyeX - scCfg.LeftEyeX;
            double hEyeDy = scCfg.RightEyeY - scCfg.LeftEyeY;
            double hEyeSpan = Math.Max(30.0, Math.Sqrt(hEyeDx * hEyeDx + hEyeDy * hEyeDy));
            double headRatio = hEyeSpan / sEyeSpan;
            double bodyRatio = Math.Max(0.45, Math.Min(0.85, headRatio * 1.04));
            double pawRatio = Math.Max(0.46, Math.Min(0.82, headRatio * 0.96));
            Point sLeftPawLocal = new Point(268, 505), sRightPawLocal = new Point(372, 505);
            if (buildScruffAcc)
            {
                Point lp, rp; double ign;
                GetRestingPawPose(_activeCat, true, out lp, out ign);
                GetRestingPawPose(_activeCat, false, out rp, out ign);
                var invScale = CatPreviewScale(_activeCat).Inverse;
                sLeftPawLocal = invScale != null ? invScale.Transform(lp) : lp;
                sRightPawLocal = invScale != null ? invScale.Transform(rp) : rp;
            }

            Canvas leftPawLayer = null;
            Canvas rightPawLayer = null;
            for (int i = 0; i < worn.Count; i++)
            {
                var entry = worn[i];
                GachaItem item;
                if (!_gacha.ById.TryGetValue(entry.Id, out item)) continue;
                var visual = AccessoryArt.CreateVisual(item, _activeCat, entry.AppearanceNumber);
                if (visual == null) continue;
                var placement = _gacha.GetAccessoryPlacement(_activeCat.Id, item.Id) ?? AccessoryArt.DefaultPlacement(item, _activeCat);
                AccessoryArt.PositionVisual(visual, placement);
                if (placement.Anchor == AccessoryAnchor.LeftPaw || placement.Anchor == AccessoryAnchor.RightPaw)
                {
                    bool left = placement.Anchor == AccessoryAnchor.LeftPaw;
                    var anchorLayer = left ? leftPawLayer : rightPawLayer;
                    if (anchorLayer == null)
                    {
                        var paw = left ? _leftPaw : _rightPaw;
                        GetRestingPawPose(_activeCat, left, out paw.AccessoryRestPivot, out paw.AccessoryRestAngle);
                        paw.AccessoryMotion = new MatrixTransform();
                        var pose = new TransformGroup();
                        pose.Children.Add(CatPreviewScale(_activeCat));
                        pose.Children.Add(paw.AccessoryMotion);
                        anchorLayer = new Canvas { RenderTransform = pose, IsHitTestVisible = false };
                        _pawAccessoryLayer.Children.Add(anchorLayer);
                        if (left) leftPawLayer = anchorLayer;
                        else rightPawLayer = anchorLayer;
                    }
                    anchorLayer.Children.Add(visual);
                }
                else if (placement.Anchor == AccessoryAnchor.BehindBody)
                {
                    _behindBodyAccessoryLayer.Children.Add(visual);
                }
                else
                {
                    (placement.Anchor == AccessoryAnchor.Body ? _bodyAccessoryLayer : _accessoryLayer).Children.Add(visual);
                }

                if (buildScruffAcc)
                {
                    var sVisual = AccessoryArt.CreateVisual(item, _activeCat, entry.AppearanceNumber);
                    if (sVisual != null)
                    {
                        double mx, my, mr;
                        if (placement.Anchor == AccessoryAnchor.Body)
                        {
                            mr = bodyRatio;
                            mx = scCfg.NeckX + (placement.X - sBodyX) * mr;
                            my = scCfg.NeckY + (placement.Y - sBodyY) * mr;
                        }
                        else if (placement.Anchor == AccessoryAnchor.BehindBody)
                        {
                            mr = bodyRatio;
                            mx = scCfg.NeckX + (placement.X - sBehindX) * mr;
                            my = scCfg.NeckY + 34.0 + (placement.Y - sBehindY) * mr;
                        }
                        else if (placement.Anchor == AccessoryAnchor.LeftPaw || placement.Anchor == AccessoryAnchor.RightPaw)
                        {
                            bool left = placement.Anchor == AccessoryAnchor.LeftPaw;
                            var sPaw = left ? sLeftPawLocal : sRightPawLocal;
                            mr = pawRatio;
                            mx = (left ? scCfg.LeftPawX : scCfg.RightPawX) + (placement.X - sPaw.X) * mr;
                            my = (left ? scCfg.LeftPawY : scCfg.RightPawY) + (placement.Y - (sPaw.Y - 8.0)) * mr;
                        }
                        else
                        {
                            mr = headRatio;
                            mx = hHeadMidX + (placement.X - sHeadMidX) * mr;
                            my = hHeadMidY + (placement.Y - sHeadMidY) * mr;
                        }
                        Canvas.SetLeft(sVisual, mx);
                        Canvas.SetTop(sVisual, my);
                        var sm = Matrix.Identity;
                        sm.Scale(placement.ScaleX * mr, placement.ScaleY * mr);
                        sm.Rotate(placement.Angle);
                        ((MatrixTransform)sVisual.RenderTransform).Matrix = sm;
                        (placement.Anchor == AccessoryAnchor.BehindBody ? _scruffBehindAccLayer : _scruffFrontAccLayer).Children.Add(sVisual);
                    }
                }
            }
            if (leftPawLayer != null) _leftPaw.UpdateAccessoryMotion();
            if (rightPawLayer != null) _rightPaw.UpdateAccessoryMotion();
        }

        internal static void GetRestingPawPose(CatPack cat, bool left, out Point pivot, out double angle)
        {
            var arms = cat.Arms ?? new CatArmsConfig();
            var shoulder = CatPreviewScale(cat).Transform(new Point(left ? arms.LeftShoulderX : arms.RightShoulderX, arms.ShoulderY));
            double x = LimitPawReach(left ? arms.LeftRestX : arms.RightRestX, shoulder.X, arms);
            pivot = new Point(x, arms.RestY + arms.PawHeight * 0.02);
            angle = PawAngle(x - shoulder.X, arms.RestY - shoulder.Y);
        }

        internal static ScaleTransform CatPreviewScale(CatPack cat)
        {
            return new ScaleTransform(cat.Scale, cat.Scale, 320, 550);
        }

        internal static Canvas BuildRestingCatPreview(CatPack cat)
        {
            if (cat != null) cat.EnsureFullLoaded();
            var scene = new Canvas { Width = 640, Height = 640, IsHitTestVisible = false };
            if (cat != null && cat.HasLiveTail)
            {
                var tailView = new LiveTailMeshView { Width = 640, Height = 640, IsHitTestVisible = false };
                tailView.ConfigureForCat(
                    cat.TailStraight,
                    cat.Id,
                    cat.Scale,
                    cat.HasTailConfig ? cat.TailRootX : 0.0,
                    cat.HasTailConfig ? cat.TailRootY : 0.0,
                    cat.HasTailConfig ? cat.TailLength : 0.0,
                    cat.HasTailConfig ? cat.TailWidth : 0.0);
                tailView.SnapToSideAndPose(1.0, null);
                var tailClip = new RectangleGeometry(new Rect(0, 0, 640, 548));
                tailClip.Freeze();
                tailView.Clip = tailClip;
                scene.Children.Add(tailView);
            }
            var body = new Image
            {
                Source = (cat != null && cat.HasLiveTail) ? cat.BackBodyNoTail : cat.BackBody,
                Width = 640, Height = 640, RenderTransform = CatPreviewScale(cat)
            };
            RenderOptions.SetBitmapScalingMode(body, BitmapScalingMode.HighQuality);
            scene.Children.Add(body);

            var arms = cat.Arms ?? new CatArmsConfig();
            var left = CreatePawRig(scene, arms, arms.LeftShoulderX, arms.ShoulderY, arms.LeftRestX, arms.RestY, cat.PawLeft, true);
            var right = CreatePawRig(scene, arms, arms.RightShoulderX, arms.ShoulderY, arms.RightRestX, arms.RestY, cat.PawRight, false);
            foreach (var paw in new[] { left, right })
            {
                paw.PawCapImg.Width = arms.PawWidth;
                paw.PawCapImg.Height = arms.PawHeight;
                DrawArmGeometry(paw, arms, 320 + (paw.BaseShoulderX - 320) * cat.Scale,
                    550 + (paw.ShoulderY - 550) * cat.Scale, arms.PawWidth, arms.PawHeight);
            }

            var face = new Canvas { Width = 640, Height = 640, RenderTransform = CatPreviewScale(cat) };
            var eyes = cat.Eyes ?? new CatEyesConfig();
            foreach (var eye in new[] { eyes.Left, eyes.Right })
            {
                ScaleTransform ignored;
                BuildLiveEye(face, eye.Cx, eye.Cy, eye.ClipRx, eye.ClipRy, eye.PupilDiam, eye.IrisInner,
                    eye.IrisMid, eye.IrisOuter, eye.PupilCenter, eye.PupilEdge, eye.HlSize, eye.HlAlpha, out ignored);
            }
            var head = new Image { Source = cat.HeadOpen, Width = 640, Height = 640 };
            RenderOptions.SetBitmapScalingMode(head, BitmapScalingMode.HighQuality);
            face.Children.Add(head);
            scene.Children.Add(face);
            return scene;
        }

        internal void UpdateGachaHud()
        {
            if (_gacha == null) return;
            int boxes = _gacha.SaveData.UnopenedBoxes;
            bool showBox = (boxes > 0 && !_switchActive);
            _boxNotifyPill.Visibility = showBox ? Visibility.Visible : Visibility.Collapsed;
            if (showBox) _boxNotifyText.Text = "🎁 ×" + boxes;

            bool showMini = (_gacha.SaveData.ShowMiniCounter && !_switchActive);
            _miniCounterPill.Visibility = showMini ? Visibility.Visible : Visibility.Collapsed;
            if (showMini)
            {
                _miniCounterText.Text = string.Format("🐾 {0}{1}/{2}", _gacha.IsStarterBoost ? "" : "保底 ",
                    _gacha.SaveData.ChargeProgress, _gacha.CurrentDropLimit);
                Canvas.SetTop(_miniCounterPill, showBox ? 76.0 : 16.0);
            }
        }

        private void RecordGachaInput(bool isKey)
        {
            if (_gacha == null) return;
            bool dropped = _gacha.RecordInput(isKey);
            if (HasDesktopSurface) UpdateGachaHud();
            if (dropped)
            {
                if (HasDesktopSurface) SpawnHearts(4);
                if (_paletteWin != null && _paletteWin.IsVisible)
                {
                    _paletteWin.NotifyGachaChanged();
                }
            }
        }

        internal void ApplyKeyboardPack(KeyboardPack kb, bool saveSetting)
        {
            if (kb == null) return;
            _activeKeyboard = kb;
            _settings.KeyboardSkin = kb.Id;

            _keyNormalBg = FreezeBrush(new SolidColorBrush(kb.KeyBg));
            _keyAccentBg = FreezeBrush(new SolidColorBrush(kb.AccentBg));
            _keyLitBg = FreezeBrush(new SolidColorBrush(kb.LitBg));
            _keyNormalBorder = FreezeBrush(new SolidColorBrush(kb.KeyBorder));
            _keyAccentBorder = FreezeBrush(new SolidColorBrush(kb.AccentBorder));
            _keyLitBorder = FreezeBrush(new SolidColorBrush(kb.LitBorder));
            _keyTextBrush = FreezeBrush(new SolidColorBrush(kb.TextColor));
            _keyAccentTextBrush = FreezeBrush(new SolidColorBrush(kb.AccentTextColor));
            _keyLitTextBrush = FreezeBrush(new SolidColorBrush(kb.LitTextColor));
            _popupBg = FreezeBrush(new SolidColorBrush(kb.PopupBg));
            _popupBorder = FreezeBrush(new SolidColorBrush(kb.PopupBorder));
            _popupText = FreezeBrush(new SolidColorBrush(kb.PopupText));
            _keyGlowEffect = CreateKeyGlowEffect(kb.GlowColor);

            if (_kbBasePoly != null)
            {
                _kbBasePoly.Fill = FreezeBrush(new SolidColorBrush(kb.BaseFill));
                _kbBasePoly.Stroke = FreezeBrush(new SolidColorBrush(kb.BaseStroke));
            }
            if (_kbWellPoly != null)
            {
                _kbWellPoly.Fill = FreezeBrush(new SolidColorBrush(kb.WellFill));
            }
            for (int i = 0; i < _allKeys.Count; i++)
            {
                UpdateKeyVisual(_allKeys[i], force: true);
            }

            UpdateMenuCheckmarks();
            if (saveSetting) _settings.Save();
        }

        internal void ApplyMousePack(MousePack mouse, bool saveSetting)
        {
            if (mouse == null) return;
            _activeMouse = mouse;
            _settings.MouseSkin = mouse.Id;

            _mouseSpriteW = mouse.Width;
            _mouseSpriteH = mouse.Height;
            _mousePadCenterX = mouse.PadCenterX;
            _mousePadCenterY = mouse.PadCenterY;
            _mousePadRangeX = mouse.PadRangeX;
            _mousePadRangeY = mouse.PadRangeY;

            _mouseImg.Source = mouse.Sprite;
            _mouseImg.Width = _mouseSpriteW;
            _mouseImg.Height = _mouseSpriteH;
            _mouseShadow.Width = _mouseSpriteW + 2.0;
            _mouseShadow.Height = Math.Max(22.0, _mouseSpriteH * 0.40);

            var glowBrush = FreezeBrush(new SolidColorBrush(Color.FromArgb(190, mouse.ClickGlowColor.R, mouse.ClickGlowColor.G, mouse.ClickGlowColor.B)));
            _mouseLeftGlow.Fill = glowBrush;
            _mouseRightGlow.Fill = glowBrush;

            _mousePosX = _mousePadCenterX;
            _mousePosY = _mousePadCenterY;
            _mouseTargetX = _mousePadCenterX;
            _mouseTargetY = _mousePadCenterY;
            PositionMouseVisual(_mousePosX, _mousePosY, force: true);

            UpdateMenuCheckmarks();
            if (saveSetting) _settings.Save();
        }

        private static Brush MakeArmBrush(CatArmsConfig arms, bool isLeft)
        {
            var b = new LinearGradientBrush
            {
                StartPoint = new Point(isLeft ? 0.25 : 0.75, 0.0),
                EndPoint = new Point(0.5, 1.0)
            };
            if (arms.SolidShoulder)
            {
                b.GradientStops.Add(new GradientStop(Color.FromArgb(255, arms.FurTop.R, arms.FurTop.G, arms.FurTop.B), 0.0));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(255, arms.FurMid.R, arms.FurMid.G, arms.FurMid.B), 0.18));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(255, arms.FurLow.R, arms.FurLow.G, arms.FurLow.B), 0.65));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(255, arms.FurTip.R, arms.FurTip.G, arms.FurTip.B), 1.0));
            }
            else
            {
                b.GradientStops.Add(new GradientStop(Color.FromArgb(0, arms.FurTop.R, arms.FurTop.G, arms.FurTop.B), 0.0));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(245, arms.FurMid.R, arms.FurMid.G, arms.FurMid.B), 0.22));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(255, arms.FurLow.R, arms.FurLow.G, arms.FurLow.B), 0.56));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(255, arms.FurTip.R, arms.FurTip.G, arms.FurTip.B), 1.0));
            }
            b.Freeze();
            return b;
        }

        private static Brush MakeArmStrokeBrush(CatArmsConfig arms)
        {
            Color c = arms.StrokeColor;
            var strokeBrush = new LinearGradientBrush
            {
                StartPoint = new Point(0.5, 0.0),
                EndPoint = new Point(0.5, 1.0)
            };
            strokeBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 0.0));
            strokeBrush.GradientStops.Add(new GradientStop(Color.FromArgb(225, c.R, c.G, c.B), 0.08));
            strokeBrush.GradientStops.Add(new GradientStop(Color.FromArgb(245, c.R, c.G, c.B), 0.90));
            strokeBrush.GradientStops.Add(new GradientStop(Color.FromArgb(120, c.R, c.G, c.B), 1.0));
            strokeBrush.Freeze();
            return strokeBrush;
        }

        internal void SwitchCatPack(string targetCatId)
        {
            var target = _packLib.FindCat(targetCatId);
            if (target == null) return;

            if (_switchActive)
            {
                if (_switchTargetCat != null && string.Equals(target.Id, _switchTargetCat.Id, StringComparison.OrdinalIgnoreCase)) return;
                _switchTargetCat = target;
                UpdateMenuCheckmarks();
                return;
            }
            if (_activeCat != null && string.Equals(target.Id, _activeCat.Id, StringComparison.OrdinalIgnoreCase)) return;

            if (_settings.HandoverAnimation && HasDesktopSurface)
            {
                StartSwitchTransition(target);
            }
            else
            {
                ApplyCatPack(target, saveSetting: true);
                if (HasDesktopSurface) TriggerPet(false);
            }
        }

        private void StartSwitchTransition(CatPack targetCat)
        {
            WakeFromSleep(immediateSnap: true);
            if (targetCat == null) return;
            MarkUserActivity();
            if (_activeCat != null) _activeCat.EnsureHandoverLoaded();
            targetCat.EnsureFullLoaded();
            targetCat.EnsureHandoverLoaded();
            _switchActive = true;
            _switchElapsed = 0;
            _switchOutgoingCat = _activeCat;
            _switchTargetCat = targetCat;
            _switchSwapped = false;
            _petTimer = 0;
            _isBlinking = false;
            _mouseActive = false;
            _mouseIdleTimer = 0;
            _mouseReachBlend = 0;
            _leftPaw.ActiveTimer = 0;
            _rightPaw.ActiveTimer = 0;
            _spineHandoverView.Reset();
            _spineHandoverView.Visibility = Visibility.Visible;
            _spineShockFxView.Active = false;
            _spineShockFxView.Visibility = Visibility.Collapsed;

            // Clear any lingering floating hearts/popups cleanly so nothing freezes mid-air during handover
            for (int i = 0; i < _hearts.Count; i++) _effectsCanvas.Children.Remove(_hearts[i].Visual);
            _hearts.Clear();
            for (int i = 0; i < _popups.Count; i++) _effectsCanvas.Children.Remove(_popups[i].Visual);
            _popups.Clear();

            UpdateMenuCheckmarks();
        }

        private void SetAllPupilScale(double s)
        {
            if (_leftPupilScale != null) { _leftPupilScale.ScaleX = s; _leftPupilScale.ScaleY = s; }
            if (_rightPupilScale != null) { _rightPupilScale.ScaleX = s; _rightPupilScale.ScaleY = s; }
        }

        private void SetClipAnimFrame(AnimClip clip, double elapsed, double opacity)
        {
            if (clip == null || opacity <= 0.005)
            {
                _clipAnimImg.Visibility = Visibility.Collapsed;
                _clipAnimImg.Opacity = 0.0;
                return;
            }
            var frame = clip.SampleAt(elapsed);
            if (frame == null)
            {
                _clipAnimImg.Visibility = Visibility.Collapsed;
                return;
            }
            _clipAnimImg.Source = frame;
            _clipAnimScale.ScaleX = clip.Scale;
            _clipAnimScale.ScaleY = clip.Scale;
            _clipAnimTranslate.X = clip.OffsetX;
            _clipAnimTranslate.Y = clip.OffsetY;
            _clipAnimImg.Opacity = Math.Max(0.0, Math.Min(1.0, opacity));
            _clipAnimImg.Visibility = Visibility.Visible;
        }

        private void ApplyDeskHandoverClip(bool enable)
        {
            if (!enable)
            {
                if (_bodyClipHost != null) _bodyClipHost.Clip = RestingDeskBodyClip;
                if (_headClipHost != null) _headClipHost.Clip = null;
                if (_armsClipHost != null) _armsClipHost.Clip = null;
                if (_bodyAccClipHost != null) _bodyAccClipHost.Clip = null;
                return;
            }
            bool is6Row = (_settings.KeyboardLayout == "87" || _settings.KeyboardLayout == "108");
            double deskY = is6Row ? 520.0 : 528.0;
            var bodyClip = new RectangleGeometry(new Rect(-120, -180, 880, deskY + 180));
            bodyClip.Freeze();
            var armsClip = new RectangleGeometry(new Rect(-120, -180, 880, deskY + 206));
            armsClip.Freeze();
            if (_bodyClipHost != null) _bodyClipHost.Clip = bodyClip;
            if (_headClipHost != null) _headClipHost.Clip = bodyClip;
            if (_armsClipHost != null) _armsClipHost.Clip = armsClip;
            if (_bodyAccClipHost != null) _bodyAccClipHost.Clip = bodyClip;
        }

        private static double HandoverSmoothStep(double e0, double e1, double x)
        {
            if (Math.Abs(e1 - e0) < 1e-6) return x >= e1 ? 1.0 : 0.0;
            double t = Math.Max(0.0, Math.Min(1.0, (x - e0) / (e1 - e0)));
            return t * t * (3.0 - 2.0 * t);
        }

        private void UpdateSwitchTransition(double dt)
        {
            _switchElapsed += dt;
            double t = _switchElapsed;

            AnimClip outClip = (_switchOutgoingCat != null) ? _switchOutgoingCat.LeaveAnim : null;
            AnimClip inClip = (_switchTargetCat != null) ? _switchTargetCat.EnterAnim : null;

            // Custom user-imported GIF / PNG sequence clips take priority if present!
            if (outClip != null || inClip != null)
            {
                UpdateCustomClipSwitchTransition(t, outClip, inClip);
                return;
            }

            // =========================================================================
            // 60 FPS LIVE-BODY NATURAL DESK-STEP-DOWN & PEEK-UP HANDOVER (ZERO cuts, ZERO size jump!)
            // Phase 1 (0.00..0.42s): Lifelike notice — subtle ear swivel, calm glance down, soft blink & weight shift
            // Phase 2 (0.42..1.04s): Smooth real-cat descent behind desk, alternating paws stepping off rim, trailing fluffy tail!
            // Phase 3 (1.04..1.34s): Brief 0.30s quiet desk beat -> swap to incoming cat behind desk
            // Phase 4 (1.34..1.86s): Incoming paws pop onto rim + twitching ears & curious eyes peek up!
            // Phase 5 (1.86..2.42s): Light Q-elastic spring up into seat + brief happy greeting!
            // =========================================================================
            const double tPrepEnd = 0.42;
            const double tDuckEnd = 1.04;
            const double tPauseEnd = 1.34;
            const double tPeekEnd = 1.86;
            const double tTotalEnd = 2.42;

            if (t >= tTotalEnd)
            {
                FinishSwitchTransition();
                return;
            }

            _spineHandoverView.Visibility = Visibility.Collapsed;
            _clipAnimImg.Visibility = Visibility.Collapsed;
            ApplyDeskHandoverClip(t >= 0.14 && t < tTotalEnd - 0.10);

            double seatedOpacity = 1.0;
            double offsetX = 0.0;
            double offsetY = 0.0;
            double sqX = 1.0;
            double sqY = 1.0;
            double leanDeg = 0.0;
            double headTiltDeg = 0.0;
            double leftPawOffsetY = 0.0;  // positive = down behind desk, negative = lifted up!
            double rightPawOffsetY = 0.0;
            double leftPawInward = 0.0;   // 0..1 brings paw slightly inward on keyboard rim
            double rightPawInward = 0.0;
            double leftPawOp = 1.0;
            double rightPawOp = 1.0;
            double armTubeOp = 1.0;
            bool useBlinkFace = false;
            bool useHappyFace = false;
            double eyeX = 0.0, eyeY = 0.0;
            double pupilScale = 1.0;
            double earL = 0.0, earR = 0.0;
            double tailOverrideY = 0.0;

            bool isTallEars = (_activeCat != null && string.Equals(_activeCat.Id, "chenpi", StringComparison.OrdinalIgnoreCase));
            double eyeClipRy = (_activeCat != null && _activeCat.Eyes != null && _activeCat.Eyes.Left != null)
                ? _activeCat.Eyes.Left.ClipRy : 22.0;
            double fullHideY = 535.0;
            // Lands eyes & ears snugly over the keyboard rim (compensating smaller-eye faces so chin tucks neatly behind paws!)
            double peekEyeTargetY = 448.0 + Math.Max(0.0, (22.0 - eyeClipRy) * 2.4);
            double peekDropY = Math.Max(175.0, peekEyeTargetY - _activeEyeCy);

            if (t < tPrepEnd)
            {
                // Phase 1: Calm real-cat notice -> glance down off desk -> natural slow blink -> gentle crouch & paw brace
                double glanceEase = HandoverSmoothStep(0.00, 0.24, t);
                double shiftEase = HandoverSmoothStep(0.16, tPrepEnd, t);

                offsetX = 7.0 * shiftEase;
                offsetY = 24.0 * shiftEase;
                leanDeg = 3.8 * shiftEase;
                headTiltDeg = 6.5 * glanceEase;
                sqY = 1.0 - 0.032 * shiftEase;
                sqX = 1.0 + 0.022 * shiftEase;

                // Eyes smoothly look down & toward the side where the cat is about to step off
                eyeX = _eyeMaxLookX * 0.68 * glanceEase;
                eyeY = _eyeMaxLookY * 0.85 * glanceEase;
                useBlinkFace = (t >= 0.09 && t <= 0.20);

                // Subtle single-ear swivel like listening to something down off the desk
                earR = -11.0 * Math.Sin(HandoverSmoothStep(0.00, 0.30, t) * Math.PI);
                earL = -3.0 * shiftEase;

                // Organic staggered paw shift onto the keyboard rim to brace before stepping down
                double rStepU = HandoverSmoothStep(0.14, 0.34, t);
                double lStepU = HandoverSmoothStep(0.24, 0.40, t);
                rightPawOffsetY = -8.0 * Math.Sin(rStepU * Math.PI) - 2.0 * rStepU;
                rightPawInward = 0.08 * rStepU;
                leftPawOffsetY = -4.0 * Math.Sin(lStepU * Math.PI) - 2.0 * lStepU;
                leftPawInward = 0.06 * lStepU;

                tailOverrideY = offsetY * 0.60;
            }
            else if (t < tDuckEnd)
            {
                // Phase 2: Natural weighted descent behind keyboard — alternating paws step off rim, fluffy tail trails last!
                double lt = t - tPrepEnd;
                double bodyU = Math.Min(1.0, lt / 0.42);
                double bodyEase = bodyU * bodyU * (3.0 - 2.0 * bodyU);
                offsetY = 24.0 + bodyEase * (fullHideY - 24.0);
                offsetX = 7.0 + bodyEase * 10.0;
                leanDeg = 3.8 + bodyEase * 2.8;
                headTiltDeg = 6.5 * (1.0 - bodyEase * 0.45);
                sqY = 0.968 + 0.042 * Math.Sin(bodyU * Math.PI);
                sqX = 1.022 - 0.028 * Math.Sin(bodyU * Math.PI);

                // Relaxed natural ear tuck while climbing down (calm, never startled!)
                earL = -3.0 - 11.0 * bodyEase;
                earR = 11.0 * bodyEase;
                eyeX = _eyeMaxLookX * (0.68 - 0.25 * bodyEase);
                eyeY = _eyeMaxLookY * 0.92;

                // Fluffy tail trails 0.10s behind the body and sweeps smoothly out of sight last!
                double tailU = Math.Max(0.0, Math.Min(1.0, (lt - 0.10) / 0.46));
                double tailEase = tailU * tailU * (3.0 - 2.0 * tailU);
                tailOverrideY = 14.4 + tailEase * (fullHideY - 14.4);

                // Alternating front paws stay clamped on the top bezel, then lift slightly UP & pull back behind the keyboard (never sliding over keys!)
                rightPawInward = 0.08;
                leftPawInward = 0.06;
                armTubeOp = 1.0 - HandoverSmoothStep(55.0, 170.0, offsetY);

                if (lt < 0.16)
                {
                    rightPawOffsetY = -2.0;
                    rightPawOp = 1.0;
                }
                else
                {
                    double ru = Math.Min(1.0, (lt - 0.16) / 0.20);
                    double rEase = 1.0 - Math.Pow(1.0 - ru, 2.2);
                    rightPawOffsetY = -2.0 - 13.0 * rEase;
                    rightPawOp = 1.0 - HandoverSmoothStep(0.22, 1.0, ru);
                }

                if (lt < 0.26)
                {
                    leftPawOffsetY = -2.0;
                    leftPawOp = 1.0;
                }
                else
                {
                    double lu = Math.Min(1.0, (lt - 0.26) / 0.20);
                    double lEase = 1.0 - Math.Pow(1.0 - lu, 2.2);
                    leftPawOffsetY = -2.0 - 13.0 * lEase;
                    leftPawOp = 1.0 - HandoverSmoothStep(0.22, 1.0, lu);
                }
            }
            else if (t < tPauseEnd)
            {
                // Phase 3: Crisp 0.30s empty-desk pause -> swap cat cleanly behind the desk!
                seatedOpacity = 0.0;
                offsetY = fullHideY;
                leftPawOffsetY = 120.0;
                rightPawOffsetY = 120.0;
                leftPawOp = 0.0;
                rightPawOp = 0.0;
                armTubeOp = 0.0;
                tailOverrideY = fullHideY;
                SetAllPupilScale(1.0);
                if (!_switchSwapped && (t - tDuckEnd) >= 0.10)
                {
                    _switchSwapped = true;
                    ApplyCatPack(_switchTargetCat, saveSetting: true);
                }
            }
            else if (t < tPeekEnd)
            {
                // Phase 4: Incoming cat's paws pop onto keyboard rim, then twitching ears & curious eyes peek over!
                if (!_switchSwapped)
                {
                    _switchSwapped = true;
                    ApplyCatPack(_switchTargetCat, saveSetting: true);
                }
                double lt = t - tPauseEnd;
                double peekDur = tPeekEnd - tPauseEnd; // 0.52s
                double pawU = Math.Min(1.0, lt / 0.18);
                double pawEase = 1.0 - Math.Pow(1.0 - pawU, 3.0);
                double pawBounce = Math.Sin(pawU * Math.PI) * -9.0;
                leftPawOffsetY = (1.0 - pawEase) * 110.0 + pawBounce;
                rightPawOffsetY = leftPawOffsetY;
                leftPawInward = 0.22;
                rightPawInward = 0.22;
                armTubeOp = 0.0;

                double headU = Math.Max(0.0, Math.Min(1.0, (lt - 0.06) / 0.24));
                double headEase = 1.0 - Math.Pow(1.0 - headU, 2.8);
                double peekOvershoot = Math.Sin(headU * Math.PI) * -10.0;
                offsetY = fullHideY + (peekDropY - fullHideY) * headEase + peekOvershoot;
                tailOverrideY = fullHideY; // Keep tail tucked behind desk until spring-up!

                // Curious side-to-side eye glance & cute single-ear twitch while peeking!
                double glanceT = Math.Max(0.0, (lt - 0.22) / Math.Max(0.01, peekDur - 0.22));
                eyeX = Math.Sin(glanceT * Math.PI * 2.0) * _eyeMaxLookX * 0.72;
                eyeY = -_eyeMaxLookY * 0.35;
                headTiltDeg = Math.Sin(glanceT * Math.PI * 1.5) * 4.5;
                earL = (glanceT > 0.25 && glanceT < 0.65) ? (-16.0 * Math.Sin(((glanceT - 0.25) / 0.40) * Math.PI)) : 0.0;
                earR = 0.0;
            }
            else
            {
                // Phase 5: Light spring-up into seat + juicy Q-elastic settle + happy greeting!
                double lt = t - tPeekEnd;
                double springDur = tTotalEnd - tPeekEnd; // 0.56s
                if (lt < 0.26)
                {
                    double u = lt / 0.26;
                    double ease = 1.0 - Math.Pow(1.0 - u, 2.6);
                    double overshootMax = isTallEars ? 4.0 : 9.0;
                    double springStretch = isTallEars ? 0.022 : 0.042;
                    double overshoot = Math.Sin(u * Math.PI) * -overshootMax;
                    offsetY = peekDropY * (1.0 - ease) + overshoot;
                    sqY = 1.0 + Math.Sin(u * Math.PI) * springStretch;
                    sqX = 1.0 - Math.Sin(u * Math.PI) * (springStretch * 0.65);
                    leftPawOffsetY = Math.Sin(u * Math.PI) * -8.0;
                    rightPawOffsetY = leftPawOffsetY;
                    leftPawInward = 0.22 * (1.0 - ease);
                    rightPawInward = leftPawInward;
                    armTubeOp = HandoverSmoothStep(0.32, 0.92, u);
                    earL = 5.0 * Math.Sin(u * Math.PI);
                    earR = -5.0 * Math.Sin(u * Math.PI);
                    tailOverrideY = offsetY * 1.15;
                }
                else
                {
                    double st = lt - 0.26;
                    double settleDur = springDur - 0.26; // 0.30s
                    double u = Math.Min(1.0, st / settleDur);
                    double damp = Math.Exp(-7.5 * st);
                    double bounce = Math.Sin(st * Math.PI * 4.2) * damp;
                    sqY = 1.0 - 0.065 * Math.Exp(-10.0 * st) + 0.025 * bounce;
                    sqX = 1.0 + 0.042 * Math.Exp(-10.0 * st) - 0.015 * bounce;
                    offsetY = Math.Max(0.0, 4.5 * Math.Exp(-10.0 * st));
                    leftPawOffsetY = 0.0;
                    rightPawOffsetY = 0.0;
                    leftPawInward = 0.0;
                    rightPawInward = 0.0;
                    armTubeOp = 1.0;
                    useHappyFace = (u < 0.62);
                    double happyEnv = useHappyFace ? Math.Sin((u / 0.62) * Math.PI) : 0.0;
                    earL = -16.0 * happyEnv;
                    earR =  16.0 * happyEnv;
                    headTiltDeg = Math.Sin(u * Math.PI) * 3.0;
                    tailOverrideY = offsetY;
                }
            }

            // Apply live visuals cleanly (100% real seated cat + live GPU ears + live GPU tail + all accessories!)
            _shockFaceLayer.Visibility = Visibility.Collapsed;
            _shockExclamation.Visibility = Visibility.Collapsed;
            _spineShockFxView.Active = false;
            _spineShockFxView.Visibility = Visibility.Collapsed;
            _backBodyImg.OpacityMask = null;
            if (_headImg.OpacityMask != null) _headImg.OpacityMask = null;
            if (_headEarMesh != null && _headEarMesh.OpacityMask != null) _headEarMesh.OpacityMask = null;

            bool hasHappy = (_activeCat != null && _activeCat.HasCustomHappy);
            bool hasBlink = (_activeCat != null && _activeCat.HasCustomBlink);
            int headExpr = 0;
            if (useHappyFace)
            {
                headExpr = hasHappy ? 2 : 0;
                _headImg.Source = hasHappy ? _imgHeadHappy : _imgHeadOpen;
                _liveEyesLayer.Visibility = Visibility.Hidden;
                _autoBlinkLayer.Visibility = Visibility.Collapsed;
                _autoHappyLidLayer.Visibility = hasHappy ? Visibility.Collapsed : Visibility.Visible;
                _autoHappyBlushLayer.Visibility = hasHappy ? Visibility.Collapsed : Visibility.Visible;
            }
            else if (useBlinkFace)
            {
                headExpr = hasBlink ? 1 : 0;
                _headImg.Source = hasBlink ? _imgHeadBlink : _imgHeadOpen;
                _liveEyesLayer.Visibility = Visibility.Hidden;
                _autoBlinkLayer.Visibility = hasBlink ? Visibility.Collapsed : Visibility.Visible;
                _autoHappyLidLayer.Visibility = Visibility.Collapsed;
                _autoHappyBlushLayer.Visibility = Visibility.Collapsed;
            }
            else
            {
                _headImg.Source = _imgHeadOpen;
                _liveEyesLayer.Visibility = Visibility.Visible;
                _autoBlinkLayer.Visibility = Visibility.Collapsed;
                _autoHappyLidLayer.Visibility = Visibility.Collapsed;
                _autoHappyBlushLayer.Visibility = Visibility.Collapsed;
            }

            _eyeLookX = eyeX; _eyeLookY = eyeY;
            if (_leftPupilOffset != null) { _leftPupilOffset.X = eyeX; _leftPupilOffset.Y = eyeY; }
            if (_rightPupilOffset != null) { _rightPupilOffset.X = eyeX; _rightPupilOffset.Y = eyeY; }
            SetAllPupilScale(pupilScale);

            if (_headEarMesh != null && _headEarMesh.IsReady)
            {
                _headEarMesh.SetExpression(headExpr);
                if (Math.Abs(earL) > 0.15 || Math.Abs(earR) > 0.15)
                {
                    _headEarMesh.SnapEarAngles(earL, earR);
                    _headEarMesh.Visibility = Visibility.Visible;
                    _headImg.Opacity = 0.0;
                }
                else
                {
                    _headEarMesh.SnapEarAngles(0.0, 0.0);
                    _headEarMesh.Visibility = Visibility.Collapsed;
                    _headImg.Opacity = 1.0;
                }
            }

            _bodyLeanAngle = leanDeg;
            _bodyLeanShiftX = offsetX;
            _bodyBreathScale.ScaleX = sqX;
            _bodyBreathScale.ScaleY = sqY;
            _bodyLeanSkew.AngleX = 0;
            _bodyLeanRotate.Angle = leanDeg;
            _bodyTranslate.X = offsetX;
            _bodyTranslate.Y = offsetY;

            double headOffY = offsetY + (1.0 - sqY) * 220.0;
            _headRotate.Angle = headTiltDeg;
            _headBodyLeanRotate.Angle = leanDeg;
            _headTranslate.X = offsetX;
            _headTranslate.Y = headOffY;

            // Keep upper arm shoulders tucked behind chest mane whenever head/body lifts upward!
            double armFollowY = Math.Min(0.0, headOffY);
            _armsTranslate.X = 0;
            _armsTranslate.Y = armFollowY;
            double lIn = (320.0 - _leftPaw.RestX) * leftPawInward;
            double rIn = (320.0 - _rightPaw.RestX) * rightPawInward;
            _leftPaw.CurX = _leftPaw.RestX + lIn + offsetX * armTubeOp;
            _leftPaw.CurY = _leftPaw.RestY + leftPawOffsetY - armFollowY;
            _leftPaw.ArcLift = 0;
            _rightPaw.CurX = _rightPaw.RestX + rIn + offsetX * armTubeOp;
            _rightPaw.CurY = _rightPaw.RestY + rightPawOffsetY - armFollowY;
            _rightPaw.ArcLift = 0;
            UpdateArmGeometry(_leftPaw);
            UpdateArmGeometry(_rightPaw);
            _leftPaw.ArmFillPath.Opacity = armTubeOp;
            _leftPaw.ArmStrokePath.Opacity = armTubeOp;
            _rightPaw.ArmFillPath.Opacity = armTubeOp;
            _rightPaw.ArmStrokePath.Opacity = armTubeOp;
            _leftPaw.PawCapImg.Opacity = leftPawOp;
            _rightPaw.PawCapImg.Opacity = rightPawOp;

            if (_liveTailView != null && _liveTailView.HasTexture)
            {
                _liveTailView.Step(
                    dt, _clock.Elapsed.TotalSeconds,
                    isPetting: useHappyFace,
                    isDrowsy: false,
                    sleepCurve: 0.0,
                    bodyLeanX: offsetX,
                    bodyBreathY: tailOverrideY,
                    sleepBreathPhase: 0.0,
                    focusLevel: 0.0);
            }

            _backBodyImg.Opacity = seatedOpacity;
            _armsLayer.Opacity = seatedOpacity;
            _headGroup.Opacity = seatedOpacity;
        }

        private void UpdateCustomClipSwitchTransition(double t, AnimClip outClip, AnimClip inClip)
        {
            double outDur = (outClip != null) ? Math.Max(0.45, outClip.TotalDuration) : 1.0;
            double tWaitStart = outDur;
            double tWalkInStart = tWaitStart + 0.55;
            double inDur = (inClip != null) ? Math.Max(0.45, inClip.TotalDuration) : 1.0;
            double tEnd = tWalkInStart + inDur;

            ApplyDeskHandoverClip(false);
            _spineHandoverView.Reset();
            _spineHandoverView.Visibility = Visibility.Collapsed;
            _spineShockFxView.Active = false;
            _spineShockFxView.Visibility = Visibility.Collapsed;
            _clipAnimImg.Visibility = Visibility.Collapsed;
            _backBodyImg.Opacity = 0.0;
            _armsLayer.Opacity = 0.0;
            _headGroup.Opacity = 0.0;

            if (outClip != null && t < tWaitStart)
            {
                SetClipAnimFrame(outClip, t, 1.0);
            }
            else if (t < tWalkInStart)
            {
                if (!_switchSwapped && (t - tWaitStart) >= 0.20)
                {
                    _switchSwapped = true;
                    ApplyCatPack(_switchTargetCat, saveSetting: true);
                }
            }
            else if (inClip != null && t < tEnd)
            {
                if (!_switchSwapped)
                {
                    _switchSwapped = true;
                    ApplyCatPack(_switchTargetCat, saveSetting: true);
                }
                SetClipAnimFrame(inClip, t - tWalkInStart, 1.0);
            }
            else
            {
                FinishSwitchTransition();
            }
        }

        private void ApplyScaleAndBounds(bool preservePosition)
        {
            double effScale = BaseRenderScale * _settings.Scale;
            _rootCanvas.Width = LogicalW;
            _rootCanvas.Height = LogicalH;
            _rootScale.ScaleX = effScale;
            _rootScale.ScaleY = effScale;
            Width = LogicalW * effScale;
            Height = LogicalH * effScale;

            var work = SystemParameters.WorkArea;
            if (preservePosition && !double.IsNaN(_settings.Left) && !double.IsNaN(_settings.Top))
            {
                Rect host;
                if (TryFindHostWorkArea(_settings.Left, _settings.Top, Width, Height, out host))
                {
                    // Still on a connected monitor (primary or secondary): keep it there.
                    Left = Math.Max(host.Left - 80, Math.Min(host.Right - Width + 80, _settings.Left));
                    Top = Math.Max(host.Top - 80, Math.Min(host.Bottom - Height + 80, _settings.Top));
                }
                else
                {
                    // Monitor was unplugged or resolution changed: bring the cat home to the primary screen.
                    Left = work.Right - Width - 28;
                    Top = work.Bottom - Height - 8;
                    _settings.Left = Left;
                    _settings.Top = Top;
                }
            }
            else if (!preservePosition)
            {
                Left = work.Right - Width - 28;
                Top = work.Bottom - Height - 8;
                _settings.Left = Left;
                _settings.Top = Top;
            }
        }

        private void FinishSwitchTransition()
        {
            var outgoing = _switchOutgoingCat;
            if (_switchTargetCat != null && _switchTargetCat != _activeCat)
                ApplyCatPack(_switchTargetCat, saveSetting: true);
            _switchActive = false;
            _switchOutgoingCat = null;
            _switchTargetCat = null;
            if (outgoing != null && outgoing != _activeCat) outgoing.UnloadHeavyAssets();
            if (_activeCat != null) _activeCat.UnloadHandoverAssets();
            _spineHandoverView.Reset();
            _spineHandoverView.Visibility = Visibility.Collapsed;
            _clipAnimImg.Visibility = Visibility.Collapsed;
            _spineShockFxView.Active = false;
            _spineShockFxView.Visibility = Visibility.Collapsed;
            ApplyDeskHandoverClip(false);
            _shockFaceLayer.Visibility = Visibility.Collapsed;
            _shockExclamation.Visibility = Visibility.Collapsed;
            _backBodyImg.OpacityMask = null;
            _backBodyImg.Opacity = 1.0;
            _armsLayer.Opacity = 1.0;
            _headGroup.Opacity = 1.0;
            _headImg.Opacity = 1.0;
            if (_headEarMesh != null)
            {
                _headEarMesh.SnapEarAngles(0.0, 0.0);
                _headEarMesh.Visibility = Visibility.Collapsed;
            }
            _leftPaw.ArmFillPath.Opacity = 1.0;
            _leftPaw.ArmStrokePath.Opacity = 1.0;
            _rightPaw.ArmFillPath.Opacity = 1.0;
            _rightPaw.ArmStrokePath.Opacity = 1.0;
            _leftPaw.PawCapImg.Opacity = 1.0;
            _rightPaw.PawCapImg.Opacity = 1.0;
            _armsTranslate.X = 0; _armsTranslate.Y = 0;
            _bodyTranslate.X = 0; _bodyTranslate.Y = 0;
            _headTranslate.X = 0; _headTranslate.Y = 0;
            _bodyLeanAngle = 0; _bodyLeanShiftX = 0;
            _bodyLeanSkew.AngleX = 0;
            _bodyLeanRotate.Angle = 0; _headBodyLeanRotate.Angle = 0; _headRotate.Angle = 0;
            _bodyBreathScale.ScaleX = 1.0; _bodyBreathScale.ScaleY = 1.0;
            SetAllPupilScale(1.0);
            _leftPaw.CurX = _leftPaw.RestX; _leftPaw.CurY = _leftPaw.RestY;
            _rightPaw.CurX = _rightPaw.RestX; _rightPaw.CurY = _rightPaw.RestY;
            UpdateArmGeometry(_leftPaw);
            UpdateArmGeometry(_rightPaw);
            UpdateMenuCheckmarks();
            UpdateGachaHud();
        }

        internal void ResetToBottomRight()
        {
            RestoreDodgeHome(show: true);
            ApplyScaleAndBounds(preservePosition: false);
            _settings.Save();
        }

        internal void SetScale(double scale, bool anchorBottomCenter = false, bool showBadge = false)
        {
            RestoreDodgeHome(show: true);
            scale = Math.Max(0.30, Math.Min(2.20, Math.Round(scale, 2)));
            double oldBottom = Top + Height;
            double oldRight = Left + Width;
            double oldCenterX = Left + Width * 0.5;
            _settings.Scale = scale;
            double effScale = BaseRenderScale * scale;
            _rootScale.ScaleX = effScale;
            _rootScale.ScaleY = effScale;
            Width = LogicalW * effScale;
            Height = LogicalH * effScale;
            Left = anchorBottomCenter ? (oldCenterX - Width * 0.5) : (oldRight - Width);
            Top = oldBottom - Height;
            _settings.Left = Left;
            _settings.Top = Top;
            _settings.Save();
            UpdateCachedScreenRect();

            if (showBadge)
            {
                _zoomBadgeText.Text = Math.Round(scale * 100.0).ToString("F0") + "%";
                _zoomBadge.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(_zoomBadge, (LogicalW - _zoomBadge.DesiredSize.Width) * 0.5);
                _zoomBadgeTimer = 0.9;
                _zoomBadge.Opacity = 1.0;
            }
        }

        private void HandleCtrlWheelZoom(int wheelDelta)
        {
            if (wheelDelta == 0 || !HasDesktopSurface || _settings.DodgeMode) return;
            double steps = wheelDelta / 120.0;
            double nextScale = _settings.Scale + steps * 0.08;
            SetScale(nextScale, anchorBottomCenter: true, showBadge: true);
        }

        private void OnWindowPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (!_settings.DodgeMode && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                long nowTick = _clock.ElapsedMilliseconds;
                if (nowTick - _lastHookZoomTick > 40)
                {
                    HandleCtrlWheelZoom(e.Delta);
                }
                e.Handled = true;
            }
        }

        private void MarkUserActivity()
        {
            MarkUserActivity(forceWake: false);
        }

        private void ResetDrowsyCheck(double minSec, double maxSec)
        {
            _drowsyCheckTimer = minSec + _rng.NextDouble() * (maxSec - minSec);
        }

        private void EnterDrowsyState()
        {
            _sleepPhase = IdleSleepPhase.Drowsy;
            _sleepPhaseElapsed = 0.0;
            _drowsyDurationSec = DrowsyDurationMinSec + _rng.NextDouble() * (DrowsyDurationMaxSec - DrowsyDurationMinSec);
            _nextSleepTiltDeg = 8.0 + _rng.NextDouble() * 3.0;
            if (_isIdleFps)
            {
                _isIdleFps = false;
                UpdateTimerInterval();
            }
        }

        private void EnterDeepSleepState(bool allowSelfWake)
        {
            _sleepPhase = IdleSleepPhase.Sleeping;
            _sleepPhaseElapsed = 0.0;
            if (allowSelfWake && _rng.NextDouble() < SelfWakeChance)
                _selfWakeDurationSec = SelfWakeMinSec + _rng.NextDouble() * (SelfWakeMaxSec - SelfWakeMinSec);
            else
                _selfWakeDurationSec = double.PositiveInfinity;
            if (_isIdleFps)
            {
                _isIdleFps = false;
                UpdateTimerInterval();
            }
        }

        private void MarkUserActivity(bool forceWake)
        {
            _lastActivitySec = _clock.Elapsed.TotalSeconds;
            if (forceWake || _manualSleepGrace <= 0.0)
            {
                _manualSleep = false;
                _manualSleepGrace = 0.0;
                _sleepPhase = IdleSleepPhase.Awake;
                _sleepPhaseElapsed = 0.0;
                ResetDrowsyCheck(1.5, 3.0); // Might roll drowsy right after 1.5~3s, or stay awake indefinitely!
            }
            if (_isIdleFps)
            {
                _isIdleFps = false;
                UpdateTimerInterval();
            }
        }

        internal void ToggleManualSleep()
        {
            if (_switchActive) return;
            if (IsSleepingOrDrowsy)
            {
                WakeFromSleep(immediateSnap: false);
            }
            else
            {
                _petTimer = 0;
                _mouseActive = false;
                _mouseIdleTimer = 0;
                _leftPaw.ActiveTimer = 0;
                _rightPaw.ActiveTimer = 0;
                _manualSleep = true;
                _manualSleepGrace = 1.4;
                _nextSleepTiltDeg = 8.0 + _rng.NextDouble() * 3.0;
                EnterDeepSleepState(allowSelfWake: false);
            }
        }

        internal void SetIdleSleepEnabled(bool enabled)
        {
            _settings.IdleSleep = enabled;
            if (!enabled && !_manualSleep)
            {
                WakeFromSleep(immediateSnap: false);
            }
        }

        internal void WakeFromSleep(bool immediateSnap)
        {
            _manualSleep = false;
            _manualSleepGrace = 0.0;
            _sleepPhase = IdleSleepPhase.Awake;
            _sleepPhaseElapsed = 0.0;
            _lastActivitySec = _clock.Elapsed.TotalSeconds;
            ResetDrowsyCheck(1.5, 3.0);
            _drowsyNodY = 0;
            _drowsyTilt = 0;
            _drowsyEyesClosed = false;
            if (immediateSnap)
            {
                _sleepBlend = 0.0;
                ApplySleepManeMask(0.0);
                _bodyTranslate.Y = 0.0;
                _leftPaw.ArmFillPath.Opacity = 1.0;
                _leftPaw.ArmStrokePath.Opacity = 1.0;
                _rightPaw.ArmFillPath.Opacity = 1.0;
                _rightPaw.ArmStrokePath.Opacity = 1.0;
                ClearSleepZzz();
            }
            if (_isIdleFps)
            {
                _isIdleFps = false;
                UpdateTimerInterval();
            }
        }

        private void ClearSleepZzz()
        {
            for (int i = _sleepZzz.Count - 1; i >= 0; i--)
                _effectsCanvas.Children.Remove(_sleepZzz[i].Visual);
            _sleepZzz.Clear();
        }

        private Geometry GetSleepDeskClip()
        {
            bool is6Row = (_settings.KeyboardLayout == "87" || _settings.KeyboardLayout == "108");
            if (is6Row)
            {
                if (_sleepDeskClip6Row == null)
                {
                    var g = new RectangleGeometry(new Rect(-120, -180, 880, 516.0 + 180.0));
                    g.Freeze();
                    _sleepDeskClip6Row = g;
                }
                return _sleepDeskClip6Row;
            }
            if (_sleepDeskClip5Row == null)
            {
                var g = new RectangleGeometry(new Rect(-120, -180, 880, 524.0 + 180.0));
                g.Freeze();
                _sleepDeskClip5Row = g;
            }
            return _sleepDeskClip5Row;
        }

        private void ApplySleepManeMask(double s)
        {
            if (_headImg == null) return;
            if (s <= 0.01)
            {
                if (_headImg.OpacityMask != null) _headImg.OpacityMask = null;
                if (_headEarMesh != null && _headEarMesh.OpacityMask != null) _headEarMesh.OpacityMask = null;
                if (_bodyAccClipHost != null)
                {
                    if (_bodyAccClipHost.Opacity < 1.0) _bodyAccClipHost.Opacity = 1.0;
                    if (!_switchActive && _bodyAccClipHost.Clip != null) _bodyAccClipHost.Clip = null;
                }
                if (!_switchActive && _headClipHost != null && _headClipHost.Clip != null)
                    _headClipHost.Clip = null;
                return;
            }
            if (_sleepManeMask == null)
            {
                _sleepManeStopOpaque = new GradientStop(Colors.White, 1.0);
                _sleepManeStopClear = new GradientStop(Colors.Transparent, 1.0);
                _sleepManeMask = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(0, 1)
                };
                _sleepManeMask.GradientStops.Add(_sleepManeStopOpaque);
                _sleepManeMask.GradientStops.Add(_sleepManeStopClear);
            }
            var eyes = (_activeCat != null && _activeCat.Eyes != null) ? _activeCat.Eyes : new CatEyesConfig();
            double rawEyeCy = (eyes.Left.Cy + eyes.Right.Cy) * 0.5;
            double targetStart = Math.Max(0.35, Math.Min(0.54, (rawEyeCy + 104.0) / 640.0));
            double targetEnd = Math.Min(0.65, targetStart + 0.065);
            double ease = s * s * (3.0 - 2.0 * s);
            _sleepManeStopOpaque.Offset = 1.02 + (targetStart - 1.02) * ease;
            _sleepManeStopClear.Offset = 1.08 + (targetEnd - 1.08) * ease;
            if (_headImg.OpacityMask != _sleepManeMask)
                _headImg.OpacityMask = _sleepManeMask;
            if (_headEarMesh != null && _headEarMesh.OpacityMask != _sleepManeMask)
                _headEarMesh.OpacityMask = _sleepManeMask;

            // Tuck & clip chest/body accessories (tie, scarf, bowtie) cleanly behind the keyboard top rim while sleeping!
            var sleepClip = GetSleepDeskClip();
            if (_bodyAccClipHost != null)
            {
                _bodyAccClipHost.Opacity = 1.0 - HandoverSmoothStep(0.16, 0.68, s);
                if (!_switchActive && _bodyAccClipHost.Clip != sleepClip)
                    _bodyAccClipHost.Clip = sleepClip;
            }
            if (!_switchActive && _headClipHost != null && _headClipHost.Clip != sleepClip)
                _headClipHost.Clip = sleepClip;
        }

        private void SpawnFocusSpark()
        {
            string[] glyphs = { "✦", "♪", "✧" };
            var tb = new TextBlock
            {
                Text = glyphs[_rng.Next(glyphs.Length)],
                FontSize = 18 + _rng.Next(7),
                FontWeight = FontWeights.Bold,
                Foreground = FreezeBrush(new SolidColorBrush(Color.FromRgb(246, 186, 82))),
                Effect = ZzzHaloShadow,
                IsHitTestVisible = false
            };
            bool rightSide = (_rng.Next(2) == 0);
            double x = rightSide ? (430 + _rng.NextDouble() * 85) : (120 + _rng.NextDouble() * 85);
            double y = 74 + _rng.NextDouble() * 75;
            Canvas.SetLeft(tb, x);
            Canvas.SetTop(tb, y);
            _effectsCanvas.Children.Add(tb);
            _hearts.Add(new HeartParticle
            {
                Visual = tb,
                X = x,
                Y = y,
                Vx = (rightSide ? 1 : -1) * (18 + _rng.NextDouble() * 20),
                Vy = -(48 + _rng.NextDouble() * 30),
                Age = 0,
                Duration = 0.72 + _rng.NextDouble() * 0.25
            });
        }

        private static readonly DropShadowEffect ZzzHaloShadow = CreateFrozenZzzHalo();

        private static DropShadowEffect CreateFrozenZzzHalo()
        {
            var e = new DropShadowEffect
            {
                Color = Colors.White,
                BlurRadius = 6,
                ShadowDepth = 0,
                Opacity = 0.92
            };
            e.Freeze();
            return e;
        }

        private void SpawnSleepZzz()
        {
            string[] glyphs = { "z", "Z", "z" };
            int idx = _rng.Next(glyphs.Length);
            double fontSize = (idx == 1) ? (28 + _rng.Next(6)) : (21 + _rng.Next(5));
            var scale = new ScaleTransform(0.75, 0.75);
            var tb = new TextBlock
            {
                Text = glyphs[idx],
                FontFamily = SleepZzzFont,
                FontSize = fontSize,
                FontWeight = FontWeights.Bold,
                Foreground = FreezeBrush(new SolidColorBrush(Color.FromRgb(126, 114, 168))),
                Effect = ZzzHaloShadow,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = scale,
                IsHitTestVisible = false
            };
            double startX = 418.0 + _rng.NextDouble() * 34.0;
            double startY = 248.0 + _rng.NextDouble() * 26.0;
            Canvas.SetLeft(tb, startX);
            Canvas.SetTop(tb, startY);
            _effectsCanvas.Children.Add(tb);
            _sleepZzz.Add(new SleepZzzParticle
            {
                Visual = tb,
                Scale = scale,
                BaseX = startX,
                Y = startY,
                Phase = _rng.NextDouble() * Math.PI * 2.0,
                DriftX = 28.0 + _rng.NextDouble() * 24.0,
                Vy = -(42.0 + _rng.NextDouble() * 18.0),
                Age = 0.0,
                Duration = 2.35 + _rng.NextDouble() * 0.55
            });
        }

        private void UpdateTimerInterval()
        {
            if (_timer == null) return;
            int ms = _selfTest ? 16 : (_settings.BackgroundMode ? 500 : (_fullscreenHidden ? 250 : (_isIdleFps ? 33 : 16)));
            if (ms != _currentTimerMs)
            {
                _currentTimerMs = ms;
                _timer.Interval = TimeSpan.FromMilliseconds(ms);
            }
        }

        /// <summary>
        /// Returns the work area (in WPF DIPs) of the monitor that shows the largest part of the given rect,
        /// or false when less than a small grab-able portion would remain visible on any monitor.
        /// </summary>
        private static bool TryFindHostWorkArea(double left, double top, double w, double h, out Rect host)
        {
            host = SystemParameters.WorkArea;
            try
            {
                var primary = WinForms.Screen.PrimaryScreen;
                double sx = primary != null && primary.Bounds.Width > 0 ? SystemParameters.PrimaryScreenWidth / primary.Bounds.Width : 1.0;
                double sy = primary != null && primary.Bounds.Height > 0 ? SystemParameters.PrimaryScreenHeight / primary.Bounds.Height : 1.0;
                var win = new Rect(left, top, Math.Max(1, w), Math.Max(1, h));
                double best = 0;
                var screens = WinForms.Screen.AllScreens;
                for (int i = 0; i < screens.Length; i++)
                {
                    var wa = screens[i].WorkingArea;
                    var r = new Rect(wa.Left * sx, wa.Top * sy, wa.Width * sx, wa.Height * sy);
                    var inter = Rect.Intersect(win, r);
                    if (inter.IsEmpty) continue;
                    double area = inter.Width * inter.Height;
                    if (area > best) { best = area; host = r; }
                }
                double minVisible = Math.Min(120.0 * 120.0, win.Width * win.Height * 0.25);
                return best >= minVisible;
            }
            catch
            {
                return true;
            }
        }

        private void RegisterSystemEvents()
        {
            try
            {
                _powerModeHandler = (s, e) =>
                {
                    if (e.Mode == Microsoft.Win32.PowerModes.Suspend)
                    {
                        Dispatcher.BeginInvoke((Action)SaveAllNow);
                    }
                    else if (e.Mode == Microsoft.Win32.PowerModes.Resume)
                    {
                        // Windows may silently drop low-level hooks across sleep/hibernate; re-attach them.
                        Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
                        {
                            ReinstallHooks();
                            MarkUserActivity();
                            EnsureOnVisibleScreen();
                        }));
                    }
                };
                _sessionSwitchHandler = (s, e) =>
                {
                    if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock ||
                        e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLogon ||
                        e.Reason == Microsoft.Win32.SessionSwitchReason.ConsoleConnect ||
                        e.Reason == Microsoft.Win32.SessionSwitchReason.RemoteConnect)
                    {
                        // Re-attach low-level hooks cleanly after Windows lock screen / login transition.
                        Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
                        {
                            ReinstallHooks();
                            MarkUserActivity();
                        }));
                    }
                };
                _sessionEndingHandler = (s, e) => { try { Dispatcher.Invoke((Action)SaveAllNow); } catch { } };
                _displaySettingsHandler = (s, e) =>
                {
                    Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)EnsureOnVisibleScreen);
                };
                Microsoft.Win32.SystemEvents.PowerModeChanged += _powerModeHandler;
                Microsoft.Win32.SystemEvents.SessionSwitch += _sessionSwitchHandler;
                Microsoft.Win32.SystemEvents.SessionEnding += _sessionEndingHandler;
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged += _displaySettingsHandler;
            }
            catch { }
        }

        private void UnregisterSystemEvents()
        {
            try
            {
                if (_powerModeHandler != null) Microsoft.Win32.SystemEvents.PowerModeChanged -= _powerModeHandler;
                if (_sessionSwitchHandler != null) Microsoft.Win32.SystemEvents.SessionSwitch -= _sessionSwitchHandler;
                if (_sessionEndingHandler != null) Microsoft.Win32.SystemEvents.SessionEnding -= _sessionEndingHandler;
                if (_displaySettingsHandler != null) Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= _displaySettingsHandler;
            }
            catch { }
            _powerModeHandler = null;
            _sessionSwitchHandler = null;
            _sessionEndingHandler = null;
            _displaySettingsHandler = null;
        }

        private void SaveAllNow()
        {
            try { if (_gacha != null) _gacha.SaveNow(); } catch { }
            try { if (_keyStats != null) _keyStats.SaveNow(); } catch { }
            try { if (_settings != null) _settings.Save(); } catch { }
        }

        private void EnsureOnVisibleScreen()
        {
            if (_selfTest || _dodgeHidden || _isDragging || _settings.BackgroundMode) return;
            if (double.IsNaN(_settings.Left) || double.IsNaN(_settings.Top)) return;
            double oldL = _settings.Left, oldT = _settings.Top;
            ApplyScaleAndBounds(preservePosition: true);
            UpdateCachedScreenRect();
            if (Math.Abs(oldL - _settings.Left) > 0.5 || Math.Abs(oldT - _settings.Top) > 0.5) _settings.Save();
        }

        private void ShowFirstRunHint()
        {
            try
            {
                if (_trayIcon == null) return;
                _trayIcon.ShowBalloonTip(
                    7000,
                    "RagdollClack 已在托盘运行",
                    "单击托盘图标或按 Ctrl+Alt+Space 打开控制中心\n右键猫咪弹出快捷菜单，Ctrl+滚轮可缩放大小",
                    WinForms.ToolTipIcon.Info);
            }
            catch { }
        }

        internal void HandleExternalWakeup()
        {
            if (_paletteWin != null && _paletteWin.IsVisible)
            {
                if (_paletteWin.WindowState == WindowState.Minimized) _paletteWin.WindowState = WindowState.Normal;
                _paletteWin.Activate();
            }
            else
            {
                OpenPalette();
            }
        }

        internal void SyncSecondaryWindowThemes()
        {
            if (_creatorWin != null && _creatorWin.IsLoaded)
            {
                _creatorWin.ApplyTheme(_settings.UseDayTheme, _settings.WindowTransparency);
            }
        }

        internal void SetHideOnFullscreen(bool enabled)
        {
            if (_settings.HideOnFullscreen == enabled) return;
            _settings.HideOnFullscreen = enabled;
            if (!enabled && _fullscreenHidden)
            {
                SetFullscreenHiddenState(false);
            }
            _settings.Save();
            RefreshPaletteIfVisible();
        }

        internal void SetPauseOnFullscreen(bool enabled)
        {
            if (_settings.PauseOnFullscreen == enabled) return;
            _settings.PauseOnFullscreen = enabled;
            if (!enabled && _fullscreenSafetySuspended)
            {
                SetFullscreenSafetySuspended(false);
            }
            _fullscreenPollAge = 1.0; // Re-evaluate immediately on next tick
            _settings.Save();
            RefreshPaletteIfVisible();
        }

        private void PollFullscreen(double elapsed)
        {
            if (_selfTest) return;
            bool needVisualHide = _settings.HideOnFullscreen && !_settings.BackgroundMode;
            bool needSafetyPause = _settings.PauseOnFullscreen;
            if (!needVisualHide && !needSafetyPause)
            {
                if (_fullscreenHidden) SetFullscreenHiddenState(false);
                if (_fullscreenSafetySuspended) SetFullscreenSafetySuspended(false);
                return;
            }
            if (_isDragging) return;
            _fullscreenPollAge += elapsed;
            if (_fullscreenPollAge < 0.45) return;
            _fullscreenPollAge = 0.0;

            IntPtr petHwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            bool anyFullscreen, onPetMonitor;
            FullscreenDetector.DetectFullscreen(petHwnd, _selfProcessId, out anyFullscreen, out onPetMonitor);

            bool shouldHide = needVisualHide && onPetMonitor;
            if (shouldHide != _fullscreenHidden)
            {
                SetFullscreenHiddenState(shouldHide);
            }
            bool shouldSuspend = needSafetyPause && anyFullscreen;
            if (shouldSuspend != _fullscreenSafetySuspended)
            {
                SetFullscreenSafetySuspended(shouldSuspend);
            }
        }

        private void SetFullscreenHiddenState(bool hidden)
        {
            if (_fullscreenHidden == hidden) return;
            _fullscreenHidden = hidden;
            if (hidden)
            {
                if (_quickMenuWin != null && _quickMenuWin.IsVisible) _quickMenuWin.Hide();
                if (IsVisible) Hide();
                ClearDesktopInputFeedback();
            }
            else if (!_settings.BackgroundMode && !_dodgeHidden)
            {
                Show();
                UpdateCachedScreenRect();
                UpdateGachaHud();
            }
            UpdateTimerInterval();
        }

        internal void SetBackgroundMode(bool enabled)
        {
            if (_settings.BackgroundMode == enabled) return;
            _settings.BackgroundMode = enabled;
            _fullscreenHidden = false;
            _fullscreenPollAge = 0.0;
            UpdateTimerInterval();
            if (enabled)
            {
                if (_quickMenuWin != null && _quickMenuWin.IsVisible) _quickMenuWin.Hide();
                _isDragging = false;
                if (IsMouseCaptured) ReleaseMouseCapture();
                Hide();
                RestoreDodgeHome(show: false);
                if (_switchActive) FinishSwitchTransition();
                ClearDesktopInputFeedback();
            }
            else
            {
                Show();
                UpdateCachedScreenRect();
                UpdateGachaHud();
                if (_settings.DodgeMode) PollDodge(_clock.Elapsed.TotalSeconds);
            }
            _settings.Save();
            RefreshPaletteIfVisible();
        }

        private void ClearDesktopInputFeedback()
        {
            // Keep the physical held-key set intact for de-duplicating global key repeats.
            foreach (KeyDef key in _vkToKey.Values) { key.IsHeld = false; key.GlowLevel = 0; UpdateKeyVisual(key); }
            foreach (var popup in _popups) _effectsCanvas.Children.Remove(popup.Visual);
            foreach (var heart in _hearts) _effectsCanvas.Children.Remove(heart.Visual);
            _popups.Clear();
            _hearts.Clear();
            _petHovered = false;
            _petTimer = 0;
            _typingEyeTimer = 0;
            _leftPaw.ActiveTimer = _rightPaw.ActiveTimer = 0;
            _mouseActive = false;
            _mouseClickTap = _mouseLeftClickGlow = _mouseRightClickGlow = 0;
        }

        internal void SetDodgeMode(bool enabled)
        {
            if (_settings.DodgeMode == enabled) return;
            _settings.DodgeMode = enabled;
            if (!enabled) RestoreDodgeHome(show: true);
            else PollDodge(_clock.Elapsed.TotalSeconds);
            _settings.Save();
            RefreshPaletteIfVisible();
        }

        private void PollDodge(double now)
        {
            if (_settings.BackgroundMode || _isDragging || (_quickMenuWin != null && _quickMenuWin.IsVisible)) return;
            POINT cursor;
            if (GetCursorPos(out cursor)) UpdateDodgeAt(new Drawing.Point(cursor.x, cursor.y), now);
        }

        private void UpdateDodgeAt(Drawing.Point cursor, double now)
        {
            if (!_settings.DodgeMode || _settings.BackgroundMode) return;
            if (_dodgeHome.HasValue)
            {
                var returnArea = _dodgeHome.Value;
                returnArea.Inflate(DodgeReturnPadding, DodgeReturnPadding);
                if (returnArea.Contains(cursor)) _dodgeClearSince = -1;
                else if (_dodgeClearSince < 0) _dodgeClearSince = now;
                else if (now - _dodgeClearSince >= DodgeReturnDelay)
                {
                    RestoreDodgeHome(show: true);
                    return;
                }
            }

            if (!HasDesktopSurface) return;
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            NativeRect native;
            if (!GetWindowRect(hwnd, out native)) return;
            var visibleBounds = Drawing.Rectangle.FromLTRB(native.Left, native.Top, native.Right, native.Bottom);
            var approach = visibleBounds;
            approach.Inflate(DodgeApproachPadding, DodgeApproachPadding);
            if (!approach.Contains(cursor)) return;

            if (!_dodgeHome.HasValue) _dodgeHome = visibleBounds;
            var home = _dodgeHome.Value;
            var workspace = WinForms.Screen.FromRectangle(home).WorkingArea;
            Drawing.Point destination;
            if (TryChooseDodgePosition(home, workspace, cursor, _dodgeRandom, out destination) && MoveDodgeWindow(destination))
                return;

            // Large pets on a small screen can have no place to move without blocking the cursor.
            _dodgeHidden = true;
            _petHovered = false;
            Hide();
        }

        internal static bool TryChooseDodgePosition(Drawing.Rectangle home, Drawing.Rectangle work, Drawing.Point cursor, Random random, out Drawing.Point position)
        {
            position = home.Location;
            if (home.Width <= 0 || home.Height <= 0 || home.Width > work.Width || home.Height > work.Height) return false;
            int maxX = work.Right - home.Width;
            int maxY = work.Bottom - home.Height;
            var keepClear = new Drawing.Rectangle(cursor.X - DodgeReturnPadding, cursor.Y - DodgeReturnPadding,
                2 * DodgeReturnPadding + 1, 2 * DodgeReturnPadding + 1);
            var candidates = new List<Drawing.Point>();
            for (int i = 0; i < 12; i++)
                candidates.Add(new Drawing.Point(random.Next(work.Left, maxX + 1), random.Next(work.Top, maxY + 1)));
            candidates.Add(new Drawing.Point(work.Left, work.Top));
            candidates.Add(new Drawing.Point(work.Left, maxY));
            candidates.Add(new Drawing.Point(maxX, work.Top));
            candidates.Add(new Drawing.Point(maxX, maxY));
            Drawing.Point? overlapping = null;
            foreach (var candidate in candidates)
            {
                var bounds = new Drawing.Rectangle(candidate, home.Size);
                if (bounds.IntersectsWith(keepClear) || candidate == home.Location) continue;
                if (!bounds.IntersectsWith(home))
                {
                    position = candidate;
                    return true;
                }
                if (!overlapping.HasValue) overlapping = candidate;
            }
            if (!overlapping.HasValue) return false;
            position = overlapping.Value;
            return true;
        }

        private bool MoveDodgeWindow(Drawing.Point destination)
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            const uint moveOnly = 0x0001 | 0x0004 | 0x0010; // SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE
            bool moved = hwnd != IntPtr.Zero && SetWindowPos(hwnd, IntPtr.Zero, destination.X, destination.Y, 0, 0, moveOnly);
            if (moved) UpdateCachedScreenRect();
            return moved;
        }

        private void RestoreDodgeHome(bool show)
        {
            if (!_dodgeHome.HasValue) return;
            MoveDodgeWindow(_dodgeHome.Value.Location);
            _dodgeHome = null;
            _dodgeClearSince = -1;
            bool wasHidden = _dodgeHidden;
            _dodgeHidden = false;
            if (wasHidden && show && !_settings.BackgroundMode && !_fullscreenHidden)
            {
                Show();
                UpdateCachedScreenRect();
                UpdateGachaHud();
            }
        }

        private void UpdateCachedScreenRect()
        {
            try
            {
                if (!IsLoaded) return;
                Point tl = PointToScreen(new Point(0, 0));
                Point br = PointToScreen(new Point(Width, Height));
                _winPxLeft = (int)Math.Floor(tl.X);
                _winPxTop = (int)Math.Floor(tl.Y);
                _winPxRight = (int)Math.Ceiling(br.X);
                _winPxBottom = (int)Math.Ceiling(br.Y);
            }
            catch { }
        }

        internal void OpenPalette()
        {
            if (_paletteWin == null)
            {
                _paletteWin = new PaletteWindow(this);
            }
            _paletteWin.ShowPalette(focusSearch: false);
        }

        private CatCreatorWindow _creatorWin;

        internal void OpenCatCreator()
        {
            if (!FeatureFlags.EnableCatCreator) return;
            if (_creatorWin == null || !_creatorWin.IsLoaded)
            {
                _creatorWin = new CatCreatorWindow(this, () => RefreshPaletteIfVisible());
                _creatorWin.Closed += (s, e) => { _creatorWin = null; };
            }
            if (_creatorWin.WindowState == WindowState.Minimized) _creatorWin.WindowState = WindowState.Normal;
            _creatorWin.Show();
            _creatorWin.Activate();
        }

        internal void OpenPaletteToTab(string tabKey)
        {
            if (_paletteWin == null)
            {
                _paletteWin = new PaletteWindow(this);
            }
            _paletteWin.SelectTab(tabKey);
            _paletteWin.ShowPalette(focusSearch: false);
        }

        internal void TogglePalette()
        {
            if (_paletteWin == null)
            {
                _paletteWin = new PaletteWindow(this);
            }
            if (_paletteWin.IsVisible && _paletteWin.WindowState != WindowState.Minimized)
            {
                _paletteWin.HidePalette();
            }
            else
            {
                _paletteWin.ShowPalette(focusSearch: true);
            }
        }

        internal void RefreshPaletteIfVisible()
        {
            if (_paletteWin != null && _paletteWin.IsVisible)
            {
                _paletteWin.RebuildContent();
            }
        }

        private void OnWindowRightClick(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (_quickMenuWin == null)
            {
                _quickMenuWin = new QuickContextWindow(this);
            }
            Point physPt = PointToScreen(e.GetPosition(this));
            Point dipPt = physPt;
            var src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
            {
                dipPt = src.CompositionTarget.TransformFromDevice.Transform(physPt);
            }
            _quickMenuWin.ShowAt(dipPt);
        }

        internal bool RestartAsAdministrator(out string errorMessage)
        {
            errorMessage = null;
            if (ElevationHelper.IsRunningAsAdministrator()) return true;
            try
            {
                SaveAllNow();
                string exePath = Assembly.GetExecutingAssembly().Location;
                using (var cur = Process.GetCurrentProcess())
                {
                    if (cur.MainModule != null && !string.IsNullOrEmpty(cur.MainModule.FileName))
                        exePath = cur.MainModule.FileName;
                }
                var psi = new ProcessStartInfo
                {
                    FileName = exePath,
                    WorkingDirectory = System.IO.Path.GetDirectoryName(exePath) ?? AppPaths.SoftwareDir,
                    Arguments = "--wait-pid " + _selfProcessId,
                    UseShellExecute = true,
                    Verb = "runas"
                };
                Process.Start(psi);
                QuitApp();
                return true;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                if (ex.NativeErrorCode == 1223)
                {
                    errorMessage = "已取消管理员授权，桌宠继续正常运行。";
                    return false;
                }
                CrashLog.Write("RestartAsAdministrator", ex);
                errorMessage = "请求管理员权限失败：" + ex.Message;
                return false;
            }
            catch (Exception ex)
            {
                CrashLog.Write("RestartAsAdministrator", ex);
                errorMessage = "请求管理员权限失败：" + ex.Message;
                return false;
            }
        }

        internal void QuitApp()
        {
            Cleanup();
            Application.Current.Shutdown();
        }

        private void ShowTrayMenu(Drawing.Point physCursor)
        {
            if (_quickMenuWin != null && _quickMenuWin.IsVisible) _quickMenuWin.Hide();
            if (_trayMenuWin == null)
            {
                _trayMenuWin = new TrayContextWindow(
                    this,
                    TogglePalette,
                    () => SetBackgroundMode(!_settings.BackgroundMode),
                    () => SetDodgeMode(!_settings.DodgeMode),
                    QuitApp);
            }
            _trayMenuWin.ShowAtScreenPixel(physCursor);
        }

        private void SetupTrayIcon()
        {
            try
            {
                _trayIcon = new WinForms.NotifyIcon
                {
                    Text = "RagdollClack · 单击打开控制中心 (Ctrl+Alt+Space)",
                    Visible = true
                };
                string icoPath = System.IO.Path.Combine(_assetsDir, "tray_icon.ico");
                _trayIcon.Icon = File.Exists(icoPath) ? new Drawing.Icon(icoPath) : Drawing.SystemIcons.Application;
            }
            catch
            {
                _trayIcon = null;
                return;
            }

            _trayIcon.MouseUp += (s, e) =>
            {
                if (e.Button == WinForms.MouseButtons.Right)
                {
                    var pt = WinForms.Control.MousePosition;
                    Dispatcher.BeginInvoke((Action)(() => ShowTrayMenu(pt)));
                }
            };

            _trayIcon.MouseClick += (s, e) =>
            {
                if (e.Button == WinForms.MouseButtons.Left)
                {
                    Dispatcher.BeginInvoke((Action)(() =>
                    {
                        if (_trayMenuWin != null && _trayMenuWin.IsVisible) _trayMenuWin.Hide();
                        TogglePalette();
                    }));
                }
            };
        }

        private void UpdateMenuCheckmarks()
        {
            if (_paletteWin != null && _paletteWin.IsVisible)
            {
                _paletteWin.RebuildContent();
            }
        }

        internal PackImportResult ImportPackPath(string sourcePath, bool showDialog)
        {
            var res = PackManager.ImportPack(sourcePath, _userPacksDir);
            if (res == null) return null;
            if (!res.Success)
            {
                if (showDialog) MessageBox.Show(res.Message, "导入皮肤包失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                return res;
            }
            ReloadAllPacks(showToast: false);
            if (res.PackType == "cat")
            {
                SwitchCatPack(res.PackId);
            }
            else if (res.PackType == "keyboard")
            {
                var kb = _packLib.FindKeyboard(res.PackId);
                if (kb != null) ApplyKeyboardPack(kb, saveSetting: true);
            }
            else if (res.PackType == "mouse")
            {
                var ms = _packLib.FindMouse(res.PackId);
                if (ms != null) ApplyMousePack(ms, saveSetting: true);
            }
            if (showDialog) MessageBox.Show(res.Message, "导入成功", MessageBoxButton.OK, MessageBoxImage.Information);
            return res;
        }

        internal string ReloadAllPacks(bool showToast)
        {
            var fresh = PackManager.LoadAll(_packsDir, _userPacksDir);
            if (fresh.Cats.Count == 0)
            {
                string err = "刷新失败：packs/cats/ 下未找到有效猫咪皮肤。";
                if (showToast) MessageBox.Show(err, "热重载提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return err;
            }
            _packLib = fresh;
            if (_gacha != null) _gacha.ReloadPool();
            var cat = _packLib.FindCat(_settings.CatBreed);
            var kb = _packLib.FindKeyboard(_settings.KeyboardSkin);
            var ms = _packLib.FindMouse(_settings.MouseSkin);
            if (kb != null) ApplyKeyboardPack(kb, saveSetting: false);
            if (ms != null) ApplyMousePack(ms, saveSetting: false);
            if (cat != null && !_switchActive) ApplyCatPack(cat, saveSetting: false);
            string msg = string.Format("热重载完成！猫咪 {0} 只 · 键盘 {1} 套 · 鼠标 {2} 款",
                _packLib.Cats.Count, _packLib.Keyboards.Count, _packLib.Mice.Count);
            if (showToast) MessageBox.Show(msg, "皮肤热重载", MessageBoxButton.OK, MessageBoxImage.Information);
            return msg;
        }

        internal void ReloadAllPacksAndActivateCat(string catId)
        {
            ReloadAllPacks(showToast: false);
            var target = _packLib.FindCat(catId);
            if (target != null)
            {
                ApplyCatPack(target, saveSetting: true);
            }
            RefreshPaletteIfVisible();
        }

        internal bool DeleteCustomCatPack(string catId, out string message)
        {
            if (string.IsNullOrEmpty(catId)
                || string.Equals(catId, "agou", StringComparison.OrdinalIgnoreCase)
                || string.Equals(catId, "chenpi", StringComparison.OrdinalIgnoreCase)
                || string.Equals(catId, "kafei", StringComparison.OrdinalIgnoreCase))
            {
                message = "内置猫咪（阿狗 / 陈皮 / 咖啡）受保护，不能删除";
                return false;
            }
            var target = _packLib.FindCat(catId);
            if (target == null || string.IsNullOrEmpty(target.DirPath))
            {
                message = "未找到该猫咪皮肤：" + catId;
                return false;
            }
            try
            {
                string userCatsRoot = System.IO.Path.GetFullPath(System.IO.Path.Combine(_userPacksDir, "cats"));
                string builtinCatsRoot = System.IO.Path.GetFullPath(System.IO.Path.Combine(_packsDir, "cats"));
                string targetFull = System.IO.Path.GetFullPath(target.DirPath);
                bool insideUser = targetFull.StartsWith(userCatsRoot + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
                bool insideBuiltin = targetFull.StartsWith(builtinCatsRoot + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
                if (!insideUser && !insideBuiltin)
                {
                    message = "皮肤路径异常，已取消删除";
                    return false;
                }

                // If deleting the currently active cat, gracefully switch back to agou (or another remaining cat) first
                if (string.Equals(_settings.CatBreed, target.Id, StringComparison.OrdinalIgnoreCase))
                {
                    CatPack fallback = _packLib.FindCat("agou");
                    if (fallback == null || string.Equals(fallback.Id, target.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        for (int i = 0; i < _packLib.Cats.Count; i++)
                        {
                            if (!string.Equals(_packLib.Cats[i].Id, target.Id, StringComparison.OrdinalIgnoreCase))
                            {
                                fallback = _packLib.Cats[i];
                                break;
                            }
                        }
                    }
                    if (fallback != null)
                    {
                        ApplyCatPack(fallback, saveSetting: true);
                    }
                }

                if (Directory.Exists(targetFull))
                {
                    Directory.Delete(targetFull, true);
                }
                ReloadAllPacks(showToast: false);
                message = "已删除自定义猫咪皮肤：" + target.Name;
                return true;
            }
            catch (Exception ex)
            {
                message = "删除失败：" + ex.Message;
                return false;
            }
        }

        private void OnWindowMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (_dodgeHome.HasValue) return;
            _isDragging = true;
            _dragMoved = false;
            _dragStartMouse = PointToScreen(e.GetPosition(this));
            _dragStartLeft = Left;
            _dragStartTop = Top;
            _dragLastLeft = Left;
            _dragLastTop = Top;
            _dragVelX = 0.0;
            _dragVelY = 0.0;
            CaptureMouse();
        }

        private void OnWindowMouseMove(object sender, MouseEventArgs e)
        {
            var pos = e.GetPosition(_rootCanvas);

            if (_isDragging && e.LeftButton == MouseButtonState.Pressed)
            {
                var cur = PointToScreen(e.GetPosition(this));
                double dx = cur.X - _dragStartMouse.X;
                double dy = cur.Y - _dragStartMouse.Y;
                if (Math.Abs(dx) > 4 || Math.Abs(dy) > 4)
                {
                    if (!_dragMoved)
                    {
                        MarkUserActivity(forceWake: true);
                        _mouseActive = false;
                        _petTimer = 0;
                    }
                    _dragMoved = true;
                    Left = _dragStartLeft + dx;
                    Top = _dragStartTop + dy;
                }
                return;
            }

            // Gentle head-rubbing detection over cat's head/ears
            if (pos.X > 130 && pos.X < 510 && pos.Y > 40 && pos.Y < 320)
            {
                if (_lastHeadHoverPos.X > -100)
                {
                    double dist = Math.Sqrt(Math.Pow(pos.X - _lastHeadHoverPos.X, 2) + Math.Pow(pos.Y - _lastHeadHoverPos.Y, 2));
                    if (dist < 70) _rubDistance += dist;
                    if (_rubDistance > 165)
                    {
                        _rubDistance = 0;
                        TriggerPet(playSound: _petTimer <= 0.1);
                    }
                }
                _lastHeadHoverPos = pos;
            }
            else
            {
                _lastHeadHoverPos = new Point(-999, -999);
                _rubDistance = 0;
            }
        }

        private void OnWindowMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDragging) return;
            _isDragging = false;
            ReleaseMouseCapture();

            if (_dragMoved)
            {
                _dragBounceVel = 240.0; // Squishy plush landing bounce!
                _settings.Left = Left;
                _settings.Top = Top;
                _settings.Save();
            }
            else
            {
                var pos = e.GetPosition(_rootCanvas);
                if (pos.Y < 510)
                {
                    TriggerPet(true);
                }
            }
        }

        internal void TriggerPet(bool playSound)
        {
            if (!HasDesktopSurface && !_selfTest) return;
            MarkUserActivity(forceWake: true);
            if (_activeCat != null && _activeCat.HasPetClip) _activeCat.EnsurePetAnimLoaded();
            if (_petTimer <= 0.05) _petAnimElapsed = 0;
            _petTimer = 1.65;
            _mouseActive = false;
            SpawnHearts(3);
            if (playSound && _settings.InteractionSound && _sndPet != null)
            {
                try { _sndPet.Play(); } catch { }
            }
        }

        private void SpawnHearts(int count)
        {
            string[] glyphs = { "♥", "♥", "✦", "♡" };
            Color[] colors =
            {
                Color.FromRgb(245, 132, 156),
                Color.FromRgb(255, 158, 178),
                Color.FromRgb(250, 198, 108),
                Color.FromRgb(242, 118, 146)
            };
            for (int i = 0; i < count; i++)
            {
                var tb = new TextBlock
                {
                    Text = glyphs[_rng.Next(glyphs.Length)],
                    FontSize = 26 + _rng.Next(12),
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(colors[_rng.Next(colors.Length)]),
                    IsHitTestVisible = false
                };
                double x = 130 + _rng.NextDouble() * 380;
                double y = 26 + _rng.NextDouble() * 88;
                Canvas.SetLeft(tb, x);
                Canvas.SetTop(tb, y);
                _effectsCanvas.Children.Add(tb);
                _hearts.Add(new HeartParticle
                {
                    Visual = tb,
                    X = x,
                    Y = y,
                    Vx = (_rng.NextDouble() - 0.5) * 48,
                    Vy = -(62 + _rng.NextDouble() * 44),
                    Age = 0,
                    Duration = 0.85 + _rng.NextDouble() * 0.35
                });
            }
        }

        private void HandleGlobalKeyDown(int vkCode)
        {
            if (_settings.Paused) return;

            // True physical press vs OS key-repeat while holding the key down
            MarkUserActivity(forceWake: true);
            _eyeInputIdleTimer = 2.4;
            _eyeInputFromKeyboard = true;
            _idleGlanceActive = false;
            _idleGlanceDelay = 2.0 + _rng.NextDouble() * 2.6;
            bool isFirstPress = _heldVks.Add(vkCode);
            if (isFirstPress)
            {
                RecordGachaInput(isKey: true);
                if (_keyStats != null) _keyStats.RecordKeyPress(vkCode);
                _recentKeyTimes.Enqueue(_clock.Elapsed.TotalSeconds);
                if (_liveTailView != null && _liveTailView.HasTexture) _liveTailView.PulseTypingFlick(0.65);
                if (_headEarMesh != null && _headEarMesh.IsReady)
                {
                    KeyDef kd;
                    bool leftSide = _vkToKey.TryGetValue(vkCode, out kd) ? (kd.CenterX < 340.0) : (_rng.Next(2) == 0);
                    _headEarMesh.PulseAcousticKey(leftSide);
                }
            }

            if ((!HasDesktopSurface && !_selfTest) || _switchActive) return;
            _petTimer = 0;
            KeyDef key;
            bool mapped = _vkToKey.TryGetValue(vkCode, out key);
            if (!mapped)
            {
                key = _fallbackKey;
            }

            if (_settings.PrivacyMode)
            {
                if (isFirstPress)
                {
                    // Privacy mode: neutral soft alternating paw tap, no real key lit, no popup!
                    bool useLeft = (_rng.Next(2) == 0);
                    var paw = useLeft ? _leftPaw : _rightPaw;
                    paw.TargetX = useLeft ? (230 + _rng.Next(60)) : (350 + _rng.Next(60));
                    paw.TargetY = 568 + _rng.Next(20);
                    paw.ArcLift = 26.0;
                    paw.ActiveTimer = 0.18;

                    _typingEyeTimer = 0.90;
                    _typingEyeTargetX = paw.TargetX;
                    _typingEyeTargetY = paw.TargetY;
                }
            }
            else if (key != null)
            {
                // 1. Light up & keep THAT EXACT KEYCAP depressed!
                key.IsHeld = true;
                key.GlowLevel = 1.0;
                UpdateKeyVisual(key);

                // 2. Drive the closer paw onto that key (crisp strike on first press; steady hold on key-repeat!)
                bool useLeft = key.CenterX <= 355.0;
                if (useLeft) _mouseActive = false;

                var paw = useLeft ? _leftPaw : _rightPaw;
                paw.TargetX = key.CenterX;
                paw.TargetY = key.CenterY - 14.0;
                if (isFirstPress)
                {
                    paw.ArcLift = 28.0; // Crisp downward strike arc!
                    paw.ActiveTimer = 0.22;
                }
                else
                {
                    paw.ArcLift = 0.0; // Keep paw pressed down smoothly while holding!
                    paw.ActiveTimer = Math.Max(paw.ActiveTimer, 0.18);
                }

                // 3. Look directly DOWN at the typed/held key
                _typingEyeTimer = isFirstPress ? 0.90 : 0.65;
                _typingEyeTargetX = key.CenterX;
                _typingEyeTargetY = key.CenterY;

                // 4. Spawn popup ONLY on initial press; while held, that single popup lingers in place instead of spamming!
                if (isFirstPress)
                {
                    string popText;
                    if (!_vkPopupOverrides.TryGetValue(vkCode, out popText))
                    {
                        if (mapped)
                        {
                            popText = key.PopupLabel;
                        }
                        else
                        {
                            uint ch = MapVirtualKey((uint)vkCode, 2); // MAPVK_VK_TO_CHAR
                            char c = (char)(ch & 0xFFFF);
                            popText = (c >= 0x21 && c <= 0x7E) ? char.ToUpperInvariant(c).ToString() : "Key";
                        }
                    }
                    SpawnKeycapPopup(popText, key.CenterX, key.CenterY - 42.0, vkCode);
                }
            }

            if (isFirstPress && _settings.TypingSound)
            {
                if (_audioEngine != null)
                {
                    int audioVk = _settings.PrivacyMode ? 0x41 : vkCode;
                    double pan = (_settings.PrivacyMode || key == null) ? 0.0 : ((key.CenterX - 320.0) / 220.0);
                    _audioEngine.PlayKeyDown(audioVk, pan);
                }
                else if (_sndClack != null)
                {
                    try { _sndClack.Play(); } catch { }
                }
            }
        }

        private void HandleGlobalKeyUp(int vkCode)
        {
            MarkUserActivity();
            bool wasHeld = _heldVks.Remove(vkCode);
            KeyDef key;
            bool mapped = _vkToKey.TryGetValue(vkCode, out key);
            if (mapped)
            {
                key.IsHeld = false;
            }
            if (wasHeld && !_settings.Paused && _settings.TypingSound && _settings.TypingKeyUpSound && _audioEngine != null)
            {
                int audioVk = _settings.PrivacyMode ? 0x41 : vkCode;
                double pan = (_settings.PrivacyMode || !mapped || key == null) ? 0.0 : ((key.CenterX - 320.0) / 220.0);
                _audioEngine.PlayKeyUp(audioVk, pan);
            }
            // Release any lingering held keycap bubble so it smoothly floats up and fades out
            for (int i = 0; i < _popups.Count; i++)
            {
                var p = _popups[i];
                if (p.IsHeld && p.VkCode == vkCode)
                {
                    p.IsHeld = false;
                    if (p.HoldElapsed > 0.20)
                    {
                        p.Duration = 0.72;
                        p.Age = Math.Max(p.Age, p.Duration * 0.42);
                    }
                }
            }
        }

        private void UpdateKeyVisual(KeyDef k, bool force = false)
        {
            if (k.Visual == null) return;
            if (!force && k.LastRenderedGlow >= 0.0
                && Math.Abs(k.GlowLevel - k.LastRenderedGlow) < 0.002
                && (k.GlowLevel > 0.05) == (k.LastRenderedGlow > 0.05))
            {
                return;
            }
            k.LastRenderedGlow = k.GlowLevel;
            if (k.GlowLevel > 0.05)
            {
                k.Visual.Background = _keyLitBg;
                k.Visual.BorderBrush = _keyLitBorder;
                k.Visual.BorderThickness = new Thickness(1.6, 1.6, 1.6, 1.2);
                k.Visual.Effect = _keyGlowEffect;
                if (k.LabelText != null) k.LabelText.Foreground = _keyLitTextBrush;
                Panel.SetZIndex(k.Visual, 10);
                Canvas.SetTop(k.Visual, k.BaseTop + 1.8 * k.GlowLevel);
            }
            else
            {
                k.Visual.Background = k.IsAccent ? _keyAccentBg : _keyNormalBg;
                k.Visual.BorderBrush = k.IsAccent ? _keyAccentBorder : _keyNormalBorder;
                k.Visual.BorderThickness = new Thickness(0.9, 0.9, 0.9, 2.2);
                k.Visual.Effect = null;
                if (k.LabelText != null) k.LabelText.Foreground = k.IsAccent ? _keyAccentTextBrush : _keyTextBrush;
                Panel.SetZIndex(k.Visual, 1);
                Canvas.SetTop(k.Visual, k.BaseTop);
            }
        }

        private void SpawnKeycapPopup(string label, double centerX, double startY, int vkCode)
        {
            // Remove any stale duplicate held popup for the same key first
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                if (_popups[i].IsHeld && _popups[i].VkCode == vkCode)
                {
                    _effectsCanvas.Children.Remove(_popups[i].Visual);
                    _popups.RemoveAt(i);
                }
            }
            while (_popups.Count >= 8)
            {
                _effectsCanvas.Children.Remove(_popups[0].Visual);
                _popups.RemoveAt(0);
            }

            var tb = new TextBlock
            {
                Text = label,
                FontFamily = PopupFont,
                FontSize = label.Length > 2 ? 20 : 24,
                FontWeight = FontWeights.Bold,
                Foreground = _popupText,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var border = new Border
            {
                Background = _popupBg,
                BorderBrush = _popupBorder,
                BorderThickness = new Thickness(2.4, 2.4, 2.4, 5.2),
                CornerRadius = new CornerRadius(11),
                MinWidth = 48,
                Height = 46,
                Padding = new Thickness(11, 0, 11, 0),
                Child = tb,
                Effect = PopupShadow
            };
            border.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double bw = Math.Max(48, border.DesiredSize.Width);
            double x = Math.Max(20, Math.Min(LogicalW - bw - 20, centerX - bw * 0.5));
            Canvas.SetLeft(border, x);
            Canvas.SetTop(border, startY);
            _effectsCanvas.Children.Add(border);

            _popups.Add(new KeycapPopup
            {
                Visual = border,
                VkCode = vkCode,
                IsHeld = true,
                HoldElapsed = 0,
                X = x,
                Y = startY,
                Age = 0
            });
        }

        private void HandleGlobalMouseEvent(int msg, int screenX, int screenY, bool recordMoveStats = true)
        {
            if (_settings.Paused)
            {
                _hasLastScreenCursor = false;
                return;
            }

            if (msg == WM_MOUSEMOVE)
            {
                _eyeInputIdleTimer = 2.4;
                _eyeInputFromKeyboard = false;
                _idleGlanceActive = false;
                double nowSec = _clock.Elapsed.TotalSeconds;
                if (recordMoveStats && _hasLastScreenCursor && _keyStats != null)
                {
                    int dx = screenX - _lastScreenCursorX;
                    int dy = screenY - _lastScreenCursorY;
                    double dtMove = nowSec - _lastScreenMoveTime;
                    // Ignore teleport jumps after lock-screen / UAC / long gap
                    bool isTeleport = (dtMove > 1.5 && (dx * dx + dy * dy) > 360000);
                    if (!isTeleport)
                    {
                        _keyStats.RecordScreenMove(dx, dy);
                    }
                }
                _hasLastScreenCursor = true;
                _lastScreenCursorX = screenX;
                _lastScreenCursorY = screenY;
                _lastScreenMoveTime = nowSec;
            }

            else if (msg == WM_LBUTTONDOWN || msg == WM_RBUTTONDOWN)
            {
                _eyeInputIdleTimer = 2.4;
                _eyeInputFromKeyboard = false;
                _idleGlanceActive = false;
                RecordGachaInput(isKey: false);
                if (_settings.MouseClickSound && _audioEngine != null)
                {
                    _audioEngine.PlayMouseClick(isRightButton: (msg == WM_RBUTTONDOWN), isUp: false);
                }
            }
            else if (msg == WM_LBUTTONUP || msg == WM_RBUTTONUP)
            {
                if (_settings.MouseClickSound && _settings.TypingKeyUpSound && _audioEngine != null)
                {
                    _audioEngine.PlayMouseClick(isRightButton: (msg == WM_RBUTTONUP), isUp: true);
                }
                return;
            }

            if ((!HasDesktopSurface && !_selfTest) || _switchActive || _isDragging) return;
            MarkUserActivity();

            double sw = Math.Max(1, SystemParameters.PrimaryScreenWidth);
            double sh = Math.Max(1, SystemParameters.PrimaryScreenHeight);
            double nx = Math.Max(0.0, Math.Min(1.0, screenX / sw));
            double ny = Math.Max(0.0, Math.Min(1.0, screenY / sh));

            // Map real desktop mouse movement using active MousePack's pad center & travel range!
            _mouseTargetX = _mousePadCenterX + (nx - 0.5) * _mousePadRangeX;
            _mouseTargetY = _mousePadCenterY + (ny - 0.5) * _mousePadRangeY;

            if (msg == WM_MOUSEMOVE)
            {
                if (_leftPaw.ActiveTimer <= 0 && _rightPaw.ActiveTimer <= 0 && _petTimer <= 0)
                {
                    _mouseActive = true;
                    _mouseIdleTimer = 1.4;
                    if (_typingEyeTimer < 0.45) _typingEyeTimer = 0;
                }
            }
            else if (msg == WM_LBUTTONDOWN)
            {
                if (_petTimer <= 0)
                {
                    _mouseActive = true;
                    _mouseIdleTimer = 1.5;
                    _mouseClickTap = 8.0;
                    _mouseLeftClickGlow = 1.0;
                    _typingEyeTimer = 0;
                }
            }
            else if (msg == WM_RBUTTONDOWN)
            {
                if (_petTimer <= 0)
                {
                    _mouseActive = true;
                    _mouseIdleTimer = 1.5;
                    _mouseClickTap = 8.0;
                    _mouseRightClickGlow = 1.0;
                    _typingEyeTimer = 0;
                }
            }
        }

        private void UpdateLiveEyeTarget(double dt)
        {
            if (_forceTestEyeLook) return;

            if (_eyeInputIdleTimer > 0)
            {
                _eyeInputIdleTimer = Math.Max(0, _eyeInputIdleTimer - dt);
                if (_eyeInputFromKeyboard)
                {
                    _typingEyeTimer = Math.Max(0, _typingEyeTimer - dt);
                    SetEyeTargetFromPoint(_typingEyeTargetX, _typingEyeTargetY);
                }
                else
                {
                    POINT pt;
                    if (GetCursorPos(out pt)) SetEyeTargetAtScreenPoint(pt.x, pt.y);
                }
                _idleGlanceActive = false;
                return;
            }

            _eyeTargetX = 0;
            _eyeTargetY = 0;
            if (_idleGlanceActive)
            {
                _idleGlanceTimer -= dt;
                if (_idleGlanceTimer <= 0)
                {
                    _idleGlanceActive = false;
                    _idleGlanceDelay = 2.0 + _rng.NextDouble() * 2.6;
                }
                else
                {
                    _eyeTargetX = _idleGlanceX;
                    _eyeTargetY = _idleGlanceY;
                }
            }
            else
            {
                _idleGlanceDelay -= dt;
                if (_idleGlanceDelay <= 0)
                {
                    POINT pt;
                    if (_rng.NextDouble() < 0.30 && GetCursorPos(out pt))
                    {
                        SetEyeTargetAtScreenPoint(pt.x, pt.y);
                        _idleGlanceX = _eyeTargetX;
                        _idleGlanceY = _eyeTargetY;
                    }
                    else
                    {
                        double angle = _rng.NextDouble() * Math.PI * 2.0;
                        double radius = 0.28 + _rng.NextDouble() * 0.58;
                        _idleGlanceX = Math.Cos(angle) * _eyeMaxLookX * radius;
                        _idleGlanceY = Math.Sin(angle) * _eyeMaxLookY * radius;
                    }
                    _idleGlanceTimer = 0.55 + _rng.NextDouble() * 0.45;
                    _idleGlanceActive = true;
                    _eyeTargetX = _idleGlanceX;
                    _eyeTargetY = _idleGlanceY;
                }
            }
        }

        private void SetEyeTargetFromPoint(double targetX, double targetY)
        {
            double dx = targetX - 320.0;
            double dy = targetY - _activeEyeCy;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist < 1.0) { _eyeTargetX = 0; _eyeTargetY = 0; return; }
            double strength = Math.Min(1.0, dist / 340.0);
            _eyeTargetX = dx / dist * strength * _eyeMaxLookX;
            _eyeTargetY = dy / dist * strength * _eyeMaxLookY;
        }

        private void SetEyeTargetAtScreenPoint(int screenX, int screenY)
        {
            double effScale = BaseRenderScale * _settings.Scale;
            double catEyeScreenX = Left + 320.0 * effScale;
            double catEyeScreenY = Top + _activeEyeCy * effScale;
            double dx = screenX - catEyeScreenX;
            double dy = screenY - catEyeScreenY;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist < 1.0) { _eyeTargetX = 0; _eyeTargetY = 0; return; }
            double strength = Math.Min(1.0, dist / 340.0);
            _eyeTargetX = dx / dist * strength * _eyeMaxLookX;
            _eyeTargetY = dy / dist * strength * _eyeMaxLookY;
        }
        private void OnTick(object sender, EventArgs e)
        {
            double now = _clock.Elapsed.TotalSeconds;
            double elapsed = _lastTime > 0 ? now - _lastTime : 0.016;
            _lastTime = now;
            TickDataServices(elapsed);

            PollFullscreen(elapsed);
            if (_settings.BackgroundMode && !_selfTest) return;
            if (_fullscreenHidden) return;
            if (_settings.DodgeMode) PollDodge(now);
            if (_dodgeHidden) return;

            double dt = Math.Min(0.05, elapsed);
            if (_switchActive)
            {
                UpdateSwitchTransition(dt);
                return;
            }

            // 1. Input gaze, idle reset, and occasional random glance
            UpdateLiveEyeTarget(dt);
            double eyeSpeed = (_eyeInputIdleTimer > 0 && _eyeInputFromKeyboard) ? 20.0 : 14.0;
            double eyeLerp = 1.0 - Math.Exp(-eyeSpeed * dt);
            _eyeLookX += (_eyeTargetX - _eyeLookX) * eyeLerp;
            _eyeLookY += (_eyeTargetY - _eyeLookY) * eyeLerp;
            if (_leftPupilOffset != null)
            {
                _leftPupilOffset.X = _eyeLookX;
                _leftPupilOffset.Y = _eyeLookY;
            }
            if (_rightPupilOffset != null)
            {
                _rightPupilOffset.X = _eyeLookX;
                _rightPupilOffset.Y = _eyeLookY;
            }

            // 2. Smoothly glide the desk wireless mouse sprite!
            double mouseLerp = 1.0 - Math.Exp(-18.0 * dt);
            _mousePosX += (_mouseTargetX - _mousePosX) * mouseLerp;
            _mousePosY += (_mouseTargetY - _mousePosY) * mouseLerp;
            PositionMouseVisual(_mousePosX, _mousePosY);

            if (_mouseLeftClickGlow > 0.01)
            {
                _mouseLeftClickGlow = Math.Max(0, _mouseLeftClickGlow - dt * 5.5);
                _mouseLeftGlow.Opacity = _mouseLeftClickGlow;
            }
            if (_mouseRightClickGlow > 0.01)
            {
                _mouseRightClickGlow = Math.Max(0, _mouseRightClickGlow - dt * 5.5);
                _mouseRightGlow.Opacity = _mouseRightClickGlow;
            }

            // 3. Mouse active timer & click tap
            if (_mouseActive)
            {
                _mouseIdleTimer -= dt;
                if (_mouseIdleTimer <= 0) _mouseActive = false;
            }
            _mouseClickTap *= Math.Pow(0.0002, dt);

            // 4. Update articulated IK Left & Right paws!
            UpdatePawRig(_leftPaw, dt, followMouse: _mouseActive && _leftPaw.ActiveTimer <= 0 && _petTimer <= 0);
            UpdatePawRig(_rightPaw, dt, followMouse: false);

            // 5. Decay individual glowing keycaps smoothly!
            for (int i = 0; i < _allKeys.Count; i++)
            {
                var k = _allKeys[i];
                if (k.IsHeld)
                {
                    k.GlowLevel = 1.0;
                    UpdateKeyVisual(k);
                }
                else if (k.GlowLevel > 0)
                {
                    k.GlowLevel = Math.Max(0, k.GlowLevel - dt * 5.2);
                    UpdateKeyVisual(k);
                }
            }

            // 5.5. Probabilistic Idle Sleep State Machine:
            // Awake -> random dice roll every few seconds (can hit after 1.5~3s OR miss indefinitely!)
            // Drowsy -> sits with closed eyes nodding off for 6~14s -> Sleeping
            // Sleeping -> 50% chance wakes itself up after 20~65s, 50% stays asleep until woken by mouse/keyboard!
            if (_manualSleepGrace > 0.0)
                _manualSleepGrace = Math.Max(0.0, _manualSleepGrace - dt);

            bool canAutoSleep = !_selfTest && _settings.IdleSleep && !_settings.Paused && !_isDragging
                && _petTimer <= 0 && !_mouseActive && _leftPaw.ActiveTimer <= 0 && _rightPaw.ActiveTimer <= 0
                && _heldVks.Count == 0 && !_switchActive;

            if (_manualSleep)
            {
                _sleepPhase = IdleSleepPhase.Sleeping;
                _sleepPhaseElapsed += dt;
            }
            else if (!canAutoSleep)
            {
                _sleepPhase = IdleSleepPhase.Awake;
                _sleepPhaseElapsed = 0.0;
                if (_drowsyCheckTimer < 1.5) ResetDrowsyCheck(1.5, 3.0);
            }
            else
            {
                if (_sleepPhase == IdleSleepPhase.Awake)
                {
                    _drowsyCheckTimer -= dt;
                    if (_drowsyCheckTimer <= 0.0)
                    {
                        if (_rng.NextDouble() < DrowsyRollChance)
                            EnterDrowsyState();
                        else
                            ResetDrowsyCheck(2.5, 4.0);
                    }
                }
                else if (_sleepPhase == IdleSleepPhase.Drowsy)
                {
                    _sleepPhaseElapsed += dt;
                    if (_sleepPhaseElapsed >= _drowsyDurationSec)
                        EnterDeepSleepState(allowSelfWake: true);
                }
                else if (_sleepPhase == IdleSleepPhase.Sleeping)
                {
                    _sleepPhaseElapsed += dt;
                    if (_sleepPhaseElapsed >= _selfWakeDurationSec)
                    {
                        // Natural self-wake after a cozy nap!
                        _sleepPhase = IdleSleepPhase.Awake;
                        _sleepPhaseElapsed = 0.0;
                        ResetDrowsyCheck(8.0, 20.0);
                    }
                }
            }

            bool wantSleep = _manualSleep || (_sleepPhase == IdleSleepPhase.Sleeping);
            double drowsyWeight = 0.0;

            if (!wantSleep && _sleepPhase == IdleSleepPhase.Drowsy)
            {
                double drowsyElapsed = _sleepPhaseElapsed;
                double dp = Math.Max(0.0, Math.Min(1.0, drowsyElapsed / Math.Max(0.1, _drowsyDurationSec)));
                drowsyWeight = Math.Min(1.0, drowsyElapsed / 1.4);
                _drowsyEyesClosed = true; // Closes eyes and sits super sleepy until lying down!

                double targetNodY, targetTilt;
                if (dp < 0.32)
                {
                    // Slow first sleepy droop
                    double u = dp / 0.32;
                    double ease = u * u * (3.0 - 2.0 * u);
                    targetNodY = 22.0 * ease;
                    targetTilt = 4.5 * ease;
                }
                else if (dp < 0.44)
                {
                    // Gentle sleepy head-bob recovery (still eyes closed!)
                    double u = (dp - 0.32) / 0.12;
                    double ease = u * u * (3.0 - 2.0 * u);
                    targetNodY = 22.0 - 9.0 * ease;
                    targetTilt = 4.5 - 1.7 * ease;
                }
                else if (dp < 0.75)
                {
                    // Heavier second sleepy droop
                    double u = (dp - 0.44) / 0.31;
                    double ease = u * u * (3.0 - 2.0 * u);
                    targetNodY = 13.0 + 17.0 * ease;
                    targetTilt = 2.8 + 3.4 * ease;
                }
                else if (dp < 0.85)
                {
                    // One tiny drowsy bob before giving in
                    double u = (dp - 0.75) / 0.10;
                    double ease = u * u * (3.0 - 2.0 * u);
                    targetNodY = 30.0 - 8.0 * ease;
                    targetTilt = 6.2 - 1.4 * ease;
                }
                else
                {
                    // Smoothly sinks deeper right into the 25s lie-down transition!
                    double u = (dp - 0.85) / 0.15;
                    double ease = u * u * (3.0 - 2.0 * u);
                    targetNodY = 22.0 + 14.0 * ease;
                    targetTilt = 4.8 + 2.2 * ease;
                }
                double sway = Math.Sin(drowsyElapsed * 1.35) * 1.15 * drowsyWeight;
                double nodLerp = 1.0 - Math.Exp(-7.5 * dt);
                _drowsyNodY += (targetNodY - _drowsyNodY) * nodLerp;
                _drowsyTilt += ((targetTilt + sway) - _drowsyTilt) * nodLerp;
            }
            else if (!wantSleep)
            {
                // Waking up: smoothly lift drowsy head back upright
                double dDecay = 1.0 - Math.Exp(-10.0 * dt);
                _drowsyNodY += (0.0 - _drowsyNodY) * dDecay;
                _drowsyTilt += (0.0 - _drowsyTilt) * dDecay;
                _drowsyEyesClosed = false;
            }
            else
            {
                // Entering/staying in full lying-down sleep: keep eyes closed & let (1 - sCurve) blend out drowsy offset monotonically!
                _drowsyEyesClosed = true;
            }

            double sleepTarget = wantSleep ? 1.0 : 0.0;
            double sleepSpeed = wantSleep ? 2.4 : 9.5; // Gentle ~1.5s curl-down, snappy 0.35s smooth wake-up!
            _sleepBlend += (sleepTarget - _sleepBlend) * (1.0 - Math.Exp(-sleepSpeed * dt));
            if (Math.Abs(_sleepBlend - sleepTarget) < 0.002) _sleepBlend = sleepTarget;
            double sCurve = _sleepBlend * _sleepBlend * (3.0 - 2.0 * _sleepBlend);
            double breathRate = 2.4 - 0.65 * drowsyWeight * (1.0 - sCurve) - 1.15 * sCurve;
            _sleepBreathPhase += dt * breathRate;

            if (sCurve > 0.72 && wantSleep)
            {
                _zzzSpawnCooldown -= dt;
                if (_zzzSpawnCooldown <= 0.0)
                {
                    SpawnSleepZzz();
                    _zzzSpawnCooldown = 1.05 + _rng.NextDouble() * 0.45;
                }
            }
            else
            {
                _zzzSpawnCooldown = 0.45;
            }

            // 6. Petting & blinking state
            if (_petTimer > 0)
            {
                _petTimer -= dt;
                _petAnimElapsed += dt;
                _heartSpawnCooldown -= dt;
                if (_heartSpawnCooldown <= 0 && _petTimer > 0.3)
                {
                    SpawnHearts(1);
                    _heartSpawnCooldown = 0.32;
                }
            }
            else
            {
                _petAnimElapsed = 0;
            }

            if (_petTimer <= 0)
            {
                if (_isBlinking)
                {
                    _blinkTimer -= dt;
                    if (_blinkTimer <= 0)
                    {
                        _isBlinking = false;
                        _nextBlinkIn = (_rng.NextDouble() < 0.22) ? 0.16 : (3.0 + _rng.NextDouble() * 3.5);
                    }
                }
                else
                {
                    _nextBlinkIn -= dt;
                    if (_nextBlinkIn <= 0)
                    {
                        _isBlinking = true;
                        _blinkTimer = 0.135;
                    }
                }
            }
            else
            {
                _isBlinking = false;
            }

            // 7. Select head sprite / direct PET animation clip & toggle live eyes cleanly
            bool playingPetClip = (_petTimer > 0 && _activeCat != null && _activeCat.PetAnim != null);
            if (playingPetClip)
            {
                SetClipAnimFrame(_activeCat.PetAnim, _petAnimElapsed, 1.0);
                _backBodyImg.Opacity = 0.0;
                _armsLayer.Opacity = 0.0;
                _headGroup.Opacity = 0.0;
            }
            else
            {
                if (_clipAnimImg.Visibility == Visibility.Visible) _clipAnimImg.Visibility = Visibility.Collapsed;
                _backBodyImg.Opacity = 1.0;
                _armsLayer.Opacity = 1.0;
                _headGroup.Opacity = 1.0;
                bool hasBlink = (_activeCat != null && _activeCat.HasCustomBlink);
                bool hasHappy = (_activeCat != null && _activeCat.HasCustomHappy);
                int headExpr = 0; // 0=open, 1=blink, 2=happy
                if (_petTimer > 0)
                {
                    if (hasHappy)
                    {
                        headExpr = 2;
                        _headImg.Source = _imgHeadHappy;
                        _liveEyesLayer.Visibility = Visibility.Hidden;
                        _autoBlinkLayer.Visibility = Visibility.Collapsed;
                        _autoHappyLidLayer.Visibility = Visibility.Collapsed;
                        _autoHappyBlushLayer.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        _headImg.Source = _imgHeadOpen;
                        _liveEyesLayer.Visibility = Visibility.Hidden;
                        _autoBlinkLayer.Visibility = Visibility.Collapsed;
                        _autoHappyLidLayer.Visibility = Visibility.Visible;
                        _autoHappyBlushLayer.Visibility = Visibility.Visible;
                    }
                }
                else if (_isBlinking || _drowsyEyesClosed || _sleepBlend > 0.22)
                {
                    if (hasBlink)
                    {
                        headExpr = 1;
                        _headImg.Source = _imgHeadBlink;
                        _liveEyesLayer.Visibility = Visibility.Hidden;
                        _autoBlinkLayer.Visibility = Visibility.Collapsed;
                        _autoHappyLidLayer.Visibility = Visibility.Collapsed;
                        _autoHappyBlushLayer.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        _headImg.Source = _imgHeadOpen;
                        _liveEyesLayer.Visibility = Visibility.Hidden;
                        _autoBlinkLayer.Visibility = Visibility.Visible;
                        _autoHappyLidLayer.Visibility = Visibility.Collapsed;
                        _autoHappyBlushLayer.Visibility = Visibility.Collapsed;
                    }
                }
                else
                {
                    _headImg.Source = _imgHeadOpen;
                    _liveEyesLayer.Visibility = Visibility.Visible;
                    _autoBlinkLayer.Visibility = Visibility.Collapsed;
                    _autoHappyLidLayer.Visibility = Visibility.Collapsed;
                    _autoHappyBlushLayer.Visibility = Visibility.Collapsed;
                }

                // Update Typing Combo Focus (fast typing -> alert ears, slight pupil dilation, livelier tail & warm sparks!)
                while (_recentKeyTimes.Count > 0 && (now - _recentKeyTimes.Peek()) > 2.4)
                    _recentKeyTimes.Dequeue();
                double kps = _recentKeyTimes.Count / 2.4;
                double targetFocus = (_petTimer <= 0 && sCurve < 0.05 && !_drowsyEyesClosed && !_settings.Paused)
                    ? Math.Max(0.0, Math.Min(1.0, (kps - 3.5) / 4.0))
                    : 0.0;
                double focusRate = targetFocus > _comboFocusLevel ? 5.2 : 2.3;
                _comboFocusLevel += (targetFocus - _comboFocusLevel) * (1.0 - Math.Exp(-focusRate * dt));
                if (_comboFocusLevel < 0.005) _comboFocusLevel = 0.0;
                SetAllPupilScale(1.0 + _comboFocusLevel * 0.075 + _dragLiftBlend * 0.11);

                if (_comboFocusLevel > 0.62)
                {
                    _focusSparkCooldown -= dt;
                    if (_focusSparkCooldown <= 0.0)
                    {
                        SpawnFocusSpark();
                        _focusSparkCooldown = 0.42 + _rng.NextDouble() * 0.35;
                    }
                }
                else
                {
                    _focusSparkCooldown = 0.30;
                }

                // Step Live2D GPU Ear Mesh (single-ear twitches, airplane ears on scruff-lift/pet/sleep, alert perk on Combo Focus!)
                if (_headEarMesh != null && _headEarMesh.IsReady)
                {
                    _headEarMesh.SetExpression(headExpr);
                    _headEarMesh.Step(dt, _petTimer > 0, _sleepPhase == IdleSleepPhase.Drowsy, sCurve, _comboFocusLevel, _dragLiftBlend);
                    if (_headEarMesh.IsDeforming)
                    {
                        if (_headEarMesh.Visibility != Visibility.Visible) _headEarMesh.Visibility = Visibility.Visible;
                        if (_headImg.Opacity > 0.0) _headImg.Opacity = 0.0;
                    }
                    else
                    {
                        if (_headEarMesh.Visibility != Visibility.Collapsed) _headEarMesh.Visibility = Visibility.Collapsed;
                        if (_headImg.Opacity < 1.0) _headImg.Opacity = 1.0;
                    }
                }
            }

            // 7.5. Scruff-Lift & Damped Pendulum Drag Physics (cat lifts, stretches, swings with drag inertia & bounces on drop!)
            bool scruffActive = _isDragging && _dragMoved;
            double rawDragVx = 0.0, rawDragVy = 0.0;
            if (scruffActive)
            {
                double invDt = 1.0 / Math.Max(0.008, dt);
                rawDragVx = Math.Max(-2800.0, Math.Min(2800.0, (Left - _dragLastLeft) * invDt));
                rawDragVy = Math.Max(-2800.0, Math.Min(2800.0, (Top - _dragLastTop) * invDt));
            }
            _dragLastLeft = Left;
            _dragLastTop = Top;
            double dragVelLerp = 1.0 - Math.Exp(-(scruffActive ? 14.0 : 18.0) * dt);
            _dragVelX += (rawDragVx - _dragVelX) * dragVelLerp;
            _dragVelY += (rawDragVy - _dragVelY) * dragVelLerp;

            double liftRate = scruffActive ? 14.0 : 18.0;
            _dragLiftBlend += ((scruffActive ? 1.0 : 0.0) - _dragLiftBlend) * (1.0 - Math.Exp(-liftRate * dt));
            if (_dragLiftBlend < 0.002) _dragLiftBlend = 0.0;

            double swingTarget = scruffActive ? Math.Max(-17.0, Math.Min(17.0, _dragVelX * 0.014)) : 0.0;
            double swingAcc = (swingTarget - _dragSwingAngle) * 145.0 - _dragSwingVel * 14.0;
            _dragSwingVel += swingAcc * dt;
            _dragSwingAngle = Math.Max(-20.0, Math.Min(20.0, _dragSwingAngle + _dragSwingVel * dt));
            if (!scruffActive && Math.Abs(_dragSwingAngle) < 0.04 && Math.Abs(_dragSwingVel) < 0.2)
            {
                _dragSwingAngle = 0.0;
                _dragSwingVel = 0.0;
            }

            double bounceAcc = (0.0 - _dragBounceY) * 260.0 - _dragBounceVel * 17.5;
            _dragBounceVel += bounceAcc * dt;
            _dragBounceY = Math.Max(-22.0, Math.Min(28.0, _dragBounceY + _dragBounceVel * dt));
            if (Math.Abs(_dragBounceY) < 0.05 && Math.Abs(_dragBounceVel) < 0.25)
            {
                _dragBounceY = 0.0;
                _dragBounceVel = 0.0;
            }

            if (scruffActive && !_forceTestEyeLook)
            {
                _eyeTargetX = Math.Max(-_eyeMaxLookX, Math.Min(_eyeMaxLookX, _dragVelX * 0.006));
                _eyeTargetY = Math.Max(-_eyeMaxLookY, Math.Min(_eyeMaxLookY, -1.6 + _dragVelY * 0.004));
            }

            // If active cat has a dedicated hand-painted full-body scruff_hang.png, cross-fade seamlessly to it
            // and hide keyboard & mouse while dragging! Otherwise keep clean seated pendulum fallback.
            bool hasScruffSprite = _activeCat != null && _activeCat.HasScruffHang && _scruffHangImg != null;
            double dragVertStretch = scruffActive ? Math.Max(-0.035, Math.Min(0.05, -_dragVelY * 0.000028)) : 0.0;
            _scruffPendulumRotate.Angle = _dragSwingAngle * (1.0 - sCurve);
            _dragHipTrailX = 0.0;

            if (hasScruffSprite && _dragLiftBlend > 0.008)
            {
                double hangOp = Math.Max(0.0, Math.Min(1.0, _dragLiftBlend * 2.4));
                double seatedOp = Math.Max(0.0, Math.Min(1.0, 1.0 - _dragLiftBlend * 2.6));
                if (_scruffHangImg.Visibility != Visibility.Visible) _scruffHangImg.Visibility = Visibility.Visible;
                _scruffHangImg.Opacity = hangOp;
                if (_scruffBehindAccLayer != null)
                {
                    if (_scruffBehindAccLayer.Visibility != Visibility.Visible) _scruffBehindAccLayer.Visibility = Visibility.Visible;
                    _scruffBehindAccLayer.Opacity = hangOp;
                }
                if (_scruffFrontAccLayer != null)
                {
                    if (_scruffFrontAccLayer.Visibility != Visibility.Visible) _scruffFrontAccLayer.Visibility = Visibility.Visible;
                    _scruffFrontAccLayer.Opacity = hangOp;
                }
                if (_scruffTailView != null && _activeCat.HasScruffLiveTail && _scruffTailView.HasTexture)
                {
                    if (_scruffTailView.Visibility != Visibility.Visible) _scruffTailView.Visibility = Visibility.Visible;
                    _scruffTailView.Opacity = hangOp;
                    _scruffTailView.StepScruffHang(dt, now, _dragSwingAngle, _dragSwingVel);
                }
                _scruffHangScale.ScaleY = 1.0 + (0.035 + dragVertStretch) * _dragLiftBlend + Math.Sin(now * 4.2) * 0.008;
                _scruffHangScale.ScaleX = 1.0 - (0.025 + dragVertStretch * 0.4) * _dragLiftBlend;
                _scruffHangTranslate.Y = -6.0 * _dragLiftBlend + Math.Sin(now * 3.8) * 2.2 * _dragLiftBlend;

                _bodyClipHost.Opacity = seatedOp;
                _armsClipHost.Opacity = seatedOp;
                _headClipHost.Opacity = seatedOp;
                if (_bodyAccClipHost != null) _bodyAccClipHost.Opacity = seatedOp;
                if (_pawAccHost != null) _pawAccHost.Opacity = seatedOp;
                if (_keyboardLayer != null) { _keyboardLayer.Opacity = seatedOp; _keyboardLayer.IsHitTestVisible = seatedOp > 0.2; }
                if (_mouseLayer != null) _mouseLayer.Opacity = seatedOp;
            }
            else
            {
                if (_scruffHangImg != null && _scruffHangImg.Visibility != Visibility.Collapsed)
                {
                    _scruffHangImg.Opacity = 0.0;
                    _scruffHangImg.Visibility = Visibility.Collapsed;
                }
                if (_scruffBehindAccLayer != null && _scruffBehindAccLayer.Visibility != Visibility.Collapsed)
                {
                    _scruffBehindAccLayer.Opacity = 0.0;
                    _scruffBehindAccLayer.Visibility = Visibility.Collapsed;
                }
                if (_scruffFrontAccLayer != null && _scruffFrontAccLayer.Visibility != Visibility.Collapsed)
                {
                    _scruffFrontAccLayer.Opacity = 0.0;
                    _scruffFrontAccLayer.Visibility = Visibility.Collapsed;
                }
                if (_scruffTailView != null && _scruffTailView.Visibility != Visibility.Collapsed)
                {
                    _scruffTailView.Opacity = 0.0;
                    _scruffTailView.Visibility = Visibility.Collapsed;
                }
                if (_bodyClipHost.Opacity < 1.0) _bodyClipHost.Opacity = 1.0;
                if (_armsClipHost.Opacity < 1.0) _armsClipHost.Opacity = 1.0;
                if (_headClipHost.Opacity < 1.0) _headClipHost.Opacity = 1.0;
                if (_bodyAccClipHost != null && sCurve < 0.02 && _bodyAccClipHost.Opacity < 1.0) _bodyAccClipHost.Opacity = 1.0;
                if (_pawAccHost != null && _pawAccHost.Opacity < 1.0) _pawAccHost.Opacity = 1.0;
                if (_keyboardLayer != null && _keyboardLayer.Opacity < 1.0) { _keyboardLayer.Opacity = 1.0; _keyboardLayer.IsHitTestVisible = true; }
                if (_mouseLayer != null && _mouseLayer.Opacity < 1.0) _mouseLayer.Opacity = 1.0;
            }

            if (!_switchActive && _bodyClipHost != null && !ReferenceEquals(_bodyClipHost.Clip, RestingDeskBodyClip))
            {
                _bodyClipHost.Clip = RestingDeskBodyClip;
            }

            _dragLiftY = -14.0 * _dragLiftBlend + _dragBounceY * 0.22;
            double dragScaleY = 1.0 + (0.045 + dragVertStretch) * _dragLiftBlend - _dragBounceY * 0.0042;
            double dragScaleX = 1.0 - (0.038 + dragVertStretch * 0.5) * _dragLiftBlend + _dragBounceY * 0.0032;

            // 8. Unified Full-Body Lean + Organic Breathing (Clack-Clack style! Body leans over mouse/keys, KEYBOARD STAYS 100% STILL!)
            double reachTarget = (_mouseActive && _leftPaw.ActiveTimer <= 0 && _petTimer <= 0 && !scruffActive) ? 1.0 : 0.0;
            _mouseReachBlend += (reachTarget - _mouseReachBlend) * (1.0 - Math.Exp(-11.0 * dt));

            // Compute desired full-body lean from mouse holding AND/OR side-key tapping!
            double targetLeanAngle = 0.0;
            double targetLeanShiftX = 0.0;
            if (_petTimer <= 0 && !scruffActive)
            {
                if (_mouseReachBlend > 0.02)
                {
                    var arms = (_activeCat != null && _activeCat.Arms != null) ? _activeCat.Arms : new CatArmsConfig();
                    // Cat scoots & leans smoothly over the mouse using its CatPack's lean profile!
                    targetLeanAngle -= _mouseReachBlend * arms.MouseLeanAngle;
                    targetLeanShiftX -= _mouseReachBlend * arms.MouseLeanShiftX;
                }
                if (_leftPaw.ActiveTimer > 0)
                {
                    double side = (_leftPaw.TargetX - 270.0) / 140.0; // negative when reaching left
                    targetLeanAngle += Math.Max(-7.0, Math.Min(3.0, side * 7.0));
                    targetLeanShiftX += Math.Max(-14.0, Math.Min(6.0, side * 14.0));
                }
                if (_rightPaw.ActiveTimer > 0)
                {
                    double side = (_rightPaw.TargetX - 370.0) / 140.0; // positive when reaching right
                    targetLeanAngle += Math.Max(-3.0, Math.Min(7.5, side * 7.5));
                    targetLeanShiftX += Math.Max(-6.0, Math.Min(16.0, side * 16.0));
                }
            }
            double leanLerp = 1.0 - Math.Exp(-12.0 * dt);
            _bodyLeanAngle += (targetLeanAngle - _bodyLeanAngle) * leanLerp;
            _bodyLeanShiftX += (targetLeanShiftX - _bodyLeanShiftX) * leanLerp;

            double breathAmp = 0.011 + 0.017 * sCurve;
            double breath = Math.Sin(_sleepBreathPhase) * breathAmp;
            double loafScaleY = 1.0 - 0.36 * sCurve;
            double loafScaleX = 1.0 + 0.05 * sCurve;
            _bodyBreathScale.ScaleY = (loafScaleY + breath) * dragScaleY;
            _bodyBreathScale.ScaleX = (loafScaleX - breath * 0.30) * dragScaleX;
            _bodyLeanSkew.AngleX = -_bodyLeanAngle * (1.0 - sCurve);
            _bodyLeanRotate.Angle = 0.0;
            _bodyTranslate.X = _bodyLeanShiftX * (1.0 - sCurve);
            _bodyTranslate.Y = 14.0 * sCurve + _dragLiftY;

            double sleepDropY = Math.Max(118.0, 382.0 - _activeEyeCy);
            double comboGrooveY = Math.Sin(now * 14.0) * 2.2 * _comboFocusLevel * (1.0 - sCurve);
            double headTilt = _eyeLookX * 0.28 * (1.0 - sCurve) + _drowsyTilt * (1.0 - sCurve) + (_nextSleepTiltDeg + Math.Sin(_sleepBreathPhase) * 1.4) * sCurve;
            double headBobY = -breath * (160.0 * (1.0 - sCurve) + 210.0 * sCurve) + _drowsyNodY * (1.0 - sCurve) + sleepDropY * sCurve + comboGrooveY + _dragLiftY * 1.05;
            if (_petTimer > 0)
            {
                headTilt = Math.Sin(now * 11.0) * 3.0;
                headBobY += Math.Abs(Math.Sin(now * 7.0)) * -4.0;
            }
            _headRotate.Angle = headTilt;
            _headBodyLeanRotate.Angle = _bodyLeanAngle * (1.0 - sCurve);
            _headTranslate.X = _bodyLeanShiftX * (1.0 - sCurve) + 5.0 * sCurve;
            _headTranslate.Y = headBobY;
            ApplySleepManeMask(sCurve);

            // Refresh arm geometry & centered GPU-skinned live tail!
            UpdateArmGeometry(_leftPaw);
            UpdateArmGeometry(_rightPaw);
            if (_liveTailView != null && _liveTailView.HasTexture)
            {
                _liveTailView.Step(
                    dt, now,
                    isPetting: _petTimer > 0,
                    isDrowsy: _sleepPhase == IdleSleepPhase.Drowsy,
                    sleepCurve: sCurve,
                    bodyLeanX: _bodyLeanShiftX - _dragSwingAngle * 1.4,
                    bodyBreathY: -breath * 95.0 + _dragLiftY,
                    sleepBreathPhase: _sleepBreathPhase,
                    focusLevel: _comboFocusLevel);
            }

            // Gentle adaptive FPS: hold 60 FPS during any motion or sleep transition, ease to smooth 30 FPS when settled
            if (!_selfTest)
            {
                bool sleepTransitioning = (_sleepBlend > 0.01 && _sleepBlend < 0.99) || Math.Abs(_drowsyNodY) > 0.2;
                bool tailActive = _liveTailView != null && _liveTailView.HasTexture && (_sleepBlend < 0.99 || _liveTailView.IsActiveMotion);
                bool earActive = _headEarMesh != null && _headEarMesh.IsDeforming;
                bool dragMotion = _dragLiftBlend > 0.005 || Math.Abs(_dragSwingAngle) > 0.05 || Math.Abs(_dragBounceY) > 0.05;
                bool hasMotion =
                    sleepTransitioning || tailActive || earActive || dragMotion || _comboFocusLevel > 0.02 ||
                    _petTimer > 0 || _mouseActive || _popups.Count > 0 || _hearts.Count > 0 ||
                    _leftPaw.ActiveTimer > 0 || _rightPaw.ActiveTimer > 0 ||
                    _mouseLeftClickGlow > 0.01 || _mouseRightClickGlow > 0.01 ||
                    _zoomBadgeTimer > 0 || _heldVks.Count > 0 ||
                    Math.Abs(_bodyLeanAngle) > 0.08 || Math.Abs(_bodyLeanShiftX) > 0.08 ||
                    Math.Abs(_mousePosX - _mouseTargetX) > 0.1 || Math.Abs(_mousePosY - _mouseTargetY) > 0.1 ||
                    Math.Abs(_leftPaw.CurX - _leftPaw.TargetX) > 0.1 || Math.Abs(_leftPaw.CurY - _leftPaw.TargetY) > 0.1 ||
                    Math.Abs(_rightPaw.CurX - _rightPaw.TargetX) > 0.1 || Math.Abs(_rightPaw.CurY - _rightPaw.TargetY) > 0.1 ||
                    Math.Abs(_eyeLookX - _eyeTargetX) > 0.08 || Math.Abs(_eyeLookY - _eyeTargetY) > 0.08;
                bool wantIdle = !hasMotion && (now - _lastActivitySec >= 3.0 || _sleepBlend >= 0.99);
                if (wantIdle != _isIdleFps)
                {
                    _isIdleFps = wantIdle;
                    UpdateTimerInterval();
                }
            }

            // 9. Update floating keycap bubbles (long-pressed keys hover steadily until released!)
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                var p = _popups[i];
                if (p.IsHeld)
                {
                    p.HoldElapsed += dt;
                    double holdPeakAge = p.Duration * 0.28;
                    if (p.Age < holdPeakAge)
                    {
                        p.Age = Math.Min(holdPeakAge, p.Age + dt);
                    }
                    // Safety cap in case OS misses WM_KEYUP across UAC / lock screen
                    if (p.HoldElapsed >= 12.0)
                    {
                        p.IsHeld = false;
                        _heldVks.Remove(p.VkCode);
                    }
                }
                else
                {
                    p.Age += dt;
                }

                double t = p.Age / p.Duration;
                if (t >= 1.0)
                {
                    _effectsCanvas.Children.Remove(p.Visual);
                    _popups.RemoveAt(i);
                }
                else
                {
                    double easeOut = 1.0 - Math.Pow(1.0 - t, 3);
                    double hoverBob = p.IsHeld ? (Math.Sin(p.HoldElapsed * 6.0) * 2.2) : 0.0;
                    Canvas.SetTop(p.Visual, p.Y - easeOut * 95.0 + hoverBob);
                    p.Visual.Opacity = p.IsHeld
                        ? (t < 0.15 ? (t / 0.15) : 1.0)
                        : (t < 0.15 ? (t / 0.15) : (t > 0.65 ? (1.0 - (t - 0.65) / 0.35) : 1.0));
                }
            }

            // 10. Update floating hearts
            for (int i = _hearts.Count - 1; i >= 0; i--)
            {
                var h = _hearts[i];
                h.Age += dt;
                double t = h.Age / h.Duration;
                if (t >= 1.0)
                {
                    _effectsCanvas.Children.Remove(h.Visual);
                    _hearts.RemoveAt(i);
                }
                else
                {
                    h.X += h.Vx * dt;
                    h.Y += h.Vy * dt;
                    Canvas.SetLeft(h.Visual, h.X);
                    Canvas.SetTop(h.Visual, h.Y);
                    h.Visual.Opacity = t < 0.2 ? (t / 0.2) : (1.0 - t);
                }
            }

            // 10.5. Update floating Zzz sleep bubbles
            for (int i = _sleepZzz.Count - 1; i >= 0; i--)
            {
                var z = _sleepZzz[i];
                z.Age += dt;
                double t = z.Age / z.Duration;
                if (t >= 1.0)
                {
                    _effectsCanvas.Children.Remove(z.Visual);
                    _sleepZzz.RemoveAt(i);
                }
                else
                {
                    z.Y += z.Vy * dt;
                    double x = z.BaseX + z.DriftX * t + Math.Sin(z.Age * 2.6 + z.Phase) * 8.5;
                    double sc = 0.70 + t * 0.48;
                    z.Scale.ScaleX = sc;
                    z.Scale.ScaleY = sc;
                    Canvas.SetLeft(z.Visual, x);
                    Canvas.SetTop(z.Visual, z.Y);
                    z.Visual.Opacity = t < 0.18 ? (t / 0.18) * 0.94 : ((1.0 - t) / 0.82) * 0.94;
                }
            }

            // 11. Fade out Ctrl+Wheel zoom badge, hover launcher pill & blind-box bounce + auto-save!
            if (_zoomBadgeTimer > 0)
            {
                _zoomBadgeTimer -= dt;
                if (_zoomBadgeTimer <= 0)
                {
                    _zoomBadgeTimer = 0;
                    _zoomBadge.Opacity = 0;
                }
                else if (_zoomBadgeTimer < 0.30)
                {
                    _zoomBadge.Opacity = _zoomBadgeTimer / 0.30;
                }
            }
            double hoverTarget = (_petHovered && !_switchActive) ? 0.92 : 0.0;
            _panelHoverOpacity += (hoverTarget - _panelHoverOpacity) * (1.0 - Math.Exp(-14.0 * dt));
            if (_panelHoverOpacity < 0.01) _panelHoverOpacity = 0.0;
            _panelHoverBtn.Opacity = _panelHoverOpacity;
            _panelHoverBtn.IsHitTestVisible = (_panelHoverOpacity > 0.15);

            if (_boxNotifyPill.Visibility == Visibility.Visible)
                _boxNotifyBounce.Y = Math.Sin(now * 5.2) * -4.5;
        }

        private void TickDataServices(double elapsed)
        {
            if (_keyStats != null) _keyStats.TickAutoSave(elapsed);
            if (_gacha != null) _gacha.TickAutoSave(elapsed);
            if (_paletteWin == null || !_paletteWin.IsVisible) return;

            _gachaUiSyncAge += elapsed;
            if (_gachaUiSyncAge >= 0.35)
            {
                _gachaUiSyncAge = 0;
                _paletteWin.TickLiveGachaCounters();
            }
            _keyStatsUiSyncAge += elapsed;
            if (_keyStatsUiSyncAge >= 0.08)
            {
                _keyStatsUiSyncAge = 0;
                _paletteWin.TickLiveKeyStats();
            }
        }

        private void UpdatePawRig(PawRig rig, double dt, bool followMouse)
        {
            if (_dragLiftBlend > 0.02)
            {
                // Front paws tucked politely in front of chest above the dangling lower belly & hind legs!
                double nowSec = _clock.Elapsed.TotalSeconds;
                double wave = Math.Sin(nowSec * 9.0 + (rig.IsLeft ? 0.0 : 1.25)) * 5.0 * _dragLiftBlend;
                double tuckX = rig.IsLeft ? 18.0 : -18.0;
                double dangleX = rig.RestX + (tuckX - _dragSwingAngle * 0.85) * _dragLiftBlend + wave;
                double dangleY = rig.RestY - 38.0 * _dragLiftBlend + _dragBounceY * 0.25;
                rig.TargetX = dangleX;
                rig.TargetY = dangleY;
                rig.ArcLift *= Math.Pow(0.001, dt);
            }
            else if (followMouse)
            {
                // Grip the sliding wireless mouse naturally on its upper-center dome!
                rig.TargetX = _mousePosX + 6.0;
                rig.TargetY = _mousePosY - 10.0 + _mouseClickTap;
                rig.ArcLift *= Math.Pow(0.0005, dt);
            }
            else if (rig.ActiveTimer > 0)
            {
                rig.ActiveTimer -= dt;
                // Quick snap down onto the exact keycap!
                rig.ArcLift *= Math.Pow(0.00008, dt);
            }
            else
            {
                double sCurve = _sleepBlend * _sleepBlend * (3.0 - 2.0 * _sleepBlend);
                double sleepPawX = rig.IsLeft ? (320.0 - _pawWidth * 0.56) : (320.0 + _pawWidth * 0.56);
                double sleepPawY = rig.RestY - 2.0;
                rig.TargetX = rig.RestX + (sleepPawX - rig.RestX) * sCurve;
                rig.TargetY = rig.RestY + (sleepPawY - rig.RestY) * sCurve;
                rig.ArcLift *= Math.Pow(0.001, dt);
            }

            double speed = followMouse ? 24.0 : (rig.ActiveTimer > 0 ? 36.0 : 14.0);
            double lerp = 1.0 - Math.Exp(-speed * dt);
            rig.CurX += (rig.TargetX - rig.CurX) * lerp;
            rig.CurY += (rig.TargetY - rig.CurY) * lerp;
            UpdateArmGeometry(rig);
        }

        private void Cleanup()
        {
            if (_timer != null) _timer.Stop();
            if (_gacha != null) _gacha.SaveNow();
            if (_keyStats != null) _keyStats.SaveNow();
            if (_audioEngine != null)
            {
                try { _audioEngine.Dispose(); } catch { }
                _audioEngine = null;
            }
            if (_rawInput != null)
            {
                try { _rawInput.Dispose(); } catch { }
                _rawInput = null;
            }
            if (_quickMenuWin != null)
            {
                try { _quickMenuWin.ForceClose(); } catch { }
                _quickMenuWin = null;
            }
            if (_trayMenuWin != null)
            {
                try { _trayMenuWin.ForceClose(); } catch { }
                _trayMenuWin = null;
            }
            if (_paletteWin != null)
            {
                try { _paletteWin.ForceClose(); } catch { }
                _paletteWin = null;
            }
            if (_creatorWin != null)
            {
                try { _creatorWin.Close(); } catch { }
                _creatorWin = null;
            }
            UnregisterSystemEvents();
            UninstallHooks();
            if (_trayIcon != null)
            {
                var menu = _trayIcon.ContextMenuStrip;
                _trayIcon.ContextMenuStrip = null;
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                if (menu != null) menu.Dispose();
                _trayIcon = null;
            }
        }
    }

    // ===================== 60 FPS SPINE-2D / LIVE2D SKELETAL & SOFT-BODY MESH ENGINE =====================
    internal sealed class SpineSlice
    {
        public BitmapSource Img;
        public double W;
        public double H;
    }

    internal sealed class SpineBoneTex
    {
        public BitmapSource FullImg;
        public double W;
        public double H;
        public double Px;
        public double Py;
        public BitmapSource CapImg;
        public double CapY;
        public double CapH;
        public SpineSlice[] Slices;
        public double SliceStep;

        public static SpineBoneTex Load(string path, double px, double py, int sliceMode /* 0=none, 1=tail14, 2=leg10 */)
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();

            int pw = bmp.PixelWidth;
            int ph = bmp.PixelHeight;
            var bone = new SpineBoneTex
            {
                FullImg = bmp,
                W = pw,
                H = ph,
                Px = px,
                Py = py
            };

            if (sliceMode == 1)
            {
                // Tail: root at py, grows upward (0..py), 14 overlapping curved strips!
                int n = 14;
                int rootY = Math.Max(4, Math.Min(ph - 1, (int)Math.Round(py)));
                int belowH = ph - rootY;
                if (belowH > 1)
                {
                    int cy = Math.Max(0, rootY - 1);
                    int ch = Math.Min(ph - cy, belowH + 1);
                    var cap = new CroppedBitmap(bmp, new Int32Rect(0, cy, pw, ch));
                    cap.Freeze();
                    bone.CapImg = cap;
                    bone.CapY = -1.0;
                    bone.CapH = ch;
                }
                double sliceH = Math.Max(2.0, rootY / (double)n);
                bone.SliceStep = sliceH;
                bone.Slices = new SpineSlice[n];
                for (int i = 0; i < n; i++)
                {
                    int sy = Math.Max(0, (int)Math.Floor(rootY - (i + 1) * sliceH - 1.5));
                    int sh = Math.Max(1, Math.Min(ph - sy, (int)Math.Ceiling(sliceH + 3.0)));
                    var sl = new CroppedBitmap(bmp, new Int32Rect(0, sy, pw, sh));
                    sl.Freeze();
                    bone.Slices[i] = new SpineSlice { Img = sl, W = pw, H = sh };
                }
            }
            else if (sliceMode == 2)
            {
                // Leg: hip/shoulder at py, extends downward (py..ph), 10 overlapping knee-bending strips!
                int n = 10;
                int topY = Math.Max(2, Math.Min(ph - 6, (int)Math.Round(py)));
                if (topY > 1)
                {
                    int ch = Math.Min(ph, topY + 2);
                    var cap = new CroppedBitmap(bmp, new Int32Rect(0, 0, pw, ch));
                    cap.Freeze();
                    bone.CapImg = cap;
                    bone.CapY = -topY;
                    bone.CapH = ch;
                }
                double legLen = Math.Max(10.0, ph - topY);
                double sliceH = legLen / (double)n;
                bone.SliceStep = sliceH;
                bone.Slices = new SpineSlice[n];
                for (int i = 0; i < n; i++)
                {
                    int sy = Math.Max(0, Math.Min(ph - 2, (int)Math.Floor(topY + i * sliceH - 1.2)));
                    int sh = Math.Max(1, Math.Min(ph - sy, (int)Math.Ceiling(sliceH + 2.8)));
                    var sl = new CroppedBitmap(bmp, new Int32Rect(0, sy, pw, sh));
                    sl.Freeze();
                    bone.Slices[i] = new SpineSlice { Img = sl, W = pw, H = sh };
                }
            }
            return bone;
        }
    }

    internal sealed class SpineCatRig
    {
        public SpineBoneTex Tail, Torso, HeadCalm, HeadShock, LegBn, LegBf, LegFn, LegFf;
        public BitmapSource Pose0, Pose1, Pose6, Pose7;
        public double TailX, TailY, HeadX, HeadY;
        public double BnX, BnY, BfX, BfY, FnX, FnY, FfX, FfY;
        public double QuadScale, KeyScale;

        private static BitmapSource LoadPose(string dir, string name)
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(System.IO.Path.Combine(dir, name), UriKind.Absolute);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }

        public static SpineCatRig LoadAgou(string dir)
        {
            double tcx = 208.0, tcy = 210.0;
            return new SpineCatRig
            {
                Tail = SpineBoneTex.Load(System.IO.Path.Combine(dir, "agou_tail.png"), 62, 136, 1),
                Torso = SpineBoneTex.Load(System.IO.Path.Combine(dir, "agou_torso.png"), 106, 66, 0),
                HeadCalm = SpineBoneTex.Load(System.IO.Path.Combine(dir, "agou_head_calm.png"), 58, 106, 0),
                HeadShock = SpineBoneTex.Load(System.IO.Path.Combine(dir, "agou_head_shock.png"), 40, 102, 0),
                LegBn = SpineBoneTex.Load(System.IO.Path.Combine(dir, "agou_leg_bn.png"), 34, 26, 2),
                LegBf = SpineBoneTex.Load(System.IO.Path.Combine(dir, "agou_leg_bf.png"), 24, 22, 2),
                LegFn = SpineBoneTex.Load(System.IO.Path.Combine(dir, "agou_leg_fn.png"), 32, 26, 2),
                LegFf = SpineBoneTex.Load(System.IO.Path.Combine(dir, "agou_leg_ff.png"), 32, 26, 2),
                Pose0 = LoadPose(dir, "agou_pose_0.png"),
                Pose1 = LoadPose(dir, "agou_pose_1.png"),
                Pose6 = LoadPose(dir, "agou_pose_6.png"),
                Pose7 = LoadPose(dir, "agou_pose_7.png"),
                TailX = 130.0 - tcx, TailY = 184.0 - tcy,
                HeadX = 264.0 - tcx, HeadY = 192.0 - tcy,
                BnX = 132.0 - tcx, BnY = 242.0 - tcy,
                BfX = 176.0 - tcx, BfY = 256.0 - tcy,
                FnX = 250.0 - tcx, FnY = 246.0 - tcy,
                FfX = 278.0 - tcx, FfY = 240.0 - tcy,
                QuadScale = 1.26,
                KeyScale = 1.76
            };
        }

        public static SpineCatRig LoadChenpi(string dir)
        {
            double tcx = 236.0, tcy = 206.0;
            return new SpineCatRig
            {
                Tail = SpineBoneTex.Load(System.IO.Path.Combine(dir, "chenpi_tail.png"), 91, 123, 1),
                Torso = SpineBoneTex.Load(System.IO.Path.Combine(dir, "chenpi_torso.png"), 94, 46, 0),
                HeadCalm = SpineBoneTex.Load(System.IO.Path.Combine(dir, "chenpi_head_calm.png"), 31, 104, 0),
                HeadShock = SpineBoneTex.Load(System.IO.Path.Combine(dir, "chenpi_head_shock.png"), 57, 101, 0),
                LegBn = SpineBoneTex.Load(System.IO.Path.Combine(dir, "chenpi_leg_bn.png"), 33, 26, 2),
                LegBf = SpineBoneTex.Load(System.IO.Path.Combine(dir, "chenpi_leg_bf.png"), 26, 24, 2),
                LegFn = SpineBoneTex.Load(System.IO.Path.Combine(dir, "chenpi_leg_fn.png"), 26, 24, 2),
                LegFf = SpineBoneTex.Load(System.IO.Path.Combine(dir, "chenpi_leg_ff.png"), 26, 24, 2),
                Pose0 = LoadPose(dir, "chenpi_pose_0.png"),
                Pose1 = LoadPose(dir, "chenpi_pose_1.png"),
                Pose6 = LoadPose(dir, "chenpi_pose_6.png"),
                Pose7 = LoadPose(dir, "chenpi_pose_7.png"),
                TailX = 166.0 - tcx, TailY = 182.0 - tcy,
                HeadX = 296.0 - tcx, HeadY = 198.0 - tcy,
                BnX = 164.0 - tcx, BnY = 240.0 - tcy,
                BfX = 212.0 - tcx, BfY = 246.0 - tcy,
                FnX = 268.0 - tcx, FnY = 242.0 - tcy,
                FfX = 292.0 - tcx, FfY = 238.0 - tcy,
                QuadScale = 1.28,
                KeyScale = 1.80
            };
        }
    }

    internal sealed class SpineHandoverView : FrameworkElement
    {
        private bool _hasKey1;
        private BitmapSource _keyImg1;
        private double _keyCx1, _keyBotY1, _keyScale1, _keySx1, _keySy1, _keyRot1, _keyOp1;

        private bool _hasQuad;
        private SpineCatRig _qRig;
        private double _qX, _qY, _qScale, _qPhase, _qFold, _qPitch, _qSx, _qSy, _qOp;
        private int _qMode;
        private bool _qShocked;

        private bool _hasDust;
        private double _dustX, _dustY, _dustT, _dustOp;

        private static readonly SolidColorBrush[] DustBrushes = BuildDustBrushes();

        private static SolidColorBrush[] BuildDustBrushes()
        {
            var arr = new SolidColorBrush[32];
            for (int i = 0; i < arr.Length; i++)
            {
                byte a = (byte)Math.Round(i * 255.0 / (arr.Length - 1));
                var b = new SolidColorBrush(Color.FromArgb(a, 196, 185, 172));
                b.Freeze();
                arr[i] = b;
            }
            return arr;
        }

        public SpineHandoverView()
        {
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        }

        public void Reset()
        {
            _hasKey1 = false;
            _hasQuad = false;
            _hasDust = false;
        }

        public void SetKeyPose1(BitmapSource img, double cx, double bottomY, double scale, double sx, double sy, double rotDeg, double op)
        {
            _hasKey1 = (img != null && op > 0.005);
            _keyImg1 = img;
            _keyCx1 = cx; _keyBotY1 = bottomY; _keyScale1 = scale;
            _keySx1 = sx; _keySy1 = sy; _keyRot1 = rotDeg; _keyOp1 = op;
        }

        public void SetQuad(SpineCatRig rig, double x, double y, double scale, int mode, double phase, double fold, double pitch, double sx, double sy, bool shocked, double op)
        {
            _hasQuad = (rig != null && op > 0.005);
            _qRig = rig;
            _qX = x; _qY = y; _qScale = scale; _qMode = mode;
            _qPhase = phase; _qFold = fold; _qPitch = pitch;
            _qSx = sx; _qSy = sy; _qShocked = shocked; _qOp = op;
        }

        public void SetDust(double x, double y, double rt, double op)
        {
            _hasDust = (op > 0.01);
            _dustX = x; _dustY = y; _dustT = rt; _dustOp = op;
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (_hasDust)
            {
                for (int i = 0; i < 4; i++)
                {
                    double dp = (_dustT * 3.8 + i * 0.25) % 1.0;
                    double px = _dustX - dp * 96.0 - i * 10.0;
                    double py = _dustY - dp * 28.0 - (i % 2) * 8.0;
                    double r = 6.0 + dp * 15.0;
                    byte a = (byte)Math.Max(0, Math.Min(255, (1.0 - dp) * 0.52 * _dustOp * 255.0));
                    if (a > 2)
                    {
                        int bi = (a * (DustBrushes.Length - 1) + 127) / 255;
                        dc.DrawEllipse(DustBrushes[bi], null, new Point(px, py), r, r);
                    }
                }
            }

            if (_hasKey1 && _keyImg1 != null)
            {
                double w = _keyImg1.PixelWidth * _keyScale1;
                double h = _keyImg1.PixelHeight * _keyScale1;
                dc.PushOpacity(_keyOp1);
                dc.PushTransform(new TranslateTransform(_keyCx1, _keyBotY1));
                dc.PushTransform(new RotateTransform(_keyRot1));
                dc.PushTransform(new ScaleTransform(_keySx1, _keySy1));
                dc.DrawImage(_keyImg1, new Rect(-w * 0.5, -h, w, h));
                dc.Pop(); dc.Pop(); dc.Pop(); dc.Pop();
            }

            if (_hasQuad && _qRig != null)
            {
                DrawRiggedQuadruped(dc);
            }
        }

        private static void ComputeLegPose(double p, bool isFront, int mode, out double upper, out double knee, out double liftY)
        {
            if (mode == 0) // Walk (ground-planted stance + curved paw lift!)
            {
                double u = ((p / (Math.PI * 2.0)) % 1.0 + 1.0) % 1.0;
                if (u < 0.58)
                {
                    double s = u / 0.58;
                    upper = -22.0 + s * 44.0;
                    knee = isFront ? (3.0 - Math.Sin(s * Math.PI) * 5.0) : (-4.0 + Math.Sin(s * Math.PI) * 8.0);
                    liftY = 0.0;
                }
                else
                {
                    double s = (u - 0.58) / 0.42;
                    double ease = 0.5 - 0.5 * Math.Cos(s * Math.PI);
                    upper = 22.0 - ease * 44.0;
                    double liftBell = Math.Sin(s * Math.PI);
                    knee = isFront ? (liftBell * 44.0) : (-liftBell * 34.0);
                    liftY = -liftBell * 11.0;
                }
            }
            else // Rotary bounding gallop!
            {
                double g = Math.Sin(p);
                double gc = Math.Cos(p);
                if (isFront)
                {
                    upper = -g * 36.0 - 4.0;
                    knee = (g < 0 ? (-g * 54.0) : (-g * 8.0)) + Math.Max(0.0, gc) * 14.0;
                    liftY = -Math.Max(0.0, -g) * 10.0 - Math.Max(0.0, gc) * 6.0;
                }
                else
                {
                    upper = g * 38.0 + 4.0;
                    knee = (g < 0 ? (g * 36.0) : (g * 12.0));
                    liftY = -Math.Max(0.0, -g) * 8.0;
                }
            }
        }

        private static void DrawWavingTail(DrawingContext dc, SpineBoneTex bone, double attachX, double attachY, double baseRotDeg, double waveAmpDeg, double phase)
        {
            if (bone == null || bone.Slices == null) return;
            int n = bone.Slices.Length;
            dc.PushTransform(new TranslateTransform(attachX, attachY));
            dc.PushTransform(new RotateTransform(baseRotDeg));

            if (bone.CapImg != null)
            {
                dc.DrawImage(bone.CapImg, new Rect(-bone.Px, bone.CapY, bone.W, bone.CapH));
            }

            double curX = 0, curY = 0, curAngDeg = 0;
            for (int i = 0; i < n; i++)
            {
                double u = (i + 0.5) / n;
                double dAng = (waveAmpDeg / n) * (0.4 + 1.45 * u) * Math.Sin(phase - u * 2.5);
                curAngDeg += dAng;
                double rad = curAngDeg * Math.PI / 180.0;
                var sl = bone.Slices[i];

                dc.PushTransform(new TranslateTransform(curX, curY));
                dc.PushTransform(new RotateTransform(curAngDeg));
                dc.DrawImage(sl.Img, new Rect(-bone.Px, -sl.H + 1.5, sl.W, sl.H));
                dc.Pop(); dc.Pop();

                curX += Math.Sin(rad) * bone.SliceStep;
                curY -= Math.Cos(rad) * bone.SliceStep;
            }
            dc.Pop(); dc.Pop();
        }

        private static void DrawBentLeg(DrawingContext dc, SpineBoneTex bone, double attachX, double attachY, double upperDeg, double kneeDeg, double liftY)
        {
            if (bone == null || bone.Slices == null) return;
            int n = bone.Slices.Length;
            dc.PushTransform(new TranslateTransform(attachX, attachY + liftY));
            dc.PushTransform(new RotateTransform(upperDeg));

            if (bone.CapImg != null)
            {
                dc.DrawImage(bone.CapImg, new Rect(-bone.Px, bone.CapY, bone.W, bone.CapH));
            }

            double curX = 0, curY = 0, curAngDeg = 0;
            for (int i = 0; i < n; i++)
            {
                double u = (i + 0.5) / n;
                double wKnee = Math.Exp(-Math.Pow((u - 0.54) / 0.24, 2.0));
                double dAng = (kneeDeg * 0.22) * wKnee;
                curAngDeg += dAng;
                double rad = curAngDeg * Math.PI / 180.0;
                var sl = bone.Slices[i];

                dc.PushTransform(new TranslateTransform(curX, curY));
                dc.PushTransform(new RotateTransform(curAngDeg));
                dc.DrawImage(sl.Img, new Rect(-bone.Px, -1.2, sl.W, sl.H));
                dc.Pop(); dc.Pop();

                curX -= Math.Sin(rad) * bone.SliceStep;
                curY += Math.Cos(rad) * bone.SliceStep;
            }
            dc.Pop(); dc.Pop();
        }

        private void DrawRiggedQuadruped(DrawingContext dc)
        {
            var r = _qRig;
            double bnU, bnK, bnL, bfU, bfK, bfL, fnU, fnK, fnL, ffU, ffK, ffL;
            if (_qMode == 2) // Sit fold
            {
                bnU = -_qFold * 38.0; bnK = _qFold * 52.0; bnL = _qFold * 10.0;
                bfU = -_qFold * 34.0; bfK = _qFold * 46.0; bfL = _qFold * 10.0;
                fnU = _qFold * 8.0;   fnK = -_qFold * 6.0; fnL = 0.0;
                ffU = _qFold * 6.0;   ffK = -_qFold * 4.0; ffL = 0.0;
            }
            else if (_qMode == 0) // 4-beat feline diagonal walk
            {
                ComputeLegPose(_qPhase, false, 0, out bnU, out bnK, out bnL);
                ComputeLegPose(_qPhase + Math.PI * 0.55, true, 0, out fnU, out fnK, out fnL);
                ComputeLegPose(_qPhase + Math.PI, false, 0, out bfU, out bfK, out bfL);
                ComputeLegPose(_qPhase + Math.PI * 1.55, true, 0, out ffU, out ffK, out ffL);
            }
            else // Rotary bounding gallop
            {
                ComputeLegPose(_qPhase, true, 1, out fnU, out fnK, out fnL);
                ComputeLegPose(_qPhase - 0.42, true, 1, out ffU, out ffK, out ffL);
                ComputeLegPose(_qPhase + 0.15, false, 1, out bnU, out bnK, out bnL);
                ComputeLegPose(_qPhase - 0.28, false, 1, out bfU, out bfK, out bfL);
            }

            double tailBaseRot = (_qMode == 1) ? -58.0 : ((_qMode == 2) ? (-6.0 * _qFold) : 4.0);
            double tailWaveAmp = (_qMode == 1) ? 26.0 : ((_qMode == 2) ? 10.0 : 18.0);
            double tailPhase = (_qMode == 1) ? (_qPhase * 1.15) : (_qPhase * 0.95);
            double headBobY = (_qMode == 1) ? Math.Sin(_qPhase - 0.7) * 5.5 : ((_qMode == 0) ? Math.Sin(_qPhase * 2.0 - 0.6) * 3.0 : -_qFold * 10.0);
            double headRot = (_qMode == 1) ? (6.0 + Math.Cos(_qPhase - 0.5) * 4.5) : ((_qMode == 0) ? Math.Sin(_qPhase - 0.5) * 2.8 : _qFold * 14.0);

            dc.PushOpacity(_qOp);
            dc.PushTransform(new TranslateTransform(_qX, _qY));
            dc.PushTransform(new ScaleTransform(_qScale, _qScale));
            dc.PushTransform(new RotateTransform(_qPitch));
            dc.PushTransform(new ScaleTransform(_qSx, _qSy));

            // 1. Soft-body flowing fluffy tail
            DrawWavingTail(dc, r.Tail, r.TailX, r.TailY, tailBaseRot, tailWaveAmp, tailPhase);
            // 2. Far legs behind torso
            DrawBentLeg(dc, r.LegBf, r.BfX, r.BfY, bfU, bfK, bfL);
            DrawBentLeg(dc, r.LegFf, r.FfX, r.FfY, ffU, ffK, ffL);
            // 3. Hand-painted torso
            dc.DrawImage(r.Torso.FullImg, new Rect(-r.Torso.Px, -r.Torso.Py, r.Torso.W, r.Torso.H));
            // 4. Near legs in front of torso
            DrawBentLeg(dc, r.LegBn, r.BnX, r.BnY, bnU, bnK, bnL);
            DrawBentLeg(dc, r.LegFn, r.FnX, r.FnY, fnU, fnK, fnL);
            // 5. Head + fluffy chest ruff
            var head = _qShocked ? r.HeadShock : r.HeadCalm;
            dc.PushTransform(new TranslateTransform(r.HeadX, r.HeadY + headBobY));
            dc.PushTransform(new RotateTransform(headRot));
            dc.DrawImage(head.FullImg, new Rect(-head.Px, -head.Py, head.W, head.H));
            dc.Pop(); dc.Pop();

            dc.Pop(); dc.Pop(); dc.Pop(); dc.Pop(); dc.Pop();
        }
    }

    internal sealed class SpineShockFxView : FrameworkElement
    {
        public bool Active;
        public double FxX = 0, FxY = 0, PopScale = 1.0, RotDeg = 0;

        private static readonly Geometry ExclBarGeo = FreezeGeo(Geometry.Parse("M -7.5,-42 C -7.5,-49 7.5,-49 7.5,-42 L 4.5,-12 C 4,-7 -4,-7 -4.5,-12 Z"));
        private static readonly Brush RedFill = FreezeBrush(new SolidColorBrush(Color.FromRgb(232, 36, 36)));
        private static readonly Pen WhiteOutline = FreezePen(new Pen(Brushes.White, 7.0) { LineJoin = PenLineJoin.Round });
        private static readonly Pen SparkPen = FreezePen(new Pen(new SolidColorBrush(Color.FromRgb(234, 50, 46)), 3.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });

        private static Geometry FreezeGeo(Geometry g) { g.Freeze(); return g; }
        private static Brush FreezeBrush(Brush b) { b.Freeze(); return b; }
        private static Pen FreezePen(Pen p) { p.Freeze(); return p; }

        protected override void OnRender(DrawingContext dc)
        {
            if (!Active) return;

            dc.PushTransform(new TranslateTransform(FxX, FxY));
            dc.PushTransform(new RotateTransform(RotDeg));
            dc.PushTransform(new ScaleTransform(PopScale, PopScale));
            dc.DrawGeometry(null, WhiteOutline, ExclBarGeo);
            dc.DrawGeometry(RedFill, null, ExclBarGeo);
            dc.DrawEllipse(RedFill, WhiteOutline, new Point(0, 4), 7.0, 7.0);
            dc.DrawEllipse(RedFill, null, new Point(0, 4), 7.0, 7.0);
            dc.Pop(); dc.Pop(); dc.Pop();

            // Crisp red shock spark lines on the left side
            double sp = Math.Min(1.3, PopScale);
            dc.PushTransform(new TranslateTransform(FxX - 12.0, FxY + 58.0));
            dc.PushTransform(new ScaleTransform(sp, sp));
            dc.DrawLine(SparkPen, new Point(-12, -13), new Point(-26, -20));
            dc.DrawLine(SparkPen, new Point(-16, 0), new Point(-32, -2));
            dc.DrawLine(SparkPen, new Point(-12, 13), new Point(-26, 20));
            dc.Pop(); dc.Pop();
        }
    }
}
