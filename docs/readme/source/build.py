"""Draws the animated pictures of the main README, one dark and one light file each (the small road line is the same in both).

Run it from this folder:  python build.py [name ...]
It needs two Python packages: fonttools[woff] and uharfbuzz (they turn the words into shapes).
Rules: no script, no outside font or picture, no text under 34 units on a 1200 wide page (a phone shows it at about 10 px),
every picture also tells its story when it stands still, and everything rests when the reader asks for less motion.
"""
import sys
from kit import *

BEACON = ".beacon{animation:beacon .9s steps(2,end) infinite}@keyframes beacon{50%{opacity:.25}}"
FLOW = lambda gap, s=1.6: f".flow{{animation:flow {s}s linear infinite}}@keyframes flow{{to{{stroke-dashoffset:-{gap}}}}}"
GLASSES = '<g fill="none" stroke="#12201F" stroke-width="4"><circle cx="-14" cy="-178" r="12"/><circle cx="14" cy="-178" r="12"/><path d="M-2 -178h4"/></g>'
DOT = '<circle cy="-47" r="11" fill="#fff"/>'
BOX = ".pop,.box{transform-box:fill-box;transform-origin:center}"

# ------------------------------------------------------------------ the first section: the "o" of the name is a pothole
def hero(t):
    W, H, D, S, k, base, ry = 1200, 432, 14, 270, 4.3, 292, 382
    day = t["name"] == "light"
    css = BOX + BEACON + f".car{{offset-path:path('{R_PATH}');offset-distance:46%;animation:car {D}s cubic-bezier(.45,0,.3,1) infinite}}"
    css += keys("car", ("0 50", "offset-distance:2%;opacity:0"), (52, "offset-distance:2%;opacity:1"), (84, "offset-distance:98%;opacity:1"), ("88 100", "offset-distance:98%;opacity:0"))
    body, defs, mid, x = f'<rect width="{W}" height="{H}" fill="{t["bg"]}"/>', "", [100], 224
    letters = [f'<g transform="translate(20 {base-235}) scale({k})" fill="none" stroke-linecap="round" stroke-linejoin="round"><path d="{R_PATH}" stroke="{t["ink"]}" stroke-width="12"/><path d="{R_PATH}" stroke="{AMBER}" stroke-width="2" stroke-dasharray="5 4.5"/><g class="car"><rect x="-5" y="-3.200" width="10" height="6.400" rx="2.200" fill="#4FD3CA"/><rect x="0" y="-2.400" width="2.600" height="4.800" rx="1" fill="#0B0E0F"/></g></g>']
    for i, c in enumerate("oadNa"):
        w = width(c, S, 700) - .035 * S; mid.append(x + w / 2); g = text(c, x, base, S, t["ink"], 700)
        if i == 0:   # the pothole: water in the middle, cracks in the letter, and it sits crooked until the crew comes
            ox, oy = round(x + width("o", S, 700) / 2), round(base - .273 * S)
            defs += f'<clipPath id="o"><ellipse cx="{ox}" cy="{oy}" rx="46" ry="56"/></clipPath>'
            g = (f'<g class="hole"><g clip-path="url(#o)"><rect x="{ox-50}" y="{oy-60}" width="100" height="120" fill="#6B6259"/><ellipse cx="{ox}" cy="{oy+30}" rx="58" ry="44" fill="#3E8E9C"/><ellipse class="wave" cx="{ox}" cy="{oy+26}" rx="26" ry="9" fill="none" stroke="#CDEFF0" stroke-width="4"/></g></g>{g}'
                 f'<g class="hole"><path d="M{ox-68} {oy-20}l20 8-8 14 18 10M{ox+30} {oy-66}l6 18 16 2-2 16M{ox+34} {oy+44}l14 6 2 18" fill="none" stroke="{t["bg"]}" stroke-width="6" stroke-linecap="round" stroke-linejoin="round"/></g>')
            g = f'<g class="tilt" style="transform-origin:{ox}px {base}px">{g}</g>'
        if i == 1:   # a resident stands on the "a" and takes the photo
            phone = '<g transform="translate(-56 -150) rotate(-8)"><rect x="-19" y="-34" width="38" height="66" rx="8" fill="#12201F" stroke="#fff" stroke-width="3"/><rect x="-14" y="-28" width="28" height="50" rx="4" fill="#4FD3CA"/><circle cx="0" cy="-3" r="7" fill="#fff"/></g>'
            who = person("#3B6FB6", legs="#7A8A8B" if not day else "#566A6D", skin="#EDC19A", hat=HIJAB("#F29BB2"), left=(-56, -128), larm=phone, lcls="hold")
            g += f'<g transform="translate({mid[-1]+6:.0f} {base-.55*S:.0f}) scale(.53)"><g class="res" style="transform-origin:0 0">{who}</g><path class="flash" d="M-74 -262l9 26 27-4-19 20 19 20-27-4-9 26-9-26-27 4 19-20-19-20 27 4z" fill="#FFC95C"/></g>'
        letters.append(g); x += w
    order = [0, 1, 3, 4, 5, 2]   # the resident's letter is drawn last, so nothing covers them
    body += "".join(f'<g class="l{i}" style="transform-origin:{mid[i]:.0f}px {base}px">{letters[i]}</g>' for i in order)
    body += text("JO", x + 14, base - 150, 76, t["accent"], 800)
    # the road, and the words the truck paints on it
    body += f'<rect y="{ry-50}" width="{W}" height="100" fill="{ROAD}"/><rect y="{ry-50}" width="{W}" height="6" fill="{"#fff" if day else "#465457"}"/><path d="M0 {ry}H314" stroke="{AMBER}" stroke-width="5" stroke-dasharray="26 22"/>'
    s = "Spot it. Snap it. Watch it get fixed."; tw = width(s, 46, 800, 0); tx = W - 44 - tw
    defs += f'<clipPath id="pt"><rect class="paint" x="{tx-10:.0f}" y="{ry-48}" width="{tw+20:.0f}" height="96"/></clipPath>'
    body += f'<g clip-path="url(#pt)">{text(s, tx, ry+17, 46, PAINT, 800, track=0)}</g>'
    come, stop, go, out = 20, 31, 48, 78
    css += f".truck{{transform:translateX(150px);animation:truck {D}s infinite}}" + keys("truck", (f"0 {come}", "transform:translateX(-90px);animation-timing-function:cubic-bezier(.2,.6,.4,1)"), (f"{stop} {go}", f"transform:translateX({ox}px);animation-timing-function:linear"), (f"{out} 100", "transform:translateX(1330px)"))
    at = lambda v: go + (out - go) * (v - ox) / (1330 - ox)
    css += f".paint{{animation:paint {D}s linear infinite}}" + keys("paint", (f"0 {at(tx):.1f}", f"transform:translateX(-{tw+20:.0f}px)"), (f"{at(tx+tw):.1f} 96", "transform:none"), ("98 100", f"transform:translateX(-{tw+20:.0f}px)"))
    body += f'<g transform="translate(0 {ry})"><g class="truck">{truck_top(1.3)}</g></g>'
    for i, m in enumerate(mid):   # every letter hops when the truck passes under it
        a = at(m) if i > 1 else come + (stop - come) * .35
        if i != 1: css += f".l{i}{{animation:l{i} {D}s ease-out infinite}}" + keys(f"l{i}", (f"0 {a-1:.1f}", "transform:none"), (f"{a+.6:.1f}", "transform:translateY(-16px) scale(.98,1.03)"), (f"{a+2:.1f}", "transform:scale(1.03,.95)"), (f"{a+3.2:.1f} 100", "transform:none"))
    # the repair
    css += f".tilt{{transform:rotate(-9deg) translateY(8px);animation:tilt {D}s ease-out infinite}}" + keys("tilt", ("0 34", "transform:rotate(-9deg) translateY(8px)"), (36, "transform:rotate(-5deg) translateY(4px)"), (38, "transform:rotate(-10deg) translateY(8px)"), (40, "transform:rotate(-4deg) translateY(2px)"), (42, "transform:rotate(-8deg) translateY(5px)"), (45, "transform:rotate(3deg) translateY(-20px)"), (47, "transform:scale(1.05,.94)"), ("49 96", "transform:none"), (98, "transform:rotate(-12deg) translateY(10px)"), (100, "transform:rotate(-9deg) translateY(8px)"))
    css += f".hole{{animation:hole {D}s linear infinite}}" + keys("hole", ("0 41", "opacity:1"), ("44 96", "opacity:0"), ("98 100", "opacity:1")) + ".wave{transform-box:fill-box;transform-origin:center;animation:wave 2.8s ease-out infinite}@keyframes wave{0%{transform:scale(.3);opacity:1}80%,100%{transform:scale(1.7);opacity:0}}"
    for j, (dx, dy) in enumerate([(-74, -30), (-40, -66), (44, -62), (78, -26)]):
        body += f'<circle class="d{j}" cx="{ox+dx*.5:.0f}" cy="{base+4}" r="{17-j%2*4}" fill="#CDBFA6" opacity="0"/>'
        css += f".d{j}{{transform-box:fill-box;transform-origin:center;animation:d{j} {D}s ease-out infinite}}" + keys(f"d{j}", (f"0 {34+j}", "opacity:0;transform:none"), (35+j, "opacity:.95"), (f"{41+j} 100", f"opacity:0;transform:translate({dx}px,{dy}px) scale(1.9)"))
    body += f'<g transform="translate({ox} {oy-46})"><g class="pin"><g class="bad">{pin(0, 0, 1.12, AMBER, icon("report-road", 0, -47, 33, "#241400", "#fff", AMBER))}</g><g class="ok" opacity="0">{pin(0, 0, 1.12, "#1E8E4E", TICK(0, -47, 30, "#fff", 6))}</g></g></g>'
    css += f".pin{{animation:pin {D}s ease-out infinite}}.bad{{animation:bad {D}s linear infinite}}.ok{{animation:ok {D}s linear infinite}}"
    css += keys("pin", ("0 9", "opacity:0;transform:translateY(-130px)"), (12, "opacity:1;transform:translateY(5px)"), (13.5, "transform:translateY(-9px)"), ("15 43", "opacity:1;transform:none"), (46, "transform:translateY(-26px)"), ("49 94", "opacity:1;transform:none"), ("97 100", "opacity:0;transform:translateY(-60px)")) + keys("bad", ("0 45", "opacity:1"), ("45.500 100", "opacity:0")) + keys("ok", ("0 45", "opacity:0"), ("45.500 100", "opacity:1"))
    # the resident: phone up, flash, and a happy jump
    css += f".hold{{animation:hold {D}s ease-in-out infinite}}" + keys("hold", ("0 2", "transform:rotate(-38deg)"), ("5 12", "transform:none"), ("18 44", "transform:rotate(-16deg)"), (48, "transform:rotate(34deg)"), (51, "transform:rotate(20deg)"), (54, "transform:rotate(34deg)"), ("60 100", "transform:rotate(-38deg)"))
    css += f".flash{{transform-origin:-74px -220px;opacity:0;animation:flash {D}s ease-out infinite}}" + keys("flash", ("0 6", "opacity:0;transform:scale(0)"), (7.5, "opacity:1;transform:scale(1.4)"), ("11 100", "opacity:0;transform:scale(.4) rotate(30deg)"))
    css += f".res{{animation:res {D}s ease-out infinite}}" + keys("res", ("0 46", "transform:none"), (48, "transform:translateY(-22px) scale(.98,1.03)"), (50, "transform:scale(1.06,.93)"), (52, "transform:translateY(-14px)"), ("54 100", "transform:none"))
    css += ".eyes{animation:eyes 4.6s linear infinite}" + keys("eyes", ("0 92", "transform:none"), (95, "transform:scaleY(.1)"), ("98 100", "transform:none"))
    return svg(W, H, "RoadNa JO. Spot it. Snap it. Watch it get fixed. The letter o is a pothole: a resident takes a photo of it, a pin drops, a truck comes and the letter is whole again.", css, body, defs)

