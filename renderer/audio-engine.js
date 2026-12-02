/**
 * AeroSound Core Audio DSP Engine
 * Connects to the Native Windows WASAPI Engine (AeroSoundEngine.exe) on 127.0.0.1:19520
 * for zero-feedback, system-wide 48kHz audio processing, plus WebAudio for built-in tests.
 */

class AeroSoundEngine {
  constructor() {
    this.ctx = null;
    this.isInitialized = false;
    this.isPlaying = false;
    this.nativeActive = false;
    this.nativeSpectrum = new Array(32).fill(0);

    // WebAudio Nodes (for built-in Synthetic Footstep & 7.1 Tests)
    this.sourceNode = null;
    this.pannerNode = null;
    this.analyserNode = null;
    this.limiterNode = null;

    // DSP Filter Values (in dB)
    this.footstepGain = 5.5;
    this.subBassGain = 1.5;
    this.mudCutGain = -2.5;
    this.trebleAirGain = 3.0;
    this.harmanTameGain = -1.5;
    this.harmanTameFreq = 6500;

    // WebAudio Biquads
    this.filterSubBass = null;
    this.filterMudCut = null;
    this.filterFootsteps = null;
    this.filterTrebleAir = null;
    this.filterHarmanTame = null;
    this.filterPinnaShadow = null;
    this.filterFrontalPresence = null;

    // State
    this.selectedProfile = 'universal_balanced';
    this.currentMode = 'tactical_fps';
    this.headCircumference = 1.0;

    // 3D coordinates
    this.posX = 0;
    this.posY = 0;
    this.posZ = -1.5;

    // Start polling Native WASAPI Engine status
    this.startNativeStatusPoll();
  }

  startNativeStatusPoll() {
    setInterval(async () => {
      try {
        const res = await fetch('http://127.0.0.1:19520/status');
        if (res.ok) {
          const data = await res.json();
          this.nativeActive = !!data.active;
          if (Array.isArray(data.spectrum)) {
            this.nativeSpectrum = data.spectrum;
          }
        }
      } catch (e) {
        // Native service not reachable yet
      }
    }, 60);
  }

  async syncNativeBackend() {
    try {
      const params = new URLSearchParams({
        mode: this.currentMode,
        profile: this.selectedProfile,
        footsteps: this.footstepGain.toFixed(2),
        subbass: this.subBassGain.toFixed(2),
        mudcut: this.mudCutGain.toFixed(2),
        trebleair: this.trebleAirGain.toFixed(2),
        x: this.posX.toFixed(3),
        y: this.posY.toFixed(3),
        z: this.posZ.toFixed(3),
        headsize: this.headCircumference.toFixed(2)
      });
      await fetch(`http://127.0.0.1:19520/update?${params.toString()}`);
    } catch (e) {
      // Ignore if native engine is still starting
    }
  }

