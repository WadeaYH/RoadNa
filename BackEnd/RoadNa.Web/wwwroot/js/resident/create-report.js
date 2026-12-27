"use strict";

// The four-step wizard: a camera photo, the phone's live location, the details, then one post to the server.
// The place is never picked on a map: the position comes from the phone's GPS and is checked again by the server.
const form = document.querySelector("#report-form");
const stepper = document.querySelector("#stepper");
const steps = [...form.querySelectorAll(".wiz-step")];
const description = document.querySelector("#description");
const charCount = document.querySelector("#char-count");
const landmark = document.querySelector("#landmark");
const back = document.querySelector("#back");
const photoError = document.querySelector("#photo-error");
const photoNext = document.querySelector("#photo-next");
const descError = document.querySelector("#desc-error");
const catError = document.querySelector("#cat-error");
const photos = document.querySelector("#photos");
const previews = document.querySelector("#previews");
const gpsCard = document.querySelector("#gps-card");
const gpsTitle = document.querySelector("#gps-title");
const gpsDetail = document.querySelector("#gps-detail");
const locate = document.querySelector("#locate-btn");
const catNote = document.querySelector("#cat-note");
const radios = [...form.querySelectorAll('input[name="categoryId"]')];
const MAX_PHOTOS = 5;
const MAX_ACCURACY = 100; // metres; the server uses the same limit
const files = [];
let fix = null;
let place = null;   // which city takes a report from here; null while the server did not say
let current = 0;
let categoryPickedByUser = false;

// Steps
const stepNames = ["Photo", "Place", "Details", "Send"];
// The picture beside the form follows the step and plays one move (computers only)
const scene = document.querySelector("#cr-scene");
const sceneCaption = document.querySelector("#cr-scene-cap");
const CAPTIONS = {
  photo: "A photo shows the crew exactly what to bring.",
  place: "Your live location sends the team to the right spot.",
  details: "A few words tell us how urgent it is.",
  send: "It goes straight to the city. We tell you when something changes.",
};
const showScene = (index) => {
  const name = steps[index].dataset.step;
  scene.dataset.step = name;
  scene.querySelectorAll(".scene").forEach((el) => el.classList.remove("is-active"));
  void scene.offsetWidth; // restart the scene's one move
  scene.querySelector(`[data-scene="${name}"]`)?.classList.add("is-active");
  sceneCaption.textContent = CAPTIONS[name] || "";
};
const stepLabel = document.querySelector("#step-label");
const show = (index) => {
  if (index !== current) showScene(index);
  current = index;
  const name = steps[index].dataset.step;
  stepLabel.textContent = `Step ${index + 1} of ${steps.length}, ${stepNames[index].toLowerCase()}`;
  back.setAttribute("aria-label", index ? "Back to the step before" : "Back to home");
  steps.forEach((step, i) => { step.hidden = i !== index; });
  [...stepper.children].forEach((item, i) => item.classList.toggle("is-on", i <= index));
  if (name === "place") { drawPlace(); if (!fix) locateNow(); }
  if (name === "send") fillSummary();
  const heading = steps[index].querySelector("h2");
  heading.setAttribute("tabindex", "-1");
  heading.focus({ preventScroll: true });
  window.scrollTo({ top: 0 });
};

const goodFix = () => fix && fix.accuracy <= MAX_ACCURACY && !fix.refused;
const stepIsValid = () => {
  const step = steps[current].dataset.step;
  if (step === "photo") return files.length > 0;
  if (step === "place") { if (!goodFix()) locateNow(); return Boolean(goodFix()); }
  const wordsMissing = description.value.trim().length < 10, typeMissing = !radios.some((r) => r.checked);
  descError.hidden = !wordsMissing;
  catError.hidden = !typeMissing;
  description.setAttribute("aria-invalid", String(wordsMissing));
  if (wordsMissing) description.focus(); else if (typeMissing) radios[0].focus();
  return !wordsMissing && !typeMissing;
};

form.querySelectorAll('[data-wiz="next"]').forEach((button) => button.addEventListener("click", () => {
  if (stepIsValid()) show(Math.min(steps.length - 1, current + 1));
}));
back.addEventListener("click", (event) => {
  if (current === 0) return;   // the first step goes home, like any link
  event.preventDefault();
  show(current - 1);
});

