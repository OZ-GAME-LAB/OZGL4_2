// Native coordinates of the two 1672 x 941 paintings, measured from the top left.
// The far vapour, the canopy, the falling star and the fireflies have separate meshes.
sampler2D _Bough, _Vapor;

float2 twilightRot(float2 v, float angle)
{
    float s,c;
    sincos(angle,s,c);
    return float2(c*v.x-s*v.y,s*v.x+c*v.y);
}
float flare(float2 q)
{
    float d=dot(q,q);
    float2 a=abs(q);
    return .155*exp2(-6*d)+.47*exp2(-46*d)+exp2(-470*d)
         + exp2(-min(a.x,a.y)*76)*pow(saturate(1-length(q)),2.6);
}
float breathOfWind(float t)
{
    float gust=pow(saturate(.5+.5*cos(.73*t-1.4)),4);
    return .39*sin(t*1.63)+.22*sin(t*2.71+.56)+gust*(.66+.14*sin(t*5.72));
}
float starPhase(float t) { return fmod(t,17.3)-3.21; }
float arrival(float t) { float dt=starPhase(t)-1.47; return exp2(-5.9*dt*dt); }

float3 twilightPoint(float2 uv,int id,float t,float2 parallax,bool lake)
{
    float2 q=uv-.5, p=0;
    float bright=1;
    if(id<44)
    {
        float k=id-40;
        bool lower=id==42;
        float2 centre=id==40 ? float2(894,116) : id==41 ? float2(1030,292)
                       : lower ? float2(1008,536) : float2(1327,409);
        if(!lake) centre=id==40 ? float2(862,127) : id==41 ? float2(832,306)
                          : lower ? float2(949,477) : float2(1241,381);
        float2 span=id==40?float2(535,77):id==41?float2(583,103):
                    lower?float2(819,87):float2(680,104);
        float s=uv.x,phase=k*1.71;
        float offset=sin(t*(.14+.031*k)+phase);
        p=centre+span*q;
        p+=float2((58+19*k)*offset+7*cos(s*5+t*.35+phase),
                  3*sin(t*.31-phase+s*8)+4*sin(phase+t*.23)+q.y*7*cos(t*.6+s*6));
        p+=parallax*(k+.41)*.72;
        p.y-=(id==41?54:id==43?98:lower?12:14)*q.x;
        bright=(id==40?.145:id==41?.24:lower?.41:.3)*(.8+.2*sin(t*.43+phase));
    }
    else if(id==44||id==45)
    {
        bool nearLeaf=id==44;
        float2 span=nearLeaf?float2(558,277):float2(341,179);
        float u=1-uv.x;
        float tip=saturate((uv.y-.24+.21*u)*1.38);
        float bend=breathOfWind(t-.76*u-.22*tip+(nearLeaf?0:.56));
        float strain=u*(1.24-.25*u);
        float twitch=tip*(.68*sin(uv.x*24+uv.y*9-t*4.4)+.52*cos(uv.y*17+uv.x*12-t*3.0));
        float2 offset=(uv-float2(1,.439))*span;
        offset+=float2(-5.3*bend*tip+1.8*twitch, 11*bend*strain+4.8*tip*bend+2.8*twitch);
        float angle=nearLeaf?.036:-.66;
        float2 origin=nearLeaf?float2(1696,75):float2(1723,18);
        p=origin+twilightRot(offset,angle)+parallax*(nearLeaf?6:3.2);
        bright=(nearLeaf?.96:.79)+.052*twitch+.062*bend;
    }
    else if(id<57)
    {
        float k=id-46;
        float2 position=float2(634+fmod(k*173.+.37*k*k,441.),14+fmod(k*41.+.61*k*k,118.));
        p=position+twilightRot(q,.193+.1*sin(t*.8+k))*(13+9*frac(.61*k));
        bright=.135+.49*pow(saturate(.5+.5*cos(2.1*t+k*4.18)),5);
    }
    else if(id==57)
    {
        // A finite trail. Both ends shrink to a point, then the observatory catches the light.
        float cut=starPhase(t);
        float v=(cut-.56*(1-uv.x))/1.32;
        float h=saturate(v);
        float2 from=lake?float2(758,-39):float2(762,-47);
        float2 to=lake?float2(1058,149):float2(1022,177);
        p=lerp(from,to,h)+float2(0,22*sin(h*UNITY_PI));
        float width=1.19+.54*sin(h*3.);
        p+=float2(-.35,1)*q.y*(width*(3+11*uv.x));
        bright=smoothstep(.09,.24,cut)*(1-smoothstep(1.23,1.85,cut))*smoothstep(0,.041,v);
    }
    else if(id==58||id==59)
    {
        float k=starPhase(t);
        float a=saturate(k/1.32);
        bool destination=id==59;
        float2 end=lake?float2(1058,149):float2(1022,177);
        p=destination?end:lerp(lake?float2(758,-39):float2(762,-47),end,a)+float2(0,22*sin(a*UNITY_PI));
        p+=twilightRot(q,.35+.28*sin(t*1.7))*(destination?99:36);
        bright=destination ? arrival(t)*.94+.135+.082*cos(t*1.86)
               : 1.17*smoothstep(.18,.34,k)*(1-smoothstep(1.32,1.48,k));
    }
    else
    {
        float k=id-60;
        float2 centre=lake?float2(1171,748):float2(1297,543);
        float2 span=lake?float2(998,368):float2(697,232);
        float depth=frac(k*.613+.31);
        float2 seed=float2(frac(k*.58231+.48),frac(k*.31711+.37))-.5;
        float u=t*(.43+.23*depth);
        float2 loop=float2(36*sin(u+2.4*k)+16*sin(k+u*2.4),29*cos(u*1.22+3.28*k)+11*cos(k*3+u*2.69));
        p=centre+span*seed+loop+parallax*depth*6+q*(17+24*depth);
        bright=(.20+.76*pow(saturate(.5+.5*sin(k*4+u*2.43)),3))*(.46+.5*depth);
    }
    return float3(p,bright);
}

