Shader "GameLab/UI/DiceInlay"
{
    Properties
    {
        _MainTex("Enamel",2D)="white"{}
        _NormalTex("Engraving",2D)="bump"{}
        _SurfaceTex("Metal",2D)="white"{}
    }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma editor_sync_compilation
            #include "UnityCG.cginc"
            sampler2D _MainTex,_NormalTex,_SurfaceTex;
            float _Flying;
            float4x4 _Pose;
            float4 _Beat;      // side, rolled value, angular progress, tension
            float4 _LightPass; // grade, sweep time, landing, impact
            float4 _Ends, _Bend;
            struct Vertex {
                float3 p:POSITION;
                float3 n:NORMAL;
                float4 t:TANGENT;
                float2 uv:TEXCOORD0;
            };
            struct Pixel {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float3 n:TEXCOORD1;
                float4 t:TEXCOORD2;
                float3 screenAndCap:TEXCOORD3;
            };

            Pixel vert(Vertex i)
            {
                Pixel o;
                float3 p=mul(_Pose,float4(i.p,1)).xyz;
                o.n=normalize(mul((float3x3)_Pose,i.n));
                o.t=float4(normalize(mul((float3x3)_Pose,i.t.xyz)),i.t.w);
                if(_Beat.x==0){
                    // Only the five links use row four of the model atlas.
                    float along=i.p.x/.50+.5;
                    float2 a=lerp(_Ends.xy,_Ends.zw,along);
                    p.xy=float2(.50*a.x,a.y+.56*i.p.y-4*along*(1-along)*_Bend.x);
                    p.z=.16+i.p.z;
                    if(i.uv.y<.75)p.x=4;
                    o.n=i.n;
                    o.t=i.t;
                }
                o.uv=i.uv;
                // The single-pip eyelet reuses the stud texels. Exclude its vertices
                // by distance from the face axis, independently of rotation or scale.
                float3 local=abs(i.p);
                float major=max(max(local.x,local.y),local.z);
                o.screenAndCap=float3(p.xy,step(1.36*major*major,dot(local,local)));
                o.pos=float4(p.x*(1+_Flying),p.y*2,.5+.52*p.z,1);
                #if UNITY_UV_STARTS_AT_TOP
                    o.pos.y=-o.pos.y;
                #endif
                #if UNITY_REVERSED_Z
                    o.pos.z=1-o.pos.z;
                #elif defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
                    o.pos.z=2*o.pos.z-1;
                #endif
                return o;
            }

            float sq(float x){return x*x;}
            float bell(float x,float k){return exp2(-sq(x*k));}

            // Local coordinates on the carved face. The same six arrangements drive both dice.
            float2 pipPosition(float2 p,float dots)
            {
                if(dots<1.5)return 0;
                float2 q=sign(p+1e-6)*.425;
                if(dots>5.5)return float2(q.x*(.396/.425),abs(p.y)<.232 ? 0 : q.y*(.464/.425));
                if(dots<3.5)q=(p.x>p.y?1:-1)*float2(.425,-.425);
                if((dots==3 || dots==5) && dot(p,p)<dot(p-q,p-q))return 0;
                return q;
            }

            half4 frag(Pixel i):SV_Target
            {
                float3 base=tex2D(_MainTex,i.uv).rgb;
                float2 metal=tex2D(_SurfaceTex,i.uv).gb;
                float3 map=tex2D(_NormalTex,i.uv).xyz*2-1;
                float3 N=normalize(i.n+.76*(map.x*i.t.xyz+map.y*cross(i.n,i.t.xyz)*i.t.w));
                float3 L=normalize(float3(-.56,.92,-.88));
                float3 V=float3(0,0,-1);
                float3 H=normalize(V+L);
                const float3 gilt=float3(1,.54,.14);
                const float3 pearl=float3(1,.90,.69);
                float key=saturate(dot(N,L));
                float edge=1-saturate(-N.z);
                float angle=_LightPass.y;
                float tier=_LightPass.x/3;
                float royal=step(.93,tier);
                float3 rankLight=tier<.2 ? float3(.69,.276,.148) :
                    tier<.5 ? float3(.47,.714,.98) : tier<.89 ? float3(.623,.285,.973) : float3(1.,.535,.086);
                float3 patina=lerp(float3(.79,.48,.22),float3(1.,.69,.26),tier*.56);
                float3 warmLight=lerp(patina,pearl,.46);
                float3 edgeLight=lerp(patina,float3(1,.974,.883),.68);
                float beat=_LightPass.z*.64+_LightPass.w;
                float gleam=pow(saturate(dot(N,H)),64);
                float bounce=pow(saturate(dot(N,normalize(float3(.58,-.28,-1)))),34);
                float gilded=smoothstep(.32,.83,metal.y);
                float relief=dot(base,float3(.32,.58,.10));
                float occlusion=smoothstep(.029,.36,relief);
                float3 col=base*(float3(.242,.212,.204)+key*float3(.99,.961,.91));
                // When both dice sit down, carry one reflection across the actual links.
                if(_Beat.x==0){
                    float along=saturate(.5+2.1*i.screenAndCap.x);
                    float trail=angle-.34-.29*along;
                    float pulse=bell(trail,17)+.24*bell(trail-.058,13);
                    float sheen=key*.42+gleam*.89+bounce*.26;
                    col=patina*(relief*(.55+key*.97)+.011);
                    col+=warmLight*sheen*(.13+.64*occlusion);
                    col+=edgeLight*pulse*_Bend.y*royal*(.49+key+.39*occlusion);
                    return half4(col,1);
                }

                float2 tile=floor(i.uv*4);
                float face=tile.y*4+tile.x;
                float dots=face-6*step(6,face)+1;
                float2 p=(frac(i.uv*4)-.5)*(512./242.);
                float2 pin=pipPosition(p,dots);
                float2 q=(p-pin)/(dots==1?.192:(dots==6?.135:.151));
                float r=length(q);
                float front=(1-step(.1,abs(dots-_Beat.y)))*smoothstep(.62,.93,-i.n.z);
                float on=front*smoothstep(.73,1.,_Beat.z);
                float red=step(_Beat.x,0);
                float border=max(abs(p.x),abs(p.y));
                float cap=min(abs(p.x),abs(p.y));
                float plate=1-smoothstep(.66,.785,border);
                float glass=1-smoothstep(.89,1.014,r);
                float goldMask=max(gilded,smoothstep(.906,.975,border));

                // Bright windows and a dark band reflected in the bevels. The engraved
                // valleys keep their texture even when the light reaches the corners.
                float focus=max(_Bend.y,max(_Bend.z,_Flying));
                float active=(.25+.75*focus)*(.24+.76*tier);
                float travel=angle-.487-.441*i.screenAndCap.x+.184*i.screenAndCap.y;
                float gleamPass=bell(travel-.008*map.y,33);
                float sweep=bell(travel,9);
                float3 R=reflect(-V,N);
                float groove=saturate(1.75*(relief-.045));
                float cutDepth=lerp(.27,1.,occlusion);
                float slope=R.x+.34*R.y-.29*p.x+.17*p.y;
                float windowA=bell(slope+.46,5.4);
                float windowB=bell(slope-.81,7.7);
                float source=windowA*.22+windowB*.34+.88*gleam+.235*bounce;
                float3 finish=lerp(float3(.81,.486,.221),float3(1.11,.725,.304),.16+.53*tier);
                float rolloff=saturate(.46+.31*p.y-.114*p.x+.09*R.y);
                float deep=relief*(.17+key*(.55+.56*rolloff))*cutDepth;
                float3 mount=finish*deep;
                mount+=patina*(.009+.029*tier+.091*edge*edge)*(.35+.65*occlusion);
                mount+=warmLight*(source+.095*beat+.068*_Beat.w)*(.06+groove*.83);
                float borderRail=bell(border-.746,40)+.73*bell(border-.917,46);
                float rail=borderRail*(1-smoothstep(.47,.71,cap));
                float2 capPos=abs(p)-float2(.727,.743);
                float capJewel=bell(length(capPos),7.2);
                float ledge=on*active*(gleamPass*1.02+sweep*.278);
                float facets=saturate(.057+groove*.63+.76*length(map.xy));
                mount+=edgeLight*ledge*facets*(.72+capJewel*.84);
                mount+=patina*rail*(.063+.122*tier+.6*ledge)*cutDepth;
                // Dark lacquer and old ivory under the polished metal.
                float rippling=saturate(.59-.22*p.y+.18*p.x+.08*map.y);
                float3 lacquer=col*lerp(float3(.94,.976,1.02),float3(1.085,.765,.863),red);
                lacquer+=red*float3(.137,.002,.008)*sq(rippling)*(.32+on*.47*tier);
                lacquer*=lerp(.81+.16*tier,.994,rippling);
                lacquer+=pearl*on*active*(.042*sweep+.079*gleamPass)*plate;
                lacquer+=warmLight*(.025*beat+.045*gleam+.023*bounce)*plate;
                col=lerp(lacquer,mount,goldMask);
                col*=lerp(1,.61+.39*front,plate);
                float crossTime=.49+.225*_Beat.x+.061*p.x-.089*p.y;
                float trace=bell(angle-crossTime,12);
                float reliefEdge=bell(border-.83,12)*goldMask*cutDepth;
                col+=on*patina*reliefEdge*(.043+.05*tier+.51*active*trace);
                col+=on*edgeLight*capJewel*facets*(.033+.16*tier+.83*trace*active);

                // Each raised stud sits at (+/- .759, +/- .759) on the die atlas.
                // Illuminate the rosette from the centre without tinting the pips or the slot.
                float2 stud=abs(p)-.759;
                float dist2=dot(stud,stud);
                float dist=sqrt(dist2);
                float reveal=(1-step(.1,abs(dots-_Beat.y)))*smoothstep(.73,1.,_Beat.z);
                float litCap=i.screenAndCap.z*reveal*tier*(.26+.32*tier)*(1-smoothstep(.198,.31,dist));
                if(litCap>0){
                    float petal=1-8*sq(stud.x*stud.y/max(.00001,dist2));
                    float filigree=bell(dist-.167-.035*petal,44.);
                    float lamp=bell(dist,10.8);
                    float bloom=bell(dist,5.5)*cutDepth;
                    float passing=bell(angle-.504-.221*_Beat.x-.124*p.x+.071*p.y,11.6);
                    float pulse=passing*(.28+.72*focus)+beat*.23;
                    float facet=bell(stud.x+.32*stud.y,35)*bell(stud.y,6.3);
                    float3 castLight=lerp(rankLight,edgeLight,.08);
                    float3 shine=castLight*(lamp*1.12+filigree*.24)+rankLight*bloom*.72;
                    shine+=edgeLight*(.17*lamp+(lamp*.86+facet*.79)*pulse);
                    col+=litCap*shine*(1-.86*saturate(col));
                }

                // Cabochons have a shaded outer seat, a fine bezel and a lower caustic.
                // Keep a readable centre rather than whitening the entire pip.
                float offsetTime=angle-.46-.39*i.screenAndCap.x-.103*pin.x+.079*pin.y;
                float blink=bell(offsetTime,12.6);
                float charge=on*(.02+.18*tier*tier+active*blink+.19*beat);
                float curve=saturate(1-dot(q,q));
                float2 glintPos=q-float2(-.27+.25*gleamPass,.345);
                float hotspot=bell(length(glintPos),4.55);
                float arc=bell(r-.677,6.1)*saturate(-q.y+.038);
                float shade=saturate(.42+.32*q.y-.28*q.x);
                float inner=smoothstep(.015,.41,curve);
                float3 honey=lerp(float3(.087,.036,.011),float3(.96,.775,.506),inner*(.53+.47*shade));
                honey+=pearl*(.069*curve+.64*arc+.24*charge*curve);
                float3 lapis=lerp(float3(.003,.006,.014),float3(.008,.048,.178),inner*(.28+.72*shade));
                lapis+=float3(.025,.375,.756)*(.399+.80*charge)*(arc+.106*curve);
                float3 seat=lerp(lapis,lerp(honey,honey*(.51+patina*.71),.44),red);
                seat+=pearl*(hotspot*(1.05+charge)+.11*blink*bell(q.x+.24*q.y,5.)*on*inner);
                seat*=(.42+.58*front)*(.83+.17*tier);
                col=lerp(col,seat,glass);
                col*=1-.53*bell(r-1.024,12.1);
                col+=warmLight*bell(r-1.167,11.6)*(.082+.29*shade+.249*charge);
                col+=on*bell(r-1.21,3.05)*patina*(.086*beat+.075*tier+.19*active*blink);
                // The gold reflection moves from ruby to ivory; there is no light
                // beyond the model silhouette and no repeated full-power flash at rest.
                float lag=angle-.487+.132*pin.y-.102*pin.x-.25*_Beat.x;
                float twinkle=bell(q.x+.27*q.y,6.4)*bell(q.y,.48)+bell(q.y-.27*q.x,6.4)*bell(q.x,.46);
                float crest=bell(lag,15)*royal*on*(.19+.81*focus);
                col+=crest*(pearl*twinkle*.95+gilt*bell(r-1.136,1.52)*.33);
                col+=on*patina*goldMask*bell(border-.94,35)*tier*(.061+ledge*.84);
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
