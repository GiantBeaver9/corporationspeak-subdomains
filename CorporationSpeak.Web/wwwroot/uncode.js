// CorporateSpeak — /uncode "Job Security as a Service".
// Paste clean code -> over-engineered enterprise anti-code.

const els = {
  code: document.getElementById('code'),
  generate: document.getElementById('generate-btn'),
  error: document.getElementById('uncode-error'),
  output: document.getElementById('output'),
  out: document.getElementById('code-out'),
  copy: document.getElementById('copy-btn'),
  again: document.getElementById('again-btn'),
};

async function checkEnabled() {
  try {
    const r = await fetch('/api/uncode/config');
    const d = await r.json();
    if (!d.enabled) {
      els.error.textContent = 'The obfuscator is currently switched off.';
      els.generate.disabled = true;
    }
  } catch { /* let generate surface real errors */ }
}

// Models sometimes wrap output in ```lang ... ``` fences despite instructions — strip them.
function stripFences(text) {
  let t = (text || '').trim();
  const fence = t.match(/^```[a-zA-Z0-9_+-]*\n([\s\S]*?)\n?```$/);
  if (fence) t = fence[1];
  return t.trim();
}

async function generate() {
  const code = els.code.value.trim();
  if (!code) { els.error.textContent = 'Paste some clean code first.'; els.code.focus(); return; }
  els.error.textContent = '';
  els.generate.disabled = true;
  els.generate.textContent = 'Architecting…';
  try {
    const resp = await fetch('/api/uncode/generate', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ code }),
    });
    if (resp.status === 429) { els.error.textContent = 'Slow down — too many requests. Give it a few seconds.'; return; }
    const data = await resp.json().catch(() => ({}));
    if (!resp.ok) throw new Error(data.error || `Server error (${resp.status}).`);
    els.out.textContent = stripFences(data.code);
    els.output.hidden = false;
    els.output.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
  } catch (err) {
    els.error.textContent = err.message || 'Something went wrong.';
  } finally {
    els.generate.disabled = false;
    els.generate.textContent = 'Enterprise-ify 🏛️';
  }
}

async function copyCode() {
  try {
    await navigator.clipboard.writeText(els.out.textContent);
    els.copy.textContent = 'Copied!';
    setTimeout(() => (els.copy.textContent = 'Copy'), 1500);
  } catch {
    els.copy.textContent = 'Copy failed';
    setTimeout(() => (els.copy.textContent = 'Copy'), 1500);
  }
}

els.generate.addEventListener('click', generate);
els.again.addEventListener('click', generate);
els.copy.addEventListener('click', copyCode);
// Ctrl/Cmd+Enter to submit from the textarea.
els.code.addEventListener('keydown', (e) => {
  if ((e.ctrlKey || e.metaKey) && e.key === 'Enter') generate();
});

checkEnabled();
