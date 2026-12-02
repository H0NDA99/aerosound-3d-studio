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
    #region Native WASAPI, IAudioClient3, IPropertyStore & PolicyConfig COM Definitions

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

    [Guid("7ED4EE07-8E67-4CD4-8C1A-2B7A5987AD42"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient3
    {
        // IAudioClient methods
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

        // IAudioClient2 methods
        int IsOffloadCapable(int category, out bool pbOffloadCapable);
        int SetClientProperties(IntPtr pProperties);
        int GetBufferSizeLimits(IntPtr pFormat, bool bEventDriven, out long phnsMinBufferDuration, out long phnsMaxBufferDuration);

        // IAudioClient3 methods
        int GetSharedModeEnginePeriod(IntPtr pFormat, out uint pDefaultPeriodInFrames, out uint pFundamentalPeriodInFrames, out uint pMinPeriodInFrames, out uint pMaxPeriodInFrames);
        int GetCurrentSharedModeEnginePeriod(out IntPtr ppFormat, out uint pCurrentPeriodInFrames);
        int InitializeSharedAudioStream(int StreamFlags, uint PeriodInFrames, IntPtr pFormat, IntPtr AudioSessionGuid);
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

    public class AudioDeviceInfo
    {
        public string Id;
        public string Name;
        public bool IsVirtualLoopback;
    }

    public class HeadphoneProfile
    {
        public string Key;
        public string DisplayName;
        public float TameFreq;
        public float TameGain;
        public float TameQ;
        public float DefaultMudCut;
        public float SubBassOffset;
        public string Description;

        public HeadphoneProfile(string key, string displayName, float tameFreq, float tameGain, float tameQ, float defaultMudCut, float subBassOffset, string desc)
        {
            Key = key;
            DisplayName = displayName;
            TameFreq = tameFreq;
            TameGain = tameGain;
            TameQ = tameQ;
            DefaultMudCut = defaultMudCut;
            SubBassOffset = subBassOffset;
            Description = desc;
        }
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

    #endregion

    #region Ultra-Low-Latency (<20ms) Universal Lock-Free DSP Audio Engine

    public class NativeAudioEngine
    {
        [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint uPeriod);
        [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint uPeriod);
        [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PROPVARIANT pvar);
        [DllImport("avrt.dll", CharSet = CharSet.Unicode)] private static extern IntPtr AvSetMmThreadCharacteristicsW(string taskName, out uint taskIndex);
        [DllImport("avrt.dll")] private static extern bool AvRevertMmThreadCharacteristics(IntPtr avrtHandle);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr CreateEvent(IntPtr lpEventAttributes, bool bManualReset, bool bInitialState, string lpName);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr hObject);

        private const int AUDCLNT_STREAMFLAGS_LOOPBACK = 0x00020000;
        private const int AUDCLNT_STREAMFLAGS_EVENTCALLBACK = 0x00040000;

        // Dynamically discovered endpoints (with fallback IDs)
        public string VirtualCaptureId = "{0.0.0.00000000}.{b6ee47a7-9107-4fde-ac9e-3e84ef6881be}";
        public string VirtualCaptureName = "FxSound Audio Enhancer";
        public string OutputDeviceId = "{0.0.0.00000000}.{f17570b9-cf47-4071-8b51-8fc08916df2d}";
        public string OutputDeviceName = "Default Headphones";
        public List<AudioDeviceInfo> OutputDevices = new List<AudioDeviceInfo>();

        private volatile bool renderDeviceDirty = false;
        public volatile bool IsRunning = true;
        public volatile bool IsSystemAudioActive = false;
        public volatile bool IsSyntheticFootstepActive = false;

        // Live Telemetry
        public volatile float MeasuredLatencyMs = 0.0f;
        public volatile int ActiveSampleRate = 48000;
        public volatile int CaptureSampleRate = 48000;
        public volatile bool IsUltraLowLatencyMode = false;

        // DSP Parameters (Unity 0 dB master by default for 100% pure, undistorted studio quality)
        public volatile float GainMasterBoostDb = 0.0f;
        public volatile float GainFootsteps = 4.5f;
        public volatile float GainSubBass = 1.5f;
        public volatile float GainMudCut = -2.5f;
        public volatile float GainTrebleAir = 2.5f;
        public volatile float GainHarmanTame = -1.5f;
        public volatile float FreqHarmanTame = 6500.0f;
        public volatile float QHarmanTame = 2.0f;
        public volatile float ProfileSubBassOffset = 0.0f;
        public volatile float TargetPreampLinear = 1.0f;

        public volatile float PosX = 0.0f;
        public volatile float PosY = 0.0f;
        public volatile float PosZ = -1.5f;
        public volatile float HeadSize = 1.0f;
        public volatile string CurrentMode = "tactical_fps";
        public volatile string CurrentProfile = "universal_balanced";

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

        // Single-buffer direct-write engine (no double-buffering latency!)
        // Spectrum Bars for 60 FPS Native UI
        public int[] SpectrumBands = new int[36];
        public float[] PeakBands = new float[36];

        public NativeAudioEngine()
        {
            RefreshAudioDevices(true);
            EnsureEndpointsFullVolume();
            UpdateFilters(48000.0);

            Thread engineThread = new Thread(DirectAudioEngineLoop);
            engineThread.IsBackground = true;
            engineThread.Priority = ThreadPriority.Highest;
            engineThread.Start();
        }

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
                        string name = (pv.vt == 31 && pv.pwszVal != IntPtr.Zero) ? Marshal.PtrToStringUni(pv.pwszVal) : "Audio Device";
                        PropVariantClear(ref pv);
                        return name;
                    }
                }
            }
            catch { }
            return "Audio Output Device";
        }

        private static bool IsVirtualDeviceName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string low = name.ToLowerInvariant();
            return low.Contains("fxsound") || low.Contains("vb-audio") || low.Contains("cable input") || low.Contains("voicemeeter");
        }

        public void RefreshAudioDevices(bool autoSelectDefault)
        {
            List<AudioDeviceInfo> foundPhysical = new List<AudioDeviceInfo>();
            string defaultId = null;

            try
            {
                Type t = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"));
                IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(t);

                // Get current Windows default playback device
                try
                {
                    IMMDevice defDev;
                    if (enumerator.GetDefaultAudioEndpoint(0, 0, out defDev) == 0 && defDev != null)
                    {
                        defDev.GetId(out defaultId);
                    }
                }
                catch { }

                IMMDeviceCollection col;
                if (enumerator.EnumAudioEndpoints(0, 1, out col) == 0 && col != null) // eRender=0, DEVICE_STATE_ACTIVE=1
                {
                    uint count;
                    col.GetCount(out count);
                    for (uint i = 0; i < count; i++)
                    {
                        IMMDevice dev;
                        if (col.Item(i, out dev) == 0 && dev != null)
                        {
                            string id;
                            dev.GetId(out id);
                            string name = GetDeviceFriendlyName(dev);
                            bool isVirt = IsVirtualDeviceName(name);

                            if (isVirt)
                            {
                                VirtualCaptureId = id;
                                VirtualCaptureName = name;
                            }
                            else
                            {
                                AudioDeviceInfo info = new AudioDeviceInfo();
                                info.Id = id;
                                info.Name = name;
                                info.IsVirtualLoopback = false;
                                foundPhysical.Add(info);
                            }
                        }
                    }
                }
            }
            catch { }

            OutputDevices = foundPhysical;

            if (foundPhysical.Count > 0)
            {
                bool currentStillExists = false;
                for (int i = 0; i < foundPhysical.Count; i++)
                {
                    if (foundPhysical[i].Id == OutputDeviceId)
                    {
                        OutputDeviceName = foundPhysical[i].Name;
                        currentStillExists = true;
                        break;
                    }
                }

                if (autoSelectDefault || !currentStillExists)
                {
                    // Prefer current Windows default if it's a physical device
                    AudioDeviceInfo chosen = null;
                    if (!string.IsNullOrEmpty(defaultId))
                    {
                        for (int i = 0; i < foundPhysical.Count; i++)
                        {
                            if (foundPhysical[i].Id == defaultId)
                            {
                                chosen = foundPhysical[i];
                                break;
                            }
                        }
                    }
                    // Otherwise prefer any device with "Headphone" or "Headset" in the name
                    if (chosen == null)
                    {
                        for (int i = 0; i < foundPhysical.Count; i++)
                        {
                            string low = foundPhysical[i].Name.ToLowerInvariant();
                            if (low.Contains("headphone") || low.Contains("headset") || low.Contains("earphone") || low.Contains("buds") || low.Contains("airpods") || low.Contains("usb"))
                            {
                                chosen = foundPhysical[i];
                                break;
                            }
                        }
                    }
                    if (chosen == null) chosen = foundPhysical[0];

                    OutputDeviceId = chosen.Id;
                    OutputDeviceName = chosen.Name;
                    renderDeviceDirty = true;
                }
            }
        }

        public void SelectOutputDevice(string deviceId, string deviceName)
        {
            if (string.IsNullOrEmpty(deviceId) || deviceId == OutputDeviceId) return;
            OutputDeviceId = deviceId;
            OutputDeviceName = deviceName;
            EnsureEndpointsFullVolume();
            renderDeviceDirty = true;
        }

        public void EnsureEndpointsFullVolume()
        {
            try
            {
                Type t = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"));
                IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(t);
                Guid iidVol = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
                Guid emptyGuid = Guid.Empty;

                // 1. Force virtual loopback source to 100% and unmuted for full-bit-depth SNR
                IMMDevice fxDev;
                if (!string.IsNullOrEmpty(VirtualCaptureId) && enumerator.GetDevice(VirtualCaptureId, out fxDev) == 0 && fxDev != null)
                {
                    object oVol;
                    if (fxDev.Activate(ref iidVol, 23, IntPtr.Zero, out oVol) == 0 && oVol != null)
                    {
                        IAudioEndpointVolume epVol = (IAudioEndpointVolume)oVol;
                        epVol.SetMute(false, ref emptyGuid);
                        epVol.SetMasterVolumeLevelScalar(1.0f, ref emptyGuid);
                    }
                }

                // 2. Ensure selected physical headphone/output is unmuted
                IMMDevice hpDev;
                if (!string.IsNullOrEmpty(OutputDeviceId) && enumerator.GetDevice(OutputDeviceId, out hpDev) == 0 && hpDev != null)
                {
                    object oVol2;
                    if (hpDev.Activate(ref iidVol, 23, IntPtr.Zero, out oVol2) == 0 && oVol2 != null)
                    {
                        IAudioEndpointVolume epVol2 = (IAudioEndpointVolume)oVol2;
                        epVol2.SetMute(false, ref emptyGuid);
                    }
                }
            }
            catch { }
        }

        public void TriggerSynthTone(float freqHz, int durationMs)
        {
            synthTriggerFreq = freqHz;
            synthTriggerDurationSamples = (ActiveSampleRate * durationMs) / 1000;
            synthTriggerElapsed = 0;
        }

        public void UpdateFilters(double sampleRate)
        {
            if (sampleRate < 8000.0) sampleRate = 48000.0;
            lock (filterLock)
            {
                fltDcBlocker.SetHighPass(sampleRate, 22.0, 0.707);
                fltSubBass.SetLowShelf(sampleRate, 65.0, GainSubBass + ProfileSubBassOffset);
                fltMudCut.SetPeaking(sampleRate, 280.0, 1.4, GainMudCut);
                fltHarmanTame.SetPeaking(sampleRate, FreqHarmanTame, QHarmanTame, GainHarmanTame);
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

                // Transparent studio gain staging: prevent EQ boosts from overdriving the limiter while honoring Master Boost
                float maxEqBoost = Math.Max(0.0f, Math.Max(GainFootsteps, Math.Max(GainSubBass + ProfileSubBassOffset, GainTrebleAir)));
                float autoHeadroomDb = -(maxEqBoost * 0.45f);
                float totalGainDb = GainMasterBoostDb + autoHeadroomDb;
                TargetPreampLinear = (float)Math.Pow(10.0, totalGainDb / 20.0);
            }
        }

        public static void SetDefaultEndpoint(string devId)
        {
            if (string.IsNullOrEmpty(devId)) return;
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
                RefreshAudioDevices(false);
                EnsureEndpointsFullVolume();
                SetDefaultEndpoint(VirtualCaptureId);
                IsSystemAudioActive = true;
                renderDeviceDirty = true;
            }
            else
            {
                IsSystemAudioActive = false;
                renderDeviceDirty = true;
                SetDefaultEndpoint(OutputDeviceId);
                EnsureEndpointsFullVolume();
                MeasuredLatencyMs = 0.0f;
            }
        }

        public void Shutdown()
        {
            IsSystemAudioActive = false;
            IsSyntheticFootstepActive = false;
            IsRunning = false;
            SetDefaultEndpoint(OutputDeviceId);
        }

        // Unified Single-Buffer Direct-Write WASAPI Engine (~10-15ms total latency, zero double-buffering, zero stutters!)
        private void DirectAudioEngineLoop()
        {
            timeBeginPeriod(1);
            uint mmTaskIdx;
            IntPtr mmHandle = AvSetMmThreadCharacteristicsW("Pro Audio", out mmTaskIdx);

            float[] delayBufL = new float[512];
            float[] delayBufR = new float[512];
            int delayWriteIdx = 0;
            float smoothPreamp = 1.0f;
            float limiterEnv = 1.0f;
            float[] capTemp = new float[16384];
            float[] inL = new float[8192];
            float[] inR = new float[8192];
            float[] outInterleaved = new float[16384];

            while (IsRunning)
            {
                renderDeviceDirty = false;
                bool liveMode = IsSystemAudioActive;

                IAudioClient renClient = null;
                IAudioClient capClient = null;
                IAudioClient silentKeepAliveClient = null;

                try
                {
                    Type t = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"));
                    IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(t);
                    IMMDevice hpDev;
                    if (enumerator.GetDevice(OutputDeviceId, out hpDev) != 0 || hpDev == null)
                    {
                        RefreshAudioDevices(true);
                        Thread.Sleep(100);
                        continue;
                    }

                    Guid iidAudioClient = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
                    Guid iidCaptureClient = new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");
                    Guid iidRenderClient = new Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2");

                    // 1. Open Physical Output (Headphones) with 40ms ceiling buffer (we control exact padding to 10-15ms!)
                    object oRen;
                    hpDev.Activate(ref iidAudioClient, 23, IntPtr.Zero, out oRen);
                    renClient = (IAudioClient)oRen;
                    IntPtr pFmtRen;
                    renClient.GetMixFormat(out pFmtRen);
                    WAVEFORMATEX renFmt = (WAVEFORMATEX)Marshal.PtrToStructure(pFmtRen, typeof(WAVEFORMATEX));
                    int renRate = Math.Max(8000, (int)renFmt.nSamplesPerSec);
                    int renChannels = Math.Max(1, (int)renFmt.nChannels);
                    ActiveSampleRate = renRate;
                    UpdateFilters(renRate);

                    renClient.Initialize(0, 0, 400000, 0, pFmtRen, IntPtr.Zero);
                    uint renBufFrames;
                    renClient.GetBufferSize(out renBufFrames);
                    object oRenSvc;
                    renClient.GetService(ref iidRenderClient, out oRenSvc);
                    IAudioRenderClient renSvc = (IAudioRenderClient)oRenSvc;

                    IAudioCaptureClient capSvc = null;
                    IAudioRenderClient keepRen = null;
                    uint keepBufSize = 0;
                    int capRate = renRate;
                    int capChannels = 2;

                    // 2. If System Audio is Active, open Loopback Capture + Silent Keep-Alive on Virtual Device
                    if (liveMode)
                    {
                        IMMDevice fxDev;
                        if (enumerator.GetDevice(VirtualCaptureId, out fxDev) == 0 && fxDev != null)
                        {
                            object oKeep;
                            fxDev.Activate(ref iidAudioClient, 23, IntPtr.Zero, out oKeep);
                            silentKeepAliveClient = (IAudioClient)oKeep;
                            IntPtr pFmtKeep;
                            silentKeepAliveClient.GetMixFormat(out pFmtKeep);
                            silentKeepAliveClient.Initialize(0, 0, 300000, 0, pFmtKeep, IntPtr.Zero);
                            silentKeepAliveClient.GetBufferSize(out keepBufSize);
                            object oKeepRen;
                            silentKeepAliveClient.GetService(ref iidRenderClient, out oKeepRen);
                            keepRen = (IAudioRenderClient)oKeepRen;
                            IntPtr pInitSil;
                            if (keepRen.GetBuffer(keepBufSize, out pInitSil) == 0)
                                keepRen.ReleaseBuffer(keepBufSize, 2);
                            silentKeepAliveClient.Start();

                            object oCap;
                            fxDev.Activate(ref iidAudioClient, 23, IntPtr.Zero, out oCap);
                            capClient = (IAudioClient)oCap;
                            IntPtr pFmtCap;
                            capClient.GetMixFormat(out pFmtCap);
                            WAVEFORMATEX capFmt = (WAVEFORMATEX)Marshal.PtrToStructure(pFmtCap, typeof(WAVEFORMATEX));
                            capRate = Math.Max(8000, (int)capFmt.nSamplesPerSec);
                            capChannels = Math.Max(1, (int)capFmt.nChannels);
                            CaptureSampleRate = capRate;

                            capClient.Initialize(0, AUDCLNT_STREAMFLAGS_LOOPBACK, 400000, 0, pFmtCap, IntPtr.Zero);
                            object oCapSvc;
                            capClient.GetService(ref iidCaptureClient, out oCapSvc);
                            capSvc = (IAudioCaptureClient)oCapSvc;
                        }
                    }

                    // Reset filter state cleanly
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

                    // Pre-fill 13ms (624 frames @ 48kHz) — absorbs the 10ms mixer pull with ~3ms safety margin and ZERO silence injection!
                    uint initPreFill = (uint)Math.Min(renBufFrames / 2, Math.Max(576, (int)(renRate * 0.013))); // 13ms initial cushion
                    uint driftHigh = (uint)Math.Min(renBufFrames - 128, Math.Max(864, (int)(renRate * 0.018))); // 18ms soft ceiling
                    uint driftHardCap = (uint)Math.Min(renBufFrames - 64, Math.Max(1200, (int)(renRate * 0.025))); // 25ms hard cap

                    IntPtr pPre;
                    if (renSvc.GetBuffer(initPreFill, out pPre) == 0)
                        renSvc.ReleaseBuffer(initPreFill, 2);

                    if (capClient != null) capClient.Start();
                    renClient.Start();
                    IsUltraLowLatencyMode = true;

                    double fracPhase = 0.0;
                    float prevL = 0.0f, prevR = 0.0f;
                    bool havePrev = false;
                    int idleMsCount = 0;

                    while (IsRunning && !renderDeviceDirty && IsSystemAudioActive == liveMode)
                    {
                        if (liveMode && capSvc != null)
                        {
                            // Keep virtual loopback clock alive
                            if (silentKeepAliveClient != null && keepRen != null)
                            {
                                uint keepPad;
                                silentKeepAliveClient.GetCurrentPadding(out keepPad);
                                if (keepPad < keepBufSize / 2)
                                {
                                    uint toFill = keepBufSize - keepPad;
                                    IntPtr pSil;
                                    if (keepRen.GetBuffer(toFill, out pSil) == 0)
                                        keepRen.ReleaseBuffer(toFill, 2);
                                }
                            }

                            uint pktFrames;
                            if (capSvc.GetNextPacketSize(out pktFrames) != 0) break;

                            if (pktFrames == 0)
                            {
                                idleMsCount++;
                                // NEVER inject silence between normal 10ms loopback packets!
                                // Only top up if loopback has genuinely stalled for >30ms AND DMA is completely empty.
                                if (idleMsCount > 30)
                                {
                                    uint idlePad;
                                    if (renClient.GetCurrentPadding(out idlePad) != 0) break;
                                    if (idlePad == 0)
                                    {
                                        IntPtr pSil;
                                        if (renSvc.GetBuffer(initPreFill, out pSil) == 0)
                                            renSvc.ReleaseBuffer(initPreFill, 2);
                                    }
                                    idleMsCount = 0;
                                }

                                Thread.Sleep(1);
                                continue;
                            }

                            idleMsCount = 0;

                            while (pktFrames > 0 && IsRunning && !renderDeviceDirty && IsSystemAudioActive)
                            {
                                IntPtr pData;
                                uint numFrames, flags;
                                ulong devPos, qpcPos;
                                if (capSvc.GetBuffer(out pData, out numFrames, out flags, out devPos, out qpcPos) != 0)
                                    break;

                                int capSamples = (int)(numFrames * (uint)capChannels);
                                if (capSamples > capTemp.Length) capTemp = new float[capSamples];

                                if ((flags & 2) != 0 || pData == IntPtr.Zero)
                                    Array.Clear(capTemp, 0, capSamples);
                                else
                                    Marshal.Copy(pData, capTemp, 0, capSamples);

                                capSvc.ReleaseBuffer(numFrames);

                                // De-interleave captured frames to stereo
                                int nIn = (int)numFrames;
                                if (nIn == 0)
                                {
                                    capSvc.GetNextPacketSize(out pktFrames);
                                    continue;
                                }
                                if (nIn > inL.Length) { inL = new float[nIn * 2]; inR = new float[nIn * 2]; }

                                if (capChannels == 2)
                                {
                                    for (int i = 0; i < nIn; i++) { inL[i] = capTemp[i * 2]; inR[i] = capTemp[i * 2 + 1]; }
                                }
                                else if (capChannels == 1)
                                {
                                    for (int i = 0; i < nIn; i++) { inL[i] = capTemp[i]; inR[i] = capTemp[i]; }
                                }
                                else
                                {
                                    for (int i = 0; i < nIn; i++)
                                    {
                                        int b = i * capChannels;
                                        float c = capChannels >= 3 ? capTemp[b + 2] * 0.707f : 0f;
                                        inL[i] = capTemp[b] + c;
                                        inR[i] = capTemp[b + 1] + c;
                                    }
                                }

                                uint padding;
                                if (renClient.GetCurrentPadding(out padding) != 0) break;

                                // Live measured latency (exact DMA padding in ms!)
                                float curMs = (padding * 1000.0f) / (float)renRate;
                                MeasuredLatencyMs = MeasuredLatencyMs * 0.85f + curMs * 0.15f;

                                // Bit-exact 1:1 pass-through whenever sample rates match and padding <= 18ms (ZERO resampling artifacts!)
                                double ratio = (double)capRate / (double)renRate;
                                if (padding > driftHigh) ratio *= 1.002; // gentle, inaudible catch-up only if >18ms

                                int outFrames;
                                float[] useL = inL;
                                float[] useR = inR;

                                if (Math.Abs(ratio - 1.0) < 1e-6 && Math.Abs(fracPhase) < 1e-6)
                                {
                                    outFrames = nIn;
                                    prevL = inL[nIn - 1];
                                    prevR = inR[nIn - 1];
                                    havePrev = true;
                                }
                                else
                                {
                                    // Glitch-free continuous linear resampling across packet boundaries (uses prev sample at index -1)
                                    if (!havePrev) { prevL = inL[0]; prevR = inR[0]; havePrev = true; }
                                    int estOut = (int)(nIn / ratio) + 4;
                                    float[] resL = new float[estOut];
                                    float[] resR = new float[estOut];
                                    int o = 0;
                                    double pos = fracPhase;
                                    while (pos < nIn - 1 && o < estOut)
                                    {
                                        int i0 = (int)Math.Floor(pos);
                                        float f = (float)(pos - i0);
                                        float s0L = (i0 < 0) ? prevL : inL[i0];
                                        float s0R = (i0 < 0) ? prevR : inR[i0];
                                        float s1L = (i0 + 1 < 0) ? prevL : inL[i0 + 1];
                                        float s1R = (i0 + 1 < 0) ? prevR : inR[i0 + 1];
                                        resL[o] = s0L + (s1L - s0L) * f;
                                        resR[o] = s0R + (s1R - s0R) * f;
                                        o++;
                                        pos += ratio;
                                    }
                                    fracPhase = pos - nIn; // negative in [-1, 0) so next packet smoothly interpolates from prevL to inL[0]
                                    prevL = inL[nIn - 1];
                                    prevR = inR[nIn - 1];
                                    outFrames = o;
                                    useL = resL;
                                    useR = resR;
                                }

                                // Hard cap protection only on extreme OS sleep spikes (>25ms)
                                if (padding > driftHardCap)
                                {
                                    capSvc.GetNextPacketSize(out pktFrames);
                                    continue;
                                }

                                uint availRen = renBufFrames - padding;
                                int toWrite = Math.Min(outFrames, (int)availRen);
                                if (toWrite > 0)
                                {
                                    ProcessAndWriteDirect(renSvc, useL, useR, toWrite, renRate, renChannels,
                                        ref delayBufL, ref delayBufR, ref delayWriteIdx, ref smoothPreamp, ref limiterEnv, ref outInterleaved);
                                }

                                capSvc.GetNextPacketSize(out pktFrames);
                            }
                        }
                        else
                        {
                            // Standby / Built-in Test Mode (Footstep Test & 7.1 Surround Test)
                            uint padding;
                            if (renClient.GetCurrentPadding(out padding) != 0) break;

                            int targetStandby = (int)(renRate * 0.012); // 12ms
                            int need = targetStandby - (int)padding;
                            if (need >= 120)
                            {
                                if (IsSyntheticFootstepActive || synthTriggerElapsed < synthTriggerDurationSamples)
                                {
                                    ProcessAndWriteDirect(renSvc, null, null, need, renRate, renChannels,
                                        ref delayBufL, ref delayBufR, ref delayWriteIdx, ref smoothPreamp, ref limiterEnv, ref outInterleaved);
                                    MeasuredLatencyMs = (padding * 1000.0f) / (float)renRate;
                                }
                                else
                                {
                                    IntPtr pSil;
                                    if (renSvc.GetBuffer((uint)need, out pSil) == 0)
                                        renSvc.ReleaseBuffer((uint)need, 2);
                                    MeasuredLatencyMs = 0.0f;
                                }
                            }
                            else
                            {
                                Thread.Sleep(4);
                            }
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
                    try { if (renClient != null) renClient.Stop(); } catch { }
                }
            }

            if (mmHandle != IntPtr.Zero) AvRevertMmThreadCharacteristics(mmHandle);
            timeEndPeriod(1);
        }

        private void ProcessAndWriteDirect(
            IAudioRenderClient renSvc, float[] srcL, float[] srcR, int frames, int sampleRate, int renChannels,
            ref float[] delayBufL, ref float[] delayBufR, ref int delayWriteIdx,
            ref float smoothPreamp, ref float limiterEnv, ref float[] outInterleaved)
        {
            int requiredFloats = frames * renChannels;
            if (requiredFloats > outInterleaved.Length) outInterleaved = new float[requiredFloats];

            float x = PosX * HeadSize;
            bool isOffCenter = Math.Abs(x) > 0.06f;
            float pan = Math.Max(-1.0f, Math.Min(1.0f, x / 2.2f));
            float gainL = pan > 0 ? (1.0f - pan * 0.45f) : 1.0f;
            float gainR = pan < 0 ? (1.0f + pan * 0.45f) : 1.0f;
            float itdScale = (sampleRate / 48000.0f);
            float delayL = (isOffCenter && pan > 0) ? (pan * 22.0f * HeadSize * itdScale) : 0.0f;
            float delayR = (isOffCenter && pan < 0) ? (-pan * 22.0f * HeadSize * itdScale) : 0.0f;
            bool widenStage = (CurrentMode == "cinematic_immersion");
            float targetPre = TargetPreampLinear;

            lock (filterLock)
            {
                for (int i = 0; i < frames; i++)
                {
                    float L = (srcL != null) ? srcL[i] : 0.0f;
                    float R = (srcR != null) ? srcR[i] : 0.0f;

                    if (IsSyntheticFootstepActive)
                    {
                        synthSampleCounter++;
                        int beatSamples = (int)(sampleRate * 0.45);
                        int posInBeat = synthSampleCounter % beatSamples;
                        if (posInBeat < sampleRate / 10)
                        {
                            double env = Math.Exp(-posInBeat / (sampleRate * 0.02));
                            double freq = 145.0 * Math.Exp(-posInBeat / (sampleRate * 0.038)) + 42.0;
                            synthPhase += 2.0 * Math.PI * freq / sampleRate;
                            double grit = (posInBeat < sampleRate / 120) ? (Math.Sin(posInBeat * 1.7) * 0.35) : 0.0;
                            float pulse = (float)((Math.Sin(synthPhase) + grit) * env * 0.55);
                            L += pulse;
                            R += pulse;
                        }
                    }

                    if (synthTriggerElapsed < synthTriggerDurationSamples)
                    {
                        synthTriggerElapsed++;
                        double env = Math.Exp(-synthTriggerElapsed / (sampleRate * 0.095));
                        synthPhase += 2.0 * Math.PI * synthTriggerFreq / sampleRate;
                        float chime = (float)(Math.Sin(synthPhase) * env * 0.52);
                        L += chime;
                        R += chime;
                    }

                    smoothPreamp = smoothPreamp * 0.995f + targetPre * 0.005f;
                    L *= smoothPreamp;
                    R *= smoothPreamp;

                    // Studio 64-bit Biquad EQ Chain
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

                    float peak = Math.Max(Math.Abs(outL), Math.Abs(outR));
                    float targetGain = peak > 0.98f ? (0.98f / peak) : 1.0f;
                    if (targetGain < limiterEnv)
                        limiterEnv = targetGain;
                    else
                        limiterEnv = limiterEnv * 0.9995f + targetGain * 0.0005f;

                    float finalL = outL * limiterEnv;
                    float finalR = outR * limiterEnv;

                    if (renChannels == 2)
                    {
                        outInterleaved[i * 2] = finalL;
                        outInterleaved[i * 2 + 1] = finalR;
                    }
                    else if (renChannels == 1)
                    {
                        outInterleaved[i] = 0.5f * (finalL + finalR);
                    }
                    else
                    {
                        int baseIdx = i * renChannels;
                        outInterleaved[baseIdx] = finalL;
                        outInterleaved[baseIdx + 1] = finalR;
                        for (int ch = 2; ch < renChannels; ch++) outInterleaved[baseIdx + ch] = 0f;
                    }
                }
            }

            UpdateSpectrum(outInterleaved, requiredFloats, renChannels);

            IntPtr pOut;
            if (renSvc.GetBuffer((uint)frames, out pOut) == 0)
            {
                Marshal.Copy(outInterleaved, 0, pOut, requiredFloats);
                renSvc.ReleaseBuffer((uint)frames, 0);
            }
        }

        private void UpdateSpectrum(float[] buf, int totalSamples, int channels)
        {
            if (totalSamples < 72 || channels < 1) return;
            int numBands = SpectrumBands.Length;
            int totalFrames = totalSamples / channels;
            int step = Math.Max(1, totalFrames / numBands);
            for (int b = 0; b < numBands; b++)
            {
                float sum = 0f;
                int startFrame = b * step;
                int count = 0;
                for (int f = startFrame; f < totalFrames && count < 8; f++, count++)
                {
                    int idx = f * channels;
                    float v = Math.Abs(buf[idx]);
                    if (channels >= 2) v += Math.Abs(buf[idx + 1]);
                    else v *= 2f;
                    sum += v;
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

    #region Standalone Native Desktop Window (Universal Headphones & Sub-20ms Telemetry)

    public class StudioForm : Form
    {
        private NativeAudioEngine engine;
        private System.Windows.Forms.Timer uiTimer;

        // Colors
        private Color colBgDark = Color.FromArgb(9, 13, 22);
        private Color colCard = Color.FromArgb(16, 24, 40);
        private Color colCyan = Color.FromArgb(0, 242, 254);
        private Color colGreen = Color.FromArgb(0, 255, 170);
        private Color colPurple = Color.FromArgb(157, 78, 221);
        private Color colPink = Color.FromArgb(255, 51, 102);
        private Color colMuted = Color.FromArgb(139, 148, 158);
        private Color colBorder = Color.FromArgb(36, 48, 72);

        // Layout Rectangles
        private Rectangle rectHeader;
        private Rectangle rectCloseBtn;
        private Rectangle rectMinBtn;
        private Rectangle rectOutputDropdown;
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

        private HeadphoneProfile[] profiles = new HeadphoneProfile[]
        {
            new HeadphoneProfile("universal_balanced", "🎧 Universal — All Headphones (Harman)", 6500f, -1.5f, 2.0f, -2.5f, 0.0f, "Adaptive Harman curve for any headphone"),
            new HeadphoneProfile("universal_closed", "🎧 Universal — Closed-Back Gaming", 6200f, -2.5f, 2.2f, -3.5f, 0.0f, "Tames closed-cup mud & 6.2kHz sibilance"),
            new HeadphoneProfile("universal_open", "🎧 Universal — Open-Back Studio", 7000f, -1.0f, 2.0f, -1.5f, 2.0f, "Sub-bass extension & airy imaging"),
            new HeadphoneProfile("universal_iem", "🎧 Universal — In-Ear / Earbuds (IEM)", 4800f, -2.5f, 2.4f, -2.0f, 0.0f, "Smooths 4.8kHz ear-canal resonance"),
            new HeadphoneProfile("universal_bt", "🎧 Universal — Bluetooth / Wireless", 6000f, -1.5f, 2.0f, -4.0f, 0.0f, "Cleans bloated mid-bass & adds clarity"),
            new HeadphoneProfile("hyperx_stinger", "🎧 HyperX Cloud Stinger", 6000f, -4.5f, 2.5f, -3.5f, 0.0f, "6.0kHz sibilance tame & 280Hz mud cut"),
            new HeadphoneProfile("hyperx_cloud2", "🎧 HyperX Cloud II / Alpha / Core", 7500f, -3.0f, 2.5f, -2.0f, 0.0f, "7.5kHz treble smooth & clear mids"),
            new HeadphoneProfile("logitech_gpro", "🎧 Logitech G Pro X / G733", 4500f, -2.5f, 2.2f, -2.5f, 0.5f, "Balances 4.5kHz shout & tightens bass"),
            new HeadphoneProfile("razer_blackshark", "🎧 Razer BlackShark V2 / Kraken", 5800f, -3.5f, 2.2f, -4.0f, 0.0f, "Tames heavy mid-bass & 5.8kHz glare"),
            new HeadphoneProfile("steelseries_arctis", "🎧 SteelSeries Arctis Nova / Pro", 7000f, -2.0f, 2.2f, -2.0f, 1.0f, "Adds sub-bass weight & smooths 7kHz"),
            new HeadphoneProfile("dt_770", "🎧 Beyerdynamic DT 770 / 990 PRO", 8500f, -6.0f, 2.8f, -1.0f, 0.0f, "Tames famous 8.5kHz Beyer treble peak"),
            new HeadphoneProfile("sennheiser_hd", "🎧 Sennheiser HD 560S / 600 / PC38X", 4800f, -1.5f, 2.2f, -1.0f, 2.0f, "Sub-bass lift & neutral studio accuracy"),
            new HeadphoneProfile("ath_m50x", "🎧 Audio-Technica ATH-M50x", 9000f, -3.5f, 2.4f, -3.0f, 0.0f, "Controls 9kHz sparkle & 280Hz warmth"),
            new HeadphoneProfile("flat", "🎧 Pure Flat Reference (Bypass EQ)", 6000f, 0.0f, 2.0f, 0.0f, 0.0f, "Zero headphone compensation (direct)")
        };
        private int selectedProfileIdx = 0;

        private string[] modeKeys = { "tactical_fps", "audiophile_flat", "bass_boost", "cinematic_immersion" };
        private string[] modeTitles = { "🎯 Competitive FPS", "🎵 Music & Vocals", "⚡ Bass & Action", "🎬 3D Cinema & RPG" };
        private string[] modeSubtitles = { "Footsteps & Cues", "Harman Studio Pure", "Deep 65Hz Punch", "Wide Soundstage" };
        private int selectedModeIdx = 0;

        public StudioForm()
        {
            this.Text = "AeroSound 3D Studio - Ultra-Low-Latency Universal Audio Engine";
            this.Size = new Size(1180, 740);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.None;
            this.BackColor = colBgDark;
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);

            ComputeLayout();

            engine = new NativeAudioEngine();
            ApplyHeadphoneProfile(0);
            ApplyModePreset(0);

            uiTimer = new System.Windows.Forms.Timer();
            uiTimer.Interval = 16; // 60 FPS
            uiTimer.Tick += OnUiTick;
            uiTimer.Start();
        }

        private void ComputeLayout()
        {
            rectHeader = new Rectangle(0, 0, Width, 62);
            rectCloseBtn = new Rectangle(Width - 46, 15, 32, 32);
            rectMinBtn = new Rectangle(Width - 84, 15, 32, 32);

            // Header pickers: Output Device (any headphone) + Headphone EQ Profile
            rectOutputDropdown = new Rectangle(252, 14, 275, 34);
            rectProfileDropdown = new Rectangle(537, 14, 295, 34);

            rectLeftCard = new Rectangle(20, 78, 415, 642);
            radarCenterX = rectLeftCard.X + rectLeftCard.Width / 2f;
            radarCenterY = rectLeftCard.Y + 188f;
            rectRadar = new Rectangle((int)(radarCenterX - radarMaxRadius), (int)(radarCenterY - radarMaxRadius), (int)(radarMaxRadius * 2), (int)(radarMaxRadius * 2));

            beaconPixelX = radarCenterX;
            beaconPixelY = radarCenterY - radarMaxRadius * 0.65f;

            rectHeadSlider = new Rectangle(rectLeftCard.X + 20, rectLeftCard.Y + 384, rectLeftCard.Width - 40, 44);

            int btnW = (rectLeftCard.Width - 56) / 3;
            rectBtnOrbit = new Rectangle(rectLeftCard.X + 18, rectLeftCard.Y + 442, btnW, 36);
            rectBtn71 = new Rectangle(rectBtnOrbit.Right + 10, rectLeftCard.Y + 442, btnW, 36);
            rectBtnCenter = new Rectangle(rectBtn71.Right + 10, rectLeftCard.Y + 442, btnW, 36);

            rectBtnActivate = new Rectangle(rectLeftCard.X + 18, rectLeftCard.Y + 496, rectLeftCard.Width - 36, 52);
            rectBtnFootstepTest = new Rectangle(rectLeftCard.X + 18, rectLeftCard.Y + 560, rectLeftCard.Width - 36, 42);

            int rightX = rectLeftCard.Right + 18;
            int rightW = Width - rightX - 20;

            rectModesCard = new Rectangle(rightX, 78, rightW, 198);
            int modeW = (rightW - 66) / 4;
            for (int i = 0; i < 4; i++)
            {
                rectModeBtns[i] = new Rectangle(rightX + 18 + i * (modeW + 10), rectModesCard.Y + 46, modeW, 76);
            }

            rectSlidersCard = new Rectangle(rightX, rectModesCard.Bottom + 16, rightW, 428);
            rectMasterVolumeSlider = new Rectangle(rightX + 18, rectSlidersCard.Y + 44, rightW - 36, 48);
            int slW = (rightW - 56) / 2;
            rectSliders[0] = new Rectangle(rightX + 18, rectSlidersCard.Y + 104, slW, 50);
            rectSliders[1] = new Rectangle(rightX + 38 + slW, rectSlidersCard.Y + 104, slW, 50);
            rectSliders[2] = new Rectangle(rightX + 18, rectSlidersCard.Y + 166, slW, 50);
            rectSliders[3] = new Rectangle(rightX + 38 + slW, rectSlidersCard.Y + 166, slW, 50);

            rectVisualizer = new Rectangle(rightX + 18, rectSlidersCard.Y + 234, rightW - 36, 174);
        }

        private void ApplyModePreset(int idx)
        {
            selectedModeIdx = idx;
            engine.CurrentMode = modeKeys[idx];
            HeadphoneProfile hp = profiles[selectedProfileIdx];

            if (idx == 0) // Competitive FPS
            {
                engine.GainFootsteps = 5.5f;
                engine.GainSubBass = 1.0f;
                engine.GainMudCut = hp.DefaultMudCut;
                engine.GainTrebleAir = 3.0f;
            }
            else if (idx == 1) // Music & Vocals (Harman Pure)
            {
                engine.GainFootsteps = 0.0f;
                engine.GainSubBass = 2.5f;
                engine.GainMudCut = Math.Max(-2.5f, hp.DefaultMudCut);
                engine.GainTrebleAir = 2.0f;
            }
            else if (idx == 2) // Bass & Action
            {
                engine.GainFootsteps = 0.0f;
                engine.GainSubBass = 6.0f;
                engine.GainMudCut = hp.DefaultMudCut;
                engine.GainTrebleAir = 2.5f;
            }
            else if (idx == 3) // 3D Cinema & RPG
            {
                engine.GainFootsteps = 1.5f;
                engine.GainSubBass = 4.5f;
                engine.GainMudCut = Math.Max(-2.5f, hp.DefaultMudCut);
                engine.GainTrebleAir = 4.0f;
            }

            engine.UpdateFilters(engine.ActiveSampleRate);
        }

        private void ApplyHeadphoneProfile(int idx)
        {
            if (idx < 0 || idx >= profiles.Length) idx = 0;
            selectedProfileIdx = idx;
            HeadphoneProfile hp = profiles[idx];
            engine.CurrentProfile = hp.Key;
            engine.FreqHarmanTame = hp.TameFreq;
            engine.GainHarmanTame = hp.TameGain;
            engine.QHarmanTame = hp.TameQ;
            engine.ProfileSubBassOffset = hp.SubBassOffset;
            engine.GainMudCut = hp.DefaultMudCut;
            engine.UpdateFilters(engine.ActiveSampleRate);
        }

        private void ShowOutputDeviceMenu()
        {
            engine.RefreshAudioDevices(false);
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.BackColor = Color.FromArgb(18, 26, 44);
            menu.ForeColor = Color.White;
            menu.ShowImageMargin = false;

            if (engine.OutputDevices.Count == 0)
            {
                ToolStripMenuItem emptyItem = new ToolStripMenuItem("No physical audio devices found");
                emptyItem.Enabled = false;
                menu.Items.Add(emptyItem);
            }
            else
            {
                foreach (AudioDeviceInfo dev in engine.OutputDevices)
                {
                    AudioDeviceInfo captured = dev;
                    string prefix = (captured.Id == engine.OutputDeviceId) ? "✓  " : "     ";
                    ToolStripMenuItem item = new ToolStripMenuItem(prefix + captured.Name);
                    item.ForeColor = (captured.Id == engine.OutputDeviceId) ? colGreen : Color.White;
                    item.Click += (s, ev) => {
                        engine.SelectOutputDevice(captured.Id, captured.Name);
                    };
                    menu.Items.Add(item);
                }
            }

            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem refreshItem = new ToolStripMenuItem("↻  Rescan Connected Headphones / DACs");
            refreshItem.ForeColor = colCyan;
            refreshItem.Click += (s, ev) => {
                engine.RefreshAudioDevices(false);
            };
            menu.Items.Add(refreshItem);

            menu.Show(this, new Point(rectOutputDropdown.X, rectOutputDropdown.Bottom + 2));
        }

        private void ShowHeadphoneProfileMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.BackColor = Color.FromArgb(18, 26, 44);
            menu.ForeColor = Color.White;
            menu.ShowImageMargin = false;

            for (int i = 0; i < profiles.Length; i++)
            {
                int idx = i;
                string prefix = (idx == selectedProfileIdx) ? "✓  " : "     ";
                ToolStripMenuItem item = new ToolStripMenuItem(prefix + profiles[idx].DisplayName);
                item.ForeColor = (idx == selectedProfileIdx) ? colCyan : Color.White;
                item.Click += (s, ev) => {
                    ApplyHeadphoneProfile(idx);
                };
                menu.Items.Add(item);
                if (idx == 4) menu.Items.Add(new ToolStripSeparator());
            }

            menu.Show(this, new Point(rectProfileDropdown.X, rectProfileDropdown.Bottom + 2));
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
            engine.UpdateFilters(engine.ActiveSampleRate);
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

        private string TruncateText(string s, int maxChars)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= maxChars) return s;
            return s.Substring(0, maxChars - 1) + "…";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            using (Font fBold8 = new Font("Segoe UI", 8.5f, FontStyle.Bold))
            using (Font fBold9 = new Font("Segoe UI", 9f, FontStyle.Bold))
            using (Font fBold10 = new Font("Segoe UI", 10f, FontStyle.Bold))
            using (Font fBold11 = new Font("Segoe UI", 11f, FontStyle.Bold))
            using (Font fReg9 = new Font("Segoe UI", 9f, FontStyle.Regular))
            using (Font fMono9 = new Font("Consolas", 9.5f, FontStyle.Bold))
            {
                // 1. Header Bar
                using (SolidBrush brHeader = new SolidBrush(Color.FromArgb(12, 18, 30)))
                    g.FillRectangle(brHeader, rectHeader);
                using (Pen penBorder = new Pen(colBorder, 1f))
                    g.DrawLine(penBorder, 0, rectHeader.Bottom, Width, rectHeader.Bottom);

                // Badge & Title
                Rectangle rectBadge = new Rectangle(18, 17, 64, 26);
                using (LinearGradientBrush brBadge = new LinearGradientBrush(rectBadge, colCyan, colPurple, 35f))
                    g.FillRectangle(brBadge, rectBadge);
                g.DrawString("DTS 3D", fBold9, Brushes.Black, 26, 21);
                g.DrawString("AEROSOUND STUDIO", fBold11, Brushes.White, 90, 20);

                // Output Device Dropdown (Works with ANY connected headphone/DAC/USB/Bluetooth)
                using (SolidBrush brOut = new SolidBrush(Color.FromArgb(18, 36, 46)))
                using (Pen penOut = new Pen(Color.FromArgb(100, 0, 255, 170), 1f))
                {
                    g.FillRectangle(brOut, rectOutputDropdown);
                    g.DrawRectangle(penOut, rectOutputDropdown);
                }
                using (SolidBrush brGrn = new SolidBrush(colGreen))
                    g.DrawString("🔊 OUT: " + TruncateText(engine.OutputDeviceName, 26) + " ▾", fBold8, brGrn, rectOutputDropdown.X + 10, rectOutputDropdown.Y + 9);

                // Headphone EQ Profile Dropdown
                using (SolidBrush brDrop = new SolidBrush(Color.FromArgb(20, 32, 54)))
                using (Pen penDrop = new Pen(Color.FromArgb(90, 0, 242, 254), 1f))
                {
                    g.FillRectangle(brDrop, rectProfileDropdown);
                    g.DrawRectangle(penDrop, rectProfileDropdown);
                }
                using (SolidBrush brCyan = new SolidBrush(colCyan))
                    g.DrawString(TruncateText(profiles[selectedProfileIdx].DisplayName, 32) + " ▾", fBold8, brCyan, rectProfileDropdown.X + 10, rectProfileDropdown.Y + 9);

                // Live Sub-20ms Latency Status Pill
                Rectangle rectStatus = new Rectangle(842, 15, 240, 32);
                Color statusCol = engine.IsSystemAudioActive ? colGreen : colCyan;
                using (SolidBrush brSt = new SolidBrush(Color.FromArgb(25, statusCol)))
                using (Pen penSt = new Pen(Color.FromArgb(100, statusCol)))
                {
                    g.FillRectangle(brSt, rectStatus);
                    g.DrawRectangle(penSt, rectStatus);
                }
                using (SolidBrush brDot = new SolidBrush(statusCol))
                {
                    g.FillEllipse(brDot, rectStatus.X + 10, rectStatus.Y + 11, 9, 9);
                    string latStr = engine.MeasuredLatencyMs > 0.1f ? string.Format("{0:0.0} ms", engine.MeasuredLatencyMs) : "<12 ms";
                    string stText = engine.IsSystemAudioActive
                        ? string.Format("LIVE  •  {0}  •  {1}kHz", latStr, engine.ActiveSampleRate / 1000)
                        : string.Format("READY • {0} • LOW-LAT", latStr);
                    g.DrawString(stText, fBold8, brDot, rectStatus.X + 25, rectStatus.Y + 8);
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

                using (SolidBrush brHead = new SolidBrush(Color.FromArgb(30, 42, 66)))
                using (Pen penCyan = new Pen(colCyan, 2f))
                using (SolidBrush brCyan = new SolidBrush(colCyan))
                {
                    g.FillEllipse(brHead, radarCenterX - 15, radarCenterY - 15, 30, 30);
                    g.DrawEllipse(penCyan, radarCenterX - 15, radarCenterY - 15, 30, 30);
                    g.FillRectangle(brCyan, radarCenterX - 21, radarCenterY - 7, 5, 14);
                    g.FillRectangle(brCyan, radarCenterX + 16, radarCenterY - 7, 5, 14);

                    using (Pen penDash = new Pen(Color.FromArgb(90, 0, 242, 254), 1.5f))
                    {
                        penDash.DashStyle = DashStyle.Dash;
                        g.DrawLine(penDash, radarCenterX, radarCenterY, beaconPixelX, beaconPixelY);
                    }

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
                    ? "🟢 ULTRA-LOW-LATENCY AUDIO: ON (CLICK TO STOP)"
                    : "⚡ ACTIVATE ULTRA-LOW-LATENCY AUDIO (<20ms)";
                SizeF szAct = g.MeasureString(actLabel, fBold10);
                g.DrawString(actLabel, fBold10, Brushes.Black,
                    rectBtnActivate.X + (rectBtnActivate.Width - szAct.Width) / 2f,
                    rectBtnActivate.Y + (rectBtnActivate.Height - szAct.Height) / 2f);

                // Footstep Test Button
                DrawButton(g, rectBtnFootstepTest,
                    engine.IsSyntheticFootstepActive ? "⏹ STOP BUILT-IN FOOTSTEP TEST" : "▶ PLAY BUILT-IN TACTICAL FOOTSTEP TEST",
                    engine.IsSyntheticFootstepActive, colPink, fBold9);

                // 3. Right Top Card: Task Sound Profiles
                DrawCard(g, rectModesCard, "TASK SOUND PROFILES (1-CLICK SWITCH)", engine.IsUltraLowLatencyMode ? "IAudioClient3 PRO AUDIO" : "LOW-LATENCY WASAPI", fBold10, fReg9);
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

                // Active Calibration Banner
                Rectangle rectBanner = new Rectangle(rectModesCard.X + 18, rectModesCard.Bottom - 54, rectModesCard.Width - 36, 40);
                using (LinearGradientBrush brBan = new LinearGradientBrush(rectBanner, Color.FromArgb(45, 157, 78, 221), Color.FromArgb(25, 0, 242, 254), 0f))
                using (Pen penBan = new Pen(Color.FromArgb(90, 157, 78, 221), 1f))
                {
                    g.FillRectangle(brBan, rectBanner);
                    g.DrawRectangle(penBan, rectBanner);
                }
                HeadphoneProfile activeHp = profiles[selectedProfileIdx];
                string calInfo = string.Format("PROFILE: {0}  •  64-Bit DSP  •  Latency: {1:0.0} ms",
                    activeHp.Description, engine.MeasuredLatencyMs);
                g.DrawString(calInfo, fBold9, Brushes.White, rectBanner.X + 14, rectBanner.Y + 11);

                // 4. Right Bottom Card: Custom EQ Sliders & 60 FPS Spectrum Visualizer
                DrawCard(g, rectSlidersCard, "REAL-TIME 64-BIT STUDIO DSP & FOOTSTEP ENGINE", "ZERO-CLIPPING LIMITER", fBold10, fReg9);

                int pctLoud = (int)Math.Round(Math.Pow(10.0, engine.GainMasterBoostDb / 20.0) * 100.0);
                DrawHorizontalSlider(g, rectMasterVolumeSlider, "🔥 Master Volume & Loudness Maximizer Boost",
                    string.Format("+{0:0.0} dB ({1}%)", engine.GainMasterBoostDb, pctLoud),
                    engine.GainMasterBoostDb / 18f, fBold9, fMono9);

                DrawHorizontalSlider(g, rectSliders[0], "👟 Footstep & Transient Clarity (2.4 kHz)", FormatDb(engine.GainFootsteps), (engine.GainFootsteps + 3f) / 13f, fBold9, fMono9);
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
            if (rectOutputDropdown.Contains(e.Location))
            {
                ShowOutputDeviceMenu();
                return;
            }
            if (rectProfileDropdown.Contains(e.Location))
            {
                ShowHeadphoneProfileMenu();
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
            engine.UpdateFilters(engine.ActiveSampleRate);
        }

        private void UpdateHeadSliderFromMouse(int mouseX)
        {
            float norm = (float)(mouseX - rectHeadSlider.X) / rectHeadSlider.Width;
            norm = Math.Max(0f, Math.Min(1f, norm));
            engine.HeadSize = (float)Math.Round((0.75f + norm * 0.60f) * 20f) / 20f;
            engine.UpdateFilters(engine.ActiveSampleRate);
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

            engine.UpdateFilters(engine.ActiveSampleRate);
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
