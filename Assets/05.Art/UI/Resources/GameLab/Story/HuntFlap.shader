Shader "GameLab/UI/HuntFlap"
{
    Properties
    {
        [PerRendererData] _MainTex ("Leather", 2D) = "white" {}
        _Clench ("Hunger", 2D) = "white" {}
        _Rupture ("Wound", 2D) = "white" {}
        _Steel ("Steel", Vector) = (0,0,-.85,-.53)
        _Bounds ("Atlas", Vector) = (0,1,1,-1)
        _Strain ("Jaw tension", Vector) = (0,0,0,0)
        _Impact ("Contact", Vector) = (0,0,0,0)
        _Pierce ("Impact", Vector) = (0,0,0,0)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True"}
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        ZWrite Off Cull Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #include "HuntImpact.cginc"
            sampler2D _MainTex;
            #pragma target 3.0
            sampler2D _Clench, _Rupture;
            float4 _Impact,_Bounds,_Strain,_Pierce,_Steel;
            float4 _ClipRect;
            struct v2f {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; float2 local:TEXCOORD1; float2 frame:TEXCOORD2;};
            v2f vert(appdata_full v){
                v2f o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.local=v.vertex.xy;
                o.frame=HuntFrame(o.pos);
                o.uv=v.texcoord.xy;
                o.tint=v.color;
                return o;
            }
            half4 frag(v2f i):SV_Target{
                half4 c=tex2D(_MainTex,i.uv);
                float2 xy=(i.uv-_Bounds.xy)*_Bounds.zw;
                float2 p=xy-float2(.5223,.4918);
                // Keep the silhouette, straps and hardware of the equipped leather. Use the
                // same UVs as its moving flap, including its folds and the camera perspective.
                float fade=smoothstep(.143,.223,xy.x)*(1-smoothstep(.797,.871,xy.x))
                          *smoothstep(.212,.324,xy.y)*(1-smoothstep(.894,.965,xy.y));
                float2 q=float2(.524,.447)+p*float2(.902,1.028);
                float2 e=p*float2(2,1);
                float r=length(e);
                float socket=1-smoothstep(.095,.276,r);
                float jaw=smoothstep(.078,.245,p.y)*(1-smoothstep(.315,.47,p.y));
                q.y-=jaw*(_Strain.x*.076+_Strain.y*.007);
                q.x-=jaw*(_Strain.y*.009+.007*_Strain.z);
                q.y+=socket*(p.y*.51*_Strain.w+.013*_Strain.y);
                float strain=sin(9.0*e.x-3.5*e.y)*.007*_Strain.y;
                q.y+=strain*fade;
                q.x+=socket*(_Strain.y*.011-.004*_Strain.w);
                // Brief local drag, released as the blade clears the wound.
                float drag=_Pierce.y*(1-smoothstep(.012,.174,r));
                q-=float2(.019,.026)*_Steel.zw*drag;
                float2 uv=float2(q.x,1-q.y);
                // The steel has its own mesh. Only the nearby folds move towards the cut.
                float2 toHit=i.frame-_Impact.xy;
                float2 across=toHit*float2(1.77777778,1.);
                float2 tangent=HuntTangent(toHit,i.frame,uv);
                float distanceToHit=length(across);
                float radius=_Impact.x>.611?.372:.329;
                float reach=1.-smoothstep(.59*radius,radius,distanceToHit);
                float mask=1.-smoothstep(.096,.177,abs(across.y+.022*across.x));
                mask*=smoothstep(-.15,-.09,across.x)*(1.-smoothstep(.685,.753,i.frame.y));
                float alongSteel=1.-smoothstep(.055,.103,abs(across.y-.70*across.x));
                mask*=1.-alongSteel*(1.-smoothstep(.024,.095,across.x));
                uv+=tangent*HuntPressure(distanceToHit,radius,_Impact.z)*(mask*reach);
                // Four subpixel samples keep the wet highlights stable when the camera pulls back.
                float2 dx=.26*ddx(uv),dy=.26*ddy(uv);
                half4 bare=.25*(tex2D(_Clench,uv+dx+dy)+tex2D(_Clench,uv-dx+dy)
                              +tex2D(_Clench,uv+dx-dy)+tex2D(_Clench,uv-dx-dy));
                half4 torn=.25*(tex2D(_Rupture,uv+dx+dy)+tex2D(_Rupture,uv-dx+dy)
                              +tex2D(_Rupture,uv+dx-dy)+tex2D(_Rupture,uv-dx-dy));
                float rim=.73*_Pierce.x;
                half spread=1-smoothstep(max(0.,rim-.081),rim+.006,r+.012*sin(48*e.x+22*e.y));
                spread*=saturate(_Pierce.x*23.);
                half4 hide=lerp(bare,torn,spread);
                float zoom=smoothstep(.26,.57,distanceToHit)*(1.-smoothstep(.57,.76,distanceToHit));
                zoom*=smoothstep(-.04,.18,across.x)*(1.-smoothstep(.685,.753,i.frame.y));
                UNITY_BRANCH if(zoom*_Impact.w>.000001 && fade>.001){
                    half3 sum=0;
                    [unroll] for(int k=0;k<8;k++){
                        float4 sampleAt=float4(uv-tangent*(_Impact.w*(k/7.)),0,0);
                        sum+=lerp(tex2Dlod(_Clench,sampleAt).rgb,tex2Dlod(_Rupture,sampleAt).rgb,spread);
                    }
                    hide.rgb=lerp(hide.rgb,sum*.125,zoom);
                }
                // Occlusion travels across the eye as the blade approaches. Reflections
                // settle as the remaining tension goes out of the jaw.
                float2 light=e-_Steel.xy-float2(.009,.017);
                float along=max(0.,dot(light,_Steel.zw));
                float blade=length(light-_Steel.zw*along);
                float contact=(1-smoothstep(.011+.025*_Pierce.z,.063+.18*along,blade))*_Pierce.w;
                float glint=saturate(_Strain.y)*.18;
                float wet=1-.13*_Strain.z+glint+.135*drag;
                float occlusion=1-smoothstep(.01,.11,length((e-_Steel.xy)*float2(.77,1.08)));
                wet*=1-.64*occlusion*_Pierce.z;
                hide.rgb*=half3(.86,.86,.92)*wet*(1-.53*contact);
                c.rgb=lerp(c.rgb,hide.rgb,fade*hide.a);
                #ifdef UNITY_UI_CLIP_RECT
                c.a*=UnityGet2DClipping(i.local,_ClipRect);
                #endif
                return c*i.tint;
            }
            ENDCG
        }
    }
}