# ------------------------------------------------------------------ the 3D city from above
def city(t):
    W, H, k, ox, oy, D = 1200, 430, .70, -55, -190, 16
    at = lambda a, b: (ox + (a * 1.5 - 162) * k, oy + (b * 1.5 - 46) * k)
    day = t["name"] == "light"
    pins = [("road", (524, 331), 4, 42), ("road", (1138, 467), 7, 35), ("lamp", (313, 470), 10, 56), ("bag", (598, 506), 13, 50)]
    routes = [[(1012, 628), (998, 652), (1058, 692), (1120, 640), (1180, 592), (1215, 556), (1216, 512), (1180, 486), (1150, 470)],
              [(1012, 628), (998, 652), (870, 566), (745, 484), (640, 408), (545, 345)],
              [(1012, 628), (998, 652), (870, 566), (735, 484), (640, 548), (618, 562)]]
    road = lambda r: "M" + "L".join(f"{n(round(x, 1))} {n(round(y, 1))}" for x, y in (at(*p) for p in r))
    css = BOX + BEACON + f""
    body = f'<rect width="{W}" height="{H}" fill="url(#sky)"/>'
    if not day:
        body += "".join(f'<circle class="star" style="animation-delay:-{i*.7:.1f}s" cx="{x}" cy="{y}" r="{r}" fill="#dcebea"/>' for i, (x, y, r) in enumerate([(486, 62, 2), (560, 150, 1.6), (742, 48, 2.4), (858, 104, 1.6), (962, 52, 2), (1074, 128, 2.4), (1140, 58, 1.6), (92, 250, 1.6), (64, 470, 2), (156, 356, 1.6), (120, 560, 1.4)]))
        css += ".star{animation:star 5s ease-in-out infinite}@keyframes star{50%{opacity:.25}}"
    else:
        for i, (x, y, s) in enumerate([(700, 70, 1), (1010, 118, .72), (92, 330, .6)]):
            body += f'<g class="cloud" style="animation-delay:-{i*9}s"><path transform="translate({x} {y}) scale({s})" d="M-70 18a26 26 0 0 1 8-51 38 38 0 0 1 70-9 32 32 0 0 1 50 23 20 20 0 0 1 4 37z" fill="#fff" opacity=".8"/></g>'
        css += ".cloud{animation:cloud 26s ease-in-out infinite alternate}@keyframes cloud{from{transform:translateX(-26px)}to{transform:translateX(26px)}}"
    body += picture("city-day" if day else "city-night", ox, oy, 1872 * k, 1304 * k)
    # the two holes become a dark patch when the crew is done
    for i in (0, 1):
        x, y = at(pins[i][1][0], pins[i][1][1]); g = pins[i][3]
        body += f'<ellipse class="done{i}" cx="{n(round(x,1))}" cy="{n(round(y,1))}" rx="17" ry="11" fill="{"#2c3638" if day else "#0a1520"}" opacity="0"/>'
        css += f".done{i}{{animation:done{i} {D}s linear infinite}}" + keys(f"done{i}", (f"0 {g-1}", "opacity:0"), (f"{g+1} 95", "opacity:1"), (100, "opacity:0"))
    defs = f'<linearGradient id="sky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{"#CFE3E6" if day else "#0B1417"}"/><stop offset="1" stop-color="{"#EAF0EE" if day else "#12201F"}"/></linearGradient>'
    vans = ""
    for i, r in enumerate(routes):
        go, stop, d = 20 + i * 2, [34, 42, 50][i], road(r); L = sum(math.dist(at(*a), at(*b)) for a, b in zip(r, r[1:]))
        defs += f'<mask id="m{i}" maskUnits="userSpaceOnUse" x="0" y="0" width="{W}" height="{H}"><path class="trail{i}" d="{d}" fill="none" stroke="#fff" stroke-width="16" stroke-linecap="round" stroke-dasharray="{L:.0f} {L:.0f}"/></mask>'
        body += f'<g class="fade{i}" mask="url(#m{i})"><path d="{d}" fill="none" stroke="#FFC95C" stroke-width="6" stroke-linecap="round" stroke-linejoin="round" stroke-dasharray="12 11"/></g>'
        vans += f'<g class="van{i}"><circle r="27" fill="{TEAL}" stroke="#fff" stroke-width="4"/>{icon("truck", 0, 0, 30, "#fff")}</g>'
        css += f".van{i}{{offset-path:path('{d}');offset-rotate:0deg;offset-distance:{[72, 60, 48][i]}%;animation:van{i} {D}s cubic-bezier(.4,0,.3,1) infinite}}"
        css += keys(f"van{i}", (f"0 {go-3}", "offset-distance:0%;opacity:0"), (go, "offset-distance:0%;opacity:1"), (stop, "offset-distance:100%;opacity:1"), (f"{stop+4} 100", "offset-distance:100%;opacity:0"))
        css += f".trail{i}{{animation:trail{i} {D}s cubic-bezier(.4,0,.3,1) infinite}}" + keys(f"trail{i}", (f"0 {go}", f"stroke-dashoffset:{L:.0f}"), (f"{stop} 100", "stroke-dashoffset:0"))
        css += f".fade{i}{{animation:fade{i} {D}s linear infinite}}" + keys(f"fade{i}", (f"0 {stop+2}", "opacity:1"), (f"{stop+8} 100", "opacity:0"))
    body += vans
    for i, (name, spot, come, good) in sorted(enumerate(pins), key=lambda p: p[1][1][1]):
        x, y = at(*spot)
        body += (f'<g transform="translate({n(round(x,1))} {n(round(y,1))})"><ellipse class="ring{i}" rx="30" ry="18" fill="none" stroke="{"#1E8E4E" if day else "#6BD98B"}" stroke-width="4" opacity="0"/><g class="pin{i}">'
                 f'<g class="bad{i}" opacity="{1 if i < 2 else 0}">{pin(0, 0, 1.12, AMBER, icon("report-" + name, 0, -47, 33, "#241400", "#fff", AMBER))}</g>'
                 f'<g class="ok{i}" opacity="{0 if i < 2 else 1}">{pin(0, 0, 1.12, "#1E8E4E", TICK(0, -47, 30, "#fff", 6))}</g></g></g>')
        css += f".pin{i}{{animation:pin{i} {D}s ease-out infinite}}" + keys(f"pin{i}", (f"0 {come-2}", "opacity:0;transform:translateY(-70px)"), (come, "opacity:1;transform:translateY(5px)"), (f"{come+1.5} {good-1}", "opacity:1;transform:none"), (good, "opacity:1;transform:translateY(-16px)"), (f"{good+2} 94", "opacity:1;transform:none"), ("98 100", "opacity:0;transform:translateY(-30px)"))
        css += f".bad{i}{{animation:bad{i} {D}s linear infinite}}.ok{i}{{animation:ok{i} {D}s linear infinite}}" + keys(f"bad{i}", (f"0 {good-.6}", "opacity:1"), (f"{good} 100", "opacity:0")) + keys(f"ok{i}", (f"0 {good-.6}", "opacity:0"), (f"{good} 100", "opacity:1"))
        css += f".ring{i}{{animation:ring{i} {D}s ease-out infinite}}" + keys(f"ring{i}", (f"0 {good-.1}", "opacity:0;transform:scale(.4)"), (good, "opacity:1;transform:scale(.6)"), (f"{good+6} 100", "opacity:0;transform:scale(2.4)"))
    return svg(W, H, "The 3D city from above. Orange pins mark street problems, crew trucks drive to them and the pins turn green.", css, body, defs)

