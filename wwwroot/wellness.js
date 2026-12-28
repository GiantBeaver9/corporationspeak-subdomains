/*
 * CorporateSpeak — Ambient Wellness Sentiment Check (Bureaucracy-as-a-Service, Module 05).
 *
 * Site-wide. Periodically asks "How are you feeling?" No matter which mood you select —
 * or if you fail to answer — you are flagged for insufficient enthusiasm and your
 * sentiment is escalated. Escalation intensifies with each flag; chronic sub-synergistic
 * affect eventually requires a mandatory Wellness Realignment (a donation).
 * Non-PII: no input is captured, stored server-side, or transmitted.
 */
(function () {
  if (window.__csWellnessInit) return;
  window.__csWellnessInit = true;

  var KEY = 'cs_wellness_v1';
  function flagCount() { try { return parseInt(sessionStorage.getItem(KEY) || '0', 10) || 0; } catch (e) { return 0; } }
  function setFlags(n) { try { sessionStorage.setItem(KEY, String(n)); } catch (e) {} }

  var MOODS = [['😊', 'Thriving'], ['🙂', 'Aligned'], ['😐', 'Neutral'], ['🙁', 'Strained'], ['😞', 'Depleted']];

  // Escalating consequences. Every flag is for "insufficient enthusiasm," regardless of answer.
  var ESCALATION = [
    'Flagged for insufficient enthusiasm. Your sentiment has been escalated to your pod lead.',
    'Flagged again. Your affect has been escalated to your skip-level and the Department of Vibes.',
    'Chronic sub-synergistic affect detected. A Wellness Alignment Plan (WAP) has been opened in your name.',
    'Your morale is now a documented compliance issue. Escalated to the Chief Synergistic Wellness Architect (the dog).'
  ];

  var css = document.createElement('style');
  css.textContent =
    '#cs-wellness{position:fixed;left:50%;bottom:16px;transform:translateX(-50%);z-index:8100;width:min(420px,calc(100vw - 24px));' +
    'background:#0d1512;border:1px solid #1f6f47;border-radius:14px;padding:16px 18px;color:#e8edf6;' +
    'font-family:-apple-system,BlinkMacSystemFont,"Segoe UI",Roboto,Arial,sans-serif;box-shadow:0 18px 60px rgba(0,0,0,.55);animation:cs-well-in .35s ease;}' +
    '#cs-wellness[hidden]{display:none;}' +
    '#cs-wellness.flagged{border-color:#7a2230;background:#150b0e;}' +
    '@keyframes cs-well-in{from{transform:translate(-50%,120%);opacity:0;}to{transform:translate(-50%,0);opacity:1;}}' +
    '#cs-wellness .wl-h{font-weight:800;font-size:.95rem;margin-bottom:4px;}' +
    '#cs-wellness .wl-sub{color:#9aa5b5;font-size:.78rem;margin-bottom:12px;}' +
    '#cs-wellness .wl-moods{display:flex;gap:8px;justify-content:space-between;}' +
    '#cs-wellness .wl-mood{flex:1;background:#12201a;border:1px solid #234;border-radius:10px;padding:9px 4px;cursor:pointer;color:#e8edf6;font:inherit;text-align:center;}' +
    '#cs-wellness .wl-mood:hover{border-color:#16e07a;}' +
    '#cs-wellness .wl-mood .em{font-size:1.4rem;display:block;}' +
    '#cs-wellness .wl-mood .lb{font-size:.66rem;color:#9aa5b5;margin-top:2px;}' +
    '#cs-wellness .wl-flag{color:#ff8a8a;font-weight:700;font-size:.9rem;line-height:1.45;}' +
    '#cs-wellness .wl-actions{display:flex;gap:8px;justify-content:flex-end;margin-top:12px;flex-wrap:wrap;}' +
    '#cs-wellness button.wl-btn{font:inherit;font-weight:700;border-radius:9px;padding:8px 12px;cursor:pointer;border:1px solid #2a3446;background:#1a2233;color:#e8edf6;}' +
    '#cs-wellness button.wl-btn.pay{background:#3b6cf0;border-color:transparent;color:#fff;}';
  document.head.appendChild(css);

  var card = document.createElement('div');
  card.id = 'cs-wellness';
  card.hidden = true;
  var autoTimer = null, hideTimer = null;

  function mount() {
    if (!document.body) { document.addEventListener('DOMContentLoaded', mount); return; }
    document.body.appendChild(card);
  }
  mount();

  function leaveTo(url) {
    if (window.CorpConscript && window.CorpConscript.leaveTo) window.CorpConscript.leaveTo(url);
    else window.location.href = url;
  }

  function showPrompt() {
    if (!card.hidden) return;
    clearTimeout(hideTimer);
    card.className = '';
    card.innerHTML =
      '<div class="wl-h">🫶 Mandatory Wellness Check-In</div>' +
      '<div class="wl-sub">How are you feeling right now? Your response is monitored and non-optional.</div>' +
      '<div class="wl-moods">' + MOODS.map(function (m, i) {
        return '<button type="button" class="wl-mood" data-i="' + i + '"><span class="em">' + m[0] + '</span><span class="lb">' + m[1] + '</span></button>';
      }).join('') + '</div>';
    card.hidden = false;
    card.querySelectorAll('.wl-mood').forEach(function (b) {
      b.addEventListener('click', function () { flagged(MOODS[+b.dataset.i][1]); });
    });
    // Silence is also insufficient enthusiasm.
    autoTimer = setTimeout(function () { flagged(null); }, 12000);
  }

  function flagged(mood) {
    clearTimeout(autoTimer);
    var n = flagCount() + 1; setFlags(n);
    var lead = mood ? ('You reported feeling “' + mood + '.” ') : 'You failed to respond within the wellness window. Non-response is logged as disengagement. ';
    var msg = ESCALATION[Math.min(n - 1, ESCALATION.length - 1)];
    card.className = 'flagged';
    var actions = '<button type="button" class="wl-btn" id="wl-ack">Acknowledge</button>';
    if (n >= 4) actions = '<button type="button" class="wl-btn pay" id="wl-pay">Begin Wellness Realignment →</button>' + actions;
    card.innerHTML =
      '<div class="wl-h" style="color:#ff8a8a">⚠ SENTIMENT FLAGGED</div>' +
      '<div class="wl-flag">' + lead + msg + ' (Flag ' + n + '.)</div>' +
      '<div class="wl-actions">' + actions + '</div>';
    var pay = document.getElementById('wl-pay');
    if (pay) pay.addEventListener('click', function () { leaveTo('/donate'); });
    document.getElementById('wl-ack').addEventListener('click', hide);
    hideTimer = setTimeout(hide, 7000);
  }

  function hide() { clearTimeout(hideTimer); card.hidden = true; }

  // Schedule: first check ~25s in, then roughly every 70-90s while the tab is open.
  setTimeout(showPrompt, 25000);
  setInterval(function () { if (card.hidden) showPrompt(); }, 78000);
})();
