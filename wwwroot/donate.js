// CorporateSpeak — /donate "Zero-Equity Guarantee".
// A Series A pitch deck for a company with no product, offering investor tiers that grant
// literally nothing. The "Terms of Investment" cannot be un-agreed to, we pre-select the tier
// most beneficial to us, and "Synergize My Capital" hands the money straight to PayPal.

const els = {
  tiers: document.getElementById('tiers'),
  custom: document.getElementById('custom-amount'),
  terms: document.getElementById('terms'),
  termsGuilt: document.getElementById('terms-guilt'),
  synergize: document.getElementById('synergize-btn'),
  selected: document.getElementById('selected-line'),
  error: document.getElementById('donate-error'),
};

// --- Surge pricing: the price climbs with time and accelerates on hesitation --------
const surgeEls = {
  mult: document.getElementById('surge-mult'),
  viewers: document.getElementById('surge-viewers'),
  scarce: document.getElementById('surge-scarce'),
  hesitate: document.getElementById('surge-hesitate'),
  toasts: document.getElementById('surge-toasts'),
};
const SURGE_CAP = 900;            // 10x ceiling so the PayPal amount stays sane
let surgePct = 0;                 // percent surcharge on top of the base tier
let surgeLastActivity = Date.now();
let surgeWasIdle = false;
let surgeViewers = 18 + Math.floor(Math.random() * 20);
let surgeAllocations = 9;
function surgeMultiplier() { return 1 + Math.min(surgePct, SURGE_CAP) / 100; }
['mousemove', 'keydown', 'scroll', 'click', 'touchstart', 'wheel'].forEach((ev) =>
  window.addEventListener(ev, () => { surgeLastActivity = Date.now(); }, { passive: true }));

let config = { enabled: true, configured: false, paypalEmail: '', paypalHostedButtonId: '', currency: 'USD' };
let selectedAmount = 500;   // dark pattern: default to the most expensive tier

async function loadConfig() {
  try {
    const r = await fetch('/api/donation/config');
    const d = await r.json();
    config = { ...config, ...d };
  } catch { /* keep fallbacks; the button will explain if it can't route money */ }
  if (config.enabled === false) {
    els.error.textContent = 'The round is temporarily closed for strategic realignment of the founder’s vacation schedule.';
    els.synergize.disabled = true;
  }
}

// --- Tier selection ---------------------------------------------------------
function selectTier(amount, cardEl) {
  selectedAmount = amount;
  els.custom.value = '';
  [...els.tiers.querySelectorAll('.donate-tier')].forEach((c) => c.classList.remove('selected'));
  if (cardEl) cardEl.classList.add('selected');
  updateSelectedLine();
}

function updateSelectedLine() {
  const base = currentAmount();
  if (!base) { els.selected.textContent = 'Select a tier (or name your own irrelevance) above.'; return; }
  const surged = surgedAmount();
  els.selected.textContent =
    `Committing $${surged.toFixed(2)} (base $${base} × surge ${surgeMultiplier().toFixed(2)}) in exchange for nothing of any kind.`;
}

function currentAmount() {
  const custom = parseFloat(els.custom.value);
  if (!Number.isNaN(custom) && custom > 0) return Math.round(custom * 100) / 100;
  return selectedAmount || 0;
}

// The amount actually charged is the base tier times the live surge multiplier.
function surgedAmount() { return Math.round(currentAmount() * surgeMultiplier() * 100) / 100; }

els.tiers.addEventListener('click', (e) => {
  const card = e.target.closest('.donate-tier');
  if (!card) return;
  selectTier(parseFloat(card.dataset.amount), card);
});

els.custom.addEventListener('input', () => {
  [...els.tiers.querySelectorAll('.donate-tier')].forEach((c) => c.classList.remove('selected'));
  selectedAmount = 0;
  updateSelectedLine();
});

// --- The Terms cannot be un-agreed to --------------------------------------
els.terms.addEventListener('change', () => {
  if (!els.terms.checked) {
    els.terms.checked = true;
    els.termsGuilt.hidden = false;
  }
});

// --- Synergize My Capital → PayPal -----------------------------------------
function hidden(form, name, value) {
  const i = document.createElement('input');
  i.type = 'hidden'; i.name = name; i.value = value;
  form.appendChild(i);
}

