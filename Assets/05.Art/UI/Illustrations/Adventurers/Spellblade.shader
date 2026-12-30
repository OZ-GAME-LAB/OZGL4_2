Shader "Hidden/GameLab/Illustration/Spellblade" {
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

    // Each joint owns source XY, local size and atlas XY in pixels.
void section(int k,out float4 box,out float2 slot){
 box=0;slot=0;
 if(k==1){box=float4(612,6,212,341);slot=float2(0,995);}
 if(k==2){box=float4(243,493,178,177);slot=float2(557,995);}
 if(k==3){box=float4(599,404,338,527);slot=float2(904,0);}
 if(k==4){box=float4(275,522,581,993);slot=float2(0,0);}
 if(k==5){box=float4(378,226,330,480);slot=float2(1244,0);}
 if(k==6){box=float4(283,431,162,243);slot=float2(214,995);}
 if(k==7){box=float4(36,638,319,839);slot=float2(583,0);}
 if(k==8){box=float4(460,100,145,171);slot=float2(862,995);}
 if(k==9){box=float4(420,55,200,149);slot=float2(1134,995);}
 if(k==10){box=float4(284,223,362,347);slot=float2(1576,0);}
 if(k==11){box=float4(653,350,123,175);slot=float2(737,995);}
 if(k==12){box=float4(712,417,147,111);slot=float2(1519,995);}
 if(k==13){box=float4(802,327,127,144);slot=float2(1336,995);}
 if(k==14){box=float4(600,233,177,181);slot=float2(378,995);}
 if(k==15){box=float4(781,257,123,163);slot=float2(1009,995);}
 if(k==16){box=float4(519,621,52,122);slot=float2(1465,995);}
 if(k==17){box=float4(370,568,90,123);slot=float2(1940,0);}
}
static const float2 sheetSize=float2(2048,1536);

// Rest coordinates measure the shoulder, elbow and wrist in the source painting.
static const float TAU_P=6.28318530718;
static const float2 SHOULDER=float2(686,361);
static const float2 ELBOW=float2(744,475);
static const float2 WRIST=float2(819,443);
static const float2 PALM=float2(843,380);
static const float2 SKULL=float2(534,192);
static const float2 GEM=float2(584,366);
static const float2 HILT=float2(297,755);
static const float2 TIP=float2(40.5,1470.5);
static const float2 GRIP=float2(306,660);
float2 rotateDir(float2 d,float a){
    float c=cos(a),s=sin(a);return float2(c*d.x-s*d.y,s*d.x+c*d.y);
}
float ramp(float a,float b,float x){float v=saturate((x-a)/(b-a));return v*v*(3-2*v);}
float patchTime(float a,float b,float c,float d,float s){return ramp(a,b,s)*(1-ramp(c,d,s));}
float hit(float v){return exp2(-v*v);}
float around(float2 a,float2 b,float2 radius){float2 r=(a-b)/radius;return exp2(-dot(r,r));}
float2 perp(float2 v){return float2(-v.y,v.x);}
float windAt(float t){
    float a=t*(TAU_P/12.0);
    return .45*sin(3*a+.51)+.22*sin(5*a-.97)+.31*sin(2*a-.31)
        +1.075*patchTime(.7,1.85,2.02,3.95,t)+.89*patchTime(6.6,7.63,7.9,9.3,t);
}
float chargeAt(float t){return patchTime(.51,1.64,2.03,3.03,t)+.69*patchTime(6.21,7.03,7.2,7.97,t);}
float breathAt(float a){return .52*sin(3*a-.36)+.09*sin(6*a-.52)+.11*sin(2*a+.44);}
struct Pose{
 float cast,wind,inspire,nod,look,brave,sweep,energy,cast2;
 float acromion,fore,fingers,sword;
 float2 lean,hip,elbow,wrist,grip;
};
float2 upperBody(float2 p,Pose s){
    float rib=ramp(605,305,p.y);
    float2 d=s.hip+s.lean*rib;
    d.x+=.012*(p.x-526)*rib*(s.inspire+.4*s.cast);
    d.y+=.0035*(p.x-526)*rib*(s.inspire-4.9*s.cast+2*s.brave);
    return p+d;
}
Pose pose(){
    Pose s=(Pose)0;
    float t=tm;float a=turn;
    s.cast2=patchTime(5.91,7.02,7.23,8.38,t);
    float dip=patchTime(.025,.43,.46,.96,t)+.7*patchTime(5.55,5.96,6.07,6.49,t);
    s.cast=patchTime(.47,1.56,1.97,3.7,t)-.23*dip+.55*s.cast2;
    s.wind=windAt(t);
    s.inspire=1.13*breathAt(a);
    s.brave=patchTime(5.42,6.74,7.81,9.4,t);
    s.sweep=patchTime(7.07,7.61,7.85,8.83,t);
    s.energy=1.055*chargeAt(t);
    s.look=patchTime(.39,1.32,1.99,3.35,t)+.57*patchTime(5.96,6.73,7.38,8.03,t);
    // The eyes lead. The skull settles on the upper neck, with the shoulders carrying the weight.
    s.nod=.042*patchTime(.48,1.48,2.06,3.6,t)+.018*patchTime(6.01,6.91,7.25,8.14,t)
         +.006*sin(2*a+.18)+.004*sin(3*a+.4)-.012*patchTime(7.77,8.56,8.96,9.86,t);
    s.hip=float2(4.5*sin(a+.3)+1.94*sin(2*a-.6)-2.7*s.brave,1.42*sin(2*a+.43)-.6*s.inspire);
    s.lean=float2(5.2*sin(2*a-.35)+5.8*s.cast-5.9*s.brave,-7.4*s.inspire-2.6*s.cast+2.35*dip);
    // Parent rotations for the arm and a counter-rotation of the opening palm.
    s.acromion=-.184*s.cast+.021*sin(3*a+.57);
    s.fore=-.267*s.cast+.054*sin(3*a-.64)+.0205*sin(4*a-.7)+.064*dip;
    s.fingers=.167*s.cast+.051*sin(3*a-.39)-.055*sin(2*a+.44)-.119*dip+.053*s.cast2;
    s.elbow=upperBody(SHOULDER,s)+rotateDir(ELBOW-SHOULDER,s.acromion);
    s.wrist=s.elbow+rotateDir(WRIST-ELBOW,s.fore);
    s.grip=upperBody(float2(382,534),s)+(GRIP-float2(382,534))
            +float2(-1.8*s.cast-5.05*s.brave+1.84*sin(3*a+.36),-1.86*s.inspire-11.2*s.brave+2.05*sin(2*a-.18));
    s.sword=.0135*sin(3*a-.75)+.0078*sin(2*a+.51)+.011*s.cast-.104*s.brave-.054*s.sweep;
    return s;
}
float2 blade(float2 p,Pose s){return s.grip+rotateDir(p-GRIP,s.sword);}
float2 magicHand(float2 p,Pose s){return s.wrist+rotateDir(p-WRIST,s.fingers);}
float2 gazePosition(float2 p,Pose s,bool hair){
    float2 q=p-SKULL;
    float yaw=.105*s.look-.022*s.brave+.014*sin(turn-.47);
    float pitch=.032*s.look-.008*sin(3*turn+.23);
    float depth=30*around(p,float2(537,157),float2(76,81))+11*around(p,float2(538,178),float2(17,23));
    if(hair)depth+=3*around(p,float2(535,140),float2(47,49));
    q.x=q.x*cos(yaw)+depth*sin(yaw);
    q.y=q.y*cos(pitch)+depth*sin(pitch);
    q=rotateDir(q,s.nod);
    q+=float2(1.3*s.look-.7*s.brave,1.42*s.look-.92*s.brave+.65*sin(3*turn-1.28));
    if(hair){
       float loose=ramp(532,438,p.x)*ramp(201,151,p.y);
       float bang=around(p,float2(525,163),float2(10,22))*ramp(122,162,p.y);
       float crown=ramp(114,50,p.y);
       float gust=windAt(tm-.16*loose);
       q+=loose*float2(-5.9*gust+2.2*sin(7*turn+.027*p.y),-7.45*gust+2.1*sin(6*turn+.12*p.y+.045*p.x));
       q+=bang*float2(-3.31*gust+1.38*sin(5*turn),-1.61*gust);
       q+=crown*float2(-2.67*gust+1.23*sin(5*turn+.086*p.x),-1.85*gust+1.12*cos(5*turn+.093*p.x));
       q+=ramp(577,610,p.x)*float2(-1.5*sin(5*turn),-3.5*gust-1.63*sin(7*turn+.1*p.y));
    }
    // Only blend below the jaw. Weight follows the tilted neckline, under the scarf.
    float throat=p.y+.18*(p.x-531);
    float joint=hair?1:ramp(266,199,throat);
    float2 rest=upperBody(SKULL,s)+(p-SKULL);
    return lerp(upperBody(p,s),rest+q-(p-SKULL),joint);
}
float2 placeJoint(int k,float2 p,Pose s){
   float a=turn;float2 result=p;
   if(k==1){
       float2 pivot=float2(699,296);
       float rad=.025*sin(2*a-.4)+.016*sin(3*a+.59)+.013*s.cast;
       float2 offset=upperBody(pivot,s)-pivot;
       offset.y=max(offset.y,-5.3-110*rad);
       result=pivot+offset+rotateDir(p-pivot,rad);
   }
   if(k==2){
       float f=ramp(337,246,p.x);
       float flap=ramp(418,289,p.x)*ramp(600,533,p.y);
       result=upperBody(p,s)+f*float2(-6.3*s.wind+3.4*sin(3*a),-8*s.wind+4.65*sin(5*a+.021*p.x))+float2(-11,-12)*flap*windAt(tm-.32*flap);
   }
   if(k==3){
       float freeSide=ramp(689+.22*max(0,p.y-612),820+.13*max(0,p.y-647),p.x);
       float f=ramp(660,910,p.x)*ramp(487,725,p.y)*freeSide;
       float e=ramp(663,822,p.x)*ramp(675,927,p.y)*freeSide;
       float g=windAt(tm-.42*f-.26*e);
       float billow=sin(4*a-.022*p.x-.009*p.y);
       float ripple=sin(6*a-.031*p.y-.013*p.x);
       float2 d=float2(23*g+8.6*billow+4.0*ripple,-36*g+9.1*billow+6.3*ripple);
       float2 fringe=float2(11.4*sin(3*a-2.76)+7.7*ripple,-12.6*g+7.8*billow);
       result=upperBody(p,s)+d*f+fringe*e;
   }
   if(k==4){
       float2 d=s.hip*ramp(1260,773,p.y);
       // Wind affects only the loose coat hem above the greave.
       float tail=ramp(410,301,p.x)*ramp(754,990,p.y)*ramp(1070,1008,p.y);
       result=p+d+tail*float2(-5.6*s.wind+2.44*sin(3*a+.02*p.y),-5.31*s.wind);
   }
   if(k==5)result=upperBody(p,s);
   if(k==6){
       float b=ramp(419,321,p.x)*ramp(577,507,p.y);
       result=lerp(upperBody(p,s),blade(p,s),ramp(546,639,p.y))+b*float2(-11,-11)*windAt(tm-.31*b);
   }
   if(k==7)result=blade(p,s);
   if(k==8||k==9)result=gazePosition(p,s,k==9);
   if(k==10){
       float tip=ramp(466,289,p.x)*ramp(326,543,p.y);
       float g=windAt(tm-.34*tip);
       float ripple=sin(5*a+.042*p.x-.012*p.y);
       float collar=around(p,float2(539,250),float2(72,35));
       result=upperBody(p,s)+collar*float2(.79*s.look,.62*s.look-.33*s.inspire)+tip*float2(-19.1*g+4.72*ripple,-17.8*g+5.62*sin(4*a+.031*p.x)+2.54*ripple);
   }
   if(k==11){
       float2 moved=s.elbow+rotateDir(p-ELBOW,s.acromion);
       float fixedJ=ramp(660,703,p.x)*ramp(381,448,p.y);
       float cuff=ramp(697,733,p.x)*ramp(394,435,p.y);
       result=lerp(lerp(upperBody(p,s),moved,fixedJ),s.elbow+rotateDir(p-ELBOW,s.fore),cuff);
   }
   if(k==12){
       float2 forearm=s.elbow+rotateDir(p-ELBOW,s.fore);
       float w=ramp(762,812,p.x-.1*(p.y-445))*ramp(416,452,p.y);
       result=lerp(forearm,magicHand(p,s),w);
   }
   if(k==13){
       float freeEnd=ramp(381,337,p.y);
       float2 finger=float2((p.x-868)*.099*freeEnd,(p.y-393)*.056*freeEnd);
       finger+=float2(-1.01,.39)*around(p,float2(810,388),float2(14,21));
       result=magicHand(p+finger*(s.cast+.134*sin(4*a-2)),s);
   }
   if(k==14){
       float2 base=float2(649,347);
       result=upperBody(base,s)+rotateDir(p-base,.23*s.acromion-.011*s.inspire);
   }
   if(k==15){
       float f=ramp(374,265,p.y);
       float2 movement=float2(14*sin(7*a+.046*p.y)+8*sin(4*a+.024*p.x)+15*s.wind,7.55*sin(5*a+.026*p.x)-10*s.energy);
       result=magicHand(p,s)+movement*f;
   }
   if(k==16||k==17){
       float2 base=k==16?float2(538,630):float2(424,607);
       float w=k==16?.079*sin(3*a-1.05)+.053*s.wind:.037*sin(2*a-.92)-.036*s.cast;
       result=upperBody(base,s)+rotateDir(p-base,w*ramp(base.y-9,base.y+23,p.y));
   }
   return result;
}

float blinkAt(float t,float peak,float span){
   float v=(t-peak)/span;
   return patchTime(-.82,-.12,.13,1.45,v);
}
float blink(){
   return max(max(blinkAt(tm,.53,.112),blinkAt(tm,3.64,.134)),max(blinkAt(tm,7.24,.119),max(blinkAt(tm,9.68,.115),.78*blinkAt(tm,10.02,.088))));
}
float3 eyeSurface(float2 p,float3 initial,float2 a,float2 b,float close,float look,float offsetX){
    float2 axis=normalize(b-a);
    float2 local=float2(dot(p-a,axis),dot(p-a,perp(axis)));
    float u=local.x/length(b-a),v=local.y;
    float arc=saturate(4*u*(1-u));
    float mask=ramp(-.09,.065,u)*ramp(1.08,.97,u)*ramp(6.1,3.65,v)*ramp(-10.5,-6.4,v);
    float top=-6.18*arc+.25*(u-.5),bottom=2.05*arc;
    float lid=lerp(top,2.15*arc,close);
    float2 delta=float2(1.86*look+.31*offsetX,1.41*look+.18*offsetX);
    float zone=ramp(.08,.26,u)*ramp(.95,.8,u)*ramp(top-.5,top+1.88,v)*ramp(bottom+.87,bottom-1.25,v);
    float3 iris=original((p-delta*zone)/ART).rgb;
    float3 col=lerp(initial,iris,mask);
    float2 center=a+(b-a)*saturate(u);
    float3 lidUpper=original((center+perp(axis)*(top-3.75))/ART).rgb;
    float3 lidLower=original((center+perp(axis)*5.95)/ART).rgb;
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
    float look=patchTime(.18,.6,2.31,2.86,tm)+.84*patchTime(5.8,6.23,7.42,8.02,tm);
    float close=blink();
    float glance=sin(2*turn+.92)-1.84*patchTime(8.13,8.61,8.86,9.34,tm);
    if(p.y<177&&p.y>142){
        if(p.x>493&&p.x<526) col=eyeSurface(p,col,float2(497.4,169.4),float2(522.7,163.66),close,look,glance);
        if(p.x>543&&p.x<578) col=eyeSurface(p,col,float2(547.23,158.42),float2(574.02,154.04),close,look,glance);
    }
    return col;
}

// The star travels up from the palm. Local rotation of the wrist moves its
// origin but gravity and buoyancy keep the streamers vertical.
float randv(float u){return frac(52.98215*frac(0.06711056*u+.00583715*u*u));}
float orbTime(){return patchTime(.63,1.55,2.11,2.94,tm)+.77*patchTime(6.11,6.94,7.14,7.82,tm);}
float echo(){return hit((tm-2.17)/.19)+.77*hit((tm-7.22)/.165);}
float2 beacon(Pose s){
   float t=tm;
   float rise=patchTime(.54,1.72,2.65,3.23,t)+.76*patchTime(6.07,7.08,7.68,8.23,t);
   float release=patchTime(2.14,2.91,3.02,3.34,t)+.6*patchTime(7.16,7.81,7.99,8.31,t);
   return magicHand(PALM,s)+float2(11+7*sin(4*turn-1.4)+s.wind*10+11*release,-23-92*rise-48*release-5*sin(6*turn-.55));
}
float2 sparkCenter(float k,float u,Pose s){
   float2 a=magicHand(PALM,s),b=beacon(s);
   float w=s.energy;

   float wave=TAU_P*(1.13*u+2*k)-turn*(k<2?4:3)+k*2.3943;
   float rad=(9+7*k+26*w)*sin(3.14159265*u);
   float2 q=lerp(a,b,u);
   q+=float2(sin(wave),.39*cos(wave))*rad;
   q+=float2(3.2*sin(8*turn+u*13.1+k),3*sin(7*turn+u*9.8+k))*sin(3.14159265*u);
   return q;
}
float steelFront(){return ramp(7.17,8.66,tm);}
float steelPulse(){return patchTime(6.84,7.26,8.53,9.49,tm);}
float blueShine(){return patchTime(1.3,1.83,2.15,3.57,tm)+.77*patchTime(6.24,7.26,7.57,8.57,tm);}
float2 lightPosition(int k,float2 uv,Pose s,out float4 aux){
    float2 hand=magicHand(PALM,s),star=beacon(s);
    float2 q=uv*2-1;
    float2 world=hand;
    float growth=orbTime();
    float burst=echo();
    float vigor=steelPulse();
    float a=turn;
    aux=0;
    if(k==20){
       world=lerp(hand,star,.57)+q*float2(140,183);
       aux=float4(hand,star);
    }
    if(k>=21&&k<=25){
       float m=k-21,u=uv.y;
       float2 c=sparkCenter(m,u,s);
       float2 d=sparkCenter(m,saturate(u+.008),s)-sparkCenter(m,saturate(u-.008),s);
       float h=sin(3.14159265*u);
       float thickness=(m<1?5.8:3.8)*(.73+.37*sin(2*a+u*8.6+m*1.84))*(.67+.89*growth)*(.45+.55*h);
       world=c+perp(d)*rsqrt(.0001+dot(d,d))*q.x*thickness;
       aux=float4(q.x,h,.5+.5*cos(m*2.39+7.26*u-4*a),growth);
    }
    if(k==26){
       world=star+q*(35+78*growth+14*burst);
       aux=float4(growth,burst,0,0);
    }
    if(k>=27&&k<=29){
       float m=k-27;
       float ang=TAU_P*uv.x+2.0944*m+(m==1?-3:2)*a;
       float z=sin(ang);
       float r=(34+10.9*m+16*burst+5*sin(3*a+m))*(.18+.82*growth);
       float2 d=float2(cos(ang),z*(.32+.094*m));
       float2 normal=normalize(float2(d.x*(.32+.094*m),z));
       float tilt=.27*sin(2*a+.67*m)+m*1.07-.61;
       float2 off=rotateDir(r*d+normal*q.y*(2.2+1.4*growth),tilt);
       world=star+off;
       aux=float4(q.y,ang,growth,z);
    }
    if(k==30){
       world=star+rotateDir(q*float2(55,69)*(.12+growth+.3*burst),.16*sin(2*a+.81));
       aux=float4(growth,burst,0,0);
    }
    if(k>=40&&k<74){
       float i=k-40,seed=randv(21.0+i);
       float side=randv(i+63.7)*2-1;
       float u=frac(cycle*(2+(int((uint)k%4u)))+seed);
       float phase=TAU_P*seed;
       float spread=randv(i+152.7);
       float power=(.48+.52*sin(phase+6*a+u*8.11));
       float life=sin(3.14159265*u);
       float radius=(1+spread*2.4+power)*(((uint)k%7u)==2?2.5:1.1);
       radius*=.62+.54*s.energy;
       float2 pos=hand;
       pos.x+=side*(14+u*(42+54*spread))+(8+14*u)*sin(phase+4.51*u+2*a)+11*s.wind*u;
       pos.y-=7+u*(111+71*spread+86*s.energy)+8*sin(phase+3*a+u*3);
       float opacity=(.43+.45*growth+.23*power)*life*life;
       if(k>=62){
          float d=(k-62)*2.39996+.23*sin(a*2);
          float fly=patchTime(2.01,2.98,3.07,3.6,tm)+patchTime(7.12,7.94,8.16,8.8,tm);
          float r=(12+87*fly)*(.54+.53*seed);
          pos=star+float2(cos(d),sin(d))*r+float2(-11,24)*fly*fly;
          opacity=sin(fly*3.14159265);
          radius*=1.13;
       }
       world=pos+rotateDir(q*float2(radius*.82,radius*1.22),side*.45);
       aux=float4(opacity,power,seed,0);
    }
    if(k==80){
       float2 jewel=upperBody(GEM,s);
       world=jewel+q*49+float2(-1.1,-2.6);
       aux.x=blueShine()*(.26+.36*hit((tm-1.76)/.255))+.38*hit((tm-7.28)/.22);
    }
    if(k==81){
       float2 cross=blade(float2(265,824),s);
       world=cross+rotateDir(q*float2(96,87),s.sword+.29);
       aux.x=hit((tm-7.24)/.29)+.44*hit((tm-2.45)/.33);
    }
    if(k==82){
       float2 start=blade(float2(261,842),s),end=blade(TIP,s);
       float2 pos=lerp(start,end,steelFront());
       world=pos+rotateDir(q*float2(53,89),s.sword+.33);
       aux.x=vigor;
    }
    if(k>=83){
       float j=k-83,signD=((uint)k%2u==0)?1:-1;
       float u=saturate((tm-7.12-.055*j)/1.74);
       float along=saturate(.48*steelFront()+.52*u);
       float2 axis=normalize(TIP-float2(261,842));
       float2 trail=lerp(float2(261,842),TIP,along)+signD*perp(axis)*(6+24*sin(3.14159*u)*randv(j+122));
       float2 center=blade(trail,s);
       world=center+rotateDir(q*float2(2.6,10.3)*(.66+.5*randv(j+155)),s.sword+.33+.22*signD);
       aux=float4(vigor*hit((u-.5)/.31),.24,.8,0);
    }
    return world;
}

float fineStar(float2 q){
   float2 d=abs(q);
   float c=hit(length(q)*10.2);
   float needle=exp2(-1280*d.x*d.x-8.4*d.y*d.y)+exp2(-2080*d.y*d.y-8.2*d.x*d.x);
   return saturate(.8*c+.89*needle);
}
float4 paintLights(Layer f){
    int k=f.part;
    float2 q=2*f.uv-1;
    float r=length(q);
    float4 aux=f.aux;
    float4 value=0;
    float3 sky=float3(.028,.42,1);
    float3 ice=float3(.28,.86,1.0);
    float3 violet=float3(.29,.18,1);
    float3 whitehot=float3(.94,1,1);
    float a=turn,decay=ramp(.98,.68,r);
    if(k==20){
       float2 hand=aux.xy,star=aux.zw;
       float g=orbTime();
       float palm=around(f.at,hand,float2(39,38));
       float aura=around(f.at,star,float2(72,78));
       float core=around(f.at,star,float2(34,31));
       float glow=palm*(.18+.085*g)+g*(.17*aura+.2*core);
       value=float4(lerp(float3(.021,.099,.99),float3(.094,.62,1),saturate(palm+core)),glow*decay);
    }
    if(k>=21&&k<=25){
       float x=aux.x;
       float v=hit((x+.18)*3.2)*.52+hit((x-.16)*1.62)*.42;
       float glint=sin(14.8*f.uv.y+2.76*k-8*a);
       float power=(.59+.41*aux.z)*(.78+.22*glint);
       float3 base=lerp(float3(.15,.17,1),float3(.072,.86,1),aux.z);
       float3 col=lerp(base,whitehot,hit(6.1*(x+.2))*.87*power);
       value=float4(col,saturate(v*aux.y*(.26+1.14*aux.w)*power));
    }
    if(k==26){
       float v=aux.x,b=aux.y;
       float rot=atan2(q.y,q.x+.0001);
       float edge=.25+.018*sin(5*rot-4*a)+.021*cos(3*rot+6*a)+.011*sin(8*rot-8*a);
       float l=hit((r-edge)*46);
       float shell=hit((r-edge)*14);
       float core=hit(r*6.8);
       float chaos=.5+.5*sin(rot*4+5*a+sin(rot*5-8*a)+13*r);
       float ring=hit((r-(.37+.28*b))*76)*b*decay;
       float3 col=lerp(float3(.024,.094,.96),ice,saturate(.31*shell+l*.79+core*.89+ring));
       col=lerp(col,whitehot,core*.78);
       value=float4(col,(.16*hit(r*2.45)+.25*shell+.36*l+.48*core+.23*chaos*shell+.84*ring)*v*decay);
    }
    if(k>=27&&k<=29){
       float dist=abs(aux.x);
       float stripe=.63*hit(dist*4.65)+.3*hit(dist*1.98);
       float arc=.5+.5*cos(TAU_P*f.uv.x+1.92*(k-27)-4*a);
       float shimmer=pow(saturate(arc),3);
       float shine=.5+.5*cos(3*aux.y+2*a);
       float3 col=lerp(lerp(violet,ice,.58+.42*aux.w),whitehot,shimmer*hit(dist*6.1));
       value=float4(col,aux.z*stripe*(.31+.24*shine+.78*shimmer));
    }
    if(k==30){
       float2 d=abs(q);
       float rays=fineStar(q*.65);
       float diamond=ramp(1.07,.85,pow(d.x*4.75,.65)+pow(d.y*2.72,.69));
       float facets=pow(saturate(1-abs(d.x-d.y)*19),2)*hit(r*5.55);
       float halo=hit(r*5.7);
       float white=saturate(.88*diamond+halo+facets);
       value=float4(lerp(ice,whitehot,white),saturate(1.2*aux.x)*saturate(rays+.88*diamond+.56*facets+.28*halo)*decay);
    }
    if((k>=40&&k<74)||k>=83){
       float spark=hit(r*3.14)+.41*hit(r*1.71);
       if((uint)k%7u==2)spark+=.96*fineStar(.58*q);
       float3 col=lerp(float3(.06,.31,1),float3(.72,.98,1),aux.z+.19*aux.y);
       value=float4(col,min(1,spark)*max(0,aux.x)*decay);
    }
    if(k>=80&&k<=82){
       float star=fineStar(q);
       float halo=hit(r*3.25);
       float center=hit(r*8.8);
       float3 col=lerp(float3(.02,.27,1),ice,saturate(.75*center+star));
       col=lerp(col,whitehot,star);
       float aura=aux.x*(.31*halo+.45*center+star);
       value=float4(col,aura*decay);
    }
    value.a=saturate(value.a);
    return value;
}
float3 lightOnSurface(int k,float2 p,float2 pos,float3 base){
    float g=chargeAt(tm),flow=steelFront(),v=steelPulse();
    float light=max(0,g+.24*echo());
    float luma=dot(base,float3(.23,.54,.23));
    float3 blue=float3(.056,.43,1);
    float3 aqua=float3(.2,.87,1);
    float3 color=base;
    if(k==1||k==11||k==14||k==12||k==13){
       // Highlights follow the existing painted ridges of the metal and cloth.
       float fall=around(p,float2(844,324),float2(148,154));
       float f=fall*light;
       float value=lerp(.17,.86,ramp(.035,.59,luma));
       if(k==14){
          float band=hit((p.y-(331+34*sin(3*turn)-.55*(p.x-668)))/12);
          float peak=hit((tm-1.8)/.59)+hit((tm-7.08)/.51);
          color+=blue*(.16+.82*value)*f+float3(.44,.84,1)*peak*band*f*(.39+value*.52);
       }else if(k==13){
          color+=aqua*(.153+.37*luma)*light*around(p,PALM,float2(44,39));
          color+=blue*.2*f*(.24+value);
       }else color+=blue*((k==1?.57:.36)*f)*(.055+luma*1.34);
    }
    if(k==8||k==9||k==10){
        float rim=around(p,float2(607,196),float2(53,118));
        color+=blue*(k==8?.115:.17)*light*rim*(.28+.91*luma);
    }
    if(k==5){
        float nearGem=around(p,GEM,float2(37,35));
        float crystal=ramp(12.1,9.6,length(p-GEM));
        color+=blue*(nearGem*(.045+.16*luma)+crystal*.25)*blueShine();
    }
    if(k==7){
        float2 root=float2(259,844);
        float2 axis=normalize(TIP-root);
        float z=dot(p-root,axis)/length(TIP-root);
        float off=dot(p-root,perp(axis));
        float gate=ramp(-.021,.053,z)*ramp(1.055,.99,z);
        float trail=hit((z-flow)/.154);
        float edge=hit((off-9.8*(1-z*z))/4.4);
        float narrow=hit((off+11.5*(1-z*z))/1.9);
        float band=hit((z-flow+.0017*off)/.033);
        float under=patchTime(2.02,2.52,3.04,4.1,tm)*hit((z-ramp(2.08,3.92,tm))/.12);
        float cold=gate*(.8*trail+.19*edge+.17*narrow)*v;
        color+=blue*(cold*(.41+.8*luma)+under*(.25+.4*luma));
        color+=float3(.52,.89,1)*(band*.82+trail*(narrow*.51+edge*.41))*v*gate;
        color+=blue*.44*(.17+luma)*v*around(p,float2(262,824),float2(69,54));
    }
    return color;
}

float2 placeArt(int k,float2 uv,out float4 aux){
    Pose s=pose();aux=0;
    float2 result=0;
    if(k>=20)result=lightPosition(k,uv,s,aux);
    else {
    float4 box;float2 slot;section(k,box,slot);
    float2 p=box.xy+uv*box.zw;
    float2 q=placeJoint(k,p,s);
    aux.xy=p;
    aux.zw=slot+uv*box.zw;
    result=q;
    }
    return result;
}
float4 paintArt(Layer f){
    int k=f.part;
    float4 result=0;
    if(k>=20)result=paintLights(f);
    else {
    float2 p=f.aux.xy,uv=f.aux.zw;
    if(k==8){
       float2 local=p-float2(544,197);
       float smile=patchTime(2.64,3.3,4.44,5.61,tm)-.76*patchTime(.34,1.32,2.01,2.75,tm)+.42*sin(3*turn-.17);
       float2 expr=float2(-.037*local.x*smile,smile*(.00184*local.x*local.x-.26))*around(p,float2(544,198),float2(22,8));
       expr.y+=1.51*patchTime(1.26,1.74,2.68,3.29,tm)*around(p,float2(555,140),float2(14,5));
       uv+=expr;
    }
    float4 inked=ink(_Joints,uv/sheetSize);
    if(k==8)inked.rgb=expression(p,inked.rgb);
    if(k==15){
       float flick=sin(11*turn+p.y*.1)+.5*sin(16*turn-p.x*.24+p.y*.17);
       float g=chargeAt(tm);
       inked.a*=saturate(.86+.132*flick+.21*g+.32*ramp(338,374,p.y));
       inked.rgb*=1.04+.12*flick+.22*g;
    }
    if(k==3||k==10){
       float loose=k==3?ramp(681,917,p.x):ramp(444,293,p.x);
       float pulse=sin(4*turn-.023*p.x-.009*p.y);
       inked.rgb*=1+loose*(.089*pulse+.066*windAt(tm-.2));
    }
    inked.rgb=lightOnSurface(k,p,f.at,inked.rgb);
    result=inked;
    }
    return result;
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
