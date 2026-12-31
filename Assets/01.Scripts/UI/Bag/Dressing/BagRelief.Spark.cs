using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BagRelief
    {
        static readonly Color Pearl=new(1,.877f,.633f),Ivory=new(1,.948f,.767f),
            Gold=new(1,.644f,.27f),Honey=new(1,.531f,.143f),Opal=new(.622f,.849f,1),
            Ice=new(.44f,.566f,1),Ink=new(.533f,.219f,.956f),Plum=new(.952f,.334f,.436f),
            Peach=new(1,.722f,.417f),Turquoise=new(.58f,.85f,.86f);

        void Scatter()
        {
            switch(id){
                case "theatre":TheatreLights();break;
                case "bern":BernEmbers();break;
                case "hour":HourMist();break;
                case "light":Wind();break;
                case "dark":Filings();break;
                case "myth":Water();break;
                case "cosmos":Constellation();break;
                case "witch":Magic();break;
            }
        }

        static readonly (float x,float y,float vx,float vy,float start,float duration,float gain)[] vents={
            (410,163,261,-184,1.155f,.621f,1),(456,211,327,-142,1.212f,.758f,.8f),
            (430,281,296,-54,1.272f,.591f,.77f),(466,470,202,-196,1.020f,.7f,.5f),
            (487,710,155,-133,.775f,.69f,.54f),(464,935,161,-116,.611f,.65f,.41f)
        };
        static readonly Vector2[] brass={new(108,1211),new(110,1001),new(111,780),new(124,615),new(125,452)};

        // Air spills from the back of each vent. The gold wisps pass in front of
        // alternate blades. Delayed flecks decelerate in the trailing wake.
        void Wind()
        {
            float warmth=.5f+.5f*Sin(t*1.76f);
            mist.Dot(522.5f,176,93,144,134,Gold,(.036f+.042f*warmth)*q);
            if(outward&&beam>.001f){
                float head=1-Smooth(age,1.456f,2.47f);
                mist.Patch(522.5f,176,93,162,130,0,3,Gold,.77f*beam);
                mist.Patch(522.5f,176,106,78,85,0,3,Ivory,.94f*beam);
                mist.Patch(522.5f,165,-225,482,414,0,3,Honey,.62f*beam);
                for(int i=-6;i<=6;i++){
                    float k=i*.191f+.047f*head,d=349+i%3*41+48*head;
                    // Let every ray finish its falloff inside the render target.
                    // A staggered crest avoids a flat edge as the crown opens.
                    float rise=191-panel.window.yMin-46+16*Cos(i*2.3f)+14*head;
                    d=Min(d,rise/Cos(k)-75);
                    Vector3 start=new Vector3(522.5f+Sin(k)*75,191-Cos(k)*75,k-PI/2);
                    for(int n=1;n<=8;n++){
                        float r=75+n*d/8;
                        Vector3 to=new(522.5f+Sin(k)*r,191-Cos(k)*r,k-PI/2);
                        bool odd=(i&1)!=0;
                        mist.Trail(start,to,(n-1)*.125f,n*.125f,-235,29+5*Cos(i*4.15f),odd?Pearl:Gold,beam*(odd?.118f:.18f));
                        start=to;
                    }
                }
            }
            for(int side=-1;side<=1;side+=2){
                for(int j=0;j<brass.Length;j++){
                    float x=brass[j].x; if(side>0)x=1045-x;
                    float u=.215f+j*.068f;
                    float glow=Pulse(p,u-.034f,u+.012f,u+.11f);
                    glow+=q*.22f*Pulse(Repeat(.242f*t-j*.095f,1),0,.042f,.167f);
                    mist.Patch(x,brass[j].y,100,36,36,0,4,Gold,glow*.57f);
                    mist.Dot(x,brass[j].y-3,100,14,3,Ivory,glow*.67f,-.65f);
                }
                float shift=side>0?.023f:0;
                float vent=outward?Pulse(age,1.045f,1.348f,2.16f):.5f*Pulse(age,.23f,.414f,.91f);
                mist.Patch(522.5f+side*449,294,-221,276,296,0,3,Gold,vent*.32f);
                for(int j=0;j<vents.Length;j++){
                    var v=vents[j];
                    float life=outward?(age-v.start-shift)/v.duration:1-(age-1.5f+v.start-shift)/(v.duration*.85f);
                    if(life<0||life>1)continue;
                    float env=Pulse(life,0,.332f,1)*v.gain*(outward?1:.34f);
                    float begin=Max(0,life*1.7f-.73f),end=Min(1,life*2.23f+.16f);
                    bool back=(j&1)==1;
                    float z=back?-224:64;
                    Vector3 prior=default,rim=default;
                    for(int n=0;n<=18;n++){
                        float a=n/18f,u=Mix(begin,end,a),angle=u*4.9f+.57f*j+.39f*life;
                        float s=Sin(angle),c=Cos(angle);
                        float dx=v.x+v.vx*(1.22f*u-.24f*u*u)+7*s;
                        float dy=v.y+v.vy*u+(32+j*.5f)*s+24*life;
                        Vector3 to=new(522.5f+side*dx,dy,Atan2(v.vy+(32+j*.5f)*4.9f*c,side*(v.vx*(1.22f-.48f*u)+33*c)));
                        Vector3 edge=new(to.x,to.y+13+7*s,to.z);
                        if(n>0){
                            float prev=(n-1)/18f;
                            mist.Trail(prior,to,prev,a,z,19,back?Turquoise:Pearl,.186f*env);
                            mist.Trail(prior,to,prev,a,z,4.6f,Ivory,.417f*env);
                            mist.Trail(rim,edge,prev,a,z,1.9f,Pearl,.247f*env);
                        }
                        prior=to;rim=edge;
                    }
                }
                if(!outward||age>3.61f||age<.56f)continue;
                for(int i=0;i<68;i++){
                    int seed=i*10+(side+1)*340;
                    bool solar=i<20,low=i>=49;
                    float dt=age-(solar?1.266f+Seed(seed)*.27f:low?.65f+Seed(seed)*.46f:1.063f+Seed(seed)*.304f);
                    float life=dt/(.6f+Seed(seed+1)*1.32f);
                    if(life<=0||life>=1)continue;
                    float dx=solar?24+Seed(seed+2)*100:low?458+Seed(seed+2)*56:367+Seed(seed+2)*107;
                    float y=solar?41+Seed(seed+3)*79:low?498+Seed(seed+3)*647:190+Seed(seed+3)*224;
                    float vy=solar?-428-Seed(seed+4)*341:low?-82-Seed(seed+4)*221:-312+Seed(seed+4)*397;
                    float vx=solar?57+Seed(seed+5)*240:low?142+Seed(seed+5)*131:301+Seed(seed+5)*518;
                    float k=(1-Exp(-3.08f*dt))/3.08f,n=Seed(seed+6),b=Tau*Seed(seed+7);
                    dx+=vx*k+(Sin(6.12f*dt+b)-Sin(b))*9*dt;
                    float x=522.5f+side*dx;
                    y+=vy*k+33*dt*dt+(Cos(4.24f*dt+b)-Cos(b))*11*dt;
                    float spin=Tau*Seed(seed+8)+6.27f*dt,glint=Sin(spin*1.23f);
                    float shimmer=glint*glint*.74f+.26f;
                    float alpha=Pulse(life,0,.109f,1)*shimmer*(low?.73f:1)*(1-Smooth(dx,677,793))*Smooth(y,-219,-140);
                    float size=(3.38f+n*5.71f)*(.75f+.25f*shimmer);
                    float h=size*(.83f+.42f*Exp(-5*life)),w=size*(.34f+.47f*Abs(Cos(spin)));
                    float z=solar&&n<.27f?-201:n<.17f?-130:118;
                    Color dye=i%3==0?Ivory:i%3==1?Pearl:Gold;
                    mist.Patch(x,y,z,h*3.28f,h*3.28f,0,4,dye,alpha*.92f);
                    mist.Patch(x,y,z,w,h,spin,n>.56f?1:0,dye,Min(1,alpha*1.66f));
                }
            }
        }
        void Filings()
        {
            Paper(3,true);
            float turn=Pulse(p,.025f,.192f,.411f);
            mist.Dot(517,1452,65,107,125,Ink,.294f*turn);
            mist.Star(504,1430,66,11+12*turn,.35f,Opal,.69f*turn);
            float a=Pulse(p,.264f,.873f,1)*.84f+.39f*beam;
            mist.Dot(517,141-crystalRise,71,154+56*a,184,Ink,.113f+.33f*a+.039f*Sin(t*2.2f));
            mist.Star(514,38-crystalRise*.92f,66,21+beam*39,.35f,Opal,.115f+.22f*a+.49f*beam);
            for(int j=0;j<5;j++){
                float phase=t*.54f+j*2.165f+release*4.7f;
                float z=Sin(phase)>.1f?61:-20;
                Vector3 from=default;
                for(int i=0;i<=20;i++){
                    float u=i/20f,b=phase+2.9f*u,rx=(61+100*u)*(.95f+.42f*a);
                    Vector3 to=new(517+Cos(b)*rx,208-crystalRise-224*u+16*Sin(b),
                        Atan2(-224+46*Cos(b),100*Cos(b)-rx*2.9f*Sin(b)));
                    bool warm=(j&1)!=0;
                    if(i>0)mist.Trail(from,to,u-.05f,u,z,3.4f+.71f*j,warm?Ink:Opal,
                        (.056f+.19f*beam+.151f*a)*(warm?.45f:.31f));
                    from=to;
                }
            }
            for(int i=0;i<73;i++){
                float at=Seed(i),size=Seed(i+92),k=Seed(i+165),side=(i&1)==1?-1:1;
                if(i<27){
                    float u=Repeat(t*(.097f+.093f*k)+at,1);
                    float x=517+side*(61+130*(1-u)+19*Sin(u*5+13*k));
                    float y=236-271*u-crystalRise*.42f;
                    mist.Patch(x,y,68,1.4f+2.23f*size,2+4*k,.75f*side,1,i%3!=0?Ink:Ivory,.44f*Sin(PI*u));
                }
                float dt=age-1.163f-.24f*at;
                if(!outward||dt<0||dt>.93f)continue;
                float b=Pulse(dt,0,.068f,.93f);
                float x2=517+side*(28+(.73f-.73f*Exp(-3.6f*dt))*(396+size*317));
                float y2=97+221*size+dt*(226*k-392)+113*dt*dt;
                mist.Patch(x2,y2,87,1+3*k,(2+4*size)*b,side*.6f+dt*6,1,i%3!=0?Ink:Opal,b*.69f);
            }
            for(int d=-1;d<=1;d+=2)mist.Dot(517+d*373,382,66,69,58,Ink,.32f*Pulse(p,.26f,.49f,.782f));
        }

        void Water()
        {
            float cycle=Phase*Tau/10.8f;
            float open=Smooth(p,.034f,.376f),unfurl=Smooth(p,.346f,.795f);
            float y0=altar-77-12.1f*open+18*arrival+1.68f*Sin(cycle*3);
            float radius=.764f+.085f*open+.061f*unfurl+.052f*Pulse(p,.45f,.604f,.797f)+.022f*Sin(cycle*2)-.124f*arrival;
            mist.Dot(517,y0,4,228,211,Honey,.09f+.094f*unfurl+.08f*arrival);
            for(int j=0;j<8;j++){
                float angle=Tau*j/8,twinkle=.5f+.5f*Sin(4*cycle-j*1.456f);
                float reach=radius*((j&1)==1?107:128);
                mist.Star(517+reach*Sin(angle),y0-reach*Cos(angle),12,3+2.6f*twinkle+arrival*8,angle,
                    Pearl,.53f*twinkle*unfurl+.48f*arrival,1.74f);
            }
            mist.Dot(517,water,88,147,196,Honey,.168f*dia+.201f*arrival);
            mist.Dot(517,altar-6,94,208,105,Pearl,.081f+.129f*arrival);
            float splash=Pulse(p,.34f,.43f,.638f);
            mist.Star(515,altar-4,82,10+43*splash,.021f,Ivory,.121f+.135f*splash,1.98f);
            for(int d=-1;d<=1;d+=2){
                float rail=f[16];
                float phase=Pulse(p,.396f,.519f,.68f);
                if(phase>.01f){
                    float u=Smooth(p,.397f,.581f);
                    mist.Dot(517+d*(111+286*u),253+58*u+141*u*u,97,187,137,Honey,.41f*phase);
                    for(int k=0;k<11;k++){
                        float v=Smooth(p,.391f+k*.003f,.568f+k*.004f);
                        float x=517+d*(89+336*Sin(v*PI*.5f));
                        float y=altar+18+v*(436-altar)+137*v*v-43*Sin(PI*v);
                        mist.Dot(x,y,92,(k==0?3.2f:1.88f)*(.77f+Sin(t*4+k)*.21f),4.2f,Pearl,.9f*phase);
                        if(k==0){
                            mist.Star(x,y,87,14,.31f,Ivory,.5f*phase);
                            mist.Dot(x,y,89,47,49,Honey,.55f*phase);
                        }
                    }
                }
                mist.Dot(517+d*424,rail,68,96,182,Pearl,.16f*Pulse(p,.539f,.65f,.87f));
                if(rail>612&&rail<1200)mist.Star(517+d*424,rail,64,18,.57f,Ivory,.48f);
                for(int j=0;j<6;j++){
                    float step=Repeat(j/6f+t*.91f,1);
                    mist.Patch(517+d*(32+9.5f*step),1373+107*step,64,2.2f,5,step*.46f,0,Ivory,.54f*q*Sin(PI*step));
                }
            }
            mist.Dot(517,1388,76,140,99,Honey,(.13f+.27f*q+.47f*beam)*.542f);
            mist.Star(508,1364,77,18+7*Sin(2.4f*t),.317f,Ivory,.36f*q+.64f*beam);
        }

        void Constellation()
        {
            float drive=f[15],wave=f[19],flow=Pulse(p,.315f,.673f,.992f);
            for(int j=0;j<128;j++){
                float k=Seed(j+6),r=.064f+1.04f*Sqrt(Seed(j+222));
                float u=Seed(j+461)*Tau-f[13]-.044f*t*k;
                float x=512+184*r*Cos(u),y=215+68*r*Sin(u)-.13f*(x-512)+(Seed(j+1096)-.5f)*28;
                float alpha=.31f+.225f*Sin(3.7f*t+33*k)+.22f*wave;
                if(Seed(j+1096)<.35f)alpha*=.31f;
                float size=2.3f+2*k;
                Color hue=j%3==0?Pearl:j%3==2?Opal:Ice;
                mist.Dot(x,y,19,size,size,hue,alpha);
                if(j%14==0)mist.Star(x,y,22,3.7f+k*5,.41f+k*.53f,hue,alpha*.75f,1.21f);
            }
            mist.Dot(512,215,17,133,65,Pearl,.19f+.18f*wave,-.37f);
            mist.Star(512,97,82,18+4.1f*Sin(.942f*t)+18*flow,.3f,Opal,.42f+.276f*flow);
            for(int i=0;i<2;i++){
                Vector4 planet=spheres[i];
                float r=planet.w;
                int d=i==1?1:-1;
                mist.Star(planet.x-.75f*r,planet.y-.55f*r,planet.z+26,14,.426f,Pearl,
                    .185f+.116f*Cos(d+2*t)+.291f*wave,1.14f);
                mist.Dot(planet.x-.61f*r,planet.y-.36f*r,planet.z+35,1.48f*r,1.4f*r,
                    d==1?Pearl:Opal,.21f+.16f*wave);
                float v=Repeat(t*.153f+.46f*(d+1)+drive*.714f,1);
                float ky=484+v*830,kx=512+d*(439+26*Cos(ky*.013f));
                float weight=Smooth(v,.011f,.157f)*(1-Smooth(v,.862f,1));
                mist.Star(kx,ky,38,11.68f,.35f,Opal,.316f*weight);
                mist.Dot(kx,ky,43,92,137,Ice,.141f*weight);
            }
            float flash=.061f+.067f*(1+Cos(t*1.413f))+.718f*f[14]+.426f*beam;
            mist.Dot(511,1417,46,120,135,Pearl,.471f*flash);
            float a=t*Tau/13.2f+drive*PI;
            mist.Star(511+49*Cos(a),1417+49*Sin(a),31,8+21*flash,-.21f,Pearl,.12f+.69f*flash);
        }

        void Paper(int count,bool bat)
        {
            for(int i=0;i<count;i++){
                var body=flutter[i];
                if(body.w<.012f)continue;
                float s=Min(1.49f,body.w),x=body.x,y=body.y;
                if(bat)mist.Dot(x,y,83,95*s,76*s,Ink,.201f*s);
                else{
                    mist.Dot(x,y,134,69,57,Peach,.163f*s);
                    for(int j=0;j<6;j++){
                        float near=Repeat(t*1.21f+j*.167f,1),a=2.71f*t+j;
                        mist.Dot(x+Sin(3*a+j)*near*24,y+37*near,168,4.7f-3.3f*near,
                            6.6f-4.3f*near,Opal,.37f*s*(1-near));
                    }
                }
            }
        }

        void Magic()
        {
            Paper(2,false);
            float u=Clamp01(f[16])*15;
            int index=Min(14,FloorToInt(u));
            Vector2 knot=Vector2.Lerp(rope[index],rope[index+1],u-index);
            mist.Star(knot.x,knot.y,49,18+7*f[13],.283f,Peach,.68f*f[13]);
            mist.Dot(knot.x,knot.y,46,39,48,Peach,.51f*f[13]);
            mist.Dot(792,483,47,71,82,Peach,.49f*Pulse(p,.485f,.592f,.703f));
            float caress=.25f+.12f*Sin(t*2.13f)+.67f*beam;
            mist.Dot(522,1426,42,83,77,Plum,.391f*caress);
            mist.Star(517,1414,54,13+13*beam,.712f,Peach,caress*.51f);
            for(int j=0;j<28;j++){
                float k=Seed(j+58),h=Seed(j+90);
                float phase=(p-.448f-.121f*k-.033f*(j%4))/(.279f+.152f*h);
                if(phase<=0||phase>=1)continue;
                float life=Sin(PI*phase),angle=phase*4.46f+Seed(j)*Tau;
                int d=(j&1)==0?1:-1;
                float x=(d==1?829:235)+d*(k*128+46*Cos(angle)+36*phase);
                float y=491-211*phase*(.52f+.625f*h)-27*life-43*k;
                float r=(1.06f+h*2.65f)*life;
                if(j%3==0)mist.Star(x,y,189,r*2.89f,angle,Peach,.722f*life,1.07f);
                else mist.Patch(x,y,182,r,r*1.71f,angle,1,(j&1)==0?Ivory:Plum,.81f*life);
            }
            float sweep=Smooth(p,.402f,.75f),touch=Pulse(p,.42f,.57f,.789f);
            for(int d=-1;d<=1;d+=2){
                float x=d>0?936:111;
                mist.Dot(x,921,65,77,118,Peach,beam*.257f);
                mist.Star(x+d*9,923,81,13+6*caress,-.421f,Peach,caress*.284f+.19f*impact);
                mist.Dot((d>0?804:272)+d*65*sweep,472-122*sweep,92,146,113,Peach,.185f*touch);
            }
            mist.Star(98,151,26,13+.13f*Sin(1.12f*t),.073f,Peach,.354f*caress);
        }
    }
}
