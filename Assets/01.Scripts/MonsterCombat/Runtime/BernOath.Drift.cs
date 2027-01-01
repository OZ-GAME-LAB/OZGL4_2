using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    internal sealed partial class BernOath
    {
        readonly Vector3[] shed = new Vector3[Primaries*2];
        bool shedding;

        // Bent, folded shells with a changing roll. Keep the broad faces in world
        // space, so they turn edge-on and pass behind the hero and the broken floor.
        void Quill(Vector3 p, Vector3 axisAlong, Vector3 span, float length,
            float curl, float phase, float seed, float life, float heat)
        {
            const int steps=7;
            var fold=Vector3.Cross(axisAlong,span).normalized;
            float face=.136f+.864f*Abs(Vector3.Dot(fold,spectator.forward));
            var colour=new Color(seed,face,heat,life);
            float breadth=length*(.143f+.079f*seed);
            for(int k=0;k<=steps;k++)
            {
                float u=k/(float)steps;
                float f=u-.469f;
                float width=breadth*Pow(Max(.0001f,Sin(u*PI)),.731f)*(1.211f-.426f*u);
                float twist=Sin(phase+2.587f*u)*.482f;
                var across=span*Cos(twist)+fold*Sin(twist);
                var centre=p+axisAlong*(length*f)+span*(curl*length*f*f);
                centre+=fold*(length*(.119f*Sin(4.22f*u+phase)+.242f*f*f));
                int m=vertices.Count;
                Vertex(centre-across*width,new Vector3(-1,u,0),16,colour);
                Vertex(centre+fold*(width*.359f),new Vector3(0,u,0),16,colour);
                Vertex(centre+across*(width*.853f),new Vector3(1,u,0),16,colour);
                if(k==0) continue;
                Face(m-3,m-2,m); Face(m,m-2,m+1);
                Face(m-2,m-1,m+1); Face(m+1,m-1,m+2);
            }
        }

        void Drift(Vector3 hero,float age)
        {
            if(!shedding)
            {
                // The wing mesh goes dark during the hit. Preserve its tips once,
                // without pinning detached feathers to the recovering skeleton.
                if(winged) System.Array.Copy(feathers,shed,shed.Length);
                shedding=true;
            }
            if(age<.083f || age>3.513f) return;
            var up=Vector3.up;
            for(int i=0;i<87;i++)
            {
                bool fromWing=i<19;
                float r=Seed(i+711), q=Seed(i+918), v=Seed(i+745), k=Seed(i+703);
                float start=fromWing?.083f+.181f*r:.126f+.529f*v+(i>62?.929f:0);
                float t=age-start;
                float lifetime=fromWing?1.671f+.979f*q:1.158f+.696f*q;
                float f=t/lifetime;
                if(f<=0 || f>=1) continue;
                float swell=Gate(.013f,.192f,.664f,1,f);
                float sign=i%2==0?1:-1;
                float phase=i*2.39996f;
                float drift=1-Exp(-4.683f*f);
                float a=phase+sign*(f*(.671f+1.217f*r)+.167f*Sin(t*4.716f+phase));
                var radial=side*Cos(a)+axis*Sin(a);
                var tangent=Vector3.Cross(up,radial);
                float gust=Sin(phase+t*(3.813f+v*4.451f));
                Vector3 p;
                if(fromWing)
                {
                    var birth=shed[(i*7)%shed.Length];
                    if(birth==Vector3.zero)continue;
                    var destination=hero+radial*(2.324f+4.196f*v)+axis*(1.867f-5.686f*r);
                    p=Vector3.Lerp(birth,destination,1-Pow(1-f,1.443f));
                    float h=Lerp(birth.y,hero.y+.257f,f*(.879f+.121f*f));
                    p.y=h+Sin(PI*f)*(.891f*gust+.543f);
                    p+=tangent*(gust*.611f);
                }
                else
                {
                    float z=(r-.726f)*9.32f;
                    float power=i>62?.618f:1;
                    float distance=(1.263f+v*5.736f)*power*drift;
                    p=hero+axis*z+radial*(.218f+distance)+tangent*(.327f*gust);
                    float lift=(1-Exp(-7.63f*f))*(1-f);
                    p.y+=.224f+lift*((2.624f+5.516f*k)*power+.683f*gust);
                }
                float pitch=.167f+.696f*Sin(phase+t*(3.116f+v*2.826f));
                var longAxis=(tangent+up*pitch+radial*(gust*.671f)).normalized;
                var right=Vector3.Cross(up,longAxis).normalized;
                var roll=Quaternion.AngleAxis(phase*57.296f+sign*(157*t+63*gust),longAxis);
                float length=(fromWing?.67f+.591f*v:.218f+.48f*q)*(1-.337f*f*f);
                float spark=Gate(0,.076f,.313f,.746f,f);
                Quill(p,longAxis,roll*right,length,sign*(.317f+.279f*q),phase+5.14f*t,k,
                    swell*(fromWing?.894f:.853f),spark*(.183f+.581f*r));
            }

            // Fine embers rise with the returning draught after the large fragments fall.
            for(int i=0;i<159;i++)
            {
                float u=Seed(2317+i), q=Seed(i+2549), w=Seed(i+2071);
                float elapsed=age-.197f-q*1.711f;
                float f=elapsed/(.693f+.93f*w);
                if(f<=0 || f>=1)continue;
                float a=i*2.39996f+f*(1.046f+.629f*u);
                var d=side*Sin(a)+axis*Cos(a);
                var swirl=Vector3.Cross(d,up);
                float r=(1.274f+5.18f*u)*(.39f+.627f*f);
                var p=hero+d*r+axis*((w-.58f)*6.186f);
                p.y+=.083f+f*(1.27f+3.698f*q)+Sin(4.726f*f+a)*.271f;
                float light=Gate(0,.188f,.572f,1,f);
                var c=i%2==0?Soul:Dusk;
                c.a=light*(.31f+.623f*w);
                Streak(p,p+(swirl*r+up*(1+q))*(.012f+.044f*u),.017f+.026f*w,c);
            }
        }
    }
}
