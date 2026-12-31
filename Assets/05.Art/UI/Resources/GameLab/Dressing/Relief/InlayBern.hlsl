// Local coordinates follow the approved 1024 x 1536 painting, y down.
// The three packed masks are linear: all four channels describe separate pieces.
sampler2D _Steel, _Cap, _Glass;
float4 _BernState, _BernAction, _BernLight, _BernCloth;
float4 _Gaze, _Air, _Gate, _Sequence, _Timepiece;
float _Light, _Vowel;
static const float2 DIM=float2(1024.,1536.);
static const float piBern=3.14159265;
float sq(float x){return x*x;}
float gauss(float2 v){return exp(-dot(v,v));}
float hump(float v,float radius){return exp(-sq(v/radius));}
float inv(float a,float b,float x){return 1.-smoothstep(a,b,x);}
float pulse(float a,float b,float c,float t){return smoothstep(a,b,t)*inv(b,c,t);}
float hashBern(float2 p){
    float3 a=frac(p.xyx*float3(.1031,.1030,.0973));
    a+=dot(a,a.yzx+31.32);
    return frac((a.x+a.y)*a.z);
}
float grain(float2 p){
    float2 i=floor(p),q=frac(p);
    q=q*q*(3.-2.*q);
    return lerp(lerp(hashBern(i),hashBern(i+float2(1,0)),q.x),
                lerp(hashBern(i+float2(0,1)),hashBern(i+1.),q.x),q.y);
}
float fb(float2 p){return .53*grain(p)+.28*grain(p*2.11+7.)+.14*grain(p*4.53+17.)+.05*grain(p*8.7+1.);}
float4 art(float2 p){return readPlate(float2(p.x/1024.,1.-p.y/1536.));}
float4 plates(float2 p){return tex2D(_Steel,float2(p.x/1024.,1.-p.y/640.));}
float4 capMask(float2 p){return tex2D(_Cap,float2(p.x/1024.,1.-p.y/704.));}
float4 windows(float2 p){return tex2D(_Glass,float2(p.x/1024.,(1536.-p.y)/1024.));}
float beat(int j){return _Sequence[j];}
float exhale(){return .35*_Air.z+.5*max(_BernAction.x,0.);}
float answer(){return pulse(-.061,.11,.71,_BernCloth.y);}
float catchLight(){return pulse(.74,.923,1.51,_BernCloth.x);}

// The standard action is 240 x 50.4 at (238.2,630). At the panel's
// native density its centre is (508.31,1369) and it spans 491.5 x 103.2.
// Keep the circular end caps and stitched gold welt at their painted scale.
float dropSeat(float2 p){
    return 15.6*smoothstep(1308.,1412.,p.y)*inv(264.,393.,abs(p.x-512.));
}
float3 seatBern(float3 old,float2 src,float py){
    float lateral=abs(src.x-512.);
    if(lateral>357.||py<1306.||py>1436.)return old;
    float2 d=float2(src.x-508.31,py-1369.);
    float2 q=abs(d)-float2(209.4,15.45);
    float cap=length(max(q,float2(0.,0.)))+min(max(q.x,q.y),0.)-41.;
    // The leather gussets cover the old shoulders of the opening.
    float2 patchUV=abs(frac((float2(lateral,py)-float2(260.,1311.))/float2(61.,48.))-.5);
    float3 nap=art(float2(166.,1316.)+patchUV*float2(57.,44.)).rgb;
    float3 panel=nap*(.93-.32*hump(cap-9.,4.2));
    // Use two intact corners, adding the straight side rail between them.
    float u=src.x+(d.x<0.?-60.1:66.);
    float v=1368.75+sign(d.y)*max(0.,abs(d.y)-15.65);
    if(cap<-6.)v=lerp(1369.+.64*d.y,v,smoothstep(-12.,-6.,cap));
    float3 welt=art(float2(u,v)).rgb;
    float edge=inv(8.1,11.,cap);
    panel=lerp(panel,welt,edge);

    // Two lilies from the clasp finish the exposed leather on each side.
    float2 flower=float2(lateral-307.,py-1369.);
    if(abs(flower.x)<37.&&abs(flower.y)<38.){
        float span=lerp(33.,12.,smoothstep(6.,21.,flower.y));
        float3 lily=art(float2(512.,492.)+flower).rgb;
        float useGold=inv(span-1.,span,abs(flower.x))*inv(32.,34.,abs(flower.y));
        panel*=1.-.43*hump(length(flower*float2(1.,.74)),24.);
        panel=lerp(panel,lily,useGold*smoothstep(.13,.32,lily.r));
    }
    float cut=1.-smoothstep(1416.6,1419.4,src.y);
    float within=inv(320.,351.,lateral)*smoothstep(1309.,1311.,py)*cut;
    return lerp(old,panel,within);
}

