Shader "Hidden/GameLab/Illustration/Whip" {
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

static const float2 sheetSize=float2(2048,960);
void section(int k,out float4 box,out float2 slot){box=0;slot=0;
 if(k==1){box=float4(79,60,542,534);slot=float2(729,0);}
 if(k==2){box=float4(624,330,290,342);slot=float2(1372,365);}
 if(k==3){box=float4(351,651,333,884);slot=float2(0,0);}
 if(k==4){box=float4(354,406,335,323);slot=float2(1662,365);}
 if(k==5){box=float4(422,239,242,275);slot=float2(729,534);}
 if(k==6){box=float4(460,350,211,105);slot=float2(1829,688);}
 if(k==7){box=float4(388,27,214,249);slot=float2(333,547);}
 if(k==8){box=float4(400,109,101,348);slot=float2(1271,365);}
 if(k==9){box=float4(562,89,260,271);slot=float2(971,534);}
 if(k==10){box=float4(80,294,396,547);slot=float2(333,0);}
 if(k==11){box=float4(5,804,678,365);slot=float2(1271,0);}
 if(k==12){box=float4(667,991,131,87);slot=float2(1372,707);}
 if(k==13){box=float4(771,940,108,86);slot=float2(1503,707);}
 if(k==14){box=float4(853,856,103,110);slot=float2(1726,688);}
 if(k==15){box=float4(924,759,79,121);slot=float2(630,547);}
 if(k==16){box=float4(961,664,58,116);slot=float2(654,668);}
 if(k==17){box=float4(954,564,64,116);slot=float2(1662,688);}
 if(k==18){box=float4(908,464,83,122);slot=float2(547,547);}
 if(k==19){box=float4(828,372,107,117);slot=float2(547,669);}
}
static const float curveY=945.5;
#undef tm
#undef cycle
#define tm ((_Seconds>=_Period)?0.0:_Seconds)
#define cycle (tm/_Period)
float ramp(float a,float b,float v){float h=saturate((v-a)/(b-a));return h*h*(3-2*h);}
float patchTime(float a,float b,float c,float d,float v){return ramp(a,b,v)*ramp(d,c,v);}
float hit(float x){return exp2(-1.4427*x*x);}
float around(float2 p,float2 o,float2 s){float2 z=(p-o)/s;return exp(-dot(z,z));}
float2 perp(float2 p){return float2(-p.y,p.x);}
float2 spin(float2 p,float2 o,float a){float s,c;sincos(a,s,c);float2 d=p-o;return o+d*c+perp(d)*s;}
float fineStar(float2 p){float2 s=abs(p);return .89*hit(length(p)*7)+.62*(hit(s.x*34)*hit(s.y*2.7)+hit(s.y*34)*hit(s.x*3.6))+.12*hit(length(p)*2.4);}
float4 localColor(float2 uv,float4 aux){return ink(_Joints,(aux.xy+uv*aux.zw)/sheetSize);}
float2 jointPoint(int k,float2 uv,out float4 aux){
 float4 b;float2 slot;section(k,b,slot);aux=float4(slot,b.zw);
 return b.xy+uv*b.zw;
}
float2 rootLink(){return float2(684,1057)+float2(2.83*sin(turn*2-1.66)+1.32*sin(turn*3-.6),6.84*sin(turn*2-1.06)+3.91*sin(turn-.76));}
float linkAngle(float n){return .0134*sin(2*turn-n*.72-1.48)+.0053*cos(3*turn-n*.89-.65)+.0068*sin(n*.51-1.37)*sin(turn-.52);}
float2 metal(int k,float2 p){float2 anchor=rootLink();float a=0;
 a=linkAngle(0);
 if(k==12)return anchor+spin(p-float2(684,1057),0,a);
 anchor+=spin(float2(91,-45),0,a);
 a=linkAngle(1);
 if(k==13)return anchor+spin(p-float2(775,1012),0,a);
 anchor+=spin(float2(81,-53),0,a);
 a=linkAngle(2);
 if(k==14)return anchor+spin(p-float2(856,959),0,a);
 anchor+=spin(float2(76,-84),0,a);
 a=linkAngle(3);
 if(k==15)return anchor+spin(p-float2(932,875),0,a);
 anchor+=spin(float2(48,-96),0,a);
 a=linkAngle(4);
 if(k==16)return anchor+spin(p-float2(980,779),0,a);
 anchor+=spin(float2(14,-96),0,a);
 a=linkAngle(5);
 if(k==17)return anchor+spin(p-float2(994,683),0,a);
 anchor+=spin(float2(-20,-98),0,a);
 a=linkAngle(6);
 if(k==18)return anchor+spin(p-float2(974,585),0,a);
 anchor+=spin(float2(-47,-100),0,a);
 a=linkAngle(7);
 if(k==19)return anchor+spin(p-float2(927,485),0,a);
 return p;
}
float2 gleam(float u){float2 at=float2(834,378);
 if(u<1)at=metal(12,lerp(float2(684,1057),float2(775,1012),u-0));
 else if(u<2)at=metal(13,lerp(float2(775,1012),float2(856,959),u-1));
 else if(u<3)at=metal(14,lerp(float2(856,959),float2(932,875),u-2));
 else if(u<4)at=metal(15,lerp(float2(932,875),float2(980,779),u-3));
 else if(u<5)at=metal(16,lerp(float2(980,779),float2(994,683),u-4));
 else if(u<6)at=metal(17,lerp(float2(994,683),float2(974,585),u-5));
 else if(u<7)at=metal(18,lerp(float2(974,585),float2(927,485),u-6));
 else if(u<8)at=metal(19,lerp(float2(927,485),float2(834,378),u-7));
return at;}

float cue(){return patchTime(.56,2.06,2.76,4.94,tm)-.73*patchTime(6.32,7.98,8.52,10.76,tm);}
float breathe(float t){return .86*sin(3*t-.38)+.14*sin(6*t-.82)+.13*cos(t*2+.51);}
float2 hip(){
 return float2(6.94*sin(turn-.47)-4.25*sin(turn*2-.21)-3.7*cue(),1.9*sin(turn*2+.42)-1.7*cue());
}
float2 chest(float2 p){
 float a=.0094*sin(2*turn-.35)-.011*cue()-.004*breathe(turn);
 float2 t=float2(6.2*sin(turn+.18)+5.4*sin(turn*2-.64)+3.6*cue(),-7.18*breathe(turn)+1.42*sin(turn-.26)-1.75*cue());
 return spin(p,float2(527,362),a)+t;
}
float2 grip(float2 p){
 float a=.0124*sin(2*turn+.15)+.0057*sin(3*turn-.7)+.007*cue();
 return chest(spin(p,float2(414,347),a));
}
float2 head(float2 p){
 float a=-.013*cue()+.0059*sin(turn*2-.7);
 return chest(spin(p,float2(530,263),a));
}
float follow(float row){
  return 15*(ink(_Joints,float2(16.5+720*frac(cycle),curveY+4*row)/sheetSize).a-.5);
}
float2 ride(int k,float2 p){
 float2 result=p;
 float2 joint=float2(684,1057);
 float2 b=chest(p);
 float w=ramp(449,672,p.y);
 float2 pelvis=p+hip();
 if(k==3||k==4||k==5){
   float soft=ramp(523,658,p.y)*ramp(903,716,p.y);
   float h=follow(3);
   pelvis+=soft*float2(h,1.3*(p.x-521)/164*sin(turn*2-.36)-.42*h);
 }
 float2 torso=lerp(b,pelvis,w);
 if(k==1){
  float along=saturate((469-p.x+.31*(p.y-255))/439);
  float freeEnd=ramp(383,172,p.x)*ramp(172,352,p.y)+.2*around(p,float2(403,497),float2(71,49));
  float a=3*turn-3.8*along+.011*p.y;
  float c=2*turn-3.2*along+.014*p.y;
  result=lerp(head(p),b,ramp(201,318,p.y))+freeEnd*float2(14.6*sin(c)+8.31*sin(a)-12.1*cue(),18.9*sin(a-.6)+8.61*cos(c-.92)-13.32*cue());
 }
 else if(k==2){
  float outside=ramp(649,910,p.x)*ramp(344,494,p.y);
  float wave=2*turn-.014*p.x-.009*p.y;
  float h=ramp(342,593,p.y)*ramp(664,741,p.x);
  result=lerp(b,torso,ramp(727,670,p.x))+float2(outside*(11.36*sin(wave)+7.66*sin(3*turn-.023*p.x)+4.83*cue()),h*(15.4*sin(3*turn-.018*p.x)+7.6*cos(wave)-9.2*cue()));
 }
 else if(k==3)result=lerp(p,pelvis,ramp(1212,760,p.y));
 else if(k==4||k==5||k==6){
   float2 fit=torso;
   float soft=around(p,float2(567,400),float2(101,50))*ramp(327,369,p.y)*ramp(488,435,p.y);
   float bias=ramp(551,609,p.x);
   float lift=lerp(follow(0),follow(1),bias);
   float exhale=breathe(turn-.15)+.26*cue();
   fit+=soft*float2(.81*follow(2)+(p.x-569)*.022*exhale,
                    1.18*lift-2.14*exhale+(p.y-400)*.029*exhale);
   result=fit;
 }
 else if(k==7)result=head(p);
 else if(k==8){
  float h=ramp(231,447,p.y);
  result=lerp(head(p),b,ramp(220,341,p.y))+h*float2(3.04*sin(3*turn-.021*p.y)+1.66*cos(turn*2-.021*p.y),1.63*sin(2*turn-.012*p.y));
 }
 else if(k==9){
   // Rotate the raised arm around the pauldron. Keep the fingertips on the hairpin.
   float2 pin=float2(569,106),pivot=float2(658,305),v=pin-pivot;
   float2 residual=head(pin)-chest(pin);
   float a=dot(residual,perp(v))/dot(v,v);
   float2 contact=head(pin)-chest(spin(pin,pivot,a));
   result=chest(spin(p,pivot,a))+contact*ramp(292,164,p.y);
 }
 else if(k==10)result=grip(p);
 else if(k==11){
   float2 offset=lerp(grip(p)-p,rootLink()-joint,ramp(830,1061,p.y));
   float q=ramp(65,322,p.x)*ramp(671,475,p.x)*ramp(1082,1140,p.y);
   offset.x*=.39+.61*ramp(32,93,p.x);
   offset.y+=q*(6.18*sin(2*turn-.007*p.x)+2.87*sin(turn-.51));
   result=p+offset;
 }
 else result=metal(k,p);
 return result;
}
// MESH
float2 placeArt(int k,float2 uv,out float4 aux){
 aux=0;float2 pos=0;
 if(k==30)pos= head(float2(569,106))+(uv-.5)*108;
 else if(k==31)pos= grip(float2(149,774))+(uv-.5)*117;
 else if(k>=32){
   float lag=(k-32)*.039;
   float h=saturate((tm-5.12-lag)/1.29);
   float echo=saturate((tm-11.09-lag)/.74);
   float u=(tm<10?h:echo);
   float hot=ramp(0,.045,u)*ramp(1,.965,u);
   aux.x=hot*(1-.16*(k-32))*(.41+.59*pow(abs(cos(25.132741*u)),6))*(tm<10?1:.57);
   pos=gleam(8*u)+(uv-.5)*(k==32?90:42-(k-33)*6);
 }
 else {float2 p=jointPoint(k,uv,aux);pos=ride(k,p);}
 return pos;
}
float eyelid(float t,float center,float h){
 float v=(t-center)/h;
 return patchTime(-.87,-.12,.15,1.32,v);
}
float3 eye(float2 p,float3 originalColor,float2 a,float2 b,float blink,float look){
 float2 axis=normalize(b-a),n=perp(axis);
 float u=dot(p-a,axis)/length(b-a),v=dot(p-a,n);
 float arc=saturate(4*u*(1-u));
 float top=-7.1*arc-.6,bottom=4.16*arc;
 float mask=ramp(-.073,.016,u)*ramp(1.08,.98,u)*ramp(-13,-9.8,v)*ramp(8,5.9,v);
 float iris=ramp(.04,.33,u)*ramp(.96,.74,u)*ramp(top-.37,top+1.75,v)*ramp(bottom+.7,bottom-1.75,v);
 float3 c=lerp(originalColor,original((p-float2(1.42,.42)*look*iris)/ART).rgb,mask);
 float lid=lerp(top,bottom-.44,blink);
 float2 mid=lerp(a,b,saturate(u));
 float3 skin=lerp(original((lerp(a,b,.24+.5*saturate(u))+n*10)/ART).rgb,original((mid+n*9)/ART).rgb,.5)*lerp(float3(.75,.53,.54),float3(1,.89,.86),ramp(-9,5,v));
 float cover=ramp(lid+1.47,lid-.45,v)*ramp(top-5.2,top-2.9,v)*saturate(4.1*blink);
 c=lerp(c,skin,mask*cover);
 float lash=ramp(2.1,.66,abs(v-lid))*(.55+.45*sqrt(arc));
 return lerp(c,float3(.027,.006,.009),lash*mask*saturate(4*blink));
}
float4 paintArt(Layer f){
 int k=f.part;float4 c=0;
 if(k>=30){
  float2 q=spin(f.uv*2-1,0,.26*sin(2*turn));
  float flash=k==30?patchTime(.96,1.86,1.97,2.77,tm)+.62*patchTime(8.45,8.88,9.07,9.71,tm):k==31?patchTime(3.61,4.22,4.51,5.16,tm)+.54*patchTime(10.03,10.36,10.68,11.22,tm):f.aux.x;
  c=float4(1,.77,.32,saturate(fineStar(q)*flash));
 }
 else {
 c=localColor(f.uv,f.aux);
 float4 b;float2 slot;section(k,b,slot);float2 p=b.xy+b.zw*f.uv;
 if(k==7&&p.y>154&&p.y<216){
  float bl=max(max(eyelid(tm,.78,.12),eyelid(tm,4.43,.128)),max(eyelid(tm,7.24,.128),eyelid(tm,10.69,.111)));
  float look=cue();
  if(p.x>445&&p.x<489)c.rgb=eye(p,c.rgb,float2(451.4,198.6),float2(482.2,201),bl,look);
  if(p.x>503&&p.x<551)c.rgb=eye(p,c.rgb,float2(511.9,193.1),float2(544.7,176.7),bl,look);
 }
 if(k==2)c.rgb*=1+.104*sin(3*turn-p.x*.033-p.y*.009)*ramp(356,563,p.y);
 if(k==1||k==8)c.rgb*=1+.121*sin(2*turn-.014*p.x-.011*p.y)*ramp(172,344,p.y);
 if(k==11){
   float a=atan2(p.y-935,(p.x-319)*.72);
   float distanceOnCord=(p.y<935&&p.x<170?3.141593-a-6.283185:3.141593-a)+.55;
   float t=tm<9?(tm-4.4)/.74:(tm-10.54)/.56;
   float bright=hit((distanceOnCord-3.41*t)*4.3)*ramp(-.05,.06,t)*ramp(1.1,1,t);
   c.rgb+=float3(.74,.36,.083)*bright*saturate((c.r+c.g)*1.8);
 }
 if(k>=12){
   float t=tm<9?(tm-5.12)/1.29:(tm-11.09)/.74;
   float highlight=hit((t*8.0-(k-11.49))*1.31);
   c.rgb+=float3(.69,.377,.116)*highlight*saturate((c.r+c.g)*1.65);
 }
 if(k==6)c.rgb*=1+.056*breathe(turn-.14);
 }
 return c;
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