// Photos: kept in memory and sent with the report. Previews use object URLs that live only in this tab.
const previewUrls = new Map();
const urlOf = (file) => {
  if (!previewUrls.has(file)) previewUrls.set(file, URL.createObjectURL(file));
  return previewUrls.get(file);
};
// One row that scrolls sideways: a press shows a photo large, and the button to add one never moves.
let large = null;
const showLarge = (file) => {
  large = file;
  document.querySelector("#shot").src = urlOf(file);
  [...previews.children].forEach((item, i) => item.firstElementChild.setAttribute("aria-pressed", String(files[i] === file)));
};
const arrows = { left: document.querySelector("#photos-left"), right: document.querySelector("#photos-right") };
const ends = new IntersectionObserver((entries) => entries.forEach((e) => { (e.target === previews.firstElementChild ? arrows.left : arrows.right).disabled = e.intersectionRatio > 0.95; }), { root: previews, threshold: [0, 0.96] });
const showArrows = () => { const more = previews.scrollWidth > previews.clientWidth + 1; arrows.left.hidden = arrows.right.hidden = !more; };
new ResizeObserver(showArrows).observe(previews);
Object.entries(arrows).forEach(([side, button]) => button.addEventListener("click", () => {
  previews.scrollBy({ left: previews.clientWidth * 0.8 * (side === "left" ? -1 : 1), behavior: matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth" });
}));
const renderPreviews = () => {
  const has = files.length > 0, full = files.length >= MAX_PHOTOS;
  document.querySelector("#camera").hidden = has;
  document.querySelector("#shots").hidden = !has;
  photos.disabled = full;
  document.querySelector("#add-photo").classList.toggle("is-full", full);
  document.querySelector("#add-photo span").textContent = full ? "Five photos is the most" : "Add another photo";
  document.querySelector("#photo-count").textContent = has ? `${files.length} of ${MAX_PHOTOS} photos` : "";
  photoNext.disabled = !has;
  photoNext.textContent = has ? "Next" : "Take a photo first";
  ends.disconnect();
  previews.replaceChildren(...files.map((file, index) => {
    const item = document.createElement("li");
    item.className = "preview";
    const open = document.createElement("button");
    open.type = "button";
    open.className = "preview__open";
    open.setAttribute("aria-label", `Show photo ${index + 1} large`);
    const img = new Image();
    img.src = urlOf(file);
    img.alt = "";
    open.append(img);
    open.addEventListener("click", () => showLarge(file));
    const remove = document.createElement("button");
    remove.type = "button";
    remove.className = "preview__remove";
    remove.setAttribute("aria-label", `Remove photo ${index + 1}`);
    remove.innerHTML = '<svg width="14" height="14" fill="currentColor" aria-hidden="true"><use href="#i-close"/></svg>';
    remove.addEventListener("click", () => {
      URL.revokeObjectURL(urlOf(file));
      previewUrls.delete(file);
      files.splice(files.indexOf(file), 1);
      if (large === file) large = null;
      renderPreviews();
      (previews.children[Math.min(index, files.length - 1)]?.lastElementChild || photos).focus();
    });
    item.append(open, remove);
    return item;
  }));
  if (!has) return;
  showLarge(files.includes(large) ? large : files.at(-1));
  ends.observe(previews.firstElementChild);
  if (files.length > 1) ends.observe(previews.lastElementChild);
  showArrows();
};
const addFiles = (picked) => {
  let rejected = false;
  [...picked].forEach((file) => {
    if (!["image/jpeg", "image/png"].includes(file.type) || file.size > 10 * 1024 * 1024 || files.length >= MAX_PHOTOS) { rejected = true; return; }
    files.push(file);
  });
  large = null;   // the newest one shows large
  renderPreviews();
  previews.scrollLeft = previews.scrollWidth;
  photoError.hidden = !rejected;
  if (rejected) photoError.textContent = `Use JPG or PNG photos up to 10 MB, at most ${MAX_PHOTOS}.`;
  else if (files.length) photoError.hidden = true;
};
window.addEventListener("pagehide", () => previewUrls.forEach((url) => URL.revokeObjectURL(url)));
// Coming back from another page: the browser may keep this page alive with its photos, so draw them again.
window.addEventListener("pageshow", (event) => { if (event.persisted) { previewUrls.clear(); renderPreviews(); } });
photos.addEventListener("change", () => { addFiles(photos.files); photos.value = ""; });

// Place: the phone's live position. getFix asks for a brand new, high-accuracy reading every time.
const getFix = () => new Promise((resolve, reject) => {
  if (!navigator.geolocation) { reject(new Error("This browser cannot give your location.")); return; }
  navigator.geolocation.getCurrentPosition(
    (pos) => resolve({ lat: pos.coords.latitude, lng: pos.coords.longitude, accuracy: Math.round(pos.coords.accuracy), takenAt: Date.now() }),
    (err) => reject(new Error(err.code === 1 ? "Location access is blocked. Allow it in your browser settings and try again." : "We could not get your location. Go outside or near a window and try again.")),
    { enableHighAccuracy: true, maximumAge: 0, timeout: 20000 },
  );
});
const showGps = (state, title, detail) => {
  gpsCard.dataset.state = state;
  gpsTitle.textContent = title;
  gpsDetail.textContent = detail;
};
// The map only shows the place the phone found. It cannot be moved, and nobody can put a pin on it.
let map = null, marks = [];
const drawPlace = () => {
  map ??= window.RoadNaMap?.create(document.querySelector("#cr-map"), { still: true, zoom: 17 });
  if (!map || !fix) return;
  marks.forEach((mark) => mark.remove());
  const at = [fix.lat, fix.lng];
  marks = [
    window.L.circle(at, { radius: fix.accuracy, color: "#0e7c86", weight: 2, fillColor: "#0e7c86", fillOpacity: .2, interactive: false }).addTo(map),
    window.L.circleMarker(at, { radius: 11, color: "#fff", weight: 5, fillColor: "#0e7c86", fillOpacity: 1, interactive: false }).addTo(map),
  ];
  map.setView(at, fix.accuracy > 60 ? 16 : 17, { animate: false });
};
// The server answers which city takes a report from this place. No answer (no connection) stops nobody here: it is asked again before sending.
const askPlace = async (at) => {
  const body = new URLSearchParams({
    __RequestVerificationToken: form.querySelector('input[name="__RequestVerificationToken"]').value,
    lat: at.lat.toFixed(6), lng: at.lng.toFixed(6), accuracyMeters: at.accuracy,
  });
  try {
    const answer = await (await fetch("/resident/create-report/place", { method: "POST", credentials: "same-origin", body, signal: AbortSignal.timeout(8000) })).json();
    at.refused = answer.refused ? answer.error : null;
    return answer.ok ? answer : null;
  } catch { return null; }
};
const goesTo = (where) => `Your report goes to ${where.city}, because you are there now.`;
async function locateNow() {
  if (locate.disabled) return;   // already looking
  locate.disabled = true;
  fix = null;                    // Next waits for the new place
  showGps("busy", "Finding your place", "Stay at the problem.");
  try {
    const found = await getFix();
    place = found.accuracy > MAX_ACCURACY ? null : await askPlace(found);
    fix = found;
    if (fix.refused) {
      showGps("bad", "You cannot report from here", fix.refused);
    } else if (fix.accuracy > MAX_ACCURACY) {
      showGps("bad", "Your place is not exact enough", `Your phone is about ${fix.accuracy} m off. Stand under open sky and find your place again.`);
    } else if (place?.elsewhere) {
      showGps("ok", `You are in ${place.city}`, `${goesTo(place)} Found by your phone, accurate to about ${fix.accuracy} m`);
    } else {
      showGps("ok", "You are at the problem", `Found by your phone, accurate to about ${fix.accuracy} m`);
    }
    drawPlace();
  } catch (error) {
    fix = null;
    place = null;
    showGps("bad", "We could not find your place", error.message);
  }
  locate.disabled = false;
}
locate.addEventListener("click", locateNow);

// Details: description counter + a suggested category the resident can change
// The keywords of each type come from the database (data-keywords on its tile).
const suggestRadio = (text) => {
  const lower = text.toLowerCase();
  let best = null;
  let bestHits = 0;
  radios.forEach((radio) => {
    const hits = (radio.dataset.keywords || "").split(",").map((k) => k.trim()).filter((k) => k && lower.includes(k)).length;
    if (hits > bestHits) { best = radio; bestHits = hits; }
  });
  return best;
};
description.addEventListener("input", () => {
  charCount.textContent = String(description.value.length);
  if (description.value.trim().length >= 10) { descError.hidden = true; description.setAttribute("aria-invalid", "false"); }
  if (categoryPickedByUser) return;
  const radio = suggestRadio(description.value);
  if (radio) {
    radio.checked = true;
    catNote.textContent = `We chose this from your words. You can change it.`;
    catError.hidden = true;
  }
});
radios.forEach((radio) => radio.addEventListener("change", (event) => {
  catError.hidden = true;
  if (event.isTrusted) { categoryPickedByUser = true; catNote.textContent = ""; }
}));

// Send: summary of what the resident entered, then one post with the photos
const say = (id, text) => { document.querySelector(id).textContent = text; };
const fillSummary = () => {
  const more = [...form.querySelectorAll('input[name="flags"]:checked')].map((box) => box.nextElementSibling.textContent);
  if (files.length > 1) more.push(`${files.length} photos`);
  document.querySelector("#sum-photo").src = urlOf(files[0]);
  say("#sum-type", radios.find((r) => r.checked)?.dataset.label || "");
  say("#sum-place", landmark.value.trim() || `Where you stand, accurate to about ${fix?.accuracy} m`);
  say("#sum-desc", description.value.trim());
  say("#sum-more", more.join(", "));
  fillCity();
};
const fillCity = () => {
  const note = document.querySelector("#sum-city");
  note.hidden = !place?.elsewhere;
  note.textContent = place?.elsewhere ? goesTo(place) : "";
};

const sendButton = document.querySelector("#send-btn");
const sendError = document.querySelector("#send-error");
form.addEventListener("submit", (event) => { event.preventDefault(); window.RoadNa.sending(sendReport(), sendButton); });
// Sends the form and says how much of the photos is really on its way. Answers what the server said.
// Everything sent but no answer: the city may already have the report, so the error is marked "unsure".
const STALLED = 45000;   // nothing moved for this long: stop waiting and say so
const way = document.querySelector("#send-way"), track = way.querySelector("[role=progressbar]");
const upload = (body) => new Promise((resolve, reject) => {
  const xhr = new XMLHttpRequest();
  let timer, sent = false;
  const alive = () => { clearTimeout(timer); timer = setTimeout(() => xhr.abort(), STALLED); };
  const unsure = () => reject(Object.assign(new Error("Your report may already be with the city."), { unsure: true }));
  const show = (part) => {
    const percent = Math.floor(part * 100);
    way.style.setProperty("--part", part);
    track.setAttribute("aria-valuenow", String(percent));
    say("#send-way-text", part < 1 ? `Sending your ${files.length > 1 ? "photos" : "photo"}, ${percent}%` : "Almost done");
  };
  const lost = () => (sent ? unsure() : reject(new Error("The internet is too slow or gone.")));
  xhr.upload.addEventListener("progress", (event) => { alive(); if (event.lengthComputable) show(event.loaded / event.total); });
  xhr.upload.addEventListener("load", () => { sent = true; });
  xhr.addEventListener("load", () => {
    try { resolve(JSON.parse(xhr.responseText)); }
    catch { if (xhr.status >= 500) unsure(); else resolve({ ok: false, error: "Something went wrong. Please try again." }); }
  });
  xhr.addEventListener("error", lost);
  xhr.addEventListener("abort", lost);
  xhr.addEventListener("loadend", () => { clearTimeout(timer); });
  show(0);
  way.hidden = false;
  xhr.open("POST", form.action);
  xhr.send(body);
  alive();
});
async function sendReport() {
  sendError.hidden = true;
  try {
    // A new reading right before sending, so the server sees a fresh position.
    fix = await getFix();
    if (fix.accuracy > MAX_ACCURACY) throw new Error(`Your location is not accurate enough (about ${fix.accuracy} m). Move to open sky and send again.`);
    // The resident may have walked on since the Place step. When the city is not the one they were told, they read it first and send again.
    const told = place?.elsewhere ? place.cityId : null, now = await askPlace(fix);
    if (fix.refused) throw new Error(fix.refused);
    if (now) {
      place = now;
      fillCity();
      if ((now.elsewhere ? now.cityId : null) !== told) throw new Error(`You are in ${now.city} now, so your report goes to that city. Send it if that is right.`);
    }
    const body = new FormData();
    body.append("__RequestVerificationToken", form.querySelector('input[name="__RequestVerificationToken"]').value);
    body.append("description", description.value.trim());
    body.append("categoryId", (radios.find((r) => r.checked) || {}).value || "");
    form.querySelectorAll('input[name="flags"]:checked').forEach((box) => body.append("flags", box.value));
    body.append("landmark", landmark.value.trim());
    body.append("lat", fix.lat.toFixed(6));
    body.append("lng", fix.lng.toFixed(6));
    body.append("accuracyMeters", String(fix.accuracy));
    body.append("locationAgeSeconds", String(Math.max(0, Math.round((Date.now() - fix.takenAt) / 1000))));
    if (place?.elsewhere) body.append("toldCityId", String(place.cityId));
    files.forEach((file) => body.append("photos", file, file.name));

    if (!navigator.onLine) throw new Error("There is no connection right now.");
    const result = await upload(body);
    if (!result.ok) throw new Error(result.error);
    window.location.href = result.redirect;
    return true;
  } catch (error) {
    way.hidden = true;
    sendError.querySelector("strong").textContent = error.message;
    document.querySelector("#send-again").hidden = Boolean(error.unsure);
    document.querySelector("#send-look").hidden = !error.unsure;
    sendError.hidden = false;
    return false;
  }
}

// Sending a new report after one was rejected: say which one, so the reviewer sees the link.
const fromId = new URLSearchParams(window.location.search).get("from");
if (fromId && /^RN-\d{4}-\d{4}$/.test(fromId)) {
  const note = document.querySelector("#from-note");
  note.textContent = `New report about the same place as ${fromId}, which was rejected. Write what is different now.`;
  note.hidden = false;
}
