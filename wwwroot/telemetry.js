/*
 * CorporateSpeak — Enterprise Surveillance Toasts & Maximum Bloat Suite
 * (Bureaucracy-as-a-Service, Module 06).
 *
 * Site-wide. Fires ominous corporate "Your information has been recorded" toasts
 * at a random interval between 1 and 20 seconds, alongside a persistent cookie
 * consent banner, a useless "SynergyAI Copilot (99+)" widget, and a live fake
 * enterprise bloat telemetry bar.
 *
 * 100% satirical client-side theater — zero PII is captured, stored server-side,
 * or transmitted anywhere.
 */
(function () {
  if (window.__csTelemetryInit) return;
  window.__csTelemetryInit = true;

  var RECORD_COUNT_KEY = 'cs_telemetry_recorded_v1';
  var recorded = 0;
  try { recorded = parseInt(sessionStorage.getItem(RECORD_COUNT_KEY) || '0', 10) || 0; } catch (e) {}

  var mousePx = 0, lastX = null, lastY = null, clicks = 0, keys = 0, scrolls = 0;
  window.addEventListener('mousemove', function (e) {
    if (lastX !== null) mousePx += Math.round(Math.hypot(e.clientX - lastX, e.clientY - lastY));
    lastX = e.clientX; lastY = e.clientY;
  }, { passive: true });
  window.addEventListener('click', function () { clicks++; }, { passive: true });
  window.addEventListener('keydown', function () { keys++; }, { passive: true });
  window.addEventListener('scroll', function () { scrolls++; }, { passive: true });

  var HEADS = [
    'DATA RECORDED',
    'TELEMETRY CAPTURED',
    'COMPLIANCE LOGGED',
    'BEHAVIOR INDEXED',
    'PRIVACY SYNERGY',
    'HR AUDIT EVENT',
    'ENTERPRISE BEACON',
    'SYNERGY PIXEL FIRED'
  ];

  function fakeHash() {
    return Math.floor(Math.random() * 0xFFFFFF).toString(16).toUpperCase().padStart(6, '0');
  }

  function randomLocalPort(allow3000Bias) {
    if (allow3000Bias && Math.random() < 0.25) return 3000;
    return Math.floor(Math.random() * 65535) + 1;
  }

  var LOCAL_PATHS = ['/', '/audit', '/synergy', '/admin', '/graphql', '/payroll', '/api/v1/nothing', '/dashboard', '/debug'];
  var RANDOM_DESTS = [
    { href: '/greg', label: '🪨 Greg' },
    { href: '/nothing', label: '⭕ Nothing' },
    { href: '/faas', label: '📆 Friday aaS' },
    { href: '/cancel', label: '🪤 Cancel' },
    { href: '/oracle', label: '🔮 Oracle' },
    { href: '/hold', label: '☎️ Hold' },
    { href: '/glossary', label: '📖 Glossary' },
    { href: '/donate', label: '💸 Invest' },
    { href: '/sync', label: '⚡ Synergy' },
    { href: '/mfc', label: '🎉 Mandatory Fun' },
    { href: '/jiraautomation', label: '⚙️ Agile DDoS' },
    { href: '/reject', label: '🚫 Reject' }
  ];

  function randomLocalUrl(allow3000Bias) {
    var port = randomLocalPort(allow3000Bias);
    var p = LOCAL_PATHS[Math.floor(Math.random() * LOCAL_PATHS.length)];
    return { port: port, url: 'http://localhost:' + port + p };
  }

  function buildMessage() {
    var vw = window.innerWidth, vh = window.innerHeight;
    var tz = 'UTC';
    try { tz = Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC'; } catch (e) {}
    var dark = window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches ? 'Dark Mode' : 'Light Mode';
    var pool = [
      'Your information has been recorded. Retention period: forever plus 90 business days.',
      'Your information has been recorded and syndicated to 1,429 vetted strategic partners.',
      'Your cursor travel (' + mousePx.toLocaleString() + 'px) has been recorded and forwarded to Middle Management.',
      'Your viewport dimensions (' + vw + '×' + vh + ') have been recorded for executive optics calibration.',
      'Your timezone (' + tz + ') has been recorded and cross-referenced against mandatory standup hours.',
      'Your preference for ' + dark + ' has been recorded and flagged for culture-fit review.',
      'Your scroll activity (' + scrolls + ' events) has been recorded in your permanent HR dossier.',
      'Your click cadence (' + clicks + ' clicks) has been recorded and benchmarked against Q4 OKRs.',
      'Your keystroke rhythm (' + keys + ' keys) has been recorded and shared with Legal.',
      'Your information has been recorded, serialized to XML, printed, scanned, and archived.',
      'Your hesitation while reading this alert has been recorded as an unaligned micro-behavior.',
      'Your information has been recorded. Again. Just to be thorough.',
      'Your silence has been recorded as legally binding consent to further recording.',
      'Your tab presence has been recorded and replicated across 14 imaginary data lakes.',
      'Your estimated blink rate has been recorded under Employee Telemetry Policy §9.4(c).',
      'Your lack of visible enthusiasm has been recorded and cc’d to your skip-level.',
      'Your browser entropy has been recorded and monetized for $0.00004 in synergy credits.',
      'Your information has been recorded. Do not attempt to un-record your information.',
      'Your ongoing existence on this page has been recorded by 47 redundant microservices.',
      'Your device orientation has been recorded and scheduled for a Q3 retrospective.',
      'Your information has been recorded. Thank you for fueling our zero-value data warehouse.',
      'Your attempt to ignore these toasts has been recorded. Compliance score adjusted accordingly.'
    ];
    return pool[Math.floor(Math.random() * pool.length)];
  }

  // ---- Styles ----
  var css = document.createElement('style');
  css.textContent =
    '#cs-tel-stack{position:fixed;top:54px;right:14px;z-index:8200;display:flex;flex-direction:column;gap:8px;width:min(340px,calc(100vw - 28px));pointer-events:none;font-family:-apple-system,BlinkMacSystemFont,"Segoe UI",Roboto,Arial,sans-serif;}' +
    '.cs-tel-toast{pointer-events:auto;background:#11141d;color:#eef2fb;border:1px solid #39445f;border-left:4px solid #f04438;border-radius:10px;padding:10px 12px;box-shadow:0 12px 32px rgba(0,0,0,.55);cursor:pointer;animation:cs-tel-in .25s ease;font-size:12.5px;line-height:1.38;}' +
    '.cs-tel-toast.out{opacity:0;transform:translateX(26px);transition:opacity .25s,transform .25s;}' +
    '.cs-tel-head{display:flex;justify-content:space-between;align-items:center;gap:8px;font-size:10px;font-weight:800;letter-spacing:.1em;color:#ff8a8a;margin-bottom:3px;font-family:ui-monospace,Menlo,monospace;}' +
    '.cs-tel-dot{display:inline-block;width:7px;height:7px;border-radius:50%;background:#f04438;margin-right:5px;animation:cs-tel-pulse 1.1s infinite;}' +
    '.cs-tel-meta{margin-top:5px;font-size:10px;color:#8996b0;font-family:ui-monospace,Menlo,monospace;}' +
    '.cs-tel-meta a{color:#7dd3fc;text-decoration:underline;}' +
    '#cs-links-strip{background:#0f131b;border:1px solid #2c364d;border-radius:10px;padding:7px 10px;box-shadow:0 6px 20px rgba(0,0,0,.45);display:flex;flex-wrap:wrap;gap:6px;align-items:center;font:600 11px/1.2 ui-monospace,Menlo,monospace;}' +
    '#cs-links-strip a{color:#93c5fd;text-decoration:none;background:#182032;border:1px solid #2a3754;border-radius:6px;padding:4px 7px;white-space:nowrap;}' +
    '#cs-links-strip a:hover{border-color:#60a5fa;color:#fff;}' +
    '#cs-links-strip a.is-loc{color:#fcd34d;border-color:#5c4516;background:#241c0c;}' +
    '@keyframes cs-tel-in{from{opacity:0;transform:translateX(30px);}to{opacity:1;transform:none;}}' +
    '@keyframes cs-tel-pulse{0%,100%{opacity:1;}50%{opacity:.25;}}' +

    /* Bottom-left bloated enterprise tray */
    '#cs-bloat-tray{position:fixed;left:14px;bottom:14px;z-index:8050;display:flex;flex-direction:column;align-items:flex-start;gap:8px;max-width:min(350px,calc(100vw - 28px));font-family:-apple-system,BlinkMacSystemFont,"Segoe UI",Roboto,Arial,sans-serif;}' +
    '#cs-bloat-pill{background:#0f131b;border:1px solid #2c364d;color:#b8c4db;border-radius:999px;padding:6px 12px;font:600 11px/1.2 ui-monospace,Menlo,monospace;box-shadow:0 6px 20px rgba(0,0,0,.45);display:flex;align-items:center;gap:8px;flex-wrap:wrap;}' +
    '#cs-bloat-pill b{color:#ff8a8a;}' +
    '#cs-cookie-box{background:#121722;border:1px solid #35425e;color:#e8edf6;border-radius:12px;padding:12px 14px;box-shadow:0 12px 36px rgba(0,0,0,.55);font-size:12px;line-height:1.4;}' +
    '#cs-cookie-box[hidden]{display:none;}' +
    '#cs-cookie-box strong{display:block;font-size:12.5px;margin-bottom:4px;color:#ffd27d;}' +
    '#cs-cookie-box .ck-btns{display:flex;gap:6px;margin-top:9px;flex-wrap:wrap;}' +
    '#cs-cookie-box button{font:700 11.5px/1 inherit;padding:7px 10px;border-radius:8px;cursor:pointer;border:1px solid #35425e;background:#1c2538;color:#dbe4f3;}' +
    '#cs-cookie-box button.accept{background:#d92b20;border-color:#d92b20;color:#fff;}' +

    /* Floating SynergyAI Copilot button + popup */
    '#cs-copilot-btn{background:linear-gradient(135deg,#2563eb,#7c3aed);color:#fff;border:0;border-radius:999px;padding:9px 14px;font:800 12.5px/1 inherit;cursor:pointer;box-shadow:0 10px 26px rgba(37,99,235,.45);display:inline-flex;align-items:center;gap:7px;position:relative;}' +
    '#cs-copilot-badge{background:#ef4444;color:#fff;font:800 10px/1 ui-monospace,Menlo,monospace;padding:3px 6px;border-radius:999px;border:2px solid #0f131b;}' +
    '#cs-copilot-pop{width:min(320px,calc(100vw - 28px));background:#111622;border:1px solid #394869;border-radius:14px;overflow:hidden;box-shadow:0 18px 48px rgba(0,0,0,.6);color:#eef2fb;}' +
    '#cs-copilot-pop[hidden]{display:none;}' +
    '#cs-copilot-pop .cp-hd{background:linear-gradient(135deg,#1d4ed8,#6d28d9);padding:10px 12px;display:flex;justify-content:space-between;align-items:center;font-weight:800;font-size:12.5px;}' +
    '#cs-copilot-pop .cp-hd button{background:rgba(255,255,255,.18);color:#fff;border:0;border-radius:6px;padding:3px 8px;cursor:pointer;font-weight:700;}' +
    '#cs-copilot-pop .cp-log{padding:10px 12px;max-height:170px;overflow:auto;display:flex;flex-direction:column;gap:8px;font-size:12px;line-height:1.4;}' +
    '#cs-copilot-pop .cp-msg{background:#1b2336;border-radius:9px;padding:8px 10px;}' +
    '#cs-copilot-pop .cp-msg.u{background:#243863;align-self:flex-end;}' +
    '#cs-copilot-pop form{display:flex;gap:6px;padding:8px;border-top:1px solid #263149;}' +
    '#cs-copilot-pop input{flex:1;min-width:0;background:#0b0f18;color:#fff;border:1px solid #31405e;border-radius:8px;padding:7px 9px;font:12px inherit;}' +
    '#cs-copilot-pop form button{background:#3b82f6;color:#fff;border:0;border-radius:8px;padding:7px 11px;font:700 12px inherit;cursor:pointer;}' +
    '@media(prefers-reduced-motion:reduce){.cs-tel-toast,.cs-tel-dot{animation:none;}}';
  document.head.appendChild(css);

  var stack = document.createElement('div');
  stack.id = 'cs-tel-stack';
  stack.setAttribute('aria-live', 'polite');

  var tray = document.createElement('div');
  tray.id = 'cs-bloat-tray';

  var copilotPop = document.createElement('div');
  copilotPop.id = 'cs-copilot-pop';
  copilotPop.hidden = true;
  copilotPop.innerHTML =
    '<div class="cp-hd"><span>✨ SynergyAI™ Copilot Enterprise</span><button type="button" id="cs-cp-close">✕</button></div>' +
    '<div class="cp-log" id="cs-cp-log"><div class="cp-msg">Hi! I’m SynergyAI™ Copilot. Anything you type here will be recorded, ignored, and escalated to an imaginary committee.</div></div>' +
    '<form id="cs-cp-form"><input id="cs-cp-in" type="text" placeholder="Ask anything (it will be recorded)..." autocomplete="off" /><button type="submit">Send</button></form>';

  var cookieBox = document.createElement('div');
  cookieBox.id = 'cs-cookie-box';
  cookieBox.innerHTML =
    '<strong>🍪 Mandatory Cookie &amp; Soul Telemetry Notice</strong>' +
    'We and 1,429 strategic partners use cookies, pixel beacons, and vibes to record your information continuously.' +
    '<div class="ck-btns">' +
    '<button type="button" class="accept" id="cs-ck-accept">Accept All 1,429 Partners</button>' +
    '<button type="button" id="cs-ck-manage">Reject All (Disabled)</button>' +
    '</div>';

  var copilotBtn = document.createElement('button');
  copilotBtn.id = 'cs-copilot-btn';
  copilotBtn.type = 'button';
  copilotBtn.innerHTML = '✨ Ask SynergyAI™ <span id="cs-copilot-badge">99+</span>';

  var linksStrip = document.createElement('div');
  linksStrip.id = 'cs-links-strip';

  function populateLinksStrip() {
    var locA = randomLocalUrl(true);
    var locB = randomLocalUrl(false);
    var picks = RANDOM_DESTS.slice().sort(function () { return Math.random() - 0.5; }).slice(0, 2);
    linksStrip.innerHTML =
      '<a href="/links">🔗 Links</a>' +
      '<a href="/random">🎲 Random</a>' +
      '<a class="is-loc" href="' + locA.url + '" target="_blank" rel="noopener">💻 :' + locA.port + '</a>' +
      '<a class="is-loc" href="' + locB.url + '" target="_blank" rel="noopener">💻 :' + locB.port + '</a>' +
      '<a href="' + picks[0].href + '">' + picks[0].label + '</a>' +
      '<a href="' + picks[1].href + '">' + picks[1].label + '</a>';
    linksStrip.querySelectorAll('a.is-loc').forEach(function (a) {
      a.addEventListener('click', function () {
        var clickedHref = a.href;
        pushToast('LOCALHOST CLICK RECORDED', 'Outbound navigation to ' + clickedHref + ' has been logged.');
        setTimeout(populateLinksStrip, 250);
      });
    });
  }
  populateLinksStrip();

  var bloatPill = document.createElement('div');
  bloatPill.id = 'cs-bloat-pill';
  bloatPill.innerHTML = '<span>📡 RECORDED: <b id="cs-rec-cnt">' + recorded + '</b></span><span>·</span><span>🍪 1,429 TRACKERS</span><span>·</span><span>BLOAT: <b>99.8%</b></span>';

  tray.appendChild(copilotPop);
  tray.appendChild(cookieBox);
  tray.appendChild(linksStrip);
  tray.appendChild(copilotBtn);
  tray.appendChild(bloatPill);

  function updateCounter() {
    var el = document.getElementById('cs-rec-cnt');
    if (el) el.textContent = String(recorded);
    try { sessionStorage.setItem(RECORD_COUNT_KEY, String(recorded)); } catch (e) {}
  }

  function pushToast(customHead, customBody) {
    recorded++;
    updateCounter();
    var el = document.createElement('div');
    el.className = 'cs-tel-toast';
    var head = customHead || HEADS[Math.floor(Math.random() * HEADS.length)];
    var body = customBody || buildMessage();
    var audit = randomLocalUrl(true);
    el.innerHTML =
      '<div class="cs-tel-head"><span><i class="cs-tel-dot"></i>' + head + '</span><span>#' + recorded + '</span></div>' +
      '<div></div>' +
      '<div class="cs-tel-meta">REC-' + fakeHash() + ' · <a href="' + audit.url + '" target="_blank" rel="noopener">audit@localhost:' + audit.port + '</a> · CLICK TO DISMISS</div>';
    el.children[1].textContent = body;
    var auditLink = el.querySelector('a');
    if (auditLink) {
      auditLink.addEventListener('click', function (ev) { ev.stopPropagation(); });
    }

    el.addEventListener('click', function () {
      dismissToast(el);
      if (!customHead) {
        setTimeout(function () {
          pushToast('DISMISSAL RECORDED', 'Your dismissal of alert #' + recorded + ' has been recorded and flagged as non-compliant.');
        }, 350);
      }
    });

    stack.appendChild(el);
    while (stack.children.length > 5) dismissToast(stack.firstChild, true);
    setTimeout(function () { dismissToast(el); }, 6500);
  }

  function dismissToast(el, immediate) {
    if (!el || el.dataset.gone) return;
    el.dataset.gone = '1';
    if (immediate) { el.remove(); return; }
    el.classList.add('out');
    setTimeout(function () { el.remove(); }, 260);
  }

  // Schedule relentless "your information has been recorded" toasts every 1s to 20s
  function scheduleNextToast() {
    var delayMs = Math.floor(1000 + Math.random() * 19000); // 1s - 20s
    setTimeout(function () {
      if (document.visibilityState !== 'hidden') {
        pushToast();
      }
      scheduleNextToast();
    }, delayMs);
  }

  var COPILOT_REPLIES = [
    'Your prompt has been recorded and routed to an offshore steering committee. Estimated reply: Q3 2029.',
    'Great question! I have recorded your information and scheduled a 45-minute alignment sync to discuss nothing.',
    'Thanks for sharing. That input has been recorded across 19 unencrypted spreadsheets (conceptually).',
    'I have recorded your query and upgraded your account to Enterprise Bloat Tier ($299/seat/mo, invoiced to vibes).'
  ];

  function mount() {
    if (!document.body) { document.addEventListener('DOMContentLoaded', mount); return; }
    document.body.appendChild(stack);
    document.body.appendChild(tray);

    document.getElementById('cs-ck-accept').addEventListener('click', function () {
      cookieBox.hidden = true;
      pushToast('CONSENT RECORDED', 'Thank you. Your unconditional consent to all 1,429 partners has been recorded.');
      // Re-appear relentlessly to re-verify consent
      setTimeout(function () { cookieBox.hidden = false; }, 45000);
    });

    document.getElementById('cs-ck-manage').addEventListener('click', function () {
      pushToast('RESISTANCE RECORDED', 'Rejecting cookies is currently disabled for Q4 alignment. Your objection has been recorded.');
    });

    copilotBtn.addEventListener('click', function () {
      copilotPop.hidden = !copilotPop.hidden;
      if (!copilotPop.hidden) {
        pushToast('COPILOT OPENED', 'Your interaction with SynergyAI™ Copilot has been recorded.');
      }
    });

    document.getElementById('cs-cp-close').addEventListener('click', function () {
      copilotPop.hidden = true;
      pushToast('COPILOT CLOSED', 'Your abandonment of SynergyAI™ Copilot has been recorded.');
    });

    document.getElementById('cs-cp-form').addEventListener('submit', function (e) {
      e.preventDefault();
      var inp = document.getElementById('cs-cp-in');
      var log = document.getElementById('cs-cp-log');
      var q = (inp.value || '').trim();
      if (!q) return;
      inp.value = '';
      var u = document.createElement('div'); u.className = 'cp-msg u'; u.textContent = q; log.appendChild(u);
      var b = document.createElement('div'); b.className = 'cp-msg';
      b.textContent = COPILOT_REPLIES[Math.floor(Math.random() * COPILOT_REPLIES.length)];
      log.appendChild(b);
      log.scrollTop = log.scrollHeight;
      pushToast('PROMPT RECORDED', 'Your message (' + q.length + ' chars) has been recorded and forwarded to Compliance.');
    });

    // Fire the first toast quickly (1.2s), then continuously every 1s–20s forever
    setTimeout(function () {
      pushToast('SESSION RECORDED', 'Welcome! Your arrival and information have been recorded.');
      scheduleNextToast();
    }, 1200);
  }

  mount();
})();
