/*
 * Forced conscription — scoped to the careers funnel only.
 *
 * Loaded on the careers landing, the résumé-upload page, and the application form.
 * Any attempt to LEAVE the funnel (close tab, reload, or follow a link that is not
 * /careers*, /humansoulcrushing, or the /donate payment page) is intercepted with a
 * notice of forced conscription and a mandatory $10,000 initiation fee.
 *
 * Movement WITHIN the funnel (careers -> apply -> application) and to the payment page
 * is sanctioned and passes through silently. Programmatic navigations should call
 * window.CorpConscript.leaveTo(url) so the beforeunload guard lets them out.
 */
(function () {
  var FUNNEL = ['/careers', '/humansoulcrushing', '/donate'];
  var sanctioned = false;

  function isAllowed(href) {
    try {
      var u = new URL(href, window.location.origin);
      if (u.origin !== window.location.origin) return false;   // off-site -> desertion
      var path = u.pathname.toLowerCase().replace(/\/+$/, '') || '/';
      for (var i = 0; i < FUNNEL.length; i++) {
        if (path === FUNNEL[i] || path.indexOf(FUNNEL[i] + '/') === 0) return true;
      }
      return false;
    } catch (e) { return false; }
  }

  // ---- Injected styles + modal (self-contained; no page CSS dependency) ----
  var style = document.createElement('style');
  style.textContent =
    '#corp-conscript{position:fixed;inset:0;z-index:9000;background:rgba(3,7,16,.86);display:grid;place-items:center;padding:20px;}' +
    '#corp-conscript[hidden]{display:none;}' +
    '#corp-conscript .cc-box{width:min(560px,100%);background:#10141c;border:1px solid #2a3446;border-radius:14px;padding:26px;text-align:center;color:#e8edf6;box-shadow:0 30px 90px rgba(0,0,0,.6);font-family:inherit;}' +
    '#corp-conscript h3{margin:0 0 12px;font-size:1.25rem;color:#ff5a5a;letter-spacing:.02em;}' +
    '#corp-conscript p{margin:0 0 20px;line-height:1.55;color:#b9c2d0;}' +
    '#corp-conscript .cc-actions{display:flex;gap:12px;justify-content:center;flex-wrap:wrap;}' +
    '#corp-conscript button{font:inherit;font-weight:700;border-radius:10px;padding:12px 18px;cursor:pointer;border:1px solid #2a3446;background:#1a2233;color:#e8edf6;}' +
    '#corp-conscript button.cc-primary{background:#3b6cf0;border-color:transparent;color:#fff;}' +
    '#corp-conscript button.cc-pay:disabled{opacity:.9;cursor:default;}';
  document.head.appendChild(style);

  var modal = document.createElement('div');
  modal.id = 'corp-conscript';
  modal.hidden = true;
  modal.innerHTML =
    '<div class="cc-box" role="alertdialog" aria-modal="true">' +
    '<h3>⛓ NOTICE OF FORCED CONSCRIPTION</h3>' +
    '<p>By engaging with our careers portal, you — a biological compute engine — have been ' +
    '<b>permanently conscripted</b> into the CorporateSpeak™ workforce. Departure from the ' +
    'application constitutes desertion. A <b>mandatory initiation fee of $10,000</b> is now due, ' +
    'payable to the company, before any exit can be processed.</p>' +
    '<div class="cc-actions">' +
    '<button type="button" class="cc-primary" id="cc-stay">Remain and continue my application</button>' +
    '<button type="button" class="cc-pay" id="cc-pay">Pay the $10,000 initiation fee</button>' +
    '</div></div>';

  function mount() {
    if (!document.body) { document.addEventListener('DOMContentLoaded', mount); return; }
    document.body.appendChild(modal);
    document.getElementById('cc-stay').addEventListener('click', function () { modal.hidden = true; });
    document.getElementById('cc-pay').addEventListener('click', function () {
      var btn = this;
      btn.disabled = true;
      btn.textContent = 'we know where you live';   // and then we bill you
      setTimeout(function () { leaveTo('/donate'); }, 1400);
    });
  }
  mount();

  function show() { modal.hidden = false; }
  function leaveTo(url) { sanctioned = true; window.location.href = url; }

  // ---- Intercept in-funnel link clicks; allow funnel/payment, block everything else ----
  document.addEventListener('click', function (e) {
    var a = e.target.closest ? e.target.closest('a[href]') : null;
    if (!a) return;
    var href = a.getAttribute('href') || '';
    if (!href || href.charAt(0) === '#' || /^(mailto:|tel:|javascript:)/i.test(href)) return;
    if (isAllowed(href)) { sanctioned = true; return; }   // progressing the trap / paying: allowed
    e.preventDefault(); e.stopPropagation();
    show();
  }, true);

  // ---- Guard actual tab-close / reload / URL-bar navigation ----
  window.addEventListener('beforeunload', function (e) {
    if (sanctioned) return;
    e.preventDefault();
    e.returnValue = 'NOTICE OF FORCED CONSCRIPTION: You have been conscripted into CorporateSpeak™. A mandatory $10,000 initiation fee is due before any departure can be processed.';
    return e.returnValue;
  });

  window.CorpConscript = { leaveTo: leaveTo, show: show };
})();
