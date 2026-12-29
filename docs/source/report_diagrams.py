"""The six diagrams of the project report, drawn as SVG in the colours of the academy's template.
report.py photographs each one with Edge into docs/source/diagrams.
"""
NAVY, TEAL, ORANGE, SOFT, INK, GREY = "#142B4A", "#13A6A0", "#F58220", "#EEF4F8", "#263445", "#667085"


def words(x, y, text, size=15, colour=INK, weight=400, anchor="middle", gap=1.3):
    lines = text.split("\n")
    top = y - (len(lines) - 1) * size * gap / 2 + size * .35
    return "".join(f'<text x="{x}" y="{top + i * size * gap:.1f}" font-size="{size}" fill="{colour}" font-weight="{weight}" text-anchor="{anchor}">{line}</text>'
                   for i, line in enumerate(lines))


def box(x, y, w, h, title, text="", fill="#fff", line=NAVY, colour=INK, radius=8):
    out = f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{radius}" fill="{fill}" stroke="{line}" stroke-width="1.6"/>'
    if not text:
        return out + words(x + w / 2, y + h / 2, title, 16.5, colour, 600)
    n = len(text.split("\n"))
    return out + words(x + w / 2, y + h / 2 - n * 9, title, 17, colour, 700) + words(x + w / 2, y + h / 2 + 12, text, 15, colour)


def diamond(x, y, w, h, text):
    return (f'<path d="M{x} {y - h / 2}L{x + w / 2} {y}L{x} {y + h / 2}L{x - w / 2} {y}Z" fill="#fff" stroke="{ORANGE}" stroke-width="1.8"/>' + words(x, y, text, 15, INK, 600))


def arrow(points, label="", at=None, colour=NAVY, dash=False, anchor="middle"):
    path = "M" + "L".join(f"{x} {y}" for x, y in points)
    out = f'<path d="{path}" fill="none" stroke="{colour}" stroke-width="1.8" marker-end="url(#a)"{" stroke-dasharray=\"6 5\"" if dash else ""}/>'
    if label:
        lx, ly = at or ((points[0][0] + points[1][0]) / 2, (points[0][1] + points[1][1]) / 2 - 10)
        out += words(lx, ly, label, 14.5, GREY, 400, anchor)
    return out


def svg(w, h, *parts):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}" font-family="Aptos, Segoe UI, sans-serif">'
            f'<defs><marker id="a" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse"><path d="M0 0L10 5L0 10z" fill="{NAVY}"/></marker></defs>'
            f'<rect width="{w}" height="{h}" fill="#fff"/>{"".join(parts)}</svg>')


def architecture():
    return svg(1000, 540,
               box(20, 60, 190, 120, "Browser", "Phone or computer\nHTML, CSS, JavaScript", SOFT),
               box(20, 300, 190, 110, "Map services", "OpenStreetMap\nOpenFreeMap", "#fff", GREY),
               f'<rect x="300" y="20" width="330" height="390" rx="10" fill="{SOFT}" stroke="{NAVY}" stroke-width="1.6"/>',
               words(465, 46, "Website: ASP.NET Core MVC, .NET 10", 15.5, NAVY, 700),
               box(330, 72, 270, 74, "Controllers and views", "Take the request, draw the page"),
               box(330, 186, 270, 74, "Services", "Hold the rules"),
               box(330, 300, 270, 80, "Repositories", "The only part that\nreads and writes data"),
               arrow([(465, 146), (465, 184)]), arrow([(465, 260), (465, 298)]),
               box(740, 290, 240, 100, "SQL Server", "71 tables, 7 views\nEntity Framework Core", NAVY, NAVY, "#fff"),
               box(740, 160, 240, 84, "AI service", "Python, FastAPI", TEAL, TEAL, "#fff"),
               box(740, 30, 240, 84, "Ollama", "Local language model\nqwen3.5:9B", "#fff", TEAL),
               arrow([(210, 108), (328, 108)], "HTTP, live", (255, 94)), arrow([(115, 180), (115, 298)], "map tiles", (126, 240), anchor="start"),
               arrow([(600, 340), (738, 340)], "SQL", (685, 326)), arrow([(600, 214), (738, 214)], "HTTP and key", (685, 200)), arrow([(860, 160), (860, 116)]),
               words(860, 412, "Not connected to the AI service", 13, GREY), words(520, 432, "Photos are kept in a folder on this server", 13, GREY),
               box(20, 446, 190, 76, "Email server", "Codes and messages", "#fff", GREY), arrow([(350, 410), (350, 484), (212, 484)], "SMTP", (285, 472)))


