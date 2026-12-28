// CorporateSpeak — the un-closable, suite-wide slogan marquee.
// Uses the gloriously deprecated <marquee> tag for maximum enterprise authenticity.
// Each visitor's session locks onto exactly ONE buzz phrase from the pool and scrolls
// that same phrase across every page for the rest of the session.

(function () {
  const KEY = 'mcse-marquee-phrase';
  const FALLBACK = [
    'Synergizing our collective alignments into an unparalleled corporate force.',
    'Operationalizing tomorrow’s paradigms to weaponize the Q3 innovation tsunami.',
    'Holistically operationalizing nothing, at unprecedented scale.',
  ];

  function chosenPhrase(phrases) {
    // Stable for the whole session — same phrase as the user navigates the suite.
    try {
      const saved = sessionStorage.getItem(KEY);
      if (saved) return saved;
    } catch { /* sessionStorage may be unavailable */ }

    const pool = (phrases && phrases.length) ? phrases : FALLBACK;
    const phrase = pool[Math.floor(Math.random() * pool.length)];
    try { sessionStorage.setItem(KEY, phrase); } catch { /* ignore */ }
    return phrase;
  }

  function build(phrase) {
    // Repeat the one phrase a few times so the scroll is always full.
    const text = ('   ' + phrase + '   ◆').repeat(3) + '   ';

    const bar = document.createElement('div');
    bar.className = 'mcse-marquee';
    const m = document.createElement('marquee');   // the real, deprecated tag. No close button.
    m.setAttribute('behavior', 'scroll');
    m.setAttribute('direction', 'left');
    m.setAttribute('scrollamount', '7');
    m.textContent = text;
    bar.appendChild(m);
    document.body.insertBefore(bar, document.body.firstChild);
  }

  function init() {
    fetch('/api/slogan/config')
      .then((r) => r.json())
      .then((d) => {
        if (d && d.marquee === false) return; // off only if explicitly disabled
        build(chosenPhrase(d && d.phrases));
      })
      .catch(() => build(chosenPhrase(null)));
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', init);
  } else {
    init();
  }
})();
