Shader "Hidden/GameLab/Illustration/Lucia" {
  Properties {
     _Source ("Source", 2D) = "white" {}
     _Seconds ("Time", Float) = 0
     _Period ("Period", Float) = 12
     _Tile ("Source UV", Vector) = (0,0,1,1)
     
 _Joints ("_Joints", 2D) = "white" {}
  }
  SubShader { Tags { "Queue"="Transparent" "RenderType"="Transparent" }
   Pass {
    Cull Off ZTest Always ZWrite Off Lighting Off
    Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
    CGPROGRAM
    #pragma target 4.0
    #pragma vertex RenderVista
    #pragma fragment PaintVista
    #include "UnityCG.cginc"
    sampler2D _Joints;

    sampler2D _Source;
float4 _InspectView;
float _Seconds, _Period;
float4 _Tile;
#define tm (_Seconds)
#define cycle (_Seconds / _Period)
#define turn (6.283185307179586 * cycle)
static const float2 ART = float2(1024.0, 1536.0);
struct Layer {
    float4 position:SV_POSITION;
    float2 uv:TEXCOORD0;
    float2 at:TEXCOORD1;
    float4 aux:TEXCOORD2;
    nointerpolation int part:TEXCOORD3;
};
float4 inkLod(sampler2D tex, float2 st, float lod) {
    return tex2Dlod(tex,float4(st.x,1-st.y,0,max(0,lod-_InspectView.w)));
}
float4 ink(sampler2D tex,float2 st) {return inkLod(tex,st,0);}
float4 original(float2 st) {
    return tex2Dlod(_Source,float4(_Tile.xy+_Tile.zw*float2(saturate(st.x),1-saturate(st.y)),0,0));
}

    // Original drawing in pixels, followed by the corresponding atlas origin.
void section(int k,out float4 box,out float2 slot){
 box=0;slot=0;
 if(k==1){box=float4(596,891,175,330);slot=float2(1847,0);}
 if(k==2){box=float4(92,339,364,546);slot=float2(364,0);}
 if(k==3){box=float4(670,334,263,562);slot=float2(728,0);}
 if(k==4){box=float4(293,650,364,870);slot=float2(0,0);}
 if(k==5){box=float4(412,329,277,379);slot=float2(1279,0);}
 if(k==6){box=float4(223,287,225,325);slot=float2(1556,268);}
 if(k==7){box=float4(616,337,168,307);slot=float2(1106,474);}
 if(k==8){box=float4(715,709,38,260);slot=float2(1723,593);}
 if(k==9){box=float4(651,565,148,277);slot=float2(1424,593);}
 if(k==10){box=float4(262,490,288,474);slot=float2(991,0);}
 if(k==11){box=float4(582,473,145,389);slot=float2(1279,379);}
 if(k==12){box=float4(361,193,322,172);slot=float2(364,546);}
 if(k==13){box=float4(418,303,250,229);slot=float2(1781,330);}
 if(k==14){box=float4(307,287,420,128);slot=float2(686,562);}
 if(k==15){box=float4(489,270,151,223);slot=float2(1572,593);}
 if(k==16){box=float4(363,14,291,268);slot=float2(1556,0);}
 if(k==17){box=float4(432,87,133,146);slot=float2(686,690);}
 if(k==18){box=float4(542,124,80,148);slot=float2(1960,559);}
 if(k==19){box=float4(187,226,179,280);slot=float2(1781,559);}
 if(k==20){box=float4(277,341,30,115);slot=float2(925,690);}
 if(k==21){box=float4(207,153,106,139);slot=float2(819,690);}
}
static const float2 sheetSize=float2(2048,896);
static const float curveY=880.5;

float2 rotateDir(float2 d,float a){
    float c=cos(a),s=sin(a);return float2(c*d.x-s*d.y,s*d.x+c*d.y);
}
float ramp(float a,float b,float x){float v=saturate((x-a)/(b-a));return v*v*(3-2*v);}
float patchTime(float a,float b,float c,float d,float s){return ramp(a,b,s)*(1-ramp(c,d,s));}
float hit(float v){return exp2(-v*v);}
float around(float2 a,float2 b,float2 radius){float2 r=(a-b)/radius;return exp2(-dot(r,r));}
float2 perp(float2 v){return float2(-v.y,v.x);}
// The ribcage rides above a supported pelvis. A single shoulder transform
// carries a whole arm, preserving the elbow angle in the original drawing.
static const float2 ROOT=float2(556,548);
static const float2 JAW=float2(518,211);
static const float4 FIRST=float4(0.35,1.65,2.16,4.44), SECOND=float4(5.3,6.85,7.72,9.59), THIRD=float4(9.72,10.64,10.81,11.89);
float softStep(float a,float b,float x){
    float u=saturate((x-a)/(b-a));return u*u*u*(10+u*(6*u-15));
}
float phrase(float t,float4 t0){return softStep(t0.x,t0.y,t)*(1-softStep(t0.z,t0.w,t));}
float windAt(float t){
    float a=t*.5235987755983;
    return 1.1252*(.32*sin(3*a+.55)+.26*sin(5*a-.75)+.21*sin(2*a-.31)
        +.94*phrase(t,float4(.29,1.71,2.05,3.67))+.93*phrase(t,float4(5.29,6.99,7.59,9.26)));
}
struct Stance{
    float f,g,j,b,angle,nod,wind;
    float2 hip,rise;
};
Stance pose(){
    Stance s;
    s.f=phrase(tm,FIRST);s.g=phrase(tm,SECOND);s.j=phrase(tm,THIRD);
    float3 impulse=float3(s.f,s.g,s.j);
    s.b=.78*sin(3*turn-.54)+.115*sin(6*turn-.71)+.142*sin(2*turn+.64);
    s.wind=windAt(tm);
    float x=dot(float3(-17.94,15.525,-8.165),impulse)+6.4*sin(turn+.18)+5.7*sin(2*turn-.4);
    float y=dot(float3(-7.168,9.184,-3.976),impulse)-8.8508*s.b;
    s.hip=float2(.43*x+2.4*sin(2*turn-.68),.28*y+1.65*sin(3*turn-1.28));
    s.rise=float2(x,y);
    s.angle=dot(float3(-0.019,0.021,-0.009),impulse)+.005*s.b;
    s.nod=dot(float3(-0.0341,0.0319,-0.0187),impulse)+.012*sin(3*turn-1.7)+.008*sin(2*turn-.5);
    return s;
}
float2 torso(float2 p,Stance s){
    float v=ramp(ROOT.y+24,ROOT.y-146,p.y);
    float2 refPt=float2(ROOT.x,ROOT.y-158);
    float2 top=refPt+s.rise+rotateDir(p-refPt,s.angle);
    return lerp(p+s.hip,top,v);
}
float2 skull(float2 p,Stance s){
    return torso(JAW,s)+rotateDir(p-JAW,s.angle+s.nod);
}
float2 lower(float2 p,Stance s){
    float w=ramp(1250,ROOT.y+55,p.y);
    return p+w*s.hip+float2(1.64*s.b+.72*s.f,.5*s.j)*ramp(ROOT.y+103,970,p.y)*ramp(1225,990,p.y);
}
float2 rigid(float2 p,float2 joint,float angle,Stance s){
    return torso(joint,s)+rotateDir(p-joint,s.angle+angle);
}
float2 grip(float2 p,float2 joint,float2 wrist,float shoulder,float hand,Stance s){
    return rigid(wrist,joint,shoulder,s)+rotateDir(p-wrist,s.angle+shoulder+hand);
}
float fineStar(float2 q){
    float star=hit(length(q)*7.1)*1.26+.17*hit(length(q)*2.87);
    float horizontal=hit(q.y*53)*hit(q.x*2.4);
    float vertical=hit(q.x*61)*hit(q.y*2);
    return (star+.89*max(horizontal,vertical))*ramp(1,.8,length(q));
}
float3 bandLight(float2 p,float2 root,float2 end,float u,float strength,float3 color,float spread){
    float2 axis=normalize(end-root);
    float d=dot(p-root,axis)/length(end-root);
    float off=dot(p-root,perp(axis));
    float a=hit((d-u+.0015*off)/.032),b=hit((d-u)/.124);
    return color*strength*(.52*a+.23*b)*ramp(-.06,.05,d)*ramp(1.03,.97,d)*hit(off/spread);
}

float blinkAt(float t,float peak,float span){
   float v=(t-peak)/span;
   return patchTime(-.82,-.12,.13,1.45,v);
}

float3 eyeSurface(float2 p,float3 initial,float2 a,float2 b,float close,float look,float offsetX){
    float2 axis=normalize(b-a);
    float2 local=float2(dot(p-a,axis),dot(p-a,perp(axis)));
    float u=local.x/length(b-a),v=local.y/1.39;
    float arc=saturate(4*u*(1-u));
    float mask=ramp(-.09,.065,u)*ramp(1.08,.97,u)*ramp(6.1,3.65,v)*ramp(-10.5,-6.4,v);
    float top=-6.18*arc+.25*(u-.5),bottom=2.05*arc;
    float lid=lerp(top,2.15*arc,close);
    float2 delta=float2(1.54*look+.31*offsetX,.71*look+.18*offsetX);
    float zone=ramp(.08,.26,u)*ramp(.95,.8,u)*ramp(top-.5,top+1.88,v)*ramp(bottom+.87,bottom-1.25,v);
    float3 iris=original((p-delta*zone)/ART).rgb;
    float3 col=lerp(initial,iris,mask);
    float2 center=a+(b-a)*saturate(u);
    float3 lidUpper=original((center+perp(axis)*((top-3.75)*1.39))/ART).rgb;
    float3 lidLower=original((center+perp(axis)*(5.95*1.39))/ART).rgb;
    float3 skin=lerp(lidUpper,lidLower,ramp(-6,2,v)*.64)*float3(1.02,.958,.949);
    float cover=ramp(lid+1.1,lid-.44,v)*ramp(top-4.5,top-1.45,v)*saturate(close*4.32);
    col=lerp(col,skin,mask*cover);
    float lineWidth=.69+.61*arc;
    float lash=ramp(lineWidth+.58,lineWidth-.57,abs(v-lid))*(.38+.61*sqrt(arc));
    float3 lashColor=float3(.035,.009,.012);
    col=lerp(col,lashColor,lash*mask*saturate(close*4));
    col*=1-.17*hit((v-lid+3.43)/.78)*mask*arc*close;
    return col;
}
float3 expression(float2 p,float3 col){
 float blink=max(max(max(max(max(0.0,blinkAt(tm,0.47,0.133)),blinkAt(tm,3.66,0.118)),blinkAt(tm,5.93,0.129)),blinkAt(tm,8.1,0.107)),blinkAt(tm,10.65,0.119));
 float look=-1.07*phrase(tm,float4(.17,.69,2.44,3.36))+.78*phrase(tm,float4(5.68,6.14,7.68,8.52));
 float glance=.62*sin(2*turn+.41)-1.19*phrase(tm,float4(9.52,9.94,10.59,11.37));
 if(p.x>445&&p.x<486&&p.y>151&&p.y<175)col=eyeSurface(p,col,float2(449.6,165.5),float2(481.45,165.2),blink,look,glance);
 if(p.x>506&&p.x<550&&p.y>125&&p.y<163)col=eyeSurface(p,col,float2(510.8,154),float2(545.21,139.85),blink,look,glance);
 return col;
}
// The fastenings stay attached. Only the fitted cloth between them can settle.
float2 clothOffset(float2 p,float4 edge,float2 center,float2 radius,float expansion,Stance s){
    float u=16.5+720*frac(cycle);
    float left=inkLod(_Joints,float2(u,curveY)/sheetSize,0).a;
    float right=inkLod(_Joints,float2(u,curveY+4)/sheetSize,0).a;
    float follow=inkLod(_Joints,float2(u,curveY+8)/sheetSize,0).a;
    float t=ramp(center.x-radius.x*.65,center.x+radius.x*.65,p.x);
    float2 softMotion=(float2(follow,lerp(left,right,t))-.5)*15;
    float2 q=(p-center)/radius;
    float w=ramp(edge.x,center.x-.48*radius.x,p.x)*ramp(edge.z,center.x+.64*radius.x,p.x)
           *ramp(edge.y,center.y-.19*radius.y,p.y)*ramp(edge.w,center.y+.22*radius.y,p.y);
    softMotion+=expansion*s.b*float2(1.65*q.x,1.53*q.y-1.84);
    return w*softMotion;
}
static const float2 CAST_ELBOW=float2(351,444), CAST_WRIST=float2(296,346), CAST_PALM=float2(264,246);
static const float2 CAST_ARM=float2(406,333), REST_ARM=float2(625,354);
float throwAngle(Stance s){return .021*s.f-.012*s.g+.008*sin(3*turn-.51);}
float2 magicHand(float2 p,Stance s){
    float wrist=.052*phrase(tm-.07,FIRST)-.033*phrase(tm-.12,SECOND)+.008*sin(3*turn-1.67);
    return grip(p,CAST_ARM,CAST_WRIST,throwAngle(s),wrist,s);
}
float2 trailArm(float2 p,Stance s){
    float angle=.009*sin(3*turn-1.42)-.012*s.f+.013*s.g;
    return rigid(p,REST_ARM,angle,s);
}
float2 wing(float2 p,Stance s,float side){
    float2 joint=float2(side<0?438:625,474);
    float along=ramp(63,352,(p.x-joint.x)*side);
    float descent=ramp(374,878,p.y);
    float lag=.33*along+.19*descent+.068*side;
    float a=turn-.52359878*lag;
    float open=phrase(tm-lag,float4(5.08,6.54,7.29,9.08));
    float settle=phrase(tm-lag,float4(.37,1.73,2.12,4.61));
    float beat=.49*sin(3*a-.81)+.26*sin(2*a+.58)+.067*sin(6*a-.28);
    float u=beat+.86*open+.31*settle;
    float2 v=p-joint;
    float2 next=rotateDir(v,-side*(.057*u+.009*side*sin(2*a-.1)));
    // Depth change is strongest along the outer spars. Both roots ride on the back.
    next.x*=1+(.062*open-.054*settle+.038*beat)*along;
    next.y+=descent*along*(6.8*sin(4*a-.011*p.x)+4.5*sin(3*a-.024*p.x));
    float2 pivot=torso(joint,s);
    float2 result=pivot+next;
    float attach=ramp(58,306,abs(p.x-joint.x));
    float lock=side<0?.85*around(p,float2(286,388),float2(108,116)):.83*around(p,float2(736,561),float2(97,178));
    float2 origin=torso(p,s);
    float2 moved=lerp(origin,result,attach*(1-lock));
    float elbowWeight=ramp(835,750,p.x)*ramp(700,617,p.y)*ramp(363,456,p.y);
    if(side>0)moved=lerp(moved,trailArm(p,s),elbowWeight);
    return moved;
}
float2 devilTail(float2 p,Stance s){
    float u=ramp(894,1174,p.y);
    float a=turn-.41*u;
    float th=.065*sin(3*a-.5)+.099*sin(2*a+.31)-.035*s.g;
    float th2=.16*sin(3*a-1.4)+.06*sin(2*a-.47);
    float2 root=float2(596,907);
    float2 joint=float2(716,1091);
    float2 mid=lower(root,s)+rotateDir(joint-root,th);
    float2 body=lower(root,s)+rotateDir(p-root,th);
    float2 end=mid+rotateDir(p-joint,th+th2);
    float2 outPos=lerp(body,end,ramp(980,1156,p.y));
    return lerp(lower(p,s),outPos,ramp(907,988,p.y));
}
float spell(){
    return phrase(tm,float4(.33,1.67,2.04,3.39))+.77*phrase(tm,float4(5.47,6.91,7.35,8.79));
}
float2 flame(float2 p,Stance s){
    float u=ramp(224,152,p.y);
    float2 root=magicHand(CAST_PALM,s);
    float2 trail=magicHand(p,s);
    float amount=spell();
    float2 impulse=float2(4.6*sin(5*turn-.041*p.y)+6.84*s.wind,-21*amount+3.67*cos(turn*5-.017*p.y));
    float ang=.3*sin(3*turn-.015*p.y)*u;
    return root+rotateDir(trail-root,ang)+u*impulse;
}
float2 bodyPart(int k,float2 p,Stance s){
    float2 base=torso(p,s),outPos=base;
    if(k==1)outPos=devilTail(p,s);
    if(k==2||k==3)outPos=wing(p,s,k==2?-1:1);
    if(k==4){
        float2 follow=float2(-8.66*windAt(tm-.28-.029)+3.94*sin(3*turn-.014*p.y-.63),-7.52*windAt(tm-.28-.029)+4.2*sin(4*turn-p.x*.019));
        float seam=ramp(579,823,p.y)*ramp(909,835,p.y)*ramp(525,409,p.x);
        outPos=lower(p,s)+seam*follow;
    }
    if(k==6){
        float2 arm=rigid(p,CAST_ARM,throwAngle(s),s);
        float2 sleeve=lerp(base,arm,ramp(333,409,p.y));
        float freeEnd=ramp(438,592,p.y)*ramp(408,333,p.x);
        outPos=sleeve+freeEnd*float2(-7.38*s.wind+4.8*sin(3*turn-.97),2.51*sin(4*turn-.73*p.x*.019));
    }
    if(k==7||k==9){
        float2 arm=trailArm(p,s);
        outPos=lerp(base,arm,ramp(355,491,p.y));
        if(k==7){
           float weight=ramp(547,617,p.y)*ramp(679,744,p.x)*ramp(747,701,p.x);
           outPos+=weight*float2(2.68*sin(3*turn-.89),3.11*cos(3*turn-.52));
        }
        if(k==9){
           float2 joint=float2(751,717);
           float2 w=trailArm(joint,s)+rotateDir(p-joint,s.angle+.012*sin(turn*4-1.11)-.029*s.f+.021*s.g);
           outPos=lerp(arm,w,ramp(693,739,p.y));
        }
    }
    if(k==8){
        float2 top=float2(727,704);
        float a=.031*sin(4*turn-1.24)+.022*sin(3*turn-1.09)+.015*s.g;
        outPos=trailArm(top,s)+rotateDir(p-top,a);
    }
    if(k==10||k==11){
        float side=k==10?-1:1;
        float hem=ramp(509,823,p.y);
        float w=windAt(tm-.28*hem+.029*side);
        float2 extension=float2(-8.66*w+3.94*sin(3*turn-.014*p.y+.63*side),-7.52*w+4.2*sin(4*turn-p.x*.019));
        float2 root=float2(334,778);
        outPos=base+extension*hem;
        if(k==10&&p.y>777&&p.x<352){
            float angle=.043*sin(4*turn-.67)-.02*s.g-.015*sin(3*turn-1.38);
            float2 hook=torso(root,s)+extension;
            outPos=lerp(outPos,hook+rotateDir(p-root,angle),ramp(777,816,p.y));
        }
        if(k==11)outPos=lerp(outPos,trailArm(p,s),ramp(581,650,p.x)*ramp(723,591,p.y));
    }
    if(k==12)outPos=lerp(base,skull(p,s),ramp(248,195,p.y)*ramp(458,497,p.x)*ramp(579,547,p.x));
    if(k==13)outPos=base+clothOffset(p,float4(428,337,659,489),float2(548,404),float2(110,73),1.21,s);
    if(k==15){
        float u=ramp(380,484,p.y);
        outPos=base+u*float2(-3.6*s.wind+1.96*cos(4*turn-.56),-1.76*s.b);
    }
    if(k==16||k==17||k==18){
        float2 head=skull(p,s);
        float fade=ramp(169,239,p.y);
        if(k==17)outPos=head;
        else{
            float edge=ramp(53,121,abs(p.x-512));
            float2 wave=float2(-6.27*windAt(tm-.19*fade)+3.7*sin(turn*4-.024*p.y),-2.28*s.b+2.35*cos(turn*3-.031*p.x));
            outPos=lerp(head,base,fade)+wave*(.76*edge+.33*fade)*ramp(105,195,p.y)*ramp(276,215,p.y);
        }
    }
    if(k==19)outPos=lerp(magicHand(p,s),rigid(p,CAST_ARM,throwAngle(s),s),ramp(320,381,p.y));
    if(k==20){
        float2 top=float2(289,355);
        float a=.038*sin(5*turn-1.42)-.021*s.f+.011*s.g;
        outPos=rigid(top,CAST_ARM,throwAngle(s),s)+rotateDir(p-top,a);
    }
    if(k==21)outPos=flame(p,s);
    return outPos;
}
float2 lights(int k,float2 q,Stance s,out float4 aux){
    float2 pos=0;aux=0;
    float v=spell();
    if(k==30){
        aux=float4(.4+.52*v,.97,.7,1.55);
        pos=magicHand(CAST_PALM,s)+rotateDir(q*float2(55,63)*(.63+.45*v),.43*sin(2*turn)+.14);
    }
    if(k==31){
        aux=float4(.72*hit((tm-2.28)/.31)+.47*hit((tm-7.17)/.49),1.16,.76,1.22);
        pos=torso(float2(543,262),s)+rotateDir(q*29,.41);
    }
    if(k==32){
        aux=float4(.36*hit((tm-4.68)/.38)+.48*hit((tm-9.33)/.31),1.13,.68,.84);
        pos=trailArm(float2(735,697),s)+rotateDir(q*26,-.42);
    }
    if(k>=33){
        float j=k-33;
        float u=frac(cycle*(2+(int((uint)k%3u)))+j*.618034);
        float phi=j*2.39996+turn*3+5.19*u;
        float r=11+46*u+11*v;
        float2 p=magicHand(CAST_PALM,s)+float2(r*cos(phi),r*.28*sin(phi)-u*(87+37*v));
        float power=sin(3.14159265*u);
        float size=6.2+6.1*frac(j*.414);
        aux=float4(power*power*(.28+.61*v),1.04,.47+.37*frac(j*.716),1.4);
        pos=p+rotateDir(q*float2(.74,1.12)*size,.37*cos(phi));
    }
    return pos;
}
float3 shine(int k,float2 p,float3 c){
    if(k==17)c=expression(p,c);
    float v=spell();
    float3 orchid=float3(.36,.097,.85);
    if(k==21)c+=orchid*(.26+.64*v+.12*sin(8*turn-.08*p.y))*around(p,float2(263,241),float2(47,66));
    if(k==19||k==20||k==6||k==14||k==12||k==16){
        float halo=around(p,CAST_PALM,float2(157,133));
        c+=orchid*halo*(.068+.63*v)*(.45+.73*c.r);
    }
    if(k==2||k==3){
        float a=.5+.5*cos(3*turn-.007*p.y+.013*p.x);
        c*=1+.16*a;
        c+=orchid*.044*v*around(p,CAST_PALM,float2(148,273));
    }
    if(k==10||k==11)c*=1+.073*sin(3*turn-.011*p.y+.021*p.x)*ramp(535,821,p.y);
    if(k==1)c+=float3(.16,.016,.042)*ramp(1106,1206,p.y)*(.18+.31*sin(3*turn-.56)+.52*v);
    return c;
}
// Anchor the highlight and its orbiting sparks on the same transformed joint as the artwork.
float2 markAt(int k,float2 q,Stance s,out float4 aux){
   float j=k-61;
   float u=frac(cycle*4+.618033989*j);
   float a=j*2.39996+2*turn+u*1.41;
   float seed=frac(17.38+.381969*j);
   float pulse=spell();
   float2 origin=magicHand(CAST_PALM,s)+float2(0,-13);
   float2 reach=float2(108,137);
   float2 uv=q*reach;
   float2 local=uv;
   aux=float4(pulse,0,0,0);
   if(k>60){
      float life=sin(3.14159265*u);
      float2 radial=float2(cos(a),sin(a));
      float2 drift=0;
      float2 flake=float2(1,1);
      float ang=a+3.27*u;drift=float2((26+33*u)*cos(ang),-109*u+(12+11*u)*sin(ang));flake=float2(.74,1.1);
      aux=float4(pulse*life*life,seed,u,1);
      local=drift+rotateDir(q*flake*(11.2+seed*9.7),.24*cos(a)+.21);
   }
   return origin+local;
}
float4 markLight(Layer f){
   float2 q=f.uv*2-1;
   float on=f.aux.x;
   if(on<.0001)return 0;
   float3 warm=float3(.62,.048,1.12),bright=float3(1.46,.73,1.46);
   if(f.part>60){
      float v=fineStar(q);
      float z=hit(length(q)*3.7);
      return float4(lerp(warm,bright,.4+.46*f.aux.y)*(1+1.35*v),saturate(on*(1.15*v+.35*z)));
   }
   float d=length(q),a=atan2(q.y,q.x+.00001);
   float soft=0,sharp=0;
   // Two tapering ribbons wrap around an ember, rising from the palm.
   float2 p=q+float2(0,.055);
   float h=saturate((.37-p.y)*.82);
   float rot=8.9*h-4*turn-.57;
   float width=(.1+.33*on)*(1-h*h)+.071;
   float tail=ramp(.37,.18,p.y)*ramp(-.95,-.46,p.y);
   float bend=.14*sin(6*h+2*turn)*h;
   float left=p.x-bend-width*cos(rot), right=p.x-bend+width*cos(rot);
   float line1=hit(left/(.016+.017*(1-h)))*(.69+.31*sin(rot));
   float line2=hit(right/(.013+.011*(1-h)))*(.59-.41*sin(rot));
   float ring=length(float2(p.x+.09*p.y,p.y*2.87+.18));
   float halo=hit((ring-.59)/.023)*(.55+.45*cos(a*3-4*turn));
   soft=.41*hit(length(float2(p.x,p.y*.81))/.34)+.24*tail*(hit(left/.092)+hit(right/.083));
   sharp=tail*(line1+line2)+.75*halo+fineStar(rotateDir(p,turn)*1.35);
   float3 tint=lerp(warm,bright,saturate(sharp*1.43+soft*.41));
   float alpha=saturate(on*ramp(1,.86,d)*(soft+sharp));
   return float4(tint*(1+.71*sharp),alpha);
}

float2 placeArt(int k,float2 uv,out float4 aux){
    Stance s=pose(); float2 pos=0; aux=0;
    if(k>=60){pos=markAt(k,uv*2-1,s,aux);}
    else if(k>=30){pos=lights(k,uv*2-1,s,aux);}
    else{
        float4 box;float2 slot;section(k,box,slot);
        float2 p=box.xy+uv*box.zw;
        aux=float4(p,slot+uv*box.zw);
        pos=bodyPart(k,p,s);
    }
    return pos;
}
float4 paintArt(Layer f){
    float4 color=0;
    if(f.part>=60){color=markLight(f);}
    else if(f.part>=30){
        float glow=fineStar(f.uv*2-1);
        color=float4(f.aux.yzw*(1+.79*glow),saturate(glow*f.aux.x));
    }else{
        float2 uv=f.aux.zw;
        float2 p=f.aux.xy;
        color=ink(_Joints,uv/sheetSize);
        color.rgb=shine(f.part,p,color.rgb);
    }
    return color;
}

    Layer RenderVista(float3 vertex:POSITION) {
        Layer v;
        v.part = (int)vertex.z;
        v.uv = vertex.xy;
        v.aux = 0;
        v.at = placeArt(v.part,v.uv,v.aux);
        v.position = float4(v.at.x/ART.x*2-1,1-v.at.y/ART.y*2,0,1);
        if(_InspectView.z>1.00001) v.position.xy=(v.position.xy-_InspectView.xy)*_InspectView.z;
       #if UNITY_UV_STARTS_AT_TOP
          v.position.y = -v.position.y;
        #endif
        return v;
    }
    float4 PaintVista(Layer f) : SV_Target {
        return paintArt(f);
    }
    ENDCG
   }
  }
}
