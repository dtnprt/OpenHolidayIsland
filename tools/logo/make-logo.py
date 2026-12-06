# Erzeugt die Logos nach docs/logo (SVG); PNG: rsvg-convert -w 1000 logo-lang-symbol.svg -o logo-lang-symbol.png
import math,sys
import os
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..','docs','logo')+os.sep
SERIF="font-family=\"'Liberation Serif','Times New Roman',Times,serif\""
DEFS='''<defs>
<linearGradient id="sea" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#8fe3ea"/><stop offset="1" stop-color="#14909e"/></linearGradient>
<linearGradient id="seaside" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#14909e"/><stop offset="1" stop-color="#0a5f6c"/></linearGradient>
<linearGradient id="sand" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffe98a"/><stop offset="1" stop-color="#f1c24a"/></linearGradient>
<linearGradient id="leaf" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#4fd45a"/><stop offset="1" stop-color="#1b8f3c"/></linearGradient>
<linearGradient id="leaf2" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#2fb24a"/><stop offset="1" stop-color="#0f6f2e"/></linearGradient>
<linearGradient id="trunk" x1="0" x2="1"><stop offset="0" stop-color="#a86a2c"/><stop offset="1" stop-color="#6e4018"/></linearGradient>
<radialGradient id="sun" cx=".4" cy=".4" r=".7"><stop offset="0" stop-color="#fff2a0"/><stop offset=".6" stop-color="#ffc83a"/><stop offset="1" stop-color="#ff8a1f"/></radialGradient>
<linearGradient id="pu" x1="0" x2="1"><stop offset="0" stop-color="#4a1a8a"/><stop offset=".5" stop-color="#8a45d6"/><stop offset="1" stop-color="#4a1a8a"/></linearGradient>
<radialGradient id="gr" cx=".3" cy=".25" r=".9"><stop offset="0" stop-color="#d6d6d6"/><stop offset="1" stop-color="#8e8e8e"/></radialGradient>
</defs>'''
def frond(sx,sy,ex,ey,bulge,droop,leaf='leaf'):
    mx,my=(sx+ex)/2,(sy+ey)/2
    dx,dy=ex-sx,ey-sy
    l=math.hypot(dx,dy); nx,ny=-dy/l,dx/l
    c1=(mx+nx*bulge,my+ny*bulge-droop); c2=(mx-nx*bulge*.35,my-ny*bulge*.35+droop*.2)
    return (f'<path d="M{sx:.1f} {sy:.1f}Q{c1[0]:.1f} {c1[1]:.1f} {ex:.1f} {ey:.1f}Q{c2[0]:.1f} {c2[1]:.1f} {sx:.1f} {sy:.1f}Z" fill="url(#{leaf})"/>'
            f'<path d="M{sx:.1f} {sy:.1f}Q{mx+nx*bulge*.15:.1f} {my+ny*bulge*.15-droop*.4:.1f} {ex:.1f} {ey:.1f}" fill="none" stroke="#0c5a26" stroke-width="1.4" opacity=".55"/>')
