"use strict";

// The city menu of the home page and the public map (Views/Public/_CityMenu.cshtml). The rows are plain links with ?city=zarqa.
// 1. A visitor's choice is remembered on this device (a small cookie the server reads). A signed-in resident starts with their own city each time.
// 2. "Use my location" asks the phone after a press only. The place goes to the server once, rounded to about 100 metres, and is not kept.
(() => {
  const box = document.getElementById("city-menu"), button = document.querySelector(".city-menu__button");
  if (!box || !button) return;
  const place = box.querySelector(".city-box__place"), answer = box.querySelector(".city-box__answer"), choose = box.querySelector(".city-box__choose");
  const { page, part, city: now } = box.dataset;
  const addressOf = (slug) => `${page}?city=${encodeURIComponent(slug)}${part}`;

  // Under the name, and inside the window
  const stand = () => {
    const at = button.getBoundingClientRect(), width = box.offsetWidth, gap = 12;
    box.style.left = `${Math.max(gap, Math.min(at.left, innerWidth - width - gap))}px`;
    const below = innerHeight - at.bottom - 20, above = at.top - 20, up = below < Math.min(box.scrollHeight, 340) && above > below;
    box.style.maxHeight = `${Math.max(180, up ? above : below)}px`;
    box.style.top = up ? "auto" : `${at.bottom + 8}px`;
    box.style.bottom = up ? `${innerHeight - at.top + 8}px` : "auto";
  };
  box.addEventListener("toggle", (event) => {
    const open = event.newState === "open";
    button.setAttribute("aria-expanded", String(open));
    if (open) { stand(); (box.querySelector("[aria-current]") ?? box.querySelector("a")).focus({ preventScroll: true }); }
  });
  addEventListener("resize", () => { if (box.matches(":popover-open")) stand(); });

  // Arrow keys walk through the cities
  box.addEventListener("keydown", (event) => {
    const step = { ArrowDown: 1, ArrowUp: -1 }[event.key];
    if (!step) return;
    event.preventDefault();
    const all = [...box.querySelectorAll("a, .city-box__place")];
    all[(all.indexOf(document.activeElement) + step + all.length) % all.length].focus();
  });

  const remember = (slug) => {
    if (box.dataset.remember !== "yes") return;
    document.cookie = `roadna_visit=${encodeURIComponent(slug)}; path=/; max-age=31536000; samesite=lax${location.protocol === "https:" ? "; secure" : ""}`;
  };
  const choice = (slug) => {
    remember(slug);
    // The page we leave gets its city in the address too, so Back shows that city again.
    const here = new URL(location.href);
    if (!here.searchParams.has("city")) { here.searchParams.set("city", now); history.replaceState(history.state, "", here); }
  };
  box.addEventListener("click", (event) => {
    const link = event.target.closest("a[data-city]");
    if (!link || event.ctrlKey || event.metaKey || event.shiftKey) return;
    choice(link.dataset.city);
    if (link.dataset.city === now) { event.preventDefault(); box.hidePopover(); button.focus(); }
  });

  const say = (words) => { answer.textContent = words; stand(); };
  const where = () => new Promise((resolve) => {
    if (!navigator.geolocation) { resolve(null); return; }
    navigator.geolocation.getCurrentPosition((at) => resolve(at.coords), () => resolve(null), { enableHighAccuracy: false, maximumAge: 0, timeout: 10000 });
  });
  place.addEventListener("click", async () => {
    if (place.getAttribute("aria-disabled") === "true") return;
    place.setAttribute("aria-disabled", "true");
    choose.hidden = true;
    choose.replaceChildren();
    say("Finding your city.");
    const at = await where();
    const found = at && await window.RoadNa.post("/public/find-city", { lat: at.latitude.toFixed(3), lng: at.longitude.toFixed(3), accuracyMeters: Math.round(at.accuracy) }, { quiet: true });
    place.removeAttribute("aria-disabled");
    if (!at) { say("We could not get your place. Choose your city from the list."); return; }
    if (!found.ok) { say(found.error); return; }
    if (!found.cities.length) { say(found.notOpen ? `RoadNa is not open in ${found.notOpen} yet.` : "RoadNa is not open here yet."); return; }
    if (found.sure) {
      const [city] = found.cities;
      if (city.slug === now) { remember(now); say(`You are in ${city.name}.`); return; }
      choice(city.slug);
      location.href = addressOf(city.slug);
      return;
    }
    say(found.cities.length > 1 ? "You are near a border. Which city?" : "We are not sure. Is this your city?");
    choose.append(...found.cities.map((city) => Object.assign(document.createElement("a"), { href: addressOf(city.slug), textContent: city.name })));
    [...choose.children].forEach((link, i) => { link.dataset.city = found.cities[i].slug; });
    choose.hidden = false;
    stand();
  });
})();
