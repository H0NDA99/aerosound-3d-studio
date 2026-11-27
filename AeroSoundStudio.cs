using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace AeroSoundStudio
{
    #region Native WASAPI & PolicyConfig COM Definitions

    [StructLayout(LayoutKind.Sequential)]
    public struct WAVEFORMATEX
    {
        public ushort wFormatTag;
        public ushort nChannels;
        public uint nSamplesPerSec;
        public uint nAvgBytesPerSec;
        public ushort nBlockAlign;
        public ushort wBitsPerSample;
        public ushort cbSize;
    }

    [Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        int GetMixFormat(string pszDeviceName, IntPtr ppFormat);
        int GetDeviceFormat(string pszDeviceName, bool bDefault, IntPtr ppFormat);
        int ResetDeviceFormat(string pszDeviceName);
        int SetDeviceFormat(string pszDeviceName, IntPtr pEndpointFormat, IntPtr MixFormat);
        int GetProcessingPeriod(string pszDeviceName, bool bDefault, IntPtr pmftDefaultPeriod, IntPtr pmftMinimumPeriod);
        int SetProcessingPeriod(string pszDeviceName, IntPtr pmftPeriod);
        int GetShareMode(string pszDeviceName, IntPtr pMode);
        int SetShareMode(string pszDeviceName, IntPtr mode);
        int GetPropertyValue(string pszDeviceName, bool bFxStore, IntPtr key, IntPtr pv);
        int SetPropertyValue(string pszDeviceName, bool bFxStore, IntPtr key, IntPtr pv);
        int SetDefaultEndpoint(string pszDeviceName, int role);
        int SetEndpointVisibility(string pszDeviceName, bool bVisible);
    }

    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
    class PolicyConfigClient { }

    [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [Out, MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        int OpenPropertyStore(int stgmAccess, out IntPtr ppProperties);
        int GetId([Out, MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
        int GetState(out int pdwState);
    }

    [Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        int GetCount(out uint pcDevices);
        int Item(uint nDevice, out IMMDevice ppDevice);
    }

    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IMMDeviceCollection ppDevices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice ppDevice);
    }

    [Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        int Initialize(int ShareMode, int StreamFlags, long hnsBufferDuration, long hnsPeriodicity, IntPtr pFormat, IntPtr AudioSessionGuid);
        int GetBufferSize(out uint pNumBufferFrames);
        int GetStreamLatency(out long phnsLatency);
        int GetCurrentPadding(out uint pNumPaddingFrames);
        int IsFormatSupported(int ShareMode, IntPtr pFormat, out IntPtr ppClosestMatch);
        int GetMixFormat(out IntPtr ppDeviceFormat);
        int GetDevicePeriod(out long phnsDefaultDevicePeriod, out long phnsMinimumDevicePeriod);
        int Start();
        int Stop();
        int Reset();
        int SetEventHandle(IntPtr eventHandle);
        int GetService(ref Guid riid, [Out, MarshalAs(UnmanagedType.IUnknown)] out object ppv);
    }

    [Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        int GetBuffer(out IntPtr ppData, out uint pNumFramesToRead, out uint pdwFlags, out ulong pu64DevicePosition, out ulong pu64QPCPosition);
        int ReleaseBuffer(uint NumFramesRead);
        int GetNextPacketSize(out uint pNumFramesInNextPacket);
    }

    [Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioRenderClient
    {
        int GetBuffer(uint NumFramesRequested, out IntPtr ppData);
        int ReleaseBuffer(uint NumFramesWritten, uint dwFlags);
    }

    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(IntPtr pNotify);
        int UnregisterControlChangeNotify(IntPtr pNotify);
        int GetChannelCount(out uint pnChannelCount);
        int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
        int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
        int GetMasterVolumeLevel(out float pfLevelDB);
        int GetMasterVolumeLevelScalar(out float pfLevel);
        int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
        int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
        int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
        int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
        int GetMute([Out, MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }

    #endregion

    #region 64-Bit Studio Biquad Filter

    public class BiquadFilter
    {
        private double b0 = 1.0, b1 = 0.0, b2 = 0.0, a1 = 0.0, a2 = 0.0;
        private double z1L = 0.0, z2L = 0.0;
        private double z1R = 0.0, z2R = 0.0;

        public void ResetState()
        {
            z1L = 0.0; z2L = 0.0;
            z1R = 0.0; z2R = 0.0;
        }

        public void SetPeaking(double fs, double freq, double q, double gainDb)
        {
            if (Math.Abs(gainDb) < 0.05)
            {
                b0 = 1.0; b1 = 0.0; b2 = 0.0; a1 = 0.0; a2 = 0.0;
                return;
            }
            double A = Math.Pow(10.0, gainDb / 40.0);
            double w0 = 2.0 * Math.PI * freq / fs;
            double cosw = Math.Cos(w0);
            double sinw = Math.Sin(w0);
            double alpha = sinw / (2.0 * q);

            double a0 = 1.0 + alpha / A;
            b0 = (1.0 + alpha * A) / a0;
            b1 = (-2.0 * cosw) / a0;
            b2 = (1.0 - alpha * A) / a0;
            a1 = (-2.0 * cosw) / a0;
            a2 = (1.0 - alpha / A) / a0;
        }

        public void SetLowShelf(double fs, double freq, double gainDb)
        {
            if (Math.Abs(gainDb) < 0.05)
            {
                b0 = 1.0; b1 = 0.0; b2 = 0.0; a1 = 0.0; a2 = 0.0;
                return;
            }
            double A = Math.Pow(10.0, gainDb / 40.0);
            double w0 = 2.0 * Math.PI * freq / fs;
            double cosw = Math.Cos(w0);
            double sinw = Math.Sin(w0);
            double alpha = sinw / 2.0 * Math.Sqrt(2.0);
            double sqrtA2Alpha = 2.0 * Math.Sqrt(A) * alpha;

            double a0 = (A + 1.0) + (A - 1.0) * cosw + sqrtA2Alpha;
            b0 = (A * ((A + 1.0) - (A - 1.0) * cosw + sqrtA2Alpha)) / a0;
            b1 = (2.0 * A * ((A - 1.0) - (A + 1.0) * cosw)) / a0;
            b2 = (A * ((A + 1.0) - (A - 1.0) * cosw - sqrtA2Alpha)) / a0;
            a1 = (-2.0 * ((A - 1.0) + (A + 1.0) * cosw)) / a0;
            a2 = ((A + 1.0) + (A - 1.0) * cosw - sqrtA2Alpha) / a0;
        }

        public void SetHighShelf(double fs, double freq, double gainDb)
        {
            if (Math.Abs(gainDb) < 0.05)
            {
                b0 = 1.0; b1 = 0.0; b2 = 0.0; a1 = 0.0; a2 = 0.0;
                return;
            }
            double A = Math.Pow(10.0, gainDb / 40.0);
            double w0 = 2.0 * Math.PI * freq / fs;
            double cosw = Math.Cos(w0);
            double sinw = Math.Sin(w0);
            double alpha = sinw / 2.0 * Math.Sqrt(2.0);
            double sqrtA2Alpha = 2.0 * Math.Sqrt(A) * alpha;

            double a0 = (A + 1.0) - (A - 1.0) * cosw + sqrtA2Alpha;
            b0 = (A * ((A + 1.0) + (A - 1.0) * cosw + sqrtA2Alpha)) / a0;
            b1 = (-2.0 * A * ((A - 1.0) + (A + 1.0) * cosw)) / a0;
            b2 = (A * ((A + 1.0) + (A - 1.0) * cosw - sqrtA2Alpha)) / a0;
            a1 = (2.0 * ((A - 1.0) - (A + 1.0) * cosw)) / a0;
            a2 = ((A + 1.0) - (A - 1.0) * cosw - sqrtA2Alpha) / a0;
        }

        public void SetHighPass(double fs, double freq, double q)
        {
            double w0 = 2.0 * Math.PI * freq / fs;
            double cosw = Math.Cos(w0);
            double sinw = Math.Sin(w0);
            double alpha = sinw / (2.0 * q);

            double a0 = 1.0 + alpha;
            b0 = ((1.0 + cosw) / 2.0) / a0;
            b1 = (-(1.0 + cosw)) / a0;
            b2 = ((1.0 + cosw) / 2.0) / a0;
            a1 = (-2.0 * cosw) / a0;
            a2 = (1.0 - alpha) / a0;
        }

        public void ProcessStereo(ref float left, ref float right)
        {
            double inL = left;
            double outL = b0 * inL + z1L;
            z1L = b1 * inL - a1 * outL + z2L;
            z2L = b2 * inL - a2 * outL;
            if (double.IsNaN(outL) || double.IsInfinity(outL)) { outL = 0.0; z1L = 0.0; z2L = 0.0; }
            left = (float)outL;

            double inR = right;
            double outR = b0 * inR + z1R;
            z1R = b1 * inR - a1 * outR + z2R;
            z2R = b2 * inR - a2 * outR;
            if (double.IsNaN(outR) || double.IsInfinity(outR)) { outR = 0.0; z1R = 0.0; z2R = 0.0; }
            right = (float)outR;
        }
    }

    #endregion

    #region Lock-Free Stereo Audio Ring Buffer & DSP Engine

    public class NativeAudioEngine
    {
        [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint uPeriod);
        [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint uPeriod);

        public static string FxSoundId = "{0.0.0.00000000}.{b6ee47a7-9107-4fde-ac9e-3e84ef6881be}";
        public static string HeadphonesId = "{0.0.0.00000000}.{f17570b9-cf47-4071-8b51-8fc08916df2d}";

        public volatile bool IsRunning = true;
        public volatile bool IsSystemAudioActive = false;
        public volatile bool IsSyntheticFootstepActive = false;

        // DSP Parameters
        public volatile float GainMasterBoostDb = 9.0f; // +9.0 dB Loudness Maximizer by default (~280% power)
        public volatile float GainFootsteps = 4.5f;
        public volatile float GainSubBass = 2.0f;
        public volatile float GainMudCut = -2.5f;
        public volatile float GainTrebleAir = 3.0f;
        public volatile float GainHarmanTame = -3.5f;
        public volatile float FreqHarmanTame = 6000.0f;
        public volatile float TargetPreampLinear = 2.81f;

        public volatile float PosX = 0.0f;
        public volatile float PosY = 0.0f;
        public volatile float PosZ = -1.5f;
        public volatile float HeadSize = 1.0f;
        public volatile string CurrentMode = "tactical_fps";
        public volatile string CurrentProfile = "hyperx_stinger";

        // Synthetic Test Generator State
        private double synthPhase = 0.0;
        private int synthSampleCounter = 0;
        private volatile float synthTriggerFreq = 0.0f;
        private volatile int synthTriggerDurationSamples = 0;
        private volatile int synthTriggerElapsed = 0;

        // Filters
        private BiquadFilter fltDcBlocker = new BiquadFilter();
        private BiquadFilter fltSubBass = new BiquadFilter();
        private BiquadFilter fltMudCut = new BiquadFilter();
        private BiquadFilter fltHarmanTame = new BiquadFilter();
        private BiquadFilter fltFootsteps = new BiquadFilter();
        private BiquadFilter fltTrebleAir = new BiquadFilter();
        private BiquadFilter fltPinna = new BiquadFilter();
        private object filterLock = new object();

        // Circular Ring Buffer between Capture Thread and Render Thread (65536 stereo frames = 131072 floats)
        private const int RING_FRAMES = 65536;
        private const int RING_MASK = RING_FRAMES - 1;
        private float[] ringL = new float[RING_FRAMES];
        private float[] ringR = new float[RING_FRAMES];
        private volatile int ringWriteFrame = 0;
        private volatile int ringReadFrame = 0;

        // Spectrum Bars for 60 FPS Native UI
        public int[] SpectrumBands = new int[36];
        public float[] PeakBands = new float[36];

        public NativeAudioEngine()
        {
            EnsureEndpointsFullVolume();
            UpdateFilters(48000.0);
            Thread capThread = new Thread(CaptureThreadLoop);
            capThread.IsBackground = true;
            capThread.Priority = ThreadPriority.Highest;
            capThread.Start();

            Thread renThread = new Thread(RenderThreadLoop);
            renThread.IsBackground = true;
            renThread.Priority = ThreadPriority.Highest;
            renThread.Start();
        }

        public static void EnsureEndpointsFullVolume()
        {
            try
            {
                Type t = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"));
                IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(t);
                Guid iidVol = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
                Guid emptyGuid = Guid.Empty;

                // 1. Force FxSound capture source to 100% (1.0f) and unmuted so Loopback never gets weak signal
                IMMDevice fxDev;
                if (enumerator.GetDevice(FxSoundId, out fxDev) == 0 && fxDev != null)
                {
                    object oVol;
                    if (fxDev.Activate(ref iidVol, 23, IntPtr.Zero, out oVol) == 0 && oVol != null)
                    {
                        IAudioEndpointVolume epVol = (IAudioEndpointVolume)oVol;
                        epVol.SetMute(false, ref emptyGuid);
                        epVol.SetMasterVolumeLevelScalar(1.0f, ref emptyGuid);
                    }
                }

                // 2. Ensure Physical Headphones are unmuted and at least 95% hardware volume
                IMMDevice hpDev;
                if (enumerator.GetDevice(HeadphonesId, out hpDev) == 0 && hpDev != null)
                {
                    object oVol2;
                    if (hpDev.Activate(ref iidVol, 23, IntPtr.Zero, out oVol2) == 0 && oVol2 != null)
                    {
                        IAudioEndpointVolume epVol2 = (IAudioEndpointVolume)oVol2;
                        epVol2.SetMute(false, ref emptyGuid);
                        float curVol;
                        epVol2.GetMasterVolumeLevelScalar(out curVol);
                        if (curVol < 0.95f)
                        {
                            epVol2.SetMasterVolumeLevelScalar(1.0f, ref emptyGuid);
                        }
                    }
                }
            }
            catch { }
        }

        public void TriggerSynthTone(float freqHz, int durationMs)
        {
            synthTriggerFreq = freqHz;
            synthTriggerDurationSamples = (48000 * durationMs) / 1000;
            synthTriggerElapsed = 0;
        }

        public void UpdateFilters(double sampleRate)
        {
            lock (filterLock)
            {
                fltDcBlocker.SetHighPass(sampleRate, 22.0, 0.707);
                fltSubBass.SetLowShelf(sampleRate, 65.0, GainSubBass);
                fltMudCut.SetPeaking(sampleRate, 280.0, 1.4, GainMudCut);
                fltHarmanTame.SetPeaking(sampleRate, FreqHarmanTame, 2.5, GainHarmanTame);
                fltFootsteps.SetPeaking(sampleRate, 2400.0, 1.25, GainFootsteps);
                fltTrebleAir.SetHighShelf(sampleRate, 11000.0, GainTrebleAir);

                if (PosZ > 0.1f)
                {
                    float rearFactor = Math.Min(1.0f, PosZ / 1.5f);
                    fltPinna.SetPeaking(sampleRate, 6500.0, 2.0, -3.5 * rearFactor);
                }
                else
                {
                    fltPinna.SetPeaking(sampleRate, 3800.0, 1.5, 0.0);
                }

                // Positive Loudness Maximizer Gain (+2.0 dB makeup for mud/sibilance cuts + user's Master Loudness Boost)
                float totalBoostDb = GainMasterBoostDb + 2.0f;
                TargetPreampLinear = (float)Math.Pow(10.0, totalBoostDb / 20.0);
            }
        }

        public static void SetDefaultEndpoint(string devId)
        {
            try
            {
                IPolicyConfig pc = (IPolicyConfig)new PolicyConfigClient();
                pc.SetDefaultEndpoint(devId, 0);
                pc.SetDefaultEndpoint(devId, 1);
                pc.SetDefaultEndpoint(devId, 2);
            }
            catch { }
        }

        public void SetSystemAudioActive(bool active)
        {
            if (active == IsSystemAudioActive) return;
            if (active)
            {
                EnsureEndpointsFullVolume();
                ringReadFrame = ringWriteFrame;
                SetDefaultEndpoint(FxSoundId);
                IsSystemAudioActive = true;
            }
            else
            {
                IsSystemAudioActive = false;
                SetDefaultEndpoint(HeadphonesId);
                EnsureEndpointsFullVolume();
            }
        }

        public void Shutdown()
        {
            IsSystemAudioActive = false;
            IsSyntheticFootstepActive = false;
            IsRunning = false;
            SetDefaultEndpoint(HeadphonesId);
        }

        private int AvailableRingFrames()
        {
            return (ringWriteFrame - ringReadFrame) & RING_MASK;
        }

        // Thread 1: Captures System Audio from FxSound Loopback into Lock-Free Ring Buffer
        private void CaptureThreadLoop()
        {
            timeBeginPeriod(1);
            float[] capTemp = new float[16384];

            while (IsRunning)
            {
                if (!IsSystemAudioActive)
                {
                    Thread.Sleep(20);
                    continue;
                }

                IAudioClient capClient = null;
                IAudioClient silentKeepAliveClient = null;

                try
                {
                    Type t = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"));
                    IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(t);
                    IMMDevice fxDev;
                    enumerator.GetDevice(FxSoundId, out fxDev);

                    Guid iidAudioClient = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
                    Guid iidCaptureClient = new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");
                    Guid iidRenderClient = new Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2");

                    // Properly-serviced silent stream on FxSound so Loopback clock never stalls during silence
                    object oKeep;
                    fxDev.Activate(ref iidAudioClient, 23, IntPtr.Zero, out oKeep);
                    silentKeepAliveClient = (IAudioClient)oKeep;
                    IntPtr pFmtKeep;
                    silentKeepAliveClient.GetMixFormat(out pFmtKeep);
                    silentKeepAliveClient.Initialize(0, 0, 1000000, 0, pFmtKeep, IntPtr.Zero);
                    uint keepBufSize;
                    silentKeepAliveClient.GetBufferSize(out keepBufSize);
                    object oKeepRen;
                    silentKeepAliveClient.GetService(ref iidRenderClient, out oKeepRen);
                    IAudioRenderClient keepRen = (IAudioRenderClient)oKeepRen;

                    IntPtr pInitialSilent;
                    keepRen.GetBuffer(keepBufSize, out pInitialSilent);
                    keepRen.ReleaseBuffer(keepBufSize, 2); // 2 = AUDCLNT_BUFFERFLAGS_SILENT
                    silentKeepAliveClient.Start();

                    // Loopback Capture Client on FxSound
                    object oCap;
                    fxDev.Activate(ref iidAudioClient, 23, IntPtr.Zero, out oCap);
                    capClient = (IAudioClient)oCap;
                    IntPtr pFmtCap;
                    capClient.GetMixFormat(out pFmtCap);
                    capClient.Initialize(0, 0x00020000, 1000000, 0, pFmtCap, IntPtr.Zero);
                    object oCapSvc;
                    capClient.GetService(ref iidCaptureClient, out oCapSvc);
                    IAudioCaptureClient capSvc = (IAudioCaptureClient)oCapSvc;

                    ringReadFrame = ringWriteFrame;
                    capClient.Start();

                    while (IsRunning && IsSystemAudioActive)
                    {
                        // Top up silent keep-alive buffer with AUDCLNT_BUFFERFLAGS_SILENT so it never plays garbage
                        uint keepPad;
                        silentKeepAliveClient.GetCurrentPadding(out keepPad);
                        if (keepPad < keepBufSize / 2)
                        {
                            uint toFill = keepBufSize - keepPad;
                            IntPtr pSil;
                            keepRen.GetBuffer(toFill, out pSil);
                            keepRen.ReleaseBuffer(toFill, 2);
                        }

                        uint pktFrames;
                        capSvc.GetNextPacketSize(out pktFrames);
                        if (pktFrames == 0)
                        {
                            Thread.Sleep(2);
                            continue;
                        }

                        while (pktFrames > 0 && IsSystemAudioActive)
                        {
                            IntPtr pData;
                            uint numFrames, flags;
                            ulong devPos, qpcPos;
                            capSvc.GetBuffer(out pData, out numFrames, out flags, out devPos, out qpcPos);

                            int samples = (int)(numFrames * 2);
                            if (samples > capTemp.Length) capTemp = new float[samples];

                            if ((flags & 2) != 0 || pData == IntPtr.Zero)
                            {
                                Array.Clear(capTemp, 0, samples);
                            }
                            else
                            {
                                Marshal.Copy(pData, capTemp, 0, samples);
                            }

                            capSvc.ReleaseBuffer(numFrames);

                            int w = ringWriteFrame;
                            for (int i = 0; i < (int)numFrames; i++)
                            {
                                int idx = (w + i) & RING_MASK;
                                ringL[idx] = capTemp[i * 2];
                                ringR[idx] = capTemp[i * 2 + 1];
                            }
                            ringWriteFrame = (w + (int)numFrames) & RING_MASK;

                            capSvc.GetNextPacketSize(out pktFrames);
                        }
                    }
                }
                catch
                {
                    Thread.Sleep(50);
                }
                finally
                {
                    try { if (capClient != null) capClient.Stop(); } catch { }
                    try { if (silentKeepAliveClient != null) silentKeepAliveClient.Stop(); } catch { }
                }
            }
            timeEndPeriod(1);
        }

        // Thread 2: Clock-Locked Render & Studio DSP Thread to Physical Headphones
        private void RenderThreadLoop()
        {
            timeBeginPeriod(1);
            float[] delayBufL = new float[512];
            float[] delayBufR = new float[512];
            int delayWriteIdx = 0;
            float smoothPreamp = 3.54f;
            float limiterEnv = 1.0f;
            float[] outInterleaved = new float[9600];

            while (IsRunning)
            {
                IAudioClient renClient = null;
                try
                {
                    Type t = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"));
                    IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(t);
                    IMMDevice hpDev;
                    enumerator.GetDevice(HeadphonesId, out hpDev);

                    Guid iidAudioClient = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
                    Guid iidRenderClient = new Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2");

                    object oRen;
                    hpDev.Activate(ref iidAudioClient, 23, IntPtr.Zero, out oRen);
                    renClient = (IAudioClient)oRen;
                    IntPtr pFmtRen;
                    renClient.GetMixFormat(out pFmtRen);
                    WAVEFORMATEX fmt = (WAVEFORMATEX)Marshal.PtrToStructure(pFmtRen, typeof(WAVEFORMATEX));
                    UpdateFilters(fmt.nSamplesPerSec);

                    // 80ms hardware buffer
                    renClient.Initialize(0, 0, 800000, 0, pFmtRen, IntPtr.Zero);
                    uint bufferFrames;
                    renClient.GetBufferSize(out bufferFrames);
                    object oRenSvc;
                    renClient.GetService(ref iidRenderClient, out oRenSvc);
                    IAudioRenderClient renSvc = (IAudioRenderClient)oRenSvc;

                    // Pre-fill 1440 frames (30ms) of silence before starting
                    IntPtr pPre;
                    renSvc.GetBuffer(1440, out pPre);
                    renSvc.ReleaseBuffer(1440, 2);
                    renClient.Start();

                    bool ringPrimed = false;

                    while (IsRunning)
                    {
                        uint padding;
                        renClient.GetCurrentPadding(out padding);

                        // Target maintaining 1440 frames (30ms) in the headphone DMA buffer
                        int targetPadding = 1440;
                        int framesNeeded = targetPadding - (int)padding;

                        if (framesNeeded <= 120)
                        {
                            Thread.Sleep(2);
                            continue;
                        }

                        if (framesNeeded > 1920) framesNeeded = 1920;

                        int availRing = AvailableRingFrames();
                        if (IsSystemAudioActive)
                        {
                            if (!ringPrimed)
                            {
                                if (availRing >= 1440) ringPrimed = true;
                            }
                            else if (availRing == 0)
                            {
                                ringPrimed = false;
                            }
                            // Prevent excess latency drift (>65ms in ring buffer)
                            if (availRing > 3120)
                            {
                                ringReadFrame = (ringWriteFrame - 1680) & RING_MASK;
                                availRing = 1680;
                            }
                        }
                        else
                        {
                            ringPrimed = false;
                        }

                        int r = ringReadFrame;
                        float x = PosX * HeadSize;
                        bool isOffCenter = Math.Abs(x) > 0.06f;
                        float pan = Math.Max(-1.0f, Math.Min(1.0f, x / 2.2f));
                        float gainL = pan > 0 ? (1.0f - pan * 0.45f) : 1.0f;
                        float gainR = pan < 0 ? (1.0f + pan * 0.45f) : 1.0f;
                        float delayL = (isOffCenter && pan > 0) ? (pan * 22.0f * HeadSize) : 0.0f;
                        float delayR = (isOffCenter && pan < 0) ? (-pan * 22.0f * HeadSize) : 0.0f;
                        bool widenStage = (CurrentMode == "cinematic_immersion");
                        float targetPre = TargetPreampLinear;

                        lock (filterLock)
                        {
                            for (int i = 0; i < framesNeeded; i++)
                            {
                                float L = 0.0f;
                                float R = 0.0f;

                                if (ringPrimed && i < availRing)
                                {
                                    int idx = (r + i) & RING_MASK;
                                    L = ringL[idx];
                                    R = ringR[idx];
                                }

                                // Mix in Built-in Synthetic Footstep or 7.1 Test Tone if active
                                if (IsSyntheticFootstepActive)
                                {
                                    synthSampleCounter++;
                                    // Trigger footstep pulse every 21600 samples (450ms)
                                    int posInBeat = synthSampleCounter % 21600;
                                    if (posInBeat < 4800)
                                    {
                                        double env = Math.Exp(-posInBeat / 950.0);
                                        double freq = 145.0 * Math.Exp(-posInBeat / 1800.0) + 42.0;
                                        synthPhase += 2.0 * Math.PI * freq / 48000.0;
                                        // Add subtle crisp transient click for footstep grit
                                        double grit = (posInBeat < 400) ? (Math.Sin(posInBeat * 1.7) * 0.35) : 0.0;
                                        float pulse = (float)((Math.Sin(synthPhase) + grit) * env * 0.55);
                                        L += pulse;
                                        R += pulse;
                                    }
                                }

                                if (synthTriggerElapsed < synthTriggerDurationSamples)
                                {
                                    synthTriggerElapsed++;
                                    double env = Math.Exp(-synthTriggerElapsed / 4500.0);
                                    synthPhase += 2.0 * Math.PI * synthTriggerFreq / 48000.0;
                                    float chime = (float)(Math.Sin(synthPhase) * env * 0.52);
                                    L += chime;
                                    R += chime;
                                }

                                // Smooth Loudness Preamp interpolation (prevents zipper clicks)
                                smoothPreamp = smoothPreamp * 0.995f + targetPre * 0.005f;
                                L *= smoothPreamp;
                                R *= smoothPreamp;

                                // Studio 64-bit Biquad Chain
                                fltDcBlocker.ProcessStereo(ref L, ref R);
                                fltSubBass.ProcessStereo(ref L, ref R);
                                fltMudCut.ProcessStereo(ref L, ref R);
                                fltHarmanTame.ProcessStereo(ref L, ref R);
                                fltFootsteps.ProcessStereo(ref L, ref R);
                                fltPinna.ProcessStereo(ref L, ref R);
                                fltTrebleAir.ProcessStereo(ref L, ref R);

                                if (widenStage)
                                {
                                    float mid = 0.5f * (L + R);
                                    float side = 0.5f * (L - R) * 1.28f;
                                    L = mid + side;
                                    R = mid - side;
                                }

                                float outL, outR;
                                if (isOffCenter)
                                {
                                    delayBufL[delayWriteIdx] = L;
                                    delayBufR[delayWriteIdx] = R;

                                    // Fractional-sample linear interpolation for click-free 3D movement
                                    float readPosL = delayWriteIdx - delayL + 512.0f;
                                    int idxL0 = ((int)readPosL) & 511;
                                    int idxL1 = (idxL0 + 1) & 511;
                                    float fracL = readPosL - (int)readPosL;

                                    float readPosR = delayWriteIdx - delayR + 512.0f;
                                    int idxR0 = ((int)readPosR) & 511;
                                    int idxR1 = (idxR0 + 1) & 511;
                                    float fracR = readPosR - (int)readPosR;

                                    delayWriteIdx = (delayWriteIdx + 1) & 511;

                                    outL = (delayBufL[idxL0] * (1.0f - fracL) + delayBufL[idxL1] * fracL) * gainL;
                                    outR = (delayBufR[idxR0] * (1.0f - fracR) + delayBufR[idxR1] * fracR) * gainR;
                                }
                                else
                                {
                                    outL = L;
                                    outR = R;
                                }

                                // 2-Stage Studio Loudness Maximizer & Transparent Brickwall Limiter (0.985f ceiling)
                                float peak = Math.Max(Math.Abs(outL), Math.Abs(outR));
                                float targetGain = peak > 0.985f ? (0.985f / peak) : 1.0f;
                                if (targetGain < limiterEnv)
                                    limiterEnv = targetGain; // Instant brickwall attack on loud peaks
                                else
                                    limiterEnv = limiterEnv * 0.9992f + targetGain * 0.0008f; // Smooth musical recovery

                                outInterleaved[i * 2] = outL * limiterEnv;
                                outInterleaved[i * 2 + 1] = outR * limiterEnv;
                            }
                        }

                        if (ringPrimed)
                        {
                            int consumed = Math.Min(framesNeeded, availRing);
                            ringReadFrame = (r + consumed) & RING_MASK;
                        }

                        UpdateSpectrum(outInterleaved, framesNeeded * 2);

                        IntPtr pOut;
                        renSvc.GetBuffer((uint)framesNeeded, out pOut);
                        Marshal.Copy(outInterleaved, 0, pOut, framesNeeded * 2);
                        renSvc.ReleaseBuffer((uint)framesNeeded, 0);
                    }
                }
                catch
                {
                    Thread.Sleep(50);
                }
                finally
                {
                    try { if (renClient != null) renClient.Stop(); } catch { }
                }
            }
            timeEndPeriod(1);
        }

        private void UpdateSpectrum(float[] buf, int totalSamples)
        {
            if (totalSamples < 72) return;
            int numBands = SpectrumBands.Length;
            int step = Math.Max(2, (totalSamples / 2) / numBands);
            for (int b = 0; b < numBands; b++)
            {
                float sum = 0f;
                int start = (b * step) * 2;
                int count = 0;
                for (int i = start; i < totalSamples - 1 && count < 10; i += 2, count++)
                {
                    sum += Math.Abs(buf[i]) + Math.Abs(buf[i + 1]);
                }
                float avg = count > 0 ? (sum / count) : 0f;
                int val = (int)Math.Min(255, avg * 360.0f);
                SpectrumBands[b] = (SpectrumBands[b] * 2 + val * 3) / 5;
                if (SpectrumBands[b] > PeakBands[b])
                    PeakBands[b] = SpectrumBands[b];
                else
                    PeakBands[b] = Math.Max(0f, PeakBands[b] - 2.2f);
            }
        }
    }

    #endregion

    #region Standalone Native Desktop Window (Zero Browser / Zero Edge)

    public class StudioForm : Form
    {
        private NativeAudioEngine engine;
        private System.Windows.Forms.Timer uiTimer;

        // Colors
        private Color colBgDark = Color.FromArgb(9, 13, 22);
        private Color colCard = Color.FromArgb(16, 24, 40);
        private Color colCardHover = Color.FromArgb(24, 36, 58);
        private Color colCyan = Color.FromArgb(0, 242, 254);
        private Color colGreen = Color.FromArgb(0, 255, 170);
        private Color colPurple = Color.FromArgb(157, 78, 221);
        private Color colPink = Color.FromArgb(255, 51, 102);
        private Color colText = Color.FromArgb(240, 246, 252);
        private Color colMuted = Color.FromArgb(139, 148, 158);
        private Color colBorder = Color.FromArgb(36, 48, 72);

        // Layout Rectangles
        private Rectangle rectHeader;
        private Rectangle rectCloseBtn;
        private Rectangle rectMinBtn;
        private Rectangle rectProfileDropdown;

        private Rectangle rectLeftCard;
        private Rectangle rectRadar;
        private Rectangle rectHeadSlider;
        private Rectangle rectBtnOrbit;
        private Rectangle rectBtn71;
        private Rectangle rectBtnCenter;
        private Rectangle rectBtnActivate;
        private Rectangle rectBtnFootstepTest;

        private Rectangle rectModesCard;
        private Rectangle[] rectModeBtns = new Rectangle[4];
        private Rectangle rectSlidersCard;
        private Rectangle rectMasterVolumeSlider;
        private Rectangle[] rectSliders = new Rectangle[4];
        private Rectangle rectVisualizer;

        // Interactive State
        private bool isDraggingWindow = false;
        private Point dragWindowStart;
        private bool isDraggingRadar = false;
        private int activeSliderIdx = -1;
        private bool isDraggingHeadSlider = false;
        private bool isDraggingMasterVolume = false;

        private float beaconPixelX;
        private float beaconPixelY;
        private float radarCenterX;
        private float radarCenterY;
        private float radarMaxRadius = 128f;
        private bool autoOrbit = false;
        private float orbitAngle = -(float)(Math.PI / 2.0);
        private string activeChannelLabel = "";

        private string[] profileKeys = { "hyperx_stinger", "hyperx_cloud2", "dt_770", "flat" };
        private string[] profileNames = {
            "🎧 HyperX Cloud Stinger (Harman Compensated)",
            "🎧 HyperX Cloud II / Cloud Core (Tuned)",
            "🎧 Beyerdynamic DT 770 PRO (Tuned)",
            "🎧 Studio Flat Reference (Uncompensated)"
        };
        private int selectedProfileIdx = 0;

        private string[] modeKeys = { "tactical_fps", "audiophile_flat", "bass_boost", "cinematic_immersion" };
        private string[] modeTitles = { "🎯 Competitive FPS", "🎵 Music & Vocals", "⚡ Bass & Action", "🎬 3D Cinema & RPG" };
        private string[] modeSubtitles = { "Footsteps & Cues", "Harman Studio Pure", "Deep 65Hz Punch", "Wide Soundstage" };
        private int selectedModeIdx = 0;

        public StudioForm()
        {
            this.Text = "AeroSound 3D Studio - Standalone Native Audio Engine";
            this.Size = new Size(1140, 730);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.None;
            this.BackColor = colBgDark;
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);

            ComputeLayout();

            engine = new NativeAudioEngine();
            ApplyModePreset(0);

            uiTimer = new System.Windows.Forms.Timer();
            uiTimer.Interval = 16; // 60 FPS
            uiTimer.Tick += OnUiTick;
            uiTimer.Start();
        }

        private void ComputeLayout()
        {
            rectHeader = new Rectangle(0, 0, Width, 60);
            rectCloseBtn = new Rectangle(Width - 48, 14, 32, 32);
            rectMinBtn = new Rectangle(Width - 88, 14, 32, 32);
            rectProfileDropdown = new Rectangle(355, 13, 360, 34);

            rectLeftCard = new Rectangle(20, 76, 410, 634);
            radarCenterX = rectLeftCard.X + rectLeftCard.Width / 2f;
            radarCenterY = rectLeftCard.Y + 188f;
            rectRadar = new Rectangle((int)(radarCenterX - radarMaxRadius), (int)(radarCenterY - radarMaxRadius), (int)(radarMaxRadius * 2), (int)(radarMaxRadius * 2));

            beaconPixelX = radarCenterX;
            beaconPixelY = radarCenterY - radarMaxRadius * 0.65f;

            rectHeadSlider = new Rectangle(rectLeftCard.X + 20, rectLeftCard.Y + 382, rectLeftCard.Width - 40, 44);

            int btnW = (rectLeftCard.Width - 56) / 3;
            rectBtnOrbit = new Rectangle(rectLeftCard.X + 18, rectLeftCard.Y + 440, btnW, 36);
            rectBtn71 = new Rectangle(rectBtnOrbit.Right + 10, rectLeftCard.Y + 440, btnW, 36);
            rectBtnCenter = new Rectangle(rectBtn71.Right + 10, rectLeftCard.Y + 440, btnW, 36);

            rectBtnActivate = new Rectangle(rectLeftCard.X + 18, rectLeftCard.Y + 492, rectLeftCard.Width - 36, 52);
            rectBtnFootstepTest = new Rectangle(rectLeftCard.X + 18, rectLeftCard.Y + 556, rectLeftCard.Width - 36, 42);

            int rightX = rectLeftCard.Right + 18;
            int rightW = Width - rightX - 20;

            rectModesCard = new Rectangle(rightX, 76, rightW, 195);
            int modeW = (rightW - 66) / 4;
            for (int i = 0; i < 4; i++)
            {
                rectModeBtns[i] = new Rectangle(rightX + 18 + i * (modeW + 10), rectModesCard.Y + 46, modeW, 76);
            }

            rectSlidersCard = new Rectangle(rightX, rectModesCard.Bottom + 16, rightW, 423);
            rectMasterVolumeSlider = new Rectangle(rightX + 18, rectSlidersCard.Y + 44, rightW - 36, 48);
            int slW = (rightW - 56) / 2;
            rectSliders[0] = new Rectangle(rightX + 18, rectSlidersCard.Y + 104, slW, 50);
            rectSliders[1] = new Rectangle(rightX + 38 + slW, rectSlidersCard.Y + 104, slW, 50);
            rectSliders[2] = new Rectangle(rightX + 18, rectSlidersCard.Y + 166, slW, 50);
            rectSliders[3] = new Rectangle(rightX + 38 + slW, rectSlidersCard.Y + 166, slW, 50);

            rectVisualizer = new Rectangle(rightX + 18, rectSlidersCard.Y + 234, rightW - 36, 168);
        }

        private void ApplyModePreset(int idx)
        {
            selectedModeIdx = idx;
            engine.CurrentMode = modeKeys[idx];

            if (idx == 0) // Competitive FPS
            {
                engine.GainFootsteps = 5.0f;
                engine.GainSubBass = 1.5f;
                engine.GainMudCut = -3.5f;
                engine.GainTrebleAir = 3.0f;
            }
            else if (idx == 1) // Music & Vocals (Harman Pure)
            {
                engine.GainFootsteps = 0.0f;
                engine.GainSubBass = 3.0f;
                engine.GainMudCut = -3.0f;
                engine.GainTrebleAir = 2.5f;
            }
            else if (idx == 2) // Bass & Action
            {
                engine.GainFootsteps = 0.0f;
                engine.GainSubBass = 6.5f;
                engine.GainMudCut = -3.0f;
                engine.GainTrebleAir = 2.5f;
            }
            else if (idx == 3) // 3D Cinema & RPG
            {
                engine.GainFootsteps = 1.5f;
                engine.GainSubBass = 4.5f;
                engine.GainMudCut = -2.5f;
                engine.GainTrebleAir = 4.0f;
            }

            engine.UpdateFilters(48000.0);
        }

        private void CycleHeadphoneProfile()
        {
            selectedProfileIdx = (selectedProfileIdx + 1) % profileKeys.Length;
            string p = profileKeys[selectedProfileIdx];
            engine.CurrentProfile = p;

            if (p == "hyperx_stinger") { engine.GainHarmanTame = -4.5f; engine.FreqHarmanTame = 6000f; }
            else if (p == "hyperx_cloud2") { engine.GainHarmanTame = -3.0f; engine.FreqHarmanTame = 7500f; }
            else if (p == "dt_770") { engine.GainHarmanTame = -6.0f; engine.FreqHarmanTame = 8500f; }
            else { engine.GainHarmanTame = 0.0f; }

            engine.UpdateFilters(48000.0);
        }

        private void OnUiTick(object sender, EventArgs e)
        {
            if (autoOrbit)
            {
                orbitAngle += 0.025f;
                float r = radarMaxRadius * 0.72f;
                beaconPixelX = radarCenterX + (float)Math.Cos(orbitAngle) * r;
                beaconPixelY = radarCenterY + (float)Math.Sin(orbitAngle) * r;
                UpdateEngineRadarFromPixels();
            }
            this.Invalidate();
        }

        private void UpdateEngineRadarFromPixels()
        {
            float dx = beaconPixelX - radarCenterX;
            float dy = beaconPixelY - radarCenterY;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            if (dist > radarMaxRadius)
            {
                dx = (dx / dist) * radarMaxRadius;
                dy = (dy / dist) * radarMaxRadius;
                beaconPixelX = radarCenterX + dx;
                beaconPixelY = radarCenterY + dy;
            }

            engine.PosX = (dx / radarMaxRadius) * 2.5f;
            engine.PosZ = (dy / radarMaxRadius) * 2.5f;
            engine.UpdateFilters(48000.0);
        }

        private void Start71SurroundSequence()
        {
            autoOrbit = false;
            Thread seqThread = new Thread(() =>
            {
                string[] names = { "FRONT LEFT", "CENTER", "FRONT RIGHT", "RIGHT SURROUND", "REAR RIGHT", "REAR LEFT", "LEFT SURROUND", "SUBWOOFER LFE" };
                float[] xs = { -1.2f, 0.0f, 1.2f, 1.8f, 1.3f, -1.3f, -1.8f, 0.0f };
                float[] zs = { -1.5f, -1.8f, -1.5f, 0.0f, 1.5f, 1.5f, 0.0f, -0.6f };
                float[] freqs = { 440f, 523.25f, 659.25f, 587.33f, 392f, 349.23f, 493.88f, 62f };

                for (int i = 0; i < names.Length; i++)
                {
                    if (!engine.IsRunning) break;
                    activeChannelLabel = names[i];
                    beaconPixelX = radarCenterX + (xs[i] / 2.5f) * radarMaxRadius;
                    beaconPixelY = radarCenterY + (zs[i] / 2.5f) * radarMaxRadius;
                    UpdateEngineRadarFromPixels();
                    engine.TriggerSynthTone(freqs[i], 380);
                    Thread.Sleep(620);
                }
                activeChannelLabel = "";
                beaconPixelX = radarCenterX;
                beaconPixelY = radarCenterY - radarMaxRadius * 0.65f;
                UpdateEngineRadarFromPixels();
            });
            seqThread.IsBackground = true;
            seqThread.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            using (Font fBold9 = new Font("Segoe UI", 9f, FontStyle.Bold))
            using (Font fBold10 = new Font("Segoe UI", 10f, FontStyle.Bold))
            using (Font fBold11 = new Font("Segoe UI", 11f, FontStyle.Bold))
            using (Font fBold13 = new Font("Segoe UI", 13f, FontStyle.Bold))
            using (Font fReg9 = new Font("Segoe UI", 9f, FontStyle.Regular))
            using (Font fMono9 = new Font("Consolas", 9.5f, FontStyle.Bold))
            {
                // 1. Header Bar
                using (SolidBrush brHeader = new SolidBrush(Color.FromArgb(12, 18, 30)))
                    g.FillRectangle(brHeader, rectHeader);
                using (Pen penBorder = new Pen(colBorder, 1f))
                    g.DrawLine(penBorder, 0, rectHeader.Bottom, Width, rectHeader.Bottom);

                // Badge
                Rectangle rectBadge = new Rectangle(20, 16, 68, 26);
                using (LinearGradientBrush brBadge = new LinearGradientBrush(rectBadge, colCyan, colPurple, 35f))
                    g.FillRectangle(brBadge, rectBadge);
                g.DrawString("DTS 3D", fBold10, Brushes.Black, 27, 19);
                g.DrawString("AEROSOUND STUDIO  •  NATIVE DESKTOP ENGINE", fBold11, Brushes.White, 98, 19);

                // Headphone Selector Box in Header
                using (SolidBrush brDrop = new SolidBrush(Color.FromArgb(20, 32, 54)))
                using (Pen penDrop = new Pen(Color.FromArgb(90, 0, 242, 254), 1f))
                {
                    g.FillRectangle(brDrop, rectProfileDropdown);
                    g.DrawRectangle(penDrop, rectProfileDropdown);
                }
                using (SolidBrush brCyan = new SolidBrush(colCyan))
                    g.DrawString(profileNames[selectedProfileIdx] + "  ▾", fBold9, brCyan, rectProfileDropdown.X + 12, rectProfileDropdown.Y + 8);

                // Status Pill
                Rectangle rectStatus = new Rectangle(735, 15, 210, 30);
                Color statusCol = engine.IsSystemAudioActive ? colGreen : colCyan;
                using (SolidBrush brSt = new SolidBrush(Color.FromArgb(25, statusCol)))
                using (Pen penSt = new Pen(Color.FromArgb(100, statusCol)))
                {
                    g.FillRectangle(brSt, rectStatus);
                    g.DrawRectangle(penSt, rectStatus);
                }
                using (SolidBrush brDot = new SolidBrush(statusCol))
                {
                    g.FillEllipse(brDot, rectStatus.X + 12, rectStatus.Y + 10, 9, 9);
                    string stText = engine.IsSystemAudioActive ? "SYSTEM AUDIO ENHANCED" : "48 kHz ENGINE READY";
                    g.DrawString(stText, fBold9, brDot, rectStatus.X + 28, rectStatus.Y + 7);
                }

                // Minimize & Close Buttons
                using (SolidBrush brBtn = new SolidBrush(Color.FromArgb(25, 35, 52)))
                {
                    g.FillRectangle(brBtn, rectMinBtn);
                    g.FillRectangle(brBtn, rectCloseBtn);
                }
                g.DrawString("—", fBold10, Brushes.LightGray, rectMinBtn.X + 8, rectMinBtn.Y + 6);
                g.DrawString("✕", fBold10, Brushes.White, rectCloseBtn.X + 9, rectCloseBtn.Y + 6);

                // 2. Left Card: 3D Tactical Spatial Radar
                DrawCard(g, rectLeftCard, "3D SPATIAL TACTICAL RADAR", "DRAG BEACON", fBold10, fReg9);

                // Radar Circles & Crosshairs
                using (Pen penRing = new Pen(Color.FromArgb(40, 0, 242, 254), 1f))
                {
                    float[] rings = { 0.35f, 0.68f, 1.0f };
                    foreach (float rf in rings)
                    {
                        float r = radarMaxRadius * rf;
                        g.DrawEllipse(penRing, radarCenterX - r, radarCenterY - r, r * 2, r * 2);
                    }
                    g.DrawLine(penRing, radarCenterX, rectRadar.Top + 10, radarCenterX, rectRadar.Bottom - 10);
                    g.DrawLine(penRing, rectRadar.Left + 10, radarCenterY, rectRadar.Right - 10, radarCenterY);
                }

                using (SolidBrush brMuted = new SolidBrush(colMuted))
                {
                    g.DrawString("FRONT (0°)", fReg9, brMuted, radarCenterX - 32, rectRadar.Top - 16);
                    g.DrawString("REAR (180°)", fReg9, brMuted, radarCenterX - 34, rectRadar.Bottom + 2);
                    g.DrawString("L", fBold9, brMuted, rectRadar.Left - 14, radarCenterY - 8);
                    g.DrawString("R", fBold9, brMuted, rectRadar.Right + 4, radarCenterY - 8);
                }

                // Center Listener Head
                using (SolidBrush brHead = new SolidBrush(Color.FromArgb(30, 42, 66)))
                using (Pen penCyan = new Pen(colCyan, 2f))
                using (SolidBrush brCyan = new SolidBrush(colCyan))
                {
                    g.FillEllipse(brHead, radarCenterX - 15, radarCenterY - 15, 30, 30);
                    g.DrawEllipse(penCyan, radarCenterX - 15, radarCenterY - 15, 30, 30);
                    g.FillRectangle(brCyan, radarCenterX - 21, radarCenterY - 7, 5, 14);
                    g.FillRectangle(brCyan, radarCenterX + 16, radarCenterY - 7, 5, 14);

                    // Dashed line to beacon
                    using (Pen penDash = new Pen(Color.FromArgb(90, 0, 242, 254), 1.5f))
                    {
                        penDash.DashStyle = DashStyle.Dash;
                        g.DrawLine(penDash, radarCenterX, radarCenterY, beaconPixelX, beaconPixelY);
                    }

                    // Glowing Beacon
                    for (int r = 22; r >= 6; r -= 4)
                    {
                        using (SolidBrush brGlow = new SolidBrush(Color.FromArgb(26, 0, 242, 254)))
                            g.FillEllipse(brGlow, beaconPixelX - r, beaconPixelY - r, r * 2, r * 2);
                    }
                    g.FillEllipse(Brushes.White, beaconPixelX - 5, beaconPixelY - 5, 10, 10);
                }

                // Coordinates Readout
                Rectangle rectCoord = new Rectangle(rectLeftCard.X + 18, rectLeftCard.Y + 340, rectLeftCard.Width - 36, 32);
                using (SolidBrush brCoord = new SolidBrush(Color.FromArgb(10, 14, 24)))
                    g.FillRectangle(brCoord, rectCoord);

                float dx = beaconPixelX - radarCenterX;
                float dy = beaconPixelY - radarCenterY;
                int deg = (int)Math.Round(Math.Atan2(dx, -dy) * (180.0 / Math.PI));
                if (deg < 0) deg += 360;
                float distMeters = (float)Math.Sqrt(dx * dx + dy * dy) / radarMaxRadius * 2.5f;
                string pinnaStr = !string.IsNullOrEmpty(activeChannelLabel) ? activeChannelLabel : (engine.PosZ > 0.1f ? "REAR SHADOW" : "FRONT CLEAR");
                Color pinnaCol = engine.PosZ > 0.1f ? colPink : colGreen;

                using (SolidBrush brCy = new SolidBrush(colCyan))
                using (SolidBrush brPin = new SolidBrush(pinnaCol))
                {
                    g.DrawString(string.Format("AZIMUTH: {0}°   |   DIST: {1:0.0}m", deg, distMeters), fMono9, brCy, rectCoord.X + 10, rectCoord.Y + 7);
                    g.DrawString(pinnaStr, fMono9, brPin, rectCoord.Right - 120, rectCoord.Y + 7);
                }

                // Head Size Slider
                DrawHorizontalSlider(g, rectHeadSlider, "👤 Head Size ITD Calibration",
                    engine.HeadSize < 0.9f ? "Small (14cm)" : (engine.HeadSize > 1.15f ? "XL (19cm)" : (engine.HeadSize > 1.05f ? "Large (18cm)" : "Medium (16cm)")),
                    (engine.HeadSize - 0.75f) / 0.60f, fBold9, fMono9);

                // Radar Control Buttons
                DrawButton(g, rectBtnOrbit, autoOrbit ? "⏸ Pause Orbit" : "🔄 Orbit 360°", autoOrbit, colCyan, fBold9);
                DrawButton(g, rectBtn71, "🔊 7.1 Test", !string.IsNullOrEmpty(activeChannelLabel), colCyan, fBold9);
                DrawButton(g, rectBtnCenter, "🎯 Center 0°", false, colCyan, fBold9);

                // Big Activate Button
                using (LinearGradientBrush brAct = new LinearGradientBrush(rectBtnActivate,
                    engine.IsSystemAudioActive ? colGreen : colCyan,
                    engine.IsSystemAudioActive ? Color.FromArgb(0, 200, 120) : Color.FromArgb(0, 180, 255), 0f))
                {
                    g.FillRectangle(brAct, rectBtnActivate);
                }
                string actLabel = engine.IsSystemAudioActive
                    ? "🟢 SYSTEM-WIDE AUDIO ENHANCEMENT: ON (CLICK TO STOP)"
                    : "⚡ ACTIVATE SYSTEM-WIDE AUDIO (GAMES, MUSIC, MOVIES)";
                SizeF szAct = g.MeasureString(actLabel, fBold10);
                g.DrawString(actLabel, fBold10, Brushes.Black,
                    rectBtnActivate.X + (rectBtnActivate.Width - szAct.Width) / 2f,
                    rectBtnActivate.Y + (rectBtnActivate.Height - szAct.Height) / 2f);

                // Footstep Test Button
                DrawButton(g, rectBtnFootstepTest,
                    engine.IsSyntheticFootstepActive ? "⏹ STOP BUILT-IN FOOTSTEP TEST" : "▶ PLAY BUILT-IN TACTICAL FOOTSTEP TEST",
                    engine.IsSyntheticFootstepActive, colPink, fBold9);

                // 3. Right Top Card: Task Sound Profiles
                DrawCard(g, rectModesCard, "TASK SOUND PROFILES (1-CLICK SWITCH)", "ACTIVE PRESET", fBold10, fReg9);
                for (int i = 0; i < 4; i++)
                {
                    bool active = (selectedModeIdx == i);
                    Rectangle rm = rectModeBtns[i];
                    using (SolidBrush brM = new SolidBrush(active ? Color.FromArgb(28, 0, 242, 254) : Color.FromArgb(22, 32, 52)))
                    using (Pen penM = new Pen(active ? colCyan : colBorder, active ? 2f : 1f))
                    {
                        g.FillRectangle(brM, rm);
                        g.DrawRectangle(penM, rm);
                    }
                    g.DrawString(modeTitles[i], fBold10, Brushes.White, rm.X + 10, rm.Y + 16);
                    using (SolidBrush brSub = new SolidBrush(active ? colCyan : colMuted))
                        g.DrawString(modeSubtitles[i], fReg9, brSub, rm.X + 10, rm.Y + 42);
                }

                // Active Calibration Banner inside Modes Card
                Rectangle rectBanner = new Rectangle(rectModesCard.X + 18, rectModesCard.Bottom - 54, rectModesCard.Width - 36, 40);
                using (LinearGradientBrush brBan = new LinearGradientBrush(rectBanner, Color.FromArgb(45, 157, 78, 221), Color.FromArgb(25, 0, 242, 254), 0f))
                using (Pen penBan = new Pen(Color.FromArgb(90, 157, 78, 221), 1f))
                {
                    g.FillRectangle(brBan, rectBanner);
                    g.DrawRectangle(penBan, rectBanner);
                }
                string calInfo = string.Format("ACTIVE TUNING:  +{0:0.0} dB Master Loudness Boost  •  6kHz Sibilance Cut ({1:0.0} dB)  •  100% Endpoint Power",
                    engine.GainMasterBoostDb, engine.GainHarmanTame);
                g.DrawString(calInfo, fBold9, Brushes.White, rectBanner.X + 14, rectBanner.Y + 11);

                // 4. Right Bottom Card: Custom EQ Sliders & 60 FPS Spectrum Visualizer
                DrawCard(g, rectSlidersCard, "REAL-TIME STUDIO DSP & LOUDNESS MAXIMIZER", "HIGH-POWER OUTPUT ARMED", fBold10, fReg9);

                int pctLoud = (int)Math.Round(Math.Pow(10.0, engine.GainMasterBoostDb / 20.0) * 100.0);
                DrawHorizontalSlider(g, rectMasterVolumeSlider, "🔥 Master Volume & Loudness Maximizer Boost (High Power)",
                    string.Format("+{0:0.0} dB ({1}% Loudness)", engine.GainMasterBoostDb, pctLoud),
                    engine.GainMasterBoostDb / 18f, fBold9, fMono9);

                DrawHorizontalSlider(g, rectSliders[0], "👟 Footstep & Vocal Clarity (2.4 kHz)", FormatDb(engine.GainFootsteps), (engine.GainFootsteps + 3f) / 13f, fBold9, fMono9);
                DrawHorizontalSlider(g, rectSliders[1], "🔊 Deep Sub-Bass Punch (65 Hz)", FormatDb(engine.GainSubBass), (engine.GainSubBass + 3f) / 13f, fBold9, fMono9);
                DrawHorizontalSlider(g, rectSliders[2], "🧹 Low-Mid Mud & Boxiness Cut (280 Hz)", FormatDb(engine.GainMudCut), (engine.GainMudCut + 8f) / 10f, fBold9, fMono9);
                DrawHorizontalSlider(g, rectSliders[3], "🌐 3D Soundstage Air & Treble (11 kHz)", FormatDb(engine.GainTrebleAir), (engine.GainTrebleAir + 3f) / 11f, fBold9, fMono9);

                // Spectrum Visualizer Box
                using (SolidBrush brVis = new SolidBrush(Color.FromArgb(8, 12, 20)))
                using (Pen penVis = new Pen(colBorder, 1f))
                {
                    g.FillRectangle(brVis, rectVisualizer);
                    g.DrawRectangle(penVis, rectVisualizer);
                }

                int numBars = engine.SpectrumBands.Length;
                float barSlotW = (float)(rectVisualizer.Width - 24) / numBars;
                for (int i = 0; i < numBars; i++)
                {
                    float val = engine.SpectrumBands[i];
                    float h = (val / 255f) * (rectVisualizer.Height - 24);
                    if (h < 2f) h = 2f;
                    float bx = rectVisualizer.X + 12 + i * barSlotW;
                    float by = rectVisualizer.Bottom - 10 - h;

                    RectangleF rBar = new RectangleF(bx, by, Math.Max(4f, barSlotW - 4f), h);
                    using (LinearGradientBrush brBar = new LinearGradientBrush(
                        new PointF(bx, rectVisualizer.Bottom), new PointF(bx, rectVisualizer.Top), colCyan, colPink))
                    {
                        g.FillRectangle(brBar, rBar);
                    }

                    // Peak hold cap
                    float pkH = (engine.PeakBands[i] / 255f) * (rectVisualizer.Height - 24);
                    if (pkH > 4f)
                    {
                        using (SolidBrush brCap = new SolidBrush(colCyan))
                            g.FillRectangle(brCap, bx, rectVisualizer.Bottom - 12 - pkH, Math.Max(4f, barSlotW - 4f), 2f);
                    }
                }
            }
        }

        private string FormatDb(float v)
        {
            return (v >= 0f ? "+" : "") + v.ToString("0.0") + " dB";
        }

        private void DrawCard(Graphics g, Rectangle r, string title, string rightTag, Font fTitle, Font fTag)
        {
            using (SolidBrush br = new SolidBrush(colCard))
            using (Pen pen = new Pen(colBorder, 1f))
            {
                g.FillRectangle(br, r);
                g.DrawRectangle(pen, r);
            }
            using (SolidBrush brCy = new SolidBrush(colCyan))
                g.DrawString(title, fTitle, brCy, r.X + 18, r.Y + 14);

            SizeF sz = g.MeasureString(rightTag, fTag);
            using (SolidBrush brMut = new SolidBrush(colMuted))
                g.DrawString(rightTag, fTag, brMut, r.Right - sz.Width - 18, r.Y + 15);
        }

        private void DrawButton(Graphics g, Rectangle r, string text, bool active, Color accent, Font font)
        {
            using (SolidBrush br = new SolidBrush(active ? Color.FromArgb(45, accent) : Color.FromArgb(24, 34, 54)))
            using (Pen pen = new Pen(active ? accent : colBorder, active ? 1.5f : 1f))
            {
                g.FillRectangle(br, r);
                g.DrawRectangle(pen, r);
            }
            SizeF sz = g.MeasureString(text, font);
            g.DrawString(text, font, Brushes.White, r.X + (r.Width - sz.Width) / 2f, r.Y + (r.Height - sz.Height) / 2f);
        }

        private void DrawHorizontalSlider(Graphics g, Rectangle r, string label, string valText, float norm, Font fLabel, Font fVal)
        {
            norm = Math.Max(0f, Math.Min(1f, norm));
            g.DrawString(label, fLabel, Brushes.White, r.X, r.Y + 2);
            SizeF szV = g.MeasureString(valText, fVal);
            using (SolidBrush brCy = new SolidBrush(colCyan))
                g.DrawString(valText, fVal, brCy, r.Right - szV.Width, r.Y + 2);

            int trackY = r.Y + 32;
            int trackH = 6;
            Rectangle rectTrack = new Rectangle(r.X, trackY, r.Width, trackH);
            using (SolidBrush brTr = new SolidBrush(Color.FromArgb(32, 44, 68)))
                g.FillRectangle(brTr, rectTrack);

            int fillW = (int)(r.Width * norm);
            if (fillW > 0)
            {
                using (SolidBrush brFill = new SolidBrush(colCyan))
                    g.FillRectangle(brFill, r.X, trackY, fillW, trackH);
            }

            int knobX = r.X + fillW - 7;
            using (SolidBrush brKnob = new SolidBrush(Color.White))
            using (Pen penKnob = new Pen(colCyan, 2f))
            {
                g.FillEllipse(brKnob, knobX, trackY - 4, 14, 14);
                g.DrawEllipse(penKnob, knobX, trackY - 4, 14, 14);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            if (rectCloseBtn.Contains(e.Location))
            {
                engine.Shutdown();
                Application.Exit();
                return;
            }
            if (rectMinBtn.Contains(e.Location))
            {
                this.WindowState = FormWindowState.Minimized;
                return;
            }
            if (rectProfileDropdown.Contains(e.Location))
            {
                CycleHeadphoneProfile();
                return;
            }
            if (rectHeader.Contains(e.Location))
            {
                isDraggingWindow = true;
                dragWindowStart = e.Location;
                return;
            }

            if (rectRadar.Contains(e.Location))
            {
                isDraggingRadar = true;
                autoOrbit = false;
                beaconPixelX = e.X;
                beaconPixelY = e.Y;
                UpdateEngineRadarFromPixels();
                return;
            }

            if (rectHeadSlider.Contains(e.Location))
            {
                isDraggingHeadSlider = true;
                UpdateHeadSliderFromMouse(e.X);
                return;
            }

            if (rectBtnOrbit.Contains(e.Location))
            {
                autoOrbit = !autoOrbit;
                return;
            }
            if (rectBtn71.Contains(e.Location))
            {
                Start71SurroundSequence();
                return;
            }
            if (rectBtnCenter.Contains(e.Location))
            {
                autoOrbit = false;
                beaconPixelX = radarCenterX;
                beaconPixelY = radarCenterY - radarMaxRadius * 0.65f;
                UpdateEngineRadarFromPixels();
                return;
            }
            if (rectBtnActivate.Contains(e.Location))
            {
                engine.SetSystemAudioActive(!engine.IsSystemAudioActive);
                return;
            }
            if (rectBtnFootstepTest.Contains(e.Location))
            {
                engine.IsSyntheticFootstepActive = !engine.IsSyntheticFootstepActive;
                return;
            }

            for (int i = 0; i < 4; i++)
            {
                if (rectModeBtns[i].Contains(e.Location))
                {
                    ApplyModePreset(i);
                    return;
                }
            }

            if (rectMasterVolumeSlider.Contains(e.Location))
            {
                isDraggingMasterVolume = true;
                UpdateMasterVolumeFromMouse(e.X);
                return;
            }

            for (int i = 0; i < 4; i++)
            {
                if (rectSliders[i].Contains(e.Location))
                {
                    activeSliderIdx = i;
                    UpdateSliderFromMouse(i, e.X);
                    return;
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (isDraggingWindow)
            {
                Point p = PointToScreen(e.Location);
                this.Location = new Point(p.X - dragWindowStart.X, p.Y - dragWindowStart.Y);
                return;
            }

            if (isDraggingRadar)
            {
                beaconPixelX = e.X;
                beaconPixelY = e.Y;
                UpdateEngineRadarFromPixels();
                return;
            }

            if (isDraggingHeadSlider)
            {
                UpdateHeadSliderFromMouse(e.X);
                return;
            }

            if (isDraggingMasterVolume)
            {
                UpdateMasterVolumeFromMouse(e.X);
                return;
            }

            if (activeSliderIdx >= 0)
            {
                UpdateSliderFromMouse(activeSliderIdx, e.X);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            isDraggingWindow = false;
            isDraggingRadar = false;
            isDraggingHeadSlider = false;
            isDraggingMasterVolume = false;
            activeSliderIdx = -1;
        }

        private void UpdateMasterVolumeFromMouse(int mouseX)
        {
            float norm = (float)(mouseX - rectMasterVolumeSlider.X) / rectMasterVolumeSlider.Width;
            norm = Math.Max(0f, Math.Min(1f, norm));
            engine.GainMasterBoostDb = (float)Math.Round((norm * 18.0f) * 2.0f) / 2.0f;
            engine.UpdateFilters(48000.0);
        }

        private void UpdateHeadSliderFromMouse(int mouseX)
        {
            float norm = (float)(mouseX - rectHeadSlider.X) / rectHeadSlider.Width;
            norm = Math.Max(0f, Math.Min(1f, norm));
            engine.HeadSize = (float)Math.Round((0.75f + norm * 0.60f) * 20f) / 20f;
            engine.UpdateFilters(48000.0);
        }

        private void UpdateSliderFromMouse(int idx, int mouseX)
        {
            Rectangle r = rectSliders[idx];
            float norm = (float)(mouseX - r.X) / r.Width;
            norm = Math.Max(0f, Math.Min(1f, norm));

            if (idx == 0) engine.GainFootsteps = (float)Math.Round((-3f + norm * 13f) * 2f) / 2f;
            else if (idx == 1) engine.GainSubBass = (float)Math.Round((-3f + norm * 13f) * 2f) / 2f;
            else if (idx == 2) engine.GainMudCut = (float)Math.Round((-8f + norm * 10f) * 2f) / 2f;
            else if (idx == 3) engine.GainTrebleAir = (float)Math.Round((-3f + norm * 11f) * 2f) / 2f;

            engine.UpdateFilters(48000.0);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            engine.Shutdown();
            base.OnFormClosing(e);
        }

        [STAThread]
        public static void Main()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => {
                System.IO.File.WriteAllText(@"C:\Users\Asus\.gemini\antigravity\scratch\AeroSound-Studio\error.log", e.Exception.ToString());
            };
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new StudioForm());
            }
            catch (Exception ex)
            {
                System.IO.File.WriteAllText(@"C:\Users\Asus\.gemini\antigravity\scratch\AeroSound-Studio\error.log", ex.ToString());
            }
        }
    }

    #endregion
}
