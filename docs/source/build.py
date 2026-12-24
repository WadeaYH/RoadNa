"""Builds docs\\RoadNa-presentation.html from presentation.html:  python docs\\source\\build.py
Everything (font, pictures, film, script) goes inside the one file, so it opens offline. Needs only Python.
The project documentation is made by report.py.
"""
import base64
import re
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


def main() -> None:
    out = OUT / "RoadNa-presentation.html"
    out.write_text(fill("presentation.html"), encoding="utf-8")
    print(f"{out.name}: {out.stat().st_size // 1024} KB")


if __name__ == "__main__":
    main()
