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
    # Stamm
    a=P(94,168); b=P(100,134); cc=P(104,100); d=P(118,66)
    g.append(f'<path d="M{a[0]:.1f} {a[1]:.1f}C{b[0]:.1f} {b[1]:.1f} {cc[0]:.1f} {cc[1]:.1f} {d[0]:.1f} {d[1]:.1f}" fill="none" stroke="url(#trunk)" stroke-width="{9*s:.1f}" stroke-linecap="round"/>')
    for t in (0.2,0.4,0.6,0.8):
        u=1-t
        x=u**3*a[0]+3*u*u*t*b[0]+3*u*t*t*cc[0]+t**3*d[0]; y=u**3*a[1]+3*u*u*t*b[1]+3*u*t*t*cc[1]+t**3*d[1]
        g.append(f'<path d="M{x-5*s:.1f} {y+1*s:.1f}L{x+5*s:.1f} {y-2*s:.1f}" stroke="#4a2a0c" stroke-width="{1.6*s:.1f}" stroke-linecap="round" opacity=".6"/>')
    # Wedel
    hx,hy=P(118,66)
    ends=[(40,70,30,0,'leaf2'),(54,112,26,0,'leaf'),(104,16,12,0,'leaf2'),(140,24,-14,0,'leaf'),(184,70,-30,0,'leaf2'),(172,114,-26,0,'leaf'),(96,74,18,0,'leaf')]
    for ex,ey,bulge,droop,leaf in ends:
        e=P(ex,ey)
        g.append(frond(hx,hy,e[0],e[1],bulge*s,droop*s,leaf))
    g.append(f'<circle cx="{hx:.1f}" cy="{hy+2*s:.1f}" r="{5*s:.1f}" fill="#6e4018"/><circle cx="{hx+6*s:.1f}" cy="{hy+5*s:.1f}" r="{4.4*s:.1f}" fill="#8a5a22"/>')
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
