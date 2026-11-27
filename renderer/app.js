document.addEventListener('DOMContentLoaded', () => {
  const engine = window.aeroEngine;

  // Elements
  const radarCanvas = document.getElementById('radarCanvas');
  const radarCtx = radarCanvas.getContext('2d');
  const valAzimuth = document.getElementById('valAzimuth');
  const valElev = document.getElementById('valElev');
  const valDist = document.getElementById('valDist');
  const valPinna = document.getElementById('valPinna');

  const btnAutoRotate = document.getElementById('btnAutoRotate');
  const btnResetSpatial = document.getElementById('btnResetSpatial');
  const btn71Test = document.getElementById('btn71Test');
  const btnLiveCapture = document.getElementById('btnLiveCapture');
  const btnPlayTest = document.getElementById('btnPlayTest');
  const btnExportApo = document.getElementById('btnExportApo');
  const sliderHeadSize = document.getElementById('sliderHeadSize');
  const valHeadSize = document.getElementById('valHeadSize');

  const headphoneSelect = document.getElementById('headphoneSelect');
  const modeButtons = document.querySelectorAll('.mode-btn');
  const calibrationText = document.querySelector('.calibration-banner .text');

  const sliderFootsteps = document.getElementById('sliderFootsteps');
  const sliderSubBass = document.getElementById('sliderSubBass');
  const sliderMudCut = document.getElementById('sliderMudCut');
  const sliderTrebleAir = document.getElementById('sliderTrebleAir');

  const valFootsteps = document.getElementById('valFootsteps');
  const valSubBass = document.getElementById('valSubBass');
  const valMudCut = document.getElementById('valMudCut');
  const valTrebleAir = document.getElementById('valTrebleAir');

  const visCanvas = document.getElementById('visualizerCanvas');
  const visCtx = visCanvas.getContext('2d');

  // Radar State
  const centerX = radarCanvas.width / 2;
  const centerY = radarCanvas.height / 2;
  const maxRadius = centerX - 25;

  let beaconX = centerX;
  let beaconY = centerY - maxRadius * 0.7; // Default in front
  let isDragging = false;
  let autoRotate = false;
  let currentAngle = -Math.PI / 2; // -90 deg = Front

  const formatDb = (val) => `${val >= 0 ? '+' : ''}${Number(val).toFixed(1)} dB`;

  function syncSlidersFromEngine() {
    sliderFootsteps.value = engine.footstepGain;
    valFootsteps.textContent = formatDb(engine.footstepGain);

    sliderSubBass.value = engine.subBassGain;
    valSubBass.textContent = formatDb(engine.subBassGain);

    sliderMudCut.value = engine.mudCutGain;
    valMudCut.textContent = formatDb(engine.mudCutGain);

    sliderTrebleAir.value = engine.trebleAirGain;
    valTrebleAir.textContent = formatDb(engine.trebleAirGain);
  }

  function updateCalibrationBanner() {
    const profile = headphoneSelect.value;
    const mode = engine.currentMode;
    let modeLabel = 'Competitive FPS (Footsteps Focus)';
    if (mode === 'cinematic_immersion') modeLabel = 'Cinematic 3D (Wide Soundstage)';
    else if (mode === 'bass_boost') modeLabel = 'Bass Impact (Deep 65Hz Punch)';
    else if (mode === 'audiophile_flat') modeLabel = 'Harman Flat (Studio Reference)';

    if (profile === 'hyperx_stinger') {
      calibrationText.innerHTML = `<b>HyperX Cloud Stinger [${modeLabel}]:</b> Compensating 6.0kHz treble sibilance (-4.5dB) • Taming 280Hz muddy bass boom (${formatDb(engine.mudCutGain)}) • Air Soundstage (${formatDb(engine.trebleAirGain)} at 11kHz).`;
    } else if (profile === 'hyperx_cloud2') {
      calibrationText.innerHTML = `<b>HyperX Cloud II [${modeLabel}]:</b> Compensating 7.5kHz treble peak (-3.0dB) • Low-mid clarity (${formatDb(engine.mudCutGain)}) • Air Soundstage (${formatDb(engine.trebleAirGain)}).`;
    } else if (profile === 'dt_770') {
      calibrationText.innerHTML = `<b>Beyerdynamic DT 770 PRO [${modeLabel}]:</b> Taming 8.5kHz Beyer-peak (-6.0dB) • Sub-bass extension (${formatDb(engine.subBassGain)}).`;
    } else {
      calibrationText.innerHTML = `<b>Generic Reference [${modeLabel}]:</b> Direct uncompensated EQ curve active.`;
    }
  }

  // Draw 3D Tactical Radar
  function drawRadar() {
    radarCtx.clearRect(0, 0, radarCanvas.width, radarCanvas.height);

    // Radar Rings
    radarCtx.strokeStyle = 'rgba(0, 242, 254, 0.15)';
    radarCtx.lineWidth = 1;
    [0.33, 0.66, 1.0].forEach(factor => {
      radarCtx.beginPath();
      radarCtx.arc(centerX, centerY, maxRadius * factor, 0, Math.PI * 2);
      radarCtx.stroke();
    });

    // Crosshairs
    radarCtx.beginPath();
    radarCtx.moveTo(centerX, 20);
    radarCtx.lineTo(centerX, radarCanvas.height - 20);
    radarCtx.moveTo(20, centerY);
    radarCtx.lineTo(radarCanvas.width - 20, centerY);
    radarCtx.stroke();

    // Directional Labels
    radarCtx.fillStyle = 'rgba(255, 255, 255, 0.35)';
    radarCtx.font = '10px -apple-system, sans-serif';
    radarCtx.textAlign = 'center';
    radarCtx.fillText('FRONT (0°)', centerX, 15);
    radarCtx.fillText('REAR (180°)', centerX, radarCanvas.height - 8);
    radarCtx.fillText('LEFT', 16, centerY + 4);
    radarCtx.fillText('RIGHT', radarCanvas.width - 18, centerY + 4);

    // Center Listener
    radarCtx.save();
    radarCtx.translate(centerX, centerY);
    radarCtx.fillStyle = '#1e293b';
    radarCtx.strokeStyle = 'rgba(0, 242, 254, 0.5)';
    radarCtx.lineWidth = 2;
    radarCtx.beginPath();
    radarCtx.arc(0, 0, 16, 0, Math.PI * 2);
    radarCtx.fill();
    radarCtx.stroke();

    // Headphone earcups
    radarCtx.fillStyle = '#00f2fe';
    radarCtx.fillRect(-22, -8, 6, 16);
    radarCtx.fillRect(16, -8, 6, 16);
    radarCtx.beginPath();
    radarCtx.arc(0, 0, 19, Math.PI * 0.8, Math.PI * 2.2);
    radarCtx.strokeStyle = '#00f2fe';
    radarCtx.stroke();

    // Nose pointer
    radarCtx.fillStyle = '#00ffaa';
    radarCtx.beginPath();
    radarCtx.moveTo(-3, -16);
    radarCtx.lineTo(0, -22);
    radarCtx.lineTo(3, -16);
    radarCtx.fill();
    radarCtx.restore();

    // Line from center to beacon
    radarCtx.strokeStyle = 'rgba(0, 242, 254, 0.3)';
    radarCtx.setLineDash([4, 4]);
    radarCtx.beginPath();
    radarCtx.moveTo(centerX, centerY);
    radarCtx.lineTo(beaconX, beaconY);
    radarCtx.stroke();
    radarCtx.setLineDash([]);

    // Sound Beacon
    const glowGradient = radarCtx.createRadialGradient(beaconX, beaconY, 2, beaconX, beaconY, 22);
    glowGradient.addColorStop(0, '#00f2fe');
    glowGradient.addColorStop(0.3, 'rgba(0, 242, 254, 0.5)');
    glowGradient.addColorStop(1, 'rgba(0, 242, 254, 0)');

    radarCtx.fillStyle = glowGradient;
    radarCtx.beginPath();
    radarCtx.arc(beaconX, beaconY, 22, 0, Math.PI * 2);
    radarCtx.fill();

    radarCtx.fillStyle = '#ffffff';
    radarCtx.beginPath();
    radarCtx.arc(beaconX, beaconY, 5, 0, Math.PI * 2);
    radarCtx.fill();
  }

  function updateSpatialPosition(clientX, clientY) {
    const rect = radarCanvas.getBoundingClientRect();
    let dx = clientX - rect.left - centerX;
    let dy = clientY - rect.top - centerY;

    const dist = Math.sqrt(dx * dx + dy * dy);
    if (dist > maxRadius) {
      dx = (dx / dist) * maxRadius;
      dy = (dy / dist) * maxRadius;
    }

    beaconX = centerX + dx;
    beaconY = centerY + dy;

    const normX = (dx / maxRadius) * 2.5;
    const normZ = (dy / maxRadius) * 2.5;

    let angleRad = Math.atan2(dx, -dy);
    let deg = Math.round(angleRad * (180 / Math.PI));
    if (deg < 0) deg += 360;

    valAzimuth.textContent = `${deg}°`;
    valDist.textContent = `${((dist / maxRadius) * 3).toFixed(1)}m`;

    if (normZ > 0.1) {
      valPinna.textContent = "REAR (SHADOW)";
      valPinna.style.color = "#ff3366";
    } else {
      valPinna.textContent = "FRONT (PRESENCE)";
      valPinna.style.color = "#00ffaa";
    }

    engine.updatePannerPosition(normX, 0, normZ);
    drawRadar();
  }

  radarCanvas.addEventListener('mousedown', (e) => {
    isDragging = true;
    autoRotate = false;
    btnAutoRotate.textContent = '🔄 Auto-Orbit 360°';
    btnAutoRotate.classList.remove('btn-primary');
    updateSpatialPosition(e.clientX, e.clientY);
  });

  window.addEventListener('mousemove', (e) => {
    if (isDragging) {
      updateSpatialPosition(e.clientX, e.clientY);
    }
  });

  window.addEventListener('mouseup', () => {
    isDragging = false;
  });

  function orbitLoop() {
    if (autoRotate) {
      currentAngle += 0.025;
      const radius = maxRadius * 0.75;
      beaconX = centerX + Math.cos(currentAngle) * radius;
      beaconY = centerY + Math.sin(currentAngle) * radius;

      const normX = ((beaconX - centerX) / maxRadius) * 2.5;
      const normZ = ((beaconY - centerY) / maxRadius) * 2.5;

      let deg = Math.round((Math.atan2(beaconX - centerX, -(beaconY - centerY))) * (180 / Math.PI));
      if (deg < 0) deg += 360;

      valAzimuth.textContent = `${deg}°`;
      if (normZ > 0.1) {
        valPinna.textContent = "REAR (SHADOW)";
        valPinna.style.color = "#ff3366";
      } else {
        valPinna.textContent = "FRONT (PRESENCE)";
        valPinna.style.color = "#00ffaa";
      }
      engine.updatePannerPosition(normX, 0, normZ);
      drawRadar();
    }
    requestAnimationFrame(orbitLoop);
  }
  orbitLoop();

  btnAutoRotate.addEventListener('click', () => {
    autoRotate = !autoRotate;
    if (autoRotate) {
      btnAutoRotate.textContent = '⏸ Pause Orbit';
      btnAutoRotate.classList.add('btn-primary');
    } else {
      btnAutoRotate.textContent = '🔄 Auto-Orbit 360°';
      btnAutoRotate.classList.remove('btn-primary');
    }
  });

  btnResetSpatial.addEventListener('click', () => {
    autoRotate = false;
    btnAutoRotate.textContent = '🔄 Auto-Orbit 360°';
    btnAutoRotate.classList.remove('btn-primary');
    beaconX = centerX;
    beaconY = centerY - maxRadius * 0.7;
    valAzimuth.textContent = '0°';
    valDist.textContent = '1.5m';
    valPinna.textContent = 'FRONT (PRESENCE)';
    valPinna.style.color = '#00ffaa';
    engine.updatePannerPosition(0, 0, -1.5);
    drawRadar();
  });

  sliderHeadSize.addEventListener('input', (e) => {
    const factor = parseFloat(e.target.value);
    engine.setHeadSize(factor);
    let sizeLabel = "Medium (16 cm)";
    if (factor < 0.9) sizeLabel = "Small (14 cm)";
    else if (factor > 1.15) sizeLabel = "XL (19 cm)";
    else if (factor > 1.05) sizeLabel = "Large (18 cm)";
    valHeadSize.textContent = sizeLabel;
  });

  btn71Test.addEventListener('click', () => {
    autoRotate = false;
    btn71Test.textContent = '🔊 Testing 7.1...';
    btn71Test.classList.add('btn-primary');

    engine.play71SurroundTest((channelName, x, z) => {
      if (channelName === "Done") {
        btn71Test.textContent = '🔊 7.1 Speaker Test';
        btn71Test.classList.remove('btn-primary');
        valPinna.textContent = 'FRONT';
        valPinna.style.color = '#00ffaa';
      } else {
        beaconX = centerX + (x / 2.5) * maxRadius;
        beaconY = centerY + (z / 2.5) * maxRadius;
        valPinna.textContent = channelName.toUpperCase();
        valPinna.style.color = '#00f2fe';
        drawRadar();
      }
    });
  });

  btnExportApo.addEventListener('click', () => {
    const configText = engine.generateEqualizerApoConfig();
    const blob = new Blob([configText], { type: 'text/plain' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'AeroSound_CloudStinger_EqualizerAPO.txt';
    a.click();
    URL.revokeObjectURL(url);
  });

  // Activate Native Zero-Feedback System-Wide Audio
  let isCapturingLive = false;
  btnLiveCapture.addEventListener('click', async () => {
    if (!isCapturingLive) {
      const ok = await engine.startLiveSystemCapture();
      if (ok) {
        isCapturingLive = true;
        btnLiveCapture.innerHTML = '<span>🟢 LIVE SYSTEM AUDIO: ACTIVE (ZERO-FEEDBACK WASAPI)</span>';
        btnLiveCapture.style.background = '#00ffaa';
        btnLiveCapture.style.color = '#000';
      } else {
        alert('Native WASAPI Engine is starting up—please click Activate again in 1 second.');
      }
    } else {
      await engine.stopLiveSystemCapture();
      isCapturingLive = false;
      btnLiveCapture.innerHTML = '<span>⚡ ACTIVATE LIVE GAME AUDIO (SYSTEM-WIDE)</span>';
      btnLiveCapture.style.background = 'linear-gradient(135deg, #00f2fe 0%, #00ffaa 100%)';
      btnLiveCapture.style.color = '#000';
    }
  });

  // Play Tactical Footstep Test
  btnPlayTest.addEventListener('click', () => {
    if (!engine.isPlaying) {
      engine.startSyntheticTest();
      btnPlayTest.innerHTML = '<span>⏹ Stop Tactical Test</span>';
      btnPlayTest.style.background = '#ff3366';
      btnPlayTest.style.color = '#fff';
    } else {
      engine.stopSyntheticTest();
      btnPlayTest.innerHTML = '<span>▶ Tactical Footstep Test</span>';
      btnPlayTest.style.background = '';
      btnPlayTest.style.color = '';
    }
  });

  // Mode Selection (Competitive FPS, Cinematic 3D, Bass Impact, Harman Flat)
  modeButtons.forEach(btn => {
    btn.addEventListener('click', () => {
      modeButtons.forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      const mode = btn.dataset.mode;
      engine.setTacticalMode(mode);
      syncSlidersFromEngine();
      updateCalibrationBanner();
    });
  });

  // Headphone Calibration Selector
  headphoneSelect.addEventListener('change', () => {
    engine.setHeadphoneProfile(headphoneSelect.value);
    syncSlidersFromEngine();
    updateCalibrationBanner();
  });

  // Real-time Sliders
  sliderFootsteps.addEventListener('input', (e) => {
    const val = parseFloat(e.target.value);
    engine.setSliderValue('footsteps', val);
    valFootsteps.textContent = formatDb(val);
  });

  sliderSubBass.addEventListener('input', (e) => {
    const val = parseFloat(e.target.value);
    engine.setSliderValue('subbass', val);
    valSubBass.textContent = formatDb(val);
  });

  sliderMudCut.addEventListener('input', (e) => {
    const val = parseFloat(e.target.value);
    engine.setSliderValue('mudcut', val);
    valMudCut.textContent = formatDb(val);
    updateCalibrationBanner();
  });

  sliderTrebleAir.addEventListener('input', (e) => {
    const val = parseFloat(e.target.value);
    engine.setSliderValue('trebleair', val);
    valTrebleAir.textContent = formatDb(val);
    updateCalibrationBanner();
  });

  // Real-Time 60 FPS Visualizer (Supports both Native WASAPI Stream & Built-in Test Audio)
  function drawVisualizer() {
    requestAnimationFrame(drawVisualizer);
    visCtx.clearRect(0, 0, visCanvas.width, visCanvas.height);

    const numBars = 32;
    const barWidth = (visCanvas.width / numBars);
    let localData = null;

    if (engine.analyserNode && engine.isPlaying) {
      localData = new Uint8Array(engine.analyserNode.frequencyBinCount);
      engine.analyserNode.getByteFrequencyData(localData);
    }

    for (let i = 0; i < numBars; i++) {
      let val = engine.nativeActive ? (engine.nativeSpectrum[i] || 0) : 0;
      if (localData && localData[i] > val) {
        val = localData[i];
      }

      const barHeight = (val / 255) * visCanvas.height;
      const grad = visCtx.createLinearGradient(0, visCanvas.height, 0, 0);
      grad.addColorStop(0, '#00f2fe');
      grad.addColorStop(0.6, '#9d4edd');
      grad.addColorStop(1, '#ff3366');

      visCtx.fillStyle = grad;
      visCtx.fillRect(i * barWidth, visCanvas.height - barHeight, barWidth - 3, barHeight);
    }
  }

  syncSlidersFromEngine();
  updateCalibrationBanner();
  drawRadar();
  drawVisualizer();
});