# ------------------------------------------------------------------ the trip of a report
def journey(t):
    W, H, D, top, low = 1200, 906, 20, 372, 826
    xs = (206, 568, 930)
    steps = [("Snap it", "step-snap", xs[0], 0, -2.5), ("Review", "step-review", xs[1], 0, 1.8), ("Send a crew", "step-crew", xs[2], 0, -1.6),
             ("Repair", "step-repair", xs[2], 1, 2), ("Check", None, xs[1], 1, -1.8), ("Fixed", "step-fixed", xs[0], 1, 2.4)]
    d = f"M-70 {top}H1010Q1136 {top} 1136 498V700Q1136 {low} 1010 {low}H-70"
    pts = line((-70, top), (1010, top), 200) + quad((1010, top), (1136, top), (1136, 498)) + line((1136, 498), (1136, 700)) + quad((1136, 700), (1136, low), (1010, low)) + line((1010, low), (-70, low), 200)
    stop = lengths(pts, [(s[2], low if s[3] else top) for s in steps])
    arrive = [8, 22, 36, 51, 65, 80]
    css = BOX + BEACON
    drive = [("0", f"offset-distance:0%")]
    for p, a in zip(stop, arrive): drive += [(a, f"offset-distance:{p:.2f}%"), (a + 6, f"offset-distance:{p:.2f}%")]
    css += f".truck{{offset-path:path('{d}');offset-distance:{(stop[2]+stop[3])/2:.1f}%;animation:truck {D}s cubic-bezier(.45,0,.35,1) infinite}}" + keys("truck", *drive, ("95 100", "offset-distance:100%"))
    body = f'<rect width="{W}" height="{H}" fill="{t["bg"]}"/>'
    # small trees at the side of the road
    for x, y, s in [(1168, 84, .9), (30, 660, .8), (388, 700, .9), (752, 690, .8), (1040, 600, 0)]:
        if s: body += f'<g transform="translate({x} {y}) scale({s})"><g class="tree"><ellipse cx="4" cy="6" rx="30" ry="9" fill="#000" opacity=".12"/><rect x="-4" y="-26" width="8" height="30" rx="4" fill="#8A6242"/><circle cx="0" cy="-46" r="26" fill="{"#7DB765" if t["name"]=="light" else "#3F6B4A"}"/><circle cx="-9" cy="-54" r="13" fill="{"#98CB7C" if t["name"]=="light" else "#528059"}"/></g></g>'
    body += f'<path d="{d}" fill="none" stroke="{"#fff" if t["name"]=="light" else "#3B494B"}" stroke-width="94"/><path d="{d}" fill="none" stroke="{ROAD}" stroke-width="82"/><path d="{d}" fill="none" stroke="{AMBER}" stroke-width="5" stroke-dasharray="26 22"/>'
    # what the resident reads is painted on the road
    css += ".tree{animation:tree 5s ease-in-out infinite}@keyframes tree{50%{transform:rotate(4deg)}}"
    for j, (s, x, y, lit) in enumerate([("Received", (xs[0]+xs[1])/2, top, 18), ("In progress", (xs[1]+xs[2])/2, low, 61), ("Fixed", (xs[0]+xs[1])/2, low, 76)]):
        w = width(s, 42, 800, .01) + 34
        body += f'<rect x="{n(round(x-w/2,1))}" y="{y-34}" width="{n(round(w,1))}" height="68" fill="{ROAD}"/>' + text(s, x, y + 15, 42, PAINT, 800, "middle", .01) + f'<g class="lit{j}" opacity="0">{text(s, x, y + 15, 42, "#FFC95C", 800, "middle", .01)}</g>'
        css += f".lit{j}{{transform-origin:{x:.0f}px {y}px;animation:lit{j} {D}s ease-out infinite}}" + keys(f"lit{j}", (f"0 {lit}", "opacity:0"), (lit + 2, "opacity:1;transform:scale(1.12)"), (f"{lit+4} 96", "opacity:1;transform:none"), ("98 100", "opacity:0"))
    for x, y, r in [((xs[1]+xs[2])/2, top, 0), (1136, 600, 90)]:
        body += f'<g transform="translate({n(x)} {y}) rotate({r})"><rect x="-62" y="-24" width="124" height="48" fill="{ROAD}"/><path d="M-46 0H22M10 -17L46 0 10 17z" stroke="{PAINT}" stroke-width="9" fill="{PAINT}" stroke-linejoin="round"/></g>'
    body += "".join(f'<rect x="{44+c*13}" y="{low-41+r*13.667:.1f}" width="13" height="13.667" fill="{"#F6F9F8" if (c+r)%2 else "#12201F"}"/>' for c in range(3) for r in range(6))
    puffs = "".join(f'<circle class="puff" style="animation-delay:-{j*.5}s" cx="-70" cy="{j*8-8}" r="11" fill="#C9D3D2" opacity="0"/>' for j in range(3))
    css += ".puff{transform-box:fill-box;transform-origin:center;animation:puff 1.5s ease-out infinite}@keyframes puff{0%{opacity:.55;transform:none}100%{opacity:0;transform:translateX(-46px) scale(1.9)}}"
    body += f'<g class="truck">{puffs}{truck_top(1.18)}</g>'
    defs = '<clipPath id="ph"><rect x="-136" y="-126" width="272" height="186" rx="12"/></clipPath><clipPath id="wipe"><rect class="wipe" x="-136" y="-126" width="272" height="186"/></clipPath>'
    a5 = arrive[4]
    css += f".wipe{{transform:translateX(136px);animation:wipe {D}s cubic-bezier(.5,0,.3,1) infinite}}.bar{{animation:bar {D}s cubic-bezier(.5,0,.3,1) infinite}}"
    css += keys("wipe", (f"0 {a5-2}", "transform:translateX(230px)"), (a5+4, "transform:translateX(24px)"), ("90 95", "transform:translateX(24px)"), (100, "transform:translateX(230px)"))
    css += keys("bar", (f"0 {a5-2}", "transform:translateX(94px)"), (a5+4, "transform:translateX(-112px)"), ("90 95", "transform:translateX(-112px)"), (100, "transform:translateX(94px)"))
    for i, (name, art, x, row, tilt) in enumerate(steps):
        y = 188 if row == 0 else 628; a = arrive[i]
        photo = picture(art, -136, -126, 272, 186) if art else (picture("before", -136, -126, 272, 186) + f'<g clip-path="url(#wipe)">{picture("after", -136, -126, 272, 186)}</g><g class="bar"><path d="M0 -126V60" stroke="#fff" stroke-width="5"/><circle cy="-33" r="17" fill="#fff"/><path d="M-5 -39l-6 6 6 6M5 -39l6 6-6 6" fill="none" stroke="#12201F" stroke-width="3.500" stroke-linecap="round" stroke-linejoin="round"/></g>')
        # every photo does what its name says while the truck waits next to it
        def play(cls, *steps, how="ease-out", base=""):
            nonlocal css; css += f".{cls}{{{base}animation:{cls} {D}s {how} infinite}}" + keys(cls, *steps)
        act = ""
        if i == 0:
            act = '<rect class="shot" x="-136" y="-126" width="272" height="186" fill="#fff" opacity="0"/><path class="frame" d="M-104 -72v-24h24M104 -72v-24h-24M-104 6v24h24M104 6v24h-24" fill="none" stroke="#fff" stroke-width="8" stroke-linecap="round" stroke-linejoin="round" opacity="0"/>'
            play("frame", (f"0 {a-3}", "opacity:0;transform:scale(1.25)"), (f"{a-1} {a+1}", "opacity:1;transform:none"), (f"{a+3} 100", "opacity:0;transform:none"), base="transform-origin:0 -33px;")
            play("shot", (f"0 {a}", "opacity:0"), (a + .6, "opacity:.95"), (f"{a+3} 100", "opacity:0"))
        if i == 1:
            act = '<g class="lens" opacity="0"><path d="M24 24l30 30" stroke="#12201F" stroke-width="15" stroke-linecap="round"/><circle r="34" fill="#DDF4F2" fill-opacity=".55" stroke="#12201F" stroke-width="9"/><path d="M-17 -8q5-14 19-14" stroke="#fff" stroke-width="6" fill="none" stroke-linecap="round"/></g>'
            play("lens", (f"0 {a-2}", "opacity:0;transform:translate(-150px,-60px)"), (a, "opacity:1;transform:translate(-70px,-60px)"), (a + 2.5, "opacity:1;transform:translate(64px,-72px)"), (a + 5, "opacity:1;transform:translate(6px,-14px)"), (f"{a+7} 100", "opacity:0;transform:translate(6px,-14px)"), how="ease-in-out")
        if i == 2:
            act = f'<g class="zip" opacity="0">{truck_side(1.02)}</g>'
            play("zip", (f"0 {a-.5}", "opacity:1;transform:translate(-230px,54px)"), (a + 6, "opacity:1;transform:translate(230px,54px)"), (f"{a+6.1} 100", "opacity:0;transform:translate(230px,54px)"), how="cubic-bezier(.5,0,.7,1)")
        if i == 3:
            for j, (dx, dy) in enumerate([(-54, -40), (-12, -62), (34, -50), (62, -26)]):
                act += f'<circle class="dust{j}" cx="{dx*.4:.0f}" cy="8" r="17" fill="#E6D9C0" opacity="0"/>'
                play(f"dust{j}", (f"0 {a+j*.8:.1f}", "opacity:0;transform:none"), (round(a + 1 + j*.8, 1), "opacity:.95"), (f"{a+4+j*.8:.1f} 100", f"opacity:0;transform:translate({dx}px,{dy}px) scale(1.8)"), base="transform-box:fill-box;transform-origin:center;")
        party = ""
        if i == 5:
            for j in range(12):
                ang = math.radians(200 + j * 12.700); far = 150 + (j * 37) % 70; dx, dy = far * math.cos(ang), far * math.sin(ang)
                party += f'<rect class="bit{j}" x="-7" y="-40" width="14" height="{10 if j % 2 else 20}" rx="3" fill="{(AMBER, "#4FD3CA", "#1E8E4E", "#F29BB2")[j % 4]}" opacity="0"/>'
                play(f"bit{j}", (f"0 {a+.5}", "opacity:0;transform:none"), (a + 1, "opacity:1"), (a + 4, f"opacity:1;transform:translate({dx:.0f}px,{dy:.0f}px) rotate({j*70}deg)"), (f"{a+9} 100", f"opacity:0;transform:translate({dx*1.15:.0f}px,{dy+150:.0f}px) rotate({j*130}deg)"), base="transform-box:fill-box;transform-origin:center;")
        body += (f'<g transform="translate({x} {y}) rotate({tilt})">{party}<g class="card{i}"><rect x="-146" y="-128" width="300" height="270" rx="20" fill="#000" opacity=".16"/><rect x="-150" y="-140" width="300" height="272" rx="20" fill="{"#fff" if t["name"]=="light" else "#E9EFEE"}"/>'
                 f'<g clip-path="url(#ph)">{photo}{act}</g>{text(name, -132, 108, 42, "#12201F", 700, track=-.02)}<g class="tick{i}"><circle cx="138" cy="-128" r="27" fill="{"#1E8E4E" if i==5 else TEAL}" stroke="#fff" stroke-width="5"/>{TICK(138, -128, 26, "#fff", 6)}</g></g></g>')
        css += f".card{i}{{animation:card{i} {D}s ease-out infinite}}" + keys(f"card{i}", (f"0 {a}", "transform:none"), (a + 1.6, "transform:translateY(-14px) scale(1.06)"), (a + 3.4, "transform:translateY(2px) scale(.99)"), (f"{a+4.6} 100", "transform:none"))
        css += f".tick{i}{{transform-origin:138px -128px;animation:tick{i} {D}s ease-out infinite}}" + keys(f"tick{i}", (f"0 {a+1}", "transform:scale(0)"), (a + 3, "transform:scale(1.25)"), (f"{a+4.4} 95", "transform:scale(1)"), ("97 100", "transform:scale(0)"))
    return svg(W, H, "The trip of a report along one road: snap it, review, send a crew, repair, check, fixed. The resident reads three words on the way: Received, In progress, Fixed.", css, body, defs)

