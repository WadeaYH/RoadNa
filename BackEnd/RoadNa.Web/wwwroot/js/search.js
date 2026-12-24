"use strict";

// The search box of the staff and crew screens (Views/Shared/Sidebars/_Search.cshtml). It asks GET /search as the person
// types and lists what their role may open. Everything found is written as text, never as HTML.
(() => {
  const MIN = 2, WAIT = 250;
  const GROUPS = [["reports", "Reports"], ["crews", "Crews"], ["vehicles", "Vehicles"]];

  document.querySelectorAll("[data-find]").forEach((find) => {
    const input = find.querySelector("input"), box = find.querySelector(".find__box");
    const state = find.querySelector(".find__state"), list = find.querySelector(".find__list");
    const status = find.querySelector("[data-find-status]");
    let timer = 0, request = null, options = [], active = -1, asked = "";

    const show = (on) => {
      box.hidden = !on;
      input.setAttribute("aria-expanded", String(on));
      if (!on) mark(-1);
    };
    // The visible line and what a screen reader hears
    const say = (line, spoken = line) => {
      state.textContent = line;
      state.hidden = !line;
      status.textContent = spoken;
    };
    function mark(index) {
      active = index;
      options.forEach((o, i) => o.setAttribute("aria-selected", String(i === index)));
      if (index < 0) input.removeAttribute("aria-activedescendant");
      else { input.setAttribute("aria-activedescendant", options[index].id); options[index].scrollIntoView({ block: "nearest" }); }
    }

    const line = (tag, className, text) => Object.assign(document.createElement(tag), { className, textContent: text });
    function draw(found) {
      options = [];
      const parts = [];
      for (const [key, title] of GROUPS) {
        const hits = found[key] ?? [];
        if (!hits.length) continue;
        const group = line("div", "find__group", "");
        group.setAttribute("role", "group");
        group.setAttribute("aria-label", title);
        const head = line("p", "find__head", title);
        head.setAttribute("aria-hidden", "true");
        group.append(head);
        for (const hit of hits) {
          // Only addresses of this site are ever followed
          const url = typeof hit.url === "string" && hit.url.startsWith("/") && !hit.url.startsWith("//") ? hit.url : null;
          const row = line(url ? "a" : "div", "find__option", "");
          row.setAttribute("role", "option");
          if (url) { row.href = url; row.tabIndex = -1; options.push(row); row.id = `${list.id}-${options.length}`; row.setAttribute("aria-selected", "false"); }
          else row.setAttribute("aria-disabled", "true");
          row.append(line("strong", "", hit.title), line("span", "", hit.detail));
          group.append(row);
        }
        parts.push(group);
      }
      list.replaceChildren(...parts);
      active = -1;
      input.removeAttribute("aria-activedescendant");
      const count = list.querySelectorAll(".find__option").length;
      say(count ? "" : "Nothing found", count ? `${count} ${count === 1 ? "result" : "results"}` : "Nothing found");
    }

    const stop = () => { clearTimeout(timer); request?.abort(); request = null; };
    async function ask(words) {
      request?.abort();
      const mine = request = new AbortController();
      try {
        const response = await fetch(`/search?q=${encodeURIComponent(words)}`, { credentials: "same-origin", headers: { Accept: "application/json" }, signal: mine.signal });
        if (!response.ok || !response.headers.get("content-type")?.includes("json")) throw new Error("no answer");
        const found = await response.json();
        if (mine === request) { asked = words; draw(found); }
      } catch {
        if (mine !== request || mine.signal.aborted) return;
        list.replaceChildren();
        options = [];
        asked = "";
        say("Could not search. Check your connection and try again.");
      }
    }

    function typed() {
      const words = input.value.trim();
      stop();
      if (words.length < MIN) { list.replaceChildren(); options = []; asked = ""; say("", ""); show(false); return; }
      if (words !== asked) { list.replaceChildren(); options = []; asked = ""; say("Searching…"); }
      show(true);
      if (words !== asked) timer = setTimeout(() => ask(words), WAIT);
    }

    input.addEventListener("input", typed);
    input.addEventListener("focus", () => { if (input.value.trim().length >= MIN) typed(); });
    input.addEventListener("keydown", (e) => {
      if ((e.key === "ArrowDown" || e.key === "ArrowUp") && options.length) {
        e.preventDefault();
        show(true);
        const step = e.key === "ArrowDown" ? 1 : -1;
        mark(active < 0 ? (step > 0 ? 0 : options.length - 1) : (active + step + options.length) % options.length);
      } else if (e.key === "Enter") {
        e.preventDefault();
        if (!box.hidden && options.length) window.location.assign(options[Math.max(active, 0)].href);
      } else if (e.key === "Escape") {
        e.preventDefault();   // the drawer and full map wait their turn
        if (!box.hidden) show(false);
        else { input.value = ""; input.blur(); }
      }
    });
    find.addEventListener("focusout", (e) => { if (!find.contains(e.relatedTarget)) { stop(); show(false); } });
    // A press on a result must not take the focus from the box before the link is followed
    box.addEventListener("pointerdown", (e) => e.preventDefault());
  });
})();
