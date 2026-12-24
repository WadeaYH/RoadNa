"""Fills the academy's project documentation template with RoadNa JO:  python docs\\source\\report.py

RoadNa-documentation.docx  the template's own file, styles, headings and tables, filled in
Needs only Python and Edge (for the diagrams). Then open it in Word: click the contents page, press F9, and save a PDF.
It does not write over an existing file, because that file may have your own words in it. Add "overwrite" to do that.
[[text]] marks something only the owner can fill in; it is yellow in the document.
"""
import re, struct, subprocess, sys, tempfile, zipfile
from html import escape
from pathlib import Path

SOURCE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0, str(SOURCE))
import report_diagrams  # noqa: E402

OUT = SOURCE.parent / "RoadNa-documentation.docx"
WIDTH = 9994          # text width of the template, in twentieths of a point
EMU = 635
NAVY, SOFT, GREY = "142B4A", "EEF4F8", "667085"

body, media, counts = [], [], {}
chapter = "0"


# ---- the template's own building blocks -------------------------------------------------------------
def run(text, bold=False, colour=None, size=None, italic=False):
    out = []
    for part in re.split(r"(\[\[.*?\]\]|\*\*.*?\*\*)", text):
        if not part:
            continue
        blank, strong = part.startswith("[["), part.startswith("**")
        part = re.sub(r'"([^"]*)"', "\u201c\\1\u201d", part).replace("'", "\u2019")
        part = f"[{part[2:-2]}]" if blank else part[2:-2] if strong else part
        style = (("<w:b/>" if bold or strong else "") + ("<w:i/>" if italic else "") + (f'<w:color w:val="{colour}"/>' if colour else "")
                 + (f'<w:sz w:val="{size}"/>' if size else "") + ('<w:highlight w:val="yellow"/>' if blank else ""))
        out.append(f'<w:r>{f"<w:rPr>{style}</w:rPr>" if style else ""}<w:t xml:space="preserve">{escape(part, quote=False)}</w:t></w:r>')
    return "".join(out)


def para(content, style=None, props=""):
    inner = (f'<w:pStyle w:val="{style}"/>' if style else "") + props
    body.append(f'<w:p>{f"<w:pPr>{inner}</w:pPr>" if inner else ""}{content}</w:p>')


def page():
    para('<w:r><w:br w:type="page"/></w:r>')


def h1(text):
    global chapter
    chapter = text.split(".")[0]
    para(run(text), "2", "<w:pageBreakBefore/>")


def h2(text): para(run(text), "3")
def p(text): para(run(text))
def label(name, text, keep=False): para(run(f"{name}:  ", bold=True, colour=NAVY) + run(text), None, "" if text and not keep else "<w:keepNext/>")


def bullets(*items):
    for item in items:
        para(run(item), "23")


def numbered(*items):
    for item in items:
        para(run(item), "29")


def number(kind):
    counts[(kind, chapter)] = counts.get((kind, chapter), 0) + 1
    return f"{kind} {chapter}.{counts[(kind, chapter)]}"


def caption(kind, title, why="", keep=False):
    para(run(f"{number(kind)}: {title}", bold=True, colour=NAVY, size=18) + (run(f"  {why}", colour=GREY, size=18) if why else ""), None, ("<w:keepNext/>" if keep else "") + '<w:spacing w:before="120" w:after="80"/>')


def table(title, why, widths, *rows):
    """The template's table: navy head, every second row tinted, 9 point text. The head repeats on a new page."""
    if title:
        caption("Table", title, why, keep=True)
    total = sum(widths); w = [round(WIDTH * x / total) for x in widths]; w[-1] += WIDTH - sum(w)
    border = "".join(f'<w:{s} w:val="single" w:color="A9B7C6" w:sz="4" w:space="0"/>' for s in ("top", "left", "bottom", "right", "insideH", "insideV"))
    together = len(rows) <= 9      # a short table never breaks over two pages
    out = [f'<w:tbl><w:tblPr><w:tblStyle w:val="35"/><w:tblW w:w="{WIDTH}" w:type="dxa"/><w:jc w:val="center"/><w:tblBorders>{border}</w:tblBorders><w:tblLayout w:type="fixed"/>'
           '<w:tblCellMar><w:top w:w="50" w:type="dxa"/><w:left w:w="108" w:type="dxa"/><w:bottom w:w="50" w:type="dxa"/><w:right w:w="108" w:type="dxa"/></w:tblCellMar></w:tblPr><w:tblGrid>'
           + "".join(f'<w:gridCol w:w="{x}"/>' for x in w) + "</w:tblGrid>"]
    for i, row in enumerate(rows):
        assert len(row) == len(w), row
        head = i == 0
        cells = []
        for x, text in zip(w, row):
            fill = NAVY if head else SOFT if i % 2 else None
            shade = f'<w:shd w:val="clear" w:color="auto" w:fill="{fill}"/>' if fill else ""
            lines = "".join(f'<w:p><w:pPr>{"<w:keepNext/>" if together and i < len(rows) - 1 else ""}<w:spacing w:after="20" w:line="240" w:lineRule="auto"/></w:pPr>' + run(line, bold=head, colour="FFFFFF" if head else None, size=18) + "</w:p>" for line in text.split("\n"))
            cells.append(f'<w:tc><w:tcPr><w:tcW w:w="{x}" w:type="dxa"/>{shade}<w:vAlign w:val="center"/></w:tcPr>{lines}</w:tc>')
        out.append(f'<w:tr><w:trPr><w:cantSplit/>{"<w:tblHeader/>" if head else ""}<w:jc w:val="center"/></w:trPr>{"".join(cells)}</w:tr>')
    body.append("".join(out) + "</w:tbl>")
    para("", None, '<w:spacing w:after="60"/>')


