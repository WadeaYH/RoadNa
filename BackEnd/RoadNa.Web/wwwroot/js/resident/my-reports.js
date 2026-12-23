"use strict";

// Filtering, searching and sorting act on the reports the server already put in this page.
const list = document.querySelector("#list");
const cards = [...list.querySelectorAll(".mr")];
const tabs = [...document.querySelectorAll("[data-filter]")];
const search = document.querySelector("#search");
const sort = document.querySelector("#sort");
const empty = document.querySelector("#empty");
const countText = document.querySelector("#count-text");
let filter = "all";

const apply = () => {
  const query = search.value.trim().toLowerCase();
  let shown = 0;
  cards.forEach((card) => {
    const match = (filter === "all" || card.dataset.group === filter) && (!query || card.textContent.toLowerCase().includes(query));
    card.hidden = !match;
    if (match) shown += 1;
  });
  list.hidden = shown === 0;
  empty.hidden = shown !== 0;
  countText.textContent = shown === cards.length ? `${shown} report${shown === 1 ? "" : "s"}` : `${shown} of ${cards.length} reports`;
};

tabs.forEach((tab) => tab.addEventListener("click", () => {
  filter = tab.dataset.filter;
  tabs.forEach((t) => t.setAttribute("aria-pressed", String(t === tab)));
  apply();
}));
search.addEventListener("input", apply);
// A query from another page arrives as ?q=.
const incoming = new URL(window.location.href).searchParams.get("q");
if (incoming && cards.length) { search.value = incoming; apply(); }

sort.addEventListener("change", () => {
  const way = sort.value === "oldest" ? 1 : -1;
  list.append(...[...cards].sort((a, b) => way * (Number(a.dataset.at) - Number(b.dataset.at))));
});
