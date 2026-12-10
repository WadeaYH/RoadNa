"use strict";

// Log in and Create account. Presentation only: nothing is sent or saved; ASP.NET will own accounts.
// 1. Inline, accessible validation on top of the native field rules. validate(scope) checks one part
//    of a form (a register step) or all of it, shows each message under its field and focuses the first.
// 2. The street scene beside the form: a neighbour photographs a pothole, the pin reaches the
//    municipality, a crew van arrives and patches it. Decoration only, hidden from screen readers.
(() => {
  const MESSAGES = {
    fullName: "Enter your full name.",
    email: "Enter your email address.",
    password: "Enter a password.",
    newPassword: "Enter a new password.",
    confirmPassword: "Enter your password again.",
    phone: "Enter your mobile number.",
    area: "Choose your home area.",
  };
  const message = (form, input) => {
    if (input.type === "checkbox") return input.checked ? "" : "Please confirm that you live or run a business in the municipality.";
    if (input.required && !input.value.trim()) return MESSAGES[input.name] || "Fill in this field.";
    if (input.validity.typeMismatch) return "Enter an email address such as name@example.com.";
    if (input.minLength > 0 && input.value.length < input.minLength) return `Use at least ${input.minLength} characters.`;
    const source = input.dataset.match && form.querySelector(input.dataset.match);
    if (source && input.value !== source.value) return "Your passwords do not match.";
    if (input.validity.customError && !source) return input.validationMessage;
    if (input.name === "phone" && !/^7[789]\d{7}$/.test(input.value.replace(/\D/g, "").replace(/^(962|0)/, ""))) return "Enter a Jordanian mobile number, such as 79 123 4567.";
    return "";
  };

  window.RoadNaAccount = {};
  document.querySelectorAll("form[data-account-form]").forEach((form) => {
    form.querySelectorAll('button[type="submit"]').forEach((b) => { b.disabled = false; });
    const fieldsIn = (scope) => [...scope.querySelectorAll("input:not([type=radio]), select")].filter((el) => el.required || el.minLength > 0 || el.dataset.match);
    const summary = form.querySelector("[data-error-summary]");
    const touched = new WeakSet();
    const check = (input) => {
      const error = message(form, input);
      const output = document.getElementById(`${input.id}-error`);
      input.setAttribute("aria-invalid", String(Boolean(error)));
      if (output) { output.textContent = error; output.hidden = !error; }
      return !error;
    };
    const validate = (scope = form) => {
      const fields = fieldsIn(scope);
      fields.forEach((f) => touched.add(f));
      const ok = fields.map(check).every(Boolean);
      summary.textContent = ok ? "" : "Please check the highlighted fields.";
      summary.hidden = ok;
      if (!ok) {
        fields.find((f) => f.getAttribute("aria-invalid") === "true")?.focus();
        form.classList.remove("is-shake");
        void form.offsetWidth;
        form.classList.add("is-shake");
      }
      return ok;
    };
    fieldsIn(form).forEach((input) => {
      input.addEventListener("blur", () => { if (input.value || touched.has(input)) { touched.add(input); check(input); } });
      input.addEventListener(input.tagName === "SELECT" || input.type === "checkbox" ? "change" : "input", () => {
        if (touched.has(input)) check(input);
        form.querySelectorAll(`[data-match="#${input.id}"]`).forEach((other) => { if (touched.has(other)) check(other); });
        if (!summary.hidden && fieldsIn(form).every((f) => !touched.has(f) || !message(form, f))) summary.hidden = true;
      });
    });
    form.noValidate = true;
    form.addEventListener("submit", (event) => {
      if (!validate()) { event.preventDefault(); event.stopImmediatePropagation(); }
    }, true);
    window.RoadNaAccount.validate = validate;
  });

  // Show / Hide on the password buttons (ui.js switches the field type)
  document.querySelectorAll("[data-toggle-password]").forEach((button) => {
    button.addEventListener("click", () => { button.textContent = button.getAttribute("aria-pressed") === "true" ? "Hide" : "Show"; });
  });
})();

