// The two lids follow separate curves traced in the illustration's native pixel space.
// Recess the eyeball behind the leather. The buckle and the zip never scale with the blink.
float2 seam(float x)
{
    #if defined(_SCENE_CROSSROADS)
        float u=(x-637)/180;
        return float2(323.59+u*(-47.07+u*(-6.19+u*(4.34+u*(23.24+27.87*u)))),
                      399.15+u*(1.96+u*(-38.68+u*(-1.88+u*(-19.6-14.5*u)))));
    #else
        float u=(x-616)/210;
        return float2(425.42+u*(-78.39+u*(76.02+u*(17.98+u*(-15.53+6.71*u)))),
                      521.16+u*(-52.61+u*(-51.89+u*(2.44+u*(8.89-10.65*u)))));
    #endif
}

float3 eyeSurface(float2 p)
{
    #if defined(_SCENE_CROSSROADS)
        return samplePage(_Objects,p/float2(1402,1122),2.4).rgb;
    #else
        return samplePage(_Actor,p/1254,.58).rgb;
    #endif
}

float3 leatherEye(float2 p,float3 source)
{
    #if defined(_SCENE_CROSSROADS)
        const float unit=1.62;
        const float2 radius=float2(53,56);
        const float2 lim=float2(464,816);
        const float old=686;
        const float fill=640;
        const float3 amber=float3(.87,.395,.037);
    #else
        const float unit=1.91;
        const float2 radius=float2(71.5,64.5);
        const float2 lim=float2(405,812);
        const float old=598;
        const float fill=556;
        const float3 amber=float3(1,.128,.0075);
    #endif
    if(p.x<lim.x || p.x>lim.y)return source;
    float2 bounds=seam(p.x);
    float height=max(0,bounds.y-bounds.x);
    float3 color=source;
    float edge=band(p.x,lim.x,lim.x+7*unit,lim.y-9*unit,lim.y);
    float lid=saturate(blink+.026+.024*sin(tm*1.67)+pulse*.124);
    float2 current=bounds+float2(.753,-.247)*lid*height;
    float left=p.y-current.x, right=current.y-p.y;
    if(left<-(75*unit+height*.76*lid) || right<-(48*unit+height*.25*lid))return source;
    float d=min(left,right);
    float2 excursion=current-bounds;
    float2 extent=float2(75,48)*unit+abs(excursion);
    float2 warp=1-smoothstep(0,extent,-float2(left,right));
    float2 sampleY=p.y-(excursion+float2(2.1,-2.1)*unit*lid)*warp;
    float3 upper=eyeSurface(float2(p.x,sampleY.x));
    float3 lower=eyeSurface(float2(p.x,sampleY.y));
    float3 leather=lerp(upper,lower,smoothstep(-.84,.84,left-right));
    leather*=1-.5*lid*bell((d+1)/(3.1*unit));
    if(d<=-1.5)return lerp(source,leather,edge);

    // Continue the painted sclera through the old iris position using the curve at the same depth.
    float y=saturate((p.y-bounds.x)/max(1,height));
    float other=fill+unit*8-clamp((p.x-old)*.48,0,51*unit);
    float2 b=seam(other);
    float3 white=eyeSurface(float2(other,lerp(b.x,b.y,y)));
    white=lerp(white,float3(.71,.342,.249)*(.34+.66*bell((y-.49)/.43)),smoothstep(0,68*unit,p.x-old)*.48);
    float3 sclera=lerp(source,white,smoothstep(old-4*unit,old+3*unit,p.x));
    float room=saturate((p.x-lim.x)/(lim.y-lim.x));
    sclera*=.98-.52*smoothstep(.66,1,room);

    #if defined(_SCENE_CROSSROADS)
        float2 aim=float2(645+(_Look.x-853)*10.2,345+(_Look.y-336)*8.1-(_Look.x-853)*1.6);
    #else
        float2 aim=float2(633,468)+float2(2.21,1.936)*(_Look.xy-float2(1192,363));
    #endif
    float2 v=(p-aim)/radius;
    float r=length(v);
    float theta=atan2(v.y,v.x+.0001);
    float fibres=.1*sin(theta*41+sin(theta*17))+.086*sin(74*theta-r*3)+.042*sin(theta*109+r);
    float arc=saturate(.52+.66*v.y-.17*v.x);
    float intensity=arc*(.86+fibres+.17*sin(33*r+1.6*tm))+.092;
    float3 iris=amber*intensity*(.26+.74*bell((r-.67)/.23));
    iris+=float3(.225,.122,.019)*arc*bell((r-.53)/.093);
    iris=lerp(iris,float3(.044,.006,.003),smoothstep(.79,1,r));
    float pupil=.353+.022*sin(1.81*tm)+.081*pulse;
    iris=lerp(float3(.008,.004,.006),iris,smoothstep(pupil-.041,pupil+.036,r));
    #if !defined(_SCENE_CROSSROADS)
        // Borrow the hand-painted radial grain from the illuminated lower iris.
        float2 ink=float2(v.x,abs(v.y));
        float2 origin=float2(679,421)+ink*float2(70.5,62.6);
        float2 edgeAtOrigin=seam(origin.x);
        origin.y=clamp(origin.y,edgeAtOrigin.x+2.3,edgeAtOrigin.y-3);
        float3 paint=eyeSurface(origin);
        float coverage=smoothstep(.24,.68,ink.y)*(1-smoothstep(.87,.966,r));
        float3 scarlet=float3(.73,.038,.002)*(.43+.83*arc+.36*fibres);
        scarlet=lerp(scarlet,paint,coverage);
        scarlet*=.36+.64*arc;
        float ring=smoothstep(pupil-.05,pupil+.072,r)*(1-smoothstep(.82,1.01,r));
        iris=lerp(iris*float3(.72,.38,.24),scarlet,ring);
        iris+=float3(.25,.073,.011)*bell((r-.538)/.062)*arc;
    #endif
    float3 eye=lerp(sclera,iris,1-smoothstep(.94,1.046,r));
    float2 s=rot(v,float(.29));
    float spec=soft(s-float2(-.405,-.119),float2(.121,.043))
              +.78*soft(s-float2(.331,.004),float2(.058,.051));
    #if defined(_SCENE_CROSSROADS)
        spec+=soft(s-float2(-.11,-.24),float2(.166,.155));
    #endif
    eye+=float3(1,.897,.864)*spec;
    #if !defined(_SCENE_CROSSROADS)
        // Catch the little lantern on the convex surface of the eye.
        float2 window=rot(v+float2(.308+.051*sin(tm*2.28),-.071+.013*cos(tm*2.46)),-.13);
        float shine=soft(window,float2(.074,.119))+.198*soft(window,float2(.223,.157));
        eye+=float3(1,.642,.285)*shine*flicker(.37)*1.29;
    #endif
    eye*=.16+.84*smoothstep(0,17*unit,left);
    eye*=.6+.4*smoothstep(0,6*unit,right);
    color=lerp(leather,eye,smoothstep(-.69,.77,d)*saturate((current.y-current.x)*.66));
    return lerp(source,color,edge);
}
