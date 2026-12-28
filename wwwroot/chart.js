// CorporateSpeak — /chart "Executive Dashboard".
// A Chart.js dual-Y-axis line graph engineered to deceive: a REAL financial metric on the
// left axis (currency or %) and a MEANINGLESS buzzword score on the right (arbitrary 1–100),
// plotted across randomly chosen nonsense timeframes and FORCED to cross at least once so the
// board reads a profound, completely fabricated correlation. "Smooth Data" just cranks the
// bezier tension so the lies curve prettier.

const els = {
  title: document.getElementById('chart-title'),
  canvas: document.getElementById('chart-canvas'),
  insight: document.getElementById('chart-insight'),
  badgeScale: document.getElementById('badge-scale'),
  badgeTrend: document.getElementById('badge-trend'),
  generate: document.getElementById('generate-btn'),
  smooth: document.getElementById('smooth-btn'),
  error: document.getElementById('chart-error'),
};

const cfg = {
  realMetrics: ['Quarterly Revenue', 'Gross Margin', 'EBITDA', 'Net Profit', 'Cash Runway'],
  bullshitMetrics: ['Synergy Index', 'Alignment Score', 'Innovation Velocity', 'Stakeholder Delight', 'Thought-Leadership Quotient'],
  timeframes: ['Q3 Pre-Sprint', 'Post-Alignment Phase 2', 'Fiscal Thursday', 'Sprint Zero', 'The Reorg', 'Blackout Week', 'Planning-to-Plan', 'Mid-Cycle Realignment', 'Post-Mortem Phase 1', 'Soft-Launch Window'],
  insights: {
    growth: ['The data clearly indicates a tsunami of unparalleled synergy scaling across the Q3 matrix.'],
    decline: ['As you can see, our strategic divestment in legacy paradigms has successfully minimized our lean footprint.'],
    stagnation: ['We have successfully stabilized the holistic baseline, preparing the runway for dynamic hyper-growth.'],
  },
};

const N = 6;                  // 6 timeframes on the X-axis, per spec
const rnd = (a, b) => a + Math.random() * (b - a);
const pick = (arr) => arr[Math.floor(Math.random() * arr.length)];
const shuffle = (arr) => arr.map((v) => [Math.random(), v]).sort((a, b) => a[0] - b[0]).map((x) => x[1]);

let chart = null;             // the Chart.js instance
let smoothed = false;         // bezier-tension toggle state
let current = null;           // { real, bullshit, category }

async function loadConfig() {
  try {
    const r = await fetch('/api/chart/config');
    const d = await r.json();
    if (d && d.enabled === false) {
      els.error.textContent = 'The dashboard is currently offline for strategic realignment.';
      els.generate.disabled = true; els.smooth.disabled = true;
      return;
    }
    if (d.realMetrics?.length) cfg.realMetrics = d.realMetrics;
    if (d.bullshitMetrics?.length) cfg.bullshitMetrics = d.bullshitMetrics;
    if (d.timeframes?.length) cfg.timeframes = d.timeframes;
    if (d.insights) {
      cfg.insights.growth = d.insights.growth?.length ? d.insights.growth : cfg.insights.growth;
      cfg.insights.decline = d.insights.decline?.length ? d.insights.decline : cfg.insights.decline;
      cfg.insights.stagnation = d.insights.stagnation?.length ? d.insights.stagnation : cfg.insights.stagnation;
    }
  } catch { /* keep fallbacks */ }
}

// --- Formatters ---------------------------------------------------------------
const fmtCurrency = (v) =>
  v >= 1e6 ? '$' + (v / 1e6).toFixed(1) + 'M'
  : v >= 1e3 ? '$' + (v / 1e3).toFixed(0) + 'K'
  : '$' + Math.round(v);
const fmtPercent = (v) => v.toFixed(0) + '%';
const fmtScore = (v) => v.toFixed(0);

// --- Data engine --------------------------------------------------------------
// Both series live in a shared normalized [0.15, 0.85] band. The real metric picks a
// direction; the bullshit metric is given the OPPOSITE net direction so the difference
// changes sign across the window — guaranteeing at least one crossing (IVT). Then each
// normalized series is mapped onto its own independent axis so the crossing is preserved
// visually while the numbers stay wildly, deceptively different.
function buildSeries() {
  const category = pick(['growth', 'decline', 'stagnation']);
  const jitter = () => rnd(-0.05, 0.05);

  // Normalized real series (drives the insight/trend).
  let a0, a1;
  if (category === 'growth') { a0 = 0.15; a1 = 0.85; }
  else if (category === 'decline') { a0 = 0.85; a1 = 0.15; }
  else { a0 = 0.5; a1 = 0.5; }

  const normA = [];
  for (let i = 0; i < N; i++) {
    const t = i / (N - 1);
    normA.push(Math.min(0.98, Math.max(0.02, a0 + (a1 - a0) * t + jitter())));
  }

  // Bullshit series: opposite net direction from real → forced crossing.
  const realNet = a1 - a0;
  const b0 = realNet >= 0 ? 0.85 : 0.15;
  const b1 = realNet >= 0 ? 0.15 : 0.85;
  const normB = [];
  for (let i = 0; i < N; i++) {
    const t = i / (N - 1);
    normB.push(Math.min(0.98, Math.max(0.02, b0 + (b1 - b0) * t + jitter())));
  }

  // Map normalized real onto a currency OR percentage axis.
  const asPercent = Math.random() < 0.5;
  let realLo, realHi;
  if (asPercent) { realHi = rnd(70, 140); realLo = rnd(2, 25); }
  else { realHi = rnd(2e6, 60e6); realLo = realHi * rnd(0.1, 0.25); }
  const realData = normA.map((n) => realLo + n * (realHi - realLo));

  // Map normalized bullshit onto an arbitrary 0–100 score axis.
  const bullshitData = normB.map((n) => n * 100);

  return {
    category,
    asPercent,
    real: { lo: realLo, hi: realHi, data: realData, fmt: asPercent ? fmtPercent : fmtCurrency },
    bullshit: { data: bullshitData },
  };
}

