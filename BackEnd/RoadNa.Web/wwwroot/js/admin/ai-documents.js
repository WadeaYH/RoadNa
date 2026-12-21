"use strict";

// AI documents (super admin). The list is drawn by the server. This script only posts the small actions
// (add a file, add text, edit, replace the file, block, delete, sync now) and reloads to show the new state.
const { post, toast } = window.RoadNa;
const $ = (id) => document.getElementById(id);
const reloadSoon = () => setTimeout(() => location.reload(), 900);

const showError = (form, text) => {
  const line = form.querySelector("[data-error]");
  line.textContent = text || "That did not work.";
  line.hidden = false;
};
const clearError = (form) => { form.querySelector("[data-error]").hidden = true; };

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

// Add by file or by text: two tabs.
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

// The same send for both add forms.
for (const form of [$("add-file-form"), $("add-text-form")]) {
  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    clearError(form);
    const button = form.querySelector("button[type=submit]");
    button.disabled = true;
    const result = await post(form.getAttribute("action"), new FormData(form));
    button.disabled = false;
    if (!result.ok) { showError(form, result.error); return; }
    toast(result.message);
    reloadSoon();
  });
}

// Rows: edit, block or unblock, delete.
const rowOf = (el) => el.closest("tr");
const edit = $("edit-dialog"), editForm = $("edit-form");
const del = $("delete-dialog");
let deleting = null;

$("doc-rows")?.addEventListener("click", async (e) => {
  const row = rowOf(e.target);
  if (!row) return;
  const d = row.dataset;

  if (e.target.closest("[data-edit]")) {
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
      const text = await (await fetch(`/admin/ai-documents/text/${d.id}`, { credentials: "same-origin" })).json().catch(() => null);
      if (!text?.ok) { toast(text?.error || "We could not load the text."); return; }
      editForm.elements.text.value = text.text;
    }
    edit.showModal();
  }

  if (e.target.closest("[data-toggle-status]")) {
    const result = await post("/admin/ai-documents/update", {
      id: d.id, title: d.title, allCities: cityList(d).length === 0, cities: cityList(d), roles: d.roles.split(","), status: d.status === "active" ? "blocked" : "active",
    });
    if (result.ok) { toast(result.message); reloadSoon(); }
  }

  if (e.target.closest("[data-delete]")) {
    deleting = d.id;
    $("delete-about").textContent = `"${d.title}" will be removed from the list.`;
    del.showModal();
  }
});

$("edit-cancel").addEventListener("click", () => edit.close());
editForm.addEventListener("submit", async (e) => {
  e.preventDefault();
  clearError(editForm);
  const data = new FormData(editForm);
  if ($("edit-text-field").hidden) data.delete("text");   // an uploaded file's text only changes with a new file
  const result = await post("/admin/ai-documents/update", data);
  if (!result.ok) { showError(editForm, result.error); return; }
  edit.close();
  toast(result.message);
  reloadSoon();
});

$("edit-replace").addEventListener("click", async () => {
  clearError(editForm);
  const file = $("edit-doc-file").files[0];
  if (!file) { showError(editForm, "Choose the new file first."); return; }
  const data = new FormData();
  data.set("id", editForm.elements.id.value);
  data.set("file", file);
  const result = await post("/admin/ai-documents/replace-file", data);
  if (!result.ok) { showError(editForm, result.error); return; }
  edit.close();
  toast(result.message);
  reloadSoon();
});

$("delete-cancel").addEventListener("click", () => del.close());
$("delete-form").addEventListener("submit", async (e) => {
  e.preventDefault();
  const result = await post("/admin/ai-documents/delete", { id: deleting });
  del.close();
  if (result.ok) { toast(result.message); reloadSoon(); }
});

$("sync-now").addEventListener("click", async () => {
  const button = $("sync-now");
  button.disabled = true;
  const result = await post("/admin/ai-documents/sync-now");
  button.disabled = false;
  if (result.ok) { toast(result.message); reloadSoon(); }
});
