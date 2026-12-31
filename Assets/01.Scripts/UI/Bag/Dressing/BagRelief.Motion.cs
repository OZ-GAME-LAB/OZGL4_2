using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BagRelief
    {
        // The first twelve channels cover the lock and the release impulse. Sequence
        // and stream belong to the individual skin, e.g. the two tugs on the gold cord.
        static readonly int Gate=Shader.PropertyToID("_Gate"),Air=Shader.PropertyToID("_Air"),
            Clock=Shader.PropertyToID("_Timepiece"),Sequence=Shader.PropertyToID("_Sequence"),
            Stream=Shader.PropertyToID("_Stream"),Eye=Shader.PropertyToID("_Gaze"),
            Glow=Shader.PropertyToID("_Light"),Lip=Shader.PropertyToID("_Vowel");
        readonly ReliefMist mist;
        float age,local,time,p,reaction=3;
        bool outward,reduced,stillPainted;
        float direction=1;
        float impact;
        float t=>reduced?0:time;
        float q=>Smooth(p,.73f,.99f);
        float recoil=>f[4];
        float beam=>f[5];
        static float Smooth(float x,float lo,float hi)=>SmoothStep(0,1,(x-lo)/(hi-lo));
        static float Ease(float x,float lo,float hi)
        {
            float u=Clamp01((x-lo)/(hi-lo));
            return u*u*u*(10+u*(6*u-15));
        }
        static float Pulse(float x,float lo,float mid,float hi)=>Smooth(x,lo,mid)*(1-Smooth(x,mid,hi));
        static float Bounce(float x,float speed,float decay)=>x<=0?0:Sin(x*speed)*Exp(-x*decay);
        static float Mix(float a,float b,float u)=>a+(b-a)*u;
        static Quaternion X(float a)=>new Quaternion(Sin(.5f*a),0,0,Cos(.5f*a));
        static Quaternion Y(float a)=>new Quaternion(0,Sin(.5f*a),0,Cos(.5f*a));
        static Quaternion Z(float a)=>new Quaternion(0,0,Sin(.5f*a),Cos(.5f*a));
        static Quaternion Turn(float a)=>Z(-a);
        static Vector2 Vec(float x,float y,float a)=>new Vector2(x*Cos(a)-y*Sin(a),x*Sin(a)+y*Cos(a));

        // TRS are local to each hinge. Blend in local space so the daughter
        // piece keeps travelling with the hinge if the player reverses mid-stroke.
        struct Pivot
        {
            public Vector3 pos,scale;
            public Quaternion rot;
            public bool visible;
        }
        readonly Pivot[] displayPose,blendSource;
        readonly float[] previousSignals=new float[Signals];
        bool painted,resting;
        float rest,transition=1,blendDuration=.23f;
        float Phase => idleFrames==0?t:reduced?0:rest;
        bool Blending => painted && transition<blendDuration && !reduced;
        void PreserveStroke()
        {
            if(!painted||reduced)return;
            System.Array.Copy(displayPose,blendSource,joints.Length);
            System.Array.Copy(f,previousSignals,Signals);
            blendDuration=(p<=.002f||p>=.998f)?.24f:.109f;
            transition=0;
        }
        float ReadChannel(int index,int channel)
        {
            if(samples==null)return curves[index];
            int pivot=channel*2;
            return limits[pivot]+samples[index]*limits[pivot+1];
        }
        // The clip at the end of each stroke is cyclic, including its last
        // quaternion key. Do not replay the wind burst on an idle lap.
        void Sample(float elapsed,int start,int count,float end,out int a,out int b,out float tween)
        {
            int steps=count-1;
            float sample=Min(steps,local*rate);
            if(idleFrames>0 && !reduced){
                if(local<end){resting=false;rest=local;}
                else {
                    rest=resting?Repeat(rest+elapsed,idleFrames/(float)idleRate):end;
                    resting=true;
                    start=opening+closing+(outward?idleFrames+1:0);
                    steps=idleFrames;
                    sample=rest*idleRate;
                }
            }
            int frame=Min((int)sample,steps-1);
            tween=Clamp01(sample-frame);
            a=start+frame;b=a+1;
            for(int i=0;i<Signals;i++)f[i]=Mix(signal[a*Signals+i],signal[b*Signals+i],tween);
            if(Blending){
                float weight=Smooth(transition,0,blendDuration);
                for(int i=12;i<Signals;i++)f[i]=Mix(previousSignals[i],f[i],weight);
            }
        }

        internal void Respond(bool entering)
        {
            reaction=0;
            direction=entering?1:-1;
        }

        // Invert the time curve on reversal. This preserves the latch travel even
        // when the player changes direction halfway through a two-second action.
        internal float Aim(bool open)
        {
            if(outward==open)return local;
            PreserveStroke();
            resting=false;
            outward=open;age=0;
            int start=open?0:opening,count=open?opening:closing;
            int sign=open?1:-1;
            int lo=start,hi=start+count-1;
            if(sign*(p-signal[start*Signals])<=.0001f)return local=0;
            while(hi-lo>1){
                int mid=(lo+hi)>>1;
                if((signal[mid*Signals]-p)*sign<0)lo=mid;
                else hi=mid;
            }
            float u=InverseLerp(signal[lo*Signals],signal[hi*Signals],p);
            return age=local=(lo-start+u)/rate;
        }

        internal void Tick(float elapsed, bool reduce, BagPose pose, float vowel)
        {
            Aim(!bag.Folded);
            reduced=reduce;
            int start=outward?0:opening, count=outward?opening:closing;
            float end=(count-1f)/rate;
            if(reduced && stillPainted && local==end && paint.IsCreated()){
                sheet.SetVerticesDirty();
                return;
            }
            stillPainted=reduced;
            if(!reduce)time+=elapsed;
            // The last ember touches Bern's bell after the 3.5 s unfurl clip.
            float lifetime=id=="bern"?5:4;
            float previous=age;
            age=reduce?lifetime:Min(lifetime,age+elapsed);
            local=reduce?end:Min(end,local+elapsed);
            reaction=reduce?3:Min(3,reaction+elapsed);
            transition=reduce?1:Min(1,transition+elapsed);
            Sample(elapsed,start,count,end,out int a,out int b,out float tween);
            p=f[0];
            impact=reduce?0:Pulse(reaction,0,.18f,.914f);
            f[3]+=impact*.37f;
            f[4]+=Bounce(reaction,15.6f,6.7f)*direction*.45f;
            f[5]+=impact*(direction>0?.68f:.31f);
            if(idleFrames>0)Settle();
            bag.FittingPose.Sway?.Gate(p,reduce?0:f[4]);
            if(id=="hour")hourDt=elapsed;
            if(id=="bern")PrepareBern(pose,vowel,previous);
            ApplyPose(a,b,tween);
            if(id=="hour")DriveHour(elapsed);
            painted=true;
            finish.SetVector(Gate,new Vector4(p,f[9],f[10],f[11]));
            finish.SetVector(Air,new Vector4(f[3],f[4],f[5],f[6]));
            finish.SetVector(Clock,new Vector4(t,local,outward?1:-1,f[1]));
            finish.SetVector(Sequence,new Vector4(f[12],f[13],f[14],f[15]));
            finish.SetVector(Stream,new Vector4(f[16],f[17],f[18],f[19]));
            finish.SetVector(Eye,reduce?Vector4.zero:Focus(pose));
            finish.SetFloat(Lip,reduce?0:vowel);
            finish.SetFloat(Glow,reduce?0:1);
            mist.Begin();
            if(!reduce)Scatter();
            mist.End();
            Draw();
        }

        void ApplyPose(int a,int b,float tween)
        {
            int cursor=0;
            for(int i=0;i<joints.Length;i++){
                Hinge h=joints[i];
                int offset=i*Fields;
                for(int mask=h.bits,k=0;mask>0;mask>>=1,k++){
                    if((mask&1)==0)continue;
                    values[offset+k]=Mix(ReadChannel(a*channels+cursor,cursor),ReadChannel(b*channels+cursor,cursor),tween);
                    cursor++;
                }
                Vector3 pos=new Vector3(values[offset],values[offset+1],values[offset+2]);
                Quaternion rot=new Quaternion(values[offset+3],values[offset+4],values[offset+5],values[offset+6]).normalized;
                Vector3 scale=new Vector3(values[offset+7],values[offset+8],values[offset+9]);
                bool visible=values[offset+10]>.5f;
                if(id=="light"&&h.kind>0)Feather(h,ref pos,ref rot);
                if(id=="hour"&&h.kind>=83)TownMovement(h,ref rot);
                if(Blending){
                    var source=blendSource[i];
                    float z=Smooth(transition,0,blendDuration);
                    if(source.visible&&visible){
                        pos=Vector3.LerpUnclamped(source.pos,pos,z);
                        rot=Quaternion.LerpUnclamped(source.rot,rot,z);
                        scale=Vector3.LerpUnclamped(source.scale,scale,z);
                    }else if(source.visible){
                        visible=z<.994f;
                        pos=source.pos;
                        rot=source.rot;
                        scale=source.scale*(1-z);
                    }else if(visible)scale*=z;
                }
                // Continuous ephemeris. Taking the shortest path through the centre
                // to a new pose would let a planet cross the rim or switch places.
                if(id=="cosmos"&&h.kind>=31)Orbit(h,ref pos,ref rot,ref scale);
                if(id=="hour"&&h.kind==81)rot=FollowNeck(rot);
                if(id=="bern")MoveBern(h,ref pos,ref rot);
                displayPose[i]=new Pivot{pos=pos,rot=rot,scale=scale,visible=visible};
                var m=visible?Matrix4x4.TRS(pos,rot,scale):Matrix4x4.zero;
                if(h.parent>=0)m=world[h.parent]*m;
                world[i]=m;
                if(idleFrames>0&&h.kind!=0){
                    if(id=="theatre")TrackTheatre(h,m);
                    else TrackMount(h,m);
                }
                palette[3*i]=m.GetRow(0);
                palette[3*i+1]=m.GetRow(1);
                palette[3*i+2]=m.GetRow(2);
            }
            hinges.SetPixelData(palette,0);
            hinges.Apply(false,false);
        }

        Vector4 Focus(BagPose pose)
        {
            float x=0,y=0,blink=0;
            switch(id){
            case "bern":
                if(Ceremony)return BernArrivalGaze(BernAward);
                BernFocus(out x,out y,out blink);break;
            case "theatre":
                x=35*f[16]+4.5f*Sin(t*.79f);
                y=8.5f*f[17]+1.8f*Sin(t*1.13f);
                blink=f[7];break;
            case "hour":
                    x=6.35f*Sin(t*.87f)+11.6f*Sin(f[13]*6.28f)*f[14]-12*Pulse(local,.92f,1.35f,1.67f);
                    y=-8.45f*f[14]+6.6f*Pulse(local,1.36f,1.76f,2.36f)+1.77f*Sin(t*1.08f);
                    if(outward)FollowFlock(ref x,ref y);
                    blink=.58f*Pulse(local,1.249f,1.336f,1.46f);break;
                case "light":
                x=7.1f*Sin(t*.94f)+5.8f*Sin(t*.336f);
                y=-6.96f*Pulse(local,.79f,1.35f,2.37f)-1.2f*Sin(t*1.87f);
                blink=f[7]*.49f;break;
            case "dark":
                x=9.5f*Sin(t*.91f)-15.5f*(Smooth(p,.16f,.48f)-Smooth(p,.59f,.88f));
                y=1.4f*Sin(2.4f*t)-5.78f*Smooth(p,.46f,.864f)-1.5f*f[2];
                if(outward)blink=.45f*Pulse(local,1.207f,1.30f,1.46f);break;
            case "myth":
                float follow=Smooth(p,.05f,.31f)-Smooth(p,.403f,.667f);
                x=6.8f*Sin(t*.714f)*(1-follow)-3.5f*Sin(7*p);
                y=-8.7f*follow+6.96f*(Smooth(p,.564f,.923f)-Smooth(p,.954f,1))-1.5f*Sin(t*1.5f);
                blink=Max(.14f*f[7],.68f*Pulse(p,.372f,.424f,.503f));break;
            case "cosmos":
                float a=2.47f-.49f*t-2.31f*Smooth(p,.122f,.767f)+.021f*recoil;
                x=20.46f*Cos(a)-1.2f*(1-p);
                y=-3.19f+2.88f*Sin(a)-2.4f*Pulse(p,.08f,.52f,.779f);
                if(outward)blink=.681f*Pulse(local,1.31f,1.38f,1.51f);break;
            case "witch":
                // The enamel iris keeps a forward resting gaze. Page turns are
                // signalled by the figure's eyes and an answering blink here.
                x=0; y=0;
                blink=Max(Pulse(Repeat(t+5.1f,6.6f),.227f,.313f,.439f),Pulse(p,.195f,.229f,.301f));break;
            }
            float followPointer=Smooth(pose.gaze.sqrMagnitude,.02f,.82f);
            float width=id=="witch"?8:id=="bern"?46:id=="theatre"?43:27;
            if(id=="witch")followPointer*=.57f;
            x=Clamp(x*(1-.78f*followPointer)+pose.gaze.x*width*(id=="witch"?.57f:1f),-width,width);
            y=Clamp(y*(1-.69f*followPointer)+pose.gaze.y*(id=="witch"?3.7f:8f),-13,10);
            return new Vector4(x,y,Clamp01(Max(blink,pose.blink)),pose.magnify);
        }
    }
}
