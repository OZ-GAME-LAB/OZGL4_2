// Projected brass train in the recessed window of watch.png. Coordinates are in
// the maker's drawing (the 530 x 184 upper cutout at 2.5 units per pixel).
// Positive rotation is clockwise. Both pinions use the same pitch and pressure angle.
float plateBand(float x,float w){return saturate(.5+x/w);}
float crownEdge(float x)
{
    float a=abs(x-667);
    return 49+.000532*a*a+.00000000032*a*a*a*a;
}
float rimEdge(float x)
{
    // The ruby bridge, its two screws and the bezel cast over the mechanism.
    float a=abs(x-670);
    float edge=190+.00094*(a-124)*(a-124);
    edge=lerp(edge,216+.47*(a-310),smoothstep(280,316,a));
    edge=lerp(edge,254+.418*(a-350),smoothstep(307,349,a));
    return edge;
}
float3 bronze(float3 base,float3 N,float age)
{
    float3 l=normalize(float3(-.5,-.72,.92));
    float3 h=normalize(l+float3(0,0,1));
    float diffuse=saturate(dot(N,l));
    float spec=pow(saturate(dot(N,h)),44);
    float reflected=saturate(.5+N.x*.81);
    return base*(.115+.92*diffuse+.092*reflected)*age+float3(.77,.51,.26)*spec;
}
// Distance to outer edge, spoke and relief of one machined wheel.
float3 wheel(float3 under,float2 p,float pitch,float teeth,float crossed,float roll,float initial,float warmth,float px)
{
    float len=length(p);
    float unit=2*pitch/teeth;
    if(len>pitch+unit*1.6)return under;
    float2 radial=p/max(.001,len);
    float2 tangent=float2(-radial.y,radial.x);
    float theta=atan2(p.y,p.x+.0001)-crossed;
    // One tooth central at zero on A; half a division offset on the mating wheel.
    float n=theta*(teeth*.15915494309)-roll+initial;
    float tooth=frac(n+.5)-.5;
    float flank=(.235-abs(tooth))*(3.14159265*unit);
    float high=len-pitch;
    // Small rounded root, bevel at the addendum and 0.03 pitch clearance.
    float cut=flank-.40*high-.022*high*high/unit;
    float head=min(.88*unit-high,cut);
    float rim=pitch-1.07*unit;
    float outside=max(rim-len,head);
    float spokes=frac(n*.25+.5)-.5;
    float beam=abs(spokes)*25.13274/teeth;
    float axle=length(p);
    float arm=(.041*pitch+.22*unit)-abs(sin(beam))*len;
    float radius=pitch*.76;
    float inside=max(len-radius,max(arm,.255*pitch-len));
    float sdf=min(outside,inside);
    float bevel=clamp(unit*.67,4.4,8.2);
    float2 normal=(outside<inside) ? (head>rim-len && cut<.88*unit-high ? normalize(tangent*sign(tooth)+radial*.4) : radial) :
                  (inside==arm ? tangent*sign(spokes) : radial*sign(radius*.65-len));
    float3 N=normalize(float3(normal*(1-smoothstep(-.45,bevel,sdf))*.97,.64));
    float3 col=lerp(float3(.321,.082,.023),float3(.601,.20,.057),warmth);
    float lathe=.92+.08*cos(len*.88);
    float grain=lathe*(.93+.11*cos(.47*len+cos(1.21*p.x-.9*p.y))+.073*cos(1.22*p.y+.25*p.x));
    float3 top=bronze(col,N,grain);
    float3 amber=float3(.39,.147,.051);
    float brush=saturate(.4-radial.x*.41-radial.y*.38+.15*cos(theta*5-1.4));
    top=top*(.84+.22*brush)+amber*(.82+.24*grain)*(.50*brush*brush+.43*exp2(-.3*(sdf-3)*(sdf-3)));
    top*=.84+.23*cos(radial.x*6.+radial.y*4.);
    float groove=1-.46*exp2(-.094*(len-radius-6)*(len-radius-6))+.20*exp2(-.073*(len-radius-10)*(len-radius-10));
    top*=groove*(.54+.54*smoothstep(.07*pitch,.96*pitch,len))*(.66+.34*saturate(.66+radial.x*radial.y*1.4-.4*radial.y));
    float screw=abs(axle-.195*pitch);
    top=lerp(top,bronze(col*1.3,normalize(float3(radial*(.4+.35*cos(screw*.64)),1)),1),
        1-smoothstep(.145*pitch,.195*pitch,axle));
    top*=.29+.71*smoothstep(.81,3.03,abs(dot(p,float2(.94,.342)))+max(0,len-.127*pitch));
    float contact=plateBand(sdf,px);
    float side=plateBand(sdf+clamp(normal.y*3.7,-1.3,4),px);
    under=lerp(under,col*.29,side*.74);
    return lerp(under,top,contact);
}
float3 clockTrain(float3 source,float2 uv,float progress,float amplitude)
{
    float2 map=(float2(uv.x,1-uv.y)*float2(1045,1505)-float2(256,60))*2.5;
    if(map.x<172 || map.x>1161 || map.y<63 || map.y>324)return source;
    float2 p=map;
    float2 c=(p-float2(670,208))/float2(174,145);
    float inBridge=length(c);
    float cover=min(rimEdge(p.x)-p.y,p.y-crownEdge(p.x));
    // Occlude the train behind the solid bridge. One drawing unit is .195 displayed units.
    const float px=3.8;
    float aperture=smoothstep(-1,5,cover)*smoothstep(.968,1.008,inBridge);
    aperture*=smoothstep(168,190,p.x)*(1-smoothstep(1144,1161,p.x));
    float3 result=source;
    if(aperture>.001){
        float2 plane=float2(1,1.25);
        float2 drive=(p-float2(917,176))*plane;
        float2 driven=(p-float2(1058,235))*plane;
        float2 spring=(p-float2(390,259))*plane;
        float plate=max(max(114-length(drive),126-length(driven)),200-length(spring));
        float lit=.011+.018*saturate((303-p.y)/213);
        float3 backing=lit*float3(1,.4,.16)+source*.002;
        backing*=.81+.17*cos(p.x*.037+.44*sin(p.y*.12))+.13*cos(p.y*.24+p.x*.039);
        float u=progress*4;
        float whole=floor(u);
        float glide=smoothstep(.014,.82,frac(u));
        float turn=whole+glide;
        // The two pitch radii add to the measured axle distance.
        float d=length(float2(141,73.75));
        float theta=atan2(73.75,141.);
        float3 metal=wheel(backing,spring,181,40,-1.53,-turn,0,.62,px);
        metal=wheel(metal,drive,d*24/44,24,theta,turn,0,.6,px);
        metal=wheel(metal,driven,d*20/44,20,theta+3.14159265,-turn,.5,.27,px);
        metal*=.14+.91*smoothstep(-2,44,cover);
        result=lerp(source,metal,aperture*smoothstep(-9,2,plate));
    }
    if(inBridge<.92){
        float2 v=(p-float2(670,208))/float2(145,118);
        float r=length(v);
        float face=min(191+.0004*(p.x-526)*(p.x-810)-p.y, (1-r)*128);
        face=min(face, (length(v*float2(1,1.1))-.37)*115);
        // The raised ruby bridge passes over a hairspring and eight-spoke balance.
        float theta=atan2(v.y,v.x+.00001);
        float roll=.38*sin(progress*12.5663706)*amplitude;
        float fiber=frac(r*14+.15915494*theta+roll*.92*(.91-r));
        float lum=.48+.46*cos(theta*2+1.3);
        float3 ground=float3(.019,.008,.003)*(.71+lum*.6);
        float spiral=smoothstep(.49,.62,fiber)*(1-smoothstep(.69,1,fiber))*(1-smoothstep(.72,.77,r));
        ground+=float3(.43,.22,.124)*(.36+lum)*spiral;
        float lane=frac((theta-roll)*1.27323954+.5)-.5;
        float w=abs(lane)*.785398*r*138;
        float2 tangent=float2(-v.y,v.x)/max(r,.01);
        float3 metal=bronze(float3(.78,.43,.156),normalize(float3(tangent*sign(lane)*smoothstep(2,8,w),.63)),1.11);
        ground*=.4+.6*smoothstep(7,15,w);
        float3 spoke=lerp(ground,metal,1-smoothstep(5,9,w));
        result=lerp(result,spoke*(.43+.57*smoothstep(-1,21,face)),smoothstep(-1,3,face));
    }
    return result;
}
