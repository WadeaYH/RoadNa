"use strict";

// AI documents (super admin). The cards are drawn by the server. This script only posts the small actions
// (add a file, add text, edit, replace the file, block, delete, sync now) and reloads to show the new state.
const { post, toast, ask, reload } = window.RoadNa;
const $ = (id) => document.getElementById(id);

const showError = (form, text) => {
  const line = form.querySelector(".form-error");
  line.textContent = text || "That did not work. Please try again.";
  line.hidden = false;
  line.scrollIntoView({ block: "nearest" });
};
const clearError = (form) => { form.querySelector(".form-error").hidden = true; };

// "All staff roles" and "All cities" tick or untick every box under them, and follow them back.
const GROUPS = [["[data-all-roles]", "roles"], ["[data-all-cities]", "cities"]];
const wireBoxes = (form) => GROUPS.forEach(([allSel, name]) => {
  const all = form.querySelector(allSel);
  const boxes = [...form.querySelectorAll(`input[name="${name}"]`)];
  all.addEventListener("change", () => boxes.forEach((b) => { b.checked = all.checked; }));
  boxes.forEach((b) => b.addEventListener("change", () => { all.checked = boxes.every((x) => x.checked); }));
});
const setBoxes = (form, allSel, name, values) => {
  const boxes = [...form.querySelectorAll(`input[name="${name}"]`)];
  boxes.forEach((b) => { b.checked = values.includes(b.value); });
  form.querySelector(allSel).checked = boxes.every((b) => b.checked);
};
const setRoles = (form, values) => setBoxes(form, "[data-all-roles]", "roles", values);
// A document with no cities is for every city: every box ticked.
const setCities = (form, values) => setBoxes(form, "[data-all-cities]", "cities",
  values.length ? values : [...form.querySelectorAll('input[name="cities"]')].map((b) => b.value));
const cityList = (d) => (d.cities ? d.cities.split(",") : []);
["add-file-form", "add-text-form", "edit-form"].forEach((id) => wireBoxes($(id)));

// ---------- Add: a file or text, two tabs in one dialog ----------
const tabs = [$("tab-file"), $("tab-text")];
const selectTab = (tab) => tabs.forEach((t) => {
  const on = t === tab;
  t.setAttribute("aria-selected", String(on));
  t.tabIndex = on ? 0 : -1;
  $(t.getAttribute("aria-controls")).hidden = !on;
});
tabs.forEach((t) => {
  t.addEventListener("click", () => selectTab(t));
  t.addEventListener("keydown", (e) => {
    if (e.key !== "ArrowRight" && e.key !== "ArrowLeft") return;
    e.preventDefault();
    const other = tabs.find((x) => x !== t);
    other.focus();
    selectTab(other);
  });
});
$("add-open").addEventListener("click", () => $("add-dialog").showModal());
document.querySelectorAll("dialog [data-close]").forEach((button) => button.addEventListener("click", () => button.closest("dialog").close()));
for (const form of [$("add-file-form"), $("add-text-form")]) {
  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    clearError(form);
    const result = await post(form.getAttribute("action"), new FormData(form));
    if (result.ok) reload(result.message); else showError(form, result.error);
  });
}

// ---------- One document: edit, block or let the AI read it, delete ----------
const edit = $("edit-dialog"), editForm = $("edit-form");
const blockPoints = ["The AI stops reading it at once.", "The document stays here, and you can turn it on again."];

async function openEdit(d) {
  clearError(editForm);
  editForm.elements.id.value = d.id;
  editForm.elements.title.value = d.title;
  editForm.elements.status.value = d.status;
  setRoles(editForm, d.roles.split(","));
  setCities(editForm, cityList(d));
  const typed = d.typed === "true";
  $("edit-text-field").hidden = !typed;
  $("edit-file-field").hidden = typed;
  $("edit-doc-file").value = "";
  if (typed) {
    editForm.elements.text.value = "";
    const text = await fetch(`/admin/ai-documents/text/${d.id}`, { credentials: "same-origin" }).then((r) => r.json()).catch(() => null);
    if (!text?.ok) { toast(text?.error || "The text could not be loaded. Please try again."); return; }
    editForm.elements.text.value = text.text;
  }
  edit.showModal();
}

document.addEventListener("click", async (e) => {   // the rows are replaced when the page changes
  const d = e.target.closest(".doc")?.dataset;
  if (!d) return;
  if (e.target.closest("[data-edit]")) openEdit(d);

  if (e.target.closest("[data-toggle-status]")) {
    const block = d.status === "active";
    const send = () => post("/admin/ai-documents/update", {
      id: d.id, title: d.title, allCities: cityList(d).length === 0, cities: cityList(d), roles: d.roles.split(","), status: block ? "blocked" : "active",
    });
    const result = block ? await ask({ title: "Block this document?", text: d.title, points: blockPoints, yes: "Block it", danger: true, work: send }) : await send();
    if (result?.ok) reload(result.message); else if (result) toast(result.error || "That did not work. Please try again.");
  }

  if (e.target.closest("[data-delete]")) {
    const result = await ask({
      title: "Delete this document?", text: d.title, yes: "Delete it", danger: true,
      points: ["The AI stops using it at once.", "It leaves this list, and you cannot bring it back from here.", ...(d.typed === "true" ? [] : ["The original file moves to a \"removed\" folder on the server."])],
      work: () => post("/admin/ai-documents/delete", { id: d.id }),
    });
    if (result) reload(result.message);
  }
});

editForm.addEventListener("submit", async (e) => {
  e.preventDefault();
  clearError(editForm);
  const data = new FormData(editForm), was = document.querySelector(`.doc[data-id="${data.get("id")}"]`).dataset;
  if ($("edit-text-field").hidden) data.delete("text");   // an uploaded file's text only changes with a new file
  const send = () => post("/admin/ai-documents/update", data);
  if (was.status === "active" && data.get("status") === "blocked") {
    const result = await ask({ title: "Block this document?", text: was.title, points: blockPoints, yes: "Save and block it", danger: true, work: send });
    if (result) reload(result.message);
    return;
  }
  const result = await send();
  if (result.ok) reload(result.message); else showError(editForm, result.error);
});

$("edit-replace").addEventListener("click", async () => {
  clearError(editForm);
  const file = $("edit-doc-file").files[0];
  if (!file) { showError(editForm, "Choose the new file first."); return; }
  const data = new FormData();
  data.set("id", editForm.elements.id.value);
  data.set("file", file);
  const result = await post("/admin/ai-documents/replace-file", data);
  if (result.ok) reload(result.message); else showError(editForm, result.error);
});

$("sync-now").addEventListener("click", async () => {
  const result = await post("/admin/ai-documents/sync-now");
  if (result.ok) reload(result.message); else toast(result.error || "That did not work. Please try again.");
});

// ---------- Try a question: the staff chat answers it ----------
document.querySelectorAll("[data-ask]").forEach((button) => button.addEventListener("click", () => window.RoadNaAI?.ask(button.dataset.ask)));
$("try-form").addEventListener("submit", (e) => {
  e.preventDefault();
  const question = $("try-q").value.trim();
  if (!question) { $("try-q").focus(); return; }
  $("try-q").value = "";
  window.RoadNaAI?.ask(question);
});
