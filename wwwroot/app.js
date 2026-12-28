// CorporateSpeak — public "endless sync" viewer.
//
// The show runs itself: on load it starts an infinite loop where two AI middle managers
// take turns. The browser owns the transcript, waits a fixed delay before every call,
// and alternates the speaker. Running the loop client-side keeps it immune to shared-host
// app-pool recycles and lets everyone watch it scroll by like a chat that never ends.

const els = {
  transcript: document.getElementById('transcript'),
  emptyState: document.getElementById('empty-state'),
  topicLabel: document.getElementById('topic-label'),
  status: document.getElementById('status'),
  turnCount: document.getElementById('turn-count'),
  livePill: document.getElementById('live-pill'),
};

const MAX_CONTEXT = 4;    // hard cap — a bigger window makes the two models echo & collapse
const MAX_MESSAGES = 20;  // the sync adjourns after 20 lines — no infinite streaming, bounds API spend

const cfg = {
  delayMs: 10000,        // wait before every call (overridden by server config)
  firstDelayMs: 2000,    // the very first line lands quickly so the page isn't blank
  contextWindow: 4,      // recent lines to send to the model (never exceeds MAX_CONTEXT)
  managers: {
    A: { name: 'Manager A', title: '' },
    B: { name: 'Manager B', title: '' },
    C: { name: 'Jordan', title: 'Executive Secretary of Global Scaling' },
  },
  topic: null,
  // Jordan: a deterministic exec who drops in every [min,max] API calls, says one
  // fixed line, and it gets logged so the managers have to react to it.
  interjector: {
    enabled: true,
    line: 'Great work guys, I appreciate the vision. How do we actually scale this?',
    minTurns: 4,
    maxTurns: 10,
  },
};

const state = {
  running: false,
  history: [],           // [{ speaker, text }] — sliding window sent to the server
  nextSpeaker: 'A',
  turn: 0,
  stopAt: MAX_MESSAGES,  // adjourn when the transcript reaches this many lines
  callsSince: 0,         // manager API calls since Jordan last dropped in
  nextInterjectAt: 6,    // rolled fresh each time from [minTurns, maxTurns]
};

const MAX_DOM_MESSAGES = 150;   // trim old bubbles so a tab open for hours won't leak memory

// --- Boot -------------------------------------------------------------------

async function boot() {
  await loadConfig();
  state.nextInterjectAt = pickInterval();
  state.running = true;
  loop();
}

function randInt(min, max) {
  return Math.floor(Math.random() * (max - min + 1)) + min;
}
function pickInterval() {
  const i = cfg.interjector;
  const min = Math.max(1, i.minTurns | 0);
  const max = Math.max(min, i.maxTurns | 0);
  return randInt(min, max);
}

async function loadConfig() {
  try {
    const resp = await fetch('/api/config');
    const data = await resp.json();
    cfg.managers.A = data.managerA || cfg.managers.A;
    cfg.managers.B = data.managerB || cfg.managers.B;
    cfg.topic = data.topic || null;
    if (Number.isFinite(data.turnDelaySeconds)) cfg.delayMs = Math.max(1, data.turnDelaySeconds) * 1000;
    if (Number.isFinite(data.contextWindowTurns)) cfg.contextWindow = Math.min(MAX_CONTEXT, Math.max(1, data.contextWindowTurns));
    if (data.interjector) {
      cfg.interjector = { ...cfg.interjector, ...data.interjector };
      cfg.managers.C = { name: data.interjector.name || cfg.managers.C.name, title: data.interjector.title || cfg.managers.C.title };
    }
    if (cfg.topic) els.topicLabel.textContent = `Agenda: ${cfg.topic}`;
  } catch {
    // Fall back to defaults; the loop will surface any real errors per-turn.
  }
}

// --- The loop ---------------------------------------------------------------

