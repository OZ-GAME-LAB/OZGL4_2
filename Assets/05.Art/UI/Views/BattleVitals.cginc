float4 _Recoil; // last HP fraction, impact age, prior stagger fraction, stagger age
float _Health;
half3 polish(half3 displayRGB){
  #ifdef UNITY_COLORSPACE_GAMMA
    return saturate(displayRGB);
  #else
    return GammaToLinearSpace(saturate(displayRGB));
  #endif
}
float softLight(float d){return exp2(-d*d);}
// u is the distance along the true gauge. y is -1 at the lower rim,
// +1 at the upper rim. The residual trail is never filled life.
half3 enamel(float u,float y,float across,float enemy) {
    float v=saturate(y*.5+.5);
    float old=_Recoil.x,age=_Recoil.y;
    float fresh=1-smoothstep(.06,.96,age);
    float extent=abs(old-_Health)*across;
    float strength=saturate(extent/54);
    float healed=step(old,_Health);
    float f=u*across;
    float px=max(.55,fwidth(f));
    float edge=(_Health-u)*across;
    float change=1-smoothstep(.47,.87,age);
    float live=saturate(.5+edge/px)*step(.00001,_Health);
    float core=.34+.5*v+.095*sin(3.14159*v);
    float top=softLight((y-.68)*7.6);
    float foot=softLight((y+.74)*8);
    float fold=1-smoothstep(-.14,.19,y-.19);
    float cut=abs(frac(u*10-.035*y)-.5);
    float facet=sin(u*14+v*2.2)*.035;
    float facetEdge=saturate((cut*2-abs(y))*5+.5);
    float back=step(.5,frac(u*10-.035*y));
    float bevel=(.038+.08*back)*facetEdge-.052;
    float shade=lerp(facet, .08*(1-cut*3.2)+.048*step(.24,cut)+bevel,_Cut);
    half3 ruby=lerp(half3(.38,.037,.08),half3(1,.32,.13),saturate(core+shade-.05*_Cut));
    ruby.r+=.075+.06*foot;
    ruby.g+=.047*v;
    ruby+=_Cut*half3(.012,-.062,.048);
    ruby+=half3(.030,.025,.015)*enemy;
    ruby.b+=.028*v;
    ruby+=half3(.16,.255,.18)*top+half3(.21,.064,.032)*foot;
    ruby+=half3(.055,.092,.092)*(1-fold);
    ruby-=half3(.082,.054,.025)*smoothstep(.76,1,abs(y));
    half3 recess=lerp(half3(.062,.032,.057),half3(.21,.088,.066),saturate(1-v));
    recess+=half3(.069,.039,.016)*foot;
    float travel=smoothstep(.07,.72,age);
    float tip=lerp(old,_Health,travel);
    float d=f-tip*across;
    float span=saturate(.5+(min(old,_Health)-u)*-across/px)*saturate(.5+(max(old,_Health)-u)*across/px);
    float sweep=softLight((d+.9*y)/lerp(3.25,9,strength));
    float blade=softLight((d+(1-healed)*y*2.5)/max(.85,px));
    // On loss the darker band contracts into the new edge. On recovery
    // the new life is immediately real, and only its reflection travels.
    float residual=span*(1-healed)*change*saturate(.5-d/px);
    float engraving=smoothstep(.62,.95,cos((f+2.7*y)*.91));
    float wear=(.13+.2*_Cut)*engraving;
    half3 lacquer=lerp(half3(.30,.044,.048),half3(.58,.185,.074),v);
    lacquer+=half3(.11,.096,.062)*top;
    lacquer*=1-wear;
    recess=lerp(recess,lacquer,residual*(.88-.24*age));
    float filament=softLight(y*6.1);
    float weave=softLight((y-.33*sin(d*.29))*7.2);
    float bead=saturate(.5*softLight(edge/2.1)+.42*softLight(edge/1.06));
    ruby=lerp(ruby,half3(1,.80,.41),bead*(.59+.22*_Cut));
    half3 ink=lerp(recess,ruby,live);
    float pin=1-smoothstep(.25,.98,abs(frac(u*10+.5)-.5)*across*.10);
    // The HP cuts stop at the shoulders. Leave the middle ribbon intact
    // so it cannot read as a second row of stagger counters.
    float shoulder=lerp(smoothstep(.38,.72,abs(y)),smoothstep(.06,.68,y),enemy);
    float divisions=1;
    float nick=pin*divisions*shoulder*step(2,min(f,across-f));
    ink=lerp(ink,half3(.23,.108,.063),nick*(.88-.1*enemy));
    float spark=softLight((abs(frac(u*10+.5)-.5)*across*.1-1.1)*1.3);
    ink+=half3(.33,.25,.16)*spark*nick;
    float mid=abs(f-across*.5);
    float notch=saturate(1.45-mid-1.7*(1-y));
    ink=lerp(ink,half3(1,.852,.53),.84*_Cut*notch);
    float glint=softLight(edge/7)*softLight(y*2.8);
    ink+=half3(.18,.133,.089)*glint*step(.0001,_Health)*(.16+.84*live);
    half3 resting=ink;
    half3 energy=lerp(half3(1,.54,.18),half3(.42,1,.88),healed);
    float hit=softLight((age-.10)*8.7);
    ink+=energy*(span*.23*hit+(.34+.13*_Cut)*sweep*fresh+blade*.47*fresh);
    ink+=lerp(energy,half3(1,.95,.81),.37)*_Cut*(filament*.58+weave*.34)*change*span;
    float returnGlow=softLight((age-.59)*5.7);
    ink+=energy*glint*returnGlow*fresh*(.5+.20*strength);
    // Preserve a real sliver of red even when just one point remains.
    float last=saturate((12-_Health*across)/8)*live;
    return polish(lerp(ink,resting,last*(.78-.12*healed)));
}

