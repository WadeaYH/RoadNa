"use strict";

// Supervisor check of completed work (main flow steps 11-13). The server draws the list, a page at a time (js/list.js), and each job's
// photos and notes; this script shows the one you pick and sends the decisions (approve, get a
// reassessment, send back). After a decision it reloads the page, so the lists are always the saved ones.
const main = document.querySelector("#main");
const canAct = main.dataset.canAct === "true";
const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
const $ = (id) => document.getElementById(id);

const buttons = () => [...document.querySelectorAll(".job")];   // the list is replaced by a tab or a page
const boxes = [...document.querySelectorAll("[data-check]")];
let current = null;
let suggestion = null;

const toast = (text) => {
  const el = $("toast");
  el.textContent = text;
  el.hidden = false;
  clearTimeout(toast.timer);
  toast.timer = setTimeout(() => { el.hidden = true; }, 5000);
};
const KEEP = "roadna-check-toast";
try { const kept = sessionStorage.getItem(KEEP); if (kept) { sessionStorage.removeItem(KEEP); toast(kept); } } catch { /* the toast is a nicety */ }

// After an approval: an offer to write down what the repair cost. Nobody has to.
const APPROVED = "roadna-check-approved";
try {
  const last = JSON.parse(sessionStorage.getItem(APPROVED) ?? "null");
  sessionStorage.removeItem(APPROVED);
  if (last) {
    const link = Object.assign(document.createElement("a"), { href: `/admin/job/${Number(last.id)}#costs`, textContent: "Add what it cost", className: "link-more" });
    $("approved-line").append(Object.assign(document.createElement("span"), { textContent: `${last.code} is approved. The resident sees Fixed.` }), link);
    $("approved-line").hidden = false;
  }
} catch { /* the job page has the same card */ }

// POST one action and return the server's JSON, or null (after showing why) when it did not work.
const post = (action, data) => window.RoadNa.sending(request(action, data));
const request = async (action, data) => {
  const body = new URLSearchParams({ __RequestVerificationToken: token, ...data });
  try {
    const response = await fetch(`/admin/check-work/${action}/${current.dataset.id}`, { method: "POST", body, credentials: "same-origin" });
    const reply = await response.json();
    if (!reply.ok) { toast(reply.error || "That did not work. Please try again."); return null; }
    return reply;
  } catch {
    toast("We could not reach the server. Please try again.");
    return null;
  }
};
const finish = (reply) => {
  try { sessionStorage.setItem(KEEP, reply.message || "Done."); } catch { /* ignore */ }
  window.location.reload();
};

const data = (id) => document.querySelector(`.case-data[data-for="${id}"]`);
const part = (id, name) => data(id).querySelector(`[data-part="${name}"]`);

const markCurrent = () => buttons().forEach((b) => b.setAttribute("aria-current", String(b === current)));

// ----- Photos: a before and an after on one frame, with a line to drag -----
const REST = 58;
const frame = $("d-slide-frame");
const range = $("d-slide-range");
const setLine = (percent) => {
  frame.classList.remove("is-wiping");
  frame.style.setProperty("--pos", `${percent}%`);
  range.value = String(percent);
  range.setAttribute("aria-valuetext", `${Math.round(percent)} percent before`);
};
range.addEventListener("input", () => setLine(Number(range.value)));
frame.addEventListener("animationend", (event) => { if (event.target === frame) setLine(REST); });

// The wipe plays once for each job, the first time its photos can be seen. Both photos must be loaded first.
const wiped = new Set();
let onScreen = false;
const wipe = async () => {
  const id = current?.dataset.id;
  if (!id || !onScreen || wiped.has(id) || $("d-slide").classList.contains("is-single") || $("d-slide").hidden) return;
  wiped.add(id);
  if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;
  await Promise.allSettled([$("d-slide-before").decode(), $("d-slide-after").decode()]);
  if (current?.dataset.id === id) frame.classList.add("is-wiping");
};
new IntersectionObserver(([entry]) => { onScreen = entry.isIntersecting; wipe(); }, { threshold: 0.4 }).observe(frame);