async function loop() {
  while (state.running) {
    // Adjourn after a bounded number of lines — no endless streaming, no runaway spend.
    if (state.turn >= state.stopAt) { adjourn(); return; }

    // Pause cheaply while the tab is hidden — no API calls, no wasted quota.
    if (document.hidden) {
      setLive(false);
      await sleep(700);
      continue;
    }
    setLive(true);

    // Wait before each call — the very first line lands after a short beat so the
    // page fills quickly; every line after that uses the full configured delay.
    await countdown(state.turn === 0 ? cfg.firstDelayMs : cfg.delayMs);
    if (!state.running || document.hidden) continue;

    const speaker = state.nextSpeaker;
    const typingEl = addTyping(speaker);
    setStatus(`${managerName(speaker)} is formulating a thought…`);

    let message;
    try {
      message = await requestNextTurn(speaker);
    } catch (err) {
      typingEl.remove();
      if (err.rateLimited) {
        setStatus('Cooling down (rate limit)…', true);
        await sleep(5000);
        continue;
      }
      setStatus(err.message || 'Something went wrong. Retrying…', true);
      await sleep(6000);
      continue;   // keep the show alive through transient errors
    }

    if (!state.running) { typingEl.remove(); return; }

    typingEl.remove();
    addMessage(speaker, message);

    pushLine(speaker, message);
    state.nextSpeaker = speaker === 'A' ? 'B' : 'A';

    // Jordan drops in on a per-API-call cadence (so sometimes after A, sometimes B).
    state.callsSince += 1;
    if (cfg.interjector.enabled && state.callsSince >= state.nextInterjectAt) {
      await interject();
    }
  }
}

// Append a line to the transcript + the sliding context window + the counter.
function pushLine(speaker, text) {
  state.turn += 1;
  els.turnCount.textContent = String(state.turn);
  state.history.push({ speaker, text });
  if (state.history.length > cfg.contextWindow) {
    state.history = state.history.slice(-cfg.contextWindow);
  }
}

// Jordan states his fixed line — no API call. It goes in the chat AND the log, so the
// next manager has to react to "how do we actually scale this?" (and, of course, defer).
async function interject() {
  state.callsSince = 0;
  state.nextInterjectAt = pickInterval();

  await sleep(1400);                       // a beat, so he doesn't stack on the last line
  if (!state.running || document.hidden) return;

  addMessage('C', cfg.interjector.line);
  pushLine('C', cfg.interjector.line);
}

// The sync adjourns after MAX_MESSAGES lines: it never decided anything, and it won't stream
// forever. The viewer can reconvene a fresh block of lines on demand — every reconvene is
// bounded too, so an idle foreground tab can't quietly burn quota.
function adjourn() {
  setLive(false);
  if (els.livePill) els.livePill.textContent = 'ADJOURNED';
  setStatus(`Meeting adjourned after ${state.turn} lines. Nothing was decided.`);
  if (document.getElementById('resume-banner')) return;

  clearEmptyState();
  const banner = document.createElement('div');
  banner.id = 'resume-banner';
  banner.className = 'resume-banner';
  const msg = document.createElement('span');
  msg.className = 'resume-msg';
  msg.textContent = 'The sync has adjourned. No decisions were reached, no action items assigned.';
  const btn = document.createElement('button');
  btn.className = 'btn primary';
  btn.textContent = 'Reconvene the sync ↻';
  btn.addEventListener('click', resume);
  banner.appendChild(msg);
  banner.appendChild(btn);
  els.transcript.appendChild(banner);
  stickToBottom(true);
}

function resume() {
  const banner = document.getElementById('resume-banner');
  if (banner) banner.remove();
  state.stopAt = state.turn + MAX_MESSAGES;   // grant another bounded block
  state.running = true;
  setLive(true);
  loop();
}

