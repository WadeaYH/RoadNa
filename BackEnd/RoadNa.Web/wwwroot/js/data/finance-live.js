"use strict";

// The Finance page's figures. The server writes them into #finance-data (real budgets, costs and volunteer hours);
// this file turns them into the helpers the charts use. A department without a budget has budget null, which is not 0.
// It replaces the sample finance-data.js (archived under BackEnd/archive/js-sample-data).
(() => {
  const raw = JSON.parse(document.querySelector("#finance-data").textContent);
  const MONTH_NAMES = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
  const MONTHS = MONTH_NAMES.slice(0, raw.monthsSoFar);
  const MONTHLY = raw.monthly.map(Number);
  const DEPARTMENTS = raw.departments.map((d) => ({ key: `d${d.id}`, id: d.id, name: d.name, short: d.short, budget: d.budget, spent: d.spent, repairAverage: d.repairAverage }));
  const REPAIRS = raw.repairs.map((r) => ({ order: r.workOrderId, report: r.reference, title: r.title, dept: r.department, area: r.area, cost: r.cost, paidBy: "budget", closed: r.closed, days: r.days }));

  const sum = (list, f = (x) => x) => list.reduce((n, x) => n + f(x), 0);

  const totals = () => {
    const none = DEPARTMENTS.filter((d) => d.budget === null), spent = sum(DEPARTMENTS, (d) => d.spent);
    return { spent, repairs: raw.repairsWithCost, repairAverage: raw.repairAverage, plan: sum(DEPARTMENTS, (d) => d.budget ?? 0) / 12, noBudget: none.length, spentWithout: sum(none, (d) => d.spent) };
  };

  // Volunteer help (hours and value come from recorded hours of accepted people)
  const HELP = { work: { label: "Work support", short: "Work" }, resources: { label: "Resources support", short: "Resources" } };
  const DONE = raw.help.map((h) => ({ title: h.title, kind: h.kind, people: h.people, hours: h.hours, value: h.value }));
  const volunteerTotals = () => ({ people: sum(DONE, (d) => d.people), hours: sum(DONE, (d) => d.hours), value: sum(DONE, (d) => d.value), newOffers: raw.newOffers, resign: 0, available: 0 });

  window.RoadNaFinance = { YEAR: raw.year, IS_THIS_YEAR: raw.isThisYear, MONTHS, MONTHLY, DEPARTMENTS, REPAIRS, totals };
  window.RoadNaVolunteer = { HELP, DONE, totals: volunteerTotals };
})();
