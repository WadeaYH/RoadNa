"use strict";

// The personal photo (Views/Shared/_PhotoPick.cshtml). The person chooses or takes one, moves it in a square with the mouse, a finger, two fingers or the keyboard,
// and only two small squares are sent (96 and 384 pixels). Drawing them again also leaves out everything hidden in the file, such as the place; the server checks that too.
(() => {
  const $ = (id) => document.getElementById(id);
  const box = $("photo-box"), canvas = $("photo-canvas"), size = $("photo-size"), crop = $("photo-crop"), save = $("photo-save"), wrong = $("photo-error");
  if (!box) return;
  const { post, ask, reload } = window.RoadNa;
  const SIDE = canvas.width, MOST = 4;
  const pen = canvas.getContext("2d");
  let photo = null, zoom = 1, x = 0, y = 0;           // x and y: the middle of the square, in pixels of the photo

  const say = (words) => { wrong.textContent = words; wrong.hidden = !words; };
  const scale = () => (SIDE / Math.min(photo.width, photo.height)) * zoom;
  const draw = () => {
    if (!photo) return;
    const s = scale(), half = SIDE / 2 / s;
    x = Math.min(photo.width - half, Math.max(half, x));
    y = Math.min(photo.height - half, Math.max(half, y));
    pen.fillStyle = "#fff";                            // behind a see-through picture
    pen.fillRect(0, 0, SIDE, SIDE);
    pen.imageSmoothingQuality = "high";
    pen.drawImage(photo, x - half, y - half, half * 2, half * 2, 0, 0, SIDE, SIDE);
    size.value = Math.round(zoom * 100);
  };
  const zoomTo = (value) => { zoom = Math.min(MOST, Math.max(1, value)); draw(); };
  const move = (dx, dy) => { const s = scale(); x -= dx / s; y -= dy / s; draw(); };   // in canvas pixels

  const empty = () => { photo = null; crop.hidden = save.hidden = true; say(""); $("photo-file").value = $("photo-camera").value = ""; };
  const open = async (file) => {
    if (!file) return;
    say("");
    try {
      const whole = await createImageBitmap(file);    // turned the right way, as the camera says
      if (Math.min(whole.width, whole.height) < 96) { whole.close(); say("This photo is too small. Choose a bigger one."); return; }
      // A big photo is made smaller once, so moving it is smooth on a phone.
      const less = Math.min(1, (SIDE * MOST) / Math.min(whole.width, whole.height));
      const copy = Object.assign(document.createElement("canvas"), { width: Math.round(whole.width * less), height: Math.round(whole.height * less) });
      const brush = copy.getContext("2d");
      brush.imageSmoothingQuality = "high";
      brush.drawImage(whole, 0, 0, copy.width, copy.height);
      whole.close();
      photo = copy;
      zoom = 1;
      x = copy.width / 2;
      y = copy.height / 2;
      crop.hidden = save.hidden = false;
      draw();
      canvas.focus({ preventScroll: true });
      save.scrollIntoView({ block: "nearest" });
    } catch { say("We could not read this photo. Choose a JPG or PNG photo."); }
  };
  for (const id of ["photo-file", "photo-camera"]) $(id).addEventListener("change", (event) => open(event.target.files[0]));

  // Mouse and fingers: one moves, two make it bigger or smaller
  const fingers = new Map();
  const apart = () => { const [a, b] = [...fingers.values()]; return Math.hypot(a.x - b.x, a.y - b.y); };
  canvas.addEventListener("pointerdown", (event) => { canvas.setPointerCapture(event.pointerId); fingers.set(event.pointerId, { x: event.clientX, y: event.clientY }); });
  canvas.addEventListener("pointermove", (event) => {
    const was = fingers.get(event.pointerId);
    if (!was || !photo) return;
    const before = fingers.size === 2 ? apart() : 0, ratio = SIDE / canvas.clientWidth;
    fingers.set(event.pointerId, { x: event.clientX, y: event.clientY });
    move(((event.clientX - was.x) * ratio) / fingers.size, ((event.clientY - was.y) * ratio) / fingers.size);
    if (before > 0) zoomTo((zoom * apart()) / before);
  });
  for (const end of ["pointerup", "pointercancel"]) canvas.addEventListener(end, (event) => fingers.delete(event.pointerId));
  canvas.addEventListener("wheel", (event) => { event.preventDefault(); zoomTo(zoom * (event.deltaY < 0 ? 1.08 : 1 / 1.08)); }, { passive: false });
  size.addEventListener("input", () => zoomTo(size.value / 100));
  canvas.addEventListener("keydown", (event) => {
    const step = event.shiftKey ? 40 : 10, keys = { ArrowLeft: [step, 0], ArrowRight: [-step, 0], ArrowUp: [0, step], ArrowDown: [0, -step] };
    if (keys[event.key]) move(...keys[event.key]);
    else if (event.key === "+" || event.key === "=") zoomTo(zoom + 0.1);
    else if (event.key === "-") zoomTo(zoom - 0.1);
    else return;
    event.preventDefault();
  });

  const square = (side) => new Promise((resolve) => {
    if (side === SIDE) { canvas.toBlob(resolve, "image/jpeg", 0.86); return; }
    const small = Object.assign(document.createElement("canvas"), { width: side, height: side }), brush = small.getContext("2d");
    brush.imageSmoothingQuality = "high";
    brush.drawImage(canvas, 0, 0, side, side);
    small.toBlob(resolve, "image/jpeg", 0.86);
  });
  save.addEventListener("click", async () => {
    say("");
    const data = new FormData();
    data.set("small", await square(96), "small.jpg");
    data.set("large", await square(SIDE), "large.jpg");
    const saved = await post("/account/photo", data, { quiet: true });
    if (saved.ok) reload("Your photo is saved."); else say(saved.error);
  });

  $("photo-open").addEventListener("click", () => { empty(); box.showModal(); });
  $("photo-close").addEventListener("click", () => box.close());
  $("photo-remove")?.addEventListener("click", async () => {
    if (await ask({ title: "Remove your photo?", text: "Your initials show again.", yes: "Remove photo", danger: true, work: () => post("/account/remove-photo") })) reload("Your photo is removed.");
  });
})();
