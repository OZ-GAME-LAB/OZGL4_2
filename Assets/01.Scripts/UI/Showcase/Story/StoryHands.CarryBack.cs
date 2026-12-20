using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
using static GameLab.UI.BagStory;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        bool askedAgain;
        bool Fitting=>askedAgain && floor==14 && story.Final=="bread" && beat.art==null && beat.who=="나";
        bool LiftingFriend=>floor==15 && story.Final=="bread" && beat.gesture==Gesture.Buckle;
        bool ByTheHandle=>floor==15 && story.Final=="bread" && beat.action==Interaction.Grip;

        // 등으로 시점이 넘어갈 때 양쪽 그림의 눈과 버클이 같은 위치를 지나간다.
        void TryItOn(bool still)
        {
            if(still || !Fitting)return;
            float down=Rise(spokenTime,.02f,.71f);
            float rise=Rise(spokenTime,.61f,1.488f);
            float change=Rise(spokenTime,1.265f,1.86f);
            float stop=Pulse(spokenTime,1.52f,.28f);
            if(chapter)chapter.enabled=location.enabled=spokenTime<.53f;
            if(compass)compass.SetActive(spokenTime<.53f);
            foreground.clearHands=down;
            var slot=dialogue.bagSlot;
            var baseEye=new Vector2(240,-128);
            var eye=Vector2.Lerp(home+baseEye*homeScale,new Vector2(688,-424),rise);
            float size=homeScale*(1+.807f*rise);
            var q=Quaternion.Euler(0,0,stop*1.48f);
            slot.anchoredPosition=eye-(Vector2)(q*(baseEye*size));
            slot.localScale=Vector3.one*size;
            slot.localRotation=q;
            float timid=Rise(spokenTime,.48f,1.49f);
            Bag.face.ShowMeal(new BagPose{gaze=new Vector2(.09f-.28f*timid,.35f+.51f*down),
                blink=.91f*timid,brow=.27f*timid,smile=-.88f*timid,pupil=-.16f*timid},0);
            Bag.ApplyPose(false);
            if(shade)shade.gameObject.SetActive(rise<.21f);
            if(rise>.001f)background.Focus(.081f*rise);
            if(change>.001f){
                var h=new StoryHands{key="carryBack",effort=change,t=spokenTime};
                PaintPledge(jaws,h,"turnPage","Backdrops/sorryBack");
                if(change<1)PaintPledge(clasp,h,"hoodShadow");
                else clasp.Show(null,0,false);
            }
            caption.alpha=1-Rise(spokenTime,1.34f,1.81f);
        }

        // 손을 닫은 다음 무게가 따라온다. 손바닥 위치는 움직이는 손잡이에서 매 프레임 읽는다.
        void ShoulderBag(float time,bool still)
        {
            float ready=Rise(time,0,.63f);
            float closed=Rise(time,.54f,.856f);
            float weight=Pulse(time,.775f,.133f);
            float lift=Rise(time,.81f,1.46f);
            float swing=Rise(time,1.26f,2.21f);
            float drop=Pulse(time,1.923f,.204f);
            float shake=Pulse(time,1.413f,.164f);
            float size=homeScale+.156f*lift+.39f*swing-.032f*weight;
            var pivot=new Vector2(240,-331);
            var bottom=home+pivot*homeScale;
            var q=Quaternion.Euler(0,0,1.12f*weight+6.28f*lift+2.13f*shake-4.74f*swing);
            bottom+=new Vector2(61*lift-321*swing+16*shake,148*lift-48*swing+18*shake-31*drop);
            var slot=dialogue.bagSlot;
            slot.anchoredPosition=bottom-(Vector2)(q*(pivot*size));
            slot.localRotation=q;
            slot.localScale=Vector3.one*size;
            UiWidget.Place(shade,new Rect(home.x-32,-home.y+homeScale*320,480*homeScale+64,98*(1-lift)));
            if(!still){
                background.Focus(.089f*swing);
                Bag.face.Look(new Vector2(-.32f+.53f*swing,-.57f*ready+.76f*swing),.16f);
            }
            var h=new StoryHands{key="topGrip",t=time,draw=swing,reach=ready,pinch=closed};
            h.Attach(Bag,foreground.rectTransform,false);
            h.tip=h.OnGrip(225,-6);
            h.turn=55+9*ready-4*closed+6*lift+5*swing;
            h.zoom=.531f+.052f*lift+.226f*swing;
            h.cuff=h.tip+new Vector2(-729,405)*(1-ready)+new Vector2(-26,-11)*(1-closed);
            PaintPledge(clasp,h,"shoulder",ReplySheet);
        }
    }

    public sealed partial class StoryForeground
    {
        static void TurnPage(StoryInk art,StoryHands h)
        {
            // 가방을 어깨에 올릴 때 얼굴에 드리운 후드 그림자 속에서 눈과 지퍼를 교체한다.
            bool shadow=h.cel=="hoodShadow";
            const int cols=56,rows=31;
            for(int j=0;j<=rows;j++){
                float v=j/(float)rows;
                for(int i=0;i<=cols;i++){
                    float u=i/(float)cols;
                    float around=Ease(new Vector2((u-.354f)*1.74f,v-.474f).magnitude,.39f,.69f);
                    float sweep=h.t-(1.741f-.161f*u-.163f*v);
                    float change=Ease(sweep,-.034f,.034f);
                    float shade=(1-Ease(Abs(sweep),.009f,.154f))*(1-around)*.893f;
                    var c=shadow?new Color(.062f,.049f,.084f,shade):new Color(1,1,1,Lerp(change,h.effort,around));
                    art.Vertex(new Vector2(u*1920,v*1080),c,u,v);
                    if(i>0 && j>0)art.Link(cols+1);
                }
            }
        }

        static void OverShoulder(StoryInk art,StoryHands h)
        {
            int frame=h.pinch<.055f?0:h.pinch<.61f?1:2;
            float u0=frame==0?0:frame==1?562:1124;
            float w=frame==2?548:562;
            var center=frame switch{
                0=>new Vector2(322,301),1=>new Vector2(319,276),_=>new Vector2(325,249)
            };
            for(int shade=1;shade>=0;shade--){
                for(int j=0;j<=6;j++){
                    float y=j switch{0=>0,1=>211,2=>436,3=>618,4=>803,5=>938,_=>1780};
                    float scale=h.zoom*(1+.156f*Max(0,y-631)/796);
                    float tint=1-.58f*Ease(y,550,1570);
                    var c=shade==1?new Color(.074f,.024f,.021f,.48f*h.reach):
                        new Color(.963f*tint,.861f*tint,.864f*tint);
                    for(int side=0;side<=1;side++){
                        float x=side*w;
                        var r=new Vector2((x-center.x)*scale,(y-center.y)*h.zoom);
                        var p=h.cuff+StoryInk.Turn(r,h.turn)+new Vector2(7,18)*shade;
                        art.Vertex(p,c,(u0+Clamp(x,2,w-2))/1672,Min(938,y)/941);
                    }
                    if(j>0)art.Link(2);
                }
            }
        }
    }
}
