// CorporateSpeak — /slogan slot machine.
// Three reels of buzzword fragments spin and lock into one meaningless slogan.

const els = {
  reels: [document.getElementById('reel-0'), document.getElementById('reel-1'), document.getElementById('reel-2')],
  spin: document.getElementById('spin-btn'),
  error: document.getElementById('slogan-error'),
  output: document.getElementById('output'),
  text: document.getElementById('slogan-text'),
  copy: document.getElementById('copy-btn'),
  again: document.getElementById('again-btn'),
};

const FALLBACK = [
  ['Operationalizing our collective alignments', 'Leveraging dynamic cross-functionality', 'Future-proofing tomorrow’s alignments', 'Synergizing today’s tsunamis'],
  ['to weaponize', 'through synergistic', 'to cascade', 'into a proactive paradigm of'],
  ['the Q3 innovation tsunami', 'ecosystem actualization', 'unparalleled scale', 'the innovation singularity'],
];

let columns = FALLBACK;
let spinning = false;

function itemEl(reelIdx) { return els.reels[reelIdx].querySelector('.reel-item'); }
function pick(arr) { return arr[Math.floor(Math.random() * arr.length)]; }

async function loadColumns() {
  try {
    const r = await fetch('/api/slogan/config');
    const d = await r.json();
    if (d && d.enabled === false) {
      els.error.textContent = 'The slogan engine is currently switched off.';
      els.spin.disabled = true;
      return;
    }
    if (d && d.columns && d.columns.length === 3 && d.columns.every((c) => c.length)) {
      columns = d.columns;
    }
  } catch { /* keep fallback */ }
}

function spin() {
  if (spinning) return;
  spinning = true;
  els.spin.disabled = true;
  els.output.hidden = true;

  const final = columns.map((c) => pick(c));
  const timers = [];

  columns.forEach((col, i) => {
    els.reels[i].classList.add('spinning');
    const t = setInterval(() => { itemEl(i).textContent = pick(col); }, 60);
    timers.push(t);
  });

  // Reels stop one after another, left to right.
  columns.forEach((col, i) => {
    setTimeout(() => {
      clearInterval(timers[i]);
      els.reels[i].classList.remove('spinning');
      itemEl(i).textContent = final[i];
      if (i === columns.length - 1) lock(final);
    }, 700 + i * 550);
  });
}

function lock(final) {
  let s = final.join(' ') + '.';
  s = s.charAt(0).toUpperCase() + s.slice(1);
  els.text.textContent = '“' + s + '”';
  els.output.hidden = false;
  els.output.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
  spinning = false;
  els.spin.disabled = false;
}

async function copySlogan() {
  try {
    await navigator.clipboard.writeText(els.text.textContent.replace(/[“”]/g, ''));
    els.copy.textContent = 'Copied!';
    setTimeout(() => (els.copy.textContent = 'Copy'), 1500);
  } catch {
    els.copy.textContent = 'Copy failed';
    setTimeout(() => (els.copy.textContent = 'Copy'), 1500);
  }
}

els.spin.addEventListener('click', spin);
els.again.addEventListener('click', spin);
els.copy.addEventListener('click', copySlogan);

loadColumns();
