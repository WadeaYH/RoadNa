// The home page below the story: numbers that count once, the kinds of problem, the before and after slider, the reports near you, and the vote.
(() => {
  const $$ = (selector, from = document) => [...from.querySelectorAll(selector)];
  const calm = matchMedia("(prefers-reduced-motion: reduce)").matches;

  // Runs once for each element, the first time it is seen.
  const seen = (elements, work, amount = 0.4) => {
    const watch = new IntersectionObserver((entries) => entries.forEach((e) => {
      if (!e.isIntersecting) return;
      watch.unobserve(e.target);
      work(e.target);
    }), { threshold: amount });
    elements.forEach((el) => watch.observe(el));
  };

  // ---- the top bar is clear over the film and solid once the film is passed ----
  const bar = document.querySelector(".pub-top--home"), film = document.querySelector("#story");
  if (bar && film) new IntersectionObserver(([e]) => bar.classList.toggle("is-solid", !e.isIntersecting), { rootMargin: "-78px 0px 0px 0px" }).observe(film);

  // ---- the tangle and the road draw themselves once ----
  const why = document.querySelector(".why__scene");
  if (why && !calm) { why.classList.add("is-waiting"); seen([why], () => why.classList.remove("is-waiting"), 0.3); }

  // ---- the clouds come in from the sides, once ----
  if (!calm) $$(".cloud").forEach((el) => { el.classList.add("is-waiting"); seen([el], () => el.classList.remove("is-waiting"), 0.05); });

  // ---- the neighbors put their hands up, and the truck arrives: once ----
  if (!calm) $$(".voters, .last__art").forEach((el) => { el.classList.add("is-waiting"); seen([el], () => el.classList.remove("is-waiting"), 0.5); });

  // ---- the truck drives from the last live city toward the next one, and waits there. A phone has its own road, that goes down. ----
  const drive = (box, axis) => {
    const truck = box.querySelector(".cities__truck"), road = box.querySelector(".cities__road");
    const stops = $$(".cities__stop circle", box).map((c) => Number(c.getAttribute(`c${axis}`))), next = $$(".cities__stop", box).findLastIndex((s) => s.classList.contains("is-live")) + 1;
    const length = road.getTotalLength(), half = (stops[1] - stops[0]) / 2 || 57;
    const goal = next === 0 ? stops[0] - half : next < stops.length ? (stops[next - 1] + stops[next]) / 2 : stops[next - 1] + half;
    let low = 0, high = length;
    for (let i = 0; i < 20; i++) { const mid = (low + high) / 2; if (road.getPointAtLength(mid)[axis] < goal) low = mid; else high = mid; }
    const put = (at) => {
      const a = road.getPointAtLength(Math.max(0, at - 6)), b = road.getPointAtLength(Math.min(length, at + 6));
      truck.setAttribute("transform", `translate(${(a.x + b.x) / 2} ${(a.y + b.y) / 2}) rotate(${Math.atan2(b.y - a.y, b.x - a.x) * 180 / Math.PI})`);
    };
    put(calm ? low : 0);
    if (calm) return;
    const began = performance.now(), time = Math.min(2600, 1200 + low * 2);
    const move = (now) => { const t = Math.min(1, Math.max(0, now - began) / time); put(low * (1 - (1 - t) ** 3)); if (t < 1) requestAnimationFrame(move); };
    requestAnimationFrame(move);
  };
  // Only the road that shows is ever seen, so only that one is measured.
  seen($$(".cities__scroll"), (box) => drive(box, "x"));
  seen($$(".cities__down"), (box) => drive(box, "y"), 0.25);

  // ---- what is broken? ----
  $$('.broken__kinds input').forEach((input) => input.addEventListener("change", () => {
    $$(".broken__one").forEach((el) => el.classList.toggle("is-on", el.dataset.kind === input.value));
  }));

  // ---- before and after ----
  $$("[data-ba]").forEach((box) => {
    const range = box.querySelector("input");
    const show = () => {
      box.style.setProperty("--split", `${range.value}%`);
      range.setAttribute("aria-valuetext", `${range.value}% before, ${100 - range.value}% after`);
    };
    range.addEventListener("input", () => { box.classList.remove("is-new", "is-wiping"); show(); });
    show();
    // The repair wipes over the damage once, the first time both photos can be seen.
    if (!calm) {
      box.classList.add("is-new");
      seen([box], async () => {
        await Promise.allSettled([...box.querySelectorAll("img")].map((photo) => photo.decode()));
        box.classList.replace("is-new", "is-wiping");
      });
    }
    box.addEventListener("animationend", () => box.classList.remove("is-wiping"));
  });

  // ---- near you: the list and its pins ----
  const box = document.getElementById("near-map"), groups = $$("[data-group]"), tabs = $$("[data-near]");
  if (box) seen([box], () => {
    const center = (box.dataset.center || "").split(",").map(Number);
    const map = window.RoadNaMap?.create(box, { center: center.length === 2 ? center : undefined, zoom: 13, label: "Map of the reports in the list" });
    const pins = new Map(), reports = new Map();
    // Reports in the same place share one mark, as on every map (js/map-groups.js).
    const together = map && window.RoadNaGroupView.leaflet({
      map, host: document.body, states: ["submitted", "progress", "resolved"], markers: pins, reports: () => reports, openId: () => null,
      row: (r) => ({ pin: `<span class="status-pin">${r.look}</span>`, title: r.title, state: r.label, time: r.time }),
      pick: (r) => { location.href = r.href; },
    });
    const show = (key) => {
      groups.forEach((g) => { g.hidden = g.dataset.group !== key; });
      tabs.forEach((t) => t.setAttribute("aria-pressed", String(t.dataset.near === key)));
      if (!map) return;
      together.closeList();
      pins.forEach((p) => p.remove());
      pins.clear(); reports.clear();
      const links = $$(`[data-group="${key}"] a`);
      links.forEach((a) => {
        const id = Number(a.dataset.id), pin = window.RoadNaMap.pin(map, { lat: Number(a.dataset.lat), lng: Number(a.dataset.lng), tone: a.dataset.tone, icon: a.dataset.icon, label: a.dataset.label, className: a.dataset.tone === "green" ? "status-pin is-fixed" : "status-pin" });
        pin.on("click", () => { location.href = a.href; });
        pins.set(id, pin);
        reports.set(id, { id, status: key, lat: Number(a.dataset.lat), lng: Number(a.dataset.lng), href: a.href, title: a.dataset.label, label: tabs.find((t) => t.dataset.near === key)?.textContent ?? groups[0].dataset.label, time: a.querySelector("small").textContent, look: pin.getElement().innerHTML });
      });
      window.RoadNaMap.fit(map, links.map((a) => [Number(a.dataset.lat), Number(a.dataset.lng)]), 64, 15);
      together.show([...reports.values()]);
    };
    tabs.forEach((t) => t.addEventListener("click", () => show(t.dataset.near)));
    if (groups.length) show(groups[0].dataset.group);
  }, 0.01);

  // ---- the vote (residents only; the server checks again) ----
  const form = document.querySelector("form.vote");
  const button = form?.querySelector("button.vote__go");
  if (!button) return;
  const meta = form.querySelector("#proposal-meta"), fields = form.querySelector("fieldset");
  let voted = fields.disabled;                                  // the server already knows this resident's vote
  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    if (voted) { voted = false; fields.disabled = false; button.textContent = "Cast my vote"; fields.querySelector("input:checked")?.focus(); return; }
    const choice = form.querySelector('input[name="vote"]:checked');
    if (!choice) return;
    const label = choice.closest("label").textContent.trim();
    const answer = await window.RoadNa.ask({
      title: "Save your vote?", text: `You vote for "${label}". ${form.dataset.rule}`, yes: "Save my vote",
      work: () => window.RoadNa.post("/resident/community/vote", { proposalId: form.dataset.proposal, optionId: choice.value }, { quiet: true }),
    });
    if (!answer) return;
    voted = true;
    fields.disabled = true;
    button.hidden = true;                                       // the server says when it can be changed again
    meta.textContent = `You voted: ${label}. ${answer.note}`;
    meta.tabIndex = -1;
    meta.focus({ preventScroll: true });
  });
  meta.setAttribute("role", "status");
})();
