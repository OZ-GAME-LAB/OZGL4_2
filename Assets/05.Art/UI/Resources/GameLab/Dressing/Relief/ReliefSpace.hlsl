// A joint palette keeps the feather pivots, pulleys and pages rigid while the larger
// leather silhouette deforms with the inventory. Positions are authored in art pixels.
Texture2D<float4> _Joints;
sampler2D _RelicArt;
sampler2D _TheatreParts;
float4 readPlate(float2 uv) {
    float4 t=tex2D(_RelicArt,uv);
#ifndef UNITY_COLORSPACE_GAMMA
    t.rgb=LinearToGammaSpace(t.rgb);
#endif
    return t;
}
float4 _Window; // left, top, 1 / width, 1 / height
float4 _HourCloth;
struct Piece {
    float3 local : POSITION;
    float4 normal : NORMAL;
    float4 ink : TEXCOORD0;
    float joint : TEXCOORD1;
};
struct Polished {
    float4 clip : SV_POSITION;
    float4 pigment : TEXCOORD0;
    float3 pos : TEXCOORD1;
    float3 norm : TEXCOORD2;
};

float4 projectRelief(float3 p) {
    float2 uv=(p.xy-_Window.xy)*_Window.zw;
    float z=.5-p.z*(1./1792.);
#ifdef UNITY_REVERSED_Z
    z=1.-z;
#elif defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
    z=2.*z-1.;
#endif
    return float4(uv.x*2.-1., 1.-2.*uv.y, z, 1.);
}
Polished castRelief(Piece v) {
    int i=(int)v.joint;
    float4 a=_Joints.Load(int3(0,i,0)),b=_Joints.Load(int3(1,i,0)),c=_Joints.Load(int3(2,i,0));
    float4 p=float4(v.local,1.);
    Polished o;
    o.pos=float3(dot(p,a),-dot(p,b),dot(p,c));
    o.clip=projectRelief(o.pos);
    o.pigment=v.ink;
    float3 ca=cross(b.xyz,c.xyz),cb=cross(c.xyz,a.xyz),cc=cross(a.xyz,b.xyz);
    float3 n=float3(dot(ca,v.normal.xyz),dot(cb,v.normal.xyz),dot(cc,v.normal.xyz));
    o.norm=n*rsqrt(max(1e-15,dot(n,n)))*(dot(ca,a.xyz)<0.?-1.:1.);
    return o;
}

float depthRelief(Polished h) : SV_Target {
    float k=h.pigment.z;
    if(k>799.5&&k<801.5){
        if(h.pos.z<29. && (h.pos.x<275. || h.pos.x>749. || h.pos.y<111. || h.pos.y>278.))discard;
        clip(tex2D(_TheatreParts,h.pigment.xy).a-.16);
    }else if(k<.5 || (k>11.5&&k<12.5)){
        if(any(h.pigment.xy<0.)||any(h.pigment.xy>1.))discard;
        clip(tex2D(_RelicArt,h.pigment.xy).a-.16);
    }
    return .5+h.pos.z/1792.;
}

struct MistVertex {
    float3 p : POSITION;
    float4 hue : COLOR;
    float3 code : TEXCOORD0;
};
struct Mist {
    float4 clip : SV_POSITION;
    float4 hue : COLOR;
    float3 code : TEXCOORD0;
};
Mist projectMist(MistVertex v) {
    Mist o;
    o.clip=projectRelief(v.p);
    o.hue=v.hue; o.code=v.code;
    return o;
}
float4 lightMist(Mist v) : SV_Target {
    float2 p=v.code.xy;
    float s=dot(p,p),a;
    float3 c=v.hue.rgb;
    if(v.code.z<.5){
        float e=max(0.,1.-s);
        a=e*e*e*(.28+.72*exp(-s*10.));
    }else if(v.code.z<1.5){
        float d=abs(p.x)*1.07+abs(p.y);
        a=1.-smoothstep(.69,1.,d);
        c*=.63+.37*smoothstep(-.11,.02,p.x);
    }else if(v.code.z<2.5) a=pow(max(0.,1.-p.y*p.y),1.8)*pow(max(.0,sin(3.14159*p.x)),1.4);
    else if(v.code.z<3.5) a=pow(max(0.,1.-sqrt(s)),2.81);
    else a=(.22*exp(-3.*s)+.82*exp(-42.*s))*(1.-smoothstep(.4,1.,s));
    a*=v.hue.w;
    return float4(c*a,a*.79);
}
