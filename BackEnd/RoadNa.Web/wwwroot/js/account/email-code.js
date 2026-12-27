"use strict";

// Sign up, the email: "Send a code", then six numbers from the email. The server remembers which email was confirmed in this browser and asks
// itself again when the account is made; this script only shows it. When the email changes, "confirmed" is gone.
window.RoadNaAccount.email = (() => {
  const form = document.querySelector(".register-form"), $ = (id) => document.getElementById(id);
  const email = $("email"), send = $("send-code"), box = $("code-box"), code = $("email-code"), note = $("code-note"), done = $("email-done");
  const { post } = window.RoadNa;
  let confirmed = form.dataset.confirmed === "true" ? email.value.trim() : null, asked = null, timer = 0, trying = "";

  const wrong = (field, words) => {
    const line = $(`${field.id}-error`);
    line.textContent = words;
    line.hidden = !words;
    field.setAttribute("aria-invalid", String(Boolean(words)));
  };
  const isConfirmed = () => confirmed !== null && confirmed === email.value.trim();
  const draw = () => {
    const yes = isConfirmed();
    done.hidden = !yes;
    send.hidden = yes;
    box.hidden = yes || asked === null || asked !== email.value.trim();
  };
  // The minute before a new code is counted on the button itself.
  const wait = (seconds) => {
    clearInterval(timer);
    const until = Date.now() + seconds * 1000;
    const tick = () => {
      const left = Math.ceil((until - Date.now()) / 1000);
      send.disabled = left > 0;
      send.textContent = left > 0 ? `New code in ${left} s` : "Send a new code";
      if (left <= 0) clearInterval(timer);
    };
    tick();
    timer = setInterval(tick, 1000);
  };
  const rest = () => { clearInterval(timer); send.disabled = false; send.textContent = "Send a code"; };

  send.addEventListener("click", async () => {
    const to = email.value.trim();
    if (!to || email.validity.typeMismatch) { wrong(email, to ? "Enter an email address such as name@example.com." : "Enter your email address."); email.focus(); return; }
    wrong(email, "");
    const sent = await post("/account/send-code", { email: to }, { quiet: true });
    if (email.value.trim() !== to) return;            // changed while it was sent
    if (!sent.ok) { wrong(box.hidden ? email : code, sent.error); return; }
    if (sent.confirmed) { confirmed = to; draw(); done.focus(); return; }
    asked = to;
    trying = code.value = "";
    wrong(code, "");
    note.textContent = sent.shown ? `Email is off on this computer. ${sent.shown}` : `We sent a message to ${to}. The code works for 10 minutes. Look in spam too.`;
    draw();
    setTimeout(() => { wait(sent.wait); code.focus(); }, 600);     // after the tick on the button
  });
  email.addEventListener("input", () => {
    if (asked !== null && asked !== email.value.trim()) { asked = null; rest(); }
    if (confirmed !== null) wrong(email, "");
    draw();
  });

  // Six numbers are enough: they are checked without another press. Spaces go, and Arabic numbers are fine.
  const digits = () => code.value.replace(/[\s\p{Cf}]/gu, "").replace(/[٠-٩]/g, (d) => d.charCodeAt(0) - 0x660).replace(/[۰-۹]/g, (d) => d.charCodeAt(0) - 0x6F0);
  const check = async () => {
    const now = digits(), to = email.value.trim();
    if (!/^\d{6}$/.test(now)) { wrong(code, "Write the 6 numbers from the email."); return false; }
    if (trying === now) return false;                 // this one is on its way, or was wrong
    trying = now;
    const right = await post("/account/check-code", { email: to, code: now }, { quiet: true });
    if (to !== email.value.trim()) return false;
    if (!right.ok) { wrong(code, right.error); if (/reach|Wait/.test(right.error)) trying = ""; code.select(); return false; }
    confirmed = to;
    asked = null;
    rest();
    wrong(email, "");
    draw();
    done.focus();
    return true;
  };
  code.addEventListener("input", () => { wrong(code, ""); if (digits() !== trying) { trying = ""; if (/^\d{6}$/.test(digits())) check(); } });
  code.addEventListener("keydown", (event) => { if (event.key === "Enter") { event.preventDefault(); event.stopPropagation(); check(); } });
  draw();

  /** For "Next": is the email confirmed? If not, it says what to do. */
  const ready = () => {
    if (isConfirmed()) return true;
    if (box.hidden) { wrong(email, "Press \"Send a code\", so we know the email is yours."); send.focus(); }
    else { if (!code.value) wrong(code, "Write the 6 numbers from the email."); code.focus(); }
    return false;
  };
  return { isConfirmed, ready };
})();