  async init() {
    if (this.isInitialized) return;

    const AudioContext = window.AudioContext || window.webkitAudioContext;
    this.ctx = new AudioContext({ latencyHint: 'interactive', sampleRate: 48000 });

    // 1. HRTF 3D Binaural Panner
    this.pannerNode = this.ctx.createPanner();
    this.pannerNode.panningModel = 'HRTF';
    this.pannerNode.distanceModel = 'inverse';
    this.pannerNode.refDistance = 1;
    this.pannerNode.maxDistance = 10000;
    this.pannerNode.rolloffFactor = 1;
    this.pannerNode.coneInnerAngle = 360;

    // 2. Headphone Calibration Filters
    this.filterHarmanTame = this.ctx.createBiquadFilter();
    this.filterHarmanTame.type = 'peaking';
    this.filterHarmanTame.frequency.value = this.harmanTameFreq;
    this.filterHarmanTame.Q.value = 2.5;
    this.filterHarmanTame.gain.value = this.harmanTameGain;

    this.filterMudCut = this.ctx.createBiquadFilter();
    this.filterMudCut.type = 'peaking';
    this.filterMudCut.frequency.value = 280;
    this.filterMudCut.Q.value = 1.4;
    this.filterMudCut.gain.value = this.mudCutGain;

    this.filterSubBass = this.ctx.createBiquadFilter();
    this.filterSubBass.type = 'lowshelf';
    this.filterSubBass.frequency.value = 65;
    this.filterSubBass.gain.value = this.subBassGain;

    this.filterTrebleAir = this.ctx.createBiquadFilter();
    this.filterTrebleAir.type = 'highshelf';
    this.filterTrebleAir.frequency.value = 11000;
    this.filterTrebleAir.gain.value = this.trebleAirGain;

    this.filterFootsteps = this.ctx.createBiquadFilter();
    this.filterFootsteps.type = 'peaking';
    this.filterFootsteps.frequency.value = 2800;
    this.filterFootsteps.Q.value = 2.0;
    this.filterFootsteps.gain.value = this.footstepGain;

    this.filterPinnaShadow = this.ctx.createBiquadFilter();
    this.filterPinnaShadow.type = 'peaking';
    this.filterPinnaShadow.frequency.value = 6500;
    this.filterPinnaShadow.Q.value = 3.0;
    this.filterPinnaShadow.gain.value = 0.0;

    this.filterFrontalPresence = this.ctx.createBiquadFilter();
    this.filterFrontalPresence.type = 'peaking';
    this.filterFrontalPresence.frequency.value = 3800;
    this.filterFrontalPresence.Q.value = 2.2;
    this.filterFrontalPresence.gain.value = 0.0;

    this.limiterNode = this.ctx.createDynamicsCompressor();
    this.limiterNode.threshold.value = -8.0;
    this.limiterNode.knee.value = 6.0;
    this.limiterNode.ratio.value = 16.0;
    this.limiterNode.attack.value = 0.003;
    this.limiterNode.release.value = 0.15;

    this.analyserNode = this.ctx.createAnalyser();
    this.analyserNode.fftSize = 128;
    this.analyserNode.smoothingTimeConstant = 0.8;

    let current = this.pannerNode;
    const chain = [
      this.filterSubBass,
      this.filterMudCut,
      this.filterHarmanTame,
      this.filterFootsteps,
      this.filterPinnaShadow,
      this.filterFrontalPresence,
      this.filterTrebleAir,
      this.limiterNode,
      this.analyserNode
    ];

    for (const node of chain) {
      current.connect(node);
      current = node;
    }

    this.analyserNode.connect(this.ctx.destination);
    this.isInitialized = true;
    this.updatePannerPosition(this.posX, this.posY, this.posZ);
    this.syncNativeBackend();
  }

  updatePannerPosition(x, y, z) {
    this.posX = x;
    this.posY = y;
    this.posZ = z;

    if (this.pannerNode && this.ctx) {
      const scaledX = x * this.headCircumference;
      const scaledZ = z * this.headCircumference;

      if (this.pannerNode.positionX) {
        this.pannerNode.positionX.setValueAtTime(scaledX, this.ctx.currentTime);
        this.pannerNode.positionY.setValueAtTime(y, this.ctx.currentTime);
        this.pannerNode.positionZ.setValueAtTime(scaledZ, this.ctx.currentTime);
      } else {
        this.pannerNode.setPosition(scaledX, y, scaledZ);
      }

      if (this.filterPinnaShadow && this.filterFrontalPresence) {
        if (z > 0.1) {
          const rearFactor = Math.min(1.0, z / 1.5);
          this.filterPinnaShadow.gain.setValueAtTime(-5.5 * rearFactor, this.ctx.currentTime);
          this.filterFrontalPresence.gain.setValueAtTime(-2.0 * rearFactor, this.ctx.currentTime);
        } else {
          const frontFactor = Math.min(1.0, Math.abs(z) / 1.5);
          this.filterPinnaShadow.gain.setValueAtTime(0, this.ctx.currentTime);
          this.filterFrontalPresence.gain.setValueAtTime(3.0 * frontFactor, this.ctx.currentTime);
        }
      }
    }

    this.syncNativeBackend();
  }

  setHeadSize(factor) {
    this.headCircumference = factor;
    this.updatePannerPosition(this.posX, this.posY, this.posZ);
  }

