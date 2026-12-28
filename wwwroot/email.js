// CorporateSpeak — /email translator.
// Pick a confession from the (server-configured) dropdown, POST it, and render the
// weaponized corporate email the backend spins up.

const els = {
  label: document.getElementById('email-label'),
  select: document.getElementById('confession'),
  generate: document.getElementById('generate-btn'),
  error: document.getElementById('email-error'),
  output: document.getElementById('output'),
  paper: document.getElementById('email-paper'),
  copy: document.getElementById('copy-btn'),
  again: document.getElementById('again-btn'),
};

async function loadOptions() {
  try {
    const resp = await fetch('/api/email/options');
    const data = await resp.json();
    if (!data.enabled) {
      els.error.textContent = 'The email translator is currently switched off.';
      els.generate.disabled = true;
      return;
    }
    if (data.label) els.label.textContent = data.label;
    els.select.innerHTML = '';
    for (const opt of (data.options || [])) {
      const o = document.createElement('option');
      o.value = opt; o.textContent = opt;
      els.select.appendChild(o);
    }
  } catch {
    els.error.textContent = 'Could not load the options. Try refreshing.';
  }
}

async function generate() {
  const confession = els.select.value;
  if (!confession) return;
  els.error.textContent = '';
  els.generate.disabled = true;
  els.generate.textContent = 'Spinning…';
  try {
    const resp = await fetch('/api/email/generate', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ confession }),
    });
    if (resp.status === 429) {
      els.error.textContent = 'Slow down — too many requests. Give it a few seconds.';
      return;
    }
    const data = await resp.json().catch(() => ({}));
    if (!resp.ok) throw new Error(data.error || `Server error (${resp.status}).`);
    render(data.email);
  } catch (err) {
    els.error.textContent = err.message || 'Something went wrong.';
  } finally {
    els.generate.disabled = false;
    els.generate.textContent = 'Translate';
  }
}

function render(email) {
  els.paper.innerHTML = '';
  const text = (email || '').trim();

  // Pull out a leading "Subject:" line and render it as a header.
  const lines = text.split('\n');
  let bodyStart = 0;
  const first = lines[0] ? lines[0].trim() : '';
  if (/^subject\s*:/i.test(first)) {
    const subj = document.createElement('div');
    subj.className = 'email-subject';
    subj.textContent = first.replace(/^subject\s*:/i, 'Subject:').trim();
    els.paper.appendChild(subj);
    bodyStart = 1;
  }

  const body = document.createElement('div');
  body.className = 'email-text';
  body.textContent = lines.slice(bodyStart).join('\n').trim();
  els.paper.appendChild(body);

  els.output.hidden = false;
  els.output.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
}

async function copyEmail() {
  const text = els.paper.innerText.trim();
  try {
    await navigator.clipboard.writeText(text);
    els.copy.textContent = 'Copied!';
    setTimeout(() => (els.copy.textContent = 'Copy'), 1500);
  } catch {
    els.copy.textContent = 'Copy failed';
    setTimeout(() => (els.copy.textContent = 'Copy'), 1500);
  }
}

els.generate.addEventListener('click', generate);
els.again.addEventListener('click', generate);
els.copy.addEventListener('click', copyEmail);

loadOptions();
