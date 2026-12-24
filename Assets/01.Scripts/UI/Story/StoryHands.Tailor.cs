using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        // 수선공의 말에 시선이 옮겨 간다. 다음 문장을 기다리는 동안에는 도구를 그 자리에 둔다.
        void InspectStitch(float t,bool still)
        {
            bool reply=beat.closing;
            bool ask=beat.gesture==BagStory.Gesture.LiftStitch;
            float start=reply?4:ask?spokenTime:0;
            float stop=reply?spokenTime:0;
            float close=still?0:StoryHands.Ease(start,0,1.28f)*(1-.2f*StoryHands.Ease(stop,1.7f,3.11f));
            float lens=still?0:.043f*StoryHands.Ease(t,0,3.13f)+.527f*close;
            var aim=new Vector2(.083f,.04f)*close;
            background.Focus(lens,aim);
            var h=new StoryHands{key=shot,t=t,zoom=1/(1-lens)};
            h.FindStitch(start,stop,aim,still);
            foreground.Perform(h,StoryForeground.Layer.Tailor,stitching);
        }
    }

    internal partial struct StoryHands
    {
        internal void FindStitch(float start,float stop,Vector2 aim,bool still)
        {
            offset=new Vector2(960,540)*(1-zoom)+Vector2.Scale(aim,new Vector2(-1920,1080))*zoom;
            float settle=Ease(start,.598f,1.347f);
            float back=Ease(stop,1.016f,1.904f);
            float probe=Ease(start,1.274f,1.66f)*(1-Ease(stop,.84f,1.34f));
            float arc=Ease(start,1.50f,1.989f)*(1-Ease(stop,.51f,.882f));
            float drift=Sin(t*5.04f+.33f)*.28f*arc;
            draw=still?0:arc*15.8f+drift-1.37f*Beat(stop,.91f,.052f)+.56f*Beat(stop,.981f,.069f);
            lash=still?0:settle*(1-back);
            turn=18-12*probe-2.7f*arc+14*back+.36f*drift;
            tip=Patch(981,389)+zoom*new Vector2(451*(1-lash)+22*(1-probe),-91*(1-lash)-draw+3*(1-probe));
        }

        Vector2 Patch(float x,float y)=>new Vector2(x,y)*(1920/1672f)*zoom+offset;

        // 6층 마지막 땀은 다른 땀보다 길고, 안쪽 구멍에서 오른쪽 위로 비껴 나간다.
        internal void Inspect(VertexHelper v)
        {
            var a=Patch(972,400);
            var b=Patch(1006,370);
            var bias=new Vector2(-3,-6-draw*1.38f)*zoom;
            var thread=new StoryCord(a,Vector2.Lerp(a,b,.32f)+bias,Vector2.Lerp(a,b,.73f)+bias*.65f,b);
            // 두 바늘 구멍은 도구를 뺄 때도 움직이지 않는다.
            var ink=new Color(.104f,.041f,.028f,.86f);
            for(int side=0;side<2;side++){
                var hub=side==0?a:b;
                var axis=new Vector2(0,4.1f)*zoom;
                var rise=new Vector2(5.3f,0)*zoom;
                Pair(v,hub-axis,hub-axis*.91f,ink,ink,false);
                Pair(v,hub-rise,hub+rise,ink,ink,true);
                Pair(v,hub+axis*.91f,hub+axis,ink,ink,true);
            }
            var length=b-a;
            var cast=Vector2.up*zoom*4.2f;
            var row=Vector2.Perpendicular(length.normalized)*zoom*3.1f;
            Pair(v,a+cast-row,a+cast+row,ink,ink,false);
            Pair(v,b+cast-row,b+cast+row,ink,ink,true);
            if(lash>.004f){
                var bar=new Vector2(Cos(turn*Deg2Rad),Sin(turn*Deg2Rad))*zoom;
                var edge=Vector2.Perpendicular(bar);
                Awl(v,tip+edge*(11+draw*.74f)+bar*4,bar,edge,true);
                Awl(v,tip,bar,edge,false);
            }
            thread.Star(v,5.78f*zoom,.96f);
        }

        static void Awl(VertexHelper v,Vector2 p,Vector2 axis,Vector2 side,bool shade)
        {
            // 납작한 끝, 강철 몸통, 황동 띠와 나무 손잡이 순서로 그린다.
            var line=shade?new Color(.015f,.008f,.014f,.53f):new Color(.088f,.048f,.037f);
            var glint=new Color(1,.902f,.698f);
            var alloy=new Color(.61f,.565f,.525f);
            var steel=new Color(.218f,.211f,.25f);
            var edge=new Color(.37f,.213f,.099f);
            var gold=new Color(.893f,.565f,.188f);
            var nut=new Color(.276f,.115f,.047f);
            var grain=new Color(.536f,.206f,.075f);
            void Stem(float x,float y,float r,bool join,Color top,Color bottom){
                var center=p+axis*x+side*y;
                Pair(v,center-side*r,center+side*r,top,bottom,join);
            }
            Stem(-3,-5,.35f,false,line,line);
            Stem(3,.2f,1.94f,true,line,line);
            Stem(16,2.4f,2.51f,true,line,line);
            Stem(89,2.4f,5.92f,true,line,line);
            Stem(103,2.4f,6.14f,true,line,line);
            Stem(105,2.4f,10.92f,true,line,line);
            Stem(114,2.4f,13.22f,true,line,line);
            Stem(152,2.4f,13.22f,true,line,line);
            Stem(181,2.4f,10.82f,true,line,line);
            Stem(245,2.4f,21.76f,true,line,line);
            Stem(483,2.4f,27.82f,true,line,line);
            if(shade)return;
            Stem(-2,-4.2f,.17f,false,glint,edge);
            Stem(4,.1f,.77f,true,glint,alloy);
            Stem(16,2,1.5f,true,glint,steel);
            Stem(86,2,4.46f,true,glint,steel);
            Stem(103,2,4.7f,true,alloy,steel);
            Stem(17,1.1f,.54f,false,glint,alloy);
            Stem(88,-.66f,1,true,glint,alloy);
            Stem(94,-.63f,.06f,true,line,edge);
            Stem(105,2,8.6f,false,gold,edge);
            Stem(114,2,11.48f,true,glint,edge);
            Stem(147,2,11.48f,true,gold,edge);
            for(int i=0;i<3;i++){
                float x=i==2?142:114+i*6;
                Stem(x,2,11.3f,false,edge,line);
                Stem(x+2,2,11.59f,true,nut,line);
                Stem(x+3,2,11.24f,true,glint,edge);
            }
            Stem(109,-2,2.15f,false,glint,gold);
            Stem(115,-4,1.62f,true,glint,glint);
            Stem(127,-4,1.03f,true,glint,gold);
            Stem(152,2,10.38f,false,nut,line);
            Stem(181,2,9.22f,true,grain,line);
            Stem(245,2,19.49f,true,grain,nut);
            Stem(482,2,25.41f,true,nut,line);
            Stem(169,-4,.16f,false,edge,line);
            Stem(189,-4,2.2f,true,grain,nut);
            Stem(239,-9,3.47f,true,grain,edge);
            Stem(286,-11,.18f,true,grain,line);
            Stem(205,2,12.39f,false,gold,nut);
            Stem(209,2,13.14f,true,glint,edge);
            Stem(213,2,14.1f,true,edge,nut);
        }
    }
}