async function requestNextTurn(speaker) {
  const resp = await fetch('/api/conversation/next', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({
      speaker,
      topic: null,
      history: state.history,
      turnNumber: state.turn + 1,
    }),
  });

  if (resp.status === 429) {
    const e = new Error('Rate limited'); e.rateLimited = true; throw e;
  }
  const data = await resp.json().catch(() => ({}));
  if (!resp.ok) throw new Error(data.error || `Server error (${resp.status}).`);
  return data.message;
}

// --- Rendering --------------------------------------------------------------

function managerName(s) { return cfg.managers[s]?.name || (s === 'A' ? 'Manager A' : 'Manager B'); }
function managerTitle(s) { return cfg.managers[s]?.title || ''; }
function initials(name) { return name.split(/\s+/).map(w => w[0]).join('').slice(0, 2).toUpperCase(); }

function clearEmptyState() {
  if (els.emptyState && els.emptyState.parentNode) els.emptyState.remove();
}

// Stick to the bottom like a chat app — but only if the viewer hasn't scrolled up to read.
function isNearBottom() {
  const el = els.transcript;
  return el.scrollHeight - el.scrollTop - el.clientHeight < 140;
}
function stickToBottom(force) {
  if (force || isNearBottom()) els.transcript.scrollTop = els.transcript.scrollHeight;
}

function trimDom() {
  const rows = els.transcript.querySelectorAll('.msg-row');
  if (rows.length > MAX_DOM_MESSAGES) {
    for (let i = 0; i < rows.length - MAX_DOM_MESSAGES; i++) rows[i].remove();
  }
}

function buildRow(speaker, extraClass) {
  const side = speaker === 'A' ? 'left' : speaker === 'B' ? 'right' : 'center';
  const tone = speaker === 'A' ? 'a' : speaker === 'B' ? 'b' : 'c';
  const row = document.createElement('div');
  row.className = `msg-row ${side}${extraClass ? ' ' + extraClass : ''}`;
  const avatar = document.createElement('div');
  avatar.className = `avatar ${tone}`;
  avatar.textContent = initials(managerName(speaker));
  const bubble = document.createElement('div');
  bubble.className = 'bubble';
  row.appendChild(avatar);
  row.appendChild(bubble);
  return { row, bubble };
}

function addMessage(speaker, text) {
  clearEmptyState();
  const wasNearBottom = isNearBottom();
  const { row, bubble } = buildRow(speaker);

  const meta = document.createElement('div');
  meta.className = 'meta';
  meta.innerHTML = `<span class="name">${escapeHtml(managerName(speaker))}</span>` +
    `<span class="title">${escapeHtml(managerTitle(speaker))}</span>`;
  const body = document.createElement('div');
  body.className = 'text';
  body.textContent = text;

  bubble.appendChild(meta);
  bubble.appendChild(body);
  els.transcript.appendChild(row);
  trimDom();
  stickToBottom(wasNearBottom);
  setStatus('Meeting in progress. Nothing decided yet.');
  return row;
}

function addTyping(speaker) {
  clearEmptyState();
  const wasNearBottom = isNearBottom();
  const { row, bubble } = buildRow(speaker, 'typing');
  bubble.innerHTML = '<div class="dots"><span></span><span></span><span></span></div>';
  els.transcript.appendChild(row);
  stickToBottom(wasNearBottom);
  return row;
}

function setStatus(text, isError = false) {
  els.status.textContent = text;
  els.status.classList.toggle('error', isError);
}

function setLive(on) {
  if (!els.livePill) return;
  els.livePill.textContent = on ? 'LIVE SYNC' : 'PAUSED';
  els.livePill.classList.toggle('paused', !on);
}

function escapeHtml(s) {
  return String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
}

function sleep(ms) { return new Promise(r => setTimeout(r, ms)); }

// Countdown that shows the wait ticking down, and bails early if the tab is hidden.
async function countdown(ms) {
  let remaining = Math.ceil(ms / 1000);
  while (remaining > 0 && state.running) {
    if (document.hidden) return;
    setStatus(`Next line in ${remaining}s…`);
    await sleep(1000);
    remaining -= 1;
  }
}

boot();
