/* RoadNa JO: dropdowns with a search box. A list with more than 10 choices, or one that asks the server (data-pick-url), gets
   a button that looks like the closed box and a list with a search field. The real <select> stays in the form, hidden, and keeps
   the value, so forms and page scripts work as before. Short lists stay the browser's own (css/select.css).
   For a list that asks the server: data-pick-url answers ?q= with [{ id, number, title, area }]; data-pick-prefix is put before
   the id to make the value, and data-pick-group names the group those choices belong to. */
(() => {
  "use strict";
  if (!("showPopover" in HTMLElement.prototype)) return;   // an older browser keeps its normal list
  const LIMIT = 10;
  const picks = new WeakMap();
  let made = 0;

  // "Al-Husn" is found by "husn", "al husn", "alhusn" and "AL-HUSN"; in Arabic the forms of alef are one letter.
  const fold = (text) => text.toLowerCase()
    .replace(/[\u064B-\u065F\u0670\u0640]/g, "")           // Arabic marks
    .replace(/[\u0622\u0623\u0625\u0671]/g, "\u0627")      // the forms of alef
    .replace(/[\u2010-\u2015\u2212_-]+/g, "-")             // every kind of dash
    .replace(/['\u2018\u2019`]/g, "");
  const forms = (text) => {
    const plain = fold(text);
    return [plain.replace(/-/g, " "), plain.replace(/[-\s]/g, ""), plain.replace(/(^|[\s(])(al|el)[-\s]+/g, "$1")].join("\n");
  };
  const wordsOf = (query) => {
    const words = fold(query).split(/[-\s]+/).filter(Boolean);
    return words.filter((word, i) => !((word === "al" || word === "el") && i < words.length - 1));
  };

  // The words of a label, without the list and the button that may sit inside it.
  const nameOf = (select) => {
    const label = select.labels?.[0];
    const words = label && [...label.childNodes].filter((n) => !(n.nodeType === 1 && n.matches("select, button, .pick__pop")))
      .map((n) => n.textContent).join(" ").replace(/\s+/g, " ").trim();
    return words || select.getAttribute("aria-label") || "Choose";
  };
  const make = (tag, props = {}, attributes = {}) => {
    const node = Object.assign(document.createElement(tag), props);
    Object.entries(attributes).forEach(([name, value]) => node.setAttribute(name, value));
    return node;
  };

  function enhance(select) {
    if (picks.has(select) || select.multiple || select.size > 1) return;
    const url = select.dataset.pickUrl;
    if (!url && select.options.length <= LIMIT) return;

    const id = select.id || (select.id = `pick-${++made}`);
    const name = nameOf(select);
    const prefix = select.dataset.pickPrefix || "";
    const text = make("span");
    const button = make("button", { type: "button", className: `${select.className} pick__button`, id: `${id}-pick` }, { "aria-haspopup": "dialog", "aria-expanded": "false" });
    button.append(text);
    const pop = make("div", { className: "pick__pop", id: `${id}-pop`, popover: "auto" }, { role: "dialog", "aria-label": name });
    // Not type="search": the page's own search field is that one (js/list.js).
    const search = make("input", { type: "text", className: "pick__search", placeholder: "Search", autocomplete: "off", spellcheck: false, inputMode: "search" },
      { role: "combobox", "aria-controls": `${id}-list`, "aria-expanded": "true", "aria-autocomplete": "list", "aria-label": `Search: ${name}` });
    const note = make("p", { className: "pick__note", hidden: true });
    const list = make("ul", { className: "pick__list", id: `${id}-list`, tabIndex: -1 }, { role: "listbox", "aria-label": name });
    const status = make("p", { className: "sr-only" }, { role: "status" });
    pop.append(search, note, list, status);
    button.popoverTargetElement = pop;

    let rows = [], active = -1, found = null, failed = false, timer = 0, asking = null;

    const sync = () => {
      const chosen = select.selectedOptions[0]?.textContent ?? "";
      text.textContent = chosen;
      button.setAttribute("aria-label", `${name}: ${chosen}`);
      button.disabled = select.disabled;
      button.hidden = select.hidden;
      for (const attribute of ["aria-invalid", "aria-describedby"]) {
        if (select.hasAttribute(attribute)) button.setAttribute(attribute, select.getAttribute(attribute));
        else button.removeAttribute(attribute);
      }
    };

    const fromSelect = () => [...select.querySelectorAll("option")].filter((o) => !o.hidden).map((o) => ({
      value: o.value, text: o.textContent, note: o.dataset.note || "", disabled: o.disabled,
      group: o.parentElement.tagName === "OPTGROUP" ? o.parentElement.label : "",
    }));
    // The choices for what is typed: from the list itself, and for a server list also the server's answer.
    const matching = () => {
      const query = search.value.trim();
      const all = fromSelect();
      if (!query) return all;
      const words = wordsOf(query);
      const here = all.filter((row) => { const hay = forms(`${row.text} ${row.note}`); return words.every((word) => hay.includes(word)); });
      if (!url || query.length < 2) return here;
      const fixed = all.filter((row) => (row.value === "" || !row.value.startsWith(prefix)) && here.some((h) => h.value === row.value));
      return [...fixed.filter((row) => row.value === ""), ...(found ?? []), ...fixed.filter((row) => row.value !== "")];
    };

    const setActive = (index, scroll = true) => {
      active = rows.length ? Math.max(0, Math.min(index, rows.length - 1)) : -1;
      const items = list.querySelectorAll(".pick__option");
      items.forEach((item, i) => item.classList.toggle("is-active", i === active));
      const current = items[active];
      for (const field of [search, list]) {
        if (current) field.setAttribute("aria-activedescendant", current.id); else field.removeAttribute("aria-activedescendant");
      }
      if (scroll) current?.scrollIntoView({ block: "nearest" });
    };

    const tell = (words, action, run) => {
      note.hidden = !words;
      note.replaceChildren(document.createTextNode(words));
      if (action) {
        const again = make("button", { type: "button", className: "pick__again", textContent: action });
        again.addEventListener("click", run);
        note.append(again);
      }
    };

    function render() {
      const query = search.value.trim();
      const waiting = Boolean(url) && query.length >= 2 && found === null && !failed;
      rows = waiting || failed ? [] : matching();
      let group = "";
      const items = [];
      rows.forEach((row, i) => {
        if (row.group !== group) {
          group = row.group;
          if (group) items.push(make("li", { className: "pick__group", textContent: group }, { role: "presentation" }));
        }
        const item = make("li", { className: "pick__option", id: `${id}-o${i}`, textContent: row.text }, { role: "option", "aria-selected": String(row.value === select.value) });
        if (row.note) item.append(make("small", { textContent: row.note }));
        if (row.disabled) item.setAttribute("aria-disabled", "true");
        item.dataset.index = String(i);
        items.push(item);
      });
      list.replaceChildren(...items);

      const count = `${rows.length} ${rows.length === 1 ? "result" : "results"}`;
      if (waiting) tell("Searching…");
      else if (failed) tell("Could not search.", "Try again", () => { ask(); search.focus(); });
      else if (!rows.length) tell("No match", "Clear", () => { search.value = ""; ask(); search.focus(); });
      else tell("");
      status.textContent = waiting ? "Searching" : failed ? "Could not search" : rows.length ? count : "No match";
      const chosen = rows.findIndex((row) => row.value === select.value);
      setActive(chosen < 0 ? 0 : chosen);
    }

    // Typing: a server list waits 250 ms and drops the question before it.
    function ask() {
      clearTimeout(timer);
      asking?.abort();
      found = null;
      failed = false;
      render();
      const query = search.value.trim();
      if (!url || query.length < 2) return;
      timer = setTimeout(async () => {
        const mine = asking = new AbortController();
        try {
          const response = await fetch(`${url}?q=${encodeURIComponent(query)}`, { credentials: "same-origin", signal: mine.signal, headers: { Accept: "application/json" } });
          if (!response.ok) throw new Error("no answer");
          const answer = await response.json();
          if (mine.signal.aborted) return;
          found = answer.map((r) => ({ value: `${prefix}${r.id}`, text: `${r.number}: ${r.title}`, note: r.area || "", group: select.dataset.pickGroup || "" }));
        } catch (error) {
          if (error.name === "AbortError") return;
          failed = true;
        }
        render();
      }, 250);
    }

    function choose(row) {
      if (!row || row.disabled) return;
      if (![...select.options].some((o) => o.value === row.value)) {
        // Found on the server: it joins the list, so it stays visible and the form can send it.
        const option = new Option(row.text, row.value);
        if (row.note) option.dataset.note = row.note;
        const group = row.group && [...select.querySelectorAll("optgroup")].find((g) => g.label === row.group);
        (group || select).append(option);
      }
      const changed = select.value !== row.value;
      select.value = row.value;
      pop.hidePopover();
      button.focus();
      if (changed) {
        select.dispatchEvent(new Event("input", { bubbles: true }));
        select.dispatchEvent(new Event("change", { bubbles: true }));
      }
    }

    function place() {
      // On a small touch screen the list stands at the top, clear of the keyboard.
      const sheet = matchMedia("(pointer: coarse)").matches && innerWidth < 700;
      pop.classList.toggle("pick__pop--sheet", sheet);
      if (sheet) { pop.removeAttribute("style"); return; }
      const box = button.getBoundingClientRect();
      const width = Math.min(Math.max(box.width, 280), innerWidth - 16);
      const below = innerHeight - box.bottom - 12, above = box.top - 12;
      const up = below < 280 && above > below;
      Object.assign(pop.style, {
        width: `${width}px`,
        left: `${Math.max(8, Math.min(box.left, innerWidth - width - 8))}px`,
        top: up ? "auto" : `${box.bottom + 4}px`,
        bottom: up ? `${innerHeight - box.top + 4}px` : "auto",
        maxHeight: `${Math.max(160, Math.min(400, up ? above : below))}px`,
      });
    }
    const follow = (event) => { if (!pop.contains(event.target)) place(); };

    pop.addEventListener("beforetoggle", (event) => {
      if (event.newState !== "open") { clearTimeout(timer); asking?.abort(); return; }
      search.value = "";
      found = null;
      failed = false;
      render();
    });
    pop.addEventListener("toggle", (event) => {
      const open = event.newState === "open";
      button.setAttribute("aria-expanded", String(open));
      if (!open) {
        removeEventListener("scroll", follow, true);
        removeEventListener("resize", place);
        if (document.activeElement === document.body) button.focus();
        return;
      }
      place();
      addEventListener("scroll", follow, true);
      addEventListener("resize", place);
      // With a mouse the cursor goes to the search box; on a phone the keyboard waits for a press on it.
      (matchMedia("(pointer: fine)").matches ? search : list).focus({ preventScroll: true });
      setActive(active);
    });
    // What is typed here belongs to this list only, not to the form around it.
    search.addEventListener("input", (event) => { event.stopPropagation(); ask(); });
    search.addEventListener("change", (event) => event.stopPropagation());
    pop.addEventListener("keydown", (event) => {
      const moves = { ArrowDown: 1, ArrowUp: -1, PageDown: 8, PageUp: -8 };
      if (event.key in moves) { event.preventDefault(); setActive(active + moves[event.key]); }
      else if (event.target === list && (event.key === "Home" || event.key === "End")) { event.preventDefault(); setActive(event.key === "Home" ? 0 : rows.length - 1); }
      else if (event.key === "Enter" && !event.target.closest(".pick__again")) { event.preventDefault(); choose(rows[active]); }
      else if (event.key === "Tab" && !note.querySelector("button")) { pop.hidePopover(); button.focus(); }   // then Tab goes on from the box
      else if (event.key === "Escape") event.stopPropagation();   // the list closes, not the window around it
    });
    list.addEventListener("click", (event) => {
      event.preventDefault();   // inside a <label> the click must not go to the label's field
      const item = event.target.closest(".pick__option");
      if (item) choose(rows[Number(item.dataset.index)]);
    });
    list.addEventListener("pointermove", (event) => {
      const item = event.target.closest(".pick__option");
      if (item && Number(item.dataset.index) !== active) setActive(Number(item.dataset.index), false);
    });
    button.addEventListener("keydown", (event) => {
      if (event.key === "ArrowDown" || event.key === "ArrowUp") { event.preventDefault(); pop.showPopover(); }
      else if (event.key.length === 1 && event.key !== " " && !event.ctrlKey && !event.metaKey && !event.altKey) {
        event.preventDefault();
        pop.showPopover();
        search.value = event.key;
        search.focus();
        ask();
      }
    });

    // A page script that sets the value must see it in the box too.
    for (const property of ["value", "selectedIndex"]) {
      const native = Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype, property);
      Object.defineProperty(select, property, {
        configurable: true,
        get() { return native.get.call(this); },
        set(next) { native.set.call(this, next); sync(); },
      });
    }
    new MutationObserver(sync).observe(select, { childList: true, subtree: true, attributes: true, attributeFilter: ["disabled", "hidden", "aria-invalid", "aria-describedby"] });
    select.addEventListener("change", sync);
    select.addEventListener("select:sync", sync);
    select.addEventListener("focus", () => button.focus());

    select.classList.add("pick__native");
    select.tabIndex = -1;
    select.setAttribute("aria-hidden", "true");
    select.after(button);
    (select.closest("label") ?? button).after(pop);
    picks.set(select, { sync });
    sync();
  }

  // Lists drawn or filled later (a page of results, a window, a page script) are looked at too.
  new MutationObserver((records) => {
    for (const record of records) {
      const select = record.target.closest?.("select");
      if (select) enhance(select);
      record.addedNodes.forEach((node) => {
        if (node.nodeType !== 1) return;
        if (node.matches("select")) enhance(node);
        else node.querySelectorAll("select").forEach(enhance);
      });
    }
  }).observe(document.body, { childList: true, subtree: true });
  document.addEventListener("reset", () => setTimeout(() => document.querySelectorAll("select.pick__native").forEach((s) => picks.get(s)?.sync())));
  document.querySelectorAll("select").forEach(enhance);
})();
