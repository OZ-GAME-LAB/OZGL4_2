using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace GameLab.UI
{
    internal sealed partial class Heartwood
    {
        // The atlas provides turbulence inside the effect. Anchor each burst to
        // a particular fracture or hand; the shape of the strike comes from the mesh.
        void Fountain(Vector3 pos, float spread, float height, Color tint, float power, float age,
            bool pool, float lean = 0)
        {
            if (age < 0 || age >= 1 || power < .001f) return;
            var axis = Unit(up + across*lean, up);
            var side = camera.transform.right;
            Sheet(pos + axis*height*.64f, side*spread, axis*height, tint,
                power*S(1,.593f,age), pool ? 9 : 8, age);
        }

        // Deform the whole ribbon with the movement, then comb the fibres along
        // its tangent. Point pairs stay connected through tight turns.
        void Ribbon(in Limb curve, float span, Color tint, float energy, int seed, int steps = 26)
        {
            if (energy <= .001f) return;
            var eye = camera.transform.forward;
            float offset = R(seed);
            var previous = Vector3.zero;
            for (int i = 0; i <= steps; i++)
            {
                float u = (float)i/steps;
                var p = curve.At(u,out var axis,out var x,out _);
                var side = Unit(Cross(axis,eye),x);
                if (Dot(side,previous)<0) side = -side;
                previous = side;
                float flex = Sin(u*PI);
                float w = (.36f+.72f*flex) * (1+.16f*Sin(17.4f*u+seed));
                float f = energy * S(0,.213f,u) * S(1,.797f,u);
                int j = air.Count;
                var c = Tint(tint,f);
                var d = side*(span*w);
                air.Vertex(p-d,default,-1,u,7,offset,c);
                air.Vertex(p+d,default, 1,u,7,offset,c);
                if (i>0) air.Quad(j-2,j-1,j,j+1);
            }
        }

        void Awaken(Vector3 grip, float u, Vector3 left, Vector3 right)
        {
            float swell = S(.013f,.479f,u);
            float lockIn = S(.337f,.718f,u);
            float lift = swell*S(.992f,.821f,u);
            float fall = S(.78f,.956f,u);
            var centre = (left+right)*.5f;
            var wind = centre-home;
            for (int j = 0; j<2; j++)
            {
                var hand = j == 0 ? left : right;
                float side = j==0 ? -1 : 1;
                float heat = lift*(1-lockIn*.41f);
                Fountain(hand-up*.61f,1.273f,1.041f,Spring,.82f*heat,.09f+.54f*u,false,side*.22f);
                Fountain(hand-up*.62f,.972f,1.372f,Heart,.754f*lift,.16f+.66f*u,true,side*.26f);
                Gleam(hand-away*.48f,1.53f,Spring,heat*.224f);
                var takeoff = Ground(home+across*(side*1.46f));
                Shade(takeoff,2.21f,.89f*lift);
                for (int i=0; i<5; i++)
                {
                    float s = (i-2)*.57f;
                    var p = Ground(takeoff+away*s+across*side*(.76f+R(j*37+i)*2.6f));
                    float height = (2.28f+2.62f*R(i+j*17))*swell;
                    var dir = Unit(home-p,up);
                    var arc = new Limb(p,
                        p+dir*1.51f+up*height*.71f-away*s*.41f,
                        hand+across*(side*1.83f)+up*(s*1.91f)-wind*.21f, hand, across);
                    float power = (i%2==0 ? .74f : .39f)*lift;
                    Ribbon(arc,.418f+i*.091f, i==3 ? Heart : Spring,power*1.57f,i+47*j);
                    Smoke(p+up*.4f,1.91f,s, .076f+.87f*u,new Color(.117f,.149f,.079f),.71f*lift);
                    GroundGlow(p,1.633f,Mist,lift*.233f);
                }
            }
            float reel = lift*lockIn;
            var top = centre+up*.57f;
            Fountain(top-up*.97f,1.847f,1.228f,Spring,reel*.611f,.049f+.36f*u,false);
            GroundGlow(home,3.611f,Spring,.196f*lift);
            Gleam(top-away*.97f,2.092f,Spring,reel*.226f);
            Gleam(grip-away*.59f,2.81f,Heart,reel*.097f);
            for (int k=0;k<5;k++)
            {
                float a = k*2.399963f+u*5.82f;
                var d = Radial(a);
                var at = Ground(home+d*(3.4f+R(k+47)*2.23f));
                var trail = new Limb(at,at+Radial(a+1.79f)*4.23f+up*4.75f,
                    top-Radial(a+.472f)*6.11f-up*1.56f,grip,d);
                Ribbon(trail,.54f+.47f*R(k),k%3==0?Heart:Mist,reel*1.61f,39+k);
            }
            var keel = Ground(home+toward*1.14f);
            var load = S(.042f,.349f,u)*S(.934f,.746f,u);
            Shade(keel,5.41f,.75f*load);
            for (int i=0; i<11; i++)
            {
                float a=i*2.399963f;
                var d=Radial(a);
                float w=load*S(.03f*R(i),.421f+R(i+7)*.19f,u);
                var p=Ground(keel+d*(1.39f+3.07f*R(i+5)));
                var dest=Ground(keel+d*.51f);
                Seam(p,dest,.53f,1,w*.67f,i*13,true);
                var end=Vector3.Lerp(p,dest,S(.06f,.636f,u));
                GroundGlow(end,1.294f,Spring,.121f*w);
            }
            CanopyLift(keel,grip,u);
            // The canopy folds around the two closing hands. A last spiral
            // of leaf veins and pollen snaps inward just ahead of the swing.
            float draw=S(.21f,.603f,u)*S(.958f,.822f,u);
            if(draw>.001f)
            {
                for(int j=0;j<24;j++)
                {
                    int seed=129+j*79;
                    float spin=j*2.399963f+u*4.31f;
                    float f=Repeat(u*(.93f+.61f*R(seed))+R(seed+1),1);
                    float w=draw*S(0,.21f,f)*S(1,.73f,f);
                    float height=(f-.718f)*3.87f;
                    var d=Radial(spin+f*2.39f);
                    var side=Cross(d,up);
                    float radius=(1.116f+.65f*R(seed+4))+(1-f)*2.34f;
                    var at=centre+d*radius+up*height;
                    var axis=Unit(side*radius+up*.74f-d*.67f,up);
                    var colour=j%3==0?Spring:Heart;
                    float bend=Sin(seed+13*f);
                    Leaf(at,axis,up+d*bend,w*(.18f+.257f*R(seed+51)),seed,.74f*w);
                    var tip=at+axis*.14f;
                    var tail=tip-axis*(.32f+.55f*R(seed+13))-d*.088f;
                    Streak(tail,tip,.029f,colour,w*2.231f);
                    Gleam(tip,.148f,colour,w*1.03f);
                }
            }
            FollowFists(u,left,right);
            if (fall>.001f) Wake(fall);
        }

        // Clods tear loose around the takeoff, then fall back into the same
        // hollows as the foliage curls into the palms. Keep the face unobstructed.
        void CanopyLift(Vector3 takeoff,Vector3 centre,float u)
        {
            float span=S(.105f,.413f,u)*S(.967f,.759f,u);
            if (span<.004f) return;
            for(int j=0;j<35;j++)
            {
                int k=j*193+611;
                float f=S(.109f+R(k+2)*.31f,.56f+R(k+7)*.146f,u);
                float drop=S(.681f+.086f*R(k+3),.958f,u);
                float height=f*(1-drop)*(1.674f+2.27f*R(k+52));
                float a=j*2.399963f+(.51f+R(k)*.58f)*f;
                var d=Radial(a);
                float r=1.48f+R(k+23)*2.57f;
                var foot=Ground(takeoff+d*r);
                var v=Vector3.Lerp(foot,centre,.117f*f)+up*height;
                var tangent=Cross(up,d);
                float spin=5.7f*R(k+1)+2.11f*u;
                var n=up*Cos(spin)+tangent*Sin(spin);
                float life=span*S(0,.3f,f);
                float scale=(.089f+R(k+27)*.235f)*life;
                if (j%3==0)
                {
                    Leaf(v,n+d*.321f,tangent+d*.414f,scale*1.581f,k,.143f);
                    continue;
                }
                Slab(v,d,n,scale,scale*.794f,scale*.561f,.36f,k,j%2==0);
                Shade(foot,scale*1.91f,.52f*life);
                if(j%2==0) continue;
                var start=v+(tangent*.14f+up*.26f);
                var bend=new Limb(start-d*.373f,start+tangent*1.61f+up*.98f,
                    centre+d*1.21f+up*.631f,centre,across);
                Ribbon(bend,.373f,j%4==1?Heart:Spring,life*1.47f,k,15);
                Gleam(v-d*.14f,.36f,Spring,.447f*life);
            }
        }

        // Use the actual paths of the two palms. Keep samples in motion time,
        // so a fast turn and a slower frame rate describe the same downswing.
        readonly Vector3[] port = new Vector3[24], starboard = new Vector3[24];
        readonly float[] gesture = new float[24];
        int samples;

        void FollowFists(float phase,Vector3 left,Vector3 right)
        {
            if(phase<.736f || (samples>0 && phase<gesture[samples-1]))
                samples=0;
            if (phase<.687f) return;
            if(samples>0 && phase-gesture[samples-1]<.009f && phase<.999f) return;
            if(samples==port.Length)
            {
                samples--;
                System.Array.Copy(port,1,port,0,samples);
                System.Array.Copy(starboard,1,starboard,0,samples);
                System.Array.Copy(gesture,1,gesture,0,samples);
            }
            port[samples]=left;
            starboard[samples]=right;
            gesture[samples++]=phase;
        }

        void Wake(float fade, float collapse = 0)
        {
            if (samples<2 || fade<=0) return;
            float end=gesture[samples-1];
            float reach=Max(.015f,end-gesture[0]);
            for(int j=0;j<2;j++)
            {
                var path=j==0?port:starboard;
                // Left/right in rig space are reversed on screen for a boss
                // facing the camera. Match each outside edge to its actual palm.
                float pair = Dot(port[samples-1]-starboard[samples-1],across);
                float sign = (j==0?1:-1)*(pair>=0?1:-1);
                Vector3 last=across;
                for(int i=0;i<samples-1;i++)
                {
                    var prev = i>0?path[i-1]:path[0];
                    var a=path[i]; var b=path[i+1];
                    var next = i+2<samples?path[i+2]:b;
                    var ta = .5f*(b-prev);
                    var tb = .5f*(next-a);
                    for(int h=0;h<=4;h++)
                    {
                        if(i>0&&h==0)continue;
                        float q=h*.25f;
                        float u=(Lerp(gesture[i],gesture[i+1],q)-gesture[0])/reach;
                        var centre = a+q*(ta+q*(3*(b-a)-2*ta-tb+q*(2*(a-b)+ta+tb)));
                        var tangent = ta+q*(2*(3*(b-a)-2*ta-tb)+3*q*(2*(a-b)+ta+tb));
                        var axis = Unit(Cross(tangent,camera.transform.forward),across);
                        if(Dot(axis,last)<0)axis=-axis;
                        last=axis;
                        float w=.786f+.181f*Sin(PI*u)+.313f*u;
                        float tuck=S(.455f,1,u);
                        float whip=Sin(9*u+j*3.12f+now*5.3f);
                        centre+=axis*sign*(.394f-.406f*tuck+.118f*whip*(1-tuck));
                        var core=Color.Lerp(Spring,Heart,S(.36f,1.08f,u));
                        float live=S(.061f+.831f*collapse,.412f+.598f*collapse,u);
                        float power=live*S(1.163f,.895f,u)*fade*1.623f;
                        var c=Color.Lerp(core,Mist,(1-tuck)*(.18f+.17f*whip));
                        var colour=Tint(c,power);
                        int m=air.Count;
                        air.Vertex(centre-axis*w,default,-1,u,11,j*.367f,colour);
                        air.Vertex(centre+axis*w,default, 1,u,11,j*.367f,colour);
                        if(h>0||i>0)air.Quad(m-2,m-1,m,m+1);
                    }
                }
                // A narrower, curling edge peels off each palm. Use the same
                // rig samples as the wake so neither side trails the strike.
                for(int n=0;n<3;n++)
                {
                    int seed=32*j+n*197;
                    var side=across;
                    for(int i=0;i<samples;i++)
                    {
                        float u=(gesture[i]-gesture[0])/reach;
                        var delta=path[Min(samples-1,i+1)]-path[Max(0,i-1)];
                        var axis=Unit(Cross(delta,camera.transform.forward),side);
                        if(Dot(axis,side)<0)axis=-axis;
                        side=axis;
                        float swing=2.6f*n+8.4f*u+now*4.6f;
                        float r=(1.13f+.31f*n+.28f*Sin(swing))*(1-.57f*S(.38f,1,u));
                        var p=path[i]+axis*(sign*r)-camera.transform.forward*(.357f*Cos(swing));
                        float w=fade*S(.097f+collapse*.776f,.47f+collapse*.531f,u)*S(1.09f,.72f,u);
                        var c=Tint(n==1?Spring:Heart,w*(1.47f+.71f*Sin(13*u+seed)));
                        int k=air.Count;
                        var span=axis*(.102f+.111f*Sin(PI*u));
                        air.Vertex(p-span,default,-1,u,12,R(seed),c);
                        air.Vertex(p+span,default,1,u,12,R(seed),c);
                        if(i>0)air.Quad(k-2,k-1,k,k+1);
                    }
                }
            }
        }

        void Radiance(float t,bool quake,float power)
        {
            if (t>1.84f) return;
            if (!quake && t<.273f) Wake(S(.254f,.067f,t)*power,S(.018f,.251f,t));
            float jet = S(.541f,.031f,t)*power;
            float surge = S(0,.076f,t)*S(1.062f,.226f,t)*power;
            var pale = new Color(2.346f,3.126f,1.24f);
            var energy = quake ? Spring : Honey;
            var pos = pit+toward*.41f;
            Gleam(pos+up*.81f,3.86f,energy,.91f*jet);
            GroundGlow(pos,4.251f*ImpactScale,energy,.72f*jet);
            Gleam(pos+up*.27f,1.736f,pale,jet*2.13f);
            Fountain(pos,3.06f*ImpactScale,quake?3.97f*RootScale:2.71f,energy,(quake?.786f:.91f)*power,.05f+t/.76f,false);
            float column = S(.517f,.058f,t)*power;
            for(int m=0; m<13; m++)
            {
                float w = R(m*421+43);
                var d = Radial(2.39996f*m);
                float lift = (quake?6.33f*RootScale:4.73f)*(.68f+.782f*w)*(.72f+.42f*S(0,.18f,t));
                var basePos=pos+d*ImpactScale*(.6f+1.17f*R(m*77+2));
                var high = basePos + up*lift + d*ImpactScale*((quake?.596f:1.31f)+1.91f*R(m*256+4));
                var beam= new Limb(basePos-up*.73f,basePos+up*1.74f,high-up*1.21f,high,d);
                float push = (.277f+.787f*R(127*m+31))*column;
                Ribbon(beam,.533f+.789f*w,m%5==0?Mist:energy,(quake?1.019f:1.371f)*push,661+m,14);
                if(m%2==0) Streak(basePos,high,.041f+w*.046f,quake?Spring:Heart,push*.865f);
            }
            for (int i=0; i<11; i++)
            {
                int k = i*139+831;
                var d = Radial(i*2.399963f);
                var p = Ground(pit+d*ImpactScale*(1.31f+R(k)*1.78f));
                var far = Dot(d,away);
                float live = S(-1,.156f,far)*.91f+.19f;
                float a = t-.124f*R(k+13);
                float curl = Dot(d,across)*.71f;
                float size = (1.004f+R(k+7)*1.094f);
                var c = i%4==0 ? (quake?Heart:Spring) : energy;
                Fountain(p,size,size*(quake?1.92f:1.16f)*live,c,(quake?.577f:.493f)*power*live,(a+.036f)/(.58f+.43f*R(k+14)),false,curl);
                Fountain(p,size*.87f,1.11f*live,energy,.563f*surge,a*.84f,true,curl*.39f);
            }
            for (int j=0;j<54;j++)
            {
                int k=j*517+1241;
                float a=j*2.399963f;
                var dir = Radial(a);
                float age = t-R(k)*.137f;
                float u=age/(.443f+R(k+12)*.432f);
                if (u<0 || u>1) continue;
                var height=(quake?6.57f:4.77f) * (.19f+.81f*R(k+13));
                float speed=(3.05f+R(k+7)*3.98f);
                float f=(1-Pow(1-u,3));
                var p=pit+dir*ImpactScale*(.58f+speed*f)+up*(.23f+height*(f-u*u));
                float life=power*S(0,.13f,u)*S(.993f,.386f,u);
                var trace=dir*ImpactScale*((1-u)*(1-u)*speed)+up*(height*((1-u)*(1-u)-.67f*u));
                var c=j%3==0?Mist:energy;
                Streak(p,p-trace*.271f,.072f,c,life*1.92f);
                Gleam(p,.26f,c,life*.931f);
            }
        }
    }
}
