// CorporationSpeak Holdings, Inc. — Shared Shell, Time-Wasted Counter,
// Modern Web Guidance Responsive Navbar & :user-invalid ARIA Sync

(() => {
  // Conditional Popover API polyfill (only if missing natively)
  if (!Object.hasOwn(HTMLElement.prototype, "popover")) {
    import("https://unpkg.com/@oddbird/popover-polyfill@latest/dist/popover.min.js").catch(() => {});
  }

  const NAV_ITEMS = [
    { href: "/", label: "The Sync" },
    { href: "/hq", label: "HQ" },
    { href: "/faas", label: "Friday aaS" },
    { href: "/greg", label: "Greg" },
    { href: "/nothing", label: "Nothing" },
    { href: "/status", label: "Status" },
    { href: "/enterprise", label: "Enterprise" },
    { href: "/reject", label: "Reject" },
    { href: "/sync", label: "Synergy" },
    { href: "/hold", label: "Hold" },
    { href: "/docs", label: "Docs" },
    { href: "/links", label: "Links" },
    { href: "/random", label: "Random" }
  ];

  function currentPageKey() {
    const p = window.location.pathname.replace(/\/+$/, "") || "/";
    if (p === "/") {
      const sub = window.location.hostname.split(".")[0].toLowerCase();
      if (sub === "hq" || sub === "subdomains") return "/hq";
      if (sub === "faas" || sub === "friday") return "/faas";
      if (sub === "greg" || sub === "rock") return "/greg";
      if (sub === "nothing") return "/nothing";
      if (sub === "status") return "/status";
      if (sub === "enterprise") return "/enterprise";
      if (sub === "careers" || sub === "jobs" || sub === "reject") return "/reject";
      if (sub === "sync" || sub === "synergy") return "/sync";
      if (sub === "hold" || sub === "support") return "/hold";
      if (sub === "docs") return "/docs";
      if (sub === "links" || sub === "portal" || sub === "intranet" || sub === "directory") return "/links";
    }
    if (p.startsWith("/faas") || p.startsWith("/friday")) return "/faas";
    for (const item of NAV_ITEMS) {
      if (item.href !== "/" && p.startsWith(item.href)) return item.href;
    }
    return "/hq";
  }

  function mountShell() {
    const headerHost = document.getElementById("corp-header");
    if (headerHost) {
      const active = currentPageKey();
      const linksHtml = NAV_ITEMS.map((item) => {
        const cur = item.href === active ? ' aria-current="page"' : "";
        return `<li><a href="${item.href}"${cur}>${item.label}</a></li>`;
      }).join("");

      headerHost.innerHTML = `
        <header class="site-header" id="site-header">
          <div class="header-inner" id="header-inner">
            <a class="site-logo" href="/">
              Corporation<span>Speak</span>
              <span class="enterprise-seal" id="enterprise-seal" aria-label="Enterprise Licensed">★ Enterprise</span>
            </a>

            <nav class="site-nav" aria-label="Primary">
              <button
                class="menu-button"
                type="button"
                popovertarget="site-menu"
                popovertargetaction="toggle"
                aria-controls="site-menu"
              >
                <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round">
                  <line x1="4" y1="7" x2="20" y2="7"></line>
                  <line x1="4" y1="12" x2="20" y2="12"></line>
                  <line x1="4" y1="17" x2="20" y2="17"></line>
                </svg>
                <span>Menu</span>
              </button>

              <ul id="site-menu" class="site-menu" popover="auto">
                ${linksHtml}
              </ul>
            </nav>

            <div class="wasted" title="Cumulative time wasted on CorporationSpeak">
              <span class="wasted-label">Time Wasted</span>
              <output id="wasted-clock" aria-live="off">00:00</output>
            </div>
          </div>
        </header>`;

      initResponsiveNavbar();
      syncEnterpriseBadge();
      initWastedClock();
    }

    const footerHost = document.getElementById("corp-footer");
    if (footerHost) {
      footerHost.innerHTML = `
        <footer class="site-footer">
          <div class="wrap footer-inner">
            <div>
              <strong>CorporationSpeak Holdings, Inc.</strong>
              <span class="mono"> — Server: CorporationSpeak/0.0.0 (MiddleManagement)</span>
            </div>
            <div class="footer-links">
              <a href="/">The Sync</a>
              <a href="/hq">Subdomains HQ</a>
              <a href="/nothing">nothing.</a>
              <a href="/greg">greg.</a>
              <a href="/faas">faas.</a>
              <a href="/status">status.</a>
              <a href="/docs">docs.</a>
              <a href="/links">links.</a>
              <a href="/random">random.</a>
            </div>
          </div>
        </footer>`;
    }
  }

  function initResponsiveNavbar() {
    const header = document.getElementById("site-header");
    const inner = document.getElementById("header-inner");
    const menu = document.getElementById("site-menu");
    if (!header || !inner || !menu) return;

    let lastHeaderWidth = 0;

    const measure = () => {
      const width = header.getBoundingClientRect().width;
      const wasWide = header.classList.contains("is-wide");
      if (!wasWide && width <= lastHeaderWidth && lastHeaderWidth > 0) return;
      lastHeaderWidth = width;

      const wasOpen = !wasWide && menu.matches(":popover-open");
      header.classList.add("is-measuring", "is-wide");
      menu.removeAttribute("popover");

      const fits = inner.scrollWidth <= inner.clientWidth + 1;
      if (fits) {
        header.classList.add("is-wide");
      } else {
        header.classList.remove("is-wide");
        menu.setAttribute("popover", "auto");
        if (wasOpen && typeof menu.showPopover === "function") {
          try { menu.showPopover(); } catch {}
        }
      }

      requestAnimationFrame(() => header.classList.remove("is-measuring"));
    };

    const ro = new ResizeObserver(() => measure());
    ro.observe(header);
    ro.observe(menu);
    measure();
  }

  function initWastedClock() {
    const el = document.getElementById("wasted-clock");
    if (!el) return;

    const key = "cs_wasted_start_ms";
    let start = Number(sessionStorage.getItem(key));
    if (!Number.isFinite(start) || start <= 0) {
      start = Date.now();
      sessionStorage.setItem(key, String(start));
    }

    const render = () => {
      const secs = Math.max(0, Math.floor((Date.now() - start) / 1000));
      const m = String(Math.floor(secs / 60)).padStart(2, "0");
      const s = String(secs % 60).padStart(2, "0");
      el.textContent = `${m}:${s}`;
    };
    render();
    setInterval(render, 1000);
  }

  function syncEnterpriseBadge() {
    const seal = document.getElementById("enterprise-seal");
    if (!seal) return;
    const raw = localStorage.getItem("cs_enterprise_license");
    if (!raw) {
      seal.classList.remove("is-active");
      return;
    }
    try {
      const parsed = JSON.parse(raw);
      seal.textContent = `★ ${parsed.tier || "ENTERPRISE"}`;
      seal.title = `Licensed to ${parsed.companyName || "Enterprise"} (${parsed.licenseKey || ""})`;
      seal.classList.add("is-active");
    } catch {
      seal.classList.remove("is-active");
    }
  }

  // Modern Web Guidance: Sync aria-invalid & aria-describedby with :user-invalid
  function initFormValidationSync() {
    const linkError = (el, shown) => {
      const errorId = el.dataset.error;
      if (!errorId) return;
      const ids = (el.getAttribute("aria-describedby") || "")
        .split(/\s+/)
        .filter((id) => id && id !== errorId);
      if (shown) ids.push(errorId);
      if (ids.length) el.setAttribute("aria-describedby", ids.join(" "));
      else el.removeAttribute("aria-describedby");
    };

    const announcer = document.createElement("div");
    announcer.setAttribute("aria-live", "polite");
    announcer.classList.add("visually-hidden");
    document.body.append(announcer);

    let announceTimer;
    let announcedField;
    const flagged = new WeakSet();
    const announced = new WeakSet();

    const spokenText = (node) => {
      const copy = node.cloneNode(true);
      copy.querySelectorAll('[aria-hidden="true"]').forEach((n) => n.remove());
      copy.querySelectorAll('[role="img"][aria-label]').forEach((n) => n.replaceWith(`${n.getAttribute("aria-label")}: `));
      return copy.textContent.replace(/\s+/g, " ").trim();
    };

    const announceError = (el) => {
      const err = document.getElementById(el.dataset.error);
      if (!err) return;
      const label = el.labels?.[0] ? `${spokenText(el.labels[0])}: ` : "";
      clearTimeout(announceTimer);
      announcer.textContent = "";
      announcedField = el;
      announceTimer = setTimeout(() => {
        announcer.textContent = label + spokenText(err);
      }, 500);
    };

    const supportsUserInvalid = CSS.supports("selector(:user-invalid)");
    const syncAria = (el, shouldAnnounce = false) => {
      if (!el?.matches?.("input, select, textarea")) return;
      const invalid = supportsUserInvalid
        ? el.matches(":user-invalid")
        : el.classList.contains("user-invalid-fallback");
      if (invalid) {
        if (shouldAnnounce && !announced.has(el)) {
          announceError(el);
          announced.add(el);
        }
        el.setAttribute("aria-invalid", "true");
        linkError(el, true);
        flagged.add(el);
      } else if (flagged.has(el) || el.getAttribute("aria-invalid") !== "true") {
        el.setAttribute("aria-invalid", "false");
        linkError(el, false);
        flagged.delete(el);
        announced.delete(el);
        if (announcedField === el) {
          clearTimeout(announceTimer);
          announcer.textContent = "";
        }
      }
    };

    document.querySelectorAll("input, select, textarea").forEach((el) => syncAria(el));
    document.addEventListener("blur", (e) => {
      if (!supportsUserInvalid && e.target?.checkValidity) {
        e.target.classList.toggle("user-invalid-fallback", !e.target.validity.valid);
      }
      syncAria(e.target, true);
    }, true);
    document.addEventListener("input", (e) => {
      if (!supportsUserInvalid && e.target?.classList?.contains("user-invalid-fallback")) {
        e.target.classList.toggle("user-invalid-fallback", !e.target.validity.valid);
      }
      if (e.target.hasAttribute("aria-invalid")) syncAria(e.target);
    });
    document.addEventListener("change", (e) => syncAria(e.target, true), true);
    document.addEventListener("invalid", (e) => {
      if (!supportsUserInvalid) e.target.classList.add("user-invalid-fallback");
      announced.add(e.target);
      syncAria(e.target);
    }, true);
    document.addEventListener("reset", (e) => {
      setTimeout(() => [...(e.target.elements || [])].forEach((el) => {
        el.classList.remove("user-invalid-fallback");
        syncAria(el);
      }));
    }, true);
  }

  window.CorpUI = {
    syncEnterpriseBadge,
    escapeHtml(str) {
      return String(str ?? "")
        .replace(/&/g, "&amp;")
        .replace(/</g, "&lt;")
        .replace(/>/g, "&gt;")
        .replace(/"/g, "&quot;")
        .replace(/'/g, "&#39;");
    }
  };

  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", () => {
      mountShell();
      initFormValidationSync();
      mountEnterpriseBloat();
    });
  } else {
    mountShell();
    initFormValidationSync();
    mountEnterpriseBloat();
  }

  function mountEnterpriseBloat() {
    if (window.__csSubdomainBloat) return;
    window.__csSubdomainBloat = true;
    ["/marquee.js?v=2", "/billing.js?v=1", "/wellness.js?v=1", "/telemetry.js?v=1"].forEach((src) => {
      const s = document.createElement("script");
      s.src = src;
      (document.body || document.documentElement).appendChild(s);
    });
  }
})();
