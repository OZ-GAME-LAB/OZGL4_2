using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    internal sealed partial class BernOath
    {
        // Each chip is a solid with an irregular outline and a bevel. Keep the silhouette
        // readable when the camera drops below the raised paving.
        void Chip(Vector3 p, Quaternion rot, float size, float thickness, float aspect, int i, float light, float floor = float.NegativeInfinity)
        {
            if (size < .003f) return;
            int start = vertices.Count;
            var tint = new Color(Seed(i), light, 0, 1);
            for (int k = 0; k < 6; k++)
            {
                float a = (k + .447f*Seed(i*7+k))*PI/3;
                float scale = size * (.57f + .589f*Seed(i*19+k));
                var d = new Vector3(Cos(a),0,Sin(a)*aspect)*scale;
                stone[k] = p + rot * (d*(.719f+.19f*Seed(569+i+k)) + Vector3.up*thickness);
                stone[k+6] = p + rot * d;
            }
            var down=rot*Vector3.down*(thickness*3.773f);
            float minY=float.PositiveInfinity;
            for(int k=0;k<6;k++)
            {
                stone[k+12]=Vector3.Lerp(p,stone[k+6],.88f)+down;
                minY=Min(minY,Min(stone[k].y,Min(stone[k+6].y,stone[k+12].y)));
            }
            float correction=Max(0,floor-minY);
            for(int k=0;k<18;k++)
                Vertex(stone[k]+Vector3.up*correction,Vector3.zero,3,tint);
            for (int k = 1; k < 5; k++)
            {
                Face(start,start+k+1,start+k);
                Face(start+12,start+k+12,start+k+13);
            }
            for (int k = 0; k < 12; k++)
            {
                int a = start + k, b = k%6==5 ? a-5 : a+1;
                Face(a,b,b+6);
                Face(a,b+6,a+6);
            }
        }

        // Keep the contact patch with the moving slab. It grows softer as
        // the two separate, then tightens again on the first bounce.
        readonly Vector4[] landings = new Vector4[64];

        // Piecewise ballistic flight with a loss of energy at each bounce.
        // Sample by elapsed time to keep the contact point stable on replay and fast-forward.
        void Stones(Vector3 hero, float t)
        {
            const float gravity=23.7f;
            for(int i=0;i<landings.Length;i++)
            {
                landings[i]=Vector4.zero;
                float u=Seed(i+317), q=Seed(i+538), k=Seed(i+172);
                float v=Seed(i+453), w=Seed(i+16);
                float a=i*2.39996f;
                var d=side*Cos(a)+axis*Sin(a);
                float z=i<36 ? 0 : (q-.689f)*10.38f;
                float age=t-.033f*Abs(z)-.016f-.223f*w*w;
                float settle=1-Rise(2.017f+.409f*u,2.649f+.266f*q,t);
                if(age<=0||settle<=0) continue;
                float size=(.091f+.292f*Pow(u,1.79f))*(i<36?1.1f:.88f);
                float duration=.362f+.619f*k;
                float elastic=.294f+.159f*v;
                float speed=(1.89f+5.62f*w*w)/(duration+.507f);
                float left=age, radial=.276f, spin=0;
                float turn=243+449*v;
                int bounces=0;
                for(;bounces<3&&left>=duration;bounces++)
                {
                    radial+=duration*speed;
                    spin+=turn*duration;
                    left-=duration;
                    duration*=elastic;
                    speed*=.743f;
                    turn=Lerp(turn,speed*Rad2Deg/(size*1.179f),.433f);
                }
                bool rolling=bounces==3;
                float travel=rolling?speed*(1-Exp(-3.61f*left))/3.61f:left*speed;
                radial+=travel;
                spin+=rolling?travel*Rad2Deg/(size*1.179f):left*turn;
                float lift=rolling?0:.5f*gravity*left*(duration-left);
                var at=hero+axis*z+d*radial;
                var tangent=Vector3.Cross(Vector3.up,d);
                var rot=Quaternion.AngleAxis(spin,tangent)*Quaternion.Euler(37*q,u*457,151*w);
                float show=Rise(0,.071f,age)*settle;
                float floor=at.y+lift+size*(show-1)*2.67f;
                at.y=floor+.136f*size;
                Chip(at,rot,size,size*(.149f+.179f*v),.64f+.637f*q,i+300,Exp(-.89f*age)*settle,floor);
                landings[i]=new Vector4(at.x,at.z,size*show*1.49f,lift);
            }
            if(t>1.777f)return;
            for(int i=0;i<218;i++)
            {
                float q=Seed(i+3), v=Seed(i+834), k=Seed(i+623);
                float a=2.39996f*i;
                var d=side*Cos(a)+axis*Sin(a);
                float age=t-.012f-.165f*q-.125f*k*k;
                if(age<=0)continue;
                float loft=3.28f+9.381f*v;
                float duration=2*loft/gravity;
                float bounce=Max(0,age-duration);
                float h=bounce>0 ? bounce*(.326f*loft-.5f*gravity*bounce) : age*(loft-.5f*gravity*age);
                Vector3 pos=hero+d*(.157f+(2.127f+k*8.77f)*(age-.47f*bounce));
                pos.y+=h;
                if (pos.y<hero.y-.16f) continue;
                var rot=Quaternion.AngleAxis(380*age+422*q,d)*Quaternion.Euler(5,a*116,53);
                float size=.026f+.139f*q*q;
                Chip(pos,rot,size,size*.18f,.709f,i,Exp(-1.806f*age));
            }
        }

        // Faceted chips ejected with the broken paving share its depth pass.
        void Splinter(Vector3 p, Quaternion rot, float size, float life, int i)
        {
            if (life<.006f || size<.004f) return;
            int n=vertices.Count;
            var colour=new Color(Seed(723+i),Seed(318+i),life,1);
            var a=rot*Vector3.up*size;
            var x=rot*Vector3.right*(size*(.194f+.275f*Seed(832+i)));
            var z=rot*Vector3.forward*(size*.192f);
            Vertex(p+a,new Vector3(0,1,0),9,colour);
            Vertex(p-a*.68f+x*.35f,new Vector3(0,-1,0),9,colour);
            Vertex(p+x,new Vector3(1,.13f,0),9,colour);
            Vertex(p+z,new Vector3(0,0,1),9,colour);
            Vertex(p-x-a*.137f,new Vector3(-1,-.16f,0),9,colour);
            Vertex(p-z,new Vector3(0,0,-1),9,colour);
            for(int k=0;k<4;k++)
            {
                int q=n+2+k, r=n+2+(k+1)%4;
                Face(n,r,q);
                Face(n+1,q,r);
            }
        }

        void Scatter(Vector3 hero, float t)
        {
            if (t < .046f || t > 1.17f) return;
            for(int j=0;j<132;j++)
            {
                float v=Seed(j+467),q=Seed(j+138),a=j*2.4f;
                float age=t-.063f-.131f*q;
                float life=Gate(0,.106f,.443f,.966f,age);
                if(life<.011f) continue;
                var d=(side*Sin(a)+axis*Cos(a)).normalized;
                var p=hero+d*(age*(1.792f+5.23f*v))+Vector3.up*(age*(6.322f+7.346f*q-8.52f*age));
                var rotation=Quaternion.AngleAxis(age*591+v*360,d)*Quaternion.Euler(193*q,291*v,44);
                Splinter(p,rotation,(.031f+.091f*v)*Sqrt(life),life,j+83);
            }
        }

        void Shards(Vector3 at, float t)
        {
            for (int i = 0; i < 71; i++)
            {
                float q = Seed(i+357);
                float angle = i*2.39996f;
                var d = side*Cos(angle)+axis*Sin(angle);
                var p = at + d*((1.62f + 3.77f*q)*t);
                p.y += t * (1.79f + 5.13f*Seed(i+127) - 9.5f*t);
                float fade = 1 - Rise(.34f,.932f,t);
                float size = (.03f+.101f*q)*fade;
                var rot = Quaternion.AngleAxis(413*t+289*q,d)*Quaternion.Euler(17,angle*33,14);
                Chip(p,rot,size,size*.214f,1.73f,i,2.4f*fade);
            }
        }

        void Spray(Vector3 at, float t, float size)
        {
            for (int i = 0; i < 204 * size; i++)
            {
                float q = Seed(i+71), r = Seed(i+202);
                float a = i*2.39996f;
                float age = t - q*.065f;
                if (age < 0 || age > 1.26f*size) continue;
                Vector3 flow = (side*Cos(a)+axis*Sin(a))*(3.081f+9.46f*r);
                flow.y = 1.134f+11.17f*Seed(312+i);
                var p = at + flow * (age*(1.0f-.31f*age)*size);
                p.y -= 8.9f * age*age;
                if (p.y < foot.y) continue;
                var tint = i%3==1 ? Blue : Dusk;
                tint.a = 1-Rise(.048f,(.49f+.71f*r)*size,age);
                var velocity = flow*size*(1-.62f*age) - Vector3.up*(17.8f*age);
                Streak(p,p + velocity * (.018f+.028f*q), (.011f+.021f*r)*Sqrt(size),tint);
            }
        }

        // Debris travels with the head of Roth's lance. It dies out before the camera cuts.
        void Pierce(Vector3 hero, Vector3 source, float t, bool light)
        {
            source.y=hero.y;
            var front=(hero-source).normalized;
            var right=Vector3.Cross(Vector3.up,front);
            for(int i=0;i<36;i++)
            {
                float q=Seed(i+711), r=Seed(i+17), v=Seed(i+181);
                float lag=t+.203f-q*.234f;
                if(lag<=0 || lag>.39f) continue;
                float sign=i%2==0 ? 1 : -1;
                Vector3 p=Vector3.Lerp(source,hero,q);
                var vel=front*(.62f+2.33f*v)+right*(sign*(.74f+2.61f*r))+Vector3.up*(1.311f+2.916f*v);
                p+=vel*lag-Vector3.up*(9.9f*lag*lag);
                if(p.y<hero.y)continue;
                float fade=1-Rise(.114f,.366f,lag);
                if (!light)
                {
                    float s=(.027f+.093f*r)*fade;
                    Chip(p,Quaternion.Euler(q*321+531*lag,168*r,71),s,s*.194f,1.028f,i,.98f*fade);
                }
                else
                {
                    var tint=i%4==1?Blue:Gold;
                    tint.a=.76f*fade;
                    Streak(p,p+vel*.053f,.026f,tint);
                    if(i%3==0) Cloud(p,.58f,.615f,q,.53f*fade);
                }
            }
        }

        void Swarf(float t)
        {
            float appear=Gate(-1.46f,-.733f,-.116f,.31f,t);
            for (int i=0;i<98;i++)
            {
                float q=Seed(i+414), v=Seed(i+1151);
                Vector3 at=Vector3.Lerp(bladeHilt,bladeTip,.21f+.8f*q);
                float p=Repeat(time*(.97f+.713f*v)+Seed(i+237),1);
                var vel = Vector3.up*(.69f+v*1.146f)+side*Sin(i*8.16f)-axis*.915f;
                at+=vel*(p*p);
                Color tint=i%3==0?Dusk:Blue;
                tint.a=appear*Sin(PI*p);
                Streak(at,at+vel*(.054f+.203f*q),.012f+.029f*q,tint);
            }
        }

        void Ripple(Vector3 at, float radius, Color tint, float power, float width)
        {
            if (power<.009f || radius<.026f) return;
            tint.a = power;
            for (int j=0;j<=78;j++)
            {
                float a=j*(2*PI/78);
                var d=axis*Sin(a)+side*Cos(a);
                float r=radius*(1+.022f*Sin(10*a+.32f)+.015f*Cos(7*a));
                int idx=vertices.Count;
                Vector3 p=at+d*r+Vector3.up*(.046f+.023f*Sin(a*5+time*.581f));
                Vertex(p-d*width,new Vector3(a,-1,0),5,tint);
                Vertex(p+d*width,new Vector3(a,1,0),5,tint);
                if (j==0) continue;
                Face(idx-2,idx-1,idx);
                Face(idx,idx-1,idx+1);
            }
        }

        void Geyser(Vector3 at, float radius, float height, Color tint, float power, int seed)
        {
            if (power<.006f) return;
            for (int i=0;i<11;i++)
            {
                float v=Seed(seed+i+183), q=Seed(seed+i+47);
                float lift=height*(.43f+.689f*v);
                float start=i*2.39996f+time*.51f;
                tint.a=power*(.437f+.581f*q);
                for (int k=0;k<=7;k++)
                {
                    float u=k/7f;
                    float a=start+u*(1.99f*q+.453f);
                    var d=axis*Sin(a)+side*Cos(a);
                    float r=radius*(.152f+.612f*q)*(1+u*(.349f+q*.59f));
                    float width=radius*(.284f+.482f*v)*(1-u*.61f);
                    var cross=Vector3.Cross(Vector3.up,d)*width;
                    var c=at+d*r+Vector3.up*(lift*u);
                    int n=vertices.Count;
                    Vertex(c-cross,new Vector3(-1,u,0),6,tint);
                    Vertex(c+cross,new Vector3( 1,u,0),6,tint);
                    if (k==0) continue;
                    Face(n-2,n-1,n);
                    Face(n,n-1,n+1);
                }
            }
        }


        // Place animated sheets at their own world depths, aligned with the
        // local velocity. Smoke and flame use different frame counts and clocks.
        void Vapour(Vector3 p, Vector3 dir, float width, float height, int kind,
            float life, float power, float seed, float heat)
        {
            if (power < .006f || life < 0 || life >= 1) return;
            var eye=(spectator.position-p).normalized;
            var across=Vector3.Cross(dir,eye).normalized;
            var up=Vector3.Cross(eye,across);
            var a=across*(seed>.5f?width:-width);
            var b=up*height;
            Quad(p-a-b,p+a-b,p+a+b,p-a+b,kind,new Color(life,power,seed,heat));
        }

        void CloudsOfAsh(Vector3 hero, float t)
        {
            if (t>1.524f) return;
            // A low dust wall outruns the heavier fragments. Keep the centre open.
            for (int i=0;i<31;i++)
            {
                float q=Seed(83+i), r=Seed(192+i), u=Seed(211+i);
                float a=i*2.39996f;
                var d=axis*Cos(a)+side*Sin(a);
                float age=t-(.021f+.115f*q);
                if (age<=0) continue;
                float life=age/(.747f+.487f*r);
                float power=Gate(0,.165f,.333f,1,life);
                if (power<.01f) continue;
                float advance=1-Exp(-5.3f*age);
                var at=hero+d*(1.321f+advance*(3.397f+4.314f*u));
                at.y+=.139f+(.529f+1.45f*u)*age;
                float w=(1.12f+r*1.288f)*(.579f+.546f*advance);
                var drift=Vector3.up+d*(1.41f-.936f*advance);
                Vapour(at,drift,w,w*(.553f+q*.298f),10,life*.896f+.077f,power*.648f,u,.271f);
            }
            for (int i=0;i<12;i++)
            {
                float z=(i-7.4f)*.983f;
                float k=Seed(i+649);
                float age=t-.129f-.076f*k-.023f*Abs(z);
                float life=age/(.963f+.287f*k);
                float fade=Gate(0,.253f,.58f,1,life);
                if (fade<.01f) continue;
                float sign=i%2==0?1:-1;
                var at=hero+axis*z+side*(sign*(.724f+.759f*k+age*1.79f));
                at.y+=.413f+.781f*age;
                Vapour(at,Vector3.up+side*(sign*.419f),1.69f,1.328f,10,.037f+life*.921f,fade*.613f,k,.531f);
            }
        }

        void GhostFire(Vector3 hero,float t)
        {
            if (t>1.51f) return;
            // The first flare travels away from the blade tip along its cut.
            // Smaller fires keep moving between the settling slabs.
            for (int i=0;i<19;i++)
            {
                float u=Seed(i+341), q=Seed(i+451);
                float z=(i-12)*.598f+(q-.5f)*.313f;
                float age=t-.024f*Abs(z)-.053f*u;
                if (age<=0) continue;
                float sign=i%2==0?1:-1;
                float reach=.584f+.527f*Exp(-.164f*z*z);
                float h=(1.467f+2.016f*q)*reach;
                float burst=age/(.421f+.338f*u);
                var basePoint=hero+axis*z+side*(.351f*sign);
                var drift=side*(sign*(.336f+.331f*u))+axis*(.336f-q*.619f);
                var p=basePoint+Vector3.up*(.286f*h+age*2.617f)+drift*age;
                float blow=Gate(0,.169f,.409f,1,burst);
                float width=(.938f+.874f*u)*(.843f+blow*.167f);
                if (i%3!=0) Vapour(p,Vector3.up+drift,width,h*.79f,11,burst,blow*.511f,u,1);
                float life=(age-.057f)/(1.094f+u*.27f);
                float burn=Gate(0,.119f,.397f,1,life);
                float pull=Rise(.294f,.936f,life);
                var jet=basePoint+Vector3.up*(.316f*h*(1-pull)+.093f)+drift*((1-pull)*.487f);
                Vapour(jet,Vector3.up+drift*(.426f-2*pull),width*.89f,h*.715f,12,
                    Repeat(.613f*q+age*1.314f,1),burn*1.153f,q,.6f);
            }
        }

        void Reaping(Vector3 hero, float t)
        {
            // Turbulent wakes peel off the opening and fold back into the cut.
            for (int i=0;i<21;i++)
            {
                float q=Seed(i+927), u=Seed(i+723), v=Seed(i+415);
                float z=(i-13)*.562f;
                float t0=t-.046f-.024f*Abs(z)-.134f*u;
                float life=t0/(.818f+.37f*q);
                float power=Gate(0,.178f,.459f,.994f,life);
                if(power<.006f) continue;
                float sign=i%2==0?1:-1;
                float turn=life*6.14f+u*1.476f;
                float height=(2.187f+q*3.86f)*Sin(PI*life);
                float fold=Sin(life*PI)*(.637f+u*1.264f);
                Vector3 basePoint=hero+axis*z;
                var shade=i%3==0 ? Dusk : Frost;
                for(int j=0;j<=16;j++)
                {
                    float f=j/16f;
                    float yaw=turn+f*(2.13f+1.39f*v);
                    float r=.318f+.766f*f*power+fold*Sin(PI*f);
                    var d=side*(sign*(.42f+Sin(yaw)))+axis*(Cos(yaw)*.667f);
                    var at=basePoint+d*r+Vector3.up*(.037f+height*f);
                    at+=axis*((.471f+1.576f*life)*f*(q-.58f)*2.291f);
                    at+=side*sign*(3.117f*fold*f*f*(.638f-life));
                    var across=Vector3.Cross(Vector3.up,spectator.forward).normalized;
                    across=(across+axis*(.63f*Sin(f*4.3f+u*7.57f))).normalized;
                    var half=across*((.083f+.627f*v)*(.628f+.58f*Sin(f*PI))*(1-.868f*f));
                    int n=vertices.Count;
                    shade.a=power*(.197f+.439f*q);
                    Vertex(at-half,new Vector3(-1,f,u),6,shade);
                    Vertex(at+half,new Vector3( 1,f,u),6,shade);
                    if(j==0) continue;
                    Face(n-2,n-1,n);
                    Face(n,n-1,n+1);
                }
            }
        }

        // The crest curls above the floor. Its foot sweeps loose material
        // ahead of the fracture, leaving the core readable behind it.
        void ShockFront(Vector3 centre,float t)
        {
            float impulse=Gate(.037f,.143f,.579f,1.095f,t);
            if(impulse<.002f) return;
            const int steps=124, bands=8;
            float radius=.21f+9.17f*(1-Pow(2,-3.312f*t));
            float awaken=Rise(.058f,.482f,t);
            for (int j=0;j<=steps;j++)
            {
                float a=j*2*PI/steps;
                float gust=.41f*Sin(7*a+t*5.21f)+.214f*Cos(12*a-4*t)+.227f*Sin(27*a+2*t);
                float toss=.5f+.5f*Sin(11*a+.21f+2.11f*gust);
                var d=side*Cos(a)+axis*Sin(a);
                for (int k=0;k<bands;k++)
                {
                    float f=k/(bands-1f);
                    float x=f-.373f;
                    float r=radius+(.103f+.356f*awaken)*gust+x*(1.469f+2.461f*awaken);
                    float crest=Exp(-27.416f*x*x)*(.239f+awaken*.596f);
                    float lift=crest*(.44f+.597f*toss)+.107f*(1+gust);
                    var pos=centre+d*r+Vector3.up*(lift*impulse);
                    int n=vertices.Count;
                    Vertex(pos,new Vector3(f,gust,crest),13,new Color(impulse,toss,awaken,1));
                    if(j==0 || k==0) continue;
                    Face(n-bands-1,n-bands,n);
                    Face(n-bands-1,n,n-1);
                }
            }
        }

        // Cinders rise out of individual gaps as the heavy stones settle.
        // The cut cools from the ends towards the adventurer.
        void Embers(Vector3 hero,float age)
        {
            if(age>2.784f)return;
            for(int j=0;j<107;j++)
            {
                float u=Seed(j+348),q=Seed(j+491),v=Seed(j+887);
                float z=(v-.693f)*11.444f;
                float a=age-.519f-.03381f*Abs(z)-1.183f*q;
                float f=Gate(0,.153f,.327f,.827f+.312f*v,a);
                if(f<.005f)continue;
                var at=hero+axis*z+side*(SplitLine(z)+(.128f+.49f*u)*(j%2==0?1:-1));
                at+=side*(.249f*Sin(j*17+a*4.43f))+axis*(.267f*a);
                float high=1.113f+2.373f*u;
                at.y+=a*(high-a*.883f);
                var tint=j%3==0?Soul:Dusk;
                tint.a=f*(.349f+.686f*u);
                var trail=Vector3.up*(high-1.766f*a)+side*Cos(j*17+a*4.43f)+axis*.267f;
                Streak(at-trail*.046f,at,.014f+.036f*q,tint);
            }
            for(int k=0;k<16;k++)
            {
                float q=Seed(932+k), v=Seed(829+k);
                float z=(k-10.63f)*.723f+.238f*v;
                float life=(age-.713f-.247f*q)/(1.784f-.023f*Abs(z));
                float alpha=Gate(0,.132f,.479f,1,life);
                if(alpha<.004f)continue;
                var at=hero+axis*z+side*(SplitLine(z)+.258f*(q-.5f));
                at.y+=.169f+(.436f+.334f*v)*life;
                Vapour(at,Vector3.up+side*(.423f-v),.592f+.527f*q,.743f+v*.733f,10,
                    .03f+life*.92f,alpha*.648f,q,.624f);
                var flame=Color.Lerp(Soul,Dusk,.238f+.412f*q);
                Geyser(at-Vector3.up*(.39f*life),.463f,.514f+.406f*q,flame,.261f*alpha*alpha,k+841);
            }
        }

        // A coherent burst starts at the point of impact. Shorter sparks
        // break away from the moving edge after the main spray has passed.
        void Fountain(Vector3 hero,float t)
        {
            if(t>1.45f)return;
            var focus=hero+Vector3.up*.217f;
            float charge=Gate(.037f,.163f,.367f,.866f,t);
            if(charge>.003f)
            {
                for(int j=0;j<5;j++)
                {
                    float sign=j%2==0?1:-1;
                    var colour=j%2==0 ? Frost : Dusk;
                    colour.a=(.43f+.349f*Sin(j*3.41f+time*21.51f))*charge;
                    var top=focus+side*(sign*(1.48f+Seed(j+272)*6.41f))+axis*((j-2)*3.38f);
                    top.y+=11.1f+Seed(j+73)*7.44f;
                    Sever(focus,top,2.469f,j+571,.089f,colour);
                }
            }
            for(int i=0;i<291;i++)
            {
                float q=Seed(i+632),v=Seed(i+521),w=Seed(i+932);
                bool outer=i>=192;
                float delay=outer?.176f+.481f*w:.022f+.178f*w;
                float age=t-delay;
                if(age<0||age>1.103f)continue;
                float a=i*2.39996f;
                var d=axis*Cos(a)+side*Sin(a);
                float start=outer?.19f+9.17f*(1-Pow(2,-3.312f*delay)):.19f+.356f*w;
                var velocity=d*(1.356f+v*(outer?4.579f:10.213f))+Vector3.up*(2.937f+q*(outer?5.57f:13.83f));
                Vector3 p=focus+d*start+velocity*(age*(1-.352f*age))-Vector3.up*(6.228f*age*age);
                if(p.y<hero.y)continue;
                float life=1-Rise(.143f,.563f+.496f*q,age);
                var tint=i%4==0?Soul:i%4==1?Frost:new Color(2.613f,.127f,3.892f);
                // Delay the brightest part until the streak has cleared the tip.
                float clear=Rise(.041f,.137f,age);
                tint.a=life*(outer?.801f:1.161f)*(.383f+.617f*clear);
                var ray=velocity*(1-.704f*age)-Vector3.up*(12.456f*age);
                var tail=ray*((outer?.023f:.048f)+.077f*v)*(.632f+.419f*clear);
                Streak(p-tail*.57f,p+tail*.43f,(.021f+q*q*.041f)*(.728f+.34f*life),tint);
            }
        }

        void Impact(Vector3 hero, float t)
        {
            Vector3 p=hero+Vector3.up*.066f;
            Vector3 centre=p-axis*2.15f;
            var r=side*10.66f;
            var u=axis*11.76f;
            Quad(centre-r-u,centre+r-u,centre+r+u,centre-r+u,4,new Color(t,0,0,1));
            if(t<GroundEnd)
            {
                for(int j=0;j<landings.Length;j++)
                {
                    var s=landings[j];
                    float shadow=Exp(-1.286f*s.w);
                    if(s.z<.046f || shadow<.045f) continue;
                    Vector3 at=new Vector3(s.x,p.y+.023f,s.y);
                    var x=side*(s.z*(1.226f+.263f*s.w));
                    var z=axis*(s.z*(1.557f+.26f*s.w));
                    Quad(at-x-z,at+x-z,at+x+z,at-x+z,14,new Color(0,0,0,shadow*.816f));
                }
            }
            ShockFront(p,t);
            float wave=.21f+9.17f*(1-Pow(2,-3.312f*t));
            float crest=Gate(.019f,.099f,.563f,1.132f,t);
            float echo=Gate(.094f,.186f,.659f,1.294f,t);
            Ripple(p,wave,Frost,crest*1.326f,.397f+.249f*crest);
            Ripple(p,.16f+7.351f*(1-Exp(-2.317f*Max(0,t-.061f))),
                new Color(2.071f,.169f,3.361f),echo*.975f,.365f);
            if(t>.469f) Embers(p,t-.189f*Max(0,t-.749f));
            if(t>1.787f)return;
            Fountain(p,t);
            Geyser(p,1.451f,5.719f,Soul,Gate(.016f,.131f,.21f,.551f,t)*.706f,31);
            for(int j=0;j<13;j++)
            {
                float z=(j-8)*.893f;
                float k=Seed(j+312);
                float lag=t-.117f-.041f*Abs(z);
                float glow=Gate(.013f,.192f,.621f,1.226f+.31f*k,lag);
                var flare=Color.Lerp(Soul,Dusk,.533f*Seed(61+j));
                float h=(1.118f+1.645f*k)*(.43f+.721f*glow);
                Geyser(p+axis*z,.619f,h,flare,glow*.738f,j+313);
            }
            for (int i=0;i<179;i++)
            {
                float q=Seed(i+648), v=Seed(i+141);
                float z=(q-.646f)*10.72f;
                float age=t-.044f-.024f*Abs(z)-.061f*v;
                if (age<0 || age>.92f) continue;
                float sign=i%2==0?1:-1;
                var d=side*(sign*(1.736f+v*7.533f))+axis*(Seed(i+912)*5.713f-3);
                var velocity=d+Vector3.up*(4.3f+8.457f*q);
                var pos=p+axis*z+velocity*(age*(1-.523f*age))-Vector3.up*(8.848f*age*age);
                if(pos.y<p.y) continue;
                var color=i%3==0?Soul:Dusk;
                color.a=1-Rise(.106f,.561f+.254f*v,age);
                var streak=(velocity*(1-1.046f*age)-Vector3.up*(17.697f*age))*(.012f+.041f*v);
                Streak(pos-streak,pos,.013f+.019f*q,color);
            }
            GhostFire(p,t);
            Reaping(p,t);
            CloudsOfAsh(p,t);
        }
    }
}
