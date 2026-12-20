using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal enum BagFeeling
    {
        None, Listen, Deflect, Startle, Crumbs, Stitch, Tease, Warm, Plead, Worried, Guilty, Watch, Threat, Relieved, Drained, Taste, Flinch, Resist, Faint, EyesShut, Awaken,
        HearScout, Recognized, WatchLamp, AdmitFear, Hesitate, LostSound, NextBridge
    }

    // 대사 문구와 독립된 연기 지시. 기존 스프링이 시선과 얼굴, 열쇠와 지퍼의 움직임을 잇는다.
    internal static class BagActing
    {
        static float Ease(float time,float start,float length=.18f)=>SmoothStep(0,1,(time-start)/length);
        static float Beat(float time,float center,float width){
            float x=(time-center)/width;
            return Exp(-x*x);
        }

        internal static BagPose Pose(BagFeeling feeling,float t,Vector2 gaze)
        {
            var player=new Vector2(.035f,-.09f);
            var hand=new Vector2(.58f,.71f);
            var seam=new Vector2(-.16f,.86f);
            var p=new BagPose{gaze=gaze};
            switch(feeling){
                case BagFeeling.HearScout:
                    // 돌소리를 찾은 눈이 먼저 움직이고 끈이 뒤따른다.
                    float locate=Ease(t,.05f,.14f);
                    p.gaze=Vector2.Lerp(player,new Vector2(.95f,.29f),locate);
                    p.wide=locate*(1.06f-.52f*Ease(t,.52f,.48f));
                    p.pupil=-.3f*locate;p.brow=-.44f;p.smile=-.64f;
                    p.lean=-2.8f*Beat(t,.42f,.32f)-.54f*locate;p.key=7*Beat(t,.55f,.2f)-3*Beat(t,.83f,.22f);
                    break;
                case BagFeeling.Recognized:
                    float caught=Ease(t,.62f,.14f);
                    p.gaze=Vector2.Lerp(new Vector2(.85f,.21f),player,caught);
                    p.wide=.28f+.65f*Beat(t,.85f,.21f);p.pupil=-.26f*caught;
                    p.blink=BagPose.Blink(t,1.14f,.21f);p.smile=-.78f*caught;
                    p.lean=-1.24f+2.3f*caught;p.rise=-2.4f*caught;
                    break;
                case BagFeeling.WatchLamp:
                    p.gaze=Vector2.Lerp(new Vector2(.71f,.5f),new Vector2(.94f,-.22f),Ease(t,.18f,.83f));
                    p.smile=-.52f;p.brow=-.47f;p.lean=-1.6f*Ease(t,.25f,.57f);
                    break;
                case BagFeeling.AdmitFear:
                    float sink=Ease(t,.43f,.79f);
                    p.gaze=Vector2.Lerp(new Vector2(.94f,-.23f),new Vector2(.41f,.89f),sink);
                    p.blink=BagPose.Blink(t,.61f,.39f);p.rise=-3.24f*sink;
                    p.lean=-1.4f+2.2f*sink;p.smile=-.69f;p.brow=-.55f;
                    break;
                case BagFeeling.Hesitate:
                    p.gaze=Vector2.Lerp(new Vector2(.41f,.89f),player,.77f*Ease(t,.37f,.29f));
                    p.rise=-3.24f;p.lean=.8f;p.smile=-.69f;p.brow=-.55f;
                    break;
                case BagFeeling.LostSound:
                    p.gaze=Vector2.Lerp(player,new Vector2(.84f,.28f),Ease(t,.63f,.43f));
                    p.blink=BagPose.Blink(t,.36f,.38f);
                    p.smile=-.85f;p.brow=-.54f;p.rise=-2.9f;p.lean=.66f;
                    break;
                case BagFeeling.NextBridge:
                    float resolve=Ease(t,.31f,.63f);
                    p.gaze=Vector2.Lerp(new Vector2(.84f,.28f),new Vector2(.91f,-.5f),resolve);
                    p.gaze=Vector2.Lerp(p.gaze,player,Ease(t,1.74f,.33f));
                    p.lean=.66f-2.16f*resolve+1.4f*Ease(t,1.61f,.65f);
                    p.rise=-2.9f*(1-resolve);p.smile=-.61f;p.brow=-.36f;
                    break;
                case BagFeeling.Listen:
                    p.gaze=Vector2.Lerp(seam,new Vector2(.72f,.45f),Ease(t,.48f,.29f));
                    p.blink=BagPose.Blink(t,.38f,.15f);
                    p.wide=.69f-.4f*Ease(t,.38f);
                    p.pupil=.2f;p.brow=.38f;
                    p.lean=-1.57f+.78f*Ease(t,.91f,.48f);
                    p.rise=-2.36f*Beat(t,.49f,.36f);
                    break;
                case BagFeeling.Deflect:
                    p.gaze=Vector2.Lerp(new Vector2(.93f,.52f),new Vector2(-.77f,-.42f),Ease(t,.35f,.08f));
                    p.gaze=Vector2.Lerp(p.gaze,player,Ease(t,1.19f,.12f));
                    p.blink=BagPose.Blink(t,.32f,.19f);
                    p.wide=.77f*(1-Ease(t,.46f));
                    p.brow=.61f;p.pupil=-.22f;
                    p.smile=-.56f+.72f*Ease(t,.74f);
                    p.lean=1.12f*Beat(t,.76f,.41f);p.rise=-2.3f*Beat(t,.27f,.2f);
                    break;
                case BagFeeling.Startle:
                    p.gaze=Vector2.Lerp(player,seam,Ease(t,.11f,.09f));
                    p.wide=1.11f-.79f*Ease(t,.38f,.5f);p.pupil=-.31f;
                    p.smile=-.58f;p.blink=BagPose.Blink(t,.27f);
                    p.rise=3.9f*Beat(t,.16f,.094f)-2.2f*Beat(t,.36f,.13f);
                    break;
                case BagFeeling.Taste:
                    float chew=Beat(t,.14f,.11f)+.71f*Beat(t,.48f,.14f);
                    float ask=Ease(t,.91f,.17f);
                    p.mouth=.32f*chew;
                    p.gaze=Vector2.Lerp(seam,new Vector2(.94f,.57f),ask);
                    p.squint=.76f*chew;
                    p.blink=BagPose.Blink(t,.55f,.31f);
                    p.wide=.88f*ask;p.pupil=.58f*ask;
                    p.smile=.66f*Ease(t,.63f,.42f);
                    p.lean=1.31f*ask;p.rise=-2.5f*chew;
                    break;
                case BagFeeling.Crumbs:
                    float peek=Ease(t,.43f,.09f)*(1-Ease(t,.84f,.17f));
                    p.gaze=Vector2.Lerp(new Vector2(.89f,.67f),player,peek);
                    p.blink=BagPose.Blink(t,.78f,.14f);
                    p.wide=.57f+.4f*peek;p.pupil=.37f-.21f*peek;
                    p.smile=.51f-.52f*peek;p.lean=-1.48f+.83f*peek;
                    p.rise=1.52f*Beat(t,.51f,.17f);
                    break;
                case BagFeeling.Stitch:
                    float nip=Beat(t,.65f,.065f);
                    p.gaze=Vector2.Lerp(hand,new Vector2(.96f,.56f),Ease(t,.57f,.13f));
                    p.mouth=.34f*Beat(t,.35f,.14f);
                    p.squint=.51f+.48f*nip;p.lean=-1.35f+2.81f*nip;
                    p.rise=-1.6f+2.65f*Beat(t,.71f,.12f);p.blink=BagPose.Blink(t,.59f,.135f);
                    break;
                case BagFeeling.Tease:
                case BagFeeling.Warm:
                    bool grin=feeling==BagFeeling.Tease;
                    p.gaze=Vector2.Lerp(grin?new Vector2(-.66f,.16f):hand,player,Ease(t,.28f,.16f));
                    p.smile=(grin?1.09f:.85f)*Ease(t,.19f,.29f);
                    p.squint=grin?.82f:.31f;p.pupil=grin?-.08f:.23f;
                    p.brow=grin?.68f:.15f;
                    p.blink=BagPose.Blink(t,grin?.91f:.63f,grin?.18f:.31f);
                    p.lean=grin?1.23f:-.76f;p.rise=1.9f*Beat(t,.42f,.21f);
                    break;
                case BagFeeling.Guilty:
                case BagFeeling.Plead:
                    float brave=feeling==BagFeeling.Plead?Ease(t,.35f,.26f):.56f*Ease(t,1.21f,.64f);
                    p.gaze=Vector2.Lerp(new Vector2(-.62f,.79f),player,brave);
                    p.pupil=.21f*brave;p.wide=.53f*brave;p.brow=-.55f;
                    p.blink=BagPose.Blink(t,.16f,.3f);
                    p.smile=-.83f+.36f*brave;
                    p.lean=.95f*(1-brave);p.rise=-2.73f+2.21f*brave;
                    break;
                case BagFeeling.Watch:
                case BagFeeling.Threat:
                    bool threat=feeling==BagFeeling.Threat;
                    float fix=Ease(t,threat?.04f:.55f,threat?.15f:.39f);
                    p.gaze=Vector2.Lerp(hand,new Vector2(.01f,.025f),fix);
                    p.pupil=-.14f-.19f*fix;p.brow=-.54f;
                    p.squint=(threat?.84f:.63f)*fix;p.smile=(threat?.94f:.54f)*Ease(t,.42f,.73f);
                    p.lean=-.93f+.71f*fix;p.rise=-2.45f*fix;
                    break;
                case BagFeeling.Worried:
                    p.gaze=Vector2.Lerp(hand,player,Ease(t,.41f,.14f));
                    p.brow=-.63f;p.pupil=-.26f+.33f*Ease(t,.65f);
                    p.wide=1.03f-.61f*Ease(t,.63f);p.smile=-.89f;
                    p.rise=2.8f*Beat(t,.16f,.105f)-1.63f*Beat(t,.56f,.31f);
                    p.blink=BagPose.Blink(t,.32f,.14f);p.lean=-1.1f*Beat(t,.46f,.28f);
                    break;
                case BagFeeling.Relieved:
                    p.gaze=Vector2.Lerp(hand,player,Ease(t,.19f));
                    p.blink=BagPose.Blink(t,.18f,.46f);
                    p.smile=.71f*Ease(t,.34f,.39f);p.pupil=.24f;
                    p.rise=-3.21f*Beat(t,.44f,.23f);p.squint=.32f;
                    break;
                case BagFeeling.Flinch:
                    p.gaze=seam;
                    p.brow=-.64f;p.smile=-.75f;
                    p.blink=Ease(t,.37f,.15f);
                    p.rise=-2.5f*p.blink;p.lean=.65f*p.blink;
                    break;
                case BagFeeling.Resist:
                    // 먼저 입이 열리고, 시선이 손으로 돌아온 뒤에야 버틴다.
                    float open=Ease(t,.14f,.24f);
                    float stop=Ease(t,.68f,.15f);
                    p.gaze=Vector2.Lerp(player,hand,stop);
                    p.pupil=-.38f*open+.52f*stop;
                    p.wide=.7f*open-.42f*stop;p.brow=-.8f*stop;
                    p.mouth=open*(.93f-.42f*stop);
                    p.zip=-19*p.mouth;
                    p.smile=-.8f*stop;
                    p.key=12*Beat(t,.84f,.13f);
                    p.blink=BagPose.Blink(t,.61f,.15f);
                    break;
                case BagFeeling.Faint:
                case BagFeeling.EyesShut:
                case BagFeeling.Awaken:
                    // 꿰매는 동안에는 다음 줄로 넘어가도 눈을 감고 있다.
                    bool waking=feeling==BagFeeling.Awaken;
                    float closed=waking?1-Ease(t,.54f,1.01f):feeling==BagFeeling.Faint?Ease(t,.18f,.92f):1;
                    p.blink=closed;
                    p.rise=-5*closed;
                    p.lean=1.45f*closed;
                    p.brow=.52f;
                    p.smile=-.48f;
                    p.gaze=Vector2.Lerp(seam,player,waking?Ease(t,1.23f,.71f):0);
                    break;
                case BagFeeling.Drained:
                    p.gaze=Vector2.Lerp(new Vector2(-.26f,.93f),player,Ease(t,.45f));
                    p.blink=BagPose.Blink(t,.38f,.22f);p.lean=1.39f;
                    p.brow=.64f;p.smile=-.48f;p.rise=-1.57f*Beat(t,.44f,.21f);
                    break;
            }
            return p;
        }
    }

    public sealed partial class BagStoryView
    {
        internal void Direct(float dt,bool reduced)
        {
            if(book.activeSelf || actor)return;
            var feeling=beat.feeling;
            if(feeling==BagFeeling.None && !string.IsNullOrEmpty(beat.who) && beat.who!="가방" && beat.who!="나")
                feeling=beat.cue==BagStory.Cue.Echo?BagFeeling.Startle:BagFeeling.Listen;
            if(feeling==BagFeeling.None && beat.who=="가방" && story.Voice=="hunger")
                feeling=BagFeeling.Watch;
            var look=beat.who=="나"?new Vector2(.12f,-.17f):new Vector2(.02f,-.04f);
            var pose=BagActing.Pose(feeling,spokenTime,look);
            if(Bag.face.Directed && (feeling==BagFeeling.None || beat.action!=BagStory.Interaction.None || beat.gesture==BagStory.Gesture.Tug))
                pose.gaze=Bag.face.Aim();
            if(!reduced && beat.gesture==BagStory.Gesture.Coin)
            {
                pose.mouth=.51f*Pulse(spokenTime,.19f,.086f);
                pose.gaze=Vector2.Lerp(new Vector2(.1f,-.1f),new Vector2(.84f,.59f),Rise(spokenTime,.18f,.87f));
                pose.blink=BagPose.Blink(spokenTime,.785f,.12f);
            }
            if(changing && !reduced){
                float u=spokenTime/ChangeLength;
                pose.blink=SmoothStep(0,1,InverseLerp(.27f,.45f,u))*(1-SmoothStep(0,1,InverseLerp(.56f,.79f,u)));
                pose.gaze=new Vector2(.32f,.59f)*Clamp01(1-u);
                pose.smile=0;
            }
            if(spokenTime>2.8f && feeling is not (BagFeeling.Flinch or BagFeeling.Faint or BagFeeling.EyesShut))pose.blink=BagPose.Blink((spokenTime-2.8f)%4.12f,.36f);
            if(StarVisible){
                pose.mouth=.79f;
                pose.gaze=Vector2.zero;
                pose.brow=.51f;
                pose.smile=-.2f;
            }
            Bag.face.Tick(dt,reduced,pose,true);
            if(reduced && (StarVisible || feeling is BagFeeling.Faint or BagFeeling.EyesShut))
                Bag.face.ShowMeal(new BagPose{blink=StarVisible?0:1},StarVisible?1:0);
        }
    }
}
