using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace RagdollClack
{
    /// <summary>
    /// Live2D-style GPU Triangle-Mesh Head Ear Rig (28x28 = 1,568 triangles):
    /// - Strictly isolates deformation to the Left & Right ear pinnae ABOVE the eye cutouts (weight = 0 on face/eyes/cheeks/mane!),
    ///   so live tracking eyes, glasses, bows, and crowns stay 100.0% pixel-locked with zero distortion.
    /// - Drives authentic feline ear physics:
    ///     1. Spontaneous crisp single-ear twitch (with occasional double-flick & sleepy dream micro-twitch!)
    ///     2. Acoustic micro-flick toward left/right keypresses
    ///     3. Soft Airplane Ears (飞机耳) during petting, drowsy nodding, and deep sleep
    ///     4. Alert forward ear perk during fast typing Combo Focus mode
    /// </summary>
    internal sealed class LiveHeadEarMeshView : Grid
    {
        public const int GridN = 28;
        public const double CanvasW = 640.0;
        public const double CanvasH = 640.0;

        private readonly Viewport3D _viewport;
        private readonly MeshGeometry3D _mesh;
        private readonly GeometryModel3D _model;
        private readonly Point3D[] _verts = new Point3D[(GridN + 1) * (GridN + 1)];
        private readonly double[] _baseX = new double[(GridN + 1) * (GridN + 1)];
        private readonly double[] _baseY = new double[(GridN + 1) * (GridN + 1)];
        private readonly double[] _weightL = new double[(GridN + 1) * (GridN + 1)];
        private readonly double[] _weightR = new double[(GridN + 1) * (GridN + 1)];

        private DiffuseMaterial _matOpen;
        private DiffuseMaterial _matBlink;
        private DiffuseMaterial _matHappy;
        private int _activeExpr = -1; // 0=open, 1=blink, 2=happy
        private bool _isReady = false;

        // Anatomical ear pivots for current CatPack
        private double _pivotLX = 212.0, _pivotLY = 132.0;
        private double _pivotRX = 428.0, _pivotRY = 132.0;
        private double _motionScale = 1.0;

        // Crisp independent Left & Right ear springs + smooth airplane-ear spring
        private readonly TailSpring1D _twitchL = new TailSpring1D(0.0, 26.0, 0.42);
        private readonly TailSpring1D _twitchR = new TailSpring1D(0.0, 26.0, 0.42);
        private readonly TailSpring1D _poseL = new TailSpring1D(0.0, 7.2, 0.78);
        private readonly TailSpring1D _poseR = new TailSpring1D(0.0, 7.2, 0.78);
        private readonly Random _rng = new Random();

        private double _nextTwitchIn = 3.2;
        private double _doubleFlickDelay = -1.0;
        private bool _doubleFlickIsLeft = true;
        private double _lastDegL = double.NaN;
        private double _lastDegR = double.NaN;

        public bool IsReady { get { return _isReady; } }
        public double CurrentDegL { get { return _poseL.X + _twitchL.X; } }
        public double CurrentDegR { get { return _poseR.X + _twitchR.X; } }

        public bool IsDeforming
        {
            get
            {
                if (!_isReady) return false;
                return Math.Abs(CurrentDegL) > 0.14 || Math.Abs(CurrentDegR) > 0.14
                    || Math.Abs(_twitchL.V) > 2.0 || Math.Abs(_twitchR.V) > 2.0
                    || Math.Abs(_poseL.V) > 1.2 || Math.Abs(_poseR.V) > 1.2;
            }
        }

        public LiveHeadEarMeshView()
        {
            Width = CanvasW;
            Height = CanvasH;
            IsHitTestVisible = false;

            _mesh = new MeshGeometry3D();
            var uvs = new PointCollection((GridN + 1) * (GridN + 1));
            var indices = new Int32Collection(GridN * GridN * 6);
            int idx = 0;
            for (int r = 0; r <= GridN; r++)
            {
                double v = r / (double)GridN;
                double y = v * CanvasH;
                for (int c = 0; c <= GridN; c++)
                {
                    double u = c / (double)GridN;
                    double x = u * CanvasW;
                    _baseX[idx] = x;
                    _baseY[idx] = y;
                    _verts[idx] = new Point3D(x, -y, 1.0);
                    uvs.Add(new Point(u, v));
                    idx++;
                }
            }
            for (int r = 0; r < GridN; r++)
            {
                for (int c = 0; c < GridN; c++)
                {
                    int i00 = r * (GridN + 1) + c;
                    int i10 = i00 + 1;
                    int i01 = (r + 1) * (GridN + 1) + c;
                    int i11 = i01 + 1;
                    // r+1 goes DOWN (y3D decreases), so CCW facing +Z is (i00, i01, i11) & (i00, i11, i10)
                    indices.Add(i00); indices.Add(i01); indices.Add(i11);
                    indices.Add(i00); indices.Add(i11); indices.Add(i10);
                }
            }
            uvs.Freeze();
            indices.Freeze();
            _mesh.TextureCoordinates = uvs;
            _mesh.TriangleIndices = indices;
            _mesh.Positions = new Point3DCollection(_verts);

            _model = new GeometryModel3D(_mesh, null);

            var group = new Model3DGroup();
            group.Children.Add(new AmbientLight(Colors.White));
            group.Children.Add(_model);

            _viewport = new Viewport3D
            {
                Width = CanvasW,
                Height = CanvasH,
                IsHitTestVisible = false,
                Camera = new OrthographicCamera
                {
                    Position = new Point3D(CanvasW * 0.5, -CanvasH * 0.5, 100.0),
                    LookDirection = new Vector3D(0, 0, -1),
                    UpDirection = new Vector3D(0, 1, 0),
                    Width = CanvasW
                }
            };
            _viewport.Children.Add(new ModelVisual3D { Content = group });
            Children.Add(_viewport);
            Visibility = Visibility.Collapsed;
        }

        private static DiffuseMaterial MakeFrozenMat(BitmapSource bmp)
        {
            if (bmp == null) return null;
            var brush = new ImageBrush(bmp) { Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality);
            brush.Freeze();
            var mat = new DiffuseMaterial(brush);
            mat.Freeze();
            return mat;
        }

        private static double SmoothStep(double e0, double e1, double x)
        {
            if (Math.Abs(e1 - e0) < 1e-6) return x >= e1 ? 1.0 : 0.0;
            double t = (x - e0) / (e1 - e0);
            if (t < 0.0) t = 0.0;
            else if (t > 1.0) t = 1.0;
            return t * t * (3.0 - 2.0 * t);
        }

        public void ConfigureForCat(CatPack cat, BitmapSource headOpen, BitmapSource headBlink, BitmapSource headHappy)
        {
            if (headOpen == null)
            {
                _isReady = false;
                _model.Material = null;
                Visibility = Visibility.Collapsed;
                return;
            }

            _matOpen = MakeFrozenMat(headOpen);
            _matBlink = MakeFrozenMat(headBlink ?? headOpen);
            _matHappy = MakeFrozenMat(headHappy ?? headBlink ?? headOpen);
            _activeExpr = -1;
            SetExpression(0);

            double eyeFloorY, crownCenterX, crownHalfGap;
            _motionScale = 1.0;
            string id = cat != null ? (cat.Id ?? "") : "";
            if (cat != null && cat.HasEarConfig)
            {
                _pivotLX = cat.EarLeftX; _pivotLY = cat.EarLeftY;
                _pivotRX = cat.EarRightX; _pivotRY = cat.EarRightY;
                eyeFloorY = cat.EarEyeFloorY;
                crownCenterX = (_pivotLX + _pivotRX) * 0.5;
                crownHalfGap = cat.EarCrownHalfGap;
                _motionScale = cat.EarMotionScale;
            }
            else if (string.Equals(id, "agou", StringComparison.OrdinalIgnoreCase))
            {
                _pivotLX = 212.0; _pivotLY = 132.0;
                _pivotRX = 428.0; _pivotRY = 132.0;
                eyeFloorY = 152.0;
                crownCenterX = 320.0;
                crownHalfGap = 24.0;
            }
            else if (string.Equals(id, "chenpi", StringComparison.OrdinalIgnoreCase))
            {
                _pivotLX = 262.0; _pivotLY = 140.0;
                _pivotRX = 378.0; _pivotRY = 140.0;
                eyeFloorY = 152.0;
                crownCenterX = 320.0;
                crownHalfGap = 18.0;
            }
            else
            {
                var eyes = (cat != null && cat.Eyes != null) ? cat.Eyes : new CatEyesConfig();
                double avgEyeCy = (eyes.Left.Cy + eyes.Right.Cy) * 0.5;
                crownCenterX = (eyes.Left.Cx + eyes.Right.Cx) * 0.5;
                _pivotLX = eyes.Left.Cx - 26.0;
                _pivotRX = eyes.Right.Cx + 26.0;
                _pivotLY = avgEyeCy - 52.0;
                _pivotRY = avgEyeCy - 52.0;
                eyeFloorY = avgEyeCy - 36.0;
                crownHalfGap = 20.0;
            }

            // Precompute exact per-vertex anatomical Left/Right ear weights (STRICTLY 0 on eyes, nose, cheeks, crown center!)
            int count = _verts.Length;
            for (int i = 0; i < count; i++)
            {
                double x = _baseX[i];
                double y = _baseY[i];
                if (y >= eyeFloorY)
                {
                    _weightL[i] = 0.0;
                    _weightR[i] = 0.0;
                    continue;
                }
                double vy = SmoothStep(eyeFloorY, _pivotLY - 34.0, y);
                double hxL = SmoothStep(crownCenterX - crownHalfGap, _pivotLX - 8.0, x);
                double hxR = SmoothStep(crownCenterX + crownHalfGap, _pivotRX + 8.0, x);
                _weightL[i] = vy * hxL;
                _weightR[i] = vy * hxR;
            }

            _twitchL.Snap(0.0);
            _twitchR.Snap(0.0);
            _poseL.Snap(0.0);
            _poseR.Snap(0.0);
            _lastDegL = double.NaN;
            _lastDegR = double.NaN;
            _isReady = true;
            RebuildMesh(0.0, 0.0);
        }

        public void SetExpression(int expr) // 0=open, 1=blink, 2=happy
        {
            if (!_isReady || expr == _activeExpr) return;
            _activeExpr = expr;
            _model.Material = (expr == 2) ? _matHappy : ((expr == 1) ? _matBlink : _matOpen);
        }

        /// <summary>
        /// Triggers a crisp single-ear feline twitch (negative left / positive right = outward snap!).
        /// </summary>
        public void TriggerEarTwitch(bool leftEar, double strength = 1.0)
        {
            if (!_isReady) return;
            double impulse = (180.0 + _rng.NextDouble() * 85.0) * strength;
            if (leftEar) _twitchL.V -= impulse;
            else _twitchR.V += impulse;
        }

        /// <summary>
        /// Subtle acoustic ear micro-twitch toward keyboard side when typing!
        /// </summary>
        public void PulseAcousticKey(bool isLeftSide)
        {
            if (!_isReady) return;
            if (_rng.NextDouble() > 0.24) return;
            TriggerEarTwitch(isLeftSide, 0.34);
        }

        /// <summary>
        /// Immediately snaps ears to exact angles (for selftest visual verification!).
        /// </summary>
        public void SnapEarAngles(double degL, double degR)
        {
            if (!_isReady) return;
            _twitchL.Snap(0.0);
            _twitchR.Snap(0.0);
            _poseL.Snap(degL);
            _poseR.Snap(degR);
            RebuildMesh(degL, degR);
        }

        public void Step(double dt, bool isPetting, bool isDrowsy, double sleepCurve, double focusLevel, double scruffLift = 0.0)
        {
            if (!_isReady) return;

            // 1. Spontaneous feline ear twitches (frequent when awake, rare tiny dream twitch when sleeping!)
            if (!isPetting && scruffLift < 0.25)
            {
                _nextTwitchIn -= dt;
                if (_nextTwitchIn <= 0.0)
                {
                    bool left = (_rng.Next(2) == 0);
                    if (sleepCurve > 0.6)
                    {
                        // Tiny adorable dream twitch while asleep!
                        TriggerEarTwitch(left, 0.42);
                        _nextTwitchIn = 7.5 + _rng.NextDouble() * 9.0;
                    }
                    else
                    {
                        TriggerEarTwitch(left, isDrowsy ? 0.55 : 0.95);
                        if (!isDrowsy && _rng.NextDouble() < 0.28)
                        {
                            // Classic cat rapid double-flick!
                            _doubleFlickDelay = 0.16;
                            _doubleFlickIsLeft = left;
                        }
                        _nextTwitchIn = 3.2 + _rng.NextDouble() * 5.2;
                    }
                }
            }
            if (_doubleFlickDelay > 0.0)
            {
                _doubleFlickDelay -= dt;
                if (_doubleFlickDelay <= 0.0)
                    TriggerEarTwitch(_doubleFlickIsLeft, 0.78);
            }

            // 2. Emotional Ear Posture Target (Airplane Ears on scruff-lift/pet/sleep, Alert Perk on fast Combo Focus!)
            double targetOutwardDeg = 0.0;
            if (scruffLift > 0.04)
                targetOutwardDeg = 25.0 * scruffLift;            // Helpless cute scruff-lifted airplane ears!
            else if (isPetting)
                targetOutwardDeg = 22.0;                         // Blissful soft airplane ears (飞机耳)!
            else if (sleepCurve > 0.02)
                targetOutwardDeg = 14.5 * sleepCurve;            // Relaxed sleepy ear droop
            else if (isDrowsy)
                targetOutwardDeg = 9.5;                          // Drowsy heavy ears
            else if (focusLevel > 0.05)
                targetOutwardDeg = -5.5 * focusLevel;            // Crisp alert inward hunter perk during fast typing!

            _poseL.Target = -targetOutwardDeg;
            _poseR.Target =  targetOutwardDeg;

            _twitchL.Step(dt);
            _twitchR.Step(dt);
            _poseL.Step(dt);
            _poseR.Step(dt);

            double degL = Math.Max(-32.0, Math.Min(12.0, _poseL.X + _twitchL.X));
            double degR = Math.Max(-12.0, Math.Min(32.0, _poseR.X + _twitchR.X));

            if (double.IsNaN(_lastDegL) || Math.Abs(degL - _lastDegL) > 0.04 || Math.Abs(degR - _lastDegR) > 0.04)
            {
                RebuildMesh(degL, degR);
            }
        }

        private void RebuildMesh(double degL, double degR)
        {
            degL *= _motionScale;
            degR *= _motionScale;
            _lastDegL = degL;
            _lastDegR = degR;

            double radL = degL * (Math.PI / 180.0);
            double radR = degR * (Math.PI / 180.0);
            // Extra gentle downward fold when ears flatten outward into airplane ears!
            double droopL = Math.Max(0.0, -degL) * 0.42;
            double droopR = Math.Max(0.0,  degR) * 0.42;

            int count = _verts.Length;
            for (int i = 0; i < count; i++)
            {
                double x = _baseX[i];
                double y = _baseY[i];
                double wl = _weightL[i];
                double wr = _weightR[i];

                if (wl > 0.0001)
                {
                    double a = radL * wl;
                    double c = Math.Cos(a), s = Math.Sin(a);
                    double dx = x - _pivotLX;
                    double dy = y - _pivotLY;
                    x = _pivotLX + dx * c - dy * s;
                    y = _pivotLY + dx * s + dy * c + droopL * wl;
                }
                else if (wr > 0.0001)
                {
                    double a = radR * wr;
                    double c = Math.Cos(a), s = Math.Sin(a);
                    double dx = x - _pivotRX;
                    double dy = y - _pivotRY;
                    x = _pivotRX + dx * c - dy * s;
                    y = _pivotRY + dx * s + dy * c + droopR * wr;
                }

                _verts[i] = new Point3D(x, -y, 1.0);
            }
            _mesh.Positions = new Point3DCollection(_verts);
        }
    }
}
