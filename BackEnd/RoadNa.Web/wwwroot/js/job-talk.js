"use strict";

// The messages about a job (Views/Shared/_JobTalk.cshtml), on the staff's page and on the crew's page.
// The server draws every message; this sends one, looks for new ones while the page is open, and says which were really seen.
(() => {
  const box = document.getElementById("talk");
  if (!box) return;
  const LOOK = 20000;
  const { base, order, open } = box.dataset;
  const list = document.getElementById("talk-list"), form = document.getElementById("talk-form");
  const newestId = () => Number(list.querySelector(".talk__line:last-child")?.dataset.id || 0);
  const toEnd = () => { list.scrollTop = list.scrollHeight; };
  const atEnd = () => list.scrollHeight - list.scrollTop - list.clientHeight < 60;

  // Seen: the newest message was on the screen of an open page. Only then the other side reads "Read by".
  let seen = list.querySelector(".talk__new") ? 0 : newestId();
  const eye = new IntersectionObserver((entries) => {
    if (document.hidden || !entries.some((entry) => entry.isIntersecting)) return;
    const last = newestId();
    if (last <= seen) return;
    seen = last;
    const body = new URLSearchParams({ last, __RequestVerificationToken: document.querySelector('meta[name="roadna-csrf"]')?.content || "" });
    fetch(`${base}/read/${order}`, { method: "POST", credentials: "same-origin", body }).then((r) => { if (!r.ok) seen = 0; }, () => { seen = 0; });
  }, { threshold: 0.5 });
  const watch = () => { eye.disconnect(); const last = list.querySelector(".talk__line:last-child"); if (last) eye.observe(last); };

  let drawn = "";
  const refresh = async (mine = false) => {
    let html;
    try {
      const reply = await fetch(`${base}/messages/${order}`, { credentials: "same-origin" });
      if (!reply.ok || reply.redirected) return;
      html = await reply.text();
    } catch { return; }   // no signal: the next look tries again
    if (html === drawn) return;
    const first = drawn === "", stay = !mine && !atEnd(), top = list.scrollTop, before = newestId();
    drawn = html;
    if (first && !mine && !/data-id/.test(html)) return;
    list.innerHTML = html;
    list.querySelectorAll(".talk__line").forEach((line) => line.classList.toggle("is-in", Number(line.dataset.id) > before));
    if (stay) list.scrollTop = top; else toEnd();
    watch();
  };

  toEnd();
  watch();
  document.addEventListener("visibilitychange", () => { if (!document.hidden) { refresh(); watch(); } });
  if (!open) return;
  setInterval(() => { if (!document.hidden) refresh(); }, LOOK);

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
