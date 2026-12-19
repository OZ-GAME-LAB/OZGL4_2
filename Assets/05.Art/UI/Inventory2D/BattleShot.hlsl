float4 _Flight,_GateSpec,_PulseSpec;
float stroke(float x,float w,float blur) { return 1-smoothstep(w-blur,w+blur,abs(x)); }
float falloff(float x,float scale) {return exp2(-x*x*scale);}
float segmentDistance(float2 pt,float2 v,float2 w){
    float2 q=pt-v;float2 s=w-v;
    return length(q-s*saturate(dot(q,s)/dot(s,s)));
}
half4 frag(F i):SV_Target {
    float n=_Flight.x,px=_Flight.y;
    float x=i.uv.x*(n+1.32)-.10;
    float y=(i.uv.y-.5)*1.2;

    float delay=_PulseSpec.x;
    float age=_PulseSpec.y;
    float blocked=_Flight.z;
    float crossbow=_Flight.w;
    float gate=_GateSpec.x;
    float mode=_GateSpec.y;
    float viewMode=_GateSpec.w;
    float3 gold=shade(float3(1,.76,.35));
    float3 star=shade(float3(1,.954,.78));
    float3 steel=shade(float3(.70,.86,1));
    float3 wood=shade(float3(.19,.09,.037));
    float3 hot=shade(float3(1,.45,.12));
    float3 ice=shade(float3(.32,.84,1));
    float3 leaf=shade(float3(.42,.94,.67));
    float3 ink=lerp(gold,steel,crossbow);
    float3 hue=mode<1.5?hot:mode<2.5?ice:leaf;
    float start=.237;
    float end=n+.420;
    float head=lerp(start-.13,end+.77,delay);
    float sweep=head-x;
    float cover=smoothstep(-.54,.02,sweep);
    float spot=falloff(sweep,16);
    float fade=smoothstep(0,.12,age);
    float trail=falloff(sweep-.19,4);
    float k=floor(x+.5);
    float yd=y*px;
    float2 pt=float2((x-k)*px,yd);
    float width=clamp(px/70,.84,1.14);
    float beam=smoothstep(start-.08,start+.11,x)*(1-smoothstep(end-.025,end+.03,x));
    float after=gate>0?smoothstep(gate-.2,gate+.28,x):0;
    float3 tint=lerp(ink,hue,after*.91);
    float core=stroke(yd,.74*width,.79);
    float d=length(float2((x-gate)*1.13,y));
    float portal=gate>0?1:0;
    float outside=lerp(1,smoothstep(.263,.427,d),portal);
    float space=k>0&&k<=n?1:0;
    float open=space*step(.5,fmod(floor((_GateSpec.z+.001)/exp2(k)),2));
    float beyond=space*(1-open)*(k!=gate?1:0);
    float radiance=falloff(yd,.04);
    float strength=beam*outside*(1-beyond*(1-smoothstep(.18,.42,abs(x-k))))*cover;
    float3 light=(tint*(core*(.42+.54*spot)+radiance*(.085+.18*trail))+
    star*spot*(core*.89+.50*radiance))*strength;
    float alpha=(.08*radiance+.10*core)*strength;
    float tipDot=abs(x-start)*px*.58+abs(yd);
    light+=(ink*falloff(tipDot,.025)*.53+star*falloff(tipDot,.23)*.65)*cover;
    if(viewMode>.5){
    light+=ink*.28*falloff(x-.16,27)*falloff(y,18)*cover;
    }
    float pool=falloff(y,14)*falloff(x-k,13)*open*cover;
    light+=tint*(.059+.12*trail)*pool;
    // 빈칸당 화살촉 하나. 석궁에 보조 깃 추가
    if(open>.5){
        float2 p=(pt-float2(1.0,0))/(width*.96);
        float tip=abs(p.y);
        float file=abs(p.x+tip*1.46-6.1)*.59;
        float notch=p.x+1.45*tip;
        float inset=p.x+.61*tip;
        float body=smoothstep(-1.75,.3,inset)*(1-smoothstep(5.79,7.99,notch));
        float outline=smoothstep(-2.9,-.8,inset)*(1-smoothstep(7.65,9.85,notch));
        if(crossbow>.5){
            float e=min(segmentDistance(p,float2(-4,0),float2(-11,6)),segmentDistance(p,float2(-4,0),float2(-11,-6)));
            outline=max(outline,stroke(e,2.2,.7));
            body=max(body,stroke(e,1.18,.7));
        }
        float3 metal=lerp(tint*.48,lerp(tint,star,.53),smoothstep(-.48,.48,p.y+.05));
        metal+=star*(.51*stroke(file,.7,.65)+.31*spot);
        light=light*(1-outline)+cover*(wood*outline+metal*body);
        alpha=max(alpha,cover*outline*.95);
    }
    // 첫 변환문만 점등
    if(portal>.5){
        float dist=(d-.42)*px;
        float dh=head-gate;
        float rise=smoothstep(-.35,.20,dh);
        float spark=falloff(dh-.11,3.4);
        float angle=atan2(y,(x-gate+.000001)*1.13);
        float scallop=smoothstep(.075,.21,abs(sin(angle*2)));
        float top=pow(saturate(cos(4*angle)),16);
        float ring=stroke(dist,.90,.69)*scallop;
        float rim=stroke(dist-2.39,.52,.72)*scallop;
        float flame=falloff(dist,.044);
        float flash=falloff(dist+6-10*saturate(dh+.5),.20)*spark;
        float ornaments=top*stroke(dist,2.55,1.17);
        float headglint=pow(saturate(cos(angle*2-5*min(dh,.81))),14);
        float3 tint2=viewMode>1.5?gold:hue;
        light+=rise*(tint2*(.72*ring+.16*rim+(.19+.20*spark)*flame+.46*flash)+star*(ornaments*.82+.57*headglint*(ring+.4*flame)) );
        alpha=max(alpha,rise*(ring*.59+ornaments*.5));
    }
    float2 terminus=float2((x-end)*px,yd)/width;
    if(blocked>.5){
        float q=length(float2(terminus.x,max(0,abs(terminus.y)-8)));
        float stop=stroke(q,1.45,.69);
        float beads=stroke(length(float2(terminus.x,abs(terminus.y)-8)),2,.72);
        light+=cover*shade(float3(1,.50,.31))*(stop*.92+.59*beads+.20*falloff(q,.045));
        alpha=max(alpha,.85*cover*stop);
    }else{
        float delta=abs(terminus.x)+abs(terminus.y);
        float cut=1-smoothstep(2.07,3.34,delta);
        light+=cover*(tint*cut*.79+star*.57*falloff(delta,.33));
    }
    // 진행 방향과 무관하게 명찰 수평 유지
    if(portal>0 && viewMode<.5){
    float2 pcard=float2(_PulseSpec.z*(x-gate)-_PulseSpec.w*y,_PulseSpec.w*(x-gate)+_PulseSpec.z*y)*px;
    float fs=clamp(14.6*px/68,11.8,15);
    float2 edge=abs(pcard-float2(0,-.45*px+fs*.61))-float2(fs*(mode==2?1.82:1.42),fs*.70);
    float sd=max(max(edge.x,edge.y),(edge.x+edge.y+3.5)*.7071);
    float plaque=(1-smoothstep(-.8,.64,sd))*smoothstep(-.30,.07,head-gate);
    float trim=stroke(sd+1,.52,.80);
    float3 paper=shade(float3(.13,.075,.047))+.016*hue;
    light=lerp(light,paper+trim*(.19*hue+.095*gold),plaque);
    alpha=lerp(alpha,.983,plaque);
    }
    half4 c=half4(light,alpha)*fade*i.color.a;
    #ifdef UNITY_UI_CLIP_RECT
    c*=UnityGet2DClipping(i.local,_ClipRect);
    #endif
    return c;
}