def palm(P,s,p0,p1,p2,p3,w,k,fronds,coco):
    """Palme: Stamm als verjuengte Kurve mit Ringen, Wedel mit Fiedern, Kokosnuesse."""
    out=[]
    pts=[P(*p) for p in (p0,p1,p2,p3)]
    def B(t):
        u=1-t
        return tuple(u**3*pts[0][i]+3*u*u*t*pts[1][i]+3*u*t*t*pts[2][i]+t**3*pts[3][i] for i in (0,1))
    N=24; left=[];right=[]
    for i in range(N+1):
        t=i/N; x,y=B(t); x2,y2=B(min(1,t+.01)); x1,y1=B(max(0,t-.01))
        dx,dy=x2-x1,y2-y1; l=math.hypot(dx,dy) or 1
        nx,ny=-dy/l,dx/l
        wd=(w*(1.55-.85*t)*k+(1.2*s if t<.08 else 0))*s/2*1.0
        left.append((x+nx*wd,y+ny*wd)); right.append((x-nx*wd,y-ny*wd))
    poly=left+right[::-1]
    out.append('<polygon points="'+' '.join(f'{x:.1f},{y:.1f}' for x,y in poly)+'" fill="url(#trunk)" stroke="#4a2a0c" stroke-width="%.1f" stroke-linejoin="round"/>'%(1.1*s))
    for i in range(2,N,2):
        a,b=left[i],right[i]
        out.append(f'<path d="M{a[0]:.1f} {a[1]:.1f}Q{(a[0]+b[0])/2:.1f} {(a[1]+b[1])/2+2.2*s*k:.1f} {b[0]:.1f} {b[1]:.1f}" stroke="#3d220a" stroke-width="{1.5*s*k:.1f}" fill="none" opacity=".55"/>')
    hx,hy=pts[3]
    # Wedel hinten (dunkel) zuerst, dann vorn (hell)
    order=sorted(fronds,key=lambda f:abs(f[0]+90),reverse=False)
    for idx,(ang,ln) in enumerate(order):
        L=70*s*k*ln; a=math.radians(ang)
        sag=L*(.62 if abs(math.cos(a))>.6 else .38)
        dark=idx%2==0
        col1,col2=('#1b8f3c','#0f6f2e') if dark else ('#4fd45a','#2fb24a')
        def Q(t): return (hx+math.cos(a)*L*t, hy+math.sin(a)*L*t+sag*t*t)
        ds=[];dl=[]
        for j in range(1,15):
            t=j/15; x,y=Q(t); tx,ty=math.cos(a)*L,math.sin(a)*L+2*sag*t; tl=math.hypot(tx,ty); tx,ty=tx/tl,ty/tl
            ll=(.34*L)*(math.sin(math.pi*min(1,t*.92+.08))**.7)*(1-.25*t)
            for side in (-1,1):
                nx,ny=-ty*side,tx*side
                vx,vy=nx*.75+tx*.45,ny*.75+ty*.45+.55; vl=math.hypot(vx,vy); vx,vy=vx/vl,vy/vl
                seg=f'M{x:.1f} {y:.1f}L{x+vx*ll:.1f} {y+vy*ll:.1f}'
                (ds if side<0 else dl).append(seg)
        out.append(f'<path d="{"".join(ds)}" stroke="{col1}" stroke-width="{3.2*s*k:.1f}" stroke-linecap="round" fill="none"/>')
        out.append(f'<path d="{"".join(dl)}" stroke="{col2}" stroke-width="{3.2*s*k:.1f}" stroke-linecap="round" fill="none"/>')
        pa=' '.join(f'{Q(j/12)[0]:.1f} {Q(j/12)[1]:.1f}' for j in range(1,13))
        out.append(f'<path d="M{hx:.1f} {hy:.1f}L{pa}" stroke="#0c5a26" stroke-width="{1.5*s*k:.1f}" fill="none" opacity=".8"/>')
    out.append(f'<circle cx="{hx:.1f}" cy="{hy+2*s*k:.1f}" r="{6*s*k:.1f}" fill="#6e4018"/>')
    if coco:
        for dx,dy,r in ((-7,9,5.6),(5,11,5.6),(-1,15,5.2)):
            out.append(f'<circle cx="{hx+dx*s:.1f}" cy="{hy+dy*s:.1f}" r="{r*s:.1f}" fill="#7a4a1c" stroke="#3d220a" stroke-width="{1*s:.1f}"/><circle cx="{hx+dx*s-1.6*s:.1f}" cy="{hy+dy*s-1.6*s:.1f}" r="{1.6*s:.1f}" fill="#c08a4a" opacity=".8"/>')
    return ''.join(out)
