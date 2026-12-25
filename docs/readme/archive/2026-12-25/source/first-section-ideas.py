import sys; sys.path.insert(0, "C:/Users/user/Desktop/Master Piece/RoadNa/docs/readme/source"); sys.dont_write_bytecode=True
from build import *
import build
TAG="RoadNa JO. Spot it. Snap it. Watch it get fixed."
def sky(day): return f'<linearGradient id="sky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{"#CFE3E6" if day else "#0B1417"}"/><stop offset="1" stop-color="{"#EAF0EE" if day else "#12201F"}"/></linearGradient>'
def mark(t, x=40, y=30, k=1.72):
    r=k/1.72
    return (f'<g transform="translate({x} {y}) scale({k})" fill="none" stroke-linecap="round" stroke-linejoin="round"><path d="{R_PATH}" stroke="{t["ink"]}" stroke-width="12"/><path d="{R_PATH}" stroke="{AMBER}" stroke-width="2" stroke-dasharray="5 4.5"/><g class="car"><rect x="-5" y="-3.2" width="10" height="6.4" rx="2.2" fill="#4FD3CA"/><rect x="0" y="-2.4" width="2.6" height="4.8" rx="1" fill="#0B0E0F"/></g></g>'
            + text("oadNa", x+82*r, y+94*r, 108*r, t["ink"], 700, track=-.035)+text("JO", x+406*r, y+38*r, 38*r, t["accent"], 800))
def carcss(D): return f".car{{offset-path:path('{R_PATH}');offset-distance:46%;animation:car {D}s cubic-bezier(.45,0,.3,1) infinite}}"+keys("car", ("0 3","offset-distance:2%;opacity:0"),(5,"offset-distance:2%;opacity:1"),(40,"offset-distance:98%;opacity:1"),("44 100","offset-distance:98%;opacity:0"))