Polished castBern(Piece piece){
    Polished o=castRelief(piece);
    float2 src=piece.ink.xy*DIM;
    float x=src.x,y=src.y,s=x<512.?-1.:1.,v=abs(x-512.);
    float t=_BernState.x,d=_BernState.y,op=_Gate.x;
    int k=(int)piece.ink.z;
    float3 p=o.pos;
    float shimmer=0.;
    if(k==0){
        float u=(y-496.)/819.;
        p.y-=u*d;
        o.pigment.y=p.y/1536.;
    }else if(k==1){
        // The flap is free above the brow, stitched to the rail at the bottom.
        p.xy=lerp(p.xy,src,smoothstep(381.,525.,y));
    }else if(k==2){
        float w=smoothstep(1320.,1485.,y)*smoothstep(80.,425.,v);
        p.y+=dropSeat(src)+w*(3.5*_Air.y+1.7*sin(2.21*t+.004*x))*_Light-d;
    }else if(k==4){
        float u=smoothstep(584.,1390.,y),phase=t*3.27-6.8*u-.011*v+s*.89;
        float freeLen=smoothstep(1107.,1444.,y);
        float strength=op*smoothstep(578.,744.,y)+(1.-op)*smoothstep(1181.,1430.,y);
        float tau=t-.174*u+.045*s;
        float tail=sin(tau*3.18-5.7*u+.33*s)+.49*cos(tau*4.677-4.22*u-s*.8);
        float gust=tail*8.8+_BernState.w*8.-10.67*_Air.y*sin(5.*u)+10.*_BernAction.x;
        float lift=smoothstep(318.,479.,v)*strength*_Light;
        float fan=freeLen*(17.4*tail+19.05*_BernAction.x-11.4*_Air.y);
        float drift=lift*(gust+fan+2.2*cos(phase*.49))-s*lift*freeLen*13.*_BernState.z;
        p.x+=s*drift*(.4+.6*smoothstep(390.,501.,v));
        p.z+=lift*(24.*sin(phase*.72)+12.*cos(phase*1.42)+gust*1.2);
        p.y+=lift*freeLen*(8.3*cos(phase)+7.6*_Air.y-11.3*_BernAction.x)-d;
        shimmer=(gust*.018+.112*sin(phase*2.))*lift;
    }
    o.norm=float3(shimmer,0.,0.);
    o.pos=p;
    o.clip=projectRelief(p);
    return o;
}

