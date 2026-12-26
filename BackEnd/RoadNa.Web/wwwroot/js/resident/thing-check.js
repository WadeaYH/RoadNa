"use strict";

// How RoadNa AI answers about a thing somebody lends or gives (#offer-check on the Volunteer page). The state and every sentence about a problem
// come from the server (Services/Volunteers/ThingChecks.cs); this only draws them and passes the presses on.
//   RoadNa.checkChip(offer): the class and the words of its small label. RoadNa.checkNote(offer): the sentence under its name on "Mine".
//   const card = RoadNa.thingCheck({ units, city, answer, stop, change, another, mine }); card.draw(offer)
(() => {
  const { esc } = window.RoadNa;
  const box = document.getElementById("offer-check");
  const icon = (name, size) => `<svg class="icon" width="${size}" height="${size}" aria-hidden="true" focusable="false"><use href="#${name}"/></svg>`;
  const ROAD = "M15 55V18Q15 9 24 9H36A13.5 13.5 0 0 1 36 36H27Q23 36 25.5 39L40 55";
  const state = (o) => (o.status === "checking" ? o.check?.state ?? "waiting" : "approved");
  const amount = (o) => (o.thing.amount ? `, ${o.thing.amount}` : "");
  const question = (o) => { const [a, b] = o.check.units; const n = Number(o.thing.quantity).toLocaleString("en"); return `Do you mean ${n} ${a.words} or ${n} ${b.words}?`; };

  const CHIP = {
    checking: ["st--progress", "Being checked"], waiting: ["", "Waiting for the check"], approved: ["st--fixed", "Sent"], question: ["st--progress", "One question"],
    refused: ["st--rejected", "Not allowed"], stopped: ["st--ended", "Not sent"],
  };
  window.RoadNa.checkChip = (o) => {
    const s = state(o), many = o.check?.problems.length;
    return s !== "fix" ? CHIP[s] : ["st--progress", o.check.onlyPicture ? "Private picture" : many === 1 ? "Fix one thing" : `Fix ${many} things`];
  };
  window.RoadNa.checkNote = (o) => {
    const s = state(o);
    return s === "question" ? question(o) : s === "waiting" ? "RoadNa AI does not answer now. We check it later and tell you." : s === "stopped" ? "You stopped the check, so the city does not see it."
      : o.check?.problems.map((p) => p.why).join(" ") ?? "";
  };

  window.RoadNa.thingCheck = ({ units, city, answer, stop, change, another, mine }) => {
    let shown = "", offer = null;
    const button = (act, words, main) => `<button class="rs-btn${main ? " rs-btn--teal" : ""}" type="button" data-do="${act}">${words}</button>`;
    // Asks for a few words, or for another unit. It opens under the buttons, so the answer of the AI stays in sight.
    const more = {
      explain: () => `<form class="tc-more rs-field" data-more="explain" novalidate><label for="tc-why">Why is it right?</label><textarea class="rs-input" id="tc-why" rows="3" maxlength="300" aria-describedby="tc-error"></textarea>
        <p class="rs-error" id="tc-error" role="alert" hidden></p><button class="rs-btn rs-btn--teal" type="submit">Check it again</button></form>`,
      unit: () => `<form class="tc-more rs-field" data-more="unit" novalidate><label for="tc-unit">How do you count it?</label><select class="rs-input" id="tc-unit" aria-describedby="tc-error"><option value="">Choose</option>${units.map((u) => `<option value="${u.value}">${esc(u.words[0].toUpperCase() + u.words.slice(1))}</option>`).join("")}</select>
        <p class="rs-error" id="tc-error" role="alert" hidden></p><button class="rs-btn rs-btn--teal" type="submit">Check it again</button></form>`,
    };

    const body = (o, s) => {
      const c = o.check, space = o.thing.type === "space";
      if (s === "checking") return [`RoadNa AI is checking it`, `<p>This takes a few seconds. You can leave this page, we tell you the answer.</p>`, button("stop", "Stop the check")];
      if (s === "waiting") return ["RoadNa AI does not answer now", `<p>Your offer is saved. We check it later and tell you. Until then ${esc(city)} does not see it.</p>`, button("mine", "See my offers", true)];
      if (s === "stopped") return ["You stopped the check", `<p>Your offer is saved, but ${esc(city)} does not see it.</p>`, button("again", "Check it", true) + button("change", "Change it")];
      if (s === "approved") {
        const ticks = ["The picture shows what you named", !space && "The number makes sense", o.thing.amount && `Unit: ${esc(o.thing.amount.replace(/^[\d,]+ /, ""))}`, "It is safe and allowed", "No faces, car plates or papers"].filter(Boolean);
        return [`Everything fits. It is sent`, `<p>${esc(city)} reads it and answers you.</p><ul class="tc-ticks">${ticks.map((t) => `<li>${icon("i-check-circle", 20)}<span>${t}</span></li>`).join("")}</ul>`, button("another", "Add another thing", true) + button("mine", "See my offers")];
      }
      if (s === "question") return [question(o), "", c.units.map((u, i) => `<button class="rs-btn${i ? "" : " rs-btn--teal"}" type="button" data-unit="${u.value}">${esc(u.words[0].toUpperCase() + u.words.slice(1))}</button>`).join("") + button("unit", "Something else")];
      const [first, ...rest] = c.problems, line = (p) => `<li><strong>${esc(p.why)}</strong>${p.how ? `<span>${esc(p.how)}</span>` : ""}</li>`;
      const words = `${first.how ? `<p>${esc(first.how)}</p>` : ""}${rest.length ? `<ul class="tc-rest">${rest.map(line).join("")}</ul>` : ""}`;
      if (s === "refused") return [first.why, words, button("other", "Offer something else", true) + button("explain", "I think it is right")];
      return [first.why, words, button("change", c.onlyPicture ? "Take another picture" : first.field === "photo" && !rest.length ? "Change the picture" : "Change it", true) + (c.onlyPicture ? "" : button("explain", "I think it is right"))];
    };

    const draw = (o) => {
      offer = o;
      box.hidden = !o;
      if (!o) { shown = ""; return; }
      const s = state(o), key = JSON.stringify([o.id, s, o.check, o.what, o.thing.amount]);
      if (key === shown) return;   // so a refresh never wipes what is being written
      const focus = box.contains(document.activeElement);
      shown = key;
      const [title, words, buttons] = body(o, s), [cls, chip] = window.RoadNa.checkChip(o), photo = o.thing.photos[0]?.url;
      box.dataset.state = s;
      box.innerHTML = `<div class="tc-pic">${photo ? `<img src="${esc(photo)}" alt="${esc(`Your picture of ${o.what}`)}">` : ""}</div>
        <div class="tc-body">${s === "checking" ? `<svg class="road-r" viewBox="1 0 54 64" aria-hidden="true" focusable="false" fill="none" stroke-width="12" stroke-linecap="round" stroke-linejoin="round"><path class="road-r__bed" d="${ROAD}"/><path class="road-r__drive" pathLength="100" d="${ROAD}"/></svg>` : `<span class="st ${cls}">${chip}</span>`}
        <p class="tc-what">${esc(o.what)}${esc(amount(o))}</p><h2 id="check-title" tabindex="-1">${esc(title)}</h2><div class="tc-words">${words}</div><div class="tc-buttons">${buttons}</div><div class="tc-under"></div></div>`;
      document.getElementById("check-said").textContent = `${chip}. ${title}`;
      if (focus) document.getElementById("check-title").focus();
    };

    const open = (kind) => {
      const under = box.querySelector(".tc-under");
      if (under.querySelector(`[data-more="${kind}"]`)) { under.innerHTML = ""; return; }
      under.innerHTML = more[kind]();
      under.querySelector("textarea, select").focus();
    };
    const failed = (words) => { const p = document.getElementById("tc-error"); if (!p) return; p.textContent = words; p.hidden = false; under().setAttribute("aria-invalid", "true"); under().focus(); };
    const under = () => box.querySelector(".tc-under :is(textarea, select)");
    box.addEventListener("click", (e) => {
      const b = e.target.closest("button");
      if (b?.dataset.unit) answer(offer, { unit: b.dataset.unit });
      else if (b?.dataset.do === "explain" || b?.dataset.do === "unit") open(b.dataset.do);
      else if (b?.dataset.do) ({ stop: () => stop(offer), again: () => answer(offer, {}), change: () => change(offer), other: () => another(offer), another: () => another(null), mine })[b.dataset.do]();
    });
    box.addEventListener("submit", (e) => {
      e.preventDefault();
      const field = under(), value = field.value.trim();
      if (field.id === "tc-why") { if (value.length < 5) failed("Explain it in a few words."); else answer(offer, { explanation: value }, failed); }
      else if (!value) failed("Choose how you count it."); else answer(offer, { unit: value }, failed);
    });
    return { draw, focus: () => document.getElementById("check-title")?.focus({ preventScroll: true }) };
  };
})();
