// The traveller walks away once. Each foot stays in world space from strike to toe-off.
// The bag waits for the next carrier even after the last footfalls have dissolved.
float walkingTime() {return min(tm,16.4);}
float distanceScale(float travel) {return 1/(1+.287*max(-.2,travel));}
float2 roadPoint(float travel,float side)
{
    float s=distanceScale(travel);
    return float2(638+(155+side*31+13.63*sin(.67*travel))*s,396+102*s);
}
float stepPeriod() {return 1.353;}
float4 sole(float side,bool planted)
{
    float offset=side>0?.614:.114;
    float t=walkingTime()/stepPeriod()+offset;
    float phase=frac(t);
    float follow=planted?0:smoothstep(.466,1,phase);
    float travel=(floor(t)-offset+follow)*stepPeriod();
    float s=distanceScale(travel);
    float height=sin(saturate((phase-.466)/.534)*UNITY_PI);
    float2 anchor=roadPoint(travel,side);
    return float4(anchor,s,height);
}
float2 boot(float2 a,float side)
{
    float4 foot=sole(side,false);
    float t=walkingTime();
    float s=distanceScale(t);
    float2 hip=roadPoint(t,side)+float2(7.71*sin(TAU*t/stepPeriod()),-239-5.3*cos(2*TAU*t/stepPeriod()))*s;
    float2 ankle=foot.xy+foot.z*float2(-2.9*side,side>0?-42:-54)*foot.w;
    // Rotate the visible tread under the heel when the sole lands.
    float base=side>0?842:853;
    float pitch=side>0?.881*(1-smoothstep(.07,.91,foot.w)):0;
    float v=(a.y-121-pitch*max(0,a.y-693))/(base-121-pitch*(base-693));
    float2 p=lerp(hip,ankle,v);
    float spread=lerp(s,foot.z,v);
    p.x+=(a.x-(side>0?1576:1215))*.321*spread;
    p.x-=side*sin(v*UNITY_PI)*7.94*foot.w*s;
    p.y+=side*(a.x-(side>0?1576:1215))*.049*spread*foot.w;
    return p;
}
float2 cloak(float2 a)
{
    float t=walkingTime();
    float s=distanceScale(t);
    float phase=TAU*t/stepPeriod();
    float2 centre=roadPoint(t,0)+s*float2(7.71*sin(phase),-164-5.3*cos(phase*2));
    float shoulders=1-smoothstep(221,574,a.y);
    float2 c=(a-float2(626,809))*float2(.392+.112*shoulders,.506);
    c.x+=shoulders*(4.14*sin(phase-.43)-.046*(a.x-626)*cos(phase));
    c.y+=shoulders*(.062*(a.x-626)*sin(phase-.79)-.026*(a.x-626));
    float edge=smoothstep(303,846,a.y);
    float lead=sin(phase-.0025*a.x);
    float wind=sin(t*1.583-.0102*a.x+.004*a.y);
    c+=edge*float2(10.8*lead+7.4*wind,6.7*wind+3.3*lead);
    c=rot(c,.023*sin(phase-.82));
    return centre+c*s;
}

