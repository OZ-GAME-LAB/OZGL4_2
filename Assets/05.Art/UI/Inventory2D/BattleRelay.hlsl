// BattleRelayView의 한 메시에 경로, 순번, 확률 표식 배치
float4 _PulseSpec;
float feather(float v){return 1-smoothstep(-.54,.54,v);}
float cutBox(float2 q,float2 h,float k){float2 z=abs(q)-h;return max(max(z.x,z.y),(z.x+z.y+k)*.7071);}
half4 frag(F i):SV_Target{
    float2 size=i.relay.xy;
    float2 p=i.uv.xy;
    float mode=i.uv.z, stepSize=_PulseSpec.y;
    float t=saturate((_PulseSpec.x-i.uv.w)/.145);
    float ease=smoothstep(0,.68,t);
    float warm=i.relay.z;
    float3 gold=shade(float3(1,.77,.42)),snow=shade(float3(1,.975,.82)),aqua=shade(float3(.45,1,.92));
    float3 signal=lerp(aqua,gold,warm);
    float3 ink=shade(float3(.094,.049,.038));
    float3 glint=shade(float3(.98,.89,.63));
    float4 o=0;
    float2 q=abs(p);
    if (mode>4.5){
        float radius=.19*stepSize;
        float2 arc=float2(p.x,p.y*warm)+float2(radius,-radius);
        float theta=clamp(atan2(arc.x,-arc.y),0,t*1.570796);
        float d=length(arc-float2(sin(theta),-cos(theta))*radius);
        float light=exp2(-.09*d*d);
        o.a=(.26*light+.31*feather(d-.62))*ease;
        o.rgb=aqua*(.235*light+.48*feather(d-.71))*ease;
    }else if (mode<1.5){
        float halfSpan=size.x*.5-stepSize*.12;
        float u=p.x+halfSpan;
        float st=i.relay.w*stepSize;
        float stop=2*halfSpan+(warm<-.5?-.19*stepSize:0);
        if(warm>.5)stop=halfSpan+stepSize*(mode>.5?.14:.16);
        float head=lerp(st,stop,t);
        float d=length(float2(u-clamp(u,st,max(st+.0001,head)),p.y));
        float filament=feather(d-.78);
        float x=u-head;
        float glow=exp2(-.09*d*d);
        float shine=exp2(-.34*x*x-.31*p.y*p.y)*(1-smoothstep(.72,1,t));
        float3 wire=lerp(aqua,glint,(float)(mode>.5));
        o.a=(.24*glow+.28*filament)*ease;
        o.rgb=wire*(.235*glow+.48*filament)*ease+snow*(shine*1.3);
        {
           float2 z=p/lerp(.88,1.18,saturate((stepSize-46)/36));
           float arrow=max(abs(z.x+abs(z.y)*.8-.9)-1.12,abs(z.y)-4.15);
           if(mode>.5)arrow=abs(z.x)+abs(z.y)*.78-3.62;
           float lit=smoothstep(.23,.66,t);
           float a=feather(arrow-1.0)*lit;
           float3 face=lerp(wire*.69,snow,saturate(.46+p.y*.15));
           float bloom=exp2(-.042*dot(p,p))*lit;
           o.rgb+=wire*(.40*bloom);
           o.rgb=lerp(o.rgb,lerp(ink,face,feather(arrow)),a);
           o.a=lerp(o.a,1,a);
        }
    }else if(mode<3.5){
        float badge=mode<2.5?length(p)-(size.y*.5-2.45):cutBox(p,size*.5-2.45,3.1);
        float shadow=feather(badge-1.05);
        float light=saturate(.47+(p.y-p.x*.18)/size.y);
        float3 brass=lerp(shade(float3(.50,.26,.11)),shade(float3(.99,.81,.48)),light);
        float3 face=lerp(shade(float3(.072,.033,.024)),shade(float3(.24,.115,.062)),light*light);
        if(mode<2.5){
           face=lerp(shade(float3(.018,.065,.097)),shade(float3(.065,.235,.253)),light);
           brass=lerp(brass,signal,.31);
        }
        float3 col=lerp(ink,brass,feather(badge));
        col=lerp(col,face,feather(badge+1.15));
        float offset=p.x+p.y*.4-(t-.5)*size.x*1.8;
        float spark=exp2(-.16*offset*offset)*feather(abs(badge+.6)-.51);
        float a=shadow*smoothstep(0,.55,t);
        o=float4((col+glint*.85*spark)*a,a);
    }else{
        float2 diff=size*.5-q-5.15;
        float edge=min(diff.x,diff.y);

        float span=saturate(1-(max(diff.x,diff.y)-3)/8);
        float glow=exp2(-.063*edge*edge)*(.17+.83*span)*smoothstep(-4.8,-.7,edge);
        float rim=feather(abs(edge)-.72)*(.16+.84*span);
        float flash=1-smoothstep(.4,1,t);
        o.a=(.16*glow+.48*rim)*ease;
        o.rgb=signal*(.19*glow+.59*rim)*(.66+.48*flash)*ease;
    }
    #ifdef UNITY_UI_CLIP_RECT
    o*=UnityGet2DClipping(i.local,_ClipRect);
    #endif
    return o*i.color.a;
}
