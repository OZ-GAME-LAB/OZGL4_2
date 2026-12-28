Shader "GameLab/Unlock/Incantation"{
 Properties{[PerRendererData] _MainTex("Light",2D)="white"{}}
 SubShader{
 Tags{"Queue"="Transparent" "RenderType"="Transparent"}
 Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Blend One OneMinusSrcAlpha
 Pass{
 CGPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct app {float4 vertex:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
 struct pix {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float a:COLOR;};
 pix vert(app v){pix o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.a=v.color.a;return o;}
 sampler2D _MainTex;
 float4 _Moment,_Lens,_Accents;
 float4 _Lights,_Hinge;
 float sq(float v){return v*v;}
 float hash(float2 p){
     float3 q=frac(p.xyx*float3(.1031,.103,.0973));
     q+=dot(q,q.yzx+33.33);
     return frac((q.x+q.y)*q.z);
 }
 float cut(float x){return saturate(1.27-abs(x));}
 float diamond(float2 p,float r){return cut(abs(p.x)+abs(p.y)*.52-r);}
 float2 fold(float d,float a,float n){
     float b=(frac(a*n/6.2831853+.5)-.5)*6.2831853/n;
     return d*float2(sin(b),cos(b));
 }
 float star(float2 v,float n){
     float2 p=abs(v);
     return n*(.46*exp2(-length(p)*.091)+1.22*exp2(-length(p)*.62)+
       .67*exp2(-p.x*.081-p.y*1.32)+.92*exp2(-p.y*.059-p.x*1.17));
 }
 float4 frag(pix i):SV_Target {
    float t=_Moment.x,burst=_Moment.y,solo=_Moment.z,quiet=_Moment.w;
    float2 p=(i.uv-.5)*float2(1920.,1080.);
    float2 a=abs(p);
    float3 gold=float3(1.,.61,.21), hot=float3(1.,.84,.53);
    float3 c=0.;
    float opened=smoothstep(1.41,2.38,t);
    float h=p.y+171.;
    float u=atan2(p.x,h);
    float d=length(float2(p.x,h));
    float beams=pow(abs(cos(17.*u+1.22*sin(53.*u+t*.51)+t*.54)),8.);
    float fingers=pow(abs(sin(39.*u+1.8*cos(u*26.-t*.6))),19.);
    float sky=smoothstep(-17.,9.,h)*exp2(-abs(u)*1.33-d*.0021);
    float progress=smoothstep(.96,1.82,t);
    // The luminous seam follows the binding as the cover swings away.
    float2 spine=p-_Hinge.xy;
    float bind=progress*(1.-opened);
    float flash=smoothstep(.52,.77,t)*(1.-smoothstep(.83,1.074,t));
    float settling=smoothstep(1.8,2.24,t);
    c+=gold*bind*(.51*exp2(-length(spine)*.005)+.65*exp2(-abs(spine.x)*.079-abs(spine.y)*.005));
    c+=gold*sky*(beams*.54+fingers*.32+.23)*(burst*lerp(.91,1.61,settling)+opened*.40);
    c+=hot*(lerp(1.01,1.62,settling)*burst+.4*opened)*(exp2(-abs(h)*.072-abs(p.x)*.004)+exp2(-d*.021));
    float2 iris=p-_Lights.xy;
    float ring=length(iris*float2(1.,1.03));
    float pulse=smoothstep(.61,.99,t);
    c+=hot*star(iris,flash*1.98);
    c+=hot*star(p-_Lights.zw,1.34*exp2(-sq((t-.66)*10.)));
    c+=hot*star(p-_Hinge.zw,1.39*exp2(-sq((t-.799)*18.)));
    c+=gold*flash*(.12*exp2(-ring*.012)+.32*exp2(-abs(iris.y)*.79-abs(iris.x)*.013));
    c+=gold*.15*exp2(-abs(ring-14.-pulse*128.)*.67)*flash*(.5+.5*cos(atan2(iris.y,iris.x)*14.));
    // A few slivers of leaf gold peel from the crease, and diverge with the pages.
    if(t>1.02&&t<2.37){
        [unroll]for(int z=0;z<12;z++){
            float s=hash(float2(z,9));
            float life=(t-1.047-.574*s)*1.38;
            float travel=saturate(life);
            float side=(frac(z*.5)-.25)*4.;
            float2 mote=spine-float2(side*travel*(83.+s*311.),-152.+294.*frac(s*37.)+travel*(534.-124.*travel));
            float flicker=smoothstep(0.,.19,life)*(1.-smoothstep(.42,1.,life));
            c+=hot*star(mote,flicker*(.19+.51*sq(sin(z+life*11.))));
        }
    }
    // Wide ecliptic and a rotating scale, shared by the whole ceremony.
    float rr=659.-42.*opened;
    float j=abs(u);
    float arch=smoothstep(.44,.85,j)*(1.-smoothstep(1.55,1.95,j))*opened;
    float2 meridian=fold(d,u-t*.038,32.);
    float tick=cut(fold(d,u-t*.038,224.).x)*step(rr-10.,d)*step(d,rr-2.);
    float dial=.31*cut(d-rr)+.12*cut(d-rr-8.)+.13*tick+.18*cut(d-rr+17.);
    dial+=.41*diamond(meridian-float2(0,rr),6.);
    dial+=.19*cut(meridian.x)*step(rr-28.,d)*step(d,rr+21.);
    c+=gold*arch*dial*.83;
    c+=hot*arch*star(meridian-float2(0,rr),.59*sq(sin(j*9.-t*1.47)));
    // Expanding spools of filament, each with its own staggered ignition.
    float x=a.x;
    float rt=(t-1.62);
    float curl=saturate(rt*.56);
    float start=990.*smoothstep(.0,.83,rt);
    float strand=0.,mist=0.;
    [unroll]for(int k=0;k<9;k++){
        float f=k/8.-.5;
        float ty=sin(t*.83+f-p.x*.0035);
        float path=sin((x/908.+f*.18)*4.15-.37-t*.13)*(85.+46.*f);
        path+=x*(.29+f*.13)+f*61.+ty*39.+.19*p.x*sin(t*.38);
        float dx=x-start;
        float dy=h-path-60.*curl;
        float vel=1.-smoothstep(0.,46.,dx);
        float fil=exp2(-abs(dy)*1.49)*(.23+.77*sq(sin(f*3.+t+x*.005)));
        strand+=fil*vel;
        mist+=exp2(-abs(dy)*.048)*vel;
    }
    float weight=(.08+.58*smoothstep(140.,786.,x)+1.8*burst)*progress;
    c+=gold*weight*(.41*strand+.023*mist);
    c+=hot*exp2(-abs(x-start)*.025)*mist*.41*burst;
    // Foil fragments fan out from the pages. Gravity slows the last few.
    [unroll]for(int b=0;b<3;b++){
        float n=76.+b*35.;
        float a0=(u/6.2831853+.5)*n;
        float r=hash(float2(floor(a0),7.1+b));
        float age=rt-r*.52;
        float run=(1.-exp2(-max(age,0.)*2.68))*(300.+750.*r);
        float2 pt=float2((frac(a0)-.16-.64*r)*d*6.2831853/n,(d-run)*(.23+.53*saturate(age)));
        c+=hot*star(pt,smoothstep(.0,.12,age)*(1.-smoothstep(.53,1.71,age))*(.12+r*.47));
    }
    float dim=opened*(.88-.46*burst)*smoothstep(40.,268.,-p.y);
    dim*=.37+.63*exp2(-abs(p.y+228.)*.003);
    c*=1.-dim*.85;
    if(solo<.5){
        float count=_Moment.w;
        float spacing=count<2.5?604.:(count<3.5?488.:382.);
        float width=spacing*count*.5;
        float rail=88.-(count<2.5?202.:(count<3.5?177.:158.))-26.;
        float settle=smoothstep(1.78,2.64,t);
        float sweep=smoothstep(1.89,2.23+.217*(count-1.),t);
        float tip=lerp(-width,width,sweep);
        float s=p.y-rail;
        float u1=frac((p.x+width)/spacing)-.5;
        float2 cell=float2(u1*spacing,s);
        float clipX=1.-smoothstep(width*.89,width,abs(p.x));
        float engrave=cut(s)*(.13+.12*abs(sin(u1*3.141593)));
        engrave+=.63*diamond(cell,4.8)+.29*diamond(cell,8.);
        engrave+=.36*cut(s)*exp2(-abs(cell.x)*.028);
        float seat=clamp(floor((p.x+width)/spacing),0.,3.);
        float emphasis=seat<.5?_Accents.x:seat<1.5?_Accents.y:seat<2.5?_Accents.z:_Accents.w;
        float jewelled=1.-smoothstep(3.2,5.2,abs(cell.x)+abs(cell.y));
        engrave+=emphasis*(jewelled+.28*diamond(cell,10.)+.55*cut(s)*exp2(-abs(cell.x)*.015));
        c+=emphasis*hot*.28*exp2(-abs(cell.x)*.046-abs(s)*.24)*clipX;
        float trace=1.-smoothstep(0.,74.,p.x-tip);
        c*=1.-.88*settle-.22*burst;
        float shade=smoothstep(2.01,2.53,t);
        dim=lerp(dim,.36+.46*smoothstep(-55.,218.,-p.y),shade);
        c+=clipX*(gold*engrave*trace+hot*star(float2(p.x-tip,s),1.25*(1.-sweep)))*progress;
        c+=gold*.022*exp2(-abs(s)*.018)*clipX*trace;
    }
    #ifndef UNITY_COLORSPACE_GAMMA
       c=GammaToLinearSpace(max(c,0))+.066*c;
    #endif
    return float4(c*i.a,dim*i.a);
 }
 ENDCG
 }
 }
}
