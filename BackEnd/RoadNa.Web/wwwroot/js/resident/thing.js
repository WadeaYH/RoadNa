"use strict";

// "Lend or give something" (the form #thing-form of the Volunteer page). On a computer everything is on one page; on a phone it is four steps.
//   const thing = RoadNa.thingForm({ today, times, changed, send, close })
//   times: the list of times beside the form (volunteer.js). changed(): something was written, so the draft is saved. send(form): sends it. close(): the X on a phone.
// The rules are those of Services/Volunteers/Things.cs, which checks everything again. RoadNa.thingWords(thing) says a thing in a line.
(() => {
  const { esc } = window.RoadNa;
  const MAX = 3, MAX_BYTES = 10 * 1024 * 1024;
  const STEPS = ["What do you have?", "How do you offer it?", "When can the city use it?", "One last look"];
  const $ = (id) => document.getElementById(id);
  const icon = (name, size) => `<svg class="icon" width="${size}" height="${size}" aria-hidden="true" focusable="false"><use href="#${name}"/></svg>`;
  const day = (iso) => { const d = new Date(`${iso}T00:00:00Z`), near = Math.abs(d - Date.now()) < 300 * 86400000; return d.toLocaleDateString("en-GB", { day: "numeric", month: "long", year: near ? undefined : "numeric", timeZone: "UTC" }); };

  // Which fields fit a type; the others are not shown and not sent.
  const fits = (type, give) => ({
    number: type !== "space", lend: type !== "space" && type !== "materials", back: type === "space" || (type !== "materials" && !give),
    condition: type !== "space", driver: type === "vehicle" && !give,
  });
  window.RoadNa.thingWords = (t) => {
    const has = fits(t.type, t.give);
    return [
      !has.back ? "To give." : t.backBy ? (t.type === "space" ? `The city can use it until ${day(t.backBy)}.` : `To lend, back by ${day(t.backBy)}.`) : "To lend.",
      has.condition && { new: "New.", good: "Good condition.", used: "Used." }[t.condition],
      has.driver && t.driver ? "Comes with a driver." : t.type !== "space" && { bring: "You bring it.", collect: "The city collects it." }[t.delivery],
    ].filter(Boolean).join(" ");
  };

  window.RoadNa.thingForm = ({ today, times, changed, send, close }) => {
    const form = $("thing-form"), f = form.elements;
    let pictures = [], step = 1;   // a picture: { file, url } when it is new, { id, url } when it is saved already

    const values = () => ({
      name: f.name.value.trim(), type: f.type.value, quantity: f.quantity.value, give: f.give.value === "true", backBy: f.backBy.value,
      condition: f.condition.value, delivery: f.delivery.value, driver: f.driver.value === "true", note: f.note.value.trim(),
    });

    // ---------- Pictures ----------
    const drawPictures = () => {
      const [main, ...more] = pictures;
      $("th-main").hidden = !main;
      $("th-empty").hidden = Boolean(main);
      if (main) $("th-main").querySelector("img").src = main.url;
      $("th-more").innerHTML = more.map((p, i) => `<li><img src="${esc(p.url)}" alt="Picture ${i + 2}"><button type="button" data-drop="${i + 1}" aria-label="Remove picture ${i + 2}">${icon("i-close", 14)}</button></li>`).join("");
      $("th-add").hidden = !main || pictures.length >= MAX;
    };
    const say = (id, words) => { const p = $(`th-${id}-error`); p.textContent = words || ""; p.hidden = !words; return Boolean(words); };
    const drop = (i) => { const [gone] = pictures.splice(i, 1); if (gone?.file) URL.revokeObjectURL(gone.url); };
    form.querySelectorAll("[data-photo]").forEach((input) => input.addEventListener("change", () => {
      const files = [...input.files];
      input.value = "";
      if (!files.length) return;
      const good = files.filter((file) => /^image\/(png|jpeg)$/.test(file.type) && file.size <= MAX_BYTES);
      const room = MAX - pictures.length + ("change" in input.dataset ? 1 : 0);
      if ("change" in input.dataset && good.length) drop(0);
      const next = good.slice(0, room).map((file) => ({ file, url: URL.createObjectURL(file) }));
      if ("change" in input.dataset) pictures.unshift(...next); else pictures.push(...next);
      say("photo", good.length < files.length ? "Use JPG or PNG pictures up to 10 MB." : good.length > room ? `You can add up to ${MAX} pictures.` : "");
      update();
    }));
    form.addEventListener("click", (e) => {
      const b = e.target.closest("button");
      if (!b) return;
      if (b.dataset.drop) { drop(Number(b.dataset.drop)); update(); ($("th-more").querySelector("button") ?? $("th-add").querySelector("input")).focus(); }
      else if (b.dataset.by) { f.quantity.value = Math.min(10000, Math.max(1, (Number.parseInt(f.quantity.value, 10) || 0) + Number(b.dataset.by))); say("quantity", ""); update(); }
      else if (b.id === "th-next") { if (check(step)) go(step + 1); }
      else if (b.id === "th-back") { if (step > 1) go(step - 1); else close(); }
      else if (b.id === "th-close") close();
    });

    // ---------- What fits, and what the city will see ----------
    const drawPreview = () => {
      const v = values(), all = times.items(), more = all.length - 3;
      const lines = all.slice(0, 3).map((t) => `<li>${esc(t.words)}</li>`).join("") + (more > 0 ? `<li>And ${more} more ${more === 1 ? "time" : "times"}</li>` : "");
      $("th-see").innerHTML = `${pictures[0] ? `<img src="${esc(pictures[0].url)}" alt="">` : `<span class="th-see__none">${icon("i-photo-camera", 28)}</span>`}
        <div><p class="th-see__name"><strong>${esc(v.name || "The name of it")}</strong>${fits(v.type, v.give).number && v.quantity ? `<b>${Number(v.quantity).toLocaleString("en")}</b>` : ""}</p>
        <p>${esc(window.RoadNa.thingWords(v))}</p>${v.note ? `<p class="th-see__note">${esc(v.note)}</p>` : ""}${lines ? `<ul>${lines}</ul>` : ""}</div>`;
    };
    const update = () => {
      const v = values(), has = fits(v.type, v.give);
      $("th-number").hidden = !has.number;
      $("th-lend").hidden = !has.lend && !has.back;
      $("th-lend-choice").hidden = !has.lend;
      $("th-back-by").hidden = !has.back;
      $("th-back-label").textContent = v.type === "space" ? "The city can use it until" : "I need it back by";
      $("th-condition").hidden = !has.condition;
      $("th-driver").hidden = !has.driver;
      $("th-delivery").hidden = v.type === "space" || (has.driver && v.driver);
      f.note.placeholder = v.type === "space" ? "For example: about 60 square metres, with a gate" : v.type === "vehicle" ? "For example: it carries up to one tonne" : "For example: they are heavy, bring two people";
      drawPictures();
      drawPreview();
      changed();
    };

    // ---------- Checking: the whole form, or the step that is open ----------
    const check = (only) => {
      const v = values(), has = fits(v.type, v.give), wrong = [];
      const rule = (at, id, bad, words, focus) => { if (only && at !== only) return; if (say(id, bad ? words : "")) wrong.push([at, focus]); };
      rule(1, "photo", !pictures.length, "Add a picture of it.", () => $("th-empty").querySelector("input"));
      rule(1, "name", v.name.length < 2, "Write what it is.", () => f.name);
      rule(1, "type", !v.type, "Choose the kind.", () => f.type[0]);
      rule(2, "quantity", has.number && !(Number.isInteger(Number(v.quantity)) && v.quantity >= 1 && v.quantity <= 10000), "Write how many, from 1 to 10,000.", () => f.quantity);
      rule(2, "back", has.back && (!v.backBy || v.backBy <= today || !f.backBy.validity.valid), "Choose a day after today, in the next 12 months.", () => f.backBy);
      rule(2, "condition", has.condition && !v.condition, "Choose one.", () => f.condition[0]);
      rule(2, "delivery", v.type !== "space" && !(has.driver && v.driver) && !v.delivery, "Choose one.", () => f.delivery[0]);
      if (!only || only === 3) { if (times.missing()) wrong.push([3, () => $("th-when-add")]); }
      f.name.setAttribute("aria-invalid", String(!$("th-name-error").hidden));
      f.quantity.setAttribute("aria-invalid", String(!$("th-quantity-error").hidden));
      f.backBy.setAttribute("aria-invalid", String(!$("th-back-error").hidden));
      if (!wrong.length) return true;
      if (wrong[0][0] !== step) go(wrong[0][0], false);
      wrong[0][1]().focus();
      return false;
    };
    form.addEventListener("input", (e) => {
      const id = { name: "name", quantity: "quantity", backBy: "back" }[e.target.name];
      if (id && e.target.value) { say(id, ""); e.target.removeAttribute("aria-invalid"); }
      update();
    });
    form.addEventListener("change", (e) => { if (e.target.type === "radio") { const id = { type: "type", condition: "condition", delivery: "delivery" }[e.target.name]; if (id) say(id, ""); update(); } });

    // ---------- Steps, on a phone ----------
    const go = (n, focus = true) => {
      step = n;
      form.dataset.step = n;
      $("th-count").textContent = `Step ${n} of 4`;
      $("th-title").textContent = STEPS[n - 1];
      $("th-bars").querySelectorAll("i").forEach((bar, i) => bar.classList.toggle("is-on", i < n));
      if (focus && $("th-title").offsetParent) { scrollTo(0, 0); $("th-title").focus(); }
    };

    form.addEventListener("submit", (e) => {
      e.preventDefault();
      say("send", "");
      if (!check()) return;
      const v = values(), body = new FormData();
      for (const [key, value] of Object.entries({ name: v.name, type: v.type, quantity: v.quantity, give: v.give, backBy: v.backBy, condition: v.condition, delivery: v.delivery, withDriver: v.driver, note: v.note, times: times.json() })) body.append(key, value);
      for (const p of pictures) { body.append("pictures", p.file ? "new" : p.id); if (p.file) body.append("photos", p.file, p.file.name || "photo.jpg"); }
      send(body, v.name);
    });

    const fill = (v) => {
      pictures.forEach((p) => { if (p.file) URL.revokeObjectURL(p.url); });
      form.reset();
      form.querySelectorAll(".rs-error").forEach((p) => { p.hidden = true; });
      form.querySelectorAll("[aria-invalid]").forEach((el) => el.removeAttribute("aria-invalid"));
      pictures = (v?.pictures ?? []).map((p) => (p.file ? { file: p.file, url: URL.createObjectURL(p.file) } : p));
      if (v) {
        for (const name of ["name", "quantity", "backBy", "note"]) f[name].value = v[name] ?? "";
        for (const name of ["type", "condition", "delivery"]) f[name].value = v[name] ?? "";
        f.give.value = String(Boolean(v.give));
        f.driver.value = String(Boolean(v.driver));
      }
      go(1, false);
      update();
    };
    fill(null);
    return {
      fill, update,
      state: () => ({ ...values(), pictures: pictures.map((p) => (p.file ? { file: p.file } : { id: p.id, url: p.url })) }),
      empty: () => { const v = values(); return !pictures.length && !v.name && !v.type && !v.quantity && !v.note && !v.backBy; },
      // What the check found, beside its field; on a phone it opens the step of the first one.
      mark: (problems) => {
        const at = { photo: [1, () => (pictures.length ? $("th-main") : $("th-empty")).querySelector("input")], name: [1, () => f.name], type: [1, () => f.type[0]], quantity: [2, () => f.quantity], condition: [2, () => f.condition[0]] };
        for (const p of problems) say(p.field, `${p.why} ${p.how}`.trim());
        if (!problems.length) return;
        const [first, focus] = at[problems[0].field];
        go(first, false);
        focus().focus();
      },
      failed: (words) => { say("send", words); $("th-send-error").scrollIntoView({ block: "nearest" }); },
    };
  };
})();
