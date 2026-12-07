using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Drawing = System.Drawing;
using DrawingImaging = System.Drawing.Imaging;

namespace RagdollClack
{
    internal sealed class EyeSpec
    {
        public double Cx = 266.0;
        public double Cy = 193.0;
        public double ClipRx = 25.5;
        public double ClipRy = 22.5;
        public double PupilDiam = 35.0;
        public Color IrisInner = Color.FromRgb(142, 186, 224);
        public Color IrisMid = Color.FromRgb(94, 145, 196);
        public Color IrisOuter = Color.FromRgb(64, 102, 146);
        public Color PupilCenter = Color.FromRgb(58, 40, 32);
        public Color PupilEdge = Color.FromRgb(22, 15, 12);
        public double HlSize = 8.5;
        public byte HlAlpha = 255;
    }

    internal sealed class CatEyesConfig
    {
        public double MaxLookX = 7.8;
        public double MaxLookY = 5.2;
        public EyeSpec Left = new EyeSpec { Cx = 266.0, Cy = 193.0 };
        public EyeSpec Right = new EyeSpec { Cx = 373.0, Cy = 193.0 };
    }

    internal sealed class CatArmsConfig
    {
        public double HalfWUpper = 40.0;
        public double HalfWWrist = 27.0;
        public double PawWidth = 82.0;
        public double PawHeight = 54.0;
        public double LeftShoulderX = 248.0;
        public double RightShoulderX = 392.0;
        public double ShoulderY = 370.0;
        public double LeftRestX = 256.0;
        public double RightRestX = 384.0;
        public double RestY = 524.0;
        public double MaxSideReach = 138.0;
        public double OuterBulge = 6.5;
        public double OuterBulgeStretch = 3.0;
        public double InnerPinch = 3.0;
        public double InnerPinchStretch = 1.5;
        public double InnerCurveEnd = 2.0;
        public double MouseLeanAngle = 10.5;
        public double MouseLeanShiftX = 24.0;
        public bool SolidShoulder = false;
        public Color FurTop = Color.FromRgb(239, 229, 214);
        public Color FurMid = Color.FromRgb(241, 232, 218);
        public Color FurLow = Color.FromRgb(253, 251, 247);
        public Color FurTip = Color.FromRgb(255, 254, 252);
        public Color StrokeColor = Color.FromRgb(132, 112, 98);
    }

    internal sealed class AnimClip
    {
        public BitmapSource[] Frames;
        public double[] FrameDurations;
        public double TotalDuration;
        public bool Loop;
        public double Scale = 1.0;
        public double OffsetX = 0.0;
        public double OffsetY = 0.0;

        public BitmapSource SampleAt(double elapsedSec)
        {
            if (Frames == null || Frames.Length == 0) return null;
            if (Frames.Length == 1 || TotalDuration <= 0.0001) return Frames[0];

            double t = elapsedSec;
            if (Loop)
            {
                t = t % TotalDuration;
                if (t < 0) t += TotalDuration;
            }
            else
            {
                if (t <= 0) return Frames[0];
                if (t >= TotalDuration) return Frames[Frames.Length - 1];
            }

            double acc = 0.0;
            for (int i = 0; i < Frames.Length; i++)
            {
                acc += FrameDurations[i];
                if (t < acc) return Frames[i];
            }
            return Frames[Frames.Length - 1];
        }
    }

    internal sealed class ScruffHangConfig
    {
        public double LeftEyeX = 294.0;
        public double LeftEyeY = 112.0;
        public double RightEyeX = 346.0;
        public double RightEyeY = 112.0;
        public double NeckX = 320.0;
        public double NeckY = 182.0;
        public double LeftPawX = 288.0;
        public double LeftPawY = 270.0;
        public double RightPawX = 352.0;
        public double RightPawY = 270.0;
        public double TailRootX = 320.0;
        public double TailRootY = 402.0;
        public double TailLength = 195.0;
        public double TailWidth = 84.0;
    }

    internal sealed class CatPack
    {
        public string Id;
        public string Name;
        public int Order = 100;
        public string DirPath;
        public double Scale = 1.0;

        public CatEyesConfig Eyes = new CatEyesConfig();
        public CatArmsConfig Arms = new CatArmsConfig();
        public double ShockFxX = 128.0;
        public double ShockFxY = 118.0;

        // Optional live 3D tail & GPU ear-rig calibration (used by custom/workshop cats!)
        public bool HasTailConfig;
        public double TailRootX = 320.0;
        public double TailRootY = 526.0;
        public double TailLength = 445.0;
        public double TailWidth = 146.0;

        public bool HasEarConfig;
        public double EarLeftX = 212.0;
        public double EarLeftY = 132.0;
        public double EarRightX = 428.0;
        public double EarRightY = 132.0;
        public double EarEyeFloorY = 152.0;
        public double EarCrownHalfGap = 24.0;
        public double EarMotionScale = 1.0;

        // Lightweight 160px thumbnails for Control Center cards (sharp even at 200% HiDPI, ~16x less RAM)
        public BitmapImage ThumbBackBody;
        public BitmapImage ThumbHead;

        // Core required interactive seated sprites (loaded on demand at full original resolution)
        public BitmapImage BackBody;
        public BitmapImage BackBodyNoTail;
        public BitmapImage TailStraight;
        public bool HasLiveTail { get { return BackBodyNoTail != null && TailStraight != null; } }
        public BitmapImage HeadOpen;
        public BitmapImage HeadBlink;
        public BitmapImage HeadHappy;
        public bool HasCustomBlink;
        public bool HasCustomHappy;
        public BitmapImage PawLeft;
        public BitmapImage PawRight;
        public BitmapImage ScruffHang;
        public BitmapImage ScruffHangNoTail;
        public ScruffHangConfig ScruffConfig = new ScruffHangConfig();
        public bool HasScruffHang { get { return ScruffHang != null || ScruffHangNoTail != null; } }
        public bool HasScruffLiveTail { get { return ScruffHangNoTail != null && TailStraight != null; } }

        // Optional direct clip animations (lazy-loaded on demand when switching/petting)
        public AnimClip LeaveAnim;
        public AnimClip EnterAnim;
        public AnimClip PetAnim;

        // Optional 60 FPS Spine-2D skeletal handover rig (lazy-loaded during handover, released after)
        public SpineCatRig SpineRig;

        // Lightweight manifest flags & configs for lazy loading
        public bool HasSpineManifest;
        public bool HasLeaveClip;
        public bool HasEnterClip;
        public bool HasPetClip;
        internal Dictionary<string, object> SpineManifest;
        internal Dictionary<string, object> AnimsManifest;

        public bool IsFullLoaded
        {
            get { return BackBody != null && HeadOpen != null && PawLeft != null && PawRight != null; }
        }

