"use strict";

// The server draws the dashboard. This script does four small things: the period buttons reload the page,
// the AI card loads its text after the page is up, a manager's decision on an escalation is posted,
// and the key numbers count up the first time they are seen.
const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value ?? "";

// Period: 7, 14 or 30 days
document.querySelectorAll("#range button").forEach((button) => {
  button.addEventListener("click", () => { window.location.search = `?days=${button.dataset.range}`; });
});

// AI daily summary (plain text from the city's own figures when the AI service is off)
const aiText = document.querySelector("#ai-text");
const aiTime = document.querySelector("#ai-time");
const regen = document.querySelector("#regen");
const loadSummary = async () => {
  regen.disabled = true;
  aiTime.textContent = "Preparing the summary…";
  try {
    const response = await fetch("/admin/dashboard/summary", { credentials: "same-origin" });
    const result = await response.json();
    aiText.textContent = result.ok ? result.text : result.error || "The summary is not available.";
    aiTime.textContent = result.ok ? (result.fromAi ? "Written by the AI service just now" : "Worked out from the figures just now (AI service off)") : "";
  } catch {
    aiText.textContent = "We could not reach the server.";
    aiTime.textContent = "";
  }
  regen.disabled = false;
};
regen.addEventListener("click", () => {
  regen.classList.remove("is-spinning");
  void regen.offsetWidth;
  regen.classList.add("is-spinning");
  loadSummary();
});
loadSummary();

// Escalations: the manager chooses what happens and tells the supervisor
const escList = document.querySelector("#esc-list");
const escStatus = document.querySelector("#esc-status");
escList.addEventListener("change", (event) => {
  if (event.target.name !== "choice") return;
  event.target.closest("form").querySelector("[data-due]").hidden = event.target.value !== "extend";
});
escList.addEventListener("submit", async (event) => {
  const form = event.target.closest("[data-decide]");
  if (!form) return;
  event.preventDefault();
  const item = form.closest("li");
  const data = new FormData(form);
  const body = new URLSearchParams({ __RequestVerificationToken: token, id: item.dataset.id, choice: data.get("choice"), message: data.get("message") });
  if (data.get("choice") === "extend" && data.get("newDueAt")) body.set("newDueAt", new Date(data.get("newDueAt")).toISOString());
  try {
    const response = await fetch("/admin/dashboard/decide", { method: "POST", body, credentials: "same-origin" });
    const result = await response.json();
    if (!result.ok) { escStatus.textContent = result.error || "That did not work."; return; }
    item.remove();
    document.querySelector("#esc-empty").hidden = escList.children.length > 0;
    escStatus.textContent = "Decision sent. The supervisor has been told.";
  } catch {
    escStatus.textContent = "We could not reach the server.";
  }
});

// KPI numbers count up the first time they are seen. The text itself stays the source of truth,
// so without motion (or without JavaScript) the figures simply appear as written.
const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
if (!reduceMotion && "IntersectionObserver" in window) {
  const seen = new IntersectionObserver((entries) => entries.forEach((entry) => {
    if (!entry.isIntersecting) return;
    seen.unobserve(entry.target);
    const el = entry.target;
    const match = el.dataset.final.match(/^([\d.,]+)(.*)$/);
    const target = parseFloat(match[1].replace(/,/g, ""));
    const decimals = (match[1].split(".")[1] || "").length;
    const start = performance.now();
    const tick = (now) => {
      const t = Math.min(1, Math.max(0, (now - start) / 1100));
      const value = target * (1 - Math.pow(1 - t, 3));
      el.textContent = value.toLocaleString("en", { minimumFractionDigits: decimals, maximumFractionDigits: decimals }) + match[2];
      if (t < 1) requestAnimationFrame(tick);
    };
    requestAnimationFrame(tick);
  }), { threshold: 0.6 });
  document.querySelectorAll(".stat__value").forEach((el) => {
    if (!/^[\d.,]+/.test(el.textContent.trim())) return;
    el.dataset.final = el.textContent.trim();
    seen.observe(el);
  });
}
