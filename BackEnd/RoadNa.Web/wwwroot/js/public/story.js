// The home page story: a short, silent film of one day in the city. It plays by itself, rests a moment on its last picture,
// fades back to the morning and plays again, until the reader pauses it.
// The first picture is in the page. The film is added after the page has loaded, starts while it plays, and pauses while it is off the screen.
// The words, the clock, the tags and the truck follow the time of the film. The stops and the truck move to another moment.
// When a phone is turned, the film made for the new shape takes over at the same moment.
// Reduced motion or data saving, or a film that cannot load: only the five still pictures, with the same stops.
(() => {
  const root = document.getElementById("story");
  const track = window.RoadNaStoryTrack;
  if (!root || !track) return;

  const $ = (selector) => root.querySelector(selector);
  const $$ = (selector) => [...root.querySelectorAll(selector)];
  const stage = $(".film__stage"), scene = $("[data-scene]"), button = $("[data-play]"), drag = $("[data-drag]"), card = $("[data-card]");
  const stills = $$(".film__still"), chapters = $$(".film__chapter"), stops = $$("[data-stop]"), ticks = $$(".film__ticks li");
  const road = $(".film__road"), places = $(".film__places");
  const hole = $('[data-track="hole"]'), person = $('[data-track="person"]');

  const calm = matchMedia("(prefers-reduced-motion: reduce)").matches;
  const saving = navigator.connection?.saveData || matchMedia("(prefers-reduced-data: reduce)").matches;
  const tall = matchMedia("(max-width: 700px), (max-aspect-ratio: 4/5)");

  // Five stops on the road, and the moment of the film each one shows.
  const ROAD = [0, 0.25, 0.5, 0.75, 1], FILM = [0, 0.42, 0.53, 0.79, 1];
  const EDGES = [0.167, 0.43, 0.625, 0.88];                       // where one chapter becomes the next, on the road
  const CLOCK = [[0, 370], [0.2, 412], [0.34, 468], [0.43, 492], [0.52, 496], [0.56, 698], [0.63, 710], [0.72, 885], [0.8, 900], [0.88, 1000], [1, 1042]];
  const TICKS = [0.452, 0.47, 0.487, 0.515];
  const names = stops.map((stop) => stop.textContent.trim());

  const clamp = (v, a = 0, b = 1) => Math.min(b, Math.max(a, v));
  const map = (v, from, to) => {
    let i = 0;
    while (i < from.length - 2 && v > from[i + 1]) i += 1;
    return to[i] + (to[i + 1] - to[i]) * clamp((v - from[i]) / (from[i + 1] - from[i]));
  };
  const clockAt = (p) => {
    const minutes = Math.round(map(p, CLOCK.map((c) => c[0]), CLOCK.map((c) => c[1])) / 2) * 2;
    const hour = Math.floor(minutes / 60);
    return `${hour % 12 || 12}:${String(minutes % 60).padStart(2, "0")} ${hour < 12 ? "am" : "pm"}`;
  };

  let still = calm || Boolean(saving);                           // pictures only
  let film = null;                                               // the <video> that is shown, once it can be
  let coming = null;                                             // the <video> that is loading, until it can take over
  let at = 0;                                                    // the place on the road, 0 to 1
  let playing = !still;                                          // it plays by itself, unless the reader pauses it first
  let visible = false, started = false, frame = 0;
  let resting = 0;                                               // the timer of the rest between the end and the next morning
  const REST = 3500;

  // ---- drawing one moment ----
  const text = (el, value) => { if (el.textContent !== value) el.textContent = value; };
  function draw(x) {
    at = x;
    const rows = tall.matches ? track.tall : track.wide;
    const step = map(x, ROAD, FILM) * (rows.length - 1), i = Math.min(rows.length - 2, Math.floor(step));
    const [p, hx, hy, px, py] = rows[i].map((v, k) => v + (rows[i + 1][k] - v) * (step - i));
    const chapter = EDGES.filter((edge) => x >= edge).length;
    const fixed = p >= 0.718, crew = x >= EDGES[2];
    const clock = clockAt(p);

    if (!film) showStill(chapter);
    stage.dataset.chapter = chapter;
    chapters.forEach((el, k) => { el.classList.toggle("is-on", k === chapter); el.inert = k !== chapter; });
    stops.forEach((el, k) => {
      el.classList.toggle("is-done", x >= ROAD[k] - 0.01);
      if (k === chapter) el.setAttribute("aria-current", "step"); else el.removeAttribute("aria-current");
    });
    stage.style.setProperty("--at", x.toFixed(4));
    text($("[data-clock]"), clock);

    // The two tags follow the pothole and the person in the film. The stills are other moments, so they show no tags.
    const cars = p < 0.35 ? 0 : p < 0.382 ? 1 : p < 0.404 ? 2 : 3;
    text($("[data-cars]"), fixed ? `Fixed at ${clockAt(0.72)}` : `${cars} ${cars === 1 ? "car" : "cars"} waiting`);
    hole.classList.toggle("is-fixed", fixed);
    const photo = p > 0.432 && p < 0.508;
    // While a turned phone still shows the film of the other shape, the places do not fit it, so there are no tags.
    const fits = film?.dataset.shape === shape();
    // On a phone the two tags would cover each other, so the photo tag goes first.
    place(hole, hx, hy, fits && (fixed ? x < EDGES[3] : cars > 0 && p < 0.7) && !(photo && tall.matches));
    place(person, px, py, fits && photo);

    card.classList.toggle("is-on", x >= EDGES[1] + 0.02 && x < EDGES[3]);
    card.dataset.step = fixed ? "fixed" : crew ? "crew" : "sent";
    text($("[data-status]"), fixed ? "Fixed" : crew ? "In progress" : "Received");
    text($("[data-crew]"), fixed ? "The street is open again" : "A crew is working on it");
    ticks.forEach((el, k) => el.classList.toggle("is-on", p >= TICKS[k] || !film));

    drag.value = Math.round(x * 1000);
    drag.setAttribute("aria-valuetext", `${clock}, ${names[chapter]}`);
  }
  function place(el, x, y, on) {
    on = on && isFree(x, y);
    el.classList.toggle("is-on", on);
    if (on) { el.style.setProperty("--x", x.toFixed(2)); el.style.setProperty("--y", y.toFixed(2)); }
  }
  // A tag never lies over the words, the top bar or the controls at the bottom. x and y are percent of the picture; the tag is about 160 x 40, above that point.
  function isFree(x, y) {
    const picture = scene.getBoundingClientRect(), top = stage.getBoundingClientRect().top, words = chapters[stage.dataset.chapter].getBoundingClientRect();
    const left = picture.left + picture.width * x / 100 - 84, foot = picture.top + picture.height * y / 100 - 30;
    if (foot - 44 < top + 78 || foot > road.getBoundingClientRect().top - 32) return false;
    return left > words.right || foot < words.top - 6 || foot - 44 > words.bottom;
  }
  // A still is fetched when it is needed, and takes over only when it can be drawn.
  let wantedStill = 0;
  async function showStill(k) {
    if (wantedStill === k) return;
    wantedStill = k;
    stills[k].loading = "eager";
    await stills[k].decode().catch(() => { /* the picture before stays */ });
    if (wantedStill === k && stills[k].naturalWidth) stills.forEach((el, n) => el.classList.toggle("is-on", n === k));
  }

  // ---- the film ----
  const shape = () => (tall.matches ? "tall" : "wide");
  const end = (video = film) => video.duration - 0.05;
  let wanted = null;                                             // the moment to seek to, while the film is still seeking to another
  function seek(x) {
    if (!film) return;
    wanted = map(x, ROAD, FILM) * end();
    if (!film.seeking) { film.currentTime = wanted; wanted = null; }
  }
  function drop(video) { video.pause(); video.remove(); video.replaceChildren(); video.load(); }   // also stops a download that is still running
  // Loads the film for the shape of the screen, unless it is shown already.
  function loadFilm() {
    if (coming) { drop(coming); coming = null; run(); }                // turned back before it was ready: the shown film goes on
    if (still || film?.dataset.shape === shape()) return;
    const video = coming = document.createElement("video");
    video.dataset.shape = shape();
    video.muted = true; video.playsInline = true; video.preload = "auto"; video.tabIndex = -1;
    video.className = "film__video";
    // The size is chosen by the real pixels it covers, so it is never stretched on a sharp screen when a larger one exists.
    const large = scene.clientWidth * devicePixelRatio > 1920;
    const name = tall.matches ? "phone" : large ? "computer-large" : "computer";
    const [av1, avc] = name === "computer-large" ? ["av01.0.12M.08", "avc1.640033"] : name === "phone" ? ["av01.0.12M.08", "avc1.640032"] : ["av01.0.09M.08", "avc1.640032"];
    for (const [kind, codec] of [["webm", av1], ["mp4", avc]]) {
      const source = document.createElement("source");
      source.src = `${scene.dataset.scene}/${name}.${kind}`;
      source.type = `video/${kind}; codecs="${codec}"`;
      video.append(source);
    }
    video.lastElementChild.addEventListener("error", () => {
      if (video !== coming) return;
      coming = null;
      video.remove();
      if (!film) { still = true; playing = false; label(); }     // no film: the stills
    });
    video.addEventListener("seeked", () => { if (video === film && wanted !== null) { video.currentTime = wanted; wanted = null; } });
    video.addEventListener("ended", () => { if (video === film) { draw(1); if (playing) rest(); label(); } });
    video.addEventListener("loadeddata", () => {
      if (video !== coming) return;
      const ready = () => {
        if (video !== coming) return;
        const before = film;
        film = video; coming = null; wanted = null;
        video.classList.add("is-on");
        if (before) setTimeout(() => drop(before), 350);         // the new one fades in over it
        draw(at); run();
      };
      film?.pause();                                             // it waits at this moment, so nothing is skipped or shown twice
      if (at === 0) { ready(); return; }                         // its first picture is the one already shown
      video.addEventListener("seeked", ready, { once: true });
      video.currentTime = map(at, ROAD, FILM) * end(video);
    }, { once: true });
    scene.append(video);
  }
  function tick() {
    if (!film.seeking) draw(map(clamp(film.currentTime / end()), FILM, ROAD));
    frame = playing && visible && !resting ? requestAnimationFrame(tick) : 0;
  }
  // The end: the last picture stays a moment. While the reader is on one of its links it stays longer. Then the morning fades in.
  function rest(wait = REST) { clearTimeout(resting); resting = setTimeout(again, wait); }
  function stopRest() { clearTimeout(resting); resting = 0; }
  function again() {
    if (places.matches(":hover, :focus-within")) { rest(1000); return; }
    const video = film;
    showStill(0);
    video.classList.remove("is-on");                             // the first still lies under the film
    resting = setTimeout(() => {
      if (video !== film) { film.classList.add("is-on"); return stopRest(); }
      video.addEventListener("seeked", () => { video.classList.add("is-on"); stopRest(); run(); }, { once: true });
      go(0, true);
    }, 350);
  }
  // Makes the film do what it should do now: play while it is wanted and on the screen, else rest.
  function run() {
    label();
    if (!film) return;
    if (!playing || !visible) { film.pause(); return; }
    if (resting) return;                                         // the last picture stays until the rest is over
    if (!frame) frame = requestAnimationFrame(tick);
    film.play().catch((error) => { if (error.name === "NotAllowedError") { playing = false; label(); } });   // the browser wants a press first
  }

  // ---- the button, the stops and the truck ----
  function label() {
    const over = !still && !playing && at >= 0.999;
    button.setAttribute("aria-label", still ? "Next part of the story" : playing ? "Pause the story" : over ? "Watch the story again" : "Play the story");
    button.classList.toggle("is-playing", playing);
    button.classList.toggle("is-over", over);
  }
  function go(x, looping = false) { if (!looping) { stopRest(); film?.classList.add("is-on"); } draw(x); seek(x); label(); }

  button.addEventListener("click", () => {
    if (still) { go(ROAD[(Number(stage.dataset.chapter) + 1) % ROAD.length]); return; }
    playing = !playing;
    if (!playing) { stopRest(); film?.classList.add("is-on"); }
    if (playing && at >= 0.999) go(0);
    run();
  });
  stops.forEach((el, k) => el.addEventListener("click", () => {
    if (k === ROAD.length - 1) playing = false;                  // the last stop is the last picture
    go(ROAD[k]);
    run();
  }));
  let held = false;                                              // it was playing when the truck was taken
  drag.addEventListener("input", () => { held ||= playing; playing = false; run(); go(Number(drag.value) / 1000); });
  drag.addEventListener("change", () => { playing = held && at < 0.999; held = false; run(); });
  // ---- start ----
  draw(0);
  label();
  tall.addEventListener("change", () => { draw(at); if (started) loadFilm(); });
  if (still) return;
  const loaded = new Promise((done) => (document.readyState === "complete" ? done() : addEventListener("load", done, { once: true })));
  // The first visit starts with the RoadNa splash (js/splash.js). The film waits until it is gone.
  const uncovered = new Promise((done) => (document.documentElement.classList.contains("is-splash") ? addEventListener("roadna:splash-gone", done, { once: true }) : done()));
  let asked = false;
  new IntersectionObserver(([entry]) => {
    visible = entry.isIntersecting;
    if (visible && !asked) { asked = true; Promise.all([loaded, uncovered]).then(() => { started = true; loadFilm(); }); }
    run();
  }).observe(root);
})();