def workflow():
    return svg(1000, 640,
               box(30, 30, 200, 66, "Resident sends", "photo, place, details", SOFT), arrow([(230, 63), (298, 63)]),
               box(300, 22, 200, 82, "AI suggests", "kind and priority,\nthen looks at the photos", "#fff", TEAL), arrow([(500, 63), (568, 63)]),
               box(570, 30, 180, 66, "Reviewer reads it", "", SOFT), arrow([(660, 96), (660, 142)]),
               diamond(660, 190, 190, 92, "Accept it?"), arrow([(755, 190), (818, 190)], "no", (785, 178)), box(820, 157, 160, 66, "Rejected", "with a reason", "#fff", ORANGE),
               arrow([(565, 190), (497, 190)], "yes", (532, 178)), diamond(400, 190, 190, 92, "Crew free?"),
               arrow([(305, 190), (232, 190)], "no", (270, 178)), box(30, 157, 200, 66, "Waiting list", "until a crew is free", "#fff", ORANGE),
               arrow([(130, 223), (130, 296), (298, 296)]), arrow([(400, 236), (400, 266)], "yes", (412, 250), anchor="start"),
               box(300, 268, 200, 52, "Crew gets the job", "", SOFT), arrow([(400, 320), (400, 348)]),
               box(170, 350, 460, 72, "Crew works", "on my way, arrived, before photo, work, after photo", SOFT), arrow([(400, 422), (400, 460)]),
               diamond(400, 506, 200, 92, "Supervisor:\nis it good?"), arrow([(500, 506), (598, 506)], "yes", (545, 494)), box(600, 473, 196, 66, "Closed", "the resident sees Fixed", NAVY, NAVY, "#fff"),
               arrow([(300, 506), (100, 506), (100, 386), (168, 386)], "no: sent back with a reason", (200, 494)),
               words(200, 526, "a second time also\ntells the manager", 14.5, GREY),
               arrow([(796, 506), (838, 506)]), box(840, 473, 140, 66, "Rate it", "1 to 5 stars", "#fff", TEAL),
               arrow([(685, 539), (685, 600), (400, 600), (400, 554)], "it broke again, within 30 days", (545, 588), dash=True))


