using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace GameLab.UI
{
    internal sealed partial class Heartwood
    {
        void Leaf(Vector3 p, Vector3 f, Vector3 r, float size, int seed, float heat)
        {
            if (size < .004f) return;
            var axis=Unit(f,up);
            var side=Unit(ProjectOnPlane(r,axis),Unit(Cross(axis,away),across));
            var normal=Cross(side,axis);
            float v=R(seed);
            float phase=seed+now*(4.4f+3.1f*v);
            float curl=.18f*Sin(phase)+.08f*Sin(phase*1.37f+v);
            float twist=(R(seed+21)-.5f)*1.33f+.26f*Sin(.79f*phase);
            float width=.235f+.143f*R(seed+8);
            float camber=.17f+.28f*R(seed+19);
            Color c=v<.72f
                ? Color.Lerp(new Color(.027f,.091f,.027f),new Color(.266f,.361f,.047f),v*1.31f)
                : Color.Lerp(new Color(.277f,.232f,.042f),new Color(.612f,.364f,.055f),R(seed+36));

            // Curve the midrib and fold the two sides independently. The blade
            // narrows at each end even on leaves crossing the camera edge-on.
            const int steps=7;
            for(int j=0;j<=steps;j++)
            {
                float u=(float)j/steps;
                float bend=twist*(u-.25f);
                var rib=side*Cos(bend)+normal*Sin(bend);
                var face=normal*Cos(bend)-side*Sin(bend);
                float w=Max(0,Sin(PI*u))*width*(1.21f-.41f*u);
                var mid=p+size*(u*axis+face*(curl*u*u)+side*(.108f*Sin(PI*u)*(v-.5f)));
                int k=wood.Count;
                for(int i=-1;i<=1;i++)
                {
                    float lobe=i*w*(1+.094f*Sin(19*u+seed+i));
                    var edge=mid+size*(rib*lobe+(face*camber-axis*.13f)*Abs(lobe));
                    var norm=face-rib*(i*camber)-axis*(2*curl*u);
                    wood.Vertex(edge,norm,i,u,3,v,Tint(c,heat));
                }
                if (j==0) continue;
                wood.Quad(k-3,k-2,k,k+1);
                wood.Quad(k-2,k-1,k+1,k+2);
            }
        }

        // A chipped top, a narrower bevel and a buried heel. Preserve the same outline
        // when the second strike unseats a slab for a second time.
        void Slab(Vector3 p, Vector3 longAxis, Vector3 n, float length, float width, float height,
            float heat, int seed, bool splinter = false)
        {
            if (length<.012f || height<.006f) return;
            var side = Unit(Cross(n,longAxis),across);
            longAxis = Cross(side,n);
            int kind = splinter ? 0 : 1;
            int count = length>.34f ? 8 : 5;
            float key = R(seed);
            float u = key*6.2f;
            Color c = (splinter ? Bark : Loam) * (.83f+.72f*key);
            int top = wood.Count;
            wood.Vertex(p+n*height, n, key, key, kind, key, Tint(c*1.19f,heat*.23f));
            for(int i=0;i<=count;i++)
            {
                int j = i%count;
                float a = 2*PI*j/count+u+.22f*R(seed+j*73);
                float x = Cos(a)*(.82f+.37f*R(seed+j*9));
                float y = Sin(a)*(.77f+.42f*R(seed+j*41));
                var ray = x*length*longAxis+y*width*side;
                var facing = Unit(x*width*longAxis+y*length*side,n);
                float depth = .64f+.32f*R(seed+54+j*3);
                var v = p + n*(depth*height) + ray*.80f;
                var edge = p + n*(.23f*height)+ray;
                var heel = p - n*height + ray*(.49f+.32f*R(seed+j));
                float tex = x*length*.57f+key;
                float vy = y*width*.61f+key;
                int k = wood.Count;
                wood.Vertex(v,n+facing*.19f,tex,vy,kind,key,Tint(c,heat*.18f));
                wood.Vertex(edge,n*.54f+facing,tex+x*.045f,vy+y*.06f,kind,key,Tint(c*.79f,heat*.87f));
                wood.Vertex(heel,facing-.51f*n,tex,vy-height*.74f,kind,key,Tint(c*.28f,heat));
                if(i==0)continue;
                wood.Tri(top,k-3,k);
                wood.Quad(k-3,k,k-2,k+1);
                wood.Quad(k-2,k+1,k-1,k+2);
                if(i>1)wood.Tri(top+3,k+2,k-1);
            }
        }

        // The first arc, two shorter rebounds and the final roll share one clock.
        // Compute from the impact time rather than spawning rigidbodies around the player.
        void Breakaway(float t, bool quake, float gain)
        {
            if (t<0 || t>3.93f) return;
            int seed = quake ? 41302 : 7332;
            int count = quake ? 131 : 108;
            for (int i=0;i<count;i++)
            {
                int k = seed+i*39;
                float time = t - .173f*R(k+1) - (i%4==0?.112f:0);
                if(time<0)continue;
                float a=i*2.399963f+.38f*R(k+3);
                var dir = Radial(a);
                bool chunk = i%6==0, bark = !chunk && i%3==0;
                float size = (chunk ? .12f+.22f*R(k+4) : .035f+.109f*R(k+4))*gain;
                float duration = (.389f + R(k+7)*.497f)*(quake?1.24f:1);
                float life = S((chunk?3.58f:2.51f)+R(k+2)*.26f, (chunk?2.09f:1.31f)+R(k+2)*.43f,time);
                if (life<.005f)continue;
                float restitution = .23f+R(k+17)*.169f;
                float local = time, arc = duration;
                for (int j=0;j<2 && local>=arc;j++)
                {
                    local-=arc;
                    arc*=restitution;
                }
                float h=local<arc ? 14.7f*local*(arc-local) : 0;
                float distance = (1-Exp(-time*1.87f))*(1.92f+R(k+8)*4.37f)*gain;
                float end = Max(0,time-duration);
                float skid = (1-Exp(-end*1.61f)) * (chunk?.93f:.48f);
                Vector3 pos=Ground(pit+dir*ImpactScale*((quake?.93f:.45f)+distance+skid));
                float bounce = size*life;
                float high = bounce*.612f + h*gain;
                if (chunk && Dot(dir,away)<-.32f) high*=.76f;
                if (chunk || time>duration*.63f) Shade(pos,size*1.93f,life*.73f/(1+high*high*1.7f));
                pos+=up*high;
                var rollAxis=Cross(up,dir);
                float spin=(Min(time,duration)*13.6f+skid*ImpactScale*6.2f)*(1+.51f*R(k+12))+a;
                var normal=up*Cos(spin)+dir*Sin(spin);
                var longAxis=Cross(rollAxis,normal);
                float settle=S(.1f,.93f,end);
                normal=Unit(normal*(1-settle)+up*settle,up);
                longAxis=Unit(ProjectOnPlane(longAxis+rollAxis*(.19f+settle),normal),dir);
                Slab(pos,longAxis,normal,bounce*(bark?1.49f:1.1f),bounce*(bark?.23f:.81f),
                    bounce*(bark?.19f:.66f),S(.96f,0,time)*.8f,k,bark);
            }
        }

        void ScatterLeaves(float t, bool quake, float gain)
        {
            if (t<0 || t>4.23f) return;
            for(int i=0;i<97;i++)
            {
                int k = 721*i+(quake?117:43);
                float a = i*2.39996f+R(k)*.67f;
                float dt = t - R(k+1)*.37f;
                if (dt<=0)continue;
                float life = 1.61f+R(k+3)*1.93f;
                float s = dt/life;
                if (s>1)continue;
                float gust = 1-Exp(-dt*2.7f);
                float wobble = Sin(dt*(6.7f+4*R(k+4))+k);
                var d = Radial(a + gust*.48f + dt*.153f);
                var side = Cross(up,d);
                float high = (.92f+3.86f*R(k+6))*gain*(quake?1.24f:1);
                float y = (1-Exp(-dt*3.7f)) * (1-s*s) * high;
                var pos = pit + ImpactScale*(d*(.58f+(1.56f+R(k+9)*4.97f)*gust) + side*(wobble*.32f+.47f*dt));
                pos = Ground(pos,.053f+y+.127f*Sin(5*dt+k)*gust*(1-s));
                float roll = dt*(9+R(k+13)*5)+a;
                Leaf(pos,side*wobble+d*(.71f+Cos(roll))+.73f*up,side*Cos(roll)+up*Sin(roll),
                    (.137f+.353f*R(k+10))*S(1,.72f,s)*S(0,.081f,dt),k,.76f*(1-s));
            }
        }

        // A front advances across the moss. Trigger each plume where the
        // visible crest actually passed, then let the chips leave that front.
        void Splinters(float t, bool quake, float gain)
        {
            if(t<.04f || t>1.289f) return;
            for(int i=0;i<32;i++)
            {
                int k=5311+137*i+(quake?61:0);
                float a=i*2.399963f+R(k+23)*.138f;
                float launch=.058f+R(k+11)*.426f;
                float duration=.34f+.428f*R(k+43);
                float age=(t-launch)/duration;
                if(age<=0 || age>=1) continue;
                float ramp=S(0,.134f,age)*S(1,.401f,age)*gain;
                var d=Radial(a);
                var side=Cross(up,d);
                float f=1-Exp(-3.35f*launch);
                float distance=Crest(.36f+7.91f*f,f,a,3.7f,out _);
                var at=Ground(pit+d*distance,.047f);
                float lifted=Sin(PI*S(0,.85f,age));
                var c=i%4==0 ? Gold : quake?Spring:Mist;
                float tumble=k+age*(3.31f+4.12f*R(k+34));
                float width=.084f+.117f*R(k+67);
                var impulse=d*(.672f+R(k+6)*.762f)+side*(1.18f*R(k+13)-.59f);
                var p=at+impulse*age+up*(.44f+R(k+22)*1.33f)*4*age*(1-age);
                float size=ramp*width;
                var axis=Unit(d*Sin(tumble)+up*Cos(tumble)+side*.42f,side);
                var normal=Unit(up*Sin(tumble)-d*Cos(tumble),up);
                if (i%3==1)
                {
                    Slab(p,axis,normal,1.65f*size,.427f*size,.32f*size,.32f*ramp,k,true);
                    Shade(at+impulse*age,.46f,ramp*(1-.72f*lifted));
                }
                else
                {
                    Leaf(p,axis,side+normal,.382f*ramp,k,.26f*ramp);
                    Leaf(p+side*.33f-up*.116f,normal,d+side,.257f*ramp,k+1,.157f*ramp);
                }

                // A thin shower of wood fibres follows the heavier leading chip.
                for(int h=0;h<5;h++)
                {
                    int id=k+h*283;
                    float q=age*(.81f+.497f*R(id+61));
                    if(q>=1)continue;
                    float lift=.38f+R(id+41)*.92f;
                    var push=d*(.417f+.739f*R(id))+side*(R(id+5)-.5f)*2.09f;
                    var point=at+push*q+up*lift*(4*q*(1-q));
                    var tangent=push+up*lift*(4-8*q);
                    float w=ramp*Sin(PI*q);
                    Streak(point,point-tangent*(.043f+.071f*R(id+22)),.014f+.02f*R(id+3),c,2.73f*w);
                    if(h<2)Gleam(point,.124f,c,.91f*w);
                }
                if (i%2!=0) continue;
                var puff=at+d*(.15f+age*.361f)+up*(.07f+.26f*lifted);
                var moss=Color.Lerp(new Color(.156f,.143f,.091f),c,.254f*(1-age));
                Smoke(puff,.67f+age*.773f,a+age*.592f,age,moss,.61f*ramp);
                Streak(puff-side*.397f,puff+side*.51f,.065f,c,S(.463f,.036f,age)*1.96f*ramp);
            }
        }

        void Jet(float t, bool quake, float gain)
        {
            if(t<0 || t>1.58f) return;
            for (int j=0;j<148;j++)
            {
                int k = j*101+(quake?53:17);
                float a = 2.39996f*j;
                var d = Radial(a);
                float duration = .42f+.75f*R(k+2);
                float dt = t-.338f*R(k+5);
                if(dt<=0 || dt>=duration)continue;
                float h=dt/duration;
                float u=1-Pow(1-h,3);
                float span = (1.42f+R(k+7)*5.19f)*gain;
                float height = (.21f+R(k+8)*(quake?5.09f:3.81f))*gain;
                var p = pit + d*ImpactScale*(.54f+span*u) + up*(.086f+height*(u-.94f*h*h));
                var v = d*ImpactScale*(span*3*(1-h)*(1-h))+up*(height*(3*(1-h)*(1-h)-1.88f*h));
                var tail = p-v*(.062f+.065f*R(k+3));
                float spark = S(1,.53f,h)*S(0,.083f,h);
                Color c = (j%2==0 ? Spring : j%3==0 ? Mist : Heart);
                float size=.018f+.043f*R(k+4);
                Streak(tail,p,size,c,spark*4.36f);
                Gleam(p,size*2.71f,c,spark*.711f);
            }
        }
    }
}
