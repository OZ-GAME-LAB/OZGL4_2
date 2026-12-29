Shader "GameLab/UI/LivingBackdrop"
{
    Properties
    {
        _MainTex ("Illustration", 2D) = "black" {}
        _Leaves ("Leaf atlas", 2D) = "white" {}
        _Clean ("Background behind the animated parts", 2D) = "black" {}
        _Actor ("Actor", 2D) = "black" {}
        _Objects ("Equipment", 2D) = "black" {}
        _Cloth ("Fabric", 2D) = "black" {}
        _Canopy ("Near foliage", 2D) = "black" {}
        _SkyLayer ("Sky", 2D) = "black" {}
        _Accent ("Fine details", 2D) = "black" {}
        _Steel ("Adventurer sword", 2D) = "black" {}
        [KeywordEnum(Crossroads, Astrolabe, MoonPool, Waiting)] _Scene ("Scene", Float) = 0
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
            #pragma shader_feature_local _SCENE_CROSSROADS _SCENE_ASTROLABE _SCENE_MOONPOOL _SCENE_WAITING
            #include "UnityCG.cginc"

            sampler2D _MainTex, _Leaves;
            sampler2D _Clean, _Actor, _Objects, _Cloth, _Canopy, _SkyLayer, _Accent, _Steel;
            float4 _Motion, _Look, _Action;
            #define tm (_Motion.x)
            #define focus (_Motion.y)
            #define pulse (_Motion.z)
            #define blink (_Motion.w)
            #define TAU 6.283185307
            static const float2 sizeOfArt = float2(1672, 941);
            static const float3 honey = float3(1,.51,.133);
            static const float3 ice = float3(.165,.595,1);

            struct Layer
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 at : TEXCOORD1;
                float4 light : TEXCOORD2;
                nointerpolation int part : TEXCOORD3;
            };

            float3 art(float2 p)
            {
                return tex2Dlod(_MainTex,float4(p.x/1672.,1.-p.y/941.,0,0)).rgb;
            }
            // Native image coordinates are measured from the top left. Alpha cutouts use
            // explicit mip levels so they stay stable when fine detail falls between pixels.
            float4 samplePage(sampler2D page,float2 uv,float level)
            {
                return tex2Dlod(page,float4(uv.x,1-uv.y,0,level));
            }
            float3 cleanPlate(float2 p) {return samplePage(_Clean,p/sizeOfArt,0).rgb;}
            float2 rot(float2 v,float angle)
            {
                float s,c;
                sincos(angle,s,c);
                return float2(c*v.x-s*v.y,s*v.x+c*v.y);
            }
            float bell(float x) {return exp2(-x*x);}
            float soft(float2 p,float2 width) {p/=width;return exp2(-dot(p,p));}
            float band(float v,float a,float b,float c,float d){return smoothstep(a,b,v)*(1-smoothstep(c,d,v));}
            float feather(float2 v)
            {
                float2 s = smoothstep(0,.105,min(v,1-v));
                return s.x*s.y;
            }
            float flicker(float phase)
            {
                return .78+.097*sin(tm*6.23+phase)+.083*sin(tm*9.74-phase)+.062*sin(tm*16.32+phase*3)
                       +.033*sin(tm*22.43+phase);
            }
            float star(float2 v)
            {
                float2 q = abs(v);
                float r=length(q);
                return exp2(-r*r*96)+.27*exp2(-r*r*10)+.88*exp2(-min(q.x,q.y)*86)*saturate(1-r);
            }
            float4 glint(float2 uv,float3 tint,float glow,float angle)
            {
                return float4(tint,saturate(glow*star(rot(uv*2-1,angle))));
            }

            // x/y are the wick, z is the radius of the reflected light, w the flame height.
            float4 lightSource(float2 st,float4 lamp,int k)
            {
                float2 q=(st*2-1)*lamp.z;
                float f=flicker(k*3.7);
                float r2=dot(q,q)/(lamp.z*lamp.z);
                float a=(.118*exp2(-7*r2)+.29*exp2(-77*r2))*f;
                float3 tint=honey;
                if(lamp.w>0)
                {
                    float h=-q.y/lamp.w;
                    float u=saturate(h);
                    float x=q.x/lamp.w-u*u*(.15*sin(7.9*tm+k)+.085*sin(14*tm-1.6*k));
                    float w=max(.012,(1.07-u)*(.14+.067*sin(tm*6.8+k+u*5)));
                    float flame=bell(x/w)*band(h,-.2,.02,.52*f,1.24*f+.1);
                    a+=flame*.92;
                    tint=lerp(float3(1,.243,.036),float3(1,.97,.66),.89*flame+.54*exp2(-75*r2));
                }
                else if(lamp.w<0)
                {
                    tint=float3(.52,.37,1);
                    a*=.74+.25*sin(tm*2.65+k);
                }
                return float4(tint,saturate(a));
            }

            #if defined(_SCENE_CROSSROADS) || (!defined(_SCENE_ASTROLABE) && !defined(_SCENE_MOONPOOL))
                #include "LeatherEye.cginc"
            #endif
            #if defined(_SCENE_CROSSROADS)
                #include "Crossroads.cginc"
            #elif defined(_SCENE_ASTROLABE)
                #include "Astrolabe.cginc"
            #elif defined(_SCENE_MOONPOOL)
                #include "MoonPool.cginc"
            #else
                #include "Waiting.cginc"
            #endif

            // Dust and fireflies occupy different focal planes. Each plane has its own travel time.
            float2 mote(float index,float2 uv,out float4 light)
            {
                float a=frac(index*.618034+.29),b=frac(index*.427129+.17);
                float age=frac(.442*index+tm/(4.8+6.9*b));
                float nearPlane=frac(index*.7579);
                float drift=sin(tm*(.69+a*.83)+index*2.8);
                float diameter=4.6+12.2*nearPlane*nearPlane;
                float strength=(.52+.42*sin(tm*(1.06+1.21*b)+index))*band(age,0,.22,.71,1);
                float3 tint=float3(1,.79,.365);
                float2 p;
                #if defined(_SCENE_CROSSROADS)
                    p=float2(116+a*680+89*age+36*drift,117+b*477-age*100+21*cos(index+tm));
                    if(index<11)
                    {
                        float v=frac(a+tm/(1.64+b*1.42));
                        p=float2(1518+32*(b-.5)+v*(14*drift-29),235-v*(87+36*b));
                        strength=band(v,0,.085,.64,1);
                        diameter*=.7;
                        tint=float3(1,.395,.07);
                    }
                #elif defined(_SCENE_ASTROLABE)
                    p=float2(535+(a-.5)*221+drift*20,576-413*age+39*b);
                    tint=lerp(float3(.34,.81,1),float3(1,.75,.32),step(.74,b));
                    strength*=.84+pulse;
                    diameter*=.76;
                #elif defined(_SCENE_MOONPOOL)
                    p=float2(112+1420*a+39*drift,244+b*524-age*110+29*cos(tm+index));
                    if(index<18)
                    {
                        p=float2(649+827*a+16*drift,615-145*age+22*b);
                        tint=float3(.19,1,.911);
                    }
                    strength*=.68;
                #else
                    p=float2(652+254*a+26*drift-90*age,64+b*312+192*age);
                    if(index<10)p=float2(655+718*a+52*age+28*drift,744+b*162-age*87);
                    tint=float3(1,.76,.42);
                    strength*=.65;
                    diameter*=.87;
                #endif
                light=float4(tint,strength);
                return p+(uv-.5)*diameter;
            }

            Layer vert(float3 vertex : POSITION)
            {
                Layer o;
                int k=(int)vertex.z;
                o.uv=vertex.xy;
                o.part=k;
                o.light=0;
                float2 p;
                if(k==0)p=o.uv*sizeOfArt;
                else if(k>=100 && k<200)p=mote(k-100,o.uv,o.light);
                else if(k>=40 && k<60)
                {
                    o.light=lampAt(k);
                    p=o.light.xy+(2*o.uv-1)*o.light.z;
                }
                else p=place(k,o.uv,o.light);
                o.at=p;
                o.position=float4(p.x/836.-1.,1.-p.y/470.5,0,1);
                #if UNITY_UV_STARTS_AT_TOP
                o.position.y=-o.position.y;
                #endif
                return o;
            }

            float4 frag(Layer i) : SV_Target
            {
                int k=i.part;
                [branch] if(k==0)return float4(landscape(i.at),1);
                if(k>=100 && k<200)
                {
                    float2 q=i.uv*2-1;
                    float r=dot(q,q);
                    return float4(i.light.rgb,saturate(i.light.w*(.27*exp2(-5*r)+1.38*exp2(-59*r))));
                }
                if(k>=40 && k<60)return lightSource(i.uv,i.light,k);
                return saturate(detail(i));
            }
            ENDCG
        }
        // The canvas only contains the artwork. A quarter-size highlight pass keeps
        // light spill off text, HUD and controls. RGB only, leaving the coverage untouched.
        Pass
        {
            Blend Off
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment extract
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Scene;
            float3 lit(float2 uv)
            {
                float3 rgb=tex2D(_MainTex,uv).rgb;
                float value=.58*max(max(rgb.r,rgb.g),rgb.b)+.42*dot(rgb,float3(.22,.71,.07));
                return rgb*smoothstep(_Scene==0?.372:.242,.845,value);
            }
            float4 extract(v2f_img i):SV_Target
            {
                float2 a=_MainTex_TexelSize.xy,b=a*float2(1,-1);
                float3 c=lit(i.uv-a)+lit(i.uv+a)+lit(i.uv+b)+lit(i.uv-b);
                return float4(c*.25,1);
            }
            ENDCG
        }
        Pass
        {
            Blend Off
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment scatter
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 scatter(v2f_img i):SV_Target
            {
                float2 u=i.uv;
                float2 x=float2(_MainTex_TexelSize.x,0)*1.7;
                float2 y=float2(0,_MainTex_TexelSize.y)*1.7;
                float3 s=tex2D(_MainTex,u).rgb*.2;
                s+=.134*(tex2D(_MainTex,u+x).rgb+tex2D(_MainTex,u-x).rgb
                    +tex2D(_MainTex,u+y).rgb+tex2D(_MainTex,u-y).rgb);
                s+=.066*(tex2D(_MainTex,u+x+y).rgb+tex2D(_MainTex,u-x-y).rgb
                    +tex2D(_MainTex,u+x-y).rgb+tex2D(_MainTex,u-x+y).rgb);
                return float4(s,1);
            }
            ENDCG
        }
        Pass
        {
            ColorMask RGB
            Blend OneMinusDstColor One
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment halo
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Scene;
            float4 halo(v2f_img i):SV_Target
            {
                float2 u=i.uv;
                float2 a=_MainTex_TexelSize.xy*.97;
                float2 b=a*float2(1,-1);
                float3 s=tex2D(_MainTex,u).rgb*.424;
                s+=.144*(tex2D(_MainTex,u+a).rgb+tex2D(_MainTex,u-a).rgb
                   +tex2D(_MainTex,u+b).rgb+tex2D(_MainTex,u-b).rgb);
                float amount=(_Scene==1?.46:_Scene==2?.41:_Scene==3?.30:.263);
                return float4(s*amount,0);
            }
            ENDCG
        }
    }
}
