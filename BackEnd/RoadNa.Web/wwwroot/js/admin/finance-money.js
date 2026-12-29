"use strict";

// Budget and costs: the two windows, "Set the budgets" (every department in one save) and "Move money" (both departments before and after).
// The server checks everything again. Amounts are counted in whole piastres here, so 0.10 and 0.20 make 0.30.
(() => {
  const data = document.getElementById("budget-data");
  if (!data) return;
  const { year, rows } = JSON.parse(data.textContent), { post, esc } = window.RoadNa, $ = (id) => document.getElementById(id);
  const cents = (n) => Math.round(Number(n) * 100);
  /** "1,250.50" as piastres, null when it is not an amount. The server reads Arabic digits too. */
  const read = (text) => {
    const plain = text.trim().replace(/[\u0660-\u0669]/g, (d) => d.charCodeAt(0) - 0x660).replace(/[\u06F0-\u06F9]/g, (d) => d.charCodeAt(0) - 0x6F0).replace(/\u066B/g, ".").replace(/\u066C/g, ",");
    return /^(\d+|\d{1,3}(,\d{3})+)(\.\d{1,2})?$/.test(plain) ? cents(plain.replace(/,/g, "")) : null;
  };
  const show = (c) => (Math.abs(c) / 100).toLocaleString("en", { minimumFractionDigits: c % 100 ? 2 : 0, maximumFractionDigits: 2 });
  const fail = (form, text, field) => { const box = form.querySelector(".form-error"); box.textContent = text; box.hidden = !text; if (text) field?.focus(); return !text; };
  const tidy = (input) => { const c = read(input.value); if (c !== null) input.value = show(c); };
  const open = (id) => { const box = $(id); fail(box, ""); box.showModal(); };
  document.querySelectorAll("#budgets-dialog, #move-dialog").forEach((box) => box.querySelector("[data-close]").addEventListener("click", () => box.close()));
  const send = async (form, address, values, done) => {
    fail(form, "");
    const result = await post(`/admin/finance/${address}`, { year, ...values }, { quiet: true });
    if (result.ok) window.RoadNa.reload(done); else fail(form, result.error || "That did not work. Please try again.");
  };

  // ---------- Set the budgets ----------
  const plan = $("budgets-form"), fields = [...plan.querySelectorAll("[data-budget]")];
  // An amount that cannot be read counts as changed too, so it is named and never left out in silence.
  const changed = (f) => (f.value.trim() ? read(f.value) === null || read(f.value) !== read(f.defaultValue) : f.defaultValue !== "");
  const count = () => {
    const n = fields.filter(changed).length;
    $("budgets-sum").textContent = `${show(fields.reduce((all, f) => all + (read(f.value) ?? 0), 0))} JOD`;
    $("budgets-send").textContent = n ? `Save ${n} ${n === 1 ? "budget" : "budgets"}` : "Save the budgets";
  };
  const openPlan = (id) => {
    plan.reset(); count(); open("budgets-dialog");
    const field = fields.find((f) => f.dataset.budget === id) ?? fields.find((f) => !f.value) ?? fields[0];
    field.focus(); field.select();
  };
  plan.addEventListener("input", () => { fail(plan, ""); count(); });
  fields.forEach((f) => f.addEventListener("blur", () => tidy(f)));
  $("budgets-before")?.addEventListener("click", () => { fields.filter((f) => f.dataset.before).forEach((f) => { f.value = f.dataset.before; }); count(); });
  plan.addEventListener("submit", (event) => {
    event.preventDefault();
    const news = fields.filter(changed);
    for (const f of news) {
      if (!f.value.trim()) return fail(plan, `${f.dataset.name} has a budget already. Write an amount, or 0.`, f);
      if (read(f.value) === null) return fail(plan, `${f.dataset.name}: ${plan.dataset.help}`, f);
    }
    if (!news.length) return fail(plan, "Nothing is different yet. Write an amount first.", fields[0]);
    return send(plan, "set-budgets", { departmentId: news.map((f) => f.dataset.budget), amount: news.map((f) => f.value.trim()) }, news.length === 1 ? "The budget is saved." : "The budgets are saved.");
  });

  // ---------- Move money ----------
  const move = $("move-form"), to = $("m-to"), from = $("m-from"), amount = $("m-amount");
  const list = rows.map((r) => ({ id: String(r.id), name: r.name, budget: cents(r.budget), spent: cents(r.spent), left: cents(r.budget) - cents(r.spent) }));
  const find = (id) => list.find((d) => d.id === id), left = (c) => `${show(c)} ${c < 0 ? "over" : "left"}`;
  const option = (d) => `<option value="${d.id}">${esc(d.name)}, ${show(d.left)} JOD ${d.left < 0 ? "over" : "left"}</option>`;
  const givers = () => { const now = from.value; from.innerHTML = list.filter((d) => d.id !== to.value && d.left > 0).sort((a, b) => b.left - a.left).map(option).join(""); if ([...from.options].some((o) => o.value === now)) from.value = now; };
  const side = (d, change) => {
    const after = d.left + change, budget = d.budget + change, used = budget > 0 ? Math.min(100, Math.round((d.spent / budget) * 100)) : d.spent > 0 ? 100 : 0;
    return `<div><b>${esc(d.name)}</b><span>${change ? `<s>${left(d.left)}</s><span class="sr-only"> before,</span> <span aria-hidden="true">&rarr;</span> <b>${left(after)}</b><span class="sr-only"> after</span>` : `<b>${left(d.left)}</b>`}</span><span class="progress${after < 0 ? " progress--red" : ""}" aria-hidden="true"><span data-w="${used}"></span></span></div>`;
  };
  const draw = () => {
    const a = find(from.value), b = find(to.value), sum = read(amount.value) ?? 0, missing = b ? -b.left : 0;
    $("move-title").textContent = b ? `Move money to ${b.name}` : "Move money";
    $("m-missing").hidden = missing <= 0;
    $("m-missing").textContent = `Only what is missing: ${show(missing)}`;
    $("m-missing").setAttribute("aria-pressed", String(sum > 0 && sum === missing));
    $("m-send").textContent = sum > 0 ? `Move ${show(sum)} JOD` : "Move the money";
    $("m-swap").hidden = !a || !b;
    $("m-swap").innerHTML = a && b ? side(a, -sum) + side(b, sum) : "";
    $("m-swap").querySelectorAll("[data-w]").forEach((bar) => { bar.style.width = `${bar.dataset.w}%`; });
  };
  const openMove = ({ moneyTo, moneyFrom }) => {
    move.reset();
    to.innerHTML = [...list].sort((a, b) => a.left - b.left).map(option).join("");
    if (moneyTo) to.value = moneyTo;
    $("move-to-field").hidden = Boolean(moneyTo);   // opened from a department: it is already chosen
    givers();
    if (moneyFrom) from.value = moneyFrom;
    draw(); open("move-dialog");
    (moneyTo ? amount : to).focus();
  };
  to.addEventListener("change", () => { givers(); draw(); });
  from.addEventListener("change", draw);
  amount.addEventListener("input", draw);
  move.addEventListener("input", () => fail(move, ""));
  amount.addEventListener("blur", () => tidy(amount));
  $("m-missing").addEventListener("click", () => { amount.value = show(-find(to.value).left); draw(); });
  move.addEventListener("submit", (event) => {
    event.preventDefault();
    const sum = read(amount.value), giver = find(from.value), why = $("m-reason");
    if (!giver) return fail(move, "No other department has money left.", from);
    if (sum === null) return fail(move, move.dataset.help, amount);
    if (sum <= 0) return fail(move, "The amount must be more than 0.", amount);
    if (sum > giver.left) return fail(move, `${giver.name} has only ${show(giver.left)} JOD left.`, amount);
    if (why.value.trim().length < 5) return fail(move, "Write why, in a few words.", why);
    return send(move, "transfer", { fromDepartmentId: giver.id, toDepartmentId: to.value, amount: amount.value.trim(), reason: why.value.trim() }, "The money is moved.");
  });

  document.querySelectorAll("[data-budgets]").forEach((b) => b.addEventListener("click", () => openPlan(b.dataset.budgets)));
  document.querySelectorAll("[data-money-to]").forEach((b) => b.addEventListener("click", () => openMove(b.dataset)));
  // "Plan 2027" opens the page of that year with the window. The address loses the mark, so a reload does not open it again.
  if (location.hash === "#set-budgets") { history.replaceState(null, "", location.pathname + location.search); openPlan(); }
})();
