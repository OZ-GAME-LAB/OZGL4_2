Shader "Hidden/OZGL4/KnightRig/ColdFire" {
Properties{_Soul("Order",float)=1 _Clouds("Clouds",2D)="white"{} _Clock("Clock",Float)=0 _Heat("Heat",Float)=0 _Fade("Fade",Float)=1}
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
 sampler2D _Clouds;float4 _Lift;float _Clock,_Heat,_Fade;
 V vert(float3 p:POSITION){V o; o.pos=TransformObjectToHClip(p);o.local=p;return o;}
 float3 Spectral10(float id){
 if(id<1.5)return float3(.054,.376,.89);
 if(id<2.5)return float3(.34,.11,1.0);
 if(id<3.5)return float3(.022,.63,.49);
 if(id<4.5)return float3(.088,.253,.88);
 if(id<5.5)return float3(.154,.178,.91);
 if(id<6.5)return float3(.858,.016,.127);
 return float3(.302,.087,.703);
}
 float _Soul;
 float4 frag(V i):SV_Target{
 float3 direction=normalize(TransformWorldToObjectDir(-GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(i.local))));
 float3 bounds=(sign(direction)*.5-i.local)/direction;
 float extent=min(min(bounds.x,bounds.y),bounds.z);
 float4 result=0; float through=1;float t=_Clock+.279*_Soul;float3 tint=Spectral10(_Soul);float k=_Heat;
 const int steps=42;
 float dt=max(0,extent)/steps;
 [loop] for(int j=0;j<steps;j++){
 float3 q=i.local+direction*((j+.5)*dt);
 float h=q.y+.5;
 if(h<.012||h>.988)continue;
 float v=saturate((h-.064)/.84);
 float2 p=q.xz;
 // The fountain first clears the metal lip, then turns up into rising air.
 float push=.15*(1-exp(-max(0,h-.054)*6.5));
 p-=_Lift.xy*push+_Lift.zw*(v*v*(1.1-.43*v));
 float loft=smoothstep(.11,.58,h);
 float trail=smoothstep(.1,.87,h);
 p.x+=loft*(.033*sin(h*8.-t*3.2)+.014*sin(h*16.-t*5.5));
 p.y+=.097*trail+.019*loft*sin(h*12.-t*3.7);
 float2 a=float2(p.x*.71+p.y*.15,.31*h-.238*t);
 float2 b=float2(p.y*.53-p.x*.19,.37*h-.275*t);
 float3 n=tex2Dlod(_Clouds,float4(a+.021*sin(b*19.+t),0,0)).rgb-.5;
 float3 m=tex2Dlod(_Clouds,float4(b-.042*n.xy,0,0)).gbr-.5;
 float3 fine=tex2Dlod(_Clouds,float4(1.72*a+.37*b-.091*m.xy+float2(.0,.087*t),0,0)).rgb-.5;
 p+=(n.xy+m.xy)*(.015+.133*loft)+fine.yz*(.017+.043*loft);
 float wave=(m.z+n.z)*(.009+.059*loft)+fine.x*(.016+.042*loft);
 float width=lerp(.119,.17,smoothstep(.079,.29,h))*(1-smoothstep(.23,.885,h));
 float f=width-length(p*float2(1,.97))+wave;
 float tongue=length((p+float2(-.11+.056*sin(h*9-t*3),.015))*float2(1,1.25));
 f=max(f,.058*(1-smoothstep(.28,.70,h))-tongue+wave*.64);
 float outer=length((p+float2(.105-.039*sin(h*10.-t*4.1),-.032))*float2(.9,1.27));
 f=max(f,.038*(1-smoothstep(.22,.61,h))-outer-wave*.47);
 f-=.044*smoothstep(.16,.46,h)*exp(-abs(p.x+.048*sin(h*13.-t*4)+n.y*.036)*53.);
 float flame=smoothstep(-.026,.053,f);
 float core=smoothstep(.026,.123,f)* (1-smoothstep(.18,.48,h));
 float life=smoothstep(.018,.092,h)*(1-smoothstep(.56,.94,h+wave*1.5));
 // A moving dark centre inside a cold luminous envelope. Two filaments rise above the socket.
 float plume=smoothstep(.13,.42,h)*(1.-smoothstep(.48,.94,h));
 float shade=smoothstep(.004,.055,f)*(1.-smoothstep(.24,.58,h));
 float noise=.48+.25*n.x+.36*m.z+.31*fine.g;
 float contour=exp(-abs(f-.0085-.023*n.y)*48.);
 float blackVapor=smoothstep(-.107,-.016,f+.066*m.x)*smoothstep(.083,.26,h);
 float dist2=length(p+float2(.084*sin(10*h-3.9*t),.039*cos(16*h-3.7*t))+.066*fine.xy);
 float thread=exp(-abs(dist2-.067)*99.)*plume;
 float ember=smoothstep(.1,.31,h)*(1-smoothstep(.43,.86,h));
 float flicker=smoothstep(.50,.96,noise+.36*fine.z);
 float smoke=blackVapor*(.29+.67*noise);
 float rimFire=(.45+noise)*contour*.93+thread*.77+.36*flame*(1-shade);
 float opacity=1-exp(-life*dt*(flame*16.+rimFire*5.4+smoke*9.8));
 float3 shadow=float3(.0016,.0011,.0045)+.005*tint;
 float3 col=shadow+tint*(.08*smoke+.079*flame)+tint*(1.2*rimFire+.55*ember*flicker);
 col+=float3(.49,.57,.81)*(.41*rimFire*rimFire+.23*thread);
 col=lerp(col,shadow,saturate(shade*1.17));
 col*=.79+.43*fine.r+.35*n.y;
 float rimVeil=exp(-abs(f-.001+.01*m.z)*83.);
 col+=tint*(.38*rimVeil+.62*thread)+float3(.19,.28,.51)*thread*thread;
 col*=1.-.42*smoothstep(.45,.85,h);
 result.rgb+=col*opacity*(1-result.a);result.a+=opacity*(1-result.a);
 if(result.a>.992)break;
 }
 return result*_Fade;

 }
 ENDHLSL
 }
}
}