function synergize() {
  els.error.textContent = '';
  const amount = surgedAmount();   // the surge-inflated price is what actually gets charged
  if (!amount || amount <= 0) {
    els.error.textContent = 'Please select a tier or enter an amount to inject into the founder’s pockets.';
    return;
  }
  if (!config.configured) {
    els.error.textContent = 'The founder has not yet connected a PayPal account. Set the receiving email in /admin → Donations.';
    return;
  }

  const form = document.createElement('form');
  form.method = 'post';
  form.target = '_blank';
  form.rel = 'noopener';

  if (config.paypalHostedButtonId) {
    // Hosted button: PayPal owns the amount, so the tier is decorative here.
    form.action = 'https://www.paypal.com/cgi-bin/webscr';
    hidden(form, 'cmd', '_s-xclick');
    hidden(form, 'hosted_button_id', config.paypalHostedButtonId);
  } else {
    // A regular transaction (Buy Now), NOT a donation: the /donate + _donations flows
    // require a donations-enabled/registered account, but a plain _xclick purchase is
    // accepted by any confirmed PayPal account — so the money actually goes through.
    form.action = 'https://www.paypal.com/cgi-bin/webscr';
    hidden(form, 'cmd', '_xclick');
    hidden(form, 'business', config.paypalEmail);
    hidden(form, 'item_name', 'Direct, non-refundable liquidity injection (0.00% equity, 0 board seats)');
    hidden(form, 'amount', String(amount));
    hidden(form, 'currency_code', config.currency || 'USD');
    hidden(form, 'no_note', '1');
  }

  document.body.appendChild(form);
  form.submit();
  document.body.removeChild(form);
}

els.synergize.addEventListener('click', synergize);

// --- Surge engine -----------------------------------------------------------
function surgeTick() {
  const idle = (Date.now() - surgeLastActivity) > 6000;
  surgeEls.hesitate.hidden = !idle;
  if (idle && !surgeWasIdle) surgePct += 6;        // discrete jump the moment you hesitate
  surgeWasIdle = idle;
  surgePct += idle ? 1.4 : 0.3;                    // creep — faster while hesitating
  if (surgePct > SURGE_CAP) surgePct = SURGE_CAP;
  surgeEls.mult.textContent = '×' + surgeMultiplier().toFixed(2);
  updateSelectedLine();
}

function surgeSocial() {
  surgeViewers += Math.floor(Math.random() * 7) - 3;
  if (surgeViewers < 6) surgeViewers = 6;
  if (surgeViewers > 63) surgeViewers = 63;
  surgeEls.viewers.textContent = surgeViewers + ' others are viewing this tier right now.';
  if (Math.random() < 0.35 && surgeAllocations > 1) surgeAllocations--;
  surgeEls.scarce.textContent = 'Only ' + surgeAllocations + ' allocation' + (surgeAllocations === 1 ? '' : 's') + ' remaining at this price.';
}

const SURGE_CITIES = ['San Francisco', 'Austin', 'Brooklyn', 'Seattle', 'Denver', 'Miami', 'Boston', 'Palo Alto', 'Cambridge', 'Portland', 'Chicago', 'Berlin', 'London', 'Singapore', 'Toronto'];
let surgeToastAmt = 42;                          // grows exponentially with every toast
function surgeMoney(n) {
  if (n >= 1e15) return '$' + (n / 1e15).toFixed(1) + 'Q';
  if (n >= 1e12) return '$' + (n / 1e12).toFixed(1) + 'T';
  if (n >= 1e9) return '$' + (n / 1e9).toFixed(1) + 'B';
  if (n >= 1e6) return '$' + (n / 1e6).toFixed(1) + 'M';
  return '$' + Math.round(n).toLocaleString();
}
function surgeToast() {
  const city = SURGE_CITIES[Math.floor(Math.random() * SURGE_CITIES.length)];
  const amt = surgeToastAmt;
  surgeToastAmt *= 1.7 + Math.random() * 0.6;    // exponential escalation
  const t = document.createElement('div');
  t.className = 'surge-toast';
  t.innerHTML = '💸 Someone in <b>' + city + '</b> has just synergized <b>' + surgeMoney(amt) + '</b>.';
  surgeEls.toasts.appendChild(t);
  setTimeout(() => { t.style.transition = 'opacity .4s'; t.style.opacity = '0'; setTimeout(() => t.remove(), 400); }, 4200);
  while (surgeEls.toasts.children.length > 3) surgeEls.toasts.removeChild(surgeEls.toasts.firstChild);
}

// --- Init -------------------------------------------------------------------
(async function init() {
  await loadConfig();
  const board = els.tiers.querySelector('.donate-tier[data-amount="500"]');
  selectTier(500, board);
  surgeSocial();
  surgeEls.mult.textContent = '×' + surgeMultiplier().toFixed(2);
  setInterval(surgeTick, 1000);
  setInterval(surgeSocial, 2500);
  setInterval(surgeToast, 9000);
  setTimeout(surgeToast, 3500);
})();
