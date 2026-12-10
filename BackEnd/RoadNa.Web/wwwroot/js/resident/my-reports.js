"use strict";

// Filtering, searching and sorting act on the cards the server already put in this page.
const list = document.querySelector("#list");
const cards = [...list.querySelectorAll(".rcard")];
const tabs = [...document.querySelectorAll(".tab")];
const search = document.querySelector("#search");
const sort = document.querySelector("#sort");
const empty = document.querySelector("#empty");
list.hidden = cards.length === 0;
const countText = document.querySelector("#count-text");
let filter = "all";

const apply = () => {
  const query = search.value.trim().toLowerCase();
  let shown = 0;
  cards.forEach((card) => {
    const matches = (filter === "all" || card.dataset.group === filter) && (!query || card.textContent.toLowerCase().includes(query));
    card.hidden = !matches;
    if (matches) shown += 1;
  });
  list.hidden = shown === 0;
  empty.hidden = shown !== 0;
  countText.textContent = `Showing ${shown} of your ${cards.length} reports`;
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
search.addEventListener("input", apply);
// A query from the top-bar search arrives as ?q=.
const incoming = new URL(window.location.href).searchParams.get("q");
if (incoming) { search.value = incoming; apply(); }

sort.addEventListener("change", () => {
  const key = sort.value;
  const sorted = [...cards].sort((a, b) => {
    if (key === "oldest") return Number(b.dataset.age) - Number(a.dataset.age);
    return Number(a.dataset.age) - Number(b.dataset.age);
  });
  sorted.forEach((card) => list.appendChild(card));
});
