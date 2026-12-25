"""Shared parts for the README graphics: colours, text as shapes, pictures, icons, small toy people and cars."""
import base64, math, re
from functools import lru_cache
from pathlib import Path
import uharfbuzz as hb
from fontTools.ttLib import TTFont
from io import BytesIO

HERE = Path(__file__).parent
ROOT = HERE.parents[2]
OUT = HERE.parent

THEMES = {
    "light": dict(name="light", bg="#E6ECEC", card="#FFFFFF", inset="#F1F5F5", ink="#12201F", muted="#536260", accent="#0E7C86",
                  on="#FFFFFF", line="#CBD7D6", green="#1E8E4E", tint="#CFE6E6", amber_tint="#FBE6C6", grass="#CDEBA2"),
    "dark": dict(name="dark", bg="#11191A", card="#1C2526", inset="#243031", ink="#F1F5F4", muted="#A9B6B6", accent="#4FD3CA",
                 on="#05211F", line="#344142", green="#6BD98B", tint="#17393B", amber_tint="#3B2F1C", grass="#4F6A4A"),
}
AMBER, TEAL, ROAD, PAINT = "#F2A541", "#0E7C86", "#2A3234", "#F1F5F4"
n = lambda v: f"{v:.1f}".rstrip("0").rstrip(".") if isinstance(v, float) else str(v)

# ---- text as shapes, so it looks the same on every computer without an outside font
_ttf = TTFont(ROOT / "docs/source/inter-latin.woff2"); _ttf.flavor = None
_buf = BytesIO(); _ttf.save(_buf); _face = hb.Face(_buf.getvalue())

@lru_cache(None)
def _font(weight):
    f = hb.Font(_face); f.set_variations({"wght": weight}); return f

def text(s, x, y, size, fill, weight=700, anchor="start", track=-0.015, extra=""):
    f = _font(weight); b = hb.Buffer(); b.add_str(s); b.guess_segment_properties(); hb.shape(f, b)
    k = size / _face.upem; pen, d = 0, []
    width = sum(p.x_advance for p in b.glyph_positions) * k + track * size * (len(s) - 1)
    x0 = x - (width / 2 if anchor == "middle" else width if anchor == "end" else 0)
    for info, pos in zip(b.glyph_infos, b.glyph_positions):
        ox = x0 + pen + pos.x_offset * k
        for c in f.get_glyph_shape(info.codepoint) if hasattr(f, "get_glyph_shape") else _shape(f, info.codepoint):
            d.append(c[0] + " ".join(n(round(v, 1)) for i in range(0, len(c[1]), 2) for v in (ox + c[1][i] * k, y - c[1][i + 1] * k)))
        pen += pos.x_advance * k + track * size
    return f'<path fill="{fill}" d="{"".join(d)}" {extra}/>'

def _shape(f, gid):
    out = []
    df = hb.DrawFuncs()
    df.set_move_to_func(lambda x, y, u: out.append(("M", (x, y))))
    df.set_line_to_func(lambda x, y, u: out.append(("L", (x, y))))
    df.set_quadratic_to_func(lambda a, b, x, y, u: out.append(("Q", (a, b, x, y))))
    df.set_cubic_to_func(lambda a, b, c, d, x, y, u: out.append(("C", (a, b, c, d, x, y))))
    df.set_close_path_func(lambda u: out.append(("Z", ())))
    f.draw_glyph(gid, df, None)
    return out

def width(s, size, weight=700, track=-0.015):
    b = hb.Buffer(); b.add_str(s); b.guess_segment_properties(); hb.shape(_font(weight), b)
    return sum(p.x_advance for p in b.glyph_positions) * size / _face.upem + track * size * (len(s) - 1)

# ---- pictures and icons
@lru_cache(None)
def data(name):
    return "data:image/webp;base64," + base64.b64encode((HERE / "art" / f"{name}.webp").read_bytes()).decode()

