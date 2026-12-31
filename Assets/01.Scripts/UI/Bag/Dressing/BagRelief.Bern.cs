using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class TalkingBag
    {
        internal float LastImpact => lastReaction is BagReaction.Hurt or BagReaction.Guard or BagReaction.Death ? motionTime : 10;
    }

    internal sealed partial class BagRelief
    {
        // The metal, glass and silk have different hinge travel. Only the lining and
        // hem follow the full distance of the inventory. Never rescale the drawing.
        static readonly int BernState=Shader.PropertyToID("_BernState"),BernAction=Shader.PropertyToID("_BernAction"),
            BernLight=Shader.PropertyToID("_BernLight"),BernCloth=Shader.PropertyToID("_BernCloth");
        readonly Vector2[] sockets=new Vector2[2];
        internal float BernAward=-1;
        internal bool HasHand,HasBell,InBattle;
        float life,turn,duck,surge,breath,wind,parry,hand,bell,flight,ringing,shift,releaseTime,arrivalTime,parryTime;
        float restStart;
        internal bool StrikeBell { get; private set; }
        bool Ceremony=>BernAward>=0;
        static readonly Color EmberBlue=new(.14f,.56f,1f);

        void PrepareBern(BagPose pose,float vowel,float previous)
        {
            shift=panel.density*bag.FittingPose.Fold;
            float speed=reduced?0:1;
            parryTime=bag.LastImpact;
            parry=speed*Pulse(parryTime,-.01f,.064f,.31f);
            life=Ceremony?BernAward:t+8;
            arrivalTime=Ceremony?BernAward-2.055f:4;
            releaseTime=outward?local:6;
            bool atRest=!Ceremony && age>=5 && !reduced;
            if(!atRest)restStart=t;
            float cycle=Repeat(t-restStart,10.8f);
            // A new stroke restarts both trails. Idle laps never replay the chime.
            flight=Ceremony?BernAward-4.315f:atRest?cycle-1.14f:5;
            ringing=Ceremony?5:atRest?cycle-6.38f:outward?age-3.54f:5;
            StrikeBell=!reduced&&!Ceremony&&HasBell&&outward&&previous<3.47f&&age>=3.47f;
            if(!HasHand||reduced)flight=5;
            if(!HasBell||reduced)ringing=5;
            hand=Pulse(flight,.314f,.955f,1.635f);
            bell=Pulse(ringing,-.018f,.106f,.435f)+.62f*Bounce(ringing-.163f,13,4.13f);
            float shock=Pulse(arrivalTime,-.065f,.255f,.717f)+.37f*Bounce(arrivalTime-.65f,15.7f,4.37f);
            float listen=Pulse(ringing,-1.34f,-.06f,.15f);
            float deny=Bounce(ringing-.51f,10.6f,1.97f);
            breath=speed*(.51f*Sin(2.34f*life-.35f)-.39f*Cos(3.17f*life+.5f));
            wind=speed*(.51f*Sin(life*2.27f)+.22f*Cos(4.14f*life)+.35f*recoil-.22f*parry);
            surge=speed*(shock+.51f*impact+.88f*bell+.39f*hand+.73f*beam+.35f*parry+
                .32f*Pulse(cycle,7.16f,7.64f,8.36f)+.21f*vowel);
            turn=speed*(.17f*Sin(1.82f*life)+.086f*Cos(3.03f*life)-.94f*hand+.76f*listen-.74f*bell
                -.66f*deny+.44f*Pulse(arrivalTime,0,.319f,.661f)+(Ceremony?0:.26f*pose.gaze.x)-.29f*parry);
            duck=speed*(.16f*breath+.51f*hand-.47f*bell-.27f*surge+.34f*recoil+.24f*vowel+.28f*parry);
            float awake=speed*Pulse(arrivalTime,-.03f,.266f,.735f);
            float flame=.965f-.32f*listen+.08f*surge;
            if(Ceremony)flame*=Smooth(BernAward,2.01f,2.32f);
            finish.SetVector(BernState,new Vector4(life,shift,turn,wind));
            finish.SetVector(BernAction,new Vector4(surge,awake,hand,bell));
            finish.SetVector(BernLight,new Vector4(flame,parry,parryTime,releaseTime));
            finish.SetVector(BernCloth,new Vector4(flight,ringing,arrivalTime,InBattle?1:0));
        }

        void MoveBern(Hinge h,ref Vector3 pos,ref Quaternion rot)
        {
            int i=h.index;
            float s=i%2==0?-1:1;
            float a=reduced?0:1;
            switch(h.kind){
                case 3:
                    pos.y+=shift*(i%2==0?.48f:1);
                    rot*=X(.07f*recoil+.04f*wind)*Y(.035f*breath);
                    break;
                case 5:
                    pos.y+=a*(1.1f-7.6f*recoil+12.9f*surge+3.5f*Sin(life*2.78f));
                    rot=X(-.16f-.134f*Cos(1.75f*life)+.17f*surge)*Y(a*.069f*Sin(1.57f*life))*Turn(.019f*turn);
                    break;
                case 1:
                    rot=Turn(.046f*turn)*Y(.088f*turn)*X(.107f*duck);
                    pos.x+=14*turn;
                    pos.y+=9*surge-12*duck;
                    break;
                case 6:
                    rot=Turn(.029f*wind+.072f*turn)*Y(.115f*turn)*X(.076f*Sin(life*2.37f)-.13f*recoil+.149f*surge);
                    pos.y+=a*(-.9f-4.6f*Sin(life*2.3f)-5.7f*recoil+15*surge-11*duck);
                    pos.x+=17*turn;
                    break;
                case 7:
                    int row=i/2;
                    float lag=.069f*row-.03f*s,clock=life-lag;
                    float flex=a*(Sin(clock*2.57f-.14f*s)+.38f*Cos(clock*4.11f-.29f));
                    float delay=.63f*Bounce(arrivalTime-.64f-lag,16.7f,4.39f)+.73f*Bounce(local-.336f-lag,16.5f,4.9f);
                    float follow=s<0?hand:bell;
                    float lift=a*(.65f*surge+.34f*follow+.43f*delay+.67f*Bounce(parryTime-lag,22,6.9f)*(s>0?1:.15f));
                    float sweep=.034f*flex+.016f*a*Cos(clock*1.72f)+.031f*p-.018f+.047f*recoil+.05f*impact+.128f*lift+.123f*follow;
                    rot=Turn(-s*sweep*(1-row*.127f)+.036f*turn)
                        *Y(-s*(.094f*a*Sin(clock*1.88f+.2f)+.113f*p+.116f*impact+.296f*lift+.137f*follow))
                        *X(-.123f*a*Cos(1.88f*clock+s*.32f)-.112f*recoil-.191f*lift);
                    pos.x+=14*turn+s*(.84f+row*.35f)*(6.3f*lift+2.66f*flex+1.82f*delay);
                    pos.y+=(1-.19f*row)*(3.14f*flex+13.41f*lift+7*follow)-8*duck-6*s*turn;
                    pos.z+=14.3f*lift+2.9f*flex;
                    if(row==1){
                        var eyelet=pos+rot*new Vector3(s*272,-38,12);
                        sockets[i%2]=new Vector2(eyelet.x-(512+s*479),-eyelet.y-381);
                    }
                    break;
            }
        }

        internal Vector2 ShoulderOffset(int pin)=>sockets[pin]/panel.density;
        internal float ChainPull(int pin)=>reduced?0:pin==0?-8*hand-3*turn-6*surge:
            9*bell+7*surge-4*turn+5*parry;

        // In the award shot the eye follows the chime, the viewer and then the spark.
        // Give pointer tracking back to the bag as soon as the shot is over.
        static Vector4 BernArrivalGaze(float seconds)
        {
            float x=1.73f*Sin(2.03f*seconds)-1.03f*Cos(4.391f*seconds);
            float y=.6f*Sin(3.03f*seconds)-.17f;
            void Find(float dx,float dy,float start,float arrive,float hold,float end)
            {
                float u=Smooth(seconds,start,arrive)*(1-Smooth(seconds,hold,end));
                x=Mix(x,dx,u);
                y=Mix(y,dy,u);
            }
            Find(37,-1.1f,1.9f,2.26f,2.56f,2.77f);
            Find(-15,-1.7f,2.68f,2.87f,3.03f,3.24f);
            Find(-8,-.4f,3.57f,3.66f,4.15f,4.35f);
            Find(-26,-5.1f,4.385f,4.67f,4.8f,5.033f);
            Find(-47,4,4.70f,4.98f,5.64f,6.05f);
            Find(27,1,6.44f,6.63f,7.08f,7.33f);
            float Blink(float centre)=>Pulse(seconds,centre-.073f,centre,centre+.097f);
            float shut=Max(1-Smooth(seconds,2.181f,2.448f),.68f*Pulse(seconds,2.626f,2.727f,2.884f));
            shut=Max(shut,.37f*Pulse(seconds,4.894f,5.32f,5.665f));
            return new Vector4(x,y,Max(shut,Max(Blink(3.014f),Max(Blink(4.895f),Blink(6.504f)))),0);
        }

        void BernFocus(out float x,out float y,out float blink)
        {
            x=10*Sin(1.7f*life)+7*Cos(life*.87f);
            y=2.6f*Sin(life*1.44f)+3*duck;
            blink=Max(.98f*parry,.37f*Pulse(flight,.58f,1.005f,1.35f));
            float gaze=Pulse(flight,-.155f,.44f,1.59f);
            x=Mix(x,-43,gaze);
            y=Mix(y,Mix(-11,9,Smooth(flight,.41f,.86f)),gaze);
            gaze=Pulse(ringing,-1.42f,-.24f,.54f);
            x=Mix(x,42,gaze);
            y=Mix(y,9,gaze);
            blink=Max(blink,.94f*Pulse(ringing,-.01f,.08f,.237f));
            if(outward){
                float tracking=Pulse(age,.15f,.58f,2.49f);
                x=Mix(x,Mix(-34,34,Smooth(age,1.09f,1.36f)),tracking);
                y=Mix(y,8,tracking);
            }
        }

        void BernEmbers()
        {
            float u=life;
            float peak=Pulse(arrivalTime,-.05f,.26f,.9f);
            Vector2 bowl=new(512+17*turn,219+11*duck-15*surge);
            mist.Dot(bowl.x,bowl.y,92,162,115,EmberBlue,.47f+.25f*peak);
            mist.Star(bowl.x,bowl.y,95,31+42*peak,u*.13f,Opal,.61f+.19f*Cos(4*u),2.3f);
            for(int i=0;i<22;i++){
                float seed=Seed(401+i),w=Repeat(Seed(527+i)+u*(.37f+.46f*seed),1);
                float radius=(36+73*seed)*w,weight=Sin(PI*w);
                float x=bowl.x+radius*Sin(3*u+41*seed-3.6f*w)-turn*w*29;
                float y=bowl.y-(InBattle?135:205+101*peak)*w;
                mist.Patch(x,y,96,2.4f+2*seed,3+6*seed,w*4+seed,1,i%5==0?Gold:Opal,.88f*weight);
            }
            if(p>.04f){
                for(int i=0;i<4;i++){
                    float axis=i<2?-1:1,delay=.42f+.49f*i,ageOfLight=releaseTime-delay;
                    float flash=f[12+i];
                    float x=512+axis*420,y=752+i%2*304-shift*(i%2==0?.48f:1);
                    if(y<573||y>1307-shift)continue;
                    mist.Dot(x,y,88,75,166,EmberBlue,flash*.79f);
                    mist.Star(x,y-57,93,31,axis*.17f,Opal,.09f+.89f*flash);
                    if(ageOfLight>=-.11f&&ageOfLight<.69f){
                        for(int j=0;j<15;j++){
                            float r=Seed(i*137+j),v=(ageOfLight+.11f-.22f*r)/.51f;
                            if(v<0||v>1)continue;
                            mist.Patch(x+axis*(v*63+r*51-22),y+19-v*(154+64*r),95,2,9,.46f*axis,1,
                                j%3==0?Gold:Opal,Sin(PI*v));
                        }
                    }
                }
            }
            // The path ends on the moving eyelet, including the swing of its own weight.
            if(flight>=0&&flight<1.47f)
                CarryEmber(flight/.895f,bowl+new Vector2(-18,-86),new Vector2(346,-83),
                    new Vector2(-92,119),new Vector2(33,462)+sockets[0]);
            if(ringing>=-1.212f&&ringing<.61f){
                var staff=p>.7f?new Vector2(934,1011-shift):bowl+new Vector2(21,-42);
                CarryEmber((ringing+1.212f)/1.212f,staff,new Vector2(p>.7f?1121:873,p>.7f?945:20),
                    new Vector2(1116,354),new Vector2(991,530)+sockets[1]);
            }
            if(parryTime>=0&&parryTime<.63f){
                for(int j=0;j<29;j++){
                    float z=Seed(640+j),k=Seed(903+j),r=(parryTime-.07f*z)/(.29f+k*.27f);
                    if(r<0||r>1)continue;
                    float x=879+65*z+r*(52+116*k),y=274+130*k-r*(102+235*z)+194*r*r;
                    mist.Patch(x,y,105,11*(1-r)+3,2.5f,Atan2(388*r-102-235*z,52+116*k),1,
                        j%3==1?Gold:Opal,1-r*r);
                }
                mist.Star(916,315,108,77,-.42f,Opal,parry,1.81f);
            }
        }

        void CarryEmber(float progress,Vector2 start,Vector2 a,Vector2 b,Vector2 end)
        {
            Vector2 Curve(float u){
                float v=1-u;
                return v*v*v*start+3*v*v*u*a+3*v*u*u*b+u*u*u*end;
            }
            Vector2 head=Curve(Clamp01(progress));
            float hit=Pulse(progress,.91f,1.025f,1.48f);
            float visible=Smooth(progress,0,.046f)*(1-Smooth(progress,1.03f,1.37f));
            mist.Dot(head.x,head.y,110,79+49*hit,77+46*hit,EmberBlue,visible*.86f);
            mist.Star(head.x,head.y,112,24+42*hit,progress*4,Opal,visible,1.36f);
            for(int i=0;i<46;i++){
                float d=i/46f,r=progress-.31f*d;
                if(r<=0||r>1)continue;
                var centre=Curve(r);
                float twist=life*5.9f-r*18,drift=Sin(twist)*d*19;
                float x=centre.x+drift,y=centre.y+Cos(twist)*d*14;
                mist.Dot(x,y,104,15-8*d,15-9*d,EmberBlue,.5f*(1-d));
                mist.Dot(x,y,105,6-3*d,6-3*d,Opal,.94f*(1-d));
                if(i%3==0)mist.Star(x-2*drift,y+30*d*Seed(i),109,7,d*2,i%2==0?Pearl:Opal,.85f*(1-d));
            }
        }
    }
}