float straining(float t)
{
    float turn=band(fmod(t+23,23),4.36,5.87,7.13,9.82);
    float second=band(fmod(t+23,23),14.36,15.52,15.97,17.67);
    return turn+.63*second;
}
float inhale(float t) {return sin(t*1.681)+.216*sin(t*3.36+.46)+.145*sin(t*.784);}
float2 satchel(float2 a)
{
    float2 local=a-float2(622,1150);
    float depth=saturate(-local.y/1060);
    float control=smoothstep(.0,.35,depth);
    float breath=inhale(tm-.00039*a.x);
    float study=straining(tm);
    float yaw=(_Look.x-1192)/42;
    float2 p=float2(1156,749)+local*float2(.548,.527);
    // The base is pinned. Weight shifts from the sides of the gusset to the handle.
    p.x+=51*depth;
    p.x+=control*(depth*(9.81*yaw-19.2*study-7.6*pulse)+.011*local.x*breath);
    p.y-=control*depth*(9.41*breath+15.2*study+12.3*pulse);
    float mass=soft(local-float2(0,-397),float2(501,241));
    p.y+=5.02*mass*breath;
    p.x-=.014*mass*breath*local.x;
    // The smiling zipper tightens only at the corners; the middle still has weight.
    float pull=soft(a-float2(861,586),float2(114,78));
    p.y-=pull*(6.12*study+3.8*pulse+1.6*sin(1.753*tm));
    p.y-=soft(a-float2(273,642),float2(106,91))*(4.6*study+2.1*pulse);
    float handle=smoothstep(906,1102,-local.y);
    p.x+=handle*(3.2*sin(2.38*tm)-6.1*study);
    return p;
}
float2 tab(float2 a)
{
    float swing=sin(.987*tm+.29)*.077+.081*sin(1.81*tm);
    float kick=sin(_Action.x*12.8)*exp2(-2.7*_Action.x)*_Action.z;
    float follow=3.3*(straining(tm-.251)-straining(tm));
    float theta=-.227+swing+.33*follow+.314*kick;
    return satchel(float2(854,593))+rot((a-float2(401,501))*.165,theta);
}
float2 shoulderLoop(float2 a)
{
    // Progressive slack in the free end. Both rivets stay tucked behind the bag.
    float loose=1-smoothstep(187,1422,a.x);
    float phase=tm-a.x*.00166;
    float reach=32.7*straining(phase)+8.6*sin(1.296*phase)+.48*pulse*39;
    float2 p=float2(595,590)+(a-float2(95,50))*float2(.283,.436);
    p.x-=loose*reach;
    float edge=saturate((a.y-61)/295);
    p.y+=.021*(a.x-1147)*edge;
    p.y+=loose*((edge-.72)*9.6*sin(phase*1.383)+4.46*cos(1.829*phase)-9.6*straining(phase));
    p.y-=saturate((a.x-866)/605)*15.4;
    return p;
}
float2 lantern(float2 a)
{
    float angle=.078*sin(2.03*tm+.11)+.039*sin(1.34*tm);
    return float2(905,92)+rot((a-float2(1083,453))*.178,angle);
}
float4 lampAt(int k){return float4(lantern(float2(1091,769)),119,0);}

