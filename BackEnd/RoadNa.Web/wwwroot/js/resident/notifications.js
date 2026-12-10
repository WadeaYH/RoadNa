"use strict";

// Filtering acts on the messages the server drew; "Mark all as read" is saved on the server.
const tabs = [...document.querySelectorAll(".tab")];
const notes = [...document.querySelectorAll(".note")];
const list = document.querySelector("#list");
list.hidden = notes.length === 0;
const empty = document.querySelector("#empty");
const unreadCount = document.querySelector("#count-unread");
const bellDot = document.querySelector(".icon-btn__dot");
let filter = "all";

const syncCounts = () => {
  const unread = notes.filter((n) => n.classList.contains("is-unread")).length;
  unreadCount.textContent = String(unread);
  if (bellDot) bellDot.hidden = unread === 0;
};

const apply = () => {
  let shown = 0;
  notes.forEach((note) => {
    const show = filter === "all" || (filter === "unread" ? note.classList.contains("is-unread") : note.dataset.type === filter);
    note.hidden = !show;
    if (show) shown += 1;
  });
  // Hide a group heading when none of its notifications are visible.
  list.querySelectorAll(".group-label").forEach((label) => {
    const group = label.nextElementSibling;
    label.hidden = ![...group.children].some((li) => !li.hidden);
  });
  list.hidden = shown === 0;
  empty.hidden = shown !== 0;
};

tabs.forEach((tab) => {
  tab.addEventListener("click", () => {
    filter = tab.dataset.filter;
    tabs.forEach((t) => {
      const on = t === tab;
      t.classList.toggle("is-active", on);
      t.setAttribute("aria-pressed", String(on));
    });
    apply();
  });
});

document.querySelector("#mark-all").addEventListener("click", async () => {
  const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
  const response = await fetch("/resident/notifications/mark-all-read", { method: "POST", body: new URLSearchParams({ __RequestVerificationToken: token }), credentials: "same-origin" });
  if (!response.ok) return;
  notes.forEach((note) => note.classList.remove("is-unread"));
  syncCounts();
  apply();
});

syncCounts();
  apply();
});

// Following a link or pressing a card marks it as read.
notes.forEach((note) => {
  note.addEventListener("click", () => {
    if (!note.classList.contains("is-unread")) return;
    note.classList.remove("is-unread");
    syncCounts();
    apply();
  });
});

syncCounts();
