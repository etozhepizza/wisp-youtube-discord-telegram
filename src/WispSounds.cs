using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace ZapretGUI
{
    public static class WispSounds
    {
        private const int SampleRate = 44100;
        private const uint SND_ASYNC = 0x0001;
        private const uint SND_NODEFAULT = 0x0002;
        private const uint SND_MEMORY = 0x0004;

        [DllImport("winmm.dll", SetLastError = true)]
        private static extern bool PlaySound(IntPtr pszSound, IntPtr hmod, uint fdwSound);

        private static readonly object InitLock = new object();
        private static volatile bool _initialized;
        private static volatile bool _workerRunning;

        private static byte[] _powerOnBytes;
        private static byte[] _powerOffBytes;
        private static byte[] _uiClickBytes;
        private static byte[][] _dialTickBytes;

        private static GCHandle _powerOnPin;
        private static GCHandle _powerOffPin;
        private static GCHandle _uiClickPin;
        private static GCHandle[] _dialTickPins;

        private static AutoResetEvent _playSignal;
        private static Thread _workerThread;
        private static IntPtr _pendingPtr;

        public static bool Enabled { get; set; }

        static WispSounds()
        {
            Enabled = true;
        }

        public static bool IsInitialized
        {
            get { return _initialized; }
        }

        public static void InitializeAsync()
        {
            if (_initialized) return;
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                try { Initialize(); } catch { }
            });
        }

        public static void Initialize()
        {
            lock (InitLock)
            {
                if (_initialized) return;

                _powerOnBytes = BuildPowerOnWav();
                _powerOffBytes = BuildPowerOffWav();
                _uiClickBytes = BuildUiClickWav();
                _dialTickBytes = new byte[14][];
                _dialTickPins = new GCHandle[14];

                _powerOnPin = GCHandle.Alloc(_powerOnBytes, GCHandleType.Pinned);
                _powerOffPin = GCHandle.Alloc(_powerOffBytes, GCHandleType.Pinned);
                _uiClickPin = GCHandle.Alloc(_uiClickBytes, GCHandleType.Pinned);

                for (int i = 0; i < 14; i++)
                {
                    _dialTickBytes[i] = BuildDialTickWav(i);
                    _dialTickPins[i] = GCHandle.Alloc(_dialTickBytes[i], GCHandleType.Pinned);
                }

                _pendingPtr = IntPtr.Zero;
                _playSignal = new AutoResetEvent(false);
                _workerRunning = true;
                _workerThread = new Thread(AudioWorkerLoop);
                _workerThread.IsBackground = true;
                _workerThread.Priority = ThreadPriority.AboveNormal;
                _workerThread.Start();

                _initialized = true;
            }
        }

        private static void AudioWorkerLoop()
        {
            while (_workerRunning)
            {
                try
                {
                    if (_playSignal == null) break;
                    _playSignal.WaitOne();
                    if (!_workerRunning) break;

                    IntPtr ptr = Interlocked.Exchange(ref _pendingPtr, IntPtr.Zero);
                    if (ptr != IntPtr.Zero)
                    {
                        try
                        {
                            PlaySound(ptr, IntPtr.Zero, SND_MEMORY | SND_ASYNC | SND_NODEFAULT);
                        }
                        catch
                        {
                        }
                    }
                }
                catch
                {
                    break;
                }
            }
        }

        public static void PlayPowerOn()
        {
            if (!Enabled || !_initialized || !_powerOnPin.IsAllocated) return;
            EnqueuePtr(_powerOnPin.AddrOfPinnedObject());
        }

        public static void PlayPowerOff()
        {
            if (!Enabled || !_initialized || !_powerOffPin.IsAllocated) return;
            EnqueuePtr(_powerOffPin.AddrOfPinnedObject());
        }

        public static void PlayUiClick()
        {
            if (!Enabled || !_initialized || !_uiClickPin.IsAllocated) return;
            EnqueuePtr(_uiClickPin.AddrOfPinnedObject());
        }

        public static void PlayDialTick(int detentIndex)
        {
            if (!Enabled || !_initialized || _dialTickPins == null || _dialTickPins.Length == 0) return;

            int idx = detentIndex;
            if (idx < 0) idx = 0;
            if (idx >= _dialTickPins.Length) idx = _dialTickPins.Length - 1;
            if (_dialTickPins[idx].IsAllocated)
            {
                EnqueuePtr(_dialTickPins[idx].AddrOfPinnedObject());
            }
        }

        private static void EnqueuePtr(IntPtr ptr)
        {
            if (!_workerRunning || _playSignal == null || ptr == IntPtr.Zero) return;
            Interlocked.Exchange(ref _pendingPtr, ptr);
            try { _playSignal.Set(); } catch { }
        }

        public static byte[] GetBufferForInspection(string kind, int index)
        {
            if (!_initialized) Initialize();
            if (string.Equals(kind, "on", StringComparison.OrdinalIgnoreCase)) return _powerOnBytes;
            if (string.Equals(kind, "off", StringComparison.OrdinalIgnoreCase)) return _powerOffBytes;
            if (string.Equals(kind, "ui", StringComparison.OrdinalIgnoreCase)) return _uiClickBytes;
            if (string.Equals(kind, "tick", StringComparison.OrdinalIgnoreCase) && _dialTickBytes != null)
            {
                int idx = Math.Max(0, Math.Min(_dialTickBytes.Length - 1, index));
                return _dialTickBytes[idx];
            }
            return null;
        }

        public static void Shutdown()
        {
            lock (InitLock)
            {
                _workerRunning = false;
                Interlocked.Exchange(ref _pendingPtr, IntPtr.Zero);
                if (_playSignal != null)
                {
                    try { _playSignal.Set(); } catch { }
                }
                if (_workerThread != null && _workerThread.IsAlive)
                {
                    try { _workerThread.Join(120); } catch { }
                    _workerThread = null;
                }
                if (_playSignal != null)
                {
                    try { _playSignal.Dispose(); } catch { }
                    _playSignal = null;
                }

                try { PlaySound(IntPtr.Zero, IntPtr.Zero, 0); } catch { }
                FreePin(ref _powerOnPin);
                FreePin(ref _powerOffPin);
                FreePin(ref _uiClickPin);
                if (_dialTickPins != null)
                {
                    for (int i = 0; i < _dialTickPins.Length; i++)
                    {
                        FreePin(ref _dialTickPins[i]);
                    }
                    _dialTickPins = null;
                }
                _powerOnBytes = null;
                _powerOffBytes = null;
                _uiClickBytes = null;
                _dialTickBytes = null;
                _initialized = false;
            }
        }

        private static void FreePin(ref GCHandle handle)
        {
            if (handle.IsAllocated)
            {
                handle.Free();
            }
        }

        private static float NextWhite(ref uint seed)
        {
            seed = seed * 1664525u + 1013904223u;
            return ((seed >> 8) / 16777216.0f) * 2.0f - 1.0f;
        }

        private static byte[] BuildPowerOnWav()
        {
            // Pure tactile mechanical-ceramic engage click (~38ms, zero chimes)
            int n = (int)(SampleRate * 0.038f);
            float[] left = new float[n];
            float[] right = new float[n];

            uint seed = 0x4F4E5F31u;
            float prev = 0f;
            double twoPi = Math.PI * 2.0;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float raw = NextWhite(ref seed);
                float hp = (raw - prev) * 0.5f;
                prev = raw;

                float snap = hp * (float)Math.Exp(-t * 1150.0) * 0.24f;
                double sweep = 520.0 + 1260.0 * Math.Exp(-t * 290.0);
                float body = (float)(Math.Sin(twoPi * sweep * t) * Math.Exp(-t * 205.0) * 0.34);
                float overtone = (float)(Math.Sin(twoPi * 920.0 * t) * Math.Exp(-t * 280.0) * 0.14);

                float mono = snap + body + overtone;
                left[i] = mono * 0.98f;
                right[i] = mono * 1.02f;
            }

            return EncodeStereoWav(left, right, 0.38f);
        }

        private static byte[] BuildPowerOffWav()
        {
            // Softer lower tactile release click (~34ms, zero chimes)
            int n = (int)(SampleRate * 0.034f);
            float[] left = new float[n];
            float[] right = new float[n];

            uint seed = 0x4F464630u;
            float prev = 0f;
            double twoPi = Math.PI * 2.0;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float raw = NextWhite(ref seed);
                float hp = (raw - prev) * 0.5f;
                prev = raw;

                float snap = hp * (float)Math.Exp(-t * 1300.0) * 0.17f;
                double sweep = 340.0 + 840.0 * Math.Exp(-t * 310.0);
                float thock = (float)(Math.Sin(twoPi * sweep * t) * Math.Exp(-t * 215.0) * 0.32);

                float mono = snap + thock;
                left[i] = mono * 1.02f;
                right[i] = mono * 0.98f;
            }

            return EncodeStereoWav(left, right, 0.36f);
        }

        private static byte[] BuildDialTickWav(int index)
        {
            // Uniform clean ceramic/mechanical ASMR detent tick (~24ms)
            int n = (int)(SampleRate * 0.024f);
            float[] left = new float[n];
            float[] right = new float[n];

            uint seed = (uint)(0x12340000 + index * 7919);
            float prev = 0f;
            float baseHz = 1320f + index * 32f;
            double twoPi = Math.PI * 2.0;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float raw = NextWhite(ref seed);
                float hp = (raw - prev) * 0.5f;
                prev = raw;

                float snap = hp * (float)Math.Exp(-t * 1400.0) * 0.24f;
                double bodyFreq = (baseHz * 0.38) + (baseHz * 0.68) * Math.Exp(-t * 350.0);
                float body = (float)(Math.Sin(twoPi * bodyFreq * t) * Math.Exp(-t * 240.0) * 0.32);
                float overtone = (float)(Math.Sin(twoPi * (bodyFreq * 1.48) * t) * Math.Exp(-t * 320.0) * 0.10);

                float mono = snap + body + overtone;
                float pan = ((index % 2 == 0) ? 0.03f : -0.03f);
                left[i] = mono * (1.0f - pan);
                right[i] = mono * (1.0f + pan);
            }

            return EncodeStereoWav(left, right, 0.34f);
        }

        private static byte[] BuildUiClickWav()
        {
            int n = (int)(SampleRate * 0.020f);
            float[] left = new float[n];
            float[] right = new float[n];

            uint seed = 0x5549434Bu;
            float prev = 0f;
            double twoPi = Math.PI * 2.0;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float raw = NextWhite(ref seed);
                float hp = (raw - prev) * 0.5f;
                prev = raw;

                float snap = hp * (float)Math.Exp(-t * 1550.0) * 0.14f;
                float pop = (float)(Math.Sin(twoPi * (560.0 + 740.0 * Math.Exp(-t * 360.0)) * t) * Math.Exp(-t * 280.0) * 0.22);
                left[i] = snap + pop;
                right[i] = snap + pop;
            }

            return EncodeStereoWav(left, right, 0.30f);
        }

        private static byte[] EncodeStereoWav(float[] left, float[] right, float outCeiling)
        {
            int n = left.Length;
            int dataBytes = n * 4;
            byte[] wav = new byte[44 + dataBytes];

            using (MemoryStream ms = new MemoryStream(wav))
            using (BinaryWriter bw = new BinaryWriter(ms))
            {
                bw.Write(new byte[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
                bw.Write(36 + dataBytes);
                bw.Write(new byte[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E' });
                bw.Write(new byte[] { (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
                bw.Write(16);
                bw.Write((short)1); // PCM
                bw.Write((short)2); // Stereo
                bw.Write(SampleRate);
                bw.Write(SampleRate * 4);
                bw.Write((short)4);
                bw.Write((short)16);
                bw.Write(new byte[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
                bw.Write(dataBytes);

                int fadeInSamples = Math.Min(n / 6, (int)(SampleRate * 0.0015f));
                int fadeOutSamples = Math.Min(n / 4, (int)(SampleRate * 0.005f));

                for (int i = 0; i < n; i++)
                {
                    float env = 1.0f;
                    if (fadeInSamples > 0 && i < fadeInSamples)
                    {
                        env *= i / (float)fadeInSamples;
                    }
                    if (fadeOutSamples > 0 && i >= n - fadeOutSamples)
                    {
                        env *= (n - 1 - i) / (float)fadeOutSamples;
                    }

                    double sl = Math.Tanh(left[i] * env) * outCeiling;
                    double sr = Math.Tanh(right[i] * env) * outCeiling;

                    short il = (short)Math.Max(-32767, Math.Min(32767, Math.Round(sl * 32767.0)));
                    short ir = (short)Math.Max(-32767, Math.Min(32767, Math.Round(sr * 32767.0)));

                    bw.Write(il);
                    bw.Write(ir);
                }
            }

            return wav;
        }
    }
}
