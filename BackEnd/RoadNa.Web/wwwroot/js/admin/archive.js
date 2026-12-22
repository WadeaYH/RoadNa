"use strict";

// The archive. The server draws the rows; this script filters them and, when a row is chosen,
// loads that report's history from /admin/archive/history.
const $ = (id) => document.getElementById(id);
const rows = [...document.querySelectorAll("#rows tr")];
let selected = null;

const matches = (row) => {
  const q = $("q").value.trim().toLowerCase();
  const outcome = $("outcome").value, dept = $("dept").value, period = Number($("period").value) || 0;
  return (!q || row.dataset.text.includes(q)) && (!outcome || row.dataset.outcome === outcome)
    && (!dept || row.dataset.dept === dept) && (!period || Number(row.dataset.age) <= period);
};

function render() {
  let shown = 0;
  rows.forEach((row) => {
    const ok = matches(row);
    row.hidden = !ok;
    row.setAttribute("aria-selected", String(row === selected));
    if (ok) shown += 1;
  });
  $("arch-count").textContent = `${shown} of ${rows.length} finished reports`;
  $("empty").hidden = shown > 0;
}

async function show(row) {
  selected = row;
  const button = row.querySelector(".row-btn");
  $("detail").hidden = false;
  const text = (sel) => row.querySelector(sel)?.textContent.trim() ?? "";
  $("detail-title").textContent = `${button.textContent} (${text(".mono")})`;
  $("detail-sub").textContent = `${row.children[1].textContent.trim()} · ${text(".js-dept")}`;
  const chip = row.querySelector(".chip");
  $("detail-chip").className = chip.className;
  $("detail-chip").textContent = chip.textContent;
  const open = text(".js-open");
  const facts = [["Finished", text(".js-finished")], ["Open for", open.startsWith("open ") ? open.slice(5) : "Less than a day"], ["Resident rating", text(".js-rating")]];
  $("detail-facts").replaceChildren(...facts.map(([k, v]) => {
    const wrap = document.createElement("div");
    wrap.append(Object.assign(document.createElement("dt"), { textContent: k }), Object.assign(document.createElement("dd"), { textContent: v }));
    return wrap;
  }));
  $("detail-history").replaceChildren(Object.assign(document.createElement("li"), { textContent: "Loading the history…" }));
  window.RoadNa.reportHelp($("d-help"), row.dataset.id);
  render();
  $("detail").scrollIntoView({ behavior: window.matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth", block: "nearest" });
  try {
    const response = await fetch(`/admin/archive/history?id=${row.dataset.id}`, { credentials: "same-origin" });
    const lines = response.ok ? await response.json() : [];
    $("detail-history").replaceChildren(...(lines.length ? lines : [{ at: "", who: "", what: "No history recorded." }]).map((l) => {
      const li = document.createElement("li");
      li.append(`${l.what}${l.who ? ` (${l.who})` : ""}`, Object.assign(document.createElement("small"), { textContent: l.at }));
      return li;
    }));
  } catch {
    $("detail-history").replaceChildren(Object.assign(document.createElement("li"), { textContent: "We could not load the history." }));
  }
}

$("rows").addEventListener("click", (e) => {
  const row = e.target.closest("tr[data-id]");
  if (row) show(row);
});
["q", "outcome", "dept", "period"].forEach((id) => $(id).addEventListener(id === "q" ? "input" : "change", render));
$("clear").addEventListener("click", () => { ["q", "outcome", "dept", "period"].forEach((id) => { $(id).value = ""; }); render(); $("q").focus(); });
render();
