// The lantern glass and its projected spill share the same chain and pivot.
float2 censer(int id,float2 delta)
{
    float n=id;
    float2 hinge=id==0?float2(240,41):id==1?float2(339,10):float2(741,0);
    float length=id==0?160:id==1?141:154;
    float swing=.089*sin(tm*(1.72+.122*n)+2.7*n)+.034*sin(1.11*tm+.731*n);
    swing+=pulse*.075*sin(_Action.x*5.8+n);
    return hinge+rot(float2(0,length)+delta,swing);
}
float4 lampAt(int k)
{
    if(k==40)return float4(75,537,101,47);
    return float4(censer(k-41,0),k==42?107:76,-1);
}
float2 spindle()
{
    return float2(535+2.47*sin(.83*tm),325+4.45*sin(tm*1.119)-pulse*6.74);
}
float2 jewel()
{
    return spindle()+float2(2.3*cos(1.84*tm),10.7*sin(tm*1.68-.57)+2.1*sin(tm*2.52)-3.86*pulse);
}
float2 projectGem(float3 a,float2 centre) {return centre+a.xy*(816/(816-a.z));}
float rotation()
{
    return .78*tm+.181*sin(tm*1.07)+.51*pulse;
}
float3 brass(int id,float angle,float width)
{
    // Inclination, precession and spin are independent. A half circle in front of the
    // crystal and a half behind place the engraved metal on the correct side.
    float zRotation=id==0?1.38+.21*sin(.633*tm):id==1?-.65+.214*tm:-.28+.164*sin(.86*tm);
    float incl=id==0?.895+.069*sin(.802*tm):id==1?.536+.27*sin(.646*tm):.294+.127*cos(.86*tm);
    zRotation+=.128*pulse;
    float size=(id==0?134:id==1?126:157)*(1+.057*pulse);
    float radius=size+(width-.5)*(id==2?27:12);
    float s,c;
    sincos(angle,s,c);
    float3 pos=float3(rot(float2(c,s*incl),zRotation),s*sqrt(1-incl*incl))*radius;
    float bevel=(id==2?4.8:1.61)*(1-incl)*s;
    pos.xy+=rot(float2(0,(width-.5)*bevel),zRotation);
    return pos;
}
float floatAngle(int id)
{
    return id==0?.388*tm:id==1?-.592*tm:tm*.75;
}
float2 place(int k,float2 uv,out float4 light)
{
    light=0;
    float2 p=0;
    if(k==1)p=float2(506,326)+(uv-.5)*float2(489,513);
    else if(k==2)
    {
        float2 t=uv*float2(1,.493);
        float d=sin(1.423*tm-uv.x*7.7-.84*uv.y);
        float swell=sin(2.71*tm-12.3*uv.x)*.483+d;
        float free=uv.y*sin(UNITY_PI*uv.x);
        light=float4(t,.951+.181*swell*free,0);
        p=lerp(float2(131,-18),float2(927,132),uv)+float2(5.81*d,6.38*swell)*free;
    }
    else if(k<=5)
    {
        int n=k-3;
        float2 centre=n==0?float2(375,615):n==1?float2(841,599):float2(1304,655);
        float2 a=lerp(float2(centre.x-(n==1?175:113),0),float2(centre.x+(n==1?175:113),893),uv);
        float2 scale=n==0?float2(.245,.26):n==1?float2(.212,.236):float2(.216,.235);
        float2 local=(a-centre)*scale;
        p=censer(n,local);
        light=float4(a/sizeOfArt,sin(1.91*tm+n*2.11),length(local/float2(39,54)));
    }
    else if(k==6)p=jewel()+(uv-.5)*float2(315,401);
    else if(k<=9 || (k>=16 && k<=18))
    {
        int id=k<10?k-7:k-16;
        float a=(uv.x+(k<10?1:0))*UNITY_PI;
        float3 ring=brass(id,a,uv.y);
        float spin=a-floatAngle(id);
        float2 page=float2(484,434)+float2(cos(spin),sin(spin))*float2(389.8,393.3)*(1+(uv.y-.5)*.176);
        float reflection=saturate(.58+.392*cos(spin*2+tm*.482)+.17*sin(a*4.12+.59*tm));
        light=float4(page/float2(1752,897),reflection,ring.z);
        p=projectGem(ring,spindle());
    }
    else if(k<=15)
    {
        // Real six-sided stone. The two triangles on each side share a horizontal girdle.
        float angle=(k-10+uv.x)*(TAU/6)+rotation();
        float mid=(k-9.5)*(TAU/6)+rotation();
        float h=uv.y*2-1;
        float span=(1-abs(h))*49;
        float3 v=float3(span*sin(angle),h*(h<0?96:102),span*cos(angle));
        v.y-=v.z*.152;
        float3 normal=float3(sin(mid),sign(h)*.407,cos(mid));
        light=float4(normal,v.z);
        p=projectGem(v,jewel());
    }
    else if(k==19 || k==20 || k==21 || k==22)
    {
        float signOfPole=(k&1)==1?-1:1;
        float2 where=spindle()+float2(0,signOfPole*145);
        float2 box=k<=20?float2(38,48):float2(79,84);
        p=where+(uv-.5)*box;
        light=float4((float2(1565,439)+(uv-.5)*326)/float2(1752,897),.66+.33*sin(tm*2.081+k),0);
    }
    else if(k<=28)
    {
        int n=k<26?k-23:k-26;
        float a=(n==0?1.51:n==1?4.7:2.27)+floatAngle(n);
        float3 v=brass(n,a,.5);
        float box=(k<26?24:48)*(1+v.z*.002)*(.81+pulse*.57);
        p=projectGem(v,spindle())+(uv-.5)*box;
        float2 xy=float2(1565,439)+rot((uv-.5)*354,tm*.56+n);
        light=float4(xy/float2(1752,897),.69+.3*sin(3.62*tm+n),v.z);
    }
    else
    {
        float n=k-29;
        float u=uv.y;
        float2 tail=float2(517+12*n+22*sin(u*5.3+1.9*tm+n*1.72),552-u*115);
        float a=tm*.942+u*7+n*2.11;
        tail.x+=14*cos(a);
        p=tail+float2((uv.x-.5)*(31-18*u),0);
        light.x=sin(a)*.38+.48;
    }
    return p;
}

