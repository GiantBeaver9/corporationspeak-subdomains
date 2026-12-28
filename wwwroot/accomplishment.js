// CorporateSpeak — /accomplishment "Accomplishment Generator".
// One honest sentence -> a grandiose, metrics-laden, hollow accomplishment for LinkedIn/résumé.

const els = {
  input: document.getElementById('input'),
  format: document.getElementById('format'),
  metrics: document.getElementById('metrics'),
  hashtags: document.getElementById('hashtags'),
  hashtagsWrap: document.getElementById('hashtags-wrap'),
  generate: document.getElementById('generate-btn'),
  error: document.getElementById('acc-error'),
  output: document.getElementById('output'),
  paper: document.getElementById('acc-paper'),
  copy: document.getElementById('copy-btn'),
  again: document.getElementById('again-btn'),
};

// Hashtags/emojis only make sense on a LinkedIn post — dim them for résumé mode.
function syncFormat() {
  const resume = els.format.value === 'resume';
  els.hashtagsWrap.style.opacity = resume ? '0.4' : '';
  els.hashtags.disabled = resume;
}
els.format.addEventListener('change', syncFormat);

async function checkEnabled() {
  try {
    const r = await fetch('/api/accomplishment/config');
    const d = await r.json();
    if (!d.enabled) {
      els.error.textContent = 'The Accomplishment Generator is currently switched off.';
      els.generate.disabled = true;
    }
  } catch { /* let generate surface real errors */ }
}

async function generate() {
  const input = els.input.value.trim();
  if (!input) { els.error.textContent = 'Describe the (honest, boring) thing you actually did first.'; els.input.focus(); return; }
  els.error.textContent = '';
  els.generate.disabled = true;
  els.generate.textContent = 'Inflating…';
  try {
    const resp = await fetch('/api/accomplishment/generate', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        input,
        format: els.format.value,
        metrics: els.metrics.checked,
        hashtags: els.hashtags.checked,
      }),
    });
    if (resp.status === 429) { els.error.textContent = 'Slow down — even thought leaders need to breathe.'; return; }
    const data = await resp.json().catch(() => ({}));
    if (!resp.ok) throw new Error(data.error || `Server error (${resp.status}).`);
    render(data.result);
  } catch (err) {
    els.error.textContent = err.message || 'Something went wrong.';
  } finally {
    els.generate.disabled = false;
    els.generate.textContent = 'Inflate my accomplishment 🚀';
  }
}

function render(text) {
  els.paper.innerHTML = '';
  const lines = (text || '').split('\n');
  let list = null;
  const flush = () => { if (list) { els.paper.appendChild(list); list = null; } };

  for (const raw of lines) {
    const line = raw.trim();
    if (!line) { flush(); continue; }

    const bullet = line.match(/^[-*•]\s+(.*)$/);
    if (bullet) {
      if (!list) { list = document.createElement('ul'); list.className = 'acc-list'; }
      const li = document.createElement('li');
      li.textContent = bullet[1];
      list.appendChild(li);
      continue;
    }
    flush();
    const p = document.createElement('p');
    p.className = 'acc-line';
    p.textContent = line;
    els.paper.appendChild(p);
  }
  flush();

  els.output.hidden = false;
  els.output.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
}

async function copyResult() {
  try {
    await navigator.clipboard.writeText(els.paper.innerText.trim());
    els.copy.textContent = 'Copied!';
    setTimeout(() => (els.copy.textContent = 'Copy'), 1500);
  } catch {
    els.copy.textContent = 'Copy failed';
    setTimeout(() => (els.copy.textContent = 'Copy'), 1500);
  }
}

els.generate.addEventListener('click', generate);
els.again.addEventListener('click', generate);
els.copy.addEventListener('click', copyResult);
els.input.addEventListener('keydown', (e) => { if (e.key === 'Enter' && (e.metaKey || e.ctrlKey)) generate(); });

syncFormat();
checkEnabled();
