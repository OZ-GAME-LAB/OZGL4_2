float2 eclipseCoords(float2 uv){return float2(uv.x,1-uv.y)*float2(1045,1505);}
float2 eclipseUV(float2 xy){return float2(xy.x/1045,1-xy.y/1505);}
float3 eclipseGrain(float2 pos)
{
    // A tile of leather from the blank cheek, with reflected repeat at the sides.
    float2 tile=abs(frac(pos/float2(206,102)+.28)-.5)*float2(206,102);
    return tex2D(_MainTex,eclipseUV(float2(206,362)+tile)).rgb;
}
float4 eclipseFlap(float4 cap,float2 uv)
{
    // Keep the full outer silhouette, flap and bottom of the case at a single
    // density. The cap sits on a leather welt just above the fixed mana rail.
    float2 pos=eclipseCoords(uv);
    float dx=abs(pos.x-522.5);
    if(pos.y<434)return cap;
    float2 body=uv+float2(0,42.0/1505);
    if(pos.y>=589) return tex2D(_MainTex,body);
    float4 back=tex2D(_MainTex,body);
    float side=smoothstep(381,422,dx);
    float4 shell=tex2D(_MainTex,uv+float2(0,(42.0/1505)*smoothstep(435+12*side,513+75*side,pos.y)));
    float inset=pos.y-(481-.00033*dx*dx);
    float4 result=inset<0 ? cap : back;
    if(inset>=-2 && inset<42) {
        float3 napa=eclipseGrain(float2(pos.x,12+inset));
        float fade=smoothstep(1,20,inset);
        float rib=inset-24;
        float3 leather=(.039+.36*fade)*napa+float3(.001,.0007,.0011);
        float3 thread=lerp(float3(.043,.019,.008),float3(.132,.069,.034),.5+.5*cos(pos.x*.013));
        float len=abs(frac((dx+rib*.37)*.089)-.5);
        leather+=thread*(1-smoothstep(.54,1.5,abs(rib)))*(1-smoothstep(.24,.434,len));
        leather*=1-.54*exp(-abs(rib+4)*.51);
        leather+=float3(.020,.016,.022)*exp(-abs(rib-3.2)*.97);
        float3 band=lerp(leather,back.rgb,smoothstep(37,42,inset));
        result=lerp(cap,float4(band,1),smoothstep(-2,.8,inset));
    }
    return lerp(result,shell,smoothstep(304,368,dx));
}
// Six leaves above seven counter-moving leaves. Each crescent runs on a
// separate hinge. A change of angle moves both its centre and its cut edge.
// The leading edge covers the trailing edge of the next leaf at all times.
float3 eclipseLeaves(float3 beneath,float2 p,float r,float az,float hinge,float travel,
                     float cut,float sense,float phase,float turn,float recess,float aa,float power)
{
    float2 centre=float2(hinge+travel*cos(turn),travel*sin(turn));
    float range=length(centre);
    if(r+range<=cut-aa)return beneath;
    float pitch=6.2831853/(6+recess);
    float span=acos(clamp((cut*cut-r*r-range*range)/max(2*r*range,.0001),-1,1));
    float angle=sense*az-atan2(centre.y,centre.x)+phase;
    float local=frac((angle+span)/pitch)*pitch-span;
    float2 d=float2(r*cos(local)+range,r*sin(local));
    float face=length(d)-cut;
    float next=cut-sqrt(max(.0001,r*r+range*range+2*r*range*cos(local-pitch)));
    if(face < -aa)return beneath;
    float2 normal=-normalize(d);
    float orientation=az-local*sense;
    float2 across=float2(cos(orientation),sin(orientation));
    float2 edge=across*normal.x+sense*float2(-across.y,across.x)*normal.y;
    float2 pin=float2(cos(orientation-sense*atan2(centre.y,centre.x)),sin(orientation-sense*atan2(centre.y,centre.x)))*hinge;
    float2 grainUV=p-pin;
    float2 grain=float2(dot(grainUV,across),dot(grainUV,float2(-across.y,across.x)));
    float3 leather=eclipseGrain(112+grain*197);
    leather=.69*leather+.31*eclipseGrain(grain.yx*323+grain*78);
    float where=dot(p,float2(-.31,-.91));
    float room=.48+.48*where;
    float light=saturate(dot(edge,float2(-.54,-.82))*.5+.5);
    float reflection=dot(p+float2(.26,.38),edge)-.13;
    float window=exp2(-16*reflection*reflection);
    float shadow=.033+.967*smoothstep(.002,.109,next);
    float curl=smoothstep(.025,.24,face);
    float3 oxide=lerp(float3(.005,.0046,.0068),float3(.002,.0013,.007),recess);
    float3 plate=oxide+leather*(.62-.26*recess);
    plate*=room*(.62+.39*curl);
    plate+=float3(.194,.194,.224)*window*room*room*(.5+light)*(.31+.69*curl);
    plate+=float3(.014,.012,.021)*exp2(-1230*(face-.059)*(face-.059))*room;
    float grainMark=saturate(21*leather.r);
    float w=lerp(.038,.021,recess)*(.92+.24*grainMark);
    float roll=saturate(face/w);
    float3 edgeMetal=lerp(float3(.536,.281,.107),float3(.33,.245,.144),recess);
    float acrossRim=.36+.2*dot(edge,across)+.14*light;
    float facet=exp2(-32*(roll-acrossRim)*(roll-acrossRim));
    float burn=pow(saturate(dot(edge,float2(.49,-.871))*.5+.5),9);
    float3 gold=edgeMetal*(.10+.52*light+.24*window+.28*burn);
    gold+=(edgeMetal*1.27+.14)*facet*(.39+2.30*window+1.01*light);
    gold+=float3(1,.88,.61)*burn*.85*(1-roll);
    gold*=(.44+.55*room)*(.51+.54*grainMark)*(.43+.57*smoothstep(-aa,.01,face));
    gold*=.57+.5*pow(saturate(1-roll),.34)+.31*pow(saturate(.33-dot(p,edge)),4.0);
    gold+=float3(.743,.63,.41)*exp2(-115*(roll-.154)*(roll-.154))*(.10+light);
    gold+=(float3(.9,.66,.31)*exp2(-340*(local+.45)*(local+.45)))*power*facet;
    float3 visible=lerp(plate,gold,1-smoothstep(w-aa,w+aa,face));
    visible*=shadow*(1-.24*recess);
    // A leaf covers the one below, depositing its cast shadow just inside the hole.
    return lerp(beneath*(.28+.72*smoothstep(-.006,.094,-face)),visible,smoothstep(-aa,aa,face));
}
float3 eclipseVault(float3 original,float2 uv,float t,float power)
{
    float2 pix=float2(uv.x,1-uv.y)*float2(1045,1505);
    float x=pix.x-518;
    float brow=217+.001312*x*x-pix.y;
    float bezel=length(float2(x/192,(pix.y-189)/183));
    float2 p=float2(x/192,(pix.y-153)/192);
    float r=length(p);
    float aa=clamp(.61*fwidth(r),.0048,.026);
    if(bezel>=1.012 || brow < -2)return original;
    float a=atan2(p.y,p.x+.00001);
    float first=smoothstep(.016,.424,t)*(1-smoothstep(.565,.978,t));
    float second=smoothstep(.103,.488,t)*(1-smoothstep(.561,.897,t));
    // On the long rest beat only the inner row parts enough to show
    // a sliver of starlight. A fresh touch uses the full shutter travel.
    float rest=_Rest.w*(1-power);
    first=max(first,.141*rest);
    second=max(second,.218*rest*rest);
    // Matte black cabochon with a narrow backlit crescent. Light is
    // occluded by the metal, never painted over the brow or surrounding air.
    float2 q=p;
    float rr=length(q);
    float2 sphere=q*min(1,.364/max(.01,rr));
    float3 enamel=tex2D(_MainTex,eclipseUV(float2(516,152)+sphere*189)).rgb;
    float limb=rr-.401;
    float sun=saturate(.43-.93*q.x-.84*q.y);
    float grain=saturate(18*eclipseGrain(pix).r);
    float3 field=float3(.002,.001,.009)+float3(.014,.019,.092)*sun*(.3+.7*grain);
    // Enamel flecks stay inlaid in the backplate. Nothing is emitted.
    float2 e=p*16+sin(p.yx*3.13)*.37;
    float2 n=floor(e);
    float3 seed=frac(float3(n.xyx)*float3(.1373,.1639,.0973));
    seed+=dot(seed,seed.yzx+19.71);
    seed=frac((seed.xxy+seed.yxx)*seed.zyx);
    float2 fleck=frac(e)-.5-(seed.xy-.5)*.65;
    float v=dot(fleck,fleck);
    field+=float3(.44,.55,1)*smoothstep(.581,1,seed.z)*exp2(-83*v)*(.24+sun*.31)*(.98+.38*rest*cos(4*a+2.2*_Rest.z));
    float3 c=lerp(enamel,field,smoothstep(-aa,aa,limb));
    float crescent=a+2.74-1.60*smoothstep(.184,.835,t)+.55*rest*_Rest.z;
    float flare=exp2(-180*crescent*crescent);
    float3 copper=float3(1,.413,.093)*sun;
    c+=copper*exp(-abs(limb)*25)*(.003+.46*second);
    c+=(copper+.053)*exp2(-limb*limb*5300)*(.038+1.33*second);
    c+=float3(1,.69,.37)*flare*exp2(-limb*limb*577)*second;
    c=eclipseLeaves(c,p,r,a,.861,.958,.89,1,.456-.245*second,2.58+.144*second,1,aa,power);
    c=eclipseLeaves(c,p,r,a,.874,1.041,.958,-1,.26-.23*first,2.525+.362*first,0,aa,power);
    float shading=smoothstep(-2,23,brow)*(.57+.43*(1-smoothstep(.9,1,bezel)));
    c*=.18+.82*shading;
    float mask=smoothstep(-2,2,brow)*(1-smoothstep(.987,1.008,bezel));
    return lerp(original,c,mask);
}