  setTacticalMode(mode) {
    this.currentMode = mode;

    if (mode === 'tactical_fps') {
      this.footstepGain = 5.0;
      this.subBassGain = 1.5;
      this.mudCutGain = -3.5;
      this.trebleAirGain = 3.0;
      if (this.limiterNode) this.limiterNode.threshold.value = -8.0;
    } else if (mode === 'cinematic_immersion') {
      this.footstepGain = 1.5;
      this.subBassGain = 4.5;
      this.mudCutGain = -2.5;
      this.trebleAirGain = 4.0;
      if (this.limiterNode) this.limiterNode.threshold.value = -6.0;
    } else if (mode === 'bass_boost') {
      this.footstepGain = 0.0;
      this.subBassGain = 6.5;
      this.mudCutGain = -3.0;
      this.trebleAirGain = 2.5;
      if (this.limiterNode) this.limiterNode.threshold.value = -6.0;
    } else if (mode === 'audiophile_flat') {
      this.footstepGain = 0.0;
      this.subBassGain = 2.5;
      this.mudCutGain = -3.0;
      this.trebleAirGain = 2.0;
      if (this.limiterNode) this.limiterNode.threshold.value = -3.0;
    }

    if (this.isInitialized) {
      this.filterFootsteps.gain.value = this.footstepGain;
      this.filterSubBass.gain.value = this.subBassGain;
      this.filterMudCut.gain.value = this.mudCutGain;
      this.filterTrebleAir.gain.value = this.trebleAirGain;
    }

    this.syncNativeBackend();
  }

  setHeadphoneProfile(profile) {
    this.selectedProfile = profile;

    const map = {
      universal_balanced: { g: -1.5, f: 6500, m: -2.5 },
      universal_closed:   { g: -2.5, f: 6200, m: -3.5 },
      universal_open:     { g: -1.0, f: 7000, m: -1.5 },
      universal_iem:      { g: -2.5, f: 4800, m: -2.0 },
      universal_bt:       { g: -1.5, f: 6000, m: -4.0 },
      hyperx_stinger:     { g: -4.5, f: 6000, m: -3.5 },
      hyperx_cloud2:      { g: -3.0, f: 7500, m: -2.0 },
      logitech_gpro:      { g: -2.5, f: 4500, m: -2.5 },
      razer_blackshark:   { g: -3.5, f: 5800, m: -4.0 },
      steelseries_arctis: { g: -2.0, f: 7000, m: -2.0 },
      dt_770:             { g: -6.0, f: 8500, m: -1.0 },
      sennheiser_hd:      { g: -1.5, f: 4800, m: -1.0 },
      ath_m50x:           { g: -3.5, f: 9000, m: -3.0 },
      flat:               { g:  0.0, f: 6000, m:  0.0 }
    };
    const cfg = map[profile] || map.flat;
    this.harmanTameGain = cfg.g;
    this.harmanTameFreq = cfg.f;
    this.mudCutGain = cfg.m;

    if (this.isInitialized) {
      this.filterHarmanTame.gain.value = this.harmanTameGain;
      this.filterHarmanTame.frequency.value = this.harmanTameFreq;
      this.filterMudCut.gain.value = this.mudCutGain;
    }

    this.syncNativeBackend();
  }

  setSliderValue(type, val) {
    if (type === 'footsteps') {
      this.footstepGain = val;
      if (this.filterFootsteps) this.filterFootsteps.gain.value = val;
    } else if (type === 'subbass') {
      this.subBassGain = val;
      if (this.filterSubBass) this.filterSubBass.gain.value = val;
    } else if (type === 'mudcut') {
      this.mudCutGain = val;
      if (this.filterMudCut) this.filterMudCut.gain.value = val;
    } else if (type === 'trebleair') {
      this.trebleAirGain = val;
      if (this.filterTrebleAir) this.filterTrebleAir.gain.value = val;
    }
    this.syncNativeBackend();
  }

  startSyntheticTest() {
    this.init().then(() => {
      if (this.ctx.state === 'suspended') {
        this.ctx.resume();
      }
      if (this.testInterval) clearInterval(this.testInterval);
      this.isPlaying = true;

      const playSpatialPulse = () => {
        if (!this.isPlaying) return;
        const osc = this.ctx.createOscillator();
        const gain = this.ctx.createGain();

        osc.type = 'triangle';
        osc.frequency.setValueAtTime(140, this.ctx.currentTime);
        osc.frequency.exponentialRampToValueAtTime(45, this.ctx.currentTime + 0.08);

        gain.gain.setValueAtTime(0.4, this.ctx.currentTime);
        gain.gain.exponentialRampToValueAtTime(0.001, this.ctx.currentTime + 0.12);

        osc.connect(gain);
        gain.connect(this.pannerNode);

        osc.start();
        osc.stop(this.ctx.currentTime + 0.13);
      };

      playSpatialPulse();
      this.testInterval = setInterval(playSpatialPulse, 450);
    });
  }

