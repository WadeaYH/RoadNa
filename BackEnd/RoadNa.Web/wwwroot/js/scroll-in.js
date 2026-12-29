// Headings, cards and pictures come in softly the first time they are scrolled to: once, in under half a second.
// The page is complete without this file. Only what is still below the screen is set 20 px lower, never hidden, so every word can be read at once.
// What is on the screen when the page opens stays where it is, and so does everything a script or a filter puts on the page later.
(() => {
  const PARTS = [
    // the home page; parts with a movement of their own (the tangle, the neighbors, the road of cities, the truck, the photo that wipes) are left out
    ".page-landing main :is(h2, .lead, .figures > div, .broken__kinds, .broken__stage, .how__card:not(:has([data-ba])), .near__map, .near__list, .quotes > li, .vote, .help__rules, .help__scene, .help__list > li, .team__copy, .team__screen, .faq details)",
    // about us (the truck has its own drive: js/public/about.js)
    ".page-about main :is(h2, .silence__text, .sign, .note, .maker__by)",
    // the resident pages (.home-fixed goes sideways on a phone, so it moves as one piece)
    ".res-shell main :is(.rs-card, .rs-row, .rs-h2, .ad-hero, .home-hero, .home-fixed, .rd-photo)",
  ].join();
  const SEEN = .12;                                                            // how much of it must be on the screen
  const calm = matchMedia("(prefers-reduced-motion: reduce)");
  const start = () => {
    if (calm.matches || !("IntersectionObserver" in window)) return;
    const watch = new IntersectionObserver((entries) => {
      let row = null, place = 0;
      entries.forEach((e) => {
        const el = e.target;
        if (!el.hasAttribute("data-below")) {                                 // the first look, before anything was moved (a hidden part has no height)
          if (e.boundingClientRect.height && e.boundingClientRect.top >= e.rootBounds.bottom) el.setAttribute("data-below", ""); else watch.unobserve(el);
          return;
        }
        if (e.intersectionRatio < SEEN) return;
        watch.unobserve(el);
        el.removeAttribute("data-below");
        if (calm.matches) return;
        place = el.parentElement === row ? Math.min(place + 1, 2) : 0;        // neighbors that arrive together follow each other
        row = el.parentElement;
        const from = el.tagName === "IMG" ? { translate: "0 20px", opacity: .4 } : { translate: "0 20px" };
        el.animate([from, {}], { duration: 380, delay: place * 45, easing: "cubic-bezier(.2, .7, .2, 1)", fill: "backwards" });
      });
    }, { threshold: SEEN });
    const all = [...document.querySelectorAll(PARTS)];
    all.filter((el) => !el.parentElement.closest(PARTS)).forEach((el) => watch.observe(el));   // a card moves as one piece
  };
  // After the page's own scripts, which may still draw cards.
  if (document.readyState === "complete") start(); else document.addEventListener("DOMContentLoaded", start, { once: true });
})();
