# REFERENCE ONLY, not for the game: the python that drew the approved pictures of the BAD SECTORS look.
# One array cell = one game pixel (16 pixels = 1 world unit, 384 x 216 on a 16:9 screen). Y goes up.
# Port the recipe to HLSL: PAL (8 shades), ramp (dither between two shades), scene (bricks, black heart, edges, light of the ball),
# bg('heat') = DEAD HEATSINK, bg('void') = VOID, hole = the black hole of the start.
import numpy as np,cv2,math
W,H,P=384,216,16
yy,xx=np.mgrid[0:H,0:W]; X=xx; Y=H-1-yy       # Y up, pixels
B4=np.array([[0,8,2,10],[12,4,14,6],[3,11,1,9],[15,7,13,5]])/16+1/32
BY=np.tile(B4,(H//4+1,W//4+1))[:H,:W]
def h(*a):
    s=np.zeros(np.broadcast(*a).shape)
    for i,v in enumerate(a): s=s+np.asarray(v,float)*(12.9898,78.233,37.719,91.7)[i]
    return np.mod(np.sin(s)*43758.5453,1)
def noise(x,y,s=0):
    i,j=np.floor(x),np.floor(y);f,g=x-i,y-j;f=f*f*(3-2*f);g=g*g*(3-2*g)
    return (h(i,j,s)*(1-f)+h(i+1,j,s)*f)*(1-g)+(h(i,j+1,s)*(1-f)+h(i+1,j+1,s)*f)*g
def hexc(s): return np.array([int(s[i:i+2],16) for i in(0,2,4)])/255
PAL={ # 8 shades dark -> light
 'violet':['040208','0a0614','130b24','1f1238','33205a','553692','8f62d8','d9b8ff'],
 'amber':['050301','0d0702','190d03','2b1705','4f2b08','8a4e0e','cf8a22','ffdf7a'],
 'bone':['040307','0b0914','141122','211d35','393352','5f5880','9a92b4','e0daea'],
 'rust':['050203','0e0506','1a090b','2c1013','4b1c1e','7d3430','bf6a52','ffc9a0'],
 'teal':['010405','030b0e','061519','0b2329','143b43','246570','4aa3a8','b6f2e6']}
def ramp(pal,v):  # v 0..7 float -> dithered index
    c=np.array([hexc(s) for s in PAL[pal]]); q=np.clip(np.floor(v+BY),0,7).astype(int); return c[q],q
def bg(kind):
    v=np.zeros((H,W))+.55
    if kind=='void':
        v=.35+noise(X/46,Y/30,1)*1.5+noise(X/17,Y/12,2)*.5
        d=(X+Y*1.1)%67; v+=((d<1)&(h(np.floor((X-Y)/9),np.floor((X+Y*1.1)/67))>.55))*.9
        for cx,w,top in((52,14,150),(300,18,120),(352,12,178),(150,12,96)):
            m=(abs(X-cx)<w/2)&(Y<top); cap=(abs(X-cx)<w/2+4)&(Y<top)&(Y>top-5); tx=h(X//2,Y//2,3)
            v=np.where(m|cap,1.15+(tx>.62)*.9+((X-cx)<-w/2+2)*.7+(cap&(Y>top-2))*.9,v)
        dx,dy=X-222,Y-128; r=np.hypot(dx,dy); R=44
        for k in range(1,6): v=np.where((abs(r-R-4-k*k*1.6)<.55)&(h(np.round(np.arctan2(dy,dx)*14),k)>.3),2.6-k*.25,v)
        v=np.where(r<R,0,v); v=np.where(abs(r-R)<1.6,6.4-1.6*((dx-dy)>20),v)
    if kind=='crypt':
        cw,ch=56,46; cx=X%cw; cy=(Y+8)%ch; col=X//cw; row=(Y+8)//ch
        v=np.full((H,W),.95)+noise(X/40,Y/26,4)*.8
        ins=(abs(cx-cw/2)<19)&(cy<34); arch=ins&((cy<22)|(np.hypot(cx-cw/2,(cy-22)*1.55)<19))
        ring=(~arch)&(abs(cx-cw/2)<22)&((cy<22)|(np.hypot(cx-cw/2,(cy-22)*1.5)<22))
        tex=h(X//3,Y//2,5)
        v=np.where(arch,v,1.9+(tex>.6)*.7); v=np.where(ring,2.8,v)
        v=np.where(cy>=40,2.3+(cy==45)*1.1+((X+row*8)%16==0)*-1,v)
        v=np.where(arch&(h(col,row,9)>.7)&(cx%9==0),1.9,v)
        v=v*(0.35+.65*np.clip(Y/90,0,1))
    if kind=='grave':
        v=.5+noise(X/50,Y/34,6)*1.1
        for s,(tw,base,g,br) in enumerate(((20,70,34,1.5),(28,40,48,2.1),(40,6,70,2.9))):
            for k in range(-1,W//g+2):
                a=(h(k,s,1)-.5)*.32; cx=k*g+h(k,s,2)*12; cy=base+h(k,s,3)*16; hh=tw*1.3
                dx,dy=X-cx,Y-cy; u=dx*math.cos(a)+dy*math.sin(a); w=-dx*math.sin(a)+dy*math.cos(a)
                m=(abs(u)<tw/2)&(w<hh)&(w>-60); e=m&((abs(u)>tw/2-1)|(w>hh-1)); 
                v=np.where(m,br*.45+(h(X//2,Y//2,s)>.8)*.35,v); v=np.where(e&(w>-8),br+.5,v)
                n=m&(abs(u+tw*.27)<tw*.1)&(abs(w-hh*.8)<1); y=m&(abs(u)<tw*.2)&(abs(w-hh*.42)<tw*.2)&((abs(abs(u)-tw*.17)<1)|(abs(abs(w-hh*.42)-tw*.17)<1))
                v=np.where(n|y,br+.1,v)
            v=v*np.where(True,1,1)
        v=np.where(Y<26,v*.5,v)
    if kind=='fins':
        v=.35+noise(X/40,Y/40,7)*.8
        f=X%24; v=np.where(f<7,1.15+(f==0)*1.3+(h(X//24,Y//3)>.85)*.5,v)
        v=np.where((Y+ (X//24)%3*31)%92<3,2.1,v)
        for cx,l in((70,118),(206,150),(318,84)):
            m=Y>H-l; c=((Y)%9); ring=m&(((abs(abs(X-cx)-2)<.6)&(c>1)&(c<8))|((abs(X-cx)<2)&((c<=1)|(c==8)))); v=np.where(ring,3.3,v)
        v*=.5+.5*np.clip((H-Y)/150,0,1)*1.1
    return v
S=[(0,13.5,1.5,13.5),(1.5,3,4,3),(5.5,1.2,7,1.2),(12.5,4,4.5,4),(19,2.6,5,2.6),(22.5,13.5,1.5,13.5),(4,8.4,5,1),(10.6,10.9,3,1),(17.4,7.6,3.4,1),(17.4,12.4,1,4),(3,6.2,0,0),(20.8,10.2,1.7,1),(8.6,5.1,2,.75)]
SPK=[(x+.5,1.2) for x in range(6,12)]+[(19.9,7.6),(19.1,7.6)]+[(4.6,8.4)]; SAW=[(16.9,4.1,.85)]; DI=(21.6,11.2); BALL=(9.9,7.3); END=(20.6,3.7)
def scene(kind,pal,light='ball',amb=.34,seed=0):
    v=bg(kind); bx,by=BALL[0]*P,BALL[1]*P; d=np.hypot(X-bx,Y-by)/P
    L=np.clip(1.15-d/6.2,0,1)**1.2 if light=='ball' else np.ones((H,W))*.62
    v=v*(amb+.20+.95*L) if light=='ball' else v*.72
    img,_=ramp(pal,v); 
    for n,(x,t,w,hh) in enumerate(S):
        if w==0: continue
        x0,y1,x1,y0=round(x*P),round(t*P),round((x+w)*P),round((t-hh)*P); m=(X>=x0)&(X<x1)&(Y<y1)&(Y>=y0)
        u=X-x0; dn=y1-1-Y; up=Y-y0; rt=x1-1-X; row=dn//8; bu=(u+(row%2)*8); br=bu//16
        b=2.1+h(br,row,n)*1.3; mort=(dn%8==7)|(bu%16==15); hi=(dn%8==0)|(bu%16==0)
        b=b+hi*.8-mort*2.1+(h(X//2,Y//2,n)>.86)*-.8
        e=np.minimum(np.minimum(dn,up),np.minimum(u,rt)); b=b*np.clip(1.15-e/26,.10,1)   # black heart
        b=np.where((up<4)&(h(X,Y//2,n)>.25+up*.2),.3,b)
        b=np.where(u<1,np.maximum(b,4.2),b); b=np.where(rt<1,np.maximum(b,3.0),b)
        b=np.where(dn==1,5.0,b); b=np.where(dn<1,6.6,b); b=np.where((dn==2)&(h(X//3,n)>.5),4.6,b)
        if light=='ball': b=b*(amb+np.where(dn<1,.50,np.where(u<1,.36,.18))+.95*L)
        else: b=b*.9
        c,_=ramp(pal,np.clip(b,0,7)); img[m]=c[m]
    red=[hexc(s) for s in('3a0208','a50b16','ff2a2a','ff9a80')]
    def put(m,c): img[m]=c
    for x,y in SPK:
        cx,y0=round(x*P),round(y*P)
        for k in range(14):
            w=(13-k)//2+ (0 if k>10 else 0)
            for dx in range(-w//1+ (w>6),w+1):
                if 0<=y0+k<H and 0<=cx+dx<W: img[H-1-(y0+k),cx+dx]=red[3] if dx==-w and k>2 else red[2] if dx<=0 else red[1]
    for x,y,r in SAW:
        a=np.arctan2(Y-y*P,X-x*P); rr=np.hypot(X-x*P,Y-y*P); R=r*P*(1-.16*((a*12/6.2832)%1)); put(rr<R,red[1]); put((rr<R)&(rr>R-2.2),red[2]); put(rr<5,red[0]); put(abs(rr-5)<.8,red[3]); put(rr<1.5,red[3])
    x,y=DI; q=abs(X-x*P)/7+abs(Y-y*P)/8.5; put(q<1,hexc('19b7ff')); put((q<1)&(X<x*P)&(Y>y*P),hexc('a8f4ff')); put((q<1)&(X>=x*P)&(Y<y*P),hexc('0b6fc0'))
    ex,ey=END[0]*P,END[1]*P; q=np.hypot((X-ex)/10,(Y-ey)/17); put(q<1,hexc('02140a')); put(abs(q-.93)<.09,hexc('35f08a'))
    for k in range(1,15):   # trail
        tx,ty=bx-k*5.2,by-k*1.9+k*k*.14; s=max(1,4-k//4); m=(abs(X-tx)<s)&(abs(Y-ty)<s)&(BY>k/16); put(m,hexc('7a3ad0') if k>4 else hexc('b36bff'))
    r=np.hypot(X-bx,Y-by); put(r<8.2,hexc('1a0830')); put((r<8.2)&(r>6.4),hexc('d79bff')); put((r<6.4)&(h(X//2,Y//2,8)>.72),hexc('a457ff')); put((np.hypot(X-bx+3,Y-by-3)<1.5),hexc('ffffff'))
    # 3 lives, lower left
    for k in range(3):
        ox,oy=8+k*15,7; m=(X>=ox)&(X<ox+10)&(Y>=oy)&(Y<oy+13)&~((X-ox>6)&(Y-oy>9)); put(m,hexc('05030a')); e=m&((X==ox)|(X==ox+9)|(Y==oy)|(Y==oy+12)|((X-ox==6)&(Y-oy>=9))|((Y-oy==9)&(X-ox>=6))); put(e,hexc('d9b8ff')); put(np.hypot(X-ox-4.5,Y-oy-5)<2.4,hexc('a457ff'))
    return img
def big(img,s=5): 
    f=cv2.resize((np.clip(img,0,1)*255).astype('u1')[...,::-1],None,fx=s,fy=s,interpolation=cv2.INTER_NEAREST).astype(np.float32)
    g=cv2.GaussianBlur(np.maximum(f-165,0),(0,0),s*1.8); return np.clip(f+g*.8,0,255).astype('u1')
PAL['gold']=['050402','0b0803','151005','241b08','3d2f0e','6b5418','b39330','f4dc78']
def R_(x0,y0,x1,y1): return (X>=x0)&(X<x1)&(Y>=y0)&(Y<y1)
def box(v,x0,y0,x1,y1,f,e):
    m=R_(x0,y0,x1,y1); i=R_(x0+1,y0+1,x1-1,y1-1); v=np.where(m,e,v); return np.where(i,f,v)
old=bg
def bg(kind):
    if kind=='heat':
        v=.35+noise(X/40,Y/40,7)*.7; f=X%24
        v=np.where(f<8,1.25+(f==0)*1.5+(f==7)*.4+(h(X//24,Y//3)>.86)*.6,v)
        rod=(Y+(X//72)*37)%108; v=np.where(rod<5,1.7+(rod==4)*1.3,v)
        for cx,l in((214,150),(318,84)):
            m=Y>H-l; c=Y%9; ring=m&(((abs(abs(X-cx)-2)<.6)&(c>1)&(c<8))|((abs(X-cx)<2)&((c<=1)|(c==8)))); v=np.where(ring,3.3,v)
        # broken fins: bites at the bottom
        cut=30+h(X//24,4)*70; v=np.where((f<8)&(Y<cut)&(h(X//3,Y//4)>.35+(cut-Y)*-.006+.2),v*.35,v)
        return v
    return old(kind)
def hole(img,cx,cy,R,pal):
    dx,dy=X-cx,Y-cy; r=np.hypot(dx,dy); a=np.arctan2(dy,dx); 
    for k in range(1,6): m=(abs(r-R-3-k*k*1.2)<.55)&(h(np.round(a*12),k)>.25+k*.1); img[m]=hexc('553692' if k<3 else '2d1a55')
    img[r<R]=0; img[abs(r-R)<1.7]=hexc('d9b8ff'); img[(abs(r-R)<1.7)&(dx-dy>R*.5)]=hexc('8f62d8')
if __name__=='__main__':
    cv2.imwrite('reference.png',big(scene('heat','amber')))
