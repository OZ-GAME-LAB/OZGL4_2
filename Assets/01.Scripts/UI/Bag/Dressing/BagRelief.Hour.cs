using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BagRelief
    {
        static readonly int HourAxis=Shader.PropertyToID("_HourAxis"), HourLevel=Shader.PropertyToID("_HourLevel"),
                            HourFlow=Shader.PropertyToID("_HourFlow");
        static float[] sandLookup;
        Vector2 hourRight=Vector2.right, hourCenter;
        static readonly int HourCloth=Shader.PropertyToID("_HourCloth");
        float angleFollow,angleSpeed,hourDt,hourSize=1;
        Quaternion FollowNeck(Quaternion goal){
            float z=goal.eulerAngles.z;
            if(reduced||!painted){angleFollow=z;angleSpeed=0;}
            else angleFollow=SmoothDampAngle(angleFollow,z,ref angleSpeed,.058f,580f,hourDt);
            return Z(angleFollow*Deg2Rad);
        }
        float sandBottom=.551f, sandLag, lastAngle, sandFlow, sandClock;
        const float SandTotal=.714f;
        static float Level(float a,float amount){
            if(sandLookup==null){
                var baked=Resources.Load<TextAsset>(Folder+"hour_volume");
                if(!baked||baked.bytes.Length!=76*91*sizeof(float))throw new System.IO.InvalidDataException("hour_volume");
                sandLookup=new float[76*91];
                System.Buffer.BlockCopy(baked.bytes,0,sandLookup,0,76*91*sizeof(float));
                Resources.UnloadAsset(baked);
            }
            float u=Clamp(a,0,90),v=Clamp(amount*100,1,75);
            int i=Min((int)u,89),j=Min((int)v,74),k=76*i+j;
            return LerpUnclamped(LerpUnclamped(sandLookup[k],sandLookup[k+1],v-j),
                LerpUnclamped(sandLookup[k+76],sandLookup[k+77],v-j),u-i);
        }
        void DriveHour(float elapsed){
            float c=hourRight.x, s=hourRight.y;
            float theta=Atan2(s,c)*Rad2Deg;
            float dt=Max(.00001f,elapsed);
            // Positive velocity carries the right bank a little lower when turning clockwise.
            float av=painted&&!reduced?DeltaAngle(lastAngle,theta)*Deg2Rad/dt:0;
            lastAngle=theta;
            sandLag=reduced?0:Lerp(sandLag,Clamp(av*.055f,-.345f,.345f),1-Exp(-dt*9.2f));
            float gx=-Sin(sandLag),gy=Cos(sandLag);
            float k=Clamp(c*gy-s*gx,-1,1);
            float tilt=Acos(k)*Rad2Deg*.5f;
            float pass=Smooth(Abs(k),.61f,.97f);
            if(reduced){sandBottom=k<0?.148f:SandTotal-.148f;sandClock=0;}
            else{
                // The capillary return at the base keeps both bulbs in circulation.
                float rest=.142f+.032f*Sin(t*1.56f);
                float goal=k<0?rest:SandTotal-rest;
                sandBottom=MoveTowards(sandBottom,goal,pass*dt*(.147f+.053f*sequenceLift()));
                sandClock+=dt*(1+.92f*sequenceLift()+.24f*Abs(av));
            }
            float head=k<0?sandBottom:SandTotal-sandBottom;
            sandFlow=reduced?0:pass*(.57f+.52f*Smooth(head,.11f,.51f));
            finish.SetVector(HourCloth,new Vector4(t,reduced?0:f[3],reduced?0:f[6],hourSize));
            finish.SetVector(HourAxis,new Vector4(hourCenter.x,hourCenter.y,c,s));
            finish.SetVector(HourLevel,new Vector4(gx,gy,Level(tilt,sandBottom),Level(90-tilt,SandTotal-sandBottom)));
            finish.SetVector(HourFlow,new Vector4(sandFlow,sandClock,sandBottom,Clamp(av/9,-1,1)));
        }
        float sequenceLift()=>Clamp01(f[3]+.32f*f[5]);

        readonly Vector2[] lampPos=new Vector2[4];
        Vector2 oldLamp,oldBell;
        static readonly Vector2[] castleLights={new(121,271),new(182,252),new(257,177),new(331,167),
            new(742,149),new(830,186),new(931,331),new(862,342),
            new(48,715),new(909,661),new(105,1003),new(978,1078),new(110,1367),new(913,1367)};
        readonly Vector3[] castleBirds = new Vector3[2];
        readonly Vector2[] hangingLamp = new Vector2[4];
        readonly Vector2[] bargeLamp = new Vector2[2];
        readonly Vector2[] actualWindows = new Vector2[10];
        Vector2 townDial;
        static readonly Vector2[] castleWindows={
            new(19,-93),new(-2,-62),new(-15,-14),
            new(0,-76),new(-13,-72),new(28,-46),
            new(-51,-26),new(-85,-4),new(12,-58),new(81,28)
        };
        static Vector2 WindowAt(Matrix4x4 m,float dx,float dy)=>
            new(m.m03+m.m00*dx-m.m01*dy,-m.m13-m.m10*dx+m.m11*dy);

        void TownMovement(Hinge h,ref Quaternion rot){
            if(reduced||reaction>=2.88f)return;
            float lag=h.index*.035f;
            float a=h.index%2==0?-1:1;
            float tilt=0;
            switch(h.kind){
                case 83:tilt=.366f*Bounce(reaction-.029f,14.4f,3.26f);break;
                case 90:tilt=-.422f*Bounce(reaction-.083f,16.1f,3.71f);break;
                case 84:tilt=.49f*Bounce(reaction-lag,16.7f-1.23f*h.index,3.76f);break;
                case 91:tilt=.615f*Bounce(reaction-.039f-lag,13.1f+.93f*h.index,3.15f);break;
                case 92:tilt=.391f*Bounce(reaction-.092f-lag,12.1f,3.37f);break;
                case 93:tilt=.091f*a*Bounce(reaction-.008f-lag*.62f,20,4.71f);break;
                default:return;
            }
            rot=Turn(direction*tilt)*rot;
        }
        void FollowFlock(ref float eyeX,ref float eyeY){
            float weight=0,total=0;
            for(int j=0;j<castleBirds.Length;j++){
                Vector3 w=castleBirds[j];
                float sky=(1-Smooth(w.y,52,114))*Smooth(w.z,-65,21);
                weight+=sky; total+=sky*(w.x-512);
            }
            if(weight<.004f)return;
            float intensity=Smooth(weight,0,1.36f)*p;
            eyeX=Lerp(eyeX,Clamp(total/(weight*13.2f),-18,18),.83f*intensity);
            eyeY=Lerp(eyeY,-7.8f,.8f*intensity);
        }
        // A bright grain catches each arch for just one stroke. Keep the trail on the metalwork.
        static Vector2 ChasedEdge(float u,float side){
            float s=Clamp01(u)*4;
            Vector2 a,b,c,d;
            if(s<1){
                a=new(124,183);b=new(208,182);c=new(328,214);d=new(387,322);
            }else if(s<2){
                s-=1;a=new(387,322);b=new(478,412);c=new(438,505);d=new(438,684);
            }else if(s<3){
                s-=2;a=new(438,684);b=new(402,846);c=new(475,1026);d=new(434,1224);
            }else{
                s-=3;a=new(434,1224);b=new(419,1377);c=new(300,1428);d=new(122,1437);
            }
            float t=1-s;
            Vector2 at=a*(t*t*t)+b*(3*s*t*t)+c*(3*t*s*s)+d*(s*s*s);
            return new Vector2(512+side*at.x,at.y);
        }
        void CatchLight(){
            float flip=Clamp01(Abs(hourRight.y));
            float pace=outward?Smooth(local,.629f,1.571f):Smooth(local,.007f,.885f);
            float crest=outward?Pulse(local,.719f,1.017f,1.391f):0;
            if(p>.33f){
                float front=Smooth(p,.399f,.633f);
                mist.Dot(townDial.x,townDial.y,137,57,54,Honey,front*(.089f+.38f*crest+.086f*flip));
                float phase=Phase;
                float glint=Pulse(Repeat(phase+1.215f,3),.028f,.137f,.404f);
                mist.Star(townDial.x+7,townDial.y-8,158,6+7*glint,.4f*t,Ivory,front*(.613f*crest+.546f*glint));
            }
            for(int j=0;j<hangingLamp.Length;j++){
                Vector2 at=hangingLamp[j];
                float flash=Smooth(p,.47f+.1f*(j%2),.75f+.1f*(j%2));
                float sway=.13f*Sin(4.27f*t+j*1.77f);
                mist.Dot(at.x,at.y,183,24,26,Honey,flash*(.394f+sway));
                mist.Dot(at.x,at.y,185,9,10,Pearl,flash*(.515f+sway));
            }
            for(int j=0;j<2;j++){
                Vector2 at=bargeLamp[j];
                float sail=Smooth(Abs(at.x-512),147,193)*Smooth(p,.84f,.987f);
                mist.Dot(at.x,at.y,205,22,18,Gold,.31f*sail);
                mist.Dot(at.x,at.y+19,151,18,6,Honey,.37f*sail);
                if(pace<=0||pace>=1)continue;
                float u=outward?pace:1-pace,side=j*2-1;
                float phase=Sin(pace*PI);
                float gain=(outward?.76f:.32f)*phase;
                Vector2 bead=ChasedEdge(u,side);
                mist.Dot(bead.x,bead.y,195,42,42,Honey,.51f*gain);
                mist.Star(bead.x,bead.y,207,7+17*gain,t+j,Pearl,.885f*gain);
                for(int n=0;n<23;n++){
                    float q=(n+.55f)/23;
                    float v=u+(outward?-1:1)*(.136f*q);
                    if(v<0||v>1)continue;
                    var pos=ChasedEdge(v,side);
                    float radius=2.2f+4.8f*(1-q);
                    float bend=q*Sin(1.88f*n+j+t*17)*22;
                    mist.Dot(pos.x+side*bend,pos.y+q*8*Cos(3.34f*n),188,radius,radius*1.11f,Gold,(1-q)*gain);
                }
            }
        }
        void HourMist(){
            CatchLight();
            float x=hourCenter.x, y=hourCenter.y;
            float falling=f[12], glass=f[13], arc=f[14], beat=f[15], gate=f[16];
            float gold=.5f+.5f*Sin(t*1.65f), lit=Max(beat,impact);
            mist.Dot(x,y,228,44,57,Gold,.21f*sandFlow);
            mist.Dot(x,y+53,232,68,35,Honey,.13f*falling+.09f*gold);
            mist.Star(x,y,243,6+9*arc+4*gold,t*.47f,Pearl,.53f*sandFlow);
            mist.Dot(511,1443,178,71,65,Honey,.07f+gate*.105f+lit*.19f);
            mist.Dot(oldLamp.x,oldLamp.y+6,176,14,14,Gold,.45f*gate);
            mist.Dot(oldBell.x,oldBell.y,202,50,42,Honey,.19f*beat);
            for(int j=0;j<lampPos.Length;j++){
                Vector2 a=lampPos[j];
                float glow=.45f+.19f*Sin(2.77f*t+j)+.069f*Sin(7.11f*t+3*j);
                mist.Dot(a.x,a.y,199,17,16,Gold,glow*Smooth(p,.27f,.81f));
            }
            for(int j=0;j<castleLights.Length;j++){
                if(j==10||j==11)continue;
                Vector2 a=j<10?actualWindows[j]:castleLights[j];float u=.25f+.53f*(a.y/1420)+.041f*(j%3);
                float kindle=Smooth(p,u-.076f,u+.087f);
                float pulse=Pulse(p,u-.075f,u+.04f,u+.195f);
                float ebb=Repeat(.208f*t+j*.683f,1);
                float glint=Pulse(ebb,.57f,.689f,.875f);
                mist.Dot(a.x,a.y,199,27+21*pulse,25+18*pulse,Honey,kindle*(.136f+.196f*glint)+.35f*pulse);
                if(j%3==0)mist.Star(a.x,a.y,204,6+12*pulse+6*glint,j+t*.4f,Ivory,.19f*glint*kindle+.65f*pulse);
            }
            for(int h=-1;h<=1;h+=2){
                float a=glass*PI;
                if(arc>.02f){
                    for(int k=0;k<12;k++){
                        float b=a-k*.027f*PI,u=1-k/12f;
                        mist.Dot(x+h*95*Cos(b),y+h*93*Sin(b),256,4+4*u,4+4*u,Gold,.49f*arc*u);
                    }
                }
                float side=.5f+.5f*h;
                for(int k=0;k<38;k++){
                    float u=Repeat(t*(.14f+.022f*Sin(k))+.037f*k+.11f*side,1);
                    float dx=441+23*Sin(u*15.7f+side*3)+11*Cos(k*2.4f);
                    float px=512+h*dx,py=551+u*776;
                    float strength=(.31f+.69f*Pulse(falling,u-.17f,u,u+.18f))*Smooth(p,.46f,.794f);
                    float r=Sin(u*PI)*(.56f+.41f*Sin(9.4f*t+k*4));
                    mist.Dot(px,py,164,2.8f,3.47f,Pearl,r*strength);
                }
                // The gate releases a single short puff of fine dust, with gravity and air resistance.
                for(int k=0;k<19;k++){
                    float age=(local-1.328f-.013f*k)/1.062f;
                    if(!outward||age<=0||age>=1)continue;
                    float a1=2.399963f*k,dx=23+age*(43+127*(.5f+.5f*Cos(a1)));
                    float dy=age*(-88-39*Sin(a1))+97*age*age;
                    mist.Dot(512+h*dx,1440+dy,195,2.1f+1.32f*Cos(a1),3.3f,Pearl,.78f*Sin(age*PI));
                }
            }
        }
    }
}