(() => {
  const art = document.querySelector(".acct-scene__art");
  if (!art) return;
  // One street, drawn at 800 x 520 and anchored to the bottom of the panel. The groups named sc-* are animated in account.css.
  art.innerHTML = `<svg viewBox="0 0 800 520" preserveAspectRatio="xMidYMax slice" focusable="false">
    <g class="sc-stars" fill="#fff6dc"><circle cx="90" cy="60" r="1.6"/><circle cx="210" cy="34" r="1.2"/><circle cx="330" cy="82" r="1.4"/><circle cx="470" cy="40" r="1.2"/><circle cx="560" cy="96" r="1.6"/><circle cx="720" cy="52" r="1.3"/><circle cx="150" cy="128" r="1"/><circle cx="410" cy="132" r="1"/></g>
    <circle cx="660" cy="96" r="26" fill="#fde9c4" opacity=".92"/><circle cx="672" cy="88" r="24" fill="#1d5a5c" opacity=".35"/>
    <path d="M0 262C90 238 160 252 240 236C330 218 410 246 500 230C590 214 690 238 800 222V360H0Z" fill="#2c6a6b" opacity=".55"/>
    <g fill="#1f5557">
      <rect x="40" y="250" width="70" height="110"/><rect x="118" y="226" width="58" height="134"/><rect x="560" y="236" width="80" height="124"/><rect x="650" y="258" width="60" height="102"/><rect x="718" y="232" width="82" height="128"/>
      <rect x="400" y="196" width="10" height="70"/><path d="M398 196h14l-7-16z"/><path d="M368 266a37 37 0 0 1 74 0z"/><rect x="368" y="264" width="74" height="96"/>
    </g>
    <rect y="352" width="800" height="46" fill="#1f4c4d"/>
    <g class="sc-home">
      <rect x="20" y="236" width="210" height="160" fill="#e3d6bb"/><rect x="20" y="228" width="210" height="12" fill="#cdbd9c"/>
      <rect x="44" y="270" width="44" height="40" rx="3" fill="#f6c463"/><path d="M44 290h44M66 270v40" stroke="#cdbd9c" stroke-width="3"/>
      <path d="M132 396v-82a30 30 0 0 1 60 0v82z" fill="#7a4a1f"/><path d="M140 396v-78a22 22 0 0 1 44 0v78z" fill="#f6c463" class="sc-door"/>
      <circle cx="176" cy="356" r="3" fill="#7a4a1f"/><ellipse cx="110" cy="392" rx="16" ry="8" fill="#3f7a52"/><rect x="104" y="384" width="12" height="12" rx="2" fill="#b36a3a"/>
    </g>
    <g class="sc-block">
      <rect x="250" y="250" width="130" height="146" fill="#d9caa9"/><rect x="250" y="242" width="130" height="10" fill="#c4b38e"/>
      <rect x="560" y="268" width="150" height="128" fill="#e3d6bb"/><rect x="560" y="260" width="150" height="10" fill="#cdbd9c"/>
      <g class="sc-windows" fill="#f6c463"><rect x="266" y="268" width="22" height="26" rx="2"/><rect x="304" y="268" width="22" height="26" rx="2"/><rect x="342" y="268" width="22" height="26" rx="2"/><rect x="266" y="314" width="22" height="26" rx="2"/><rect x="342" y="314" width="22" height="26" rx="2"/><rect x="578" y="284" width="24" height="28" rx="2"/><rect x="622" y="284" width="24" height="28" rx="2"/><rect x="666" y="284" width="24" height="28" rx="2"/><rect x="622" y="330" width="24" height="28" rx="2"/></g>
      <g fill="#b9a983"><rect x="266" y="314" width="22" height="26" rx="2" opacity="0"/><rect x="304" y="314" width="22" height="26" rx="2"/><rect x="578" y="330" width="24" height="28" rx="2"/><rect x="666" y="330" width="24" height="28" rx="2"/></g>
    </g>
    <g stroke="#123e40" stroke-width="5" stroke-linecap="round"><path d="M236 398V300M736 398V300"/><path d="M236 302h18M736 302h-18"/></g>
    <g class="sc-glow" fill="#ffd27a"><circle cx="256" cy="306" r="30" opacity=".22"/><circle cx="716" cy="306" r="30" opacity=".22"/></g>
    <g fill="#ffe2a0"><rect x="248" y="300" width="16" height="7" rx="3"/><rect x="708" y="300" width="16" height="7" rx="3"/></g>
    <rect y="396" width="800" height="16" fill="#b8ad97"/><rect y="410" width="800" height="5" fill="#8f856f"/>
    <rect y="414" width="800" height="106" fill="#2f3a3d"/>
    <path d="M0 470H800" stroke="#e9e5d2" stroke-width="5" stroke-dasharray="38 26" opacity=".85"/>
    <g class="sc-hole"><ellipse cx="520" cy="448" rx="48" ry="12" fill="#1c2427"/><ellipse cx="522" cy="449" rx="32" ry="7" fill="#11171a"/><path d="M466 444l-12-6M576 452l14 4" stroke="#252e31" stroke-width="3" stroke-linecap="round"/></g>
    <g class="sc-patch"><rect x="468" y="434" width="106" height="28" rx="4" fill="#465357"/><rect x="468" y="434" width="106" height="28" rx="4" fill="none" stroke="#5b696d" stroke-width="2"/></g>
    <g class="sc-person"><g transform="translate(1080 0) scale(-1 1)">
      <circle cx="430" cy="318" r="11" fill="#7a4f33"/><path d="M419 316a11 11 0 0 1 22-4c-6-3-14-3-22 4z" fill="#2b2b2b"/>
      <path d="M416 334q14-6 28 0l4 42h-36z" fill="#0e7c86"/><rect x="418" y="374" width="10" height="24" rx="3" fill="#20363a"/><rect x="432" y="374" width="10" height="24" rx="3" fill="#20363a"/>
      <path d="M440 340l22-16" stroke="#0e7c86" stroke-width="8" stroke-linecap="round"/><rect x="458" y="312" width="12" height="18" rx="2.5" fill="#1b2326"/>
      <circle class="sc-flash" cx="466" cy="318" r="16" fill="#fff6dc"/>
    </g></g>
    <g class="sc-pin"><path d="M520 340c-13 0-23 10-23 22.6C497 380 520 402 520 402s23-22 23-39.4C543 350 533 340 520 340z" fill="#ffffff"/><circle cx="520" cy="362" r="8" fill="#f2a33a"/></g>
    <ellipse class="sc-ring" cx="520" cy="448" rx="48" ry="12" fill="none" stroke="#f2a33a" stroke-width="3"/>
    <g class="sc-cone"><path d="M626 472l11-44h8l11 44z" fill="#f2a33a"/><rect x="630" y="448" width="22" height="6" fill="#fff"/><rect x="621" y="470" width="40" height="6" rx="2" fill="#c9771c"/></g>
    <g class="sc-van"><g transform="translate(140 352)">
      <path d="M14 6h110M24 2v8M50 2v8M76 2v8M102 2v8" stroke="#7d8b8f" stroke-width="3" stroke-linecap="round"/>
      <rect x="0" y="12" width="196" height="88" rx="10" fill="#00626a"/>
      <path d="M194 12h28q20 0 28 18l15 34q4 9 4 19v17h-75z" fill="#00626a"/>
      <path d="M202 22h20q11 0 16 11l12 26h-48z" fill="#bfe3df"/><path d="M226 22q11 0 16 11l12 26h-14l-14-37z" fill="#d9f0ed"/>
      <rect x="206" y="56" width="8" height="3" rx="1.5" fill="#0b4a50"/><rect x="250" y="40" width="8" height="12" rx="2" fill="#0b4a50"/>
      <rect x="120" y="18" width="70" height="78" fill="#06363b"/>
      <g class="sc-door-slide"><rect x="120" y="18" width="70" height="78" rx="3" fill="#07707a"/><rect x="128" y="26" width="54" height="22" rx="3" fill="#bfe3df"/><rect x="172" y="58" width="10" height="3" rx="1.5" fill="#0b4a50"/></g>
      <rect x="0" y="66" width="269" height="9" fill="#f2a33a"/><rect x="0" y="66" width="269" height="2" fill="#fff3c4" opacity=".6"/>
      <rect x="16" y="26" width="96" height="30" rx="4" fill="#0b4a50"/>
      <text x="64" y="40" text-anchor="middle" font-family="sans-serif" font-size="12" font-weight="700" fill="#fff">ROADS</text><text x="64" y="52" text-anchor="middle" font-family="sans-serif" font-size="9" font-weight="600" fill="#bfe3df">MUNICIPAL CREW</text>
      <rect class="sc-beacon" x="150" y="2" width="42" height="10" rx="4" fill="#f2a33a"/>
      <rect x="0" y="22" width="5" height="16" rx="1" fill="#ba1a1a"/><rect x="262" y="78" width="8" height="8" rx="2" fill="#fff3c4"/>
      <rect x="-4" y="96" width="278" height="9" rx="3" fill="#1b2326"/>
      <path d="M30 100a28 28 0 0 1 56 0z" fill="#0b2f33"/><path d="M186 100a28 28 0 0 1 56 0z" fill="#0b2f33"/>
      <circle cx="58" cy="104" r="20" fill="#151c1e"/><circle cx="58" cy="104" r="9" fill="#9aa5a8"/><circle cx="58" cy="104" r="3" fill="#555f63"/>
      <circle cx="214" cy="104" r="20" fill="#151c1e"/><circle cx="214" cy="104" r="9" fill="#9aa5a8"/><circle cx="214" cy="104" r="3" fill="#555f63"/>
    </g></g>
    <g transform="translate(296 476)"><g class="sc-worker sc-worker--a">
        <rect x="-9" y="-30" width="7" height="28" rx="2" fill="#22343a"/><rect x="2" y="-30" width="7" height="28" rx="2" fill="#22343a"/>
        <rect x="-11" y="-4" width="10" height="5" rx="2" fill="#3b2a1d"/><rect x="1" y="-4" width="10" height="5" rx="2" fill="#3b2a1d"/>
        <path d="M-13 -58q13-6 26 0l3 30h-32z" fill="#2f4f57"/><path d="M-12 -57h24l3 27h-30z" fill="#f2a33a"/>
        <rect x="-14" y="-46" width="28" height="3" fill="#fff3c4"/><rect x="-14" y="-38" width="28" height="3" fill="#fff3c4"/>
        <circle cy="-67" r="9" fill="#8a5a3b"/><path d="M-11 -69a11 10 0 0 1 22 0z" fill="#ffffff"/><rect x="-13" y="-70" width="26" height="3" rx="1.5" fill="#e8ecec"/>
        <g class="sc-tamper"><path d="M8 -52l12 10" stroke="#2f4f57" stroke-width="6" stroke-linecap="round"/><rect x="18" y="-60" width="4" height="58" rx="2" fill="#6b7b80"/><rect x="11" y="-4" width="18" height="5" rx="1.5" fill="#3b464a"/></g>
      </g></g>
    <g transform="translate(296 474)"><g class="sc-worker sc-worker--b">
        <rect x="-9" y="-30" width="7" height="28" rx="2" fill="#22343a"/><rect x="2" y="-30" width="7" height="28" rx="2" fill="#22343a"/>
        <rect x="-11" y="-4" width="10" height="5" rx="2" fill="#3b2a1d"/><rect x="1" y="-4" width="10" height="5" rx="2" fill="#3b2a1d"/>
        <path d="M-13 -58q13-6 26 0l3 30h-32z" fill="#2f4f57"/><path d="M-12 -57h24l3 27h-30z" fill="#f2a33a"/>
        <rect x="-14" y="-46" width="28" height="3" fill="#fff3c4"/><rect x="-14" y="-38" width="28" height="3" fill="#fff3c4"/>
        <circle cy="-67" r="9" fill="#8a5a3b"/><path d="M-11 -69a11 10 0 0 1 22 0z" fill="#ffffff"/><rect x="-13" y="-70" width="26" height="3" rx="1.5" fill="#e8ecec"/>
        <g class="sc-shovel"><path d="M-8 -52l-12 12" stroke="#2f4f57" stroke-width="6" stroke-linecap="round"/><path d="M-18 -58l-14 52" stroke="#8a5a2b" stroke-width="4" stroke-linecap="round"/><path d="M-40 -8l8 -4l6 12l-10 4z" fill="#59656a"/></g>
      </g></g>
    <g class="sc-done"><circle cx="520" cy="396" r="22" fill="#2f7a4b"/><path d="M509 396l8 8 15-16" fill="none" stroke="#fff" stroke-width="5" stroke-linecap="round" stroke-linejoin="round"/></g>
  </svg>`;
  // The form arrives one piece after another
  document.querySelectorAll(".acct-card > *").forEach((el, i) => el.style.setProperty("--i", i));
  document.body.classList.add("acct-live");
})();