#ifdef DETAIL_MONSTER
sampler2D _Icon;
float _Loss, _Barrier, _BarrierLight;
float4 _Preview,_Stagger;
// Use the plate's existing forecast. A preview is hatched and recedes
// on pointer exit. No recoil is inferred from a forecast.
half3 projected(float2 p,half3 color){
    float u=saturate((p.x-30)/140);
    float width=max(.8,fwidth(p.x));
    float amount=(u-_Health+_Loss)*140;
    float trace=saturate(.5+amount/width)*saturate(.5+(_Health-u)*140/width)*_Preview.x;
    float z=(82.5-p.y)*.125;
    float mark=smoothstep(-.14,.68,cos((p.x-.55*p.y)*1.09));
    float sheen=softLight((amount/max(140*_Loss,.001)-_Preview.y)*7.5);
    float lead=softLight(amount/width)*_Preview.x;
    half3 honey=lerp(half3(.66,.35,.10),half3(1,.88,.55),saturate(.08+.56*z+.23*mark+.42*sheen));
    color=lerp(color,polish(honey),trace);
    return lerp(color,polish(half3(1,.96,.75)),lead);
}
void groggyTrack(float2 p, inout half4 skin){
    float2 q=abs(p-float2(100,90.35));
    float edge=max(max(q.x-70.5,q.y-2.70),q.x+q.y-71.84);
    float px=max(.62,fwidth(p.x));
    float u=saturate((p.x-30)/140);
    float unit=140/max(1,_Stagger.w);
    float count=u*_Stagger.w;
    float split=abs(frac(count+.5)-.5)*unit;
    float v=saturate((90.35-p.y)*.2+.50);
    float bright=_Stagger.z;
    float age=_Recoil.w;
    // 판정은 누적치, 화면은 그로기까지 남은 양이다. 예상 타격은 깎일 구간에만 표시한다.
    float left=max(0,_Stagger.w-_Stagger.x);
    float dx=(left-count)*unit;
    float solid=saturate(.5+dx/px)*step(.0001,left);
    float afterHit=max(0,_Stagger.w-_Stagger.y);
    float lost=saturate(.5+(count-afterHit)*unit/px)*step(.0001,_Stagger.y);
    float mark=.5+.5*cos((p.x+.73*p.y)*1.45);
    float heat=lerp(v,.76*v+.24*step(.32,frac(count)),_Cut);
    half3 brass=lerp(half3(.36,.19,.085),half3(.92,.7,.38),v);
    half3 amber=lerp(half3(.79,.39,.05),half3(1,.90,.39),saturate(heat+.14));
    amber=lerp(amber,half3(1,.965,.64),.58*bright);
    half3 forecast=lerp(half3(.4,.235,.13),half3(1,.945,.68),.63*mark+.35*v);
    half3 pit=lerp(half3(.084,.068,.093),half3(.18,.13,.12),1-v);
    half3 fill=lerp(pit,lerp(amber,forecast,lost),solid);
    float gap=(1-smoothstep(.12,px*.93,split))*.87;
    float window=1-smoothstep(.68,.97,age);
    // 남은 끝선을 따라가고, 소진되면 마지막 빛만 오른쪽에서 왼쪽으로 보낸다.
    float wave=smoothstep(.20,.85,age);
    float echo=softLight((140*(1-u-wave))/(10+7*wave))*bright*window;
    float beat=softLight((age-.29)*7.5)*window;
    float fresh=step(u*140,(1-_Recoil.z)*140+1)*(1-solid)*window;
    float impact=softLight(dx/3.7)*window+.65*fresh*beat;
    float shine=echo+impact+bright*beat*.37;
    fill=lerp(fill,half3(.122,.059,.024),gap*(1-.87*saturate(shine)));
    fill=lerp(fill,half3(1,.99,.86),saturate(shine));
    float inset=smoothstep(.00,1.02,-edge);
    half3 rail=lerp(brass,fill,inset);
    rail+=half3(.17,.18,.23)*shine;
    float rim=saturate(.58-edge);
    float shadow=saturate(1.67-edge);
    skin.rgb=lerp(skin.rgb,polish(half3(.101,.038,.027)),shadow);
    skin.rgb=lerp(skin.rgb,polish(rail),rim);
    float glitter=saturate((.66*impact+.72*echo)*softLight(q.y*.26));
    skin.rgb=lerp(skin.rgb,polish(half3(1,.847,.46)),glitter*(1-rim));
    skin.a=max(skin.a,max(.96*shadow,glitter));
}
// 좌표는 명패의 왼쪽 위가 원점이다. 열 칸 눈금은 체력 변화와 함께 움직이지 않는다.
float4 _Readout; // width, height, name tab height, name tab width
float4 _Tracks;  // hp top, hp height, inset, stagger height
float4 _Signal;  // time separator x, symbol centre x, size, intent height
float4 _Choice;  // selected, focus sweep, boss, target lock
float cutEdge(float2 p, float2 size, float cut) {
    float2 d=abs(p-size*.5)-size*.5;
    return max(max(d.x,d.y),(d.x+d.y+cut)*.7071);
}
half4 enemyPlate(float2 uv){
    float2 size=_Readout.xy;
    float2 p=float2(uv.x,1-uv.y)*size;
    float2 px=max(.7,fwidth(p));
    float w=size.x,h=size.y;
    float top=max(0,_Readout.z-2);
    float2 q=p-float2(0,top);
    float edge=cutEdge(q,float2(w,h-top),w>133 ? 6 : 5);
    float selected=_Choice.x;
    half3 ink=lerp(half3(.158,.102,.106),half3(.128,.081,.084),saturate(q.y/(h-top)));
    float intent=_Signal.w;
    float sep=_Signal.x;
    float partialFade=saturate(intent*.12);
    if (q.y<intent && intent>0) {
        ink=lerp(half3(.20,.135,.143),half3(.158,.105,.119),saturate(q.x/w));
        float rule=saturate((1.32-abs(q.x-sep))/px.x)*step(0.1,sep)*smoothstep(0,5,min(q.y,intent-q.y));
        float border=saturate((q.y-intent+1.3)/px.y);
        ink=lerp(ink,half3(.61,.43,.31),(.39*rule+.52*border)*partialFade);
        float sweep=softLight((q.x/w-_Choice.y*1.32+.16)*7);
        ink+=half3(.075,.046,.023)*sweep*(1-step(.999,_Choice.y));
    }
    float rim=saturate(.5+(1+edge)/px.y);
    half3 rimColor=lerp(half3(.447,.337,.259),half3(.70,.544,.358),selected);
    half4 skin=half4(polish(lerp(ink,rimColor,rim)),saturate(.5-edge/px.y));
    if (_Readout.z>0 && p.y<_Readout.z+.8) {
        float2 t=p-float2(5,0);
        float tabEdge=max(max(-t.x,-t.y),max(t.y-_Readout.z,t.x-_Readout.w+(_Readout.z-t.y)*.46));
        tabEdge=max(tabEdge,(3-t.x-t.y)*.707);
        float v=saturate(t.y/_Readout.z);
        half3 dark=lerp(half3(.27,.18,.15),half3(.186,.12,.12),v);
        half3 gold=lerp(half3(.96,.83,.61),half3(.87,.67,.41),v);
        half3 tab=lerp(dark,gold,selected);
        tab=lerp(tab,rimColor,saturate(.5+(tabEdge+.8)/px.y)*(.72-.46*selected));
        float a=saturate(.5-tabEdge/px.y);
        skin=lerp(skin,half4(polish(tab),1),a);
        if (_Choice.w>.5) {
            float2 lockUv=(t-float2(2,0))/_Readout.z;
            if(all(lockUv>=0) && all(lockUv<=1)){
                half4 padlock=tex2D(_Icon,float2(.75+lockUv.x*.125,.8-lockUv.y*.2));
                skin.rgb=lerp(skin.rgb,padlock.rgb,padlock.a);
            }
        }
        else if (_Choice.z<.5 && selected>.5) {
            float2 dotAt=abs(t-float2(8,_Readout.z*.5));
            skin.rgb=lerp(skin.rgb,polish(half3(.25,.125,.05)),saturate((4-dotAt.x-dotAt.y)/px.y));
        }
        else if(_Choice.z>.5) {
            // 세 갈래 금속 왕관은 보스 본체에만 남긴다.
            float2 k=float2(abs(t.x-11),t.y-_Readout.z*.5);
            float crown=max(max(k.x-5.5,k.y-3.4), max(-k.y-4.1,min(1.38*k.x-4.5,4.8-1.58*k.x)-k.y));
            skin.rgb=lerp(skin.rgb,polish(lerp(half3(1,.79,.34),half3(.28,.13,.06),selected)),saturate(.5-crown/px.y));
        }
    }
    float2 g=(q-float2(_Signal.y,intent*.5))/max(_Signal.z,1)+.5;
    if(_Signal.z>0 && all(g>=0) && all(g<=1) && q.y>=0 && q.y<intent){
        half4 icon=tex2D(_Icon,_Tile.xy+float2(g.x,1-g.y)*_Tile.zw);
        float symbolFade=smoothstep(.54,1.,intent/(_Signal.z+2.));
        skin.rgb=lerp(skin.rgb,icon.rgb,icon.a*symbolFade);
    }
    float across=w-2*_Tracks.z;
    float u=(p.x-_Tracks.z)/across;
    float y=p.y-_Tracks.x;
    float2 box=float2(p.x-_Tracks.z,y);
    float hpEdge=cutEdge(box,float2(across,_Tracks.y),1.55);
    UNITY_BRANCH if(hpEdge<1.6) {
        float v=saturate(y/_Tracks.y);
        half3 stone=enamel(saturate(u),1-2*v,across,1);
        if(_Barrier>0 && _Health<1) {
            // 체력과 같은 눈금을 사용한다. 넘친 보호막도 +수치에는 전부 남긴다.
            float width=max(.55,fwidth(u)*across);
            float end=min(1.,_Health+_Barrier);
            float band=saturate(.5+(u-_Health)*across/width)*saturate(.5+(end-u)*across/width);
            half3 blue=lerp(half3(.20,.73,1),half3(.055,.25,.68),smoothstep(.12,.85,v));
            blue+=half3(.40,.25,.12)*softLight((v-.15)*9);
            blue+=half3(.115,.12,.085)*softLight((v-.88)*9);
            blue+=half3(.35,.25,.11)*softLight((end-u)*across);
            blue+=half3(.34,.27,.15)*_BarrierLight*softLight((end-u)*across*.21);
            float nick=saturate(1.-abs(frac(u*10+.5)-.5)*across*.1);
            blue*=1-.48*nick*(1-smoothstep(.15,.48,v));
            stone=lerp(stone,polish(blue),band);
        }
        // 보호막 획득·소진 순간에만 경계가 잠깐 빛난다. 최대 체력에서는 맨 오른쪽 끝을 쓴다.
        float edgeX=abs((min(1.,_Health+_Barrier)-u)*across);
        stone+=polish(half3(.29,.66,.85))*_BarrierLight*softLight(edgeX*.6)*(.34+.66*(1.-v));
        if(_Loss>.00001)stone=projected(float2(30+u*140,74.5+8*v),stone);
        // Behind the numerals keep a darker ruby core. Preserve the top ticks and moving edge.
        float centre=1-smoothstep(.13,.38,abs(u-.5));
        // 체력이 가득 차도 파란 잔량이 빨간 면에 묻히지 않게 숫자 아래만 감광한다.
        float underAmount=step(.00001,_Barrier)*smoothstep(.55,.66,u)*(1-smoothstep(.79,.91,u));
        stone*=1.-max(.52*centre,.69*underAmount)*(1-smoothstep(.28,.47,abs(v-.5)));
        half3 border=polish(half3(.54,.32,.20));
        skin.rgb=lerp(skin.rgb,lerp(border,stone,saturate(.5-hpEdge/px.y)),saturate(.5+(1+hpEdge*-1)/px.y));
    }
    if(_Tracks.w>.01){
        float gy=y-_Tracks.y-3;
        if(gy>=-1 && gy<=_Tracks.w+1 && box.x>=-1 && box.x<=across+1){
            groggyTrack(float2(30+u*140,87.65+gy*5.4/_Tracks.w),skin);
        }
    }
    return skin;
}
#endif