def house(x, base, w, h, c, c2, wn, night, i, dome=None, shop=None):
    o=f'<rect x="{x}" y="{base-h}" width="{w}" height="{h}" fill="{c}"/><rect x="{x+w*.74:.0f}" y="{base-h}" width="{w*.26:.0f}" height="{h}" fill="#000" opacity=".07"/><rect x="{x-5}" y="{base-h-8}" width="{w+10}" height="11" rx="3" fill="{c2}"/>'
    cols=max(2,int(w//38)); rows=int((h-46)//40)
    for r in range(rows):
        for q in range(cols):
            lit=night and (q*7+r*3+i)%3==0
            o+=f'<path d="M{x+16+q*(w-32-16)/(cols-1):.0f} {base-h+24+r*40}v18h16v-18a8 8 0 0 0-16 0z" fill="{"#FFD98A" if lit else wn}"/>'
    if dome: o+=f'<path d="M{x+w/2-34:.0f} {base-h-8}a34 36 0 0 1 68 0z" fill="{dome}"/><path d="M{x+w/2:.0f} {base-h-42}v-14" stroke="{dome}" stroke-width="4" stroke-linecap="round"/>'
    else: o+=f'<rect x="{x+16}" y="{base-h-28}" width="24" height="20" rx="4" fill="#3B494B"/>'
    if shop: o+=f'<path d="M{x-6} {base-44}h{w+12}l6 18h-{w+24}z" fill="{shop}"/>'
    return o

def street(t):
    W,H,D=1200,420,14; day=t["name"]=="light"
    css=BOX+BEACON+carcss(D); b=f'<rect width="{W}" height="{H}" fill="url(#sky)"/>'
    c=[("#EBDCBF","#D9C5A0"),("#F1E6D0","#DCCBAA"),("#E3D0AC","#CDB88F")] if day else [("#3A4242","#4A5352"),("#333B3C","#454E4E"),("#414946","#525B57")]
    wn="#7FA5A6" if day else "#1B2526"; base=306
    if not day: b+="".join(f'<circle cx="{x}" cy="{y}" r="{r}" fill="#dcebea"/>' for x,y,r in [(560,40,2),(690,26,1.6),(820,58,2),(980,30,2.2),(1120,52,1.6),(500,120,1.6)])
    else:
        for i,(x,y,s) in enumerate([(610,64,.7),(1010,50,.6)]): b+=f'<g class="cloud" style="animation-delay:-{i*9}s"><path transform="translate({x} {y}) scale({s})" d="M-70 18a26 26 0 0 1 8-51 38 38 0 0 1 70-9 32 32 0 0 1 50 23 20 20 0 0 1 4 37z" fill="#fff" opacity=".8"/></g>'
        css+=".cloud{animation:cloud 26s ease-in-out infinite alternate}@keyframes cloud{from{transform:translateX(-26px)}to{transform:translateX(26px)}}"
    hs=[(520,92,96,0,None,None),(616,104,150,1,None,TEAL),(724,120,120,2,TEAL,None),(850,96,172,0,None,None),(950,112,130,1,None,"#D9862B"),(1066,150,186,2,None,TEAL)]
    for i,(x,w,h,k,dome,shop) in enumerate(hs): b+=house(x,base,w,h,*c[k],wn,not day,i,dome,shop)
    b+=f'<rect y="{base-2}" width="{W}" height="22" fill="{"#DAD0BD" if day else "#4A5455"}"/><rect y="{base+18}" width="{W}" height="6" fill="{"#fff" if day else "#6B7778"}"/><rect y="{base+24}" width="{W}" height="{H-base-24}" fill="{ROAD}"/><path d="M0 {H-14}H{W}" stroke="{AMBER}" stroke-width="5" stroke-dasharray="30 26"/>'
    hx,hy=850,366
    b+=f'<g class="hole"><ellipse cx="{hx}" cy="{hy}" rx="78" ry="17" fill="#6B6259"/><ellipse cx="{hx}" cy="{hy+2}" rx="68" ry="13" fill="#0D1213"/><ellipse cx="{hx+8}" cy="{hy+6}" rx="42" ry="7" fill="#7FB9C0"/><path d="M{hx-76} {hy}l-26 6-12-7M{hx+74} {hy+3}l24 8 16-4" stroke="#0D1213" stroke-width="4" fill="none" stroke-linecap="round"/></g>'
    b+=f'<g class="patch" opacity="0"><ellipse cx="{hx}" cy="{hy}" rx="82" ry="18" fill="#171E1F"/><ellipse cx="{hx}" cy="{hy}" rx="82" ry="18" fill="none" stroke="#4B585B" stroke-width="3"/></g>'
    css+=f".hole{{animation:hole {D}s linear infinite}}.patch{{animation:patch {D}s linear infinite}}"+keys("hole",("0 55","opacity:1"),("59 97","opacity:0"),(100,"opacity:1"))+keys("patch",("0 55","opacity:0"),("59 97","opacity:1"),(100,"opacity:0"))
    b+=cone(hx-118,hy+4,.9)+cone(hx+122,hy+4,.9)
    ph='<g transform="translate(-56 -150) rotate(-8)"><rect x="-19" y="-34" width="38" height="66" rx="8" fill="#12201F"/><rect x="-15" y="-29" width="30" height="52" rx="4" fill="#4FD3CA"/><circle cx="0" cy="-3" r="7" fill="#fff"/></g>'
    b+=f'<g transform="translate(1056 334) scale(.86)"><ellipse cy="4" rx="56" ry="10" fill="#000" opacity=".18"/><g class="res" style="transform-origin:0 0">{person("#3B6FB6",skin="#EDC19A",legs="#2B3A3C" if day else "#566A6D",hat=HIJAB("#F29BB2"),left=(-56,-128),larm=ph,lcls="ph")}</g><path class="flash" d="M-66 -262l9 26 27-4-19 20 19 20-27-4-9 26-9-26-27 4 19-20-19-20 27 4z" fill="#FFC95C"/></g>'
    css+=f".flash{{transform-origin:-66px -220px;opacity:0;animation:flash {D}s ease-out infinite}}"+keys("flash",("0 9","opacity:0;transform:scale(0)"),(10.5,"opacity:1;transform:scale(1.3)"),("14 100","opacity:0;transform:scale(.4)"))
    css+=f".ph{{animation:ph {D}s ease-in-out infinite}}"+keys("ph",("0 4","transform:rotate(-34deg)"),("8 16","transform:none"),("22 100","transform:rotate(-14deg)"))
    css+=f".res{{animation:res {D}s ease-out infinite}}"+keys("res",("0 63","transform:none"),(65,"transform:translateY(-22px)"),(67,"transform:scale(1.05,.94)"),(69,"transform:translateY(-14px)"),("71 100","transform:none"))
    css+=f".eyes{{animation:eyes 4.6s linear infinite}}"+keys("eyes",("0 92","transform:none"),(95,"transform:scaleY(.1)"),("98 100","transform:none"))
    sh='<g transform="translate(60 -70) rotate(24)"><rect x="-5" y="-86" width="10" height="126" rx="5" fill="#B98556"/><path d="M-19 36h38v22q0 18-19 24-19-6-19-24z" fill="#8FA3A2"/></g>'
    b+=f'<g transform="translate(724 352) scale(.8)"><g class="crew" style="transform-origin:0 0"><ellipse cy="4" rx="56" ry="10" fill="#000" opacity=".25"/>{person("#3C4A4D",skin="#C98B5E",legs="#4F6063",hat=HELMET("#FFC93C"),front=VEST,right=(60,-80),rarm=sh,rcls="dig")}</g></g>'
    css+=f".crew{{animation:crew {D}s ease-out infinite}}"+keys("crew",("0 39","opacity:0;transform:translate(-90px,0) scale(.7)"),(42,"opacity:1;transform:translateY(-20px)"),("44 70","opacity:1;transform:none"),("73 100","opacity:0;transform:translate(-90px,0) scale(.7)"))
    css+=f".dig{{animation:dig {D}s ease-in-out infinite}}"+keys("dig",("0 44","transform:none"),(46.5,"transform:rotate(22deg)"),(49,"transform:rotate(-14deg)"),(51.5,"transform:rotate(22deg)"),(54,"transform:rotate(-14deg)"),(56.5,"transform:rotate(22deg)"),("60 100","transform:none"))
    for j,(dx,dy) in enumerate([(-30,-40),(6,-56),(40,-36)]):
        b+=f'<circle class="dust d{j}" cx="{hx+dx*.6:.0f}" cy="{hy-8}" r="{13-j*2}" fill="#CDBFA6" opacity="0"/>'
        css+=f".d{j}{{animation:d{j} {D}s ease-out infinite}}"+keys(f"d{j}",(f"0 {47+j}","opacity:0;transform:none"),(49+j,"opacity:.9"),(f"{54+j} 100",f"opacity:0;transform:translate({dx}px,{dy}px) scale(1.7)"))
    b+=f'<g transform="translate({hx} {hy-22})"><g class="pin"><g class="bad">{pin(0,0,1.2,AMBER,icon("report-road",0,-47,33,"#241400","#fff",AMBER))}</g><g class="ok" opacity="0">{pin(0,0,1.2,"#1E8E4E",TICK(0,-47,30,"#fff",6))}</g></g></g>'
    css+=f".pin{{animation:pin {D}s ease-out infinite}}.bad{{animation:bad {D}s linear infinite}}.ok{{animation:ok {D}s linear infinite}}"+keys("pin",("0 14","opacity:0;transform:translateY(-120px)"),(17,"opacity:1;transform:translateY(6px)"),(19,"transform:translateY(-8px)"),("21 60","opacity:1;transform:none"),(62,"transform:translateY(-22px) scale(1.15)"),("65 94","opacity:1;transform:none"),("97 100","opacity:0;transform:translateY(-40px)"))+keys("bad",("0 61","opacity:1"),("61.5 100","opacity:0"))+keys("ok",("0 61","opacity:0"),("61.5 100","opacity:1"))
    b+=f'<g transform="translate(0 406)"><g class="truck"><g>{truck_side(1.55)}</g></g></g>'
    css+=f".truck{{transform:translateX(570px);animation:truck {D}s cubic-bezier(.35,0,.3,1) infinite}}"+keys("truck",("0 22","transform:translateX(-120px)"),("38 74","transform:translateX(570px)"),("92 100","transform:translateX(1340px)"))
    b+=mark(t)
    for i,(s,x,y,a) in enumerate([("Spot it.",48,196,2),("Snap it.",232,196,9),("Watch it get fixed.",48,254,36)]):
        w=width(s,46,700,-.02); b+=text(s,x,y,46,t["ink"],700,track=-.02)+f'<path class="u{i}" d="M{x+2} {y+13}h{w-6:.0f}" stroke="{AMBER}" stroke-width="6" stroke-linecap="round" stroke-dasharray="{w:.0f} {w+20:.0f}"/>'
        css+=f".u{i}{{animation:u{i} {D}s ease-out infinite}}"+keys(f"u{i}",(f"0 {a}",f"stroke-dashoffset:{w+8:.0f}"),(f"{a+(5 if i<2 else 26)} 95","stroke-dashoffset:0"),(100,f"stroke-dashoffset:{w+8:.0f}"))
    return svg(W,H,TAG,css,b,sky(day))

def strip(t):
    """the 3D city, but a short wide window on its middle"""
    import inspect
    src=inspect.getsource(build.hero)
    src=src.replace("def hero","def hero_b").replace("1200, 780, .5876, 190, 92, 15","1200, 420, .70, 330, -178, 15")
    a=src.index("    body += f'<g transform=\"translate(40 34)"); z=src.index("    return svg(")
    src=src[:a]+"""    fade = "#DDE9EA" if day else "#0F191B"
    defs += f'<linearGradient id="fd"><stop offset="0" stop-color="{fade}"/><stop offset=".62" stop-color="{fade}"/><stop offset="1" stop-color="{fade}" stop-opacity="0"/></linearGradient>'
    body += f'<rect width="640" height="{H}" fill="url(#fd)"/>' + MARK(t, 40, 62)
    for i, s in enumerate(["Spot it. Snap it.", "Watch it get fixed."]): body += text(s, 48, 256 + i * 58, 46, t["ink"], 700, track=-.02)
"""+src[z:]
    g=dict(vars(build)); g["MARK"]=mark; exec(src,g); return g["hero_b"](t)

def word(t):
    W,H,D=1200,400,13; day=t["name"]=="light"; S=270; k=4.3; base=258; x0=34
    css=BOX+BEACON+carcss(D); b=f'<rect width="{W}" height="{H}" fill="{t["bg"]}"/>'
    b+=f'<g class="l l0" style="transform-origin:100px {base}px"><g transform="translate({x0-14} {base-235}) scale({k})" fill="none" stroke-linecap="round" stroke-linejoin="round"><path d="{R_PATH}" stroke="{t["ink"]}" stroke-width="12"/><path d="{R_PATH}" stroke="{AMBER}" stroke-width="2" stroke-dasharray="5 4.5"/><g class="car"><rect x="-5" y="-3.2" width="10" height="6.4" rx="2.2" fill="#4FD3CA"/><rect x="0" y="-2.4" width="2.6" height="4.8" rx="1" fill="#0B0E0F"/></g></g></g>'
    x=x0+190; defs=""; pos=[100]
    for i,c in enumerate("oadNa"):
        w=width(c,S,700)-.035*S; cx=x+w/2; pos.append(cx)
        g=text(c,x,base,S,t["ink"],700)
        if i==0:
            ox,oy=x+width("o",S,700)/2,base-.273*S
            defs+=f'<clipPath id="o"><ellipse cx="{ox:.0f}" cy="{oy:.0f}" rx="52" ry="56"/></clipPath>'
            g=f'<g clip-path="url(#o)">{picture("before",ox-90,oy-62,180,124)}<g class="patch" opacity="0">{picture("after",ox-90,oy-62,180,124)}</g></g>'+g
        b+=f'<g class="l l{i+1}" style="transform-origin:{cx:.0f}px {base}px">{g}</g>'; x+=w
    b+=text("JO",x+14,base-150,76,t["accent"],800)
    ry=346
    b+=f'<rect y="{ry-54}" width="{W}" height="108" fill="{ROAD}"/><rect y="{ry-54}" width="{W}" height="6" fill="{"#fff" if day else "#465457"}"/><path d="M0 {ry}H340" stroke="{AMBER}" stroke-width="5" stroke-dasharray="26 22"/>'
    s="Spot it. Snap it. Watch it get fixed."; tw=width(s,46,800,.0); tx=W-44-tw
    defs+=f'<clipPath id="pt"><rect class="paint" x="{tx-10:.0f}" y="{ry-50}" width="{tw+20:.0f}" height="100"/></clipPath>'
    b+=f'<g clip-path="url(#pt)">{text(s,tx,ry+17,46,PAINT,800,track=0)}</g>'
    stop=ox; go=[(0,-90),(16,-90),(30,stop),(46,stop),(76,1330),(100,1330)]
    css+=f".truck{{transform:translateX(160px);animation:truck {D}s linear infinite}}"+keys("truck",*[(p,f"transform:translateX({v:.0f}px)") for p,v in go])
    at=lambda px: 46+30*(px-stop)/(1330-stop)
    a,z=at(tx),at(tx+tw)
    css+=f".paint{{animation:paint {D}s linear infinite}}"+keys("paint",(f"0 {a:.1f}",f"transform:translateX(-{tw+20:.0f}px)"),(f"{z:.1f} 96","transform:none"),(100,f"transform:translateX(-{tw+20:.0f}px)"))
    b+=f'<g transform="translate(0 {ry})"><g class="truck">{truck_top(1.35)}</g></g>'
    for i,p in enumerate(pos):
        m=16+14*(p+90)/(stop+90) if p<=stop else at(p)
        css+=f".l{i}{{animation:l{i} {D}s ease-out infinite}}"+keys(f"l{i}",(f"0 {m-1:.1f}","transform:none"),(f"{m+.6:.1f}","transform:translateY(-20px) scale(.98,1.03)"),(f"{m+2.2:.1f}","transform:scale(1.03,.95)"),(f"{m+3.4:.1f} 100","transform:none"))
    css+=f".patch{{animation:patch {D}s linear infinite}}"+keys("patch",("0 38","opacity:0"),("43 96","opacity:1"),(100,"opacity:0"))
    b+=f'<g transform="translate({ox:.0f} {oy+4:.0f})"><g class="pin"><g class="bad">{pin(0,0,1.5,AMBER,icon("report-road",0,-47,33,"#241400","#fff",AMBER))}</g><g class="ok" opacity="0">{pin(0,0,1.5,"#1E8E4E",TICK(0,-47,30,"#fff",6))}</g></g></g>'
    css+=f".pin{{animation:pin {D}s ease-out infinite}}.bad{{animation:bad {D}s linear infinite}}.ok{{animation:ok {D}s linear infinite}}"+keys("pin",("0 5","opacity:0;transform:translateY(-150px)"),(9,"opacity:1;transform:translateY(6px)"),(11,"transform:translateY(-10px)"),("13 42","opacity:1;transform:none"),(44,"transform:translateY(-22px)"),("47 94","opacity:1;transform:none"),("97 100","opacity:0;transform:translateY(-50px)"))+keys("bad",("0 43","opacity:1"),("43.5 100","opacity:0"))+keys("ok",("0 43","opacity:0"),("43.5 100","opacity:1"))
    return svg(W,H,TAG,css,b,defs)
if __name__=="__main__":
    for f in (street,strip,word):
        if sys.argv[1:] and f.__name__ not in sys.argv[1:]: continue
        for t in THEMES.values(): open(f"C:/Users/user/AppData/Local/Temp/claude/s/128451103785/scratchpad/ideas/{f.__name__}-{t['name']}.svg","w",encoding="utf8").write(f(t))