def pixels(path):
    data = path.read_bytes()
    if data[:4] == b"\x89PNG":
        return struct.unpack(">II", data[16:24])
    i = 2
    while True:
        marker, length = data[i + 1], struct.unpack(">H", data[i + 2:i + 4])[0]
        if 0xC0 <= marker <= 0xC3:
            h, w = struct.unpack(">HH", data[i + 5:i + 9])
            return w, h
        i += 2 + length


def picture(name, width, alt):
    path = SOURCE / name
    if path not in media:
        media.append(path)
    n = media.index(path) + 1
    w, h = pixels(path); cx = int(width * EMU); cy = int(cx * h / w)
    pid = len(re.findall("<wp:docPr", "".join(body))) + 100 + n * 1000
    return (f'<w:r><w:drawing><wp:inline distT="0" distB="0" distL="0" distR="0"><wp:extent cx="{cx}" cy="{cy}"/><wp:docPr id="{pid}" name="{path.stem}" descr="{escape(alt)}"/>'
            '<a:graphic xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main"><a:graphicData uri="http://schemas.openxmlformats.org/drawingml/2006/picture"><pic:pic xmlns:pic="http://schemas.openxmlformats.org/drawingml/2006/picture">'
            f'<pic:nvPicPr><pic:cNvPr id="{pid}" name="{path.name}"/><pic:cNvPicPr/></pic:nvPicPr><pic:blipFill><a:blip r:embed="rIdPic{n}"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill>'
            f'<pic:spPr><a:xfrm><a:off x="0" y="0"/><a:ext cx="{cx}" cy="{cy}"/></a:xfrm><a:prstGeom prst="rect"><a:avLst/></a:prstGeom><a:ln w="6350"><a:solidFill><a:srgbClr val="C9D3DE"/></a:solidFill></a:ln></pic:spPr></pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r>')


def figure(title, why, *pics):
    """One or more pictures side by side, then the figure's number, title and short explanation."""
    gap = '<w:r><w:t xml:space="preserve">   </w:t></w:r>'
    para(gap.join(picture(n, w, title) for n, w in pics), None, '<w:keepNext/><w:spacing w:before="100" w:after="40"/><w:jc w:val="center"/>')
    caption("Figure", title, why)


def contents():
    para('<w:r><w:fldChar w:fldCharType="begin"/></w:r><w:r><w:instrText xml:space="preserve"> TOC \\o "1-2" \\h \\z \\u </w:instrText></w:r><w:r><w:fldChar w:fldCharType="separate"/></w:r>'
         + run("Right-click here and choose Update field.") + '<w:r><w:fldChar w:fldCharType="end"/></w:r>')


# ---- putting the file together ------------------------------------------------------------------------
def draw_diagrams():
    folder = SOURCE / "diagrams"; folder.mkdir(exist_ok=True)
    edge = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as work:
        for name, draw in report_diagrams.ALL.items():
            art = draw(); height = int(re.search(r'height="(\d+)"', art)[1])
            page_file = Path(work) / f"{name}.html"; page_file.write_text(f'<meta charset="utf-8"><body style="margin:0">{art}', encoding="utf-8")
            subprocess.run([edge, "--headless=new", "--hide-scrollbars", "--force-device-scale-factor=2", f"--window-size=1000,{height}", f"--user-data-dir={work}\\edge", f"--screenshot={folder / (name + '.png')}", page_file.as_uri()],
                           check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)


