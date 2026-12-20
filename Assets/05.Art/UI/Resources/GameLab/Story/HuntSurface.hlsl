#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
#include "HuntImpact.cginc"

TEXTURE2D(_MainTex);
SAMPLER(sampler_MainTex);
float4 _MainTex_TexelSize;
float4 _ClipRect, _Region;
float4 _Hit, _Zone;

#ifdef HUNT_PACKS
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
// The original zoom function samples only the current graphic, in atlas space.
float4 HitClip(float3 a){return float4((a.xy-.5)*float2(2,2*_ProjectionParams.x),.5,1);}
float3 HitView(float3 a){return float3(0,0,-1000);}
#define TransformWorldToHClip HitClip
#define TransformWorldToView HitView
#define _CameraOpaqueTexture _MainTex
#define sampler_CameraOpaqueTexture sampler_MainTex
#define _CameraOpaqueTexture_TexelSize _MainTex_TexelSize
#include "Assets/ThirdParty/StoryLight/Resources/GameLab/Story/ThreadLight/Vefects_Radial_Zoom_Blur_URP.hlsl"
#undef _CameraOpaqueTexture_TexelSize
#undef sampler_CameraOpaqueTexture
#undef _CameraOpaqueTexture
#undef TransformWorldToView
#undef TransformWorldToHClip
#include "Assets/ThirdParty/GameLabStory/Common.cginc"
#endif

struct Attr { float4 vertex:POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; };
struct Vary { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; float2 local:TEXCOORD1; float2 p:TEXCOORD2; };
Vary vert(Attr v)
{
    Vary o;
    o.clip=TransformObjectToHClip(v.vertex.xyz);
    o.p=HuntFrame(o.clip);
    o.local=v.vertex.xy;
    o.uv=v.uv;
    o.tint=v.tint;
    return o;
}

half4 Skin(float2 uv){return SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,uv,0.);}

float3 Trail(float2 uv,float2 offset)
{
#ifdef HUNT_PACKS
    return Vefects_Radial_Zoom_Blur_URP(uv,float3(uv+offset*2.,0),.5,16.).rgb;
#else
    float3 sum=0;
    [unroll] for(int k=0;k<12;k++)sum+=Skin(uv+offset*(k/11.)).rgb;
    return sum/12.;
#endif
}

// A capillary ripple in the reflected light under the pebble. Its projected
// ellipse runs behind the stone, never across the finger or the subtitles.
float3 WetStone(float2 uv,float2 p,float3 orig)
{
    float2 px=p*float2(1920,1080);
    float2 local=px-_Hit.xy;
    float2 shadowAt=(local+float2(0,60))/float2(41,12);
    float3 dry=orig*lerp(1.,float3(.46,.47,.50),exp(-dot(shadowAt,shadowAt))*_Hit.z);
    float2 plane=local*float2(1.,2.53);
    float r=length(plane), age=_Hit.w;
    float x=saturate(age/.63);
    float distanceToFront=r-(63.+184.*(1.-pow(1.-x,1.85)));
    float f=smoothstep(0.,.052,age)*(1.-smoothstep(.14,.608,age));
    float lag=distanceToFront+20.;
    float crest=5.*f*(exp(-.0055*distanceToFront*distanceToFront)-.47*exp(-.006*lag*lag));
#ifdef HUNT_PACKS
    float2 d=Unity_NormalFromHeight_Tangent(crest,1.,float3(plane,0),float3x3(1,0,0,0,1,0,0,0,1)).xy;
#else
    float2 ds=float2(ddx(plane.x),ddy(plane.y));
    float2 d=normalize(float3(-float2(ddx(crest),ddy(crest))*sign(ds)/max(abs(ds),.00001),1.)).xy;
#endif
    float vis=smoothstep(56.,82.,r)*smoothstep(524.,563.,px.y);
    float2 stone=px-float2(1098,568);
    float2 rotated=mul(float2x2(.89,-.453,.453,.89),stone);
    vis*=smoothstep(.98,1.27,length(rotated/float2(73.,44.)));
    vis*=smoothstep(987.,1053.,px.x)*(1.-smoothstep(713.,732.,px.y));
    float2 bend=HuntTangent(d*float2(8./1920.,10./1080.),p,uv);
    float plume=max(.0,d.y*.55+d.x*.18);
    float light=exp(-.00012*(px.x-1205.)*(px.x-1205.));
    float3 glint=lerp(float3(.165,.29,.39),float3(.79,.37,.14),light);
#ifndef UNITY_COLORSPACE_GAMMA
    glint=SRGBToLinear(glint);
#endif
    float3 relit=Skin(uv+bend).rgb*(1.-max(0.,-d.y)*.44)+glint*plume;
    return lerp(dry,relit,vis*saturate(f*2.));
}