float2 place(int k,float2 uv,out float4 light)
{
    light=0;
    float2 p=0;
    if(k<=7)
    {
        float side=(k&1)==1?-1:1;
        if(k==6)side=-1;
        if(k==7)side=1;
        float4 base=sole(side,k>=6);
        float scale=distanceScale(walkingTime());
        float fade=1-smoothstep(8.7,15.87,tm);
        light.z=fade;
        if(k<=2)
        {
            p=base.xy+(uv-.5)*float2(186,37)*base.z;
            light.w=1-base.w*.91;
        }
        else if(k<=4)
        {
            float2 a=lerp(float2(k==3?1094:1441,106),float2(k==3?1337:1701,868),uv);
            p=boot(a,side);
            light.xy=a/float2(1774,887);
            light.w=scale;
        }
        else if(k==5)
        {
            float2 a=lerp(float2(58,0),float2(928,887),uv);
            p=cloak(a);
            light.xy=a/float2(1774,887);
            light.w=scale;
        }
        else
        {
            float elapsed=frac(walkingTime()/stepPeriod()+(side>0?.614:.114));
            p=base.xy+float2(42*elapsed,-6-36*elapsed)*base.z+
                (uv-.5)*float2(159+141*elapsed,69+37*elapsed)*base.z;
            light.xy=float2(uv.x,.631+.369*uv.y);
            light.w=band(elapsed,0,.093,.286,.92);
        }
        if(fade<=0)p=float2(-9,-9);
    }
    else if(k==18)
    {
        // The heel lifts before the toe leaves the path. Show the matching far tread.
        float4 foot=sole(-1,false);
        float turn=smoothstep(.06,.94,foot.w);
        float2 a=lerp(float2(1503,725),float2(1667,853),uv);
        float2 heel=boot(float2(1217,849),-1);
        float2 q=(a-float2(1587,764))*float2(-.329,.316*turn);
        q.y-=5.7+.068*q.x*foot.w;
        p=heel+q*foot.z;
        light.xy=a/float2(1774,887);
        light.z=turn*(1-smoothstep(8.7,15.87,tm));
        light.w=foot.z;
        if(light.z<.01)p=float2(-9,-9);
    }
    else if(k==19)
    {
        float s=distanceScale(walkingTime());
        float2 pos=roadPoint(walkingTime(),0);
        p=pos+(uv-.5)*float2(570,71)*s;
        p.x-=54*s;
        p.y-=.081*(p.x-pos.x);
        light.z=1-smoothstep(8.7,15.87,tm);
    }
    else if(k==8)p=lerp(float2(471,0),float2(1060,575),uv);
    else if(k==9)
    {
        float drift=sin(.596*tm+.73);
        p=float2(760+66*drift,462+7*cos(.5*tm))+(uv-.5)*float2(698,164);
        light.xy=float2(uv.x,.636+.364*uv.y);
    }
    else if(k==10)
    {
        float2 a=lerp(float2(947,391),float2(1234,998),uv);
        p=lantern(a);
        light.xy=a/float2(1536,1024);
    }
    else if(k==11||k==12)
    {
        float2 a=lerp(float2(76,32),float2(1453,373),uv);
        p=shoulderLoop(a);
        light.xy=a/float2(1536,1024);
        if(k==11)p+=float2(4,8+3*uv.y);
    }
    else if(k==13)
    {
        light.xy=uv*1254;
        p=satchel(light.xy);
    }
    else if(k==14)
    {
        float2 a=lerp(float2(263,426),float2(552,995),uv);
        light.xy=a/float2(1536,1024);
        p=tab(a);
    }
    else if(k==15)p=tab(float2(454,819))+(uv-.5)*69;
    else if(k==16)p=satchel(float2(523,821))+(uv-.5)*63;
    else if(k==17)p=lerp(float2(1370,0),float2(1672,889),uv);
    return p;
}

