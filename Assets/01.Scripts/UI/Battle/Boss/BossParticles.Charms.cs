using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossParticles
    {
        // 비늘과 잎에 남은 금빛이 뒤늦게 솟아 가슴으로 모인다.
        void Surge(Vector3 center,Vector3 chest,float t,float life,bool second,bool fire)
        {
            var x=camera.transform.right; var y=camera.transform.up;
            var core=chest+TowardEye(chest)*(fire?1.29f:1.13f);
            var shade=fire?new Color(3.54f,1.28f,.073f):new Color(2.38f,1.36f,.089f);
            var light=new Color(4.57f,2.41f,.47f);
            float beat=1-Ramp(.021f,.23f,Abs(t-.78f));
            int arms=second?6:4;
            float r=second?1.13f:.93f;
            for(int j=0;j<arms;j++)
            {
                float k=j*24.4f+31.16f;
                float theta=2.4f*j+.34f*Rand(k);
                float span=r*(1.73f+1.12f*Rand(k+3));
                var at=center+Radial(theta)*span;
                at.y=Ground(at)+.071f;
                Quad(at,Vector3.right*1.24f,Vector3.forward*.86f,Opacity(shade,life*.108f),2,0);
                float age=Clamp01((t-Rand(k+1)*.38f)/(.91f+.37f*Rand(k+4)));
                float phase=1-Pow(1-age,1.54f);
                float energy=Sin(PI*age);
                Vector3 prev=default,edge=default;
                const int count=25;
                for(int i=0;i<=count;i++)
                {
                    float f=i/(float)count;
                    float v=Clamp01(phase*.75f+f*.66f-.167f);
                    float a=theta+v*(2.7f+Rand(k+1)*2.19f)+.17f*Sin(3.41f*t+5*v);
                    var p=Vector3.Lerp(center,core,v)+Radial(a)*span*(1-Pow(v,1.81f));
                    p.y+=.43f*Sin(PI*v)+.07f*Sin(11*v)*Sin(PI*v);
                    float alpha=life*energy*Ramp(.008f,.078f,v)*(1-Ramp(.94f,1,v));
                    var tint=Color.Lerp(shade,light,f*f);
                    tint.a=alpha*(.39f+.53f*f);
                    if(i>0 && (p-prev).sqrMagnitude>.00001f)
                        Strand(prev,p,(i-1)/(float)count,f,ref edge,r*(.15f+.14f*Sin(PI*f)),k,tint);
                    if(!fire && i%4==2)
                    {
                        var blade=(Radial(a+.96f)+Vector3.up)*(.126f*r);
                        Quad(p,Vector3.Cross(blade,camera.transform.forward)*.49f,blade,
                            new Color(1.42f,.78f,.093f,alpha),5,k+i);
                    }
                    if(i%4==0) Puff(p,r*.236f,Opacity(shade,.19f*alpha),2);
                    if(i==count)Flare(p,.34f*r,light,alpha*.91f);
                    prev=p;
                }
            }
            int n=second?85:56;
            for(int i=0;i<n;i++)
            {
                float k=i*16.789f+.49f;
                float u=Repeat(Rand(k+2)+t*(.51f+.64f*Rand(k+3)),1);
                float theta=i*2.4f+u*1.16f;
                var dir=Radial(theta);
                float size=(.91f+1.42f*Rand(k+1))*r;
                var p=center+dir*size*(1-u*.42f)+Vector3.up*(.19f+u*(2.37f+1.94f*Rand(k+7))*r);
                float f=life*Sin(u*PI);
                var axis=(Vector3.up+Radial(theta+1.36f)*.37f);
                if(i%5==0)
                {
                    if(!fire)Quad(p,dir*.054f,axis*.149f,Opacity(shade,f*.62f),5,k);
                    else Quad(p,x*.057f,axis*.092f,new Color(.71f,u,.3f,f*.84f),16,k);
                    Puff(p,.19f,Opacity(light,f*.29f),2);
                }
                else
                {
                    float h=.018f+.03f*Rand(k+6);
                    Quad(p,axis*(h*(1.4f+3.1f*Rand(k+5))),x*h*.63f,Opacity(shade,f*.94f),9,k);
                }
            }
            // 모인 빛은 가슴에서 바깥으로 빠르게 퍼진 뒤 잔광만 남긴다.
            if(t>.66f)
            {
                for(int j=0;j<(second?41:24);j++)
                {
                    float k=23.57f+j*31.73f;
                    float g=Clamp01((t-.66f-Rand(k)*.17f)/(.39f+.59f*Rand(k+.7f)));
                    if(g<=0||g>=1)continue;
                    var dir=(x*Sin(k)+y*Cos(k)+Vector3.up*.41f).normalized;
                    float dist=r*(1-Exp(-4.1f*g))*(.71f+Rand(k+2)*1.54f);
                    var p=core+dir*dist-Vector3.up*.36f*g*g;
                    Ray(p-dir*(.016f+.33f*(1-g)*(1-g)),p,.028f,Opacity(light,life*Sin(PI*g)*.68f));
                }
            }
            Puff(core,r*(.81f+.36f*beat),Opacity(shade,life*(.11f+.18f*beat)),2);
            Flare(core,(.39f+.67f*beat)*r,light,life*(.43f+beat*.43f));
        }

        void Mirrors(Vector3 center,Vector3 chest,float t,float life,bool second)
        {
            var side=camera.transform.right; var up=camera.transform.up;
            var middle=Vector3.Lerp(center+Vector3.up*2.17f,chest,.32f);
            var eye=TowardEye(middle);
            var violet=new Color(1.11f,.246f,3.14f);
            var bright=new Color(2.96f,1.47f,4.21f);
            float size=second?1.23f:1;
            int n=second?21:13;
            for(int i=0;i<n;i++)
            {
                float k=18.261f+i*16.664f;
                float rad=2.4f*i+.57f*Rand(k)+t*.49f;
                float fan=Ramp(.01f+Rand(k)*.17f,.49f,t)*(1-Ramp(1.26f,1.86f,t));
                var axis=(side*Cos(rad)+up*Sin(rad));
                var tangent=(up*Cos(rad)-side*Sin(rad));
                float focal=2.02f+.77f*Rand(k+2);
                float cusp=Sin(k+3.11f*t);
                float depth=Sin(rad*3+k)*.88f;
                var p=middle+(axis*(focal+.09f*cusp)*(.61f+.39f*fan)+eye*depth)*size;
                p+=Vector3.up*.16f*Sin(3*t+k);
                float spin=rad*.92f+.83f*Sin(t*2.4f+k);
                var longEdge=(up*Cos(spin)+side*Sin(spin))*(.23f+.39f*Rand(k+5))*size;
                var across=Vector3.Cross(longEdge,camera.transform.forward)*(.33f+.28f*Abs(cusp));
                longEdge+=eye*(.41f*cusp);
                float elapsed=t-(.39f+Rand(k+4)*.72f);
                float flash=1-Ramp(.008f,.121f,Abs(elapsed));
                float a=life*fan;
                var plane=new Color(flash,0,refract?1:0,a);
                Quad(p,across*fan,longEdge*fan,plane,18,k);
                Puff(p,.71f*size,Opacity(violet,(.119f+.32f*flash)*a),2);
                if(i%3!=0)
                {
                    var offset=(longEdge*.71f+across*1.23f);
                    Quad(p+offset*fan,across*.41f,-longEdge*.29f,plane,18,k+3.7f);
                    continue;
                }
                // 각 접점에서 바깥에서 들어온 가는 빛의 진행 방향을 꺾는다.
                var inward=(-axis*.94f+tangent*.64f).normalized;
                var reflected=(axis*.72f+tangent*.83f).normalized;
                if (Abs(elapsed)<.27f)
                {
                    for(int j=0;j<8;j++)
                    {
                        float e=elapsed-j*.009f;
                        var velocity=e<0?inward:reflected;
                        var q=p+velocity*(8.47f*e);
                        float fade=a*(1-j/8f)*(1-Ramp(.06f,.24f,Abs(e)));
                        Ray(q-velocity*.136f,q,.031f+.038f*flash,Opacity(bright,fade));
                    }
                }
                Flare(p,.83f*size,bright,flash*a);
            }
            for(int i=0;i<(second?39:24);i++)
            {
                float k=i*31.17f+6.2f;
                float f=Repeat(.81f*t+Rand(k+7),1);
                var p=middle+(side*Sin(k+f)+up*Cos(k+f))*size*(1.62f+1.53f*Rand(k));
                float w=.022f+.029f*Rand(k+1);
                Puff(p,w,Opacity(bright,life*Sin(f*PI)),2);
            }
        }

        // 미공개일 때는 항상 같은 연무만 쓴다. 예정 행동이나 표시되지 않은 수치를 읽지 않는다.
        void Hush(Vector3 center,float t,float life,bool second)
        {
            var x=camera.transform.right;var y=camera.transform.up;
            float scale=second?1.19f:1;
            var tint=new Color(.46f,.652f,.786f);
            for(int j=0;j<(second?41:29);j++)
            {
                float k=j*19.86f+1;
                float f=Repeat(.43f*t+Rand(k+4),1);
                float theta=k+f*3.91f;
                float h=.29f+f*3.13f;
                var p=center+Radial(theta)*(1.3f+Rand(k+2)*1.26f)*scale+Vector3.up*h;
                float a=life*Sin(PI*f);
                if(j%2==0)
                {
                    Quad(p,x*1.49f*scale,y*.86f,new Color(.037f,.063f,.092f,a*.74f),3,k);
                    Puff(p,.81f,Opacity(tint,a*.063f),2);
                }
                var blade=(x*Cos(theta)+y*Sin(theta))*(.066f+.113f*Rand(k-2));
                Quad(p,Vector3.Cross(camera.transform.forward,blade)*.48f,blade,Opacity(tint,a*.86f),5,k);
            }
            for(int j=0;j<(second?5:3);j++)
            {
                float k=3.56f+19.612f*j;
                float phase=Repeat(t*.43f+Rand(k),1);
                var side=Vector3.zero;var old=Vector3.zero;
                for(int i=0;i<=20;i++)
                {
                    float u=i/20f;
                    float a=phase*3.71f+u*2.43f+k;
                    float h=.38f+u*.97f+.42f*Sin(a)+phase*1.69f;
                    var p=center+Radial(a)*scale*(1.94f+.218f*Sin(a*3.04f))+Vector3.up*h;
                    if(i>0)Strand(old,p,(i-1)/20f,u,ref side,.34f,k,Opacity(tint,life*Sin(PI*phase)*.36f));
                    old=p;
                }
            }
        }
        internal void Lock(Vector3 origin,Quaternion yaw,bool released,float age,int left,bool second)
        {
            float life=Ramp(0,.061f,age)*(1-Ramp(released?.48f:.26f,released?1.03f:.63f,age));
            if(life<=0)return;
            var at=origin+yaw*Vector3.forward*1.18f;
            float pull=Ramp(0,.18f,age);
            float crash=Ramp(.16f,.53f,age);
            float r=(released?2.83f-.51f*pull+.68f*crash:1.93f+.24f*left+.27f*(1-pull))*(second?1.15f:1);
            int count=released?30:20;
            for(int i=0;i<count;i++)
            {
                float k=7.71f+19.17f*i;
                float theta=PI*2*i/count+.24f;
                var dir=Radial(theta);
                var side=Vector3.Cross(dir,Vector3.up);
                var p=at+dir*r;
                p.y=Ground(p)+.151f;
                var n=p;
                float split=released?Clamp01((age-.15f-Rand(k)*.131f)/.65f):0;
                float height=4*split*(1-split);
                if (released) n+=Vector3.up*(.29f*pull+height*(.29f+Rand(k+4)*1.14f))+dir*split*(.56f+Rand(k+9)*1.28f);
                float a=life*(released||i%10<left?.93f:.47f);
                var span=side*PI*r/count*(1.07f+.25f*height);
                var lift=Vector3.up*.146f*Cos(k*split)+dir*.127f*(i%2==0?1:-1);
                var prev=n+span;
                float hot=left<=1||released?.244f:.73f;
                for(int j=1;j<=10;j++)
                {
                    float f=j*.2f*PI;
                    var q=n+span*Cos(f)+lift*Sin(f);
                    float h=.5f+.49f*Sin(k+f+age*8.73f);
                    Ray(prev,q,.041f,new Color(.67f+h*1.82f,.12f+hot*h,.042f,a));
                    prev=q;
                }
                if(i%2==0)
                {
                    Quad(p,dir*.37f,side*.61f,new Color(2.16f,.14f,.014f,life*.26f),2,k);
                    float shine=1-Ramp(.01f,.123f,Abs(age-.16f-.11f*Rand(k+2)));
                    Flare(n,.36f,new Color(3.21f,.73f,.094f),shine*life);
                }
                if(released)
                {
                    var q=n+Vector3.up*height*.57f+side*split;
                    Ray(n,q,.027f,new Color(4.69f,.64f,.03f,height*life));
                    Puff(q,.073f,new Color(3.69f,1.52f,.154f,height*life),2);
                }
            }
        }
    }
}