def mark(cx,cy,s,sunray=True):
    """Eigene Palmeninsel auf einer Iso-Kachel; 200x200 Einheiten, Mitte der Kachel bei (cx,cy)."""
    def P(x,y): return (cx+(x-100)*s, cy+(y-100)*s)
    g=[]
    # Kachel (Wasser)
    top=[(100,118),(196,166),(100,214),(4,166)]
    tp=' '.join(f'{P(*p)[0]:.1f},{P(*p)[1]:.1f}' for p in top)
    left=[(4,166),(100,214),(100,236),(4,188)]; right=[(196,166),(100,214),(100,236),(196,188)]
    f=lambda pts:' '.join(f'{P(*p)[0]:.1f},{P(*p)[1]:.1f}' for p in pts)
    g.append(f'<polygon points="{f(left)}" fill="#0b6c79"/><polygon points="{f(right)}" fill="#0d8794"/>')
    g.append(f'<polygon points="{tp}" fill="url(#sea)" stroke="#0a5f6c" stroke-width="{2*s:.1f}" stroke-linejoin="round"/>')
    # Wellenstriche
    for x1,y1,x2 in [(26,170,46),(150,190,174),(120,206,136)]:
        a=P(x1,y1);b=P(x2,y1)
        g.append(f'<path d="M{a[0]:.1f} {a[1]:.1f}Q{(a[0]+b[0])/2:.1f} {a[1]-4*s:.1f} {b[0]:.1f} {b[1]:.1f}" fill="none" stroke="#fff" stroke-width="{2.2*s:.1f}" stroke-linecap="round" opacity=".7"/>')
    # Sandinsel
    c=P(100,170)
    g.append(f'<ellipse cx="{c[0]:.1f}" cy="{c[1]+5*s:.1f}" rx="{58*s:.1f}" ry="{25*s:.1f}" fill="#0a5f6c" opacity=".35"/>')
    g.append(f'<ellipse cx="{c[0]:.1f}" cy="{c[1]:.1f}" rx="{56*s:.1f}" ry="{24*s:.1f}" fill="url(#sand)" stroke="#c99a2a" stroke-width="{1.6*s:.1f}"/>')
    g.append(f'<ellipse cx="{c[0]-12*s:.1f}" cy="{c[1]-6*s:.1f}" rx="{18*s:.1f}" ry="{6*s:.1f}" fill="#fff6c8" opacity=".6"/>')
    # Sonne
    sx,sy=P(166,34)
    if sunray:
        for k in range(12):
            a=k*math.pi/6
            g.append(f'<path d="M{sx+math.cos(a)*19*s:.1f} {sy+math.sin(a)*19*s:.1f}L{sx+math.cos(a)*27*s:.1f} {sy+math.sin(a)*27*s:.1f}" stroke="#ffb02e" stroke-width="{3.4*s:.1f}" stroke-linecap="round"/>')
    g.append(f'<circle cx="{sx:.1f}" cy="{sy:.1f}" r="{15*s:.1f}" fill="url(#sun)"/>')
    # Palmen: hinten klein, vorn gross
    g.append(palm(P,s,(76,172),(66,150),(44,126),(40,108),6.5,.62,[(-165,.9),(-130,.7),(-95,.55),(-60,.7),(-25,.9),(5,1)],coco=False))
    g.append(palm(P,s,(98,170),(92,134),(104,96),(122,60),10,1,[(-172,1.0),(-150,.95),(-122,.8),(-96,.65),(-70,.8),(-42,.95),(-14,1.0),(14,.9),(168,.8)],coco=True))
    # Buschwerk und Muschel auf dem Sand
    for gx,gy in ((128,176),(76,182),(112,186)):
        q=P(gx,gy)
        g.append(''.join(f'<path d="M{q[0]:.1f} {q[1]:.1f}Q{q[0]+dx*s*.5:.1f} {q[1]-12*s:.1f} {q[0]+dx*s:.1f} {q[1]-(9+abs(dx)*.3)*s:.1f}" stroke="#2fb24a" stroke-width="{1.8*s:.1f}" fill="none" stroke-linecap="round"/>' for dx in (-9,-3,4,10)))
    q=P(140,168)
    g.append(f'<ellipse cx="{q[0]:.1f}" cy="{q[1]:.1f}" rx="{5*s:.1f}" ry="{3.4*s:.1f}" fill="#ff9aa8" stroke="#c9566a" stroke-width="{.9*s:.1f}"/>')
    return ''.join(g)
