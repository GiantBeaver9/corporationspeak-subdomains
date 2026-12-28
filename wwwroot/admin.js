// CorporateSpeak — calibration console.
// The entire form is rendered from the schema the server sends, so adding a setting
// server-side makes it appear here automatically — no hand-editing this file.

let schema = null;        // [{ title, wide, fields: [{key,label,type,help,min,max,options,rows,default}] }]
let providerInfo = null;

const $ = (id) => document.getElementById(id);
const fieldEls = {};      // key -> input/select/textarea element
const fieldDefaults = {}; // key -> the config default value (from the server schema)

async function load() {
  const resp = await fetch('/api/admin/settings');
  if (resp.status === 401) { window.location.href = '/admin-login.html'; return; }
  const data = await resp.json();
  schema = data.schema;
  providerInfo = data.providers;
  renderForm();
  applyValues(data.calibration);
  renderProviderNote();
}

// --- Render the form from the schema ----------------------------------------

function renderForm() {
  const container = $('fields');
  container.innerHTML = '';
  for (const group of schema) {
    const section = document.createElement('section');
    section.className = 'card' + (group.wide ? ' wide' : '');

    const h2 = document.createElement('h2');
    h2.textContent = group.title;
    section.appendChild(h2);

    for (const f of group.fields) {
      section.appendChild(renderField(f));
    }
    container.appendChild(section);
  }
}

function renderField(f) {
  fieldDefaults[f.key] = f.default;

  const label = document.createElement('label');
  const caption = document.createElement('span');
  caption.className = 'field-label';
  caption.textContent = f.label;

  // Per-field reset to the config default.
  const reset = document.createElement('button');
  reset.type = 'button';
  reset.className = 'field-reset';
  reset.textContent = '↺';
  reset.title = 'Reset this field to its config default';
  reset.addEventListener('click', () => setValue(f.key, fieldDefaults[f.key]));
  caption.appendChild(reset);

  if (f.help) {
    const hint = document.createElement('span');
    hint.className = 'hint';
    hint.textContent = ' ' + f.help;
    caption.appendChild(hint);
  }

  let input;
  switch (f.type) {
    case 'textarea':
      input = document.createElement('textarea');
      input.rows = f.rows || 4;
      input.spellcheck = false;
      break;
    case 'select':
      input = document.createElement('select');
      for (const opt of (f.options || [])) {
        const o = document.createElement('option');
        o.value = opt; o.textContent = opt;
        input.appendChild(o);
      }
      break;
    case 'bool':
      input = document.createElement('input');
      input.type = 'checkbox';
      break;
    case 'number':
      input = document.createElement('input');
      input.type = 'number';
      input.step = 'any';
      if (f.min != null) input.min = f.min;
      if (f.max != null) input.max = f.max;
      break;
    default:
      input = document.createElement('input');
      input.type = 'text';
  }
  input.id = 'f_' + f.key;
  input.dataset.type = f.type;
  fieldEls[f.key] = input;

  // Checkboxes read nicer with the label after the box.
  if (f.type === 'bool') {
    label.classList.add('checkbox');
    label.appendChild(input);
    label.appendChild(caption);
  } else {
    label.appendChild(caption);
    label.appendChild(input);
  }
  return label;
}

// --- Values in / out --------------------------------------------------------

function setValue(key, val) {
  const el = fieldEls[key];
  if (!el) return;
  if (el.dataset.type === 'bool') el.checked = !!val;
  else el.value = val ?? '';
}

function applyValues(cal) {
  for (const key in fieldEls) setValue(key, cal[key]);
}

// Load every field from its config default (the show still uses saved settings until Save).
function resetAll() {
  for (const key in fieldEls) setValue(key, fieldDefaults[key]);
  setSaveStatus('Config defaults loaded — click Save to apply them.', false);
}

function readForm() {
  const out = {};
  for (const key in fieldEls) {
    const el = fieldEls[key];
    if (el.dataset.type === 'bool') out[key] = el.checked;
    else if (el.dataset.type === 'number') {
      const n = parseFloat(el.value);
      out[key] = Number.isFinite(n) ? n : 0;
    } else out[key] = el.value;
  }
  return out;
}

function renderProviderNote() {
  if (!providerInfo) return;
  const g = providerInfo.geminiKeyPresent ? '✅' : '⚠️ missing';
  const h = providerInfo.huggingFaceKeyPresent ? '✅' : '⚠️ missing';
  $('provider-note').innerHTML =
    `API keys (server-side in <code>.env</code>): Gemini ${g} &nbsp;·&nbsp; Hugging Face ${h}. ` +
    `Keys are never editable here.`;
}

// --- Save / test ------------------------------------------------------------

async function save(e) {
  e.preventDefault();
  const btn = $('save-btn');
  btn.disabled = true;
  setSaveStatus('Saving…');
  try {
    const resp = await fetch('/api/admin/settings', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(readForm()),
    });
    if (resp.status === 401) { window.location.href = '/admin-login.html'; return; }
    const data = await resp.json();
    if (!resp.ok) throw new Error(data.error || 'Save failed.');
    applyValues(data.calibration);   // reflect server-side clamping/normalisation
    setSaveStatus('Saved. The show now uses these settings.', false);
  } catch (err) {
    setSaveStatus(err.message || 'Save failed.', true);
  } finally {
    btn.disabled = false;
  }
}

async function test(speaker) {
  const box = $('preview');
  box.classList.remove('error');
  box.textContent = 'Generating…';
  try {
    const resp = await fetch('/api/admin/test', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ speaker, calibration: readForm() }),
    });
    if (resp.status === 401) { window.location.href = '/admin-login.html'; return; }
    const data = await resp.json();
    if (!resp.ok) throw new Error(data.error || 'Test failed.');
    const who = (speaker === 'B' ? fieldEls.ManagerBName?.value : fieldEls.ManagerAName?.value) || ('Manager ' + speaker);
    box.textContent = `${who}: ${data.message}`;
  } catch (err) {
    box.textContent = err.message || 'Test failed.';
    box.classList.add('error');
  }
}

function setSaveStatus(text, isError) {
  const el = $('save-status');
  el.textContent = text;
  el.classList.toggle('error', !!isError);
}

// --- Wire up ----------------------------------------------------------------

$('cal-form').addEventListener('submit', save);
$('reset-all-btn').addEventListener('click', resetAll);
$('test-a').addEventListener('click', () => test('A'));
$('test-b').addEventListener('click', () => test('B'));
$('logout-btn').addEventListener('click', async () => {
  await fetch('/api/admin/logout', { method: 'POST' });
  window.location.href = '/admin-login.html';
});

load();