# ------------------------------------------------------------------ the seven roles
def cast(t):
    W, H, D = 1200, 956, 17
    # when each person has the report on their head (the manager and the super admin have a turn of their own)
    turn = {0: 7, 1: 21, 3: 37, 2: 51, 4: 67, 5: 28, 6: 44}
    ink = t["ink"]
    css = f".eyes{{animation:eyes 4.6s linear infinite}}{keys('eyes', ('0 92', 'transform:none'), (95, 'transform:scaleY(.1)'), ('98 100', 'transform:none'))}"
    phone = f'<g transform="translate(58 -168) rotate(8)"><rect x="-19" y="-34" width="38" height="66" rx="8" fill="#12201F"/><rect x="-15" y="-29" width="30" height="52" rx="4" fill="#4FD3CA"/><circle cx="0" cy="-3" r="7" fill="#fff"/></g><path class="flash" d="M84 -262l9 26 27-4-19 20 19 20-27-4-9 26-9-26-27 4 19-20-19-20 27 4z" fill="#FFC95C"/>'
    lens = '<g transform="translate(70 -92) rotate(-38)"><rect x="-6" y="-34" width="12" height="38" rx="6" fill="#8A6242"/><circle cx="0" cy="-60" r="27" fill="#DDF4F2" fill-opacity=".75" stroke="#12201F" stroke-width="8"/><path d="M-13 -66q5-11 15-10" stroke="#fff" stroke-width="5" fill="none" stroke-linecap="round"/></g>'
    paper = f'<g transform="translate(-60 -62) rotate(-8)"><rect x="-27" y="-36" width="54" height="68" rx="7" fill="#fff" stroke="#CBD7D6" stroke-width="3"/><rect x="-19" y="-28" width="38" height="24" rx="4" fill="{AMBER}"/><path d="M-18 8h36M-18 20h22" stroke="#8FA3A2" stroke-width="5" stroke-linecap="round"/></g>'
    shovel = '<g transform="translate(66 -76) rotate(14)"><rect x="-5" y="-86" width="10" height="126" rx="5" fill="#B98556"/><rect x="-16" y="-94" width="32" height="11" rx="5.500" fill="#12201F"/><path d="M-19 36h38v22q0 18-19 24-19-6-19-24z" fill="#8FA3A2"/></g>'
    go = f'<g transform="translate(66 -156)"><rect x="-4.500" y="-8" width="9" height="74" rx="4" fill="#B98556"/><circle cy="-38" r="37" fill="#1E8E4E" stroke="#fff" stroke-width="5"/><path d="M-16 -38h26M-1 -52l15 14-15 14" fill="none" stroke="#fff" stroke-width="8" stroke-linecap="round" stroke-linejoin="round"/></g>'
    board = f'<g transform="translate(-58 -70) rotate(-8)"><rect x="-31" y="-44" width="62" height="80" rx="8" fill="#B98556"/><rect x="-24" y="-34" width="48" height="64" rx="4" fill="#fff"/><rect x="-14" y="-50" width="28" height="13" rx="5" fill="#12201F"/><g class="t1">{TICK(-10, -20, 14, "#1E8E4E", 5)}</g><g class="t2">{TICK(-10, 0, 14, "#1E8E4E", 5)}</g><g class="t3">{TICK(-10, 20, 14, "#1E8E4E", 5)}</g><path d="M4 -20h13M4 0h13M4 20h13" stroke="#8FA3A2" stroke-width="5" stroke-linecap="round"/></g>'
    pen = '<g transform="translate(58 -74) rotate(-40)"><rect x="-5" y="-40" width="10" height="44" rx="4" fill="#F2A541"/><path d="M-5 -40h10l-5-13z" fill="#12201F"/></g>'
    chart = f'<g transform="translate(76 -150)"><rect x="-40" y="-42" width="84" height="80" rx="12" fill="{t["card"]}" stroke="{t["line"]}" stroke-width="3"/><rect class="b1" x="-26" y="2" width="14" height="24" rx="4" fill="#4FD3CA"/><rect class="b2" x="-5" y="-10" width="14" height="36" rx="4" fill="{TEAL}"/><rect class="b3" x="16" y="-26" width="14" height="52" rx="4" fill="{AMBER}"/></g>'
    keysart = f'<g transform="translate(62 -52)"><circle r="16" fill="none" stroke="{AMBER}" stroke-width="7"/><g class="keyring"><path d="M0 16v36M0 40h12M0 51h9" stroke="{AMBER}" stroke-width="8" stroke-linecap="round" fill="none"/></g></g>'
    tie = '<path d="M-14 -146L0 -124 14 -146z" fill="#fff"/><path d="M-6 -134h12l5 48-11 14-11-14z" fill="#F2A541"/>'
    cape = '<g class="cape"><path d="M-34 -140Q-78 -90 -76 -18q20 12 36 2 18 14 40 4 22 10 40-4 16 10 36-2Q78 -90 34 -140z" fill="#F2A541"/><path d="M-34 -140Q-60 -90 -40 -16M34 -140Q60 -90 40 -16" stroke="#C97A17" stroke-width="4" fill="none" opacity=".6"/></g>'
    people = [
        ("Resident", person("#3B6FB6", skin="#EDC19A", hat=HIJAB("#F29BB2"), right=(58, -140), rarm=phone, rcls="a0"), 158, 0),
        ("Reviewer", person(TEAL, skin="#D9A273", hat=HAIR("#33251E") + GLASSES, left=(-52, -74), larm=paper, right=(56, -86), rarm=lens, rcls="a1"), 453, 0),
        ("Team member", person("#3C4A4D", skin="#C98B5E", hat=HELMET("#FFC93C"), front=VEST, right=(62, -88), rarm=shovel, rcls="a2"), 747, 0),
        ("Team leader", person("#2F6E9E", skin="#E8B68C", hat=CAP(TEAL), front=VEST, right=(60, -118), rarm=go, rcls="a3"), 1042, 0),
        ("Supervisor", person("#F6F9F8", skin="#EDC19A", hat=HIJAB("#4C5FA8") + '<path d="M-40 -196c0-22 17-37 40-37s40 15 40 37z" fill="#F6F9F8" stroke="#C6D2D1" stroke-width="3"/><rect x="-47" y="-200" width="94" height="10" rx="5" fill="#F6F9F8" stroke="#C6D2D1" stroke-width="2"/>', left=(-50, -78), larm=board, right=(50, -80), rarm=pen, rcls="a4"), 240, 1),
        ("Manager", person("#2B3A3C", legs="#1D2829", skin="#D9A273", hat=HAIR("#6D7779") + '<path d="M-17 -169q9-6 17 0 8-6 17 0-7 6-17 3-10 3-17-3z" fill="#6D7779"/>', front=tie, right=(56, -112), rarm=chart, rcls="a5"), 600, 1),
        ("Super admin", person("#0E7C86", skin="#C98B5E", hat=HAIR("#1F1713"), back=cape, front=f'<g transform="translate(-17 -120)">{tile(0, 0, 36)}</g>', right=(62, -66), rarm=keysart, rcls="a6"), 960, 1)]
    body = f'<rect width="{W}" height="{H}" fill="{t["bg"]}"/>'
    for i, (name, art, x, row) in enumerate(people):
        y = 380 if row == 0 else 830
        body += f'<g transform="translate({x} {y})"><ellipse cx="0" cy="8" rx="124" ry="28" fill="{t["tint"] if i % 2 == 0 else t["amber_tint"]}"/><ellipse class="shade{i}" cx="0" cy="4" rx="56" ry="12" fill="#000" opacity=".16"/><g transform="scale(1.2)"><g class="p{i}" style="transform-origin:0 0">{art if t["name"] == "light" else art.replace("#2B3A3C", "#566A6D").replace("#1D2829", "#566A6D").replace("#1F1713", "#4A352A")}</g></g>{text(name, 0, 82, 39, ink, 700, "middle")}</g>'
        s = turn[i] - 1
        css += f".p{i}{{animation:p{i} {D}s ease-out infinite}}" + keys(f"p{i}", (f"0 {s}", "transform:none"), (s+1.2, "transform:scale(1.07,.9)"), *([(s+7, "transform:scale(1.07,.9)")] if i == 4 else []), (s + (9 if i == 4 else 3), "transform:translateY(-22px) scale(.98,1.05)"), (s + (11 if i == 4 else 5), "transform:scale(1.05,.94)"), (f"{s + (12.5 if i == 4 else 6.5)} {99 if i == 0 else 100}", "transform:none"), *([] if i else [(100, "transform:none")]))
    acts = [(0, -10), (1, 14), (2, 12), (3, 13), (4, -9), (5, -7), (6, 12)]
    css += "".join(f".a{i}{{animation:a{i} {D}s ease-in-out infinite}}" + keys(f"a{i}", (f"0 {turn[i]-5}", "transform:none"), (turn[i]-3, f"transform:rotate({r}deg)"), (turn[i], f"transform:rotate({-r*.5}deg)"), (turn[i]+3, f"transform:rotate({r}deg)"), (turn[i]+6, f"transform:rotate({-r*.4}deg)"), (f"{turn[i]+8} 100", "transform:none")) for i, r in acts)
    css += f".flash{{transform-origin:84px -220px;opacity:.9;animation:flash {D}s ease-out infinite}}" + keys("flash", ("0 1.500", "opacity:0;transform:scale(0)"), (3, "opacity:1;transform:scale(1.25)"), (5, "opacity:1;transform:scale(.9) rotate(20deg)"), ("6.500 100", "opacity:0;transform:scale(0)"))
    for j in (1, 2, 3): css += f".t{j}{{animation:t{j} {D}s linear infinite}}" + keys(f"t{j}", (f"0 {66+j*1.6:.1f}", "opacity:0"), (f"{66.6+j*1.6:.1f} 97", "opacity:1"), (100, "opacity:0"))
    for j in (1, 2, 3): css += f".b{j}{{transform-box:fill-box;transform-origin:bottom;animation:b{j} {D}s ease-out infinite}}" + keys(f"b{j}", ("0 25", "transform:scaleY(.35)"), (f"{28+j*2} 96", "transform:none"), (100, "transform:scaleY(.35)"))
    css += ".cape{transform-origin:0 -140px;animation:cape 3.2s ease-in-out infinite}@keyframes cape{50%{transform:skewX(5deg) scaleY(1.03)}}.keyring{animation:ring 2.4s ease-in-out infinite}@keyframes ring{0%,100%{transform:rotate(10deg)}50%{transform:rotate(-10deg)}}"
    # the report itself: from the resident to the reviewer, the leader, the team, the supervisor, and back as good news
    top = {i: (x + 0, (380 if row == 0 else 830) - (274 if i in (0, 1, 3) else 284)) for i, (_, _, x, row) in enumerate(people)}
    route = [0, 1, 3, 2, 4, 0]; at = [7, 21, 37, 51, 67, 87]
    kx = [(f"0 {at[0]}", f"transform:translateX({top[0][0]}px)")]; ky = [("0 4.500", f"transform:translateY({top[0][1]-40}px);opacity:0"), (at[0], f"transform:translateY({top[0][1]+12}px);opacity:1;animation-timing-function:ease-out")]
    for n0, (a, b) in enumerate(zip(route, route[1:])):
        leave, land = at[n0] + (8 if a == 4 else 2), at[n0 + 1]; kx += [(leave, f"transform:translateX({top[a][0]}px)"), (land, f"transform:translateX({top[b][0]}px)")]
        high = min(top[a][1], top[b][1]) - 24; part = .5 if n0 < 3 else .28 if n0 == 3 else .72
        if a == 4: ky.append((leave - 2, f"transform:translateY({top[a][1]+12}px)"))
        ky += [(leave, f"transform:translateY({top[a][1]-10}px);opacity:1;animation-timing-function:cubic-bezier(.2,.6,.4,1)"), (leave + (land - leave) * part, f"transform:translateY({high}px);animation-timing-function:cubic-bezier(.6,0,.8,.4)"), (land, f"transform:translateY({top[b][1]+12}px);opacity:1;animation-timing-function:ease-out")]
    ky += [("90 95", f"transform:translateY({top[0][1]}px);opacity:1"), ("98 100", f"transform:translateY({top[0][1]-40}px);opacity:0")]; kx.append((100, f"transform:translateX({top[0][0]}px)"))
    css += f".bx{{transform:translateX({top[0][0]}px);animation:bx {D}s linear infinite}}.by{{transform:translateY({top[0][1]}px);animation:by {D}s linear infinite}}" + keys("bx", *kx) + keys("by", *ky)
    css += f".bad{{animation:bad {D}s linear infinite}}.ok{{animation:ok {D}s linear infinite}}" + keys("bad", ("0 72", "opacity:1"), ("72.500 100", "opacity:0")) + keys("ok", ("0 72", "opacity:0"), ("72.500 100", "opacity:1"))
    body += f'<g class="bx"><g class="by"><g class="bad">{pin(0, 0, .92, AMBER, icon("report-road", 0, -47, 33, "#241400", "#fff", AMBER))}</g><g class="ok" opacity="0">{pin(0, 0, .92, "#1E8E4E", TICK(0, -47, 30, "#fff", 6))}</g></g></g>'
    return svg(W, H, "The seven roles as small toy people, passing one report on from head to head: resident with a phone, reviewer with a magnifier, team member with a shovel, team leader with a go sign, supervisor with a checklist, manager with a chart, super admin with a cape and keys.", css, body)

# ------------------------------------------------------------------ the screens
def peek(t):
    W, H = 1200, 824
    shots = [("l-public", "The public map, open to everyone"), ("l-dash", "The manager’s morning"), ("l-review", "A new report, read and given out"), ("l-check", "Before and after, side by side"), ("l-city", "The city as a small 3D town")]
    if t["name"] == "dark":
        shots = [("d-home", "The home page and its little film"), ("d-dash", "The manager’s morning"), ("d-review", "A new report, read and given out"), ("d-check", "Before and after, side by side"), ("d-city", "The city as a small 3D town"), ("d-map", "Every job on the live map")]
    N, each = len(shots), 5; D = N * each; step = 100 / N
    css = BEACON + f".s{{transform:translateX(1180px);animation:s {D}s cubic-bezier(.45,0,.2,1) infinite}}.s0{{transform:none}}" + keys("s", (0, "transform:translateX(1180px)"), (f"3.4 {step:.2f}", "transform:none"), (f"{step+3.4:.2f}", "transform:translateX(-1180px)"), (f"{step+3.41:.2f} 100", "transform:translateX(1180px)"))
    css += f".c{{opacity:0;animation:c {D}s linear infinite}}.c0{{opacity:1}}" + keys("c", (0, "opacity:0"), (f"1.2 {step-1:.2f}", "opacity:1"), (f"{step:.2f} 100", "opacity:0"))
    x0, x1, y = 90, 1110, 772; xs = [x0 + (x1 - x0) * i / (N - 1) for i in range(N)]
    body = f'<rect width="{W}" height="{H}" fill="{t["bg"]}"/>'
    defs = '<clipPath id="scr"><rect x="20" y="20" width="1160" height="600" rx="20"/></clipPath>'
    body += f'<g clip-path="url(#scr)">' + "".join(f'<g class="s s{i}" style="animation-delay:{i*each - (D if i == 0 else D)}s">{picture(a, 20, 20, 1160, 600)}</g>' for i, (a, _) in enumerate(shots)) + "</g>"
    body += f'<rect x="20" y="20" width="1160" height="600" rx="20" fill="none" stroke="{t["line"]}" stroke-width="2"/>'
    body += "".join(f'<g class="c c{i}" style="animation-delay:{i*each - D}s">{text(c, 600, 692, 44, t["ink"], 700, "middle")}</g>' for i, (_, c) in enumerate(shots))
    body += f'<path d="M40 {y}H1160" stroke="{ROAD}" stroke-width="56" stroke-linecap="round"/><path d="M40 {y}H1160" stroke="{AMBER}" stroke-width="4" stroke-dasharray="24 20"/>'
    body += "".join(f'<circle cx="{n(x)}" cy="{y}" r="15" fill="{ROAD}" stroke="{PAINT}" stroke-width="5"/><g class="been{i}" style="transform-origin:{n(x)}px {y}px"><circle cx="{n(x)}" cy="{y}" r="15" fill="{AMBER}" stroke="{PAINT}" stroke-width="5"/></g>' for i, x in enumerate(xs))
    for i in range(N): css += f".been{i}{{transform:scale({1 if i == 0 else 0});animation:been{i} {D}s ease-out infinite}}" + keys(f"been{i}", (f"0 {step*i+.8:.2f}", "transform:scale(0)"), (f"{step*i+2.4:.2f}", "transform:scale(1.5)"), (f"{step*i+4:.2f} 97", "transform:none"), ("98.500 100", "transform:scale(0)"))
    mv = [("0", f"transform:translateX({xs[0]:.0f}px)")]
    for i in range(1, N): mv += [(f"{step*i-1.6:.2f}", f"transform:translateX({xs[i-1]:.0f}px)"), (f"{step*i+1.6:.2f}", f"transform:translateX({xs[i]:.0f}px)")]
    mv += [("97.500", f"transform:translateX({xs[-1]:.0f}px)"), ("99", "transform:translateX(1300px)"), ("99.010", "transform:translateX(-90px)"), ("100", f"transform:translateX({xs[0]:.0f}px)")]
    css += f".go{{transform:translateX({xs[0]:.0f}px);animation:go {D}s cubic-bezier(.45,0,.35,1) infinite}}" + keys("go", *mv)
    body += f'<g transform="translate(0 {y})"><g class="go">{truck_top(.9)}</g></g>'
    return svg(W, H, "Real screens of RoadNa, one after another: " + ", ".join(c[0].lower() + c[1:] for _, c in shots) + ".", css, body, defs)

