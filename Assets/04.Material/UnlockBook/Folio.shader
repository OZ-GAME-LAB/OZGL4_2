Shader "GameLab/Unlock/Folio" {
 Properties { _MainTex("Cover",2D)="white"{} _Lining("Leather",2D)="white"{} _Clasp("Latch",2D)="white"{} }
 SubShader {
 Tags{"RenderType"="Opaque"}
 Cull Off ZWrite On ZTest LEqual
 Pass {
 CGPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _MainTex,_Lining,_Clasp;
 float4 _Leaf; // index, angle, thickness, curvature
 float4 _Phase; // time, landing, opening, latch
 float4 _Stage; // x, y, pitch, width
 float4 _Move; // roll, yaw, light, page intensity
 float _Spread;
 float4 _Stock; // leaf number, tension, air gap, angle of turn
 float _Lid;
 struct app { float4 vertex:POSITION;float2 uv:TEXCOORD0; };
 struct pix { float4 pos:SV_POSITION;float2 uv:TEXCOORD0; float3 data:TEXCOORD1; };
 #define TAU 6.2831853
 float sq(float v){return v*v;}
 float2 turn(float2 v,float a){float s=sin(a),c=cos(a);return float2(c*v.x-s*v.y,s*v.x+c*v.y);}
 pix vert(app v){
    pix o;
    float2 uv=v.uv;
    float w=_Stage.w;
    float kind=_Leaf.x;
    float2 paper=uv;
    float latch=_Phase.w;
    bool tab=kind>2.5&&kind<3.5;
    bool block=kind>3.5&&kind<5.5;
    bool leaf=kind>.5&&kind<1.5;
    float tilt=_Leaf.y;
    float depth=_Leaf.z;
    if(block){
        float left=step(4.5,kind);
        float angle=(.009+.033*uv.y+_Leaf.y)*_Leaf.z;
        tilt=lerp(angle,3.14159265-angle,left);
        depth=(-.051+.05*uv.y)*(1.-2.*left);
        paper=float2(uv.x,0.);
    }
    float dr=paper.x;
    float fore=dr;
    float h=(paper.y-.5)*1.111;
    if(leaf){fore*=.954;h*=.954;}
    if(block)h=-.5274;
    // Tangent integrated along a bent leaf. The binding never separates.
    float curve=_Leaf.w*(1.+.11*paper.y);
    if(leaf){
        // The upper corner leads the bottom, the inner seam stays fixed.
        float drag=_Stock.y*(.89+.11*cos(_Stock.x*1.5));
        float corner=(uv.y-.5);
        tilt+=drag*corner*(.254+.114*cos(_Stock.w*6.283));
        curve-=drag*(.29*corner+.15*corner*corner);
        h+=.042*drag*dr*dr*sin(3.14*uv.y+_Stock.w*3.45);
    }
    float theta=tilt+curve*(dr-.51);
    float2 u;
    if(abs(curve)>.0001){
        float t0=tilt-curve*.51;
        u=float2(sin(theta)-sin(t0),cos(theta)-cos(t0))/curve;
        u*=.954;
    }else u=float2(cos(tilt),-sin(tilt))*fore;
    u+=float2(-sin(theta),-cos(theta))*depth;
    float3 p=float3(u.x,h,u.y);
    if(tab){
        // The free end curls outwards while the other end remains riveted to the fore edge.
        float len=1.-uv.x;
        float bend=sin(latch*3.141593);
        float swing=3.141593*latch*(1.+.5*smoothstep(.73,1.,latch))+.56*bend*len;
        float x=.992-.236*len*cos(swing)+.011*bend;
        float z=-.073-.236*len*sin(swing)+.143*smoothstep(.28,.91,latch);
        p=float3(x,.0056+(uv.y-.5)*.098-.031*len*bend,z);
    }else if(kind>5.5&&kind<6.5){
        float2 rim=turn(float2(.991,-.058+.023*uv.x),-tilt);
        p=float3(rim.x,(uv.y-.5)*1.095,rim.y);
    }else if(kind>6.5){
        float thick=1.-smoothstep(.98,1.22,_Phase.x);
        if(kind<7.5)p=float3(.945,(uv.y-.5)*1.022,.051-.099*uv.x*thick);
        else p=float3(.025+uv.x*.907,-.5265,.051-.099*uv.y*thick);
    }
    p.yz=turn(p.yz,_Stage.z);
    p.xz=turn(p.xz,_Move.y);
    p.xy=turn(p.xy,_Move.x);
    p*=w;
    p.xy+=_Stage.xy;
    float den=1.+p.z/2530.;
    o.pos=float4(p.xy/float2(960.,540.),(.5+p.z/2800.)*den,den);
    #if UNITY_UV_STARTS_AT_TOP
       o.pos.y=-o.pos.y;
    #endif
    #if UNITY_REVERSED_Z
       o.pos.z=o.pos.w-o.pos.z;
    #endif
    o.uv=uv;
    o.data=float3(theta,p.z,kind);
    return o;
 }
 float stroke(float x){return saturate(1.21-abs(x)/max(.001,fwidth(x)));}
 float rnd(float2 q){return frac(52.982*frac(dot(q,float2(.06711056,.00583715))));}
 // The plates are drawn on the deforming vellum. Each signature has a different engraving.
 float3 vellum(float2 uv,float theta,float contact,float light,float t){
    float k=_Stock.x,flow=_Stock.y;
    float seed=rnd(float2(k,5.3));
    float2 pt=(uv-float2(.517,.51))*float2(1.,1.11);
    float2 frame=abs(uv-.5);
    float dx=.5-max(frame.x,frame.y);
    float d=length(pt);
    float a=atan2(pt.y,pt.x);
    float2 corner=frame-float2(.4,.404);
    float rough=rnd(floor(uv*float2(591.,872.)));
    float grain=.956+.062*rough+.042*sin(uv.x*17.+.35*sin(uv.y*31.)+seed*3.);
    float3 faded=lerp(float3(.586,.378,.203),float3(.726,.537,.313),seed);
    float3 sheet=faded*grain;
    float rust=exp2(-dx*22.);
    sheet*=1.-rust*float3(.23,.36,.48);
    float flourish=stroke(dx-.042)+.49*stroke(dx-.061);
    flourish+=stroke(length(corner)-.03)+.6*stroke(abs(corner.x)+abs(corner.y)-.057);
    float2 braid=float2(.45-frame.x,.45-frame.y);
    float vine=length(braid-float2(.043,.043));
    float acanthus=stroke(vine-.081)*step(0.,min(braid.x,braid.y));
    float arc=atan2(braid.y-.043,braid.x-.043);
    acanthus+=.72*stroke(vine-.075-.014*cos(arc*11.))*smoothstep(.075,.49,arc)*(1.-smoothstep(1.18,1.54,arc));
    float edgeBeads=stroke(dx-.052)*step(.91,cos((frame.x+frame.y)*254.));
    flourish+=acanthus+edgeBeads;
    float3 foil=float3(1.,.581,.192);
    float sun=.5+.5*cos(8.*a+seed*3.14);
    float compass=stroke(d-.248)+.7*stroke(d-.261)+.68*stroke(d-.168);
    compass+=.77*stroke(d-.237)*step(.31,cos(72.*a));
    compass+=.66*stroke(d-.274)*step(.93,cos(12.*a));
    float2 orbit=turn(pt,seed*1.47+.16);
    float plate=stroke(length(orbit*float2(1.,2.36))-.235);
    plate+=.78*stroke(length(orbit.yx*float2(1.,2.89))-.208);
    plate+=.82*stroke(d-.07)+.57*stroke(d-.10-.012*sin(19.*a));
    float star=stroke(d-.078-.135*pow(sun,6.));
    star+=.63*stroke(d-.102-.055*pow(1.-sun,3.6));
    star+=stroke(d-.049)+.7*stroke(d-.027);
    float crescent=smoothstep(.096,.101,length(pt-float2(.046,.017)))*(1.-smoothstep(.126,.133,d));
    float celestial=seed<.34?plate:(seed<.67?star:.69*plate+crescent);
    float2 outer=abs(pt);
    float column=step(.039,outer.x)*step(outer.x,.365);
    float baseline=outer.y*53.+seed*3.;
    float row=floor(baseline);
    float ragged=rnd(float2(row,seed+sign(pt.x)+2.*sign(pt.y)));
    float block=column*step(.307,outer.y)*step(outer.y,.432)*step(outer.x,.274+.096*ragged);
    // Pigmented short strokes alternate ascenders, downstrokes and spaces.
    float word=uv.x*137.+ragged*19.+.16*frac(baseline);
    float dab=rnd(float2(floor(word),row+seed));
    float gap=rnd(float2(floor(word*.19),row+seed));
    float pen=1.-smoothstep(.025,.17,abs(frac(baseline)-.35-.094*sin(word*5.5+dab*3.)));
    float leg=(1.-smoothstep(.042,.20,abs(frac(word)-.36)))*smoothstep(.16,.24,frac(baseline))*(1.-smoothstep(.44+.25*dab,.58+.26*dab,frac(baseline)));
    float ink=block*saturate(pen*.72+leg)*smoothstep(.03,.27,gap)*(.62+.38*dab);
    float awning=.62*stroke(outer.y-.294)*step(outer.x,.237);
    float2 anchor=float2(outer.x-.341,pt.y+.002);
    float rose=stroke(length(anchor)-.05)+.89*stroke(abs(anchor.x)+abs(anchor.y)-.066);
    float ticks=stroke(outer.x-.342)*smoothstep(.07,.18,outer.y)*step(outer.y,.276);
    float boss=stroke(length(anchor)-.036)+.72*stroke(length(anchor)-.027);
    float needles=stroke(abs(anchor.x)+abs(anchor.y)*.41-.019);
    needles+=stroke(abs(anchor.y)+abs(anchor.x)*.41-.019);
    float gem=1.-smoothstep(.014,.018,length(anchor));
    float setting=step(.025,outer.y)*step(outer.y,.285)*step(.299,outer.x)*step(outer.x,.384);
    float sprig=stroke(outer.x-.342-.022*sin(outer.y*62.))*setting;
    sprig+=stroke(outer.x-.342+.022*sin(outer.y*62.))*setting;
    float gilt=flourish+.74*compass+.83*rose+.69*ticks+boss+.7*needles+.41*sprig;
    float printed=ink*.84+.86*celestial+.52*gilt+awning;
    sheet=lerp(sheet,float3(.079,.031,.019),saturate(printed)*.90);
    float3 garnet=float3(.22,.030,.018);
    float3 lapis=float3(.012,.050,.086);
    float3 pigment=lerp(garnet,lapis,step(seed,.40));
    float band=smoothstep(.042,.046,dx)*(1.-smoothstep(.059,.062,dx));
    float medallion=smoothstep(.231,.235,d)*(1.-smoothstep(.248,.251,d));
    float filigree=stroke(d-.21-.009*cos(18.*a+seed*3.));
    float satellite=1.-smoothstep(.009,.013,length(orbit-float2(.219,.034)));
    float celestialInk=saturate((crescent*.84)*step(.67,seed)+.77*gem+.66*band+.69*medallion+.53*filigree+.89*satellite);
    sheet=lerp(sheet,pigment,celestialInk);
    // Warm transmitted backlight, cool contact shadow and a narrow leaf-edge reflection.
    float facing=abs(cos(theta+.16));
    float air=smoothstep(.0,.17,_Stock.z);
    float distanceToEdge=1.-uv.x;
    float shade=exp2(-sq(distanceToEdge*4.7));
    float shadeWidth=saturate(_Stock.z*3.);
    float neighbour=1.-smoothstep(.71-.33*shadeWidth,.93-.21*shadeWidth,uv.x);
    float shadeAmount=(.13+.42*flow+.31*(1.-air))*(.26+.74*neighbour);
    shadeAmount*=1.-smoothstep(.38,.93,_Stock.z);
    float diffuse=.37+.54*facing+.14*sin(theta*2.+seed);
    sheet*=diffuse*(1.-shadeAmount)*(.48+.52*contact);
    sheet+=float3(.232,.079,.015)*flow*(.25+.62*shade)*(.96-.38*saturate(printed));
    float leafLight=exp2(-sq((theta-.62-uv.x*.76)*2.67));
    float lamp=exp2(-uv.x*5.)*(.14+.62*light);
    float trace=exp2(-sq((d-.25*(1.-_Stock.w)-.15)*23.));
    sheet+=foil*(lamp+.08*leafLight+.09*shade);
    float metal=stroke(dx-.007)+.69*stroke(dx-.017);
    float polish=exp2(-sq((uv.y-.15-.7*_Stock.w)*9.));
    sheet+=foil*((.076+.31*leafLight+.33*trace)*gilt+.49*trace*celestial
                  +(.28+.54*flow+.31*polish)*metal);
    sheet+=float3(1.,.8,.47)*(.17+.45*trace)*(stroke(d-.25)+.8*stroke(dx-.044)+.86*boss+.51*acanthus);
    sheet+=foil*.47*exp2(-sq((theta+.43*uv.x-.81)*6.))*(gilt+.49*celestial);
    return sheet;
 }
 float4 frag(pix i):SV_Target{
    float2 uv=i.uv;
    float2 v=uv-.5;
    float t=_Phase.x,theta=i.data.x,kind=i.data.z;
    float open=_Phase.z, light=_Move.z;
    float hinge=abs(cos(theta));
    float4 cover=tex2D(_MainTex,uv);
    float4 strap=tex2D(_Clasp,uv);
    float3 hide=tex2D(_Lining,float2(uv.x*.485+.005,uv.y)).rgb;
    float3 gold=float3(1.,.53,.135);
    float3 col=cover.rgb;
    float2 axis=abs(v);
    float edge=.5-max(axis.x,axis.y);
    float r=length(max(axis-.452,0.));
    float seam=smoothstep(.0,.145,uv.x);
    float flash=exp2(-sq(uv.x+.43*uv.y-t*2.52+.51)*57.);
    float2 key=uv-float2(.501,.348);
    float2 eye=uv-float2(.526,.61);
    float pulse=smoothstep(.38,.86,t)*(1.-smoothstep(1.06,1.32,t));
    float spill=smoothstep(.64,1.03,t)*(1.-smoothstep(1.1,1.44,t));
    if(kind>5.5){
        if(kind<6.5){
            clip(.466-axis.y);
            float brass=exp2(-abs(uv.x-.22)*28.)+.4*exp2(-abs(uv.x-.76)*26.);
            col=float3(.127,.044,.017)*(.43+.6*sin(uv.x*3.14))+gold*(.15+.64*open)*brass;
        }else{
            float2 strip=kind<7.5?uv.yx:uv;
            clip(.478-abs(strip.x-.5));
            float thread=frac(strip.y*26.+.072*sin(strip.x*14.));
            float brushed=.28+.22*thread+.17*rnd(float2(12.,floor(strip.y*26.)));
            float polish=exp2(-sq((strip.x-.4-.46*t)*6.2));
            col=float3(.68,.336,.097)*brushed*(.51+.7*polish);
        }
        return float4(col,1.);
    }else if(kind>3.5) {
        clip(.469-axis.x);
        float binder=smoothstep(.02,.24,uv.x);
        float leafIndex=uv.y*12.+.053*sin(uv.x*13.+uv.y*8.);
        float striae=.42+.31*frac(leafIndex)+.21*rnd(float2(1.,floor(leafIndex)));
        float keyLight=exp2(-sq((uv.x-.22)*4.))+.38*exp2(-sq((uv.x-.83)*8.));
        float rim=exp2(-abs(uv.y-.969)*50.)+.44*exp2(-abs(uv.y-.08)*50.);
        col=float3(.56,.277,.082)*striae*(.4+.63*keyLight)*(.44+.56*binder);
        col+=gold*(.21+.3*keyLight)*rim;
        return float4(col,1.);
    }else if(kind>2.5) {
        clip(strap.a-.15);
        float latch=_Phase.w;
        float pin=exp2(-sq((uv.x-.096)*11.)-sq(v.y*2.6));
        float snap=sin(latch*3.14159265);
        col=strap.rgb*(1.42-.71*latch)+gold*(.15*flash+pin*spill*.49);
        col+=gold*snap*exp2(-sq((uv.x-1.+latch*1.7)*7.))*(.19+strap.r);
        col*=1.-.76*smoothstep(.47,.9,latch);
    }else if(kind<.5&&theta<1.55){
        clip(cover.a-.16);
        float chisel=smoothstep(.07,.42,cover.g+.17*cover.r);
        float ridge=uv.x+.24*uv.y-.18*_Move.y-.25*theta;
        float keylight=exp2(-sq((ridge-.44-t*.41)*2.83));
        float metal=exp2(-sq((ridge-.12-1.06*t)*11.))+ .23*exp2(-sq((ridge-.23-1.06*t)*31.));
        float occlude=(1.-smoothstep(.0,.37,_Phase.w))*smoothstep(.72,.79,uv.x)*exp2(-sq((uv.y-.495)*14.));
        col=cover.rgb*(1.03+1.1*keylight+.22*flash)*(.99-.61*occlude);
        col+=float3(.19,.26,.42)*(.033+.08*chisel)*exp2(-sq((uv.x-.083)*10.));
        col+=float3(1.,.78,.42)*(metal*(.021+chisel*.78)+pulse*exp2(-length(key*float2(2.,1.))*8.)*(.025+1.5*cover.r));
        eye=uv-float2(.516,.607);
        float iris=length(eye*float2(1.,1.111));
        float corona=exp2(-sq((iris-.025)*250.));
        float ignite=exp2(-sq((iris-.012-.74*max(0.,t-.592))*24.));
        float wire=exp2(-sq((length(eye*float2(1.,.7))-.18-.28*(t-.774))*47.))*chisel;
        col+=float3(1.,.67,.21)*spill*(.74*exp2(-iris*26.)+.98*exp2(-abs(eye.y)*215.-abs(eye.x)*15.)+.35*corona);
        col+=gold*(ignite*chisel*.65+wire*.37)*pulse;
        col+=gold*exp2(-abs(.108-uv.x)*85.)*.035;
    }else if(kind<.5||kind>1.5){
        clip(.047-r);
        col=hide*2.3+gold*stroke(edge-.019)*.4;
        // Burnished leather on the exposed binding. Do not enlarge the unused atlas margins.
        float3 leather=float3(.048,.017,.011)*(.68+.26*rnd(floor(uv*740.))+.22*abs(cos(uv.x*11.)));
        leather+=gold*(stroke(edge-.011)*.29+stroke(edge-.017)*.097);
        col=lerp(col,leather,max(_Spread,1.-smoothstep(2.03,2.4,t))*(1.-smoothstep(.025,.044,edge)));
        col*=1.-.46*(1.-_Move.w)*exp2(-uv.x*3.);
    }else{
        clip(.045-r);
        if(_Move.w<.001){
            return float4(vellum(uv,theta,seam,light,t),1.);
        }
        // Parchment fibres, chased foil and a miniature star atlas on the endpapers.
        float2 u=float2(uv.x-.449,v.y*1.11);
        float d=length(u), a=atan2(u.y,u.x);
        float fiber=rnd(floor(uv*float2(500.,750.)));
        float ray=pow(abs(cos(a*4.)),10.);
        float marked=stroke(d-.303)+stroke(d-.28)+stroke(d-.211)+stroke(d-.13);
        marked+=stroke(d-.108-ray*.151);
        marked+=stroke(d-.296+.009*cos(a*84.))*.55;
        marked+=stroke(edge-.023)+.54*stroke(edge-.034);
        float2 row=float2(frac(uv.x*2.),uv.y*53.);
        float cols=step(.13,row.x)*step(row.x,.65+.21*rnd(floor(row.yy)));
        float2 glyph=float2(row.x*49.,row.y);
        float shoulder=rnd(floor(glyph));
        float letter=step(.16,shoulder)*step(.47+.31*sin(glyph.x*6.+shoulder),frac(row.y))*cols;
        float ink=letter*(1.-smoothstep(.09,.17,edge))*smoothstep(.033,.058,edge);
        marked+=.4*stroke(d-.241+.011*cos(a*32.));
        marked+=.65*stroke(d-.254)*step(.12,sin(a*39.));
        marked+=.48*stroke(d-.11+.04*sin(a*12.));
        float2 corner=axis-float2(.398,.404);
        marked+=.76*stroke(abs(corner.x)+abs(corner.y)-.037);
        marked+=.53*stroke(length(corner)-.056);
        marked+=.61*stroke(uv.y-.5)*smoothstep(.14,.32,abs(v.x));
        marked*=1.-_Spread*(.22+.50*smoothstep(.024,.14,edge));
        float stripe=saturate(cos(theta+uv.y*.14+.26)*.52+.44);
        float base=(.2+.8*seam)*(.48+.16*fiber+hide.r*1.6);
        float3 parchment=float3(.54,.308,.135)*(1.-.72*ink)*(.57+.4*hinge+.13*cos(uv.x*6.+theta));
        float3 midnight=float3(.022,.026,.059)+hide.rgb*.49;
        float gilding=pow(saturate(cos(theta+.44+uv.x*.42)),13.);
        col=lerp(parchment,midnight,_Move.w)*base;
        col+=gold*marked*(.115+gilding*.36)*(.4+.6*seam);
        col*=.49+.43*stripe+.43*hinge;
        col+=gold*(stroke(edge-.003)*(.49-.23*_Spread)+exp2(-uv.x*11.)*(.22+.68*light));
        col+=gold*(1.-hinge)*.12;
        if(_Move.w<1.){
            float span=length(float2(uv.x+.08,(uv.y-.5)*.85));
            float melt=_Move.w*1.48-.144-span;
            float deep=smoothstep(-.103,.099,melt);
            float3 midnightInk=float3(.022,.026,.059)+hide.rgb*.49;
            float3 endpaper=midnightInk*base+gold*(marked*.23+stroke(edge-.003)*.27);
            endpaper+=gold*(.16+.64*light)*exp2(-uv.x*10.);
            float3 lightPage=vellum(uv,theta,seam,light,t);
            float3 basePaper=lerp(lightPage,float3(.133,.052,.024),smoothstep(-.17,-.019,melt)*.76);
            col=lerp(basePaper,lerp(endpaper,col,smoothstep(.73,1.,_Move.w)),deep);
            float crest=exp2(-abs(melt)*36.);
            float quenched=exp2(-abs(melt-.074)*7.6);
            float cut=stroke(melt)+.46*stroke(melt-.013);
            col+=gold*(crest*(.24+.17*light)+.86*cut+.61*quenched*marked);
            float fleck=pow(saturate(rnd(floor(uv*float2(234.,281.)))),24.);
            col+=float3(1.,.79,.52)*fleck*quenched*1.37;
        }else if(_Stock.x>30.5){
            col+=gold*(.16*marked+.15*exp2(-uv.x*5.)+.32*stroke(edge-.008))*_Stock.y;
        }
    }
    col+=float3(.45,.67,1.)*.08*pow(1.-hinge,2.);
    return float4(col,1.);
 }
 ENDCG
 }
 }
}
