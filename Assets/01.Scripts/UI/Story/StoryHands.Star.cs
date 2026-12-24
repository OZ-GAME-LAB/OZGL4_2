using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        float pressStar;

        void HoldBack(float t,bool still)
        {
            if(still)t=3.2f;
            if(t<.45f)return;
            // 포식의 돌진과 오른팔을 그대로 쓴다. 손목에 이가 박히기 직전에만 시간이 갈린다.
            const float brace=.893f;
            if(t<=brace){
                foreground.Show("predFeast",t,false);
                jaws.Show("fangs",t,false);
                return;
            }
            float time=contact;
            bool held=touch && touch.Held;
            float crush=Rise(pressStar+time,.015f,.332f);
            float looseEnds=Rise(time,.284f,1.067f);
            float leave=Rise(time,.512f,1.25f);
            float strain=still?0:(Sin(28*t)+.58f*Sin(49*t))*Rise(t,brace,1.42f)*(1-looseEnds);
            float stop=brace-.035f*Rise(t,.92f,1.36f)+.0027f*strain;
            if(!still)stop+=.017f*Pulse(t,1.73f,.237f)+.014f*Pulse(t,2.47f,.226f)+.019f*Pulse(spokenTime,.564f,.302f);
            float pressure=Rise(time,.103f,.49f);
            float recoil=Pulse(time,.79f,.113f);
            float move=Rise(t,brace,1.687f);
            float reach=beat.action==BagStory.Interaction.TearStar?(still?1:Rise(spokenTime,.12f,1.045f)):0;
            var pull=time>0?peel:held?Vector2.ClampMagnitude(touch.DragPoint-touch.DragStart,148):Vector2.zero;
            var h=new StoryHands{
                t=t,key=shot,slack=stop,tension=Clamp01(pull.magnitude/148+pressure),
                tip=EmbroideryPoint(),shock=strain,effort=Rise(t,brace,1.74f),
                pinch=crush,pressure=pressure*(1-looseEnds),damage=looseEnds,wrap=time,
                reach=reach,draw=leave,tab=move,lash=Rise(time,1.264f,1.798f)
            };
            if(still && time>0)h.damage=h.draw=h.pinch=1;
            float lift=pressure*(1-leave);
            Vector2 grip=(pull*(.49f*crush)+new Vector2(91,74)*lift)*(1-leave);
            h.root=h.tip+grip;
            h.lip=h.root+new Vector2(862*leave,482*leave+53*recoil);
            h.turn=-9*pressure+6*crush+19*leave;
            h.zoom=1+.068f*lift+.245f*leave;
            // 손가락을 접는 동안 관절을 기준으로 잡고 패치가 손 안에서 같이 움직이게 한다.
            float fall=Rise(brace,.46f,.92f);
            var start=new Vector2(-58-137*fall+1080,135-238*fall+607.5f);
            start+=StoryInk.Turn(new Vector2(525-836,341-470.5f)*(2160f/1672),-3);
            var recoilPoint=h.tip+new Vector2(550,131);
            var palm=h.lip+new Vector2(199-129*crush,17+9*crush)+
                new Vector2(4*strain+3*recoil,6*strain+9*recoil);
            h.cuff=Vector2.Lerp(start,Vector2.Lerp(recoilPoint,palm,reach),move);
            h.spin=-3+move*(1.5f-6.3f*reach+4.2f*crush)+h.turn*.47f;
            string pose=crush<.11f?"wrist":crush<.29f?"predThree":crush<.501f?"predTwo":
                crush<.785f?"predOne":"predClench";
            // 마찰이 생길 때 안감이 손에 잡힌다. 첫 땀이 터지는 순간 아래에 빛을 놓는다.
            bool gathering=time<.284f && h.damage<.001f;
            if(gathering && h.pinch>.001f)PaintPledge(foundation,h,"velvet","Backdrops/drawnVelvet");
            else if(gathering)foundation.Show(null,0,false);
            else PaintPledge(foundation,h,"sky","Backdrops/beyondVelvet");
            h.hem.x=gathering?h.pinch:0;
            PaintPledge(loose,h,"velvet",gathering?"Backdrops/innerBurgundy":"Backdrops/drawnVelvet");
            PaintPledge(foreground,h,"star","Backdrops/paddedStar");
            PaintPledge(jaws,h,"rightGlove",pose);
            PaintPledge(clasp,h,"teeth","fangs");
            if(air)air.LightThrough(h);
            if(time>0)speaker.alpha=caption.alpha=1-Rise(time,.06f,.4f);
        }
    }

    public sealed partial class StoryForeground
    {
        static void Daylight(StoryInk art,StoryHands h)
        {
            if(h.wrap<.32f && h.damage==0)return;
            float approach=Ease(h.wrap,.63f,1.71f);
            float z=1+.147f*approach;
            var a=new Vector2(960-960*z,540-540*z-12*approach);
            var w=Vector2.right*(1920*z);
            var k=Vector2.up*(1080*z);
            Color colour=Color.Lerp(new Color(.71f,.459f,.218f),Color.white,Ease(h.wrap,.35f,.96f));
            art.Tile(a,a+w,a+w+k,a+k,colour,colour);
        }

        // 별을 꿰맨 자리에서 위아래로 갈라진 안감은 양쪽의 장력이 다르다.
        static void InnerFold(StoryInk art,StoryHands h)
        {
            float seam=h.damage;
            float falloff=(1-h.hem.x)*(1-Ease(h.wrap,.744f,1.14f));
            if(falloff<.002f)return;
            const int nx=41,ny=61;
            var force=(h.root-h.tip)*(1-seam*.98f);
            float pull=(h.pinch*.61f+.39f*h.tension)*(1-seam);
            for(int edge=0;edge<2;edge++){
                var side=edge==0?-1:1;
                for(int j=0;j<=ny;j++){
                    float q=j/(float)ny;
                    float y=1080*q,delta=y-506;
                    float tear=Ease(seam,Abs(delta)/805,.18f+Abs(delta)/699);
                    float center=949-.523f*delta+10*Sin(q*35)+6*Cos(q*59);
                    float rough=5.5f*Sin(j*14.97f)+3.5f*Sin(j*8.8f);
                    float mouth=tear*(12+187*seam+rough);
                    for(int i=0;i<=nx;i++){
                        float s=i/(float)nx;
                        float u=s*s*.73f+.27f*s;
                        float x=Lerp(center,edge==0?-7:1927,u);
                        Vector2 p=new Vector2(x,y),r=p-h.tip;
                        float radius=r.magnitude;
                        float wave=Atan2(r.y,r.x);
                        float influence=Exp(-radius*radius/118000);
                        float compression=pull*influence;
                        float kink=Sin(11*wave+2.1f*Sin(5*wave)+radius*.011f);
                        float pleat=Cos(7*wave+radius*.017f);
                        float gather=Clamp01(radius/125);
                        p+=force*influence-r*(compression*.218f);
                        p.y+=gather*compression*(17*kink+8*pleat);
                        p.x+=gather*compression*9*pleat;
                        p.x+=side*mouth*(1-u)*(1-u);
                        float ridge=Pow(1-u,18)*tear;
                        float warm=1-.082f*h.shock;
                        float shine=1+.23f*pleat*compression-.27f*kink*compression;
                        float under=1-.63f*Exp(-Pow((x-h.tip.x-3)/196,2)-Pow((y-h.tip.y-18)/174,2));
                        float ao=1-.5f*influence*pull;
                        float level=shine*under*ao;
                        var tint=Color.Lerp(new Color(.044f,.049f,.083f),new Color(.973f,.85f,.88f),h.effort);
                        tint.r*=level*warm;tint.g*=level;tint.b*=level;
                        tint+=new Color(ridge*.63f,ridge*.36f,ridge*.14f,0);
                        tint.a=falloff;
                        art.Vertex(p,tint,Clamp01(x/1920),q);
                        if(i>0 && j>0)art.Link(nx+1);
                    }
                }
            }
        }

        static void PatchMesh(StoryInk art,Vector2 center,float width,float angle,float pressure,float peel,float intensity,float hidden=0)
        {
            const int steps=24;
            for(int shadow=1;shadow>=0;shadow--){
                for(int j=0;j<=steps;j++){
                    float b=j/(float)steps;
                    for(int i=0;i<=steps;i++){
                        float a=Lerp(hidden,1,i/(float)steps);
                        float t=a-.5f,v=b-.5f;
                        float grab=pressure*Ease(a,.06f,.84f);
                        float ridge=Sin(21*b+2*Sin(7*a));
                        float fold=grab*(.93f+.16f*ridge);
                        Vector2 r=new Vector2(t*width,v*width);
                        r.y+=width*(.061f*grab-.422f*v*fold);
                        r.x+=width*(.062f*pressure*ridge*grab-.152f*grab*t+.1f*fold*peel);
                        var p=center+StoryInk.Turn(r,angle);
                        p+=new Vector2(-13*pressure,11+19*pressure)*shadow;
                        float light=(1-grab*(.34f-.327f*ridge))*intensity;
                        var c=new Color(light,light*.91f,light*.829f);
                        if(shadow==1)c=new Color(.025f,.002f,.014f,.54f*(1-peel));
                        art.Vertex(p,c,a,b);
                        if(i>0 && j>0)art.Link(steps+1);
                    }
                }
            }
        }

        static void ClothStar(StoryInk art,StoryHands h)
        {
            if(h.draw>.965f)return;
            float light=.038f+h.effort*.78f+.071f*h.reach+.23f*h.damage;
            float w=382*h.zoom;
            PatchMesh(art,h.lip,w,h.turn-4,h.pinch,h.damage,light);
        }

        static void PocketStar(StoryInk art,StoryHands h)
        {
            // 주먹을 풀 때 손가락 뒤에서 자수가 드러나고 실은 그 위를 스쳐 간다.
            if(h.grasp==3)return;
            float grip=h.Clench;
            if(h.grasp==2){
                // 중지와 약지가 펴지기 전에는 실밥이 손가락 윤곽 아래 가려진다.
                float reveal=Ease(.83f-grip,0,.35f);
                float mask=.865f-.54f*reveal;
                float angle=h.turn+46;
                Vector2 fold=h.OnPalm(351,222)-StoryInk.Turn(new Vector2(216*(mask-.5f),0),angle);
                PatchMesh(art,fold,216,angle,.39f,0,.44f+.31f*reveal,mask);
                return;
            }
            Vector2 palm=h.grasp==1?h.OnPalm(410,253):h.OnPalm(406,247);
            float release=h.key=="letGold"?1-Ease(h.t,.937f,1.379f):0;
            palm+=new Vector2(18,-19)*release;
            PatchMesh(art,palm,216,h.turn+14+6*release,.072f+.51f*grip,0,.91f-.22f*grip);
        }

        static void ReachInside(StoryInk art,StoryHands h)
        {
            if(h.draw>.99f)return;
            float size=Lerp(2160f/1672f,1.057f,h.tab)*(1+.069f*h.pinch+.05f*h.tension+.19f*h.draw);
            const int cols=34,rows=18;
            for(int j=0;j<=rows;j++){
                float y=j/(float)rows;
                for(int i=-1;i<=cols;i++){
                    // 포식 원화의 왼쪽 끝에는 손목에 감긴 끈이 이어진다.
                    float a=i/(float)cols;
                    Vector2 local=new Vector2((i<0?-1630:a*1672)-525,y*941-341);
                    var p=h.cuff+StoryInk.Turn(local*size,h.spin);
                    float w=h.tab;
                    float baseShadow=Lerp(1-.54f*y,1-.51f*Ease(p.y,667,1144),w);
                    float heat=h.damage*Exp(-Pow((p.x-978)/448,2)-Pow((p.y-529)/462,2));
                    float ambient=1-.115f*w+.11f*h.reach;
                    var tint=new Color(.81f,.68f,.61f)*baseShadow*ambient;
                    tint.r+=heat;tint.g+=heat*.801f;tint.b+=heat*.576f;tint.a=1;
                    art.Vertex(p,tint,Max(.0006f,a),y);
                    if(i>=0 && j>0)art.Link(cols+2);
                }
            }
        }

        static void BraceJaw(StoryInk art,StoryHands h)
        {
            float close=Ease(h.slack,.81f,.951f);
            float gap=326-397*close+58*h.tab-58*h.tension*(1-h.damage)+467*h.damage;
            for(int row=0;row<2;row++){
                float dir=row==1?1:-1;
                float angle=dir*(.14f*h.shock-.43f*h.pinch+4*h.damage);
                var center=new Vector2(960,341+(row==0?-122:535)+gap*dir);
                const int nx=28,ny=6;
                for(int j=0;j<=ny;j++){
                    float y=j/(float)ny;
                    for(int i=0;i<=nx;i++){
                        float x=i/(float)nx;
                        var p=center+StoryInk.Turn(new Vector2((x-.5f)*2416,(y-.5f)*682),angle);
                        float light=1-.54f*Lerp(Ease(center.y-341,660,1130),Ease(center.y+341,660,1130),y);
                        float warm=h.damage*Exp(-Pow((p.x-966)/488,2));
                        var tint=Color.Lerp(Color.white,new Color(.88f,.794f,.818f),h.tab)*light;
                        tint+=new Color(.85f,.71f,.47f)*warm;
                        tint.a=1-Ease(h.wrap,.74f,1.1f);
                        art.Vertex(p,tint,x,.5f*row+y*.5f);
                        if(i>0 && j>0)art.Link(nx+1);
                    }
                }
            }
        }
    }

    public sealed partial class StoryAir
    {
        StoryHands gapLight;
        internal void LightThrough(in StoryHands h)
        {
            key="lightThrough";
            gapLight=h;
            SetVerticesDirty();
        }

        // 남은 실밥은 먼저 늘어났다 터진다. 조각의 방향은 직전까지 팽팽하던 실 방향을 따른다.
        void InTheSeam(VertexHelper v)
        {
            var art=new StoryInk(v,default);
            var h=gapLight;
            var source=new Vector2(938,511);
            float rip=h.damage;
            if(h.wrap>.19f && h.wrap<.924f){
                for(int i=0;i<6;i++){
                    float dye=Seed(i+291);
                    Vector2 r=i switch{
                        0=>new Vector2(-50,-52),1=>new Vector2(-100,-54),
                        2=>new Vector2(-159,-50),3=>new Vector2(-99,10),
                        4=>new Vector2(-95,105),_=>new Vector2(-61,85)
                    };
                    var stitch=h.lip+StoryInk.Turn(r*h.zoom,h.turn-4);
                    float broken=.354f+.047f*i+.074f*dye;
                    float start=Ease((h.wrap-.198f)/.137f);
                    float end=Ease((h.wrap-broken)/.167f);
                    // 앞으로 뻗은 손에 끌려가던 실은 끊기면서 안쪽으로 말린다.
                    var back=Vector2.ClampMagnitude((h.tip+r-stitch)*.48f,71+21*dye);
                    var hole=stitch+back;
                    var tail=Vector2.Lerp(stitch,hole+new Vector2(-9-7*dye,8-21*dye),end);
                    var curve=hole+back*(-.51f+.69f*end)+new Vector2(-13*end,4+end*(31*dye-17));
                    var c=Color.Lerp(new Color(.486f,.177f,.049f),new Color(1,.704f,.33f),rip);
                    c.a=.82f*start*(1-end);
                    art.Curve(hole,curve,tail+new Vector2(-4,9*end),tail,2.03f,c,9,.8f);
                }
            }
            if(rip<.001f)return;
            float shine=Ease((h.wrap-.438f)/.41f);
            float flare=shine*(1-h.lash*.49f);
            var center=source+new Vector2(26,-13)*rip;
            art.Wash(center,476*shine,117*shine,new Color(1,.591f,.115f,.32f*flare),-64);
            art.Wash(center,739*shine,364*shine,new Color(1,.532f,.135f,.184f*flare),-64);
            art.Wash(center,1247*shine,637*shine,new Color(1,.574f,.246f,.193f*flare),-54);
            art.Wash(center+new Vector2(-56,23),799*shine,261*shine,new Color(1,.758f,.475f,.132f*flare),-28);
            art.Wash(center+new Vector2(72,4),953*shine,190*shine,new Color(1,.875f,.617f,.119f*flare),-73);
            for(int i=0;i<20;i++){
                float a=Seed(561+i);
                float theta=Seed(77+i)*PI*2;
                float t=Clamp01((h.wrap-.394f-.37f*Seed(349+i))*.934f);
                float age=1-Pow(1-t,2);
                var speed=new Vector2(Cos(theta)*1.31f,Sin(theta));
                Vector2 p=center+speed*(104+age*(128+525*a))+new Vector2(0,42*t*t);
                float alpha=Sin(t*PI)*.73f;
                if(alpha<.01f)continue;
                art.Wash(p,9,9,new Color(1,.57f,.10f,alpha*.65f));
                art.Line(p,p+speed*(1+(1-t)*(2+7*a)),1.1f+1.7f*a,new Color(1,.874f,.467f,alpha),.4f);
            }
            var colour=new Color(1,.798f,.531f,h.lash*.637f);
            art.Field(0,1080,colour,colour);
        }

        internal void FirstLight(float elapsed)
        {
            key="firstLight";
            time=elapsed;
            SetVerticesDirty();
        }

        void FromTheSeam(VertexHelper v)
        {
            var art=new StoryInk(v,default);
            var center=new Vector2(964,498);
            float settle=1-Ease(time/.609f);
            var colour=new Color(1,.798f,.531f,settle*.637f);
            art.Wash(center,739,364,new Color(1,.58f,.179f,.18f*settle),-64);
            art.Wash(center,347,118,new Color(1,.76f,.406f,.087f+.157f*settle),-64);
            art.Field(0,1080,colour,colour);
        }
    }
}