// The time stands in the label on the photo, and under the photo where there is no room for it (check-work.css shows one of the two).
const tag = (el, line, word, at) => {
  el.hidden = line.hidden = !at;
  el.querySelector("span").textContent = at ? `, ${at}` : "";
  line.textContent = at ? `${word} ${at}` : "";
};
let shownPair = null;
function showPair(pair) {
  const p = pair.dataset;
  const both = Boolean(p.before && p.after);
  $("d-slide").classList.toggle("is-single", !both);
  const set = (img, url, alt) => { img.hidden = !url; if (url) { img.src = url; img.alt = alt; } };
  set($("d-slide-before"), p.before, "Before the repair");
  set($("d-slide-after"), p.after, "After the repair");
  setLine(both ? REST : p.after ? 0 : 100);
  // The tick is about the two photos on screen, so it goes off when they change.
  shownPair = both ? p : null;
  $("home-photos").checked = false;
  $("home-photos").disabled = !both || !canAct;
  $("home-hint").textContent = both ? "Everybody can see them. You can turn it off later on the job page." : "It needs a before and an after photo.";
  const [beforeTime, afterTime] = $("d-times").children;
  tag($("tag-before"), beforeTime, "Before:", p.beforeAt);
  tag($("tag-after"), afterTime, "After:", p.afterAt);
  const same = p.beforeBy === p.afterBy || !p.beforeBy || !p.afterBy;
  $("d-by").textContent = same ? `Taken by ${p.beforeBy || p.afterBy}.` : `Before taken by ${p.beforeBy}, after by ${p.afterBy}.`;
  if (!both) $("d-by").textContent += p.after ? " There is no before photo." : " There is no after photo.";
}

function showPhotos(id) {
  const pairs = [...data(id).querySelectorAll("[data-pair]")];
  $("d-slide").hidden = pairs.length === 0;
  $("d-nophotos").hidden = pairs.length > 0;
  $("d-pairs").hidden = pairs.length < 2;
  if (!pairs.length) { shownPair = null; $("home-photos").checked = false; $("home-photos").disabled = true; $("home-hint").textContent = "It needs a before and an after photo."; return; }
  const newest = pairs.at(-1);
  const thumbs = pairs.map((pair, i) => {
    const button = Object.assign(document.createElement("button"), { type: "button", className: "pair" });
    const pics = Object.assign(document.createElement("span"), { className: "pair__pics" });
    [pair.dataset.before, pair.dataset.after].filter(Boolean).forEach((src) => pics.append(Object.assign(document.createElement("img"), { src, alt: "" })));
    button.append(pics, Object.assign(document.createElement("span"), { className: "pair__name", textContent: `Photo ${i + 1}` }));
    button.setAttribute("aria-pressed", String(pair === newest));
    button.addEventListener("click", () => { thumbs.forEach((t) => t.setAttribute("aria-pressed", String(t === button))); showPair(pair); });
    return button;
  });
  $("d-pairs").replaceChildren(...thumbs);
  showPair(newest);
}

const copy = (target, source) => target.replaceChildren(...[...source.childNodes].map((n) => n.cloneNode(true)));
const line = (text) => Object.assign(document.createElement("li"), { className: "is-none", textContent: text });

function renderDetail() {
  $("detail").hidden = !current;
  $("evidence").hidden = !current;
  if (!current) return;
  const d = current.dataset;
  $("d-code").textContent = d.code;
  $("d-job").href = `/admin/job/${d.id}`;
  $("d-ref").textContent = `Report ${d.ref}`;
  $("d-title").textContent = d.title;
  $("d-place").textContent = d.place;
  $("d-team").textContent = d.team;
  $("d-initials").textContent = current.querySelector(".sq--crew").textContent;
  $("d-leader").textContent = d.leader;
  // Only a leader with a phone number can be called.
  $("d-call").hidden = !d.phone;
  if (d.phone) {
    $("d-call").href = `tel:${d.phone}`;
    $("d-call").title = `Call ${d.leader}`;
    $("d-call").setAttribute("aria-label", `Call ${d.leader}`);
  }
  $("d-prio").textContent = `${d.prioLabel} priority`;
  $("d-prio").className = `urgency urgency--${d.prio}`;
  $("d-status").textContent = d.statusLabel;
  $("d-status").className = `chip chip--${d.tone}`;
  copy($("d-notes"), part(d.id, "notes"));
  if (!$("d-notes").children.length) $("d-notes").append(line("The crew wrote no notes."));
  copy($("d-steps"), part(d.id, "steps"));
  showPhotos(d.id);
  wipe();
  window.RoadNa.reportHelp($("d-help"), d.report);
  $("d-reopened").hidden = !d.reopened;
  $("d-reopened").textContent = d.reopened ? `${d.reopened}. Check the repair again.` : "";

  $("d-temporary").hidden = !d.temporary;

  const waiting = d.status === "checking";
  $("d-decide").hidden = !waiting;
  showBack(null);
  // Rework limit: a second send-back also escalates the job to the manager
  const reworks = Number(d.sendbacks);
  $("rework-note").hidden = !waiting || !reworks;
  $("rework-note").textContent = `Sent back ${reworks === 1 ? "once" : `${reworks} times`} already. Sending it back again also escalates it to the manager.`;
  boxes.forEach((box) => { box.checked = false; });
  updateApprove();

  $("d-sentback").hidden = d.status !== "sent_back";
  if (d.status === "sent_back") copy($("d-sentback"), part(d.id, "sentback"));
  $("d-result").hidden = d.status !== "approved";
  $("d-result").textContent = d.result || "";
}

