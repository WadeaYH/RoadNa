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

# ------------------------------------------------------------------ the header
def hero(t):
    W, H, k, ox, oy, D = 1200, 780, .5876, 190, 92, 15
    at = lambda a, b: (ox + (a * 1.5 - 162) * k, oy + (b * 1.5 - 46) * k)
    day = t["name"] == "light"
    pins = [("road", (524, 331), 4, 42), ("road", (1138, 467), 6.5, 34), ("drain", (635, 709), 9, 50), ("lamp", (313, 470), 11.5, 55), ("bag", (598, 506), 14, 59)]
    routes = [[(1012, 628), (998, 652), (1058, 692), (1120, 640), (1180, 592), (1215, 556), (1216, 512), (1180, 486), (1150, 470)],
              [(1012, 628), (998, 652), (870, 566), (745, 484), (640, 408), (545, 345)],
              [(1012, 628), (998, 652), (870, 566), (730, 478), (640, 540), (532, 612), (585, 664), (622, 696)]]
    road = lambda r: "M" + "L".join(f"{n(round(x, 1))} {n(round(y, 1))}" for x, y in (at(*p) for p in r))
    css = BOX + BEACON + f".draw{{animation:draw 1.8s ease-out both}}@keyframes draw{{from{{stroke-dashoffset:210}}}}.car{{offset-path:path('{R_PATH}');offset-distance:46%;animation:car {D}s cubic-bezier(.45,0,.3,1) infinite}}"
    css += keys("car", ("0 3", "offset-distance:2%;opacity:0"), (5, "offset-distance:2%;opacity:1"), (40, "offset-distance:98%;opacity:1"), ("44 100", "offset-distance:98%;opacity:0"))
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
    body += f'<g transform="translate(40 34) scale(1.72)" fill="none" stroke-linecap="round" stroke-linejoin="round"><path class="draw" d="{R_PATH}" stroke="{t["ink"]}" stroke-width="12" stroke-dasharray="210"/><path d="{R_PATH}" stroke="{AMBER}" stroke-width="2" stroke-dasharray="5 4.5"/><g class="car"><rect x="-5" y="-3.200" width="10" height="6.400" rx="2.200" fill="#4FD3CA"/><rect x="0" y="-2.400" width="2.600" height="4.800" rx="1" fill="#0B0E0F"/></g></g>'
    body += text("oadNa", 122, 128, 108, t["ink"], 700, track=-.035) + text("JO", 446, 72, 38, t["accent"], 800)
    for i, s in enumerate(["Spot it.", "Snap it.", "Watch it", "get fixed."]):
        body += text(s, 56, 566 + i * 56, 50, t["ink"], 700, track=-.025)
    return svg(W, H, "RoadNa JO. Spot it. Snap it. Watch it get fixed. A small 3D city where orange pins mark street problems, crews drive to them and the pins turn green.", css, body, defs)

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
        if s: body += f'<g transform="translate({x} {y}) scale({s})"><ellipse cx="4" cy="6" rx="30" ry="9" fill="#000" opacity=".12"/><rect x="-4" y="-26" width="8" height="30" rx="4" fill="#8A6242"/><circle cx="0" cy="-46" r="26" fill="{"#7DB765" if t["name"]=="light" else "#3F6B4A"}"/><circle cx="-9" cy="-54" r="13" fill="{"#98CB7C" if t["name"]=="light" else "#528059"}"/></g>'
    body += f'<path d="{d}" fill="none" stroke="{"#fff" if t["name"]=="light" else "#3B494B"}" stroke-width="94"/><path d="{d}" fill="none" stroke="{ROAD}" stroke-width="82"/><path d="{d}" fill="none" stroke="{AMBER}" stroke-width="5" stroke-dasharray="26 22"/>'
    # what the resident reads is painted on the road
    for s, x, y in [("Received", (xs[0]+xs[1])/2, top), ("In progress", (xs[1]+xs[2])/2, low), ("Fixed", (xs[0]+xs[1])/2, low)]:
        w = width(s, 42, 800, .01) + 34
        body += f'<rect x="{n(round(x-w/2,1))}" y="{y-34}" width="{n(round(w,1))}" height="68" fill="{ROAD}"/>' + text(s, x, y + 15, 42, PAINT, 800, "middle", .01)
    for x, y, r in [((xs[1]+xs[2])/2, top, 0), (1136, 600, 90)]:
        body += f'<g transform="translate({n(x)} {y}) rotate({r})"><rect x="-62" y="-24" width="124" height="48" fill="{ROAD}"/><path d="M-46 0H22M10 -17L46 0 10 17z" stroke="{PAINT}" stroke-width="9" fill="{PAINT}" stroke-linejoin="round"/></g>'
    body += "".join(f'<rect x="{44+c*13}" y="{low-41+r*13.667:.1f}" width="13" height="13.667" fill="{"#F6F9F8" if (c+r)%2 else "#12201F"}"/>' for c in range(3) for r in range(6))
    body += f'<g class="truck">{truck_top(1.18)}</g>'
    defs = '<clipPath id="ph"><rect x="-136" y="-126" width="272" height="186" rx="12"/></clipPath><clipPath id="wipe"><rect class="wipe" x="-136" y="-126" width="272" height="186"/></clipPath>'
    a5 = arrive[4]
    css += f".wipe{{transform:translateX(136px);animation:wipe {D}s cubic-bezier(.5,0,.3,1) infinite}}.bar{{animation:bar {D}s cubic-bezier(.5,0,.3,1) infinite}}"
    css += keys("wipe", (f"0 {a5-2}", "transform:translateX(230px)"), (a5+4, "transform:translateX(24px)"), ("90 95", "transform:translateX(24px)"), (100, "transform:translateX(230px)"))
    css += keys("bar", (f"0 {a5-2}", "transform:translateX(94px)"), (a5+4, "transform:translateX(-112px)"), ("90 95", "transform:translateX(-112px)"), (100, "transform:translateX(94px)"))
    for i, (name, art, x, row, tilt) in enumerate(steps):
        y = 188 if row == 0 else 628; a = arrive[i]
        photo = picture(art, -136, -126, 272, 186) if art else (picture("before", -136, -126, 272, 186) + f'<g clip-path="url(#wipe)">{picture("after", -136, -126, 272, 186)}</g><g class="bar"><path d="M0 -126V60" stroke="#fff" stroke-width="5"/><circle cy="-33" r="17" fill="#fff"/><path d="M-5 -39l-6 6 6 6M5 -39l6 6-6 6" fill="none" stroke="#12201F" stroke-width="3.500" stroke-linecap="round" stroke-linejoin="round"/></g>')
        body += (f'<g transform="translate({x} {y}) rotate({tilt})"><g class="card{i}"><rect x="-146" y="-128" width="300" height="270" rx="20" fill="#000" opacity=".16"/><rect x="-150" y="-140" width="300" height="272" rx="20" fill="{"#fff" if t["name"]=="light" else "#E9EFEE"}"/>'
                 f'<g clip-path="url(#ph)">{photo}</g>{text(name, -132, 108, 42, "#12201F", 700, track=-.02)}<g class="tick{i}"><circle cx="138" cy="-128" r="27" fill="{"#1E8E4E" if i==5 else TEAL}" stroke="#fff" stroke-width="5"/>{TICK(138, -128, 26, "#fff", 6)}</g></g></g>')
        css += f".card{i}{{animation:card{i} {D}s ease-out infinite}}" + keys(f"card{i}", (f"0 {a}", "transform:none"), (a + 1.6, "transform:translateY(-14px) scale(1.06)"), (a + 3.4, "transform:translateY(2px) scale(.99)"), (f"{a+4.6} 100", "transform:none"))
        css += f".tick{i}{{transform-origin:138px -128px;animation:tick{i} {D}s ease-out infinite}}" + keys(f"tick{i}", (f"0 {a+1}", "transform:scale(0)"), (a + 3, "transform:scale(1.25)"), (f"{a+4.4} 95", "transform:scale(1)"), ("97 100", "transform:scale(0)"))
    return svg(W, H, "The trip of a report along one road: snap it, review, send a crew, repair, check, fixed. The resident reads three words on the way: Received, In progress, Fixed.", css, body, defs)

