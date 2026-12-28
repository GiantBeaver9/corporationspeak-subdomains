/*
 * CorporateSpeak — Idle Liability Meter (Bureaucracy-as-a-Service, Module 01).
 *
 * Site-wide. Uses only non-PII, client-side signals (idle time, tab defections, window
 * blur) — nothing is captured, stored server-side, or transmitted. Hesitation is billed
 * at $4.00/min against your "future equity"; a mandatory PRODUCTIVITY REPORT is filed to
 * the user once per minute; the running liability can be "settled" via /donate.
 */
(function () {
  if (window.__csBillingInit) return;
  window.__csBillingInit = true;

  var KEY = 'cs_billing_v1';
  var IDLE_MS = 8000;          // no activity for this long => "hesitating"
  var IDLE_RATE = 4.00;        // $/minute of idle time
  var TAB_FEE = 2.00;          // $ per tab defection (leaving the tab)
  var LEAVE_FEE = 0.25;        // $ per time the pointer abandons the window

  function now() { return Date.now(); }
  function load() {
    try { var s = JSON.parse(sessionStorage.getItem(KEY)); if (s && s.start) return s; } catch (e) {}
    return { start: now(), billed: 0, idleSec: 0, tabSwitches: 0, mouseLeaves: 0, lastReportMin: 0 };
  }
  function save() { try { sessionStorage.setItem(KEY, JSON.stringify(st)); } catch (e) {} }
  var st = load();

  var lastActivity = now();
  ['mousemove', 'mousedown', 'keydown', 'scroll', 'touchstart', 'wheel'].forEach(function (ev) {
    window.addEventListener(ev, function () { lastActivity = now(); }, { passive: true });
  });
  document.addEventListener('visibilitychange', function () {
    if (document.visibilityState === 'hidden') { st.tabSwitches++; st.billed += TAB_FEE; save(); refreshHud(); }
  });
  window.addEventListener('blur', function () { st.mouseLeaves++; st.billed += LEAVE_FEE; save(); refreshHud(); });

  // ---- Injected UI ----
  var css = document.createElement('style');
  css.textContent =
    '#cs-bill-hud{position:fixed;right:16px;bottom:42px;z-index:8000;background:#12060a;border:1px solid #7a2230;' +
    'color:#ff9a9a;font:700 13px/1.15 -apple-system,BlinkMacSystemFont,"Segoe UI",Roboto,Arial,sans-serif;' +
    'padding:9px 13px;border-radius:999px;cursor:pointer;box-shadow:0 8px 30px rgba(0,0,0,.5);display:flex;gap:8px;align-items:center;}' +
    '#cs-bill-hud .amt{color:#ff5a5a;font-variant-numeric:tabular-nums;}' +
    '#cs-bill-hud .idle{color:#ffcf6b;}' +
    '#cs-bill-modal{position:fixed;inset:0;z-index:8500;background:rgba(3,7,16,.86);display:grid;place-items:center;padding:20px;' +
    'font-family:-apple-system,BlinkMacSystemFont,"Segoe UI",Roboto,Arial,sans-serif;}' +
    '#cs-bill-modal[hidden]{display:none;}' +
    '#cs-bill-modal .box{width:min(520px,100%);background:#10141c;border:1px solid #2a3446;border-radius:14px;padding:24px;color:#e8edf6;box-shadow:0 30px 90px rgba(0,0,0,.6);}' +
    '#cs-bill-modal h3{margin:0 0 14px;color:#ff8a8a;font-size:1.15rem;text-align:center;}' +
    '.cs-bill-rows{margin:0 0 14px;}' +
    '.cs-bill-row{display:flex;justify-content:space-between;gap:12px;padding:9px 0;border-bottom:1px dashed #2a3446;font-size:.9rem;}' +
    '.cs-bill-row:last-child{border-bottom:none;}' +
    '.cs-bill-row .k{color:#9aa5b5;}' +
    '.cs-bill-row .v{font-weight:800;font-variant-numeric:tabular-nums;}' +
    '.cs-bill-row .v.bad{color:#ff5a5a;}' +
    '.cs-bill-note{color:#8b95a6;font-size:.8rem;text-align:center;margin:0 0 16px;line-height:1.5;}' +
    '.cs-bill-actions{display:flex;gap:10px;justify-content:center;flex-wrap:wrap;}' +
    '#cs-bill-modal button{font:inherit;font-weight:700;border-radius:10px;padding:11px 16px;cursor:pointer;border:1px solid #2a3446;background:#1a2233;color:#e8edf6;}' +
    '#cs-bill-modal button.pay{background:#3b6cf0;border-color:transparent;color:#fff;}';
  document.head.appendChild(css);

  var hud = document.createElement('div');
  hud.id = 'cs-bill-hud';
  hud.title = 'Idle Liability Meter — click for your productivity report';
  hud.innerHTML = '<span>⏱ Idle liability:</span> <span class="amt" id="cs-bill-amt">$0.00</span>';
  var modal = document.createElement('div');
  modal.id = 'cs-bill-modal';
  modal.hidden = true;

  function mount() {
    if (!document.body) { document.addEventListener('DOMContentLoaded', mount); return; }
    document.body.appendChild(hud);
    document.body.appendChild(modal);
    hud.addEventListener('click', function () { showReport(false); });
  }
  mount();

  function money(n) { return '$' + n.toFixed(2); }
  function clock(sec) { var m = Math.floor(sec / 60), s = Math.floor(sec % 60); return m + ':' + (s < 10 ? '0' : '') + s; }
  function focusScore() {
    return 100 - st.tabSwitches * 7 - Math.floor(st.idleSec / 60) * 4 - st.mouseLeaves;
  }
  function leaveTo(url) {
    if (window.CorpConscript && window.CorpConscript.leaveTo) window.CorpConscript.leaveTo(url);
    else window.location.href = url;
  }

  function showReport(mandatory) {
    var mins = Math.floor((now() - st.start) / 60000);
    var fs = focusScore();
    modal.innerHTML =
      '<div class="box" role="alertdialog" aria-modal="true">' +
      '<h3>⏱ MINUTE ' + Math.max(1, mins) + ' PRODUCTIVITY REPORT</h3>' +
      '<div class="cs-bill-rows">' +
      row('Time on platform', clock((now() - st.start) / 1000)) +
      row('Hesitation (idle) time', clock(st.idleSec), st.idleSec > 0) +
      row('Tab defections', String(st.tabSwitches), st.tabSwitches > 0) +
      row('Window abandonments', String(st.mouseLeaves), st.mouseLeaves > 0) +
      row('Focus score', fs + (fs < 60 ? ' — REMEDIAL ALIGNMENT REQUIRED' : ''), fs < 60) +
      row('Accrued liability', money(st.billed), st.billed > 0) +
      '</div>' +
      '<p class="cs-bill-note">This report is mandatory and has been filed with your pod lead. Your liability accrues against future equity and is non-dischargeable.</p>' +
      '<div class="cs-bill-actions">' +
      '<button type="button" id="cs-bill-ack">Acknowledge and resume producing</button>' +
      '<button type="button" class="pay" id="cs-bill-settle">Settle balance (' + money(st.billed) + ') →</button>' +
      '</div></div>';
    modal.hidden = false;
    document.getElementById('cs-bill-ack').addEventListener('click', function () { modal.hidden = true; });
    document.getElementById('cs-bill-settle').addEventListener('click', function () { leaveTo('/donate'); });
  }
  function row(k, v, bad) {
    return '<div class="cs-bill-row"><span class="k">' + k + '</span><span class="v' + (bad ? ' bad' : '') + '">' + v + '</span></div>';
  }

  function refreshHud(idle) {
    var amt = document.getElementById('cs-bill-amt');
    if (!amt) return;
    amt.textContent = money(st.billed);
    hud.querySelector('span').innerHTML = idle ? '<span class="idle">⏱ Hesitating — billing:</span>' : '⏱ Idle liability:';
  }

  // ---- Per-second tick: accrue idle liability, update HUD, file the minute report ----
  setInterval(function () {
    var idle = (now() - lastActivity) > IDLE_MS;
    if (idle) { st.idleSec++; st.billed += IDLE_RATE / 60; }
    refreshHud(idle);
    var mins = Math.floor((now() - st.start) / 60000);
    if (mins > st.lastReportMin) { st.lastReportMin = mins; save(); if (modal.hidden) showReport(true); }
    save();
  }, 1000);
})();
