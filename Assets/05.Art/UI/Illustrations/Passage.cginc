// The aqueduct is occluded by the low mist. Water and the stone rim never share UV displacement.
float3 source(float2 p)
{
    return tex2Dlod(_MainTex,float4(p.x/1672.,1-p.y/941.,0,.21)).rgb;
}
float2 wakeAt()
{
    return float2(1529+27*sin(.262*tm)+6*cos(.703*tm),809+7*cos(.49*tm)+4*cos(tm*.82));
}
float2 landing() { return float2(1278,736); }
float phaseOfLeaf() { return fmod(tm+1.26,14.82); }
float waterMask(float2 p)
{
    float x=(p.x-1386)*.001;
    float edge=602+291*x*x+118*x*x*x*x;
    float hi=smoothstep(5,21,p.y-edge);
    float low=1-smoothstep(802,817,p.y-.354*(p.x-699));
    return hi*low*smoothstep(696,732,p.x);
}
float ripple(float2 d,float start)
{
    float clock=max(0,start);
    float r=length(d*float2(1,4.59));
    float q=r-116*clock;
    return smoothstep(0,.24,start)*bell(q/54)*exp2(-clock*.715)*sin(.126*q);
}
float2 place(float2 uv,int id,inout float4 light)
{
    float2 p=uv*page;
    float2 q=uv-.5;
    if(id==1)p=float2(1181,339)+q*float2(876,513);
    if(id==2)p=float2(1089,329)+q*float2(816,526);
    if(id==3||id==4)p=float2(1185,769)+q*float2(978,349);
    if(id==5)
    {
        float roll=.29+.27*sin(tm*.38);
        float2 leaf=twilightRot(q*float2(151,147),roll);
        leaf.y*=.486+.052*sin(tm*.83);
        p=wakeAt()+leaf+float2(0,1.7*sin(2.1*tm+uv.x*2.7));
    }
    if(id==6)p=wakeAt()+q*float2(347,116);
    if(id>=40&&id<80)
    {
        float3 world=twilightPoint(uv,id,tm,0,false);
        p=world.xy;
        light.w=world.z;
    }
    if(id>=80)
    {
        float n=id-80;
        bool close=id==81||id==82;
        float span=8.5+fmod(n*1.83,6.39);
        float f=frac(tm/span+n*.417);
        float clock=tm+n*3.92;
        float x=1705-f*(455+n*49)+68*sin(clock*1.32)+164*cos(n*4.92);
        float y=-107+1190*f+28*cos(clock*1.75);
        float3 a=float3(.83*sin(clock*1.97),clock*(1.76+.12*n),clock*.86+1.07*sin(clock*2.12));
        float scale=close?74:37;
        if(id==80)
        {
            // This leaf touches down, slows on the water, then drifts out of the light.
            float phase=phaseOfLeaf();
            float t=saturate(phase/5.86);
            float floatAge=max(0,phase-5.86);
            float onWater=smoothstep(.936,1,t);
            float2 dest=landing();
            x=lerp(1513,dest.x,t)+sin(13*t-.7)*78*sin(UNITY_PI*t)-13*floatAge;
            y=lerp(-81,dest.y,t)+24*sin(17*t)*sin(UNITY_PI*t)+2*sin(floatAge*3.22)+4*floatAge;
            clock=min(phase,5.86);
            scale=77;
            a=lerp(float3(.8*sin(1.57*clock),clock*2.14,2.7+clock*1.41),
                   float3(1.14,12.5664,10.7-.24*floatAge),onWater);
            light.w=1-smoothstep(6.54,8.88,floatAge);
        }
        float3 v=float3(q*scale,abs(q.x)*scale*.17+q.y*q.y*scale*.15);
        v.yz=twilightRot(v.yz,a.x);v.xz=twilightRot(v.xz,a.y);v.xy=twilightRot(v.xy,a.z);
        p=float2(x,y)+v.xy;
        light.x=.69+.16*cos(a.y)+.055*sin(clock*2.1);
    }
    return p;
}
float4 ground(float2 p)
{
    float3 c=sampleAt(_Clear,p/page,.28).rgb;
    float high=1-smoothstep(141,255,p.y);
    float far=high*(1-smoothstep(1100,1365,p.x));
    float edge=smoothstep(434,740,p.x);
    c=lerp(c,source(p),max(1-edge,far));
    c+=float3(.121,.133,.247)*(.71+.28*sin(tm*.69))*haze(p-float2(790,61),65);
    c+=float3(.138,.078,.045)*(1+.39*arrival(tm))*haze(p-float2(1356,150),float2(202,134));
    return float4(c,1);
}