// ----- The full history: the same lines as on the job page. The window stands over the page, so the ticks stay. -----
const past = $("past");
$("past-open").addEventListener("click", () => {
  const { id, title, code } = current.dataset;
  $("past-about").textContent = `${title}, ${code}`;
  copy($("past-list"), part(id, "past"));
  $("past-job").href = `/admin/job/${id}`;
  past.showModal();
  $("past-list").scrollTop = 0;
});
$("past-close").addEventListener("click", () => past.close());
// A press outside: it starts and ends on the dark part, so a text that is being marked does not close the window.
let outside = false;
const isOutside = (event) => {
  const box = past.getBoundingClientRect();
  return event.target === past && (event.clientX < box.left || event.clientX > box.right || event.clientY < box.top || event.clientY > box.bottom);
};
past.addEventListener("pointerdown", (event) => { outside = isOutside(event); });
past.addEventListener("click", (event) => { if (outside && isOutside(event)) past.close(); });
past.addEventListener("close", () => $("past-open").focus());

// Which part of "Send back" is open: the reason, the suggestion, or none.
function showBack(open) {
  $("sendback-form").hidden = open !== "reason";
  $("ai-box").hidden = open !== "note";
  $("sendback-btn").setAttribute("aria-expanded", String(open !== null));
}

function updateApprove() {
  const ready = boxes.every((box) => box.checked);
  $("approve-btn").setAttribute("aria-disabled", String(!ready));
  $("approve-btn").textContent = ready ? "Approve and close" : "Tick all three to approve";
}

const render = () => { markCurrent(); renderDetail(); };

document.querySelector(".jobs").addEventListener("click", (event) => {
  const item = event.target.closest(".job");
  if (!item) return;
  current = item;
  render();
  // On a phone the photos are below the list, so go to them.
  if ($("evidence").offsetTop > document.querySelector(".jobs").offsetTop) $("evidence").scrollIntoView({ block: "start" });
});
boxes.forEach((box) => box.addEventListener("change", updateApprove));

// Step 12: approve -> report closed and archived.
$("approve-btn").addEventListener("click", async () => {
  if (!canAct || !current) return;
  if ($("approve-btn").getAttribute("aria-disabled") === "true") { toast("Tick all three checks first."); return; }
  const home = $("home-photos").checked && shownPair ? { homeBefore: shownPair.beforeId, homeAfter: shownPair.afterId } : {};
  const { id, code } = current.dataset;
  const reply = await post("approve", home);
  if (!reply) return;
  try { sessionStorage.setItem(APPROVED, JSON.stringify({ id, code })); } catch { /* only the offer is lost */ }
  window.location.reload();
});

// Step 13: send back -> a suggestion the supervisor can edit -> rework.
$("sendback-btn").addEventListener("click", () => {
  const open = $("sendback-btn").getAttribute("aria-expanded") !== "true";
  showBack(open ? "reason" : null);
  if (open) $("sb-reason").focus();
});
$("sendback-cancel").addEventListener("click", () => { showBack(null); $("sendback-btn").focus(); });
$("sendback-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  if (!canAct || !current) return;
  const reason = $("sb-reason").value.trim();
  if (reason.length < 5) { $("sb-reason").reportValidity(); return; }
  const reply = await post("reassess", { reason });
  if (!reply) return;
  suggestion = { reason, ...reply };
  $("ai-risk").textContent = reply.risk;
  $("ai-priority").textContent = reply.priority.charAt(0).toUpperCase() + reply.priority.slice(1);
  $("ai-work").textContent = reply.work;
  $("ai-note").value = reply.note;
  showBack("note");
  $("ai-note").focus();
});
$("ai-cancel").addEventListener("click", () => { showBack("reason"); $("sb-reason").focus(); });
$("sendback-confirm").addEventListener("click", async () => {
  if (!canAct || !current || !suggestion) return;
  const reply = await post("send-back", { reason: suggestion.reason, note: $("ai-note").value.trim() });
  if (reply) finish(reply);
});

// View only: everyone but the crew's supervisor can look, not decide.
if (!canAct) {
  ["approve-btn", "sendback-btn", "sendback-confirm"].forEach((id) => { $(id).disabled = true; $(id).title = "View only for your role"; });
  boxes.forEach((box) => { box.disabled = true; });
}

// A new tab or page opens its first job. A report found by the top-bar search arrives as ?q=, and the server lists only its job.
const openFirst = () => { current = buttons()[0] ?? null; render(); };
document.addEventListener("list:swapped", openFirst);
openFirst();
