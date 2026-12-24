using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.BagStory;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        // 편지 원문에 이름표나 별도의 자막을 겹치지 않는다. 본문과 같은 방식으로 한 글자씩 드러낸다.
        void PrepareCard()
        {
            speaker.text=caption.text="";
            progress.enabled=true;
            progress.font=caption.font;
            progress.fontSharedMaterial=caption.font.material;
            progress.enableAutoSizing=false;
            progress.fontSize=47;
            progress.fontStyle=FontStyles.Normal;
            progress.alignment=TextAlignmentOptions.MidlineLeft;
            progress.lineSpacing=23;
            progress.textWrappingMode=TextWrappingModes.NoWrap;
            progress.overflowMode=TextOverflowModes.Overflow;
            progress.color=new Color32(72,41,27,255);
            progress.text=beat.text;
            progress.maxVisibleCharacters=0;
        }

        void ReadCard(ref StoryHands h)
        {
            float k=Rise(h.t,.014f,.725f);
            float spring=Pulse(h.t,.707f,.138f);
            float sway=root.reduceMotion?0:Sin(2.35f*h.t)*k;
            h.turn=8-9.27f*k-.46f*spring+.29f*sway;
            float width=1713+138*k;
            h.frame=new Rect(0,0,width,width*(941f/1672));
            h.frame.center=new Vector2(1026+161*(1-k)+2*sway,606+937*(1-k)-28*spring+4*sway);
            var from=h.Hand(465,409);
            var ink=progress.rectTransform;
            UiWidget.Place(ink,new Rect(from.x-311,from.y-223,622,446));
            ink.localRotation=Quaternion.Euler(0,0,-h.turn);
            ink.localScale=Vector3.one*(width/1851);
            progress.alpha=Rise(h.t,.31f,.547f);
            foreground.Perform(h,StoryForeground.Layer.Card,Glove("address"));
        }

        void Delivery(bool still)
        {
            if(floor!=9 || story.Hunt || !strap || !foundation || !loose || !clasp)return;
            bool give=beat.gesture==Gesture.GiveThread;
            if(!give && beat.gesture!=Gesture.KeepThread)return;
            var h=new StoryHands{key="spool",t=still?4:spokenTime,zoom=1};
            h.Attach(Bag,loose.rectTransform,false);
            h.Produce(give);
            var wood=Glove("blueSpool");
            if(give && h.t<.811f)strap.Behind(h,wood);
            else{
                strap.enabled=false;
                foundation.Perform(h,StoryForeground.Layer.Parcel,wood);
            }
            if(give){
                loose.Perform(h,StoryForeground.Layer.ParcelLoop,stitching);
                if(!still && h.t<1.806f)Bag.face.Look(new Vector2(.89f,.64f),.18f);
            }else clasp.Perform(h,StoryForeground.Layer.Forearm,Glove("longPinch"));
        }
    }

    internal partial struct StoryHands
    {
        internal void Produce(bool give)
        {
            float time=give?t:3;
            float lift=Ease(time,.073f,.911f);
            float place=Ease(time,.922f,1.475f);
            float move=Ease(time,1.36f,2.121f);
            float tap=Beat(time,1.49f,.067f)-.5f*Beat(time,1.61f,.066f);
            float take=give?0:Ease(t,.078f,.611f);
            float up=give?0:Ease(t,.728f,1.557f);
            var rest=new Vector2(613+274*lift-51*move,633-117*Sin(lift*PI)+125*place+5*tap+26*move);
            rest+=new Vector2(657*up,492*up-132*Sin(PI*up));
            float width=236+35*lift+38*move+219*up;
            blade=new Rect(0,0,width,width*941/1672);
            blade.center=rest;
            spin=14-17*lift+12*Sin(PI*lift)-5*place-5*move+5*tap+29*up;
            reach=1;
            draw=Ease(time,1.46f,2.147f);
            effort=place*(1-up);
            turn=39+6*(1-take)+12*up;
            var touchAt=rest+Spin(new Vector2(.188f,-.085f)*width,spin);
            Pin(1732+111*up,69,484,touchAt+new Vector2(426,527)*(1-take)-new Vector2(0,147)*Sin(PI*take));
        }

        internal void Deliver(VertexHelper v)
        {
            if(draw>=1)return;
            var at=root+new Vector2(-7,47);
            var offset=Spin(new Vector2(-6,-4),spin);
            var lay=blade.center+offset;
            var bend=Vector2.Lerp(lay,at+new Vector2(111,61),draw)+new Vector2(0,-93*Sin(PI*draw));
            var tip=Vector2.Lerp(bend,at,draw);
            var bridge=Vector2.Lerp(at,tip,.5f)+new Vector2(88,-93*Sin(PI*draw));
            var from=at;
            var back=Vector2.Lerp(from,bridge,.48f);
            var front=tip+new Vector2(8,-127)*(1-draw);
            float appear=Ease(t,.113f,.386f)*(1-Ease(draw,.687f,1));
            var band=new StoryCord(from,back,front,tip);
            band.Strap(v,21,17,true,.84f,appear);
        }
    }

    public sealed partial class StoryForeground
    {
        void Card(VertexHelper v)
        {
            var bounds=hand.frame;
            var full=new Rect(0,0,1,1);
            var shadow=bounds;
            shadow.center+=new Vector2(-18,29);
            Stamp(v,shadow,full,new Color(.019f,.01f,.008f,.76f),hand.turn);
            Stamp(v,bounds,full,new Color(.945f,.957f,.988f),hand.turn);
        }

        internal static void Spool(VertexHelper v,in StoryHands h)
        {
            var bounds=h.blade;
            var full=new Rect(0,0,1,1);
            var shadow=new Rect(0,0,bounds.width*1.067f,bounds.height*.234f);
            shadow.center=bounds.center+new Vector2(6,bounds.height*.318f);
            if(h.effort>.01f)Stamp(v,shadow,full,new Color(.034f,.019f,.009f,.81f*h.effort),0);
            Stamp(v,bounds,full,new Color(.94f,.95f,.98f),h.spin);
        }
    }
}
