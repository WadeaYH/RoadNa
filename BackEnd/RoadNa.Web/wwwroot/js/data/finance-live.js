"use strict";

// The Finance page's figures. The server writes them into #finance-data (real budgets, costs and volunteer hours);
// this file turns them into the helpers the charts use (totals, forecast, risk per department).
// It replaces the sample finance-data.js (archived under BackEnd/archive/js-sample-data).
(() => {
  const raw = JSON.parse(document.querySelector("#finance-data").textContent);
  const MONTH_NAMES = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
  const MONTHS = MONTH_NAMES.slice(0, raw.monthsSoFar);
  const MONTHS_LEFT = 12 - raw.monthsSoFar;
  const MONTHLY = raw.monthly.map(Number);
  const DEPARTMENTS = raw.departments.map((d) => ({ key: `d${d.id}`, id: d.id, name: d.name, short: d.name.replace(/ (Department|Division)$/, ""), budget: d.budget, spent: d.spent, fixed: d.fixed }));
  const REPAIRS = raw.repairs.map((r) => ({ order: r.workOrderId, report: r.reference, title: r.title, dept: `d${r.departmentId}`, area: r.area, cost: r.cost, paidBy: "budget", closed: r.closed, days: r.days }));

  const sum = (list, f = (x) => x) => list.reduce((n, x) => n + f(x), 0);
  const money = (n) => `${Math.round(n).toLocaleString("en")} JOD`;
  const pct = (a, b) => (b ? Math.round((a / b) * 100) : 0);
  const dept = (key) => DEPARTMENTS.find((d) => d.key === key);

  const totals = () => {
    const budget = sum(DEPARTMENTS, (d) => d.budget);
    const spent = sum(DEPARTMENTS, (d) => d.spent);
    const fixed = sum(DEPARTMENTS, (d) => d.fixed);
    const pace = MONTHLY.length ? sum(MONTHLY.slice(-3)) / Math.min(3, MONTHLY.length) : 0; // the last three months
    return { budget, spent, left: budget - spent, used: pct(spent, budget), fixed, avg: fixed ? spent / fixed : 0, pace, forecast: spent + pace * MONTHS_LEFT, plan: budget / 12 };
  };
  const deptForecast = (d) => d.spent + (MONTHLY.length ? (d.spent / MONTHLY.length) * MONTHS_LEFT : 0);
  const risks = () => DEPARTMENTS.map((d) => ({ ...d, forecast: deptForecast(d), over: deptForecast(d) - d.budget, used: pct(d.spent, d.budget), avg: d.fixed ? d.spent / d.fixed : 0 }))
    .sort((a, b) => b.over - a.over);

  // Volunteer help (hours and value come from recorded hours of accepted people)
  const HELP = { work: { label: "Work support", short: "Work" }, resources: { label: "Resources support", short: "Resources" } };
  const DONE = raw.help.map((h) => ({ title: h.title, kind: h.kind, people: h.people, hours: h.hours, value: h.value }));
  const volunteerTotals = () => ({ people: sum(DONE, (d) => d.people), hours: sum(DONE, (d) => d.hours), value: sum(DONE, (d) => d.value), newOffers: raw.newOffers, resign: 0, available: 0 });

  window.RoadNaFinance = { YEAR: raw.year, MONTHS, MONTHLY, DEPARTMENTS, REPAIRS, MONTHS_LEFT, sum, money, pct, dept, totals, risks, CAN_CHANGE: Boolean(raw.canChange) };
  window.RoadNaVolunteer = { HELP, DONE, totals: volunteerTotals };
})();
