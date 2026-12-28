// CorporateSpeak — /agenda "The Sync-Hole".
// Time block + organizer vibe + guilt toggle -> a meeting agenda scheduled to the second.

const els = {
  minutes: document.getElementById('minutes'),
  vibe: document.getElementById('vibe'),
  guilt: document.getElementById('guilt'),
  generate: document.getElementById('generate-btn'),
  error: document.getElementById('agenda-error'),
  output: document.getElementById('output'),
  body: document.getElementById('agenda-body'),
  copy: document.getElementById('copy-btn'),
  again: document.getElementById('again-btn'),
};

// "10:00:00 – 10:00:45: Segment name"  ->  [range, title]
const SEGMENT = /^(\d{1,2}:\d{2}:\d{2}(?:\s*[–—-]\s*\d{1,2}:\d{2}:\d{2})?)\s*[:–—-]\s*(.+)$/;

async function loadVibes() {
  try {
    const resp = await fetch('/api/agenda/config');
    const data = await resp.json();
    if (!data.enabled) {
      els.error.textContent = 'The agenda generator is currently switched off.';
      els.generate.disabled = true;
      return;
    }
    els.vibe.innerHTML = '';
    for (const v of (data.vibes || [])) {
      const o = document.createElement('option');
      o.value = v; o.textContent = v;
      els.vibe.appendChild(o);
    }
  } catch {
    els.error.textContent = 'Could not load the vibes. Try refreshing.';
  }
}

async function generate() {
  els.error.textContent = '';
  els.generate.disabled = true;
  els.generate.textContent = 'Scheduling…';
  try {
    const resp = await fetch('/api/agenda/generate', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        minutes: parseInt(els.minutes.value, 10),
        vibe: els.vibe.value,
        guiltInvite: els.guilt.checked,
      }),
    });
    if (resp.status === 429) { els.error.textContent = 'Slow down — too many requests. Give it a few seconds.'; return; }
    const data = await resp.json().catch(() => ({}));
    if (!resp.ok) throw new Error(data.error || `Server error (${resp.status}).`);
    render(data.agenda);
  } catch (err) {
    els.error.textContent = err.message || 'Something went wrong.';
  } finally {
    els.generate.disabled = false;
    els.generate.textContent = 'Schedule the void 🕳️';
  }
}

function render(agenda) {
  els.body.innerHTML = '';
  const lines = (agenda || '').split('\n');
  let list = null;
  const flush = () => { if (list) { els.body.appendChild(list); list = null; } };

  for (const raw of lines) {
    const line = raw.trim();
    if (!line) { flush(); continue; }

    const bullet = line.match(/^[-*•]\s+(.*)$/);
    if (bullet) {
      if (!list) { list = document.createElement('ul'); list.className = 'jira-list'; }
      const li = document.createElement('li');
      li.textContent = bullet[1];
      list.appendChild(li);
      continue;
    }
    flush();

    const seg = line.match(SEGMENT);
    if (/^SUBJECT\s*:/i.test(line)) {
      const h = document.createElement('div');
      h.className = 'jira-epic';
      h.textContent = line.replace(/^SUBJECT\s*:/i, '').trim();
      els.body.appendChild(h);
    } else if (seg) {
      const row = document.createElement('div');
      row.className = 'agenda-seg';
      const t = document.createElement('span');
      t.className = 'agenda-time';
      t.textContent = seg[1].replace(/\s+/g, ' ');
      const title = document.createElement('span');
      title.className = 'agenda-title';
      title.textContent = seg[2];
      row.appendChild(t);
      row.appendChild(title);
      els.body.appendChild(row);
    } else {
      const p = document.createElement('p');
      p.className = 'jira-p';
      p.textContent = line;
      els.body.appendChild(p);
    }
  }
  flush();

  els.output.hidden = false;
  els.output.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
}

async function copyAgenda() {
  try {
    await navigator.clipboard.writeText(els.body.innerText.trim());
    els.copy.textContent = 'Copied!';
    setTimeout(() => (els.copy.textContent = 'Copy'), 1500);
  } catch {
    els.copy.textContent = 'Copy failed';
    setTimeout(() => (els.copy.textContent = 'Copy'), 1500);
  }
}

els.generate.addEventListener('click', generate);
els.again.addEventListener('click', generate);
els.copy.addEventListener('click', copyAgenda);

loadVibes();