float4 twilightInk(float2 uv,int id,float bright,float t)
{
    float2 q=2*uv-1;
    float4 c=0;
    if(id<44)
    {
        float row=(id==40||id==41)?0:.5;
        float2 at=float2(uv.x,1-row-.5*uv.y);
        float4 cloud=tex2Dlod(_Vapor,float4(at,0,1.42));
        #ifndef UNITY_COLORSPACE_GAMMA
            cloud.rgb=LinearToGammaSpace(cloud.rgb);
        #endif
        cloud.rgb*=id==40?float3(.94,.84,.95):float3(.82,.84,1);
        cloud.a*=bright;
        c=cloud;
    }
    else if(id==44||id==45)
    {
        float4 b=tex2Dlod(_Bough,float4(uv.x,1-uv.y,0,id==44?1.27:2.15));
        #ifndef UNITY_COLORSPACE_GAMMA
            b.rgb=LinearToGammaSpace(b.rgb);
        #endif
        b.rgb*=float3(1.02,.94,.93)*bright;
        b.rgb+=float3(.018,.015,.044)+float3(.105,.052,.013)*saturate(.5+.5*sin(uv.y*7+uv.x*4-t*1.15))*b.g;
        c=b;
    }
    else if(id<57)c=float4(.89,.93,1,bright*flare(q));
    else if(id==57)
    {
        float v=uv.x;
        float core=exp2(-q.y*q.y*138);
        float trail=exp2(-q.y*q.y*4.91);
        c=float4(lerp(float3(.75,.83,1),float3(1,.89,.64),v),bright*v*v*(.27*trail+.91*core));
    }
    else if(id<60)c=float4(1,.91,.722,bright*flare(q));
    else
    {
        float d=dot(q,q);
        float core=exp2(-105*d);
        c=float4(1,.74+.23*core,.31+.36*core,bright*(.23*exp2(-6*d)+.43*exp2(-35*d)+.95*core));
    }
    return c;
}
