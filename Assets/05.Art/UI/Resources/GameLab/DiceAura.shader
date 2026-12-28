Shader "GameLab/UI/DiceAura"
{
    Properties { _MainTex("Field",2D)="black"{} _Shell("Dice",2D)="black"{} }
    SubShader
    {
        ZTest Always ZWrite Off Cull Off
        HLSLINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _Shell;
        float4 _MainTex_TexelSize;
        float4 _Cast;  // grade, sweep, settle or hit, spin
        float _Focus;

        // A soft body of light and a much tighter line follow the very same MSAA silhouette.
        // The chain contributes its own silhouette, without joining the two dice into a panel.
        float2 sampleField(float2 uv,bool horizontal)
        {
            float4 t=tex2D(_MainTex,uv);
            return horizontal ? t.aa : t.rg;
        }
        float2 pairField(float2 uv,float2 d,bool horizontal)
        {
            return sampleField(uv+d,horizontal)+sampleField(uv-d,horizontal);
        }
        float2 spread(float2 uv,bool horizontal)
        {
            float2 d=horizontal ? float2(_MainTex_TexelSize.x,0) : float2(0,abs(_MainTex_TexelSize.y));
            float2 v=float2(.16086,.05989)*sampleField(uv,horizontal);
            v+=float2(.26451,.11650)*pairField(uv,d*1.46,horizontal);
            v+=float2(.12120,.10428)*pairField(uv,d*3.41,horizontal);
            v+=float2(.02970,.08543)*pairField(uv,d*5.39,horizontal);
            v+=float2(.00388,.06406)*pairField(uv,d*7.45,horizontal);
            v+=float2(.00028,.07155)*pairField(uv,d*10.21,horizontal);
            v.y+=.02822*pairField(uv,d*14.54,horizontal).y;
            return saturate(v);
        }
        float4 horizontalPass(v2f_img i):SV_Target
        {
            return float4(spread(i.uv,true),0,1);
        }
        float bell(float v){return exp2(-v*v);}
        float4 lightPass(v2f_img i):SV_Target
        {
            float2 uv=i.uv;
            float4 shell=tex2D(_Shell,uv);
            float2 edge=spread(uv,false);
            // Preserve the glass, lacquer and engraved face all the way up to the rim.
            if(shell.a>.996 && edge.y>.991)return shell;
            float grade=_Cast.x;
            float t=grade/3;
            float2 border=min(uv,1-uv)*abs(_MainTex_TexelSize.zw);
            float taper=smoothstep(2.1,14.5,min(border.x,border.y));
            float3 tone=grade<.5 ? float3(.90,.184,.046) :
                        grade<1.5 ? float3(.165,.542,1) :
                        grade<2.5 ? float3(.495,.072,1) : float3(1,.433,.028);
            float3 inner=lerp(tone,float3(1,.953,.792),.28+.14*t);

            // One low wave follows the reflected highlight from the red die to the ivory die.
            // The sides catch up at the clasp. After it passes there is no idle flicker.
            float2 p=float2((uv.x-.5)*2,uv.y-.5);
            float time=_Cast.y;
            float stroke=bell((time-.50-.41*p.x+.18*p.y)*6.1);
            float flash=bell((time-.51-.42*p.x+.17*p.y)*16.4);
            float2 fromEye=float2(abs(p.x)-.476,p.y+.007);
            float atCorners=smoothstep(.21,.44,length(fromEye));
            float clasp=bell(p.x*6.2)*bell((p.y+.047)*12);
            float facet=.5+.5*sin(11.4*p.x+4.1*p.y+1.31*sin(19*p.y));
            float gate=.28+.72*_Focus;
            float surge=(stroke*.96+flash*.24)*gate;
            float bias=.61+atCorners*.32+.15*facet;
            float kindle=(.38+.98*t)*(.91+.15*t);
            float power=kindle*1.04*(1+surge+_Cast.z*.54)*(1-.54*_Cast.w);
            // Light the corner settings first, then carry the reflection across the links.
            float2 normal=fromEye*rsqrt(.0001+dot(fromEye,fromEye));
            float chamfer=2*abs(normal.x*normal.y);
            float corners=chamfer*chamfer;
            float spark=bell((time-.49-.39*p.x+.21*p.y+.036*normal.x)*10.2)*gate;
            float caustic=bell((edge.y-.24)*8.4);
            float arc=bell((normal.x-.38*normal.y+.28*sin(5.3*p.x)-.32)*5.6);
            float gold=t*(1-_Cast.w);
            float glint=gold*(.27*arc+.84*spark)*(.32+.68*corners);
            power*=.72+.33*corners+1.22*glint+clasp*.43;
            float haze=edge.y*.78*bias;
            float lip=edge.x*.42;
            float pool=power*taper*(haze+lip+clasp*edge.y*1.05*t);
            float a=1-exp2(-1.8*pool);
            float core=saturate(pow(edge.x,1.12)*.86+.31*flash*gate+.15*_Cast.z);
            float3 radiance=lerp(tone,inner,core);
            radiance=lerp(radiance,float3(1,.967,.796),saturate(.94*glint*caustic+.28*gold*flash*clasp*gate));
            // Translucent reflection only where the glass is facing away from the viewer.
            float grazing=saturate(.97-edge.y)*.30+saturate(.95-edge.x)*.67;
            float reflection=grazing*power*.73*(.74+.26*facet+.43*glint);
            float3 enamel=shell.rgb+lerp(tone,inner,.37)*reflection*(1-saturate(shell.rgb));
            float total=shell.a+(1-shell.a)*a;
            float3 result=lerp(enamel,radiance,(1-shell.a)*a/max(.00001,total));
            return float4(result,total);
        }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma editor_sync_compilation
            #pragma vertex vert_img
            #pragma fragment horizontalPass
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma editor_sync_compilation
            #pragma vertex vert_img
            #pragma fragment lightPass
            ENDHLSL
        }
    }
}
