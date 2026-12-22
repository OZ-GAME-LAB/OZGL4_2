// All coordinates below refer to the original 1024x1536 drawings. The mesh,
// its UVs and the original presser foot, spindle and bell casting stay put.
float4 pigment(float2 p){
    return tex2Dlod(_MainTex,float4(p.x/1024,1-p.y/1536,0,0));
}
float maskLine(float x,float halfWidth){return 1-smoothstep(halfWidth-.9,halfWidth+.9,abs(x));}
float3 clapper(float3 paint,float2 raw,float t,float strength)
{
    float2 q=raw-float2(512,215.6);
    if(abs(q.x)>70||q.y < -24||q.y > 25)return paint;
    // Damped pendulum with a rigid sphere. Move behind the lip, not in front of the relief.
    float theta=.625*strength*sin(t*12.56637)*exp(-t*1.72)*(1-smoothstep(.78,1,t));
    float2 center=115*float2(sin(theta),cos(theta)-1);
    float2 d=q-center;
    float lip=133+.00122*q.x*q.x;
    float deep=smoothstep(lip-.48,lip+1.9,q.y+156.6);
    float old=(1-smoothstep(20,31,abs(q.x)))*(1-smoothstep(19.9-.09*abs(q.x),24.3+.18*abs(q.x),q.y));
    float3 ground=pigment(float2(512+51+q.x*.73,216+q.y*.83)).rgb;
    ground=lerp(ground,float3(.11,.044,.016)*exp(-abs(q.x)*.34),smoothstep(17,25,q.y-abs(q.x)*.58));
    float3 body=lerp(paint,ground*.84,old);
    float3 head=pigment(raw-center).rgb;
    float r=length(d);
    float metal=1-smoothstep(19.9,21.4,r);
    float collar=maskLine(d.x+d.y*tan(theta),6)*smoothstep(17,21,-d.y);
    body=lerp(body,float3(.050,.020,.004),collar);
    head*=.72+.28*smoothstep(lip+3,lip+16,q.y+156.6);
    head+=float3(.082,.048,.017)*exp2(-.059*dot(d+float2(6+theta*12,5),d+float2(6+theta*12,5)));
    float3 finalMetal=lerp(body,head,metal);
    return lerp(paint,finalMetal,deep*smoothstep(.001,.045,abs(theta)));
}
float4 shuttle(float4 paint,float2 raw,float t,float strength)
{
    float2 p=raw-float2(116,5);
    float turn=12.56637*(t-sin(t*6.283185)*.072);
    float pull=(.5-.5*cos(turn))*strength;
    // Two fixed guides. Tension takes the slack out of the thread on each downstroke.
    if(p.x>240&&p.x<498&&p.y>39&&p.y<86){
        float x=saturate((p.x-240)/258);
        float shift=-25*pull*4*x*(1-x);
        float slack=clamp(65+22*sin(x*3.14)-x*21,45,77);
        float2 src=raw-float2(0,shift);
        float4 yarn=pigment(src);
        // The moving fibre may only occupy the air between the two guides.
        if(abs(p.y-slack)<27&&p.y<82){
            if(src.y-5>83)yarn=float4(paint.rgb,0);
            paint=lerp(paint,yarn,smoothstep(241,249,p.x)*(1-smoothstep(490,497,p.x)));
        }
    }else if(p.x>167&&p.x<243&&p.y>59&&p.y<145){
        float x=(p.x-205)/38;
        float ridge=sin(p.y*1.4+turn*1.5+x*2);
        float spec=exp2(-6.2*(x+.32-.35*sin(turn))*(x+.32-.35*sin(turn)));
        paint.rgb+=strength*(.06+.025*ridge)*spec*float3(1,.8,.58);
    }else if(p.x>110&&p.x<130&&p.y>336&&p.y<410){
        // The needle slides through the stationary presser foot.
        float y=364+43*pull;
        float visible=smoothstep(334,341,p.y)*(1-smoothstep(y-1,y+1,p.y));
        float dx=p.x-122.4;
        float spec=exp2(-1.35*(dx+.86)*(dx+.86));
        float3 steel=float3(.59,.44,.27)*(.36+spec);
        float core=maskLine(dx,1.81*(1-smoothstep(y-6,y+1,p.y)));
        float silk=maskLine(dx+2.7,.69)*smoothstep(361,368,p.y);
        paint.rgb=lerp(paint.rgb,steel,visible*strength*max(core,silk));
    }else if(p.x>775&&p.x<864&&p.y>128&&p.y<408){
        // The rotating inner wheel is recessed behind the fixed clutch and winding handle.
        float2 p0=raw-float2(938,272);
        float2 v=float2((p0.x-.024*p0.y)/40,p0.y/133);
        float r=length(v);
        float rim=smoothstep(.23,.34,r)*(1-smoothstep(.925,1,r));
        float hub=length((raw-float2(949,272))/float2(30,34));
        rim*=smoothstep(.94,1.12,hub)*smoothstep(15.8,22,length((raw-float2(959,369))/float2(2.5,1)));
        if(rim>0){
            float a=atan2(v.y,v.x+.00001);
            // A slipping clutch advances two spokes, allowing fine movement at normal UI scale.
            float rib=frac((a-turn/6)*.95492966+.5)-.5;
            float side=sin(rib*1.0472)*r;
            float size=.088+.039*(1-r);
            float visible=1-smoothstep(size-.013,size+.013,abs(side));
            float N=clamp(side/size,-1,1);
            float F=sqrt(saturate(1-N*N));
            float light=saturate(-N*(cos(a)*.29-sin(a)*.71)+F*.28);
            float3 surface=pigment(float2(849+18*(N+.42),252+97*sin(a-turn)*r)).rgb;
            float grain=lerp(.86,1.24,saturate(surface.g*4));
            float3 brass=float3(.40,.148,.025)*(.14+.84*light)*grain+float3(.69,.42,.19)*pow(light,9);
            brass+=float3(.69,.46,.118)*exp2(-128*(N-.53)*(N-.53))*saturate(.15+sin(a-.45)*.65);
            float3 dark=float3(.017,.005,.001)*(.76+smoothstep(.5,.9,r))+.03*surface;
            float3 insert=lerp(dark,brass,visible)*(.35+.65*smoothstep(.25,.55,r));
            paint.rgb=lerp(paint.rgb,insert,rim);
        }
    }
    return paint;
}
float3 transit(float3 paint,float2 raw,float t,float strength){
    // A dark satellite travels across the little brass sun, under the equator.
    float2 v=(raw-float2(515,79.7))/28;
    float d=length(v);
    if(d>1)return paint;
    float2 offset=v-float2(3.44*t-1.72,(t-.5)*.68);
    float shadow=length(offset);
    float facing=smoothstep(.74,.8,shadow);
    float penumbra=smoothstep(.61,1.15,shadow);
    float disk=1-smoothstep(.88,1,d);
    float3 shade=float3(.014,.007,.004)+.034*paint;
    float3 target=lerp(shade,paint*(.64+.6*penumbra),facing);
    target+=float3(.77,.41,.08)*exp2(-79*(shadow-.80)*(shadow-.80))*facing;
    return lerp(paint,target,strength*disk);
}
float3 ventFire(float3 paint,float2 raw,float t,float strength)
{
    float2 v=raw-float2(152,78);
    if(abs(v.x)>74||abs(v.y)>43)return paint;
    float2 p=float2(v.x*.95-v.y*.308,v.x*.308+v.y*.95);
    float index=round(p.x/34.5);
    float outer=step(1.5,abs(index));
    float dx=p.x-(34.5-4.6*outer)*index;
    float dy=p.y-1.86*index*index;
    float opening=1-smoothstep(.67,1,length(float2(dx*(.099+.18*outer),dy*(.053+.018*outer))));
    float fire=opening*(1-smoothstep(.023,.18,paint.r));
    float fuel=.68+.16*cos(index*2+t*7.32)+.12*sin(t*23.4-index+dx*.13);
    float oxygen=smoothstep(-19,14,dy+9*sin(dx*.24+t*17+index*3));
    float c=strength*fuel*fire;
    return paint+c*(float3(.28,.034,.002)+oxygen*float3(.69,.21,.023));
}
float3 objective(float3 paint,float2 raw,float t,float strength)
{
    float2 v=raw-float2(973,109);
    float2 p=float2(v.x*.923-v.y*.385,v.x*.385+v.y*.923)/float2(21.5,54);
    float r=length(p);
    if(r>1)return paint;
    float2 lens=p-float2((t-.56)*.8,.15-.65*t);
    float corner=length(lens);
    float f=exp2(-8*(t-.47)*(t-.47));
    float soft=exp2(-4.3*corner*corner);
    float3 glass=paint*(1-.24*soft)+float3(.09,.21,.58)*soft*.58;
    float inFocus=exp2(-8*abs(lens.x)-7*abs(lens.y));
    float arc=exp2(-54*(r-.82)*(r-.82))*saturate(.58-p.x*.85+p.y*.21);
    glass+=float3(.76,.86,1)*(.7*inFocus*f+arc*.32);
    return lerp(paint,glass,strength*(1-smoothstep(.78,1,r)));
}
float3 breathe(float3 paint,float2 raw,float t,float strength)
{
    float2 v=raw-float2(512,204);
    if(abs(v.x)>385||abs(v.y)>73)return paint;
    float green=smoothstep(.002,.12,paint.g-paint.r)*smoothstep(.025,.35,paint.g-paint.b);
    float gill=pow(saturate(paint.g),.64);
    float band=abs(v.x)-300*t;
    float light=exp2(-.000115*band*band);
    return paint*(1-.13*green*strength)+float3(.32,.85,.55)*green*gill*light*strength;
}
float4 leaf(float4 paint,float2 raw,float t,float strength)
{
    // The stalk is pinned in the brass end piece. No trunk, handle or outline motion.
    float2 p=raw-float2(327,105);
    if(p.x < -52||p.x > 72||p.y>0||p.y < -105)return paint;
    float a=.158*sin(t*7.5)*strength;
    float2 u=float2(cos(a)*p.x-sin(a)*p.y,sin(a)*p.x+cos(a)*p.y);
    float4 sprig=pigment(float2(327,105)+u);
    float safe=1-smoothstep(1,15,p.x+p.y*.82);
    safe*=smoothstep(-51,-45,p.x)*(1-smoothstep(-9,0,p.y));
    float veins=smoothstep(0,.05,sprig.g-sprig.b);
    sprig.rgb+=float3(.16,.22,.027)*veins*strength*smoothstep(.034,.15,sprig.g);
    return lerp(paint,sprig,safe);
}
float3 cooling(float3 paint,float2 raw,float t,float strength)
{
    if(raw.y>230)return paint;
    float x=abs(raw.x-512);
    float fissure=smoothstep(.15,.46,paint.r-paint.g)*(1-smoothstep(.023,.069,paint.b));
    float a=raw.y+(x-148)*.45-302*(1-t);
    float heat=exp2(-a*a*.00026);
    return paint+float3(.35,.44,.049)*heat*fissure*strength;
}

