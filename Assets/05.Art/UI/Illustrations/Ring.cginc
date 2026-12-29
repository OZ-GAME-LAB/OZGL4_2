// Restore the stockade behind the spectators. All four standards sample the
// insignia on the selected invitation; the matching poles stay on the plate.
static const float2 fires[10]={
    float2(384,380),float2(1170,382),float2(517,728),float2(84,580),float2(1583,611),
    float2(146,194),float2(440,209),float2(1061,309),float2(1522,206),float2(1642,310)
};
static const float4 pennants[4]={
    float4(705,240,152,112),float4(1075,179,59,126),
    float4(1223,168,153,254),float4(728,711,364,217)
};
float flameSize(int i) {return i==0?79:i==1?94:i<5?103:54;}
float dance(float t,float seed)
{
    return .74+.13*sin(7.39*t+seed)+.096*sin(11.75*t-2.1*seed)
           +.078*cos(14.35*t+seed*1.34)+.047*sin(22.3*t+seed);
}
float2 fan(float2 st,int i,out float energy)
{
    float n=i-11;
    float2 pivot=i==11?float2(140,977):i==12?float2(287,963):
                 i==13?float2(1490,987):float2(1245,996);
    float scale=i==11?.485:i==12?.426:i==13?.432:.477;
    float2 pos=(st-float2(.5,1))*float2(591,887)*scale;
    float phase=tm*(3.82+.191*n)+n*2.64;
    float noise=.5+.5*sin(tm*(.83+.073*n)+n*2.94);
    float push=pow(saturate(.47+.53*sin(phase)),3.)*(.49+.55*noise);
    float shout=pow(saturate(.52+.48*cos(1.08*tm-.44*n)),4);
    float chest=saturate((1-st.y)*1.21);
    float strength=max(push,.76*shout);
    // Local arm turns are anchored at the shoulder. The weight settles back in the hips.
    float side=st.x>.5?1:-1;
    bool both=i==14;
    float x=both?abs(st.x-.5)+.5:st.x;
    float arm=smoothstep(.592,.746,x)*(1-smoothstep(.33,.604,st.y));
    float2 hinge=float2((both?side:1)*.195,-.56)*float2(591,887)*scale;
    float swing=(.166*(.43-strength)+.054*sin(phase*.7+.63))*(both?side:1);
    pos=lerp(pos,hinge+twilightRot(pos-hinge,swing)+float2(0,14-21*strength),arm);
    pos=twilightRot(pos,.019*sin(phase)+.033*cos(.87*phase+n)-.019*strength);
    pos.y+=chest*(5-10*push-10*shout+2.4*sin(phase*.5));
    pos.x+=3.6*sin(phase*.68)*chest;
    if(i==13)pos.x*=-1;
    energy=.81+.17*strength+.071*cos(phase);
    return pivot+pos;
}
float2 place(float2 uv,int id,inout float4 light)
{
    float2 q=uv-.5,p=uv*page;
    if(id==1)p=float2(408,218)+q*float2(865,483);
    if(id==2)p=float2(778,514)+q*float2(1248,318);
    if(id==3||id==4)
    {
        p=(id==3?float2(742,203):float2(1281,205))+q*(id==3?float2(678,128):float2(568,122));
        float amount=1-smoothstep(.11,.69,uv.y);
        p.y+=amount*(4+5.5*sin(4.8*tm+floor(p.x/41)*1.34)+1.7*cos(tm*3.2));
    }
    if((id>=5&&id<=7)||id==10)
    {
        int index=id==10?3:id-5;
        float4 box=pennants[index];
        float slide=1-cos(uv.y*1.57);
        float t=tm*(2.81+.125*index)+index*4.22;
        float gust=sin(t-.84*uv.x-4.9*uv.y)+.51*sin(6.7*uv.y-1.46*t+uv.x*2.7);
        float dist=id==10?13:id==7?19.5:9.8;
        float edge=sin(uv.x*13.51-t*1.52-uv.y*7.85);
        p=box.xy+uv*box.zw;
        p.x+=slide*(dist*gust-2+edge*2.1);
        p.y+=uv.y*uv.y*(3.4*edge+gust*4.4+4.1*sin(uv.x*7-t));
        light.w=1.+.094*gust*uv.y+.123*edge*smoothstep(0,.53,uv.y);
    }
    if(id==8||id==9)
    {
        p=(id==8?float2(1150,295):float2(367,313))+q*float2(199,113);
        p.x+=18*sin(tm*1.39+uv.y*3.2+id);
        p.y+=8*cos(tm*.71+q.x*4.11-id)+q.x*114;
        light.w=sin(tm*1.58+id)*.075+.181;
    }
    if(id>=11&&id<=14)
    {
        float energy;
        p=fan(uv,id,energy);
        light.w=energy;
    }
    if(id==15||id==16)p=(id==15?float2(246,842):float2(1400,852))+q*float2(558,211);
    if(id>=20&&id<40)
    {
        int i=(int)((uint)(id-20)%10u);
        float s=flameSize(i);
        float2 f=fires[i];
        p=f+float2(0,-s*.247)+q*s*(id<30?float2(1.16,1.24):float2(3.73,3.53));
        light.w=dance(tm,i*3.19);
    }
    if(id>=100)
    {
        int n=id-100;
        int i=(int)((uint)n%5u);
        float size=frac(n*.432338+.133);
        float phase=frac(n*.1626+tm*(.41+size*.42));
        float2 d=float2((19+8*size)*sin(phase*7+n*12.6)+14*sin(phase*13+n*4.29)-32*phase,
                           -phase*flameSize(i)*(1.36+.42*size));
        p=fires[i]+d+twilightRot(q,-.24+sin(phase*4+n)*.68)*float2(18,26)*(.54+size*.54);
        light.w=sin(phase*UNITY_PI)*(.7+.28*sin(phase*21));
    }
    return p;
}
float4 ground(float2 p)
{
    float3 old=sampleAt(_MainTex,p/page,.47).rgb;
    float3 sky=sampleAt(_Clear,p/page,.66).rgb;
    // The replacement only fills the regions from which a moving object was lifted.
    float farFlag=band(p.x,680,702,861,902)*band(p.y,218,234,349,376);
    float banners=band(p.x,1031,1074,1383,1431)*band(p.y,139,162,425,468);
    float front=smoothstep(489,531,p.y);
    float3 c=lerp(old,sky,max(front,max(farFlag,banners)));
    c+=float3(.27,.157,.059)*(.53+.18*cos(tm*.59))*haze(p-float2(1131,89),float2(175,87));
    // Cool shadow underneath the crowd, warm bounce by each fire.
    c+=float3(.135,.056,.009)*(.66+.21*sin(6.71*tm))*haze(p-float2(1164,439),float2(185,50));
    c+=float3(.124,.049,.019)*(.7+.25*cos(7.53*tm))*haze(p-float2(386,422),float2(136,49));
    // Thin lashings bind the four corners to their fixed crossbars. A bright edge
    // on the knots catches the firelight even in the small version of the card.
    if(p.y>145&&p.y<269 && p.x>689&&p.x<1385)
    {
        float h=band(p.y,158,162,192,197);
        float dx=min(abs(p.x-1255),abs(p.x-1367));
        float rope=h*(1-smoothstep(2.3,3.1,dx));
        float l=band(p.y,177,180,199,204);
        float sx=min(abs(p.x-1082),abs(p.x-1127));
        rope=max(rope,l*(1-smoothstep(1.1,2.16,sx)));
        float cord=band(p.y,238,242,254,257);
        float cx=min(abs(p.x-710),abs(p.x-852));
        rope=max(rope,cord*(1-smoothstep(2.2,3.1,cx)));
        float braid=sin(p.y*1.28-.67*p.x);
        c=lerp(c,float3(.46,.256,.131)*(.675+.29*braid),rope);
    }
    return float4(c,1);
}
float4 standard(float2 st,int id,float light)
{
    float4 box=pennants[id==10?3:id-5];
    float2 rest=box.xy+box.zw*st;
    float4 c=sampleAt(_MainTex,rest/page,.38);
    float2 uv=st;
    float u=uv.x;
    float v=uv.y;
    float centre=1-abs(2*u-1);
    float t=tm*2.21+id;
    // Catenary between the pegs at the top. The lower selvages are uneven by design.
    float edge=.046*sin(21*u)+.028*sin(67*u+2.3)+.031*sin(111*u+1.53);
    float top=.041+.109*4*u*(1-u);
    float end=.5+.41*centre+edge;
    float opening=band(u,.011,.044,.958,.994);
    if(id==6)
    {
        top=.023+.124*4*u*(1-u);
        end=.87-.32*pow(centre,2.33)+edge;
        opening=band(u,.105-.1*v,.153-.1*v,.935-.096*v,.954-.093*v);
    }
    else if(id==7)
    {
        top=.006+.124*4*u*(1-u);
        end=.964-.138*u+edge;
        opening=band(u,.191-.14*v,.209-.14*v,.934-.235*v,.957-.233*v);
    }
    else if(id==10)
    {
        top=.114-.078*u+.095*4*u*(1-u);
        end=.541+.384*centre+edge;
        opening=band(u,.052-.019*v,.061-.019*v,.946-.032*v,.961-.032*v);
    }
    float red=smoothstep(.008,.075,c.r-max(c.b,c.g));
    float ivory=smoothstep(.31,.67,c.r)*smoothstep(.29,.56,c.g);
    float trim=band(v,top-.044,top+.003,end-.035,end+.014);
    float area=opening*trim;
    c.a=area*saturate(max(red,ivory)+.82*band(v,top,top+.089,end-.13,end));
    float fold=sin(26*u+3*v-2.12*t);
    c.rgb*=light+.074*fold*v;
    c.rgb+=float3(.167,.048,.014)*pow(saturate(fold),3)*v;
    return c;
}
float4 fire(float2 uv,int id,float brightness)
{
    float2 t=2*uv-1;
    float d=dot(t,t);
    float4 result=0;
    if(id>=30)
    {
        float a=brightness*(.21*exp2(-6*d)+.23*exp2(-33*d));
        result=float4(1,.49,.061,a);
    }
    else
    {
        int n=id-20;
        float age=tm+id*1.448;
        float base=1-uv.y;
        float wind=sin(age*6.9+base*14)*.043+.04*sin(age*13.2-uv.y*11);
        float2 pos=uv;
        pos.x+=wind*base+.16*base*base*sin(tm*4.3+id);
        pos.y=.69+(uv.y-.69)*(.97+.143*sin(age*7.)+.112*cos(age*10.1));
        float2 texel=fires[n]+(pos-float2(.5,.7))*flameSize(n)*float2(1.16,1.24);
        float3 lit=sampleAt(_Clear,texel/page,.41).rgb;
        float firelight=smoothstep(.55,.96,lit.r)*smoothstep(.13,.41,lit.r-lit.b);
        float mask=maskEdge(uv,.22)*smoothstep(.25,.49,base);
        float2 q=t+float2(.04,.04);
        float core=haze(q,float2(.3,.55));
        float tongue=saturate(.6+wind*4)*pow(saturate(cos(age*9+uv.y*9+uv.x)),2.);
        float3 glow=lit*(.76+.55*brightness)+float3(.58,.26,.027)*core*(.39+tongue);
        result=float4(glow,saturate(max(firelight,.43*core)*mask));
    }
    return result;
}
float4 detail(Element i)
{
    int k=i.id;
    float2 uv=i.uv,p=i.at;
    float4 c=0;
    if(k==1)
    {
        float x=p.x-p.y*.57;
        float rays=bell((x-435-8*cos(.68*tm))/69)+bell((x-354)/13)+.71*bell((x-329)/24);
        float shade=.68+.32*cos(1.44*tm-sin(p.x*.012));
        c=float4(1,.733,.42,.111*maskEdge(uv,.32)*rays*shade);
    }
    else if(k==2)
    {
        float3 crack=sampleAt(_MainTex,p/page,.51).rgb;
        float l=pow(saturate(cos(tm*1.66-p.x*.005)),4);
        float r=smoothstep(.415,.732,crack.r-crack.b)*maskEdge(uv,.21);
        float seam=haze(p-float2(827,510),float2(136,38));
        c=float4(1,.358+.433*l,.063+.157*l,saturate(r*(.26+.94*l)+seam*(.086+.18*l)));
    }
    else if(k==3||k==4)
    {
        float2 st=(k==3?float2(742,203):float2(1281,205))+(uv-.5)*(k==3?float2(678,128):float2(568,122));
        float3 back=sampleAt(_Clear,st/page,.414).rgb;
        c=float4(back,maskEdge(uv,.231)*.87);
    }
    else if(k==5||k==6||k==7||k==10)c=standard(uv,k,i.light.w);
    else if(k==8||k==9)
    {
        float4 fog=sampleAt(_Vapor,float2(uv.x,.5*uv.y),1.87);
        c=float4(fog.rgb*float3(1.,.725,.59),fog.a*i.light.w*maskEdge(uv,.11));
    }
    else if(k>=11&&k<=14)
    {
        int col=k==11?0:k==12||k==13?1:2;
        c=sampleAt(_Crowd,float2((uv.x+col)/3.,uv.y),1.22);
        c.rgb*=float3(.91,.93,1.049)*i.light.w;
        c.rgb+=float3(.018,.022,.034);
        c.a*=smoothstep(.011,.046,min(uv.x,1-uv.x));
    }
    else if(k==15||k==16)
    {
        float2 at=p/page;
        float3 old=sampleAt(_Clear,at,.49).rgb;
        float y=k==15?924-122*bell((p.x-119)/126.)-68*bell((p.x-318)/75.)
                     :954-77*bell((p.x-1262)/111.)-135*bell((p.x-1475)/117.);
        float foliage=6.5*sin(p.x*.143)+3.6*cos(p.x*.38);
        c=float4(old,smoothstep(y-8+foliage,y+12+foliage,p.y)*maskEdge(uv,.071));
    }
    else if(k>=20&&k<40)c=fire(uv,k,i.light.w);
    else if(k>=100)
    {
        float2 q=2*uv-1;
        float core=haze(q,float2(.187,.286));
        float scale=.27*exp2(-4*dot(q,q))+1.23*core;
        c=float4(1,.46+.27*core,.074+.12*core,saturate(scale*i.light.w));
    }
    return c;
}