function fill(line, real, bullshit) {
  return line.replace(/\{real\}/g, real).replace(/\{bullshit\}/g, bullshit);
}

// --- Generate + render --------------------------------------------------------
function generate() {
  smoothed = false;
  els.smooth.textContent = '📈 Smooth Data';

  const realName = pick(cfg.realMetrics);
  const bullshitName = pick(cfg.bullshitMetrics);
  const labels = shuffle(cfg.timeframes.slice()).slice(0, N);
  while (labels.length < N) labels.push('Phase ' + (labels.length + 1));

  const s = buildSeries();
  current = { realName, bullshitName, category: s.category };

  els.title.textContent = `${realName} vs. ${bullshitName}`;

  const cssVar = (name, fallback) =>
    getComputedStyle(document.documentElement).getPropertyValue(name).trim() || fallback;
  const grid = cssVar('--border', '#2b3448');
  const muted = cssVar('--muted', '#93a1b8');
  const green = '#25c26e';
  const gold = '#e5a13a';

  const data = {
    labels,
    datasets: [
      {
        label: realName,
        data: s.real.data,
        yAxisID: 'yReal',
        borderColor: green,
        backgroundColor: green + '22',
        borderWidth: 3,
        pointRadius: 3,
        pointBackgroundColor: green,
        tension: 0,
        fill: false,
      },
      {
        label: bullshitName,
        data: s.bullshit.data,
        yAxisID: 'yBullshit',
        borderColor: gold,
        backgroundColor: gold + '22',
        borderWidth: 3,
        pointRadius: 3,
        pointBackgroundColor: gold,
        borderDash: [6, 4],
        tension: 0,
        fill: false,
      },
    ],
  };

  const options = {
    responsive: true,
    maintainAspectRatio: false,
    interaction: { intersect: false, mode: 'index' },
    plugins: {
      legend: { labels: { color: muted, usePointStyle: true, font: { family: 'ui-monospace, monospace' } } },
      tooltip: {
        callbacks: {
          label: (ctx) => ctx.dataset.yAxisID === 'yReal'
            ? `${ctx.dataset.label}: ${s.real.fmt(ctx.parsed.y)}`
            : `${ctx.dataset.label}: ${fmtScore(ctx.parsed.y)}/100`,
        },
      },
    },
    scales: {
      x: {
        grid: { color: grid },
        ticks: { color: muted, maxRotation: 40, minRotation: 40, font: { family: 'ui-monospace, monospace', size: 10 } },
      },
      yReal: {
        type: 'linear',
        position: 'left',
        min: s.real.lo,
        max: s.real.hi,
        grid: { color: grid },
        ticks: { color: green, callback: (v) => s.real.fmt(v), font: { family: 'ui-monospace, monospace' } },
        title: { display: true, text: realName, color: green },
      },
      yBullshit: {
        type: 'linear',
        position: 'right',
        min: 0,
        max: 100,
        grid: { drawOnChartArea: false },
        ticks: { color: gold, callback: (v) => fmtScore(v), font: { family: 'ui-monospace, monospace' } },
        title: { display: true, text: bullshitName + ' (score)', color: gold },
      },
    },
  };

  if (chart) chart.destroy();
  chart = new Chart(els.canvas.getContext('2d'), { type: 'line', data, options });

  els.badgeScale.textContent = '⚠ Dual-axis: independently scaled';
  els.badgeScale.classList.add('warn');
  els.badgeTrend.textContent = 'Correlation: statistically undeniable';

  const pool = cfg.insights[current.category] || cfg.insights.growth;
  els.insight.textContent = '“' + fill(pick(pool), realName, bullshitName) + '”';
}

// "Smooth Data": no new data — just crank the bezier tension so the lies curve prettier.
function smoothData() {
  if (!chart) return;
  smoothed = !smoothed;
  const tension = smoothed ? 0.45 : 0;
  chart.data.datasets.forEach((ds) => { ds.tension = tension; });
  chart.update();
  els.smooth.textContent = smoothed ? '📉 Un-smooth Data' : '📈 Smooth Data';
  els.title.textContent = `${current.realName} vs. ${current.bullshitName}` + (smoothed ? '  ✨' : '');
}

// --- Wire up ------------------------------------------------------------------
els.generate.addEventListener('click', generate);
els.smooth.addEventListener('click', smoothData);

(async function init() {
  await loadConfig();
  if (!els.generate.disabled) generate();
})();
