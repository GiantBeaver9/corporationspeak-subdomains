// CorporateSpeak — /meeting "Bad Meeting Generator".
// One toggle (Recursive Synergy) -> a terrifying, meaningless calendar invite.

const els = {
  recursion: document.getElementById('recursion'),
  generate: document.getElementById('generate-btn'),
  error: document.getElementById('meeting-error'),
  output: document.getElementById('output'),
  flag: document.getElementById('invite-recursion'),
  title: document.getElementById('invite-title'),
  when: document.getElementById('invite-when'),
  required: document.getElementById('invite-required'),
  desc: document.getElementById('invite-desc'),
  preread: document.getElementById('invite-preread'),
  copy: document.getElementById('copy-btn'),
  again: document.getElementById('again-btn'),
};

async function checkEnabled() {
  try {
    const r = await fetch('/api/meeting/config');
    const d = await r.json();
    if (!d.enabled) {
      els.error.textContent = 'The meeting generator is currently switched off.';
      els.generate.disabled = true;
    }
  } catch { /* let generate surface real errors */ }
}

async function generate() {
  els.error.textContent = '';
  els.generate.disabled = true;
  els.generate.textContent = 'Scheduling…';
  try {
    const resp = await fetch('/api/meeting/generate', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ recursion: els.recursion.checked }),
    });
    if (resp.status === 429) { els.error.textContent = 'Slow down — too many requests. Give it a few seconds.'; return; }
    const data = await resp.json().catch(() => ({}));
    if (!resp.ok) throw new Error(data.error || `Server error (${resp.status}).`);
    render(data);
  } catch (err) {
    els.error.textContent = err.message || 'Something went wrong.';
  } finally {
    els.generate.disabled = false;
    els.generate.textContent = 'Send the invite 📅';
  }
}

function render(d) {
  els.title.textContent = d.title || 'Cross-Functional Paradigm Sync';
  els.when.textContent = `${d.when}  ·  ${d.durationMinutes} minutes`;
  els.desc.textContent = d.description || '';
  els.preread.href = d.preReadUrl || '#';
  els.flag.hidden = !d.recursion;

  els.required.innerHTML = '';
  (d.required || '').split(/,|\n/).map(s => s.trim()).filter(Boolean).forEach(name => {
    const chip = document.createElement('span');
    chip.className = 'invite-person';
    chip.textContent = name;
    els.required.appendChild(chip);
  });

  els.output.hidden = false;
  els.output.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
}

async function copyInvite() {
  const txt = [
    els.title.textContent,
    els.when.textContent,
    'Required: ' + els.required.innerText.replace(/\n/g, ', '),
    '',
    els.desc.textContent,
    'Pre-read: ' + els.preread.href,
  ].join('\n');
  try {
    await navigator.clipboard.writeText(txt);
    els.copy.textContent = 'Copied!';
    setTimeout(() => (els.copy.textContent = 'Copy'), 1500);
  } catch {
    els.copy.textContent = 'Copy failed';
    setTimeout(() => (els.copy.textContent = 'Copy'), 1500);
  }
}

els.generate.addEventListener('click', generate);
els.again.addEventListener('click', generate);
els.copy.addEventListener('click', copyInvite);

checkEnabled();
