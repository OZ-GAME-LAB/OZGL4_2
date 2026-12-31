Shader "OZGL4/Knights/DeathKnight2/Kindle" {
Properties{_Clouds("Clouds",2D)="white"{} [HideInInspector] _SampleTime("Sample time",Float)=-1 _Heat("Heat",Float)=0 _Fade("Fade",Float)=1}
SubShader {
 Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
 Pass {
 Blend One OneMinusSrcAlpha
 Cull Back ZWrite Off ZTest LEqual
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma target 4.5
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct V { float4 pos:SV_POSITION;float3 local:TEXCOORD0;};
 sampler2D _Clouds;float4 _Lift;float _SampleTime,_Heat,_Fade;
 V vert(float3 p:POSITION){V o; o.pos=TransformObjectToHClip(p);o.local=p;return o;}
 struct Result {float4 color:SV_Target;float depth:SV_Depth;};
 Result frag(V i){
 float3 direction=normalize(TransformWorldToObjectDir(-GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(i.local))));
 direction+=step(abs(direction),.00001)*.00002;
 float3 bounds=(sign(direction)*.5-i.local)/direction;
 float extent=min(min(bounds.x,bounds.y),bounds.z);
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
 float flame=smoothstep(-.016,.054,f);
 float core=smoothstep(.026,.123,f)* (1-smoothstep(.18,.48,h));
 float life=smoothstep(.018,.092,h)*(1-smoothstep(.56,.94,h+wave*1.5));
 float opacity=1-exp(-life*dt*(flame*12.+.33*exp(-abs(f)*33.)));
 float3 col=lerp(float3(.54,.017,.001),float3(2.21,.294,.015),flame);
 col+=float3(1.05,.35,.014)*smoothstep(.0,.08,f)*life;
 col+=core*float3(2.94,1.62,.36);
 float veil=saturate(smoothstep(.29,.485,h+wave*.72)*.97+.31*(1.-flame));
 col=lerp(col,float3(.016,.63,1.42)*(.32+1.06*flame),veil);
 col+=float3(.12,.25,.37)*core;
 col*=1.+.048*sin(t*3.2)+k*.22;
 col*=.91+fine.r*.45+n.y*.49;
 col*=1.-.46*smoothstep(.45,.72,h);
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
