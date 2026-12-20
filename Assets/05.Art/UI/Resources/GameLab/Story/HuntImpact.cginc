#ifndef GAMELAB_HUNT_IMPACT
#define GAMELAB_HUNT_IMPACT

// Map a displacement in the story frame to the tangent axes of this specific
// triangle. The wrist, seam, and flap have different rotations and atlas UVs.
float2 HuntTangent(float2 delta,float2 p,float2 uv)
{
    float2 sx=ddx(p),sy=ddy(p);
    float det=sx.x*sy.y-sx.y*sy.x;
    float2 weight=float2(delta.x*sy.y-delta.y*sy.x,delta.y*sx.x-delta.x*sx.y);
    return (ddx(uv)*weight.x+ddy(uv)*weight.y)*(sign(det)/max(1.e-12,abs(det)));
}

// Fronkon Inflate's radial falloff evaluated in the surface's tangent frame.
// No camera copy, no change to coverage outside the impacted material.
float HuntPressure(float distanceFromHit,float radius,float force)
{
    return -force*(1.-smoothstep(0.,radius,distanceFromHit));
}

float2 HuntFrame(float4 clip)
{
    float2 uv=clip.xy/clip.w;
    return .5+.5*float2(uv.x,-uv.y*_ProjectionParams.x);
}
#endif
