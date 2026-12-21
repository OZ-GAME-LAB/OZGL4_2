using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 월드 좌표로 한 번에 그린다. 전투가 사용하는 난수 상태와 물리 월드는 건드리지 않는다.
    internal sealed class BossParticles
    {
        readonly Mesh mesh = new Mesh {name = "Boss debris and flame"};
        readonly Material material;
        readonly Camera camera;
        readonly Terrain floor;
        readonly List<Vector3> points = new(1600);
        readonly List<Vector4> data = new(1600);
        readonly List<Color> colors = new(1600);
        readonly List<int> indices = new(2400);
        readonly List<(Vector3 at,float time,float strength,bool ash,bool chips)> impacts = new();
        static readonly int Seconds = Shader.PropertyToID("_Seconds");

        internal BossParticles(Camera view,Terrain ground)
        {
            camera = view;
            floor = ground;
            mesh.MarkDynamic();
            var shader = Resources.Load<Shader>("GameLab/Boss/Wildfire");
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

        internal void Contact(Vector3 at,float radius,float weight)
        {
            at.y=Ground(at)+.018f;
            var ink = new Color(.007f,.004f,.009f,Clamp01(weight)*.72f);
            Quad(at,Vector3.right*radius,Vector3.forward*radius,ink,1,0);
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
                    Puff(p,size,new Color(.44f,.31f,.21f,.57f*(1-life)),3,k);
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

        internal void Fire(Vector3 mouth,Vector3 forward,float t,float glow,float burn,float reach)
        {
            if(glow>0)
            {
                Puff(mouth,.6f,new Color(3,.41f,.03f,glow*.48f),2);
                Puff(mouth,.22f,new Color(5,1.75f,.1f,glow),2);
            }
            if(burn<=0) return;
            var up=Vector3.Cross(forward,camera.transform.position-mouth).normalized;
            if(up.y<0) up=-up;
            const int segments=38;
            for (int layer=0;layer<2;layer++)
            for (int i=0;i<=segments;i++)
            {
                float x=i/(float)segments;
                float spread=(.125f+reach*x*.127f)*(layer==0 ? 1.35f : .86f);
                float bend=x*(.13f*Sin(14*x-11*t+layer)+.09f*Sin(19*x-7*t))+.45f*x*x;
                var p=mouth+forward*(reach*x)+up*bend;
                var col=new Color(1,1,1,burn*(layer==0 ? .64f : 1));
                Point(p-up*spread,x,-1,4,layer*15,col);
                Point(p+up*spread,x,1,4,layer*15,col);
                if(i>0) Face();
            }
            for(int i=0;i<80;i++)
            {
                float x=Repeat(t*(1.28f+Rand(i))+Rand(i+85),1);
                var p=mouth+forward*(x*reach)+Quaternion.AngleAxis(i*138,forward)*up*x*(.55f+Rand(i+45));
                float size=.008f+Rand(i+23)*.018f;
                Quad(p,forward*(size*6),up*size,new Color(4,1.2f,.14f,(1-x)*burn),2,i);
                if(i%4==0) Puff(p,.32f+x,new Color(1,.18f,.01f,.16f*burn*(1-x)),2);
            }
        }
    }
}
