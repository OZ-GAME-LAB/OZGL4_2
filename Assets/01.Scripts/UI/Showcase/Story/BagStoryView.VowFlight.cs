using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        // 마지막 자세의 찢어진 매듭과 색을 유지한다. 손이 실제로 누르는 부분만 움직인다.
        void Bedside(ref StoryHands h)
        {
            if(!foundation)return;
            var f=new VowFrame{key=shot,t=shotTime,rig=h,size=1.99f,ink=1};
            foundation.material=strapHide;
            foundation.Vow(f,VowPlane.Bed,stitching);
        }

        void Counter(bool still)
        {
            float t=still?6:shotTime;
            var f=new VowFrame{key=shot,t=t,still=still,ink=1};
            var h=new StoryHands{key=shot,zoom=1,t=t};
            speaker.alpha=1;
            background.canvasRenderer.SetColor(Color.white);
            background.Light(t,1);
            background.Fall(0,0);
            background.Focus(0);
            if(air)air.Show(null,0,false);
            if(foreground)foreground.Show(null,0,false);
            if(shot=="loafAlone"){
                // 그 사이 가방은 눈 한 번 깜빡이지 않는다.
                f.slot=new Vector2(540,719);
                f.size=1.832f;
                f.roll=-1.68f;
                f.squash=.91f;
                var face=new BagPose{blink=1,brow=-.39f,squint=.16f,rise=-3,lean=-.94f};
                Bag.ShowSeam(cut:1,life:0);
                VowPose(ref f,face,new Color(.874f,.724f,.612f),0,true);
                loose.material=strapHide;
                loose.Vow(f,VowPlane.Bench,stitching);
            }else{
                // 두 끝을 남겨 놓고 천을 집던 손이 한 번 멎는다. 빵에 손이 겹치지 않게 모서리로 간다.
                h.PauseOverCloth();
                h.frame.position+=new Vector2(190,57);
                clasp.Perform(h,StoryForeground.Layer.Pincer,Glove("pinchHand"));
            }
            f.ink=still?1:Rise(t,0,shot=="loafAlone"?.48f:.33f);
            Wash(f);
        }

        void AgainstTeeth(ref VowFrame f)
        {
            float t=f.t;
            if(shot=="vowLook"){
                float scan=Rise(t,.04f,.81f)-.62f*Rise(t,1.09f,3.26f);
                background.Focus(.18f,new Vector2(-.074f+.144f*scan,.024f));
                foreground.Vow(f,VowPlane.Sword,Glove("steadySword"));
                return;
            }
            if(shot=="vowDark"){f.ink=0;return;}
            if(shot=="vowFall"){
                float tumble=Rise(t,.035f,.569f);
                float strike=Pulse(t,.57f,.07f);
                f.ink=Rise(t,.05f,.32f)*(1-Rise(t,.55f,.87f));
                if(!f.still){
                    background.Fall(-6-23*tumble-3*strike,.042f+.129f*tumble);
                    background.Focus(.117f+.06f*strike);
                }
                return;
            }
        }

        void AfterSeam(ref VowFrame f)
        {
            float t=f.t;
            if(shot=="vowOpen"){
                f.light=1-Rise(t,0,.61f);
                float widen=1-Rise(t,0,1.58f);
                background.Focus(.52f*widen,new Vector2(-.033f,.088f)*widen);
            }else if(shot=="vowFirst"){
                f.ink=.71f+.29f*Rise(t,0,.73f);
                background.Focus(.16f-.07f*Rise(t,0,2.87f),new Vector2(-.022f,-.011f));
            }else if(shot=="vowMany"){
                float clear=Rise(t,.67f,2.5f);
                f.ink=1-.59f*Rise(t,2.03f,2.39f);
                background.Focus(.084f+.167f*clear,new Vector2(-.032f+.139f*clear,-.034f+.038f*clear));
            }else if(shot=="vowCarry"){
                f.ink=Rise(t,.02f,.654f);
                background.Focus(.04f*(1-Rise(t,0,2.97f)));
            }
        }
    }
}
