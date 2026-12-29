using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 가방, 소매, 금실이 같은 지퍼의 좌표를 쓴다. 배경과 손도 이 자세를 기준으로 그린다.
    internal struct VowFrame
    {
        internal string key;
        internal float t,size,squash,roll,ink,thread,draw,tear,load,light,spark,travel,effort,reach,zoom;
        internal Vector2 slot,focus,tip,tail,needle,spool,shadow,near,far,brace;
        internal bool still;
        internal StoryHands rig;
        internal Rect field;
        internal float lid,look,dim,press;
        internal Vector2 Jaw(float x,float y)=>rig.jawOrigin+rig.jawU*(x/170)+rig.jawV*(y/56);
        internal Vector2 Side=>Jaw(-62.8f,40.3f);
        internal Vector2 OnSheet(Vector2 p)=>(p-Vector2.one*zoom*.5f-focus)/(1-zoom);
    }

    public sealed partial class BagStoryView
    {
        bool VowPause=>ReelFor(shot)!=null?HoldReel():VowCut.Is(shot) && shotTime<VowCut.Hold(shot,root.reduceMotion);
        bool QuietCut=>TimedReel || AtBed || shot=="bandage" && !Waiting && !root.reduceMotion && !story.Gripped ||
            VowCut.Is(shot) && string.IsNullOrEmpty(beat.text);
        Vector2 vowNeedle;
        RawImage lipPull;
        Material lining;
        Material strapHide;
        StoryForeground forelight;
        bool composingVow;
        static readonly int BreathId=Shader.PropertyToID("_Breath");

        // 금실이 터지는 순간이나 품에 닿는 순간에 다음 배경을 처음 읽지 않도록 컷 직전에 나눠 둔다.
        static void NextVowPlate(string current)
        {
            string next=current switch{
                "quietWing"=>"vowHinge",
                "vowWarn"=>"vowJowl",
                "vowBurst"=>"vowPivot",
                "vowRush"=>"vowFlinch",
                "vowNear"=>"vowTrace",
                "vowTurn"=>"vowBrake",
                "vowFall"=>"vowPath",
                "vowDrag"=>"vowResolve",
                "vowFirst"=>"vowAfter",
                "vowMany"=>"vowReturn",
                "vowStrain"=>"vowArms",
                "vowStill"=>"openedWay",
                "vowStar"=>"passage",
                "vowHome"=>"vowCradle",
                "vowSorry"=>"vowDescent",
                "vowNest"=>"vowBed",
                "vowFound"=>"vowRepaired",
                "bandage"=>"vowCrumbs",
                "loafAlone"=>"wrongStitch",
                _=>null
            };
            if(next!=null)Resources.LoadAsync<Texture2D>(StoryArt.Path("Backdrops/"+next));
        }

        // 원래 맨 앞에 그리는 금장식을 입 뒤에 둔다. 같은 얼굴 좌표의 지퍼와 실밥이 함께 가린다.
        RectTransform inset;
        Transform insetParent;
        int insetIndex;
        Vector2 insetPlace;
        void PocketBehind(bool under)
        {
            if(!under){
                // 계층 전체가 꺼지는 순간에는 부모를 바꿀 수 없다. 다음 표시 전에 되돌린다.
                if(inset && insetParent && !gameObject.activeInHierarchy)return;
                if(inset && insetParent){
                    inset.SetParent(insetParent,false);
                    inset.SetSiblingIndex(insetIndex);
                    inset.anchoredPosition=insetPlace;
                }
                inset=null;
                insetParent=null;
                return;
            }
            if(inset || !Bag || !Bag.Stitched)return;
            var brass=Bag.GetComponentInChildren<BagInlay>(true);
            if(!brass)return;
            var mouth=Bag.face.jaw.rectTransform;
            inset=brass.rectTransform;
            insetParent=inset.parent;
            insetIndex=inset.GetSiblingIndex();
            insetPlace=inset.anchoredPosition;
            var pin=inset.position;
            inset.SetParent(mouth.parent,false);
            inset.SetSiblingIndex(mouth.GetSiblingIndex());
            inset.position=pin;
        }

        void BeginVow(bool fresh)
        {
            if(!fresh)return;
            if(inset && !composingVow)PocketBehind(false);
            if(floor==15 && story.MouthSewn){NextVowPlate(shot);CueReel();}
            if(!VowCut.Is(shot) && shot!="bandage" && !VowCut.Bakery(shot)){
                if(composingVow)EndVow();
                return;
            }
            composingVow=true;
            if(shot=="vowStrain" || shot=="vowRush" || shot=="vowStill")PocketBehind(true);
            if(shot=="vowOpen")PocketBehind(false);
            if(lipPull)lipPull.enabled=false;
            if(forelight)forelight.Show(null,0,false);
            if(contactPlane)contactPlane.Show(null,0,false);
            if(foundation)foundation.material=null;
            if(loose && loose.material==strapHide)loose.material=null;
            if(shot=="bandage" || VowCut.Bakery(shot)){
                PreparePull();
                if(shot=="bandage")Glove("replyCels");
                else Glove("pinchHand");
                PullLip(0);
            }
            if(shot=="vowPair"){
                Glove("Backdrops/vowTrust");Glove("Backdrops/threadFinger");
                Clip("VowPass");Clip("VowDraw");Clip("VowTie");Clip("Unspool");
            }
            if(shot=="vowStrain"){
                Glove("steadySword");Glove("fangs");Glove("wrist");
                Glove("Backdrops/innerBurgundy");Glove("Backdrops/paddedStar");
                Clip("HuntStrain");Clip("BreakStitches");Clip("LiningBreath");
                Clip("VowStone");Clip("VowInch");Clip("VowHush");
                PreparePull();
            }
            if(shot=="vowLook")Glove("Backdrops/vowArms");
            if(shot=="vowCatch"){
                Glove("Backdrops/openedWay");Glove("Backdrops/passage");
            }
            if(shot=="vowRush")Bag.ShowSeam(cut:1);
        }

        void PreparePull()
        {
            if(lipPull)return;
            var shader=Resources.Load<Shader>("GameLab/Story/VowPull");
            if(!shader || !shader.isSupported)return;
            var go=new GameObject("Lining under stitches",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));
            lipPull=go.GetComponent<RawImage>();
            lipPull.raycastTarget=false;
            lipPull.maskable=false;
            lipPull.enabled=false;
            var rt=lipPull.rectTransform;
            rt.SetParent(Bag.face.jaw.rectTransform,false);
            rt.SetAsFirstSibling();
            rt.sizeDelta=new Vector2(306,174);
            rt.anchoredPosition=Vector2.zero;
            lining=new Material(shader){name="The last order",hideFlags=HideFlags.HideAndDontSave};
            lining.SetTexture("_Lining",Glove("Backdrops/innerBurgundy"));
            lining.SetTexture("_Patch",Glove("Backdrops/paddedStar"));
            lipPull.texture=Glove("fangs");
            lipPull.material=lining;
            shader=Resources.Load<Shader>("GameLab/Story/VowHide");
            if(shader && shader.isSupported)strapHide=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
        }
        void PullLip(float opening,float heat=0,float fading=0)
        {
            if(!lipPull && opening>0)PreparePull();
            if(!lipPull)return;
            Bag.SetGap(opening);
            lipPull.enabled=opening>.001f;
            if(lipPull.enabled)lining.SetVector(BreathId,new Vector4(opening,heat,fading,0));
        }
        // 스토리의 마지막 자세가 끝난 뒤에는 일반 가방의 Update부터 멈춘다.
        // LateUpdate에서 눈만 닫아도 그 전에 장식과 표정의 대기 동작이 이미 한 번 돈다.
        TalkingBag quietActor;
        void StopIdle(bool hold)
        {
            if(!hold){
                if(quietActor)quietActor.DrivenByTransition=false;
                quietActor=null;
                return;
            }
            if(!Bag || !Bag.Stitched || Bag.DrivenByTransition)return;
            quietActor=Bag;
            quietActor.DrivenByTransition=true;
        }

        void EndVow()
        {
            ClearReel();
            StopIdle(false);
            PocketBehind(false);
            if(!composingVow)return;
            composingVow=false;
            if(lipPull)lipPull.enabled=false;
            if(foundation)foundation.material=null;
            if(forelight)forelight.Show(null,0,false);
            if(contactPlane)contactPlane.Show(null,0,false);
            if(loose && loose.material==strapHide)loose.material=null;
            if(Bag)Bag.ResetSeam();
            if(background){background.canvasRenderer.SetColor(Color.white);background.Fall(0,0);}
            if(shade && shade.TryGetComponent<Graphic>(out var mat))mat.canvasRenderer.SetAlpha(1);
            if(Bag && Bag.face.iris)Bag.face.iris.canvasRenderer.SetColor(Color.white);
            speaker.alpha=1;
        }
        void ReleaseVow()
        {
            EndVow();
            if(lining)Destroy(lining);
            if(strapHide)Destroy(strapHide);
        }

        void Wash(in VowFrame f)
        {
            if(!forelight){
                var go=new GameObject("Dusk",typeof(RectTransform),typeof(CanvasRenderer),typeof(StoryForeground));
                forelight=go.GetComponent<StoryForeground>();
                forelight.raycastTarget=false;
                var rect=forelight.rectTransform;
                rect.SetParent(air.rectTransform.parent,false);
                rect.SetSiblingIndex(air.rectTransform.GetSiblingIndex()+1);
                rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
                rect.offsetMin=rect.offsetMax=Vector2.zero;
            }
            forelight.Vow(f,VowPlane.Wash,Texture2D.whiteTexture);
        }

        void VowPose(ref VowFrame f,BagPose pose,Color color,float mouth=0,bool fixedPose=false)
        {
            float sx=f.size*(1+.077f*f.squash),sy=f.size*(1-.217f*f.squash);
            var slot=dialogue.bagSlot;
            var tilt=Quaternion.Euler(0,0,f.roll);
            slot.localRotation=tilt;
            slot.localScale=new Vector3(sx,sy,f.size);
            slot.anchoredPosition=new Vector2(f.slot.x,-f.slot.y)-(Vector2)(tilt*new Vector3(240*sx,-347*sy));
            Bag.face.ShowMeal(pose,mouth);
            Bag.ApplyPose(fixedPose || f.still);
            f.rig.Attach(Bag,foreground.rectTransform,false);
            f.shadow=f.slot+new Vector2(-f.roll*1.15f,-9*f.size);
            bool grounded=VowCut.AtSleeve(f.key) || f.key=="loafAlone";
            float width=(grounded?544:492)*sx;
            float contact=13+Min(19,Abs(f.roll)*1.96f)*sy;
            float level=grounded?f.slot.y+contact:f.shadow.y+5*sy;
            float depth=(grounded?117:94)*sy;
            UiWidget.Place(shade,new Rect(f.shadow.x-.5f*width,level-depth*.5f,width,depth));
            if(shade.TryGetComponent<StoryPlate>(out var cushion)){
                cushion.Ground(grounded);
                cushion.canvasRenderer.SetAlpha(f.ink);
            }
            if(leatherLight!=color){
                leatherLight=color;
                foreach(var part in parts)if(part!=Bag.face.iris)part.canvasRenderer.SetColor(color);
            }
            Bag.face.iris.canvasRenderer.SetColor(Color.Lerp(Color.white,color,.69f));
        }

        // 원본 물기에서 오른손을 향해 뛰어드는 구간은 그대로 둔다. 이가 닿기 전에만 방향을 바꾼다.
        bool RenderVow(float previous,float time,bool still)
        {
            // 적은 움직임으로 이미 침상이 보인 뒤 설정을 바꿔도 눈을 뜨는 암전을 다시 씌우지 않는다.
            if(still && shot=="bandage")shotTime=Max(shotTime,StoryHands.Lock(shot));
            if(composingVow)StopIdle(ReelFor(shot)=="VowStitch" || shot is "vowFound" or "bandage" or "loafAlone" ||
                shot=="vowRest" && (still || time>=2.91f));
            if(composingVow && ProjectReel(still))return true;
            if(VowCut.Bakery(shot)){
                Counter(still);
                return true;
            }
            if(!VowCut.Is(shot))return false;
            if(!book.activeSelf)VowSounds(previous);
            if(shot=="vowRush" && !still && time>=.452f){
                PullLip(0);
                if(loose)loose.Show(null,0,false);
                if(clasp)clasp.Show(null,0,false);
                if(forelight)forelight.Show(null,0,false);
                if(time>=.45f && foundation){
                    var inside=new VowFrame{key=shot,t=time};
                    foundation.Vow(inside,VowPlane.Inner,Glove("Backdrops/innerBurgundy"));
                }
                return false;
            }

            float t=still?VowSample(shot):time;
            var f=new VowFrame{key=shot,t=t,still=still,ink=1};
            speaker.alpha=1;
            background.canvasRenderer.SetColor(Color.white);
            background.Light(t,1);
            background.Focus(0);background.Fall(0,0);background.LiftCart(0);
            if(air)air.Show(null,0,false);
            if(CloseStory(ref f))return true;
            if(shot=="vowPair" || shot=="vowKnot")Sew(ref f);
            else if(shot is "vowThorn" or "vowDuck")Duck(ref f);
            else if(shot is "vowStrain" or "vowWarn" or "vowLook" or "vowHold" or "vowBurst" or "vowRush" or
                "vowTurn" or "vowShove" or "vowFall" or "vowDark")AgainstTeeth(ref f);

            else AfterSeam(ref f);
            Wash(f);
            return true;
        }

        static float VowSample(string s)=>s switch{
            "vowSew"=>VowCut.StitchWait,"vowHold"=>1.39f,"vowRush"=>.28f,
            "vowFall"=>.3f,"vowBurst"=>.62f,"vowTear"=>.81f,
            "vowOpen"=>1.19f,"vowHome"=>3.45f,"vowSorry"=>2.38f,"vowTurn"=>.72f,
            "vowShove"=>.45f,"vowDuck"=>.378f,_=>6
        };

        void Duck(ref VowFrame f)
        {
            if(shot!="vowDuck")return;
            float t=f.t;
            float hit=Pulse(t,.327f,.176f);
            background.Fall(f.still?0:-5.4f*hit,f.still?0:.053f*hit);
            background.Focus(.055f*hit);
            if(!f.still)foreground.Vow(f,VowPlane.Thorn,Glove("Backdrops/backThorn"));
        }

        void Sew(ref VowFrame f)
        {
            bool pair=shot=="vowPair",knot=shot=="vowKnot";
            float t=f.t;
            float close=pair?0:knot?1-Rise(t,1.29f,2.79f):Rise(t,0,.685f);
            float lean=pair?Rise(t,.27f,1):1;
            float lift=knot?Rise(t,2.52f,3.58f):0;
            float dye=knot?Rise(t,.61f,2.01f):0;
            float x=Lerp(home.x+240*homeScale,917,lean),y=Lerp(-home.y+347*homeScale,886,lean);
            f.size=Lerp(Lerp(homeScale,1.796f,lean),3.46f,close);
            f.slot=new Vector2(x+86*close,y+206*close);
            f.roll=-.62f*lean;
            background.Focus(.087f*lean+.195f*close,new Vector2(.071f,-.013f)*close);
            float count=knot?7:0;
            float pinch=0;
            float shut=pair?.2f+.14f*lean:knot?1-.86f*lift: .34f+.66f*Rise(t,.53f,1.19f);
            var gaze=Vector2.Lerp(new Vector2(-.46f,.74f),new Vector2(.068f,.28f),lift);
            var pose=new BagPose{gaze=gaze,brow=-.47f,squint=.16f,blink=shut,rise=-1.3f-1.6f*pinch};
            Bag.ShowSeam(count,0,0,1,dye,!knot || t<.927f);
            VowPose(ref f,pose,Color.Lerp(new Color(.95f,.9f,.86f),new Color(.88f,.89f,.92f),dye));
        }
    }
}