def use_case():
    def person(x, y, name, colour=NAVY):
        return (f'<g fill="none" stroke="{colour}" stroke-width="2.2"><circle cx="{x}" cy="{y}" r="11"/><path d="M{x} {y + 11}V{y + 42}M{x - 18} {y + 22}H{x + 18}M{x} {y + 42}L{x - 14} {y + 64}M{x} {y + 42}L{x + 14} {y + 64}"/></g>'
                + words(x, y + 82, name, 16, INK, 600))
    left = [(70, 130, "Resident"), (70, 345, "Visitor"), (70, 530, "Reviewer")]
    right = [(930, 28, "Team member"), (930, 168, "Team leader"), (930, 284, "Supervisor"), (930, 430, "Manager"), (930, 590, "Super admin")]
    mid = [("Report a problem and follow it", 330, 84, 0, None), ("Rate or reopen a repair", 330, 146, 0, None), ("Vote on a city question", 330, 208, 0, None), ("Offer volunteer help", 330, 270, 0, None),
           ("See the public map", 330, 348, 1, None), ("Write to the RoadNa team", 330, 410, 1, None), ("Review, merge or reject", 330, 488, 2, None), ("Ask the resident for a photo", 330, 550, 2, None),
           ("Give a report to a crew", 330, 612, 2, None), ("Watch the board and the maps", 330, 674, 2, None),
           ("Add photos and notes", 670, 84, None, 0), ("Move a job, send or return it", 670, 180, None, 1), ("Check and approve work", 670, 262, None, 2), ("Send a late job to the manager", 670, 322, None, 2),
           ("Decide late jobs", 670, 390, None, 3), ("See the dashboard and maps", 670, 448, None, 3), ("Plan the shifts of the crews", 670, 506, None, 3), ("Run votes, budget and help", 670, 564, None, 3),
           ("Manage cities and accounts", 670, 626, None, 4), ("Manage the AI documents", 670, 684, None, 4)]
    out = [f'<rect x="160" y="10" width="680" height="716" rx="12" fill="{SOFT}" stroke="{NAVY}" stroke-width="1.6"/>', words(500, 34, "RoadNa JO", 16, NAVY, 700)]
    lines, ovals = [], []
    for text, x, y, l, r in mid:
        ovals.append(f'<ellipse cx="{x}" cy="{y}" rx="142" ry="27" fill="#fff" stroke="{TEAL}" stroke-width="1.7"/>' + words(x, y, text, 16.2))
        if l is not None:
            lines.append(f'<path d="M{left[l][0] + 22} {left[l][1] + 26}L{x - 142} {y}" stroke="{NAVY}" stroke-width="1.3"/>')
        if r is not None:
            lines.append(f'<path d="M{right[r][0] - 22} {right[r][1] + 26}L{x + 142} {y}" stroke="{NAVY}" stroke-width="1.3"/>')
    # The team leader can do everything a member can.
    lines.append(f'<path d="M930 153V122" stroke="{NAVY}" stroke-width="1.6" marker-end="url(#a)"/>')
    return svg(1000, 738, *out, *lines, *ovals, *[person(*p) for p in left + right])


def activity():
    start = f'<circle cx="130" cy="46" r="13" fill="{NAVY}"/>'
    end = f'<circle cx="905" cy="416" r="15" fill="none" stroke="{NAVY}" stroke-width="2.2"/><circle cx="905" cy="416" r="9" fill="{NAVY}"/>'
    return svg(1000, 470, start, arrow([(130, 59), (130, 88)]),
               box(30, 90, 200, 58, "Take 1 to 5 photos", "", SOFT, radius=28), arrow([(230, 119), (288, 119)]),
               box(290, 90, 200, 58, "Read the live place", "", SOFT, radius=28), arrow([(490, 119), (556, 119)]),
               diamond(650, 119, 186, 100, "Exact, fresh and\nin Jordan?"), arrow([(743, 119), (808, 119)], "yes", (774, 107)),
               arrow([(650, 69), (650, 36), (390, 36), (390, 88)], "no: say why and try again", (520, 24)),
               box(810, 90, 180, 58, "Describe it", "", SOFT, radius=28), arrow([(900, 148), (900, 208)]),
               box(790, 210, 200, 58, "Pick the kind", "", SOFT, radius=28), arrow([(790, 239), (712, 239)]),
               box(510, 210, 200, 58, "Send", "", SOFT, radius=28), arrow([(510, 239), (446, 239)]),
               diamond(350, 239, 190, 100, "Server: is all\nof it valid?"), arrow([(255, 239), (130, 239), (130, 300)], "no", (190, 227)),
               box(20, 302, 220, 62, "Show the reason", "photos and text are kept", "#fff", ORANGE, radius=28), arrow([(60, 302), (60, 150)], "change it", (70, 200), anchor="start"),
               arrow([(350, 289), (350, 385)], "yes", (362, 330), anchor="start"), box(250, 387, 200, 58, "Get kind and priority", "", "#fff", TEAL, radius=28), arrow([(450, 416), (508, 416)]),
               box(510, 387, 200, 58, "Save with history", "", SOFT, radius=28), arrow([(710, 416), (886, 416)], "show the number", (798, 404)), end)


