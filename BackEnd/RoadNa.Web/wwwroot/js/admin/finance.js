"use strict";

// Budget and costs: draws the year's figures that the server writes into #finance-data (see data/finance-live.js).
// Every number is on the page as text from the start; only the lines and bars draw themselves once (ui.js adds .is-seen).
const D = window.RoadNaFinance;
const V = window.RoadNaVolunteer;
const { esc } = window.RoadNa;
const $ = (id) => document.getElementById(id);
const T = D.totals(), HELP = V.totals();
const n0 = (n) => Math.round(n).toLocaleString("en");
const share = (n, whole) => (whole > 0 ? Math.max(0, Math.min(100, (n / whole) * 100)) : 0);
const plural = (n, one, many = `${one}s`) => `${Number(n).toLocaleString("en")} ${Number(n) === 1 ? one : many}`;
/** Gives the bars and marks inside a box their size and place (no inline styles in the markup). */
const size = (box) => {
  box.querySelectorAll("[data-w]").forEach((el) => { el.style.width = `${el.dataset.w}%`; });
  box.querySelectorAll("[data-left]").forEach((el) => { el.style.left = `${el.dataset.left}%`; });
  box.querySelectorAll("[data-top]").forEach((el) => { el.style.top = `${el.dataset.top}%`; });
};
const table = (heads, rows) => `<table class="table"><thead><tr>${heads.map((h, i) => `<th scope="col"${i ? ' class="num"' : ""}>${h}</th>`).join("")}</tr></thead><tbody>${rows.map((r) => `<tr>${r.map((c, i) => (i ? `<td class="num">${c}</td>` : `<th scope="row">${c}</th>`)).join("")}</tr>`).join("")}</tbody></table>`;

// ---------- Spent so far, month after month, against an even plan ----------
/** The first round number above the highest point, so the four steps of the scale are easy to read. */
const roundUp = (n) => { const unit = 10 ** Math.floor(Math.log10(Math.max(n, 4) / 4)); return [1, 2, 2.5, 5, 10].map((s) => s * unit * 4).find((v) => v >= n); };
const short = (n) => (n >= 1000 ? `${(n / 1000).toLocaleString("en", { maximumFractionDigits: 1 })}k` : n0(n));

function trend(range) {
  const months = D.MONTHS.slice(-range), values = D.MONTHLY.slice(-range);
  let total = 0;
  const points = values.map((v, i) => ({ month: months[i], spent: v, sum: (total += v), plan: T.plan * (i + 1) }));
  const top = roundUp(Math.max(total, T.plan * points.length)), x = (i) => ((i + .5) / points.length) * 100, y = (v) => (1 - v / top) * 100;
  const path = (key) => points.map((p, i) => `${i ? "L" : "M"}${x(i).toFixed(2)} ${y(p[key]).toFixed(2)}`).join("");
  const diff = total - T.plan * points.length, whole = points.length === D.MONTHS.length, even = `An even plan is ${n0(T.plan)} JOD a month`;

  $("spent-title").textContent = whole ? `Spent in ${D.YEAR}` : `Spent in the last ${points.length} months`;
  $("k-spent").textContent = n0(total);
  // The line counts every department. While some have no budget, the plan is only of the others, so the two are not taken from each other.
  $("k-spent-note").textContent = !T.plan ? "There is no budget for this year, so there is no plan to compare with."
    : T.noBudget ? `${even}, only for the departments with a budget.${T.spentWithout ? ` The others spent ${n0(T.spentWithout)} JOD in ${D.YEAR}.` : ""}`
    : !total ? `Nothing is spent yet. ${even}.` : `${n0(Math.abs(diff))} JOD ${diff > 0 ? "over" : "under"} an even plan of ${n0(T.plan)} JOD a month.`;
  // One month is a comparison, not a line: two columns, the spending beside the even plan.
  const one = points.length === 1, column = (label, value, cls) => `<span class="spent__pair-col"><span class="spent__pair-bar"><i class="${cls}" data-top="${y(value)}"></i></span><span>${label} <b>${n0(value)} JOD</b></span></span>`;
  $("trend-chart").classList.toggle("spent__chart--one", one);
  $("trend-chart").innerHTML = `
    <div class="spent__axis" aria-hidden="true">${[4, 3, 2, 1, 0].map((s) => `<span>${short((top / 4) * s)}</span>`).join("")}</div>
    <div class="spent__plot">${one ? `<div class="spent__pair">${column(`${points[0].month}, spent`, points[0].sum, "")}${column("Even plan", points[0].plan, "is-plan")}</div>` : `<svg viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true" focusable="false">
        <defs><pattern id="spent-hatch" width="7" height="7" patternUnits="userSpaceOnUse" patternTransform="rotate(45) scale(.3 .5)"><path d="M0 0V7" class="spent__hatch"/></pattern></defs>
        <g class="spent__drawing"><path d="${path("sum")}L${x(points.length - 1)} 100L${x(0)} 100Z" fill="url(#spent-hatch)"/><path d="${path("plan")}" class="spent__line spent__line--plan"/><path d="${path("sum")}" class="spent__line"/></g></svg>
      <div class="spent__months" role="group" aria-label="Months, use the arrow keys">${points.map((p, i) => `<button type="button" class="${i >= points.length / 2 ? "is-end" : ""}" tabindex="${i === points.length - 1 ? 0 : -1}" aria-label="${p.month}: ${n0(p.spent)} JOD, ${n0(p.sum)} JOD so far, even plan ${n0(p.plan)} JOD">
        <span class="spent__col"><i data-top="${y(p.sum)}"></i></span><span class="spent__tip"><b>${p.month}</b><span>This month <b>${n0(p.spent)}</b></span><span>So far <b>${n0(p.sum)}</b></span><span>Even plan <b>${n0(p.plan)}</b></span></span><span class="spent__label">${p.month}</span></button>`).join("")}</div>`}</div>`;
  size($("trend-chart"));
  $("trend-table").innerHTML = table(["Month", "Spent", "So far", "Even plan"], points.map((p) => [p.month, n0(p.spent), n0(p.sum), n0(p.plan)]));
}
$("trend-chart").addEventListener("keydown", (e) => {
  const step = { ArrowRight: 1, ArrowLeft: -1 }[e.key], days = [...e.currentTarget.querySelectorAll("button")], at = days.indexOf(document.activeElement);
  if (!step || at < 0) return;
  e.preventDefault();
  const next = days[Math.max(0, Math.min(days.length - 1, at + step))];
  days.forEach((d) => { d.tabIndex = d === next ? 0 : -1; });
  next.focus();
});
document.querySelectorAll("[data-range]").forEach((b) => b.addEventListener("click", () => {
  document.querySelectorAll("[data-range]").forEach((other) => other.setAttribute("aria-pressed", String(other === b)));
  trend(Number(b.dataset.range));
}));
trend(12);