# ------------------------------------------------------------------ two phones
def pocket(t):
    W, H, D = 1200, 900, 20
    body = f'<rect width="{W}" height="{H}" fill="{t["bg"]}"/>'
    css = BOX
    def phone(x, shots, cls, buzz, taps):
        w, h, y = 356, 730, 34
        nonlocal css
        out = f'<g class="buzz{cls}" style="transform-origin:{x}px 400px"><rect x="{x-w/2-12}" y="{y-12}" width="{w+24}" height="{h+24}" rx="52" fill="#0B0E0F" stroke="{t["line"]}" stroke-width="3"/><g clip-path="url(#{cls})">'
        for i, (art, a, b) in enumerate(shots):
            out += f'<g class="{cls}{i}">{picture(art, x-w/2, y, w, h)}</g>'
            if i: css += f".{cls}{i}{{animation:{cls}{i} {D}s linear infinite}}" + keys(f"{cls}{i}", (f"0 {a-1.8}", "opacity:1;transform:translateX(358px)"), (f"{a} {b}", "opacity:1;transform:none"), (f"{min(b+1.5, 100)} 100", "opacity:0;transform:none"))
        css += f".buzz{cls}{{animation:buzz{cls} {D}s linear infinite}}" + keys(f"buzz{cls}", (f"0 {buzz}", "transform:none"), *[(round(buzz + .5 * (j + 1), 1), f"transform:rotate({r}deg)") for j, r in enumerate((2, -2, 2, -2, 1.4, -1.4, .8))], (f"{buzz+4.5} 100", "transform:none"))
        for j, (tx, ty, when) in enumerate(taps):   # the finger: a soft dot that presses, and a ring
            out += f'<g transform="translate({tx} {ty})"><circle class="ring{cls}{j}" r="30" fill="none" stroke="{AMBER}" stroke-width="7" opacity="0"/><circle class="tap{cls}{j}" r="26" fill="#fff" stroke="#12201F" stroke-width="5" fill-opacity=".85" opacity="0"/></g>'
            css += f".tap{cls}{j}{{animation:tap{cls}{j} {D}s ease-out infinite}}" + keys(f"tap{cls}{j}", (f"0 {when-4}", "opacity:0;transform:translate(46px,70px)"), (when - 1, "opacity:1;transform:none"), (when, "opacity:1;transform:scale(.72)"), (when + 1, "opacity:1;transform:none"), (f"{when+2.5} 100", "opacity:0;transform:none"))
            css += f".ring{cls}{j}{{animation:ring{cls}{j} {D}s ease-out infinite}}" + keys(f"ring{cls}{j}", (f"0 {when}", "opacity:0;transform:scale(.5)"), (when + .4, "opacity:1;transform:scale(.7)"), (f"{when+3.5} 100", "opacity:0;transform:scale(2.1)"))
        return out + "</g></g>"
    clip = lambda i, x: f'<clipPath id="{i}"><rect x="{x-178}" y="34" width="356" height="730" rx="42"/></clipPath>'
    L, R = 250, 950
    # between them: the report goes over, the repair comes back
    a, b = "M436 236Q600 120 764 236", "M764 566Q600 682 436 566"
    for d in (a, b): body += f'<path d="{d}" fill="none" stroke="{ROAD}" stroke-width="46" stroke-linecap="round"/><path d="{d}" fill="none" stroke="{AMBER}" stroke-width="4" stroke-dasharray="20 17"/>'
    body += phone(L, [("p-photo", 0, 100), ("p-place", 16, 30.5), ("p-sent", 30, 82.5), ("p-fixed", 82, 97)], "l", 79.5, [(L + 96, 742, 13), (L + 96, 708, 27)]) + phone(R, [("c-job", 0, 100), ("c-repair", 56, 97)], "r", 43.5, [(R + 122, 642, 53), (R + 122, 642, 67)])
    body += f'<g class="up"><circle r="42" fill="{AMBER}" stroke="#fff" stroke-width="5"/>{icon("photo-camera", 0, 0, 44, "#241400")}</g><g class="dn"><circle r="42" fill="#1E8E4E" stroke="#fff" stroke-width="5"/>{TICK(0, 0, 40, "#fff", 8)}</g>'
    css += f".up{{offset-path:path('{a}');offset-rotate:0deg;offset-distance:50%;animation:up {D}s cubic-bezier(.4,0,.3,1) infinite}}.dn{{offset-path:path('{b}');offset-rotate:0deg;offset-distance:50%;animation:dn {D}s cubic-bezier(.4,0,.3,1) infinite}}"
    css += keys("up", ("0 32", "offset-distance:0%;opacity:0"), (34, "offset-distance:0%;opacity:1"), (44, "offset-distance:100%;opacity:1"), ("47 100", "offset-distance:100%;opacity:0"))
    css += keys("dn", ("0 68", "offset-distance:0%;opacity:0"), (70, "offset-distance:0%;opacity:1"), (80, "offset-distance:100%;opacity:1"), ("83 100", "offset-distance:100%;opacity:0"))
    body += text("The report", 600, 344, 40, t["ink"], 700, "middle") + text("goes in", 600, 390, 40, t["muted"], 600, "middle") + text("The repair", 600, 462, 40, t["ink"], 700, "middle") + text("comes back", 600, 508, 40, t["muted"], 600, "middle")
    body += text("Resident", L, 842, 44, t["ink"], 700, "middle") + text("Crew", R, 842, 44, t["ink"], 700, "middle")
    return svg(W, H, "Two phones. The resident takes a photo, marks the place and sends it. The crew opens the job, repairs it and adds before and after photos. The resident sees that it is fixed.", css, body, clip("l", L) + clip("r", R))

# ------------------------------------------------------------------ the AI helper
def ai(t):
    W, H, D = 1200, 690, 20
    css = BOX + FLOW(48, 1.5)
    body = f'<rect width="{W}" height="{H}" fill="{t["bg"]}"/>'
    body += f'<rect y="452" width="{W}" height="112" fill="{ROAD}"/><rect y="452" width="{W}" height="7" fill="{"#fff" if t["name"]=="light" else "#465457"}"/><rect y="557" width="{W}" height="7" fill="{"#fff" if t["name"]=="light" else "#465457"}"/><path class="flow" d="M0 508H{W}" stroke="{AMBER}" stroke-width="5" stroke-dasharray="26 22"/>'
    # the robot, with the road R on its chest
    body += (f'<g transform="translate(196 470)"><ellipse cx="0" cy="2" rx="96" ry="16" fill="#000" opacity=".2"/><g class="bot"><rect x="-50" y="-44" width="34" height="42" rx="10" fill="#3B494B"/><rect x="16" y="-44" width="34" height="42" rx="10" fill="#3B494B"/>'
             f'<path class="wave" d="M-74 -146q-34 24-26 62" fill="none" stroke="#3B494B" stroke-width="24" stroke-linecap="round"/><path d="M74 -146q44 6 62 34" fill="none" stroke="#3B494B" stroke-width="24" stroke-linecap="round"/><circle cx="138" cy="-110" r="16" fill="#4FD3CA"/><circle cx="-100" cy="-82" r="16" fill="#4FD3CA"/>'
             f'<rect x="-80" y="-180" width="160" height="146" rx="34" fill="{TEAL}"/>{logo_r(-31, -148, 1.32, "#fff")}'
             f'<g class="nod" style="transform-origin:0 -180px"><rect x="-6" y="-356" width="12" height="36" rx="6" fill="#3B494B"/><circle class="lamp" cx="0" cy="-362" r="13" fill="{AMBER}"/><rect x="-94" y="-322" width="188" height="134" rx="42" fill="#F6F9F8" stroke="#C6D2D1" stroke-width="3"/><rect x="-74" y="-300" width="148" height="90" rx="30" fill="#12201F"/><g class="look"><rect x="-42" y="-274" width="22" height="34" rx="11" fill="#4FD3CA"/><rect x="20" y="-274" width="22" height="34" rx="11" fill="#4FD3CA"/><path d="M-11 -231q11 9 22 0" stroke="#4FD3CA" stroke-width="5" fill="none" stroke-linecap="round"/></g></g></g></g>')
    css += ".nod{animation:nod 10s ease-in-out infinite}.look{animation:look 10s ease-in-out infinite}.lamp{animation:lamp 1.3s steps(2,end) infinite}@keyframes lamp{50%{opacity:.3}}"
    css += keys("nod", ("0 12", "transform:none"), (18, "transform:rotate(5deg)"), (24, "transform:rotate(2deg)"), (30, "transform:rotate(6deg)"), ("42 100", "transform:none")) + keys("look", ("0 10", "transform:none"), ("16 40", "transform:translateX(12px)"), ("50 100", "transform:translateX(8px)"))
    css += ".beam{animation:beam 20s linear infinite}" + keys("beam", ("0 5.500", "opacity:0"), ("7 13", "opacity:.4"), ("14.500 55.500", "opacity:0"), ("57 63", "opacity:.4"), ("64.500 100", "opacity:0"))
    body += '<path class="beam" d="M262 232L400 150V322z" fill="#4FD3CA" opacity="0"/>'
    # thinking bubbles over the robot
    for j, (x, y, r) in enumerate([(290, 118, 9), (316, 88, 13), (352, 54, 19)]):
        body += f'<circle class="th{j}" cx="{x}" cy="{y}" r="{r}" fill="{t["card"]}" stroke="{t["accent"]}" stroke-width="4" opacity="0"/>'
        css += f".th{j}{{animation:th{j} 20s linear infinite}}" + keys(f"th{j}", (f"0 {8+j*1.4:.1f}", "opacity:0"), (f"{8.6+j*1.4:.1f} 14", "opacity:1"), (f"15 {58+j*1.4:.1f}", "opacity:0"), (f"{58.6+j*1.4:.1f} 64", "opacity:1"), ("65 100", "opacity:0"))
    # two reports ride on the road, one after the other
    defs = '<clipPath id="ph"><rect x="-146" y="-352" width="292" height="184" rx="14"/></clipPath>'
    night = t["name"] == "dark"; card = "#2B3739" if night else "#fff"
    def tag(y, s, cls, more=""):
        return (f'<g class="{cls}" style="transform-origin:0 {y+27}px"><rect x="-146" y="{y}" width="292" height="54" rx="27" fill="{t["inset"]}" stroke="{AMBER}" stroke-width="4" stroke-dasharray="11 8"/>{text(s, 0, y+39, 34, t["ink"], 700, "middle")}{more}</g>')
    def full(y, s, cls, fill, ink):
        return f'<g class="{cls}" style="transform-origin:0 {y+27}px" opacity="0"><rect x="-148" y="{y-2}" width="296" height="58" rx="29" fill="{fill}"/>{text(s, 0, y+39, 34, ink, 700, "middle")}</g>'
    lamp = f'<rect x="-146" y="-352" width="292" height="184" fill="#17393B"/><circle cx="0" cy="-262" r="84" fill="#FFC95C" opacity=".16"/>{icon("report-lamp", 0, -262, 128, "#FFC95C", "#F28C2E", "#17393B")}'
    for r, (photo, kind, prio, last) in enumerate([(picture("before", -146, -352, 292, 184), "Kind: road", "Priority: high", None), (lamp, "Kind: light", "Priority: low", "Priority: medium")]):
        z = r * 50; say = full(-152, kind, f"yes{r}", "#1E8E4E", "#fff") ; say2 = full(-88, last or prio, f"sure{r}", AMBER if last else "#1E8E4E", "#241400" if last else "#fff")
        body += (f'<g transform="translate(566 500)"><g class="ride{r}"><rect x="-160" y="-356" width="330" height="346" rx="26" fill="#000" opacity=".2"/><rect x="-166" y="-370" width="332" height="350" rx="26" fill="{card}"/><g clip-path="url(#ph)">{photo}<g class="scan{r}" opacity="0"><rect x="-146" y="-372" width="292" height="46" fill="#4FD3CA" opacity=".45"/><rect x="-146" y="-330" width="292" height="5" fill="#fff"/></g></g>'
                 f'{tag(-152, kind, f"ta{r}", say)}{tag(-88, prio, f"tb{r}", say2)}</g></g>')
        far = -960
        css += f".ride{r}{{transform:translateX({-20 if r == 0 else far}px);animation:ride{r} {D}s cubic-bezier(.5,0,.3,1) infinite}}" + keys(f"ride{r}", (f"0 {z}", f"transform:translateX({far}px)") if z else (0, f"transform:translateX({far}px)"), (f"{z+6} {z+21}", "transform:translateX(-20px)"), (f"{z+26} {z+42}", "transform:translateX(196px)"), (f"{z+49} 100", "transform:translateX(900px)"))
        css += f".scan{r}{{animation:scan{r} {D}s ease-in-out infinite}}" + keys(f"scan{r}", (f"0 {z+6}", "opacity:0;transform:none"), (z+7, "opacity:1;transform:none"), (z+10, "opacity:1;transform:translateY(190px)"), (z+13, "opacity:1;transform:none"), (f"{z+14} 100", "opacity:0;transform:none"))
        for c, a in ((f"ta{r}", z+14.5), (f"tb{r}", z+16.5)): css += f".{c}{{animation:{c} {D}s ease-out infinite}}" + keys(c, (f"0 {a}", "transform:scale(0)"), (a+1, "transform:scale(1.1)"), (f"{a+2} 100", "transform:none"))
        for c, a in ((f"yes{r}", z+30.5), (f"sure{r}", z+(37 if last else 30.5))): css += f".{c}{{animation:{c} {D}s ease-out infinite}}" + keys(c, (f"0 {a}", "opacity:0;transform:scale(.8)"), (a+.8, "opacity:1;transform:scale(1.1)"), (f"{a+2} 100", "opacity:1;transform:none"))
    # the person who decides: one stamp the first time, two the second time
    stamp = f'<g transform="translate(-86 -96)"><rect x="-11" y="-50" width="22" height="36" rx="9" fill="#8A6242"/><circle cy="-54" r="16" fill="#8A6242"/><rect x="-30" y="-18" width="60" height="20" rx="7" fill="#1E8E4E"/></g>'
    body += f'<g transform="translate(1034 470) scale(1.42)"><ellipse cx="0" cy="2" rx="60" ry="11" fill="#000" opacity=".2"/><g class="who" style="transform-origin:0 0">{person(TEAL, skin="#D9A273", hat=HAIR("#33251E") + GLASSES, left=(-78, -100), larm=stamp, lcls="stamp", head="mind")}</g></g>'
    hits = [30.5, 80.5, 87]; ks = [("0 27", "transform:none")]
    for h in hits: ks += [(h - 1.6, "transform:rotate(28deg)"), (h, "transform:rotate(-9deg)"), (h + 1, "transform:rotate(-6deg)"), (f"{h+2.6} {(80.5-3.5) if h < 40 else 84 if h < 85 else 100}", "transform:none")]
    css += f".stamp{{animation:stamp {D}s cubic-bezier(.5,0,.3,1) infinite}}" + keys("stamp", *ks)
    css += f".who{{animation:who {D}s ease-out infinite}}" + keys("who", *[k for h in hits for k in ((h - 1.2, "transform:translateY(-8px)"), (h, "transform:scale(1.03,.95)"), (h + 1.4, "transform:none"))], ("0 28 92 100", "transform:none"))
    css += f".mind{{animation:mind {D}s ease-in-out infinite}}" + keys("mind", ("0 82 90 100", "transform:none"), (83.5, "transform:rotate(-9deg)"), (85, "transform:rotate(8deg)"))
    css += ".eyes{animation:eyes 4.6s linear infinite}" + keys("eyes", ("0 92", "transform:none"), (95, "transform:scaleY(.1)"), ("98 100", "transform:none"))
    body += text("The AI suggests.", 48, 638, 46, t["ink"], 700) + text("A person decides.", 1152, 638, 46, t["ink"], 700, "end")
    return svg(W, H, "A small robot reads a report and suggests its kind and priority. A person stamps the decision, and changes the priority of the second report. The AI suggests, a person decides.", css, body, defs)

