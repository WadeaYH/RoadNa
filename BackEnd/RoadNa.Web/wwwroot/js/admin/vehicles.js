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

  // ---------- Add a vehicle: the big picture follows the form ----------
  const form = document.querySelector("[data-new]");
  if (!form) return;
  const error = form.querySelector(".form-error");
  const part = (name) => document.querySelector(`[data-preview-${name}]`);
  const show = () => {
    const kind = form.querySelector("[name=kind]:checked");
    const picture = kind.parentElement.querySelector("img");
    part("name").textContent = kind.dataset.name;
    part("picture").hidden = !picture;
    part("icon").hidden = !!picture;
    if (picture) part("picture").src = picture.src;
    say(part("plate"), form.elements.plate.value.trim().toUpperCase());
  };
  for (const change of ["input", "change"]) form.addEventListener(change, () => { show(); say(error, ""); });
  show();

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    const f = form.elements;
    const result = await RoadNa.post("/admin/vehicles/create", { kind: f.kind.value, plate: f.plate.value, departmentId: f.departmentId.value || 0 }, { quiet: true });
    if (result.ok) {
      history.replaceState(null, "", `/admin/vehicles/details/${result.id}`);
      RoadNa.reload("Vehicle added.");
    } else say(error, result.error || FAILED);
  });
})();
