"use strict";

// "When are you free?": days on a calendar, a period, or days that come back, and about what time. One control for "My days" and for an offer of help:
//   RoadNa.timePick(box, { today: "2026-12-25", button: "Add this time", add: async (time) => true })
// It draws itself in the box. `add` gets the time in the shape of FreeTimeInput and answers true when it was taken; then the choice is empty again.
// The rules and the words are those of Services/Volunteers/FreeTimes.cs, which checks everything again.
(() => {
  const DAY = 86400000, MAX_DATES = 31, MAX_AHEAD = 366;
  const NAMES = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];
  const MONTHS = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];
  const SETS = [["Every weekend", "Weekends", [5, 6]], ["Every weekday", "Weekdays", [0, 1, 2, 3, 4]], ["Every day", "Every day", [0, 1, 2, 3, 4, 5, 6]]];
  const HOURS = [["Morning", 480, 720], ["Afternoon", 720, 1020], ["Evening", 1020, 1260], ["Any time", null, null]];
  const KINDS = [["dates", "i-calendar", "Specific days", "Pick them on the calendar"], ["period", "i-swap-vert", "A period", "From one date to another"], ["repeat", "i-refresh", "Repeats", "Like every Monday"]];

  // A day is a number (days since 1970), so there are no clocks and no time zones in the sums.
  const num = (iso) => Date.parse(`${iso}T00:00:00Z`) / DAY;
  const at = (n) => new Date(n * DAY);
  const iso = (n) => at(n).toISOString().slice(0, 10);
  const week = (n) => at(n).getUTCDay();
  const sunday = (n) => n - week(n);
  const join = (list) => (list.length < 2 ? list.join("") : `${list.slice(0, -1).join(", ")} and ${list.at(-1)}`);
  const date = (n, today) => `${at(n).getUTCDate()} ${MONTHS[at(n).getUTCMonth()]}${Math.abs(n - today) > 300 ? ` ${at(n).getUTCFullYear()}` : ""}`;
  const clock = (m) => (m === 0 || m === 1440 ? "midnight" : `${Math.floor(m / 60) % 12 || 12}:${String(m % 60).padStart(2, "0")} ${m < 720 ? "am" : "pm"}`);
  const same = (a, b) => a.length === b.length && a.every((x) => b.includes(x));
  const icon = (name, size) => `<svg class="icon" width="${size}" height="${size}" aria-hidden="true" focusable="false"><use href="#${name}"/></svg>`;

  window.RoadNa.timePick = (box, { today: start, button, add }) => {
    const today = num(start), last = today + MAX_AHEAD;
    let kind = "dates", month = today, focus = today;
    let dates, from, until, days, every, skip, hours;   // skip: "every second week" starts one week later
    const clear = () => { dates = []; from = until = null; days = []; every = 1; skip = false; hours = [null, null]; };
    clear();

    // The first of the chosen days of the week from today on, or one week later when that week was chosen.
    const first = (later = every === 2 && skip) => {
      if (!days.length) return null;
      let n = today;
      while (!days.includes(week(n))) n += 1;
      if (later) { n = sunday(n) + 7; while (!days.includes(week(n))) n += 1; }
      return n;
    };
    const covers = (n) => (kind === "dates" ? dates.includes(n)
      : kind === "period" ? from !== null && n >= from && n <= (until ?? from)
        : days.includes(week(n)) && n >= first() && (until === null || n <= until) && ((sunday(n) - sunday(first())) / 7) % every === 0);
    const ready = () => (kind === "dates" ? dates.length > 0 : kind === "period" ? until !== null : days.length > 0);

    const words = () => {
      const when = hours[0] === null ? "any time" : `about ${clock(hours[0])} to ${clock(hours[1])}`;
      const on = (list) => (list.length === 1 ? `On ${NAMES[week(list[0])]} ${date(list[0], today)}`
        : list.length <= 4 ? `On ${join(list.map((n) => date(n, today)))}` : `On ${list.slice(0, 3).map((n) => date(n, today)).join(", ")} and ${list.length - 3} more days`);
      if (kind === "dates") return `${on(dates)}, ${when}`;
      if (kind === "period") return `${from === until ? on([from]) : `From ${date(from, today)} to ${date(until, today)}`}, ${when}`;
      const second = every === 2, sorted = [...days].sort();
      const which = days.length === 7 ? (second ? "Every day of every second week" : "Every day") : same(days, SETS[0][2]) ? (second ? "Every second weekend" : "Every weekend")
        : same(days, SETS[1][2]) ? (second ? "Every weekday of every second week" : "Every weekday") : `${second ? "Every second week on" : "Every"} ${join(sorted.map((d) => NAMES[d]))}`;
      return `${which}${second ? `, next on ${date(first(), today)}` : ""}${until !== null ? `, until ${date(until, today)}` : ""}, ${when}`;
    };
    const missing = () => (kind === "dates" ? "Pick the days you are free." : kind === "period" ? (from === null ? "Pick the first day." : "Now pick the last day.") : "Choose the days that repeat.");

    // ---------- Drawing ----------
    box.classList.add("tp");
    box.innerHTML = `<div class="tp__kinds" role="group" aria-label="How do you want to say it?">${KINDS.map(([id, sign, name, line]) => `<button type="button" data-kind="${id}">${icon(sign, 22)}<strong>${name}</strong><small>${line}</small></button>`).join("")}</div>
      <div class="tp__days"><div class="tp__side"></div>
        <div class="tp__cal"><div class="tp__month"><button type="button" class="tp__turn" data-turn="-1" aria-label="Month before">${icon("i-chevron-left", 22)}</button><strong aria-live="polite"></strong><button type="button" class="tp__turn" data-turn="1" aria-label="Next month">${icon("i-chevron-right", 22)}</button></div>
          <div class="tp__week" aria-hidden="true">${NAMES.map((n) => `<span>${n.slice(0, 3)}</span>`).join("")}</div><div class="tp__grid" role="group" aria-label="Calendar"></div></div></div>
      <div class="tp__hours"><div class="tp__top"><h3>About what time?</h3><div class="rs-picks" role="group" aria-label="Time of day">${HOURS.map(([name], i) => `<button type="button" class="tp__pill" data-hours="${i}">${name}</button>`).join("")}</div></div>
        <div class="tp__set">${["From", "To"].map((name, i) => `<div class="tp__field"><span>${name}</span><div class="tp__step"><button type="button" data-step="-30" data-end="${i}" aria-label="${name}: 30 minutes earlier">${icon("i-remove", 30)}</button><b role="spinbutton" tabindex="0" data-end="${i}" aria-label="${name}" aria-valuemin="0" aria-valuemax="1440"></b><button type="button" data-step="30" data-end="${i}" aria-label="${name}: 30 minutes later">${icon("i-add", 30)}</button></div></div>`).join("")}
          <div class="tp__bar" aria-hidden="true"><div>${"<i></i>".repeat(17)}</div><p><span>6 am</span><span>Noon</span><span>6 pm</span><span>11 pm</span></p></div></div>
        <p class="rs-muted">About these hours is fine. They help us suggest the right work. They never stop you from joining.</p></div>
      <div class="tp__say"><p aria-live="polite"></p><button type="button" class="rs-btn rs-btn--teal" data-add>${button}</button></div>`;
    const part = (name) => box.querySelector(name);
    const press = (el, on) => el.setAttribute("aria-pressed", String(on));
    const pill = (label, on, attribute, short) => `<button type="button" class="tp__pill" aria-pressed="${on}" ${attribute}>${short && short !== label ? `<span class="tp__long">${label}</span><span class="tp__short">${short}</span>` : label}</button>`;

    const side = () => {
      if (kind === "dates") return `<h3>Which days?</h3><p class="rs-muted">Press a day to choose it. Press it again to take it off.</p>${dates.length ? `<div class="rs-picks">${dates.map((n) => `<button type="button" class="tp__pill tp__pill--off" data-off="${n}" aria-label="Take off ${NAMES[week(n)]} ${date(n, today)}">${NAMES[week(n)].slice(0, 3)} ${at(n).getUTCDate()} ${MONTHS[at(n).getUTCMonth()].slice(0, 3)}${icon("i-close", 14)}</button>`).join("")}</div>` : ""}`;
      if (kind === "period") return `<h3>From when to when?</h3><p class="rs-muted">Press the first day, then the last day.</p><dl class="tp__ends"><div><dt>First day</dt><dd>${from === null ? "Not chosen" : date(from, today)}</dd></div><div><dt>Last day</dt><dd>${until === null ? "Not chosen" : date(until, today)}</dd></div></dl>`;
      return `<div class="tp__sets"><h3>Which days?</h3><div class="rs-picks" role="group" aria-label="Quick choices">${SETS.map(([name, short, set], i) => pill(name, same(days, set), `data-set="${i}"`, short)).join("")}</div></div>
        <div class="tp__names" role="group" aria-label="Days of the week">${NAMES.map((name, d) => `<button type="button" data-day="${d}" aria-label="${name}" aria-pressed="${days.includes(d)}">${name.slice(0, 3)}</button>`).join("")}</div>
        <div class="tp__often"><h3>How often?</h3><div class="rs-picks" role="group" aria-label="How often">${pill("Every week", every === 1, 'data-every="1"')}${pill("Every second week", every === 2, 'data-every="2"')}</div>
        ${every === 2 && days.length ? `<div class="rs-picks" role="group" aria-label="First time">${pill(`First on ${date(first(false), today)}`, !skip, 'data-skip=""')}${pill(`First on ${date(first(true), today)}`, skip, 'data-skip="1"')}</div>` : ""}
        <p class="rs-muted">${until === null ? "No end date. Press a day on the calendar if it stops." : `It stops on ${date(until, today)}. <button type="button" class="tp__link" data-endless>Remove the end date</button>`}</p></div>`;
    };
    const drawCalendar = () => {
      const d = at(month), one = Date.UTC(d.getUTCFullYear(), d.getUTCMonth(), 1) / DAY, next = Date.UTC(d.getUTCFullYear(), d.getUTCMonth() + 1, 1) / DAY;
      month = one;
      part(".tp__month strong").textContent = `${MONTHS[d.getUTCMonth()]} ${d.getUTCFullYear()}`;
      part('[data-turn="-1"]').disabled = one <= today;
      part('[data-turn="1"]').disabled = next > last;
      const open = (n) => n >= today && n <= last;
      if (focus < one || focus >= next || !open(focus)) focus = Math.max(one, today);   // the one day the Tab key stops at
      let cells = "<span></span>".repeat(week(one));
      for (let n = one; n < next; n++) {
        const on = covers(n), end = (kind === "period" && (n === from || n === until)) || (kind === "repeat" && n === until);
        const says = `${NAMES[week(n)]} ${date(n, today)}${end && kind === "repeat" ? ", the last day" : on ? ", chosen" : ""}`;
        cells += `<button type="button" data-n="${n}" class="${on ? "is-on" : ""}${end || (on && kind === "dates") ? " is-end" : ""}${n === today ? " is-today" : ""}" aria-label="${says}" tabindex="${n === focus ? 0 : -1}"${open(n) ? "" : " disabled"}>${at(n).getUTCDate()}</button>`;
      }
      part(".tp__grid").innerHTML = cells;
      part(".tp__week").querySelectorAll("span").forEach((s, i) => s.classList.toggle("is-on", kind === "repeat" && days.includes(i)));
    };
    const draw = () => {
      // The button that was pressed is drawn again, so the keyboard stays where it was.
      const held = box.contains(document.activeElement) ? [...document.activeElement.attributes].find((a) => a.name.startsWith("data-")) : null;
      box.dataset.kind = kind;
      box.querySelectorAll("[data-kind]").forEach((b) => press(b, b.dataset.kind === kind));
      part(".tp__side").innerHTML = side();
      drawCalendar();
      box.querySelectorAll("[data-hours]").forEach((b) => press(b, HOURS[b.dataset.hours][1] === hours[0] && HOURS[b.dataset.hours][2] === hours[1]));
      box.querySelectorAll('[role="spinbutton"]').forEach((b) => { const m = hours[b.dataset.end]; b.textContent = m === null ? "Any" : clock(m); b.setAttribute("aria-valuetext", b.textContent); if (m === null) b.removeAttribute("aria-valuenow"); else b.setAttribute("aria-valuenow", m); });
      box.querySelectorAll(".tp__bar i").forEach((b, i) => b.classList.toggle("is-on", hours[0] === null || (hours[0] < 420 + i * 60 && hours[1] > 360 + i * 60)));
      say(ready() ? words() : missing());
      if (held && !box.contains(document.activeElement)) (box.querySelector(`[${held.name}="${held.value}"]`) ?? part(held.name === "data-off" ? "[data-off], .tp__grid [tabindex='0']" : ".tp__grid [tabindex='0']"))?.focus();
    };
    const say = (text, bad = false) => { const line = part(".tp__say p"); part(".tp__say").classList.toggle("is-bad", bad); if (line.textContent !== text) line.textContent = text; };

    // ---------- Choosing ----------
    let note = "";
    const choose = (n) => {
      focus = n;
      if (kind === "dates") {
        if (dates.includes(n)) dates = dates.filter((x) => x !== n);
        else if (dates.length === MAX_DATES) note = `Pick up to ${MAX_DATES} days. For more, choose a period or days that repeat.`;
        else dates = [...dates, n].sort((a, b) => a - b);
      } else if (kind === "period") {
        if (from === null || until !== null || n < from) [from, until] = [n, null]; else until = n;
      } else if (!days.length) note = "Choose the days that repeat first.";
      else if (n < first()) note = `The first of these days is ${date(first(), today)}. Choose a later end.`;
      else until = n === until ? null : n;
    };
    // The end always stays after the start, so there is no wrong pair to complain about.
    const step = (end, by) => {
      if (hours[0] === null) { hours = [480, 720]; return; }
      const m = Math.min(end ? 1440 : 1410, Math.max(end ? 30 : 0, hours[end] + by));
      hours[end] = m;
      if (hours[1] <= hours[0]) hours[1 - end] = end ? Math.max(0, m - 60) : Math.min(1440, m + 60);
    };
    const setDays = (next) => { days = next; if (until !== null && days.length && until < first()) until = null; };

    box.addEventListener("click", async (event) => {
      const b = event.target.closest("button");
      if (!b || b.disabled) return;
      const d = b.dataset;
      note = "";
      if ("add" in d) {
        if (!ready()) { say(missing(), true); part(".tp__grid [tabindex='0']").focus(); return; }
        const time = { kind, fromMinute: hours[0], toMinute: hours[1] };
        if (kind === "dates") time.dates = dates.map(iso);
        else if (kind === "period") Object.assign(time, { from: iso(from), until: iso(until) });
        else Object.assign(time, { days: [...days].sort(), everyWeeks: every, from: iso(first()), until: until === null ? null : iso(until) });
        if (await add(time, words())) { clear(); month = focus = today; draw(); }
        return;
      }
      if (d.kind) { if (d.kind !== kind) { const kept = hours; clear(); hours = kept; kind = d.kind; } }
      else if (d.turn) { const m = at(month); month = Date.UTC(m.getUTCFullYear(), m.getUTCMonth() + Number(d.turn), 1) / DAY; }
      else if (d.n) choose(Number(d.n));
      else if (d.off) dates = dates.filter((x) => x !== Number(d.off));
      else if (d.set) setDays(same(days, SETS[d.set][2]) ? [] : [...SETS[d.set][2]]);
      else if (d.day) setDays(days.includes(Number(d.day)) ? days.filter((x) => x !== Number(d.day)) : [...days, Number(d.day)]);
      else if (d.every) { every = Number(d.every); skip = false; }
      else if ("skip" in d) { skip = Boolean(d.skip); setDays(days); }
      else if ("endless" in d) until = null;
      else if (d.hours) hours = HOURS[d.hours].slice(1);
      else if (d.step) step(Number(d.end), Number(d.step));
      draw();
      if (note) say(note, true);
    });
    box.addEventListener("keydown", (event) => {
      const el = event.target, key = event.key;
      if (el.getAttribute("role") === "spinbutton") {
        const by = { ArrowUp: 30, ArrowRight: 30, ArrowDown: -30, ArrowLeft: -30, PageUp: 120, PageDown: -120 }[key];
        if (by) { event.preventDefault(); step(Number(el.dataset.end), by); draw(); }
      } else if (el.dataset.n) {
        const n = Number(el.dataset.n);
        const to = { ArrowRight: n + 1, ArrowLeft: n - 1, ArrowDown: n + 7, ArrowUp: n - 7, Home: sunday(n), End: sunday(n) + 6 }[key];
        if (to === undefined) return;
        event.preventDefault();
        focus = Math.min(last, Math.max(today, to));
        month = focus;
        drawCalendar();
        part(`[data-n="${focus}"]`).focus();
      }
    });
    draw();
  };
})();
