using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossParticles
    {
        // 공격 모션의 실제 점화 신호에 붙여 숨을 들이쉬는 짧은 순간만 보탠다.
        internal void FlashBreath(Transform head,Transform jaw,float t,bool second)
        {
            if (t>=.69f) return;
            var at=Muzzle(head,jaw);
            float a=Ramp(0,.156f,t)*(1-Ramp(.34f,.676f,t))*DepthGate(at);
            if (a<=.002f)return;
            var x=camera.transform.right;
            var y=camera.transform.up;
            float r=second?.42f:.31f;
            Puff(at,r*1.97f,new Color(3.07f,.249f,.013f,a*.291f),2);
            Puff(at,r*(.63f+.43f*Ramp(.05f,.33f,t)),new Color(1,.81f,.59f,a*.91f),20);
            for(int j=0;j<(second?25:13);j++)
            {
                float k=6.173f+j*36.138f;
                float u=Clamp01((t-.15f*Rand(k))/(.21f+.27f*Rand(k+1)));
                if(u<=0||u>=1)continue;
                float a0=j*2.4f+u*.82f;
                var dir=x*Sin(a0)+y*Cos(a0);
                float h=Sin(PI*u)*a;
                var p=at+dir*(.12f+(1-u*u)*r*(1.17f+Rand(k)*1.54f));
                Ray(p,p+dir*(.06f+.16f*u),.024f,new Color(5.1f,1.21f,.081f,h));
            }
        }

        // HitPresented 이벤트를 받아 체력 숫자가 뜬 지점의 지면에서만 반응한다.
        internal void ContactDust(Vector3 at,Quaternion yaw,bool fire,float t,bool second)
        {
            if (t<0 || t>1.28f) return;
            at.y=Ground(at)+.081f;
            var right=camera.transform.right;
            var up=camera.transform.up;
            var tint=fire?new Color(2.76f,.36f,.033f):new Color(1.34f,.66f,.21f);
            float wave=1-Exp(-7.31f*t);
            float level=second?1.14f:.87f;
            float life=Ramp(0,.036f,t)*(1-Ramp(.28f,1.28f,t));
            if (fire)
            {
                Quad(at,Vector3.right*(1.1f+wave*.86f),Vector3.forward*(1.37f+wave*.86f),new Color(.96f-t*.57f,0,0,life*.79f),19,7.71f);
                Quad(at,Vector3.right*(.6f+wave*1.18f),Vector3.forward*(1+wave*1.17f),Opacity(tint,life*.34f),2,0);
                // 충돌하면서 흩어진 불씨 중 몇 개가 바닥에 붙는다. 타격 수치와 캐릭터 앞은 비워 둔다.
                if(second && litBed)
                {
                    for(int j=0;j<4;j++)
                    {
                        float k=13.83f+52.16f*j;
                        float age=t-.038f-.17f*Rand(k);
                        if(age<=0)continue;
                        float a=life*Ramp(0,.119f,age)*(1-Ramp(.27f,.64f+.31f*Rand(k+1),age));
                        if(a<.005f)continue;
                        var direction=yaw*Radial((j%2==0?1:-1)*(.93f+.47f*j+.177f*Rand(k+5)));
                        var patch=at+direction*(.94f+.49f*Rand(k+3));
                        patch.y=Ground(patch)+.022f;
                        var tip=Vector3.up*(.61f+.53f*Rand(k-3));
                        float frame=Repeat(age*32+Rand(k+4)*64,64);
                        Quad(patch+tip*.409f,right*(.91f+.21f*Rand(k+7)),tip*.5f,
                            new Color(.87f,1,0,a*.94f),13,frame);
                        Quad(patch,right*.86f,Vector3.Cross(right,Vector3.up)*.65f,Opacity(tint,a*.23f),2,0);
                    }
                }
            }
            int count=second?53:32;
            for(int i=0;i<count;i++)
            {
                float k=18.746f+i*33.246f;
                var dir=yaw*Radial(i*2.39996f+.39f*Rand(k+1));
                float radius=(.54f+Rand(k+5)*1.74f)*level;
                float age=t-.108f*Rand(k+8);
                if(age<=0)continue;
                float u=age/(.53f+Rand(k+4)*.68f);
                if(u>=1)continue;
                float h=life*Ramp(0,.065f,u)*(1-Ramp(.47f,1,u));
                float travel=1-Exp(-4.24f*u);
                var p=at+dir*(.24f+radius*travel);
                p.y=Ground(p)+.081f;
                if(i%5==0)
                {
                    float span=(.34f+Rand(k+6)*.43f)*(.54f+u);
                    var smoke=fire?new Color(.184f,.071f,.043f,.54f*h):new Color(.281f,.174f,.081f,.66f*h);
                    Quad(p+Vector3.up*span*.37f,right*span,up*span*.66f,smoke,3,k);
                    continue;
                }
                float y=(.25f+Rand(k+9)*1.1f)*4*u*(1-u)*level;
                float w=(.019f+Rand(k-4)*.06f);
                var q=p+Vector3.up*y;
                if(fire||i%3==0)
                {
                    var slope=(dir*(1-travel)*6+Vector3.up*(1-2*u)).normalized;
                    float length=w*(.94f+3.91f*(1-travel));
                    Quad(q,slope*length,Vector3.Cross(slope,camera.transform.forward).normalized*w*.42f,
                        new Color(fire?5.61f:2.27f,.49f+1.36f*(1-u),.061f,h),9,k);
                    Puff(q,w*2.48f,Opacity(tint,h*.32f),2);
                }
                else
                {
                    var spin=(up*Sin(8*u+k)+right*Cos(8*u+k))*w;
                    var side=Vector3.Cross(camera.transform.forward,spin);
                    Quad(q,side*.76f,spin*1.2f,new Color(.131f,.077f,.038f,h),21,k);
                    Quad(p,dir*w*2.04f,Vector3.Cross(dir,Vector3.up)*w*1.33f,new Color(.013f,.007f,.004f,.65f*h),1,k);
                }
            }
        }
    }
}