// ---------- What one repair costs, by department (the most expensive in amber) ----------
(() => {
  // The server works the average out: the money over the different reports with a cost in that year, not over the ones closed in it.
  const rows = D.DEPARTMENTS.filter((d) => d.repairAverage !== null).sort((a, b) => b.repairAverage - a.repairAverage);
  $("k-avg-note").textContent = T.repairs ? `${n0(T.repairAverage)} JOD on average, over ${plural(T.repairs, "repair")} with a cost ${D.IS_THIS_YEAR ? "this year" : `in ${D.YEAR}`}.`
    : D.IS_THIS_YEAR ? "No cost is written down yet this year." : `No cost is written down for ${D.YEAR}.`;
  $("cost-chart").innerHTML = rows.map((d, i) => `<li><span>${esc(d.short)}</span><strong>${n0(d.repairAverage)} JOD</strong><span class="progress${i === 0 && rows.length > 1 ? " progress--amber" : ""}" aria-hidden="true"><span data-w="${share(d.repairAverage, rows[0].repairAverage)}"></span></span></li>`).join("");
  size($("cost-chart"));
})();

// ---------- Free help from volunteers ----------
(() => {
  const list = [...V.DONE].sort((a, b) => b.hours - a.hours), most = list[0]?.hours || 0, first = list.slice(0, 6);
  $("k-help").textContent = Number(HELP.hours).toLocaleString("en");
  $("k-help-unit").textContent = HELP.hours === 1 ? "hour" : "hours";
  $("k-help-note").textContent = !list.length ? "No volunteer help was written down yet this year."
    : `${plural(HELP.people, "person", "people")} over ${plural(list.length, "job")}, unpaid.${HELP.value > 0 ? ` A crew would have cost about ${n0(HELP.value)} JOD.` : ""}${list.length > first.length ? ` The ${first.length} biggest are here.` : ""}`;
  $("help-chart").innerHTML = first.map((d) => `<li><span>${esc(d.title)}<small>${V.HELP[d.kind].short}, ${plural(d.people, "person", "people")}${d.value > 0 ? `, worth about ${n0(d.value)} JOD` : ""}</small></span><strong>${d.hours ? plural(d.hours, "hour") : "Items"}</strong>${d.hours ? `<span class="progress" aria-hidden="true"><span data-w="${share(d.hours, most)}"></span></span>` : ""}</li>`).join("");
  size($("help-chart"));
})();

// ---------- What each repair cost ----------
(() => {
  const SHOW = 8, rows = [...D.REPAIRS].sort((a, b) => b.cost - a.cost), more = $("ledger-more"), empty = $("ledger-empty");
  let all = false;
  const render = () => {
    const q = $("ledger-q").value.trim().toLowerCase();
    const found = rows.filter((r) => !q || `${r.report} ${r.title} ${r.dept} ${r.area}`.toLowerCase().includes(q));
    $("ledger-rows").innerHTML = (all ? found : found.slice(0, SHOW)).map((r) => `<tr><th scope="row"><a href="/admin/job/${r.order}#costs">${esc(r.title)}</a><small class="nowrap">${esc(r.report)}</small></th><td data-label="Department">${esc(r.dept)}</td><td data-label="Area">${esc(r.area)}</td><td class="num" data-label="Days">${r.days}</td><td class="num" data-label="Cost"><strong>${n0(r.cost)} JOD</strong></td></tr>`).join("");
    more.hidden = found.length <= SHOW;
    more.textContent = all ? "Show fewer" : `Show all ${found.length}`;
    empty.hidden = found.length > 0;
    empty.innerHTML = rows.length ? "<strong>No repair matches</strong>Try a report number, a department or an area." : "<strong>No costs yet</strong>They show here when a supervisor writes down what a repair cost.";
    empty.closest(".tile").querySelector("table").hidden = !found.length;
  };
  $("ledger-q").addEventListener("input", render);
  more.addEventListener("click", () => { all = !all; render(); });
  // "See what Roads spent it on": the same list, with the department in the search.
  document.querySelectorAll("[data-see]").forEach((button) => button.addEventListener("click", () => {
    $("ledger-q").value = button.dataset.see;
    all = false;
    render();
    $("ledger-title").closest("section").scrollIntoView({ block: "start", behavior: window.matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth" });
    $("ledger-title").focus({ preventScroll: true });
  }));
  render();
})();