        public bool HasCustomClips
        {
            get { return HasLeaveClip || HasEnterClip || HasPetClip || LeaveAnim != null || EnterAnim != null || PetAnim != null; }
        }

        public void EnsureFullLoaded()
        {
            if (IsFullLoaded || string.IsNullOrEmpty(DirPath)) return;
            PackManager.LoadCatFullSprites(this);
        }

        public void EnsureHandoverLoaded()
        {
            if (string.IsNullOrEmpty(DirPath)) return;
            PackManager.LoadCatHandoverAssets(this);
        }

        public void EnsurePetAnimLoaded()
        {
            if (string.IsNullOrEmpty(DirPath) || !HasPetClip || PetAnim != null) return;
            PackManager.LoadCatPetAnim(this);
        }

        public void UnloadHandoverAssets()
        {
            SpineRig = null;
            LeaveAnim = null;
            EnterAnim = null;
        }

        public void UnloadHeavyAssets()
        {
            BackBody = null;
            BackBodyNoTail = null;
            TailStraight = null;
            HeadOpen = null;
            HeadBlink = null;
            HeadHappy = null;
            PawLeft = null;
            PawRight = null;
            ScruffHang = null;
            ScruffHangNoTail = null;
            SpineRig = null;
            LeaveAnim = null;
            EnterAnim = null;
            PetAnim = null;
        }
    }

    internal sealed class KeyboardPack
    {
        public string Id;
        public string Name;
        public int Order = 100;
        public string DirPath;
        public string Layout = ""; // Optional default layout: "60", "68", "87", "108"

        public Color BaseFill = Color.FromRgb(40, 42, 46);
        public Color BaseStroke = Color.FromRgb(26, 28, 31);
        public Color WellFill = Color.FromRgb(56, 58, 64);
        public Color KeyBg = Color.FromRgb(247, 244, 236);
        public Color KeyBorder = Color.FromRgb(184, 178, 168);
        public Color AccentBg = Color.FromRgb(230, 184, 82);
        public Color AccentBorder = Color.FromRgb(186, 138, 46);
        public Color LitBg = Color.FromRgb(255, 208, 72);
        public Color LitBorder = Color.FromRgb(255, 136, 18);
        public Color GlowColor = Color.FromRgb(255, 178, 36);
        public Color TextColor = Color.FromRgb(78, 72, 66);
        public Color AccentTextColor = Color.FromRgb(78, 72, 66);
        public Color LitTextColor = Color.FromRgb(58, 40, 16);
        public Color PopupBg = Color.FromRgb(253, 250, 244);
        public Color PopupBorder = Color.FromRgb(126, 118, 108);
        public Color PopupText = Color.FromRgb(56, 52, 48);
    }

    internal sealed class MousePack
    {
        public string Id;
        public string Name;
        public int Order = 100;
        public string DirPath;

        public BitmapImage Sprite;
        public double Width = 82.0;
        public double Height = 80.0;
        public double PadCenterX = 128.0;
        public double PadCenterY = 552.0;
        public double PadRangeX = 32.0;
        public double PadRangeY = 40.0;
        public Color ClickGlowColor = Color.FromRgb(255, 206, 86);
    }

    internal sealed class PackImportResult
    {
        public bool Success;
        public string PackType; // "cat", "keyboard", "mouse"
        public string PackId;
        public string PackName;
        public string Message;
    }

    internal sealed class PackLibrary
    {
        public readonly List<CatPack> Cats = new List<CatPack>();
        public readonly List<KeyboardPack> Keyboards = new List<KeyboardPack>();
        public readonly List<MousePack> Mice = new List<MousePack>();

        public CatPack FindCat(string id)
        {
            if (string.IsNullOrEmpty(id)) return Cats.Count > 0 ? Cats[0] : null;
            // Backward compatibility with legacy settings.ini values
            if (string.Equals(id, "ragdoll", StringComparison.OrdinalIgnoreCase)) id = "agou";
            else if (string.Equals(id, "mainecoon", StringComparison.OrdinalIgnoreCase)) id = "chenpi";

            for (int i = 0; i < Cats.Count; i++)
            {
                if (string.Equals(Cats[i].Id, id, StringComparison.OrdinalIgnoreCase)) return Cats[i];
            }
            return Cats.Count > 0 ? Cats[0] : null;
        }

        public KeyboardPack FindKeyboard(string id)
        {
            for (int i = 0; i < Keyboards.Count; i++)
            {
                if (string.Equals(Keyboards[i].Id, id, StringComparison.OrdinalIgnoreCase)) return Keyboards[i];
            }
            // The bundled Cherry skin was renamed; honor older selections after upgrading.
            if (string.Equals(id, "gpw5_cherry", StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 0; i < Keyboards.Count; i++)
                    if (string.Equals(Keyboards[i].Id, "classic_cherry", StringComparison.OrdinalIgnoreCase)) return Keyboards[i];
            }
            return Keyboards.Count > 0 ? Keyboards[0] : null;
        }

        public MousePack FindMouse(string id)
        {
            for (int i = 0; i < Mice.Count; i++)
            {
                if (string.Equals(Mice[i].Id, id, StringComparison.OrdinalIgnoreCase)) return Mice[i];
            }
            if (string.Equals(id, "gpw5_cherry", StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 0; i < Mice.Count; i++)
                    if (string.Equals(Mice[i].Id, "classic_cherry", StringComparison.OrdinalIgnoreCase)) return Mice[i];
            }
            return Mice.Count > 0 ? Mice[0] : null;
        }
    }

