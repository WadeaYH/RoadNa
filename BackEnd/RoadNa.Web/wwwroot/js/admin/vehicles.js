// One vehicle and "Add a vehicle" (/admin/vehicles). The server checks every rule; this script sends the forms and shows
// what it answered.
(() => {
  "use strict";
  const main = document.getElementById("main");
  if (!main) return;
  const FAILED = "That did not work. Please try again.";
  const say = (box, text) => { if (!box) return; box.textContent = text; box.hidden = !text; };

  // ---------- One vehicle ----------
  const { vehicle, version, plate } = main.dataset;
  const pageError = document.getElementById("page-error");
  const save = async (url, data, done) => {
    say(pageError, "");
    const result = await RoadNa.post(url, data, { quiet: true });
    if (result.ok) RoadNa.reload(done);
    else if (result.stale) RoadNa.reload(result.error);       // someone else saved first: show what is true now
    else { say(pageError, result.error || FAILED); pageError?.scrollIntoView({ block: "nearest" }); }
  };
  const onSubmit = (selector, work) => document.querySelector(selector)?.addEventListener("submit", (event) => {
    event.preventDefault();
    work(event.target.elements);
  });

  onSubmit("[data-out]", (f) => save(`/admin/vehicles/out-of-work/${vehicle}`, { version, reason: f.reason.value }, `${plate} is out of work.`));
  onSubmit("[data-edit]", (f) => save(`/admin/vehicles/edit/${vehicle}`, { version, plate: f.plate.value, kind: f.kind.value, departmentId: f.departmentId.value }, "Changes saved."));
  onSubmit("[data-give]", (f) => {
    const crew = f.crew.selectedOptions[0];
    if (!crew?.value) return say(pageError, "Choose a crew.");
    save(`/admin/crews/vehicle/${crew.value}`, { version: crew.dataset.version, vehicleId: vehicle }, "The crew has the vehicle.");
  });
  document.querySelector("[data-fixed]")?.addEventListener("click", () => save(`/admin/vehicles/fixed/${vehicle}`, { version }, `${plate} works again.`));

  // ---------- Its photos ----------
  const MAX_BYTES = 10 * 1024 * 1024;
  const good = (file) => /^image\/(png|jpeg)$/.test(file.type) && file.size <= MAX_BYTES;
  const WRONG = "Use JPG or PNG photos up to 10 MB.";
  const seen = document.querySelector("[data-big]"), remove = document.querySelector("[data-remove-photo]"), photosError = document.getElementById("photos-error");
  const picks = [...document.querySelectorAll("[data-see]")];
  picks.forEach((button) => button.addEventListener("click", () => {
    picks.forEach((b) => b.setAttribute("aria-pressed", String(b === button)));
    seen.href = seen.querySelector("img").src = `/vehicle/photo/${button.dataset.see}`;
    seen.querySelector("img").alt = button.getAttribute("aria-label");
    if (remove) remove.hidden = "platePhoto" in button.dataset;      // the plate is changed, never removed
  }));
  const send = async (input, url, field, room, done) => {
    const files = [...input.files];
    input.value = "";
    say(photosError, "");
    if (!files.length) return;
    if (!files.every(good)) return say(photosError, WRONG);
    if (files.length > room) return say(photosError, room === 1 ? "You can add 1 more photo." : `You can add ${room} more photos.`);
    const data = new FormData();
    data.append("version", version);
    files.forEach((file) => data.append(field, file));
    const result = await RoadNa.post(url, data, { quiet: true });
    if (result.ok) RoadNa.reload(done);
    else if (result.stale) RoadNa.reload(result.error);
    else say(photosError, result.error || FAILED);
  };
  const add = document.querySelector("[data-add-photos]"), plateFile = document.querySelector("[data-plate-file]");
  add?.addEventListener("change", () => send(add, `/admin/vehicles/add-photos/${vehicle}`, "photos", Number(add.dataset.room), "Photos added."));
  plateFile?.addEventListener("change", () => send(plateFile, `/admin/vehicles/plate-photo/${vehicle}`, "photo", 1, "The photo of the plate is saved."));
  remove?.addEventListener("click", async () => {
    const photoId = picks.find((b) => b.getAttribute("aria-pressed") === "true").dataset.see;
    let stale = "";
    const gone = await RoadNa.ask({
      title: "Remove this photo?", text: plate, points: ["Nobody sees it on this page any more."], yes: "Remove it", danger: true,
      work: async () => { const r = await RoadNa.post(`/admin/vehicles/remove-photo/${vehicle}`, { version, photoId }, { quiet: true }); stale = r.stale ? r.error : ""; return r.stale ? { ok: true } : r; },
    });
    if (gone) RoadNa.reload(stale || "Photo removed.");
  });

  // ---------- What the AI sees (only when it is switched on). It says it in words; the fields are the manager's. ----------
  const lookBox = document.querySelector("[data-look]"), digits = (text) => text.replace(/\D/g, "");
  const sayLook = (head, lines = []) => {
    lookBox.hidden = !head;
    lookBox.querySelector("[data-look-head]").textContent = head;
    lookBox.querySelector("[data-look-lines]").replaceChildren(...lines.map(([text, other]) => { const li = document.createElement("li"); li.textContent = text; li.classList.toggle("is-other", Boolean(other)); return li; }));
  };
  const lookLines = (said, typed) => {
    const lines = [];
    if (said.isVehicle === false) lines.push(["The photo does not look like a vehicle. Look at it again.", true]);
    else if (said.kind) lines.push(said.kind === typed.kind ? [`It looks like: ${said.kindName}. You chose the same.`] : [`It looks like: ${said.kindName}. You chose: ${typed.kindName}.`, true]);
    else if (typed.hasPhoto) lines.push(["The AI is not sure what kind it is."]);
    if (said.plateAsked) {
      if (!said.plate) lines.push(["The plate in the photo could not be read. Check it yourself."]);
      else if (!typed.plate.trim()) lines.push([`The photo says ${said.plate}.`]);
      else if (digits(said.plate) === digits(typed.plate)) lines.push([`The photo says ${said.plate}, the same as you typed.`]);
      else lines.push([`The photo says ${said.plate}, you typed ${typed.plate.trim().toUpperCase()}.`, true]);
    }
    return lines;
  };
  const askLook = document.querySelector("[data-ask-look]");
  askLook?.addEventListener("click", async () => {
    askLook.disabled = true;
    sayLook("The AI is looking at the photos.");
    const result = await RoadNa.post(`/admin/vehicles/look/${vehicle}`, {}, { quiet: true });
    askLook.disabled = false;
    if (result.ok) sayLook("AI advice", lookLines(result.look, { kind: askLook.dataset.kind, kindName: askLook.dataset.kindName, plate, hasPhoto: true }));
    else sayLook("No AI advice", [[result.error || FAILED]]);
  });

  // ---------- Add a vehicle: the big picture follows the form ----------
  const form = document.querySelector("[data-new]");
  if (!form) return;
  const error = form.querySelector(".form-error");
  const part = (name) => document.querySelector(`[data-preview-${name}]`);
  // A field of photos: [{ file, url }]
  const shots = (name) => {
    const box = form.querySelector(`[data-shots="${name}"]`), max = Number(box.dataset.max), list = box.querySelector("[data-shots-list]"), addButton = box.querySelector(".shots-add"), input = box.querySelector("input"), wrong = box.querySelector(".shots-error");
    const what = max === 1 ? "the photo of the plate" : "photo";
    let chosen = [];
    const draw = () => {
      list.replaceChildren(...chosen.map(({ url }, i) => {
        const item = document.createElement("li"), image = document.createElement("img"), button = document.createElement("button");
        image.src = url; image.alt = max === 1 ? "The plate" : `Photo ${i + 1}`;
        button.type = "button"; button.setAttribute("aria-label", max === 1 ? `Remove ${what}` : `Remove photo ${i + 1}`);
        button.innerHTML = '<svg class="icon" width="14" height="14" aria-hidden="true" focusable="false"><use href="#i-close"/></svg>';
        button.addEventListener("click", () => { URL.revokeObjectURL(url); chosen.splice(i, 1); say(wrong, ""); draw(); show(); input.focus(); });
        item.append(image, button);
        return item;
      }));
      addButton.hidden = chosen.length >= max;
      if (max > 1) box.querySelector("[data-shots-word]").textContent = chosen.length ? "Add more" : "Add photos";
    };
    input.addEventListener("change", () => {
      const files = [...input.files], fine = files.filter(good), room = max - chosen.length;
      input.value = "";
      chosen.push(...fine.slice(0, room).map((file) => ({ file, url: URL.createObjectURL(file) })));
      say(wrong, fine.length < files.length ? WRONG : fine.length > room ? `You can add up to ${max} photos.` : "");
      draw(); show();
    });
    return { files: () => chosen.map((c) => c.file), first: () => chosen[0]?.url, need: (words) => { say(wrong, words); input.focus(); } };
  };
  const photos = shots("photos"), platePhoto = shots("plate");
  // The first photo and the plate are looked at once each time one of them changes; the typed words are compared again at every key.
  let looked = [], said = null, asking = null;
  const typed = () => { const kind = form.querySelector("[name=kind]:checked"); return { kind: kind.value, kindName: kind.dataset.name, plate: form.elements.plate.value, hasPhoto: Boolean(looked[0]) }; };
  const look = async () => {
    const now = [photos.files()[0], platePhoto.files()[0]];
    if (now[0] === looked[0] && now[1] === looked[1]) { if (said) sayLook("AI advice", lookLines(said, typed())); return; }
    looked = now; said = null;
    const mine = asking = {};
    if (!now[0] && !now[1]) return sayLook("");
    sayLook("The AI is looking at the photos.");
    const data = new FormData();
    if (now[0]) data.append("photo", now[0]);
    if (now[1]) data.append("platePhoto", now[1]);
    const result = await RoadNa.post("/admin/vehicles/look", data, { quiet: true });
    if (mine !== asking) return;                                   // the photos changed meanwhile: that answer is about the old ones
    if (result.ok) { said = result.look; sayLook("AI advice", lookLines(said, typed())); }
    else sayLook("No AI advice", [[result.error || FAILED]]);
  };
  const show = () => {
    const kind = form.querySelector("[name=kind]:checked");
    const picture = kind.parentElement.querySelector("img");
    part("name").textContent = kind.dataset.name;
    const src = photos.first() || picture?.src;
    part("picture").hidden = !src;
    part("icon").hidden = !!src;
    part("picture").toggleAttribute("data-photo", Boolean(photos.first()));
    if (src) part("picture").src = src;
    const crews = [...document.querySelectorAll("[data-need] li")];
    crews.forEach((crew) => { crew.hidden = crew.dataset.kind !== kind.value; });
    document.querySelector("[data-need-none]").hidden = crews.some((crew) => !crew.hidden);
    say(part("plate"), form.elements.plate.value.trim().toUpperCase());
    if (lookBox) look();
  };
  for (const change of ["input", "change"]) form.addEventListener(change, () => { show(); say(error, ""); });
  show();

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    const f = form.elements;
    say(error, "");
    if (!photos.files().length) return photos.need("Add a photo of the vehicle.");
    if (!platePhoto.files().length) return platePhoto.need("Add a photo of the plate.");
    const data = new FormData();
    for (const [key, value] of [["kind", f.kind.value], ["plate", f.plate.value], ["departmentId", f.departmentId.value || 0]]) data.append(key, value);
    photos.files().forEach((file) => data.append("photos", file));
    data.append("platePhoto", platePhoto.files()[0]);
    const result = await RoadNa.post("/admin/vehicles/create", data, { quiet: true });
    if (result.ok) {
      history.replaceState(null, "", `/admin/vehicles/details/${result.id}`);
      RoadNa.reload("Vehicle added.");
    } else say(error, result.error || FAILED);
  });
})();
