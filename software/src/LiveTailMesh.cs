using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace RagdollClack
{
    /// <summary>
    /// Smooth 1D damped spring for organic cat tail bones.
    /// </summary>
    internal sealed class TailSpring1D
    {
        public double X;
        public double V;
        public double Target;
        public double Freq;
        public double Damp;

        public TailSpring1D(double init, double freq, double damp)
        {
            X = init;
            Target = init;
            V = 0.0;
            Freq = freq;
            Damp = damp;
        }

        public double Step(double dt)
        {
            double a = (Target - X) * Freq * Freq - 2.0 * Damp * Freq * V;
            V += a * dt;
            X += V * dt;
            return X;
        }

        public void Snap(double val)
        {
            X = val;
            Target = val;
            V = 0.0;
        }
    }

    /// <summary>
    /// Live2D / Spine-2D equivalent GPU Triangle-Mesh 9-Bone Skinned Centered Cat Tail
    /// with TRUE CASCADED TRAVELING-WAVE PHYSICS:
    /// - Anchored behind the exact center of the cat's back (X = 320), able to sweep smoothly
    ///   across behind the body to BOTH the right AND left sides!
    /// - Cascaded side-propagation chain (_sideChain[0..8]) eliminates stiff windshield-wiper motion:
    ///   base initiates every turn while mid-tail & fluffy tip trail behind in a fluid S-whip with elastic follow-through!
    /// - Dual incommensurate traveling S-waves + propagating typing ripples keep motion constantly alive & organic.
    /// - EmissiveMaterial preserves 100% exact 1:1 sRGB hand-painted fur texture detail (zero 3D lighting washout).
    /// </summary>
    internal sealed class LiveTailMeshView : Grid
    {
        public const int Rows = 40;
        public const int Cols = 6;
        public const int BoneCount = 9;
        public const double CanvasW = 640.0;
        public const double CanvasH = 640.0;

        private readonly Viewport3D _viewport;
        private readonly MeshGeometry3D _mesh;
        private readonly GeometryModel3D _model;
        private readonly Point3D[] _verts = new Point3D[(Rows + 1) * (Cols + 1)];
        private readonly TailSpring1D[] _bones = new TailSpring1D[BoneCount];
        private readonly double[] _sideChain = new double[BoneCount];     // Cascaded delayed side sign per bone!
        private readonly double[] _rippleEnergy = new double[BoneCount];  // Propagating typing/pet ripple wave!
        private readonly double[] _spineX = new double[Rows + 1];
        private readonly double[] _spineY = new double[Rows + 1];
        private readonly double[] _normX = new double[Rows + 1];
        private readonly double[] _normY = new double[Rows + 1];
        private readonly Random _rng = new Random();

        public double RootX = 320.0;
        public double RootY = 524.0;
        public double TailLength = 428.0;
        public double TailWidth = 148.0;

        private double _targetSide = 1.0;        // +1 = Right side, -1 = Left side
        private double _baseSideVel = 0.0;
        private double[] _activePose = PoseClassicS;
        private double _poseTimer = 4.5;
        private double _wavePhaseA = 0.0;
        private double _wavePhaseB = 1.7;
        private double _flickTimer = 2.2;
        private double _flickDir = 1.0;
        private double _flickAmp = 0.0;
        private bool _hasTexture = false;

        // Right-side base poses (Bone 0 = base exit angle from UP; Bones 1..8 = incremental bend degrees)
        public static readonly double[] PoseClassicS   = { 92,  -6, -15, -24, -25, -16,   6,  20,  24 };
        public static readonly double[] PoseTipCurlIn  = { 92,  -6, -14, -22, -24, -18, -18, -26, -24 };
        public static readonly double[] PoseTipFlick   = { 90,  -4, -12, -20, -22,  -6,  18,  30,  28 };
        public static readonly double[] PoseLazyLow    = { 95,  -5, -12, -18, -20, -14,   2,  12,  12 };
        public static readonly double[] PosePerkyTall  = { 80, -12, -20, -26, -20,  -6,  16,  30,  32 };
        public static readonly double[] PoseHappyHook  = { 78, -14, -20, -24, -20,  -8,  20,  36,  38 };
        public static readonly double[] PoseSleepDrape = { 92,  -8, -16, -24, -28, -24, -18, -10,  -4 };
        // Straight down the exact center behind the pelvis (180° = straight down), swinging symmetrically left <-> right!
        public static readonly double[] PoseScruffHang = { 180,  0,   0,   0,   0,   0,   0,   0,   0 };

        private static readonly double[][] IdlePoses =
        {
            PoseClassicS,
            PoseTipCurlIn,
            PoseTipFlick,
            PoseLazyLow,
            PosePerkyTall,
            PoseClassicS
        };

        public bool HasTexture { get { return _hasTexture; } }
        public double SideSign { get { return _targetSide; } }

        public bool IsActiveMotion
        {
            get
            {
                if (!_hasTexture) return false;
                return Math.Abs(_sideChain[0] - _sideChain[BoneCount - 1]) > 0.04
                    || Math.Abs(_bones[0].V) > 4.0
                    || Math.Abs(_bones[7].V) > 6.0;
            }
        }

        public LiveTailMeshView()
        {
            Width = CanvasW;
            Height = CanvasH;
            IsHitTestVisible = false;

            // Softer damping on upper tip bones gives natural feline whip & elastic follow-through!
            for (int b = 0; b < BoneCount; b++)
            {
                double u = b / (double)(BoneCount - 1);
                double freq = 4.6 + u * 4.2;
                double damp = 0.78 - u * 0.24; // Tip is noticeably springier & silkier!
                _bones[b] = new TailSpring1D(PoseClassicS[b], freq, damp);
                _sideChain[b] = 1.0;
                _rippleEnergy[b] = 0.0;
            }

            _mesh = new MeshGeometry3D();
            var uvs = new PointCollection((Rows + 1) * (Cols + 1));
            var indices = new Int32Collection(Rows * Cols * 6);
            for (int r = 0; r <= Rows; r++)
            {
                // Smart UV mapping: bottom 22% of mesh sits hidden behind the spine;
                // compress root UV slightly so ALL rich plush fur detail lives on the visible 78% of the tail!
                double t = r / (double)Rows;
                double vTex = t < 0.22
                    ? 1.0 - (t / 0.22) * 0.08
                    : 0.92 - ((t - 0.22) / 0.78) * 0.92;
                for (int c = 0; c <= Cols; c++)
                {
                    double u = c / (double)Cols;
                    uvs.Add(new Point(u, vTex));
                }
            }
            for (int r = 0; r < Rows; r++)
            {
                for (int c = 0; c < Cols; c++)
                {
                    int i00 = r * (Cols + 1) + c;
                    int i10 = i00 + 1;
                    int i01 = (r + 1) * (Cols + 1) + c;
                    int i11 = i01 + 1;
                    indices.Add(i00); indices.Add(i10); indices.Add(i11);
                    indices.Add(i00); indices.Add(i11); indices.Add(i01);
                }
            }
            uvs.Freeze();
            indices.Freeze();
            _mesh.TextureCoordinates = uvs;
            _mesh.TriangleIndices = indices;

            _model = new GeometryModel3D(_mesh, null);

            // DiffuseMaterial + White AmbientLight preserves full alpha on transparent windows and 1:1 sRGB texture colors!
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

        public void ConfigureForCat(BitmapSource tailTex, string catId, double breedScale,
                                    double customRootX = 0, double customRootY = 0, double customLength = 0, double customWidth = 0)
        {
            if (tailTex == null)
            {
                _hasTexture = false;
                _model.Material = null;
                Visibility = Visibility.Collapsed;
                return;
            }

            var brush = new ImageBrush(tailTex) { Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality);
            brush.Freeze();
            var mat = new DiffuseMaterial(brush);
            mat.Freeze();
            _model.Material = mat;
            _hasTexture = true;

            if (customLength > 10.0 && customWidth > 10.0)
            {
                RootX = customRootX > 10.0 ? customRootX : 320.0;
                RootY = customRootY > 10.0 ? customRootY : 526.0;
                TailLength = customLength * breedScale;
                TailWidth = customWidth * breedScale;
            }
            else if (string.Equals(catId, "agou", StringComparison.OrdinalIgnoreCase))
            {
                RootX = 320.0;
                RootY = 526.0;
                TailLength = 452.0 * breedScale;
                TailWidth = 144.0 * breedScale;
            }
            else
            {
                RootX = 320.0;
                RootY = 526.0;
                TailLength = 418.0 * breedScale;
                TailWidth = 152.0 * breedScale;
            }

            Visibility = Visibility.Visible;
            SnapToSideAndPose(_targetSide, _activePose);
        }

        public void ConfigureForScruffHang(BitmapSource tailTex, double rootX, double rootY, double tailLen, double tailWidth)
        {
            if (tailTex == null)
            {
                _hasTexture = false;
                _model.Material = null;
                Visibility = Visibility.Collapsed;
                return;
            }

            var brush = new ImageBrush(tailTex) { Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality);
            brush.Freeze();
            var mat = new DiffuseMaterial(brush);
            mat.Freeze();
            _model.Material = mat;
            _hasTexture = true;

            RootX = rootX;
            RootY = rootY;
            TailLength = tailLen;
            TailWidth = tailWidth;

            for (int b = 0; b < BoneCount; b++)
            {
                _sideChain[b] = 1.0;
                _rippleEnergy[b] = 0.0;
                _bones[b].Snap(PoseScruffHang[b]);
            }
            RebuildVertices(0.0, 0.0, 0.0, 0.0);
        }

        /// <summary>
        /// Real-time lively hanging tail wagging + drag pendulum whip while the cat is lifted by the scruff!
        /// </summary>
        public void StepScruffHang(double dt, double nowSec, double dragSwingAngle, double dragSwingVel)
        {
            if (!_hasTexture) return;

            _wavePhaseA += dt * 4.8;
            _wavePhaseB += dt * 2.7;

            // Symmetrical left <-> right pendulum wag around straight down (180°) + drag inertia whip!
            double baseWag = Math.Sin(_wavePhaseA) * 20.0 + Math.Sin(_wavePhaseB) * 6.5;
            double dragWhip = Math.Max(-28.0, Math.Min(28.0, dragSwingAngle * 1.15 + dragSwingVel * 0.065));
            double rootAngle = Math.Max(142.0, Math.Min(218.0, 180.0 + baseWag + dragWhip));

            for (int b = 0; b < BoneCount; b++)
            {
                double u = b / (double)(BoneCount - 1);
                if (b == 0)
                {
                    _bones[0].Target = rootAngle;
                }
                else
                {
                    double travA = Math.Sin(_wavePhaseA - b * 0.62) * (7.5 + u * 15.0);
                    double travB = Math.Sin(_wavePhaseB - b * 0.45) * 4.0;
                    double inertia = -dragSwingVel * 0.024 * u;
                    _bones[b].Target = travA + travB + inertia;
                }
                _bones[b].Step(dt);
            }

            double tipWhip = Math.Sin(_wavePhaseA - 4.8) * 6.5;
            RebuildVertices(0.0, 0.0, tipWhip, 0.0);
        }

        /// <summary>
        /// Injects a real propagating wave ripple starting near the base and whipping organically up to the tip!
        /// </summary>
        public void PulseTypingFlick(double strength = 1.0)
        {
            if (!_hasTexture) return;
            double dir = (_rng.Next(2) == 0 ? 1.0 : -1.0) * strength;
            _rippleEnergy[1] += dir * 18.0;
            _rippleEnergy[2] += dir * 28.0;
            _bones[6].V += dir * 48.0;
            _bones[7].V += dir * 82.0;
            _bones[8].V += dir * 105.0;
        }

        public void SnapToSideAndPose(double sideSign, double[] pose)
        {
            _targetSide = sideSign >= 0 ? 1.0 : -1.0;
            _baseSideVel = 0.0;
            _activePose = pose ?? PoseClassicS;
            for (int b = 0; b < BoneCount; b++)
            {
                _sideChain[b] = _targetSide;
                _rippleEnergy[b] = 0.0;
                _bones[b].Snap(_activePose[b] * _targetSide);
            }
            RebuildVertices(0.0, 0.0, 0.0, 0.0);
        }

        public void Step(double dt, double nowSec, bool isPetting, bool isDrowsy, double sleepCurve,
                         double bodyLeanX, double bodyBreathY, double sleepBreathPhase, double focusLevel = 0.0)
        {
            if (!_hasTexture) return;

            // 1. Advance dual incommensurate traveling wave clocks (speeds up lively during fast Combo Focus!)
            double speedA = isPetting ? 5.2 : (sleepCurve > 0.35 ? 1.15 : (isDrowsy ? 1.55 : (2.55 + focusLevel * 2.1)));
            double speedB = isPetting ? 3.1 : (sleepCurve > 0.35 ? 0.65 : (isDrowsy ? 0.90 : (1.48 + focusLevel * 1.1)));
            _wavePhaseA += dt * speedA;
            _wavePhaseB += dt * speedB;

            // 2. Propagate typing/pet ripple energy smoothly from base -> tip!
            double propRate = 1.0 - Math.Exp(-14.0 * dt);
            double dampRate = Math.Pow(0.08, dt);
            for (int b = BoneCount - 1; b >= 1; b--)
            {
                _rippleEnergy[b] += (_rippleEnergy[b - 1] * 1.06 - _rippleEnergy[b]) * propRate;
                _rippleEnergy[b] *= dampRate;
            }
            _rippleEnergy[0] *= Math.Pow(0.02, dt);

            // 3. Cute spontaneous cat tip-flicks during awake idle!
            if (!isPetting && !isDrowsy && sleepCurve < 0.1)
            {
                _flickTimer -= dt;
                if (_flickTimer <= 0.0)
                {
                    _flickDir = (_rng.Next(2) == 0) ? 1.0 : -1.0;
                    _flickAmp = 14.0 + _rng.NextDouble() * 18.0;
                    _flickTimer = 1.8 + _rng.NextDouble() * 3.4;
                }
            }
            _flickAmp *= Math.Pow(0.06, dt);

            // 4. Organic state machine: switch sides or shift curl gracefully!
            if (sleepCurve <= 0.15 && !isPetting && !isDrowsy)
            {
                _poseTimer -= dt;
                if (_poseTimer <= 0.0)
                {
                    if (_rng.NextDouble() < 0.34)
                    {
                        _targetSide = -_targetSide;
                        _activePose = (_rng.NextDouble() < 0.55) ? PoseClassicS : PosePerkyTall;
                    }
                    else
                    {
                        _activePose = IdlePoses[_rng.Next(IdlePoses.Length)];
                    }
                    _poseTimer = 3.6 + _rng.NextDouble() * 4.8;
                }
            }

            // 5. CASCADED SIDE-PROPAGATION CHAIN (base turns first, mid & tip trail in a fluid feline S-whip!)
            double sideAccel = (_targetSide - _sideChain[0]) * 11.5 - 2.0 * 0.82 * Math.Sqrt(11.5) * _baseSideVel;
            _baseSideVel += sideAccel * dt;
            _sideChain[0] += _baseSideVel * dt;
            if (_sideChain[0] > 1.08) _sideChain[0] = 1.08;
            if (_sideChain[0] < -1.08) _sideChain[0] = -1.08;

            for (int b = 1; b < BoneCount; b++)
            {
                // Slightly softer follow rate toward tip creates authentic overlapping whip delay!
                double followSpeed = 13.5 - b * 0.85;
                double k = 1.0 - Math.Exp(-followSpeed * dt);
                _sideChain[b] += (_sideChain[b - 1] - _sideChain[b]) * k;
            }

            // 6. Compute per-bone target angles combining Pose + Cascaded Side + Traveling S-Waves + Whip Lag!
            double[] pose = sleepCurve > 0.15 ? PoseSleepDrape
                          : (isPetting ? PoseHappyHook
                          : (isDrowsy ? PoseLazyLow
                          : (focusLevel > 0.45 ? PosePerkyTall : _activePose)));

            double waveAmp = isPetting ? 17.5 : (sleepCurve > 0.35 ? 2.6 : (isDrowsy ? 5.5 : (12.8 + focusLevel * 5.2)));

            for (int b = 0; b < BoneCount; b++)
            {
                double u = b / (double)(BoneCount - 1);
                double sLocal = _sideChain[b];
                double baseDeg = pose[b] * sLocal;

                // TRUE TRAVELING S-WAVE: phase delays linearly along the spine (b * 0.62 rad)!
                double travA = Math.Sin(_wavePhaseA - b * 0.62);
                double travB = Math.Sin(_wavePhaseB - b * 0.44) * 0.45;
                double ampProfile = (b == 0) ? 0.32 : (0.35 + Math.Pow(u, 1.25) * 1.15);
                double waveDeg = (travA + travB) * waveAmp * ampProfile;

                // Overlapping whip-bend when switching sides (difference between parent & child side chain!)
                double whipLagDeg = 0.0;
                if (b > 0)
                {
                    double lag = _sideChain[b - 1] - _sideChain[b];
                    whipLagDeg = -lag * (26.0 + u * 34.0);
                }

                // Playful tip flick concentrated on upper 35% of tail
                double tipFlickDeg = (b >= 5) ? (_flickDir * _flickAmp * ((b - 4) / 4.0)) : 0.0;

                // Sleep breathing gentle sigh wave
                double sleepBreathDeg = (sleepCurve > 0.15 && b >= 4)
                    ? (Math.Sin(sleepBreathPhase - u * 1.1) * 3.4 * sleepCurve * sLocal)
                    : 0.0;

                _bones[b].Target = baseDeg + waveDeg + whipLagDeg + tipFlickDeg + _rippleEnergy[b] + sleepBreathDeg;
                _bones[b].Step(dt);
            }

            double livingTipWave = Math.Sin(_wavePhaseA - 5.2) * (sleepCurve > 0.4 ? 1.4 : (isPetting ? 8.5 : 5.2));
            RebuildVertices(bodyLeanX * (1.0 - sleepCurve), bodyBreathY + sleepCurve * 10.0, livingTipWave, sleepCurve);
        }

        private void RebuildVertices(double offsetX, double offsetY, double tipWave, double sleepCurve)
        {
            double effLen = TailLength * (1.0 - 0.14 * sleepCurve);
            double segLen = effLen / Rows;
            double sx = RootX + offsetX;
            double sy = RootY + offsetY;
            double cumRad = 0.0;

            for (int r = 0; r <= Rows; r++)
            {
                double t = r / (double)Rows;
                double bf = t * (BoneCount - 1);
                int b0 = Math.Min(BoneCount - 1, (int)bf);
                int b1 = Math.Min(BoneCount - 1, b0 + 1);
                double frac = bf - b0;
                double localDeg = _bones[b0].X * (1.0 - frac) + _bones[b1].X * frac;

                if (r == 0)
                {
                    cumRad = _bones[0].X * (Math.PI / 180.0);
                }
                else
                {
                    double rowBendDeg = localDeg * ((double)(BoneCount - 1) / Rows);
                    if (b0 == 0)
                    {
                        double b1Deg = _bones[1].X * ((double)(BoneCount - 1) / Rows);
                        rowBendDeg = b1Deg * frac;
                    }
                    if (r > Rows * 0.42)
                    {
                        double tipW = (t - 0.42) / 0.58;
                        rowBendDeg += tipWave * tipW * 0.95;
                    }
                    cumRad += rowBendDeg * (Math.PI / 180.0);
                    sx += Math.Sin(cumRad) * segLen;
                    sy -= Math.Cos(cumRad) * segLen;
                }

                _spineX[r] = sx;
                _spineY[r] = sy;
                _normX[r] = Math.Cos(cumRad);
                _normY[r] = Math.Sin(cumRad);
            }

            int idx = 0;
            for (int r = 0; r <= Rows; r++)
            {
                double cx = _spineX[r];
                double cy = _spineY[r];
                double nx = _normX[r];
                double ny = _normY[r];
                for (int c = 0; c <= Cols; c++)
                {
                    double off = (c / (double)Cols - 0.5) * TailWidth;
                    double px = cx + nx * off;
                    double py = cy + ny * off;
                    _verts[idx++] = new Point3D(px, -py, 1.0);
                }
            }
            _mesh.Positions = new Point3DCollection(_verts);
        }
    }
}
