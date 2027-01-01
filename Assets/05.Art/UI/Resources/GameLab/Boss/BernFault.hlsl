#ifndef BERN_FAULT_INCLUDED
#define BERN_FAULT_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

TEXTURE2D(_Fissure); SAMPLER(sampler_Fissure);
TEXTURE2D(_Basin);   SAMPLER(sampler_Basin);
TEXTURE2D(_Dust);    SAMPLER(sampler_Dust);
TEXTURE2D(_Pyre);    SAMPLER(sampler_Pyre);
TEXTURE2D(_Cinder);  SAMPLER(sampler_Cinder);

// The main cut follows the direction of the sword. Use a fixed, chipped
// contact patch underneath it so the cracks stay on the floor as they open.
half4 Fracture(V i)
{
    float t=i.colour.r;
    float2 p=i.shape.xy*float2(10.66,11.76)-float2(0,2.15);
    float r=length(p);
    float2 seed=p+float2(1.167,1.548);
    float soft=noise(float3(seed*.866,2.317));
    float jagged=noise(float3(seed*4.431,4.915));
    float dust=noise(float3(seed*17.83,.854));
    float bent=(soft-.5)*.927+(jagged-.5)*.331+(dust-.5)*.089;
    float offset=.148*sin(p.y*2.73+.513)+.084*sin(p.y*5.739+.12)+.044*sin(p.y*11.31);
    float x=abs(p.x-offset+bent*.56);
    float span=length(float2(p.x*1.38,(p.y+1.68)*.746));
    float openTime=t-.0237*abs(p.y)-.039*x;
    float open=smoothstep(-.036,.046,openTime+bent*.043);
    float tail=(1-smoothstep(4.536,6.693,abs(p.y+2.291)));
    float spread=smoothstep(.014,.328,openTime)*(1-smoothstep(2.216,3.358,openTime));
    float groove=exp2(-x*2.137)*tail;
    float channel=x-(.071+.536*spread)*tail*(.897+.364*jagged);
    float knife=exp2(-abs(channel)*16.9)*tail;
    float under=exp2(-abs(channel)*3.784)*tail;
    float scar=1-smoothstep(-.027,.038,channel);
    float strike=exp2(-abs(openTime-.042)*12.3);
    float inner=exp2(-abs(openTime-.436)*4.62);
    float dim=smoothstep(2.463,3.554,t+.194*(dust-.429));
    float night=1-dim;
    float2 splitUV=float2(.5,.5)+float2(p.x*.089,(p.y+1.43)*.062);
    splitUV+=float2(bent,-bent*.451)*.014;
    float fence=1-smoothstep(.394,.494,max(abs(splitUV.x-.5),abs(splitUV.y-.5)));
    float relief=0;
    float cuts=0;
    if(_Sheets>.5)
    {
        float2 uv=clamp(splitUV,.005,.995);
        float4 baseN=SAMPLE_TEXTURE2D(_Basin,sampler_Basin,uv);
        float3 n=UnpackNormal(baseN);
        relief=saturate(dot(n.xy,normalize(float2(.753,-.521))))*fence;
        cuts=SAMPLE_TEXTURE2D(_Fissure,sampler_Fissure,uv).r*fence;
        cuts=pow(saturate(cuts),.678);
    }
    // Darkness immediately behind the bright lip exposes the depth of the split.
    float islands=saturate(.5+.798*soft-.472*jagged);
    float mark=exp2(-.485*span);
    float charred=saturate(.739*mark+.667*cuts+.875*groove+.361*relief);
    float hot=exp2(-abs((p.y+1.169)*.226+bent*.18+(t-.213)*3.51)*3.93);
    float rush=exp2(-abs(t-.039)*13.62)*exp2(-r*.816);
    float bright=1-smoothstep(.79,2.794,t);
    float vein=cuts*(.397+1.176*inner+1.78*strike)*islands*bright;
    half3 ice=half3(.131,.827,2.597);
    half3 violet=half3(1.816,.113,3.248);
    half3 edge=lerp(ice,violet,saturate(.411+.612*bent-.297*hot+.213*dim));
    half3 baseCol=half3(.003,.002,.009)*scar+half3(.022,.027,.061)*relief;
    half3 seam=edge*(vein*1.27+.226*under+.106*relief);
    seam+=edge*(knife*(.61+.39*soft+.837*inner)+.291*under*hot);
    seam+=ice*groove*(.469*hot+.272*inner)*(1-scar);
    seam+=half3(.746,1.373,2.89)*(rush+strike*knife*1.277);
    float alpha=saturate(charred+.967*scar*tail);
    float direction=atan2(p.y,p.x+.00013)*2.38732;
    float veins=abs(frac(direction+.082*r+.523*bent+.055*jagged)-.5);
    float branches=exp2(-veins*(39+11*r))*exp2(-.336*r);
    float drain=(.491+.616*soft+.337*jagged)*exp2(-x*3.72)*tail;
    float temper=1-smoothstep(.697,1.814,t);
    float core=saturate(.91*scar+.39*under)*tail;
    baseCol*=1-.86*core;
    seam*=bright;
    seam+=ice*(1.06*drain+.334*groove+.336*under)*temper;
    seam+=violet*(.421*drain+.335*groove)*temper;
    seam+=edge*(2.264*branches*bright+.413*knife*night);
    // Residual light deep in the opening reveals the cut after the blade has risen.
    float seep=noise(float3(p*.98,1.734*t));
    float ash=noise(float3(p*3.134-float2(0,t*.883),t*.669));
    float heat=saturate(.136+.918*seep+.393*ash);
    float cold=smoothstep(.549,1.168,t)*(1-smoothstep(2.169,3.256,t+.026*abs(p.y)));
    float magma=exp2(-x*6.84)*pow(heat,3.11)*tail+.28*knife+.076*drain;
    seam+=lerp(half3(.163,.791,2.641),half3(.682,.089,1.43),ash)*cold*magma;
    // The thinnest hot edges cool after the last slabs have come to rest.
    float ember=exp2(-abs(p.x-offset+.326*bent)*23.83)*tail;
    float cinder=smoothstep(1.621,2.275,t)*(1-smoothstep(2.734,3.597,t+.027*abs(p.y)));
    seam+=edge*((.324+.535*ash)*ember+.074*cuts+.217*knife)*cinder;
    alpha=saturate(alpha+.64*core+.169*branches);
    half4 bed=half4((baseCol+seam)*night,alpha)*(night*open);

    // Refraction at the moving pressure front uses the opaque scene only.
    // If the pipeline did not produce it we still draw the entrained ash.
    float radius=.21+9.17*(1-exp2(-3.312*t));
    float d=r-radius+bent*.469;
    float front=smoothstep(.037,.143,t)*(1-smoothstep(.579,1.095,t));
    float arc=exp2(-abs(d)*3.136)*front;
    float push=exp2(-abs(d-.363)*1.297)*front;
    float rim=exp2(-abs(d)*13.337)*front;
    float2 coord=GetNormalizedScreenSpaceUV(i.pos);
    float2 grad=normalize(float2(ddx(r),ddy(r))+1e-6);
    float fringe=1-smoothstep(.81,.999,max(abs(i.shape.x),abs(i.shape.y)));
    float dissolve=pow(saturate(.718*soft+.529*jagged+.167*dust),2.279);
    if (_CameraOpaqueTexture_TexelSize.z>128 && push>.003)
    {
        float2 delta=grad*(push*(.0067+.0148*dissolve)+.0026*arc);
        half3 behind=SampleSceneColor(coord-delta);
        half3 split=SampleSceneColor(coord-delta*.71);
        behind.b=split.b;
        bed=lerp(bed,half4(behind,1),saturate(push*1.213)*(1-.75*bed.a));
    }
    bed.rgb+=ice*(.089*push+.432*rim+.299*arc)*dissolve;
    bed.rgb+=violet*.153*arc;
    return bed*fringe;
}