# ------------------------------------------------------------------ the seven roles
def cast(t):
    W, H, D = 1200, 910, 9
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
        y = 346 if row == 0 else 784
        body += f'<g transform="translate({x} {y})"><ellipse cx="0" cy="8" rx="124" ry="28" fill="{t["tint"] if i % 2 == 0 else t["amber_tint"]}"/><ellipse class="shade{i}" cx="0" cy="4" rx="56" ry="12" fill="#000" opacity=".16"/><g transform="scale(1.2)"><g class="p{i}" style="transform-origin:0 0">{art if t["name"] == "light" else art.replace("#2B3A3C", "#566A6D").replace("#1D2829", "#566A6D").replace("#1F1713", "#4A352A")}</g></g>{text(name, 0, 82, 39, ink, 700, "middle")}</g>'
        s = 4 + i * 13
        css += f".p{i}{{animation:p{i} {D}s ease-out infinite}}" + keys(f"p{i}", (f"0 {s}", "transform:none"), (s+1.6, "transform:scale(1.05,.93)"), (s+4, "transform:translateY(-26px) scale(.98,1.04)"), (s+6.4, "transform:scale(1.05,.94)"), (f"{s+8} 100", "transform:none"))
    acts = [(0, -10), (1, 14), (2, 12), (3, 13), (4, -9), (5, -7), (6, 12)]
    css += "".join(f".a{i}{{animation:a{i} {D}s ease-in-out infinite}}" + keys(f"a{i}", (f"0 {5+i*13}", "transform:none"), (8+i*13, f"transform:rotate({r}deg)"), (11+i*13, f"transform:rotate({-r*.5}deg)"), (14+i*13, f"transform:rotate({r*.7}deg)"), (f"{17+i*13 if 17+i*13 < 100 else 99} 100", "transform:none")) for i, r in acts)
    css += f".flash{{transform-origin:84px -220px;opacity:.9;animation:flash {D}s ease-out infinite}}" + keys("flash", ("0 6", "opacity:0;transform:scale(0)"), (8, "opacity:1;transform:scale(1.15)"), (13, "opacity:1;transform:scale(.9) rotate(20deg)"), ("16 100", "opacity:0;transform:scale(0)"))
    for j in (1, 2, 3): css += f".t{j}{{animation:t{j} {D}s linear infinite}}" + keys(f"t{j}", (f"0 {56+j*2.4}", "opacity:0"), (f"{57+j*2.4} 97", "opacity:1"), (100, "opacity:0"))
    for j in (1, 2, 3): css += f".b{j}{{transform-box:fill-box;transform-origin:bottom;animation:b{j} {D}s ease-out infinite}}" + keys(f"b{j}", ("0 66", "transform:scaleY(.35)"), (f"{70+j*2} 96", "transform:none"), (100, "transform:scaleY(.35)"))
    css += ".cape{transform-origin:0 -140px;animation:cape 3.2s ease-in-out infinite}@keyframes cape{50%{transform:skewX(5deg) scaleY(1.03)}}.keyring{animation:ring 2.4s ease-in-out infinite}@keyframes ring{0%,100%{transform:rotate(10deg)}50%{transform:rotate(-10deg)}}"
    return svg(W, H, "The seven roles as small toy people: resident with a phone, reviewer with a magnifier, team member with a shovel, team leader with a go sign, supervisor with a checklist, manager with a chart, super admin with a cape and keys.", css, body)

