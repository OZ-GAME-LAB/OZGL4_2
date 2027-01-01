using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace GameLab.UI
{
    internal sealed partial class Heartwood
    {
        // Both strikes use the same fault. The luminous rings travel independently
        // of the loose soil, sparks and leaves.
        internal const float SlamScale = .9f;
        internal const float QuakeScale = .8f;
        const float RootScale = .8f;
        const float FaultScale = QuakeScale;
        float ImpactScale => Mode == Stage.Slam ? SlamScale : QuakeScale;

        Vector3 Seat(int n) => Ground(hero + QuakeScale * (n switch
        {
            0 => -across*1.922f + away*1.12f,
            1 => across*.693f + away*3.03f,
            _ => across*3.29f + away*.031f
        }));

        void Roots(float time, float power)
        {
            for (int i=0;i<3;i++)
            {
                // Block the two rear silhouettes first. Leave the shield side open.
                float u = time - (i==0?0:i==1?.113f:.053f);
                if (u<0) continue;
                var p=Seat(i);
                float growth = 1-Pow(1-Clamp01(u/.604f),3);
                float sink = S(1.176f+i*.093f,2.147f+i*.151f,u);
                if (sink>=1) continue;
                var side = i==0?across*.9f+away*.02f:i==1?away*.07f-across*.921f:across*.64f+away*.19f;
                float h = RootScale * (i==1?5.931f:i==0?4.37f:4.703f)*(1+.041f*Sin(24*u)*Exp(-3.79f*u));
                float size = RootScale * (i==1 ? 1.428f : 1.097f);
                float force = power*(1.27f+2.34f*Exp(-2.03f*u)) * S(2.14f,.926f,u);
                Shade(p,2.21f*size,growth*.86f*(1-sink));
                // Anchor each crown with a cast shadow that grows with it.
                var shadow=Ground(p+away*(h*.27f*growth)+side*(.19f*h*growth),.039f);
                var axis=Unit(away+side*.43f,away);
                Sheet(shadow,Cross(up,axis)*(1.43f*size),axis*(size+h*.39f*growth),
                    new Color(.004f,.008f,.009f),.62f*growth*(1-sink),0);
                var buried = p-up*(h*1.19f*sink) + side*RootScale*(sink*.492f+.051f*Sin(u*29.41f)*Sin(sink*PI));
                CrownRoot(buried,side.normalized,size,h,growth,force,u,209+i*179);
                GroundGlow(p,2.16f*RootScale,Spring,.496f*force*growth*(1-sink));
                if (sink>0) ReturnSoil(p,side,sink,i);
                for (int k=0;k<7;k++)
                {
                    float spin=k*2.39996f+i;
                    var dir = Radial(spin);
                    float high = RootScale*(1.16f+1.93f*R(i*97+k+39));
                    float span = RootScale*(.49f+R(i*251+k+3));
                    var root = new Limb(p+(dir*.41f-up*.32f)*RootScale,p+dir*(.75f*RootScale)+up*high*.32f,
                        p+dir*span*1.52f+up*high*.63f,p+dir*span*1.46f+up*high,Cross(dir,up));
                    float safe = S(.52f,1.67f,Distance(p+dir*span*1.24f,hero));
                    Trunk(root,.294f*RootScale*growth*safe*(1-sink),.002f,growth*(1-sink),403+i*33+k,force,10,7);
                    var tip = p+dir*span*.61f+up*RootScale*(u*3.62f+.073f);
                    if(k%3==0)
                    {
                        var lift=Unit(side*.63f+dir*.19f,across);
                        var strand=new Limb(p+dir*size,
                            p+dir*size*1.44f+up*h*.39f,p+up*h*.59f-lift*(1.57f*RootScale),
                            p+up*h*1.14f+lift*(1.31f*RootScale),across);
                        Ribbon(strand,.75f*RootScale,k%2==0?Spring:Heart,S(.01f,.375f,u)*S(1.54f,.41f,u)*power*.86f,k*346+i*32);
                    }
                    Smoke(tip,(1.67f+u*1.07f)*RootScale,spin+u*.21f,u*(.73f+.13f*k),
                        Color.Lerp(new Color(.22f,.157f,.092f),Heart,.41f*S(1.06f,.18f,u)),.397f);
                }
            }
        }

        void ReturnSoil(Vector3 seat, Vector3 side, float s, int seed)
        {
            for (int j=0;j<24;j++)
            {
                int k = seed*217+73*j;
                float a=R(k)*6.28319f;
                var d=Radial(a);
                float f=InverseLerp(.19f*R(k+333),.74f+.232f*R(k+13),s);
                float span=RootScale*(.296f+1.63f*R(k+7));
                float kick=Sin(f*PI);
                var v=Ground(seat+d*span*(.474f+f),kick*(.25f+.896f*R(k+42)));
                if(j%5==0) Smoke(v+up*.42f,1.521f+f*.47f,a+f*.51f,f,
                    new Color(.213f,.186f,.121f),.54f);
                float size=(.091f+.246f*R(k+32))*kick;
                if(j%3==0) Leaf(v,d+up*.59f,side,size*1.35f,k,.065f);
                else Slab(v,d+up*f,up,size,size*.641f,size*.41f,.27f*kick,k,j%3==1);
            }
        }

        void Strip(Vector3 p, Vector3 side, float t, Color colour, float w, int mode, bool join)
        {
            int k=air.Count;
            var c=Tint(colour,w);
            air.Vertex(p-side,default,-1,t,mode,t,c);
            air.Vertex(p+side,default,1,t,mode,t,c);
            if(join) air.Quad(k-2,k-1,k,k+1);
        }

        void Seam(Vector3 origin, Vector3 end, float span, float open, float light, int seed, bool fork)
        {
            if(open < .002f) return;
            var dir = ProjectOnPlane(end-origin, up).normalized;
            var side = Cross(up,dir);
            int count = fork ? 10 : 24;
            for (int i=0; i<=count; i++)
            {
                int k=seed+i*53;
                float u=(float)i/count;
                float swing=(R(k)-.5f)*.39f+.18f*Sin(16*u+seed);
                var pos=Ground(Vector3.Lerp(origin,end,u)+side*(swing*Sin(u*PI)),.068f);
                float point=S(.99f,.62f,u);
                float active=S(u-.07f,u+.09f,open);
                float size = span * (.75f+.47f*R(k+2)) * (.25f+.75f*point);
                Strip(pos,side*size,u,Honey,light*point*active,1,i!=0);
            }
        }

        void Spokes(float extent, float power, float surge)
        {
            if (extent<=0 || power<=0) return;
            const int lines=14;
            for(int i=0;i<lines;i++)
            {
                int k=i*31+12;
                float a=2*PI*i/lines+R(k+3)*.29f;
                var dir=Radial(a);
                var at=i<3 ? Seat(i) : pit+dir*FaultScale*(2.93f+R(k+17)*3.76f);
                float size=i<3?.68f:.27f+.31f*R(k+35);
                Seam(pit,at,size,extent,power,k,false);
                if(i<3)
                    Seam(at,at+Unit(at-pit,dir)*(2.51f*FaultScale),.39f,extent,power*.89f,k+102,false);
                var v=Vector3.Lerp(pit,at,.47f);
                var axis=Unit(at-pit,dir);
                var b=v+FaultScale*(axis*(1.2f+R(k+7)*.87f)+Cross(up,axis)*(i%2==0?1.21f:-1.52f));
                Seam(v,b,size*.53f,S(.38f,.82f,extent),power*.68f,k+237,true);
            }
            float sizeAll=4.66f*extent*FaultScale;
            Sheet(Ground(pit,.048f),across*sizeAll,away*sizeAll,Honey,power*.933f,2,surge);
        }

        float Crest(float span,float u,float a,float seed,out float arc)
        {
            arc=.43f*Sin(a*7+seed)+.17f*Cos(a*16+seed)+.28f*Sin(a*5);
            float radiusScale=Mode==Stage.Slam ? SlamScale*.85f : QuakeScale;
            return radiusScale*(span+arc*.42f*u);
        }

        void Ring(float t, float size, float speed, float gain, float seed)
        {
            if(t<0 || t>1.44f)return;
            float u=1-Exp(-speed*t);
            float span=size*u+.36f;
            float amount=S(0,.044f,t)*S(1.44f,.236f,t)*gain;
            for (int i=0;i<=126;i++)
            {
                float a=i*2*PI/126;
                var dir=Radial(a);
                float radius=Crest(span,u,a,seed,out float arc);
                var pos=Ground(pit+dir*radius,.131f+.043f*arc);
                Strip(pos,dir*ImpactScale*(.48f+.79f*u),t,Color.Lerp(Heart,Spring,S(.33f,.81f,u)*(Mode==Stage.Quake?.957f:.541f)),
                    amount*(.68f+.39f*arc),6,i>0);
            }
        }

        void Erupt(float t, bool quake, float power)
        {
            if(t<0 || t>4.3f)return;
            float energy=power*(quake?1.23f:1);
            float flash=S(.469f,.041f,t);
            Ring(t,7.91f,3.35f,2.73f*energy,3.7f);
            Ring(t-.137f,6.27f,2.61f,1.43f*energy,2.78f);
            GroundGlow(pit,4.76f*ImpactScale, quake?Mist:Honey,.39f*flash*energy);
            Gleam(pit+up*.79f-away*1.67f,3.18f,Mist,.23f*S(.77f,.12f,t)*energy);
            Gleam(pit+up*.79f,2.26f, Heart,flash*.72f*energy);
            Breakaway(t,quake,power);
            ScatterLeaves(t,quake,power);
            Jet(t,quake,power);
            Splinters(t,quake,power);
            if(t>2.06f)return;
            for(int k=0;k<41;k++)
            {
                float a=k*2.399963f;
                var dir=Radial(a);
                float life=1.24f+.58f*R(k+17);
                float u=(t-R(k+513)*.224f)/life;
                if(u<=0 || u>=1)continue;
                float slide=(1-Pow(1-u,4))*(2.78f+3.52f*R(k+9));
                var v=Ground(pit+dir*ImpactScale*(.65f+slide),.04f+.87f*u+.48f*Sin(u*PI));
                var colour=Color.Lerp(new Color(.143f,.156f,.126f),quake?Spring:Heart,S(.84f,.17f,t)*.32f);
                Smoke(v,ImpactScale*(1.17f+u*1.26f)*(.77f+.62f*R(k+16)),a+u*.47f,u,colour,(quake?.403f:.358f)*power);
            }
        }
    }
}