// Finger pressure in the glove. Keep the guard, hilt and metal tip rigid.
// Each knuckle opens from its base and tightens towards the handle in sequence.
half3 LastGrip(float2 uv, half3 base)
{
    float2 p=float2(uv.x,1.-uv.y)*float2(1920,1080);
    float grip=0., light=0.;
    float2 delta=0.;
    [unroll] for(int k=0;k<4;k++){
        float2 joint=float2(809.+56.*k,434.-33.*k+4.*k*k);
        float2 local=p-joint;
        float a=dot(local,float2(.86,-.51)),b=dot(local,float2(.51,.86));
        float x=saturate(1.-abs(a)/68.);
        float weight=x*x*(3.-2.*x)*smoothstep(-69.,-24.,b)*(1.-smoothstep(13.,108.,b));
        float t=_Hit.w-.041*k;
        float opening=smoothstep(.077,.46,t)*(1.-smoothstep(.503,.732,t));
        float press=smoothstep(.586,.716,t)*(1.-smoothstep(.731,.978,t));
        float shift=(17.-3.*k)*opening-6.*press;
        delta+=float2(-.32,-.95)*weight*shift;
        grip+=weight;
        light+=weight*(.115*opening-.215*press);
    }
    float2 thumb=(p-float2(1098,501))/float2(54,77);
    float weight=1.-smoothstep(.16,1.,length(thumb));
    float relax=smoothstep(.09,.524,_Hit.w)*(1.-smoothstep(.557,.793,_Hit.w));
    delta+=float2(6,-6)*relax*weight;
    float2 readUV=uv-delta/float2(1920,-1080);
    return Skin(readUV).rgb*(1.+light);
}

// A bead of blood has been hanging on this exact fibre since the vault.
// Preserve the drawn reflection as the neck narrows and the bead falls.
half3 ReleaseBead(float2 uv,half3 original)
{
    float2 p=float2(uv.x,1.-uv.y)*float2(1920,1080);
    float dt=max(0.,_Hit.w-.305);
    if(dt==0. || p.x<888. || p.x>1078. || p.y<511.)return original;
    float pinch=smoothstep(0.,.282,dt);
    float freeFall=saturate((dt-.282)/.372);
    float2 pos=p-float2(980.,698.);
    float y=p.y;
    float breadth=16.+46.*smoothstep(541.,688.,y);
    float halfwidth=abs(pos.x-3.*(1.-smoothstep(523.,668.,y)));
    float erased=(1.-smoothstep(breadth,breadth+9.,halfwidth))*smoothstep(511.,520.,y)*(1.-smoothstep(773.,782.,y));
    float2 a=float2((980.-breadth-15.)/1920.,uv.y);
    float2 b=float2((980.+breadth+15.)/1920.,uv.y);
    float3 velvet=lerp(Skin(a).rgb,Skin(b).rgb,smoothstep(-breadth,breadth,pos.x));
    float3 fixedLayer=lerp(original,velvet,erased);
    float travel=22.*pinch+602.*freeFall*freeFall;
    float2 local=pos-float2(-7.*freeFall,travel);
    float roundness=smoothstep(0.,.205,freeFall);
    float w=1.-.065*pinch+.102*roundness;
    float stretch=1.+.13*pinch-.21*roundness;
    float2 q=local/float2(w,stretch);
    float neck=1.-smoothstep(-149.,-66.,q.y);
    float pull=neck*(travel+188.*(1.-stretch))*(1.-smoothstep(0.,.16,freeFall));
    q.y+=pull;
    float cy=q.y;
    float center=3.*(1.-smoothstep(-176.,-50.,cy));
    float narrow=1.-.83*pinch*neck;
    float taper=lerp(10.,25.,pow(saturate((cy+177.)/79.),2.));
    taper+=34.*smoothstep(-105.,-4.,cy);
    float lower=59.*sqrt(saturate(1.-pow(saturate((cy-8.)/65.),2.)));
    float radius=cy<0.?taper:lower;
    float cap=59.*sqrt(saturate(1.-pow(saturate((6.-cy)/97.),2.)));
    float width=cy<6.?lerp(radius*narrow,cap,roundness):radius;
    float axis=(q.x-center*lerp(narrow,0.,roundness))/max(1.,width);
    float2 source=float2(980.+center+axis*radius,cy+698.);
    float softness=1.-smoothstep(max(0.,width-1.8),width+1.15,abs(axis)*width);
    float alpha=softness*smoothstep(-186.,-180.,cy)*(1.-smoothstep(70.,74.,cy));
    alpha*=smoothstep(.07,1.9,width);
    float3 bead=Skin(float2(source.x/1920.,1.-source.y/1080.)).rgb;
    return lerp(fixedLayer,bead,alpha);
}

