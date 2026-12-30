using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class MasteryLight
    {
        static readonly Vector2 Centre = new(432,513);
        static readonly Vector2 Foot = new(432,855);
        static readonly Vector2 Medal = new(625,744);

        // 별자리 시계의 눈금과 같은 각속도로 공전시킨다. 수치는 원화의 두 타원과 바깥 원에 맞췄다.
        void DrawSky()
        {
            float bloom = Pulse((stamp-.12f)/.97f);
            float arriving = Sine((change-.06f)/.62f);
            float beat = .65f + .16f*Sin(time*1.9f);
            float strength = entrance * (.6f + .35f*arriving + .58f*bloom);
            for(int i=0; i<3; ++i)
            {
                float radius = i==0?290:i==1?319:268;
                float height = i==0?290:i==1?152:163;
                float axis = -turn*Deg2Rad + (i==0?0:i==1?-.446f:.808f);
                Vector2 dx=Rad(axis)*radius, dy=Vector2.Perpendicular(Rad(axis))*height;
                float arc = i*2.57f + time*(i==0?-.222f:i==1?.334f:-.382f) + (i==0?-1:1)*(.88f*EaseOut(change/.93f)+1.7f*EaseOut(stamp/1.2f));
                for (int pass=0;pass<2;pass++)
                {
                    float at=arc+PI*pass;
                    var tip=Centre+dx*Cos(at)+dy*Sin(at);
                    float w=(pass==0?1:.48f)*strength;
                    Flare(tip,9+3*Cos(2*time+i)+bloom*7,w*1.35f,false,.4f*Sin(time*1.35f));
                    for (int j=1;j<=19;++j)
                    {
                        float t=at+(i==1?-1:1)*j*.018f;
                        var tail=Centre+dx*Cos(t)+dy*Sin(t);
                        float taper=(1-j/20f)*w;
                        Line(tip,tail,1.55f,White,taper,taper);
                        Line(tip,tail,6,Honey,.18f*taper,.08f*taper);
                        tip=tail;
                    }
                }
            }
            for(int i=0; i<78; ++i)
            {
                float h=Hash(i*7+1), v=Hash(i*53+14);
                float t=Repeat(h+time*(.048f+v*.06f),1);
                float x=430 + Sin(i*27.12f)*(128+184*v) + 20*Sin(time*.85f+i);
                var pt=new Vector2(x,850-t*(515+h*195));
                float a=entrance*Sine(t)*(.52f+.28f*Sin(time*(2+h)+i));
                if(i%9==0) Flare(pt,3+v*3,a,false,i+.28f*time);
                else Speck(pt,Vector2.right*(1+v*1.7f),Vector2.up*(1+h*2),Gold,a);
            }
            Wisp(Foot+Vector2.right*Sin(time*.72f)*156,70+60*beat,entrance*beat);
            if (bloom > 0)
            {
                Glow(Centre,470,494,Honey,.84f*bloom);
                Glow(Foot,340,101,Gold,.84f*bloom);
                float life = (stamp-.15f)/1.05f;
                for (int i=0; i<39; ++i)
                {
                    float f = life*(1+.43f*Hash(i*11)) - Hash(i+1)*.12f;
                    if (f<=0||f>=1) continue;
                    var p = new Vector2(432+(Hash(i+12)-.5f)*423+28*Sin(f*4+i), 850-(145+390*Hash(7*i+11))*EaseOut(f));
                    float a=Sine(Pow(f,.76f));
                    Line(p,p+new Vector2(0,31*(1-f)),1.65f,Honey,.71f*a,0);
                    Flare(p,3+Hash(i*5+2)*6,a,false,.38f*Sin(11*i));
                }
                Echo(Centre,259,life);
                Echo(Centre,289,(life-.07f)*1.4f);
            }
        }

        void DrawRows()
        {
            if (filling)
            {
                float energy=Sine((change-.13f)/.76f);
                Wisp(origin,117,.95f*energy);
                for(int j=0;j<9;j++)
                {
                    float h=Hash(j*2+1);
                    Speck(origin+new Vector2(-h*54,Sin(time*9+j)*11),Vector2.right*3,Vector2.up*2,White,energy*(1-h));
                }
            }
            if (menu>0 && menu<.92f)
            {
                float a=Sine(menu/.92f);
                Glow(new Vector2(432,795-490*EaseOut(menu/.85f)),283,108,Gold,.29f*a);
                Wisp(new Vector2(226+408*EaseOut(menu/.85f),855),148,a);
            }
            for (int i=0; i<4; ++i)
            {
                float t=time-taps[i];
                var coin=new Vector2(953,435+126*i);
                if(t>=0 && t<1)
                {
                    bool mint=!returned[i];
                    var pip=new Vector2(pin[i],coin.y-20);
                    if(i!=3)
                    {
                        var plus=new Vector2(mint?1773:1703,coin.y);
                        Echo(plus,15,t/.32f,mint);
                        Flare(plus,16,Pulse(t/.32f)*.86f,mint);
                    }
                    Echo(coin,37,t/.48f,mint);
                    Glow(coin,110,101,mint?Jade:Honey,.57f*Pulse(t/.43f));
                    Flare(pip,18,Pulse(t/.41f),mint);
                    Shower(pip,5,t,9,mint,i+4);
                    Wisp(new Vector2(1505,coin.y+36),89,.91f*Pulse(t/.58f),mint);
                    if (i==3) Shower(coin,31,t,16,true);
                }
                if ((mask & 1<<i)==0) continue;
                float delay=i*.059f;
                float at=stamp-delay;
                if(at<0||at>1.26f)continue;
                Glow(coin,105,89,Honey,.69f*Pulse(at/.55f));
                Echo(coin,37,at/.63f);
                Shower(coin,34,at,14,false,i+5);
                Wisp(new Vector2(939+820*EaseOut(at/.55f),coin.y+62),165,.97f*Sine(at/.57f));
                var point=new Vector2(432+193*Cos(i*1.0f-1.53f),513+246*Sin(i*1.0f-1.53f));
                Stitch(coin,new Vector2(745,coin.y-85),point,at/.39f,false,.42f);
                Shower(point,7,(at-.34f)/.93f,10,false,8+i);
            }
            if (stamp>=0 && stamp<1.4f)
            {
                Wisp(Foot,313,.86f*Pulse((stamp-.29f)/.85f));
                Flare(new Vector2(1621,197),24,.96f*Pulse(stamp/.58f));
                float u=(stamp-.19f)/.76f;
                if(u>0 && u<1)
                {
                    for(int i=0;i<2;++i)
                    {
                        float angle=1.57f+(i==0?-1:1)*EaseOut(u)*3.14f;
                        var tip=Centre+Rad(angle)*290;
                        Flare(tip,17,Sine(u));
                        for(int j=1;j<25;j++){
                            float f=angle+(i==0?1:-1)*j*.025f;
                            var q=Centre+Rad(f)*290;
                            Line(tip,q,2,White,Sine(u)*(1-j/25f),Sine(u)*(1-j/25f));
                            Line(tip,q,8,Gold,Sine(u)*.21f*(1-j/25f),.01f);
                            tip=q;
                        }
                    }
                }
            }
        }

        void DrawReport()
        {
            float enter=Unit(time/.55f);
            for(int i=0;i<31;++i)
            {
                float f=Hash(i*13+7);
                float u=Repeat(time*(.024f+.021f*f)+Hash(i),1);
                float x=29+338*Hash(i*11+5)+48*Sin(i*2+2.4f*u);
                var p=new Vector2(x,821-567*u);
                Speck(p,Vector2.right*(1+2*f),Vector2.up*(2+2*f),Gold,enter*Sine(u)*(.31f+.31f*Sin(time+i)));
            }
            Glow(new Vector2(52,743),258,308,Honey,enter*(.19f+.038f*Sin(3*time)+.016f*Sin(8.1f*time)));
            var rose=new Vector2(960,121);
            Flare(rose,11,.5f+.43f*Sin(2.85f*time));
            if (settled && reward>1.1f) return;
            if(time<1.1f)
            {
                Echo(rose,20,(time-.20f)/.56f);
                Shower(rose,23,(time-.22f)/.83f,12);
                float glide=(time-.4f)/.56f;
                for(int sign=-1;sign<=1;sign+=2)
                    Wisp(new Vector2(960+sign*396*EaseOut(glide),379),120,.82f*Sine(glide));
            }
            if(alpha>0)
            {
                var thread=new Vector2(625,594);
                float u=(time-.86f)/.74f;
                Echo(thread,29,u);
                Shower(thread,24,u,12);
                Wisp(new Vector2(696+587*EaseOut(u),604),128,.86f*Sine(u));
            }
            if(!filling)return;
            float a=Unit((time-1.16f)*8)*Unit((menu-.12f-time)*4.8f);
            if(a>0)
            {
                var pin=new Vector2(701+progress*404,770);
                Wisp(pin,67,a*.9f);
                Flare(pin,10,a);
                Glow(pin,63,34,Honey,.42f*a);
                for(int i=0;i<17;i++)
                {
                    float f=Repeat(time*1.44f+Hash(i),1);
                    var q=pin+new Vector2(-f*83*Hash(17*i+1),-Sin(f*2.3f)*(4+16*Hash(7*i)));
                    Speck(q,Vector2.right*2.6f,Vector2.up*2.5f,Gold,Sine(f)*a*.92f);
                }
            }
            if (reward<0 || reward>1.15f) return;
            Wisp(new Vector2(1103,770),68,Pulse(reward/.51f));
            Stitch(new Vector2(1103,770),new Vector2(1108,705),new Vector2(1224,721),reward/.29f,false,.52f);
            Echo(Medal,49,reward/.7f);
            Echo(Medal,46,(reward-.11f)/.77f);
            Shower(Medal,41,reward,22);
            Glow(Medal,121,108,Gold,.27f*Pulse(reward/.7f));
            var gem=new Vector2(1224,721);
            Flare(gem,20,Pulse((reward-.2f)/.79f));
            Echo(gem,4,(reward-.21f)/.53f);
            Shower(gem,8,(reward-.23f)/.83f,13);
        }
    }
}
