/* RoadNa JO: lists with pages. The server does the search, the filters and the pages; this script keeps the address in step
   and replaces only the parts marked data-list, so typing is never interrupted. Without it the links and the GET form work
   as they are. A page script that must act on the new rows listens for "list:swapped" on document. */
(() => {
  "use strict";
  const form = () => document.querySelector("form[data-list-form]");
  if (!document.querySelector("[data-list]")) return;

  let timer = 0, running = null, shown = location.pathname + location.search;
  // The page bar that is on screen: a page can have two lists, one of them in a closed tab.
  const count = (part) => [...(part ?? document).querySelectorAll(".pager__count")].find((line) => line.offsetParent)?.textContent;
  const live = Object.assign(document.createElement("p"), { className: "sr-only" });
  live.setAttribute("role", "status");
  document.body.append(live);

  // The fields of the form follow the address; the field being typed in is left alone.
  const fill = (url) => {
    for (const field of form()?.elements ?? []) {
      if (!field.name || field === document.activeElement || field.name === "__RequestVerificationToken") continue;
      field.value = url.searchParams.get(field.name) ?? "";
      if (field.tagName === "SELECT") field.dispatchEvent(new CustomEvent("select:sync", { bubbles: true }));
    }
  };

  async function load(url, how, paged) {
    running?.abort();
    const mine = running = new AbortController();
    const parts = [...document.querySelectorAll("[data-list]")];
    parts.forEach((part) => part.setAttribute("aria-busy", "true"));
    // Most answers come at once. Only a slow one shows grey shapes where the rows will be.
    const slow = setTimeout(() => { if (running === mine) parts.forEach((part) => part.classList.add("is-grey")); }, 400);
    try {
      const response = await fetch(url, { credentials: "same-origin", signal: mine.signal, headers: { Accept: "text/html" } });
      if (!response.ok || new URL(response.url).pathname !== url.pathname) throw new Error("not this list");
      const doc = new DOMParser().parseFromString(await response.text(), "text/html");
      const held = document.activeElement?.closest("[data-list]") ? document.activeElement.getAttribute("href") || `#${document.activeElement.id}` : null;
      const incoming = parts.map((part) => [part, doc.querySelector(`[data-list="${part.dataset.list}"]`)]);
      if (incoming.some(([, next]) => !next)) throw new Error("the page changed");
      incoming.forEach(([part, next]) => {
        // An empty list that stays empty while someone types does not draw its road again.
        next.classList.toggle("is-still", Boolean(part.querySelector(".road-icon")));
        // The totals above a list: the page shows the old number for a moment, then the digits that changed roll.
        const totals = [...part.querySelectorAll(".fig strong")], fresh = [...next.querySelectorAll(".fig strong")];
        const values = fresh.map((total) => total.textContent.trim());
        if (totals.length === fresh.length) fresh.forEach((total, i) => { total.textContent = totals[i].textContent.trim(); });
        part.replaceWith(next);
        fresh.forEach((total, i) => window.RoadNa.roll(total, values[i]));
      });
      history[how](null, "", url);
      shown = url.pathname + url.search;
      fill(url);
      if (held) (held.startsWith("#") ? document.querySelector(held.length > 1 ? held : null) : document.querySelector(`[data-list] a[href="${CSS.escape(held)}"]`))?.focus();
      live.textContent = (paged && count(document.querySelector(`[data-list="${paged}"]`))) || count() || "Nothing found";
      document.dispatchEvent(new CustomEvent("list:swapped", { detail: { url } }));
    } catch (error) {
      if (error.name !== "AbortError") location.assign(url);   // the server decides: sign in again, or an error page
    } finally {
      clearTimeout(slow);
      if (running === mine) document.querySelectorAll("[data-list]").forEach((part) => { part.removeAttribute("aria-busy"); part.classList.remove("is-grey"); });
    }
  }

  // A new search or filter has no page number, so it starts again at page 1.
  const fromForm = () => {
    const url = new URL(form().getAttribute("action") || location.pathname, location.href);
    for (const [name, value] of new FormData(form())) if (String(value).trim() !== "" && name !== "__RequestVerificationToken") url.searchParams.set(name, value);
    return url;
  };

  document.addEventListener("input", (event) => {
    if (!event.target.matches("form[data-list-form] input[type=search]")) return;
    clearTimeout(timer);
    timer = setTimeout(() => load(fromForm(), "replaceState"), 300);
  });
  document.addEventListener("change", (event) => {
    // A date that is only half typed is not in the allowed range yet.
    if (event.target.matches("form[data-list-form] select") || (event.target.matches("form[data-list-form] input[type=date]") && event.target.checkValidity())) load(fromForm(), "pushState");
  });
  document.addEventListener("submit", (event) => {
    if (!event.target.matches("form[data-list-form]")) return;
    event.preventDefault();
    clearTimeout(timer);
    load(fromForm(), "pushState");
  });
  document.addEventListener("click", (event) => {
    const link = event.target.closest?.("a[data-list-link]");
    if (!link || event.button || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    clearTimeout(timer);
    const url = new URL(link.href);
    const paged = link.closest(".pager")?.closest("[data-list]")?.dataset.list;
    load(url, "pushState", paged).then(() => {
      // After a page change, start reading at the top of that list.
      if (!paged) return;
      const region = document.querySelector(`[data-list="${paged}"]`);
      const top = region?.dataset.listTop ? document.querySelector(region.dataset.listTop) : region;
      if (top && top.getBoundingClientRect().top < 0) top.scrollIntoView({ block: "start" });
    });
  });
  // After an action a page script asks for the same page again: rows, totals and page bar together.
  document.addEventListener("list:reload", (event) => { event.detail.promise = load(new URL(location.href), "replaceState"); });
  // Back and Forward: draw the page the address names.
  addEventListener("popstate", () => { if (location.pathname + location.search !== shown) location.reload(); });
})();