half4 BernSheet(float2 uv, float frame, float rows, int kind)
{
    float2 cell=float2(fmod(frame,8.0),rows-1-floor(frame/8));
    float2 address=(cell+uv*.964+.018)/float2(8,rows);
    half4 texel=0;
    if(kind==10) texel=SAMPLE_TEXTURE2D_LOD(_Dust,sampler_Dust,address,.39);
    else if(kind==11) texel=SAMPLE_TEXTURE2D_LOD(_Pyre,sampler_Pyre,address,.234);
    else texel=SAMPLE_TEXTURE2D_LOD(_Cinder,sampler_Cinder,address,.336);
    return texel;
}

half4 BernPlume(V i)
{
    int kind=(int)round(i.shape.w);
    float age=i.colour.x, power=i.colour.y, seed=i.colour.z, heat=i.colour.w;
    float2 st=i.shape.xy;
    float2 uv=st*.5+.5;
    float edge=saturate((1-max(abs(st.x),abs(st.y)))*7.192);
    float depth=1;
    if(_CameraDepthTexture_TexelSize.z>128)
    {
        float raw=SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos));
        float sceneZ=LinearEyeDepth(raw,_ZBufferParams);
        depth=saturate((sceneZ-LinearEyeDepth(i.pos.z,_ZBufferParams))*2.681);
    }
    float strength=power*edge*depth;
    float rows=kind==11?6:8;
    float exact=age*(rows*8-1);
    float frame=floor(exact);
    float n=noise(i.p*float3(2.73,1.66,3.294)+float3(seed,-_Ruin*4.51,3.138));
    float curl=noise(i.p*float3(6.56,3.749,5.541)+float3(.649,-_Ruin*8.335,seed)+n);
    uv.x+=.069*(n-.47)*edge;
    uv.y+=.086*(curl-.52)*edge;
    half4 map=0;
    if(_Sheets>.5)
    {
        half4 a=BernSheet(uv,frame,rows,kind);
        half4 b=BernSheet(uv,min(rows*8-1,frame+1),rows,kind);
        map=lerp(a,b,frac(exact));
    }
    else
    {
        float f=saturate(1-dot(st,st))*saturate((n+.291*curl-.334)*2);
        map=half4(f,f*f,f,f);
    }
    if(kind==10)
    {
        float light=saturate(map.r*2.263);
        float spark=exp2(-abs(_Ruin-.276)*6.18);
        float w=saturate(.67+.581*curl-.316*n);
        float opacity=map.a*strength*w;
        half3 smoke=lerp(half3(.003,.003,.017),half3(.037,.057,.138),light);
        smoke+=half3(.029,.13,.482)*(1-uv.y)*spark*light*(heat+curl);
        smoke+=half3(.149,.055,.267)*heat*(1-uv.y)*(1-age)*n;
        return half4(smoke,1)*opacity;
    }
    float density=kind==11? map.a*strength:strength;
    float surface=map.r*(.843+.419*n);
    float inner=map.g*(.671+.631*curl);
    half3 tint=lerp(half3(.207,.011,.757),half3(.017,.33,1.482),seed);
    half3 fire=tint*(.663*surface+.431*inner);
    fire+=half3(.061,.671,1.729)*inner;
    fire+=half3(.726,1.368,2.741)*map.b;
    fire*=.519+.544*heat;
    float extinction=kind==11?(1-saturate(surface*1.333))*.571:0;
    return half4(fire,extinction)*density;
}