  stopSyntheticTest() {
    this.isPlaying = false;
    if (this.testInterval) {
      clearInterval(this.testInterval);
      this.testInterval = null;
    }
  }

  play71SurroundTest(onChannelChange) {
    this.init().then(() => {
      if (this.ctx.state === 'suspended') {
        this.ctx.resume();
      }

      const channels = [
        { name: "Front Left", x: -1.2, y: 0, z: -1.5 },
        { name: "Center", x: 0, y: 0, z: -1.8 },
        { name: "Front Right", x: 1.2, y: 0, z: -1.5 },
        { name: "Right Surround", x: 1.8, y: 0, z: 0 },
        { name: "Rear Right", x: 1.3, y: 0, z: 1.5 },
        { name: "Rear Left", x: -1.3, y: 0, z: 1.5 },
        { name: "Left Surround", x: -1.8, y: 0, z: 0 },
        { name: "Subwoofer (LFE)", x: 0, y: -0.8, z: -0.5 }
      ];

      let index = 0;
      const playNext = () => {
        if (index >= channels.length) {
          if (onChannelChange) onChannelChange("Done", 0, -1.5);
          return;
        }

        const ch = channels[index];
        this.updatePannerPosition(ch.x, ch.y, ch.z);
        if (onChannelChange) onChannelChange(ch.name, ch.x, ch.z);

        const osc = this.ctx.createOscillator();
        const gain = this.ctx.createGain();

        if (ch.name.includes("Subwoofer")) {
          osc.type = 'sine';
          osc.frequency.setValueAtTime(55, this.ctx.currentTime);
        } else {
          osc.type = 'triangle';
          osc.frequency.setValueAtTime(440 + index * 40, this.ctx.currentTime);
        }

        gain.gain.setValueAtTime(0.35, this.ctx.currentTime);
        gain.gain.exponentialRampToValueAtTime(0.001, this.ctx.currentTime + 0.35);

        osc.connect(gain);
        gain.connect(this.pannerNode);

        osc.start();
        osc.stop(this.ctx.currentTime + 0.38);

        index++;
        setTimeout(playNext, 700);
      };

      playNext();
    });
  }

  generateEqualizerApoConfig() {
    return `# AeroSound 3D Studio - Windows Kernel Audio Engine Profile
# Tailored for HyperX Cloud Stinger & Tactical Competitive Gaming
# Zero Latency (0.1ms), 0% CPU overhead inside audiodg.exe

Preamp: -3.0 dB

# 1. HyperX Cloud Stinger Acoustic Correction (Harman Compensation)
Filter 1: ON PK Fc 280 Hz Gain ${this.mudCutGain.toFixed(1)} dB Q 1.40
Filter 2: ON PK Fc ${this.harmanTameFreq} Hz Gain ${this.harmanTameGain.toFixed(1)} dB Q 2.50
Filter 3: ON LS Fc 65 Hz Gain ${this.subBassGain.toFixed(1)} dB
Filter 4: ON HS Fc 11000 Hz Gain ${this.trebleAirGain.toFixed(1)} dB

# 2. Tactical Footstep & Cue Isolation
Filter 5: ON PK Fc 2800 Hz Gain ${this.footstepGain.toFixed(1)} dB Q 2.00
`;
  }

  // Activate Native Zero-Feedback WASAPI Routing (FxSound Virtual Device -> DSP -> Realtek Headphones)
  async startLiveSystemCapture() {
    await this.syncNativeBackend();
    try {
      const res = await fetch('http://127.0.0.1:19520/activate');
      if (res.ok) {
        this.nativeActive = true;
        return true;
      }
    } catch (err) {
      console.error("Failed to contact AeroSoundEngine.exe:", err);
    }
    return false;
  }

  async stopLiveSystemCapture() {
    try {
      await fetch('http://127.0.0.1:19520/deactivate');
    } catch (e) {}
    this.nativeActive = false;
  }
}

window.aeroEngine = new AeroSoundEngine();