float4 passage(float2 p)
{
    // Keep the masonry and winding slope of the selected painting. Light can pass through the arches.
    float3 original=source(p);
    float top=149+max(0,1061-p.x)*.71+max(0,948-p.x)*.126;
    top-=saturate((p.x-1212)*.0033)*28;
    float rightWall=1467+max(0,p.y-214)*.29;
    float mask=band(p.y,top-36,top-9,474,552)*band(p.x,687,785,rightWall-14,rightWall+7);
    // Soft windows leave the ridgeline and the pillars intact. Far vapour is retained
    // only inside the actual arch openings and along the rising cloud bank.
    float2 a=(p-float2(1021,374))/float2(34,82);
    float2 b=(p-float2(1255,276))/float2(25,54);
    float2 d=(p-float2(1348,249))/float2(28,53);
    float gap=bell(a.x*a.x*1.43)*bell(a.y*a.y)+bell(b.x*b.x*1.16)*bell(b.y*b.y)+bell(d.x*d.x*1.17)*bell(d.y*d.y);
    float strength=mask*(1-.39*gap);
    float3 rgb=original;
    rgb+=float3(.074,.05,.029)*arrival(tm)*smoothstep(.11,.39,original.r-original.b);
    return float4(rgb,strength);
}

float4 reflection(float2 p,int id)
{
    float strength=waterMask(p);
    if(strength<=0)return 0;
    float2 d=p-wakeAt();
    float2 q=p-landing();
    float touch=phaseOfLeaf()-5.86;
    float drop=ripple(q,touch)+.62*ripple(q,touch-.26);
    float drag=ripple(d, fmod(tm,4.92))*.43;
    float shimmer=sin(.236*p.y+1.83*tm+.013*p.x+sin(.09*p.y-tm));
    float glint=sin(.174*p.y-1.21*tm+1.74*sin(p.x*.03+tm*.5));
    float3 amber=float3(1,.639,.297);
    if(id==4)
    {
        float2 wave=p-float2(1092,788);
        float trace=exp2(-.0097*abs(wave.x)-.016*abs(wave.y));
        float3 c=lerp(float3(.51,.65,.955),amber,smoothstep(1180,1390,p.x));
        float ridge=.24*pow(saturate(drop+drag),2);
        float highlight=.26*pow(saturate(.52*shimmer+.43*glint),5);
        highlight*=haze(p-float2(1500,692),float2(169,62));
        highlight+=trace*(.071+.21*arrival(tm-.92));
        return float4(c,strength*(ridge+highlight));
    }
    float2 st=p;
    st.x+=(1.75*shimmer+sin(.37*p.y+tm)*.78)*lerp(.35,1.,smoothstep(945,1036,p.x));
    st.y+=(1.18*glint+.84*sin(.109*p.y+tm*.93+sin(.021*p.x)))*lerp(.52,1.,smoothstep(955,1021,p.x))+2.71*drop+1.46*drag;
    float3 c=source(st);
    float removeLeaf=haze(st-float2(1554,812),float2(82,51));
    c=lerp(c,sampleAt(_Clear,st/page,.28).rgb,smoothstep(.231,.54,removeLeaf));
    c+=.137*amber*haze(st-float2(1542,690),float2(64,56))*(.6+.36*glint);
    return float4(c,strength);
}
float4 detail(Element i)
{
    int id=i.id;
    float2 p=i.at,uv=i.uv;
    float4 c=0;
    if(id==1)
    {
        float rays=p.x+.63*p.y+8*sin(tm*.51);
        float w=bell((rays-1458)/48)+.39*bell((rays-1572)/15)+.32*bell((rays-1479)/139);
        float light=maskEdge(uv,.27)*(.148+.045*sin(.68*tm)+.166*arrival(tm-.26));
        c=float4(1,.641,.32,w*light);
    }
    else if(id==2)c=passage(p);
    else if(id==3||id==4)c=reflection(p,id);
    else if(id==6)
    {
        float2 d=p-wakeAt();
        float shadow=haze(d-float2(1,7),float2(46,14));
        c=float4(.108,.037,.043,.43*shadow);
    }
    else if(id==5||id>=80)
    {
        float2 atlas=float2(uv.x*.5+((id&1)==1?.5:0),uv.y*.5+.5);
        c=tex2Dlod(_Leaves,float4(atlas.x,1-atlas.y,0,id==5?2.05:2.46));
        c.rgb*=id==5?float3(.764,.603,.572):float3(.985,.864,.816)*i.light.x;
        c.rgb+=float3(.019,.022,.053);
        c.a*=i.light.w;
    }
    else c=twilightInk(uv,id,i.light.w,tm);
    return c;
}
