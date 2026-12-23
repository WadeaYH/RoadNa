// The home page story: a short film of one day in the city. Scrolling moves the day, Play runs it, and the truck on the road can be dragged.
// The still pictures show first. The film loads after the page, and only when the story is on screen.
// Reduced motion or data saving: no film and no long scroll, only the five stills with the same buttons.
(() => {
  const root = document.getElementById("story");
  const track = window.RoadNaStoryTrack;
  if (!root || !track) return;

  const $ = (selector) => root.querySelector(selector);
  const $$ = (selector) => [...root.querySelectorAll(selector)];
  const stage = $(".film__stage"), scene = $("[data-scene]"), play = $("[data-play]"), drag = $("[data-drag]"), card = $("[data-card]");
  const stills = $$(".film__still"), chapters = $$(".film__chapter"), stops = $$("[data-stop]"), ticks = $$(".film__ticks li");
  const hole = $('[data-track="hole"]'), person = $('[data-track="person"]');

  const calm = matchMedia("(prefers-reduced-motion: reduce)").matches;
  const saving = navigator.connection?.saveData || matchMedia("(prefers-reduced-data: reduce)").matches;
  const still = calm || Boolean(saving);
  const tall = matchMedia("(max-width: 700px), (max-aspect-ratio: 4/5)");

  // Five stops on the road, and the moment of the film each one shows.
  const ROAD = [0, 0.25, 0.5, 0.75, 1], FILM = [0, 0.42, 0.53, 0.79, 1];
  const EDGES = [0.215, 0.43, 0.625, 0.88];                       // where one chapter becomes the next, on the road
  const CLOCK = [[0, 370], [0.2, 412], [0.34, 468], [0.43, 492], [0.52, 496], [0.56, 698], [0.63, 710], [0.72, 885], [0.8, 900], [0.88, 1000], [1, 1042]];
  const TICKS = [0.452, 0.47, 0.487, 0.515];
  const LENGTH = 25;                                             // seconds, when the film cannot play by itself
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

  let film = null;                                                // the <video>, once it can be shown
  let at = 0, shown = -1, playing = false, visible = false, frame = 0, last = 0;

  // ---- drawing one moment ----
  const text = (el, value) => { if (el.textContent !== value) el.textContent = value; };
  function draw(x) {
    if (Math.abs(x - shown) < 0.0002) return;
    shown = x;
    const time = map(x, ROAD, FILM);
    const rows = tall.matches ? track.tall : track.wide;
    const step = time * (rows.length - 1), i = Math.min(rows.length - 2, Math.floor(step));
    const [p, hx, hy, px, py] = rows[i].map((v, k) => v + (rows[i + 1][k] - v) * (step - i));
    const chapter = EDGES.filter((edge) => x >= edge).length;
    const fixed = p >= 0.718, crew = x >= EDGES[2];
    const clock = clockAt(p);

    if (film) seek(time);
    stage.dataset.chapter = chapter;
    stills.forEach((el, k) => el.classList.toggle("is-on", k === chapter));
    chapters.forEach((el, k) => { el.classList.toggle("is-on", k === chapter); el.inert = k !== chapter; });
    stops.forEach((el, k) => { el.classList.toggle("is-done", x >= ROAD[k] - 0.01); el.toggleAttribute("aria-current", k === chapter); });
    stage.style.setProperty("--at", x.toFixed(4));
    text($("[data-clock]"), clock);

    // The two tags follow the pothole and the person in the film. The stills are other moments, so they show no tags.
    const cars = p < 0.35 ? 0 : p < 0.382 ? 1 : p < 0.404 ? 2 : 3;
    text($("[data-cars]"), fixed ? `Fixed at ${clockAt(0.72)}` : `${cars} ${cars === 1 ? "car" : "cars"} waiting`);
    hole.classList.toggle("is-fixed", fixed);
    const photo = p > 0.432 && p < 0.508;
    // On a phone the two tags would cover each other, so the photo tag goes first.
    place(hole, hx, hy, Boolean(film) && (fixed ? x < EDGES[3] : cars > 0 && p < 0.7) && !(photo && tall.matches));
    place(person, px, py, Boolean(film) && photo);

    card.classList.toggle("is-on", x >= EDGES[1] + 0.02 && x < EDGES[3]);
    card.dataset.step = fixed ? "fixed" : crew ? "crew" : "sent";
    text($("[data-status]"), fixed ? "Fixed" : crew ? "In progress" : "Received");
    text($("[data-crew]"), fixed ? "The street is open again" : "A crew is working on it");
    ticks.forEach((el, k) => el.classList.toggle("is-on", p >= TICKS[k] || !film));

    drag.value = Math.round(x * 1000);
    drag.setAttribute("aria-valuetext", `${clock}, ${names[chapter]}`);
  }
  function place(el, x, y, on) {
    el.classList.toggle("is-on", on);
    if (on) { el.style.setProperty("--x", x.toFixed(2)); el.style.setProperty("--y", y.toFixed(2)); }
  }

  // ---- the film ----
  let wanted = 0;
  function seek(time) {
    wanted = time * (film.duration - 0.05);
    if (!film.paused || film.seeking || Math.abs(film.currentTime - wanted) < 0.02) return;
    film.currentTime = wanted;
  }
  async function loadFilm() {
    const video = document.createElement("video");
    const type = video.canPlayType('video/mp4; codecs="avc1.640028"') ? "mp4" : "webm";
    // The whole file first: moving back and forth is only smooth when nothing has to be fetched on the way.
    const answer = await fetch(`/images/public/story/${tall.matches ? "phone" : "computer"}.${type}`);
    if (!answer.ok) return;
    video.muted = true; video.playsInline = true; video.preload = "auto"; video.tabIndex = -1; video.playbackRate = 0.8; video.defaultPlaybackRate = 0.8;
    video.className = "film__video";
    video.addEventListener("seeked", () => { if (film && film.paused && Math.abs(film.currentTime - wanted) > 0.02) film.currentTime = wanted; });
    video.addEventListener("loadeddata", () => {
      video.currentTime = map(at, ROAD, FILM) * (video.duration - 0.05);
      video.addEventListener("seeked", () => { film = video; shown = -1; draw(at); video.classList.add("is-on"); }, { once: true });
      if (video.currentTime === 0) { film = video; shown = -1; draw(at); video.classList.add("is-on"); }
    }, { once: true });
    video.src = URL.createObjectURL(await answer.blob());
    scene.append(video);
  }

  // ---- moving: the scroll position is the time of the story ----
  const range = () => root.offsetHeight - stage.offsetHeight;
  const goal = () => clamp(-root.getBoundingClientRect().top / Math.max(1, range()));
  function go(x) {
    if (still) { at = x; draw(at); label(); return; }
    scrollTo({ top: root.getBoundingClientRect().top + scrollY + x * range(), behavior: "instant" });
  }

  function tick(now) {
    const gone = Math.min(0.1, (now - last) / 1000);
    last = now;
    if (playing) {
      const time = map(at, ROAD, FILM);
      const next = film && !film.paused ? film.currentTime / (film.duration - 0.05) : time + gone / LENGTH;
      at = map(clamp(next), FILM, ROAD);
      go(at);
      if (at >= 0.999) stop();
    } else {
      const to = goal();
      at += (to - at) * (1 - Math.pow(0.002, gone));              // a soft follow, so a mouse wheel does not jump
      if (Math.abs(to - at) < 0.0004) at = to;
    }
    draw(at);
    frame = visible ? requestAnimationFrame(tick) : 0;
  }

  function label() {
    const verb = still ? "Next part of the story" : playing ? "Pause the story" : "Play the story";
    play.setAttribute("aria-label", verb);
    play.classList.toggle("is-playing", playing);
  }
  async function start() {
    if (at > 0.98) { go(0); at = 0; }
    playing = true;
    label();
    if (!film) return;
    film.currentTime = map(at, ROAD, FILM) * (film.duration - 0.05);
    try { await film.play(); } catch { /* the timer moves the story instead */ }
  }
  function stop() {
    if (!playing) return;
    playing = false;
    film?.pause();
    label();
  }

  play.addEventListener("click", () => {
    if (still) { go(ROAD[(Number(stage.dataset.chapter) + 1) % ROAD.length]); return; }
    playing ? stop() : start();
  });
  drag.addEventListener("input", () => { stop(); go(Number(drag.value) / 1000); });
  stops.forEach((el, k) => el.addEventListener("click", () => { stop(); go(ROAD[k]); }));
  // The reader's own scroll always wins over Play.
  if (!still) {
    for (const kind of ["wheel", "touchmove"]) addEventListener(kind, stop, { passive: true });
    addEventListener("keydown", (e) => { if (["ArrowDown", "ArrowUp", "PageDown", "PageUp", "Home", "End"].includes(e.key) && e.target !== drag) stop(); });
  }
  tall.addEventListener("change", () => { shown = -1; });

  // ---- start ----
  label();
  root.classList.add(still ? "is-still" : "is-live");
  // The story became taller: a link such as /public/landing#faq must still land on its part.
  if (!still && location.hash.length > 1) document.getElementById(location.hash.slice(1))?.scrollIntoView({ behavior: "instant" });
  if (still) { draw(0); return; }

  let asked = false;
  new IntersectionObserver(([entry]) => {
    visible = entry.isIntersecting;
    if (!visible) { stop(); return; }
    if (!frame) { last = performance.now(); at = goal(); frame = requestAnimationFrame(tick); }
    if (asked) return;
    asked = true;
    const load = () => loadFilm().catch(() => { /* the stills stay */ });
    document.readyState === "complete" ? load() : addEventListener("load", load, { once: true });
  }).observe(root);
})();
