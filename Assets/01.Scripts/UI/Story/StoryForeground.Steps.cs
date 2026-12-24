using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 시선, 디딘 발, 끌려가는 쇠사슬이 같은 돌바닥을 기준으로 움직인다.
    // 첫걸음은 팔이 꺾인 뒤에 나온다. 그다음 걸음은 당기자마자 내딛는다.
    internal readonly struct HuntStride
    {
        readonly Vector3 eye;
        readonly float ca,sa,cq,sq;
        internal readonly float step,lift,pull,drop;
        internal readonly bool left;

        internal HuntStride(bool next,float t)
        {
            left=next;
            float heel=next?.732f:.833f;
            step=HuntShot.Up(t,next?.184f:.412f,heel);
            lift=Sin(PI*step);
            pull=HuntShot.Up(t,.05f,.248f)*(1-HuntShot.Up(t,next?.226f:.515f,heel));
            drop=HuntShot.Hit(t,heel+.063f,.103f);
            float sway=HuntShot.Up(t,heel-.32f,heel+.53f);
            float ahead=HuntShot.Up(t,heel-.376f,heel+.458f);
            float kick=Sin((t-heel)*23)*HuntShot.Hit(t,heel,.218f);
            float x=next?.039f-.075f*sway+.017f*lift:.039f*sway-.03f*pull-.025f*lift;
            float y=1.22f+.024f*lift-.065f*drop-.019f*kick-(next?.026f:.061f)*pull;
            float z=(next?.177f+.31f*ahead:.177f*ahead)-.022f*pull;
            eye=new Vector3(x,y,z);
            float pitch=Deg2Rad*(7.7f-2.3f*drop+2.19f*lift+(next?.82f:2.47f)*pull+.72f*kick);
            float roll=Deg2Rad*((next?1.53f-3.1f*sway:1.53f*sway)-pull*(next?2.4f:5.61f)+kick*1.3f);
            ca=Cos(pitch);sa=Sin(pitch);
            cq=Cos(roll);sq=Sin(roll);
        }

        internal Vector3 Canvas(float x,float y,float z)
        {
            float h=eye.y-y,along=z-eye.z;
            float focal=1644/Max(.217f,h*ca+along*sa);
            float lateral=(x-eye.x)*focal,forward=(along*ca-h*sa)*focal;
            return new Vector3(lateral*cq-forward*sq,forward*cq+lateral*sq,0);
        }

        internal Vector2 Pixel(float x,float y,float z)
        {
            Vector3 p=Canvas(x,y,z);
            return new Vector2(960+p.x,540-p.y);
        }
    }

    public sealed partial class StoryForeground
    {
        static void StitchGrid(VertexHelper v,int columns)
        {
            int k=v.currentVertCount-1;
            v.AddTriangle(k-columns-2,k-1,k);v.AddTriangle(k-columns-2,k,k-columns-1);
        }

        static void Stagger(VertexHelper v,float t,bool left,bool ground)
        {
            var stride=new HuntStride(left,t);
            if(ground){
                const int nx=20,ny=22;
                for(int j=0;j<=ny;j++)for(int i=0;i<=nx;i++){
                    float u=i/(float)nx,d=j/(float)ny;
                    Vector3 pos=stride.Canvas((u-.5f)*3.12f,0,.296f+(.5f-d)*1.755f);
                    float dim=1-.43f*Ease(-pos.y,115,560);
                    v.AddVert(pos,new Color(.93f*dim,.88f*dim,.9f*dim),new Vector2(u,1-d));
                    if(i>0 && j>0)StitchGrid(v,nx);
                }
                return;
            }
            Boot(v,stride,-1,true);Boot(v,stride,1,true);
            Boot(v,stride,left?1:-1,false);
            Boot(v,stride,left?-1:1,false);
        }

        static void Boot(VertexHelper v,HuntStride stride,int side,bool shadow)
        {
            const int nx=8,ny=26;
            bool right=side==1,moving=right!=stride.left;
            float lift=moving?stride.lift:0;
            float progress=right?(stride.left?1:stride.step):(stride.left?stride.step:0);
            float heel=-.118f+(right?.338f:.615f)*progress;
            float x0=side*(.153f+.019f*lift-.033f*progress);
            float yaw=Deg2Rad*side*(9.8f-4.6f*progress+3.1f*lift);
            float c=Cos(yaw),s=Sin(yaw);
            // 발볼에서 발목으로 높이를 올리고 바짓단을 시점 아래로 돌린다.
            for(int j=0;j<=ny;j++){
                float d=j/(float)ny;
                float leg=Max(0,d-.419f);
                float along=(.437f-d)*.757f+.101f*leg;
                float toe=Ease(d,.115f,.445f);
                float raised=lift*(stride.left?.103f:.078f)*(.63f+toe*.73f);
                float high=.059f+.079f*toe+leg*.917f+raised;
                float z=heel+along*c;
                for(int i=0;i<=nx;i++){
                    float u=i/(float)nx;
                    float across=(u-(right?.49f:.51f))*.421f;
                    float x=x0+s*along+c*across;
                    Vector3 pos=stride.Canvas(x+(shadow?.012f+.41f*raised:0),shadow?0:high,
                        z-s*across-(shadow?.02f+.43f*raised:0));
                    float dim=(1-.44f*Ease(-pos.y,143,575))*(.94f+.06f*lift);
                    var shade=shadow?new Color(.028f,.016f,.05f,.79f-.46f*lift):new Color(dim,dim,.99f*dim);
                    v.AddVert(pos,shade,new Vector2(right?u:1-u,1-d));
                    if(i>0 && j>0)StitchGrid(v,nx);
                }
            }
        }
    }
}
