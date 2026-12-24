// One crew and the new crew form (/admin/crews). The server checks every rule; this script sends the forms, shows what
// it answered, and on "New crew" offers only the people and vehicles of the chosen department.
(() => {
  "use strict";
  const main = document.getElementById("main");
  if (!main) return;
  const say = (box, text) => { if (!box) return; box.textContent = text; box.hidden = !text; };

  // Someone else saved first: draw the page again with what is true now, and say so.
  const send = async (url, data) => {
    const result = await RoadNa.post(url, data, { quiet: true });
    if (result.stale) RoadNa.reload(result.error);
    return result;
  };

  // ---------- One crew ----------
  const { crew, version, name } = main.dataset;
  const pageError = document.getElementById("page-error");
  const onSubmit = (selector, work) => document.querySelector(selector)?.addEventListener("submit", async (event) => {
    event.preventDefault();
    say(pageError, "");
    const form = event.target;
    const [url, data, done] = work(form.elements);
    if (!url) return;
    const result = await send(url, data);
    if (result.ok) RoadNa.reload(done);
    else if (!result.stale) say(pageError, result.error || "That did not work. Please try again.");
  });

  onSubmit("[data-add-member]", (f) => f.userId.value
    ? ["/admin/people/move", { userId: f.userId.value, toTeamId: crew, fromVersion: 0, toVersion: version }, `${f.userId.selectedOptions[0].textContent} joined ${name}.`]
    : [null]);
  onSubmit("[data-vehicle]", (f) => [`/admin/crews/vehicle/${crew}`, { version, vehicleId: f.vehicleId.value }, "Vehicle saved."]);
  onSubmit("[data-edit]", (f) => [`/admin/crews/edit/${crew}`, { version, name: f.name.value, leaderId: f.leaderId.value, supervisorId: f.supervisorId.value }, "Changes saved."]);

  document.querySelector("[data-close]")?.addEventListener("click", async () => {
    const done = await RoadNa.ask({
      title: `Close ${name}?`,
      points: ["Its people and vehicle become free.", "Jobs not started yet go back to the waiting list.", "It cannot be opened again."],
      yes: "Close crew",
      danger: true,
      work: () => send(`/admin/crews/close/${crew}`, { version }),
    });
    if (done) RoadNa.reload(`${name} is closed.`);
  });

  // ---------- New crew ----------
  const form = document.querySelector("[data-new]");
  if (!form) return;
  const department = form.elements.departmentId;
  const error = form.querySelector(".form-error");
  const boxes = [...form.querySelectorAll(".people-pick label")];
  const nobody = document.querySelector("[data-nobody]");

  // A person with no department yet can join any: they take the crew's.
  const fits = (node) => !node.dataset.dept || node.dataset.dept === department.value;
  const offer = () => {
    for (const select of [form.elements.leaderId, form.elements.supervisorId, form.elements.vehicleId]) {
      for (const option of select.options) if (option.value) option.hidden = !fits(option);
      if (select.selectedOptions[0]?.hidden) select.value = "";
      select.dispatchEvent(new CustomEvent("select:sync"));
    }
    for (const label of boxes) {
      label.hidden = !fits(label);
      if (label.hidden) label.firstElementChild.checked = false;
    }
    const members = boxes.filter((label) => !label.hidden).length;
    form.querySelector("[data-no-members]").hidden = members > 0;
    const leaders = [...form.elements.leaderId.options].filter((o) => o.value && !o.hidden).length;
    nobody.hidden = leaders > 0 && members >= 2;
    count();
  };
  const count = () => { form.querySelector("[data-picked]").textContent = `${boxes.filter((l) => l.firstElementChild.checked).length} chosen`; };

  department.addEventListener("change", offer);
  form.addEventListener("change", count);
  // Start on a department that has someone free to lead, if there is one.
  const led = [...form.elements.leaderId.options].find((o) => o.value && o.dataset.dept)?.dataset.dept;
  if (led && ![...form.elements.leaderId.options].some((o) => o.value && fits(o))) {
    department.value = led;
    department.dispatchEvent(new CustomEvent("select:sync"));
  }
  offer();

  // A message about the form as it was says nothing about the form as it is now.
  for (const change of ["input", "change"]) form.addEventListener(change, () => say(error, ""));

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    say(error, "");
    const f = form.elements;
    const result = await send("/admin/crews/create", {
      name: f.name.value, departmentId: f.departmentId.value, leaderId: f.leaderId.value || 0, supervisorId: f.supervisorId.value || 0,
      vehicleId: f.vehicleId.value, members: boxes.filter((l) => l.firstElementChild.checked).map((l) => l.firstElementChild.value),
    });
    if (result.ok) {
      history.replaceState(null, "", `/admin/crews/details/${result.id}`);
      RoadNa.reload("Crew created.");
    } else if (!result.stale) say(error, result.error || "That did not work. Please try again.");
  });
})();