FOOTER = ('<w:p><w:pPr><w:pBdr><w:top w:val="single" w:color="C9D3DE" w:sz="4" w:space="6"/></w:pBdr><w:tabs><w:tab w:val="right" w:pos="9994"/></w:tabs></w:pPr>'
          '<w:r><w:rPr><w:color w:val="667085"/><w:sz w:val="16"/></w:rPr><w:t>RoadNa JO, project documentation</w:t></w:r><w:r><w:tab/></w:r>'
          '<w:r><w:rPr><w:color w:val="667085"/><w:sz w:val="16"/></w:rPr><w:fldChar w:fldCharType="begin"/></w:r><w:r><w:rPr><w:color w:val="667085"/><w:sz w:val="16"/></w:rPr><w:instrText xml:space="preserve"> PAGE </w:instrText></w:r><w:r><w:rPr><w:color w:val="667085"/><w:sz w:val="16"/></w:rPr><w:fldChar w:fldCharType="end"/></w:r></w:p>')


def save():
    with zipfile.ZipFile(SOURCE / "report-template.docx") as template:
        files = {i.filename: template.read(i.filename) for i in template.infolist() if not i.is_dir()}
    doc = files["word/document.xml"].decode("utf-8")
    start = doc.index("<w:body>") + 8
    section = re.search(r"<w:sectPr>.*?</w:sectPr>", doc, re.S)[0]
    # The cover has no footer; every other page has the name and its number.
    section = re.sub(r'<w:footerReference r:id="rId[78]" w:type="(first|even)"/>', "", section).replace("<w:docGrid", "<w:titlePg/><w:docGrid")
    files["word/document.xml"] = (doc[:start] + "".join(body) + section + "</w:body></w:document>").encode("utf-8")
    files["word/footer1.xml"] = (re.match(r".*?<w:ftr[^>]*>", files["word/footer1.xml"].decode("utf-8"), re.S)[0] + FOOTER + "</w:ftr>").encode("utf-8")
    rels = files["word/_rels/document.xml.rels"].decode("utf-8")
    for n, path in enumerate(media, 1):
        files[f"word/media/roadna{n}{path.suffix}"] = path.read_bytes()
        rels = rels.replace("</Relationships>", f'<Relationship Id="rIdPic{n}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/image" Target="media/roadna{n}{path.suffix}"/></Relationships>')
    files["word/_rels/document.xml.rels"] = rels.encode("utf-8")
    types = files["[Content_Types].xml"].decode("utf-8")
    for ext, kind in (("png", "image/png"), ("jpg", "image/jpeg")):
        if f'Extension="{ext}"' not in types:
            types = types.replace("<Override", f'<Default Extension="{ext}" ContentType="{kind}"/><Override', 1)
    files["[Content_Types].xml"] = types.encode("utf-8")
    toc = "".join(f'<w:style w:type="paragraph" w:styleId="TOC{n}"><w:name w:val="toc {n}"/><w:basedOn w:val="1"/><w:next w:val="1"/><w:uiPriority w:val="39"/><w:unhideWhenUsed/><w:pPr><w:tabs><w:tab w:val="right" w:leader="dot" w:pos="{WIDTH}"/></w:tabs>'
                  f'<w:spacing w:before="{70 if n == 1 else 0}" w:after="14" w:line="240" w:lineRule="auto"/><w:ind w:left="{(n - 1) * 240}"/></w:pPr>{"<w:rPr><w:b/><w:color w:val=" + chr(34) + NAVY + chr(34) + "/></w:rPr>" if n == 1 else ""}</w:style>' for n in (1, 2))
    files["word/styles.xml"] = files["word/styles.xml"].decode("utf-8").replace("</w:styles>", toc + "</w:styles>").encode("utf-8")
    core = files["docProps/core.xml"].decode("utf-8")
    files["docProps/core.xml"] = re.sub(r"<dc:title>.*?</dc:title>|<dc:title/>", "<dc:title>RoadNa JO, project documentation</dc:title>", core).encode("utf-8")
    with zipfile.ZipFile(OUT, "w", zipfile.ZIP_DEFLATED) as out:
        for name in ["[Content_Types].xml"] + [n for n in files if n != "[Content_Types].xml"]:
            out.writestr(name, files[name])
    print(OUT.name, OUT.stat().st_size // 1024, "KB,", len(media), "pictures")


if __name__ == "__main__":
    if OUT.exists() and "overwrite" not in sys.argv:
        sys.exit(f"{OUT.name} is already there and may have your own changes. Add: overwrite")
    if "keep-diagrams" not in sys.argv:
        draw_diagrams()
    import report_text  # noqa: F401  (writes the pages through this module)
    report_text.write(sys.modules[__name__])
    save()
