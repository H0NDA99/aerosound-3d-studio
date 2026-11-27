# AeroSound 3D Studio

**Ultra-Low Latency 3D Spatial Audio & Headphone Tuning Studio for Gaming**

AeroSound 3D Studio pairs a native C# Windows Core Audio COM interop engine (`AeroSoundEngine.cs`) with an Electron desktop studio UI for low-latency spatial audio processing and headphone EQ tuning.

## Architecture

- **`AeroSoundEngine.cs` / `AeroSoundStudio.cs`** — Native C# Windows Core Audio (`IPolicyConfig` / `WAVEFORMATEX`) DSP & endpoint configuration engine
- **`main.js` / `preload.js`** — Electron main process and IPC bridge
- **`renderer/`** — Desktop studio control interface

## Quick Start

```bash
npm install
npm start
```
