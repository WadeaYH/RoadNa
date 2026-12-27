"use strict";

// What a full name looks like. The same rules as Services/Auth/NameRules.cs, so the page can say it at once; the server checks again.
// .verification/tools/part31-names.mjs compares the two. A field with data-full-name keeps its own message up to date.
window.RoadNaNames = (() => {
  const MOST_WORDS = 5, MOST_LETTERS = 120;
  const SMALL = new Set(("abd abdul abdel abu abou abo al el ul bani beni bin ben ibn bint um umm om ed ad ar er as es az ez ash "
    + "van von der den de da di del la le dos عبد أبو ابو أبا أم ام آل ال بني بن ابن بنت ذو").split(" "));
  const LETTER = /^(?:(?![\u00AA\u00BA])[A-Za-z\u00AB-\u024F]|[\u1E00-\u1EFF\u0620-\u06D5\u06EE-\u06FF\u0750-\u077F\u08A0-\u08C9\uFB50-\uFDFF\uFE70-\uFEFC])$/;
  const isMark = (c) => /^\p{Mn}$/u.test(c);
  const isLetter = (c) => /^\p{L}$/u.test(c) && LETTER.test(c);

  const tidy = (name) => (name ?? "").normalize("NFC").replace(/[’‘`´]/g, "'").replace(/[‐‑]/g, "-").replace(/\s/g, " ")
    .replace(/ـ|\p{Cf}|\p{Cc}/gu, "").split(" ").filter(Boolean).join(" ");
  const problem = (name) => {
    const all = name.split("");
    if (!name) return "Enter your full name.";
    if (all.some((c) => !isLetter(c) && !isMark(c) && !" -'".includes(c))) return "Write your name with letters only, in Arabic or English.";
    const words = name.split(" ");
    if (words.filter((w) => w.split("").filter(isLetter).length >= 2).length < 2) return "Write your first name and your family name.";
    const letters = all.filter((c) => !isMark(c)).map((c) => c.toLowerCase());
    if (words.some((w) => w.startsWith("-") || w.endsWith("-") || w.includes("--")) || letters.some((c, i) => i > 1 && c === letters[i - 1] && c === letters[i - 2])) return "Check the letters of your name.";
    if (name.length > MOST_LETTERS || words.filter((w) => !SMALL.has(w.toLowerCase())).length > MOST_WORDS) return "Write up to five names, please.";
    return "";
  };
  document.querySelectorAll("[data-full-name]").forEach((field) => {
    const before = tidy(field.defaultValue);
    // A name that is already saved stays right until the person changes it.
    const look = () => { const name = tidy(field.value); field.setCustomValidity(field.dataset.fullName === "saved" && name === before ? "" : problem(name)); };
    field.addEventListener("input", look, true);      // before the other checks of the form look at it
    look();
  });
  return { tidy, problem };
})();