float3 landscape(float2 p)
{
    float3 c=art(p);
    // Preserve the painted writing desk; reveal the blank velvet behind the pendants.
    float canopy=band(p.x,181,226,766,823)*(1-smoothstep(291,315,p.y));
    float clear=band(p.x,317,347,686,709)*(1-smoothstep(514,538,p.y));
    float3 velvet=cleanPlate(p);
    float seam=band(p.x,196,243,777,814)*(1-smoothstep(120,148,p.y));
    float3 wall=cleanPlate(float2(398+p.x*.23,184+p.y*.797));
    c=lerp(c,lerp(velvet,wall,seam),max(canopy,clear));

    float candle=soft(p-float2(75,529),float2(95,107));
    float wick=band(p.x,58,67,82,90)*band(p.y,479,492,532,539);
    c=lerp(c,art(p+float2(-28,0)),wick);
    c+=honey*candle*.062*(.18+flicker(3.81));
    c*=1+candle*(.49*flicker(3.3)-.35);

    float2 lightpos=jewel();
    float2 deskPos=p-float2(517,586);
    float desk=soft(deskPos,float2(165,62));
    float pos=p.x-29*sin(1.67*tm + .023*p.y);
    float facet=bell((pos-537)/41)+.62*bell((pos-480)/9);
    float charge=.71+.23*sin(1.57*tm)+pulse*.75;
    c*=1+desk*(.19*sin(1.6*tm+p.x*.034)+pulse*.73);
    c+=float3(.042,.22,.591)*desk*charge*(.121+.31*facet);
    c+=ice*.036*soft(p-lightpos,float2(133,167))*charge;
    float floor=soft(p-float2(441,844),float2(137,31));
    c+=float3(.032,.11,.27)*floor*(.27+.36*charge)*(.31+.62*facet);
    return c;
}
float4 detail(Layer i)
{
    float4 result=0;
    int k=i.part;
    float2 p=i.at,uv=i.uv;
    float2 a=i.light.xy;
    float2 centre=jewel();
    if(k==1)
    {
        float offset=p.x+9*sin(tm*.52)-.073*p.y;
        float shaft=bell((offset-471)/31)+.51*bell((offset-529)/12)+.23*bell((offset-493)/83);
        float fan=bell((p.x-515)/109)*bell((p.y-159)/217);
        result=float4(.179,.418,1,(.074*shaft+.064*fan)*(.71+.19*sin(1.54*tm)+.69*pulse)*feather(uv));
    }
    else if(k==2)
    {
        result=samplePage(_Cloth,a,1.12);
        result.rgb*=i.light.z*.855;
        result.rgb+=float3(.021,.026,.062)*bell((p.x-centre.x)/62)*uv.y*uv.y*(.64+pulse);
    }
    else if(k<=5)
    {
        result=samplePage(_Objects,a,1.9);
        float3 hue=k==3?float3(.38,.78,1):float3(.65,.48,1);
        result.rgb*=.69+.111*i.light.z;
        result.rgb+=hue*bell(i.light.w*1.93)*(.31+.23*i.light.z+.4*pulse);
    }
    else if(k==6)
    {
        float2 q=p-centre;
        float r=length(q/float2(68,146));
        float halo=.22*exp2(-2.75*r*r)+.058*exp2(-.687*r*r);
        float flare=bell((r-_Action.x*1.86)*11)*pulse;
        float radiance=.73+.173*sin(1.92*tm)+.064*sin(3.63*tm);
        result=float4(.069,.411,1,feather(uv)*(halo*radiance+.49*flare+.121*pulse));
    }
    else if(k<=9 || (k>=16 && k<=18))
    {
        result=samplePage(_Actor,a,k==9||k==18?1.62:1.91);
        float3 bronze=result.rgb;
        float sheen=pow(saturate(i.light.z),12);
        float depth=saturate(.51+.00347*i.light.w);
        float3 edge=float3(.86,.69,.338)*(.49+.65*pulse);
        result.rgb=bronze*lerp(.39,.998,depth)*(.51+.63*i.light.z)+edge*sheen*.29;
        float glint=bell((i.light.z-.83)/.048)*bell((uv.x-.54)/.419);
        result.rgb+=float3(.28,.36,.49)*glint*(depth+.33);
    }
    else if(k<=15)
    {
        // Use the separate cut sapphire as the moving crystal's refracting interior.
        float3 normal=normalize(float3(i.light.x,uv.y<.5?-.407:.407,i.light.z));
        float2 v=p-centre;
        float w=1-abs(uv.y*2-1);
        float offset=normal.x*11.3*sin(tm*1.08);
        float u=clamp((v.x+offset*w)*2.33,-135*w,135*w);
        float2 paint=float2(1170+u,435+(uv.y-.5)*646);
        float3 crystal=samplePage(_Actor,paint/float2(1752,897),1.36).rgb;
        float facing=dot(normal,normalize(float3(-.51,-.76,.81)));
        float3 light=normalize(float3(.42,-.235,.893));
        float spec=pow(saturate(dot(normal,light)),58);
        float3 internalBlue=lerp(float3(.008,.021,.17),float3(.056,.41,1),saturate(.23+.68*facing));
        float3 rgb=crystal*(.66+.369*facing)+internalBlue*.43;
        float2 edge=min(uv,1-uv);
        float rim=min(edge.x/max(.001,fwidth(uv.x)),abs(uv.y-.5)/max(.001,fwidth(uv.y)));
        float glancing=bell((dot(v,float2(.89,.386))-53*sin(tm*1.73))/5);
        rgb+=float3(.375,.73,1)*(.67*bell(rim/.96)+.46*spec+.17*glancing+.44*pulse);
        result=float4(rgb,step(.054,i.light.z));
    }
    else if(k<=28)
    {
        float2 delta=p-centre;
        float outside=smoothstep(46,52,abs(delta.x)+.469*abs(delta.y));
        float visible=i.light.w<0?outside:1;
        if(k==19||k==20||(k>=23 && k<=25))
        {
            result=samplePage(_Actor,a,k<21?2.59:3.48);
            result.rgb*=.47+.47*i.light.z;
            result.a*=visible;
        }
        else result=glint(uv,float3(1,.826,.495),i.light.z*(.64+.61*pulse)*visible,tm*.56+k);
    }
    else
    {
        float g=bell((uv.x-.5)/.21)*band(uv.y,0,.2,.41,1);
        result=float4(.082,.518,1,(.183+.3*pulse)*i.light.x*g);
    }
    return result;
}