# ------------------------------------------------------------------ how the parts connect
def iso(x, y, z=0): return (x - y) * .866, (x + y) * .5 - z
def face(pts, fill, extra=""): return f'<path d="M{"L".join(f"{n(round(a, 1))} {n(round(b, 1))}" for a, b in pts)}Z" fill="{fill}" {extra}/>'
def block(w, d, h, left, right, top, z=0, x=0, y=0):
    """A box on the ground; its front corner is at (x+w, y+d)."""
    a, b, c, e = (x, y + d), (x + w, y + d), (x + w, y), (x, y)
    return (face([iso(*a, z), iso(*b, z), iso(*b, z + h), iso(*a, z + h)], left) + face([iso(*b, z), iso(*c, z), iso(*c, z + h), iso(*b, z + h)], right) + face([iso(*a, z + h), iso(*b, z + h), iso(*c, z + h), iso(*e, z + h)], top))
def win(side, u, v, w, h, fill, x=0, y=0, W=0, Dp=0):
    """A window on the left face (side 0, along x) or the right face (side 1, along y)."""
    p = [(u, v), (u + w, v), (u + w, v + h), (u, v + h)]
    return face([iso(x + a, y + Dp, b) if side == 0 else iso(x + W, y + Dp - a, b) for a, b in p], fill)

