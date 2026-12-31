Shader "OZGL4/Knights/Bern/Heart" {
Properties{_Clouds("Clouds",2D)="white"{} [HideInInspector] _SampleTime("Sample time",Float)=-1 _Spirit("Spirit",Range(0,1))=1 _Heat("Heat",Float)=0 _Fade("Fade",Float)=1 _Veil("Awakened", Range(0,1))=0}
SubShader {
 Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
 Pass {
 Blend One OneMinusSrcAlpha
 Cull Back ZWrite Off ZTest LEqual
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma target 4.5
 #pragma editor_sync_compilation
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct V { float4 pos:SV_POSITION;float3 local:TEXCOORD0;};
 sampler2D _Clouds;float4 _Lift;float _Spirit,_SampleTime,_Heat,_Fade,_Veil;
 V vert(float3 p:POSITION){V o; o.pos=TransformObjectToHClip(p);o.local=p;return o;}
 struct Result {float4 color:SV_Target;float depth:SV_Depth;};
 Result frag(V i){
 float3 direction=normalize(TransformWorldToObjectDir(-GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(i.local))));
 direction+=step(abs(direction),.00001)*.00002;
 float3 bounds=(sign(direction)*.5-i.local)/direction;
 float extent=min(min(bounds.x,bounds.y),bounds.z);
 // A side-on spark seen from the tactical camera is only a few pixels wide.
 float pixel = max(length(ddx(i.local)),length(ddy(i.local)));
 float filigree = _Spirit*(1-smoothstep(.007,.031,pixel));
 float4 result=0; float center=0;float t=(_SampleTime<0 ? _Time.y : _SampleTime);float k=_Heat;
 const int steps=42;
 float dt=max(0,extent)/steps;
 [loop] for(int j=0;j<steps;j++){
 float dist=(j+.5)*dt;
 float3 q=i.local+direction*dist;
 float h=q.y+.5;
 if(h<.012||h>.988)continue;
 float v=saturate((h-.064)/.84);
 float2 p=q.xz;
 // The fountain first clears the metal lip, then turns up into rising air.
 float push=.15*(1-exp(-max(0,h-.054)*6.5));
 p-=_Lift.xy*push+_Lift.zw*(v*v*(1.1-.43*v));
 float loft=smoothstep(.11,.58,h);
 float trail=smoothstep(.1,.87,h);
 p.x+=loft*(.025*sin(h*8.-t*3.2)+.014*sin(h*16.-t*5.5));
 p.y+=.097*trail+.019*loft*sin(h*12.-t*3.7);
 float2 a=float2(p.x*.71+p.y*.15,.31*h-.238*t);
 float2 b=float2(p.y*.53-p.x*.19,.37*h-.275*t);
 float3 n=tex2Dlod(_Clouds,float4(a+.021*sin(b*19.+t),0,0)).rgb-.5;
 float3 m=tex2Dlod(_Clouds,float4(b-.042*n.xy,0,0)).gbr-.5;
 float3 fine=tex2Dlod(_Clouds,float4(1.72*a+.37*b-.091*m.xy+float2(.0,.087*t),0,0)).rgb-.5;
 p+=(n.xy+m.xy)*(.018+.165*loft)+fine.yz*(.021+.056*loft);
 float wave=(m.z+n.z)*(.009+.059*loft)+fine.x*(.016+.042*loft);
 float width=lerp(.098,.149,smoothstep(.06,.29,h))*(1-smoothstep(.23,.885,h));
 float f=width-length(p*float2(1,.97))+wave;
 float tongue=length((p+float2(-.11+.056*sin(h*9-t*3),.015))*float2(1,1.25));
 f=max(f,.058*(1-smoothstep(.28,.70,h))-tongue+wave*.64);
 float outer=length((p+float2(.105-.039*sin(h*10.-t*4.1),-.032))*float2(.9,1.27));
 f=max(f,.038*(1-smoothstep(.22,.61,h))-outer-wave*.47);
 f-=.044*smoothstep(.16,.46,h)*exp(-abs(p.x+.048*sin(h*13.-t*4)+n.y*.036)*53.);
 // Curl in two pinched trails. The metal collar masks their lower ends.
 float rising = smoothstep(.073,.305,h)*(1-smoothstep(.55,.88,h));
 float2 spiral = float2(.121*sin(h*10.36-t*4.03),.076*cos(h*10.36-t*4.03));
 float2 fork = p-spiral+float2(.024,.018)+n.zy*.04;
 float twist=min(length(fork),length(p+spiral*.89+fine.xz*.079));
 float draught=(.039+.014*k+wave*.4)*(1-smoothstep(.312,.806,h));
 f=lerp(f,max(f+rising*(fine.y*.044-.008),draught-twist),rising*_Spirit);
 float flame=smoothstep(-.016,.054,f);
 float core=smoothstep(.026,.123,f)* (1-smoothstep(.18,.48,h));
 float life=smoothstep(.018,.092,h)*(1-smoothstep(.56,.94,h+wave*1.5));
 float opacity=1-exp(-life*dt*(flame*12.+.33*exp(-abs(f)*33.)));
 // A candle core is protected by the cobalt mantle. On the second oath the mantle burns silver.
 float veil=smoothstep(.213,.47,h+wave*.72);
 float shell=saturate(1.-flame+veil*.79);
 float3 azure=lerp(float3(.001,.037,.461),float3(.017,.457,1.97),flame);
 azure=lerp(azure,float3(.016,.101,1.25),saturate(shell*.84));
 float3 gold=lerp(float3(.66,.229,.022),float3(1.91,1.078,.216),flame);
 float tongueFire=smoothstep(.43,.93,flame)*(1.-smoothstep(.206,.44,h+wave*.69));
 float3 col=lerp(azure,gold,tongueFire);
 col+=core*float3(2.09,1.85,1.23);
 float3 ice=azure+float3(.142,.692,1.16)*flame*(1-veil);
 ice+=float3(2.12,2.46,2.88)*core;
 col=lerp(col,ice,saturate(_Veil));
 col*=1.-.14*shell;
 col*=1.+.048*sin(t*3.2)+k*.22;
 col*=.91+fine.r*.45+n.y*.49;
 col*=1.-.46*smoothstep(.45,.72,h);
 float blue = saturate(_Veil);
 float shellLine = exp2(-abs(f-.012)*78)*smoothstep(.044,.23,h);
 float whorl = saturate(.41+fine.x*.88+n.z*.95+wave*2.8);
 float paper = smoothstep(.07,.27,h)*(1-smoothstep(.33,.61,h));
 float coreLine = exp2(-abs(f-.066)*45)*paper;
 float3 silk=lerp(float3(.067,.279,1.419),float3(.075,.866,1.65),blue);
 float3 edge=lerp(float3(1.35,.382,.058),float3(.076,.42,1.368),blue);
 col*=1-filigree*paper*(.149+whorl*.317);
 col+=filigree*(silk*shellLine*(.293+.62*whorl)+edge*coreLine*(1.134-.76*whorl));
 col=lerp(col,col/(1+max(col-1.16,0)*.265),filigree);
 float weight=opacity*(1-result.a);
 center+=dist*weight;
 result.rgb+=col*weight;result.a+=weight;
 if(result.a>.992)break;
 }
 clip(result.a-.002);
 // Test the depth of the flame itself. Testing the proxy box would shine through the gorget.
 float3 flamePoint=i.local+direction*(center/max(.001,result.a));
 float4 at=TransformObjectToHClip(flamePoint);
 Result o;
 o.color=result*_Fade;
 o.depth=at.z/at.w;
 #if defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES) || defined(SHADER_API_GLES3)
 o.depth=o.depth*.5+.5;
 #endif
 return o;

 }
 ENDHLSL
 }
}
}
