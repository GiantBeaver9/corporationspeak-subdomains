// CorporateSpeak — /broadcast "Company-Wide Bullshit Broadcast Engine".
// Pick a title + a grim reality; get a 500-word Shit-Sandwich all-hands email.
// Hostile UI: an immutable To pill, a self-re-checking High Importance box, and a
// CC:Legal pill that appears the instant you pick the litigious reason.

const els = {
  title: document.getElementById('title'),
  reason: document.getElementById('reason'),
  importance: document.getElementById('importance'),
  ccPills: document.getElementById('cc-pills'),
  ccEmpty: document.getElementById('cc-empty'),
  generate: document.getElementById('generate-btn'),
  error: document.getElementById('bc-error'),
  output: document.getElementById('output'),
  paper: document.getElementById('bc-paper'),
  copy: document.getElementById('copy-btn'),
  again: document.getElementById('again-btn'),
};

let reasons = []; // [{ reality, legal }]

async function boot() {
  try {
    const r = await fetch('/api/broadcast/config');
    const d = await r.json();
    if (d && d.enabled === false) {
      els.error.textContent = 'The broadcast engine is currently switched off.';
      els.generate.disabled = true;
      return;
    }
    (d.titles || []).forEach((t) => els.title.appendChild(opt(t)));
    reasons = d.reasons || [];
    reasons.forEach((rn, i) => els.reason.appendChild(opt(rn.reality, i)));
    updateCc();
  } catch {
    els.error.textContent = 'Could not load the broadcast options. Try refreshing.';
  }
}

function opt(text, value) {
  const o = document.createElement('option');
  o.textContent = text;
  if (value !== undefined) o.value = value;
  return o;
}

// CC: Legal appears the instant a litigious reason is selected.
function updateCc() {
  const idx = parseInt(els.reason.value, 10);
  const legal = reasons[idx] && reasons[idx].legal;
  const existing = els.ccPills.querySelector('.bc-pill-legal');
  if (legal && !existing) {
    els.ccEmpty.hidden = true;
    const pill = document.createElement('span');
    pill.className = 'bc-pill bc-pill-legal';
    pill.textContent = 'Outside_Counsel';
    els.ccPills.appendChild(pill);
  } else if (!legal && existing) {
    existing.remove();
    els.ccEmpty.hidden = false;
  }
}

// Everything is urgent. The importance box cannot be unchecked.
els.importance.addEventListener('change', () => {
  if (!els.importance.checked) els.importance.checked = true;
});

async function generate() {
  const title = els.title.value;
  const idx = parseInt(els.reason.value, 10);
  const reason = reasons[idx];
  if (!title || !reason) { els.error.textContent = 'Pick a role and a reason.'; return; }
  els.error.textContent = '';
  els.generate.disabled = true;
  els.generate.textContent = 'Deploying…';
  try {
    const resp = await fetch('/api/broadcast/generate', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ title, reason: reason.reality }),
    });
    if (resp.status === 429) { els.error.textContent = 'Slow down — the all-company list is rate-limited (for once).'; return; }
    const data = await resp.json().catch(() => ({}));
    if (!resp.ok) throw new Error(data.error || `Server error (${resp.status}).`);
    render(data.email);
  } catch (err) {
    els.error.textContent = err.message || 'Something went wrong.';
  } finally {
    els.generate.disabled = false;
    els.generate.textContent = 'Deploy Synergistic Broadcast 📣';
  }
}

function render(email) {
  els.paper.innerHTML = '';
  const text = (email || '').trim();
  const lines = text.split('\n');
  let start = 0;
  const first = lines[0] ? lines[0].trim() : '';
  if (/^subject\s*:/i.test(first)) {
    const subj = document.createElement('div');
    subj.className = 'email-subject';
    subj.textContent = first.replace(/^subject\s*:/i, 'Subject:').trim();
    els.paper.appendChild(subj);
    start = 1;
  }
  const body = document.createElement('div');
  body.className = 'email-text';
  body.textContent = lines.slice(start).join('\n').trim();
  els.paper.appendChild(body);

  els.output.hidden = false;
  els.output.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
}

async function copyEmail() {
  try {
    await navigator.clipboard.writeText(els.paper.innerText.trim());
    els.copy.textContent = 'Copied!';
    setTimeout(() => (els.copy.textContent = 'Copy'), 1500);
  } catch {
    els.copy.textContent = 'Copy failed';
    setTimeout(() => (els.copy.textContent = 'Copy'), 1500);
  }
}

els.reason.addEventListener('change', updateCc);
els.generate.addEventListener('click', generate);
els.again.addEventListener('click', generate);
els.copy.addEventListener('click', copyEmail);

boot();
