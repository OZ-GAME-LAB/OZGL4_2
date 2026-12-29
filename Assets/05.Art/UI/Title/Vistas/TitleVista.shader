Shader "GameLab/UI/TitleVista"
{
    Properties
    {
        [Toggle] _Spring ("Moonwell",Float) = 0
        _Focus ("Distant detail",Range(0,1.3)) = .884
        _Plate ("Landscape",2D) = "black" {}
        _Bag ("Leather",2D) = "white" {}
        _Iris ("Eye",2D) = "white" {}
        _Key ("Key",2D) = "white" {}
        _Tassel ("Tassel",2D) = "white" {}
        _Medal ("Charms",2D) = "white" {}
        _Sheet ("Leaves and knot",2D) = "white" {}
        _Stamp ("Coin",2D) = "white" {}
        _Vapor ("Vapour",2D) = "black" {}
        _Bough ("Maple",2D) = "black" {}
        _SkyFix ("Sky and forest behind foreground",2D) = "black" {}
        _Lamp ("Lantern",2D) = "black" {}
        _Silk ("Silk",2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Cull Off ZTest Always ZWrite Off Lighting Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "../../Illustrations/Twilight.cginc"

            sampler2D _SkyFix,_Lamp,_Silk;

            sampler2D _Plate,_Bag,_Iris,_Key,_Tassel,_Medal,_Sheet,_Stamp;
            float _Spring,_Focus;
            float4 _Motion, _Face, _Pose, _Hooks, _Bounce;
            #define well (_Spring>.5)
            #define tm (_Motion.x)
            #define pulse (_Motion.y)
            #define kick (_Motion.z)
            #define flight (_Motion.w)
            #define TAU 6.2831853
            struct Output {
                float4 pos: SV_POSITION;
                float2 uv: TEXCOORD0;
                nointerpolation int part: TEXCOORD1;
                float light: TEXCOORD2;
            };
            float2 rot(float2 v, float r)
            {
                float s,c;
                sincos(r,s,c);
                return float2(c*v.x-s*v.y,s*v.x+c*v.y);
            }
            float3 spin(float3 v,float3 a)
            {
                v.xy=rot(v.xy,a.z);
                v.xz=rot(v.xz,-a.y);
                v.yz=rot(v.yz,a.x);
                return v;
            }
            float2 sizeOfBag(){return well?float2(1436,1096):float2(1254,1254);}
            float3 anchor(float2 local)
            {
                float2 origin=well?float2(641,1061):float2(625,1231);
                float2 scale=well?float2(.478,.438):float2(.502,.465);
                float2 uv=local/sizeOfBag();
                float offset=uv.x-.53;
                float depth=saturate(1-5*offset*offset)*(23+56*sin(UNITY_PI*uv.y))*saturate((uv.y-.12)*5);
                return float3((local-origin)*scale*float2(1,-1),depth);
            }
            float3 flexLeather(float3 p)
            {
                float h=saturate(p.y/546.);
                float belly=sin(UNITY_PI*h);
                float side=p.x*.00341;
                float compression=.109*_Bounce.x+.021*_Bounce.z;
                float shear=_Bounce.y;
                // Cross section expands under compression. The floor stays planted,
                // while the flap and the contents settle on different beats.
                float bulge=(.068*_Bounce.x+.039*_Bounce.z)*smoothstep(0,.18,h)*(1.-.36*h);
                p.x+=p.x*bulge+shear*(14*h+11*belly);
                p.y-=p.y*compression*(.83+.17*h)+belly*(8*_Bounce.z-6*side*shear);
                p.z*=1.+.08*_Bounce.x*belly;
                return p;
            }
            float2 projectBag(float3 coord)
            {
                float lift=_Pose.z*.012-(well?.047:.008)*kick;
                float3 tilt=float3(.031*_Pose.y+.022*_Pose.z+(well?.116:.055)*kick,
                    _Pose.x*.052+.028*sin(tm*.81)+kick*.085,_Pose.w);
                float2 pivot=well?float2(1520,659):float2(1368,875);
                coord*=float3(1-.29*lift,1+lift,1+1.48*lift);
                return pivot+_Pose.xy*float2(3,-1.8)+spin(coord,tilt).xy*float2(1,-1);
            }
            float2 bagSpace(float3 coord)
            {
                return projectBag(well?coord:flexLeather(coord));
            }
            float3 joint(float3 start,float3 attachment)
            {
                // Pendants and the knot stay rigid relative to the displaced point of attachment.
                return (well?start:flexLeather(start))+attachment;
            }
            float lamplight()
            {
                return .74+.105*sin(tm*4.13)+.072*sin(tm*7.32)+.055*sin(tm*13.28)
                       +.031*sin(tm*21.28)+pulse*.41;
            }
            float pendulum()
            {
                return .05*sin(tm*2.18+.5)+.026*sin(tm*1.58)+.034*breathOfWind(tm-.82)
                     +.022*sin(.89*tm)+.055*kick;
            }
            float2 flameAt()
            {
                return float2(1494,238)+rot(float2(0,183),pendulum());
            }
            float2 pagePoint(float2 at,float2 shift)
            {
                return (at/float2(1672.,941.)-.5)*float2(1936,1089)+float2(960,540)+shift;
            }
            float2 lightPosition(float2 uv,int k)
            {
                if(k==81)
                    return float2(1494,238)+rot((uv-float2(.5,.061))*float2(178,278),pendulum());
                return flameAt()+(uv-.5)*(k==80?float2(389,422):float2(203,259));
            }
            float4 lanternInk(float2 uv,int k)
            {
                float strength=lamplight();
                float4 ink=0;
                if(k==81)
                {
                    // The flame moves within the fixed glass. Chain and body turn around a common pin.
                    float2 r=(uv-float2(.5,.686))*float2(26,9.6);
                    float local=exp2(-dot(r,r));
                    float2 st=uv+float2(.007*sin(tm*9+uv.y*27)+.004*sin(tm*5.7),
                              (strength-.74)*.107+.006*sin(tm*14.5))*local;
                    float4 c=tex2Dlod(_Lamp,float4(st.x,1-st.y,0,2.41));
                    #ifndef UNITY_COLORSPACE_GAMMA
                        c.rgb=LinearToGammaSpace(c.rgb);
                    #endif
                    c.a=smoothstep(.16,.96,c.a);
                    c.rgb=c.rgb*float3(.984,.91,.906)+float3(.014,.013,.026);
                    c.rgb+=float3(.27,.154,.049)*strength*exp2(-.086*dot(r,r));
                    float2 pin=(uv-float2(.5,.022))*float2(178.,278.);
                    float3 bronze=float3(.22,.098,.047)+float3(.77,.53,.31)*exp2(-.16*dot(pin+float2(1,2),pin+float2(1,2)));
                    float coverage=1-smoothstep(4.1,5.17,length(pin));
                    c.rgb=lerp(c.rgb,bronze,coverage);
                    c.a=max(c.a,coverage);
                    ink=c;
                }
                else
                {
                    float2 q=uv*2-1;
                    float d=dot(q,q);
                    float heat=.39*exp2(-8*d)+.48*exp2(-69*d)+.52*exp2(-460*d);
                    ink=k==80 ? float4(.99,.47,.129,strength*(.31*exp2(-7*d)+.074*exp2(-4*d)))
                              : float4(1,.625+.312*exp2(-78*d),.218+.47*exp2(-122*d),strength*heat);
                }
                return ink;
            }
            // Distance down the silk controls lag. Torsion changes both thickness and lighting.
            float2 cloth(float2 uv,int j)
            {
                float3 fastening=anchor(float2(652,54))+float3(0,0,44);
                float u=uv.x,v=uv.y*2-1,s=smoothstep(0,.18,u);
                float2 tip=lerp(bagSpace(fastening),projectBag(fastening),smoothstep(.01,.49,u));
                float t=tm*1.56, lag=11.1*u-t+.25;
                float gust=breathOfWind(tm-1.16*u);
                float roll=.99*sin(9.9*u-t*.61+.19)+.336*cos(15.2*u-t*.91);
                float height=182*u+sin(u*11.41+.24)*(18+7*u)+sin(lag)*s*16
                     +s*(13*sin(16.6*u-1.12*t+.4)+10*sin(6.1*u-.43*t)+24*u*gust)
                     +pulse*39*s*sin(u*9-3*tm);
                height+=(_Bounce.z*16-_Bounce.w*8)*sin(6.7*u)*s*(1-u);
                float extent=-u*(639+26*pulse+19*gust)+8.8*sin(lag)*u;
                float halfWidth=(15+19*s)*(1-.48*smoothstep(.68,1,u))*(1-.31*roll*roll);
                float vtx=v*halfWidth;
                float2 normal=normalize(float2(.24+.34*cos(11.41*u+.24)+.24*s*cos(lag),-1));
                if(j>0)
                {
                    float d=sin((j==1?1.6:-1.3)+u*6.25-t*.27);
                    float split=sin(j*3.87+u*17-t*.52);
                    vtx=halfWidth*(d*.84+.3*(j==1?1:-1))+v*1.22+42*smoothstep(.76,1.,u)*split;
                    extent-=u*(j==1?28:45);
                }
                return tip+float2(extent,-height)+normal*vtx;
            }
            float2 coin(float2 uv,int k)
            {
                float h=687+10*sin(tm*2.31)-368*flight*(1-flight);
                float2 pivot=float2(1117,h);
                if(k==20)return pivot+(uv-.5)*float2(254,268);
                if(k==23)return pivot+float2(19*sin(tm*2.63),-49+9*sin(tm*2.96))+(uv-.5)*float2(131,126);
                float3 a=float3(.041*sin(1.42*tm),1.024+.269*sin(1.32*tm)+TAU*smoothstep(0.,1.,flight),.055*sin(tm*2.07));
                float3 p;
                if(k==21)p=float3(57*sin(uv.x*TAU),57*cos(uv.x*TAU),10*(uv.y-.5));
                else
                {
                    float side=cos(a.y)>0?1:-1;
                    float2 face=rot((uv-.5)*float2(114,-114),.21*sin(tm*.82));
                    p=float3(face.x*side,face.y,side*5.24);
                }
                return pivot+spin(p,a).xy*float2(1,-1);
            }
            Output vert(float4 raw:POSITION)
            {
                Output o;
                float2 uv=raw.xy;
                int k=(int)round(raw.z);
                o.uv=uv;o.part=k;o.light=1;
                float2 p;
                float2 drift=float2(-_Pose.x*5+sin(tm*.276)*1.1,-_Pose.y*3);
                if(k==0)p=(uv-.5)*float2(1936,1089)+float2(960,540)+drift;
                else if(k==1)
                {
                    float2 span=well?float2(388,42):float2(336,47);
                    p=(well?float2(1564,646):float2(1365,864))+rot((uv-.5)*span*float2(2.27,2.15),well?.008:.021);
                }
                else if(k==2)p=bagSpace(anchor(uv*sizeOfBag()));
                else if(k<=5)
                {
                    float2 hook=well?(k==3?float2(865,695):float2(773,712)):(k==3?float2(883,698):float2(786,711));
                    float3 start=anchor(hook)+float3(k==3?5:k==4?9:-9,0,48);
                    float2 xy=k==3?(uv*float2(313.5,418)-float2(156,35))*(well?128.:134.)/371.:
                        k==4?(uv*float2(168,256)-float2(92,49))*(well?181.:185.)/174.:
                        (uv*float2(196,294)-float2(86,57))*(well?151.:147.)/198.;
                    float oscillation=sin(tm*2.12+(k==3?17:k==4?19:20));
                    o.light=.52+.47*oscillation;
                    float3 offset=spin(float3(xy.x,-xy.y,3*sin(uv.y*UNITY_PI)),float3(0,oscillation*.22,_Hooks[k-3]));
                    if(k==4)offset.x+=uv.y*uv.y*(13*_Bounce.z-8*_Bounce.w);
                    p=projectBag(joint(start,offset));
                }
                else if(k<=14)p=cloth(uv,k-10);
                else if(k==15)
                {
                    float3 knot=anchor(float2(652,54))+float3(0,0,44);
                    float z=21*sin(uv.x*UNITY_PI)*sin(uv.y*UNITY_PI);
                    p=projectBag(joint(knot,float3(rot((uv-.5)*float2(96,-118.08),-.237),z)));
                }
                else if(k<=23)p=coin(uv,k);
                else if(k==83)
                {
                    // The glint shares the compass's suspension point and its curved trajectory.
                    float3 link=anchor(float2(883,698))+float3(5,0,48);
                    float3 offset=spin(float3(-19,-79,3),float3(0,sin(tm*2.12+17)*.22,_Hooks.x));
                    p=projectBag(joint(link,offset))+rot((uv-.5)*68.,.32);
                }
                else if(k>=80)p=pagePoint(lightPosition(uv,k),drift);
                else if(k>=40)
                {
                    float3 world=twilightPoint(uv,k,tm,_Pose.xy,true);
                    p=pagePoint(world.xy,drift);
                    o.light=world.z;
                }
                else
                {
                    uint n=(uint)(k-30);
                    bool closeUp=n%3u==0;
                    float q=frac(tm/(11.2+2.1*(n%3u))+.148+n*.368);
                    float wind=sin(tm*1.07+n*3.9);
                    float x=1907-((n*239u)%623u)-q*340+wind*86+sin(tm*1.91+n)*16;
                    if(n==0)x=1831-q*599+wind*82+170*sin(UNITY_PI*q);
                    if(n==3)x=1550-q*785+wind*73-130*sin(UNITY_PI*q);
                    float y=-95+q*1290+22*cos(tm*1.58+n*2.61);
                    float2 v=(uv-.5)*float2(56,-56);
                    float3 a=float3(sin(tm*2.71+n)*.926,.366+tm*(n%2u==1u?1.42:-1.06)+n*.61,sin(tm*1.37+n*2.18)*1.28+n+q*UNITY_PI);
                    float3 leaf=spin(float3(v,abs(v.x)*.26+.009*v.y*v.y),a);
                    float scl=(closeUp?1.08:.64)*(.84+.16*sin(n*2.8))*.89;
                    p=float2(x,y)+leaf.xy*scl*float2(1,-1)+(closeUp?0:drift);
                    o.light=cos(tm*2.71+n);
                }
                o.pos=float4(p.x/960.-1.,1.-p.y/540.,0,1);
                #if UNITY_UV_STARTS_AT_TOP
                o.pos.y=-o.pos.y;
                #endif
                return o;
            }

            // Brush values on the two plates, the bag and the cutout sheet are in display space.
            // The existing dressing assets have Unity's sRGB texture flag set.
            float4 readMap(sampler2D m,float2 uv)
            {
                float4 c=tex2D(m,uv);
                #ifndef UNITY_COLORSPACE_GAMMA
                c.rgb=LinearToGammaSpace(c.rgb);
                #endif
                return c;
            }
            float4 rawPlate(float2 uv,float bias){return tex2Dbias(_Plate,float4(uv,0,bias));}
            float soft(float2 v,float r){return exp(-dot(v,v)/(r*r));}
            float4 landscape(float2 st)
            {
                float2 px=st*float2(1920.,1080.);
                float2 pt=px;
                if(!well){
                   float zone=smoothstep(657.,681.,px.y)*(1.-smoothstep(732.,794.,px.y))*smoothstep(994.,1090.,px.x)*(1.-smoothstep(1645.,1774.,px.x));
                   float n=sin(px.y*.19-1.33*tm+sin(px.x*.035+tm))+.6*sin(.42*px.y+tm*2.+.03*px.x);
                   pt+=float2(n*2.0,sin(.23*px.y+tm*.7)*1.4)*zone;
                }else{
                   float2 a=px-float2(1117.,769.);
                   float d=length(a*float2(1.,5.1));
                   float zone=smoothstep(701.,752.,px.y)*(1.-smoothstep(929.,1030.,px.y))*smoothstep(810.,1080.,px.x)*(1.-smoothstep(1470.,1710.,px.x));
                   pt+=float2(1.3*sin(px.y*.21+tm*1.7),1.6*sin(d*.079-tm*2.5)+.8*sin(px.y*.33+tm*1.66))*zone;
                }
                // Focus the camera at the bag. The smaller circle of confusion near the ledge retains tactile surfaces.
                float2 uvp=float2(pt.x/1920.,1.-pt.y/1080.);
                float dist=1.-smoothstep(520.,951.,px.y);
                if(well)dist=1.-smoothstep(505.,677.,px.y);
                else dist*=1.-smoothstep(1390.,1760.,px.x);
                float defocus=_Focus*lerp(1.08,2.1,dist);
                float3 col=rawPlate(uvp,0).rgb;
                if(_Focus>.005){
                  float2 off=float2(1./1672.,1./941.)*defocus;
                  // Rotated sampling pattern integrates the aperture without square reconstruction halos.
                  float3 nearSum=rawPlate(uvp,defocus*.33).rgb*.20;
                  float2 a=float2(.53,.19);
                  for(int i=0;i<4;i++){
                    nearSum+=(rawPlate(uvp+off*a,defocus*.39).rgb+rawPlate(uvp-off*a,defocus*.39).rgb)*.066;
                    a=float2(a.x-a.y,a.y+a.x)*.70710678;
                  }
                  a=float2(.58,1.047);
                  for(int j=0;j<4;j++){
                    nearSum+=(rawPlate(uvp+off*a,defocus*.47).rgb+rawPlate(uvp-off*a,defocus*.47).rgb)*.034;
                    a=float2(a.x-a.y,a.y+a.x)*.70710678;
                  }
                  float edge=length(nearSum-col);
                  col=lerp(nearSum,col,.032+.16*smoothstep(.16,.39,edge));
                  col+=float3(.005,.007,.016)*dist;
                }
                // Low mist drifts independently of the cliffs.
                float high=well ? 500. : 542.;
                float band=(px.y-high+33.*sin(px.x*.011+tm*.089)+27.*sin(px.x*.0066-tm*.112))*.0132;
                float mist=.34+.36*cos(px.x*.0097-tm*.162)+.15*sin(.007*px.x+tm*.11);
                col+=float3(.062,.067,.099)*exp(-band*band)*mist*dist;
                float3 fire=float3(1.,.52,.153);
                if(!well){
                    float2 pos=pt*float2(1672./1920.,941./1080.);
                    float sky=smoothstep(1140.,1172.,pos.x)*(1-smoothstep(201.,214.,pos.y));
                    float fixture=smoothstep(1407.,1440.,pos.x)*(1-smoothstep(1546.,1572.,pos.x))
                                 *smoothstep(227.,248.,pos.y)*(1-smoothstep(490.,525.,pos.y));
                    float repair=max(sky,fixture);
                    if(repair>.00001)
                    {
                        float3 repaired=tex2Dlod(_SkyFix,float4(uvp,0,lerp(1.,.38,fixture))).rgb;
                        #ifndef UNITY_COLORSPACE_GAMMA
                            repaired=LinearToGammaSpace(repaired);
                        #endif
                        col=lerp(col,repaired,repair);
                    }
                    float2 firePosition=flameAt();
                    float2 toFlame=pos-firePosition;
                    float intensity=lamplight();
                    float wood=smoothstep(1563.,1581.,pos.x);
                    col+=fire*intensity*wood*soft(toFlame*float2(.9,.52),132.)*.28;
                    col+=float3(1,.54,.215)*(.18+.079*sin(tm*2.34))*soft(pos-float2(1238,511),42.);
                    // The short amber reflection can only touch water behind the shore line.
                    float y=pos.y-573.;
                    if(y>0. && y<133. && pos.x>790. && pos.x<1530.)
                    {
                        float phase=y*.23+sin(y*.4-tm*1.13)+tm*.93;
                        float scribble=8.3*sin(phase)+5.6*cos(.72*y-tm*1.67)+12.6*sin(y*1.38+tm*.92+cos(.083*pos.x));
                        float fade=smoothstep(0,21,y)*(1-smoothstep(85,133,y));
                        float softening=sin(.77*y+tm*1.11+cos(.34*pos.x));
                        float stripe=.5+.5*cos(1.29*y+3.3*softening+.017*pos.x);
                        float beam=soft(float2((pos.x-firePosition.x)-scribble,.09*y),23.)*(.43+.34*softening)*(.25+.73*stripe*stripe);
                        float2 pond=(pos-float2(927,598))*float2(1,5.77);
                        float dist=length(pond);
                        float spark=pow(saturate(cos(dist*.16-tm*3.33+.86*sin(tm*.8)+.47*sin(phase))),8.);
                        spark*=.48+.37*sin(.17*y+.063*pos.x+tm*.66);
                        col+=float3(.267,.36,.54)*.265*fade*exp2(-.011*dist)*spark;
                        col+=fire*intensity*.43*fade*beam;
                    }
                    float2 sphere=(pos-float2(1057,158))/float2(43,44);
                    if(dot(sphere,sphere)<1.59 && pos.y<171)
                    {
                        // A point of sunset follows the brass azimuth ring.
                        float a=3.14+(.5+.5*sin(.65*tm))*3.14;
                        float2 orbit=float2(cos(a),sin(a));
                        float3 light=float3(1,.656,.242);
                        col+=light*(.32+.22*arrival(tm))*soft(sphere-orbit,.163);
                        col+=light*.086*exp2(-78*abs(length(sphere)-1));
                    }
                }else{
                   float2 v=px-float2(1117.,769.);
                   float d=length(v*float2(1.,5.4));
                   float cut=smoothstep(901.,986.,px.x+.42*(px.y-769.))*smoothstep(714.,748.,px.y+(px.x-1152.)*.13);
                   float w=sin(d*.091-tm*2.31);
                   float ring=pow(max(w,0.),20.)*(1.-smoothstep(90.,373.,d));
                   float echo=pow(max(0.,cos(d*.035-tm*1.12)),145.)*max(0.,1.-d/415.);
                   col+=fire*cut*((ring*.56+echo*.36)*(.8+.2*cos(.03*px.x+tm))+.17*soft(v*float2(.63,1.8),166.))*(1.+pulse);
                   col+=float3(1.,.64,.25)*(.55+.23*sin(tm*2.6))*soft(v*float2(.4,1.),17.);
                   if(v.y>0.){
                     float swirl=sin(.39*px.y-tm*.94+sin(px.y*.236))+sin(.12*px.y+tm*2.13);
                     float scatter=sin(.86*px.y+tm+.48*swirl);
                     float streak=soft(float2(v.x*4.75+27.*swirl, v.y*.57),68.);
                     col+=fire*streak*(.41+.33*scatter);
                     col+=float3(.42,.18,.045)*exp(-abs(v.x*.043+swirl*.44)-v.y*.009)*(.6+.4*cos(v.y*1.4+tm));
                   }
                }
                col+=float3(.54,.52,1.)*(.069+.032*sin(.73*tm))*soft(px-float2(909,70),82.);
                return float4(col,1.);
            }

            static const float2 lakeLids[11]={
                float2(406,406),float2(392,416),float2(372,421),float2(351,419),float2(330,414),
                float2(311,405),float2(295,394),float2(285,379),float2(281,361),float2(289,338),float2(316,316)
            };
            static const float2 wellLids[11]={
                float2(493,493),float2(481,512),float2(462,525),float2(443,523),float2(422,516),
                float2(402,502),float2(383,482),float2(366,460),float2(353,441),float2(340,418),float2(331,331)
            };
            float2 lidAt(int i){return well?wellLids[i]:lakeLids[i];}
            float2 edge(float x)
            {
                float k=clamp(x*10,0,9.999);
                int i=(int)floor(k);
                float a=frac(k);
                float2 p=lidAt(max(i-1,0)),q=lidAt(i),r=lidAt(i+1),s=lidAt(min(i+2,10));
                return q+.5*a*((r-p)+a*(2*p-5*q+4*r-s+a*(3*(q-r)+s-p)));
            }
            float4 bagInk(float2 st){return tex2D(_Bag,float2(st.x,1-st.y));}
            float4 leather(float2 st)
            {
                float2 size=sizeOfBag(),gaze=_Face.xy;
                float2 base=well?float2(494,462):float2(545.5,336);
                float3 limits=well?float3(348,640,51):float3(384,707,61);
                float lid=_Face.z,look=_Face.w;
                float gleam=.36+sin(tm*3.7)*.08+pulse*.74,accent=fmod(tm*.62,5.)-1.25;
               float2 p=st*size;
               float4 ink=bagInk(st);
               if(ink.a<.012)return 0;
               float x=(p.x-limits.x)/(limits.y-limits.x);
               if(x>0.&&x<1.){
                 float2 cut=edge(x);
                 float from=p.y-cut.x,to=cut.y-p.y;
                 if(min(from,to)>-2.){
                   float gap=cut.y-cut.x;
                   float top=from-lid*gap*.685;
                   float bottom=to-lid*gap*.315;
                   float2 v=(p-gaze)/limits.z;
                   v.x*=.96+.045*abs(gaze.x-base.x)/limits.z;
                   v.y*=1.07;
                   float radius=length(v);
                   float spread=length(float2((x-.51)*1.84,(p.y-(cut.y+cut.x)*.5)*.0052));
                   float3 white=lerp(float3(1.,.918,.784),float3(.624,.304,.168),smoothstep(.16,.942,spread));
                   white+=.014*sin(.35*p.y+.032*p.x)*sin(.26*p.x+.13*p.y);
                   float4 eye=readMap(_Iris,float2(-v.x,-v.y)*.5+.5);
                   eye.rgb*=float3(1.23,1.,.84)+.315*smoothstep(-.15,.86,v.y);
                   eye.rgb+=float3(.18,.105,.018)*max(0.,v.y)*smoothstep(.25,.63,radius);
                   eye.rgb*=1.-.53*smoothstep(.83,1.,radius);
                   float3 sclera=lerp(white,eye.rgb,1.-smoothstep(.96,1.,radius));
                   sclera*=max(.1,1.-.857*exp(-max(0.,top)/26.)-.295*exp(-max(bottom,0.)/11.));
                   sclera*=.44+.56*smoothstep(-1.,4.3,min(top,bottom));
                   float2 shine=v-float2(-.296+.04*look,-.133);
                   float highlight=exp(-dot(shine,shine)*48.)+.48*exp(-2.35*dot(shine,shine));
                   sclera+=float3(.52,.54,.69)*highlight*(.28+gleam*.28);
                   sclera+=float3(.91,.932,1.)*(1.-smoothstep(.021,.046,length(v-float2(-.13,-.20))));
                   float reflected=length(float2((shine.x+.31)*.44,shine.y+.34*shine.x));
                   sclera+=float3(.68,.72,.905)*(1.-smoothstep(.022,.094,reflected))*.59*smoothstep(6.,35.,top);
                   if(!well)
                   {
                       float2 shimmer=v-float2(.507+.086*sin(tm*2.18),-.11);
                       sclera+=float3(.95,.52,.18)*lamplight()*exp2(-dot(shimmer,shimmer)*43)*smoothstep(4.,19.,top);
                       sclera+=float3(.16,.101,.045)*arrival(tm)*smoothstep(.2,.68,v.y);
                   }
                   float nearEdge=min(top,bottom);
                   if(nearEdge<1.7){
                     float face=top<bottom ? cut.x-min(27.,6.+abs(top)*.355) : cut.y+min(16.,5.+abs(bottom)*.31);
                     float3 leather=bagInk(float2(st.x,face/size.y)).rgb;
                     leather=lerp(leather,float3(.31,.119,.055),.36);
                     leather*=.64+.43*smoothstep(-1.,21.,-nearEdge);
                     leather+=float3(.17,.074,.047)*exp(-abs(nearEdge+10.)*.21);
                     leather=lerp(float3(.125,.033,.022),leather,smoothstep(0.,4.,-nearEdge));
                     sclera=lerp(leather,sclera,smoothstep(-.6,1.6,nearEdge));
                   }
                   ink.rgb=lerp(ink.rgb,sclera,smoothstep(-1.9,1.6,min(from,to)));
                 }
               }
               float lit=smoothstep(.35,.98,st.y);
               ink.rgb*=lerp(float3(.934,.94,.962),float3(.749,.761,.825),lit);
               ink.rgb+=float3(.017,.022,.041)*smoothstep(.15,.71,st.y)*(.5+.47*look);
               ink.rgb+=float3(.098,.035,.006)*gleam*max(.0,st.x-.23);
               if(!well)
               {
                   float rim=smoothstep(.683,.95,st.x)*smoothstep(.19,.56,ink.r);
                   float light=lamplight()+.12*sin(tm*2.18+.15)-.54;
                   ink.rgb+=float3(.49,.198,.044)*light*rim;
                   ink.rgb+=float3(.069,.043,.017)*arrival(tm)*smoothstep(.31,.68,ink.r);
               }
               float metal=smoothstep(.12,.39,ink.g-ink.b)*smoothstep(.56,.92,ink.r);
               ink.rgb+=float3(.55,.51,.29)*metal*exp(-90.*abs(st.x+st.y*.26-accent));
               return ink;
            }
            float4 ribbon(float2 st)
            {
                float u=st.x,v=st.y;
                float2 silkUV=float2(.982-.978*u,.5+.394*(.5-v));
                float4 cloth=tex2Dlod(_Silk,float4(silkUV,0,1.48));
                #ifndef UNITY_COLORSPACE_GAMMA
                    cloth.rgb=LinearToGammaSpace(cloth.rgb);
                #endif
                float fold=sin(9.9*u-tm*.95+.19)+.29*cos(15.2*u-tm*1.42);
                float glow=pow(saturate(.52+.43*cos(u*19.4-tm*1.6-2*v)),3.);
                float curl=sin(10.7*v+fold*2.1+1.33*sin(13*u-tm*1.45));
                float light=.865+.089*fold+.13*curl+.12*glow;
                cloth.rgb*=lerp(float3(1.11,.921,.824),float3(.919,.94,1.066),u*u)*light;
                cloth.rgb+=float3(.37,.225,.125)*pow(saturate(curl),6.)*(.61+.24*fold);
                cloth.rgb+=float3(.34,.231,.162)*exp2(-abs(v-.868)*27);
                cloth.rgb+=float3(.312,.308,.277)*exp2(-abs(v-.132)*25);
                cloth.rgb+=float3(.19,.14,.082)*glow*(.72+.49*arrival(tm));
                cloth.a*=1.-smoothstep(.78,1.,u)*.49;
                return cloth;
            }
            float4 stamp(float2 st)
            {
                if(dot(st-.5,st-.5)>.25)return 0;
                float2 p=st*2.-1.;
                float d=length(p),theta=atan2(p.y,p.x);
                float sunlight=sin(theta+tm*.93)+.41*cos(theta*2.+tm);
                float rim=smoothstep(.845,.87,d);
                float v=.68+.12*sunlight+.075*cos(d*59.)*smoothstep(.63,.85,d);
                v=lerp(v,.735+.28*sunlight+.135*cos(d*107.),rim);
                v-=.28*exp(-abs(d-.815)*95.);
                v+=.19*smoothstep(.95,1.,d)+.12*pow(max(0.,cos(theta*64.)),2.)*exp(-abs(d-.87)*53.);
                float4 a=readMap(_Stamp,float2(st.x,1.-st.y));
                float3 c=lerp(float3(.26,.077,.022),float3(1.245,.882,.354),v);
                c=lerp(c,float3(1.02,.604,.235)*(.372+1.16*a.g),a.a*.93);
                c+=float3(.26,.213,.132)*pow(max(0.,cos(2.1*p.x+tm*1.43)),9.);
                return float4(c,1.);
            }
            float4 medal(float2 uv)
            {
                // The shared 1254px charm sheet has no mip chain. Filter just the small compass.
                float2 pos=uv*float2(.25,1./3)+float2(.75,0);
                float2 dx=ddx(pos)*.31,dy=ddy(pos)*.31;
                float4 c=0;
                [unroll] for(int y=-1;y<=1;y++)
                    [unroll] for(int x=-1;x<=1;x++)
                        c+=tex2D(_Medal,pos+x*dx+y*dy);
                c*=1./9;
                #ifndef UNITY_COLORSPACE_GAMMA
                c.rgb=LinearToGammaSpace(c.rgb);
                #endif
                c.rgb*=.92;
                return c;
            }
            float4 shadeDetails(Output i)
            {
                int k=i.part;
                float2 st=i.uv,uv=float2(st.x,1-st.y);
                if(k==1)
                {
                    float2 v=(st-.5)*2;
                    float2 hard=(v-float2(.02,.145))*float2(1.44,2.91);
                    float shadow=1-smoothstep(.02,1.,dot(v,v)*(1-.091*_Bounce.x));
                    float core=1-smoothstep(.54,1.,dot(hard,hard)*(1-.13*_Bounce.x));
                    return float4(.039,.012,.019,1-(1-shadow*.83)*(1-core*.76));
                }
                [branch] if(k==2)return leather(st);
                if(k<=5)
                {
                    float4 c=k==3?medal(uv):
                        k==4?readMap(_Tassel,uv):readMap(_Key,uv);
                    c.rgb*=float3(1.155,1.027,.973);
                    c.rgb+=float3(.145,.083,.036)*i.light*smoothstep(.36,.95,c.r);
                    return c;
                }
                if(k==10)return ribbon(st);
                if(k<=14)
                {
                    float a=saturate(sin(UNITY_PI*st.x));
                    return float4(float3(1,.82,.618)+.06*sin(st.x*9),(.37-.025*(k-10))*pow(a,.67)*smoothstep(.46,.83,st.x)*exp2(-11*(st.y-.5)*(st.y-.5)));
                }
                if(k==15)
                {
                    float4 c=tex2D(_Sheet,float2(st.x*.5,.9975-st.y*.5));
                    c.rgb*=lerp(float3(1.06,.965,.931),float3(.67,.58,.53),st.y*st.y);
                    return c;
                }
                if(k==21)
                {
                    float lambert=.52+.45*cos(st.x*TAU+tm);
                    float ridges=sin(st.x*816.8)*(1-smoothstep(1.6,5.,fwidth(st.x)*816.8));
                    float gild=lambert*.77+.12*ridges+.2*pow(saturate(1-sin(st.y*UNITY_PI)),5.);
                    return float4(lerp(float3(.55,.198,.04),float3(1.45,1.025,.52),gild),1);
                }
                if(k==22)return stamp(st);
                if(k==20||k==23)
                {
                    float2 v=2*st-1;
                    float r=dot(v,v);
                    if(k==20)return float4(1,.51,.094,(.51+.09*sin(2.35*tm)+.34*pulse)*(exp(-4*r)*.58+exp(-34*r)*.6));
                    float gleam=.26+.76*pow(saturate(sin(2.63*tm)),6)+.86*pulse;
                    float light=exp(-7*r)*.18+exp(-65*r)+pow(saturate(1-sqrt(r)),2)*exp(-33*min(abs(v.x),abs(v.y)));
                    return float4(1,.97,.78,saturate(gleam*light));
                }
                float4 leaf=tex2D(_Sheet,uv*.5+float2((k&1)==1?.5:0,0));
                leaf.rgb*=float3(.773,.568,.461)+.19*i.light;
                leaf.rgb+=float3(.021,.027,.06)*(1-i.light);
                leaf.a*=.96;
                return leaf;
            }
            float4 frag(Output i):SV_Target
            {
                float4 c=0;
                [branch] if(i.part==0)c=landscape(i.uv);
                else if(i.part==83)
                {
                    float ping=pow(saturate(cos(1.28*tm-.14)),35.);
                    float shine=.74*ping+.81*arrival(tm-.61)+.5*pulse;
                    c=float4(1,.918,.66,saturate(shine*flare(i.uv*2-1)));
                }
                else if(i.part>=80)c=lanternInk(i.uv,i.part);
                else if(i.part>=40)c=twilightInk(i.uv,i.part,i.light,tm);
                else c=shadeDetails(i);
                #ifndef UNITY_COLORSPACE_GAMMA
                c.rgb=GammaToLinearSpace(saturate(c.rgb));
                #endif
                return saturate(c);
            }
            ENDCG
        }
    }
}
