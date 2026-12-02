# AeroSound 3D Studio

**Ultra-Low-Latency (<20 ms) 3D Spatial Audio & Universal Headphone Tuning Studio for Windows**

AeroSound 3D Studio pairs a native C# Windows Core Audio (`WASAPI` / `IPolicyConfig` / `IPropertyStore`) 64-bit DSP engine with both a standalone native desktop studio (`AeroSoundStudio.cs`) and an Electron desktop UI (`AeroSoundEngine.cs` + `renderer/`).

## Key Features

- **Sub-20 ms Single-Buffer Direct-Write WASAPI Engine**:
  - Eliminates intermediate double-buffering to keep live latency around **10–15 ms** with zero stuttering and zero mid-stream silence gaps.
  - MMCSS `"Pro Audio"` real-time thread scheduling (`avrt.dll`) + 1 ms timer precision.
  - Bit-exact 1:1 pass-through when sample rates match, with continuous cross-packet resampling for mismatched sample rates or subtle clock drift (`> 18 ms`).
  - **Live Latency Telemetry**: Real-time measured latency readout in milliseconds in the header status pill and calibration banner.
- **Universal Support for Every Headphone**:
  - **Dynamic Output Device Picker (`🔊 OUT:`)**: Automatically discovers all active Windows playback endpoints (3.5 mm headphones, USB headsets, Bluetooth headphones, DACs, IEMs) with instant hot-swap and device rescan.
  - Supports mono, stereo, and multi-channel mix formats across any native sample rate.
  - **14 Headphone Calibration Profiles**: Defaults to **Universal — All Headphones (Balanced Harman)**, plus Universal Closed-Back, Open-Back, In-Ear (IEM), and Bluetooth/Wireless profiles, alongside tuned profiles for HyperX, Logitech G Pro, Razer BlackShark, SteelSeries Arctis, Beyerdynamic DT 770/990, Sennheiser HD/PC38X, Audio-Technica ATH-M50x, and Pure Flat Reference.
- **64-Bit Studio DSP & 3D Spatial Radar**:
  - Double-precision biquad EQ chain: 22 Hz DC blocker, 65 Hz sub-bass shelf, 280 Hz mud cut, headphone sibilance tame, 2.4 kHz footstep clarity boost, 6.5 kHz rear pinna shadowing, and 11 kHz soundstage air shelf.
  - Unity `0.0 dB` default gain staging with automatic EQ headroom and a transparent peak limiter (`0.98f` ceiling) for zero distortion.
  - Interactive 3D Tactical Spatial Radar (drag beacon, 360° Auto-Orbit, 7.1 surround speaker test, head-size ITD calibration, and built-in footstep test).

## Architecture

- **`AeroSoundStudio.cs`** — Standalone native Windows desktop app (WinForms + custom GDI+ UI) with built-in single-buffer WASAPI DSP engine.
- **`AeroSoundEngine.cs`** — Headless WASAPI loopback-to-render DSP backend exposing a local HTTP API (`127.0.0.1:19520`).
- **`main.js` / `preload.js` / `renderer/`** — Electron desktop studio control interface and Equalizer APO `.txt` exporter.

## Build & Quick Start

### Standalone Native App (Recommended)
```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /optimize+ /target:winexe /out:AeroSoundStudio.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll AeroSoundStudio.cs
.\AeroSoundStudio.exe
```

### Electron Studio UI
```bash
npm install
npm start
```