def svg(w,h,body): return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w}" height="{h}">{DEFS}{body}</svg>'
def bar(x,y,w,h):
    lines=''.join(f'<path d="M{x+i*34} {y+h}L{x+i*34+48} {y}" stroke="{c}" stroke-width="1.4" opacity=".75"/>' for i,c in zip(range(int(w/34)),['#35d5ea','#d3a6ff']*50))
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{h/2}" fill="url(#pu)"/><clipPath id="c{x}{y}"><rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{h/2}"/></clipPath><g clip-path="url(#c{x}{y})">{lines}</g>'
for name,tag,sub in (('OpenHolidayIsland','lang','Inselwirtschaft im Stil von 1996'),):
    n=len(name)
    # Wortmarke hell/dunkel
    for mode,bg,fg,acc in (('dunkel','#1c2330','#ffffff','#35d5ea'),('hell','#f4f1ea','#1c2330','#7a2fc4')):
        W=360+int(n*50);H=250
        body=(f'<rect width="{W}" height="{H}" rx="20" fill="{bg}"/>'+mark(120,118,.78)+
              f'<text x="250" y="132" {SERIF} font-size="76" fill="{fg}"><tspan fill="{acc}" font-style="italic">Open</tspan>{name[4:]}</text>'
              +bar(252,150,W-290,12)+
              f'<text x="252" y="205" {SERIF} font-size="24" fill="{fg}" opacity=".8" letter-spacing="3">{sub.upper()}</text>')
        open(f'{OUT}logo-{tag}-wortmarke-{mode}.svg','w').write(svg(W,H,body))
    # Symbol (App-Icon)
    open(f'{OUT}logo-{tag}-symbol.svg','w').write(svg(512,512,
        '<rect width="512" height="512" rx="96" fill="#14283a"/><rect x="10" y="10" width="492" height="492" rx="88" fill="none" stroke="#35d5ea" stroke-width="5" opacity=".55"/>'
        +mark(256,236,1.5)+f'<text x="256" y="470" text-anchor="middle" {SERIF} font-size="{54 if n<12 else 40}" fill="#fff"><tspan fill="#35d5ea" font-style="italic">Open</tspan>{name[4:]}</text>'))
    # Fenster-Plakette im Stil der Originaloberfläche (grau, Titelleiste lila)
    W,H=900,420
    body=(f'<rect width="{W}" height="{H}" fill="#000"/><rect x="6" y="6" width="{W-12}" height="{H-12}" fill="url(#gr)" stroke="#ececec" stroke-width="3"/>'
          +f'<rect x="10" y="10" width="26" height="24" fill="#cfcfcf" stroke="#404040" stroke-width="2"/><rect x="16" y="20" width="14" height="4" fill="#404040"/>'
          +f'<rect x="36" y="10" width="{W-46}" height="24" fill="url(#pu)"/>'
          +''.join(f'<path d="M{36+i*37} 34L{36+i*37+52} 10" stroke="{c}" stroke-width="1.4" opacity=".75"/>' for i,c in zip(range(int((W-46)/37)),['#35d5ea','#d3a6ff']*40))
          +mark(215,225,1.3)
          +f'<text x="410" y="205" {SERIF} font-size="{92 if n<12 else 70}" fill="#fff" stroke="#3a3a3a" stroke-width="1.2"><tspan font-style="italic">Open</tspan></text>'
          +f'<text x="410" y="{300 if n<12 else 290}" {SERIF} font-size="{92 if n<12 else 66}" fill="#fff" stroke="#3a3a3a" stroke-width="1.2">{name[4:]}</text>'
          +f'<text x="412" y="{360}" {SERIF} font-size="24" fill="#f0f0f0" font-style="italic">{sub}</text>')
    open(f'{OUT}logo-{tag}-fenster.svg','w').write(svg(W,H,body))

# Rundes Abzeichen (Avatar)
open(f'{OUT}logo-lang-rund.svg','w').write(svg(512,512,
    '<defs><clipPath id="rc"><circle cx="256" cy="256" r="244"/></clipPath><linearGradient id="sky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#2a1c5e"/><stop offset=".55" stop-color="#e2587a"/><stop offset="1" stop-color="#ffc06a"/></linearGradient></defs>'
    '<circle cx="256" cy="256" r="250" fill="#f4f1ea"/><g clip-path="url(#rc)"><rect width="512" height="512" fill="url(#sky)"/>'
    +mark(256,222,1.45)+'</g><circle cx="256" cy="256" r="244" fill="none" stroke="#14283a" stroke-width="8"/>'))
# Breites Banner mit Abendhimmel
W,H=1280,400
stars=''.join(f'<circle cx="{(i*397)%W}" cy="{(i*131)%170+14}" r="{1.2+(i%3)*.6}" fill="#fff" opacity=".7"/>' for i in range(40))
open(f'{OUT}logo-lang-banner.svg','w').write(svg(W,H,
    '<defs><linearGradient id="dusk" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#14183c"/><stop offset=".6" stop-color="#7a2f7c"/><stop offset="1" stop-color="#f58a5c"/></linearGradient></defs>'
    f'<rect width="{W}" height="{H}" rx="24" fill="url(#dusk)"/>{stars}'
    f'<rect y="{H-70}" width="{W}" height="70" rx="24" fill="#0b6c79"/><rect y="{H-70}" width="{W}" height="30" fill="#0b6c79"/>'
    +mark(1075,190,1.3,sunray=False)
    +f'<text x="60" y="190" {SERIF} font-size="102" fill="#fff"><tspan fill="#35d5ea" font-style="italic">Open</tspan>HolidayIsland</text>'
    +bar(64,214,640,14)
    +f'<text x="64" y="282" {SERIF} font-size="34" fill="#fff" opacity=".9" letter-spacing="4">INSELWIRTSCHAFT IM STIL VON 1996</text>'))
