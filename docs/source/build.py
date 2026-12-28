"""Builds docs\\RoadNa-presentation.html from presentation.html:  python docs\\source\\build.py
Everything (font, pictures, film, script) goes inside the one file, so it opens offline. Needs only Python.
The project documentation is made by report.py.
python docs\\source\\build.py page   writes presentation-page.html, the same slides for a web link: the pictures, font and film
stay beside it as files (images, inter-latin.woff2, glass.webp, film.webm), so the first slide opens without waiting for the film.
"""
import base64
import re
import sys
from pathlib import Path

SOURCE = Path(__file__).resolve().parent
OUT = SOURCE.parent

# The road R from the site's _LogoMark.cshtml, then "oadNa" and a small JO.
ROAD = "M15 55V18Q15 9 24 9H36A13.5 13.5 0 0 1 36 36H27Q23 36 25.5 39L40 55"
LOGO = ('<svg viewBox="2 0 52 64" aria-hidden="true"><g fill="none" stroke-linecap="round" stroke-linejoin="round">'
        f'<path d="{ROAD}" stroke="currentColor" stroke-width="12"/>'
        f'<path d="{ROAD}" stroke="#f2a541" stroke-width="1.9" stroke-dasharray="5 4.5"/></g></svg>oadNa<sup>JO</sup>')


def data_uri(path: Path, kind: str) -> str:
    return f"data:{kind};base64," + base64.b64encode(path.read_bytes()).decode("ascii")


def fill(template: str) -> str:
    text = (SOURCE / template).read_text(encoding="utf-8")
    text = text.replace("{{font}}", data_uri(SOURCE / "inter-latin.woff2", "font/woff2")).replace("{{logo}}", LOGO)
    if "{{glass}}" in text:
        text = text.replace("{{glass}}", data_uri(SOURCE / "glass.webp", "image/webp"))
    if "{{film}}" in text:
        text = text.replace("{{film}}", base64.b64encode((SOURCE / "film.webm").read_bytes()).decode("ascii"))
    return re.sub(r"\{\{img:([a-z-]+)\}\}", lambda m: data_uri(SOURCE / "images" / f"{m[1]}.jpg", "image/jpeg"), text)


PAGE_FILM = """
  // The film comes after the slides: the first words show at once, and the film starts when it is here.
  let filmReady = false;
  async function loadFilm() {
    try {
      const answer = await fetch("film.webm"); if (!answer.ok) throw new Error(answer.status);
      const reader = answer.body.getReader(), parts = []; let got = 0;
      for (;;) { const { done, value } = await reader.read(); if (done) break; parts.push(value); got += value.length; $("wait").textContent = `Film ${Math.min(99, Math.round(got / FILM_SIZE * 100))}%`; }
      film.src = URL.createObjectURL(new Blob(parts, { type: "video/webm" }));
    } catch { film.src = "film.webm"; }
  }
  film.addEventListener("loadeddata", () => { filmReady = true; $("wait").textContent = ""; if (slides[at].dataset.film) go(at, step, true); }, { once: true });
  // In a tab that is not in view the frames stop, so the film also checks its own clock.
  film.addEventListener("timeupdate", () => { if (film.currentTime >= stopAt) film.pause(); });
  film.addEventListener("error", () => { $("wait").textContent = ""; }, { once: true });
"""


def page() -> str:
    """The slides for a web page: files beside it, and nothing that a page inside a frame may refuse."""
    text = (SOURCE / "presentation.html").read_text(encoding="utf-8")

    def swap(old: str, new: str) -> None:
        nonlocal text
        if old not in text:
            raise SystemExit(f"presentation.html changed, so page() needs a look: {old[:60]}")
        text = text.replace(old, new)

    swap("{{font}}", "inter-latin.woff2")
    swap("{{glass}}", "glass.webp")
    swap("{{logo}}", LOGO)
    text = re.sub(r"\{\{img:([a-z-]+)\}\}", r"images/\1.jpg", text)
    # The page around the slides sets data-theme itself, so the looks use a name of their own.
    swap("data-theme", "data-skin")
    swap("dataset.theme", "dataset.skin")
    swap("<title>RoadNa JO: presentation</title>", "<title>RoadNa JO: presentation</title>\n" + ABOUT)
    swap('<script type="text/plain" id="film-data">{{film}}</script>\n', "")
    swap('<span id="count"></span>', '<span id="wait"></span><span id="count"></span>')
    swap("#count { min-width", "#wait { opacity: .78; font-variant-numeric: tabular-nums; }\n  #count { min-width")
    # Claude puts its comment button in the bottom right corner.
    swap("nav { position: fixed; z-index: 5; left: 3rem; right: 3rem;", "nav { position: fixed; z-index: 5; left: 3rem; right: max(3rem, 76px);")
    start, end = text.index("  const bytes = Uint8Array"), text.index("  // Plays the film from one moment")
    text = text[:start] + PAGE_FILM.lstrip("\n").replace("FILM_SIZE", str((SOURCE / "film.webm").stat().st_size)) + "\n" + text[end:]
    swap("film.pause(); stopAt = to;", "film.pause(); stopAt = to; if (!filmReady) return;")
    swap('history.replaceState(null, "", `#${at + 1}`);', 'try { history.replaceState(null, "", `#${at + 1}`); } catch { /* the frame may refuse it */ }')
    swap("root.requestFullscreen();", "root.requestFullscreen().catch(() => {});")
    start = text.index('  film.addEventListener("loadeddata", () => go((parse')
    end = text.index("</script>", start)
    return text[:start] + "  go((parseInt(location.hash.slice(1), 10) || 1) - 1);\n  loadFilm();\n" + text[end:]


ABOUT = ('<meta name="claude:search" content="Animated slide presentation of RoadNa JO, a website where residents of Jordan\'s cities '
         "report street problems and the city fixes them. It has a short 3D city film, real screens, a before and after slider, the "
         'business model canvas and where the project stands. A click or the arrow keys move the slides. Also: pitch deck, slideshow.">')


def main() -> None:
    if sys.argv[1:] == ["page"]:
        out = SOURCE / "presentation-page.html"
        out.write_text(page(), encoding="utf-8")
        print(f"{out.name}: {out.stat().st_size // 1024} KB")
        return
    out = OUT / "RoadNa-presentation.html"
    out.write_text(fill("presentation.html"), encoding="utf-8")
    print(f"{out.name}: {out.stat().st_size // 1024} KB")


if __name__ == "__main__":
    main()
