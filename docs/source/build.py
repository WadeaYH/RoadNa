"""Builds the two documents in docs from this folder:  python docs\\source\\build.py
Add "slides" to build only the presentation and leave the PDF as it is.

RoadNa-presentation.html  everything (font, pictures, script) inside one file, so it opens offline
RoadNa-documentation.pdf  printed by Microsoft Edge from documentation.html
Needs only Python and Edge. No packages.
"""
import base64
import re
import subprocess
import sys
import tempfile
from pathlib import Path

SOURCE = Path(__file__).resolve().parent
OUT = SOURCE.parent
EDGE = Path(r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe")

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
    (OUT / "RoadNa-presentation.html").write_text(fill("presentation.html"), encoding="utf-8")

    if "slides" in sys.argv:
        print("RoadNa-presentation.html built")
        return

    with tempfile.TemporaryDirectory() as work:
        page = Path(work) / "documentation.html"
        page.write_text(fill("documentation.html"), encoding="utf-8")
        pdf = OUT / "RoadNa-documentation.pdf"
        subprocess.run([str(EDGE), "--headless=new", "--disable-gpu", "--no-pdf-header-footer", f"--user-data-dir={Path(work) / 'edge'}",
                        f"--print-to-pdf={pdf}", page.as_uri()], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)

    for file in (OUT / "RoadNa-presentation.html", OUT / "RoadNa-documentation.pdf"):
        print(f"{file.name}: {file.stat().st_size // 1024} KB")


if __name__ == "__main__":
    main()
