using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace RagdollClack
{
    internal enum KeySoundRole
    {
        Normal = 0,
        Space = 1,
        Enter = 2,
        Modifier = 3,
        KeyUp = 4
    }

    internal enum SwitchProfileId
    {
        Mahjong = 0,
        Blue = 1,
        Red = 2,
        Topre = 3
    }

    internal sealed class SwitchProfileMeta
    {
        public string Id;
        public string Name;
        public string Tagline;
        public SwitchProfileId EnumId;
    }

    /// <summary>
    /// Ultra-low-latency native Windows (winmm waveOut) polyphonic audio mixer & acoustic physical-modeling
    /// synthesizer for RagdollClack mechanical keyboard switches and mouse microswitches.
    /// Zero external dependencies, up to 32 simultaneous voices, subtle stereo panning, soft limiting,
    /// and automatic idle sleep (~0% CPU when quiet).
    /// </summary>
    internal sealed class KeyboardAudioEngine : IDisposable
    {
        public static readonly SwitchProfileMeta[] Profiles = new[]
        {
            new SwitchProfileMeta { Id = "mahjong", Name = "麻将石子音", Tagline = "温润厚实闷脆", EnumId = SwitchProfileId.Mahjong },
            new SwitchProfileMeta { Id = "blue",    Name = "清脆青轴",   Tagline = "爽脆段落咔嗒", EnumId = SwitchProfileId.Blue },
            new SwitchProfileMeta { Id = "red",     Name = "顺滑红轴",   Tagline = "轻柔低噪办公", EnumId = SwitchProfileId.Red },
            new SwitchProfileMeta { Id = "topre",   Name = "静电容雨滴", Tagline = "圆润Q弹胶碗",  EnumId = SwitchProfileId.Topre },
        };

        private const int SampleRate = 44100;
        private const int Channels = 2;
        private const int BufferFrames = 384; // ~8.7ms per ring buffer
        private const int BufferCount = 4;
        private const int MaxVoices = 32;
        private const int VariantsPerRole = 3;

        // ===================== Win32 winmm waveOut Interop =====================
        private const uint CALLBACK_EVENT = 0x00050000;
        private const uint WAVE_MAPPER = 0xFFFFFFFF;
        private const ushort WAVE_FORMAT_PCM = 1;
        private const uint WHDR_DONE = 0x00000001;

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEFORMATEX
        {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEHDR
        {
            public IntPtr lpData;
            public uint dwBufferLength;
            public uint dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags;
            public uint dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }

        [DllImport("winmm.dll")]
        private static extern int waveOutOpen(out IntPtr hWaveOut, uint uDeviceID, ref WAVEFORMATEX lpFormat, IntPtr dwCallback, IntPtr dwInstance, uint dwFlags);

        [DllImport("winmm.dll")]
        private static extern int waveOutPrepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutUnprepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutWrite(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutReset(IntPtr hWaveOut);

        [DllImport("winmm.dll")]
        private static extern int waveOutClose(IntPtr hWaveOut);

        // ===================== Voice & Sample Bank =====================
        private struct Voice
        {
            public bool Active;
            public float[] Samples;
            public double Pos;
            public double Step;
            public float GainL;
            public float GainR;
        }

        private readonly object _voiceLock = new object();
        private readonly Voice[] _voices = new Voice[MaxVoices];
        private readonly Random _rng = new Random();
        private volatile bool _hasPendingVoices = false;

        // Pre-baked mono float sample banks: [profile][role][variant]
        private readonly float[][][][] _keyBanks = new float[4][][][];
        // Mouse microswitch banks: 0 = left down, 1 = right down, 2 = button up
        private readonly float[][][] _mouseBanks = new float[3][][];

        private volatile SwitchProfileId _activeProfile = SwitchProfileId.Mahjong;
        private volatile float _masterVolume = 0.70f;
        private volatile bool _disposed = false;
        private volatile bool _audioReady = false;

        // Native streaming state
        private IntPtr _hWaveOut = IntPtr.Zero;
        private AutoResetEvent _waveEvent;
        private AutoResetEvent _wakeEvent;
        private Thread _mixThread;
        private short[][] _pcmBuffers;
        private GCHandle[] _pcmPins;
        private IntPtr[] _hdrPtrs;
        private bool[] _hdrInQueue;

        public KeyboardAudioEngine(bool startAudioOutput = true)
        {
            BuildAllSampleBanks();
            if (startAudioOutput)
            {
                TryStartWaveOut();
            }
        }

        public static SwitchProfileId ParseProfileId(string id)
        {
            if (string.IsNullOrEmpty(id)) return SwitchProfileId.Mahjong;
            string s = id.Trim().ToLowerInvariant();
            if (s == "blue") return SwitchProfileId.Blue;
            if (s == "red") return SwitchProfileId.Red;
            if (s == "topre") return SwitchProfileId.Topre;
            return SwitchProfileId.Mahjong;
        }

        public static string NormalizeProfileId(string id)
        {
            switch (ParseProfileId(id))
            {
                case SwitchProfileId.Blue: return "blue";
                case SwitchProfileId.Red: return "red";
                case SwitchProfileId.Topre: return "topre";
                default: return "mahjong";
            }
        }

        public static string GetProfileDisplayName(string id)
        {
            string norm = NormalizeProfileId(id);
            for (int i = 0; i < Profiles.Length; i++)
            {
                if (Profiles[i].Id == norm) return Profiles[i].Name;
            }
            return Profiles[0].Name;
        }

        public void Configure(string profileId, int volumePercent)
        {
            _activeProfile = ParseProfileId(profileId);
            int clamped = Math.Max(0, Math.Min(100, volumePercent));
            // Perceptual loudness curve so lower percentages feel smooth and usable
            float lin = clamped / 100.0f;
            _masterVolume = lin * (0.35f + 0.65f * lin);
        }

        public static KeySoundRole ClassifyKey(int vkCode)
        {
            if (vkCode == 0x20) return KeySoundRole.Space; // VK_SPACE
            if (vkCode == 0x0D) return KeySoundRole.Enter; // VK_RETURN
            // Backspace, Tab, Shift, Ctrl, Alt, CapsLock, Esc, Delete
            if (vkCode == 0x08 || vkCode == 0x09 || vkCode == 0x10 || vkCode == 0xA0 || vkCode == 0xA1 ||
                vkCode == 0x11 || vkCode == 0xA2 || vkCode == 0xA3 || vkCode == 0x12 || vkCode == 0xA4 ||
                vkCode == 0xA5 || vkCode == 0x14 || vkCode == 0x1B || vkCode == 0x2E)
            {
                return KeySoundRole.Modifier;
            }
            return KeySoundRole.Normal;
        }

        public void PlayKeyDown(int vkCode, double panNormalized = 0.0, float volumeScale = 1.0f)
        {
            if (_disposed || !_audioReady || _masterVolume <= 0.001f) return;
            KeySoundRole role = ClassifyKey(vkCode);
            PlayKeyRole(_activeProfile, role, panNormalized, volumeScale);
        }

        public void PlayKeyUp(int vkCode, double panNormalized = 0.0)
        {
            if (_disposed || !_audioReady || _masterVolume <= 0.001f) return;
            KeySoundRole baseRole = ClassifyKey(vkCode);
            float scale = (baseRole == KeySoundRole.Space) ? 0.44f :
                          (baseRole == KeySoundRole.Enter || baseRole == KeySoundRole.Modifier) ? 0.39f : 0.34f;
            double pitchMul = (baseRole == KeySoundRole.Space) ? 0.86 : 1.0;
            PlayKeyRole(_activeProfile, KeySoundRole.KeyUp, panNormalized, scale, pitchMul);
        }

        public void PlayPreview(string profileId)
        {
            if (_disposed || !_audioReady) return;
            SwitchProfileId prof = ParseProfileId(profileId);
            float prevVol = Math.Max(_masterVolume, 0.42f);
            // Play a crisp preview clack even if volume is temporarily low
            PlayKeyRole(prof, KeySoundRole.Normal, -0.10, prevVol / Math.Max(0.05f, _masterVolume));
        }

        public void PlayMouseClick(bool isRightButton, bool isUp)
        {
            if (_disposed || !_audioReady || _masterVolume <= 0.001f) return;
            int bankIdx = isUp ? 2 : (isRightButton ? 1 : 0);
            float[][] variants = _mouseBanks[bankIdx];
            if (variants == null || variants.Length == 0) return;

            int vIdx;
            double jitterPitch;
            float jitterGain;
            lock (_voiceLock)
            {
                vIdx = _rng.Next(variants.Length);
                jitterPitch = 0.97 + _rng.NextDouble() * 0.06;
                jitterGain = 0.92f + (float)_rng.NextDouble() * 0.14f;
            }

            float gain = _masterVolume * jitterGain * (isUp ? 0.38f : 0.78f);
            // Mouse sits on the left side of the pet desk; keep pan very subtle so it feels natural
            EnqueueVoice(variants[vIdx], jitterPitch, -0.12, gain);
        }

        private void PlayKeyRole(SwitchProfileId profile, KeySoundRole role, double panNormalized, float gainMul, double extraPitch = 1.0)
        {
            float[][] variants = _keyBanks[(int)profile][(int)role];
            if (variants == null || variants.Length == 0) return;

            int vIdx;
            double jitterPitch;
            float jitterGain;
            lock (_voiceLock)
            {
                vIdx = _rng.Next(variants.Length);
                jitterPitch = (0.965 + _rng.NextDouble() * 0.070) * extraPitch;
                jitterGain = 0.91f + (float)_rng.NextDouble() * 0.16f;
            }

            float gain = _masterVolume * gainMul * jitterGain;
            double pan = Math.Max(-0.34, Math.Min(0.34, panNormalized * 0.34));
            EnqueueVoice(variants[vIdx], jitterPitch, pan, gain);
        }

        private void EnqueueVoice(float[] samples, double pitchRate, double pan, float gain)
        {
            if (samples == null || samples.Length < 8 || gain <= 0.001f) return;

            // Constant-power stereo pan law
            double angle = (pan + 1.0) * (Math.PI * 0.25);
            float gainL = (float)(Math.Cos(angle) * gain);
            float gainR = (float)(Math.Sin(angle) * gain);

            lock (_voiceLock)
            {
                int slot = -1;
                double oldestPos = -1.0;
                int oldestIdx = 0;
                for (int i = 0; i < MaxVoices; i++)
                {
                    if (!_voices[i].Active)
                    {
                        slot = i;
                        break;
                    }
                    if (_voices[i].Pos > oldestPos)
                    {
                        oldestPos = _voices[i].Pos;
                        oldestIdx = i;
                    }
                }
                if (slot < 0) slot = oldestIdx;

                _voices[slot].Active = true;
                _voices[slot].Samples = samples;
                _voices[slot].Pos = 0.0;
                _voices[slot].Step = Math.Max(0.5, Math.Min(2.0, pitchRate));
                _voices[slot].GainL = gainL;
                _voices[slot].GainR = gainR;
                _hasPendingVoices = true;
            }

            try { if (_wakeEvent != null) _wakeEvent.Set(); } catch { }
        }

        // ===================== Self-Check Verification API =====================
        public bool VerifySampleBanks(out string summary)
        {
            int totalClips = 0;
            double maxPeak = 0.0;
            for (int p = 0; p < _keyBanks.Length; p++)
            {
                for (int r = 0; r < _keyBanks[p].Length; r++)
                {
                    for (int v = 0; v < _keyBanks[p][r].Length; v++)
                    {
                        float[] buf = _keyBanks[p][r][v];
                        if (buf == null || buf.Length < 200) { summary = "Empty key sample bank"; return false; }
                        double pk = 0.0;
                        for (int i = 0; i < buf.Length; i++)
                        {
                            float x = buf[i];
                            if (float.IsNaN(x) || float.IsInfinity(x)) { summary = "NaN/Inf in key bank"; return false; }
                            double a = Math.Abs(x);
                            if (a > pk) pk = a;
                        }
                        if (pk < 0.05 || pk > 1.01) { summary = "Bad key peak: " + pk.ToString("F3"); return false; }
                        if (pk > maxPeak) maxPeak = pk;
                        totalClips++;
                    }
                }
            }
            for (int m = 0; m < _mouseBanks.Length; m++)
            {
                for (int v = 0; v < _mouseBanks[m].Length; v++)
                {
                    float[] buf = _mouseBanks[m][v];
                    if (buf == null || buf.Length < 120) { summary = "Empty mouse sample bank"; return false; }
                    double pk = 0.0;
                    for (int i = 0; i < buf.Length; i++)
                    {
                        float x = buf[i];
                        if (float.IsNaN(x) || float.IsInfinity(x)) { summary = "NaN/Inf in mouse bank"; return false; }
                        double a = Math.Abs(x);
                        if (a > pk) pk = a;
                    }
                    if (pk < 0.05 || pk > 1.01) { summary = "Bad mouse peak: " + pk.ToString("F3"); return false; }
                    totalClips++;
                }
            }
            summary = string.Format("OK ({0} acoustic clips, maxPeak={1:F3})", totalClips, maxPeak);
            return true;
        }

        // ===================== Native Audio Streaming Loop =====================
        private void TryStartWaveOut()
        {
            try
            {
                _waveEvent = new AutoResetEvent(false);
                _wakeEvent = new AutoResetEvent(false);

                var fmt = new WAVEFORMATEX
                {
                    wFormatTag = WAVE_FORMAT_PCM,
                    nChannels = Channels,
                    nSamplesPerSec = SampleRate,
                    wBitsPerSample = 16,
                    nBlockAlign = (ushort)(Channels * 2),
                    nAvgBytesPerSec = SampleRate * Channels * 2,
                    cbSize = 0
                };

                IntPtr evHandle = _waveEvent.SafeWaitHandle.DangerousGetHandle();
                int res = waveOutOpen(out _hWaveOut, WAVE_MAPPER, ref fmt, evHandle, IntPtr.Zero, CALLBACK_EVENT);
                if (res != 0 || _hWaveOut == IntPtr.Zero)
                {
                    _hWaveOut = IntPtr.Zero;
                    return;
                }

                _pcmBuffers = new short[BufferCount][];
                _pcmPins = new GCHandle[BufferCount];
                _hdrPtrs = new IntPtr[BufferCount];
                _hdrInQueue = new bool[BufferCount];

                int hdrSize = Marshal.SizeOf(typeof(WAVEHDR));
                uint byteLen = (uint)(BufferFrames * Channels * sizeof(short));
                for (int i = 0; i < BufferCount; i++)
                {
                    _pcmBuffers[i] = new short[BufferFrames * Channels];
                    _pcmPins[i] = GCHandle.Alloc(_pcmBuffers[i], GCHandleType.Pinned);
                    _hdrPtrs[i] = Marshal.AllocHGlobal(hdrSize);
                    var hdr = new WAVEHDR
                    {
                        lpData = _pcmPins[i].AddrOfPinnedObject(),
                        dwBufferLength = byteLen,
                        dwFlags = 0
                    };
                    Marshal.StructureToPtr(hdr, _hdrPtrs[i], false);
                    waveOutPrepareHeader(_hWaveOut, _hdrPtrs[i], hdrSize);
                    _hdrInQueue[i] = false;
                }

                _audioReady = true;
                _mixThread = new Thread(MixLoop)
                {
                    Name = "RagdollClack_AudioMixer",
                    IsBackground = true,
                    Priority = ThreadPriority.AboveNormal
                };
                _mixThread.Start();
            }
            catch
            {
                _audioReady = false;
            }
        }

        private void MixLoop()
        {
            int hdrSize = Marshal.SizeOf(typeof(WAVEHDR));
            float[] mixL = new float[BufferFrames];
            float[] mixR = new float[BufferFrames];
            int silentBuffers = 0;
            bool sleeping = true;

            while (!_disposed)
            {
                if (sleeping)
                {
                    if (!_hasPendingVoices)
                    {
                        _wakeEvent.WaitOne(250);
                        if (_disposed) break;
                        if (!_hasPendingVoices) continue;
                    }
                    sleeping = false;
                    silentBuffers = 0;
                }

                bool queuedAny = false;
                bool hadActiveAudio = false;

                for (int b = 0; b < BufferCount; b++)
                {
                    if (_hdrInQueue[b])
                    {
                        var hdr = (WAVEHDR)Marshal.PtrToStructure(_hdrPtrs[b], typeof(WAVEHDR));
                        if ((hdr.dwFlags & WHDR_DONE) == 0) continue;
                        _hdrInQueue[b] = false;
                    }

                    bool active = RenderBuffer(mixL, mixR, _pcmBuffers[b]);
                    if (active) hadActiveAudio = true;

                    int wres = waveOutWrite(_hWaveOut, _hdrPtrs[b], hdrSize);
                    if (wres == 0)
                    {
                        _hdrInQueue[b] = true;
                        queuedAny = true;
                    }
                }

                if (hadActiveAudio)
                {
                    silentBuffers = 0;
                }
                else
                {
                    silentBuffers++;
                    // Drain cleanly for ~0.45s of silence so waveOut never clicks, then park thread at 0% CPU!
                    if (silentBuffers > 52 && !_hasPendingVoices)
                    {
                        // Wait until all queued silence buffers finish playing
                        bool anyBusy = false;
                        for (int b = 0; b < BufferCount; b++)
                        {
                            if (!_hdrInQueue[b]) continue;
                            var hdr = (WAVEHDR)Marshal.PtrToStructure(_hdrPtrs[b], typeof(WAVEHDR));
                            if ((hdr.dwFlags & WHDR_DONE) == 0) { anyBusy = true; break; }
                            _hdrInQueue[b] = false;
                        }
                        if (!anyBusy)
                        {
                            sleeping = true;
                            continue;
                        }
                    }
                }

                if (!queuedAny)
                {
                    _waveEvent.WaitOne(12);
                }
                else
                {
                    _waveEvent.WaitOne(8);
                }
            }
        }

        private bool RenderBuffer(float[] mixL, float[] mixR, short[] outPcm)
        {
            Array.Clear(mixL, 0, BufferFrames);
            Array.Clear(mixR, 0, BufferFrames);

            bool anyActive = false;
            lock (_voiceLock)
            {
                for (int v = 0; v < MaxVoices; v++)
                {
                    if (!_voices[v].Active) continue;
                    anyActive = true;
                    float[] src = _voices[v].Samples;
                    int srcLen = src.Length;
                    double pos = _voices[v].Pos;
                    double step = _voices[v].Step;
                    float gL = _voices[v].GainL;
                    float gR = _voices[v].GainR;

                    for (int i = 0; i < BufferFrames; i++)
                    {
                        int idx = (int)pos;
                        if (idx >= srcLen - 1)
                        {
                            _voices[v].Active = false;
                            break;
                        }
                        float frac = (float)(pos - idx);
                        float s = src[idx] + (src[idx + 1] - src[idx]) * frac;
                        mixL[i] += s * gL;
                        mixR[i] += s * gR;
                        pos += step;
                    }
                    _voices[v].Pos = pos;
                }

                bool stillRunning = false;
                for (int v = 0; v < MaxVoices; v++)
                {
                    if (_voices[v].Active) { stillRunning = true; break; }
                }
                _hasPendingVoices = stillRunning;
            }

            if (!anyActive)
            {
                Array.Clear(outPcm, 0, outPcm.Length);
                return false;
            }

            for (int i = 0; i < BufferFrames; i++)
            {
                float l = SoftLimit(mixL[i]);
                float r = SoftLimit(mixR[i]);
                outPcm[i * 2] = (short)(l * 32000.0f);
                outPcm[i * 2 + 1] = (short)(r * 32000.0f);
            }
            return true;
        }

        private static float SoftLimit(float x)
        {
            // Warm transparent soft-clipper: linear below 0.72, smoothly saturates toward +-0.98
            float ax = Math.Abs(x);
            if (ax <= 0.72f) return x;
            float excess = ax - 0.72f;
            float shaped = 0.72f + (0.26f * excess) / (0.26f + excess);
            return x >= 0.0f ? shaped : -shaped;
        }

        // ===================== Acoustic Physical-Modeling Synthesizer =====================
        private void BuildAllSampleBanks()
        {
            for (int p = 0; p < 4; p++)
            {
                _keyBanks[p] = new float[5][][];
                for (int r = 0; r < 5; r++)
                {
                    _keyBanks[p][r] = new float[VariantsPerRole][];
                    for (int v = 0; v < VariantsPerRole; v++)
                    {
                        int seed = 104729 + p * 7919 + r * 997 + v * 131;
                        _keyBanks[p][r][v] = SynthesizeKeyClip((SwitchProfileId)p, (KeySoundRole)r, seed);
                    }
                }
            }

            // Mouse microswitch banks: 0=left down, 1=right down, 2=button up
            for (int m = 0; m < 3; m++)
            {
                _mouseBanks[m] = new float[VariantsPerRole][];
                for (int v = 0; v < VariantsPerRole; v++)
                {
                    int seed = 55001 + m * 3571 + v * 193;
                    _mouseBanks[m][v] = SynthesizeMouseClip(m, seed);
                }
            }
        }

        private static float[] SynthesizeKeyClip(SwitchProfileId profile, KeySoundRole role, int seed)
        {
            var rng = new Random(seed);
            double roleFreq = 1.0;
            double roleDecay = 1.0;
            double roleBodyBoost = 1.0;
            bool isUp = (role == KeySoundRole.KeyUp);

            switch (role)
            {
                case KeySoundRole.Space:
                    roleFreq = 0.66;
                    roleDecay = 1.38;
                    roleBodyBoost = 1.24;
                    break;
                case KeySoundRole.Enter:
                    roleFreq = 0.78;
                    roleDecay = 1.18;
                    roleBodyBoost = 1.15;
                    break;
                case KeySoundRole.Modifier:
                    roleFreq = 0.85;
                    roleDecay = 1.10;
                    roleBodyBoost = 1.08;
                    break;
                case KeySoundRole.KeyUp:
                    roleFreq = 1.32;
                    roleDecay = 0.56;
                    roleBodyBoost = 0.72;
                    break;
            }

            // Slight per-variant organic manufacturing variation
            double varSpread = 0.97 + rng.NextDouble() * 0.06;
            roleFreq *= varSpread;

            int len;
            switch (profile)
            {
                case SwitchProfileId.Mahjong: len = (int)(SampleRate * (isUp ? 0.048 : 0.088 * roleDecay)); break;
                case SwitchProfileId.Blue:    len = (int)(SampleRate * (isUp ? 0.042 : 0.072 * roleDecay)); break;
                case SwitchProfileId.Red:     len = (int)(SampleRate * (isUp ? 0.042 : 0.068 * roleDecay)); break;
                default:                      len = (int)(SampleRate * (isUp ? 0.046 : 0.080 * roleDecay)); break;
            }

            double[] buf = new double[len];

            if (profile == SwitchProfileId.Mahjong)
            {
                // MAHJONG / CREAMY THOCK (PBT thick keycaps + POM stem + Poron gasket foam + PE switch pad)
                // Signature: warm woody low-mid thock (340-560 Hz) + creamy hollow marbly pop (1.1-1.9 kHz), zero harsh hiss!
                if (!isUp)
                {
                    AddResonantNoiseBurst(buf, rng, 0.000, 0.006, 1750.0 * roleFreq, 2.2, 0.42);
                    AddResonantNoiseBurst(buf, rng, 0.0012, 0.013 * roleDecay, 920.0 * roleFreq, 2.8, 0.68 * roleBodyBoost);
                    AddResonantNoiseBurst(buf, rng, 0.0020, 0.022 * roleDecay, 430.0 * roleFreq, 3.2, 0.82 * roleBodyBoost);

                    // Creamy marbly pitch-dropped body modes (mahjong tile knock!)
                    AddPitchDropMode(buf, 0.0008, 560.0 * roleFreq, 265.0 * roleFreq, 0.011, 0.024 * roleDecay, 0.78 * roleBodyBoost);
                    AddPitchDropMode(buf, 0.0014, 1280.0 * roleFreq, 780.0 * roleFreq, 0.007, 0.015 * roleDecay, 0.48);
                    AddPitchDropMode(buf, 0.0002, 2280.0 * roleFreq, 1520.0 * roleFreq, 0.004, 0.007, 0.24);

                    // Deep gasket case thump (especially lush on Spacebar & Enter)
                    AddPitchDropMode(buf, 0.0020, 210.0 * roleFreq, 128.0 * roleFreq, 0.016, 0.030 * roleDecay, 0.44 * roleBodyBoost);
                    if (role == KeySoundRole.Space)
                    {
                        // Subtle lubricated stabilizer secondary tick
                        AddResonantNoiseBurst(buf, rng, 0.0045, 0.016, 620.0, 2.6, 0.34);
                    }
                }
                else
                {
                    // Gentle hollow POM top-out rebound
                    AddResonantNoiseBurst(buf, rng, 0.000, 0.008, 1650.0 * roleFreq, 2.5, 0.55);
                    AddPitchDropMode(buf, 0.0005, 860.0 * roleFreq, 540.0 * roleFreq, 0.008, 0.014, 0.52);
                    AddPitchDropMode(buf, 0.0008, 1780.0 * roleFreq, 1260.0 * roleFreq, 0.005, 0.009, 0.26);
                }
            }
            else if (profile == SwitchProfileId.Blue)
            {
                // CLICKY BLUE SWITCH (crisp click-jacket snap + sharp tactile actuation + bright ABS clack)
                if (!isUp)
                {
                    // 1) Crisp click-jacket tactile snap (characteristic double-peak high transient!)
                    AddResonantNoiseBurst(buf, rng, 0.000, 0.0038, 4600.0 * (0.94 + 0.06 * roleFreq), 3.4, 0.82);
                    AddResonantNoiseBurst(buf, rng, 0.0022, 0.0045, 3450.0 * roleFreq, 3.0, 0.70);
                    AddPitchDropMode(buf, 0.0002, 4200.0 * (0.92 + 0.08 * roleFreq), 2600.0, 0.0022, 0.0045, 0.48);

                    // 2) Bottom-out housing clack ~4.5ms after click-jacket actuation
                    AddResonantNoiseBurst(buf, rng, 0.0045, 0.010 * roleDecay, 1950.0 * roleFreq, 2.4, 0.54);
                    AddPitchDropMode(buf, 0.0046, 980.0 * roleFreq, 520.0 * roleFreq, 0.008, 0.015 * roleDecay, 0.46 * roleBodyBoost);
                    AddPitchDropMode(buf, 0.0048, 340.0 * roleFreq, 195.0 * roleFreq, 0.012, 0.020 * roleDecay, 0.34 * roleBodyBoost);
                }
                else
                {
                    // Crisp spring-reset click-jacket return tick
                    AddResonantNoiseBurst(buf, rng, 0.000, 0.0035, 4900.0, 3.5, 0.52);
                    AddResonantNoiseBurst(buf, rng, 0.0012, 0.007, 2200.0 * roleFreq, 2.5, 0.45);
                    AddPitchDropMode(buf, 0.0010, 1240.0 * roleFreq, 820.0 * roleFreq, 0.006, 0.010, 0.36);
                }
            }
            else if (profile == SwitchProfileId.Red)
            {
                // SMOOTH LINEAR RED (pre-lubed soft office linear: clean muted bottom-out, zero harsh highs!)
                if (!isUp)
                {
                    AddResonantNoiseBurst(buf, rng, 0.000, 0.007, 1380.0 * roleFreq, 1.8, 0.42);
                    AddResonantNoiseBurst(buf, rng, 0.0012, 0.014 * roleDecay, 680.0 * roleFreq, 2.2, 0.62 * roleBodyBoost);
                    AddPitchDropMode(buf, 0.0006, 460.0 * roleFreq, 240.0 * roleFreq, 0.009, 0.017 * roleDecay, 0.58 * roleBodyBoost);
                    AddPitchDropMode(buf, 0.0010, 1080.0 * roleFreq, 690.0 * roleFreq, 0.006, 0.011 * roleDecay, 0.34);
                    AddPitchDropMode(buf, 0.0018, 220.0 * roleFreq, 145.0 * roleFreq, 0.012, 0.022 * roleDecay, 0.32 * roleBodyBoost);
                }
                else
                {
                    AddResonantNoiseBurst(buf, rng, 0.000, 0.007, 1520.0 * roleFreq, 2.1, 0.44);
                    AddPitchDropMode(buf, 0.0006, 780.0 * roleFreq, 510.0 * roleFreq, 0.006, 0.011, 0.40);
                }
            }
            else
            {
                // TOPRE RAINDROP (Electrostatic Capacitive rubber dome: round bubbly "bloop-thock" raindrop feel!)
                if (!isUp)
                {
                    // Rubber dome buckle drop + plush muted bottom-out
                    AddResonantNoiseBurst(buf, rng, 0.000, 0.009, 1050.0 * roleFreq, 2.0, 0.44);
                    AddResonantNoiseBurst(buf, rng, 0.0022, 0.018 * roleDecay, 520.0 * roleFreq, 2.8, 0.72 * roleBodyBoost);
                    AddPitchDropMode(buf, 0.0005, 640.0 * roleFreq, 250.0 * roleFreq, 0.013, 0.022 * roleDecay, 0.86 * roleBodyBoost);
                    AddPitchDropMode(buf, 0.0018, 300.0 * roleFreq, 145.0 * roleFreq, 0.015, 0.028 * roleDecay, 0.58 * roleBodyBoost);
                    AddPitchDropMode(buf, 0.0004, 1480.0 * roleFreq, 920.0 * roleFreq, 0.005, 0.009, 0.22);
                }
                else
                {
                    // Iconic Topre "thocky" silenced upstroke slider return!
                    AddResonantNoiseBurst(buf, rng, 0.000, 0.009, 1280.0 * roleFreq, 2.4, 0.52);
                    AddPitchDropMode(buf, 0.0006, 740.0 * roleFreq, 380.0 * roleFreq, 0.009, 0.016, 0.64);
                }
            }

            // Gentle acoustic low-pass warmth & DC removal + normalize cleanly to ~0.90 peak
            double warmCutoff = (profile == SwitchProfileId.Blue) ? 8800.0 :
                                (profile == SwitchProfileId.Mahjong) ? 4800.0 :
                                (profile == SwitchProfileId.Topre) ? 3800.0 : 4200.0;
            ApplyOnePoleLowPass(buf, warmCutoff);
            RemoveDcAndFadeEdges(buf);
            return NormalizeToFloat(buf, 0.90);
        }

        private static float[] SynthesizeMouseClip(int mode, int seed)
        {
            // mode: 0 = Left Click Down, 1 = Right Click Down, 2 = Button Up Release
            var rng = new Random(seed);
            bool isUp = (mode == 2);
            double pitch = (mode == 1) ? 0.93 : (isUp ? 1.18 : 1.0);
            pitch *= (0.975 + rng.NextDouble() * 0.05);

            int len = (int)(SampleRate * (isUp ? 0.024 : 0.032));
            double[] buf = new double[len];

            if (!isUp)
            {
                // Crisp Omron/Kailh microswitch leaf spring snap + small hollow mouse shell pop
                AddResonantNoiseBurst(buf, rng, 0.000, 0.0024, 5200.0 * pitch, 3.6, 0.85);
                AddResonantNoiseBurst(buf, rng, 0.0008, 0.0042, 2950.0 * pitch, 3.0, 0.68);
                AddPitchDropMode(buf, 0.0001, 3600.0 * pitch, 2100.0 * pitch, 0.0018, 0.0036, 0.50);
                AddPitchDropMode(buf, 0.0008, 1220.0 * pitch, 740.0 * pitch, 0.0045, 0.0085, 0.44);
            }
            else
            {
                // Light spring-leaf rebound tick on mouse button release
                AddResonantNoiseBurst(buf, rng, 0.000, 0.0022, 5600.0 * pitch, 3.8, 0.65);
                AddPitchDropMode(buf, 0.0004, 1720.0 * pitch, 1180.0 * pitch, 0.0035, 0.0062, 0.42);
            }

            ApplyOnePoleLowPass(buf, 9200.0);
            RemoveDcAndFadeEdges(buf);
            return NormalizeToFloat(buf, 0.88);
        }

        private static void AddResonantNoiseBurst(double[] buf, Random rng, double startSec, double decaySec, double centerHz, double q, double amp)
        {
            int startIdx = Math.Max(0, (int)(startSec * SampleRate));
            if (startIdx >= buf.Length) return;

            // Standard constant-skirt biquad bandpass filter coefficients
            double w0 = 2.0 * Math.PI * Math.Max(60.0, Math.Min(SampleRate * 0.44, centerHz)) / SampleRate;
            double cosW = Math.Cos(w0);
            double sinW = Math.Sin(w0);
            double alpha = sinW / (2.0 * Math.Max(0.4, q));
            double a0 = 1.0 + alpha;
            double b0 = (alpha * q) / a0; // normalized peak gain near 1
            double b2 = (-alpha * q) / a0;
            double a1 = (-2.0 * cosW) / a0;
            double a2 = (1.0 - alpha) / a0;

            double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            double invDecay = 1.0 / Math.Max(0.0008, decaySec);
            double attackSec = Math.Min(0.0010, decaySec * 0.25);

            for (int i = startIdx; i < buf.Length; i++)
            {
                double t = (i - startIdx) / (double)SampleRate;
                if (t > decaySec * 6.5) break;
                double env = Math.Exp(-t * invDecay);
                if (t < attackSec) env *= (t / attackSec);

                double raw = (rng.NextDouble() * 2.0 - 1.0) * env;
                double y = b0 * raw + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = raw;
                y2 = y1; y1 = y;
                buf[i] += y * amp;
            }
        }

        private static void AddPitchDropMode(double[] buf, double startSec, double startHz, double endHz, double pitchTauSec, double decaySec, double amp)
        {
            int startIdx = Math.Max(0, (int)(startSec * SampleRate));
            if (startIdx >= buf.Length) return;

            double phase = 0.0;
            double invPitchTau = 1.0 / Math.Max(0.0006, pitchTauSec);
            double invDecay = 1.0 / Math.Max(0.001, decaySec);
            double attackSec = 0.0006;

            for (int i = startIdx; i < buf.Length; i++)
            {
                double t = (i - startIdx) / (double)SampleRate;
                if (t > decaySec * 6.0) break;
                double freq = endHz + (startHz - endHz) * Math.Exp(-t * invPitchTau);
                phase += (2.0 * Math.PI * freq) / SampleRate;

                double env = Math.Exp(-t * invDecay);
                if (t < attackSec) env *= (t / attackSec);
                buf[i] += Math.Sin(phase) * env * amp;
            }
        }

        private static void ApplyOnePoleLowPass(double[] buf, double cutoffHz)
        {
            double rc = 1.0 / (2.0 * Math.PI * Math.Max(120.0, cutoffHz));
            double dt = 1.0 / SampleRate;
            double alpha = dt / (rc + dt);
            double y = 0.0;
            for (int i = 0; i < buf.Length; i++)
            {
                y += alpha * (buf[i] - y);
                buf[i] = y;
            }
        }

        private static void RemoveDcAndFadeEdges(double[] buf)
        {
            double sum = 0.0;
            for (int i = 0; i < buf.Length; i++) sum += buf[i];
            double mean = sum / Math.Max(1, buf.Length);
            int fadeOut = Math.Min(180, buf.Length / 4);
            for (int i = 0; i < buf.Length; i++)
            {
                double s = buf[i] - mean;
                if (i < 12) s *= (i / 12.0);
                int rem = buf.Length - 1 - i;
                if (rem < fadeOut) s *= (rem / (double)fadeOut);
                buf[i] = s;
            }
        }

        private static float[] NormalizeToFloat(double[] buf, double targetPeak)
        {
            double pk = 1e-6;
            for (int i = 0; i < buf.Length; i++)
            {
                double a = Math.Abs(buf[i]);
                if (a > pk) pk = a;
            }
            double scale = targetPeak / pk;
            float[] res = new float[buf.Length];
            for (int i = 0; i < buf.Length; i++)
            {
                res[i] = (float)(buf[i] * scale);
            }
            return res;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _audioReady = false;

            try { if (_wakeEvent != null) _wakeEvent.Set(); } catch { }
            try { if (_waveEvent != null) _waveEvent.Set(); } catch { }
            try { if (_mixThread != null && _mixThread.IsAlive) _mixThread.Join(350); } catch { }

            if (_hWaveOut != IntPtr.Zero)
            {
                try { waveOutReset(_hWaveOut); } catch { }
                int hdrSize = Marshal.SizeOf(typeof(WAVEHDR));
                if (_hdrPtrs != null)
                {
                    for (int i = 0; i < _hdrPtrs.Length; i++)
                    {
                        if (_hdrPtrs[i] != IntPtr.Zero)
                        {
                            try { waveOutUnprepareHeader(_hWaveOut, _hdrPtrs[i], hdrSize); } catch { }
                            Marshal.FreeHGlobal(_hdrPtrs[i]);
                            _hdrPtrs[i] = IntPtr.Zero;
                        }
                    }
                }
                try { waveOutClose(_hWaveOut); } catch { }
                _hWaveOut = IntPtr.Zero;
            }

            if (_pcmPins != null)
            {
                for (int i = 0; i < _pcmPins.Length; i++)
                {
                    if (_pcmPins[i].IsAllocated) _pcmPins[i].Free();
                }
            }

            try { if (_waveEvent != null) _waveEvent.Dispose(); } catch { }
            try { if (_wakeEvent != null) _wakeEvent.Dispose(); } catch { }
        }
    }
}