def picture(name, x, y, w, h, extra=""):
    return f'<image x="{n(x)}" y="{n(y)}" width="{n(w)}" height="{n(h)}" preserveAspectRatio="xMidYMid slice" href="{data(name)}" {extra}/>'

_icons = (ROOT / "BackEnd/RoadNa.Web/Views/Shared/_Icons.cshtml").read_text("utf8")

def icon(name, cx, cy, size, colour, broken=AMBER, back="#fff"):
    """One icon of the website, centred on a point."""
    m = re.search(rf'<symbol id="i-{re.escape(name)}" viewBox="([^"]+)">(.*?)</symbol>', _icons, re.S)
    _, _, w, h = map(float, m[1].split()); k = size / max(w, h)
    body = m[2].replace("var(--ri-broken, #F2A541)", broken).replace("var(--ri-back, #fff)", back)
    body = re.sub(r"var\(--[\w-]+(?:, *([^)]+))?\)", lambda v: v[1] or colour, body).replace("currentColor", colour)
    body = re.sub(r' class="[^"]*"', "", body)
    return f'<g transform="translate({n(cx - w * k / 2)} {n(cy - h * k / 2)}) scale({k:.3f})" fill="{colour}">{body}</g>'

TICK = lambda cx, cy, s, c, w=5: f'<path d="M{n(cx-s*.5)} {n(cy+s*.02)}l{n(s*.34)} {n(s*.34)} {n(s*.66)} {n(-s*.72)}" fill="none" stroke="{c}" stroke-width="{w}" stroke-linecap="round" stroke-linejoin="round"/>'
R_PATH = "M15 55V18Q15 9 24 9H36A13.5 13.5 0 0 1 36 36H27Q23 36 25.5 39L40 55"

def logo_r(x, y, k, colour, cls=""):
    return (f'<g transform="translate({x} {y}) scale({k})" fill="none" stroke-linecap="round" stroke-linejoin="round">'
            f'<path d="{R_PATH}" stroke="{colour}" stroke-width="12"/><path class="{cls}" d="{R_PATH}" stroke="{AMBER}" stroke-width="2.2" stroke-dasharray="5 4.5"/></g>')

def tile(x, y, s):
    """The app tile: the road R on teal."""
    k = s / 64
    return f'<g transform="translate({n(x)} {n(y)}) scale({k:.3f})"><rect width="64" height="64" rx="16" fill="{TEAL}"/>{logo_r(11.5, 11, .66, "#fff")}</g>'

# ---- the page around a drawing
def svg(w, h, label, css, body, defs=""):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w}" height="{h}" role="img" aria-label="{label}"><title>{label}</title>'
            f'<style>{re.sub(r"\s*\n\s*", "", css)}@media (prefers-reduced-motion:reduce){{*{{animation:none!important}}}}</style>'
            f'<defs><clipPath id="page"><rect width="{w}" height="{h}" rx="32"/></clipPath>{defs}</defs><g clip-path="url(#page)">{body}</g></svg>')

def keys(name, *steps):
    """keys("hop", (0, "transform:none"), ("4 9", "...")) gives one @keyframes rule."""
    rows = "".join(",".join(f"{p}%" for p in str(at).split()) + "{" + css + "}" for at, css in steps)
    return f"@keyframes {name}{{{rows}}}"

# ---- a path the cars drive on: how far along is each stop?
def lengths(points, stops):
    """points: a list of (x, y) along the road. Returns the percent of the way at the point nearest to each stop, in order."""
    acc = [0.0]
    for a, b in zip(points, points[1:]): acc.append(acc[-1] + math.dist(a, b))
    out, start = [], 0
    for s in stops:
        i = min(range(start, len(points)), key=lambda j: math.dist(points[j], s)); out.append(100 * acc[i] / acc[-1]); start = i
    return out

def quad(a, c, b, k=24):
    return [((1-t)**2*a[0]+2*(1-t)*t*c[0]+t*t*b[0], (1-t)**2*a[1]+2*(1-t)*t*c[1]+t*t*b[1]) for t in (i/k for i in range(k+1))]