float sunlight(float2 p)
{
    float u=p.x+.399*p.y+13*sin(tm*.792+p.y*.0014);
    float thin=.42*bell((u-883)/19)+.34*bell((u-954)/8);
    return (.35+.48*bell((u-922)/41)+thin)*(.81+.192*sin(tm*1.531+u*.037));
}
float3 landscape(float2 p)
{
    float3 original=art(p);
    float3 clear=cleanPlate(p);
    float under=smoothstep(428,609,p.x)*(1-smoothstep(781,858,p.y));
    float3 c=lerp(original,clear,under);
    float strip=p.y-.19*p.x-574+9*sin(.764*tm);
    float path=bell(strip/54)*band(p.x,562,824,1312,1561);
    c*=1+path*(.11*sin(p.x*.027+tm)+.059*sin(p.x*.043+1.4*tm));

    // The warmed wood behind the lantern follows its lateral motion.
    float2 warmth=lantern(float2(1091,769));
    float lamp=soft(p-warmth,float2(83,98));
    c+=float3(.19,.072,.01)*lamp*flicker(.41)*(.46+min(1,c.g*3));
    float contact=soft(p-float2(1150,746),float2(319,34));
    float cavity=soft(p-float2(1239,704),float2(349,103));
    c=lerp(c,float3(.007,.002,.004),.913*saturate(contact+.62*cavity));
    float2 lane=p-float2(681,439);
    c*=1-.33*soft(lane,float2(129,118));
    c*=1-.37*soft(p-float2(421,343),float2(266,288));
    return c;
}
float wheelRim(float y)
{
    float u=(y-426)/440;
    return 1402.89+u*(66.79+u*(92.66+u*(-28.66+u*(60.7+57.36*u))));
}
float4 detail(Layer i)
{
    float4 result=0;
    int k=i.part;
    float2 uv=i.uv,p=i.at,a=i.light.xy;
    if(k<=2)
    {
        float s=saturate(soft(uv-.5,float2(.239,.184))+.46*soft(uv-.5,float2(.151,.081)));
        result=float4(.014,.006,.005,s*i.light.z*i.light.w*.97);
    }
    else if(k==19)
    {
        float shade=soft(uv-.5,float2(.327,.211))*feather(uv);
        result=float4(.031,.018,.013,.61*shade*i.light.z);
    }
    else if(k<=5||k==18)
    {
        // With increasing distance the traveller picks up the colour of the woodland fog.
        float depth=1-i.light.w;
        float4 coat=samplePage(_Cloth,a,1.55+2.28*depth);
        float3 c=coat.rgb*float3(.85,.762,.69);
        c+=float3(.059,.038,.021)*sunlight(p)*.215;
        c*=lerp(1,.78,depth);
        c=lerp(c,float3(.131,.094,.062),saturate(.62*depth));
        result=float4(c,coat.a*i.light.z);
    }
    else if(k<=7 || k==9)
    {
        float alpha=samplePage(_SkyLayer,a,2.63).a;
        float scatter=k==9?.055:.169*i.light.z*i.light.w;
        result=float4(.813,.548,.285,scatter*alpha*feather(uv));
    }
    else if(k==8)
    {
        float beam=band(p.x+.393*p.y,759,861,967,1040);
        float shafts=soft(p-float2(754,306),float2(169,273));
        result=float4(1,.751,.415,shafts*sunlight(p)*beam*feather(uv)*.087);
    }
    else if(k==10)
    {
        result=samplePage(_Objects,a,2.16);
        float light=soft(a*float2(1536,1024)-float2(1089,766),float2(69,97));
        result.rgb*=.597+.51*light;
        result.rgb+=honey*light*(.16+.26*flicker(.36));
    }
    else if(k<=12)
    {
        result=samplePage(_Objects,a,k==11?3.99:1.53);
        if(k==11)result=float4(.005,.001,.002,result.a*.77);
        else
        {
            result.rgb*=float3(.718,.673,.613);
            result.rgb*=.62+.72*sunlight(p);
        }
    }
    else if(k==13)
    {
        result=samplePage(_Actor,uv,.556);
        float3 c=result.rgb;
        [branch] if(a.x>398 && a.x<829 && a.y>236 && a.y<667)c=leatherEye(a,c);
        float v=(a.x-498)/336;
        float teeth=bell((a.y-(697-82*v*v))/32);
        float sweep=bell((a.x-(-133+1679*frac(tm/7.44+.014)))/55);
        float metal=smoothstep(.067,.27,c.g)*band(a.x,224,275,879,920);
        c+=float3(.75,.51,.214)*metal*teeth*(sweep+pulse*.54);
        // Low warm spill on the handle and one flank. Leather stays dark below the zip.
        float lit=soft(a-float2(404,279),float2(357,278));
        float body=smoothstep(698,1149,a.y);
        c*=.756-.383*body+.251*lit*(.64+.43*sin(1.391*tm));
        c*=1-.624*smoothstep(1306,1447,p.x);
        float edge=1-samplePage(_Actor,uv-float2(.003,.003),1.25).a;
        c+=float3(.215,.073,.017)*edge*lit*(.41+.59*flicker(.37));
        result.rgb=c;
    }
    else if(k==14)
    {
        result=samplePage(_Objects,a,2.34);
        result.rgb*=float3(.624,.587,.534)*(1+.118*sin(1.903*tm));
    }
    else if(k==15)
    {
        float flare=.74*bell((frac(tm/7.44+.014)-.594)/.031)+.655*pulse;
        result=glint(uv,float3(1,.739,.404),flare,.324);
    }
    else if(k==16)
    {
        float flare=.644*bell((frac(tm/8.654+.112)-.579)/.023);
        result=glint(uv,float3(1,.714,.386),flare,-.365);
    }
    else if(k==17)
    {
        float mask=smoothstep(-.323,1.102,p.x-wheelRim(p.y));
        float3 wood=art(p);
        float glimmer=soft(p-float2(1407,223),float2(59,162));
        wood*=1+glimmer*(.13*sin(tm*1.251)+.183*flicker(.71)-.107);
        result=float4(wood,mask);
    }
    return result;
}