def parts(t):
    W, H, D = 1200, 800, 18
    night = t["name"] == "dark"
    sand, sand2, roof, glass, lit = ("#EBD5B0", "#D6BC93", "#F4E6CB", "#1D4C52", "#1D4C52") if not night else ("#A99B84", "#8B7E69", "#C1B49C", "#12201F", "#FFD98A")
    css = BOX + BEACON
    body = f'<rect width="{W}" height="{H}" fill="{t["bg"]}"/>'
    A, B, C, y1, y2 = 176, 590, 1000, 338, 632
    rd = f"M{A} {y1}H{C}M{B} {y1}V{y2}M{B} {y2}H{C}"
    body += f'<path d="{rd}" fill="none" stroke="{"#fff" if not night else "#3B494B"}" stroke-width="68" stroke-linecap="round"/><path d="{rd}" fill="none" stroke="{ROAD}" stroke-width="58" stroke-linecap="round"/><path d="{rd}" fill="none" stroke="{AMBER}" stroke-width="4" stroke-dasharray="20 17"/>'
    pad = lambda x, y: f'<ellipse cx="{x}" cy="{y}" rx="128" ry="50" fill="{t["tint"]}"/>'
    cars = [("one", f"M{A} {y1-13}H{C}", "#4FD3CA", 1, 20, 0), ("two", f"M{C} {y1+13}H{A}", "#4FD3CA", 26, 45, 0), ("three", f"M{B-13} {y1}V{y2-13}H{C}", AMBER, 12, 30, 0), ("four", f"M{C} {y2+13}H{B+13}V{y1}", AMBER, 38, 56, 0)]
    for c, d, col, a, b, _ in cars:
        body += f'<g class="{c}"><rect x="-19" y="-10" width="40" height="22" rx="7" fill="#000" opacity=".3"/><rect x="-20" y="-11" width="40" height="22" rx="7" fill="{col}"/><rect x="2" y="-8" width="9" height="16" rx="3" fill="#12201F"/><rect x="-14" y="-7" width="8" height="14" rx="3" fill="#12201F" opacity=".5"/></g>'
        css += f".{c}{{offset-path:path('{d}');offset-distance:50%;animation:{c} {D}s cubic-bezier(.45,0,.4,1) infinite}}" + keys(c, (f"0 {a}", "offset-distance:0%"), (f"{b} 100", "offset-distance:100%"))
    # browser: a phone with a pin
    body += pad(A, y1 + 14) + f'<g transform="translate({A} {y1+12})"><rect x="-62" y="-196" width="124" height="204" rx="24" fill="#0B0E0F" stroke="{t["line"]}" stroke-width="3"/><rect x="-52" y="-186" width="104" height="184" rx="16" fill="#DCEBEA"/><path d="M-52 -96l104-44M-52 -40l104 12M-14 -186l22 184" stroke="#fff" stroke-width="13"/><path d="M-52 -96l104-44" stroke="{AMBER}" stroke-width="3" stroke-dasharray="9 7"/><g class="bob">{pin(4, -78, 1.05, TEAL, DOT)}</g></g>'
    css += ".bob{animation:bob 18s ease-in-out infinite}" + keys("bob", ("0 3 9 100", "transform:none"), (5, "transform:translateY(-16px)"))
    # website: the city hall
    hall = block(150, 96, 16, "#E3D3B4" if not night else "#8F846F", "#CDB992" if not night else "#776C59", roof) + block(134, 80, 84, sand, sand2, roof, 16, 8, 8)
    hall += "".join(win(0, 16 + i * 30, 30, 15, 26, lit, 8, 8, 134, 80) + win(0, 16 + i * 30, 66, 15, 22, glass, 8, 8, 134, 80) for i in range(4)) + "".join(win(1, 12 + i * 24, 30, 13, 26, lit if i == 1 else glass, 8, 8, 134, 80) + win(1, 12 + i * 24, 66, 13, 22, lit if i == 0 else glass, 8, 8, 134, 80) for i in range(3))
    hall += block(142, 88, 8, TEAL, "#0A5F67", "#4FA9AF", 100, 4, 4) + block(46, 34, 30, sand, sand2, TEAL, 108, 50, 30)
    fx, fy = iso(73, 47, 138); hall += f'<path d="M{fx:.0f} {fy:.0f}v-48" stroke="#12201F" stroke-width="5" stroke-linecap="round"/><path class="flag" style="transform-origin:{fx:.0f}px {fy-34:.0f}px" d="M{fx+2:.0f} {fy-47:.0f}q16 -7 30 0t28 0v24q-14 7-28 0t-30 0z" fill="{AMBER}"/>'
    body += pad(B, y1 + 6) + f'<g transform="translate({B-23} {y1-82})">{hall}</g>'
    css += ".flag{animation:flag 2.8s ease-in-out infinite}@keyframes flag{50%{transform:skewY(7deg) scaleX(.94)}}"
    # database: three drums
    drum = lambda y, c, c2: f'<path d="M-74 {y}v46a74 28 0 0 0 148 0v-46z" fill="{c}"/><path d="M20 {y+27}v46a74 28 0 0 0 54-27v-46z" fill="#000" opacity=".14"/><ellipse cy="{y}" rx="74" ry="28" fill="{c2}"/>'
    body += pad(C, y1 + 14) + f'<g transform="translate({C} {y1-38})">{drum(0, "#0A5F67", "#4FA9AF")}<g class="d2">{drum(-54, TEAL, "#6CC3C6")}</g><g class="d3">{drum(-108, "#1A949E", "#8FE0DA")}<circle class="led" cx="-42" cy="-68" r="7" fill="#FFC95C"/></g></g>'
    css += ".d2{animation:d2 18s ease-in-out infinite}.d3{animation:d3 18s ease-in-out infinite}" + keys("d2", ("0 20 27 100", "transform:none"), (22.5, "transform:translateY(-8px)")) + keys("d3", ("0 20 27 100", "transform:none"), (22.5, "transform:translateY(-20px)")) + ".led{animation:beacon 1.2s steps(2,end) infinite}"
    gone = f"{{animation:dim {D}s linear infinite}}" + keys("dim", ("0 60", "filter:grayscale(0) brightness(1)"), ("64 86", "filter:grayscale(1) brightness(.62)"), ("90 100", "filter:grayscale(0) brightness(1)")); css += ".dim" + gone
    # AI service: an observatory with the R tile
    body += pad(B, y2 + 8) + f'<g class="dim"><g transform="translate({B} {y2-2})"><path d="M-70 -84v70a70 26 0 0 0 140 0v-70z" fill="{"#F3F6F5" if not night else "#8F9C9C"}"/><path d="M24 -60v72a70 26 0 0 0 46-26v-70z" fill="#000" opacity=".1"/><path d="M-76 -84a76 72 0 0 1 152 0 76 26 0 0 1-152 0z" fill="{"#fff" if not night else "#A9B6B6"}"/><path d="M-76 -84a76 26 0 0 0 152 0v9a76 26 0 0 1-152 0z" fill="{TEAL}"/><g transform="scale(-1 1)"><g class="scope" style="transform-origin:0 -120px"><path d="M-9 -150L6 -112 40 -128 22 -178z" fill="#12201F"/><path d="M-13 -150l38-34 8 12-40 30z" fill="{AMBER}"/></g></g>{tile(-29, -68, 58)}</g></g>'
    css += ".scope{animation:scope 18s ease-in-out infinite}" + keys("scope", ("0 24", "transform:none"), (29, "transform:rotate(14deg)"), (35, "transform:rotate(-8deg)"), ("41 60", "transform:none"), ("65 86", "transform:rotate(24deg)"), ("91 100", "transform:none"))
    # the local model: a llama at home
    house = block(118, 92, 66, sand, sand2, roof) + win(0, 14, 0, 30, 44, "#6B4A2F", 0, 0, 118, 92) + win(0, 62, 18, 34, 28, lit, 0, 0, 118, 92) + win(1, 16, 18, 24, 28, glass, 0, 0, 118, 92) + win(1, 52, 18, 24, 28, lit, 0, 0, 118, 92)
    llama = '<g class="llama" style="transform-origin:0 0"><path d="M-22 4V-62q0-30 30-30 12 0 20 8l22 6q9 3 8 13-1 11-13 12l-17 2v53z" fill="#F7EBD8"/><path d="M-22 4V-62q0-6 2-11 8 8 10 24t-2 53z" fill="#DCC7A6"/><path d="M-6 -90l-7-27q9-3 14 7l5 18zM12 -92l1-26q10 1 11 12l-1 16z" fill="#E6D3B4"/><circle cx="20" cy="-70" r="4.500" fill="#1A2322"/><path d="M47 -73l6 3" stroke="#1A2322" stroke-width="4" stroke-linecap="round"/><path d="M-22 -14h50v-13h-50z" fill="#F2A541"/></g>'
    hx, hy = iso(50, 36, 66)
    body += pad(C, y2 + 8) + f'<g class="dim"><g transform="translate({C-11} {y2-82})">{house}<g transform="translate({hx:.0f} {hy+16:.0f}) scale(1.02)">{llama}</g></g></g>'
    css += ".llama{animation:llama 18s ease-in-out infinite}" + keys("llama", ("0 30 41 60 92 100", "transform:none"), (32, "transform:translateY(-14px) rotate(-5deg)"), (35, "transform:rotate(5deg)"), (38, "transform:translateY(-9px) rotate(-4deg)"), ("64 86", "transform:translateY(15px) rotate(3deg)"), (89, "transform:translateY(-16px) rotate(-5deg)"))
    for j, (zx, zy, zs) in enumerate([(C+62, y2-176, 34), (C+90, y2-206, 44), (C+124, y2-240, 56)]):   # it sleeps
        body += f'<g class="z{j}" opacity="0">{text("z", zx, zy, zs, t["accent"], 800)}</g>'
        css += f".z{j}{{animation:z{j} {D}s ease-out infinite}}" + keys(f"z{j}", (f"0 {63+j*1.4:.1f}", "opacity:0;transform:translate(-12px,18px)"), *[(f"{65+j*1.4+k*7:.1f}", "opacity:1;transform:none") if h else (f"{69.6+j*1.4+k*7:.1f}", "opacity:0;transform:translate(8px,-14px)") for k in range(3) for h in (1, 0)], (100, "opacity:0"))
    # one question finds the gate closed and goes back to the website
    body += f'<g class="five" opacity="0"><rect x="-20" y="-11" width="40" height="22" rx="7" fill="{AMBER}" transform="rotate(90)"/><rect x="-8" y="2" width="16" height="9" rx="3" fill="#12201F"/></g>'
    css += f".five{{animation:five {D}s cubic-bezier(.4,0,.3,1) infinite}}" + keys("five", ("0 62", f"opacity:0;transform:translate({B}px,{y1+14}px)"), (63, f"opacity:1;transform:translate({B}px,{y1+14}px)"), ("67 71", f"opacity:1;transform:translate({B}px,{y1+66}px)"), (75, f"opacity:1;transform:translate({B}px,{y1+14}px)"), ("76 100", f"opacity:0;transform:translate({B}px,{y1+14}px)"))
    arm = "".join(f'<rect x="{4+k*24}" y="-6" width="12" height="12" fill="#D9493A"/>' for k in range(4))
    body += f'<g transform="translate({B-50} {y1+90})"><rect x="-8" y="-14" width="16" height="44" rx="6" fill="#4B585B"/><g class="gate" style="transform-origin:0 0"><rect x="-4" y="-7" width="104" height="14" rx="6" fill="#fff"/>{arm}</g><circle r="9" fill="{AMBER}"/></g>'
    css += f".gate{{transform:rotate(-122deg);animation:gate {D}s ease-in-out infinite}}" + keys("gate", ("0 60", "transform:rotate(-122deg)"), (63.5, "transform:rotate(3deg)"), ("64.500 86", "transform:none"), ("90 100", "transform:rotate(-122deg)"))
    css += f".sign{{transform-origin:0 100px;animation:sign {D}s ease-out infinite}}" + keys("sign", ("0 74", "transform:none"), (76, "transform:scale(1.12) rotate(-3deg)"), (78, "transform:scale(1.04) rotate(3deg)"), (80, "transform:scale(1.09) rotate(-2deg)"), ("83 100", "transform:none"))
    # the gate and the detour
    body += f'<g transform="translate({B+66} {y1+132})"><circle r="32" fill="{t["card"]}" stroke="{AMBER}" stroke-width="5"/>{icon("key", 0, 0, 34, t["ink"])}{text("shared key", 48, 12, 36, t["ink"], 600)}</g>'
    body += f'<g transform="translate({A} {y2-26})"><g class="sign"><rect x="-108" y="40" width="12" height="70" rx="5" fill="#8A6242"/><rect x="96" y="40" width="12" height="70" rx="5" fill="#8A6242"/><rect x="-140" y="-88" width="280" height="150" rx="20" fill="{AMBER}"/><rect x="-129" y="-77" width="258" height="128" rx="12" fill="none" stroke="#241400" stroke-width="4"/>{text("AI is off?", 0, -26, 38, "#241400", 800, "middle")}{text("Plain rules", 0, 10, 34, "#241400", 600, "middle")}{text("take over", 0, 42, 34, "#241400", 600, "middle")}</g></g>' + cone(A - 118, y2 + 92, 1.05) + cone(A + 122, y2 + 92, 1.05)
    for s, sub, x, y in [("Browser", "phone or desk", A, 58), ("Website", "ASP.NET Core", B, 58), ("SQL Server", "data, city by city", C, 58), ("AI service", "Python, FastAPI", B, 722), ("Ollama", "local model", C, 722)]:
        body += text(s, x, y, 42, t["ink"], 700, "middle") + text(sub, x, y + 42, 34, t["muted"], 500, "middle", -.01)
    return svg(W, H, "How the parts connect: the browser talks to the website (ASP.NET Core). The website keeps its data in SQL Server and asks the AI service (Python, FastAPI) with a shared key. The AI service uses a local model in Ollama. When the AI is off, plain rules take over.", css, body)