float3 shadowLeather(float2 p){
    float3 c=art(float2(368.+9.*sin(p.x*.042),252.+18.*sin(.043*p.y)+4.*cos(.037*p.x))).rgb;
    return c*.42+float3(.010,.014,.029);
}
float3 speak(float3 col,float2 p){
    if(_Vowel<=.001)return col;
    float dx=p.x-508.,t=dx/84.,y=p.y-(439.7-.0019*dx*dx);
    if(abs(t)>=1.||abs(y)>41.)return col;
    float lift=pow(saturate(1.-t*t),1.68)*_Vowel;
    float upper=-lift*6.8,lower=lift*13.9;
    float mask=inv(24.,41.,abs(y)),d=min(y-upper,lower-y);
    p.y-=lerp(upper,lower,smoothstep(-.3,.4,y-.25*lower))*mask;
    float3 rim=art(p).rgb;
    float3 inside=float3(.044,.012,.015)+float3(.212,.037,.039)*exp(-sq((lower-y-2.5)/4.1)-sq((t+.133)*1.76));
    inside+=float3(.081,.047,.026)*exp(-sq((d-.12)/1.4));
    rim=lerp(rim,inside,smoothstep(-.6,.92,d)*smoothstep(.035,.21,lift));
    return lerp(col,rim,mask*smoothstep(.0,.064,lift));
}
float2 lids(float x){
    float u=saturate((x-395.)/239.),span=4.*u*(1.-u),edge=lerp(361.5,351.,u);
    return float2(edge-(13.64+15.2*(u-.5))*span,edge+(31.6+7.9*(u-.5))*span);
}
float3 gaze(float3 col,float2 p){
    if(p.x<393.||p.x>637.||p.y<331.||p.y>395.)return col;
    const float2 irisC=float2(508.,357.);
    float2 bounds=lids(p.x);float top=bounds.x,low=bounds.y;
    float vis=smoothstep(-1.96,1.3,min(p.y-top,low-p.y));if(vis<.001)return col;
    float2 d=p-irisC,delta=_Gaze.xy,moving=d-delta;
    float rawLen=length(d/float2(45.5,41.5)),l=length(moving/float2(45.5,41.5));
    float2 g=float2(sin(d.y*.184)*.85,clamp(d.y*.384,-8.3,10.1)),off=float2(59.+.015*abs(d.x),0.);
    float3 enamel=lerp(art(irisC-off+g).rgb,art(irisC+off+g).rgb,smoothstep(-23.,23.,d.x));
    float depth=saturate(min(p.y-top,low-p.y)/18.);
    enamel*=lerp(float3(.867,.771,.75),float3(1.,1.,1.),sqrt(depth));
    float3 sclera=lerp(enamel,col,smoothstep(1.023,1.26,rawLen));
    float2 pp=irisC+moving,cap=lids(pp.x);
    pp.y=clamp(pp.y,cap.x+1.8,cap.y-3.2);
    float3 iris=art(pp).rgb;
    float3 res=lerp(iris,sclera,smoothstep(.944,1.009,l));
    res*=.76+.24*smoothstep(-2.,9.,p.y-top);
    res=lerp(col,res,smoothstep(0.,1.4,length(delta)));
    res+=float3(1.,.68,.15)*_BernAction.y*(.043+.44*hump(l-.66,.147));
    res+=float3(.62,.78,.98)*gauss((moving-float2(16.,-9.))/float2(4.,3.))*(.18+.42*_BernLight.x);
    if(_Gaze.z>.001){
        float lid=lerp(top-3.,low+6.,_Gaze.z),y=lid-p.y;
        float slant=(p.x-510.)/115.;
        float2 uv=float2((p.x-508.)*.054,(p.y-top-.24*_Gaze.z*(low-top))*.103);
        float gn=.59*grain(uv*3.15)+.29*grain(uv*6.62)+.12*grain(uv*15.4);
        float3 leather=float3(.104,.135,.219)*lerp(.67,1.19,gn);
        float ridge=hump(y-5.62-.31*sin(.07*p.x+y*.167),4.3);
        float bank=hump(p.y-top-10.,10.);
        float3 shut=leather*(.87-.2*sq(slant)+.076*sin(uv.x*1.5))*(1.-.51*hump(y-18.,10.));
        shut+=float3(.18,.24,.35)*(.49+gn)*ridge*exp(-sq(1.61*slant+.55));
        shut+=float3(.036,.044,.06)*bank*gn;
        shut*=.24+.76*smoothstep(.4,4.4,y);shut*=.43+.57*smoothstep(.52,5.1,p.y-top);
        res*=.60+.40*smoothstep(0.,8.,-y);
        res=lerp(res,shut,smoothstep(-.7,1.,y));
    }
    return lerp(col,res,vis);
}
// The plume is anchored inside the chalice, over the recessed glass. Its two
// soft tongues curl on different paths around a narrow pearl-white inner tongue.
float4 plume(float2 p){
    float en=_BernLight.x;
    if(en<.012||p.y>238.)return 0.;
    float height=(170.+12.*sin(4.24*_BernState.x)+9.5*cos(7.3*_BernState.x)+18.*_BernAction.x)*(.34+.717*en);
    float awake=_BernAction.y;
    height+=awake*83.+22.*_BernAction.x*_Light+7.*sin(_BernState.x*4.71)*_BernLight.x;
    if(_BernCloth.w>.5)height=135.+8.2*sin(4.24*_BernState.x)+5.3*cos(7.3*_BernState.x)+22.*_BernLight.y;
    else height=min(height,_Gate.x>.67?211.:292.);
    float h=(235.-p.y)/height;
    float u=(p.x-512.)/height;
    float drift=(_BernState.w*.115-_BernState.z*.179+.025*sin(6.8*_BernState.x))*h*h;
    float swell=max(0.,awake+.47*_BernAction.x+.29*_BernAction.z+.32*_BernAction.w);
    float n=fb(float2(u*4.9,h*4.6-_BernState.x*2.86));
    float f=sin(h*10.7-_BernState.x*3.93+.52*sin(_BernState.x*2.))*(.049+.034*h)+.062*h*sin(_BernState.x*2.4-h*7.2);
    float mid=(f+(n-.5)*.135)*smoothstep(-.05,.47,h)+drift+.042*h*h*sin(3.43*_BernState.x-5.*h);
    float width=.144*pow(saturate(1.-h),.79)*(.88+.24*sin(8.2*h-4.6*_BernState.x+1.2))*(.38+.62*smoothstep(-.025,.14,h));
    float widthX=width*(.71+.57*n)*(1.+.49*swell);
    float d=abs(u-mid),s=widthX-d;
    float a=smoothstep(-.018,.016,s)*inv(.86,1.08,h);
    float ribbon=abs(u-mid*.68-.14*sin(5.96*h-_BernState.x*2.4-.1)*sin(piBern*min(h,1.12)));
    float b=smoothstep(-.014,.005,.035*(1.-h)-ribbon)*inv(.75,1.02,h);
    float edge=hump(d-widthX,.0095)*inv(.75,1.01,h);
    // Two handed vortices peel from the same point in the cup and curl back over the core.
    float spin=_BernState.x*5.9-h*8.26+sin(3.*_BernState.x+.7*h);
    float sp=saturate(h*2.4)*pow(saturate(1.-h),.53);
    float L=abs(u-(.132+.082*swell)*sp*cos(spin)-.34*mid+sp*.054);
    float R=abs(u+(.225+.091*swell)*sp*cos(spin+.41)-.49*mid-sp*.072);
    float fin=inv(.693,1.,h)*smoothstep(.065,.19,h);
    float tracer=(hump(L,.0145+.006*awake)+hump(R,.013+.005*swell))*fin;
    float shard=(hump(L,.043)+hump(R,.033))*fin;
    float core=hump(d,.45*width+.003)*smoothstep(0.,.031,s)*inv(.51,.94,h);
    float glow=exp(-14.*d)*inv(.71,1.15,h);
    float3 c=float3(.097,.294,1.17)+float3(.156,.167,.315)*n;
    c+=float3(.706,.66,.48)*(.954*core+.73*edge+.51*b);
    c+=float3(.52,.51,.63)*gauss(float2(u*17.,(h-.108)*5.));
    c+=float3(.321,.603,.937)*tracer;
    c+=float3(.059,.112,.457)*shard;
    float alpha=saturate(.92*a+.93*b+edge*.72+glow*.44+.73*tracer+.21*shard)*smoothstep(-.026,.038,h)*smoothstep(.04,.22,en);
    return float4(c,alpha);
}
float4 lightBern(Polished face) : SV_Target {
    float2 src=face.pigment.xy*DIM;
    int K=(int)face.pigment.z;
    float layern=step(7.5,face.pigment.w);
    float rown=face.pigment.w-8.*layern;
    float side=src.x<512.?-1.:1.,fpos=face.pos.y;
    float lightTurn=face.norm.x;
    float2 uv=src/DIM;float x=src.x,y=src.y;
    float v=abs(x-512.);
    float4 c=art(src);
    float metal=0.;
    float radiance=_BernLight.x*(.87+.078*sin(_BernState.x*5.7)+.041*cos(8.6*_BernState.x));
    if(K==0){
        if(v>478.)discard;
        if(fpos<561.)c.a*=inv(422.,449.,v);
        if(v>361.){
            float4 panes=windows(src);
            float hide=max(panes.r,panes.g);
            c.rgb=lerp(c.rgb,shadowLeather(src),max(hide,smoothstep(380.,400.,v))*.95);
            c.a*=inv(461.,479.,v);
        }
        float shade=1.-.6*exp(-max(0.,fpos-576.)/19.);
        c.rgb*=shade;
    }
    if(K==1){
        float4 cap=capMask(src),s=plates(src);
        float steel=max(max(s.r,s.g),max(s.b,s.a));
        float overlap=1.-smoothstep(571.,577.,y);
        float seamEdge=574.+(v-359.)*.458;
        float lip=lerp(overlap,inv(seamEdge-7.,seamEdge+3.,y),smoothstep(332.,369.,v));
        float cape=max(lip*inv(357.,381.,v),cap.b);
        c.a*=lerp(overlap,cape,smoothstep(491.,537.,y)*smoothstep(349.,391.,v));
        c.a*=max(lip,cap.b);
        c.rgb*=1.-.32*hump(y-seamEdge-3.,6.)*smoothstep(316.,420.,v);
        if(steel>.001){
                c.rgb=lerp(c.rgb,shadowLeather(src),steel);
                c.a*=1.-steel*smoothstep(378.,438.,v)*inv(413.,500.,y);
        }
        c.rgb=lerp(c.rgb,shadowLeather(src),cap.r*.93);
        c.a*=1.-cap.g*inv(204.,224.,y);
        c.rgb=gaze(c.rgb,src);c.rgb=speak(c.rgb,src);
        c.rgb+=float3(.03,.108,.205)*radiance*gauss((src-float2(512.,273.))/float2(220.,58.));
        c.rgb*=1.-.28*gauss((src-float2(515.,296.))/float2(124.,17.));
        metal=smoothstep(440.,456.,y)*inv(511.,518.,y)*smoothstep(.39,.92,c.r);
        float carry=hump(v-312.+451.*(_BernCloth.x-.86),37.)+hump(v-278.+439.*(_BernCloth.y-.028),38.);
        c.rgb+=metal*float3(.74,.47,.14)*carry;
        c.rgb+=float3(.012,.05,.154)*carry*inv(412.,513.,y);
        c.rgb+=float3(.019,.084,.196)*exhale()*hump(y-288.,107.)*hump(v,299.);
    }
    if(K==2){
        c.a*=smoothstep(1277.,1289.,y);
        if(v>232.)c.a*=1.-windows(src).a;
        c.rgb=seatBern(c.rgb,src,fpos+_BernState.y);
        metal=smoothstep(.51,.96,c.r)*smoothstep(1350.,1483.,y);
        float footer=pulse(.325,.64,1.425,_BernCloth.z)+pulse(.20,.391,1.06,_Timepiece.y);
        c.rgb+=float3(.069,.318,.915)*footer*gauss((src-float2(512.,1458.))/float2(45.,38.));
        c.rgb+=metal*float3(.92,.571,.211)*hump(v-384.+477.*footer,73.)*footer;
    }
    if(K==3){
        int j=int(rown+.5);float ready=1.;
        float age=_BernLight.w-.42-.49*float(j),flash=beat(j);
        float4 glassMask=windows(src);
        float cut=smoothstep(577.,585.,fpos)*inv(1301.-_BernState.y,1308.-_BernState.y,fpos)*smoothstep(.024,.134,_Gate.x);
        c.a*=((j&1)==0?glassMask.r:glassMask.g)*cut;
        // Behind the hanging silk the brass frame and glass are symmetric. Borrow the complete
        // upright from the other side of the same window. No blue fabric travels with the glass.
        if(j==1||j==3){
                float dx=x-(j==1?93.:933.5);
                float outer=j==1?-dx:dx;
                float cutAt=j==1?max(-2.,58.-.377*(y-1046.)):max(15.,48.-.505*(y-1129.));
                float cover=smoothstep(cutAt-6.,cutAt+1.,outer)*smoothstep(1006.,1049.,y);
                float3 inner=art(float2(x-2.*dx,y)).rgb;
                c.rgb=lerp(c.rgb,inner,cover);
                if(outer>-2.&&y>1173.&&j==1)c.rgb=lerp(c.rgb,art(float2(x-2.*dx,y)).rgb,smoothstep(1173.,1196.,y));
                if(j==1&&y>1199.&&abs(dx)<12.)c.rgb=lerp(c.rgb,art(float2(106.+dx*.45,y)).rgb,smoothstep(1199.,1203.,y)*inv(5.,11.,abs(dx)));
                if(j==3&&y>1199.&&abs(dx)<19.)c.rgb=lerp(c.rgb,art(float2(912.+dx*.45,y)).rgb,smoothstep(1199.,1203.,y)*inv(11.,19.,abs(dx)));
                c.a*=inv(1210.,1211.5,y);
        }else c.a*=inv(894.,895.5,y);
        float act=smoothstep(-.04,.075,age);
        act=.55+.45*act;
        float height=(float(j&1)*304.+752.)-y;
        float strike=exp(-sq((height-((age-.063)*1090.))/74.));
        float stained=smoothstep(.12,.46,c.b-c.r),gold=smoothstep(.16,.39,c.r-c.b);
        float w=.72+.17*cos(_BernState.x*2.43+float(j))+.11*cos(_BernState.x*3.4+height*.048);
        c.rgb*=lerp(float3(.35,.35,.45),float3(1.,1.,1.),act*.85+.15);
        c.rgb+=glassMask.b*float3(.12,.28,.47)*stained*(act*w*.48+flash*.69);
        c.rgb+=float3(.79,.50,.13)*(flash*.46+strike*.52+act*.095*w)*gold;
        // Raking illumination moves over the bevels of the inlaid weapons. Each offset
        // follows the orientation of the original sword, shield, greatsword or crook.
        float2 along=float2(x-(j<2?93.:933.),height)/float2(47.,148.);
        float rolled=along.y+.21*along.x;
        float glimmer=hump(rolled-1.18+age*2.37,.056);
        float glasslight=hump(rolled+.19+.8*cos(_BernState.x*1.78+float(j)*1.47),.113);
        float foil=gold*glassMask.b*(glimmer*.66+glasslight*.22);
        c.rgb+=float3(.87,.78,.51)*foil;
        c.rgb+=float3(.047,.135,.27)*stained*glasslight;
        float castLight=pulse(-.13,.21,1.1,age);
        float lanceGlow=hump(along.x+.064,.386)*hump(along.y,.641);
        float echo=hump(along.y+(j==3?-.695:.427)*along.x+.86-1.797*age,.148);
        c.rgb+=float3(.043,.217,.69)*castLight*(lanceGlow+echo)*glassMask.b;
        c.rgb+=float3(.48,.439,.181)*castLight*echo*gold;
        c.rgb+=float3(.094,.251,.746)*glassMask.b*(_BernLight.y*.52+answer()*.38)*stained;
        c.rgb+=float3(.47,.67,1.01)*strike*(.1+.51*glassMask.b);
        c.rgb+=float3(.22,.47,1.)*flash*(.13+.08*sin(_BernState.x*17.));
        c.rgb*=1.-.20*ready*inv(581.,603.,fpos);
        metal=saturate(gold*.86+stained*.3);
        c.rgb+=float3(.8,.9,1.)*hump(uv.x-.09-(j<2?0.:.82),.052)*hump(((y-583.-304.*float(j&1))/338.)-.76+age*.93,.053)*.46;
    }
    if(K==4){
        c.a*=windows(src).a*smoothstep(501.,533.,fpos);
        c.rgb*=1.+lightTurn*.39;
        float q=beat(side<0.?1:3);
        c.rgb+=float3(.012,.042,.082)*q;
        float shimmer=(.24+.69*hump(cos(.0146*src.y-_BernState.x*3.8),.38))*(exhale()+.751*q+.294*_BernState.w*.32+.64*_BernLight.y);
        c.rgb+=float3(.063,.17,.41)*shimmer*smoothstep(.015,.35,c.b-c.r);
        metal=smoothstep(.51,.86,c.r);
    }
    if(K==5){
        c.a*=capMask(src).g;
        float blue=smoothstep(.065,.27,c.b-c.r);
        float center=gauss((src-float2(513.,152.))/float2(43.,73.));
        // Only the portion inside the actual arch should remain as passive glass.
        float archY=102.+sq((x-512.)*.043);
        if(v<78.){
                float conceal=inv(25.,62.,v)*smoothstep(116.,137.,y);
                c.a*=smoothstep(archY-1.,archY+1.,y);
                float r=length((src-float2(512.,234.))*float2(.83,1.));
                float az=atan2(234.-y,x-512.);
                float2 mirrored=float2(511.-abs(cos(az+.62))*r*1.2,234.-r*abs(sin(az+.62)));
                float3 glass=art(mirrored).rgb;
                glass=lerp(glass,float3(.10,.27,.86),.27);
                c.rgb=lerp(c.rgb,glass,conceal);
                c.rgb=lerp(c.rgb,art(float2(435.,y+11.)).rgb,.76*inv(108.,122.,y)*inv(27.,48.,v));
        }
        c.rgb*=lerp(.71,1.,radiance);
        float span=atan2((x-512.)*.738,235.-y);
        float faceted=pow(saturate(.5+.5*cos(8.1*span+3.1*_BernState.x)),3.);
        c.rgb+=float3(.038,.223,.49)*faceted*radiance*blue*(.75+exhale());
        c.rgb+=float3(.061,.16,.43)*radiance*gauss((src-float2(488.,182.))/float2(224.,91.))*hump(abs(x-512.)+101.-343.*frac(.588*_BernState.x),38.);
        c.rgb+=float3(.071,.245,.691)*inv(211.,258.,v)*blue*_BernAction.x;
        c.rgb+=float3(.018,.113,.32)*(blue+.34*center)*radiance*(.72+.22*sin(5.*_BernState.x+abs(x-512.)/27.));
        metal=smoothstep(.36,.88,c.r);
    }
    if(K==6){
            c.a*=capMask(src).r;
            float v1=length((src-float2(512.,217.))/float2(89.,18.));
            float pool=inv(.89,1.045,v1);
            float t=fb(src*.042+float2(-_BernState.x*.75,_BernState.x*.64));
            float3 inkwell=float3(.025,.034,.103)*(.51+1.7*t)+float3(.056,.23,.74)*radiance*hump(v1,.56);
            c.rgb=lerp(c.rgb,inkwell,pool);
            c.rgb+=float3(.069,.25,.54)*gauss((src-float2(512,234))/float2(45.,21.))*radiance;
            c.rgb+=float3(.21,.53,1.14)*gauss((src-float2(512.,219.))/float2(66.,19.))*pulse(-.25,.009,.19,_BernCloth.z);
            metal=smoothstep(.43,.86,c.r);
    }
    if(K==7){
        c.a*=plates(src)[int(rown+.5)];
        float level=rown;
        float glint=hump(v-(278.+60.*cos(_BernState.x*1.6+.6*side+level*.31)),65.);
        float shine=.066*(.36+.64*glint)*smoothstep(.32,.7,c.r);
        float light=radiance*(.84+.16*sin(3.*_BernState.x+level+side));
        c.rgb+=float3(.095,.238,.47)*light*glint*.42+float3(.76,.69,.55)*shine;
        c.rgb*=.986+.087*sin(_BernState.x*2.29+level*.94-.42*side);
        float drag=.057*level;
        float impact=pulse(.072,.295,.905,_BernCloth.z-drag)+.81*_Air.z+.51*_BernLight.y;
        float ready=side<0.?catchLight():answer();
        float travel=(side<0.?_BernCloth.x-.755:_BernCloth.y+.107)-drag;
        float waveLocation=hump(v-503.+travel*565.-(y-279.)*.447,42.);
        float flare=impact*glint+ready*waveLocation*.72;
        float echo=hump(v-406.+_BernLight.z*964.-(y-182.)*.34,47.);
        c.rgb+=float3(.138,.438,.913)*_BernLight.y*echo*(side>0.?1.:.18);
        float blueTone=inv(.1,.44,c.r-c.b),sun=smoothstep(.04,.28,c.r-c.b);
        c.rgb+=float3(.097,.27,.58)*(ready*.301+flare*.657)*blueTone;
        c.rgb+=float3(.74,.541,.215)*(flare+.38*ready)*sun;
        float strand=hump(v+136.-(_BernCloth.z-drag-.035)*920.+(y-217.)*.267,38.)
                                                        +hump(v+176.-(_Timepiece.y-drag-.035)*836.+(y-254.)*.326,52.);
        c.rgb+=float3(.296,.492,.668)*strand*(.3+.7*smoothstep(.291,.78,c.r));
        c.rgb+=float3(.028,.15,.31)*pow(saturate(.43+.56*cos(v*.033-y*.028+_BernState.x*3.3)),3.)*(.45+.61*flare)*smoothstep(.08,.42,c.r);
        metal=smoothstep(.31,.96,c.r);
    }
    if(K==9){
        c.a*=inv(.035,.16,_Gate.x)*smoothstep(597.,607.,fpos);
        c.rgb*=float3(.87,.88,.92);
    }
    if(K==12)c=plume(src);
    clip(c.a-.003);
    if(layern>.5)c.rgb*=float3(.31,.34,.45);
    if(K!=12){
            float sweep=(face.pos.x-512.)*.00076-(face.pos.y-440.)*.00031;
            float sheen=hump(sweep-(_BernCloth.z+.055)*1.44+.49,.12)
                                                            +.48*hump(sweep-_Timepiece.y*1.03+.57,.12);
            c.rgb+=float3(.79,.78,.65)*sheen*metal*.64;
            c.rgb+=float3(.073,.158,.275)*_BernLight.x*gauss((face.pos.xy-float2(512.,224.))/float2(143.,95.));
    }
    return float4(c.rgb,c.a);
}