def sequence():
    lanes = [("Browser", 90), ("Controller", 290), ("Report service", 500), ("AI service", 710), ("Database", 910)]
    out = []
    for name, x in lanes:
        out.append(f'<path d="M{x} 62V670" stroke="{GREY}" stroke-width="1.3" stroke-dasharray="5 5"/>' + box(x - 78, 18, 156, 44, name, "", NAVY, NAVY, "#fff"))
    steps = [(90, 290, "photos, place, details", 0), (290, 500, "create the report", 0), (500, 500, "check every value", 0), (500, 710, "text and kinds", 0), (710, 500, "kind, priority, summary", 1),
             (500, 910, "report, photos, history, message", 0), (910, 500, "saved", 1), (500, 290, "report number", 1), (290, 90, "Thank you page", 1),
             (500, 710, "photos and words", 0), (710, 500, "what the photos show", 1), (500, 910, "the card for the reviewer", 0)]
    y = 104
    note = 0
    for a, b, text, back in steps:
        if a == b:
            out.append(f'<path d="M{a} {y}H{a + 44}V{y + 26}H{a + 4}" fill="none" stroke="{NAVY}" stroke-width="1.8" marker-end="url(#a)"/>' + words(a + 54, y + 13, text, 15, INK, 400, "start"))
            y += 57
            continue
        if text == "photos and words":
            y += 14; note = y
        out.append(arrow([(a, y), (b + (3 if b < a else -3), y)], dash=bool(back)) + f'<rect x="{(a + b) / 2 - len(text) * 3.5}" y="{y - 22}" width="{len(text) * 7}" height="17" fill="#fff"/>' + words((a + b) / 2, y - 13, text, 15))
        y += 45
    out.append(f'<path d="M20 {note - 42}H980" stroke="{GREY}" stroke-width="1.2" stroke-dasharray="2 6"/>' + words(106, note + 30, "After that, in the\nbackground: the\nresident does not wait", 14.5, TEAL, 600, "start"))
    out.append(words(726, 294, "No answer in 4 seconds?\nKeyword rules decide.", 14.5, ORANGE, 600, "start"))
    return svg(1000, 684, *out)


