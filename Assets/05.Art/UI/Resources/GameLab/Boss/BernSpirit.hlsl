#ifndef BERN_SPIRIT_INCLUDED
#define BERN_SPIRIT_INCLUDED

TEXTURE2D(_Wisps);
SAMPLER(sampler_Wisps);

// Use the same space and clock on the animated armour, cloth and both wings.
// x = density, y = rising threads, z = fine horizontal bands, w = travelling crest.
float4 BernSpirit(float3 p, float age, float t)
{
    float2 uv = float2(p.x*.829 - p.z*.56, p.y + p.z*.098);
    float2 current = uv*float2(.189,.157)+age*float2(.027,-.169);
    float3 low = SAMPLE_TEXTURE2D(_Wisps,sampler_Wisps,current).rgb;
    float2 streaks = uv*float2(.643,.239) + float2(-age*.073,-age*.495);
    float3 high = SAMPLE_TEXTURE2D(_Wisps,sampler_Wisps,streaks+low.rg*.282).rgb;
    float density = smoothstep(.071,.796,low.r*.46+high.g*.39+high.b*.15);
    float f = high.r+low.b*.213;
    float vein = exp2(-18.41*abs(f-.573))*(.43+.77*density);
    float rows = p.y*8.42 - age*1.97;
    float band = .5+.5*cos(6.283185*rows);
    band *= 1-smoothstep(.19,.671,fwidth(rows));
    float h = p.y-(t+1.637)*10.861 + .33*(high.g-.5);
    float crest = exp2(-1.61*abs(h))+.72*exp2(-12.8*abs(h));
    return float4(density,vein,band,crest);
}

// Linear, premultiplied colours. The hollow centre absorbs a little of the
// distant stone. The light on the contours is emitted independently.
half4 BernVeil(float4 flow, float opacity, float aura, float rim, float detail)
{
    float fog = flow.x;
    float sweep = flow.w*(.26+.74*fog);
    float scan = flow.z*(.036+.29*sweep);
    float body = opacity*(.623+.357*fog+.119*flow.z);
    half3 deep = half3(.011,.004,.043);
    half3 dusk = half3(.201,.037,.679);
    half3 ice = half3(.052,.419,1.459);
    half3 edge = lerp(half3(.208,.116,1.18), half3(.109,.812,1.776),fog);
    half3 c = deep*body;
    c += dusk*(.044+.161*fog*fog+.089*flow.y+detail*.293);
    c += ice*(.074*flow.y+scan+detail*.293+.069*sweep);
    c += edge*rim*(.419+.683*fog+.296*flow.z+.484*sweep);
    c += half3(.367,.318,1.357)*sweep*(.117+.112*flow.y);
    return half4(c*aura,saturate(body));
}

#endif