# ------------------------------------------------------------------ the screens
def peek(t):
    W, H = 1200, 824
    shots = [("l-public", "The public map, open to everyone"), ("l-dash", "The manager’s morning"), ("l-review", "A new report, read and given out"), ("l-check", "Before and after, side by side"), ("l-city", "The city as a small 3D town")]
    if t["name"] == "dark":
        shots = [("d-home", "The home page and its little film"), ("d-dash", "The manager’s morning"), ("d-review", "A new report, read and given out"), ("d-check", "Before and after, side by side"), ("d-city", "The city as a small 3D town"), ("d-map", "Every job on the live map")]
    N, each = len(shots), 5; D = N * each; step = 100 / N
    css = BEACON + f".s{{opacity:0;animation:s {D}s linear infinite}}.s0{{opacity:1}}" + keys("s", (0, "opacity:0"), (f"1.6 {step:.2f}", "opacity:1"), (f"{step+1.6:.2f} 100", "opacity:0"))
    css += f".c{{opacity:0;animation:c {D}s linear infinite}}.c0{{opacity:1}}" + keys("c", (0, "opacity:0"), (f"1.2 {step-1:.2f}", "opacity:1"), (f"{step:.2f} 100", "opacity:0"))
    x0, x1, y = 90, 1110, 772; xs = [x0 + (x1 - x0) * i / (N - 1) for i in range(N)]
    body = f'<rect width="{W}" height="{H}" fill="{t["bg"]}"/>'
    defs = '<clipPath id="scr"><rect x="20" y="20" width="1160" height="600" rx="20"/></clipPath>'
    body += f'<g clip-path="url(#scr)">' + "".join(f'<g class="s s{i}" style="animation-delay:{i*each - (D if i == 0 else D)}s">{picture(a, 20, 20, 1160, 600)}</g>' for i, (a, _) in enumerate(shots)) + "</g>"
    body += f'<rect x="20" y="20" width="1160" height="600" rx="20" fill="none" stroke="{t["line"]}" stroke-width="2"/>'
    body += "".join(f'<g class="c c{i}" style="animation-delay:{i*each - D}s">{text(c, 600, 692, 44, t["ink"], 700, "middle")}</g>' for i, (_, c) in enumerate(shots))
    body += f'<path d="M40 {y}H1160" stroke="{ROAD}" stroke-width="56" stroke-linecap="round"/><path d="M40 {y}H1160" stroke="{AMBER}" stroke-width="4" stroke-dasharray="24 20"/>'
    body += "".join(f'<circle cx="{n(x)}" cy="{y}" r="15" fill="{ROAD}" stroke="{PAINT}" stroke-width="5"/>' for x in xs)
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
    def phone(x, shots, cls):
        w, h, y = 356, 730, 34
        nonlocal css
        out = f'<rect x="{x-w/2-12}" y="{y-12}" width="{w+24}" height="{h+24}" rx="52" fill="#0B0E0F" stroke="{t["line"]}" stroke-width="3"/><g clip-path="url(#{cls})">'
        for i, (art, a, b) in enumerate(shots):
            out += f'<g class="{cls}{i}">{picture(art, x-w/2, y, w, h)}</g>'
            if i: css += f".{cls}{i}{{animation:{cls}{i} {D}s linear infinite}}" + keys(f"{cls}{i}", (f"0 {a-1.5}", "opacity:0"), (f"{a} {b}", "opacity:1"), (f"{min(b+1.5, 100)} 100", "opacity:0"))
        return out + "</g>"
    clip = lambda i, x: f'<clipPath id="{i}"><rect x="{x-178}" y="34" width="356" height="730" rx="42"/></clipPath>'
    L, R = 250, 950
    # between them: the report goes over, the repair comes back
    a, b = "M436 236Q600 120 764 236", "M764 566Q600 682 436 566"
    for d in (a, b): body += f'<path d="{d}" fill="none" stroke="{ROAD}" stroke-width="46" stroke-linecap="round"/><path d="{d}" fill="none" stroke="{AMBER}" stroke-width="4" stroke-dasharray="20 17"/>'
    body += phone(L, [("p-photo", 0, 100), ("p-place", 16, 28), ("p-sent", 30, 80), ("p-fixed", 82, 97)], "l") + phone(R, [("c-job", 0, 100), ("c-repair", 56, 97)], "r")
    body += f'<g class="up"><circle r="42" fill="{AMBER}" stroke="#fff" stroke-width="5"/>{icon("photo-camera", 0, 0, 44, "#241400")}</g><g class="dn"><circle r="42" fill="#1E8E4E" stroke="#fff" stroke-width="5"/>{TICK(0, 0, 40, "#fff", 8)}</g>'
    css += f".up{{offset-path:path('{a}');offset-rotate:0deg;offset-distance:50%;animation:up {D}s cubic-bezier(.4,0,.3,1) infinite}}.dn{{offset-path:path('{b}');offset-rotate:0deg;offset-distance:50%;animation:dn {D}s cubic-bezier(.4,0,.3,1) infinite}}"
    css += keys("up", ("0 32", "offset-distance:0%;opacity:0"), (34, "offset-distance:0%;opacity:1"), (44, "offset-distance:100%;opacity:1"), ("47 100", "offset-distance:100%;opacity:0"))
    css += keys("dn", ("0 68", "offset-distance:0%;opacity:0"), (70, "offset-distance:0%;opacity:1"), (80, "offset-distance:100%;opacity:1"), ("83 100", "offset-distance:100%;opacity:0"))
    body += text("The report", 600, 344, 40, t["ink"], 700, "middle") + text("goes in", 600, 390, 40, t["muted"], 600, "middle") + text("The repair", 600, 462, 40, t["ink"], 700, "middle") + text("comes back", 600, 508, 40, t["muted"], 600, "middle")
    body += text("Resident", L, 842, 44, t["ink"], 700, "middle") + text("Crew", R, 842, 44, t["ink"], 700, "middle")
    return svg(W, H, "Two phones. The resident takes a photo, marks the place and sends it. The crew opens the job, repairs it and adds before and after photos. The resident sees that it is fixed.", css, body, clip("l", L) + clip("r", R))

