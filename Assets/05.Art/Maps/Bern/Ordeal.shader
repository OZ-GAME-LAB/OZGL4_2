Shader "OZGL4/Knights/Bern/Ordeal"
{
    Properties
    {
        _Arsenal("Relics",Vector) = (0,1,1,1)
        _Trial("Oath",Vector) = (2,1,0,0)
        _Script("Strokes",Vector) = (1,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-121" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZTest LEqual ZWrite Off Cull Off Offset -4,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Sanctum.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Arsenal, _Trial, _Script;
            CBUFFER_END

            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            V Vert(float3 p:POSITION)
            {
                V o;
                o.pos = TransformObjectToHClip(p);
                o.uv = p.xz;
                return o;
            }

            void medal(float2 c, float radius, int arm, half intact,
                       inout float rim, inout float glyph, inout float faint, inout float shadow)
            {
                float r = length(c);
                float2 sym = float2(abs(c.x),abs(c.y));
                float edge = abs(r - radius);
                float points = abs(facet(sym-float2(radius,0))-.049);
                float scroll = max(abs(r-radius*.84), abs(sym.y-sym.x)-radius*.413);
                rim = min(rim, min(edge,min(scroll,points)));
                float d = crest(c/radius*.95, arm)*radius;
                glyph = min(glyph,lerp(1,d,intact));
                faint = min(faint,lerp(min(d,abs(sym.x+sym.y-.12)),1,intact));
                shadow = min(shadow, r-radius);
            }

            half4 Frag(V i):SV_Target
            {
                float2 p=i.uv;
                float2 q=float2(abs(p.x),p.y);
                float a=clamp(length(fwidth(p))*.422,.006,.036);
                float r=length(p);
                float angle=abs(atan2(p.x,p.y+.00001));
                float t=_Script.y;
                int count=(int)_Trial.x;
                float fade=smoothstep(.005,.207,_Script.x);
                float wake=1-smoothstep(.05,.453,_Script.x);
                float activity=saturate(.5+.5*sin(t*2.16));
                float dash=saturate(.5+.5*cos(12*r-3.36*t));
                float soft=min(1, _Trial.y*2.34);
                float openAngle=count==1?.373:count==2?.729:1.266;
                float around=max(abs(r-.983),max(openAngle-angle,angle-2.817));
                float twin=max(abs(r-1.055),max((openAngle+.063)-angle,angle-2.44));
                float hook=seg(q,float2(.21,-.895),float2(.115,-1.08));
                hook=min(hook,seg(q,float2(.115,-1.08),float2(.01,-1.18)));
                float turn=length(q-float2(.991,-.127));
                float rim=min(hook,min(around,twin));
                rim=min(rim,abs(turn-.053));
                rim=min(rim,max(abs(r-.911),max(1.752-angle,angle-2.103)));
                float ray=seg(q,float2(1.013,-.126),float2(1.291,-.134));
                rim=min(rim,ray);
                float glyph=9,faint=9,shade=2;
                // The player's sword and the leftmost crest must never occupy the same space.
                float forward = count == 4 ? 1.18 : count == 2 ? .915 : .782;
                float2 emblem=p-float2(0,forward);
                float2 front=float2(q.x,q.y-forward);
                float branch=seg(q,float2(.677,.745),float2(.785,.935));
                float lean=seg(q,float2(.785,.935),float2(count==1?.456:.777,forward+.998));
                rim=min(rim,min(branch,lean));
                if(count==4)
                {
                    [unroll] for(int j=0;j<4;j++)
                    {
                        float x=(j-1.5)*.752;
                        float2 pos=float2(x,1.411-.516*abs(x));
                        medal(emblem-pos,.335,j,_Arsenal[j],rim,glyph,faint,shade);
                    }
                }
                else if(count==2)
                {
                    medal(emblem-float2(-.447,1.248),.487,(int)_Arsenal.x,_Arsenal.w,rim,glyph,faint,shade);
                    medal(emblem-float2(.549,1.164),.391,(int)_Arsenal.y,_Arsenal.z,rim,glyph,faint,shade);
                    rim=min(rim,min(arc(emblem-float2(.089,1.153),.115),arc(emblem-float2(.06,1.261),.073)));
                }
                else
                {
                    medal(emblem-float2(0,1.324),.513,(int)_Arsenal.x,_Arsenal.w,rim,glyph,faint,shade);
                    rim=min(rim,seg(front,float2(.386,.932),float2(.51,1.011)));
                }
                float2 crown=front-float2(0, count==4?1.685:count==1?1.94:1.823);
                float tip=abs(facet(crown)-.066);
                float flares=seg(crown,float2(.075,.05),float2(.268,-.048));
                rim=min(rim,min(tip,flares));

                float pip=3,fill=3;
                if(_Trial.w>0 && count!=4)
                {
                    [unroll] for(int j=0;j<3;j++)
                    {
                        if(j>=_Trial.w)break;
                        float y=(j-(_Trial.w-1)*.5)*.231;
                        float jewel=facet(float2(q.x-1.128-.075*cos(y*7),q.y-.337-y));
                        pip=min(pip,abs(jewel-.059));
                        if(j<_Trial.z)fill=min(fill,jewel);
                    }
                }
                half3 silver=half3(.176,.479,.779);
                half3 hot=lerp(half3(.473,.89,1.328),half3(1.22,.635,.255),smoothstep(.51,.92,_Trial.y));
                half3 cool=half3(.133,1.012,.719);
                half3 accent=lerp(cool,hot,soft);
                half3 foil=lerp(half3(.122,.261,.502),silver,soft*.51+_Script.z*.287);
                float d=min(rim,pip);
                float structure=cut(d,.0071,a);
                float shape=cut(glyph,.0067,a);
                float broken=cut(faint,.006,a);
                float glow=exp(-abs(d)*25);
                float metallic=lerp(.84,1,noise2(p*61));
                float contrast=.16+_Script.z*.18+activity*.074+_Script.w*.067+wake*.31;
                half3 base=foil*(structure*(.61+contrast)+glow*contrast+dash*.044*glow);
                half3 bright=accent*(shape*(.829+contrast)+exp(-abs(glyph)*17)*.226)+
                    cool*cut(fill,.047,a)+silver*.161*broken;
                float plate=cut(shade,.014,.096);
                half3 colour=(base+bright)*metallic+plate*half3(.006,.013,.023);
                float opacity=saturate(.72*plate+.29*structure+.13*glow+.15*shape);
                return half4(colour,opacity)*fade;
            }
            ENDHLSL
        }
    }
}
