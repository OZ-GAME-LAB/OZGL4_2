using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossParticles
    {
        // 시점이 돌아오는 0.56초 동안 시작한다. 0은 변신 자세를 마친 프레임이다.
        internal void Wake(Vector3 at, Quaternion facing, bool fire, float t)
        {
            float life = Ramp(-.56f, -.19f, t) * (1 - Ramp(.89f, 1.97f, t));
            if (life <= 0) return;
            var forward = facing * Vector3.forward;
            at += forward * (fire ? .81f : .36f);
            at.y = Ground(at) + .051f;
            float size = fire ? 1 : .88f;
            var light = fire ? new Color(2.48f,.29f,.028f) : new Color(.16f,.66f,.36f);
            float shock = 1 - Ramp(-.14f,.47f,t);
            Quad(at,Vector3.right*(4.5f*size),Vector3.forward*(4.4f*size),
                 new Color(.019f,.009f,.006f,.62f*life),1,0);
            Quad(at,Vector3.right*(4.3f*size),Vector3.forward*(4.1f*size),
                 Opacity(light,life*(.137f+.15f*shock)),2,0);

            if (fire) Scorch(at,facing,t,life);
            else Grove(at,facing,t,life);

            var right = camera.transform.right;
            var up = camera.transform.up;
            for (int i=0;i<24;i++)
            {
                float k = i*31.2f+1;
                float f = t+.36f-.59f*Rand(k);
                if (f<=0) continue;
                var dir = facing*Radial(i*2.4f+.55f*Rand(k+1));
                var pos = at+dir*(size*(1.2f+1.68f*Rand(k+2)+(1-Exp(-f*2.4f))*1.63f));
                float a = life*Ramp(0,.16f,f)*(1-Ramp(.43f,1.98f,f));
                float span = (.51f+Rand(k+3)*.59f)*(.56f+f*.7f);
                pos.y = Ground(pos)+span*.44f+.21f*f;
                var dust = fire ? new Color(.109f,.058f,.048f,.55f*a) : new Color(.44f,.241f,.102f,.89f*a);
                Quad(pos,right*span,up*(span*.56f),dust,3,k);
                if (i%3!=0) Puff(pos,span,Opacity(light,(fire?.11f:.092f)*a),2);
            }
            int count = fire ? 145 : 86;
            for (int i=0;i<count;i++)
            {
                float k = .63f+i*13.6f;
                float age = t+.5f-Rand(k)*1.06f;
                if (age<=0) continue;
                float f = age/(.94f+1.66f*Rand(k+1));
                if (f>=1) continue;
                float a = life*Ramp(0,.087f,f)*(1-Ramp(.62f,1,f));
                float drift = 1-Exp(-age*2.81f);
                float angle = i*2.39996f+(fire?.19f:.83f)*age;
                var dir = facing*Radial(angle);
                float distance = size*(.86f+1.43f*Rand(k+2)+drift*(.94f+2.61f*Rand(k+3)));
                var p = at+dir*distance;
                float h = Rand(k+4);
                if (fire)
                {
                    p.y += .08f+age*(.58f+h*2.45f)+.37f*Sin(PI*f);
                    p += right*(.21f*Sin(k+4.2f*age)+age*.23f);
                    var streak = (Vector3.up*(.65f+h)+dir*(1.73f*(1-drift))+right*.3f).normalized;
                    float r = .011f+.023f*Rand(k+5);
                    Quad(p,streak*(r*(1.51f+(1-drift)*5.13f)),Vector3.Cross(camera.transform.forward,streak).normalized*r,
                         new Color(6.9f,.71f+1.96f*h,.083f,a),9,k);
                    Puff(p,r*4.13f,Opacity(light,.51f*a),2);
                }
                else
                {
                    p.y += .08f+(.39f+h*2.89f)*Sin(PI*Pow(f,.73f));
                    p += right*(.41f*Sin(k+4.6f*age)+age*.32f);
                    float spin = k+(2+Rand(k+5)*5)*age;
                    float r = .057f+.119f*Rand(k+6);
                    var longEdge = (up*Cos(spin)+right*Sin(spin))*r;
                    var shortEdge = (up*Sin(spin)-right*Cos(spin))*(r*(.22f+.53f*Abs(Sin(1.51f*spin))));
                    var tint = i%3==0 ? new Color(.27f,1.22f,.49f,a) :
                               i%3==1 ? new Color(1.86f,.49f,.018f,a) : new Color(1.82f,1.11f,.15f,a);
                    Quad(p,shortEdge,longEdge,tint,5,k);
                    Puff(p,r*1.84f,Opacity(tint,.105f*a),2);
                }
            }

        }

        static float Ramp(float a,float b,float t) => SmoothStep(0,1,InverseLerp(a,b,t));
        static Color Opacity(Color tint,float a) => new(tint.r,tint.g,tint.b,a);

        // 굽은 뿌리가 지표를 뚫고 나오며 끝에서부터 흙 속으로 다시 잠긴다.
        void Grove(Vector3 center,Quaternion facing,float t,float life)
        {
            for (int i=0;i<10;i++)
            {
                float k = 13.4f+19.7f*i;
                var axis = facing*Radial(.28f+i*2.39996f+Rand(k)*.45f);
                var side = Vector3.Cross(Vector3.up,axis);
                float span = 3.11f+Rand(k+1)*1.88f;
                float rise = Ramp(-.48f+.18f*Rand(k+2),.24f+.12f*Rand(k+3),t);
                float sink = Ramp(.63f+.34f*Rand(k+4),1.88f,t);
                float h = .23f+.49f*Rand(k+5);
                float r = .139f+.126f*Rand(k+6);
                Vector3 At(float v)
                {
                    var p = center+axis*(.22f+span*v)+side*(.22f*Sin(k+v*8)+.102f*Sin(k+v*15)+.39f*v*Cos(k));
                    float flex = .39f+.36f*Sin(12*v+k)+.17f*Sin(22*v+k);
                    p.y = Ground(p)-.29f+(1-Ramp(.08f,.94f,sink+v*.29f))*(.28f+h*flex);
                    return p;
                }
                var a = At(0);
                var width = Vector3.zero;
                for (int j=1;j<=17;j++)
                {
                    float f = j/17f, x = f*rise;
                    var b = At(x);
                    var across = Vector3.Cross(b-a,camera.transform.position-a).normalized;
                    if (Vector3.Dot(across,width)<0) across = -across;
                    float radius = r*rise*(1-sink)*Pow(1-f,.68f)*(.95f+.16f*Sin(x*21+k));
                    var next = across*radius;
                    if (j==1) width=across*(r*rise);
                    var p = (a+b)*.5f;
                    p.y=Ground(p)+.045f;
                    float wave = .21f+.79f*(1-Ramp(0,.19f,Abs(.85f*x-(t+.13f))));
                    Quad(p,(b-a)*.88f,side*radius*2.37f,new Color(.025f,.009f,.001f,.83f*life),1,0);
                    Quad(p,axis*.64f,side*(.25f+radius*1.6f),
                        new Color(.21f,.95f,.48f,life*wave*.45f),2,0);
                    var bark = new Color(.39f+wave*.46f,.1f,.04f,1);
                    Point(a-width,-1,f-1/17f,8,k,bark);
                    Point(a+width, 1,f-1/17f,8,k,bark);
                    Point(b-next,-1,f,8,k,bark);
                    Point(b+next, 1,f,8,k,bark);
                    Face();
                    if (j%2==0)
                    {
                        var q = b+side*radius;
                        var leaf = (side*(j%4==0?1:-1)+Vector3.up*(.51f+Rand(k+j))).normalized;
                        float size = (.09f+.08f*Rand(k-j))*rise;
                        Quad(q+leaf*size,axis*size*.61f,leaf*size,new Color(.36f,.83f,.18f,life),5,k+j);
                    }
                    a=b;
                    width=next;
                }
                for (int j=0;j<7;j++)
                {
                    float seed = k+2.3f*j;
                    float age = t+.23f-Rand(seed)*.43f;
                    float f = age/(.4f+.54f*Rand(seed+1));
                    if (f<0 || f>1) continue;
                    var p = center+axis*(1.14f+Rand(seed+2)*1.56f+age*2.11f)+side*(Rand(seed+3)-.5f);
                    p.y = Ground(p)+4*f*(1-f)*(.228f+1.04f*Rand(seed+4));
                    var tilt = camera.transform.up*Cos(13*f+k)+camera.transform.right*Sin(13*f+k);
                    float r0 = (.03f+.077f*Rand(seed+5))*(1-Ramp(.72f,1,f));
                    Quad(p,tilt*r0,Vector3.Cross(camera.transform.forward,tilt)*r0*1.62f,
                        new Color(.226f,.097f,.028f,life),0,seed);
                }
            }
        }

        void Scorch(Vector3 center,Quaternion facing,float t,float life)
        {
            for (int i=0;i<10;i++)
            {
                float k=41.3f+i*13.51f;
                float p = Rand(k+2);
                float angle=i*2.39996f+.46f*p;
                var axis=facing*Radial(angle);
                var side=Vector3.Cross(Vector3.up,axis);
                float growth=Ramp(-.53f+.13f*p,.106f+.27f*Rand(k+3),t);
                float heat=life*(1-Ramp(.28f+.68f*p,1.76f,t));
                var from=center+axis*.47f+side*(.81f*Sin(k));
                float radius=2.81f+2.09f*Rand(k+4);
                for(int j=1;j<=8 && growth*8>j-1;j++)
                {
                    float u=j/8f, s=k+13*j;
                    var to=center+axis*(.47f+radius*u)+side*(.84f*Sin(k+u*3.56f)+(Rand(s)-.5f)*.65f);
                    to.y=Ground(to)+.052f;
                    var point=Vector3.Lerp(from,to,Clamp01(8*growth-j+1));
                    float width=(1.29f-u)*(.069f+.147f*Rand(s+1));
                    float pulse=heat*(.5f+.38f*Rand(s+3)+.14f*Sin(11*t+s));
                    Scar(from,point,width,life,pulse,s);
                    if ((j==4 || j==6) && growth>u)
                    {
                        var end = to + (side*(Rand(s+2)>.5f?.65f:-.65f)+axis*.34f)*(.56f+.78f*Rand(s+4));
                        end.y=Ground(end)+.04f;
                        Scar(to,Vector3.Lerp(to,end,Ramp(u,u+.082f,growth)),width*.58f,life,pulse*.79f,s+5);
                    }
                    if (j==4+i%4 && growth>u)
                    {
                        float hot=Ramp(u,u+.091f,growth)*heat;
                        if (hot>.02f) Pyre(to,.33f+.27f*Rand(k),t,k,.76f*hot,Draft(t));
                    }
                    from=to;
                }
            }
        }

        void Scar(Vector3 from,Vector3 to,float width,float life,float heat,float k)
        {
            var side=Vector3.Cross(Vector3.up,to-from).normalized;
            var a=from;
            for(int i=1;i<=3;i++)
            {
                float s=k+11.16f*i;
                var b=Vector3.Lerp(from,to,i/3f)+side*(i==3?0:(Rand(s)-.5f)*width*1.43f);
                var m=(a+b)*.5f;
                var edge=(b-a)*.69f;
                var across=side*width*2.51f;
                Quad(m,edge*1.72f,across*1.18f,new Color(.011f,.005f,.007f,.74f*life),1,0);
                Quad(m,edge*1.44f,across*.92f,new Color(2.02f,.088f,.002f,.39f*heat),2,0);
                float g=heat*(.79f+.51f*Rand(s+1));
                var tint=new Color(g,1.44f,0,life);
                Quartz(a,b,across,across*.99f,(i-1)/3f,i/3f,k,tint,tint);
                a=b;
            }
        }
    }
}