// Use the engraved fibres or the existing hot seams as masks. The material
// changes only inside the object. Its silhouette and the eye bed stay put.
float3 growthRings(float3 c,float2 p,float t,float amount)
{
    float2 n=(p-float2(528,118))/float2(232,59);
    float r=length(n);
    if(r>1||n.x>.37||p.y<65)return c;
    float saw=smoothstep(.076,.41,c.r-c.b)*smoothstep(.14,.5,c.r);
    float clean=(1-smoothstep(.66,1,r))*smoothstep(.04,.23,r);
    float trace=r-.86*t+.017*sin(11*n.x+12*n.y)+.011*cos(p.y*.17);
    float g=exp2(-180*trace*trace)+.28*exp2(-290*(trace+.18)*(trace+.18));
    return c+float3(.38,.29,.075)*saw*amount*clean*g*(1-.61*c);
}
float3 brushedVisor(float3 c,float2 p,float t,float amount)
{
    float2 d=p-float2(246,159);
    float mask=smoothstep(.045,.43,c.b)*(1-smoothstep(.065,.19,abs(c.r-c.b)));
    if(p.x<471&&p.y<252){
        float curl=p.y+.235*p.x+23*sin(p.x*.019-p.y*.006)-211.+.00042*d.x*d.x;
        float u=(curl-212*(t-.54))*.052;
        float a=(.72+.28*sin(curl*.52+sin(p.x*.19)));
        float glint=(.17*exp2(-u*u)+.075*exp2(-2*(u+1.8)*(u+1.8)))*a;
        c+=float3(.9,.93,1)*glint*mask*amount*(1-smoothstep(426,471,p.x))*(1-smoothstep(187,252,p.y));
    }
    float lens=length((p-float2(832,291))/float2(92,81));
    float right=exp2(-lens*lens*2.58);
    float u=(p.x+p.y*.62-872-230*t)/26.;
    return c+float3(.48,.57,.63)*amount*right*exp2(-u*u)*mask;
}
float3 crown(float3 c,float2 p,float t,float amount)
{
    float x=abs(p.x-512);
    if(x<216&&p.y<237){
        // Moving reflection over the chased gold rays.
        float h=p.y-138.-.00196*x*x;
        float q=exp2(-.0011*h*h)*smoothstep(.1,.36,c.g-c.b);
        float sweep=x-262*(t-.12);
        c+=float3(.25,.15,.018)*q*exp2(-.002*sweep*sweep)*amount;
    }
    float lens=length(float2((x-366)/37,(p.y-322)/47));
    float shine=1-smoothstep(.65,1.,lens);
    float u=(p.x-512+sign(p.x-512)*(-381+69*(t-.5))+.35*(p.y-325))*.076;
    return c+float3(.37,.13,.017)*amount*shine*exp2(-u*u)*smoothstep(.1,.54,c.r-c.g);
}
float3 tin(float3 c,float2 p,float t,float amount)
{
    if(p.y>226)return c;
    float beam=(p.x-.65*p.y+240-1120*t)*.020;
    float stamped=smoothstep(.024,.28,c.b)*(1-smoothstep(.07,.31,c.r-c.b));
    float top=1-smoothstep(149,226,p.y);
    float shine=exp2(-1.85*beam*beam)+.34*exp2(-4*(beam-1.51)*(beam-1.51));
    return c+float3(.102,.143,.177)*amount*stamped*shine*top*(1-c*.68);
}
float3 furnaceHorn(float3 c,float2 p,float t,float amount)
{
    float2 v=float2(abs(p.x-512),p.y);
    if(v.y>165||v.x<136)return c;
    float heat=smoothstep(.18,.63,c.r-c.g)*(1-smoothstep(.02,.14,c.b));
    float arc=(v.x-v.y*.73-375*t-33)/57;
    float limit=smoothstep(140,204,v.x)*(1-smoothstep(103,165,v.y));
    return c+float3(.15,.238,.029)*exp2(-arc*arc)*limit*heat*amount;
}
// These are independent pieces with a fixed support, expressed in each
// flap's actual source pixels. Limit the travel to its painted silhouette.
float4 hardware(float4 art,float2 uv,float kind,float t,float weight){
    float2 p=float2(uv.x*1024,(1-uv.y)*1536);
    float kick=sin(13.3*t)*weight*exp(-1.9*t);
    if(kind==13 && p.y<318){
        // A loose lid comes to rest on its right rim. The handles and ridges
        // travel on the same arc, with a much smaller second contact.
        float lip=237-.177*p.x+11*sin(.0101*p.x+.13)+8*cos(p.x*.0201);
        float cover=1-smoothstep(lip-46,lip+46,p.y);
        float a=(-.030*max(0.,kick)-.009*abs(kick))*cover;
        float2 d=p-float2(844,138);
        float2 src=float2(844,138)+float2(d.x*cos(a)-d.y*sin(a),d.x*sin(a)+d.y*cos(a));
        if(cover>0&&abs(a)>.00002)art=pigment(src);
    }else if(kind==11&&p.x<483&&p.y<295){
        // Only loose horsehair above the helmet moves. The guard and the
        // fastening stay put at the bottom of the plume.
        float loose=(1-smoothstep(125,474,p.x))*(1-smoothstep(161,286,p.y));
        float comb=sin(6.283*t-p.x*.014+p.y*.004)*.70+.3*sin(12*t-.012*p.x);
        float2 src=p+float2(-2.7*comb,10*comb+3.4*sin(p.y*.12+t*5))*weight*loose;
        art=pigment(src);
    }else if(kind==10&&p.x>492&&p.x<818&&p.y<161){
        // The embedded head rocks about the bite of the blade.
        float2 v=p-float2(596,122);
        float m=smoothstep(513,585,p.x)*(1-smoothstep(696,769,p.x))*(1-smoothstep(81,153,p.y));
        float a=kick*.118*m;
        float2 tap=float2(v.x*cos(a)-v.y*sin(a),v.y*cos(a)+v.x*sin(a))-v;
        art=pigment(p+tap);
    }else if(kind==6&&p.y<230){
        float cap=(1-smoothstep(65,194,p.y))*(1-smoothstep(411,475,abs(p.x-512)));
        art=pigment(p+float2(0,cap*weight*(6.1+5*sin(t*9+p.x*.014))));
    }else if(kind==14&&p.y<315){
        // The membrane follows the horn a fraction later, on both sides.
        float dx=abs(p.x-512);
        float m=smoothstep(365,453,dx)*(1-smoothstep(181,287,p.y))*smoothstep(70,118,p.y);
        float beat=sin(11*t-.008*p.y)*weight*m;
        art=pigment(p+float2(-9*sign(p.x-512)*beat,6*beat));
    }else if(kind==15){
        float2 env=float2(uv.x*1045,(1-uv.y)*1505);
        if(env.x<230&&env.y>95&&env.y<315){
            float mask=(1-smoothstep(139,211,env.x))*smoothstep(102,142,env.y)*(1-smoothstep(232,315,env.y));
            float a=mask*(5*weight+11*kick);
            float2 src=uv+float2(a*.39/1045,-a/1505);
            art=tex2Dlod(_MainTex,float4(src,0,0));
        }
    }else if(kind==16){
        float2 raw=float2(uv.x*1066,(1-uv.y)*1476);
        float2 v=(float2(abs(raw.x-533),raw.y)-float2(374,179))/31;
        float r=length(v);
        if(r<1){
            float cut=atan2(v.y,v.x+.001);
            float face=floor(8*cut/6.283+.5)*.7854;
            float band=exp2(-19*(cos(face-.18)-1.6*t+.61)*(cos(face-.18)-1.6*t+.61));
            art.rgb+=float3(.49,.38,.36)*weight*band*smoothstep(.27,.7,r)*(1-smoothstep(.84,1,r));
        }
    }
    return art;
}
float4 apparatus(float4 art,float2 uv,float kind,float t,float strength){
    float key=strength;
    if(kind==1){
        strength=lerp(_Rest.y,1,key);
        t=_Rest.x;
    }else if(kind==4){
        // The fire is not extinguished between gestures.
        t=_Rest.x;
        strength=lerp(_Rest.y,1,key);
    }else{
        float2 beat=action();
        strength=beat.y;t=beat.x;
    }
    if(strength<=0&&kind!=1)return art;
    float2 raw=float2(uv.x*1024,(1-uv.y)*1536);
    if(kind>=10||kind==6)art=hardware(art,uv,kind,t,strength);
    if(kind==1)art=shuttle(art,raw,t,strength);
    else if(kind==2)art.rgb=clapper(art.rgb,raw,t,strength);
    else if(kind==3)art.rgb=transit(art.rgb,raw,t,strength);
    else if(kind==4)art.rgb=ventFire(art.rgb,raw,t,strength);
    else if(kind==5)art.rgb=objective(art.rgb,raw,t,strength);
    else if(kind==6)art.rgb=breathe(art.rgb,raw,t,strength);
    else if(kind==7)art=leaf(art,raw,t,strength);
    else if(kind==9)art.rgb=cooling(art.rgb,raw,t,strength);
    else if(kind==10)art.rgb=growthRings(art.rgb,raw,t,strength);
    else if(kind==11)art.rgb=brushedVisor(art.rgb,raw,t,strength);
    else if(kind==12)art.rgb=crown(art.rgb,raw,t,strength);
    else if(kind==13)art.rgb=tin(art.rgb,raw,t,strength);
    else if(kind==14)art.rgb=furnaceHorn(art.rgb,raw,t,strength);
    return art;
}
