"use strict";

// The messages about a job (Views/Shared/_JobTalk.cshtml), on the staff's page and on the crew's page.
// The server draws every message; this sends one, looks for new ones while the page is open, and says which were really seen.
// js/live.js says when something is new. Without its line this looks every 20 seconds.
(() => {
  const box = document.getElementById("talk");
  if (!box) return;
  const LOOK = 20000;
  const { base, order, open } = box.dataset;
  const list = document.getElementById("talk-list"), form = document.getElementById("talk-form"), down = document.getElementById("talk-down");
  const newestId = () => Number(list.querySelector(".talk__line:last-child")?.dataset.id || 0);
  const toEnd = () => { list.scrollTop = list.scrollHeight; };
  const atEnd = () => list.scrollHeight - list.scrollTop - list.clientHeight < 60;

  // Seen: the newest message was on the screen of an open page. Only then the other side reads "Read by".
  let seen = list.querySelector(".talk__new") ? 0 : newestId(), telling = null, looked = () => {};
  const eye = new IntersectionObserver((entries) => {
    looked();
    if (!entries.some((entry) => entry.isIntersecting)) return;
    down.hidden = true;
    const last = newestId();
    if (document.hidden || last <= seen) return;
    seen = last;
    const body = new URLSearchParams({ last, __RequestVerificationToken: document.querySelector('meta[name="roadna-csrf"]')?.content || "" });
    telling = fetch(`${base}/read/${order}`, { method: "POST", credentials: "same-origin", body }).then((r) => { if (!r.ok) seen = 0; }, () => { seen = 0; });
  }, { threshold: 0.5 });
  // Ends when the browser has looked at the newest message.
  const watch = () => new Promise((done) => {
    eye.disconnect();
    const last = list.querySelector(".talk__line:last-child");
    if (!last) { done(); return; }
    looked = done;
    setTimeout(done, 500);
    eye.observe(last);
  });

  // Only what changed is drawn again, so a message being read, a chosen word or a focused button stays as it is.
  const made = new WeakMap();   // a message on the page -> the server's words for it, without the line with the time and "Read by"
  const body = (line) => { const copy = line.cloneNode(true), when = copy.querySelector(".talk__when"); if (when) when.innerHTML = ""; return copy.outerHTML; };
  for (const line of list.children) made.set(line, body(line));
  const put = (html, stay, mine) => {
    const box = document.createElement("template");
    box.innerHTML = html;
    const before = newestId(), old = new Map([...list.querySelectorAll(".talk__line")].map((line) => [line.dataset.id, line]));
    const next = [];
    for (const line of box.content.children) {
      const words = body(line), had = old.get(line.dataset.id);
      made.set(line, words);
      if (had && made.get(had) === words) {
        const when = had.querySelector(".talk__when"), now = line.querySelector(".talk__when");
        if (when.innerHTML !== now.innerHTML) when.innerHTML = now.innerHTML;
        next.push(had);
        continue;
      }
      if (Number(line.dataset.id) > before) line.classList.add("is-in");
      next.push(line);
    }
    // The line "New" stays where it was until I write, or until something comes while I read older messages.
    const theirs = next.findIndex((line) => line.matches(".talk__new"));
    const ours = list.querySelector(".talk__new"), above = ours?.nextElementSibling;
    if (theirs >= 0 && !stay) next.splice(theirs, 1);
    if (ours && !mine && !(stay && theirs >= 0) && next.includes(above)) next.splice(next.indexOf(above), 0, ours);

    const keep = new Set(next);
    [...list.children].forEach((line) => { if (!keep.has(line)) line.remove(); });
    let at = list.firstElementChild;
    for (const line of next) { if (line === at) at = at.nextElementSibling; else list.insertBefore(line, at); }
    return next.some((line) => Number(line.dataset?.id) > before && !line.classList.contains("is-mine"));
  };

  let drawn = "";
  const look = async (mine) => {
    let html;
    try {
      const reply = await fetch(`${base}/messages/${order}`, { credentials: "same-origin" });
      if (!reply.ok || reply.redirected) return;
      html = await reply.text();
    } catch { return; }   // no signal: the next look tries again
    if (html === drawn) return;
    drawn = html;
    const older = !mine && !atEnd();
    const news = put(html, older || document.hidden, mine);
    if (!older) toEnd(); else if (news) down.hidden = false;
    await watch();
    await telling;
  };
  // One look after the other, so an old answer never covers a new one.
  let queue = Promise.resolve();
  const refresh = (mine = false) => queue = queue.then(() => look(mine));

  down.addEventListener("click", () => {
    list.scrollTo({ top: list.scrollHeight, behavior: matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth" });
    list.focus({ preventScroll: true });
  });
  toEnd();
  watch();
  document.addEventListener("visibilitychange", () => { if (!document.hidden) { refresh(); watch(); } });
  if (!open) return;
  window.RoadNaLive?.job(Number(order), refresh);
  setInterval(() => { if (!document.hidden && !window.RoadNaLive?.up) refresh(); }, LOOK);

  // --- Taking your own photo out again. The message stays, and says so. ---
  list.addEventListener("click", async (event) => {
    const button = event.target.closest("[data-remove-photo]");
    if (!button) return;
    const done = await window.RoadNa.ask({
      title: "Remove this photo?", text: "The message stays and says that the photo was removed. Nobody can open the photo any more.", yes: "Remove it", danger: true,
      work: () => window.RoadNa.post(`${base}/remove-message-photo/${order}`, { message: button.dataset.removePhoto }),
    });
    if (done) { await refresh(); list.focus({ preventScroll: true }); }
  });

  // --- Writing ---
  const text = document.getElementById("talk-text"), input = document.getElementById("talk-photo");
  const picked = document.getElementById("talk-picked"), error = document.getElementById("talk-error");
  const image = picked.querySelector("img"), sendButton = form.querySelector(".talk__send");
  let photo = null;
  const say = (words) => { error.textContent = words; error.hidden = !words; };
  const pick = (file) => {
    if (photo) URL.revokeObjectURL(image.src);
    photo = file;
    picked.hidden = !file;
    if (!file) return;
    image.src = URL.createObjectURL(file);
    picked.querySelector("span").textContent = "This photo goes with your message.";
  };
  input.addEventListener("change", () => {
    const file = input.files[0];
    input.value = "";
    if (!file) return;
    if (!/^image\/(png|jpeg)$/.test(file.type) || file.size > 10 * 1024 * 1024) { say("Use a JPG or PNG photo under 10 MB."); return; }
    say("");
    pick(file);
  });
  picked.querySelector("button").addEventListener("click", () => { pick(null); text.focus(); });
  form.addEventListener("click", (event) => {
    const ready = event.target.closest("[data-ready]");
    if (!ready) return;
    text.value = `${text.value.trim()} ${ready.dataset.ready}`.trim().slice(0, text.maxLength);
    sendButton.focus();   // not the text box: that would open the keyboard on a phone
  });
  text.addEventListener("keydown", (event) => {
    if (event.key === "Enter" && !event.shiftKey && !event.isComposing) { event.preventDefault(); form.requestSubmit(sendButton); }
  });
  let busy = false;
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (busy) return;
    if (!text.value.trim() && !photo) { say("Write a message or add a photo."); text.focus(); return; }
    busy = true;
    say("");
    const data = new FormData();
    data.set("body", text.value);
    if (photo) data.set("photo", photo);
    const result = await window.RoadNa.post(`${base}/message/${order}`, data, { quiet: true });
    busy = false;
    if (!result.ok) { say(result.error || "The message was not sent. Please try again."); return; }   // the words stay in the box
    text.value = "";
    pick(null);
    await refresh(true);
  });
})();
