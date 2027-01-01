using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace GameLab.UI
{
    internal sealed partial class Heartwood
    {
        internal enum Stage { None, Lift, Slam, Fault, Quake }
        internal Stage Mode { get; private set; }
        internal float Age { get; private set; }
        internal float Force { get; private set; }
        internal Vector3 Light { get; private set; }
        internal float Dusk { get; private set; }
        float power, closedAt;
        bool struck;

        internal void Stop()
        {
            samples=0;
            Mode = Stage.None;
            Age = Force = Dusk = 0;
            struck = false;
        }

        internal void Contact(bool quake, bool blocked)
        {
            Mode = quake ? Stage.Quake : Stage.Slam;
            Age = 0;
            power = blocked ? .68f : 1;
            closedAt = -1;
            struck = true;
        }

        void DrawWind(Vector3 hand, float u)
        {
            float blend=S(.012f,.27f,u)*S(.989f,.84f,u);
            float peak=S(.41f,.87f,u);
            if (blend<=0)return;
            var tr = camera.transform;
            for(int j=0;j<127;j++)
            {
                int k=j*197+813;
                float w = Repeat(now*(.314f+.563f*R(k+3))+R(k+29),1);
                float alpha = blend*S(0,.209f,w)*S(1,.79f,w);
                float angle=j*2.399963f+w*(2.31f+R(k+4)*1.52f)+now*.63f;
                var d=Radial(angle);
                var sideways=Cross(d,up);
                float radius=1.03f + (1-w)*(2.64f+R(k)*4.12f);
                var seat=Ground(home+d*radius);
                float rise = S(-.21f,1,w);
                var p=Vector3.Lerp(seat,hand,rise)+up*(Sin(w*PI)*(.45f+2.36f*R(k+1)))
                    +d*radius*rise+sideways*(.48f*Sin(4*w+k));
                float level = R(k+5);
                if (j%4==0)
                {
                    var tip = sideways + up*(.49f+.73f*Cos(now*7.9f+j));
                    Leaf(p,tip,d*Sin(now*8.78f+j)+up*Cos(now*8.78f+j),(.113f+.24f*level)*alpha,j,w);
                    continue;
                }
                float size=.057f+.107f*R(k+13);
                var c = j%6==0 ? Gold : Color.Lerp(Mist,Spring,S(.36f,.88f,w)*peak);
                Gleam(p,size,c,alpha*.72f);
                Gleam(p,.21f*size,c,alpha*2.96f);
                var v = Unit(sideways+up*.66f+(hand-p)*.23f,tr.right);
                Streak(p,p+v*(.244f+peak*.36f)*level,.013f,c,alpha*1.57f);
            }
            DrawSap(hand,u,blend,peak);
        }

        // Follow three buried runners from the treant's feet to the exact
        // emergence points. Each lifted ridge falls shut behind the moving tip.
        void ReturningSap(float approach)
        {
            float life=S(.016f,.193f,approach)*S(1,.796f,approach);
            if(life<=.001f) return;
            for(int j=0;j<3;j++)
            {
                float lean=j==0?-1:j==1?.18f:1;
                var from=Ground(home-toward*(.56f+.17f*j)+across*(lean*.684f));
                var end=Seat(j);
                var along=Unit(ProjectOnPlane(end-from,up),-toward);
                var side=Cross(up,along);
                float reach=S(j*.032f,.836f+.046f*j,approach)*1.17f;
                int key=857+103*j;
                float surge=(.53f+.47f*S(.06f,.49f,approach))*life;
                var colour=j==1?Heart:Spring;
                const int steps=38;
                Vector3 Path(float u)
                {
                    float bend=Sin(PI*u)*(.79f*lean+.291f*Sin(u*9.713f+key)+.062f*Sin(u*22.1f+key));
                    return Ground(Vector3.Lerp(from,end,u)+side*bend);
                }

                // Fractures zip along the surface while the shaft below pushes
                // chunks sideways. Use a shared arc for the stone, light and bark.
                int previous=-1;
                for(int m=0;m<=steps;m++)
                {
                    float u=m/(float)steps;
                    int k=key+m*71;
                    float d=reach-u;
                    float lift=S(-.068f,.119f,d)*S(.614f,.236f,d);
                    float edge=S(0,.129f,u)*S(1,.921f,u);
                    float w=surge*lift*edge;
                    var p=Path(u);
                    var tangent=Unit(Path(Clamp01(u+.015f))-Path(Clamp01(u-.015f)),along);
                    var right=Unit(Cross(up,tangent),side);
                    var pos=p+up*(.053f+.202f*w);
                    float width=.307f*(.636f+.646f*R(k+13));
                    int pair=air.Count;
                    Strip(pos,right*width,u,colour,w*1.82f,1,false);
                    if(previous>=0) air.Quad(previous,previous+1,pair,pair+1);
                    previous=pair;
                    if(w<=.012f) continue;
                    if(m%3==1)
                    {
                        float high=(.107f+.265f*R(k))*w;
                        Shade(p,.69f,w*.814f);
                        GroundGlow(p,.804f,colour,.403f*w);
                        var n=right*(m%2==0?1:-1);
                        float cast=Clamp01(d/.46f);
                        float hop=Sin(PI*cast);
                        var a=p+n*(.25f+cast*.636f)+up*(.05f+.31f*hop);
                        Slab(a,n+up*cast,up-n*hop,high*.71f,high*.887f,high*.577f,.39f*w,k);
                        Smoke(a+up*.16f,.674f+.34f*cast,k+cast,cast,new Color(.18f,.19f,.087f),w*.53f);
                        if(m%2!=0)Leaf(a+n*.27f+up*hop*.79f,n+up*(.81f-cast),tangent,high*.89f,k,.34f);
                    }
                    if(m%2==0)
                    {
                        var n=right*(R(k+29)>.5f?1:-1);
                        var seat=p+n*(.205f+.19f*R(k+54));
                        var axis=Unit(n+tangent*(R(k+72)-.5f),n);
                        Bank(seat,axis,.22f+.29f*R(k),.169f+.116f*R(k+5),.61f,w,
                            .262f*lift*w*(.66f+R(k+8)),.85f*w,k);
                    }
                }
                float tail=Clamp01(reach-.63f);
                float nose=Clamp01(reach+.039f);
                if (nose-tail<.02f) continue;
                var start=Path(tail)-up*.42f;
                var tip=Path(nose)-up*.247f;
                var p1=Path(Lerp(tail,nose,.31f))+up*(.41f*surge);
                var p2=Path(Lerp(tail,nose,.716f))+up*(.392f*surge);
                var root=new Limb(start,p1,p2,tip,side);
                Trunk(root,.206f*surge,.04f,1,key,surge*2.43f,15,8);
                for(int i=0;i<2;i++)
                    Trunk(root,.081f*surge,.007f,1,key+3+i,surge*1.67f,
                        16,6,.198f*surge,0,i*PI,6.13f);
                var crest=Path(Clamp01(reach-.079f));
                float burst=S(.015f,.246f,reach)*S(1.14f,.94f,reach)*life;
                GroundGlow(crest,1.246f,Spring,.72f*burst);
                var spray=crest+up*.29f;
                Gleam(spray,.583f,colour,.748f*burst);
                Streak(spray-along*.66f,spray+along*.33f,.065f,Heart,2.71f*burst);
                for(int h=0;h<14;h++)
                {
                    int k=key+h*237;
                    float time=Repeat(R(k)*.99f+approach*2.57f,1);
                    var travel=side*(R(k+6)-.5f)*1.78f-along*(.51f+.64f*R(k+7));
                    var v=spray+travel*time+up*(.38f+R(k))*(time-time*time)*3.1f;
                    var dir=travel+up*(.38f+R(k))*(1-2*time)*3.1f;
                    Streak(v,v-.179f*dir,.021f,colour,burst*Sin(time*PI)*2.76f);
                }
            }
        }

        // HitPresented supplies the only start time for the two bursts. Never use a
        // forecast as a timer: the player can spend any length of time between them.
        internal void Paint(float time, float dt, float speed, float phase, Transform l, Transform r,
            bool pending, float approach)
        {
            Force = Dusk = 0;
            if (!Ready) return;
            if (phase>=0 && phase<1 && !struck)
            {
                Mode=Stage.Lift;
                Age=0;
            }
            if (Mode==Stage.Lift && phase<0) Stop();
            if (Mode==Stage.None) return;
            // A player can wait indefinitely. Retain the pending cue without
            // rendering terrain, advancing its clock or lighting the arena.
            if (Mode==Stage.Fault && approach<0)
            {
                if (!pending) Stop();
                return;
            }
            bool quake=Mode==Stage.Quake;
            if(!struck) Age+=dt*Lerp(1,speed,S(.148f,.69f,Age));
            struck=false;
            if (Mode==Stage.Lift)
            {
                Begin(time);
                Light=Gauntlet(l,r,phase);
                DrawWind(Light,phase);
                Awaken(Light,phase,l.position,r.position);
                Force=S(.041f,.741f,phase)*(1.28f+.15f*Cos(now*14.11f));
                Dusk=S(.015f,.311f,phase);
                Submit(Light,1.52f+Force*5.81f);
                return;
            }
            float t=Age;
            bool held=Mode==Stage.Fault;
            float ripple=S(0,.31f,t);
            // The broken ground settles on its own. Keep loose debris on its
            // original clock and reopen the seam only as the next strike arrives.
            float fade = quake ? S(3.98f,2.244f,t) : S(2.2f,1.2f,t);
            if (!quake)
            {
                if (!pending && closedAt < 0) closedAt = Max(.827f, t);
                if (closedAt >= 0) fade = Min(fade,S(.875f,0,t-closedAt));
                else if (approach>=0) fade = Max(fade,S(.31f,.96f,approach));
            }
            float glow=(.47f+.121f*Sin(5.88f*time)+.081f*Cos(11*time))*.76f;
            float light=glow*1.47f+(held?0:Exp(-t*1.84f)*2.24f)*power;
            Begin(time);
            if (phase>=1 && phase<1.42f)
            {
                Gauntlet(l,r,phase);
                if (Age<=0 && samples>0) FollowFists(1,l.position,r.position);
            }
            if (approach>=0 && !quake)
            {
                ReturningSap(approach);
                light+=approach*1.017f;
            }
            float limit=held?1:quake?1:.24f+ripple*.76f;
            Rupture(t,fade,light,quake,held);
            Spokes(limit,fade*light,held?.62f:ripple);
            if (!held)
            {
                Erupt(t,quake,power);
                Radiance(t,quake,power);
                if (quake) Roots(t,power);
            }
            Light=pit+up*(.64f+S(.6f,.044f,t)*.79f);
            Force=(light*.64f+S(.23f,.058f,t)*1.24f)*fade;
            Dusk=held?0:S(1.214f,.118f,t)*(quake?.78f:1);
            Submit(Light,Force*5.76f);
            if (t > 4.24f)
            {
                if (!quake && pending) Mode = Stage.Fault;
                else Stop();
            }
        }
    }
}
