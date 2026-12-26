// Open a new city (super admin). Each step's form is sent here, and the server checks every rule; the map of step 2 is in city-border.js.
(() => {
  "use strict";
  const main = document.getElementById("main"), { city, name } = main.dataset;
  const base = "/admin/municipalities", next = `${base}/setup/${city}?step=${Number(main.dataset.step) + 1}`;

  // Sends a form and shows the server's answer under its fields. `done` runs only when it worked.
  const onSubmit = (selector, send, done) => {
    const form = document.querySelector(selector);
    if (!form) return;
    const error = form.querySelector(".form-error");
    form.addEventListener("input", () => { error.hidden = true; });
    form.addEventListener("submit", async (event) => {
      event.preventDefault();
      error.hidden = true;
      const result = await send(form.elements, form);
      if (!result) return;                       // the person went back
      if (result.ok) { done(result, form.elements); return; }
      error.textContent = result.error || "That did not work. Please try again.";
      error.hidden = false;
    });
  };
  const quiet = { quiet: true };

  // 1. The city
  onSubmit("[data-names]", (f, form) => {
    const names = { name: f.name.value, nameAr: f.nameAr.value };
    if (city) return RoadNa.post(`${base}/names/${city}`, names, quiet);
    const make = () => RoadNa.post(`${base}/create`, { ...names, code: f.code.value }, quiet);
    // An empty field goes straight to the server, which says what is missing.
    const empty = [f.name, f.nameAr, f.code].some((field) => !field.value.trim());
    if (form.dataset.email === "on" || empty) return make();
    // While email is off the new manager gets no link, so say what that means before the city is made.
    return RoadNa.ask({
      title: "Email is off",
      text: "You can add this city, but it cannot open yet.",
      points: ["Its manager will not get the link to choose a password.", "A city opens only after its manager has signed in.", "Switch email on first, or give the manager the link yourself."],
      yes: "Add city anyway",
      work: make,
    });
  }, (result) => { window.location.assign(city ? next : `${base}/setup/${result.id}?step=2`); });

  // 3. Departments and hours
  onSubmit("[data-departments]", (_, form) => RoadNa.post(`${base}/departments/${city}`, new FormData(form), quiet), () => window.location.assign(next));

  // 4. The first people
  onSubmit("[data-person]", (f) => RoadNa.post(`${base}/add-person/${city}`, { name: f.name.value, email: f.email.value, role: f.role.value }, quiet),
    (_, f) => RoadNa.reload(`${f.name.value.trim()} was added.`));
  document.addEventListener("click", async (event) => {
    const again = event.target.closest("[data-resend]");
    if (!again) return;
    const result = await RoadNa.post(`${base}/resend/${city}`, { userId: again.dataset.resend });
    if (result.ok) RoadNa.toast(document.querySelector(".notice--amber") ? "A new link was made, but email is off." : `The link was sent to ${again.dataset.label}.`);
  });

  // 5. Check and open
  document.querySelector("[data-open-city]")?.addEventListener("click", async () => {
    const done = await RoadNa.ask({
      title: `Open ${name}?`,
      points: ["Residents of this city can sign up and send reports.", "The home page shows it as open.", "It can go back to getting ready only while it has no reports."],
      yes: `Open ${name}`,
      work: () => RoadNa.post(`${base}/open/${city}`),
    });
    if (done) RoadNa.reload(`${name} is open.`);
  });
  document.querySelector("[data-close-city]")?.addEventListener("click", async (event) => {
    const residents = Number(event.currentTarget.dataset.residents);
    const done = await RoadNa.ask({
      title: `Take ${name} back to getting ready?`,
      points: ["Sign up closes and nobody can send a report there.", ...(residents ? [`${residents} ${residents === 1 ? "resident has" : "residents have"} an account and cannot report until it opens again.`] : []), "Everything you set up stays."],
      yes: "Take it back",
      danger: true,
      work: () => RoadNa.post(`${base}/close/${city}`),
    });
    if (done) RoadNa.reload(`${name} is getting ready again.`);
  });
})();
