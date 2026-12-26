// The velvet arch is an aperture. Scenery and strings sit behind it.
// The fox and crescent pass in front of the entire roof for one leap.
float4 shadeRelief(Polished h):SV_Target{
    pig=h.pigment;world=h.pos;normalView=h.norm;
    if(world.z<29. && (world.x<275. || world.x>749. || world.y<111. || world.y>278.))discard;
    float4 src=tex2D(_TheatreParts,pig.xy);
    clip(src.a-.16);
#ifndef UNITY_COLORSPACE_GAMMA
    src.rgb=LinearToGammaSpace(src.rgb);
#endif
    float3 col=src.rgb;
    if(pig.z<800.5){
        float2 at=world.xy;
        col=speak(gaze(col,at),at);
        float edge=abs(at.x-512.);
        float trim=smoothstep(300.,320.,edge)*(1.-smoothstep(336.,360.,edge));
        float sweep=exp(-sq((at.y-545.-681.*travel+24.*sin(clock.x*2.))/36.));
        col+=float3(.19,.08,.024)*trim*sweep*light*(.22+sheen);
    }else if(world.z<29.){
        float x=world.x-512.;
        float cone=exp(-sq(x/174.)-sq((world.y-241.)/64.));
        col+=float3(.139,.094,.035)*cone*sequence.x*light;
    }
    float oc=shadow(h.clip.xy*_Frame.xy,world.z);
    col*=1.-oc*(world.z<29.?.34:.43);
    float a=smoothstep(.15,.82,src.a);
    return float4(saturate(col)*a,a);
}