half4 frag(Vary i):SV_Target
{
    half4 c=Skin(i.uv);
    if(_Zone.x>5.5){
        c.rgb=ReleaseBead(i.uv,c.rgb);
    }else if(_Zone.x>4.5){
        c.rgb=LastGrip(i.uv,c.rgb);
    }else if(_Zone.x>3.5){
        c.rgb=WetStone(i.uv,i.p,c.rgb);
        c.a=1;
    }else{
        float2 d=(i.p-_Hit.xy)*float2(1.77777778,1);
        float r=length(d);
        float lens=smoothstep(_Zone.z,_Zone.w,r);
        float2 tangent=HuntTangent(i.p-_Hit.xy,i.p,i.uv);
        float mask=1.-smoothstep(.59*_Zone.y,_Zone.y,r);
        float shield=1.-smoothstep(.53,.65,i.p.x)*(1.-smoothstep(.155,.27,i.p.y));
        if(_Zone.x>2.5){
            float blade=(1.-smoothstep(.054,.125,abs(d.y+.50*d.x)))*smoothstep(-.075,.04,d.x);
            mask*=.98*(1.-blade);
            lens*=(1.-smoothstep(.54,.93,r))*(1.-smoothstep(.50,.59,i.p.x))*(1.-smoothstep(.79,.92,i.p.y));
            shield*=min(1.-smoothstep(.766,.829,i.p.y),lerp(1.,smoothstep(.055,.094,abs(i.p.x-.5)),smoothstep(.685,.738,i.p.y)));
        }else mask*=.92*(.63+.37*smoothstep(-.045,.048,d.y+.04));
        float2 from=float2(0.,0.),to=float2(1.,1.);
        if(_Zone.x<1.5){
            from=_Region.xy+.5*_MainTex_TexelSize.xy;
            to=_Region.zw-.5*_MainTex_TexelSize.xy;
        }
        float2 move=tangent*HuntPressure(r,_Zone.y,_Hit.z);
        half4 pulled=Skin(clamp(i.uv+move,from,to));
        c.rgb=lerp(c.rgb,pulled.rgb,mask*shield*min(1.,pulled.a*2.));
        UNITY_BRANCH if(lens*shield*_Hit.w>.000001 && c.a>.002){
            float2 trail=clamp(i.uv-tangent*_Hit.w,from,to)-i.uv;
            c.rgb=lerp(c.rgb,Trail(i.uv,trail),lens*shield);
        }
    }
#ifdef UNITY_UI_CLIP_RECT
    float2 inside=step(_ClipRect.xy,i.local)*step(i.local,_ClipRect.zw);
    c.a*=inside.x*inside.y;
#endif
    return c*i.tint;
}
