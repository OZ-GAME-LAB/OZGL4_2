Shader "OZGL4/Knights/Bern/Nocturne"
{
    Properties
    {
        [HDR] _Horizon("Fog",Color)=(.026,.075,.186,1)
        [HDR] _Crown("Zenith",Color)=(.0017,.005,.031,1)
        [HDR] _Frost("Moonlight",Color)=(.22,.504,1.01,1)
        _Bearing("Moon",Vector)=(.948,.286,-.14,.075)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Sanctum.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Horizon, _Crown, _Frost, _Bearing;
            CBUFFER_END

            struct Stars
            {
                float4 clipPos : SV_POSITION;
                float3 ray : TEXCOORD0;
            };

            Stars Vert(float3 vertex:POSITION)
            {
                Stars o;
                o.clipPos=TransformObjectToHClip(vertex);
                o.ray=vertex;
                return o;
            }

            float galaxy(float2 x,float density)
            {
                float2 id=floor(x);
                float light=hash2(id);
                float2 d=frac(x)-.18-.64*float2(hash2(id+27.53),hash2(id-.61));
                float r=dot(d,d);
                float attenuation=exp(-r*751)+.061*exp(-r*69);
                return attenuation*smoothstep(density,1,light)*(.56+.47*light);
            }

            float stratus(float2 p)
            {
                float cap=.54*noise2(p);
                p=mul(float2x2(1.77,-1.01,1.01,1.77),p)+11.25;
                cap+=.267*noise2(p);
                p=mul(float2x2(1.69,1.25,-1.25,1.69),p)+31.39;
                cap+=.134*noise2(p);
                return cap+.066*noise2(p*2.142+1.17);
            }

            half4 Frag(Stars i):SV_Target
            {
                float3 ray=normalize(i.ray);
                float altitude=saturate(ray.y);
                float3 bottom=lerp(_Horizon.rgb*.32,_Horizon.rgb,smoothstep(-.239,.038,ray.y));
                if (ray.y < -.073) return half4(bottom,1);
                float3 axis=normalize(_Bearing.xyz);
                float3 across=normalize(cross(float3(0,1,0),axis));
                float3 above=cross(axis,across);
                float2 q=float2(dot(ray,across),dot(ray,above))/_Bearing.w;
                float lunar=length(ray-axis)/_Bearing.w;
                float y=ray.y;
                float low=exp(-4.49*altitude);
                float3 sky=lerp(_Crown.rgb,bottom,low);
                float2 polar=float2(atan2(ray.z,ray.x+.00001),asin(clamp(ray.y,-.9999,.9999)));
                float2 coords=polar*float2(4.72,9.53);
                float d=stratus(coords+40.88);
                float g=stratus(coords*1.349+.46*d);
                float2 p=polar*float2(81.103,80.62);
                float stars=galaxy(p,.89)+.439*galaxy(rot2(1.61*p,.14),.927);
                float opening=smoothstep(-.04,.09,y);
                sky+=stars*_Frost.rgb*1.433*opening;
                float halo=exp(-lunar*1.257)*.76+.078*exp(-lunar*.286);
                float ring=exp(-abs(lunar-1.476)*59)*.137+.052*exp(-abs(lunar-1.93)*37);
                float dim=exp(-abs(lunar-.994)*27);
                float strike=1-smoothstep(.985,1.018,lunar);
                float pearl=1-smoothstep(.957,.996,length(q+float2(.275,-.173)));
                float marble=stratus(q*2.375+8.85);
                float age=.91-.39*marble;
                float bright=age*(1-.887*pearl);
                sky+=_Frost.rgb*(halo+ring+dim*.35);
                sky=lerp(sky,_Frost.rgb*(bright*2.352+dim*.7),strike);
                // Wind-swept strata in front of the lunar disc leave a fine luminous edge.
                float band=lerp(g,d,.516);
                float height=(1-smoothstep(.183,.785,y));
                float clouds=smoothstep(.388,.674,band)*height;
                float rim=exp(-52*abs(band-.497));
                float light=exp(-lunar*.715);
                float3 ash=_Frost.rgb*(.022+.108*g*g+.079*low+.37*light+rim*(.036+.161*light));
                sky=lerp(sky,ash,.896*clouds);
                return half4(lerp(bottom,sky,opening),1);
            }
            ENDHLSL
        }
    }
}
