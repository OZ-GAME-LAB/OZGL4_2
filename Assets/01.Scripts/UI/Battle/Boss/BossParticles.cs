using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 월드 좌표로 한 번에 그린다. 전투가 사용하는 난수 상태와 물리 월드는 건드리지 않는다.
    internal sealed partial class BossParticles
    {
        readonly Mesh mesh = new Mesh {name = "Boss debris and flame"};
        readonly Material material;
        readonly Camera camera;
        readonly Terrain floor;
        readonly bool refract;
        readonly List<Vector3> points = new(1600);
        readonly List<Vector4> data = new(1600);
        readonly List<Color> colors = new(1600);
        readonly List<int> indices = new(2400);
        readonly List<(Vector3 at,float time,float strength,bool ash,bool chips)> impacts = new();
        static readonly int Seconds = Shader.PropertyToID("_Seconds");

        internal BossParticles(Camera view,Terrain ground,Shader surface=null)
        {
            camera = view;
            floor = ground;
            refract = view.TryGetComponent<UniversalAdditionalCameraData>(out var data) && data.requiresColorTexture;
            mesh.MarkDynamic();
            var shader = surface?surface:Resources.Load<Shader>("GameLab/Boss/Wildfire");
            if (shader && shader.isSupported) material = CoreUtils.CreateEngineMaterial(shader);
        }

        internal void Dispose()
        {
            Object.Destroy(mesh);
            if (material) CoreUtils.Destroy(material);
        }

        internal void Draw(float time)
        {
            if (!material) { points.Clear(); data.Clear(); indices.Clear(); colors.Clear(); return; }
            foreach (var impact in impacts)
                Scatter(impact.at,time-impact.time,impact.strength,impact.ash,impact.chips);
            if (points.Count == 0) return;
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetUVs(0,data);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            material.SetFloat(Seconds,time);
            var draw = new RenderParams(material) {camera=camera, shadowCastingMode=ShadowCastingMode.Off,
                receiveShadows=false, lightProbeUsage=LightProbeUsage.Off};
            Graphics.RenderMesh(draw,mesh,0,Matrix4x4.identity);
            points.Clear();
            data.Clear();
            indices.Clear();
            colors.Clear();
        }

        void Point(Vector3 p,float u,float v,float type,float seed,Color tint)
        {
            points.Add(p);
            data.Add(new Vector4(u,v,type,seed));
            colors.Add(tint);
        }

        void Face()
        {
            int i = points.Count - 4;
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i+1); indices.Add(i+3); indices.Add(i+2);
        }

        void Quad(Vector3 p,Vector3 x,Vector3 y,Color c,float kind,float seed)
        {
            Point(p-x-y,-1,-1,kind,seed,c);
            Point(p+x-y,1,-1,kind,seed,c);
            Point(p-x+y,-1,1,kind,seed,c);
            Point(p+x+y,1,1,kind,seed,c);
            Face();
        }

        void Puff(Vector3 p,float size,Color c,float kind,float seed=0) =>
            Quad(p,camera.transform.right*size,camera.transform.up*size,c,kind,seed);

        float Ground(Vector3 p) => floor.transform.position.y + floor.SampleHeight(p);
        static float Rand(float seed) => Repeat(Sin(seed*73.93f+1.657f)*2375.53f,1);
        static Vector3 Radial(float k) => new(Cos(k),0,Sin(k));

        // 두꺼운 안개 뒤에서 나뭇가지 사이로 든 빛이 지면과 만난다.
        internal void Canopy(Vector3 center,Quaternion facing,float t,float strength)
        {
            if(strength<=0) return;
            var right=facing*Vector3.right;
            var up=Vector3.up;
            var back=facing*Vector3.back;
            for(int i=0;i<4;i++)
            {
                var p=center+back*(3.3f+i*.42f)+right*(i*3.3f-5+.26f*t)+up*(.58f+.34f*Sin(i*12));
                Quad(p,right*3.95f,up*1.83f,new Color(.18f,.32f,.32f,.46f*strength),3,17+i);
            }
            for(int i=0;i<3;i++)
            {
                var p=center+back*(1.84f+i*1.19f)+right*(2.91f-i*3.14f)+up*5.32f;
                float energy=i==0 ? .21f : i==1 ? .12f : .071f;
                Quad(p,right*(1.04f+i*.39f),up*6.9f+right*3.32f,
                    new Color(.53f,.86f,.94f,energy*strength),6,12+i*9);
            }
        }

        internal void Contact(Vector3 at,float radius,float weight)
        {
            at.y=Ground(at)+.018f;
            var ink = new Color(.007f,.004f,.009f,Clamp01(weight)*.72f);
            Quad(at,Vector3.right*radius,Vector3.forward*radius,ink,1,0);
        }

        internal void PassOver(Vector3 at,Quaternion heading,float t)
        {
            float fold=SmoothStep(0,1,InverseLerp(1.46f,1.77f,t))*(1-SmoothStep(0,1,InverseLerp(1.77f,2.04f,t)));
            var right=heading*Vector3.right;
            var forward=heading*Vector3.forward;
            at.y=Ground(at)+.045f;
            var ink=new Color(.009f,.016f,.036f,.58f);
            Quad(at,right*2.14f,forward*5.11f,ink,1,0);
            for(int side=-1;side<=1;side+=2)
            {
                var ray=right*side*(2.7f-1.66f*fold);
                var p=at+ray-forward*.32f;
                p.y=Ground(p)+.039f;
                Quad(p,ray*1.39f-forward*(.68f+.73f*fold),forward*2.13f,ink,1,0);
            }
        }

        // 펴진 날개 아래로 먼저 그림자가 흐른다. 바람과 디딤이 밀어낸 흙은 서로 다른 속도로 퍼진다.
        internal void Downwash(Vector3 chest,Quaternion facing,float t,float power)
        {
            if(t< -1.33f || power<=0)return;
            var front=facing*Vector3.forward;
            var side=facing*Vector3.right;
            float shade=SmoothStep(0,1,InverseLerp(-1.33f,-.26f,t))*power;
            var center=chest;
            center.y=Ground(center)+.029f;
            Quad(center,side*2.5f,front*5.02f,new Color(.004f,.006f,.012f,.69f*shade),1,0);
            float span=(1-SmoothStep(0,1,InverseLerp(.02f,.86f,t)))*shade;
            for(int i=-1;i<=1;i+=2)
            {
                var p=center+side*(i*2.93f)-front*.31f;
                p.y=Ground(p)+.03f;
                Quad(p,side*3.71f-front*(.7f*i),front*2.36f,new Color(.002f,.004f,.008f,.52f*span),1,0);
            }
            if(t<-.68f)return;
            for(int i=0;i<98;i++)
            {
                float seed=i+71, a=Rand(seed+29), b=Rand(seed+76);
                bool gust=i<36;
                float time=t+(gust?.68f:0)-a*(gust?.37f:.12f);
                float life=time/(.7f+1.09f*b);
                if(life<=0||life>1)continue;
                float alpha=Min(1,life*9)*Pow(1-life,1.54f)*power;
                var ray=facing*Radial(2.4f*i);
                float drift=1-Exp(-time*(gust?1.9f:3.2f));
                var p=center+front*(gust?-.06f:1.54f)+ray*((gust?1.93f:.46f)+drift*(3.84f+a*2.62f));
                float size=(.21f+.74f*drift)*(.59f+b);
                p.y=Ground(p)+.09f+size*(.22f+.32f*b);
                var dust=Color.Lerp(new Color(.125f,.098f,.086f),new Color(.56f,.39f,.22f),a);
                dust.a=alpha*(gust?.41f:.58f);
                Puff(p,size,dust,3,seed);
            }
        }

        internal void Impact(Vector3 at,float time,float strength,bool ash=false,bool chips=false)
        {
            if (!chips) at.y = Ground(at)+.06f;
            impacts.Add((at,time,strength,ash,chips));
        }

        void Scatter(Vector3 at,float age,float power,bool ash,bool chips)
        {
            if (age < 0 || age > 2.2f) return;
            for (int i=0; i<54; i++)
            {
                float k=i+power*17;
                float t=age-Rand(k)*.12f;
                if (t<0) continue;
                Vector3 ray=Radial(k*2.4f);
                float r=Rand(k+153), s=Rand(k+25);
                if (i<19 && !chips)
                {
                    float life=t/(.83f+s);
                    if (life>=1) continue;
                    var p=at+ray*(.12f+power*(.4f+r)*1.5f*(1-Exp(-t*3)));
                    float size=(.27f+life*.8f)*(1+s)*power;
                    p.y=Ground(p)+.1f+life*(.35f+r*.35f);
                    if(ash) Puff(p,size*.83f,new Color(.23f,.19f,.18f,.39f*(1-life)*(1-life)),3,k);
                    else Puff(p,size,new Color(.44f,.31f,.21f,.57f*(1-life)),3,k);
                }
                else
                {
                    var p=at+ray*((.35f+3*r)*power*t);
                    p.y+=t*((1.2f+s*4)*power-6.8f*t);
                    if (p.y<Ground(p)) continue;
                    var rot=Quaternion.Euler(k*30+t*450,k*140-t*657,t*573);
                    float w=(.014f+r*.034f)*power;
                    var c=ash ? new Color(.14f,.095f,.071f,1) : new Color(.38f,.15f,.037f,1);
                    Quad(p,rot*Vector3.right*w,rot*Vector3.up*w*(ash?1.2f:3.3f),c,0,k);
                }
            }
        }

        internal void Air(float t,Vector3 center,float strength,bool hot)
        {
            for (int i=0;i<80;i++)
            {
                float age=Repeat(t*(.19f+Rand(i)*.26f)+Rand(i+126),1);
                float life=Sin(age*PI)*strength;
                float size=.009f+.019f*Rand(i+61);
                var drift=Radial(i*5.29f)*(.76f+Rand(i+72)*4.3f);
                drift.x+=age*.67f+Sin(i+t*1.3f)*.31f;
                drift.y=age*(1+Rand(i+5)*4);
                var tint=hot ? new Color(4,.67f,.093f,life) : new Color(1,.68f,.26f,.46f*life);
                Puff(center+drift,size,tint,2);
                if(hot && i%4==0) Puff(center+drift,size*5,new Color(1,.23f,.04f,.19f*life),2);
            }
        }

        // 각 모델의 양쪽 눈 위치를 머리뼈 기준으로 고정한다. 반대편 눈은 머리의 깊이값에 가린다.
        internal void Glint(Transform head,bool dragon,float strength,float spent=0)
        {
            if (strength<=0 && spent<=0) return;
            for(int side=-1;side<=1;side+=2)
            {
                var p=head.TransformPoint(dragon ? new Vector3(.102f*side,-.063f,.356f)
                    : new Vector3(.056f,.237f,.118f*side));
                p+=(camera.transform.position-p).normalized*(dragon ? .034f : .024f);
                if(!dragon && spent>0)
                    Puff(p,.046f,new Color(.008f,.003f,.003f,spent*.92f),1);
                if(strength<=0)continue;
                var glow=dragon ? new Color(1.48f,.51f,.054f) : new Color(1.45f,.047f,.009f);
                glow.a=strength*.38f;
                Puff(p,.115f,glow,2);
                glow.a=strength*.69f;
                Puff(p,.058f,glow,2);
                if(!dragon) Puff(p,.023f,new Color(4.3f,.74f,.12f,strength),2);
            }
        }

        // 바람에 뒤집히는 잎의 밝기와 속도를 달리하고 충격이 닿을 때 방향을 바꾼다.
        internal void Leaves(Vector3 center,Quaternion facing,float t,float gust,float strength)
        {
            if(strength<=0) return;
            for(int i=0;i<54;i++)
            {
                float seed=i+47;
                float phase=Repeat(Rand(seed)+t*(.127f+.13f*Rand(i+25)),1);
                float spin=i*2.4f+t*(1.46f+Rand(i+4)*1.77f)+gust*3;
                var offset=Radial(i*2.4f)*(1.14f+Rand(i+2)*3.34f);
                offset.x+=Sin(spin*.73f)*.46f+.88f*phase-gust*(.51f+Rand(i+37)*1.48f);
                offset.z+=1.07f+gust*(.84f+Rand(i+35)*2.24f);
                offset.y=(1-phase)*(2.9f+2.7f*Rand(seed+3))+.19f*Cos(spin)+.6f*Sin(PI*gust);
                var p=center+facing*offset;
                float size=(.038f+.062f*Rand(seed+124))*(1+.58f*Sin(PI*gust));
                var axis=new Vector3(Cos(spin),.47f*Sin(spin*1.45f),Sin(spin)).normalized;
                var up=Quaternion.AngleAxis(spin*53,axis)*Vector3.Cross(axis,Vector3.up).normalized;
                var c=Color.Lerp(new Color(.29f,.064f,.012f),new Color(1.43f,.68f,.093f),Rand(i+19));
                c*=.57f+.46f*Abs(Cos(spin));
                c.a=Min(1,5*phase)*Min(1,6*(1-phase))*strength;
                Quad(p,up*(size*.57f),axis*size,c,5,seed);
            }
        }

        // 불씨가 바깥에서 턱으로 빨려 들어오며 브레스의 방향을 먼저 보여 준다.
        // 곧은 궤적의 불티와 휘어 들어오는 불줄기를 따로 그린다.
        // 들숨이 끝나면 반경과 길이가 함께 줄어 송곳니 사이에 모인다.
        internal void Inhale(Vector3 mouth,Vector3 axis,float t,float pull,float charge,float pinch,float size)
        {
            if(pull<=0 && charge<=0) return;
            var right=Vector3.Cross(Abs(axis.y)>.96f ? Vector3.forward : Vector3.up,axis).normalized;
            var up=Vector3.Cross(axis,right);
            float speed=1.82f*t+.24f*charge+.15f*pinch;
            float width=(1-.84f*pinch)*size;
            var view=camera.transform;
            if(pull>0)
            {
                for(int i=0;i<94;i++)
                {
                    float age=Repeat(speed*(.64f+.58f*Rand(i))+Rand(i+42),1);
                    float r=(1-age*age)*(1.36f+1.36f*Rand(i+85))*width;
                    float a=i*2.4f+age*1.65f;
                    var ray=right*Cos(a)+up*Sin(a);
                    var p=mouth+(ray+axis*(.13f+.84f*Rand(i+6)))*r;
                    float length=(.006f+.014f*Rand(i+3))*size;
                    float power=Sin(age*PI)*pull;
                    var dir=(mouth-p).normalized;
                    var across=Vector3.Cross(view.forward,dir).normalized;
                    Quad(p,dir*length*(1.5f+7*age),across*length,new Color(5,1.29f,.17f,power),9,i);
                    Puff(p,length*3.7f,new Color(1.1f,.19f,.024f,.5f*power),2);
                }
                for(int i=0;i<14;i++)
                {
                    float age=Repeat(speed*(.58f+.56f*Rand(i+51))+Rand(i+192),1);
                    float extent=(1.07f+Rand(i+71)*1.22f)*width;
                    float angle=i*2.46f+t*(1.14f+Rand(i+111)*1.7f);
                    float twist=(i%4==0 ? -1 : 1)*(.71f+1.15f*Rand(i+213));
                    float taper=Sin(age*PI)*pull;
                    var color=new Color(3.34f,.25f,.021f,taper*(.36f+.59f*Rand(i+32)));
                    var last=mouth;
                    for(int j=0;j<=12;j++)
                    {
                        float u=j/12f;
                        float path=Clamp01(1.02f-1.37f*age+u*.41f);
                        float a=angle+twist*(1-path);
                        var ray=right*Cos(a)+up*Sin(a);
                        var p=mouth+(ray+axis*(.19f+.34f*Rand(i+76)))*extent*path;
                        var side=Vector3.Cross(view.forward,p-last).normalized;
                        last=p;
                        float radius=size*taper*(.013f+.021f*Rand(i+52))*(1.1f-.6f*u);
                        Point(p-side*radius,u,-1,11,i,color);
                        Point(p+side*radius,u, 1,11,i,color);
                        if(j>0)Face();
                    }
                }
            }
            if(charge<=0)return;
            float bulb=size*(.041f+.273f*charge)*(1-.43f*pinch)*(1+.04f*Sin(41*t));
            Puff(mouth,bulb*1.78f,new Color(1.84f,.24f,.016f,charge*.54f),2);
            Puff(mouth,bulb,new Color(1,1,1,charge),10,pinch);
            // 불덩이 표면을 도는 파편은 불길이 나가기 직전에 안쪽으로 휘감긴다.
            for(int i=0;i<21;i++)
            {
                float cycle=Repeat(i*.61f+3.12f*t,1);
                float a=i*2.21f+8.33f*t+cycle*.64f;
                var ray=right*Cos(a)+up*Sin(a);
                float life=charge*Sin(PI*cycle);
                var p=mouth+bulb*(ray*(1.34f-.78f*cycle)+axis*(Rand(i+82)-.17f));
                Puff(p,bulb*(.04f+Rand(i)*.17f),new Color(4.88f,.53f,.015f,life),2);
            }
        }

        // 지형을 따라 뻗은 뿌리가 땅을 찢고 올라온다. 몸통 쪽부터 굵어지고 가시 끝부터 가라앉는다.
        internal void Roots(Vector3 center,Quaternion facing,float t)
        {
            if(t<.12f || t>=3.69f)return;
            for(int i=0;i<16;i++)
            {
                float seed=13+i*7;
                float a=Rand(seed+1);
                bool front=i<2;
                var outward=facing*Radial(front ? (i==0?.45f:1.34f) : (i%2==0?1:-1)*(.08f+1.09f*a)+(i%4<2 ? 0 : PI));
                var side=Vector3.Cross(Vector3.up,outward);
                float start=front ? .083f+i*.27f : 1.90f+Rand(seed+17)*.43f;
                float extent=SmoothStep(0,1,InverseLerp(start,start+(front?.62f:.59f),t));
                float sink=SmoothStep(0,1,InverseLerp(2.84f+a*.34f,3.59f,t));
                if(extent<=0 || sink>=1)continue;
                float height=front ? .99f+.71f*SmoothStep(0,1,InverseLerp(2.08f,2.41f,t)) :
                    1.27f+2.38f*Rand(seed+24);
                height*=1-sink;
                float bend=Rand(seed+37)*.62f-.31f;
                float heat=(.34f*extent+.66f*SmoothStep(0,1,InverseLerp(1.43f,2.21f,t)))*(1-sink);
                Vector3 At(float x)
                {
                    var p=center+outward*(.62f+(front?1.19f:.86f+a*1.49f)*x+.53f*Sin(PI*x))+
                        side*(x*bend+Sin(10*x+seed)*.11f);
                    p.y=Ground(p)-.137f+height*(.77f*x*x+.23f*x+.069f*Sin(11*x+seed));
                    return p;
                }
                var a0=At(0);
                var span=Vector3.zero;
                for(int step=1;step<=12;step++)
                {
                    float v=step/12f;
                    var a1=At(v*extent);
                    var dir=Vector3.Cross(a1-a0,camera.transform.position-a0).normalized;
                    if(step>1 && Vector3.Dot(dir,span)<0) dir=-dir;
                    float r=(.093f+.112f*a)*extent*(1-sink);
                    var next=dir*(r*(1-v*v)*(.76f+.19f*Sin(27*v+seed)));
                    if(step==1)span=dir*r;
                    var color=new Color(.16f+heat,.071f,.018f,1);
                    Point(a0-span,-1,v-1/12f,8,seed,color);
                    Point(a0+span,1,v-1/12f,8,seed,color);
                    Point(a1-next,-1,v,8,seed,color);
                    Point(a1+next,1,v,8,seed,color);
                    Face();
                    span=next;
                    a0=a1;
                }
            }
        }

        // 날개가 밀어낸 불티는 양쪽으로 갈라졌다가 위로 휜다. 날개의 그림자가 한가운데 남는다.
        internal void WingSparks(Vector3 center,Quaternion facing,float seconds)
        {
            if(seconds<-.23f || seconds>1.94f)return;
            var right=facing*Vector3.right;
            var forward=facing*Vector3.forward;
            for(int i=0;i<147;i++)
            {
                float seed=i+47;
                float age=seconds+.23f-Rand(seed)*.72f;
                float life=age/(.59f+Rand(seed+45)*.98f);
                if(life<=0||life>=1)continue;
                var side=i%2==0?right:-right;
                float size=.012f+.026f*Rand(seed+5);
                float spread=1-Exp(-age*3.3f);
                float rise=Rand(seed+1)*3;
                var p=center+side*(.51f+spread*(2.95f+Rand(seed+28)*3.03f))
                    +forward*(2.13f-3*Rand(seed+13)+age*1.09f)
                    +Vector3.up*(.61f+rise+.82f*Sin(PI*spread)+age*(1+rise*.38f));
                float alpha=Sin(life*PI)*(1-InverseLerp(1.49f,1.94f,seconds));
                var trail=side*(1-spread)+Vector3.up*(.09f+.3f*life);
                Quad(p,trail*size*10,camera.transform.up*size,new Color(6,1.93f,.28f,alpha),2,i);
                Puff(p,size*4,new Color(2,.16f,.012f,.55f*alpha),2);
                if(i%6==0)Puff(p,.24f+age*.66f,new Color(.53f,.15f,.06f,.29f*alpha),3,seed);
            }
        }

        // 성벽 너머의 구름에서 시작한다. 가지의 꺾임을 고정해 섬광이 약해져도 경로가 흔들리지 않는다.
        internal void Storm(Vector3 point,Quaternion facing,float t,float strength)
        {
            if(strength<=0)return;
            var right=facing*Vector3.right;
            var up=Vector3.up;
            for(int i=0;i<11;i++)
            {
                var cloud=point+right*((i%6-2.5f)*6.5f+t*.48f)+up*(Rand(i)*4.7f+2.3f);
                Quad(cloud,right*9.5f,up*(4+Rand(21+i)*3),
                    new Color(.06f,.095f,.17f,.63f*strength),3,127+i);
            }
            if(t<0 || t>.48f)return;
            float power=(1-Exp(-112*t))*Exp(-t*8.4f)*strength;
            Puff(point+up*3.3f,9.6f,new Color(.43f,.59f,1,.59f*power),2);
            Puff(point+up*5.3f,4.5f,new Color(.53f,.81f,1.62f,.73f*power),2);
            for(int i=0;i<4;i++)
            {
                int count=i==0 ? 55 : 17;
                float size=i==0 ? .082f : .033f;
                var p=point+up*7.5f;
                int split=i==0 ? 0 : 7+8*i;
                for(int j=0;j<count+split;j++)
                {
                    bool twig=j>=split&&i>0;
                    int seed=twig ? j+73*i : j;
                    float x=(Rand(seed+197)-.57f)*.81f+.13f*Sin(j*.54f);
                    if(twig)x+=(i%2==0?.32f:-.32f);
                    var q=p+right*x-up*(.079f+.36f*Rand(seed+68));
                    if(j>=split)
                    {
                        float a=(j-split)/(float)count;
                        var ray=q-p;
                        var normal=Vector3.Cross(ray,camera.transform.position-p).normalized;
                        var tint=new Color(2.9f,4.61f,7.3f,power*(1-a*a)*(twig?.58f:1));
                        Quad((p+q)*.5f,ray*.64f,normal*(size*(1-.68f*a)),tint,9,seed);
                        if(!twig)Puff(p,.74f,new Color(.37f,.54f,1.2f,power*(1-a)*.37f),2);
                    }
                    p=q;
                }
            }
        }

        internal void LastBreath(Vector3 mouth,Vector3 axis,float t,float heat)
        {
            if(t<1.3f) return;
            for(int i=0;i<20;i++)
            {
                float age=t-1.33f-.68f*Rand(i+7);
                if(age<=0||age>=1.25f) continue;
                var p=mouth+axis*(.09f+age*.41f)+Radial(2.4f*i)*(.024f+age*.18f);
                p.y=Max(mouth.y+.08f,p.y)+age*(.61f+.61f*Rand(i));
                var tint=Color.Lerp(new Color(1.84f,.49f,.12f),new Color(.48f,.52f,.66f),Clamp01(age*2.58f));
                tint.a=.46f*Sin(age*PI/1.25f);
                Puff(p,.12f+age*.28f,tint,3,i+432);
                if(i%3==0) Puff(p,.033f,new Color(4,1,.11f,heat),2);
            }
            Puff(mouth,.47f,new Color(2,.29f,.055f,heat*.66f),2);
        }

        internal void Fire(Vector3 mouth,Vector3 forward,float t,float glow,float burn,float reach)
        {
            if(glow>0)
            {
                Puff(mouth,.6f,new Color(3,.41f,.03f,glow*.48f),2);
                Puff(mouth,.22f,new Color(5,1.75f,.1f,glow),2);
            }
            if(burn<=0 || reach<.002f) return;
            var up=Vector3.Cross(forward,camera.transform.position-mouth).normalized;
            if(up.y<0) up=-up;
            var normal=Vector3.Cross(up,forward);
            float pressure=SmoothStep(0,1,InverseLerp(0,1.75f,reach));
            float width=Min(.27f,.16f+.09f*pressure);
            Puff(mouth+forward*.18f,.36f+.17f*pressure,new Color(1,1,1,burn),10,.73f);
            // 카메라에 불투명 색상 텍스처가 있으면 불길 위로 일렁이는 배경을 먼저 그린다.
            const int segments=38;
            if(refract && reach>.6f)
            {
                for(int i=0;i<=segments;i++)
                {
                    float x=i/(float)segments;
                    float spread=.41f+reach*x*.35f;
                    var p=mouth+forward*(reach*x)+up*(.21f*x+.9f*x*x);
                    var tint=new Color(1,1,1,burn*.8f);
                    Point(p-up*spread,x,-1,7,0,tint);
                    Point(p+up*spread,x,1,7,0,tint);
                    if(i>0) Face();
                }
            }
            for (int layer=0;layer<2;layer++)
            for (int i=0;i<=segments;i++)
            {
                float x=i/(float)segments;
                float spread=(width+reach*x*.178f)*(layer==0 ? 1.51f : .83f);
                float bend=x*(.15f*Sin(14*x-17*t+layer)+.11f*Sin(19*x-9*t))+.45f*x*x;
                var p=mouth+forward*(reach*x)+up*bend;
                var col=layer==0?new Color(.9f,.48f,.26f,.9f*burn):new Color(1,1,1,burn);
                Point(p-up*spread,x,-1,4,layer*15,col);
                Point(p+up*spread,x,1,4,layer*15,col);
                if(i>0) Face();
            }
            // 4개 나선이 중심 불기둥 밖으로 따로 풀리며 뜯겨 나간다.
            for(int k=0;k<4;k++)
            for(int i=0;i<=24;i++)
            {
                float x=i/24f;
                float a=k*PI*.5f+5.2f*x-8.53f*t;
                float d=reach*x;
                float radius=(.14f+d*.16f)*(.79f+.26f*Sin(x*10-15*t+k));
                float part=(.05f+d*.068f)*(.95f+.24f*Sin(x*24-t*21+k));
                var p=mouth+forward*d+radius*(up*Sin(a)+normal*Cos(a))+up*(.38f*x*x);
                var col=new Color(.88f,.49f,.35f,burn*pressure*.81f);
                Point(p-up*part,x,-1,4,4.36f+k*13,col);
                Point(p+up*part,x,1,4,4.36f+k*13,col);
                if(i>0)Face();
            }
            for(int i=0;i<92;i++)
            {
                float x=Repeat(t*(2.17f+Rand(i))+Rand(i+85),1);
                var p=mouth+forward*(x*reach)+Quaternion.AngleAxis(i*138,forward)*up*(.15f+x*(.79f+1.82f*Rand(i+45)));
                float size=.007f+Rand(i+23)*.018f;
                Quad(p,forward*(size*8),up*size,new Color(4,1.2f,.14f,(1-x)*burn),9,i);
                if(i%4==0) Puff(p,.32f+x,new Color(1,.18f,.01f,.16f*burn*(1-x)),2);
            }
        }
    }
}
