using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        public StoryAir air;
        public UnityEngine.UI.RawImage payment;
        public UnityEngine.UI.Image contactShadow;
        RunLootView fare;
        bool onTable,finalCoin;

        void ClearCoin()
        {
            if(finalCoin){
                finalCoin=false;
                if(payment)payment.rectTransform.localScale=Vector3.one;
                if(contactShadow)contactShadow.rectTransform.localScale=Vector3.one;
            }
            fare?.Dispose();
            fare=null;
            if(contactShadow)contactShadow.enabled=false;
            onTable=false;
        }

        // 우정에서는 돌려받은 동전을 가방이 직접 낸다. 혼자 빵을 사는 장면에서는 손으로 낸다.
        void Toss(bool still)
        {
            if(!payment || !session.coin || !session.lootMaterial)return;
            // 동전을 마지막으로 내려앉은 자리에 둔다. 시야가 좁아져도 빵과 같은 탁자 위에 남는다.
            if(shot=="bothEnds" && fare!=null){
                finalCoin=true;
                float crop=still?0:StoryHands.AtLoaf(shotTime);
                var pCoin=StoryHands.AtTable(978,793,crop);
                float factor=1/(1-crop);
                payment.rectTransform.anchoredPosition=new Vector2(pCoin.x,-pCoin.y);
                payment.rectTransform.localScale=Vector3.one*factor;
                if(contactShadow){
                    contactShadow.rectTransform.anchoredPosition=new Vector2(pCoin.x,-pCoin.y-9*factor);
                    contactShadow.rectTransform.localScale=Vector3.one*factor;
                }
                return;
            }
            bool tossing=beat.gesture is BagStory.Gesture.Coin or BagStory.Gesture.Pay;
            if(beat.gesture==BagStory.Gesture.Stow){
                if(fare!=null)ClearCoin();
                return;
            }
            if(!tossing && !(shot is "camp" or "bakery" or "predReturn" or "predSlack")){
                if(fare!=null)ClearCoin();
                return;
            }
            if((!tossing && fare==null) || onTable)return;
            float t=still || !tossing?1.64f:spokenTime;
            if(t<.17f)return;
            var mesh=session.coin.mesh;
            var gold=session.coin.gold;
            if(!mesh || !gold)return;
            fare??=new RunLootView(payment,session.lootMaterial,true);
            bool shop=floor==15;
            float fly=Clamp01((t-.17f)/.63f);
            float first=Clamp01((t-.8f)/.225f),second=Clamp01((t-1.025f)/.135f);
            float roll=Rise(t,1.16f,1.6f);
            float height=4*fly*(1-fly)*146+4*first*(1-first)*46+4*second*(1-second)*13;
            float x=Lerp(shop?613:514,shop?864:866,fly)+first*73+second*29+roll*12;
            float tableY=(shop?773:807)+15*first+5*second;
            float tail=(1-roll)*Sin((t-1.16f)*31)*second;
            float bank=34*(1-fly)+23*Sin(first*PI)+12*Sin(second*PI)+13*tail;
            float y=Lerp(shop?559:545,tableY,fly)-height-Abs(Sin(bank*Deg2Rad))*27;
            if(shop && beat.gesture!=BagStory.Gesture.Coin){
                fly=1;first=second=roll=1;bank=0;tail=0;
                float slide=Rise(t,.18f,.68f);
                bool saved=shot=="loafAlone";
                tableY=y=Lerp(961,saved?714:777,slide);
                x=Lerp(837,saved?1132:969,slide);
            }
            float insert=0;
            if(Paying){
                fly=first=second=roll=1;
                tail=bank=0;
                var moving=StoryHands.MoveMoney(t,shot=="loafAlone",out insert,out float lifted);
                x=moving.x;y=moving.y;
                tableY=shot=="loafAlone"?714:777;
                bank=-14*lifted;
            }
            if(shot is "predReturn" or "predSlack"){
                // 10층의 나침반과 6층의 빵값이 겹치지 않는 쪽으로 구른다.
                float run=Rise(t,.18f,1.18f);
                bool street=shot=="predReturn";
                x=street?Lerp(2023,1401,run):Lerp(748,1231,run);
                float level=street?793:859;
                tableY=level+26*run;
                bank=12*(1-run)*Sin(t*21);
                y=tableY-24*Abs(bank/12);
            }
            payment.rectTransform.anchoredPosition=new Vector2(x,-y);
            if(contactShadow){
                contactShadow.enabled=true;
                contactShadow.sprite=session.coin.shadow.sprite;
                float air=Clamp01((tableY-y-5)/245f);
                var s=contactShadow.rectTransform;
                s.anchoredPosition=new Vector2(x,-tableY-9);
                s.sizeDelta=new Vector2(143,46)*(1+.48f*air);
                contactShadow.color=new Color(.061f,.018f,.007f,.78f*fly*(1-air)*(1-insert));
            }
            // 동전 자체의 회전을 먼저 계산하고 탁자 각도를 적용한다. 마지막 회전이 동전을 세우지 않게 한다.
            var tilt=Quaternion.Euler(shop?-17:-21,0,0)
                *Quaternion.AngleAxis(bank,Vector3.forward)
                *Quaternion.AngleAxis(540*(1-fly)+180*first,Vector3.right)
                *Quaternion.AngleAxis(210*(1-fly)+first*85+second*26+roll*21,Vector3.up);
            var p=RunLootView.Ground(Vector2.zero);
            float size=Lerp(38,81,fly)/mesh.bounds.size.x*RunLootView.Magnification(p)*Max(.001f,1-insert);
            var pose=Matrix4x4.TRS(p,tilt,Vector3.one*size)*Matrix4x4.Translate(-mesh.bounds.center);
            fare.Begin();
            fare.Submit(mesh,0,gold,pose,new Vector4(2,.24f,0,0),cast:false);
            fare.Present();
            onTable=t>=1.6f;
        }
        public StoryForeground foreground,jaws;
        public GameObject compass;
        public StoryStrap strap;
        public AudioSource accents;
        public AudioClip firstBell,knock,daybreak,twoBaskets,clench;

        void Accent(AudioClip sound,float gain)
        {
            if(!accents || !sound || root.muted || !root.style.sounds)return;
            accents.volume=Clamp01(root.volume)*root.style.sounds.volume;
            accents.PlayOneShot(sound,gain);
        }
        UnityEngine.UI.Image[] parts;
        Color leatherLight;
        Vector2 home;
        float homeScale,shotTime,spokenTime;
        string shot;
        bool actor;

        bool HandsAway=>OccupyHands || beat.gesture==BagStory.Gesture.FindLedger;

        string ForegroundShot=>shot switch{
            "grove" when floor==5=>"roster",
            "ledger" when beat.gesture==BagStory.Gesture.TraceNames=>"nameList",
            "arch" when floor==13=>"gate",
            "predLift"=>"predHigh",
            "predReachStrap"=>"predIdleStrap",
            "feast" when story.Hunt=>"predFeast",
            "vowRush" when !root.reduceMotion=>"predFeast",
            "feast" when HoldingBite=>null,
            _ when StoryHands.Unsewing(shot)=>null,
            "reach" when !story.Hunt=>"reachLeft",
            _=>shot
        };

        void FrameShot(bool cut)
        {
            string next=beat.art??plate;
            if(next=="rain" && floor==-15)next="outpost";
            bool fresh=next!=shot;
            changed=false;
            if(changing)Foley(story.Hunt?"Snare":"Grip",.54f);
            if(fresh){shotTime=0;struckAt=-10;}
            if(fresh && next is "catchHilt" or "readyFall"){
                Glove("narrowMiss");Glove(next=="catchHilt"?"Backdrops/gateFoot":"Backdrops/towerFoot");
            }
            if(beat.action==BagStory.Interaction.Crust){Glove("longPinch");Glove("offerHand");}
            if(fresh && next=="bakery"){Glove("pinchHand");Glove("longPinch");Glove("offerHand");}
            shot=next;
            PrepareReply();
            if(story.Hunt)BeginHuntProp();
            if(shot=="rollCall" && story.Final=="bread")chapter.text=story.Ending;
            if(fresh && StoryHands.Unsewing(shot)){
                Glove("Backdrops/watchNeedle");Glove("Backdrops/threadFinger");
            }
            if(fresh && HoldingBite){
                Glove("fangs");Glove("wrist");Glove("Backdrops/innerBurgundy");
                Glove("Backdrops/drawnVelvet");Glove("Backdrops/beyondVelvet");Glove("Backdrops/paddedStar");
                Glove("predThree");Glove("predTwo");Glove("predOne");Glove("predClench");
            }
            bool close=VowCut.Is(shot)||LiftingFriend||StoryHands.Unsewing(shot)||shot is "sorryBack" or "backThorn" or "predRoots" or "watchBack" or "quietWing" or "tornThumb" or "campClasp" or "heartStar" or "undoSeam" or "repairSeam" || StoryHands.Craft(shot) || HuntShot.Is(shot) || StoryHands.Live(shot) || StoryHands.Fading(shot) || StoryHands.Lining(shot) || shot is "walkingBack" or "inTheFold" or "lastOrder" or "bandage" or "listen" or "slipLoop" or "pinched" or "cinch" or "bladeLoop" or "looseEnd" or "answerTwice" or "sleeveTwice" or "twoThreads" or "openStar" or "wrongStitch" or "unpick" or "passage" or "tearOpen" or "loafAlone" or "letGo" or "twoEndsLeft" or "recognize" or "rollCall" or "holdOpen" or "scoutRoad" or "raise" or "firstCrust" or "bothEnds" or "palm" or "rightPalm" or "found" or "stranded" or "tension" or "nextSpring" or "roadHome" or "welcome" or "waymark" or "promise" or "untouched" or "last" or "quiet" or "stitch" or "signature" or "keepsake" or "again" or "inside" or "lost" or "dawn" or "baskets" or "bakery" or "ring" or "ledger" or "wrist" or "reach" or "door" or "seam" or "feast" or "rain" or "outpost";
            if(floor==12 && beat.gesture==BagStory.Gesture.HandleOnly)close=true;
            if(story.Hunt && shot=="rainRoad" && !hasBlade && beat.action==BagStory.Interaction.None)close=true;
            if(compass)compass.SetActive(!close);
            location.enabled=chapter.enabled=!close;
            if(fresh && beat.gesture==BagStory.Gesture.TraceNames)Glove("predFinger");
            if(foreground){
                if(fresh || root.reduceMotion)foreground.clearHands=HandsAway?1:0;
                foreground.Show(ForegroundShot,shotTime,root.reduceMotion);
            }
            if(jaws)jaws.Show(null,0,false);
            if(foundation)foundation.Show(null,0,false);
            if(loose)loose.Show(null,0,false);
            if(clasp)clasp.Show(null,0,false);
            if(fresh && shot is "catchHilt" or "letFall" or "catchFall"){
                Glove("steadySword");Glove("looseGrip");Glove("missedGrip");
            }
            if(shot=="wrist" && !root.reduceMotion){Glove("predThree");Glove("predTwo");Glove("predOne");Glove("predClench");}
            if(fresh && shot is "predChain" or "predFingerFree"){
                if(!root.reduceMotion)Glove("Backdrops/"+shot);
                Glove("predBoot");
            }
            if(fresh && shot=="predRoot")Glove("Backdrops/predSplitRoot");
            if(fresh && shot=="predGap"){Glove("predSlider");Glove(story.Gripped?"predLastHold":"predFreeTip");}
            if(fresh && shot is "predLetter" or "predWound")Glove("predOffer");
            if(fresh && shot=="predNib")Glove("predCompassDrop");
            if(fresh && shot=="predCompass")Glove("Backdrops/predBank");
            if(fresh && shot=="predBank")Glove("predScoutWalk");
            if(fresh && shot=="predIntoRain")Glove("predWetGlove");
            if(fresh && shot=="predThorn" && !root.reduceMotion)Glove("predPluck");
            if(fresh && shot=="predReturn")Glove("predAssist");
            if(fresh && shot=="predWeak"){Glove("predBlockedTip");if(story.CanResist)Glove("predFreeTip");}
            if(fresh && shot=="predSink")Glove("Backdrops/predMaw");
            if(fresh && shot=="predTouch"){
                Glove("Backdrops/predPin");Glove("Backdrops/predSpasm");Glove("predPinSword");
                if(!root.reduceMotion){Glove("Backdrops/predDrawnEdge");Glove("Backdrops/predDryPalm");}
            }
            if(fresh && shot=="ripcord"){
                Glove("Backdrops/firstReach");
                Glove("reachThrough");
                Glove("Backdrops/passage");
            }
            if(fresh && shot=="predCare")Glove("Backdrops/predCompassDown");
            if(fresh && shot=="predHands" && !root.reduceMotion){
                StoryForeground.PrepareBite();
                Glove("predOffer");Glove("Backdrops/predFoldStart");Glove("Backdrops/predFold");
            }
            if(fresh && shot=="predBrace" && !root.reduceMotion)Glove(story.Gripped?"Backdrops/predClutch":"Backdrops/predTapping");
            if(fresh && shot=="predPin" && !root.reduceMotion)Glove("Backdrops/predFree");
            if(fresh && !story.Hunt && shot is "bladeLoop" or "twoThreads")Glove("graspCels");
            if(fresh && shot=="seam"){Glove("rescuer");Glove("inReach");Glove("heldTight");}
            if(fresh && shot=="answerTwice"){
                Glove("pocketPlate");Glove("guardThumb");Glove("Backdrops/unfolded");Glove("firstStep");
            }
            inkMask.gameObject.SetActive(shot=="signature");
            quill.gameObject.SetActive(false);
            if(shot=="signature"){
                signature.text=story.Name;
                signature.ForceMeshUpdate(true);
                WriteName(fresh?-1:shotTime);
            }
            if(fresh)LightBag(0);
            spokenTime=0;
            if(strap)strap.enabled=false;
            actor=VowCut.Actor(shot)||StoryHands.Unsewing(shot)||shot=="predShoulder"||HuntShot.OnClasp(shot)||StoryHands.Live(shot)||StoryHands.Fading(shot)||shot is "again" or "inside" or "baskets" or "bothEnds" or "freed" or "wheel" or "rain" or "outpost" or "feast" or "bakery" or "lost";
            var slot=dialogue.bagSlot;
            slot.gameObject.SetActive((actor || !cut) && !StoryHands.Unsewing(shot));
            // 다시 나타날 때 슬롯이 활성화되며 현재 회차의 외형으로 돌아간 뒤, 처음 보던 모습으로 위장한다.
            if(fresh && shot=="again" && story.Hunt && !story.Survived)Bag.Wear(null);
            shade.gameObject.SetActive((actor || !cut) && !StoryHands.Unsewing(shot));
            if(roadShade && floor!=11 && fresh)roadShade.SetAlpha(1);
            if(shade.TryGetComponent<StoryPlate>(out var cushion))cushion.Ground(!cut && shot is "camp" or "bridge" or "rainRoad" or "lampBridge" or "gateFoot" || shot=="predShoulder");
            if(!actor){
                slot.localRotation=Quaternion.identity;
                slot.localScale=Vector3.one*homeScale;
                slot.anchoredPosition=home;
                UiWidget.Place(shade,new Rect(home.x-32,-home.y+homeScale*320,480*homeScale+64,98));
                if(!cut && fresh)Bag.face.ResetPose();
            }
            if(shot is "catchFall" or "bladeLoop" or "tension" or "missed")Resources.Load<Texture2D>("GameLab/Story/fangs");
            if(fresh)background.Focus(0);
            caption.alpha=1;
            BeginVow(fresh);
            CueSound(fresh);
        }

        static float Rise(float time,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,time));
        static float Pulse(float t,float center,float width){
            float x=(t-center)/width;
            return Exp(-x*x);
        }

        // 손을 덮어 그리지 않고 등 뒤의 가죽끈 하나로 소리가 난 쪽을 짚는다.
        void BridgeStrap(bool still)
        {
            if(still || !strap || !stitching || !foreground)return;
            float t=spokenTime;
            float extend, lift;
            switch(beat.feeling){
                case BagFeeling.HearScout:
                    extend=Rise(t,.17f,.56f);
                    lift=extend*(.91f+.14f*Pulse(t,.56f,.17f)-.26f*Rise(t,.69f,1.04f));
                    break;
                case BagFeeling.Recognized:
                    extend=.54f*(1-Rise(t,.68f,1.15f));
                    lift=.49f*(1-Rise(t,.61f,.93f));
                    break;
                case BagFeeling.AdmitFear:
                    extend=.6f*(1-Rise(t,.64f,1.28f));
                    lift=.53f*(1-Rise(t,.4f,1.04f));
                    break;
                case BagFeeling.NextBridge:
                    extend=.79f*Rise(t,.37f,.97f)*(1-Rise(t,1.59f,2.32f));
                    lift=.94f*Rise(t,.49f,1.08f)*(1-Rise(t,1.44f,2.06f));
                    break;
                default:return;
            }
            if(extend<.004f){strap.enabled=false;return;}
            var h=new StoryHands{key="bridgeStrap",reach=extend};
            h.Attach(Bag,foreground.rectTransform,false);
            var a=h.root;
            var end=a+new Vector2(22+262*extend,183-119*lift);
            h.loop=new StoryCord(a,a+new Vector2(43+47*extend,168-114*lift),
                end+new Vector2(-42-19*extend,56-21*lift),end);
            strap.Behind(h,stitching);
        }

        // 스토리에서만 쓰는 대화 프리팹의 가죽과 장식에만 주변색을 입힌다.
        void LightBag(float t)
        {
            parts??=Bag.rig.GetComponentsInChildren<UnityEngine.UI.Image>(true);
            var light=StoryHands.Plate(shot) switch{
                "lastLight"=>new Color(.97f,.97f,1),
                "rain" or "outpost"=>new Color(.66f,.78f,.93f),
                "grove" or "cart" or "arch"=>new Color(.95f,.9f,.86f),
                "pool"=>new Color(.83f,.86f,.91f),
                "lampBridge"=>new Color(.91f,.84f,.825f),
                "rainRoad"=>new Color(.81f,.82f,.927f),
                "gateFoot"=>new Color(1f,.84f,.75f),
                "camp" or "fire" or "stars"=>new Color(.99f,.87f,.79f),
                "wheel"=>new Color(.83f,.79f,.76f),
                "lost"=>new Color(.89f,.81f,.86f),
                "feast" or "predStone"=>new Color(1,.82f,.77f),
                _=>Color.white
            };
            if(shot is "fire" or "camp" or "stars"){
                float k=Sin(6.7f*t)*.019f+Sin(16*t)*.011f;
                light.g+=k;light.b+=k;
            }
            if(story.Hunt && beat.art==null){
                if(floor is 8 or 9 or 10 or 11 or 12)light*=new Color(.92f,.94f,1f);
                if(floor>=13)light*=new Color(.95f,.86f,.93f);
                if(changing){
                    float phase=spokenTime/ChangeLength;
                    float dim=Pulse(phase,.472f,.16f);
                    light*=new Color(1-.26f*dim,1-.61f*dim,1-.57f*dim);
                }
            }
            if(StoryHands.Fading(shot)){
                float dim=shot is "last" or "staunch"?.16f:shot=="listen"?.28f:shot=="quiet"?.34f:.4f;
                light=Color.Lerp(light,new Color(.29f,.34f,.57f),dim);
            }
            if(light==leatherLight)return;
            leatherLight=light;
            foreach(var part in parts)if(part!=Bag.face.iris)part.canvasRenderer.SetColor(light);
        }


        // 장부의 마지막 칸에 실제 입력한 이름을 깃펜을 따라 조금씩 드러낸다.
        int scrape;
        void WriteName(float t)
        {
            if(t<0)scrape=-1;
            float k=root.reduceMotion?1:Clamp01((t-.47f)/1.82f);
            float width=Min(602,signature.textBounds.size.x);
            float part=k*story.Name.Length;
            float ink=width*(Floor(part)+Rise(part%1f,.03f,.92f))/story.Name.Length;
            inkMask.padding=new Vector4(0,0,k>=1?0:Max(0,640-ink-17),0);
            quill.gameObject.SetActive(k<1 || !root.reduceMotion && t<2.76f);
            if(!quill.gameObject.activeSelf)return;
            float lift=Rise(t,2.29f,2.75f);
            quill.anchoredPosition=new Vector2(484+ink+lift*150,-564+37*Sin(part*PI*6)+lift*72);
            quill.localEulerAngles=new Vector3(0,0,-8+5*Cos(part*PI*4));
            if(k>0 && k<1 && (int)(part*2)!=scrape){
                scrape=(int)(part*2);
                Foley("Nib"+scrape%3,.51f);
            }
        }

        // 외형 교체 전후로 같은 가방과 그림자를 비춘다. 실이 앞덮개를 지날 때에만 옷을 바꾼다.
        bool changing;
        float ChangeLength=>floor==13?2.68f:1.92f;
        void TickChange(bool still)
        {
            if(still || spokenTime>=ChangeLength){EndChange();return;}
            float f=spokenTime/ChangeLength;
            float approach=Rise(f,0,.38f)*(1-Rise(f,.61f,1));
            float k=1+(floor==13?.136f:.074f)*approach;
            var slot=dialogue.bagSlot;
            slot.localScale=Vector3.one*(homeScale*k);
            slot.anchoredPosition=home+new Vector2(240,-347)*(homeScale*(1-k));
            if(story.Hunt){
                // 버클이 잠길 때 바닥은 그대로 두고 가죽 윗부분만 오므렸다가 튕긴다.
                float strike=Pulse(f,.48f,.056f)-.43f*Pulse(f,.574f,.043f);
                float second=floor==13?Pulse(f,.727f,.026f):0;
                float tug=.38f*Pulse(f,.27f,.04f)+strike+.36f*second;
                float width=k*(1+.038f*tug),height=k*(1-.063f*tug);
                slot.localScale=new Vector3(width*homeScale,height*homeScale,1);
                slot.anchoredPosition=home+new Vector2(240*(1-width),-347*(1-height))*homeScale;
            }
            if(f>=.5f && !changed){
                changed=true;
                session.DressBag();
                Bag.React(story.Hunt?BagReaction.Hurt:BagReaction.Open,false);
                if(story.Hunt)Foley(floor==13?"Fetters":"HuntLatch",floor==13?.56f:.47f);
                else Foley("Chime",floor==13?(story.Final=="bread"?.19f:.58f):.34f);
            }
        }
        bool changed;
        void EndChange()
        {
            if(!changed)session.DressBag();
            changing=changed=false;
            dialogue.bagSlot.anchoredPosition=home;
            dialogue.bagSlot.localScale=Vector3.one*homeScale;
            if(air)air.Show(null,0,false);
        }

        void LateUpdate()
        {
            if(!Busy || root.IsBlocked)return;
            MixSound();
            float prev=shotTime;
            if(!book.activeSelf){
                shotTime+=PageDelta;
                if(AtHand && contact==0)shotTime=Min(.91f,shotTime);

                spokenTime+=PageDelta;
            }
            bool still=root.reduceMotion;
            float t=still?0:shotTime;
            UpdateFriendLight(still);
            bool rain=shot is "rain" or "outpost";
            bool bite=shot is "feast" or "vowRush";
            float push=bite?Rise(t,.21f,.50f):0;
            if(shot=="signature")WriteName(t);
            if(story.Hunt)HuntTick(prev,still);
            if(changing)TickChange(still);
            TickLine();
            Toss(still);
            if(RenderVow(prev,t,still))return;
            if(shot=="vowRush")t=Min(.885f,t);
            if(shot=="baskets")background.BitePoint(EmbroideryPoint());
            if(shot=="baskets")background.Serve(t,still,false);
            else if(shot=="bothEnds")background.SetBread(t,still);
            if(HoldingBite)speaker.alpha=still?1:Rise(t,1.08f,1.3f);
            else speaker.alpha=1;
            LightBag(t);
            bool signal=!actor && beat.art==null && beat.gesture==BagStory.Gesture.Tug;
            bool hands=StoryHands.Live(shot)||StoryHands.Fading(shot);
            bool craft=StoryHands.Craft(shot);
            var h=hands||craft||signal?StoryHands.Pose(signal?"signal":shot,still?4:signal?spokenTime:t,
                shot=="last" && beat.gesture==BagStory.Gesture.Tug && !still?spokenTime:0):default;
            if(foreground && !actor && beat.art==null && !book.activeSelf){
                foreground.clearHands=Fitting && !still?Rise(spokenTime,.02f,.71f):still?(HandsAway?1:0):MoveTowards(foreground.clearHands,HandsAway?1:0,beat.action==BagStory.Interaction.Book?2.1f*PageDelta:5.1f*PageDelta);
            }
            if(!hands && !signal && !craft && !HoldingBite && !StoryHands.Unsewing(shot)){
                if(foreground)foreground.Show(ForegroundShot,t,still,shot=="predHeld"?(beat.gesture==BagStory.Gesture.Uncurl?Rise(spokenTime,.07f,.79f):0):spokenTime);
                if(jaws && story.Hunt && HuntShot.Is(shot))HuntLayers(t,still);
                else if(story.Hunt && beat.art==null)HuntProp(still);
                else if(jaws && beat.gesture==BagStory.Gesture.TraceNames)jaws.Show("nameFinger",t,still);
                else if(jaws)jaws.Show(bite && !still && t>=.45f && t<.94f?"fangs":null,t,still);
            }
            if(shot is "twoEndsLeft" or "baskets" || Paying)AtTable(still);
            background.canvasRenderer.SetColor(shot=="predBlack"?Color.black:bite && !still && t>=.45f && (HoldingBite || t<1.79f)?new Color(.09f,.012f,.016f):story.Hunt?HuntShade(still,t):Color.white);
            background.Light(t,1+.08f*Sin(t*9.3f)+.04f*Sin(t*14.7f));
            if(shot=="walkingBack")background.WalkOut(t,still);
            else if(story.Hunt && plate=="rainRoad")background.RoadView(shot,still?5:t,hasBlade,still);
            if(air){
                if(changing)air.Thread(home,homeScale,spokenTime/ChangeLength,story.Voice,floor==13);
                else if(story.Hunt && (HuntShot.Is(shot) || shot=="rainRoad"))HuntAir(t,still);
                else if(HoldingBite)air.Show(null,t,still);
                else if(shot=="holdOpen" && story.Final=="bread" && !still)air.FirstLight(t);
                else if(shot=="bothEnds")air.ClosingTable(shotTime,still);
                else air.Show(background.Live && shot=="camp"?null:shot,t,still);
            }
            float zoom=shot switch{
                "threadSalve"=>.59f+.022f*Rise(t,0,3),
                "threadHome"=>.24f-.031f*Rise(t,0,3),
                "walkingBack"=>.076f*(1-Rise(t,0,6.1f)),
                "inTheFold" or "lastOrder"=>StoryAir.MemoryZoom(shot,t),
                "unpick" or "recognize"=>.053f*Rise(t,.05f,4.6f),
                "holdOpen"=>.078f*Rise(t,0,7.8f),
                "passage"=>.077f*(1-Rise(t,.12f,3.2f)),
                "letGo" or "loafAlone"=>.055f*(1-Rise(t,0,6.6f)),
                "rollCall"=>.067f*Rise(t,0,6.5f),
                "twoEndsLeft"=>.025f*Rise(t,0,4.3f),
                "feast"=>.11f*push-.08f*Rise(t,2.07f,4.3f),
                "inside"=>.16f+.15f*Rise(t,0,3.2f),
                "again"=>.035f*Rise(t,0,2.2f),
                "door"=>.07f+.021f*Rise(t,0,4),
                "reach"=>.083f*Rise(t,0,1.63f),
                "wrist"=>.038f+.071f*Rise(t,0,.26f)-.036f*Rise(t,.28f,.82f),
                "ledger"=>.12f-.072f*Rise(t,0,1.3f),

                "promise"=>.048f*(1-Rise(t,0,5.2f)),
                "keepsake"=>.056f*Rise(t,0,4.4f),
                "untouched"=>.019f+.068f*(1-Rise(t,0,7.2f)),
                "bothEnds"=>StoryHands.AtLoaf(t),
                "firstCrust"=>.033f*Rise(t,.22f,4.9f),
                "raise"=>.077f*(1-Rise(t,0,2.4f))+.026f*Rise(t,2.85f,8f),
                "found" or "waymark" or "stranded" or "palm" or "rightPalm"=>.054f*Rise(t,0,5.7f),
                "welcome" or "nextSpring" or "roadHome"=>.067f*(1-Rise(t,0,7.6f)),
                "bladeLoop"=>.062f*Rise(t,0,2.45f),
                "looseEnd"=>.04f*Rise(t,.09f,2.61f)+.015f*Pulse(t,.42f,.16f)+.01f*Pulse(t,.77f,.14f),
                "twoThreads"=>.018f*Rise(t,0,1.38f),
                "sleeveTwice" or "answerTwice"=>.018f*Rise(t,0,1.16f)+
                    .033f*Pulse(t,.55f,.114f)+.024f*Pulse(t,1.01f,.118f),
                "openStar"=>.055f*(1-Rise(t,.03f,.61f))+.024f*Rise(t,.65f,2.87f),
                "tension"=>.087f*Rise(t,.05f,.29f)-.049f*Rise(t,.29f,.85f),
                "stitch"=>.035f+.052f*Rise(t,0,3.5f),
                "quiet" or "listen" or "last" or "staunch"=>.045f,
                "seam"=>.022f*(1-Rise(t,0,1.24f)),
                "rain" or "outpost"=>.044f*Rise(t,0,3f),
                "watchBack" or "sorryBack" or "quietWing"=>.034f*Rise(t,0,3.2f),
                "knight" or "ashen" or "hearthreturn" or "dawn"=>.055f*Rise(t,0,3.1f),
                _=>0
            };
            if(StoryHands.Live(shot))zoom=.053f+.13f*h.shock+.18f*(h.zoom-1);
            if(shot=="bandage")zoom=.18f+.094f*(1-Rise(t,.49f,1.83f));
            if(shot=="cinch")zoom=.095f*Rise(t,0,.22f)-.044f*Rise(t,.28f,1.14f);
            if(craft && !StoryHands.Memento(shot))zoom=0;
            if(shot=="aidGrip")zoom=.042f*(1-Rise(t,.2f,.68f))+.168f*Rise(contact,.06f,.91f);
            if(shot=="scoutRoad")zoom=.092f*(1-Rise(t,.2f,4.3f));
            if(story.Hunt)zoom=HuntLens(t,zoom);
            float pavement=StoryHands.Down(h.key)||StoryHands.Fading(h.key)?.079f:0;
            if(shot=="threadSalve")pavement=.112f;
            background.Fall(still?0:h.cant,pavement+(still?0:h.sink));
            if(shot=="wrongStitch" && foreground)InspectStitch(t,still);
            else if(shot=="bothEnds" && !still)background.Focus(zoom,StoryHands.LoafAim(zoom));
            else background.Focus(still?0:zoom);
            background.LiftCart(!still && shot=="freed"?Rise(t,.03f,.28f)*(1-Rise(t,.5f,.76f)):0);
            var feed=session.ui.inventory.feeding;
            void Sound(float at,AudioClip clip,float gain){
                if(prev<at && shotTime>=at)Accent(clip,gain);
            }
            if(shot=="inside" && !story.Gripped){
                if(prev<.45f && shotTime>=.45f)Strike("Lined0",.72f);
                if(prev<.76f && shotTime>=.76f)Strike("Lined1",.59f);
                if(prev<1.13f && shotTime>=1.13f)Strike("Lined2",.42f);
            }
            if(!still){
                switch(shot){
                    case "campClasp":
                        Sound(.79f,feed.metal,.37f);
                        Sound(.94f,feed.leather,.17f);
                        break;
                    case "wrist":
                        Sound(.22f,feed.metal,.22f);
                        Sound(.392f,feed.leather,.17f);
                        if(prev<.54f && shotTime>=.54f)Foley("Lined0",.36f);
                        if(prev<.70f && shotTime>=.70f)Foley("Lined1",.32f);
                        if(prev<1.14f && shotTime>=1.14f)Foley("Grip",.51f);
                        break;
                    case "reach":
                        Sound(.46f,feed.leather,.17f);
                        break;
                    case "ring":Sound(.59f,feed.leather,.13f);break;
                    case "baskets":
                        Sound(StoryHands.RollBite,feed.bite,.24f);
                        Sound(StoryHands.RollBite+.37f,feed.chewSound,.147f);
                        break;
                    case "again":Sound(.74f,feed.leather,.2f);break;
                    case "inside":
                        if(story.Gripped && prev<.5f && shotTime>=.5f && !Foley("Grip",.45f))Accent(feed.leather,.31f);
                        break;
                }
            }
            if(!still)HandSounds(prev);
            if(!actor){
                if(craft)PlayHand(ref h,still);
                // 첫 약속, 돌문, 상인의 수레에서 같은 박자로 끈이 두 번 당겨진다.
                if(!still && beat.art==null && beat.gesture is BagStory.Gesture.HideThread or BagStory.Gesture.Rebuff or BagStory.Gesture.Unravel){
                    bool recoil=beat.gesture is BagStory.Gesture.HideThread or BagStory.Gesture.Rebuff;
                    float tension=recoil?Pulse(spokenTime,.19f,.096f):Pulse(spokenTime,.38f,.18f)+.44f*Pulse(spokenTime,.74f,.14f);
                    var pivot=new Vector2(240,-342)*homeScale;
                    var rot=Quaternion.Euler(0,0,(recoil?1.88f:-1.15f)*tension);
                    dialogue.bagSlot.localRotation=rot;
                    dialogue.bagSlot.anchoredPosition=home+pivot-(Vector2)(rot*pivot)+new Vector2(recoil?-10:4,-1)*tension;
                    if(tension>.35f)Bag.face.Look(new Vector2(.63f,.58f),.33f);
                }
                if(beat.gesture==BagStory.Gesture.Tug && !beat.closing && beat.art==null){
                    float tug=still?0:Pulse(spokenTime,.55f,.085f)+Pulse(spokenTime,1.01f,.087f);
                    var pivot=new Vector2(240,-342)*homeScale;
                    var rot=Quaternion.Euler(0,0,-1.7f*tug);
                    dialogue.bagSlot.localRotation=rot;
                    dialogue.bagSlot.anchoredPosition=home+pivot-(Vector2)(rot*pivot)+new Vector2(9,-3)*tug;
                    if(tug>.18f)Bag.face.Look(new Vector2(.91f,.34f),.42f);
                    PlayHand(ref h,still);
                }
                if(beat.action==BagStory.Interaction.Crust)GiveBread(still);
                // 12층에서는 손잡이를 들어 올린 채 멈춘다. 어깨에 메는 동작은 14층까지 미룬다.
                if(floor==12 && beat.gesture==BagStory.Gesture.HandleOnly)
                    ShoulderBag(still?1.20f:Clamp(spokenTime-.17f,0,1.20f),still);
                else Exchange(still);
                if(floor==13 && story.Final=="bread" && !story.Hunt && beat.change && !still && spokenTime<1.93f){
                    var knot=StoryHands.Pose("bindIndex",spokenTime);
                    foreground.Perform(knot,StoryForeground.Layer.HoldGold,Glove("Backdrops/gloveReturn"));
                    if(jaws)jaws.Perform(knot,StoryForeground.Layer.Leather,stitching);
                    if(!book.activeSelf && spokenTime>=.54f && spokenTime-PageDelta<.54f)Accent(feed.leather,.16f);
                }
                DressHandle(still);
                Delivery(still);
                HandleReply(still);
                if(!story.Hunt && beat.art==null && floor is 10 or 11)BridgeStrap(still);
                if(StarVisible && clasp){
                    // 칼이 떨어진 뒤에도 입은 열린 채다. 별과 입력점은 같은 위치를 쓴다.
                    var mark=new StoryHands{key="mouthStar",zoom=1};
                    mark.Attach(Bag,foreground.rectTransform,false);
                    mark.tip=mark.lip=EmbroideryPoint();
                    if(!still && beat.action==BagStory.Interaction.TearStar){
                        var delta=contact>0?peel:touch && touch.Held?Vector2.ClampMagnitude(touch.DragPoint-touch.DragStart,148f):Vector2.zero;
                        mark.draw=Rise(contact,.076f,.356f);
                        mark.lip+=delta*.54f+new Vector2(65,104)*mark.draw;
                        mark.tension=Clamp01(delta.magnitude/148f+Rise(contact,0,.14f));
                    }
                    if(jaws)jaws.Zip(mark,Bag.face.mouth);
                    clasp.Perform(mark,StoryForeground.Layer.Leather,stitching);
                }
                return;
            }
            if(shot=="predShoulder"){RoadPose(still?5:t,true,still);return;}
            var pose=new BagPose();
            float x=633,y=792,size=1.38f,roll=0,pull=0,settle=0;
            float mouth=0;
            bool visible=true;
            if(StoryHands.Unsewing(shot)){
                Unsew(t,still);
                return;
            }else if(StoryHands.Live(shot)){
                ActHand(h,ref pose,out x,out y,out size,out roll,out mouth,out visible);
            }else if(HuntShot.OnClasp(shot)){
                ClaspPose(still?4:t,ref pose,out x,out y,out size,out roll,out mouth);
            }else if(bite){
                // 시선을 고정하고 뒤로 물러났다가 지퍼가 카메라를 덮는 순간 시야를 닫는다.
                if(!still && !biteTrack){
                    Sound(.31f,session.routes.gate.swoop,.27f);
                    Sound(.54f,feed.zipper,.29f);
                    if(shot=="vowRush"){
                        Sound(.819f,feed.leather,.32f);
                    }else if(HoldingBite){
                        Sound(.88f,feed.leather,.48f);
                        if(prev<.915f && shotTime>=.915f)Foley("Grip",.58f);
                        if(prev<1.17f && shotTime>=1.17f)Foley("LiningBreath",.53f);
                    }else{
                        Sound(.88f,feed.bite,.52f);
                        if(prev<.935f && shotTime>=.935f)Accent(clench,.85f);
                        Sound(.94f,feed.crunch,.43f);
                        Sound(1.23f,feed.gnaw,.22f);
                        Sound(1.49f,feed.zipper,.37f);
                        Sound(1.69f,feed.gulpSound,.29f);
                        Sound(2.29f,feed.metal,.21f);
                    }
                }
                if(HoldingBite)HoldBack(t,still);
                float brace=Rise(t,.04f,.30f);
                float strike=push*push;
                mouth=still?.8f:Rise(t,.23f,.53f)*(1-Rise(t,.58f,.66f));
                pose.gaze=new Vector2(.015f,.58f*(1-brace));
                pose.pupil=-.3f*brace;
                pose.squint=.87f*brace*(1-push);
                pose.brow=-.69f*brace;
                pose.wide=push*1.1f;
                pose.smile=HoldingBite || shot=="vowRush"?-.46f:.73f;
                pose.zip=-19*mouth;
                pose.key=23*Sin(push*PI);
                pose.tassel=-24*Sin(push*PI);
                x=960-44*(1-push);
                size=still?1.85f:1.74f-.19f*brace+6.7f*strike;
                y=490+size*181+25*brace-38*push;
                roll=3.4f*brace-5*push;
                visible=!still && t<.47f;
            }else if(StoryHands.Fading(shot)){
                bool gone=shot=="quiet";
                float tired=shot=="staunch"?.18f:shot=="last"?Rise(t,1,10):1;
                float ending=gone?(still?1:Rise(t,.09f,1.56f)):0;
                float lean=gone?1:shot=="listen"?Rise(t,.07f,.97f):0;
                float fading=shot=="listen"||gone?.52f:
                    beat.gesture==BagStory.Gesture.Tug?Lerp(.18f,.52f,Rise(spokenTime,.95f,1.84f)):.18f*tired;
                float pulse=beat.gesture==BagStory.Gesture.Tug && !still
                    ?Pulse(spokenTime,.59f,.13f)+.46f*Pulse(spokenTime,1.26f,.169f):0;
                float lastLook=gone && !still?Pulse(t,.398f,.199f):0;
                float heavy=gone && !still?Pulse(t,1.58f,.13f):0;
                // 힘이 남았을 때 한 번 눈을 들어 보고, 접지점부터 가죽이 주저앉는다.
                settle=.23f*fading+.084f*lean+.794f*Rise(ending,.26f,.94f)+.054f*heavy;
                size=1.72f;
                x=633+9*pulse+23*fading+13*lean+14*ending;
                roll=-2.6f-2.08f*fading+1.48f*pulse-1.13f*lean+3.25f*ending-.6f*heavy;
                y=820-181*size*Abs(Sin(roll*Deg2Rad))-6*pulse;
                float checking=shot=="last"?Rise(t,1.7f,2.24f)*(1-Rise(t,3.65f,4.09f)):0;
                pose.gaze=new Vector2(.71f-.48f*checking+.21f*lean,.42f-.19f*fading-.93f*checking-.57f*lastLook);
                pose.pupil=-.12f-.21f*fading+.083f*lastLook;
                pose.brow=-.64f-.05f*lastLook;
                pose.smile=-.44f;
                pose.squint=.31f+.19f*fading;
                pose.rise=gone||shot=="listen"?0:.71f*(1-tired*.8f)*Sin(2.4f*t);
                pose.blink=gone?Clamp01(Lerp(.52f,1,Rise(ending,.29f,.89f))-.141f*lastLook):
                    Max(fading,BagPose.Blink(t,2.6f,.54f)*(1-tired*.6f));
                pose.key=4*pulse-6*heavy;
                pose.tassel=-3*pulse+8*heavy;
                if(shot=="staunch"){
                    float glance=Rise(t,.39f,1.33f);
                    pose.blink=.3f-.12f*Rise(t,.14f,.64f)+.72f*Pulse(t,2.56f,.18f);
                    pose.gaze=Vector2.Lerp(new Vector2(.69f,-.61f),new Vector2(.93f,.54f),glance);
                    pose.squint=.43f-.16f*glance;
                    pose.brow=-.67f;
                }
                if(shot=="bandage"){
                    if(Bag.Stitched)Bag.ShowSeam(cut:1,life:0);
                    float wake=still?0:1-Rise(t,.49f,1.83f);
                    x=773-38*wake;y=813+30*wake;
                    size=1.99f+.044f*wake;
                    roll=-1.54f-.37f*wake;
                    settle=1;
                    pose.blink=1;
                    pose.rise=-4;
                    mouth=0;
                }
            }else if(rain){
                // 두 번 당긴 뒤 쇠장식이 한 박자 늦게 따라온다.
                float tug=spokenTime;
                pull=still?0:Pulse(tug,.59f,.087f)+.89f*Pulse(tug,1.04f,.083f);
                float follow=still?0:Pulse(tug,.7f,.12f)+Pulse(tug,1.16f,.14f);
                x=1320-35*pull;
                y=791-4*pull+3*follow;
                size=1.18f+.05f*Rise(t,0,3);
                roll=-1.6f+3.8f*pull-1.1f*follow;
                pose.gaze=new Vector2(-.76f,.56f);
                pose.brow=-.55f;
                pose.smile=-.93f;
                pose.squint=.3f+.48f*Rise(t,1.3f,3.25f);
                pose.blink=BagPose.Blink(t,1.55f,.47f);
                pose.key=13*pull-7*follow;
                pose.tassel=12*pull;

            }else if(shot is "wheel" or "freed" or "again" or "inside"){
                x=830;y=762;size=1.03f;
                float trapped=shot=="freed"?(still?0:1-Rise(t,.11f,.57f)):1;
                if(shot=="inside"){x=880;y=779;size=1.58f;}
                roll=still?0:-7*trapped;
                pose.gaze=Vector2.Lerp(new Vector2(.72f,.38f),new Vector2(-.22f,-.63f),Rise(t,.45f,.74f));
                if(shot=="wheel" && beat.action==BagStory.Interaction.Wheel){
                    pose.gaze=new Vector2(.9f,.69f);
                    pose.squint=.34f;
                }
                if(shot=="freed" && !still){
                    float snap=Pulse(t,.5f,.12f);
                    x-=37*snap;
                    y-=25*snap;
                    roll+=6*snap-2*Pulse(t,.68f,.08f);
                    pose.squint=.8f*Pulse(t,.39f,.1f);
                    pose.wide=.52f*Pulse(t,.66f,.14f);
                    pose.key=24*snap;
                    pose.tassel=-31*snap;
                }
                pose.brow=-.45f*trapped;
                pose.lean=shot=="wheel"?1.5f*Sin(t*6)*trapped:0;
                if(shot is "again" or "inside"){
                    pose.gaze=Vector2.Lerp(new Vector2(.74f,.21f),new Vector2(0,-.02f),Rise(t,.22f,1.02f));
                    pose.pupil=-.21f;
                    pose.smile=.34f;
                    pose.squint=.5f;
                    roll=0;
                }
                pose.blink=BagPose.Blink(t,1.2f);
            }else{
                bool waiting=shot=="lost";
                x=waiting?640:614;y=waiting?791:785;
                size=waiting?1.18f:1.36f;
                pose.gaze=waiting?new Vector2(.81f,-.29f):new Vector2(.48f*Cos(t*1.7f),-.19f);
                pose.blink=BagPose.Blink(t%3.5f,1.3f);
                pose.smile=waiting?.18f:.58f;
                if(waiting)pose.rise=Sin(t*3)*1.8f;
                if(shot=="bothEnds"){
                    float crop=still?0:StoryHands.AtLoaf(t);
                    var spot=StoryHands.AtTable(x,y,crop);
                    x=spot.x; y=spot.y; size/=1-crop;
                    float settleEyes=still?1:Rise(t,.13f,.95f);
                    float glance=still?1:Rise(t,StoryHands.Crack+.21f,StoryHands.Crack+.92f);
                    pose.gaze=Vector2.Lerp(new Vector2(.79f,.72f),new Vector2(.99f,.51f),settleEyes);
                    pose.gaze=Vector2.Lerp(pose.gaze,new Vector2(.79f,.31f),glance);
                    pose.smile=.27f-.19f*settleEyes+.21f*glance;
                    pose.pupil=.12f*glance;
                    pose.blink=still?0:BagPose.Blink(t,StoryHands.Crack+.28f,.22f);
                    mouth=0;
                }
                if(shot=="baskets"){
                    // 작은 빵을 다 먹은 뒤에야 눈동자가 남은 빵으로 돌아간다.
                    float age=still?4:t;
                    float take=Pulse(age,StoryHands.RollBite,.123f);
                    float chew=Pulse(age,StoryHands.RollBite+.31f,.142f);
                    float glance=Rise(age,StoryHands.RollBite+.47f,StoryHands.RollBite+.84f);
                    pose.gaze=Vector2.Lerp(new Vector2(.97f,.38f),new Vector2(.21f,.86f),Rise(age,1.09f,1.76f));
                    pose.gaze=Vector2.Lerp(pose.gaze,new Vector2(.96f,.5f),glance);
                    pose.pupil=.14f+.2f*glance;
                    pose.wide=.28f*glance;
                    pose.smile=.42f+.31f*chew;
                    pose.blink=Clamp01(take+.65f*chew);
                    mouth=.95f*Pulse(age,StoryHands.RollBite-.069f,.143f)+.21f*chew;
                }
            }
            if(!still && beat.who=="가방" && writing && caption.maxVisibleCharacters>0 && letterWait<.079f)
            {
                float talking=Abs(Sin(spokenTime*21));
                if(!hands && !StoryHands.Unsewing(shot))mouth=.45f*talking;
                else if(StoryHands.Fading(shot))mouth=.36f*talking*(shot=="listen"?.34f:Lerp(.86f,.39f,Rise(t,1,10)));
                else mouth+=.36f*talking*(1-mouth);
            }
            if(beat.gesture==BagStory.Gesture.Coin){
                float tCoin=still?2:spokenTime;
                mouth=.83f*Pulse(tCoin,.192f,.094f);
                pose.gaze=Vector2.Lerp(new Vector2(.08f,-.05f),new Vector2(.79f,.72f),Rise(tCoin,.18f,.86f));
                pose.blink=BagPose.Blink(tCoin,.79f,.129f);
                pose.smile=.27f;
            }
            if(beat.gesture==BagStory.Gesture.Pay && !still){
                pose.gaze=Vector2.Lerp(Vector2.zero,new Vector2(.85f,.57f),Rise(spokenTime,.19f,.88f));
            }
            pose.mouth=mouth*.86f;
            var slot=dialogue.bagSlot;
            if(slot.gameObject.activeSelf!=visible){
                slot.gameObject.SetActive(visible);
                shade.gameObject.SetActive(visible);
            }
            if(HuntShot.OnClasp(shot) && strap)strap.enabled=false;
            else if(!hands && strap)strap.Stretch(shot,t,pull,x,y,still);
            if(hands){
                var focus=h.Screen(new Vector2(x,y));
                x=focus.x;y=focus.y;
                size*=h.zoom;
                roll-=h.cant;
            }
            var tilt=Quaternion.Euler(0,0,roll);
            slot.localRotation=tilt;
            float sx=size*(1+.028f*settle),sy=size*(1-.195f*settle);
            slot.localScale=new Vector3(sx,sy,size);
            slot.anchoredPosition=new Vector2(x,-y)-(Vector2)(tilt*new Vector3(240*sx,-347*sy));
            UiWidget.Place(shade,new Rect(x-274*size,y-46*size,548*size,97*size));
            Bag.face.ShowMeal(pose,mouth);
            Bag.ApplyPose(still || shot=="bandage" || HuntShot.Lifeless(shot,t));
            if(hands)PlayHand(ref h,still);
            if(shot=="bothEnds")GiveBread(still);
        }
    }
}