# ------------------------------------------------------------------ the road through Jordan
def jordan(t):
    W, H, D = 1200, 1010, 22
    spots = {"Irbid": (190, 74), "Amman": (232, 318), "Zarqa": (356, 250), "Aqaba": (108, 742), "Salt": (92, 288), "Madaba": (160, 396), "Jerash": (226, 188), "Ajloun": (92, 156), "Mafraq": (366, 136), "Karak": (150, 490), "Tafilah": (132, 572), "Ma\u2019an": (220, 652)}
    P = {k: (118 + (x - 92) * 2.02, 74 + (y - 74) * 1.29) for k, (x, y) in spots.items()}
    roads = "Irbid-Ajloun Irbid-Jerash Irbid-Mafraq Ajloun-Jerash Jerash-Amman Mafraq-Zarqa Zarqa-Amman Salt-Amman Amman-Madaba Madaba-Karak Karak-Tafilah Tafilah-Ma\u2019an Ma\u2019an-Aqaba".split()
    d = "".join("M{:.0f} {:.0f}L{:.0f} {:.0f}".format(*P[a], *P[b]) for a, b in (r.split("-") for r in roads))
    body = f'<rect width="{W}" height="{H}" fill="{t["bg"]}"/><path d="{d}" fill="none" stroke="{"#fff" if t["name"]=="light" else "#3B494B"}" stroke-width="50" stroke-linecap="round"/><path d="{d}" fill="none" stroke="{ROAD}" stroke-width="40" stroke-linecap="round"/><path d="{d}" fill="none" stroke="{AMBER}" stroke-width="4" stroke-dasharray="17 14"/>'
    # two seas, the columns of Jerash, the castle of Karak, the desert and the beach of Aqaba
    day = t["name"] == "light"; sea, foam = ("#A9D6DB", "#fff") if day else ("#1D454C", "#4E8A92"); s1, s2, s3 = ("#EBD5B0", "#D6BC93", "#F4E6CB") if day else ("#8B7E69", "#6F6453", "#A99B84")
    land = f'<path d="M78 430q44 4 40 56t-10 74q-4 34-6 62-8 46-42 34-30-14-22-66 4-34-2-62-14-92 42-98z" fill="{sea}"/><path d="M0 968q60-30 130-20t150 14q90 10 130 48H0z" fill="{sea}"/>'
    land += "".join(f'<path class="sea" style="animation-delay:-{i*1.3}s" d="M{x} {y}q9-9 18 0t18 0" fill="none" stroke="{foam}" stroke-width="5" stroke-linecap="round"/>' for i, (x, y) in enumerate([(58, 482), (48, 548), (54, 610), (24, 988), (196, 990)]))
    pillar = lambda x, h: f'<rect x="{x-7}" y="{-h}" width="14" height="{h}" fill="{s1}"/><rect x="{x+2}" y="{-h}" width="5" height="{h}" fill="{s2}"/><rect x="{x-11}" y="{-h-8}" width="22" height="9" rx="2" fill="{s3}"/><rect x="{x-11}" y="-5" width="22" height="7" rx="2" fill="{s2}"/>'
    land += f'<g transform="translate(548 262)"><ellipse cy="2" rx="70" ry="11" fill="{t["tint"]}"/>{pillar(-42, 62)}{pillar(-14, 62)}{pillar(14, 62)}{pillar(42, 40)}<rect x="-56" y="-80" width="84" height="12" rx="3" fill="{s3}"/></g>'
    wall = "".join(f'<rect x="{x}" y="-62" width="12" height="12" fill="{s1}"/>' for x in range(-66, 60, 24))
    land += f'<g transform="translate(424 628)"><ellipse cy="2" rx="92" ry="13" fill="{t["tint"]}"/><rect x="-66" y="-52" width="132" height="52" fill="{s1}"/>{wall}<rect x="26" y="-88" width="44" height="88" fill="{s2}"/><path d="M26 -98h10v10h-10zM43 -98h10v10h-10zM60 -98h10v10h-10z" fill="{s2}"/><path d="M-22 0v-22a13 13 0 0 1 26 0v22z" fill="{ROAD}"/><path d="M48 -98v-36" stroke="{t["muted"]}" stroke-width="4" stroke-linecap="round"/><path class="flag" style="transform-origin:48px -122px" d="M50 -133q12-5 22 0t20 0v18q-10 5-20 0t-22 0z" fill="{AMBER}"/></g>'
    land += f'<g transform="translate(540 866)"><path d="M-170 14q50-54 110-30 40-44 104-16 40 10 76 46z" fill="{s3 if day else "#5F563F"}"/><path d="M-60 -16q30 10 44 30h-154q50-54 110-30z" fill="{s1 if day else "#4F4836"}"/><path d="M4 14l44-52 44 52z" fill="#3B494B"/><path d="M36 14l12-52 14 52z" fill="{AMBER}"/><path d="M-6 14h108" stroke="#2A3234" stroke-width="5" stroke-linecap="round"/></g>'
    palm = lambda x, y, k: f'<g transform="translate({x} {y}) scale({k})"><path d="M0 0q6-34 0-66" stroke="#8A6242" stroke-width="9" fill="none" stroke-linecap="round"/><g class="palm" style="transform-origin:0 -66px" fill="{"#5FA35C" if day else "#3F6B4A"}"><path d="M0 -66q-34-22-50 10 26-14 50-10zM0 -66q34-22 50 10-26-14-50-10zM0 -66q-18-34-46-24 28 4 46 24zM0 -66q18-34 46-24-28 4-46 24z"/></g></g>'
    land += palm(278, 958, 1) + palm(322, 976, .74) + palm(46, 900, .8)
    land += f'<g transform="translate(330 992)"><g class="boat"><path d="M-34 -8h68l-12 18h-44z" fill="#F6F9F8" stroke="{t["line"]}" stroke-width="2"/><path d="M-2 -12v-50l34 50z" fill="{AMBER}"/><path d="M-8 -12v-40l-22 40z" fill="#4FD3CA"/></g></g>'
    body = body.replace('/><path d="M', "/>" + land + '<path d="M', 1)
    trip = ["Irbid", "Jerash", "Amman", "Madaba", "Karak", "Tafilah", "Ma\u2019an", "Aqaba"]
    pts = [q for a, b in zip(trip, trip[1:]) for q in line(P[a], P[b], 40)]
    td = "M" + "L".join(f"{P[c][0]:.0f} {P[c][1]:.0f}" for c in trip); go, end = 4, 60
    css = BOX + BEACON + f".truck{{offset-path:path('{td}');offset-distance:7%;animation:truck {D}s cubic-bezier(.3,.1,.6,1) infinite}}" + keys("truck", (f"0 {go}", "offset-distance:0%"), (f"{end} 100", "offset-distance:100%"))
    puffs = "".join(f'<circle class="puff" style="animation-delay:-{j*.5}s" cx="-52" cy="{j*6-6}" r="8" fill="#C9D3D2" opacity="0"/>' for j in range(3))
    css += ".puff{transform-box:fill-box;transform-origin:center;animation:puff 1.5s ease-out infinite}@keyframes puff{0%{opacity:.55;transform:none}100%{opacity:0;transform:translateX(-34px) scale(1.9)}}"
    body += f'<g class="truck">{puffs}{truck_top(.86)}</g>'
    css += ".sea{animation:sea 3.6s ease-in-out infinite}@keyframes sea{50%{transform:translateX(12px);opacity:.45}}.palm{animation:palm 4.4s ease-in-out infinite}@keyframes palm{50%{transform:rotate(7deg)}}.boat{animation:boat 7s ease-in-out infinite}@keyframes boat{0%,100%{transform:rotate(-4deg)}50%{transform:translate(26px,-5px) rotate(4deg)}}.flag{animation:flag 2.6s ease-in-out infinite}@keyframes flag{50%{transform:skewY(8deg) scaleX(.92)}}.live{animation:live 3.2s ease-out infinite}@keyframes live{0%{opacity:.8;transform:none}70%,100%{opacity:0;transform:scale(1.35,1.7)}}"
    # when does the truck pass each city? the easing is close enough to a straight line for a small nod
    when = dict(zip(trip, [go + p / 100 * (end - go) for p in lengths(pts, [P[c] for c in trip])]))
    for i, (c, (x, y)) in enumerate(P.items()):
        live = c == "Irbid"; w = width(c, 38, 700) + (96 if live else 48)
        fill, ink = (("#12201F", "#fff") if t["name"] == "light" else ("#F1F5F4", "#12201F")) if live else (t["card"], t["ink"])
        a = when.get(c)
        body += f'<g transform="translate({n(round(x,1))} {n(round(y,1))})">{f'<rect class="live" x="{-w/2:.0f}" y="-33" width="{w:.0f}" height="66" rx="33" fill="none" stroke="{t["accent"]}" stroke-width="5" opacity="0"/>' if live else ""}<g class="c{i}"><rect x="{n(round(-w/2,1))}" y="-33" width="{n(round(w,1))}" height="66" rx="33" fill="{fill}" stroke="{t["accent"] if live else t["muted"]}" stroke-width="{4 if live else 3}" {"" if live else "stroke-dasharray=" + chr(34) + "9 7" + chr(34)}/>'
        body += (f'<circle cx="{n(round(-w/2+34,1))}" cy="0" r="17" fill="#1E8E4E"/>{TICK(-w/2+34, 0, 17, "#fff", 4)}{text(c, -w/2+62, 14, 38, ink)}' if live else text(c, 0, 14, 38, ink, 600, "middle")) + "</g></g>"
        if a is not None and not live: css += f".c{i}{{animation:c{i} {D}s ease-out infinite}}" + keys(f"c{i}", (f"0 {a-1:.1f}", "transform:none"), (f"{a+.8:.1f}", "transform:translateY(-10px) scale(1.1)"), (f"{a+2.6:.1f} 100", "transform:none"))
    # the sign: what it takes to open a city
    x, y = 768, 300; steps = ["City", "Areas", "Departments", "People", "Check"]
    body += f'<rect x="{x+48}" y="{y+500}" width="18" height="170" rx="6" fill="#7A8A8B"/><rect x="{x+330}" y="{y+500}" width="18" height="170" rx="6" fill="#7A8A8B"/><rect x="{x}" y="{y}" width="396" height="540" rx="30" fill="{TEAL}"/><rect x="{x+12}" y="{y+12}" width="372" height="516" rx="21" fill="none" stroke="#fff" stroke-width="5"/>{text("Open a city", x+198, y+84, 46, "#fff", 700, "middle")}'
    for i, s in enumerate(steps):
        yy = y + 160 + i * 76; a = 62 + i * 4
        body += f'<circle cx="{x+60}" cy="{yy}" r="23" fill="none" stroke="#fff" stroke-width="4"/><g class="st{i}"><circle cx="{x+60}" cy="{yy}" r="23" fill="#FFC95C"/>{TICK(x+60, yy, 23, "#241400", 5)}</g>{text(s, x+100, yy+14, 40, "#fff", 600)}'
        css += f".st{i}{{transform-origin:{x+60}px {yy}px;animation:st{i} {D}s ease-out infinite}}" + keys(f"st{i}", (f"0 {a}", "transform:scale(0)"), (a+1.4, "transform:scale(1.25)"), (f"{a+2.4} 95", "transform:scale(1)"), ("97 100", "transform:scale(0)"))
    body += cone(x + 20, y + 668, 1.2) + cone(x + 376, y + 668, 1.2)
    return svg(W, H, "Jordan as one road from Irbid to Aqaba. Irbid is open. Ajloun, Jerash, Mafraq, Zarqa, Salt, Amman, Madaba, Karak, Tafilah, Ma\u2019an and Aqaba are getting ready. A sign lists what a new city needs: city, areas, departments, people and a check.", css, body)

# ------------------------------------------------------------------ the line between chapters
def road(t):
    W, H, D, G, hx = 1200, 112, 16, 94, 760
    css = BEACON
    body = f'<rect y="74" width="{W}" height="38" fill="{ROAD}"/><path d="M0 {G}H{W}" stroke="{AMBER}" stroke-width="4" stroke-dasharray="26 22"/>'
    body += f'<g class="hole"><ellipse cx="{hx}" cy="{G}" rx="44" ry="11" fill="#6B6259"/><ellipse cx="{hx}" cy="{G+1}" rx="37" ry="8" fill="#0D1213"/><ellipse cx="{hx+4}" cy="{G+3}" rx="22" ry="4" fill="#7FB9C0"/></g><g class="patch" opacity="0"><path d="M{hx-52} {G+9}l10-19h84l10 19z" fill="#465255"/></g><g transform="translate({hx} {G-10})"><g class="good" opacity="0">{pin(0, 0, .8, "#1E8E4E", TICK(0, -47, 30, "#fff", 6))}</g></g>'
    # the first two bounce over the hole, the truck stops, fixes it and goes on
    go = lambda a, b, x: a + (b - a) * (x + 90) / 1420
    for c, art, a, b in [("a", car_side("#4FD3CA", .92), 2, 34), ("b", car_side("#F2B92E", .92, True), 9, 41)]:
        h = go(a, b, hx)
        body += f'<g transform="translate(0 {G})"><g class="{c}"><g class="{c}j">{art}</g></g></g>'
        css += f".{c}{{transform:translateX({560 if c == 'a' else 400}px);animation:{c} {D}s linear infinite}}.{c}j{{animation:{c}j {D}s ease-out infinite}}" + keys(c, (f"0 {a}", "transform:translateX(-90px)"), (f"{b} 100", "transform:translateX(1330px)")) + keys(c + "j", (f"0 {h-1.8:.1f}", "transform:none"), (f"{h:.1f}", "transform:translateY(-26px) rotate(-7deg)"), (f"{h+1.6:.1f}", "transform:translateY(3px) rotate(4deg)"), (f"{h+2.6:.1f}", "transform:translateY(-5px)"), (f"{h+3.4:.1f} 100", "transform:none"))
    body += f'<g transform="translate(0 {G})"><g class="c">{truck_side(.98)}</g></g>'
    css += f".c{{transform:translateX(180px);animation:c {D}s cubic-bezier(.4,0,.3,1) infinite}}" + keys("c", ("0 20", "transform:translateX(-90px)"), ("48 62", f"transform:translateX({hx-116}px)"), ("84 100", "transform:translateX(1330px)"))
    for j, (dx, dy) in enumerate([(-34, -26), (0, -44), (36, -28)]):
        body += f'<circle class="d{j}" cx="{hx+dx*.5:.0f}" cy="{G-6}" r="10" fill="#CDBFA6" opacity="0"/>'
        css += f".d{j}{{transform-box:fill-box;transform-origin:center;animation:d{j} {D}s ease-out infinite}}" + keys(f"d{j}", (f"0 {50+j}", "opacity:0;transform:none"), (51.5 + j, "opacity:.95"), (f"{57+j} 100", f"opacity:0;transform:translate({dx}px,{dy}px) scale(1.7)"))
    css += f".hole{{animation:hole {D}s linear infinite}}.patch{{animation:patch {D}s linear infinite}}" + keys("hole", ("0 55", "opacity:1"), ("58 96", "opacity:0"), (100, "opacity:1")) + keys("patch", ("0 55", "opacity:0"), ("58 96", "opacity:1"), (100, "opacity:0"))
    css += f".good{{animation:good {D}s ease-out infinite}}" + keys("good", ("0 58", "opacity:0;transform:scale(0)"), (60, "opacity:1;transform:scale(1.2)"), ("62 94", "opacity:1;transform:none"), ("96 100", "opacity:0;transform:scale(0)"))
    return svg(W, H, "", css, body).replace('rx="32"', 'rx="14"')

# ------------------------------------------------------------------ the card people see when the link is shared (a still picture, 1280 x 640)
def share():
    t, k, top = THEMES["dark"], 1280 / 1200, 44
    inner = re.sub(r'^<svg [^>]*>', f'<svg y="{top}" width="1280" height="{432*k:.1f}" viewBox="0 0 1200 432">', hero(t)).replace('rx="32"', "", 1); low = top + 432 * k
    body = f'<rect width="1280" height="640" fill="{t["bg"]}"/><rect y="{low-60:.0f}" width="1280" height="200" fill="{ROAD}"/>{inner}'
    body += f'<path d="M0 {low+3:.0f}H1280" stroke="{PAINT}" stroke-width="4" stroke-dasharray="44 34" opacity=".55"/>'
    body += text("Report street problems in Jordan\u2019s cities", 640, low + 86, 50, PAINT, 600, "middle")
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1280 640" width="1280" height="640">{body}</svg>'

ALL = dict(hero=hero, city=city, journey=journey, cast=cast, peek=peek, pocket=pocket, ai=ai, parts=parts, jordan=jordan, road=road)
if __name__ == "__main__":
    if "share" in sys.argv: (HERE / "share.svg").write_text(share(), "utf8"); sys.exit("share.svg is written. Open it in a browser with reduced motion and save it as ../share.png")
    for name in sys.argv[1:] or ALL:
        for t in THEMES.values():
            f = OUT / ("road.svg" if name == "road" else f"{name}-{t['name']}.svg"); f.write_text(ALL[name](t), "utf8"); print(f.name, f.stat().st_size // 1024, "KB")
