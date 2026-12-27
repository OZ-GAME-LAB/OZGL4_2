using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossParticles
    {
        // 카메라가 흔들려도 덩굴은 첫 전투 시점의 지형에 붙어 있다.
        const int Tributaries=18, Steps=14;
        Vector3[,] veins;
        Vector3 rightBank, farBank, center;
        readonly Vector3[] banks=new Vector3[42];

        internal void Survey(Vector3 origin,Quaternion yaw)
        {
            rightBank=Vector3.ProjectOnPlane(camera.transform.right,Vector3.up).normalized;
            farBank=Vector3.Cross(rightBank,Vector3.up);
            center=origin+yaw*Vector3.forward*4.46f;
        }
        Vector3 Bed(float x,float z)
        {
            var p=center+rightBank*x+farBank*z;
            p.y=Ground(p)+.055f;
            return p;
        }
        void TraceBank()
        {
            veins=new Vector3[Tributaries,Steps+1];
            for(int i=0;i<Tributaries;i++)
            {
                float k=i*12.31f+4.92f;
                float sign=(i%2==0?-1:1);
                float u=(i/2+.59f*Rand(k))*1.0f/9;
                float a=(u-.49f)*PI;
                float x=Sin(a)*11.49f+1.48f;
                float z=Cos(a)*sign*(sign>0?8.65f:7.54f);
                float reach=.26f+.29f*Rand(k+2);
                for(int j=0;j<=Steps;j++)
                {
                    float v=j/(float)Steps;
                    float drift=.44f*Sin(7*v+k)+.56f*(Rand(k+j)-.5f)+.92f*Sin(v*3.2f)*Cos(k);
                    float path=1-reach*v+.03f*Rand(k+7*j);
                    veins[i,j]=Bed(x*path+drift*Cos(a),z*path-drift*Sin(a)*sign);
                }
            }
            for(int j=0;j<banks.Length;j++)
            {
                float k=36.35f+13.9f*j;
                float x=-8.7f+21.7f*Rand(k+1),z=(j%2==0?-1:1)*(5.66f+3.51f*Rand(k+2));
                if(j>=31){x=(j%3==0?-7.72f:10.25f)+(Rand(k+2)-.5f)*2.38f;z=12*Rand(k+1)-6;}
                banks[j]=Bed(x,z);
            }
        }

        internal Vector3 Altar(float x,float z)=>Bed(x,z);

        internal void Glen(float age,float life,bool quiet)
        {
            if (life<=0) return;
            if (veins==null) TraceBank();
            var right=camera.transform.right;
            var up=camera.transform.up;
            float t=quiet?2.8f:age;
            var tint=new Color(.033f,.74f,.39f);
            float cover=quiet?.61f:1;
            for(int row=0;row<Tributaries;row++)
            {
                float seed=12.421f*row+33.36f;
                float spread=Ramp(-.56f+.58f*Rand(seed),1.41f+Rand(seed+3),age);
                if(spread<=0) continue;
                float pulse=Repeat(.183f*t+Rand(seed+4),1)*1.62f-.28f;
                float size=(.53f+.60f*Rand(seed+1))*cover;
                Vector3 old=Vector3.zero;
                for(int j=1;j<=Steps;j++)
                {
                    float k=seed+j*5.342f;
                    float start=(j-1)/(float)Steps;
                    if (start>spread) break;
                    float u=j/(float)Steps;
                    float f=Clamp01((spread-start)*Steps);
                    float pressure=1-Ramp(.015f,.31f,Abs(u-pulse));
                    var a=veins[row,j-1];
                    var b=Vector3.Lerp(a,veins[row,j],f);
                    var edge=(b-a);
                    var side=Vector3.Cross(Vector3.up,edge).normalized;
                    var m=(a+b)*.5f;
                    float width=size*(1.085f-u*.99f);
                    float glow=life*(.79f+.21f*Sin(3*t+k));
                    Quad(m,edge*.99f,side*width*.55f,new Color(.014f,.005f,.009f,life*.87f),1,0);
                    {
                        float high=.08f+.1f*Sin(k-3.2f);
                        Vector3 offset=Vector3.up*(.27f*width);
                        float thickness=(.18f+high*.27f)*width;
                        if (j==1) old=side*thickness;
                        var across=Vector3.Cross(edge,camera.transform.position-m).normalized*thickness;
                        if (Vector3.Dot(old,across)<0) across=-across;
                        Quad(m,edge*1.13f,side*(.57f+.17f*pressure),Opacity(tint,(.165f+.12f*pressure)*glow),2,0);
                        var c=new Color(.19f,.17f,.084f,life);
                        Point(a-old+offset,-1,start,8,seed,c);
                        Point(a+old+offset, 1,start,8,seed,c);
                        Point(b-across+offset,-1,u,8,seed,c);
                        Point(b+across+offset, 1,u,8,seed,c);
                        Face();old=across;
                        if(j%2==1)
                        {
                            var bud=b+offset+Vector3.up*thickness;
                            var axis=edge.normalized;
                            for(int l=-1;l<=1;l+=2)
                            {
                                float length=(.11f+.25f*Rand(k+l))*size*spread;
                                var leaf=(side*l+Vector3.up*(.42f+.67f*Rand(k+l*3))+axis*.6f).normalized*length;
                                Quad(bud+leaf,axis*length*.41f,leaf,new Color(.069f,.43f,.154f,life),5,k+l);
                            }
                            Puff(bud,.26f*size,new Color(.14f,1,.51f,glow*.37f),2);
                            Puff(bud,.047f*size,new Color(.46f,2.97f,1.5f,glow*.65f),2);
                        }
                    }
                }
            }
            for(int j=0;j<banks.Length;j++)
            {
                var at=banks[j];
                float k=14.1f+.9174f*j;
                float a=Ramp(-.95f+.56f*Rand(k),.34f+Rand(k+6),age)*cover*life;
                if(a<=0) continue;
                var radius=.73f+1.49f*Rand(k+2);
                bool behind=Vector3.Dot(at-center,farBank)>3.6f;
                {
                    var p=at+Vector3.up*(.34f+.24f*Sin(k+t*.51f))+rightBank*(Sin(k+t*.24f)*1.14f);
                    Quad(p,right*radius*1.68f,up*(radius*.5f),new Color(.038f,.293f,.243f,a*(behind?.51f:.41f)),3,k);
                    Quad(at,rightBank*radius,farBank*radius,new Color(.018f,.394f,.218f,a*.33f),2,k);
                    if(behind && j%4==1)
                    {
                        var top=at+Vector3.up*9.7f-rightBank*(2.74f+.81f*Sin(k+.21f*t));
                        Quad((at+top)*.5f,right*(.72f+Rand(k+2)*1.47f),(top-at)*.62f,
                            new Color(.23f,.91f,.83f,a*.26f),6,k);
                    }
                    for(int l=0;l<4;l++)
                    {
                        float s=k+l*2.8f;
                        var stalk=(rightBank*Sin(s)+farBank*Cos(s))*radius*.48f;
                        var bud=at+stalk;
                        float h=.13f+.31f*Rand(s);
                        var stem=Vector3.up*h+rightBank*(.064f*Sin(t+s));
                        Quad(bud+stem*.5f, right*h*.082f,stem*.59f,new Color(.21f,.69f,.47f,a),9,s);
                        var cap=bud+stem;
                        float w=.022f+.042f*Rand(s+2);
                        Puff(cap,w*5.5f,Opacity(tint,.57f*a),2);
                        Puff(cap,w,new Color(.58f,2.4f,1.1f,a),2);
                    }
                }
            }
            if(quiet)return;
            // 잎과 반딧불이는 각자 다른 주기로 태어나고 사라진다.
            for(int i=0;i<128;i++)
            {
                float k=i*13.41f+87.21f;
                float f=Repeat(t*(.12f+.34f*Rand(k))+Rand(k+2),1);
                float a=life*Ramp(0,.17f,f)*(1-Ramp(.74f,1,f));
                var at=banks[i%banks.Length];
                float breeze=t*.83f+k;
                float rot=f*7.22f+k;
                var pos=at+rightBank*(2.4f*(f-.27f)+.73f*Sin(breeze+6*f))+farBank*(.72f*Cos(k+t*.44f));
                if(i%3==0)
                {
                    pos+=Vector3.up*((1-f)*(2.63f+3.16f*Rand(k+3))+.29f*Sin(6*f+k));
                    float r=.058f+Rand(k+1)*.099f;
                    var leaf=(right*Sin(rot)+up*Cos(rot))*r;
                    var shortSide=(up*Sin(rot)-right*Cos(rot))*r*(.18f+.49f*Abs(Cos(breeze+rot)));
                    Quad(pos,shortSide,leaf,i%2==0?new Color(.18f,.79f,.41f,a):new Color(.92f,.51f,.136f,a),5,k);
                }
                else
                {
                    pos+=Vector3.up*(.33f+2.58f*Rand(k+1)+.44f*Sin(breeze+4*f));
                    float r=(.031f+Rand(k+5)*.046f)*(.77f+.23f*Cos(breeze+rot));
                    Puff(pos,r*4,new Color(.38f,1.91f,.54f,a*.23f),2);
                    Puff(pos,r,new Color(2.21f,3.84f,.87f,a),2);
                }
            }
        }
    }
}