    internal static class PackManager
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 10 * 1024 * 1024 };

        public static PackLibrary LoadAll(string packsRoot, string userPacksRoot = null)
        {
            var lib = new PackLibrary();
            var roots = new List<string>();
            if (!string.IsNullOrEmpty(packsRoot) && Directory.Exists(packsRoot))
                roots.Add(Path.GetFullPath(packsRoot));
            if (!string.IsNullOrEmpty(userPacksRoot) && Directory.Exists(userPacksRoot))
            {
                string userFull = Path.GetFullPath(userPacksRoot);
                if (roots.Count == 0 || !string.Equals(roots[0], userFull, StringComparison.OrdinalIgnoreCase))
                    roots.Add(userFull);
            }
            if (roots.Count == 0) return lib;

            var catMap = new Dictionary<string, CatPack>(StringComparer.OrdinalIgnoreCase);
            var kbMap = new Dictionary<string, KeyboardPack>(StringComparer.OrdinalIgnoreCase);
            var mouseMap = new Dictionary<string, MousePack>(StringComparer.OrdinalIgnoreCase);

            for (int r = 0; r < roots.Count; r++)
            {
                string root = roots[r];

                // 1. Scan cats
                string catsDir = Path.Combine(root, "cats");
                if (Directory.Exists(catsDir))
                {
                    foreach (string dir in Directory.GetDirectories(catsDir))
                    {
                        string folder = Path.GetFileName(dir);
                        if (string.IsNullOrEmpty(folder) || folder.StartsWith("_")) continue;
                        var pack = TryLoadCat(dir);
                        if (pack != null) catMap[pack.Id] = pack;
                    }
                }

                // 2. Scan keyboards
                string kbDir = Path.Combine(root, "keyboards");
                if (Directory.Exists(kbDir))
                {
                    foreach (string dir in Directory.GetDirectories(kbDir))
                    {
                        string folder = Path.GetFileName(dir);
                        if (string.IsNullOrEmpty(folder) || folder.StartsWith("_")) continue;
                        var pack = TryLoadKeyboard(dir);
                        if (pack != null) kbMap[pack.Id] = pack;
                    }
                }

                // 3. Scan mice
                string miceDir = Path.Combine(root, "mice");
                if (Directory.Exists(miceDir))
                {
                    foreach (string dir in Directory.GetDirectories(miceDir))
                    {
                        string folder = Path.GetFileName(dir);
                        if (string.IsNullOrEmpty(folder) || folder.StartsWith("_")) continue;
                        var pack = TryLoadMouse(dir);
                        if (pack != null) mouseMap[pack.Id] = pack;
                    }
                }
            }

            lib.Cats.AddRange(catMap.Values);
            lib.Cats.Sort((a, b) =>
            {
                int c = a.Order.CompareTo(b.Order);
                return c != 0 ? c : string.Compare(a.Id, b.Id, StringComparison.OrdinalIgnoreCase);
            });

            lib.Keyboards.AddRange(kbMap.Values);
            lib.Keyboards.Sort((a, b) =>
            {
                int c = a.Order.CompareTo(b.Order);
                return c != 0 ? c : string.Compare(a.Id, b.Id, StringComparison.OrdinalIgnoreCase);
            });

            lib.Mice.AddRange(mouseMap.Values);
            lib.Mice.Sort((a, b) =>
            {
                int c = a.Order.CompareTo(b.Order);
                return c != 0 ? c : string.Compare(a.Id, b.Id, StringComparison.OrdinalIgnoreCase);
            });

            return lib;
        }

        private static BitmapImage TryLoadBmp(string path, int decodePixelWidth = 0)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            if (decodePixelWidth > 0) bmp.DecodePixelWidth = decodePixelWidth;
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }

        internal static void LoadCatFullSprites(CatPack p)
        {
            if (p == null || string.IsNullOrEmpty(p.DirPath) || p.IsFullLoaded) return;
            string dir = p.DirPath;
            var backBody = TryLoadBmp(Path.Combine(dir, "back_body.png"));
            var headOpen = TryLoadBmp(Path.Combine(dir, "head_open.png"));
            var pawL = TryLoadBmp(Path.Combine(dir, "paw_left.png"));
            var pawR = TryLoadBmp(Path.Combine(dir, "paw_right.png"));
            if (backBody == null || headOpen == null || pawL == null || pawR == null) return;

            var rawBlink = TryLoadBmp(Path.Combine(dir, "head_blink.png"));
            var rawHappy = TryLoadBmp(Path.Combine(dir, "head_happy.png"));
            p.BackBody = backBody;
            p.BackBodyNoTail = TryLoadBmp(Path.Combine(dir, "back_body_notail.png"));
            p.TailStraight = TryLoadBmp(Path.Combine(dir, "tail_straight.png"));
            p.HeadOpen = headOpen;
            p.HeadBlink = rawBlink ?? headOpen;
            p.HeadHappy = rawHappy ?? p.HeadBlink;
            p.HasCustomBlink = (rawBlink != null);
            p.HasCustomHappy = (rawHappy != null);
            p.PawLeft = pawL;
            p.PawRight = pawR;
            p.ScruffHang = TryLoadBmp(Path.Combine(dir, "scruff_hang.png"));
            p.ScruffHangNoTail = TryLoadBmp(Path.Combine(dir, "scruff_hang_notail.png"));
        }

        internal static void LoadCatHandoverAssets(CatPack p)
        {
            if (p == null || string.IsNullOrEmpty(p.DirPath)) return;
            if (p.HasLeaveClip && p.LeaveAnim == null)
                p.LeaveAnim = TryLoadAnimClip(p.DirPath, p.AnimsManifest, "leave", 24.0, false);
            if (p.HasEnterClip && p.EnterAnim == null)
                p.EnterAnim = TryLoadAnimClip(p.DirPath, p.AnimsManifest, "enter", 24.0, false);
            if (p.HasSpineManifest && p.SpineRig == null && p.SpineManifest != null)
            {
                string spineDir = Path.Combine(p.DirPath, "spine");
                if (Directory.Exists(spineDir))
                    p.SpineRig = TryLoadSpineRig(spineDir, p.SpineManifest);
            }
        }

        internal static void LoadCatPetAnim(CatPack p)
        {
            if (p == null || string.IsNullOrEmpty(p.DirPath) || !p.HasPetClip || p.PetAnim != null) return;
            p.PetAnim = TryLoadAnimClip(p.DirPath, p.AnimsManifest, "pet", 16.0, true);
        }

        private static bool HasAnimClipAvailable(string catDir, Dictionary<string, object> animsObj, string slot)
        {
            try
            {
                var cfg = GetDict(animsObj, slot);
                string sheetRel = GetStr(cfg, "sheet", null);
                int sheetFrames = GetInt(cfg, "frames", 0);
                if (!string.IsNullOrEmpty(sheetRel) && sheetFrames > 0)
                {
                    string sheetPath = ResolvePackPath(catDir, sheetRel);
                    if (!string.IsNullOrEmpty(sheetPath) && File.Exists(sheetPath)) return true;
                }
                string customPathRel = GetStr(cfg, "path", null);
                if (!string.IsNullOrEmpty(customPathRel))
                {
                    string customPath = ResolvePackPath(catDir, customPathRel);
                    if (!string.IsNullOrEmpty(customPath) && (File.Exists(customPath) || Directory.Exists(customPath))) return true;
                }
                string animsRoot = Path.Combine(catDir, "anims");
                if (Directory.Exists(animsRoot))
                {
                    if (File.Exists(Path.Combine(animsRoot, slot + ".gif"))) return true;
                    string sub = Path.Combine(animsRoot, slot);
                    if (Directory.Exists(sub))
                    {
                        if (Directory.GetFiles(sub, "*.png").Length > 0 || Directory.GetFiles(sub, "*.gif").Length > 0) return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static CatPack TryLoadCat(string dir)
        {
            try
            {
                string manifestPath = Path.Combine(dir, "cat.json");
                if (!File.Exists(manifestPath)) return null;
                var d = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(manifestPath, Encoding.UTF8));
                if (d == null) return null;

                string backPath = Path.Combine(dir, "back_body.png");
                string openPath = Path.Combine(dir, "head_open.png");
                string blinkPath = Path.Combine(dir, "head_blink.png");
                string happyPath = Path.Combine(dir, "head_happy.png");
                string pawLPath = Path.Combine(dir, "paw_left.png");
                string pawRPath = Path.Combine(dir, "paw_right.png");
                if (!File.Exists(backPath) || !File.Exists(openPath) || !File.Exists(pawLPath) || !File.Exists(pawRPath)) return null;

                // Decode ONLY lightweight 160px thumbnails at scan time; full-res sprites & spine load on demand!
                var thumbBack = TryLoadBmp(backPath, 160);
                string thumbHeadPath = File.Exists(happyPath) ? happyPath : (File.Exists(blinkPath) ? blinkPath : openPath);
                var thumbHead = TryLoadBmp(thumbHeadPath, 160);
                if (thumbBack == null || thumbHead == null) return null;

                var p = new CatPack
                {
                    Id = GetStr(d, "id", Path.GetFileName(dir)),
                    Name = GetStr(d, "name", Path.GetFileName(dir)),
                    Order = GetInt(d, "order", 100),
                    DirPath = dir,
                    Scale = GetDbl(d, "scale", 1.0),
                    ThumbBackBody = thumbBack,
                    ThumbHead = thumbHead,
                    HasCustomBlink = File.Exists(blinkPath),
                    HasCustomHappy = File.Exists(happyPath)
                };

                var eyesObj = GetDict(d, "eyes");
                if (eyesObj != null)
                {
                    p.Eyes.MaxLookX = GetDbl(eyesObj, "maxLookX", p.Eyes.MaxLookX);
                    p.Eyes.MaxLookY = GetDbl(eyesObj, "maxLookY", p.Eyes.MaxLookY);
                    ParseEye(GetDict(eyesObj, "left"), p.Eyes.Left);
                    ParseEye(GetDict(eyesObj, "right"), p.Eyes.Right);
                }

                var armsObj = GetDict(d, "arms");
                if (armsObj != null)
                {
                    p.Arms.HalfWUpper = GetDbl(armsObj, "halfWUpper", p.Arms.HalfWUpper);
                    p.Arms.HalfWWrist = GetDbl(armsObj, "halfWWrist", p.Arms.HalfWWrist);
                    p.Arms.PawWidth = GetDbl(armsObj, "pawWidth", p.Arms.PawWidth);
                    p.Arms.PawHeight = GetDbl(armsObj, "pawHeight", p.Arms.PawHeight);
                    p.Arms.LeftShoulderX = GetDbl(armsObj, "leftShoulderX", p.Arms.LeftShoulderX);
                    p.Arms.RightShoulderX = GetDbl(armsObj, "rightShoulderX", p.Arms.RightShoulderX);
                    p.Arms.ShoulderY = GetDbl(armsObj, "shoulderY", p.Arms.ShoulderY);
                    p.Arms.LeftRestX = GetDbl(armsObj, "leftRestX", p.Arms.LeftRestX);
                    p.Arms.RightRestX = GetDbl(armsObj, "rightRestX", p.Arms.RightRestX);
                    p.Arms.RestY = GetDbl(armsObj, "restY", p.Arms.RestY);
                    p.Arms.MaxSideReach = GetDbl(armsObj, "maxSideReach", p.Arms.MaxSideReach);
                    p.Arms.OuterBulge = GetDbl(armsObj, "outerBulge", p.Arms.OuterBulge);
                    p.Arms.OuterBulgeStretch = GetDbl(armsObj, "outerBulgeStretch", p.Arms.OuterBulgeStretch);
                    p.Arms.InnerPinch = GetDbl(armsObj, "innerPinch", p.Arms.InnerPinch);
                    p.Arms.InnerPinchStretch = GetDbl(armsObj, "innerPinchStretch", p.Arms.InnerPinchStretch);
                    p.Arms.InnerCurveEnd = GetDbl(armsObj, "innerCurveEnd", p.Arms.InnerCurveEnd);
                    p.Arms.MouseLeanAngle = GetDbl(armsObj, "mouseLeanAngle", p.Arms.MouseLeanAngle);
                    p.Arms.MouseLeanShiftX = GetDbl(armsObj, "mouseLeanShiftX", p.Arms.MouseLeanShiftX);
                    p.Arms.SolidShoulder = GetBool(armsObj, "solidShoulder", p.Arms.SolidShoulder);
                    p.Arms.FurTop = GetColor(armsObj, "furTop", p.Arms.FurTop);
                    p.Arms.FurMid = GetColor(armsObj, "furMid", p.Arms.FurMid);
                    p.Arms.FurLow = GetColor(armsObj, "furLow", p.Arms.FurLow);
                    p.Arms.FurTip = GetColor(armsObj, "furTip", p.Arms.FurTip);
                    p.Arms.StrokeColor = GetColor(armsObj, "strokeColor", p.Arms.StrokeColor);
                }

                var shockObj = GetDict(d, "shockFx");
                if (shockObj != null)
                {
                    p.ShockFxX = GetDbl(shockObj, "x", p.ShockFxX);
                    p.ShockFxY = GetDbl(shockObj, "y", p.ShockFxY);
                }

                var tailObj = GetDict(d, "tail");
                if (tailObj != null)
                {
                    p.HasTailConfig = true;
                    p.TailRootX = GetDbl(tailObj, "rootX", p.TailRootX);
                    p.TailRootY = GetDbl(tailObj, "rootY", p.TailRootY);
                    p.TailLength = Math.Max(140.0, Math.Min(540.0, GetDbl(tailObj, "length", p.TailLength)));
                    p.TailWidth = Math.Max(70.0, Math.Min(210.0, GetDbl(tailObj, "width", p.TailWidth)));
                }

                var earsObj = GetDict(d, "ears");
                if (earsObj != null)
                {
                    p.HasEarConfig = true;
                    p.EarLeftX = GetDbl(earsObj, "leftX", p.EarLeftX);
                    p.EarLeftY = GetDbl(earsObj, "leftY", p.EarLeftY);
                    p.EarRightX = GetDbl(earsObj, "rightX", p.EarRightX);
                    p.EarRightY = GetDbl(earsObj, "rightY", p.EarRightY);
                    p.EarEyeFloorY = GetDbl(earsObj, "eyeFloorY", p.EarEyeFloorY);
                    p.EarCrownHalfGap = GetDbl(earsObj, "crownHalfGap", p.EarCrownHalfGap);
                    p.EarMotionScale = Math.Max(0.2, Math.Min(1.3, GetDbl(earsObj, "motionScale", p.EarMotionScale)));
                }

                var scruffObj = GetDict(d, "scruffHang");
                if (scruffObj != null)
                {
                    p.ScruffConfig.LeftEyeX = GetDbl(scruffObj, "leftEyeX", p.ScruffConfig.LeftEyeX);
                    p.ScruffConfig.LeftEyeY = GetDbl(scruffObj, "leftEyeY", p.ScruffConfig.LeftEyeY);
                    p.ScruffConfig.RightEyeX = GetDbl(scruffObj, "rightEyeX", p.ScruffConfig.RightEyeX);
                    p.ScruffConfig.RightEyeY = GetDbl(scruffObj, "rightEyeY", p.ScruffConfig.RightEyeY);
                    p.ScruffConfig.NeckX = GetDbl(scruffObj, "neckX", p.ScruffConfig.NeckX);
                    p.ScruffConfig.NeckY = GetDbl(scruffObj, "neckY", p.ScruffConfig.NeckY);
                    p.ScruffConfig.LeftPawX = GetDbl(scruffObj, "leftPawX", p.ScruffConfig.LeftPawX);
                    p.ScruffConfig.LeftPawY = GetDbl(scruffObj, "leftPawY", p.ScruffConfig.LeftPawY);
                    p.ScruffConfig.RightPawX = GetDbl(scruffObj, "rightPawX", p.ScruffConfig.RightPawX);
                    p.ScruffConfig.RightPawY = GetDbl(scruffObj, "rightPawY", p.ScruffConfig.RightPawY);
                    p.ScruffConfig.TailRootX = GetDbl(scruffObj, "tailRootX", p.ScruffConfig.TailRootX);
                    p.ScruffConfig.TailRootY = GetDbl(scruffObj, "tailRootY", p.ScruffConfig.TailRootY);
                    p.ScruffConfig.TailLength = Math.Max(120.0, Math.Min(360.0, GetDbl(scruffObj, "tailLength", p.ScruffConfig.TailLength)));
                    p.ScruffConfig.TailWidth = Math.Max(45.0, Math.Min(150.0, GetDbl(scruffObj, "tailWidth", p.ScruffConfig.TailWidth)));
                }

                // Record animation & spine manifests without decoding heavy PNG/GIF/bone frames until needed!
                var animsObj = GetDict(d, "anims");
                p.AnimsManifest = animsObj;
                p.HasLeaveClip = HasAnimClipAvailable(dir, animsObj, "leave");
                p.HasEnterClip = HasAnimClipAvailable(dir, animsObj, "enter");
                p.HasPetClip = HasAnimClipAvailable(dir, animsObj, "pet");

                var spineObj = GetDict(d, "spine");
                string spineDir = Path.Combine(dir, "spine");
                if (spineObj != null && Directory.Exists(spineDir))
                {
                    p.HasSpineManifest = true;
                    p.SpineManifest = spineObj;
                }

                return p;
            }
            catch
            {
                return null;
            }
        }

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteObject(IntPtr hObject);

        private static AnimClip TryLoadAnimClip(string catDir, Dictionary<string, object> animsObj, string slot, double defaultFps, bool defaultLoop)
        {
            try
            {
                var cfg = GetDict(animsObj, slot);
                double fps = Math.Max(1.0, Math.Min(120.0, GetDbl(cfg, "fps", defaultFps)));
                bool loop = GetBool(cfg, "loop", defaultLoop);
                double scale = GetDbl(cfg, "scale", 1.0);
                double offsetX = GetDbl(cfg, "offsetX", 0.0);
                double offsetY = GetDbl(cfg, "offsetY", 0.0);
                double forcedDur = GetDbl(cfg, "duration", 0.0);

                // 1. Horizontal Sprite Sheet PNG (declared via "sheet" + "frames")
                string sheetRel = GetStr(cfg, "sheet", null);
                int sheetFrames = GetInt(cfg, "frames", 0);
                if (!string.IsNullOrEmpty(sheetRel) && sheetFrames > 0)
                {
                    string sheetPath = ResolvePackPath(catDir, sheetRel);
                    var clip = LoadSpriteSheetClip(sheetPath, sheetFrames, fps, loop, forcedDur);
                    if (clip != null) { clip.Scale = scale; clip.OffsetX = offsetX; clip.OffsetY = offsetY; return clip; }
                }

                // 2. Explicit "path" in cat.json (can be a .gif file or a PNG sequence folder)
                string customPathRel = GetStr(cfg, "path", null);
                if (!string.IsNullOrEmpty(customPathRel))
                {
                    string customPath = ResolvePackPath(catDir, customPathRel);
                    var clip = LoadClipFromPath(customPath, fps, loop, forcedDur);
                    if (clip != null) { clip.Scale = scale; clip.OffsetX = offsetX; clip.OffsetY = offsetY; return clip; }
                }

                // 3. Convention auto-discovery under anims/: anims/<slot>.gif OR anims/<slot>/ (PNG sequence or GIF)
                string animsRoot = Path.Combine(catDir, "anims");
                if (Directory.Exists(animsRoot))
                {
                    string gifPath = Path.Combine(animsRoot, slot + ".gif");
                    if (File.Exists(gifPath))
                    {
                        var clip = LoadGifClip(gifPath, loop, forcedDur);
                        if (clip != null) { clip.Scale = scale; clip.OffsetX = offsetX; clip.OffsetY = offsetY; return clip; }
                    }

                    string slotDir = Path.Combine(animsRoot, slot);
                    if (Directory.Exists(slotDir))
                    {
                        var clip = LoadClipFromPath(slotDir, fps, loop, forcedDur);
                        if (clip != null) { clip.Scale = scale; clip.OffsetX = offsetX; clip.OffsetY = offsetY; return clip; }
                    }
                }
            }
            catch { }
            return null;
        }

        private static string ResolvePackPath(string catDir, string rel)
        {
            if (Path.IsPathRooted(rel)) return rel;
            string p1 = Path.Combine(catDir, rel);
            if (File.Exists(p1) || Directory.Exists(p1)) return p1;
            return Path.Combine(Path.Combine(catDir, "anims"), rel);
        }

        private static AnimClip LoadClipFromPath(string path, double fps, bool loop, double forcedDur)
        {
            if (File.Exists(path) && path.EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
            {
                return LoadGifClip(path, loop, forcedDur);
            }
            if (Directory.Exists(path))
            {
                // Prefer PNG frame sequence, else single GIF inside folder
                string[] pngs = Directory.GetFiles(path, "*.png");
                if (pngs.Length > 0)
                {
                    Array.Sort(pngs, CompareNaturalPaths);
                    var frames = new List<BitmapSource>(pngs.Length);
                    for (int i = 0; i < pngs.Length; i++)
                    {
                        var bmp = TryLoadBmp(pngs[i]);
                        if (bmp != null) frames.Add(bmp);
                    }
                    return BuildUniformClip(frames.ToArray(), fps, loop, forcedDur);
                }
                string[] gifs = Directory.GetFiles(path, "*.gif");
                if (gifs.Length > 0)
                {
                    return LoadGifClip(gifs[0], loop, forcedDur);
                }
            }
            return null;
        }

        private static AnimClip LoadSpriteSheetClip(string sheetPath, int frameCount, double fps, bool loop, double forcedDur)
        {
            var sheet = TryLoadBmp(sheetPath);
            if (sheet == null || frameCount <= 0) return null;
            int fw = sheet.PixelWidth / frameCount;
            int fh = sheet.PixelHeight;
            if (fw <= 0 || fh <= 0) return null;

            var frames = new BitmapSource[frameCount];
            for (int i = 0; i < frameCount; i++)
            {
                var crop = new CroppedBitmap(sheet, new Int32Rect(i * fw, 0, fw, fh));
                crop.Freeze();
                frames[i] = crop;
            }
            return BuildUniformClip(frames, fps, loop, forcedDur);
        }

        private static AnimClip LoadGifClip(string gifPath, bool loop, double forcedDur)
        {
            if (!File.Exists(gifPath)) return null;
            using (var gif = Drawing.Image.FromFile(gifPath))
            {
                var dim = new DrawingImaging.FrameDimension(gif.FrameDimensionsList[0]);
                int count = gif.GetFrameCount(dim);
                if (count <= 0) return null;

                // Read per-frame GIF delays (PropertyTagFrameDelay = 0x5100, units of 1/100 sec)
                byte[] delayBytes = null;
                try
                {
                    var prop = gif.GetPropertyItem(0x5100);
                    if (prop != null) delayBytes = prop.Value;
                }
                catch { }

                var frames = new BitmapSource[count];
                var durs = new double[count];
                double total = 0.0;
                int w = gif.Width;
                int h = gif.Height;

                for (int i = 0; i < count; i++)
                {
                    gif.SelectActiveFrame(dim, i);
                    double sec = 0.06;
                    if (delayBytes != null && (i * 4 + 3) < delayBytes.Length)
                    {
                        int cs = BitConverter.ToInt32(delayBytes, i * 4);
                        if (cs > 0) sec = cs / 100.0;
                    }
                    sec = Math.Max(0.02, Math.Min(2.0, sec));
                    durs[i] = sec;
                    total += sec;

                    using (var bmp = new Drawing.Bitmap(w, h, DrawingImaging.PixelFormat.Format32bppArgb))
                    {
                        using (var g = Drawing.Graphics.FromImage(bmp))
                        {
                            g.Clear(Drawing.Color.Transparent);
                            g.CompositingMode = Drawing.Drawing2D.CompositingMode.SourceCopy;
                            g.DrawImage(gif, 0, 0, w, h);
                        }
                        var rect = new Drawing.Rectangle(0, 0, w, h);
                        var bd = bmp.LockBits(rect, DrawingImaging.ImageLockMode.ReadOnly, DrawingImaging.PixelFormat.Format32bppArgb);
                        try
                        {
                            int byteCount = Math.Abs(bd.Stride) * h;
                            var src = BitmapSource.Create(
                                w, h, 96, 96, PixelFormats.Bgra32, null,
                                bd.Scan0, byteCount, Math.Abs(bd.Stride));
                            src.Freeze();
                            frames[i] = src;
                        }
                        finally
                        {
                            bmp.UnlockBits(bd);
                        }
                    }
                }

                if (forcedDur > 0.05 && total > 0.001)
                {
                    double ratio = forcedDur / total;
                    for (int i = 0; i < durs.Length; i++) durs[i] *= ratio;
                    total = forcedDur;
                }

                return new AnimClip
                {
                    Frames = frames,
                    FrameDurations = durs,
                    TotalDuration = total,
                    Loop = loop
                };
            }
        }

        private static AnimClip BuildUniformClip(BitmapSource[] frames, double fps, bool loop, double forcedDur)
        {
            if (frames == null || frames.Length == 0) return null;
            double frameDur = (forcedDur > 0.05) ? (forcedDur / frames.Length) : (1.0 / Math.Max(1.0, fps));
            var durs = new double[frames.Length];
            for (int i = 0; i < durs.Length; i++) durs[i] = frameDur;
            return new AnimClip
            {
                Frames = frames,
                FrameDurations = durs,
                TotalDuration = frameDur * frames.Length,
                Loop = loop
            };
        }

        private static int CompareNaturalPaths(string a, string b)
        {
            string na = Path.GetFileNameWithoutExtension(a) ?? "";
            string nb = Path.GetFileNameWithoutExtension(b) ?? "";
            string pa = Regex.Replace(na, @"\d+", m => m.Value.PadLeft(10, '0'));
            string pb = Regex.Replace(nb, @"\d+", m => m.Value.PadLeft(10, '0'));
            return string.Compare(pa, pb, StringComparison.OrdinalIgnoreCase);
        }

        private static SpineCatRig TryLoadSpineRig(string spineDir, Dictionary<string, object> s)
        {
            try
            {
                string[] required = { "tail.png", "torso.png", "head_calm.png", "leg_bn.png", "leg_bf.png", "leg_fn.png", "leg_ff.png", "pose_0.png", "pose_1.png", "pose_6.png" };
                for (int i = 0; i < required.Length; i++)
                {
                    if (!File.Exists(Path.Combine(spineDir, required[i]))) return null;
                }

                double[] tc = GetVec2(s, "torsoCenter", 208.0, 210.0);
                double tcx = tc[0], tcy = tc[1];

                var tailD = GetDict(s, "tail");
                var torsoD = GetDict(s, "torso");
                var headCD = GetDict(s, "headCalm");
                var headSD = GetDict(s, "headShock") ?? headCD;
                var bnD = GetDict(s, "legBn");
                var bfD = GetDict(s, "legBf");
                var fnD = GetDict(s, "legFn");
                var ffD = GetDict(s, "legFf");

                double[] tailAt = GetVec2(tailD, "attach", 130, 184);
                double[] headAt = GetVec2(headCD, "attach", 264, 192);
                double[] bnAt = GetVec2(bnD, "attach", 132, 242);
                double[] bfAt = GetVec2(bfD, "attach", 176, 256);
                double[] fnAt = GetVec2(fnD, "attach", 250, 246);
                double[] ffAt = GetVec2(ffD, "attach", 278, 240);

                string shockHeadPath = Path.Combine(spineDir, "head_shock.png");
                if (!File.Exists(shockHeadPath)) shockHeadPath = Path.Combine(spineDir, "head_calm.png");
                string pose7Path = Path.Combine(spineDir, "pose_7.png");

                return new SpineCatRig
                {
                    Tail = SpineBoneTex.Load(Path.Combine(spineDir, "tail.png"), GetDbl(tailD, "px", 62), GetDbl(tailD, "py", 136), 1),
                    Torso = SpineBoneTex.Load(Path.Combine(spineDir, "torso.png"), GetDbl(torsoD, "px", 106), GetDbl(torsoD, "py", 66), 0),
                    HeadCalm = SpineBoneTex.Load(Path.Combine(spineDir, "head_calm.png"), GetDbl(headCD, "px", 58), GetDbl(headCD, "py", 106), 0),
                    HeadShock = SpineBoneTex.Load(shockHeadPath, GetDbl(headSD, "px", 40), GetDbl(headSD, "py", 102), 0),
                    LegBn = SpineBoneTex.Load(Path.Combine(spineDir, "leg_bn.png"), GetDbl(bnD, "px", 34), GetDbl(bnD, "py", 26), 2),
                    LegBf = SpineBoneTex.Load(Path.Combine(spineDir, "leg_bf.png"), GetDbl(bfD, "px", 24), GetDbl(bfD, "py", 22), 2),
                    LegFn = SpineBoneTex.Load(Path.Combine(spineDir, "leg_fn.png"), GetDbl(fnD, "px", 32), GetDbl(fnD, "py", 26), 2),
                    LegFf = SpineBoneTex.Load(Path.Combine(spineDir, "leg_ff.png"), GetDbl(ffD, "px", 32), GetDbl(ffD, "py", 26), 2),
                    Pose0 = TryLoadBmp(Path.Combine(spineDir, "pose_0.png")),
                    Pose1 = TryLoadBmp(Path.Combine(spineDir, "pose_1.png")),
                    Pose6 = TryLoadBmp(Path.Combine(spineDir, "pose_6.png")),
                    Pose7 = File.Exists(pose7Path) ? TryLoadBmp(pose7Path) : TryLoadBmp(Path.Combine(spineDir, "pose_6.png")),
                    TailX = tailAt[0] - tcx, TailY = tailAt[1] - tcy,
                    HeadX = headAt[0] - tcx, HeadY = headAt[1] - tcy,
                    BnX = bnAt[0] - tcx, BnY = bnAt[1] - tcy,
                    BfX = bfAt[0] - tcx, BfY = bfAt[1] - tcy,
                    FnX = fnAt[0] - tcx, FnY = fnAt[1] - tcy,
                    FfX = ffAt[0] - tcx, FfY = ffAt[1] - tcy,
                    QuadScale = GetDbl(s, "quadScale", 1.26),
                    KeyScale = GetDbl(s, "keyScale", 1.76)
                };
            }
            catch
            {
                return null;
            }
        }

        private static KeyboardPack TryLoadKeyboard(string dir)
        {
            try
            {
                string manifestPath = Path.Combine(dir, "keyboard.json");
                if (!File.Exists(manifestPath)) return null;
                var d = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(manifestPath, Encoding.UTF8));
                if (d == null) return null;

                var k = new KeyboardPack
                {
                    Id = GetStr(d, "id", Path.GetFileName(dir)),
                    Name = GetStr(d, "name", Path.GetFileName(dir)),
                    Order = GetInt(d, "order", 100),
                    DirPath = dir,
                    Layout = GetStr(d, "layout", "")
                };
                k.BaseFill = GetColor(d, "baseFill", k.BaseFill);
                k.BaseStroke = GetColor(d, "baseStroke", k.BaseStroke);
                k.WellFill = GetColor(d, "wellFill", k.WellFill);
                k.KeyBg = GetColor(d, "keyBg", k.KeyBg);
                k.KeyBorder = GetColor(d, "keyBorder", k.KeyBorder);
                k.AccentBg = GetColor(d, "accentBg", k.AccentBg);
                k.AccentBorder = GetColor(d, "accentBorder", k.AccentBorder);
                k.LitBg = GetColor(d, "litBg", k.LitBg);
                k.LitBorder = GetColor(d, "litBorder", k.LitBorder);
                k.GlowColor = GetColor(d, "glowColor", k.GlowColor);
                k.TextColor = GetColor(d, "textColor", k.TextColor);
                k.AccentTextColor = GetColor(d, "accentTextColor", k.AccentTextColor);
                k.LitTextColor = GetColor(d, "litTextColor", k.LitTextColor);
                k.PopupBg = GetColor(d, "popupBg", k.PopupBg);
                k.PopupBorder = GetColor(d, "popupBorder", k.PopupBorder);
                k.PopupText = GetColor(d, "popupText", k.PopupText);
                return k;
            }
            catch
            {
                return null;
            }
        }

        private static MousePack TryLoadMouse(string dir)
        {
            try
            {
                string manifestPath = Path.Combine(dir, "mouse.json");
                if (!File.Exists(manifestPath)) return null;
                var d = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(manifestPath, Encoding.UTF8));
                if (d == null) return null;

                string imgFile = GetStr(d, "image", "mouse.png");
                var sprite = TryLoadBmp(Path.Combine(dir, imgFile));
                if (sprite == null) return null;

                var m = new MousePack
                {
                    Id = GetStr(d, "id", Path.GetFileName(dir)),
                    Name = GetStr(d, "name", Path.GetFileName(dir)),
                    Order = GetInt(d, "order", 100),
                    DirPath = dir,
                    Sprite = sprite,
                    Width = GetDbl(d, "width", 82.0),
                    Height = GetDbl(d, "height", 80.0),
                    PadCenterX = GetDbl(d, "padCenterX", 128.0),
                    PadCenterY = GetDbl(d, "padCenterY", 552.0),
                    PadRangeX = GetDbl(d, "padRangeX", 32.0),
                    PadRangeY = GetDbl(d, "padRangeY", 40.0)
                };
                m.ClickGlowColor = GetColor(d, "clickGlowColor", m.ClickGlowColor);
                return m;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Import a custom Cat / Keyboard / Mouse skin pack from a folder or .zip archive!
        /// Automatically detects cat.json / keyboard.json / mouse.json (even inside one nested folder in a zip).
        /// </summary>
        public static PackImportResult ImportPack(string sourcePath, string packsRoot)
        {
            string tempExtract = null;
            try
            {
                string scanDir = sourcePath;
                if (File.Exists(sourcePath) && sourcePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    tempExtract = Path.Combine(Path.GetTempPath(), "ragdoll_pack_" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(tempExtract);
                    ZipFile.ExtractToDirectory(sourcePath, tempExtract);
                    scanDir = tempExtract;
                }
                else if (!Directory.Exists(sourcePath))
                {
                    return new PackImportResult { Success = false, Message = "找不到所选路径：" + sourcePath };
                }

                // Locate manifest at root or inside a single nested subfolder
                string manifestDir = FindManifestDir(scanDir);
                if (manifestDir == null)
                {
                    return new PackImportResult
                    {
                        Success = false,
                        Message = "未找到有效的皮肤配置文件（cat.json / keyboard.json / mouse.json）。\n请参考 docs/SKIN_GUIDE.md 检查目录结构。"
                    };
                }

                string packType, subRoot, manifestFile;
                if (File.Exists(Path.Combine(manifestDir, "cat.json")))
                {
                    packType = "cat"; subRoot = "cats"; manifestFile = "cat.json";
                }
                else if (File.Exists(Path.Combine(manifestDir, "keyboard.json")))
                {
                    packType = "keyboard"; subRoot = "keyboards"; manifestFile = "keyboard.json";
                }
                else
                {
                    packType = "mouse"; subRoot = "mice"; manifestFile = "mouse.json";
                }

                var d = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(manifestDir, manifestFile), Encoding.UTF8));
                string id = SanitizeId(GetStr(d, "id", Path.GetFileName(manifestDir)));
                string name = GetStr(d, "name", id);

                // Basic validation before copying
                if (packType == "cat")
                {
                    string[] req = { "back_body.png", "head_open.png", "paw_left.png", "paw_right.png" };
                    foreach (var f in req)
                    {
                        if (!File.Exists(Path.Combine(manifestDir, f)))
                            return new PackImportResult { Success = false, Message = "猫咪皮肤包缺少必需图片：" + f };
                    }
                }
                else if (packType == "mouse")
                {
                    string img = GetStr(d, "image", "mouse.png");
                    if (!File.Exists(Path.Combine(manifestDir, img)))
                        return new PackImportResult { Success = false, Message = "鼠标皮肤包缺少图片：" + img };
                }

                string destDir = Path.Combine(Path.Combine(packsRoot, subRoot), id);
                CopyDirectory(manifestDir, destDir);

                return new PackImportResult
                {
                    Success = true,
                    PackType = packType,
                    PackId = id,
                    PackName = name,
                    Message = "已成功导入并启用：" + name + "（" + id + "）"
                };
            }
            catch (Exception ex)
            {
                return new PackImportResult { Success = false, Message = "导入失败：" + ex.Message };
            }
            finally
            {
                if (tempExtract != null && Directory.Exists(tempExtract))
                {
                    try { Directory.Delete(tempExtract, true); } catch { }
                }
            }
        }

        private static string FindManifestDir(string dir)
        {
            if (HasManifest(dir)) return dir;
            foreach (var sub in Directory.GetDirectories(dir))
            {
                if (HasManifest(sub)) return sub;
            }
            return null;
        }

        private static bool HasManifest(string dir)
        {
            return File.Exists(Path.Combine(dir, "cat.json"))
                || File.Exists(Path.Combine(dir, "keyboard.json"))
                || File.Exists(Path.Combine(dir, "mouse.json"));
        }

        private static string SanitizeId(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "custom_" + DateTime.Now.Ticks;
            var sb = new StringBuilder();
            foreach (char c in raw)
            {
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-') sb.Append(c);
            }
            string res = sb.ToString().Trim('_');
            return string.IsNullOrEmpty(res) ? "custom_pack" : res;
        }

        private static void CopyDirectory(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (string file in Directory.GetFiles(src))
            {
                File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true);
            }
            foreach (string sub in Directory.GetDirectories(src))
            {
                CopyDirectory(sub, Path.Combine(dst, Path.GetFileName(sub)));
            }
        }

        private static void ParseEye(Dictionary<string, object> d, EyeSpec e)
        {
            if (d == null) return;
            e.Cx = GetDbl(d, "cx", e.Cx);
            e.Cy = GetDbl(d, "cy", e.Cy);
            e.ClipRx = GetDbl(d, "clipRx", e.ClipRx);
            e.ClipRy = GetDbl(d, "clipRy", e.ClipRy);
            e.PupilDiam = GetDbl(d, "pupilDiam", e.PupilDiam);
            e.IrisInner = GetColor(d, "irisInner", e.IrisInner);
            e.IrisMid = GetColor(d, "irisMid", e.IrisMid);
            e.IrisOuter = GetColor(d, "irisOuter", e.IrisOuter);
            e.PupilCenter = GetColor(d, "pupilCenter", e.PupilCenter);
            e.PupilEdge = GetColor(d, "pupilEdge", e.PupilEdge);
            e.HlSize = GetDbl(d, "hlSize", e.HlSize);
            e.HlAlpha = (byte)Math.Max(0, Math.Min(255, GetInt(d, "hlAlpha", e.HlAlpha)));
        }

        private static Dictionary<string, object> GetDict(Dictionary<string, object> d, string key)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v)) return v as Dictionary<string, object>;
            return null;
        }

        private static string GetStr(Dictionary<string, object> d, string key, string def)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null) return v.ToString();
            return def;
        }

        private static int GetInt(Dictionary<string, object> d, string key, int def)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null)
            {
                try { return Convert.ToInt32(v); } catch { }
            }
            return def;
        }

        private static double GetDbl(Dictionary<string, object> d, string key, double def)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null)
            {
                try { return Convert.ToDouble(v); } catch { }
            }
            return def;
        }

        private static bool GetBool(Dictionary<string, object> d, string key, bool def)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null)
            {
                try { return Convert.ToBoolean(v); } catch { }
            }
            return def;
        }

        private static double[] GetVec2(Dictionary<string, object> d, string key, double dx, double dy)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v))
            {
                var arr = v as object[];
                if (arr != null && arr.Length >= 2)
                {
                    try { return new[] { Convert.ToDouble(arr[0]), Convert.ToDouble(arr[1]) }; } catch { }
                }
                var list = v as System.Collections.IList;
                if (list != null && list.Count >= 2)
                {
                    try { return new[] { Convert.ToDouble(list[0]), Convert.ToDouble(list[1]) }; } catch { }
                }
            }
            return new[] { dx, dy };
        }

        private static Color GetColor(Dictionary<string, object> d, string key, Color def)
        {
            string hex = GetStr(d, key, null);
            if (string.IsNullOrEmpty(hex)) return def;
            try
            {
                object parsed = ColorConverter.ConvertFromString(hex);
                if (parsed is Color) return (Color)parsed;
            }
            catch { }
            return def;
        }
    }
}
