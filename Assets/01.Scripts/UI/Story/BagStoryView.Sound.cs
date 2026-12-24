using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        public AudioSource[] music;
        public AudioSource pen;
        readonly Dictionary<string,AudioClip> recordings=new();
        static readonly string[] nib={"Nib0","Nib1","Nib2"};
        int live;
        float cross,level;
        string theme;
        bool opened,biteTrack;
        float Gain=>!root || root.muted || !root.style || !root.style.sounds?0:Clamp01(root.volume)*root.style.sounds.volume;

        // 패키지를 복원하지 않은 환경에서는 기존 프리팹의 효과음을 쓴다.
        AudioClip Clip(string id)
        {
            if(!recordings.TryGetValue(id,out var clip)){
                clip=Resources.Load<AudioClip>("GameLab/StoryMix/"+id);
                recordings.Add(id,clip);
            }
            return clip;
        }

        bool Foley(string id,float gain)
        {
            var clip=Clip(id);
            if(!clip || !accents)return false;
            Accent(clip,gain);
            return true;
        }

        // 기존 가방 반응 네 마디에서 음절 시작점(ms)을 기준으로 127ms씩 떼어 쓴다.
        readonly AudioClip[] syllables=new AudioClip[16];
        int voiced;
        void PrepareVoice()
        {
            var profile=Bag.face.timing;
            if(!profile)return;
            Slice(profile.idleVoice, 0,0,304,431,607);       // 왜 렇 게 봐
            Slice(profile.emptyVoice,4,0,127,734,861);       // 조 금 줄 까
            Slice(profile.hurtVoice,8,127,602,955,1082);    // 깐 숨 골 라
            Slice(profile.strapVoice,12,431,784,911,1088);  // 끈 당 겨 줘
        }

        void Slice(AudioClip clip,int first,params int[] starts)
        {
            if(!clip || (clip.loadState==AudioDataLoadState.Unloaded && !clip.LoadAudioData()))return;
            if(clip.loadState!=AudioDataLoadState.Loaded)return;
            int frames=RoundToInt(clip.frequency*.127f), channels=clip.channels;
            var samples=new float[frames*channels];
            for(int i=0;i<starts.Length;i++){
                int offset=RoundToInt(starts[i]*.001f*clip.frequency);
                if(offset+frames>clip.samples || !clip.GetData(samples,offset))continue;
                for(int j=0;j<frames;j++){
                    float t=j/(float)frames;
                    float fade=SmoothStep(0,1,Min(t/.055f,(1-t)/.26f));
                    for(int ch=0;ch<channels;ch++)samples[j*channels+ch]*=fade;
                }
                var syllable=AudioClip.Create(clip.name+"."+i,frames,channels,clip.frequency,false);
                syllable.SetData(samples,0);
                syllables[first+i]=syllable;
            }
        }

        void OnDestroy()
        {
            ReleaseVow();
            foreach(var clip in syllables)if(clip)Destroy(clip);
        }

        // 입이 크게 열리는 소리는 밝게, 좁아지는 소리는 낮게. 글자마다 소리를 겹치지 않는다.
        internal AudioClip Syllable(char c,int step)
        {
            int vowel=c>='가' && c<='힣'?(c-'가')/28%21:18;
            int seed=(c+step*3)&3;
            int key=vowel switch{
                0 or 2 or 9=>seed switch{0=>7,1=>8,2=>13,_=>3},
                4 or 6 or 14=>seed switch{0=>1,1=>14,2=>11,_=>15},
                8 or 12 or 13 or 17=>seed switch{0=>4,1=>6,2=>9,_=>10},
                _=>seed switch{0=>0,1=>2,2=>5,_=>12}
            };
            return syllables[key];
        }

        void Murmur(char c,string text,int index)
        {
            var sound=Syllable(c,voiced);
            if(!sound)return;
            char end=index+1<text.Length?text[index+1]:'.';
            if(char.IsLetterOrDigit(end) && index+2<text.Length)end=text[index+2];
            bool dark=story.Voice=="hunger";
            float pitch=dark?(story.Final!=null?.82f:.9f):story.Voice=="release"?.96f:1f;
            if(story.Hunt && (shot=="again" || HuntShot.AtCounter(shot)))pitch=1f;
            pitch*=end switch{'?'=>1.16f,'!'=>1.07f,'.' or '…'=>.91f,_=>voiced==0?1.04f:1f};
            float tired=shot=="listen"?1:shot=="last"?Rise(shotTime,1f,10f):0;
            pen.pitch=Clamp(pitch-.087f*tired,.78f,1.18f);
            pen.volume=Gain;
            pen.PlayOneShot(sound,(shot=="inside"?.58f:.93f-.4f*tired)*(voiced==0?1f:.91f));
            tickWait=.106f/pen.pitch;
            voiced++;
        }

        void LetterSound(char c)
        {
            if(!pen || Gain<=0 || shot is "inside" or "feast" or "quiet" or "listen" or "bandage")return;
            // 손과 칼이 화면에 들어온 컷은 해당 동작의 소리만 남긴다. 가방 목소리는 Murmur에서 처리한다.
            if(story.Hunt && HuntShot.Is(shot) && !HuntShot.AtCounter(shot))return;
            var sound=Clip(nib[c%3]);
            if(!sound)return;
            pen.volume=Gain;
            pen.pitch=(beat.who=="나"?1.06f:.95f)+.012f*(c%5);
            pen.PlayOneShot(sound,beat.who==""?.066f:.098f);
        }

        string Score()
        {
            if(floor<0 || floor==9)return "Rain";
            if(story.Hunt)return HuntScore();
            if(floor==10)return "Rain";
            if(floor==6)return "Hearth";
            if(floor==13)return beat.change && story.Dress=="hunger"?"Tether":"Embers";
            if(floor==12)return "Ruins";
            if(floor!=15)return "Trail";
            if(shot is "reach" or "tearOpen" or "vowFirst")opened=true;
            if(shot is "vowHome" or "vowNest" or "vowSorry" or "vowRest" or "vowFound" or "vowCarry")return "Abandoned";
            if(shot is "bandage" or "untouched" or "loafAlone" or "twoEndsLeft" or "wrongStitch" or "letGo" || story.Final=="release" && shot is "roadHome" or "dawn")return "Abandoned";
            if(shot is "bakery" or "baskets" or "bothEnds" or "nextSpring")return "Loaves";
            if(opened)return "Crossing";
            if(shot=="split")return "Loaves";
            if(shot is "again" or "lost")return "Abandoned";
            if(shot=="inside")return "Lining";
            return story.Dress=="hunger"?"Tether":"Ruins";
        }

        void CueSound(bool fresh)
        {
            var target=Score();
            if(music?.Length==2 && theme!=target){
                theme=target;
                var track=Clip(theme);
                if(track){
                    live=1-live;
                    cross=0;
                    var src=music[live];
                    src.Stop();
                    src.clip=track;
                    src.volume=0;
                    src.Play();
                }
            }
            if(beat.bell && !Foley("Hillside",.4f))Accent(firstBell,.62f);
            if(beat.change && !changing && !story.MouthSewn){
                if(story.Dress.StartsWith("hunger")){
                    Foley("Snare",.51f);
                    if(story.Dress=="hunger")Foley("Fetters",.68f);
                }else if(story.Dress.StartsWith("bread"))Foley("Coins",.53f);
                else if(!Foley("Chime",.57f))Accent(daybreak,.31f);
            }
            if(!fresh)return;
            biteTrack=false;
            var feed=session.ui.inventory.feeding;
            switch(shot){
                case "palm":case "rightPalm":case "tension":case "stitch":Foley("Grip",.46f);break;
                case "bladeLoop":Accent(feed.metal,.13f);break;
                case "openStar":if(root.reduceMotion)Foley("Seam",.33f);break;
                case "promise":Foley("Grip",.32f);break;
                case "keepsake":Foley("Leaf",.41f);break;
                case "watchBack":Foley("Grip",.33f);break;
                case "holdOpen":Accent(feed.leather,.27f);break;
                case "tearOpen":if(root.reduceMotion && !Foley("Seam",.59f))Accent(feed.zipper,.35f);break;
                case "rollCall":Foley("Leaf",.46f);break;
                case "recognize":case "unpick":Foley("Grip",.31f);break;
                case "letGo":case "wrongStitch":Accent(feed.leather,.13f);break;
                case "loafAlone" when story.MouthSewn:
                    if(!Foley("Matins",.195f))Accent(firstBell,.18f);
                    break;
                case "loafAlone":case "untouched":if(!Foley("Matins",.55f))Accent(firstBell,.53f);break;
                case "split":Foley("Crust",.78f);break;
                case "freed":if(!Foley("Wheel",.75f))Accent(feed.leather,.19f);break;
                case "bakery":
                    if(!Foley("Matins",.59f))Accent(firstBell,.64f);
                    break;
                case "baskets":if(!Foley("Hamper",.87f))Accent(twoBaskets,.58f);break;
                case "wrist":if(!Foley("Snare",.75f))Accent(feed.leather,.42f);break;
                case "reach":
                    if(!Foley("Open",.71f)){
                        Accent(session.routes.gate.threshold,.21f);
                        Accent(daybreak,.38f);
                    }
                    break;
                case "door":case "dawn":Foley("Footfalls",.41f);break;
                case "ledger":if(!Foley("Leaf",.76f))Accent(feed.leather,.24f);break;
                case "feast":
                    if(!root.reduceMotion){
                        biteTrack=!HoldingBite && Foley("Bite",1);
                        if(!biteTrack)Accent(feed.zipper,.18f);
                    }
                    break;
                case "seam":if(story.Final=="bread"){Foley("Grip",.21f);break;}if(story.Voice=="release")Foley("Fetters",.49f);if(!Foley("Seam",.36f))Accent(feed.zipper,.12f);break;
                case "ring":Accent(feed.leather,.15f);break;
                case "rain":case "outpost":if(!Foley("Sword",.74f))Accent(feed.metal,.29f);break;
                case "lost":if(!Foley("Closed",.27f))Accent(firstBell,.47f);break;
            }
        }

        void Strike(string id,float gain)
        {
            if(!Foley(id,gain))Accent(knock,gain);
        }

        void PlayGesture(float dt)
        {
            if(story.Hunt)HuntGesture(dt);
            bool At(float at)=>spokenTime<at && spokenTime+dt>=at;
            var feed=session.ui.inventory.feeding;
            if(beat.feeling==BagFeeling.HearScout && At(.32f))Foley("Tug",.26f);
            if(beat.feeling==BagFeeling.AdmitFear && At(.97f))Accent(feed.leather,.112f);
            switch(beat.gesture){
                case BagStory.Gesture.LiftStitch:
                    if(At(1.43f))Accent(feed.leather,.126f);
                    if(At(1.7f))Foley("Lined0",.198f);
                    break;
                case BagStory.Gesture.SetStitch:
                    if(At(.833f))Foley("Lined0",.139f);
                    if(At(1.69f))Accent(feed.leather,.072f);
                    break;
                case BagStory.Gesture.Brake:
                    if(story.Hunt && floor==13){
                        if(At(.306f))Accent(session.routes.gate.swoop,.22f);
                        if(At(.502f))Foley("HuntStrain",.69f);
                        if(At(.536f))Accent(feed.metal,.45f);
                        break;
                    }
                    if(At(.12f))Accent(feed.zipper,.36f);
                    if(At(.72f) && !Foley("Grip",.45f))Accent(feed.leather,.33f);
                    break;
                // 소매와 손목은 화면 밖에 있다. 약속한 두 번의 신호와 구별한다.
                case BagStory.Gesture.CheckBlade:
                    if(At(.12f))Accent(feed.metal,.18f);
                    if(At(.31f))Accent(feed.leather,.16f);
                    break;
                case BagStory.Gesture.BrushWrist:
                    if(At(.43f))Accent(feed.leather,.17f);
                    break;
                case BagStory.Gesture.DrawBack:
                    if(At(.15f))Foley("Tug",.22f);
                    break;
                case BagStory.Gesture.DrawSword:
                    if(At(.14f) && !Foley("Sword",.56f))Accent(feed.metal,.29f);
                    break;
                case BagStory.Gesture.ReachWrist:
                    if(At(.39f))Accent(feed.leather,.21f);
                    break;
                case BagStory.Gesture.WristStill:
                    if(At(.12f))Foley("Tug",.18f);
                    break;
                case BagStory.Gesture.Rebuff:
                    if(At(.104f))Foley("Tug",.39f);
                    if(At(.36f))Accent(feed.metal,.13f);
                    break;
                case BagStory.Gesture.StepBack:
                    if(At(.21f))Accent(feed.leather,.24f);
                    if(At(.39f))Foley("Footfalls",.21f);
                    break;
                case BagStory.Gesture.HandleOnly:
                    if(At(.86f))Foley("Grip",.36f);
                    if(At(1.19f))Accent(feed.metal,.15f);
                    break;
                case BagStory.Gesture.HideThread:
                    if(shot!="predPocket" && At(.16f))Accent(feed.zipper,.31f);
                    break;
                case BagStory.Gesture.Unravel:
                    if(At(.35f))Accent(feed.leather,shot=="last"?.12f:.33f);
                    if(At(.71f) && shot!="last")Foley("Tug",.28f);
                    break;
                case BagStory.Gesture.Slacken:
                    if(At(.21f))Accent(feed.leather,.28f);
                    if(At(.74f))Foley("Lined0",.45f);
                    if(At(.89f))Accent(feed.metal,.15f);
                    break;
                case BagStory.Gesture.OfferSleeve:
                    if(floor==8 && At(.21f))Accent(feed.metal,.21f);
                    if(At(floor==8?.7f:.29f))Accent(feed.leather,.14f);
                    if(floor==8 && At(1.39f))Foley("Tug",.17f);
                    break;
                case BagStory.Gesture.Buckle:
                    if(At(.14f))Accent(feed.leather,.24f);
                    if(At(.437f))Foley("Grip",.25f);
                    if(At(.917f))Foley("Tug",.276f);
                    if(At(1.313f))Accent(feed.leather,.33f);
                    if(At(1.812f))Accent(feed.metal,.193f);
                    break;
                case BagStory.Gesture.Nibble:
                    if(At(.416f))Accent(feed.leather,.128f);
                    if(At(1.487f))Foley("Crust",.37f);
                    if(At(1.765f))Accent(feed.chewSound,.127f);
                    break;
                case BagStory.Gesture.GiveThread:
                    if(!root.reduceMotion && At(.186f))Accent(feed.leather,.19f);
                    if(At(root.reduceMotion?.13f:1.462f))Foley("Tap1",.32f);
                    if(!root.reduceMotion && At(1.66f))Foley("Lined0",.16f);
                    break;
                case BagStory.Gesture.KeepThread:
                    if(!root.reduceMotion && At(.616f))Foley("Grip",.22f);
                    break;
                case BagStory.Gesture.WrapHandle:
                    if(root.reduceMotion)break;
                    if(At(.285f))Foley("Lined0",.33f);
                    if(At(.793f))Foley("Grip",.26f);
                    if(At(1.32f))Foley("Tug",.17f);
                    if(At(1.895f))Accent(feed.leather,.17f);
                    if(At(2.522f))Foley("Lined0",.29f);
                    break;
                case BagStory.Gesture.Echoes:
                    if(At(.15f)||At(1.07f))Strike("Tap0",.38f);
                    if(At(.42f)||At(1.34f))Strike("Tap1",.28f);
                    break;
                case BagStory.Gesture.Pay when shot=="loafAlone" && story.MouthSewn:
                    if(!root.reduceMotion && At(.171f))Foley("VowInch",.145f);
                    if(At(root.reduceMotion?.2f:1.046f))Foley("VowFare",.414f);
                    break;
                case BagStory.Gesture.Pay:
                    if(At(.18f))Accent(feed.leather,.19f);
                    if(At(root.reduceMotion?.2f:1.06f))Foley("Coins",.4f);
                    if(Paying && !root.reduceMotion && At(1.44f))Accent(feed.metal,.108f);
                    if(Paying && !root.reduceMotion && At(1.66f))Accent(Bag.style.sounds.jingle,.093f);
                    break;
                case BagStory.Gesture.Stow:
                    if(At(.14f))Accent(feed.leather,.19f);
                    if(At(.56f))Accent(feed.zipper,.105f);
                    break;
                case BagStory.Gesture.Coin:
                    if(At(.17f))Accent(feed.leather,.21f);
                    if(At(root.reduceMotion?.18f:.8f) && !Foley("Coins",.51f))Accent(Bag.style.sounds.jingle,.35f);
                    if(!root.reduceMotion && At(1.025f))Accent(Bag.style.sounds.jingle,.125f);
                    break;
                case BagStory.Gesture.Once:
                    if(At(.29f))Strike("Tap0",.64f);
                    break;
                case BagStory.Gesture.SleeveSound:
                    if(shot=="goldAlarm"){
                        if(At(StoryHands.FirstTug) && !Foley("SleevePair",.84f))Strike("Tap0",.54f);
                        if(At(StoryHands.SecondTug) && !Clip("SleevePair"))Strike("Tap1",.38f);
                        break;
                    }
                    if(At(.21f) && !Foley("Tug",.245f))Accent(feed.leather,.16f);
                    if(At(.57f) && !Foley("Reply",.213f))Accent(feed.leather,.15f);
                    break;
                case BagStory.Gesture.Tug:
                    if(At(.49f) && !Foley("Tug",.46f))Accent(feed.leather,.31f);
                    if(At(shot=="last"?1.19f:.94f) && !Foley("Reply",shot=="last"?.14f:.4f))Accent(feed.leather,.29f);
                    break;
                case BagStory.Gesture.Knock:
                    if(shot=="bandage"){
                        if(At(1.23f))Strike("Tap0",.52f);
                        if(At(1.66f))Strike("Tap1",.45f);
                        if(At(2.18f))Strike("Tap2",.37f);
                        break;
                    }
                    if(At(.13f))Strike("Tap0",.43f);
                    if(At(.37f))Strike("Tap1",.37f);
                    if(At(.63f))Strike("Tap2",.33f);
                    break;
                case BagStory.Gesture.Hold:
                    if(shot=="bandage"){
                        if(At(.27f))Accent(feed.leather,.12f);
                        if(At(1.26f))Foley("Grip",.34f);
                        if(At(3.38f))Accent(feed.leather,.11f);
                        break;
                    }
                    if(At(.24f) && !Foley("Grip",story.Hunt?.61f:.35f))Accent(feed.leather,story.Hunt?.4f:.18f);
                    break;
            }
        }

        void MixSound()
        {
            float dt=Time.unscaledDeltaTime;
            float gain=Gain;
            if(!book.activeSelf && beat.gesture!=BagStory.Gesture.None)PlayGesture(VowCut.Pair(shot)?PageDelta:dt);
            if(!root.reduceMotion && Fitting && !book.activeSelf){
                if(spokenTime<.06f && spokenTime+dt>=.06f)Foley("Leaf",.13f);
                if(spokenTime<1.121f && spokenTime+dt>=1.121f)Foley("SettleShoulder",.65f);
            }
            if(accents)accents.volume=gain;
            if(pen)pen.volume=gain;
            if(music?.Length!=2)return;
            float amount=shot=="quiet"?0:shot=="last"?.18f:shot=="signature"?.21f:shot=="untouched"?.37f:book.activeSelf?.28f:beat.hesitation>0 && !root.reduceMotion?.18f:shot=="feast" && !root.reduceMotion?0:
                shot=="inside"?.67f:beat.bell || shot=="wrist"?.55f:.83f;
            if(StoryHands.Unsewing(shot)){
                amount=shot switch{
                    "goldLift"=>.44f,"goldPull"=>.19f,
                    "goldAlarm"=>.066f,"goldFalter"=>.046f,
                    "goldWake" when beat.feeling is BagFeeling.Guilty or BagFeeling.Drained or BagFeeling.Flinch=>.076f,
                    "goldWake"=>.43f*Rise(shotTime,StoryHands.Stir+.98f,StoryHands.ReturnLook+1.16f),
                    _=>0
                };
            }
            if(story.Final=="bread" && shot is "holdOpen" or "seam")amount*=.31f;
            if(story.Hunt)amount=HuntLevel(amount);
            if(story.Final=="release" && floor==15 && !book.activeSelf){
                if(shot is "tearOpen" or "reach" or "quiet" or "bandage")amount=0;
                else if(shot=="holdOpen")amount=.27f*(1-Rise(shotTime,0,4f));
                else if(shot=="last")amount*=1-Rise(shotTime,3f,17f);
                else if(shot=="letGo")amount=.17f*Rise(shotTime,.66f,3);
                else if(opened)amount*=shot=="wrongStitch"?.28f:.47f;
            }
            if(VowCut.Is(shot))amount=VowCut.Music(shot,shotTime,amount)*(book.activeSelf?.4f:1);
            if(shot is "bakery" or "baskets" or "bothEnds")amount*=.59f;
            if(shot is "cinch" or "pinched" or "collapse" or "bound" or "fray" or "ratchet" or "bandage")amount*=.28f;
            if(shot is "unwind" or "ground" or "ripcord" or "listen")amount*=.07f;
            if(shot=="tension" && !root.reduceMotion)amount*=1-.87f*Pulse(shotTime,.86f,.49f);
            if(shot=="nextSpring")amount*=beat.gesture==BagStory.Gesture.Echoes?.16f:.38f;
            if(beat.who=="가방" && writing && !hidden && !book.activeSelf && (Bag.face.Speaking || line==caption))amount*=.59f;
            // 마지막 컷은 수동 넘김이 없어 age가 멈춘다. 암전과 같은 시계로 잔향을 닫는다.
            if(shot=="bothEnds"){
                amount*=1-.42f*Pulse(shotTime,StoryHands.Crack,.29f);
                amount*=1-Rise(shotTime,StoryHands.RestCrust-.47f,StoryHands.CrustDark+.19f);
            }else if(beat.closing && !writing)amount*=1-.91f*Rise(age,.07f,1.5f);
            level=MoveTowards(level,amount,dt*(amount==0?4:beat.hesitation>0?2.5f:1.25f));
            cross=Min(1,cross+dt*(theme=="Lining"?2.8f:1.16f));
            float phase=cross*(PI*.5f);
            music[live].volume=gain*level*Sin(phase);
            var old=music[1-live];
            old.volume=gain*level*Max(0,Cos(phase));
            if(cross>=1 && old.clip){old.Stop();old.clip=null;}
        }

        void CloseSound()
        {
            ClearCoin();
            if(music!=null)foreach(var src in music)if(src){src.Stop();src.clip=null;}
            if(pen)pen.Stop();
            if(accents)accents.Stop();
            theme=null;
            opened=biteTrack=false;
            level=cross=0;
        }

        void OnDisable(){StopFriendLight();EndVow();CloseSound();}
    }
}
