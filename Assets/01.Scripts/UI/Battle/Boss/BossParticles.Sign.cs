using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossParticles
    {
        // 전투 브레스의 위턱과 아래턱 기준점. 머리의 실제 자세와 광폭화 배율을 함께 따른다.
        internal static Vector3 Muzzle(Transform head,Transform jaw)
        {
            if (!jaw) return head.TransformPoint(0,.144f,.432f);
            float s=Vector3.Distance(head.position,jaw.position)/(.155f*.9027f);
            var front=head.position+head.rotation*new Vector3(0,.08679f,.499944f)*s;
            var lower=jaw.position+jaw.rotation*new Vector3(0,-.329856f,-.084666f)*s;
            return Vector3.Lerp(front,lower,.44f);
        }

        internal void Sign(Vector3 origin,Quaternion yaw,bool fire,Transform head,Transform jaw,Transform heart,
            Transform left,Transform right,string action,float t,bool second)
        {
            float life=Ramp(.006f,.21f,t)*(1-Ramp(1.07f,1.93f,t));
            if (life<.002f) return;
            var foot=origin+yaw*Vector3.forward*(fire?1.27f:.13f);
            foot.y=Ground(foot)+.081f;
            var core=heart?heart.position:foot+Vector3.up*2.4f;
            int first=colors.Count;
            switch(action)
            {
                case "공격":
                case "강공격":
                    bool heavy=action=="강공격";
                    if (fire && head)
                    {
                        var mouth=Muzzle(head,jaw);
                        DrawBreath(mouth,yaw*Vector3.forward,t,life,heavy,second);
                        if(heavy) Backdraft(foot,yaw,mouth,t,life,second);
                    }
                    if(!fire && left)
                    {
                        Bough(left.position,yaw,t,life,heavy,second,1);
                        if(heavy && right)Bough(right.position,yaw,t,life,true,second,-1);
                        if(heavy)Fault(foot,yaw,t,life,second);
                    }
                    break;
                case "방어":Mantle(foot,yaw,t,life,second,fire);break;
                case "공격 강화":Surge(foot,core,t,life,second,fire);break;
                case "반사":Mirrors(foot,core,t,life,second);break;
                case "행동 미공개":Hush(foot,t,life,second);break;
            }
            if(!fire)GroveTone(first,action,second);
        }

        // 숲의 색 보정을 받는 예고의 발광색만 조절한다. 땅과 나무껍질에는 색 대신 모양을 담은 값이 있다.
        void GroveTone(int from,string action,bool second)
        {
            Color tint=action switch
            {
                "방어"=>second ? new Color(2.24f,.64f,1.78f) : new Color(1.71f,.78f,1.57f),
                "공격 강화"=>second ? new Color(1.11f,.918f,.77f) : new Color(1.01f,.92f,.64f),
                "행동 미공개"=>second ? new Color(1.65f,1.03f,.95f) : new Color(1.13f,1,.94f),
                _=>second ? new Color(1.31f,.271f,.516f) : new Color(1,.61f,.68f)
            };
            for(int i=from;i<colors.Count;i++)
            {
                int kind=(int)data[i].z;
                if(kind==2 || kind==9 || kind==15 || kind==5 && action!="방어")
                    colors[i]*=tint;
            }
        }

        Vector3 TowardEye(Vector3 p)=>(camera.transform.position-p).normalized;
        void Ray(Vector3 p,Vector3 q,float width,Color tint)
        {
            Vector3 edge=q-p;
            var broad=Vector3.Cross(edge,camera.transform.forward).normalized*width;
            Quad((p+q)*.5f,edge*.608f,broad,tint,9,0);
        }
        internal void PollenKnot(Vector3 p, float grip, float t)
        {
            var look = camera.transform;
            float bloom = Sin(PI * grip);
            var gold = new Color(1.82f,1.08f,.16f);
            Puff(p + look.forward * .45f, .97f, Opacity(new Color(.48f,1,.073f),(.26f + bloom) * grip), 2);
            Flare(p - look.forward * .36f, .31f + bloom * .42f, gold, grip * (.13f + .067f*Sin(t*4) + bloom));
            for(int i=0;i<7;i++)
            {
                float angle = i * 2.327f + t * .66f;
                float age = Repeat(t * .76f + Rand(i),1);
                var branch = look.right * Cos(angle) + look.up * Sin(angle);
                var point = p + branch * (.48f + .24f * age) + Vector3.up * .15f * age;
                Puff(point, .054f, Opacity(gold, grip * Sin(PI*age) * .89f), 2);
            }
        }

        void Flare(Vector3 p,float radius,Color tint,float a)
        {
            if(a<=.004f)return;
            var x=camera.transform.right;var y=camera.transform.up;
            Puff(p,radius*.87f,Opacity(tint,a*.42f),2);
            Ray(p-x*radius,p+x*radius,.038f*radius,Opacity(tint,a*.75f));
            Ray(p-y*radius*.42f,p+y*radius*.42f,.051f*radius,Opacity(tint,a*.59f));
            Puff(p,radius*.154f,new Color(4.6f,3.5f,2.05f,a),2);
        }
        void Strand(Vector3 a,Vector3 b,float lo,float hi,ref Vector3 edge,float size,float k,Color tint)
        {
            var w=Vector3.Cross(b-a,camera.transform.forward).normalized*size;
            if(edge.sqrMagnitude<1e-8f) edge=w;
            if(Vector3.Dot(w,edge)<0) w=-w;
            Point(a-edge,lo,-1,15,k,tint);Point(a+edge,lo,1,15,k,tint);
            Point(b-w,hi,-1,15,k,tint);Point(b+w,hi,1,15,k,tint);Face();
            edge=w;
        }

        void DrawBreath(Vector3 mouth,Vector3 axis,float t,float life,bool heavy,bool second)
        {
            var x=camera.transform.right;
            var y=camera.transform.up;
            var p=mouth+TowardEye(mouth)*.059f;
            float charge=Ramp(.036f,heavy?.731f:.354f,t);
            float peak=1-Ramp(.029f,.245f,Abs(t-(heavy?.78f:.411f)));
            float size=(heavy?.91f:.571f)*(second?1.21f:1);
            float swell=(.43f+.52f*charge+.126f*peak)*size;
            float pressure=life*(.67f+.071f*Sin(t*15.31f)+.26f*peak);
            var orange=new Color(3.7f,.369f,.019f);
            var white=new Color(5.2f,1.82f,.176f);
            // 한 호흡에 바깥 연무와 가는 불티가 입으로 좁혀진다.
            int streaks=heavy?(second?8:5):3;
            for(int j=0;j<streaks;j++)
            {
                float k=4.79f+j*26.634f;
                float phase=Repeat((t*(.73f+Rand(k)*.45f)+Rand(k+1)),1);
                float opacity=pressure*Sin(phase*PI);
                float turn=j%3==0?-1:1;
                float arc=turn*(1.51f+Rand(k+.147f)*1.92f);
                float a=j*2.4f+turn*(.43f*Sin(t+k)+t*1.29f);
                var prev=Vector3.zero;var last=Vector3.zero;
                const int segments=14;
                for(int i=0;i<=segments;i++)
                {
                    float u=i/(float)segments;
                    float f=.39f*phase+.61f*u;
                    float angle=a+arc*f*(.63f+.37f*f);
                    float radius=size*(.15f+(1-f*f)*(1.09f+.94f*Rand(k+7)))*(1-.31f*charge);
                    var q=p+(x*Cos(angle)+y*Sin(angle)*.73f)*radius+axis*(1-f)*size*.69f;
                    if(i>0)
                    {
                        var col=Color.Lerp(orange,white,u*.69f);
                        col.a=opacity*(.24f+.59f*u);
                        Strand(prev,q,(i-1)/(float)segments,u,ref last,size*(.098f+.041f*Rand(k+6)),k,col);
                    }
                    if(i==segments)Puff(q,(.035f+.033f*Rand(k+1))*size,Opacity(white,opacity),2);
                    prev=q;
                }
            }
            int n=heavy?(second?69:47):23;
            for(int j=0;j<n;j++)
            {
                float k=5.63f+j*28.128f;
                float u=Repeat(t*(.81f+.96f*Rand(k))+Rand(k-2),1);
                float fade=life*Ramp(0,.21f,u)*(1-Ramp(.81f,1,u));
                float f=1-u*u;
                float theta=j*2.4f+1.67f*u+Rand(k);
                var dir=x*Cos(theta)+y*Sin(theta);
                var curve=y*Cos(theta)-x*Sin(theta);
                var drop=axis*size*.67f;
                var radial=(dir*(1.26f+.94f*Rand(k-7))+axis*.31f)*size;
                var q=p+radial*(.074f+f*.82f)+drop*f;
                var tangent=(curve*f*.57f-radial*(.37f+u)).normalized;
                float r=(.012f+.022f*Rand(k+7))*(heavy?1:.83f);
                var tint=Color.Lerp(new Color(1.04f,.047f,.003f),white,u);tint.a=fade;
                Quad(q,tangent*r*(1.3f+5*u),Vector3.Cross(tangent,camera.transform.forward)*r,tint,9,k);
                if (j%6==0)
                {
                    float w=size*(.27f+.17f*Rand(k+1));
                    Quad(q,x*w*1.3f,y*w,new Color(.41f,.092f,.024f,fade*.32f*f),14,k);
                }
                Puff(q,r*4.65f,Opacity(orange,fade*.29f),2);
            }
            // 중심에 짧고 뜨거운 심지만 남긴다. 얼굴 윤곽이 흰 원으로 덮이지 않도록 한다.
            Puff(p,swell*1.22f,new Color(2.68f,.16f,.008f,.34f*pressure),2);
            Puff(p,swell*(.41f+.052f*Sin(8*t)),new Color(.91f,.81f,.77f,life*.96f),20,1.94f);
            if (peak>.09f) Flare(p,swell*.52f,orange,peak*pressure*.53f);
        }

        void Backdraft(Vector3 center,Quaternion yaw,Vector3 end,float t,float life,bool second)
        {
            var forward=yaw*Vector3.forward;
            var right=yaw*Vector3.right;
            for(int j=0;j<(second?5:3);j++)
            {
                float k=16.6f+j*39.041f;
                float sign=j%2==0?-1:1;
                float radius=1.37f+Rand(k)*1.06f;
                var at=center+right*(sign*radius)-forward*(.41f+Rand(k+3));
                at.y=Ground(at)+.075f;
                var old=Vector3.zero;
                var side=Vector3.zero;
                float pulse=Repeat(t*.84f+.49f*j+.24f*Rand(k-2),1);
                for(int i=0;i<=19;i++)
                {
                    float u=i/19f;
                    float v=Clamp01(u*.71f+pulse*.29f);
                    var from=at+forward*v*3.89f+right*(sign*Sin(PI*v)*.68f);
                    var a=Vector3.Lerp(from,end,Pow(v,2.68f));
                    a.y+=.07f*Sin(13*v+k)+.48f*Sin(v*PI);
                    float heat=1-Ramp(.012f,.27f,Abs(u-(pulse*1.33f-.15f)));
                    if(i>0) Strand(old,a,(i-1)/19f,u,ref side,.18f+.27f*heat,k,
                        new Color(3.22f,.37f+.41f*heat,.026f,life*Sin(pulse*PI)*(.28f+.41f*heat)));
                    old=a;
                }
                var h=Ramp(.06f,.52f,t)*(1-Ramp(.86f,1.61f,t));
                Quad(at,forward*1.92f,right*.97f,new Color(3.4f,.21f,.014f,.23f*h),2,0);
                Pyre(at,.43f+.31f*Rand(k),t,k,h*.59f,.57f);
            }
        }

        void Bough(Vector3 hand,Quaternion yaw,float t,float life,bool heavy,bool second,int side)
        {
            var x=camera.transform.right;
            var y=camera.transform.up;
            float pulse=1-Ramp(.06f,.29f,Abs(t-(heavy?.68f:.37f)));
            float r=(heavy?.93f:.71f)*(second?1.23f:1);
            var core=hand+TowardEye(hand)*.454f;
            var citrine=new Color(3.94f,1.02f,.08f);
            float heat=life*(.73f+.27f*pulse);
            Puff(core,1.1f*r,new Color(2.41f,.41f,.03f,.28f*heat),2);
            for(int j=0;j<(heavy?9:6);j++)
            {
                float k=j*15.38f+side*3.87f;
                float theta=2.39996f*j+.17f*Sin(k+t*3);
                var outward=x*Sin(theta)+y*Cos(theta);
                var a=core+outward*(.14f+.27f*Rand(k))*r;
                var b=a;
                float length=r*(.44f+.38f*Rand(k+1))*Ramp(.035f,.42f,t);
                for(int i=1;i<=4;i++)
                {
                    float f=i*.25f;
                    b=a+outward*(.29f*length)+Vector3.Cross(outward,camera.transform.forward)*((Rand(k+8*i)-.5f)*r*.238f);
                    var tint=Color.Lerp(citrine,new Color(.77f,.065f,.02f),f);
                    Ray(a,b,.047f*(1.33f-f),Opacity(tint,heat*(1.14f-f*.56f)));
                    if(i==2||i==4)
                    {
                        var leaf=outward*(.078f+.11f*Rand(k+5))*r;
                        var tangent=Vector3.Cross(leaf,camera.transform.forward);
                        Quad(b+leaf*.65f,tangent*.46f,leaf*.93f,new Color(1.14f,.52f,.036f,life*.87f),5,k);
                    }
                    a=b;
                }
            }
            for(int j=0;j<(second?29:19);j++)
            {
                float k=54.1f+52.521f*j+18.39f*side;
                float f=Repeat(.84f*t+Rand(k+5),1);
                float u=1-f*f;
                float a=k+f*2.35f;
                var tip=core+(x*Sin(a)+y*Cos(a))*(.14f+u*r*(.6f+Rand(k)*.94f))-Vector3.up*(u*u*.47f);
                float w=(.036f+.053f*Rand(k+1))*r*(.26f+.74f*u);
                float shine=Sin(PI*f)*heat;
                var blade=(x*Sin(k+6*f)+y*Cos(k+6*f))*w;
                var breadth=Vector3.Cross(blade,camera.transform.forward);
                if (j%4==0)
                    Quad(tip,breadth*.78f,blade*1.49f,new Color(.21f,.073f,.012f,shine),21,k);
                else
                    Quad(tip,breadth*.57f,blade*1.73f,Opacity(citrine,shine*.85f),5,k);
                Puff(tip,w*2.3f,new Color(1.97f,.421f,.03f,shine*.28f),2);
            }
            Puff(core,.34f*r,new Color(3.12f,.94f,.087f,heat*.72f),2);
            Flare(core,.48f*r,citrine,heat*.76f);
        }
        void Fault(Vector3 at,Quaternion facing,float t,float life,bool second)
        {
            var x=camera.transform.right;
            var y=camera.transform.up;
            int count=second?29:19;
            for(int j=0;j<count;j++)
            {
                float k=j*29.142f+1.56f;
                var radial=facing*Radial(2.39996f*j+.57f*Rand(k-3));
                var p=at+radial*(1.02f+1.82f*Rand(k));
                p.y=Ground(p)+.097f;
                float f=Clamp01((t-.43f*Rand(k+1))/(1.04f+.44f*Rand(k-1)));
                float lift=Sin(PI*Pow(f,.74f));
                float height=lift*(second?1.81f:1.12f)*(.51f+.73f*Rand(k+5));
                var q=p+Vector3.up*height-radial*height*.14f;
                float r=(.044f+.164f*Rand(k+2))*lift*life;
                var tilt=x*Cos(3*f+k)+y*Sin(3*f+k);
                var side=Vector3.Cross(tilt,camera.transform.forward);
                var along=Vector3.Cross(radial,Vector3.up);
                Quad(p,radial*.49f,along*.33f,new Color(.019f,.011f,.003f,life*.66f),1,0);
                if(j%3==0)
                {
                    var end=p-radial*1.13f;
                    end.y=Ground(end)+.058f;
                    Quartz(p,end,along*.33f,along*.21f,0,1,k,
                        new Color(.82f,.96f,1,life*lift*.74f),new Color(.43f,.64f,1,life*.21f));
                    Quad(p+y*(.41f*lift),x*lift*.67f,y*lift*.44f,new Color(.19f,.108f,.052f,lift*life*.59f),3,k);
                }
                if(r<=.002f)continue;
                Quad(q,tilt*r,side*r*1.45f,new Color(.146f,.069f,.037f,life),21,k);
                Ray(q-side*r*.59f-tilt*r*.84f,q+tilt*r*.61f-side*r,.024f,new Color(2.28f,.46f,.042f,lift*life));
                // 지면에 닿은 빛은 돌 틈을 따라 눕혀 바닥에서 반으로 잘리지 않게 한다.
                Quad(p,radial*.6f,along*.339f,new Color(1.17f,.20f,.032f,lift*life*.187f),2,k);
                if(j%3==0) Puff(q-tilt*r,.15f,new Color(1.31f,.19f,.039f,lift*.57f),2);
            }
        }

        // 껍질은 땅 아래에서 갈라져 나오고 끝에 가는 새 가지가 난다.
        void Trunk(Vector3 from,Vector3 to,Vector3 tangent,Vector3 normal,float width,
            float time,float seed,float opacity,int steps, bool shoot)
        {
            var prev=from;
            var old=tangent*width;
            for(int j=1;j<=steps;j++)
            {
                float u=j/(float)steps;
                float bow=Sin(u*PI);
                var p=Vector3.Lerp(from,to,u)+normal*(width*bow*.39f)
                    +tangent*(width*bow*(.31f*Sin(seed+u*5.9f)+.13f*Cos(seed*.47f-u*3.06f)));
                float taper=1-.49f*u-.49f*Pow(u,3.2f);
                float twist=.47f*Sin(u*3.67f+seed);
                var cross=(tangent*Cos(twist)+normal*Sin(twist))*width*taper*(1+.09f*Sin(14*u+seed));
                float v=u*2-1;
                var shade=new Color(time,shoot?1:0,.21f+.63f*Rand(seed),opacity);
                Point(prev-old,-1,v-2f/steps,17,seed,shade);Point(prev+old,1,v-2f/steps,17,seed,shade);
                Point(p-cross,-1,v,17,seed,shade);Point(p+cross,1,v,17,seed,shade);Face();
                prev=p;old=cross;
            }
        }

        void Thorn(Vector3 at,Vector3 side,Vector3 normal,float height,float width,float k,
            float age,float alpha,float lit,bool second)
        {
            float unfold=Ramp(.19f,.53f,age)*(1-Ramp(1.15f,1.59f,age));
            float pulse=age*3.57f-1.3f;
            float deflection=Rand(k)>.5f?1:-1;
            var tip=at+Vector3.up*height-normal*(.22f*height)+side*(deflection*(.19f+.34f*Rand(k+6)));
            var eye=TowardEye(at);
            var plane=Vector3.Cross(Vector3.up,eye).normalized;
            var along=Vector3.Lerp(side,plane*(Vector3.Dot(side,plane)<0?-1:1),.34f).normalized;
            var foot=at-Vector3.up*.22f;
            Trunk(foot,tip,along,normal,width,pulse,k,alpha,11,false);
            int branches=second?3:2;
            for(int q=0;q<branches;q++)
            {
                float s=k+4.18f+q*7.63f;
                float h=.27f+.15f*q+.08f*Rand(s);
                float sign=(q%2==0?-1:1)*deflection;
                var root=Vector3.Lerp(foot,tip,h)+normal*(width*.23f);
                var top=root+(side*sign*(.38f+.38f*Rand(s+1))+Vector3.up*(height*(.24f+.19f*Rand(s+2)))
                              +normal*(.12f+.22f*Rand(s+4)))*unfold;
                if(unfold>.005f)
                    Trunk(root,top,along,normal,width*(.19f+.16f*Rand(s)),pulse-.31f,s,alpha*unfold,6,true);
                for(int l=0;l<3;l++)
                {
                    float r=s+l*4.261f;
                    float angle=sign*(l%2==0?1:-1);
                    var point=Vector3.Lerp(root,top,.6f+.19f*l);
                    float size=(.112f+.126f*Rand(r+1))*unfold;
                    var leaf=(along*angle*(.57f+.43f*Rand(r)) + Vector3.up*(.29f+.69f*Rand(r+4))+
                               normal*Sin(r+.7f*age)*.46f).normalized*size;
                    var axis=Vector3.Cross(leaf,camera.transform.forward);
                    var fresh=Color.Lerp(new Color(.027f,.128f,.061f),new Color(.211f,.53f,.156f),Rand(r+8));
                    Quad(point+leaf*.75f,axis*(.31f+.18f*Rand(r+3)),leaf,Opacity(fresh,alpha*.97f),5,r);
                }
                Puff(top,.14f,Opacity(new Color(.21f,1,.78f),unfold*alpha*(.11f+.32f*lit)),2);
            }
            var sap=new Color(.069f,1.19f,1.03f);
            Puff(tip,.32f,Opacity(sap,alpha*(.093f+.46f*lit)),2);
            if(deflection>0)Flare(tip,.26f,sap,alpha*lit);
        }

        void Mantle(Vector3 center,Quaternion yaw,float t,float life,bool second,bool fire)
        {
            var forward=yaw*Vector3.forward;
            var sx=yaw*Vector3.right;
            int layers=fire?second?3:2:1;
            var tint=fire?new Color(.127f,.68f,1.93f):new Color(.056f,.86f,.93f);
            for(int layer=0;layer<layers;layer++)
            {
                int count=fire?(second?13:11)-layer:(second?13:9);
                float radius=fire?2.41f:1.91f;
                for(int j=0;j<count;j++)
                {
                    float k=34.2f+27.159f*j+9.28f*layer;
                    float n=j/(count-1f)*2-1;
                    float theta=n*(fire?1.95f:1.81f)+.061f*(Rand(k+2)-.5f);
                    var normal=sx*Sin(theta)+forward*Cos(theta);
                    var side=sx*Cos(theta)-forward*Sin(theta);
                    float delay=.182f*(1-Abs(n))+.084f*layer+.081f*Rand(k+3);
                    float rise=Ramp(delay,delay+.324f,t);
                    float ebb=Ramp(1.09f+(.23f*Abs(n))+.058f*layer,1.67f+.18f*Rand(k+1),t);
                    float lit=1-Ramp(.016f,.23f,Abs(t-(delay+.326f)));
                    float alpha=rise*(1-ebb)*life;
                    if(alpha<.005f)continue;
                    var basePoint=center+normal*(radius+.38f*(1-rise)+.089f*layer+.067f*Rand(k));
                    if(!fire) basePoint+=normal*(.34f*(Rand(k+1)-.5f));
                    basePoint.y=Ground(basePoint)+.073f;
                    float size=fire?(.91f+.28f*Rand(k))*(second?1.18f:1):(1.16f+1.09f*Rand(k))*(second?1.17f:1);
                    float height=size*(rise+.073f*lit)*(1-.56f*ebb);
                    float width=radius*(fire?2.79f:2.41f)/(count-1);
                    var hue=fire?new Color(.148f,.63f,1.26f,.22f*alpha):new Color(.054f,.47f,.29f,.114f*alpha);
                    Quad(basePoint,side*width*1.71f,normal*.61f,hue,2,0);
                    if(fire)
                    {
                        var bottom=basePoint+Vector3.up*height*layer*.55f-normal*(.21f*layer);
                        var up=Vector3.up*height-normal*(height*.31f)+side*((Rand(k+7)-.5f)*.22f);
                        float turn=.63f*(1-rise)-.053f*lit+.28f*ebb;
                        var span=(side*Cos(turn)+normal*Sin(turn))*width*(1-.24f*Abs(n));
                        float glint=Ramp(delay,delay+.72f,t);
                        var c=new Color(0,glint,1,alpha*.95f);
                        Quad(bottom+up*.54f,span,up*.58f,c,16,k);
                        var tip=bottom+up*.95f+normal*.11f;
                        Puff(tip,width*.86f,Opacity(tint,alpha*(.079f+.39f*lit)),2);
                        if((j+layer)%3==1)Flare(tip,.38f,tint,alpha*lit);
                    }
                    else
                    {
                        Thorn(basePoint,side,normal,height,width*(1.07f+.19f*Rand(k+5)),
                            k,t-delay,alpha,lit,second);
                    }
                    for(int i=0;i<3;i++)
                    {
                        float u=Clamp01((t-delay-.24f-i*.051f)/.69f);
                        var dust=basePoint+normal*(u*(.51f+Rand(k+i)))+Vector3.up*(u*(1.73f+Rand(k+i+3)));
                        float w=alpha*Sin(u*PI);
                        Puff(dust,.037f,Opacity(tint,w),2);
                        Puff(dust,.14f,Opacity(tint,.28f*w),2);
                    }
                }
            }
        }
    }
}
