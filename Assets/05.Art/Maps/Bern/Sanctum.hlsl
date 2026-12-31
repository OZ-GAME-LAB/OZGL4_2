#ifndef VESPERS_GLYPHS
#define VESPERS_GLYPHS
float2 rot2(float2 q,float a)
{
    float s,c;
    sincos(a,s,c);
    return float2(c*q.x-s*q.y,s*q.x+c*q.y);
}
float hash2(float2 q)
{
    float3 h=frac(q.xyx*float3(.1031,.1030,.0973));
    h+=dot(h,h.yzx+33.33);
    return frac((h.x+h.y)*h.z);
}
float noise2(float2 p)
{
    float2 cell=floor(p), f=frac(p);
    f=f*f*(3.0-2.0*f);
    return lerp(lerp(hash2(cell),hash2(cell+float2(1,0)),f.x),
                lerp(hash2(cell+float2(0,1)),hash2(cell+1),f.x),f.y);
}
float arc(float2 p,float r) { return abs(length(p)-r); }
float seg(float2 q,float2 a,float2 b)
{
    float2 u=q-a,v=b-a;
    return length(u-v*saturate(dot(u,v)/max(dot(v,v),.00001)));
}
float cut(float d,float w,float a)
{
    return 1-smoothstep(w-a, w+a,d);
}
float lobes(float2 q,float parts)
{
    float t=atan2(q.y,q.x+.000001);
    return (frac(t*parts/(2*PI)+.5)-.5)*(2*PI/parts);
}
float2 fold(float2 p,float parts)
{
    float t=lobes(p,parts);
    return float2(cos(t),sin(t))*length(p);
}
float facet(float2 q){ return abs(q.x)*.88+abs(q.y)*.54; }
// Four crests use the same scale as the etched circles and the stitched flags.
float crest(float2 p,int arm)
{
    float2 q=float2(abs(p.x),p.y);
    float d;
    if(arm==1)
    {
        d=seg(q,float2(0,-.55),float2(0,.59))-.023;
        d=min(d,seg(q,float2(0,.74),float2(.11,.49))-.024);
        d=min(d,seg(q,float2(.11,.49),float2(0,.34))-.022);
        d=min(d,seg(q,float2(.09,.19),float2(.34,.24))-.023);
        d=min(d,seg(q,float2(.34,.24),float2(.26,-.2))-.024);
        d=min(d,seg(q,float2(.26,-.2),float2(.045,-.44))-.025);
        d=min(d,seg(q,float2(.07,-.115),float2(.22,.04))-.019);
    }
    else if(arm==3)
    {
        d=seg(q,float2(0,-.59),float2(0,.2))-.024;
        d=min(d,abs(facet(q-float2(0,.334))-.112)-.024);
        d=min(d,seg(q,float2(0,.03),float2(.27,.3))-.029);
        d=min(d,seg(q,float2(.27,.3),float2(.21,.58))-.021);
        d=min(d,length(q-float2(.21,.59))-.042);
        d=min(d,seg(q,float2(0,-.12),float2(.16,.01))-.019);
        d=min(d,length(q-float2(0,.68))-.038);
    }
    else
    {
        float w=arm==2?.166:.079;
        d=seg(q,float2(0,-.53),float2(0,.53))-.021;
        d=min(d,seg(q,float2(w,-.18),float2(w,.37))-.022);
        d=min(d,seg(q,float2(w,.37),float2(0,.68))-.022);
        float2 tip=arm==2?float2(.39,-.039):float2(.277,-.14);
        d=min(d,seg(q,float2(0,-.167),tip)-.028);
        d=min(d,seg(q,tip,tip+float2(-.044,.103))-.026);
        if(arm==2)
        {
            d=min(d,seg(q,float2(.02,.01),float2(.16,.19))-.022);
            d=min(d,seg(q,tip,float2(.12,-.27))-.021);
        }
    }
    return min(d,abs(facet(q-float2(0,-.585))-.058)-.018);
}
// The lead strips in the rose window also cast the pattern on the chapel floor.
void WindowLead(float2 p, out float r, out float rose, out float metal, out float pattern, out float dome)
{
    float2 q=float2(abs(p.x),p.y);
    dome = length(float2(q.x+1.02,max(0,q.y-.296)*1.93))-2.017;
    float2 pane=p*float2(.985,1.88)-float2(0,.67);
    r=length(pane);
    float2 petals=fold(rot2(pane,PI*.5),8);
    float2 glass=fold(pane,16);
    rose=abs(r-.496);
    float petal=min(abs(r-.163),min(abs(r-.602),abs(length(petals-float2(.319,0))-.13)));
    float accent=abs(facet(pane*float2(.79,1))-.089);
    rose=min(rose,min(petal,accent));
    float lead=min(rose,max(abs(glass.y),.529-r));
    float2 l=float2(abs(p.x),p.y);
    float key=seg(l,float2(.011,-1),float2(.011,-.042));
    key=min(key,seg(l,float2(.633,-1),float2(.633,.417)));
    float rib=abs(length(float2(l.x+.003,max(l.y+.22,0)*1.9))-.619);
    pattern=abs(frac((l.x+l.y*1.91)*2.55)-.5);
    pattern=min(pattern,abs(frac((l.x-l.y*1.91)*2.55)-.5));
    metal=min(lead,min(max(min(rib,key),.62-r),abs(dome+.072)));
}
#endif
