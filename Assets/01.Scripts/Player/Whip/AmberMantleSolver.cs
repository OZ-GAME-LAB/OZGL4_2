using System;
using System.IO;
using System.Text;
using V = System.Numerics.Vector3;

namespace GameLab.P09Drape
{
    // Coordinates are metres in the garment's source space. Pins are refreshed once
    // per animation sample. Sampling it from another camera never advances time.
    internal sealed class AmberMantleSolver
    {
        internal struct Frame {
            public V X,Y,Z,T;
            public V Apply(V p) => T+p.X*X+p.Y*Y+p.Z*Z;
        }
        struct Warp {
            public V p;
            public float w0,w1,w2,w3,w4,w5;
            public V Place(Frame[] f,V r) {
                V a=V.Zero;
                if(w0>0) a+=w0*f[0].Apply(r);
                if(w1>0) a+=w1*f[1].Apply(r);
                if(w2>0) a+=w2*f[2].Apply(r);
                if(w3>0) a+=w3*f[3].Apply(r);
                if(w4>0) a+=w4*f[4].Apply(r);
                if(w5>0) a+=w5*f[5].Apply(r);
                return a;
            }
        }
        struct Vertex {
            internal Warp bind;
            internal V drop,ripple,lift,turn;
            internal float h,across,v;
            internal int knot;
        }
        struct Constraint {
            public int a,b;
            public float fraction,strength,rest,wanted;
        }
        internal readonly Frame[] frames;
        internal readonly string[] names;
        internal readonly float[][] inverse;
        internal readonly int[] indices,original;
        internal readonly float[] uv;
        internal readonly V[] cloth;
        readonly V[] joints;
        readonly Vertex[] source;
        const int Rows=13,Cols=3,Count=Rows*Cols;
        readonly Warp[] bind=new Warp[Count];
        readonly V[] guide=new V[Count],last=new V[Count],next=new V[Count],back=new V[Count],outward=new V[Count];
        readonly V[] pos=new V[Count],before=new V[Count],speed=new V[Count],offset=new V[Count];
        readonly float[] mobility=new float[Count],fall=new float[Count];
        readonly Constraint[] links=new Constraint[256];
        int linkCount;
        bool seeded;
        internal float Trail { get; private set; }
        internal float Flutter { get; private set; }
        internal float Fastest { get; private set; }
        internal float Stretch { get; private set; }
        internal float GuideRise { get; private set; }

        internal AmberMantleSolver(byte[] bytes)
        {
            using var stream=new MemoryStream(bytes,false);
            using var r=new BinaryReader(stream);
            int Int()=>r.ReadInt32();
            float F()=>r.ReadSingle();
            V Point()=>new V(F(),F(),F());
            Warp Weight()=>new Warp{p=Point(),w0=F(),w1=F(),w2=F(),w3=F(),w4=F(),w5=F()};
            int version=Int(),boneCount=Int(),n=Int(),m=Int(),tri=Int(),segments=Int();
            if(version!=174501||boneCount!=20||n!=311||m<311||m>550||tri!=1662||segments!=Rows-1)
                throw new InvalidDataException("P09 mantle stream");
            frames=new Frame[boneCount];names=new string[boneCount];inverse=new float[boneCount][];
            joints=new V[boneCount];
            for(int i=0;i<boneCount;i++){
                var length=Int();if(length<1||length>63)throw new InvalidDataException("Joint name");
                names[i]=Encoding.ASCII.GetString(r.ReadBytes(length));inverse[i]=new float[16];
                for(int j=0;j<16;j++) inverse[i][j]=F();
                joints[i]=Point();
            }
            source=new Vertex[n];cloth=new V[n];
            for(int i=0;i<n;i++){
                ref var a=ref source[i];a.bind=Weight();
                a.h=Sat(F());a.across=F();a.drop=Point();a.ripple=Point();a.lift=Point();a.turn=Point();
                float raw=a.h*(Rows-1);
                a.knot=Math.Min((int)raw,Rows-2);a.v=raw-a.knot;
            }
            for(int i=0;i<Count;i++){
                bind[i]=Weight();
                float h=(float)(i/3)/(Rows-1);
                mobility[i]=Ease(.008f,.34f,h)*(.4f+.6f*h);
                fall[i]=Ease(.024f,1.04f,h);
                if(i>=Cols)Link(i-Cols,i,.91f);
                if(i%Cols>0){
                    Link(i-1,i,.8f);
                    if(i>=Cols){Link(i-Cols-1,i,.42f);Link(i-Cols,i-1,.42f);}
                }
                if(i%Cols==2)Link(i-2,i,.67f);
                if(i>=Cols*2)Link(i-Cols*2,i,.36f);
            }
            original=new int[m];uv=new float[2*m];indices=new int[tri];
            for(int i=0;i<m;i++){
                original[i]=Int();uv[2*i]=F();uv[2*i+1]=F();
                if(original[i]<0||original[i]>=n)throw new InvalidDataException("Seam");
            }
            for(int i=0;i<tri;i++) {
                indices[i]=Int();if(indices[i]<0||indices[i]>=m)throw new InvalidDataException("Triangle");
            }
            if(stream.Position!=stream.Length)throw new InvalidDataException("Trailing data");
            SeamData();
        }

