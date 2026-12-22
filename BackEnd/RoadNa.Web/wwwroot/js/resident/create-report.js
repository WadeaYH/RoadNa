"use strict";

// The four-step wizard: a camera photo, the phone's live location, the details, then one post to the server.
// The place is never picked on a map: the position comes from the phone's GPS and is checked again by the server.
const form = document.querySelector("#report-form");
const stepper = document.querySelector("#stepper");
const steps = [...form.querySelectorAll(".wiz-step")];
const description = document.querySelector("#description");
const charCount = document.querySelector("#char-count");
const landmark = document.querySelector("#landmark");
const photoError = document.querySelector("#photo-error");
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
let current = 0;
let categoryPickedByUser = false;

// Steps
const stepNames = ["Photo", "Place", "Details", "Send"];
// The road and the scene beside the form follow the step: the pin drives on, and the scene plays one move
const road = document.querySelector("#road-progress");
const scene = document.querySelector("#cr-scene");
const sceneCaption = document.querySelector("#cr-scene-cap");
const CAPTIONS = {
  photo: "A photo shows the crew exactly what to bring.",
  place: "Your live location sends the team to the right spot.",
  details: "A few words tell us how urgent it is.",
  send: "It goes straight to the municipality. We keep you posted.",
};
const showScene = (index) => {
  const name = steps[index].dataset.step;
  road.style.setProperty("--i", index);
  road.classList.remove("is-moving");
  void road.offsetWidth; // restart the pin's hop
  road.classList.add("is-moving");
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
  stepLabel.textContent = `Step ${index + 1} of ${steps.length} · ${stepNames[index]}`;
  steps.forEach((step, i) => { step.hidden = i !== index; });
  stepper.querySelectorAll(".stepper__item").forEach((item, i) => {
    item.classList.toggle("is-current", i === index);
    item.classList.toggle("is-done", i < index);
  });
  if (steps[index].dataset.step === "place" && !fix) locateNow();
  if (steps[index].dataset.step === "send") fillSummary();
  const heading = steps[index].querySelector("h2");
  heading.setAttribute("tabindex", "-1");
  heading.focus({ preventScroll: true });
  window.scrollTo({ top: 0, behavior: window.matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth" });
};

const stepIsValid = () => {
  const step = steps[current].dataset.step;
  if (step === "photo" && files.length === 0) {
    photoError.textContent = "Take a photo of the problem first.";
    photoError.hidden = false;
    return false;
  }
  if (step === "place" && !(fix && fix.accuracy <= MAX_ACCURACY)) {
    if (!fix) locateNow();
    return false;
  }
  const fields = [...steps[current].querySelectorAll("input[required], textarea[required]")];
  const radioGroupMissing = steps[current].querySelector('input[name="categoryId"]') && !radios.some((r) => r.checked);
  const bad = fields.find((field) => field.type !== "radio" && !field.checkValidity());
  if (bad) { bad.reportValidity(); return false; }
  if (radioGroupMissing) { radios[0].setCustomValidity("Choose the type of problem."); radios[0].reportValidity(); radios[0].setCustomValidity(""); return false; }
  return true;
};

form.querySelectorAll("[data-wiz]").forEach((button) => {
  button.addEventListener("click", () => {
    if (button.dataset.wiz === "back") { show(Math.max(0, current - 1)); return; }
    if (stepIsValid()) show(Math.min(steps.length - 1, current + 1));
  });
});

// Photos: kept in memory and sent with the report. Previews use object URLs that live only in this tab.
const previewUrls = new Map();
const renderPreviews = () => {
  previews.innerHTML = "";
  files.forEach((file, index) => {
    const url = previewUrls.get(file) || URL.createObjectURL(file);
    previewUrls.set(file, url);
    const item = document.createElement("li");
    item.className = "preview";
    const img = document.createElement("img");
    img.src = url;
    img.alt = `Photo ${index + 1}`;
    const remove = document.createElement("button");
    remove.type = "button";
    remove.setAttribute("aria-label", `Remove photo ${index + 1}`);
    remove.innerHTML = "&times;";
    remove.addEventListener("click", () => {
      URL.revokeObjectURL(url);
      previewUrls.delete(file);
      files.splice(files.indexOf(file), 1);
      renderPreviews();
    });
    item.append(img, remove);
    previews.append(item);
  });
  previews.hidden = files.length === 0;
};
const addFiles = (picked) => {
  let rejected = false;
  [...picked].forEach((file) => {
    if (!["image/jpeg", "image/png"].includes(file.type) || file.size > 10 * 1024 * 1024 || files.length >= MAX_PHOTOS) { rejected = true; return; }
    files.push(file);
  });
  renderPreviews();
  photoError.hidden = !rejected;
  if (rejected) photoError.textContent = `Use JPG or PNG photos up to 10 MB, at most ${MAX_PHOTOS}.`;
  else if (files.length) photoError.hidden = true;
};
window.addEventListener("pagehide", () => previewUrls.forEach((url) => URL.revokeObjectURL(url)));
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
async function locateNow() {
  locate.disabled = true;
  showGps("busy", "Checking your location...", "Stay where the problem is.");
  try {
    fix = await getFix();
    if (fix.accuracy > MAX_ACCURACY) {
      showGps("bad", `Not accurate enough (about ${fix.accuracy} m)`, "Move to open sky, then check again. We need within 100 m.");
    } else {
      showGps("ok", "Location found", `Accurate to about ${fix.accuracy} m. The area is chosen for you.`);
    }
  } catch (error) {
    fix = null;
    showGps("bad", "Location not available", error.message);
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
  if (categoryPickedByUser) return;
  const radio = suggestRadio(description.value);
  if (radio) {
    radio.checked = true;
    catNote.textContent = `We picked "${radio.dataset.label}" from your description. Change it if that is not right.`;
    catNote.hidden = false;
  }
});
radios.forEach((radio) => radio.addEventListener("change", (event) => {
  if (event.isTrusted) { categoryPickedByUser = true; catNote.hidden = true; }
}));

// Send: summary of what the resident entered, then one post with the photos
const fillSummary = () => {
  const chosen = radios.find((r) => r.checked);
  document.querySelector("#sum-photos").textContent = files.length ? `${files.length} photo${files.length > 1 ? "s" : ""}` : "None";
  document.querySelector("#sum-place").textContent = fix ? `Live location (about ${fix.accuracy} m)` : "-";
  document.querySelector("#sum-type").textContent = chosen ? chosen.dataset.label : "-";
  const text = description.value.trim();
  document.querySelector("#sum-desc").textContent = text.length > 140 ? `${text.slice(0, 140)}...` : text || "-";
};

const sendButton = document.querySelector("#send-btn");
const sendError = document.querySelector("#send-error");
form.addEventListener("submit", (event) => { event.preventDefault(); window.RoadNa.sending(sendReport(), sendButton); });
async function sendReport() {
  sendError.hidden = true;
  try {
    // A new reading right before sending, so the server sees a fresh position.
    fix = await getFix();
    if (fix.accuracy > MAX_ACCURACY) throw new Error(`Your location is not accurate enough (about ${fix.accuracy} m). Move to open sky and send again.`);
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
    files.forEach((file) => body.append("photos", file, file.name));

    const response = await fetch(form.action, { method: "POST", body, credentials: "same-origin" });
    const result = await response.json().catch(() => ({ ok: false, error: "Something went wrong. Please try again." }));
    if (!result.ok) throw new Error(result.error);
    window.location.href = result.redirect;
    return true;
  } catch (error) {
    sendError.textContent = error.message;
    sendError.hidden = false;
    return false;
  }
}

// Entrance
if (!window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
  document.querySelectorAll(".stepper__item").forEach((item, i) => {
    item.animate([{ opacity: 0, transform: "translateY(6px)" }, { opacity: 1, transform: "none" }], {
      duration: 400, delay: 80 * i, easing: "cubic-bezier(0.2, 0.7, 0.2, 1)", fill: "backwards",
    });
  });
}

// Sending a new report after one was rejected: say which one, so the reviewer sees the link.
const fromId = new URLSearchParams(window.location.search).get("from");
if (fromId && /^RN-\d{4}-\d{4}$/.test(fromId)) {
  const note = document.querySelector("#from-note");
  note.textContent = `New report about the same place as ${fromId}, which was rejected. Add what is different now, so the reviewer can tell.`;
  note.hidden = false;
}
