"""Shared parts for the README graphics: colours, text as shapes, pictures, icons, and the 3D people and vehicles."""
import base64, json, math, re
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

# ---- the city's vehicles: pictures of the website's own 3D models (all drive to the right)
SPOTS = json.loads((HERE / "people.json").read_text("utf8"))
ROLL = ".roll{transform-box:fill-box;transform-origin:center;animation:roll .8s linear infinite}@keyframes roll{to{transform:rotate(360deg)}}"

def truck_top(k=1.0):
    return (f'<g transform="scale({k})"><rect x="-55" y="-19" width="113" height="44" rx="10" fill="#000" opacity=".28"/>{picture("ride-patchtop", *SPOTS["patchtop"]["img"])}'
            '<g class="beacon" fill="#FFF1D6"><rect x="35" y="-11.500" width="5" height="7.500" rx="1.500"/><rect x="35" y="4" width="5" height="7.500" rx="1.500"/></g></g>')

def _side(name, k, extra=""):
    """A vehicle from the side, standing on y = 0. Its wheels turn."""
    s = SPOTS[name]; r = s["r"]
    wheels = "".join(f'<g class="roll">{picture("wheel-" + name, x - r, y - r, 2 * r, 2 * r)}</g>' for x, y in s["wheels"])
    return f'<g transform="scale({k})"><ellipse cx="0" cy="0" rx="{n(s["img"][2] * .47)}" ry="4" fill="#000" opacity=".3"/>{picture(name and "ride-" + name, *s["img"])}{wheels}{extra}</g>'

def truck_side(k=1.0):
    return _side("patchside", k, '<rect class="beacon" x="32.500" y="-54.500" width="5.800" height="5" rx="1.500" fill="#FFF1D6"/>')

def car_side(taxi=False, k=1.0):
    return _side("taxiside" if taxi else "compactside", k)

def cone(x, y, k=1.0):
    return f'<g transform="translate({n(x)} {n(y)}) scale({k})"><rect x="-17" y="-6" width="34" height="7" rx="3" fill="#D97B1F"/><path d="M-11 -6L-3.500 -38q3.500-4 7 0L11 -6z" fill="#F28C2E"/><path d="M-8.600 -16h17.200l-2-8.500H-6.500z" fill="#FFF6E8"/></g>'

def pin(cx, cy, k, fill, inner):
    """A map pin whose tip is on the point."""
    return f'<g transform="translate({n(cx)} {n(cy)}) scale({k})"><path d="M0 0C-7 -13 -27 -26 -27 -47a27 27 0 0 1 54 0C27 -26 7 -13 0 0z" fill="{fill}" stroke="#fff" stroke-width="4"/>{inner}</g>'

# ---- the people: pictures of the website's own 3D models, in parts, so the head and the arm with the tool can move
def figure(who, arm="", head="", over="", tool="", flip=False):
    """Feet stand on (0, 0) and the tool is in the hand on the right (flip: on the left). over lies on the body, tool moves with the arm."""
    s = SPOTS[who]; at = lambda name: "{}px {}px".format(*s["at_" + name])
    part = lambda name: picture(f"who-{who}-{name}", *s[name])
    out = (f'<g class="cape">{part("cape")}</g>' if "cape" in s else "") + part("body") + over
    out += f'<g class="{head}" style="transform-origin:{at("neck")}">{part("head")}</g><g class="{arm}" style="transform-origin:{at("shoulder")}">{part("arm")}{tool}</g>'
    out += part("held") if "held" in s else ""
    return f'<g transform="scale(-1 1)">{out}</g>' if flip else out
