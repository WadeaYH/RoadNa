"use strict";

// Field team task page (main flow steps 5-10). The server draws the job; this script only sends the
// crew's actions (on my way, arrived, start, photo, note, submit, can't finish) and then reloads the
// page, so what the crew sees is always what the server saved.
const main = document.querySelector("#main");
const canAct = main.dataset.canAct === "true";
const orderId = main.dataset.orderId;
const lat = Number(main.dataset.lat);
const lng = Number(main.dataset.lng);
const place = main.dataset.place;
const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
const $ = (id) => document.getElementById(id);

const toast = (text) => {
  const el = $("toast");
  el.textContent = text;
  el.hidden = false;
  clearTimeout(toast.timer);
  toast.timer = setTimeout(() => { el.hidden = true; }, 4500);
};
const KEEP = "roadna-task-toast";
try { const kept = sessionStorage.getItem(KEEP); if (kept) { sessionStorage.removeItem(KEEP); toast(kept); } } catch { /* the toast is a nicety */ }

// POST one action for this job. On success remember the server's message and reload; otherwise show why.
const send = async (action, data) => {
  const body = data instanceof FormData ? data : new URLSearchParams(data);
  body.append("__RequestVerificationToken", token);
  try {
    const response = await fetch(`/team/task/${action}/${orderId}`, { method: "POST", body, credentials: "same-origin" });
    const reply = await response.json();
    if (!reply.ok) { toast(reply.error || "That did not work. Please try again."); return false; }
    try { sessionStorage.setItem(KEEP, reply.message || "Done."); } catch { /* ignore */ }
    window.location.reload();
    return true;
  } catch {
    toast("We could not reach the server. Please try again.");
    return false;
  }
};

// Location: a still map with the pin, directions are a plain link.
const map = window.RoadNaMap?.create($("t-map"), { still: true, zoom: 16, center: [lat, lng] });
window.RoadNaMap?.pin(map, { lat, lng, tone: "amber", icon: "i-construction", label: place, interactive: false });
$("copy-place").addEventListener("click", async () => {
  try { await navigator.clipboard.writeText(place); toast("Address copied."); }
  catch { toast("Select the address and copy it by hand."); }
});

if (canAct) {
  // The one-tap steps: on my way, I've arrived, start work.
  document.querySelectorAll("[data-do]").forEach((button) => button.addEventListener("click", () => {
    if (button.getAttribute("aria-disabled") === "true") { toast("Take the before photo first."); return; }
    send(button.dataset.do, {});
  }));

  // Photos from the phone camera (or a file picker on a computer).
  document.addEventListener("change", (event) => {
    const input = event.target.closest?.("[data-photo]");
    if (!input) return;
    const files = [...input.files].slice(0, 4);
    input.value = "";
    if (!files.length) return;
    if (files.some((file) => !/^image\/(png|jpeg)$/.test(file.type) || file.size > 10 * 1024 * 1024)) { toast("Use a JPG or PNG photo under 10 MB."); return; }
    const form = new FormData();
    form.append("kind", input.dataset.photo);
    files.forEach((file) => form.append("photos", file));
    toast("Sending the photo...");
    send("photo", form);
  });

  // Quick notes: one tap adds a ready phrase to the note box, so nobody has to type with gloves on.
  document.querySelectorAll("[data-quick]").forEach((button) => button.addEventListener("click", () => {
    const box = $("note-text");
    box.value = box.value.trim() ? `${box.value.trim()} ${button.dataset.quick}` : button.dataset.quick;
    box.focus();
  }));
  $("note-form")?.addEventListener("submit", (event) => {
    event.preventDefault();
    const text = $("note-text").value.trim();
    if (!text) { $("note-text").focus(); return; }
    send("note", { body: text });
  });

  // Step 10: the team leader submits the finished work for the supervisor's check.
  $("submit-btn")?.addEventListener("click", () => {
    if ($("submit-btn").getAttribute("aria-disabled") === "true") { toast($("submit-why").textContent); return; }
    send("submit", {});
  });

  // A job the team cannot finish goes back to the reviewer (the leader decides).
  const cantDialog = $("cant-dialog");
  $("cant-btn")?.addEventListener("click", () => cantDialog.showModal());
  $("cant-cancel")?.addEventListener("click", () => cantDialog.close());
  $("cant-form")?.addEventListener("submit", (event) => {
    event.preventDefault();
    const why = $("cant-form").elements.why.value;
    const note = $("cant-note").value.trim();
    cantDialog.close();
    send("cant-finish", { reason: note ? `${why} (${note})` : why });
  });
}
