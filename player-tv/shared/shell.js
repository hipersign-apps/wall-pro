/*
 * Hipersign Sign Pro player for Samsung (Tizen SSSP) and LG (webOS Signage) professional displays. 18 Dec 2026, Sign Pro R2.
 *
 * The app is a thin shell: it shows the controller's player page (/signage) full screen in a frame, exactly as the
 * Android and Windows players do, and does for the page what only the display's own system can do, when the page asks
 * by message: model and firmware, a real screenshot, panel on/off (screen hours), volume, reboot (restart and update).
 *
 * First start: the address screen (remote control: type the address, OK). It can be opened again by pressing the
 * remote's "5" key five times. The address is kept in the display's storage.
 *
 * NOT YET TESTED ON A REAL DISPLAY: the Samsung b2bapis and LG SCAP calls below follow the vendors' documentation
 * and are all guarded, so a missing call only loses that feature. Test on a QB/QM (Tizen 4+) and an LG webOS 4+ display.
 */
(function () {
  'use strict';
  var VER = '0.9.0';                          // replaced by build.sh
  var PLATFORM = window.HS_PLATFORM || 'tizen'; // set in index.html: 'tizen' or 'webos'
  var KEY = 'hs.server';
  var frame = document.getElementById('player'), setup = document.getElementById('setup'), input = document.getElementById('addr'), msg = document.getElementById('msg');
  var info = { app: VER, os: PLATFORM === 'tizen' ? 'Tizen' : PLATFORM === 'brightsign' ? 'BrightSignOS' : 'webOS' };
  var origin = '', bsPort = null;

  function log(t) { try { frame.contentWindow.postMessage({ hipersign: 1, type: 'log', text: t }, origin || '*'); } catch (e) { } }

  // ---------- The display's own system ----------
  var P = {
    tizen: {
      init: function () {
        try { tizen.tvinputdevice.registerKeyBatch(['0', '5', 'VolumeUp', 'VolumeDown', 'VolumeMute']); } catch (e) { }
        try { info.model = webapis.productinfo.getRealModel(); } catch (e) { }
        try { info.firmware = webapis.productinfo.getFirmware(); } catch (e) { }
        try { info.serial = b2bapis.b2bcontrol.getSerialNumber(); } catch (e) { }
        try { info.device = 'Samsung ' + (info.model || 'display'); } catch (e) { }
        // Never let the display go to its own screen saver or power saving while playing.
        try { webapis.appcommon.setScreenSaver(webapis.appcommon.AppCommonScreenSaverState.SCREEN_SAVER_OFF); } catch (e) { }
      },
      shot: function (done) {
        try { b2bapis.b2bcontrol.captureScreen(function (path) {
          // The picture is saved on the display; read it back as JPEG data.
          try { tizen.filesystem.resolve(path, function (f) { f.openStream('r', function (st) { var b = st.readBase64(f.fileSize); st.close(); done('data:image/jpeg;base64,' + b); }, function () { done(''); }); }, function () { done(''); }, 'r'); } catch (e) { done(''); }
        }, function () { done(''); }); } catch (e) { done(''); }
      },
      panel: function (on) { try { b2bapis.b2bcontrol.setPanelMute(on ? 'OFF' : 'ON', function () { }, function () { }); } catch (e) { } },
      volume: function (v) { try { tizen.tvaudiocontrol.setVolume(Math.max(0, Math.min(100, v))); } catch (e) { } },
      reboot: function () { try { b2bapis.b2bcontrol.rebootDevice(function () { }, function () { location.reload(); }); } catch (e) { location.reload(); } }
    },
    webos: {
      init: function () {
        try { new DeviceInfo().getPlatformInfo(function (r) { info.model = r.modelName; info.firmware = r.firmwareVersion; info.serial = r.serialNumber; info.device = 'LG ' + (r.modelName || 'display'); }, function () { }); } catch (e) { }
        try { new Power().setDisplayMode(function () { }, function () { }, { displayMode: Power.DisplayMode.DISPLAY_ON }); } catch (e) { }
      },
      shot: function (done) {
        try { new Signage().captureScreen(function (r) { done(r && r.data ? 'data:image/jpeg;base64,' + r.data : ''); }, function () { done(''); }, { save: false, imgResolution: Signage.ImgResolution.HD }); } catch (e) { done(''); }
      },
      panel: function (on) { try { new Power().setDisplayMode(function () { }, function () { }, { displayMode: on ? Power.DisplayMode.DISPLAY_ON : Power.DisplayMode.DISPLAY_OFF }); } catch (e) { } },
      volume: function (v) { try { new Sound().setVolumeLevel(function () { }, function () { }, { level: Math.max(0, Math.min(100, v)), volOsdEnabled: false }); } catch (e) { } },
      reboot: function () { try { new Power().executePowerCommand(function () { }, function () { location.reload(); }, { powerCommand: Power.PowerCommand.REBOOT }); } catch (e) { location.reload(); } }
    },
    // 18 Dec 2026 (R4): BrightSign players (Series 4 and 5, BrightSignOS 8+). autorun.brs opens this page in an
    // roHtmlWidget with Node.js on; the player's own JavaScript modules give the model, screenshots and the display's
    // power; reboot and volume go to autorun.brs through BSMessagePort.
    brightsign: {
      init: function () {
        try { var di = new (require('@brightsign/deviceinfo'))(); info.model = di.model; info.firmware = di.osVersion; info.serial = di.serialNumber; info.device = 'BrightSign ' + (di.model || 'player'); } catch (e) { info.device = 'BrightSign player'; }
        try { bsPort = new BSMessagePort(); } catch (e) { }
        try { var s = /[?&]server=([^&]+)/.exec(location.search); if (s && !server()) localStorage.setItem(KEY, normalise(decodeURIComponent(s[1]))); } catch (e) { }   // hipersign.txt on the card
      },
      shot: function (done) {
        try { var SS = require('@brightsign/screenshot'); new SS().asyncScreenShot({ filename: '/storage/sd/hs-shot.jpg', width: 960, height: 540, quality: 70 }).then(function () {
          var b = require('fs').readFileSync('/storage/sd/hs-shot.jpg'); done('data:image/jpeg;base64,' + b.toString('base64')); }).catch(function () { done(''); }); } catch (e) { done(''); }
      },
      panel: function (on) { try { var VO = require('@brightsign/videooutput'); new VO('hdmi', 1).setPowerSaveMode(!on); } catch (e) { } try { bsPort.PostBSMessage({ hs: 'panel', on: on ? 1 : 0 }); } catch (e) { } },
      volume: function (v) { try { bsPort.PostBSMessage({ hs: 'volume', v: Math.max(0, Math.min(100, v)) }); } catch (e) { } },
      reboot: function () { try { bsPort.PostBSMessage({ hs: 'reboot' }); } catch (e) { location.reload(); } }
    }
  }[PLATFORM];

  // ---------- The controller's address: the same rule as every Hipersign player ----------
  function normalise(a) {
    a = String(a || '').trim().replace(/\/+$/, ''); if (!a) return '';
    if (/^https?:\/\//i.test(a)) return a;
    var host = a.split(':')[0], port = a.indexOf(':') > 0 ? a.split(':')[1] : '';
    if (/^(\d{1,3}\.){3}\d{1,3}$|^localhost$|\.local$|^[A-Za-z0-9-]+$/.test(host)) return 'http://' + host + ':' + (port || '8080');
    return 'https://' + host + (port && port !== '443' ? ':' + port : '');
  }
  function server() { try { return localStorage.getItem(KEY) || ''; } catch (e) { return ''; } }
  function play() {
    var s = server(); if (!s) return ask();
    origin = s.replace(/^(https?:\/\/[^/]+).*$/, '$1');
    setup.style.display = 'none'; frame.style.display = 'block';
    frame.src = s + '/signage?platform=' + encodeURIComponent((PLATFORM === 'tizen' ? 'Samsung ' : PLATFORM === 'brightsign' ? 'BrightSign ' : 'LG ') + (info.model || (PLATFORM === 'brightsign' ? 'player' : 'display'))) + '&app=' + PLATFORM + '&ver=' + VER +
      (info.model ? '&model=' + encodeURIComponent(info.model) : '');
  }
  function ask(text) {
    frame.style.display = 'none'; frame.src = 'about:blank'; setup.style.display = 'flex';
    input.value = server().replace(/^https:\/\//, '').replace(/^http:\/\/(.*):8080$/, '$1'); msg.textContent = text || ''; input.focus();
  }
  document.getElementById('save').onclick = function () {
    var u = normalise(input.value); if (!u) { msg.textContent = 'Type the controller\'s address.'; return; }
    msg.textContent = 'Checking ' + u + ' …';
    var x = new XMLHttpRequest(); x.open('GET', u + '/signage/api/time'); x.timeout = 10000;
    x.onload = function () { if (x.status === 200) { try { localStorage.setItem(KEY, u); } catch (e) { } play(); } else msg.textContent = 'That address answers, but it is not a Hipersign controller (' + x.status + ').'; };
    x.onerror = x.ontimeout = function () { msg.textContent = 'No answer from ' + u + '. Check the address and the network.'; };
    x.send();
  };
  input.addEventListener('keydown', function (e) { if (e.keyCode === 13) document.getElementById('save').click(); });

  // ---------- Messages from the player page ----------
  window.addEventListener('message', function (e) {
    var d = e.data; if (!d || d.hipersign !== 1 || e.source !== frame.contentWindow || (origin && e.origin !== origin)) return;
    var reply = function (m) { m.hipersign = 1; try { frame.contentWindow.postMessage(m, origin); } catch (x) { } };
    if (d.type === 'hello') reply({ type: 'info', info: info });
    else if (d.type === 'shot') P.shot(function (j) { reply({ type: 'shot', jpeg: j }); });
    else if (d.type === 'panel') P.panel(!!d.on);
    else if (d.type === 'volume') P.volume(+d.v || 0);
    else if (d.type === 'restart') location.reload();
    // A new app version: the display's launcher (Samsung URL Launcher, LG server mode) loads it at the next start.
    else if (d.type === 'update') P.reboot();
  });

  // ---------- Remote keys: "5" five times opens the address screen ----------
  var fives = [], back = 0;
  document.addEventListener('keydown', function (e) {
    if (e.keyCode === 53 || e.keyCode === 101) { var t = Date.now(); fives = fives.filter(function (x) { return t - x < 4000; }); fives.push(t); if (fives.length >= 5) { fives = []; ask('Change the controller, or press OK to keep it.'); } }
    if (e.keyCode === 10009 || e.keyCode === 461) { e.preventDefault(); if (setup.style.display !== 'none' && server()) play(); }   // Back (Samsung, LG)
  });

  // A frame that does not load (controller down) keeps trying; the page itself plays offline from its cache once loaded.
  setInterval(function () { if (frame.style.display === 'block') { try { frame.contentWindow.postMessage({ hipersign: 1, type: 'info', info: info }, origin); } catch (e) { } } }, 60000);
  P.init(); setTimeout(play, 800);
})();
