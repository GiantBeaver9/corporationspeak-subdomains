// CorporateSpeak — shared suite navigation.
// One strip that links to EVERYTHING built, injected on every page below the header so no
// tool is ever more than one click away. The home page already lists everything in its own
// header, so we skip the strip there to avoid a duplicate row.
(function () {
  // Site-wide Bureaucracy-as-a-Service modules load on every page (this runs before the
  // home-page early-return below, so the meter reaches the home page too).
  if (!window.__csBilling) {
    window.__csBilling = true;
    var bs = document.createElement('script');
    bs.src = '/billing.js?v=1';
    (document.body || document.documentElement).appendChild(bs);
    var ws = document.createElement('script');
    ws.src = '/wellness.js?v=1';
    (document.body || document.documentElement).appendChild(ws);
    var ts = document.createElement('script');
    ts.src = '/telemetry.js?v=1';
    (document.body || document.documentElement).appendChild(ts);
  }
})();

(function () {
  var TOOLS = [
    { href: '/', label: 'The Sync', icon: '🔁' },
    { href: '/email', label: 'Email Translator', icon: '✉' },
    { href: '/jiraautomation', label: 'Agile DDoS', icon: '⚙️' },
    { href: '/accomplishment', label: 'Flex', icon: '🏆' },
    { href: '/oracle', label: 'Oracle', icon: '🔮' },
    { href: '/agenda', label: 'Sync-Hole', icon: '🕳️' },
    { href: '/uncode', label: 'Job Security', icon: '🏛️' },
    { href: '/meeting', label: 'Bad Meeting', icon: '📅' },
    { href: '/slogan', label: 'Slogans', icon: '🎰' },
    { href: '/mfc', label: 'Mandatory Fun', icon: '🎉' },
    { href: '/broadcast', label: 'Broadcast', icon: '📣' },
    { href: '/translate', label: 'Translator', icon: '🔤' },
    { href: '/chart', label: 'Dashboard', icon: '📈' },
    { href: '/donate', label: 'Invest', icon: '💸' },
    { href: '/cancel', label: 'Cancel Plan', icon: '🪤' },
    { href: '/consent', label: 'Consent', icon: '🧬' },
    { href: '/values', label: 'Core Synergies', icon: '⛓️' },
    { href: '/glossary', label: 'Glossary', icon: '📖' },
    { href: '/orgchart', label: 'Org Chart', icon: '🏢' },
    { href: '/careers', label: 'Careers', icon: '🧑‍💼' },
    { href: '/contact', label: 'Contact', icon: '📇' },
    { href: '/hq', label: 'Subdomains HQ', icon: '🌐' },
    { href: '/faas', label: 'Friday aaS', icon: '📆' },
    { href: '/greg', label: 'Protect Greg', icon: '🪨' },
    { href: '/nothing', label: 'Nothing', icon: '⭕' },
    { href: '/status', label: 'Status', icon: '🟢' },
    { href: '/enterprise', label: 'Enterprise', icon: '💼' },
    { href: '/reject', label: 'Instant Reject', icon: '🚫' },
    { href: '/sync', label: 'Synergy Room', icon: '⚡' },
    { href: '/hold', label: 'Hold Queue', icon: '☎️' },
    { href: '/docs', label: 'Nothing API Docs', icon: '📜' },
    { href: '/links', label: 'Links Portal', icon: '🔗' },
    { href: '/random', label: 'Random Link', icon: '🎲' },
    { href: '/admin', label: 'Calibrate', icon: '🎛️' },
  ];

  var path = (location.pathname || '/').replace(/\/+$/, '') || '/';
  if (path === '/') return; // home header already links to everything

  var header = document.querySelector('header.app-header');
  if (!header) return;

  var nav = document.createElement('nav');
  nav.className = 'suite-nav';
  nav.setAttribute('aria-label', 'All CorporateSpeak tools');

  TOOLS.forEach(function (t) {
    var a = document.createElement('a');
    a.href = t.href;
    var current = t.href !== '/' && (path === t.href || path.indexOf(t.href + '/') === 0);
    a.className = 'suite-nav-link' + (current ? ' current' : '');
    if (current) a.setAttribute('aria-current', 'page');
    a.innerHTML = '<span class="suite-nav-ico" aria-hidden="true"></span>' + t.label;
    a.querySelector('.suite-nav-ico').textContent = t.icon;
    nav.appendChild(a);
  });

  header.parentNode.insertBefore(nav, header.nextSibling);
})();
