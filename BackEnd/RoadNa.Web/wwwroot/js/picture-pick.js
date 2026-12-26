"use strict";

// One picture for a form (Views/Shared/_PicturePick.cshtml). RoadNa.picture(form) answers () => the chosen file, or null.
// RoadNa.withPicture(values, file) makes the form the server reads: the same small fields, with the file beside them.
window.RoadNa.picture = (form) => {
  const box = form.querySelector("[data-picture]"), input = box.querySelector("input"), chosen = box.querySelector(".picture__chosen");
  const image = chosen.querySelector("img"), add = box.querySelector(".picture__add"), error = box.querySelector(".picture__error");
  let file = null;
  const show = (next) => {
    if (file) URL.revokeObjectURL(image.src);
    file = next;
    if (file) image.src = URL.createObjectURL(file); else image.removeAttribute("src");
    chosen.hidden = !file;
    add.hidden = Boolean(file);
  };
  const say = (words) => { error.textContent = words; error.hidden = !words; };
  input.addEventListener("change", () => {
    const next = input.files[0];
    input.value = "";
    if (!next) return;
    if (!/^image\/(png|jpeg)$/.test(next.type) || next.size > 10 * 1024 * 1024) { say("Use a JPG or PNG picture up to 10 MB."); return; }
    say("");
    show(next);
    chosen.querySelector("button").focus();
  });
  chosen.querySelector("button").addEventListener("click", () => { show(null); input.focus(); });
  form.addEventListener("reset", () => { say(""); show(null); });
  return () => file;
};
window.RoadNa.withPicture = (values, file) => {
  if (!file) return values;
  const data = new FormData();
  for (const [key, value] of Object.entries(values)) for (const one of [].concat(value)) data.append(key, one ?? "");
  data.append("photo", file);
  return data;
};