def line(a, b, k=60):
    return [(a[0]+(b[0]-a[0])*i/k, a[1]+(b[1]-a[1])*i/k) for i in range(k+1)]

# ---- the patch truck, seen from above and from the side (both drive to the right)
def truck_top(k=1.0):
    return (f'<g transform="scale({k})"><rect x="-50" y="-21" width="104" height="46" rx="10" fill="#000" opacity=".28"/>'
            '<rect x="-52" y="-23" width="72" height="46" rx="7" fill="#4B585B"/><rect x="-46" y="-17" width="58" height="34" rx="6" fill="#D9862B"/><rect x="-41" y="-12.500" width="48" height="25" rx="5" fill="#F2A541"/>'
            '<rect x="16" y="-22" width="36" height="44" rx="9" fill="#F6F9F8"/><path d="M36 -17h6q5 0 5 5v24q0 5-5 5h-6q4-17 0-34z" fill="#17393B"/>'
            '<rect x="20" y="-13" width="9" height="26" rx="4" fill="#F2A541"/><rect class="beacon" x="20" y="-13" width="9" height="12" rx="4" fill="#FFF1D6"/>'
            '<rect x="50" y="-18" width="4" height="9" rx="2" fill="#FFE9B8"/><rect x="50" y="9" width="4" height="9" rx="2" fill="#FFE9B8"/></g>')

def wheel(x, y, r=11):
    return f'<circle cx="{x}" cy="{y}" r="{r}" fill="#161D1E"/><circle cx="{x}" cy="{y}" r="{r*.5:.1f}" fill="#DCE6E5"/>'

def truck_side(k=1.0):
    return (f'<g transform="scale({k})"><rect x="-62" y="-24" width="82" height="12" rx="4" fill="#4B585B"/><path d="M-58 -26l-6-22h74l6 22z" fill="#4B585B"/><path d="M-56 -50l6-9h46l8 9z" fill="#F2A541"/><rect x="-60" y="-38" width="72" height="6" fill="#F2A541"/>'
            '<path d="M20 -12v-38q0-6 6-6h16q5 0 7 5l8 18q2 4 2 8v13z" fill="#F6F9F8"/><path d="M29 -48h12q3 0 4 3l6 14H29z" fill="#17393B"/><rect class="beacon" x="26" y="-62" width="14" height="7" rx="3" fill="#F2A541"/>'
            f'<rect x="54" y="-22" width="6" height="6" rx="2" fill="#FFC95C"/>{wheel(-42, -10)}{wheel(40, -10)}</g>')

def car_side(colour, k=1.0, taxi=False):
    return (f'<g transform="scale({k})"><path d="M-46 -12v-12q0-6 7-7l12-2 10-14q3-4 8-4h22q5 0 8 4l11 15 10 3q6 2 6 8v9z" fill="{colour}"/><path d="M-20 -33l8-11q2-2 5-2h4v13zM2 -33v-13h9q3 0 5 2l8 11z" fill="#17393B"/>'
            + ('<rect x="-6" y="-59" width="16" height="8" rx="3" fill="#FFF6E2"/>' if taxi else "") + f'<rect x="42" y="-24" width="6" height="5" rx="2" fill="#FFF1D6"/>{wheel(-24, -10, 10)}{wheel(26, -10, 10)}</g>')

def cone(x, y, k=1.0):
    return f'<g transform="translate({n(x)} {n(y)}) scale({k})"><rect x="-17" y="-6" width="34" height="7" rx="3" fill="#D97B1F"/><path d="M-11 -6L-3.500 -38q3.500-4 7 0L11 -6z" fill="#F28C2E"/><path d="M-8.600 -16h17.200l-2-8.500H-6.500z" fill="#FFF6E8"/></g>'

def pin(cx, cy, k, fill, inner):
    """A map pin whose tip is on the point."""
    return f'<g transform="translate({n(cx)} {n(cy)}) scale({k})"><path d="M0 0C-7 -13 -27 -26 -27 -47a27 27 0 0 1 54 0C27 -26 7 -13 0 0z" fill="{fill}" stroke="#fff" stroke-width="4"/>{inner}</g>'

