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
// The sheet that changes the picture of an open vote or ad (Views/Shared/_PictureSheet.cshtml).
// It answers open({ url, data, name, photo, done }): photo is the picture now, or empty; done(text) runs after the server saved it.
window.RoadNa.pictureSheet = () => {
  const box = document.getElementById("picture-dialog");
  if (!box) return null;
  const { post, ask, picture, withPicture } = window.RoadNa;
  const form = box.querySelector("form"), now = document.getElementById("picture-now"), error = form.querySelector(".form-error"), file = picture(form);
  const say = (words) => { error.textContent = words; error.hidden = !words; };
  let open = null;
  box.querySelector("[data-close]").addEventListener("click", () => box.close());
  now.querySelector("button").addEventListener("click", async () => {
    const { url, data, name, done } = open;
    const gone = await ask({ title: "Remove this picture?", text: name, points: ["Residents no longer see it. Everything else stays."], yes: "Remove it", danger: true, work: () => post(url, data) });
    if (gone) { box.close(); done("The picture is removed."); }
  });
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!file()) { say("Choose a picture first."); return; }
    const result = await post(open.url, withPicture(open.data, file()), { quiet: true });
    if (!result.ok) { say(result.error || "That did not work. Please try again."); return; }
    box.close();
    open.done("The picture is saved.");
  });
  return (what) => {
    open = what;
    form.reset();
    say("");
    now.hidden = !what.photo;
    if (what.photo) now.querySelector("img").src = what.photo;
    document.getElementById("picture-title").textContent = what.photo ? "Change the picture" : "Add a picture";
    document.getElementById("picture-file-label").textContent = what.photo ? "Or put another one in its place" : "Picture";
    document.getElementById("picture-about").textContent = what.name;
    box.showModal();
  };
};