# ------------------------------------------------------------------ the AI helper
def ai(t):
    W, H, D = 1200, 690, 13
    css = BOX + FLOW(48, 1.5)
    body = f'<rect width="{W}" height="{H}" fill="{t["bg"]}"/>'
    body += f'<rect y="452" width="{W}" height="112" fill="{ROAD}"/><rect y="452" width="{W}" height="7" fill="{"#fff" if t["name"]=="light" else "#465457"}"/><rect y="557" width="{W}" height="7" fill="{"#fff" if t["name"]=="light" else "#465457"}"/><path class="flow" d="M0 508H{W}" stroke="{AMBER}" stroke-width="5" stroke-dasharray="26 22"/>'
    # the robot, with the road R on its chest
    body += (f'<g transform="translate(196 470)"><ellipse cx="0" cy="2" rx="96" ry="16" fill="#000" opacity=".2"/><g class="bot"><rect x="-50" y="-44" width="34" height="42" rx="10" fill="#3B494B"/><rect x="16" y="-44" width="34" height="42" rx="10" fill="#3B494B"/>'
             f'<path class="wave" d="M-74 -146q-34 24-26 62" fill="none" stroke="#3B494B" stroke-width="24" stroke-linecap="round"/><path d="M74 -146q44 6 62 34" fill="none" stroke="#3B494B" stroke-width="24" stroke-linecap="round"/><circle cx="138" cy="-110" r="16" fill="#4FD3CA"/><circle cx="-100" cy="-82" r="16" fill="#4FD3CA"/>'
             f'<rect x="-80" y="-180" width="160" height="146" rx="34" fill="{TEAL}"/>{logo_r(-31, -148, 1.32, "#fff")}'
             f'<g class="nod" style="transform-origin:0 -180px"><rect x="-6" y="-356" width="12" height="36" rx="6" fill="#3B494B"/><circle class="lamp" cx="0" cy="-362" r="13" fill="{AMBER}"/><rect x="-94" y="-322" width="188" height="134" rx="42" fill="#F6F9F8" stroke="#C6D2D1" stroke-width="3"/><rect x="-74" y="-300" width="148" height="90" rx="30" fill="#12201F"/><g class="look"><rect x="-42" y="-274" width="22" height="34" rx="11" fill="#4FD3CA"/><rect x="20" y="-274" width="22" height="34" rx="11" fill="#4FD3CA"/><path d="M-11 -231q11 9 22 0" stroke="#4FD3CA" stroke-width="5" fill="none" stroke-linecap="round"/></g></g></g></g>')
    css += ".nod{animation:nod 13s ease-in-out infinite}.look{animation:look 13s ease-in-out infinite}.lamp{animation:lamp 1.3s steps(2,end) infinite}@keyframes lamp{50%{opacity:.3}}"
    css += keys("nod", ("0 12", "transform:none"), (18, "transform:rotate(5deg)"), (24, "transform:rotate(2deg)"), (30, "transform:rotate(6deg)"), ("42 100", "transform:none")) + keys("look", ("0 10", "transform:none"), ("16 40", "transform:translateX(12px)"), ("50 100", "transform:translateX(8px)"))
    # the report rides on the road
    def tag(y, s, i):
        w = 292
        return (f'<g class="tag{i}"><rect x="-146" y="{y}" width="{w}" height="54" rx="27" fill="{t["inset"]}" stroke="{AMBER}" stroke-width="4" stroke-dasharray="11 8"/><g class="yes" opacity="0"><rect x="-146" y="{y}" width="{w}" height="54" rx="27" fill="#1E8E4E" stroke="#1E8E4E" stroke-width="5"/></g>'
                f'<g class="no">{text(s, 0, y+39, 34, t["ink"], 700, "middle")}</g><g class="yes" opacity="0">{text(s, 0, y+39, 34, "#fff", 700, "middle")}</g></g>')
    defs = '<clipPath id="ph"><rect x="-146" y="-352" width="292" height="184" rx="14"/></clipPath>'
    body += (f'<g transform="translate(566 500)"><g class="ride"><rect x="-160" y="-356" width="330" height="346" rx="26" fill="#000" opacity=".2"/><rect x="-166" y="-370" width="332" height="350" rx="26" fill="{"#fff" if t["name"] == "light" else "#2B3739"}"/><g clip-path="url(#ph)">{picture("before", -146, -352, 292, 184)}<g class="scan" opacity="0"><rect x="-146" y="-372" width="292" height="46" fill="#4FD3CA" opacity=".45"/><rect x="-146" y="-330" width="292" height="5" fill="#fff"/></g></g>'
             f'{tag(-152, "Kind: road", 1)}{tag(-88, "Priority: high", 2)}</g></g>')
    css += f".ride{{animation:ride {D}s cubic-bezier(.5,0,.3,1) infinite}}" + keys("ride", (0, "transform:translateX(-900px)"), ("11 42", "transform:translateX(-20px)"), ("52 80", "transform:translateX(196px)"), ("94 100", "transform:translateX(860px)"))
    css += f".scan{{animation:scan {D}s ease-in-out infinite}}" + keys("scan", ("0 12", "opacity:0;transform:none"), (14, "opacity:1;transform:none"), (20, "opacity:1;transform:translateY(190px)"), (26, "opacity:1;transform:none"), ("28 100", "opacity:0;transform:none"))
    for i, a in ((1, 29), (2, 33)): css += f".tag{i}{{transform-origin:0 {-125 if i == 1 else -61}px;animation:tag{i} {D}s ease-out infinite}}" + keys(f"tag{i}", (f"0 {a}", "transform:scale(0)"), (a+2, "transform:scale(1.1)"), (f"{a+3.5} 63", "transform:scale(1)"), (65, "transform:scale(1.07)"), ("67 100", "transform:scale(1)"))
    css += f".yes{{animation:yes {D}s linear infinite}}.no{{animation:no {D}s linear infinite}}" + keys("yes", ("0 63.500", "opacity:0"), ("64.500 100", "opacity:1")) + keys("no", ("0 63.500", "opacity:1"), ("64.500 100", "opacity:0"))
    # the person who decides
    stamp = f'<g transform="translate(-86 -96)"><rect x="-11" y="-50" width="22" height="36" rx="9" fill="#8A6242"/><circle cy="-54" r="16" fill="#8A6242"/><rect x="-30" y="-18" width="60" height="20" rx="7" fill="#1E8E4E"/></g>'
    body += f'<g transform="translate(1034 470) scale(1.42)"><ellipse cx="0" cy="2" rx="60" ry="11" fill="#000" opacity=".2"/>{person(TEAL, skin="#D9A273", hat=HAIR("#33251E") + GLASSES, left=(-78, -100), larm=stamp, lcls="stamp")}</g>'
    css += f".stamp{{animation:stamp {D}s cubic-bezier(.5,0,.3,1) infinite}}" + keys("stamp", ("0 56", "transform:none"), (61, "transform:rotate(26deg)"), (64, "transform:rotate(-9deg)"), (66, "transform:rotate(-6deg)"), ("72 100", "transform:none"))
    body += text("The AI suggests.", 48, 638, 46, t["ink"], 700) + text("A person decides.", 1152, 638, 46, t["ink"], 700, "end")
    return svg(W, H, "A small robot reads a report and suggests its kind and priority. A person stamps the decision. The AI suggests, a person decides.", css, body, defs)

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
    W, H, D = 1200, 800, 12
    night = t["name"] == "dark"
    sand, sand2, roof, glass, lit = ("#EBD5B0", "#D6BC93", "#F4E6CB", "#1D4C52", "#1D4C52") if not night else ("#A99B84", "#8B7E69", "#C1B49C", "#12201F", "#FFD98A")
    css = BOX + BEACON
    body = f'<rect width="{W}" height="{H}" fill="{t["bg"]}"/>'
    A, B, C, y1, y2 = 176, 590, 1000, 338, 632
    rd = f"M{A} {y1}H{C}M{B} {y1}V{y2}M{B} {y2}H{C}"
    body += f'<path d="{rd}" fill="none" stroke="{"#fff" if not night else "#3B494B"}" stroke-width="68" stroke-linecap="round"/><path d="{rd}" fill="none" stroke="{ROAD}" stroke-width="58" stroke-linecap="round"/><path d="{rd}" fill="none" stroke="{AMBER}" stroke-width="4" stroke-dasharray="20 17"/>'
    pad = lambda x, y: f'<ellipse cx="{x}" cy="{y}" rx="128" ry="50" fill="{t["tint"]}"/>'
    cars = [("one", f"M{A} {y1-13}H{C}", "#4FD3CA", 2, 36, 0), ("two", f"M{C} {y1+13}H{A}", "#4FD3CA", 40, 72, 0), ("three", f"M{B-13} {y1}V{y2-13}H{C}", AMBER, 24, 52, 0), ("four", f"M{C} {y2+13}H{B+13}V{y1}", AMBER, 58, 86, 0)]
    for c, d, col, a, b, _ in cars:
        body += f'<g class="{c}"><rect x="-19" y="-10" width="40" height="22" rx="7" fill="#000" opacity=".3"/><rect x="-20" y="-11" width="40" height="22" rx="7" fill="{col}"/><rect x="2" y="-8" width="9" height="16" rx="3" fill="#12201F"/><rect x="-14" y="-7" width="8" height="14" rx="3" fill="#12201F" opacity=".5"/></g>'
        css += f".{c}{{offset-path:path('{d}');offset-distance:50%;animation:{c} {D}s cubic-bezier(.45,0,.4,1) infinite}}" + keys(c, (f"0 {a}", "offset-distance:0%"), (f"{b} 100", "offset-distance:100%"))
    # browser: a phone with a pin
    body += pad(A, y1 + 14) + f'<g transform="translate({A} {y1+12})"><rect x="-62" y="-196" width="124" height="204" rx="24" fill="#0B0E0F" stroke="{t["line"]}" stroke-width="3"/><rect x="-52" y="-186" width="104" height="184" rx="16" fill="#DCEBEA"/><path d="M-52 -96l104-44M-52 -40l104 12M-14 -186l22 184" stroke="#fff" stroke-width="13"/><path d="M-52 -96l104-44" stroke="{AMBER}" stroke-width="3" stroke-dasharray="9 7"/><g class="bob">{pin(4, -78, 1.05, TEAL, DOT)}</g></g>'
    css += ".bob{animation:bob 12s ease-in-out infinite}" + keys("bob", ("0 3 9 100", "transform:none"), (5, "transform:translateY(-16px)"))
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
    css += ".d2{animation:d2 12s ease-in-out infinite}.d3{animation:d3 12s ease-in-out infinite}" + keys("d2", ("0 36 46 100", "transform:none"), (40, "transform:translateY(-6px)")) + keys("d3", ("0 36 46 100", "transform:none"), (40, "transform:translateY(-14px)")) + ".led{animation:beacon 1.2s steps(2,end) infinite}"
    # AI service: an observatory with the R tile
    body += pad(B, y2 + 8) + f'<g transform="translate({B} {y2-2})"><path d="M-70 -84v70a70 26 0 0 0 140 0v-70z" fill="{"#F3F6F5" if not night else "#8F9C9C"}"/><path d="M24 -60v72a70 26 0 0 0 46-26v-70z" fill="#000" opacity=".1"/><path d="M-76 -84a76 72 0 0 1 152 0 76 26 0 0 1-152 0z" fill="{"#fff" if not night else "#A9B6B6"}"/><path d="M-76 -84a76 26 0 0 0 152 0v9a76 26 0 0 1-152 0z" fill="{TEAL}"/><g transform="scale(-1 1)"><g class="scope" style="transform-origin:0 -120px"><path d="M-9 -150L6 -112 40 -128 22 -178z" fill="#12201F"/><path d="M-13 -150l38-34 8 12-40 30z" fill="{AMBER}"/></g></g>{tile(-29, -68, 58)}</g>'
    css += ".scope{animation:scope 12s ease-in-out infinite}" + keys("scope", ("0 48", "transform:none"), (56, "transform:rotate(14deg)"), (66, "transform:rotate(-8deg)"), ("76 100", "transform:none"))
    # the local model: a llama at home
    house = block(118, 92, 66, sand, sand2, roof) + win(0, 14, 0, 30, 44, "#6B4A2F", 0, 0, 118, 92) + win(0, 62, 18, 34, 28, lit, 0, 0, 118, 92) + win(1, 16, 18, 24, 28, glass, 0, 0, 118, 92) + win(1, 52, 18, 24, 28, lit, 0, 0, 118, 92)
    llama = '<g class="llama" style="transform-origin:0 0"><path d="M-22 4V-62q0-30 30-30 12 0 20 8l22 6q9 3 8 13-1 11-13 12l-17 2v53z" fill="#F7EBD8"/><path d="M-22 4V-62q0-6 2-11 8 8 10 24t-2 53z" fill="#DCC7A6"/><path d="M-6 -90l-7-27q9-3 14 7l5 18zM12 -92l1-26q10 1 11 12l-1 16z" fill="#E6D3B4"/><circle cx="20" cy="-70" r="4.500" fill="#1A2322"/><path d="M47 -73l6 3" stroke="#1A2322" stroke-width="4" stroke-linecap="round"/><path d="M-22 -14h50v-13h-50z" fill="#F2A541"/></g>'
    hx, hy = iso(50, 36, 66)
    body += pad(C, y2 + 8) + f'<g transform="translate({C-11} {y2-82})">{house}<g transform="translate({hx:.0f} {hy+16:.0f}) scale(1.02)">{llama}</g></g>'
    css += ".llama{animation:llama 12s ease-in-out infinite}" + keys("llama", ("0 50 72 100", "transform:none"), (54, "transform:translateY(-12px) rotate(-4deg)"), (59, "transform:rotate(4deg)"), (64, "transform:translateY(-8px) rotate(-3deg)"))
    # the gate and the detour
    body += f'<g transform="translate({B+66} {y1+132})"><circle r="32" fill="{t["card"]}" stroke="{AMBER}" stroke-width="5"/>{icon("key", 0, 0, 34, t["ink"])}{text("shared key", 48, 12, 36, t["ink"], 600)}</g>'
    body += f'<g transform="translate({A} {y2-26})"><rect x="-108" y="40" width="12" height="70" rx="5" fill="#8A6242"/><rect x="96" y="40" width="12" height="70" rx="5" fill="#8A6242"/><rect x="-140" y="-88" width="280" height="150" rx="20" fill="{AMBER}"/><rect x="-129" y="-77" width="258" height="128" rx="12" fill="none" stroke="#241400" stroke-width="4"/>{text("AI is off?", 0, -26, 38, "#241400", 800, "middle")}{text("Plain rules", 0, 10, 34, "#241400", 600, "middle")}{text("take over", 0, 42, 34, "#241400", 600, "middle")}</g>' + cone(A - 118, y2 + 92, 1.05) + cone(A + 122, y2 + 92, 1.05)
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
    trip = ["Irbid", "Jerash", "Amman", "Madaba", "Karak", "Tafilah", "Ma\u2019an", "Aqaba"]
    pts = [q for a, b in zip(trip, trip[1:]) for q in line(P[a], P[b], 40)]
    td = "M" + "L".join(f"{P[c][0]:.0f} {P[c][1]:.0f}" for c in trip); go, end = 4, 60
    css = BOX + BEACON + f".truck{{offset-path:path('{td}');offset-distance:7%;animation:truck {D}s cubic-bezier(.3,.1,.6,1) infinite}}" + keys("truck", (f"0 {go}", "offset-distance:0%"), (f"{end} 100", "offset-distance:100%"))
    body += f'<g class="truck">{truck_top(.86)}</g>'
    # when does the truck pass each city? the easing is close enough to a straight line for a small nod
    when = dict(zip(trip, [go + p / 100 * (end - go) for p in lengths(pts, [P[c] for c in trip])]))
    for i, (c, (x, y)) in enumerate(P.items()):
        live = c == "Irbid"; w = width(c, 38, 700) + (96 if live else 48)
        fill, ink = (("#12201F", "#fff") if t["name"] == "light" else ("#F1F5F4", "#12201F")) if live else (t["card"], t["ink"])
        a = when.get(c)
        body += f'<g transform="translate({n(round(x,1))} {n(round(y,1))})"><g class="c{i}"><rect x="{n(round(-w/2,1))}" y="-33" width="{n(round(w,1))}" height="66" rx="33" fill="{fill}" stroke="{t["accent"] if live else t["muted"]}" stroke-width="{4 if live else 3}" {"" if live else "stroke-dasharray=" + chr(34) + "9 7" + chr(34)}/>'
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
    W, H, D = 1200, 92, 16
    css = BEACON + f".a{{animation:go {D}s linear infinite}}.b{{animation:go {D}s linear infinite}}.c{{animation:go {D}s linear infinite}}" + keys("go", (0, "transform:translateX(-520px)"), ("62 100", "transform:translateX(1330px)"))
    body = f'<rect y="56" width="{W}" height="36" fill="{ROAD}"/><path d="M0 76H{W}" stroke="{AMBER}" stroke-width="4" stroke-dasharray="26 22"/>'
    for c, art, x in [("a", car_side("#4FD3CA", .92), 700), ("b", car_side("#F2B92E", .92, True), 560), ("c", truck_side(.92), 400)]:
        body += f'<g transform="translate({x - 400} 74)"><g class="{c}" transform="translate(0 0)"><g transform="translate(0 0)">{art}</g></g></g>'
    return svg(W, H, "", css, body).replace('rx="32"', 'rx="14"')

ALL = dict(hero=hero, journey=journey, cast=cast, peek=peek, pocket=pocket, ai=ai, parts=parts, jordan=jordan, road=road)
if __name__ == "__main__":
    for name in sys.argv[1:] or ALL:
        for t in THEMES.values():
            f = OUT / ("road.svg" if name == "road" else f"{name}-{t['name']}.svg"); f.write_text(ALL[name](t), "utf8"); print(f.name, f.stat().st_size // 1024, "KB")