# ---- toy people, like the ones in the home page film
def person(shirt, legs="#2B3A3C", skin="#E8B68C", hat="", back="", front="", left=(-46, -58), right=(46, -58), larm="", rarm="", lcls="", rcls="", head="head"):
    """Feet stand on (0, 0). left and right are where the hands are; larm and rarm are what they hold."""
    def arm(sx, hand, held, cls):
        return f'<g class="{cls}" style="transform-origin:{sx}px -122px"><path d="M{sx} -122L{hand[0]} {hand[1]}" stroke="{shirt}" stroke-width="23" stroke-linecap="round"/><path d="M{sx} -122L{hand[0]} {hand[1]}" stroke="#000" stroke-opacity=".13" stroke-width="23" stroke-linecap="round"/><circle cx="{hand[0]}" cy="{hand[1]}" r="12.500" fill="{skin}"/>{held}</g>'
    return (f'{back}<rect x="-30" y="-54" width="25" height="54" rx="9" fill="{legs}"/><rect x="5" y="-54" width="25" height="54" rx="9" fill="{legs}"/>'
            f'<path d="M-26 -146H26Q43 -146 45 -128L50 -56Q51 -42 37 -42H-37Q-51 -42 -50 -56L-45 -128Q-43 -146 -26 -146Z" fill="{shirt}"/>'
            f'<path d="M18 -146H26Q43 -146 45 -128L50 -56Q51 -42 37 -42H22Q32 -90 18 -146Z" fill="#000" opacity=".12"/>{front}'
            f'<g class="{head}" style="transform-origin:0 -146px"><circle cx="0" cy="-180" r="38" fill="{skin}"/><g class="eyes" style="transform-origin:0 -178px"><circle cx="-13" cy="-178" r="4.600" fill="#1A2322"/><circle cx="13" cy="-178" r="4.600" fill="#1A2322"/></g>'
            f'<path d="M-9 -164q9 8 18 0" fill="none" stroke="#1A2322" stroke-width="3.500" stroke-linecap="round"/>{hat}</g>{arm(-40, left, larm, lcls)}{arm(40, right, rarm, rcls)}')

HIJAB = lambda c: f'<path d="M0 -224c-28 0-44 20-44 45 0 22 7 36 20 41 14 6 34 6 48 0 13-5 20-19 20-41 0-25-16-45-44-45zm0 17c17 0 28 11 28 27 0 19-12 32-28 32s-28-13-28-32c0-16 11-27 28-27z" fill="{c}" fill-rule="evenodd"/>'
HELMET = lambda c: f'<path d="M-40 -190c0-25 17-40 40-40s40 15 40 40z" fill="{c}"/><rect x="-47" y="-194" width="94" height="10" rx="5" fill="{c}"/><path d="M-7 -230h14v38h-14z" fill="#000" opacity=".12"/>'
CAP = lambda c: f'<path d="M-39 -190c0-23 16-36 39-36s39 13 39 36z" fill="{c}"/><path d="M14 -196h38q8 0 8 7 0 4-6 4H14z" fill="{c}"/><path d="M14 -196h38q8 0 8 7 0 4-6 4H14z" fill="#000" opacity=".16"/>'
HAIR = lambda c: f'<path d="M-39 -178c-4-30 14-45 39-45s43 15 39 45c-5-13-13-20-24-22-18 3-36 3-43-1-6 5-9 12-11 23z" fill="{c}"/>'
VEST = '<path d="M-26 -146L-8 -146L-12 -42H-37Q-51 -42 -50 -56L-45 -128Q-43 -146 -26 -146ZM26 -146L8 -146L12 -42H37Q51 -42 50 -56L45 -128Q43 -146 26 -146Z" fill="#F28C2E"/><path d="M-48.500 -84h38v11h-39zM10.500 -84h38l.8 11h-39z" fill="#FFF1C9"/>'
