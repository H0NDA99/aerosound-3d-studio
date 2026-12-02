using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Globalization;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace AeroSound
{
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

    [StructLayout(LayoutKind.Sequential)]
    public struct PROPERTYKEY
    {
        public Guid fmtid;
        public uint pid;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct PROPVARIANT
    {
        [FieldOffset(0)] public ushort vt;
        [FieldOffset(8)] public IntPtr pwszVal;
    }

    [Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        int GetCount(out uint cProps);
        int GetAt(uint iProp, out PROPERTYKEY pkey);
        int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
        int SetValue(ref PROPERTYKEY key, ref PROPVARIANT propvar);
        int Commit();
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
        int OpenPropertyStore(int stgmAccess, out IPropertyStore ppProperties);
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
            if (Math.Abs(gainDb) < 0.05 || freq >= fs * 0.48)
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
            if (Math.Abs(gainDb) < 0.05 || freq >= fs * 0.48)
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

    public class Program
    {
        [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint uPeriod);
        [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint uPeriod);
        [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PROPVARIANT pvar);
        [DllImport("avrt.dll", CharSet = CharSet.Unicode)] private static extern IntPtr AvSetMmThreadCharacteristicsW(string taskName, out uint taskIndex);
        [DllImport("avrt.dll")] private static extern bool AvRevertMmThreadCharacteristics(IntPtr avrtHandle);

        private static string VirtualCaptureId = "{0.0.0.00000000}.{b6ee47a7-9107-4fde-ac9e-3e84ef6881be}";
        private static string OutputDeviceId = "{0.0.0.00000000}.{f17570b9-cf47-4071-8b51-8fc08916df2d}";

        private static volatile bool isRunning = true;
        private static volatile bool isProcessingActive = false;
        private static volatile float measuredLatencyMs = 0.0f;

        // Studio-Tuned DSP Parameters (in dB)
        private static volatile float gainFootsteps = 5.5f;
        private static volatile float gainSubBass = 1.5f;
        private static volatile float gainMudCut = -2.5f;
        private static volatile float gainTrebleAir = 3.0f;
        private static volatile float gainHarmanTame = -1.5f;
        private static volatile float freqHarmanTame = 6500.0f;
        private static volatile float qHarmanTame = 2.0f;
        private static volatile float autoPreampLinear = 0.72f;

        private static volatile float posX = 0.0f;
        private static volatile float posY = 0.0f;
        private static volatile float posZ = -1.5f;
        private static volatile float headSize = 1.0f;
        private static volatile string currentMode = "tactical_fps";
        private static volatile string currentProfile = "universal_balanced";

        // Filters
        private static BiquadFilter fltDcBlocker = new BiquadFilter();
        private static BiquadFilter fltSubBass = new BiquadFilter();
        private static BiquadFilter fltMudCut = new BiquadFilter();
        private static BiquadFilter fltHarmanTame = new BiquadFilter();
        private static BiquadFilter fltFootsteps = new BiquadFilter();
        private static BiquadFilter fltTrebleAir = new BiquadFilter();
        private static BiquadFilter fltPinna = new BiquadFilter();

        private static int[] spectrumBands = new int[32];
        private static object filterLock = new object();

        private static string GetDeviceFriendlyName(IMMDevice dev)
        {
            try
            {
                IPropertyStore store;
                if (dev.OpenPropertyStore(0, out store) == 0 && store != null)
                {
                    PROPERTYKEY key = new PROPERTYKEY();
                    key.fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0");
                    key.pid = 14;
                    PROPVARIANT pv;
                    if (store.GetValue(ref key, out pv) == 0)
                    {
                        string name = (pv.vt == 31 && pv.pwszVal != IntPtr.Zero) ? Marshal.PtrToStringUni(pv.pwszVal) : "";
                        PropVariantClear(ref pv);
                        return name;
                    }
                }
            }
            catch { }
            return "";
        }

        private static void DiscoverEndpoints()
        {
            try
            {
                Type t = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"));
                IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(t);

                string defId = null;
                try
                {
                    IMMDevice defDev;
                    if (enumerator.GetDefaultAudioEndpoint(0, 0, out defDev) == 0 && defDev != null)
                        defDev.GetId(out defId);
                }
                catch { }

                IMMDeviceCollection col;
                if (enumerator.EnumAudioEndpoints(0, 1, out col) == 0 && col != null)
                {
                    uint count;
                    col.GetCount(out count);
                    string firstPhysical = null;
                    string defaultPhysical = null;
                    for (uint i = 0; i < count; i++)
                    {
                        IMMDevice dev;
                        if (col.Item(i, out dev) == 0 && dev != null)
                        {
                            string id;
                            dev.GetId(out id);
                            string name = GetDeviceFriendlyName(dev).ToLowerInvariant();
                            bool isVirt = name.Contains("fxsound") || name.Contains("vb-audio") || name.Contains("voicemeeter");
                            if (isVirt)
                            {
                                VirtualCaptureId = id;
                            }
                            else
                            {
                                if (firstPhysical == null) firstPhysical = id;
                                if (id == defId) defaultPhysical = id;
                            }
                        }
                    }
                    if (!string.IsNullOrEmpty(defaultPhysical)) OutputDeviceId = defaultPhysical;
                    else if (!string.IsNullOrEmpty(firstPhysical)) OutputDeviceId = firstPhysical;
                }
            }
            catch { }
        }

        public static void UpdateFilters(double sampleRate)
        {
            if (sampleRate < 8000.0) sampleRate = 48000.0;
            lock (filterLock)
            {
                fltDcBlocker.SetHighPass(sampleRate, 22.0, 0.707);
                fltSubBass.SetLowShelf(sampleRate, 65.0, gainSubBass);
                fltMudCut.SetPeaking(sampleRate, 280.0, 1.3, gainMudCut);
                fltHarmanTame.SetPeaking(sampleRate, freqHarmanTame, qHarmanTame, gainHarmanTame);
                fltFootsteps.SetPeaking(sampleRate, 2400.0, 1.3, gainFootsteps);
                fltTrebleAir.SetHighShelf(sampleRate, 11000.0, gainTrebleAir);

                if (posZ > 0.1f)
                {
                    float rearFactor = Math.Min(1.0f, posZ / 1.5f);
                    fltPinna.SetPeaking(sampleRate, 6500.0, 2.0, -4.0f * rearFactor);
                }
                else
                {
                    fltPinna.SetPeaking(sampleRate, 3800.0, 1.5, 0.0);
                }

                float maxBoost = Math.Max(0.0f, Math.Max(gainFootsteps, Math.Max(gainSubBass, gainTrebleAir)));
                float preampDb = -(maxBoost * 0.75f + 1.5f);
                autoPreampLinear = (float)Math.Pow(10.0, preampDb / 20.0);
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

        private static void AudioEngineLoop()
        {
            timeBeginPeriod(1);
            uint mmIdx;
            IntPtr mmHandle = AvSetMmThreadCharacteristicsW("Pro Audio", out mmIdx);
            UpdateFilters(48000.0);
            float[] delayBufL = new float[256];
            float[] delayBufR = new float[256];
            int delayWriteIdx = 0;

            while (isRunning)
            {
                if (!isProcessingActive)
                {
                    Thread.Sleep(20);
                    continue;
                }

                IAudioClient captureClientAudio = null;
                IAudioClient renderClientAudio = null;

                try
                {
                    Type t = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"));
                    IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(t);

                    IMMDevice fxDev, hpDev;
                    enumerator.GetDevice(VirtualCaptureId, out fxDev);
                    enumerator.GetDevice(OutputDeviceId, out hpDev);

                    Guid iidAudioClient = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
                    Guid iidCaptureClient = new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");
                    Guid iidRenderClient = new Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2");

                    // 1. Low-Latency Loopback Capture (20ms buffer)
                    object objCap;
                    fxDev.Activate(ref iidAudioClient, 23, IntPtr.Zero, out objCap);
                    captureClientAudio = (IAudioClient)objCap;
                    IntPtr pFmtCap;
                    captureClientAudio.GetMixFormat(out pFmtCap);
                    WAVEFORMATEX fmt = (WAVEFORMATEX)Marshal.PtrToStructure(pFmtCap, typeof(WAVEFORMATEX));
                    int sampleRate = (int)fmt.nSamplesPerSec;
                    UpdateFilters(sampleRate);

                    captureClientAudio.Initialize(0, 0x00020000, 400000, 0, pFmtCap, IntPtr.Zero);
                    object objCapService;
                    captureClientAudio.GetService(ref iidCaptureClient, out objCapService);
                    IAudioCaptureClient capService = (IAudioCaptureClient)objCapService;

                    // 2. Low-Latency Render Output (30ms safety buffer, 12ms cushion -> ~12-16ms total, zero underruns)
                    object objRen;
                    hpDev.Activate(ref iidAudioClient, 23, IntPtr.Zero, out objRen);
                    renderClientAudio = (IAudioClient)objRen;
                    IntPtr pFmtRen;
                    renderClientAudio.GetMixFormat(out pFmtRen);
                    renderClientAudio.Initialize(0, 0, 300000, 0, pFmtRen, IntPtr.Zero);
                    uint renderBufferFrames;
                    renderClientAudio.GetBufferSize(out renderBufferFrames);
                    object objRenService;
                    renderClientAudio.GetService(ref iidRenderClient, out objRenService);
                    IAudioRenderClient renService = (IAudioRenderClient)objRenService;

                    // Pre-fill 12ms (576 frames at 48kHz) to absorb 10ms loopback bursts cleanly
                    uint preFrames = Math.Min((uint)(sampleRate * 0.012), renderBufferFrames / 2);
                    IntPtr pPreBuf;
                    renService.GetBuffer(preFrames, out pPreBuf);
                    renService.ReleaseBuffer(preFrames, 2);

                    lock (filterLock)
                    {
                        fltDcBlocker.ResetState();
                        fltSubBass.ResetState();
                        fltMudCut.ResetState();
                        fltHarmanTame.ResetState();
                        fltFootsteps.ResetState();
                        fltTrebleAir.ResetState();
                        fltPinna.ResetState();
                    }

                    captureClientAudio.Start();
                    renderClientAudio.Start();

                    float[] tempBuf = new float[16384];
                    float limiterEnv = 1.0f;
                    uint minPad = (uint)(sampleRate * 0.005); // 5ms floor

                    while (isRunning && isProcessingActive)
                    {
                        uint packetSize;
                        capService.GetNextPacketSize(out packetSize);

                        if (packetSize == 0)
                        {
                            Thread.Sleep(1);
                            continue;
                        }

                        while (packetSize > 0 && isProcessingActive)
                        {
                            IntPtr pData;
                            uint numFrames, flags;
                            ulong devPos, qpcPos;
                            capService.GetBuffer(out pData, out numFrames, out flags, out devPos, out qpcPos);

                            int totalSamples = (int)(numFrames * 2);
                            if (totalSamples > tempBuf.Length) tempBuf = new float[totalSamples];

                            if ((flags & 2) != 0 || pData == IntPtr.Zero)
                                Array.Clear(tempBuf, 0, totalSamples);
                            else
                                Marshal.Copy(pData, tempBuf, 0, totalSamples);

                            capService.ReleaseBuffer(numFrames);

                            float x = posX * headSize;
                            float isOffCenter = Math.Abs(x) > 0.08f ? 1.0f : 0.0f;
                            float pan = Math.Max(-1.0f, Math.Min(1.0f, x / 2.2f));
                            float gainL = pan > 0 ? (1.0f - pan * 0.45f) : 1.0f;
                            float gainR = pan < 0 ? (1.0f + pan * 0.45f) : 1.0f;
                            int delayL = (isOffCenter > 0 && pan > 0) ? (int)(pan * 22.0f * headSize) : 0;
                            int delayR = (isOffCenter > 0 && pan < 0) ? (int)(-pan * 22.0f * headSize) : 0;
                            bool widenStage = (currentMode == "cinematic_immersion");
                            float preamp = autoPreampLinear;

                            lock (filterLock)
                            {
                                for (int i = 0; i < totalSamples; i += 2)
                                {
                                    float L = tempBuf[i] * preamp;
                                    float R = tempBuf[i + 1] * preamp;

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
                                    if (isOffCenter > 0)
                                    {
                                        delayBufL[delayWriteIdx] = L;
                                        delayBufR[delayWriteIdx] = R;
                                        int readL = (delayWriteIdx - delayL + 256) & 255;
                                        int readR = (delayWriteIdx - delayR + 256) & 255;
                                        delayWriteIdx = (delayWriteIdx + 1) & 255;

                                        outL = delayBufL[readL] * gainL;
                                        outR = delayBufR[readR] * gainR;
                                    }
                                    else
                                    {
                                        outL = L;
                                        outR = R;
                                    }

                                    float peak = Math.Max(Math.Abs(outL), Math.Abs(outR));
                                    float targetGain = peak > 0.96f ? (0.96f / peak) : 1.0f;
                                    if (targetGain < limiterEnv)
                                        limiterEnv = targetGain;
                                    else
                                        limiterEnv = limiterEnv * 0.9995f + targetGain * 0.0005f;

                                    tempBuf[i] = outL * limiterEnv;
                                    tempBuf[i + 1] = outR * limiterEnv;
                                }
                            }

                            UpdateSpectrum(tempBuf, totalSamples);

                            uint padding;
                            renderClientAudio.GetCurrentPadding(out padding);
                            measuredLatencyMs = (padding * 1000.0f) / (float)sampleRate;

                            uint available = renderBufferFrames - padding;
                            uint framesToWrite = Math.Min(numFrames, available);

                            if (framesToWrite > 0)
                            {
                                IntPtr pRenderBuf;
                                renService.GetBuffer(framesToWrite, out pRenderBuf);
                                Marshal.Copy(tempBuf, 0, pRenderBuf, (int)(framesToWrite * 2));
                                renService.ReleaseBuffer(framesToWrite, 0);
                            }

                            capService.GetNextPacketSize(out packetSize);
                        }
                    }
                }
                catch
                {
                    Thread.Sleep(50);
                }
                finally
                {
                    try { if (captureClientAudio != null) captureClientAudio.Stop(); } catch { }
                    try { if (renderClientAudio != null) renderClientAudio.Stop(); } catch { }
                }
            }

            if (mmHandle != IntPtr.Zero) AvRevertMmThreadCharacteristics(mmHandle);
            timeEndPeriod(1);
        }

        private static void UpdateSpectrum(float[] buf, int length)
        {
            if (length < 64) return;
            int step = Math.Max(2, (length / 2) / 32);
            for (int b = 0; b < 32; b++)
            {
                float sum = 0f;
                int start = (b * step) * 2;
                int count = 0;
                for (int i = start; i < length - 1 && count < 8; i += 2, count++)
                {
                    sum += Math.Abs(buf[i]) + Math.Abs(buf[i + 1]);
                }
                float avg = count > 0 ? (sum / count) : 0f;
                int val = (int)Math.Min(255, avg * 340.0f);
                spectrumBands[b] = (spectrumBands[b] * 2 + val * 3) / 5;
            }
        }

        private static Dictionary<string, string> ParseQueryString(string query)
        {
            Dictionary<string, string> dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(query)) return dict;
            if (query.StartsWith("?")) query = query.Substring(1);
            string[] parts = query.Split('&');
            foreach (string part in parts)
            {
                int idx = part.IndexOf('=');
                if (idx > 0)
                {
                    string k = Uri.UnescapeDataString(part.Substring(0, idx));
                    string v = Uri.UnescapeDataString(part.Substring(idx + 1));
                    dict[k] = v;
                }
            }
            return dict;
        }

        private static void ApplyProfileParams(string qProfile)
        {
            currentProfile = qProfile;
            qHarmanTame = 2.2f;
            if (qProfile == "universal_balanced") { gainHarmanTame = -1.5f; freqHarmanTame = 6500f; qHarmanTame = 2.0f; }
            else if (qProfile == "universal_closed") { gainHarmanTame = -2.5f; freqHarmanTame = 6200f; }
            else if (qProfile == "universal_open") { gainHarmanTame = -1.0f; freqHarmanTame = 7000f; qHarmanTame = 2.0f; }
            else if (qProfile == "universal_iem") { gainHarmanTame = -2.5f; freqHarmanTame = 4800f; qHarmanTame = 2.4f; }
            else if (qProfile == "universal_bt") { gainHarmanTame = -1.5f; freqHarmanTame = 6000f; qHarmanTame = 2.0f; }
            else if (qProfile == "hyperx_stinger") { gainHarmanTame = -4.5f; freqHarmanTame = 6000f; qHarmanTame = 2.5f; }
            else if (qProfile == "hyperx_cloud2") { gainHarmanTame = -3.0f; freqHarmanTame = 7500f; qHarmanTame = 2.5f; }
            else if (qProfile == "logitech_gpro") { gainHarmanTame = -2.5f; freqHarmanTame = 4500f; }
            else if (qProfile == "razer_blackshark") { gainHarmanTame = -3.5f; freqHarmanTame = 5800f; }
            else if (qProfile == "steelseries_arctis") { gainHarmanTame = -2.0f; freqHarmanTame = 7000f; }
            else if (qProfile == "dt_770") { gainHarmanTame = -6.0f; freqHarmanTame = 8500f; qHarmanTame = 2.8f; }
            else if (qProfile == "sennheiser_hd") { gainHarmanTame = -1.5f; freqHarmanTame = 4800f; }
            else if (qProfile == "ath_m50x") { gainHarmanTame = -3.5f; freqHarmanTame = 9000f; qHarmanTame = 2.4f; }
            else { gainHarmanTame = 0.0f; }
        }

        public static void Main(string[] args)
        {
            DiscoverEndpoints();

            AppDomain.CurrentDomain.ProcessExit += (s, e) =>
            {
                isProcessingActive = false;
                isRunning = false;
                SetDefaultEndpoint(OutputDeviceId);
            };

            Thread audioThread = new Thread(AudioEngineLoop);
            audioThread.IsBackground = true;
            audioThread.Priority = ThreadPriority.Highest;
            audioThread.Start();

            TcpListener server = null;
            try
            {
                server = new TcpListener(IPAddress.Loopback, 19520);
                server.Start();
            }
            catch
            {
                return;
            }

            while (isRunning)
            {
                try
                {
                    using (TcpClient client = server.AcceptTcpClient())
                    using (NetworkStream stream = client.GetStream())
                    using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        string requestLine = reader.ReadLine();
                        if (string.IsNullOrEmpty(requestLine)) continue;

                        string[] tokens = requestLine.Split(' ');
                        if (tokens.Length < 2) continue;

                        string method = tokens[0];
                        string rawUrl = tokens[1];
                        string path = rawUrl;
                        string query = "";
                        int qIdx = rawUrl.IndexOf('?');
                        if (qIdx >= 0)
                        {
                            path = rawUrl.Substring(0, qIdx);
                            query = rawUrl.Substring(qIdx + 1);
                        }

                        string responseJson = "{\"ok\":true}";

                        if (method == "OPTIONS")
                        {
                            responseJson = "";
                        }
                        else if (path == "/activate")
                        {
                            DiscoverEndpoints();
                            SetDefaultEndpoint(VirtualCaptureId);
                            isProcessingActive = true;
                            responseJson = "{\"ok\":true,\"active\":true}";
                        }
                        else if (path == "/deactivate")
                        {
                            isProcessingActive = false;
                            SetDefaultEndpoint(OutputDeviceId);
                            Array.Clear(spectrumBands, 0, spectrumBands.Length);
                            responseJson = "{\"ok\":true,\"active\":false}";
                        }
                        else if (path == "/update")
                        {
                            Dictionary<string, string> qs = ParseQueryString(query);
                            string qMode;
                            if (qs.TryGetValue("mode", out qMode) && !string.IsNullOrEmpty(qMode)) currentMode = qMode;

                            string qProfile;
                            if (qs.TryGetValue("profile", out qProfile) && !string.IsNullOrEmpty(qProfile))
                            {
                                ApplyProfileParams(qProfile);
                            }

                            string valStr;
                            float v;
                            if (qs.TryGetValue("footsteps", out valStr) && float.TryParse(valStr, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) gainFootsteps = v;
                            if (qs.TryGetValue("subbass", out valStr) && float.TryParse(valStr, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) gainSubBass = v;
                            if (qs.TryGetValue("mudcut", out valStr) && float.TryParse(valStr, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) gainMudCut = v;
                            if (qs.TryGetValue("trebleair", out valStr) && float.TryParse(valStr, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) gainTrebleAir = v;
                            if (qs.TryGetValue("x", out valStr) && float.TryParse(valStr, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) posX = v;
                            if (qs.TryGetValue("y", out valStr) && float.TryParse(valStr, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) posY = v;
                            if (qs.TryGetValue("z", out valStr) && float.TryParse(valStr, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) posZ = v;
                            if (qs.TryGetValue("headsize", out valStr) && float.TryParse(valStr, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) headSize = v;

                            UpdateFilters(48000.0);
                        }
                        else if (path == "/status")
                        {
                            StringBuilder sb = new StringBuilder();
                            sb.Append("{\"active\":");
                            sb.Append(isProcessingActive ? "true" : "false");
                            sb.Append(",\"mode\":\"");
                            sb.Append(currentMode);
                            sb.Append("\",\"latencyMs\":");
                            sb.Append(measuredLatencyMs.ToString("0.0", CultureInfo.InvariantCulture));
                            sb.Append(",\"spectrum\":[");
                            for (int i = 0; i < 32; i++)
                            {
                                if (i > 0) sb.Append(",");
                                sb.Append(spectrumBands[i]);
                            }
                            sb.Append("]}");
                            responseJson = sb.ToString();
                        }

                        byte[] bodyBytes = Encoding.UTF8.GetBytes(responseJson);
                        string header = "HTTP/1.1 200 OK\r\n" +
                                        "Content-Type: application/json\r\n" +
                                        "Access-Control-Allow-Origin: *\r\n" +
                                        "Access-Control-Allow-Methods: GET, POST, OPTIONS\r\n" +
                                        "Content-Length: " + bodyBytes.Length + "\r\n" +
                                        "Connection: close\r\n\r\n";
                        byte[] headerBytes = Encoding.ASCII.GetBytes(header);
                        stream.Write(headerBytes, 0, headerBytes.Length);
                        if (bodyBytes.Length > 0)
                        {
                            stream.Write(bodyBytes, 0, bodyBytes.Length);
                        }
                        stream.Flush();
                    }
                }
                catch { }
            }
        }
    }
}
