using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // The two sidewalls have a little give. Follow the shoulder, then the side,
    // then the corner. A hard stop at the foot keeps the bag on the table.
    internal sealed class BagSway
    {
        struct Spring
        {
            public Vector3 position;
            Vector3 velocity;
            public void Step(Vector3 target,float w,float drag,float dt)
            {
                velocity+=((target-position)*(w*w)-velocity*(2*drag*w))*dt;
                position+=velocity*dt;
            }
            public void Tap(float x,float y,float z) => velocity+=new Vector3(x,y,z);
        }
        readonly bool classic;
        readonly float gain,frequency,lag,twist,perch;
        Spring shoulder,side,edge;
        bool started;
        float previousTime,previousFold,hold,latch,release,tilt;
        float shoulderX,shoulderY,shoulderRoll;
        Vector3 wall,lower;
        internal BagSway(string id)
        {
            classic=!BagLook.ById(id).Articulated;
            // x, y, z are the roll, drop and flare of each support.
            id=id switch {
                "hero"=>"left",
                "clock"=>"watch",
                "spell"=>"stars",
                "lucia"=>"moon",
                "fury"=>"dragon",
                "shade"=>"bell",
                _=>id
            };
            (gain,frequency,lag,twist,perch)=id switch {
                "theatre"=>(1.05f,1.11f,8.3f,.96f,.64f),
                "bern"=>(.96f,1.19f,8.6f,1.04f,.65f),
                "hour"=>(.92f,1.25f,8.8f,.93f,.61f),
                "myth"=>(.81f,1.14f,9.0f,.53f,.88f),
                "light"=>(.86f,1.28f,10f,.72f,.52f),
                "dark"=>(1f,1.61f,10.6f,1.04f,.86f),
                "cosmos"=>(1.09f,1.07f,7.8f,1.14f,.47f),
                "witch"=>(1.07f,1.55f,9.3f,1.1f,.38f),
                "base"=>(1.12f,1.60f,10.6f,1.10f,.75f),
                "bread"=>(1.31f,1.94f,11.3f,1.23f,.52f),
                "release"=>(.89f,1.08f,8.1f,.83f,.61f),
                "hunger"=>(1.23f,1.25f,13.4f,1.17f,.84f),
                "void"=>(1.03f,.98f,7.84f,1.1f,.79f),
                "bin"=>(1.26f,1.97f,16.5f,1.18f,.94f),
                "dragon"=>(1.19f,1.28f,12.9f,.94f,.81f),
                "wood"=>(.97f,1.18f,10.3f,.81f,.94f),
                "stars"=>(1.25f,1.28f,8.6f,1.08f,.44f),
                "shroom"=>(1.43f,1.44f,7.24f,1.13f,.39f),
                "oven"=>(1.01f,1.78f,10.5f,.76f,.84f),
                "loom"=>(1.13f,2.34f,16.2f,.72f,.78f),
                "bell"=>(1.26f,1.19f,9.7f,1.22f,.51f),
                "left"=>(.93f,1.33f,14.7f,.76f,.91f),
                "oak"=>(1.28f,1.45f,8.1f,1.10f,.41f),
                "moon"=>(1.19f,1.04f,7.2f,1.15f,.43f),
                "scale"=>(1.21f,1.14f,11f,.86f,.68f),
                "sun"=>(1.14f,1.54f,11.6f,1.04f,.72f),
                "letter"=>(1.25f,1.83f,12.8f,1.04f,.55f),
                "watch"=>(1.02f,1.57f,16.8f,.74f,.88f),
                "eclipse"=>(1.24f,.92f,6.76f,1.08f,.48f),
                _=>(.93f,1.43f,9.7f,.94f,.6f)
            };
        }

        internal void Nudge(float power)
        {
            if(!started)return;
            float pull=Clamp(power,-1.5f,1.5f)*gain;
            shoulder.Tap(14.5f*pull,-11*Abs(pull),9.5f*pull);
            side.Tap(-5*pull,5.4f*Abs(pull),5*pull);
        }

        // Only the hanging weight recoils. The edge settles against the table.
        float accent,travel;
        internal void Strike(BagAcoustics.Cue cue)
        {
            if(!classic || !started)return;
            (accent,travel)=cue switch {
                BagAcoustics.Cue.Open=>(-.9f,1.0f),
                BagAcoustics.Cue.Close=>(1.0f,-.78f),
                BagAcoustics.Cue.Enter=>(-1.14f,1.1f),
                BagAcoustics.Cue.Leave=>(.78f,-.63f),
                _=>(-.58f,.55f)
            };
        }
        internal void Gate(float value,float peak)
        {
            // Derive the small follow-through from the actual opening stroke. A
            // reversal or an interrupted animation never fires a delayed timer.
            latch=Clamp(value-release,-.048f,.048f);
            release=value;
            tilt=Clamp(peak,-1,1);
        }

        internal void Sample(float time,float fold,float lift,Vector2 recoil,bool still)
        {
            if(still){
                shoulder=side=edge=default;
                started=false;latch=tilt=accent=travel=0;
                return;
            }
            float dt=started?Clamp(time-previousTime,0,.08f):0;
            float dx=dt<.0001f?0:Clamp((fold-previousFold)/dt*.001f,-1.45f,1.45f);
            previousTime=time;
            previousFold=fold;
            hold=1-fold/TalkingBag.FoldTravel;
            started=true;
            if(dt==0)return;
            float u=frequency*time;
            float breathe=Sin(u-.29f)+.26f*Sin(u*1.714f+.464f);
            float lean=Sin(u*.836f+.43f)+.3f*Sin(u*1.52f-.26f);
            float swing=Clamp(latch/dt,-2.1f,2.1f);
            float fall=lift*.21f;
            float torque=tilt*.84f+swing*.39f;
            if(classic){
                // Opposing recoil of the handle and side panels. Drive this with
                // fold velocity so a reversal cannot complete the previous swing.
                float change=1-Exp(-dt*lag*.80f);
                accent+=change*(0-accent);
                travel+=change*(0-travel);
                fall+=accent*12.8f+1.58f*dx;
                torque+=travel*6.42f-.91f*dx;
                lean*=1.34f;
                breathe*=1.65f;
            }
            var goal=new Vector3(
                twist*(lean*1.32f+.45f*torque)+recoil.x*.172f,
                -.68f*breathe+.84f*dx+fall-.54f*torque,
                .98f*breathe+.27f*lean-.39f*dx+.52f*torque
            )*gain;
            int steps=Max(1,CeilToInt(dt*105));
            float h=dt/steps;
            for(int i=0;i<steps;i++){
                shoulder.Step(goal,lag*1.36f,.69f,h);
                var follow=shoulder.position;
                follow.x-=.48f*dx;
                follow.y-=.7f*dx+.54f*torque;
                follow.z+=1.14f*dx+.44f*fall+.28f*swing;
                side.Step(follow,lag,.6f,h);
                edge.Step(side.position,lag*.91f,.68f,h);
            }
            var crown=shoulder.position;
            shoulderX=crown.x;shoulderY=crown.y;
            shoulderRoll=twist*(crown.x-.45f*side.position.x)*.0043f;
            wall=side.position;
            lower=edge.position;
        }

        internal void Offset(float x,float y,float bottom,ref float dx,ref float dy)
        {
            if(!started)return;
            float abs=Abs(x);
            float fan=Clamp01((abs-165)*.02273f);
            fan*=fan*(3-2*fan);
            // Leave the mana strip, grid mask, button and bottom seam fixed.
            if(y<215){
                float a=Clamp01((215-y)/112);
                a*=a*(3-2*a);
                float bias=1+.29f*Clamp01(-y/109);
                dx+=a*shoulderX*bias;
                dy+=a*(shoulderY+x*shoulderRoll)*bias;
            }
            if(fan<=0||y<=95||y>=bottom+57)return;
            float head=Clamp01((y-95)/152f);
            float t=Clamp01((y-225)/Max(1,bottom-225));
            float stop=Clamp01((bottom+57-y)/113);
            float mid=t*t*(3-2*t);
            float weight=fan*(head*head*(3-2*head))*(stop*stop*(3-2*stop))*(.48f+.52f*hold);
            float drift=wall.x+(lower.x-wall.x)*mid;
            float drop=wall.y+(lower.y-wall.y)*mid;
            float width=wall.z+(lower.z-wall.z)*mid;
            dx+=weight*(drift+Sign(x)*width*(1.22f-.54f*perch));
            dy+=weight*(drop+drift*(x*.0021f)*twist);
        }
    }
}