        // A10 is a folded shell with a sewn hem. Preserve edge lengths on the render
        // mesh as well as the low-resolution moving guides, including duplicated UVs.
        struct Seam {internal int a,b; internal float rest,alpha;}
        Seam[] seams;
        int seamCount;
        void SeamData(){
            seams=new Seam[indices.Length+source.Length*3];
            var keys=new System.Collections.Generic.HashSet<int>();
            void Join(int a,int b){
                if(a==b||!keys.Add(Math.Min(a,b)*source.Length+Math.Max(a,b)))return;
                float wa=Ease(.016f,.155f,source[a].h),wb=Ease(.016f,.155f,source[b].h);
                if(wa+wb<.00002f)return;
                seams[seamCount++]=new Seam {a=a,b=b,alpha=wa/(wa+wb),rest=V.Distance(source[a].bind.p,source[b].bind.p)};
            }
            for(int i=0;i<indices.Length;i+=3){
                int a=original[indices[i]],b=original[indices[i+1]],c=original[indices[i+2]];
                Join(a,b);Join(b,c);Join(c,a);
            }
            for(int i=0;i<source.Length;i++)for(int j=i+1;j<source.Length;j++)
                if(V.DistanceSquared(source[i].bind.p,source[j].bind.p)<.00001225f)Join(i,j);
        }
        void Sew(){
            for(int pass=0;pass<13;pass++)for(int j=0;j<seamCount;j++){
                ref Seam s=ref seams[(pass&1)==0?j:seamCount-1-j];
                V d=cloth[s.b]-cloth[s.a];
                float d2=d.LengthSquared();
                float max=s.rest*1.059f+.00009f,min=s.rest*.922f;
                if(d2<=max*max&&d2>=min*min)continue;
                float len=d2>max*max?max:min;
                V force=d*((1f-len*Inv(d2))*.838f);
                cloth[s.a]+=force*s.alpha;
                cloth[s.b]-=force*(1f-s.alpha);
            }
        }
        static float Clamp(float v,float lo,float hi)=>v<lo?lo:v>hi?hi:v;
        static float Sat(float v)=>Clamp(v,0,1);
        static float Ease(float a,float b,float x){float t=Sat((x-a)/(b-a));return t*t*(3f-2f*t);}
        static float Inv(float v)=>1f/(float)Math.Sqrt(Math.Max(1e-16f,v));
        static V Limit(V p,float r){float q=p.LengthSquared();return q<=r*r?p:p*(r*Inv(q));}
        static V Unit(V p){return p*Inv(p.LengthSquared());}
        static float Dot(V a,V b)=>V.Dot(a,b);
        V Joint(int i)=>frames[i].Apply(joints[i]);

