// People (/admin/people). The server draws, searches and pages the list (js/list.js). This script runs the move box:
// it offers what could work, says what will change, and sends one choice. The server checks every rule again.
(() => {
  "use strict";
  const main = document.getElementById("main");
  const box = document.getElementById("move-box");
  if (!main || !box) return;

  const everything = main.dataset.everything === "true";
  const number = (value) => (value ? Number(value) : null);
  const people = new Map([...document.querySelectorAll("#move-people li")].map(({ dataset: d }) =>
    [Number(d.id), { id: Number(d.id), name: d.name, team: number(d.team), leader: d.leader === "1", dept: number(d.dept), active: d.active === "1" }]));
  const crews = new Map([...document.querySelectorAll("#move-crews li")].map(({ dataset: d }) =>
    [Number(d.id), { id: Number(d.id), name: d.name, dept: Number(d.dept), members: Number(d.members), version: Number(d.version), started: d.started === "1" }]));

  const form = box.querySelector("form");
  const what = document.getElementById("move-what");
  const changes = box.querySelector("[data-changes]");
  const error = box.querySelector(".form-error");
  const confirm = form.querySelector("[type=submit]");
  let person = null;

  const fits = (who, crew) => who.dept === null || who.dept === crew.dept;
  const members = (n) => `${n} ${n === 1 ? "member" : "members"}`;

  const offer = (options) => what.append(...options.map(([value, text]) => new Option(text, value)));

  function open(id) {
    person = people.get(id);
    if (!person) return;
    const own = crews.get(person.team);
    box.querySelector("h2").textContent = own ? `Move ${person.name}` : `Add ${person.name} to a crew`;

    what.replaceChildren(new Option("Choose", ""));
    if (!person.leader && person.active) {
      offer([...crews.values()].filter((c) => c.id !== person.team && fits(person, c)).map((c) => [`to:${c.id}`, `Move to ${c.name}`]));
    }
    if (everything && own && !person.leader) offer([["out", `Take out of ${own.name}`]]);
    if (!person.leader || everything) {
      offer([...people.values()].filter((other) => {
        const theirs = crews.get(other.team);
        if (other.id === person.id || other.leader !== person.leader || other.team === person.team) return false;
        if (!everything && (!own || !theirs)) return false;
        return (!theirs || (person.active && fits(person, theirs))) && (!own || (other.active && fits(other, own)));
      }).map((other) => [`swap:${other.id}`, `Swap with ${other.name} (${crews.get(other.team)?.name ?? "not in a crew"})`]));
    }

    const nothing = what.options.length === 1;
    const role = person.leader ? "Leader" : "Member";
    box.querySelector("[data-now]").textContent = (own ? `${role} of ${own.name}.` : `${person.leader ? "Team leader" : "Team member"}, not in a crew.`)
      + (nothing ? (person.leader && own ? " There is no leader to swap with. Choose another leader on the crew's page." : " There is nobody to swap with and no crew to move to.") : "");
    what.closest(".field").hidden = nothing;
    confirm.disabled = nothing;
    error.hidden = true;
    what.dispatchEvent(new CustomEvent("select:sync"));
    preview();
    box.showModal();
  }

  // What the choice means: [what to send, the lines to show].
  function read() {
    const own = crews.get(person.team);
    const [kind, id] = what.value.split(":");
    const lines = [];
    const busy = (crew) => { if (crew?.started) lines.push([`${crew.name} has a job under way. Check that they can manage the change.`, true]); };
    const data = { userId: person.id, fromVersion: own?.version ?? 0, toVersion: 0 };
    // Leaving would make the crew too small: say so before the server has to.
    const tooSmall = (kind === "to" || kind === "out") && own && person.active && own.members - 1 < Number(main.dataset.min);
    if (tooSmall) return [null, [[`${own.name} needs ${members(Number(main.dataset.min))}. Add another member to ${own.name} first, or swap two people.`, true]]];

    if (kind === "to") {
      const to = crews.get(Number(id));
      if (own) lines.push([`${own.name} will have ${members(own.members - (person.active ? 1 : 0))}.`]);
      lines.push([`${to.name} will have ${members(to.members + 1)}.`]);
      busy(own);
      Object.assign(data, { toTeamId: to.id, toVersion: to.version });
    } else if (kind === "out") {
      lines.push([`${person.name} will not be in any crew.`], [`${own.name} will have ${members(own.members - (person.active ? 1 : 0))}.`]);
      busy(own);
    } else if (kind === "swap") {
      const other = people.get(Number(id));
      const theirs = crews.get(other.team);
      lines.push([theirs ? `${person.name} joins ${theirs.name}.` : `${person.name} will not be in any crew.`]);
      lines.push([own ? `${other.name} joins ${own.name}.` : `${other.name} will not be in any crew.`]);
      busy(own);
      busy(theirs);
      Object.assign(data, { swapWithId: other.id, toVersion: theirs?.version ?? 0 });
    } else return [null, lines];
    return [data, lines];
  }

  function preview() {
    const [data, lines] = read();
    confirm.disabled = what.options.length === 1 || (what.value !== "" && !data);
    changes.replaceChildren(...lines.map(([text, warning]) => Object.assign(document.createElement("li"), { textContent: text, className: warning ? "is-warning" : "" })));
  }

  what.addEventListener("change", () => { error.hidden = true; preview(); });
  box.querySelector("[data-cancel]").addEventListener("click", () => box.close());
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    const [data] = read();
    if (!data) { error.textContent = "Choose what should happen."; error.hidden = false; return; }
    error.hidden = true;
    const result = await RoadNa.post("/admin/people/move", data, { quiet: true });
    if (result.ok) RoadNa.reload("Done. The people got a message.");
    else if (result.stale) RoadNa.reload(result.error);
    else { error.textContent = result.error || "That did not work. Please try again."; error.hidden = false; }
  });

  // The list is drawn again after a search, so the buttons are found when pressed.
  document.addEventListener("click", (event) => {
    const button = event.target.closest("[data-move]");
    if (button) open(Number(button.dataset.move));
  });

  // Coming from a crew's page with someone already chosen.
  if (main.dataset.person) {
    const url = new URL(location.href);
    url.searchParams.delete("person");
    history.replaceState(null, "", url);
    open(Number(main.dataset.person));
  }
})();
