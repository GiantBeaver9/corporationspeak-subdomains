// CorporateSpeak — /mfc "Mandatory Fun Committee".
// Random team-building horror -> a real .ics invite, wrapped in hostile UI:
// a forced avatar, an RSVP with no "no", and a guilt modal if you look away.

const els = {
  generate: document.getElementById('generate-btn'),
  error: document.getElementById('mfc-error'),
  output: document.getElementById('output'),
  title: document.getElementById('mfc-title'),
  when: document.getElementById('mfc-when'),
  desc: document.getElementById('mfc-desc'),
  ics: document.getElementById('ics-btn'),
  again: document.getElementById('again-btn'),
  rsvpYes: document.getElementById('rsvp-yes'),
  rsvpTsunami: document.getElementById('rsvp-tsunami'),
  rsvpConfirm: document.getElementById('rsvp-confirm'),
  avatarChip: document.getElementById('avatar-chip'),
  avatarModal: document.getElementById('avatar-modal'),
  avatarAnimal: document.getElementById('avatar-animal'),
  avatarReroll: document.getElementById('avatar-reroll'),
  avatarSave: document.getElementById('avatar-save'),
  unpackModal: document.getElementById('unpack-modal'),
  unpackOk: document.getElementById('unpack-ok'),
};

const EMOJI = ['🦦', '🦫', '🦙', '🦆', '🦔', '🦥', '🦎', '🐤', '🦬', '🐼', '🦩', '🦡'];
let animals = ['The Synergistic Otter', 'The Cross-Functional Capybara', 'The Agile Alpaca'];
let currentIcs = '';
let currentTitle = 'mandatory-fun';

function pick(a) { return a[Math.floor(Math.random() * a.length)]; }

async function boot() {
  try {
    const r = await fetch('/api/mfc/config');
    const d = await r.json();
    if (d && d.enabled === false) {
      els.error.textContent = 'The Mandatory Fun Committee is (mercifully) switched off.';
      els.generate.disabled = true;
      return;
    }
    if (d && d.animals && d.animals.length) animals = d.animals;
  } catch { /* keep fallback */ }

  // Restore or force the avatar.
  const saved = sessionStorage.getItem('mfc-avatar');
  if (saved) { els.avatarChip.textContent = saved; els.avatarChip.hidden = false; }
  else { rerollAvatar(); els.avatarModal.hidden = false; }

  // Start the inactivity clock — go quiet for 5s and the Committee checks in.
  armIdleTimer();
}

function rerollAvatar() {
  els.avatarAnimal.textContent = `${pick(EMOJI)} ${pick(animals)}`;
}
function saveAvatar() {
  const a = els.avatarAnimal.textContent;
  sessionStorage.setItem('mfc-avatar', a);
  els.avatarChip.textContent = a;
  els.avatarChip.hidden = false;
  els.avatarModal.hidden = true;
}

async function generate() {
  // No Fun until you have accepted your animal.
  if (!sessionStorage.getItem('mfc-avatar')) { els.avatarModal.hidden = false; return; }
  els.error.textContent = '';
  els.generate.disabled = true;
  els.generate.textContent = 'Assigning Fun…';
  try {
    const resp = await fetch('/api/mfc/generate', { method: 'POST' });
    if (resp.status === 429) { els.error.textContent = 'Slow down — the Fun must be rationed.'; return; }
    const data = await resp.json().catch(() => ({}));
    if (!resp.ok) throw new Error(data.error || `Server error (${resp.status}).`);
    render(data);
  } catch (err) {
    els.error.textContent = err.message || 'Something went wrong.';
  } finally {
    els.generate.disabled = false;
    els.generate.textContent = 'Generate my Fun 🎉';
  }
}

function render(d) {
  currentIcs = d.ics || '';
  currentTitle = (d.title || 'mandatory-fun').toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');
  els.title.textContent = d.title || '';
  els.when.textContent = `${d.when}  ·  ${d.durationMinutes} minutes  ·  attendance mandatory`;
  els.desc.textContent = d.description || '';
  els.rsvpConfirm.hidden = true;
  els.output.hidden = false;
  els.output.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
}

function downloadIcs() {
  if (!currentIcs) return;
  const blob = new Blob([currentIcs], { type: 'text/calendar;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = `${currentTitle || 'mandatory-fun'}.ics`;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

function rsvp(kind) {
  els.rsvpConfirm.hidden = false;
  els.rsvpConfirm.textContent = kind === 'tsunami'
    ? 'The Committee has logged your tsunami. Your enthusiasm has been noted and will be referenced in your Q3 review.'
    : 'The Committee has recorded your "Yes." There was never another option.';
}

// The "Unpacking" guilt modal now nags on INACTIVITY: 5 seconds with zero input and the
// Committee re-engages you. Any input resets the clock; dismissing the modal restarts it,
// so the moment you go quiet again, it comes back.
const IDLE_MS = 5000;
let idleTimer = null;

function armIdleTimer() {
  clearTimeout(idleTimer);
  idleTimer = setTimeout(nagIfIdle, IDLE_MS);
}

function nagIfIdle() {
  // Never stack on the mandatory-avatar gate, and never double-show.
  if (!els.avatarModal.hidden) { armIdleTimer(); return; }
  if (!els.unpackModal.hidden) return;
  els.unpackModal.hidden = false;
}

function onActivity() {
  // While the guilt modal is up you must click through it — input won't dismiss it.
  if (!els.unpackModal.hidden) return;
  armIdleTimer();
}

['pointerdown', 'keydown', 'mousemove', 'scroll', 'wheel', 'touchstart'].forEach((evt) =>
  window.addEventListener(evt, onActivity, { passive: true }));

// Pause the idle clock while the tab is hidden; resume counting when it returns.
document.addEventListener('visibilitychange', () => {
  if (document.hidden) { clearTimeout(idleTimer); return; }
  armIdleTimer();
});

els.generate.addEventListener('click', generate);
els.again.addEventListener('click', generate);
els.ics.addEventListener('click', downloadIcs);
els.rsvpYes.addEventListener('click', () => rsvp('yes'));
els.rsvpTsunami.addEventListener('click', () => rsvp('tsunami'));
els.avatarReroll.addEventListener('click', rerollAvatar);
els.avatarSave.addEventListener('click', saveAvatar);
els.unpackOk.addEventListener('click', () => { els.unpackModal.hidden = true; armIdleTimer(); });

boot();