        void Link(int a,int b,float k) {
            float sum=mobility[a]+mobility[b];
            if(sum<.00001f)return;
            links[linkCount++]=new Constraint {a=a,b=b,fraction=mobility[a]/sum,strength=k,rest=V.Distance(bind[a].p,bind[b].p)};
        }
        void Satisfy(int i) {
            ref var c=ref links[i];
            V delta=pos[c.b]-pos[c.a];
            V push=delta*((1-c.wanted*Inv(delta.LengthSquared()))*c.strength);
            pos[c.a]+=c.fraction*push; pos[c.b]-=(1-c.fraction)*push;
        }
        // Use the back-facing tangent plane as the inside surface. It moves with
        // the thorax and pelvis separately so the hem can slide across the hip.
        void Confine(int i) {
            V n=back[i],q=pos[i]-guide[i];
            float h=fall[i],d=Dot(q,n);
            q-=n*d;
            float radial=.0015f+.124f*h;
            q=Limit(q,radial);
            float low=-.002f-.004f*h;
            pos[i]=guide[i]+q+Clamp(d,low,.003f+.183f*h)*n;
        }
        static V Closest(V p,V a,V b){
            V v=b-a;
            return a+v*Sat(Dot(p-a,v)/Math.Max(v.LengthSquared(),.000001f));
        }
        static V Outside(V p,V a,V b,float radius,V side) {
            V q=Closest(p,a,b),d=p-q;
            if(d.LengthSquared()>=radius*radius)return p;
            if(d.LengthSquared()<.00000001f)return q+radius*side;
            return q+radius*Unit(d);
        }
        V shoulder,elbow,palm,leg,knee;
        float openGuard,facing;
        V Safety(V p,V n,float h,bool pins=false) {
            if(h<.012f)return p;
            Frame r=frames[0];
            var up=Ease(.001f,.036f,h)*Ease(.265f,.125f,h);
            if(pins)p+=up*openGuard*(r.Z*.042f+r.Y*.013f);
            if(h<.053f)return p;
            V a=Outside(p,shoulder,elbow,.061f,n);
            if(facing>.001f&&h>.086f){
                // When the elbow is near the ribs, support the lining on the sleeve
                // on its rear side rather than pushing it between arm and waist.
                V axis=elbow-shoulder;
                float z=Dot(axis,r.Z);
                float along=Sat(Dot(a-shoulder,r.Z)/Math.Min(z,-.060f));
                V d=a-V.Lerp(shoulder,elbow,along);
                float x=Dot(d,r.X),y=Dot(d,r.Y),v=Dot(d,r.Z);
                float cover=Ease(.115f,.043f,(float)Math.Sqrt(x*x+v*v));
                float depth=Clamp(.086f-y,0,.071f)*facing*cover*Ease(.08f,.21f,h);
                a+=depth*r.Y;
            }
            a=Outside(a,elbow,palm,.054f,n);
            if(h>.43f) a=Outside(a,leg,knee,.089f,n);
            return a;
        }
        void Prepare() {
            shoulder=Joint(6);elbow=Joint(7);palm=Joint(8);leg=Joint(9);knee=Joint(10);
            var upper=frames[0];V e=elbow-upper.T,p=palm-upper.T;
            float reach=Math.Max(Ease(.112f,.199f,Dot(e,upper.Y)),.72f*Ease(.172f,.291f,Dot(p,upper.Y)));
            float side=Ease(.151f,.273f,Dot(e,upper.X))*Ease(-.05f,.16f,Dot(e,upper.Y));
            GuideRise=reach;
            facing=Ease(1.208f,1.132f,Dot(e,upper.Z))*Ease(.211f,.17f,Dot(e,upper.Y))*Ease(.074f,-.328f,Dot(frames[3].Y,upper.Z));
            openGuard=Math.Max(reach,.675f*side);
            for(int row=0;row<Rows;row++) {
                float t=(float)row/(Rows-1);
                V n=Unit(V.Lerp(frames[0].Y,frames[3].Y,Ease(.19f,.87f,t)));
                V x=Unit(V.Lerp(frames[0].X,frames[3].X,Ease(.19f,.87f,t)));
                // Move toward the spine when the elbow sweeps behind the shoulder.
                float high=Ease(.026f,-.101f,Dot(e,upper.Y))*Ease(1.092f,1.241f,Dot(e,upper.Z));
                float raised=Math.Max(reach,.57f*side);
                V release=Ease(.015f,.288f,t)*(reach*(n*.037f-x*.041f+upper.Z*.029f)+side*n*.02f);
                release+=raised*Ease(0f,.28f,t)*Ease(.72f,.16f,t)*(upper.Z*.103f+upper.Y*.048f);
                float fold=facing*Ease(.027f,.111f,Dot(e,upper.Y))*Ease(.246f,.161f,Dot(e,upper.X));
                release+=fold*Ease(.06f,.27f,t)*Ease(.835f,.56f,t)*(upper.Y*.028f-upper.X*.062f);
                float dip=Ease(.171f,.125f,Dot(e,upper.X))*Ease(.14f,.198f,Dot(e,upper.Y));
                release+=dip*Ease(.08f,.26f,t)*Ease(.8f,.28f,t)*(-.038f*x-.031f*n);
                float free=Ease(.18f,.258f,Dot(e,upper.X))*Ease(.523f,.22f,Dot(frames[3].Y,upper.X));
                release+=high*Ease(.168f,.814f,t)*(-frames[3].X*(.139f-.057f*free)
                    +frames[3].Y*.074f+frames[3].Z*(.046f-.021f*free));
                for(int j=0;j<3;j++){
                    int i=row*3+j;
                    V g=bind[i].Place(frames,bind[i].p)+release;
                    next[i]=Safety(g,n,t);
                    back[i]=n;outward[i]=x;
                }
            }
        }
        internal void Reset(){seeded=false;}
        // Inertial carry of the root is intentionally limited for dashes. Distances
        // are solved in metres, independently of the character's in-game size.
        internal void Step(float seconds,float drop,float ripple,float lift,float turn,float floor)
        {
            Prepare();
            if(!seeded||seconds>.108f||V.DistanceSquared(next[1],last[1])>1.44f){
                for(int i=0;i<Count;i++){last[i]=pos[i]=next[i];speed[i]=V.Zero;}
                seeded=true;
            }
            float dt=Clamp(seconds,0f,.0666667f);
            int sub=Math.Max(1,Math.Min(8,(int)Math.Ceiling(dt*120f-.0001f)));
            float delta=dt/sub;
            float gravity=-9.81f;
            Fastest=0;Stretch=0;
            if(delta>.000001f)for(int f=1;f<=sub;f++){
                for(int i=0;i<Count;i++) {
                    V move=(next[i]-last[i])*(1f/sub);float h=fall[i];
                    guide[i]=last[i]+f*move;
                    if(i<3){before[i]=pos[i]=guide[i];continue;}
                    V inertial=Limit(move,.042f)*(.045f+.35f*h);
                    before[i]=pos[i]+move-inertial;
                    float spring=520f-371f*h;
                    V pull=(guide[i]-before[i])*spring+new V(0f,0f,gravity*(.16f+.84f*h));
                    float air=1f/(1f+delta*(20.4f-9.9f*h));
                    pos[i]=before[i]+(speed[i]+pull*delta)*(delta*air);
                }
                for(int i=0;i<linkCount;i++) {
                    ref var c=ref links[i];
                    float d=V.Distance(guide[c.a],guide[c.b]);
                    c.wanted=.28f*d+.72f*Clamp(d,c.rest*.9f,c.rest*1.09f);
                }
                for(int pass=0;pass<5;pass++){
                    if((pass&1)==0)for(int i=0;i<linkCount;i++)Satisfy(i);
                    else for(int i=linkCount-1;i>=0;i--)Satisfy(i);
                    for(int i=3;i<Count;i++)Confine(i);
                }
                for(int i=3;i<Count;i++){
                    float h=(float)(i/3)/(Rows-1);
                    V v=Safety(pos[i],back[i],h);
                    pos[i]=new V(v.X,v.Y,Math.Max(v.Z,floor+.008f));
                    speed[i]=Limit((pos[i]-before[i])/delta,3.2f);
                    Fastest=Math.Max(Fastest,speed[i].LengthSquared());
                }
            }
            for(int i=0;i<Count;i++) {
                last[i]=next[i];
                offset[i]=pos[i]-bind[i].Place(frames,bind[i].p);
                if(i>2)Stretch=Math.Max(Stretch,V.Distance(pos[i],pos[i-3])/Math.Max(.016f,V.Distance(next[i],next[i-3])));
            }
            Fastest=(float)Math.Sqrt(Fastest);
            Trail=Dot(pos[Count-2]-next[Count-2],back[Count-2]);
            Flutter=Dot(pos[Count-2]-next[Count-2],outward[Count-2]);
            for(int j=0;j<source.Length;j++){
                ref var a=ref source[j];
                int row=a.knot,i=row*3;
                V rest=a.bind.p+drop*a.drop+ripple*a.ripple+lift*a.lift+turn*a.turn;
                V q=a.bind.Place(frames,rest);
                V v=V.Lerp(Row(i,a.across),Row(i+3,a.across),a.v);
                V r=q+v*Ease(.016f,.077f,a.h);
                r=Safety(r,back[i],a.h,true);
                cloth[j]=new V(r.X,r.Y,Math.Max(r.Z,floor+.004f));
            }
            Sew();
            for(int i=0;i<source.Length;i++){
                ref var a=ref source[i];
                var up=Ease(0f,.014f,a.h)*Ease(.35f,.183f,a.h);
                cloth[i]+=up*openGuard*(frames[0].Z*.034f+frames[0].Y*.016f);
                if(a.h>.46f) {
                    Frame hip=frames[3];
                    V at=cloth[i]-hip.T;
                    float cx=Dot(at,hip.X),cy=Dot(at,hip.Y),cz=Dot(at,hip.Z);
                    float width=Math.Abs(cx-.06f);
                    float pocket=.146f-.066f*Ease(.007f,.137f,width);
                    float f=Ease(.766f,.883f,cz)*Ease(1.065f,.907f,cz)*Ease(.196f,.098f,width);
                    cloth[i]+=hip.Y*(Math.Max(0f,pocket-cy)*f);
                }
            }
        }
        V Row(int i,float u) {
            return offset[i+1]+(u>=0?offset[i+2]-offset[i+1]:offset[i+1]-offset[i])*u;
        }
    }
}