half4 BernPressure(V i)
{
    float phase=i.shape.x;
    float impulse=i.colour.x;
    float wave=i.shape.z;
    float grain=noise(i.p*1.271-float3(0,_Ruin*4.37,.731));
    float fine=noise(i.p*5.167+grain*1.629+_Ruin*1.037);
    float dust=saturate(grain*.768+fine*.729-.268);
    float x=phase-.336+(fine-.5)*.196+.113*(grain-.478);
    float wake=exp2(-8.139*abs(x));
    float crest=exp2(-27.931*abs(x));
    float tail=exp2(-6.719*abs(x+.119));
    float lip=exp2(-44.613*abs(x-.121))*(.318+.79*fine);
    float rolling=.156+.782*wave+.371*i.colour.y;
    float edge=smoothstep(.0,.139,phase)*(1-smoothstep(.764,.984,phase));
    float fade=edge*impulse;
    half3 ice=half3(.183,.946,2.096);
    half3 indigo=half3(.154,.146,.689);
    half3 mist=lerp(half3(.003,.006,.023),half3(.071,.181,.391),grain*grain);
    float foam=dust*(.181+.82*dust)*rolling;
    float body=saturate((.326*tail+.738*wave)*(.471+.433*dust));
    half3 c=ice*(.331*wake+.743*crest+.541*lip)*(.141+.923*foam);
    c+=indigo*(.476*tail*foam+.251*wave*wave*dust);
    c+=mist*body;
    return half4(c,body)*fade;
}
#endif
