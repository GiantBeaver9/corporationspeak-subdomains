// CorporateSpeak — /translate "Corporate Bullshit Translator".
// The anti-AI AI tool: an elaborate fake "neural translation" that completely ignores the
// input, stalls for comedic effect, then violently types out one deterministic truth.

const els = {
  input: document.getElementById('tr-input'),
  output: document.getElementById('tr-output'),
  btn: document.getElementById('translate-btn'),
  status: document.getElementById('tr-status'),
};

const cfg = {
  output: 'I HAVE NOTHING TO CONTRIBUTE TO THIS CONVERSATION BUT PLEASE CONTINUE TO LINE MY POCKETS AND PAD MY EGO.',
  loadingSteps: ['Analyzing Agile metrics...', 'Bypassing HR firewalls...', 'Decoding middle-management insecurity...'],
  delayMs: 2500,
};

let busy = false;

async function loadConfig() {
  try {
    const r = await fetch('/api/translate/config');
    const d = await r.json();
    if (d && d.enabled === false) {
      els.status.textContent = 'The translation engine is offline for scheduled synergy maintenance.';
      els.btn.disabled = true;
      return;
    }
    if (d.output) cfg.output = d.output;
    if (Array.isArray(d.loadingSteps) && d.loadingSteps.length) cfg.loadingSteps = d.loadingSteps;
    if (Number.isFinite(d.delayMs)) cfg.delayMs = d.delayMs;
  } catch { /* keep defaults */ }
}

const sleep = (ms) => new Promise((res) => setTimeout(res, ms));

// One rotation = 125ms; the bubble grows 2% every rotation. At ~24s it's basically the
// whole screen (set TranslatorDelayMs to 24000 in the console to witness it fully).
const SPIN_MS = 125;
const GROWTH = 1.02;

async function translate() {
  if (busy) return;
  busy = true;
  els.btn.disabled = true;
  els.output.classList.add('processing');
  els.output.innerHTML = '<span id="tr-step"></span>';
  const stepEl = document.getElementById('tr-step');

  // Random fake delay, 2s–24s. Sometimes instant-ish, sometimes the bubble eats the screen.
  const delayMs = 2000 + Math.floor(Math.random() * 22001);

  // The ever-growing spinner: a fixed, centered overlay that scales up every spin.
  const wrap = document.createElement('div');
  wrap.className = 'tr-grow-spinner';
  const ring = document.createElement('div');
  ring.className = 'tr-grow-ring';
  wrap.appendChild(ring);
  document.body.appendChild(wrap);

  let scale = 1;
  const grow = setInterval(() => {
    scale *= GROWTH;
    wrap.style.transform = `translate(-50%, -50%) scale(${scale})`;
  }, SPIN_MS);

  // Fake, sophisticated-looking processing — the input is never even read.
  const steps = cfg.loadingSteps;
  const per = Math.max(300, Math.floor(delayMs / steps.length));
  const startedAt = Date.now();
  for (let i = 0; i < steps.length; i++) {
    stepEl.textContent = steps[i];
    els.status.textContent = `Neural translation ${Math.round(((i + 1) / steps.length) * 100)}%`;
    await sleep(per);
  }
  // Honour the full random delay even if there are few steps.
  const remaining = delayMs - (Date.now() - startedAt);
  if (remaining > 0) await sleep(remaining);

  clearInterval(grow);
  wrap.remove();

  els.output.classList.remove('processing');
  els.status.textContent = 'Translation complete.';
  await typeOut(cfg.output);

  busy = false;
  els.btn.disabled = false;
}

// Violently type the truth, in caps, with a blinking caret.
async function typeOut(text) {
  const t = (text || '').toUpperCase();
  els.output.innerHTML = '<span class="tr-typed"></span><span class="tr-caret"></span>';
  const typed = els.output.querySelector('.tr-typed');
  for (let i = 0; i < t.length; i++) {
    typed.textContent += t[i];
    await sleep(18 + Math.floor(Math.random() * 22));
  }
}

els.btn.addEventListener('click', translate);
loadConfig();
