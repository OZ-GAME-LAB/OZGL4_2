using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossParticles
    {
        // 첫 전투 구도를 기준으로 성벽, 제단 양쪽, 무너진 돌무더기에 열원을 놓는다.
        // 전투 중 카메라가 변해도 균열은 처음 조사한 지점에서 움직이지 않는다.
        static readonly Vector3[] bonfires =
        {
            new(-6.46f,6.19f,1.13f),new(-5.42f,6.25f,.46f),
            new(-1.91f,6.27f,2.18f), new(-.96f,6.19f,.81f), new(-.28f,6.34f,.45f),
            new(1.15f,7.97f,.82f), new(5.67f,7.36f,1.34f),new(7.84f,6.72f,.54f),
            new(9.63f,2.64f,1.49f), new(9.68f,1.79f,.52f),
            new(7.21f,-2.84f,.84f), new(5.19f,-5.84f,.64f), new(3.46f,-7.14f,1.28f),
            new(-8.06f,1.98f,.6f),new(-6.62f,-1.3f,.34f),new(-.56f,-6.04f,.41f)
        };
        // x,z of the start and end of the main faults. The central space belongs to the combatants.
        static readonly Vector4[] cracks =
        {
            new(-1.57f,6.44f,-.33f,2.93f), new(-1.6f,6.14f,-5.86f,4.18f),
            new(-6.46f,6.19f,-7.44f,1.96f),new(-7.84f,2.41f,-4.76f,1.01f),
            new(-8.48f,-.58f,-5.74f,-2.06f),new(-6.58f,-1.51f,-1.2f,-.6f),
            new(-.28f,-7.59f,-1.77f,-4.6f),new(3.36f,-7.46f,1.16f,-3.05f),
            new(4.03f,-6.94f,5.7f,-3.01f),new(6.86f,-3.07f,4.07f,-1.33f),
            new(8.67f,-2.71f,10.08f,2.43f),new(9.59f,2.72f,5.35f,.76f),
            new(9.39f,3.31f,7.43f,5.58f),new(6.4f,7.67f,5.43f,4.87f),
            new(3.19f,3.21f,.48f,3.7f),new(3.34f,2.34f,1.36f,.27f),
            new(3.75f,2.81f,6.41f,2.33f)
        };
        const int FaultSteps=13;
        struct Split
        {
            internal Vector3 at, edge, twig;
            internal float distance;
        }
        Split[,] faultline;
        Vector3[] sources;
        void MeasureRuin()
        {
            sources=new Vector3[bonfires.Length];
            for(int i=0;i<sources.Length;i++) sources[i]=Bed(bonfires[i].x,bonfires[i].y);
            faultline=new Split[cracks.Length,FaultSteps+1];
            for(int i=0;i<cracks.Length;i++)
            {
                var line=cracks[i];
                float k=81.461f+37.831f*i;
                float width=i>=14?.32f:(.39f+.37f*Rand(k+7));
                var delta=new Vector2(line.z-line.x,line.w-line.y).normalized;
                float len=0;
                for(int j=0;j<=FaultSteps;j++)
                {
                    float s=k+6.67f*j;
                    float t=j/(float)FaultSteps;
                    float scale=Sin(PI*t);
                    float offset=(.33f*Sin(5.1f*t+k)+.13f*Sin(13.2f*t+k)+.37f*(Rand(s)-.5f))*scale;
                    Vector3 at=Bed(Lerp(line.x,line.z,t)+delta.y*offset,Lerp(line.y,line.w,t)-delta.x*offset);
                    if(j>0)len+=(at-faultline[i,j-1].at).magnitude;
                    var across=rightBank*delta.y-farBank*delta.x;
                    var side=across*width*(.33f+.77f*(1-t))*(.67f+.62f*Rand(s+1));
                    var fork=at+across*((j%2==0?1:-1)*(.53f+.69f*Rand(s+2)))+(rightBank*delta.x+farBank*delta.y)*.68f;
                    fork.y=Ground(fork)+.068f;
                    faultline[i,j]=new Split{at=at,edge=side,twig=fork,distance=len};
                }
                for(int j=1;j<FaultSteps;j++)
                {
                    var stream=faultline[i,j+1].at-faultline[i,j-1].at;
                    var norm=Vector3.Cross(Vector3.up,stream).normalized;
                    var across=faultline[i,j].edge;
                    faultline[i,j].edge=Vector3.Lerp(across,norm*across.magnitude*Mathf.Sign(Vector3.Dot(norm,across)),.54f);
                }
            }
        }
        void Quartz(Vector3 a,Vector3 b,Vector3 u,Vector3 v,float d,float e,float k,Color lo,Color hi)
        {
            Point(a-u,d,-1,12,k,lo);Point(a+u,d,1,12,k,lo);
            Point(b-v,e,-1,12,k,hi);Point(b+v,e,1,12,k,hi);
            Face();
        }
        void OpenRuin(float age,float life,float t,bool still,float beat)
        {
            for(int i=0;i<cracks.Length;i++)
            {
                float k=81.461f+i*37.831f;
                float start=(i>=14?-.94f:-.66f)+.43f*Rand(k);
                float spread=Ramp(start,start+.65f+.85f*Rand(k+5),age);
                if(spread<=0)continue;
                float angle=t*(.173f+.127f*Rand(k+5))+Rand(k+4);
                float pulse=Repeat(angle,1)*1.84f-.48f;
                for(int j=0;j<FaultSteps;j++)
                {
                    float v=j/(float)FaultSteps;
                    float f=Clamp01((spread-v)*FaultSteps);
                    if(f<=.001f)break;
                    float seed=k+j*12.13f;
                    var a=faultline[i,j]; var b=faultline[i,j+1];
                    float gleam=1-Ramp(.021f,.27f,Abs(v-pulse));
                    float heat=(.34f+.24f*Rand(seed)+.09f*Sin(4*t+seed)+.4f*gleam+.39f*beat);
                    float hot=Max(heat,(1-Ramp(.01f,.29f,spread-v))*(1.34f-v*.7f));
                    float power=(i>=14?.69f:1)*life*(still?.65f:1);
                    float lo=power*(1-Ramp(.72f,1,v));
                    float hi=power*(1-Ramp(.72f,1,v+f/FaultSteps));
                    var foot=a.at;
                    var end=Vector3.Lerp(a.at,b.at,f);
                    var A=new Color(hot,1,0,lo);
                    var B=new Color(hot*.96f,.91f+.14f*Rand(seed),0,hi*f);
                    Quartz(foot,end,a.edge,Vector3.Lerp(a.edge,b.edge,f),a.distance,Lerp(a.distance,b.distance,f),k,A,B);
                    if(j%3==1 && f>.92f)
                    {
                        var p=a.twig;
                        var mid=Vector3.Lerp(foot,p,.46f)+(end-foot)*(.43f*Sin(seed));
                        mid.y=Ground(mid)+.059f;
                        var side=Vector3.Cross(Vector3.up,p-foot).normalized*(.17f+.11f*Rand(seed+2));
                        A.g=.66f;B.g=.46f;B.a*=.91f;
                        Quartz(foot,mid,side,side*.69f,0,.67f,seed,A,B);
                        A.a=0;
                        Quartz(mid,p,side*.69f,side*.38f,.67f,1.32f,seed,B,A);
                        var span=(p-foot).normalized;
                        float size=.43f+.39f*Rand(seed+5);
                        Quad(foot+Vector3.up*.014f,span*size,side*5.8f,new Color(2.46f,.178f,.019f,lo*hot*.224f),2,seed);
                    }
                }
            }
        }

        float DepthGate(Vector3 p,float clearance=2.4f)
        {
            float z=Vector3.Dot(p-camera.transform.position,camera.transform.forward);
            return Ramp(.73f,clearance,z);
        }
        static float Draft(float t)=>.63f+.29f*Sin(.7f*t)+.18f*Sin(1.85f*t+.76f);
        bool litBed;
        internal void BindBurn(Texture2D bed,Texture2D crest)
        {
            litBed=material && bed && crest;
            if(!litBed)return;
            material.SetTexture("_BedFlame",bed);
            material.SetTexture("_HighFlame",crest);
        }

        // 불이 붙은 자리와 지면의 접점은 고정한다. 불길의 형태는 시뮬레이션 원본을 그대로 따른다.
        void Pyre(Vector3 p,float size,float t,float k,float life,float wind)
        {
            if(!litBed || life<=.002f)return;
            var right=camera.transform.right;
            var up=Vector3.up;
            float breadth=.25f+.62f*size;
            var tint=new Color(1.5f,.214f,.029f,.34f*life);
            Quad(p+up*.041f,rightBank*breadth*2.37f,farBank*breadth*1.56f,tint,2,k);
            float profile=.24f+size*.95f;
            // 낮은 불은 넓게, 중심부에서 갈라지는 불끝은 좁게 배치한다.
            var vertical=Vector3.Lerp(up,camera.transform.up,.34f).normalized;
            int count=size>1.16f?6:size>.77f?5:size>.42f?3:2;
            for(int j=0;j<count;j++)
            {
                float seed=k+18.673f*j;
                float r=Rand(seed+18.69f);
                bool tall=j==1||j==4;
                float flank=j<2?0:(j%2==1?-1f:1f)*(.31f+.47f*r);
                float scale=j<2?1f:.39f+.36f*Rand(seed+5.12f);
                float height=profile*scale*(tall?2.38f:1.57f)*(.89f+.23f*Rand(seed+4.17f));
                float width=breadth*scale*(tall?1.32f:1.92f);
                var spot=p+rightBank*(breadth*(flank+(j==1?.21f*(r-.5f):0)))+
                    farBank*(breadth*((j==1?.16f:-.15f)+.39f*(Rand(seed+9.8f)-.5f)));
                spot.y=Ground(spot)+.038f;
                // 고정된 시차로 각 화점의 두 시퀀스를 겹쳐 반복 주기를 숨긴다.
                float rate=(tall?25.4f:23.3f)+8.33f*Rand(seed+8.1f);
                float index=Repeat(t*rate+Rand(seed+17.43f)*64,64);
                float power=(j==0?.97f:j==1?.88f:.75f)*life;
                var col=new Color(.94f+.14f*r,.89f+.18f*Rand(seed+11.3f),tall?1:0,power);
                var x=right*(Rand(seed+11)>.5f?width:-width);
                Quad(spot+vertical*(height*.407f),x,vertical*(height*.5f),col,13,index);
            }
            Puff(p+up*.34f*profile,breadth*1.37f,new Color(1.1f,.136f,.016f,life*.24f),2);
        }

        // Draw the refracted stone before the flames, embers and smoke.
        void Heat(Vector3 p, float size, float wind, float k, float life, bool far)
        {
            if (life <= .002f) return;
            float profile = .24f + .95f * size;
            var across = camera.transform.right * (.39f + .86f * size);
            var low = p + Vector3.up * ((far ? .11f : .36f) * profile);
            var high = p + (Vector3.up * (far ? 2.54f : 3.14f) + rightBank * (.59f * wind)) * profile;
            var tint = new Color(far ? 1 : 0, 0, 0, life * Mathf.Min(1, .22f + .76f * size));
            Point(low - across, 0, -1, 32, k, tint);
            Point(low + across, 0, 1, 32, k, tint);
            Point(high - across, 1, -1, 32, k, tint);
            Point(high + across, 1, 1, 32, k, tint);
            Face();
        }


        internal void Kiln(float age,float life,bool quiet,float attack)
        {
            if(life<=.001f)return;
            if(sources==null)MeasureRuin();
            float t=quiet?1.73f:age;
            float wind=Draft(t);
            float wave=quiet?0:Ramp(0,.14f,attack)*(1-Ramp(.21f,1.27f,attack));
            var up=Vector3.up;
            var right=camera.transform.right;
            var sky=camera.transform.up;
            for(int i=0;i<sources.Length;i++)
            {
                var at=sources[i];
                float r=bonfires[i].z;
                float k=14.881f+i*27.6f;
                float f=Ramp(-1.16f+.54f*Rand(k),.07f+.19f*Rand(k+5),age);
                if(f==0)continue;
                float h=life*f*DepthGate(at);
                if (litBed && refract && !quiet)
                {
                    float heat = Ramp(-.57f + .24f * Rand(k), .56f, age);
                    Heat(at, r, wind, k, h * heat, i <= 7);
                }
                float rise=1.06f+.31f*Sin(3.31f*t+k)+.13f*Sin(6.14f*t+k);
                Quad(at, rightBank*(1.31f+1.67f*r),farBank*(.94f+r),new Color(.62f*rise,0,0,h*.91f),19,k);
                Quad(at+up*.13f,rightBank*(1.9f+2.52f*r),farBank*(1.81f+1.69f*r),new Color(1.67f,.16f,.023f,h*rise*.26f),2,k);
            }
            OpenRuin(age,life,t,quiet,wave);
            for(int i=0;i<sources.Length;i++)
            {
                var at=sources[i];
                float k=26.669f+16.4f*i;
                bool far=i<=7;
                float gate=Ramp(-1.18f+.55f*Rand(k),.33f+.24f*Rand(k+7),age)*life;
                if(gate<=0)continue;
                float r=bonfires[i].z;
                float flare=.77f+.19f*Sin(t*4.16f+k)+.081f*Sin(8.23f*t+2*k);
                float h=gate*DepthGate(at,far?3.78f:2.41f);
                if(far && r>.81f)
                {
                    var baseLight=at+farBank*.61f+up*.83f;
                    Puff(baseLight,r*3.11f,new Color(.68f,.106f,.026f,.48f*flare*h),2);
                    var roof=baseLight+up*(.51f+r*1.31f);
                    Quad(roof,right*r*3.05f,sky*r*1.68f,new Color(.45f,.068f,.017f,.32f*h),2,k);
                }
                int clouds=far&&r>.78f?6:2;
                for(int j=0;j<clouds;j++)
                {
                    float s=k+21.37f*j;
                    float u=Repeat((j+.4f*Rand(k))/clouds+t*(far?.19f:.39f),1);
                    float opacity=Ramp(0,.22f,u)*(1-Ramp(.54f,1,u));
                    float y=(far?1.67f:1.07f)*(.16f+u*2.29f)*(.47f+r*.77f);
                    var p=at+up*y+(far?farBank*.86f:Vector3.zero)+rightBank*((wind*.81f+.16f)*y+Sin(k+t*.89f+u*3.1f)*.68f);
                    float size=(r+.63f)*(.91f+.89f*u)*(far?1:.58f);
                    float density=h*opacity*(far?.607f:.43f)*DepthGate(p);
                    var c=new Color(.39f*(1-u),.083f*(1-u),.031f,density);
                    Quad(p,right*size*(1+.19f*u),sky*size,c,14,k+j*3.21f);
                }
                if(!quiet && h>.003f) Pyre(at,r,t,k,h,wind);
            }
            if(quiet)return;
            for(int i=0;i<188;i++)
            {
                float k=3.7f+i*43.1387f;
                int source=i%sources.Length;
                float strength=bonfires[source].z;
                float u=Repeat(t*(.18f+.36f*Rand(k+3))+Rand(k+5),1);
                float spin=k+t*(1.1f+Rand(k)*3.27f);
                float pull=1-Exp(-3.7f*u);
                float rise=(.74f+3.66f*Rand(k-2))*(.41f+strength*.69f);
                var p=sources[source]+up*(.09f+rise*(.52f*u+.48f*pull));
                p+=rightBank*(Rand(k+1)*1.87f-.92f+u*(wind*3.02f+1.23f*Sin(spin*.38f)));
                p+=farBank*(.47f*Sin(spin*.54f)+1.68f*(Rand(k+7)-.5f))+right*.22f*Sin(spin);
                float h=life*DepthGate(p,3.37f)*Ramp(.01f,.13f,u)*(1-Ramp(.62f,.98f,u));
                if(h<.004f) continue;
                float radius=.009f+.025f*Rand(k+6);
                if(i%5==3)
                {
                    var a=right*Sin(spin)+sky*Cos(spin);
                    var b=Vector3.Cross(a,camera.transform.forward);
                    Quad(p,a*radius*2.03f,b*radius*(.19f+Abs(Sin(spin*.66f))),new Color(.061f,.029f,.018f,h),21,k);
                    continue;
                }
                var slope=(up*(.61f+1.92f*(1-pull))+right*(.39f*wind+.32f*Cos(spin))).normalized;
                var side=Vector3.Cross(camera.transform.forward,slope).normalized;
                float hot=h*(.43f+.49f*Sin(spin)*Sin(spin)+.31f*wave);
                Quad(p,slope*radius*(1.13f+2.43f*(1-pull)+1.81f*Rand(k+8)),side*radius,
                    new Color(5.87f,1.81f*(1-u)+.12f,.073f,hot),9,k);
                Puff(p,radius*4.69f,new Color(2.21f,.27f,.022f,hot*.34f),2);
            }
        }
    }
}
