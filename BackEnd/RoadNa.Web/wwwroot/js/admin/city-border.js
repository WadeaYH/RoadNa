// Step 2 of opening a city: its border and areas on the map. A border is an outline, a drawn line or a file; nothing counts
// before "Save", and the server reads and checks every border and every place again.
(() => {
  "use strict";
  const data = JSON.parse(document.getElementById("setup-data").textContent);
  const base = "/admin/municipalities", $ = (selector) => document.querySelector(selector);
  const box = $("#setup-map"), error = $("[data-error]"), draft = $("[data-draft]"), areaForm = $("[data-area]"), tools = $("[data-tools]"), outline = $("[data-outline]");
  const L = window.L, map = window.RoadNaMap?.create(box, data.known ? { center: data.center.split(",").map(Number), zoom: 11, wheel: false } : { center: [31.2, 36.4], zoom: 7, wheel: false });
  const say = (text) => { error.textContent = text || ""; error.hidden = !text; if (text) error.scrollIntoView({ block: "nearest" }); };
  const send = async (url, body, done) => {
    say("");
    const result = await RoadNa.post(url, body, { quiet: true });
    if (result.ok) RoadNa.reload(done); else say(result.error);
    return result;
  };
  if (map) window.RoadNaMap.zoom?.(map);

  // ---------- What is saved ----------
  const line = (shape, extra = "") => L.geoJSON(shape, { style: { className: `border-line ${extra}` }, interactive: false }).addTo(map);
  const fit = (layer) => map.fitBounds(layer.getBounds(), { padding: [18, 18], animate: false });
  const saved = map && data.border ? line(data.border) : null;
  if (saved) fit(saved);
  if (map) for (const area of data.areas)
    L.marker([area.lat, area.lng], { interactive: false, keyboard: false, icon: L.divIcon({ className: "", iconSize: [0, 0],
      html: `<div class="area-spot"><i class="rn-dot rn-dot--${area.inside ? "teal" : "amber"}"></i><span>${RoadNa.esc(area.name)}</span></div>` }) }).addTo(map);

  // Many areas lie close together: their names show from close by, the dots always. The list under the map has every name.
  const names = () => box.classList.toggle("is-far", data.areas.length > 1 && map.getZoom() < 12);
  if (map) { map.on("zoomend", names); names(); }

  // ---------- A new border, not saved yet ----------
  let mode = "", corners = [], shape = null, preview = null;
  const text = (words) => { $("[data-draft-text]").textContent = words; };
  const clear = () => { corners.forEach((c) => c.remove()); corners = []; preview?.remove(); preview = null; shape = null; };
  const stop = () => {
    clear();
    mode = "";
    box.classList.remove("is-picking");
    draft.hidden = areaForm.hidden = true;
    tools.hidden = outline.hidden = false;
    $("[data-add]").hidden = false;
    saved?.setStyle({ opacity: 1 });
    saved?.eachLayer((l) => l._path?.classList.remove("border-line--old"));
    say("");
  };
  const begin = (which) => {
    stop();
    mode = which;
    tools.hidden = outline.hidden = which !== "area";
    draft.hidden = which === "area";
    $("[data-add]").hidden = true;
    if (which !== "area") saved?.eachLayer((l) => l._path?.classList.add("border-line--old"));
    box.classList.toggle("is-picking", which !== "file");
    $("[data-undo]").hidden = which !== "draw";
    $("[data-draft-from]").hidden = which !== "file";
  };
  const redraw = () => {
    preview?.remove();
    const points = corners.map((c) => c.getLatLng());
    preview = points.length > 1 ? L.polygon(points, { className: "border-line", interactive: false }).addTo(map) : null;
    text(points.length < 3 ? "Click the corners of the border on the map, one after the other." : `${points.length} corners. Drag one to move it, then save.`);
  };
  const corner = (at) => {
    const mark = L.marker(at, { draggable: true, keyboard: false, icon: L.divIcon({ className: "corner", iconSize: [18, 18] }) }).addTo(map);
    mark.on("drag", redraw);
    corners.push(mark);
    say("");
    redraw();
  };
  $("[data-draw]").addEventListener("click", () => { if (!map) return; begin("draw"); redraw(); });
  $("[data-undo]").addEventListener("click", () => { corners.pop()?.remove(); redraw(); });
  $("[data-cancel]").addEventListener("click", stop);

  const file = $("[data-file]");
  $("[data-upload]").addEventListener("click", () => file.click());
  file.addEventListener("change", async () => {
    const picked = file.files[0];
    file.value = "";
    if (!picked) return;
    begin("file");
    if (picked.size > 3_000_000) { stop(); say("This file is too big. A border file can be up to 3 MB."); return; }
    try {
      shape = await picked.text();
      preview = line(JSON.parse(shape));
      fit(preview);
      text(`This is the border in ${picked.name}.`);
      $("#border-from").focus();
    } catch { stop(); say("This is not a GeoJSON border. Use a file with one area (Polygon or MultiPolygon)."); }
  });

  // An open city: say what a new border changes before it is saved.
  const save = async (body) => {
    say("");
    const work = () => RoadNa.post(`${base}/border/${data.city}`, body, { quiet: true });
    if (!data.live || !data.border) return send(`${base}/border/${data.city}`, body, "Border saved.");
    const done = await RoadNa.ask({
      title: `Change the border of ${data.name}?`,
      points: ["New reports are accepted only inside the new border.", "Reports that are already there stay, also outside it."],
      yes: "Save border",
      work,
    });
    if (done) RoadNa.reload("Border saved.");
    return done;
  };
  draft.addEventListener("submit", (event) => {
    event.preventDefault();
    if (mode === "file") {
      const from = $("#border-from").value.trim();
      if (!from) { say("Write where this file comes from."); $("#border-from").focus(); return; }
      save({ geoJson: shape, from });
      return;
    }
    if (corners.length < 3) { say("A border needs at least 3 corners."); return; }
    const ring = corners.map((c) => { const at = c.getLatLng(); return [Number(at.lng.toFixed(6)), Number(at.lat.toFixed(6))]; });
    save({ geoJson: JSON.stringify({ type: "Polygon", coordinates: [[...ring, ring[0]]] }) });
  });
  outline.addEventListener("submit", (event) => { event.preventDefault(); save({ outline: outline.elements.outline.value }); });

  // ---------- Areas ----------
  let spot = null;
  const put = (at) => {
    say("");
    spot?.remove();
    spot = L.marker(at, { draggable: true, keyboard: false, icon: L.divIcon({ className: "corner", iconSize: [18, 18] }) }).addTo(map);
    $("[data-area-text]").textContent = "Its place is marked. Drag it to move it, then save.";
  };
  const stopArea = () => { spot?.remove(); spot = null; areaForm.reset(); $("[data-area-text]").textContent = "Now click its place on the map."; stop(); };
  $("[data-add]").addEventListener("click", () => {
    if (!map) return;
    begin("area");
    areaForm.hidden = false;
    $("#area-name").focus();
  });
  $("[data-middle]").addEventListener("click", () => put(map.getCenter()));
  $("[data-area-cancel]").addEventListener("click", stopArea);
  areaForm.addEventListener("submit", (event) => {
    event.preventDefault();
    const name = $("#area-name").value.trim();
    if (!name) { say("Write the name of the area."); $("#area-name").focus(); return; }
    if (!spot) { say("Click its place on the map first."); return; }
    const at = spot.getLatLng();
    send(`${base}/add-area/${data.city}`, { name, lat: at.lat.toFixed(6), lng: at.lng.toFixed(6) }, `${name} was added.`);
  });
  document.querySelector(".areas").addEventListener("click", (event) => {
    const remove = event.target.closest("[data-remove]");
    if (remove) send(`${base}/remove-area/${data.city}`, { areaId: remove.dataset.remove }, `${remove.dataset.label} was removed.`);
  });

  map?.on("click", (event) => { if (mode === "draw") corner(event.latlng); else if (mode === "area") put(event.latlng); });
})();
