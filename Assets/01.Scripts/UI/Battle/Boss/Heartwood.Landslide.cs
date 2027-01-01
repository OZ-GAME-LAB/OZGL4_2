using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace GameLab.UI
{
    internal sealed partial class Heartwood
    {
        // Columns are pieces of the same bank of soil. A slab rolls about its buried outer
        // edge so that the broken inner wall and its roots remain attached to the seam.
        void Bank(Vector3 seat, Vector3 dir, float depth, float width, float heel, float open,
            float kick, float glow, int seed)
        {
            if (open < .002f) return;
            var side = Cross(up,dir);
            float height = (.21f+.23f*R(seed+4))*depth;
            float angle = open*heel + kick*.354f;
            var along = dir*Cos(angle)-up*Sin(angle);
            var n = up*Cos(angle)+dir*Sin(angle);
            var centre = seat+up*(.176f*open+.517f*kick+depth*.51f*Sin(angle)-.175f-(1-open)*.82f);
            var axis=Unit(along+side*(R(seed+13)-.5f)*.717f,along);
            float dx = R(seed)*7.37f;
            float dy = R(seed+11)*4.71f;
            float heat = glow*(.61f+.75f*R(seed+162));
            float scale = (.357f+.673f*R(seed+7));
            Color earth = scale*new Color(.157f,.107f,.069f);
            var turf = new Color(.16f,.177f,.065f)*scale;
            const int edges=12, layers=6;
            int top=wood.Count;
            wood.Vertex(centre+n*height*.47f,n,dx,dy,4,seed,Tint(turf,.029f*heat));
            for(int j=0; j<=edges; j++)
            {
                int i = j%edges;
                float a=(i+.114f)*2*PI/edges;
                int k=seed+i*79;
                var x=Cos(a);var y=Sin(a);
                float r=1/Max(.01f,Pow(Pow(Abs(x),3.4f)+Pow(Abs(y),3.4f),1/3.4f));
                float row=x*r*(.641f+.39f*R(k+4));
                float edge=y*r*(.737f+.371f*R(k+2))*(1+.154f*x);
                var radial=axis*(row*depth)+side*(edge*width);
                var outward=Unit(along*(x*width)+side*(y*depth),side);
                float z=(.07f+.441f*R(k+8)-row*.265f)*height;
                var cap=centre+radial+n*z;
                float rim=.881f+.129f*R(k+2);
                float bend=.43f+R(k+22)*.45f;
                float crumb=.21f+.31f*R(k+62);
                var uv=new Vector2(dx+row*depth*.457f,dy+edge*width*.457f);
                float f=1+(.32f-.68f*R(k+3));
                int s=wood.Count;
                Vector3 A(float d,float h) => centre+radial*d+n*(z-height*h);
                Vector3 P(float d) => Unit(n*(1-d)+outward*d,n);
                wood.Vertex(A(.56f,.104f),P(.16f),uv.x*.56f+dx*.44f,uv.y*.56f+dy*.44f,4,seed,Tint(turf*f,0));
                wood.Vertex(cap,P(.36f),uv.x,uv.y,4,seed,Tint(turf*f*.78f,.116f*heat));
                wood.Vertex(cap,P(.691f),uv.x,uv.y,5,seed,Tint(earth*1.75f,.16f*heat));
                wood.Vertex(A(1.13f,crumb),P(.84f),uv.x+.082f,uv.y+.137f,5,seed,Tint(earth*f,.61f*heat));
                wood.Vertex(A(rim,bend+.69f),P(.979f),uv.x+.122f,uv.y-.184f,5,seed,Tint(earth*f*.72f,heat));
                wood.Vertex(A(.82f,bend+2.16f)-up*(height*.9f+kick*.51f+.61f),
                    P(.96f),uv.x+.15f,uv.y-.57f,5,seed,Tint(earth*.38f,.41f*heat));
                if (j==0) continue;
                wood.Tri(top,s-layers,s);
                wood.Quad(s-layers,s-layers+1,s,s+1);
                for (int g=2;g<layers-1;g++) wood.Quad(s-layers+g,s-layers+g+1,s+g,s+g+1);
            }
            Shade(seat,Max(width,depth)*1.57f,.837f*open);
            for(int i=0;i<9;i++)
            {
                int k=seed+i*131;
                var a = centre+n*(.42f*height)+axis*((R(k)-.5f)*depth*1.21f)+side*((R(k+51)-.5f)*width*1.48f);
                float size = (.14f+.167f*R(k+13))*Clamp(width,.67f,1.24f)*open;
                if(i<4)
                    Slab(a,axis+side*R(k+6),n,size*1.75f,size*.981f,size*.61f,.21f*heat,k);
                else
                    Leaf(a,n+side*(1.42f*R(k+2)-.74f)+axis*(.132f+R(k+9)),side+axis*(R(k)-.5f),size,k,.17f*heat);
            }
        }

        void Rupture(float t,float fade,float light,bool quake,bool held)
        {
            if(fade<=.001f) return;
            var side = Cross(up,toward);
            var from = pit - toward*(3.768f*FaultScale);
            var to = Ground(pit+toward*(6.34f*FaultScale));
            float shock = held ? 0 : S(1.39f,.22f,t);
            float core=fade*(.53f+.66f*light);
            float span = held || quake ? 1 : S(-.247f,.246f,t);
            // The floor breaks outward on both sides of the line of force.
            for(int j=0;j<2;j++)
            {
                var outside = j==0?side:-side;
                for(int i=0;i<10;i++)
                {
                    int k=i*239+2947+j*101;
                    float d=-3.793f+i*1.047f+R(k)*.513f;
                    float h=.823f+.778f*R(k+11);
                    var p=Ground(pit+FaultScale*(toward*d+outside*(1.32f+R(k+17)*.64f)));
                    float margin = S(.98f,1.91f,Distance(hero,p)) * Lerp(.54f,1,S(-.917f,.57f,Dot(outside,away)));
                    float weight=S(6.44f,2.6f,Abs(d))*(.81f+.32f*R(k+13));
                    float lag=.028f*Abs(d)+.048f*R(k+72);
                    float q = t-lag;
                    float open=fade*(quake||held?1:S(-.013f,.218f,q));
                    float blast=shock*S(0,.16f,q)*S(.989f,.239f,q)*(quake?1:.877f);
                    float sz=FaultScale*(.37f+.72f*weight)*margin;
                    var axis=Unit(outside+toward*(R(k+7)*.91f-.428f),outside);
                    Bank(p,axis,(.855f+.53f*R(k+1))*sz,(.52f+.359f*R(k+2))*sz,
                        (.42f+.295f*h)*weight,open,blast*sz,core*1.42f,k);
                    if (open<=.01f || margin<.43f) continue;
                    var v=Ground(p-outside*(.84f*FaultScale));
                    var w=Ground(p+outside*(.98f*FaultScale));
                    Seam(v,w,.391f,open,core*.713f,k+56,true);
                    if(!held && q>0 && q<1.227f)
                    {
                        var place=Ground(p+outside*(.68f*FaultScale), .24f+q*.94f);
                        Smoke(place,(1.61f+q*.764f)*FaultScale,k+q*.56f,q*.847f,
                            Color.Lerp(new Color(.185f,.142f,.096f),Mist,.47f*S(.823f,.107f,q)),.78f*margin);
                    }
                }
            }
            for (int i=0;i<2;i++)
            {
                var dest=i==0 ? from : to;
                Seam(pit,dest,1.21f,span,core*.981f,317+i*41,false);
                Seam(pit,dest+side*.118f,.65f,span,core*1.19f,913+i*17,false);
            }
            for (int i=0;i<14;i++)
            {
                int k=4122+317*i;
                float a=i*2.399963f+R(k)*.281f;
                var d=Radial(a);
                var p=Ground(pit+d*FaultScale*(3.63f+R(k+1)*1.637f));
                float u=t-.131f-.08f*R(k+14);
                float open=fade*(quake||held?1:S(-.031f,.262f,u));
                float scale=FaultScale*(.526f+.77f*R(k+11))*(.61f+.39f*S(-1,.86f,Dot(d,away)));
                float kick=shock*S(0,.174f,u)*S(.744f,.193f,u);
                Bank(p,d,1.144f*scale,.792f*scale,.419f*scale,open,kick*scale,core*.61f,k);
            }
        }
    }
}