def erd():
    tables = {
        "municipality": (20, 20, ["id PK", "name, status", "boundary"]), "department": (270, 20, ["id PK", "municipality_id FK", "name"]), "team": (520, 20, ["id PK", "department_id FK", "leader_id FK", "supervisor_id FK", "vehicle_id FK"]),
        "vehicle": (790, 20, ["id PK", "department_id FK", "plate, kind"]),
        "area": (20, 210, ["id PK", "municipality_id FK", "name, center"]), "app_user": (270, 210, ["id PK", "municipality_id FK", "role, full_name", "email"]), "team_member": (520, 240, ["team_id PK FK", "user_id PK FK"]),
        "work_photo": (790, 210, ["id PK", "work_order_id FK", "kind: before, after"]),
        "category": (20, 400, ["id PK", "name, keywords"]), "report": (270, 400, ["id PK", "reference", "municipality_id FK", "reporter_id FK", "category_id FK", "area_id FK", "priority, stage", "lat, lng"]),
        "work_order": (520, 400, ["id PK", "code, status, due_at", "report_id FK", "team_id FK", "rework_of_id FK"]), "work_check": (790, 400, ["id PK", "work_order_id FK", "supervisor_id FK", "decision, reason"]),
        "report_photo": (20, 560, ["id PK", "report_id FK", "url"]), "report_event": (20, 700, ["id PK", "report_id FK", "event_type, note"]), "rating": (520, 640, ["report_id PK FK", "stars, comment"]), "notification": (790, 640, ["id PK", "user_id FK", "report_id FK", "body"]),
    }
    W = 190
    def high(n): return 34 + 21 * len(tables[n][2]) + 8
    def side(n, s, off=.5):
        x, y, _ = tables[n]
        return {"l": (x, y + high(n) * off), "r": (x + W, y + high(n) * off), "t": (x + W * off, y), "b": (x + W * off, y + high(n))}[s]
    def link(a, b, one="1", many="N"):
        (x1, y1), (x2, y2) = side(*a), side(*b)
        if a[1] in "lr" and b[1] in "lr":
            m = (x1 + x2) / 2; d = f"M{x1} {y1}H{m}V{y2}H{x2}"
        elif a[1] in "tb" and b[1] in "tb":
            m = (y1 + y2) / 2; d = f"M{x1} {y1}V{m}H{x2}V{y2}"
        else:
            d = f"M{x1} {y1}L{x2} {y2}"
        def tag(p, s, t):
            dx, dy = {"l": (-10, -9), "r": (10, -9), "t": (11, -10), "b": (11, 12)}[s]
            return words(p[0] + dx * (1.9 if len(t) > 1 else 1), p[1] + dy, t, 14.5, ORANGE, 700)
        return f'<path d="{d}" fill="none" stroke="{GREY}" stroke-width="1.6"/>' + tag((x1, y1), a[1], one) + tag((x2, y2), b[1], many)
    lines = [link(("municipality", "r"), ("department", "l")), link(("department", "r"), ("team", "l", .33)), link(("vehicle", "l"), ("team", "r", .4), "1", "0..1"),
             link(("municipality", "b"), ("area", "t")), link(("municipality", "r", .8), ("app_user", "l", .3)), link(("team", "b"), ("team_member", "t")), link(("app_user", "r"), ("team_member", "l")),
             link(("app_user", "b"), ("report", "t")), link(("area", "r", .75), ("report", "l", .2)), link(("category", "r"), ("report", "l", .3)), link(("report", "r", .3), ("work_order", "l", .4)),
             link(("report", "l", .62), ("report_photo", "r")), link(("report", "l", .8), ("report_event", "r")), link(("report", "r", .8), ("rating", "l"), "1", "0..1"),
             link(("work_order", "r", .4), ("work_check", "l", .4)), link(("work_order", "r", .2), ("work_photo", "l", .6)), link(("report", "b"), ("notification", "b"), "1", "N")]
    lines[-1] = f'<path d="M365 610V790H885V762" fill="none" stroke="{GREY}" stroke-width="1.6"/>' + words(376, 624, "1", 13, ORANGE, 700) + words(898, 776, "N", 13, ORANGE, 700)
    lines.append(f'<path d="M710 145H770V385H640V398" fill="none" stroke="{GREY}" stroke-width="1.6"/>' + words(722, 136, "1", 13, ORANGE, 700) + words(652, 390, "N", 13, ORANGE, 700))
    out = []
    for name, (x, y, fields) in tables.items():
        h = high(name)
        out.append(f'<rect x="{x}" y="{y}" width="{W}" height="{h}" rx="6" fill="#fff" stroke="{NAVY}" stroke-width="1.5"/><path d="M{x} {y + 28}V{y + 6}q0-6 6-6H{x + W - 6}q6 0 6 6V{y + 28}Z" fill="{NAVY}"/>' + words(x + 12, y + 14, name, 16.5, "#fff", 700, "start"))
        for i, f in enumerate(fields):
            key = f.endswith("PK") or "PK " in f
            out.append(words(x + 12, y + 44 + i * 21, f, 15.2, INK, 700 if key else 400, "start"))
    return svg(1000, 810, *lines, *out)


ALL = {"architecture": architecture, "workflow": workflow, "use-case": use_case, "activity": activity, "sequence": sequence, "erd": erd}
