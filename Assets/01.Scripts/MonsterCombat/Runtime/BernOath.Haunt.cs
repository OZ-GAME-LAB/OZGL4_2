using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    internal sealed partial class BernOath
    {
        // Layers at real world depths. The camera can pass between the foreground
        // sparks and the vapour over the gallery without the sky sliding with it.
        Mesh ether;
        Renderer haze;
        static readonly int Sanctuary = Shader.PropertyToID("_Sanctuary");
        static readonly int Pulse = Shader.PropertyToID("_Pulse");
        static readonly Color Dusk = new(1.179f,.148f,3.821f);
        static readonly Color Soul = new(.067f,2.04f,3.23f);
        static readonly Color Gleam = new(3.69f,2.239f,.833f);
        static readonly Color Frost = new(.413f,1.061f,4.87f);
        Vector3 shrine;
        float aftershock;

        void LightVigil()
        {
            ether = new Mesh { name = "Oath • procession" };
            ether.MarkDynamic();
            var mat = Dye(Resources.Load<Shader>("GameLab/Boss/BernHaunt"),"Oath • spectral fire");
            haze = Model("Vespers",ether,mat);
        }

        void VolumeAt(Vector3 centre, Vector3 extent, int kind, float variation, float power)
        {
            if (power<.002f) return;
            int idx=vertices.Count;
            for (int k=0;k<8;k++)
            {
                Vector3 v = new((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1);
                Vertex(centre+Vector3.Scale(v,extent),v,kind,new Color(extent.x,extent.y,variation,power));
            }
            foreach(int n in box) indices.Add(idx+n);
        }

        void Flare(Vector3 at, float radius, float aspect, Color shade, float power)
        {
            if (power<.005f || radius<.01f) return;
            int n=vertices.Count;
            shade.a=power;
            Vertex(at,new Vector3(-radius,-radius*aspect,0),3,shade);
            Vertex(at,new Vector3( radius,-radius*aspect,0),3,shade);
            Vertex(at,new Vector3( radius, radius*aspect,0),3,shade);
            Vertex(at,new Vector3(-radius, radius*aspect,0),3,shade);
            Face(n,n+1,n+2);
            Face(n,n+2,n+3);
        }

        // Curved paths lead from the four stations to the breastplate. Each full
        // revolution is delayed so that the light can be followed into the cuirass.
        void Invocation(float call, Vector4 allies, bool final, float t)
        {
            if (!final && call<=0) return;
            float v=final ? (t+2.81f)*.693f : (call-.205f)*2.25f;
            if (v<=0 || v>=1.5f) return;
            var altar=knight.fire.position;
            var right=doors.transform.right;
            for (int j=0;j<4;j++)
            {
                if (stations[j+1]==Vector3.zero || final && allies[j]<.5f) continue;
                float step=v-.059f*j;
                var from=final ? stations[j+1]+Vector3.up*.964f : altar;
                var dest=final ? Vector3.Lerp(altar,shrine,.735f*Rise(-2.04f,-1.4f,t)) :
                    stations[j+1]+Vector3.up*1.423f;
                int sign=j%2==0 ? 1 : -1;
                var drift=final ? right*(sign*(1.931f+j*.442f)) : side*(sign*1.7f);
                var pale=j switch { 1=>Dusk, 2=>Frost, 3=>new Color(.11f,2.17f,1.64f), _=>Soul };
                for (int i=0;i<3;i++)
                {
                    float age=step-.036f*i;
                    if (age<=0 || age>=1.31f) continue;
                    Vector3 Path(float u)
                    {
                        float a=u*7.74f+i*2.094f+time*1.011f;
                        Vector3 wave=(axis*Cos(a)+Vector3.up*Sin(a))*(.357f+.23f*i);
                        return Vector3.Lerp(from,dest,u)+ (wave+drift*(1-u)+
                            Vector3.up*((final?2.17f:2.254f)+.824f*Sin(a*.41f)))*Sin(u*PI);
                    }
                    Vector3 prev=Path(Clamp01(age));
                    float strength=Gate(0,.23f,.976f,1.285f,age);
                    if (i==0) Flare(prev,1.17f,1,pale,.66f*strength);
                    for (int k=1;k<=23;k++)
                    {
                        float f=k/23f;
                        float u=age-.416f*f;
                        if(u<0) break;
                        if(u>1) continue;
                        Vector3 next=Path(u);
                        var col=pale;
                        col.a=strength*(1-f)*(i==0 ? 1.384f : .57f);
                        Thread(prev,next,(i==0?.153f:.085f)*(.43f+.66f*(1-f)),col);
                        prev=next;
                    }
                }
            }
        }

        // A weakening arc follows an irregular path. Subdivision gives small
        // forks a much finer grain than the main discharge.
        void Arc(Vector3 a, Vector3 b, Vector3 x, Vector3 y, float bend, int key,
            float width, Color colour, int depth, bool fork)
        {
            if(depth<=0)
            {
                var n=Vector3.Cross(b-a,spectator.forward).normalized*width;
                var edge=(b-a)*.127f;
                Quad(a-n-edge,a+n-edge,b+n+edge,b-n+edge,8,colour);
                return;
            }
            var d=(x*(Seed(key+81)-.5f)+y*(Seed(key+117)-.5f))*bend;
            Vector3 mid=(a+b)*.5f+d;
            int next=unchecked(key*3+1);
            Arc(a,mid,x,y,bend*.548f,next,width,colour,depth-1,fork);
            Arc(mid,b,x,y,bend*.562f,next+1,width*.974f,colour,depth-1,fork);
            if(fork && depth>=3 && depth<=5 && Seed(key+716)>.754f)
            {
                var child=mid+(b-a)*(.468f+.813f*Seed(key+348))+d*1.027f;
                child+=x*(bend*(Seed(key+614)-.5f));
                colour.a*=.413f;
                Arc(mid,child,x,y,bend*.416f,next+2,width*.55f,colour,depth-1,false);
            }
        }

        void Sever(Vector3 a, Vector3 b, float bend, int key, float size, Color col)
        {
            var d=(b-a).normalized;
            var x=Vector3.Cross(d, Abs(d.y)>.8f?side:Vector3.up).normalized;
            var y=Vector3.Cross(d,x);
            int frame=FloorToInt(time*11.31f);
            int start=unchecked(frame*317+key*1543);
            col.a*=.471f+.625f*Seed(start+13);
            Arc(a,b,x,y,bend*.936f,start,size*1.349f,col,7,true);
        }

        void Haunt(Vector3 hero, float call, Vector4 allies, bool final, float t, bool blocked)
        {
            float fog=final ? Gate(-2.74f,-1.862f,.688f,1.502f,t) : 0;
            var gate=doors.transform;
            var right=gate.right;
            var away=gate.forward;
            var up=Vector3.up;
            var focus=hero+up*.563f;
            if (fog>.001f)
            {
                var high=gate.position+away*11.76f;
                for(int i=0;i<11;i++)
                {
                    float s=i%2==0?1:-1;
                    float k=i/2;
                    float q=Seed(i+613);
                    var top=up*(10.278f+3.628f*q+2.17f*Sin(2.52f*k+t*.408f));
                    var at=high+top+right*(s*(5.154f+4.17f*k+.329f*t))-away*(.112f*k);
                    float width=7.421f+2.19f*q;
                    VolumeAt(at,new Vector3(width,4.46f+2.11f*q,width),1,i*3.17f,fog*.95f);
                }
                for(int i=0;i<9;i++)
                {
                    var at=gate.position+right*((i-4)*3.916f) + up*(1.562f+1.26f*Seed(i+924));
                    at+=away*(4.619f+.84f*Sin(i*3.37f));
                    VolumeAt(at,new Vector3(4.943f,3.93f,4.943f),1,29.813f+i*.735f,.792f*fog);
                }
                var window=gate.position+up*8.775f - away*.946f;
                float dawn=Gate(-1.864f,-.633f,-.323f,.11f,t);
                Flare(window,7.976f,.967f,Dusk,dawn*.058f);
                Flare(window,12.62f,.196f,Frost,dawn*.034f);
            }
            if (final)
            {
                var handle=edge.position;
                float grip=Gate(-2.507f,-2.362f,-2.342f,-2.107f,t);
                Flare(handle,1.482f,.811f,Frost,grip*.617f);
                Flare(handle,4.29f,.054f,Dusk,grip*.611f);
                if (winged)
                {
                    float channel=Gate(-1.31f,-.57f,-.416f,-.153f,t);
                    for (int i=0;i<feathers.Length;i++)
                    {
                        int j=i%Primaries;
                        float w=Gate(-1.224f,-.825f,-.563f,-.286f,t+j*.012f);
                        float k=.5f+.5f*Sin(2.41f*i+t*14.47f);
                        Flare(feathers[i],.507f+1.151f*k,1,i%3==0 ? Soul : Dusk,w*.159f*k);
                    }
                    if (channel>.001f)
                    {
                        var point=Vector3.Lerp(bladeHilt,bladeTip,.926f);
                        Flare(point,3.67f,.97f,Soul,channel*.628f);
                        Flare(point,6.125f,.036f,Frost,channel*.537f);
                    }
                }
                if (t >= 0)
                {
                    float hit=Exp(-aftershock*19.33f)*(blocked?.43f:1);
                    Flare(focus,2.86f,.93f,Soul,.771f*hit);
                    Flare(focus,8.97f,.046f,Frost,hit*1.248f);
                    if (!blocked)
                    {
                        Turbulence(hero,aftershock);
                        SoulColumn(hero,aftershock);
                    }
                }
            }
            Escort(blocked);
            Invocation(call,allies,final,t);
            Flush(ether,haze);
            if (haze.enabled)
            {
                var window=gate.position+up*8.775f;
                ink.SetVector(Sanctuary,new Vector4(window.x,window.y,window.z,final?t:-5));
                ink.SetVector(Pulse,new Vector4(hero.x,hero.y,hero.z,aftershock));
                haze.SetPropertyBlock(ink);
            }
        }

        // A broken greatsword returns the guiding flame to its owner before
        // the spectre falls apart. Nothing is fired at the adventurer.
        void Released(float age)
        {
            float light=Gate(0,.076f,.128f,.467f,age);
            var target=foot-axis*2.097f+Vector3.up*2.653f;
            var white=new Color(.362f,1.728f,3.411f);
            Flare(splinter,2.36f,.897f,white,light*.823f);
            Flare(splinter,3.419f,.073f,Gleam,light*.78f);
            if(age<.39f)
            {
                var arc=white;
                arc.a=Gate(.016f,.071f,.15f,.377f,age);
                Sever(splinter,target,1.217f,345,.112f,arc);
            }
            float life=Gate(.111f,.231f,.329f,.812f,age);
            Flare(target,2.92f,1.374f,Soul,.714f*life);
            Flare(target,4.732f,.061f,Gleam,life);
            for(int j=0;j<67;j++)
            {
                float q=Seed(j+423),v=Seed(j+462);
                float t=age-.151f-.197f*q;
                if(t<=0 || t>.92f) continue;
                float shift=1-Exp(-3.193f*t);
                var outward=axis*Cos(j*2.4f)+side*Sin(j*2.4f);
                var p=target+outward*(shift*(1.42f+v*3.08f))+Vector3.up*((q-.5f)*2.79f+t*(1.62f+4.579f*v));
                float lit=Gate(0,.099f,.34f,.817f,t);
                Flare(p,.137f+.416f*q,1.447f,j%4==1?Gleam:Soul,lit*.746f);
            }
        }

        void Wreath(float t)
        {
            var right=doors.transform.right;
            var away=doors.transform.forward;
            float channel=Gate(-1.028f,-.651f,-.402f,-.157f,t);
            float ignite=Gate(-1.738f,-.853f,-.188f,.297f,t);
            if (ignite>0)
            {
                for (int i=0;i<217;i++)
                {
                    float r=Seed(i+73);
                    float p=Repeat(Seed(i+357)+time*(.34f+.459f*r),1);
                    float s=i%2==0 ? 1:-1;
                    var at=shrine+right*(s*(1.174f+11.16f*Seed(i+189)))+away*(Seed(i+605)*5.72f-3.74f);
                    at+=Vector3.up*(p*(12.66f+r*2.83f)-5.39f);
                    var velocity=Vector3.up*(.075f+.312f*r*r)+right*(.153f*Sin(i*3.37f+t*4));
                    var col=i%3==0 ? Frost : Dusk;
                    col.a=ignite*Sin(p*PI)*(.447f+.881f*r);
                    Streak(at,at+velocity,.017f+.026f*r,col);
                }
            }
            if (winged && channel>.002f)
            {
                for (int i=0;i<5;i++)
                {
                    float period=Repeat(Seed(i+317)+time*2.493f,1);
                    int idx=(i%2)*Primaries + (i*7+FloorToInt(time*3.31f))%10;
                    var p=feathers[idx];
                    var c=i%2==0?Frost:Dusk;
                    c.a=channel*Gate(.016f,.217f,.317f,.792f,period);
                    var to=Vector3.Lerp(bladeHilt,bladeTip,.397f+Seed(i+431)*.553f);
                    if (c.a>.01f) Sever(p,to,2.176f,i+13,.059f,c);
                }
            }
        }

        // The column lifts out of the fault, then thins into individual, rising strands.
        void SoulColumn(Vector3 hero, float age)
        {
            float burst=Gate(.016f,.143f,.435f,1.076f,age);
            if (burst<.002f) return;
            float height=1.779f+11.13f*Rise(.038f,.343f,age);
            float baseRadius=2.664f-.524f*Rise(.326f,.883f,age);
            var up=Vector3.up;
            var centre=hero+up*(height*.5f);
            VolumeAt(centre,new Vector3(baseRadius,height*.5f,baseRadius),4,0,burst);
            for(int i=0;i<5;i++)
            {
                float z=(i-2.868f)*1.83f;
                float lag=age-.123f-Abs(z)*.061f;
                float life=Gate(0,.157f,.274f,.745f,lag);
                if(life<.003f)continue;
                float h=(1.46f+1.557f*Seed(i+851))*Rise(0,.16f,lag);
                var at=hero+axis*z+side*(.41f*Sin(i*2.413f))+up*h;
                VolumeAt(at,new Vector3(1.344f,h,1.344f),4,i+.7f,life*.618f);
            }
            Flare(hero+up*.546f,5.38f,.638f,Dusk,burst*.398f);
        }

        // Vapour is lit from below the fracture. Pressure drives a pair of rolling
        // fronts out from the blade, then their inner edges fall towards the void.
        void Turbulence(Vector3 hero, float age)
        {
            for (int i=0;i<9;i++)
            {
                float z=(i-5.38f)*1.187f;
                float t=age-.034f-.024f*Abs(z);
                float q=Seed(492+i);
                float fade=Gate(0,.111f,.246f+.121f*q,.891f+.166f*q,t);
                if (fade<.003f) continue;
                float sign=i%2==0?1:-1;
                float drift=Sin(PI*Rise(.051f,1.131f,t));
                var at=hero+axis*z+side*(sign*(.19f+drift*.853f));
                float h=(i==5 ? 2.74f : 1.23f+.96f*q)*(.316f+.971f*Rise(.034f,.371f,t));
                at.y+=h*.582f;
                float r=(1.095f+.481f*q)*(.71f+.37f*drift);
                VolumeAt(at,new Vector3(r,h,r),2,7.612f*i,fade*.739f);
            }
        }
    }
}
