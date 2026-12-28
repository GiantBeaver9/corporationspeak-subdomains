// CorporateSpeak — /jiraautomation "Agile DDoS".
// A trivial task + three inflation toggles -> an Epic with deranged acceptance criteria.
// Story points are a precise floating-point decimal (never a round/Fibonacci number).

const els = {
  task: document.getElementById('task'),
  points: document.getElementById('story-points'),
  spValue: document.getElementById('sp-value'),
  blockers: document.getElementById('blockers'),
  stakeholders: document.getElementById('stakeholders'),
  generate: document.getElementById('generate-btn'),
  error: document.getElementById('jira-error'),
  output: document.getElementById('output'),
  body: document.getElementById('jira-body'),
  key: document.getElementById('jira-key'),
  copy: document.getElementById('copy-btn'),
  again: document.getElementById('again-btn'),
};

let ticketNo = 1;

function currentPoints() {
  const v = parseFloat(els.points.value);
  return Number.isFinite(v) ? v : 11.5;
}

// Fibonacci is heresy. Landing on one triggers a violent quake and a shaming modal.
const FIBS = [1, 2, 3, 5, 8, 13, 21, 34, 55];
const fibModal = document.getElementById('fib-modal');
const fibOk = document.getElementById('fib-ok');
function isFib(v) { return FIBS.some((f) => Math.abs(v - f) < 0.0005); }

function punishFibonacci() {
  document.body.classList.remove('cs-quaking');
  void document.body.offsetWidth;          // restart the animation
  document.body.classList.add('cs-quaking');
  fibModal.hidden = false;
}

fibOk.addEventListener('click', () => {
  fibModal.hidden = true;
  document.body.classList.remove('cs-quaking');
  // Realign the penitent to a correct (non-Fibonacci) decimal architecture.
  let v = currentPoints();
  let fixed = v >= 54.5 ? v - 0.373 : v + 0.373;
  fixed = Math.min(100, Math.max(-100, Math.round(fixed * 1000) / 1000));
  els.points.value = String(fixed);
  els.spValue.textContent = currentPoints().toFixed(3);
});

// Live readout follows the drag…
els.points.addEventListener('input', () => { els.spValue.textContent = currentPoints().toFixed(3); });
// …but the Fibonacci judgment only lands when the slider is DROPPED (released).
els.points.addEventListener('change', () => {
  const v = currentPoints();
  els.spValue.textContent = v.toFixed(3);
  if (fibModal.hidden && isFib(v)) punishFibonacci();
});
els.spValue.textContent = currentPoints().toFixed(3);

async function checkEnabled() {
  try {
    const r = await fetch('/api/jira/config');
    const d = await r.json();
    if (!d.enabled) {
      els.error.textContent = 'The Jira generator is currently switched off.';
      els.generate.disabled = true;
    }
  } catch { /* let generate surface real errors */ }
}

async function generate() {
  const task = els.task.value.trim();
  if (!task) { els.error.textContent = 'Describe a (trivial) task first.'; els.task.focus(); return; }
  els.error.textContent = '';
  els.generate.disabled = true;
  els.generate.textContent = 'Grooming…';
  try {
    const resp = await fetch('/api/jira/generate', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        task,
        storyPoints: currentPoints(),
        blockers: els.blockers.checked,
        stakeholders: els.stakeholders.checked,
      }),
    });
    if (resp.status === 429) { els.error.textContent = 'Slow down — too many requests. Give it a few seconds.'; return; }
    const data = await resp.json().catch(() => ({}));
    if (!resp.ok) throw new Error(data.error || `Server error (${resp.status}).`);
    render(data.ticket);
  } catch (err) {
    els.error.textContent = err.message || 'Something went wrong.';
  } finally {
    els.generate.disabled = false;
    els.generate.textContent = 'Groom the backlog ⚙️';
  }
}

// Light markdown-ish rendering: section headers, story-point pill, and bullet lists.
function render(ticket) {
  els.body.innerHTML = '';
  els.key.textContent = 'CS-' + ticketNo++;

  const lines = (ticket || '').split('\n');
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

    if (/^EPIC\s*:/i.test(line)) {
      const h = document.createElement('div');
      h.className = 'jira-epic';
      h.textContent = line.replace(/^EPIC\s*:/i, '').trim();
      els.body.appendChild(h);
    } else if (/^Story Points\s*:/i.test(line)) {
      const p = document.createElement('div');
      p.className = 'jira-points';
      p.innerHTML = 'Story Points <b>' + escapeHtml(line.replace(/^Story Points\s*:/i, '').trim()) + '</b>';
      els.body.appendChild(p);
    } else if (/^Why\b.*\?\s*$/i.test(line) || (line.endsWith(':') && line.length <= 64)) {
      // Any short line ending in ":" is a section header (Definition of Done, Sub-Tasks,
      // Stakeholder RACI, Risk Register, Acceptance Criteria, ...), plus the "Why 12.7?" line.
      const h = document.createElement('div');
      h.className = 'jira-section';
      h.textContent = line.replace(/:$/, '');
      els.body.appendChild(h);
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

function escapeHtml(s) {
  return String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
}

async function copyTicket() {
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
els.copy.addEventListener('click', copyTicket);
els.task.addEventListener('keydown', (e) => { if (e.key === 'Enter') generate(); });

checkEnabled();
