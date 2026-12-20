using System.Collections.Generic;
using Dungeon;
using TMPro;
using UnityEngine;
using static GameLab.UI.BagFeeling;

namespace GameLab.UI
{
    internal struct BagMurmur
    {
        int through,step;
        float wait;
        internal void Tick(RunSession run,string text,int visible,float dt,bool reduced,float gain,AudioClip fallback=null)
        {
            int now=Mathf.Min(visible,text.Length);
            wait-=dt;
            for(int i=through;i<now;i++){
                char c=text[i];
                if(wait>0 || !char.IsLetterOrDigit(c) || reduced && step>0)continue;
                var clip=run.BagSyllable(c,step++);
                if(clip)run.ui.root.PlayAccent(clip,gain);
                else if(step==1 && fallback)run.ui.root.Play(fallback);
                wait=run.Conversation.Voice=="hunger"?.14f:.11f;
            }
            through=now;
        }
    }

    public sealed partial class RunMap
    {
        internal bool ReadingPath=>selected!=null && !Entering && !dragging &&
            Mathf.Abs(topY-Target(selected.Floor))<6 && scrollAge>=OpenTime;
    }

    public sealed partial class RunSession
    {
        // 지도에서 고른 층과 들어간 방은 같은 기회로 센다. 14층 몫은 남겨 둔다.
        enum Stop { None, Fork, Bridge, Market, Camp, Fire, Anvil, Trail }
        readonly HashSet<Stop> heard=new();
        int lastStop;
        float nextAside;
        MapNode considered;
        Stop pendingStop;
        int stopFloor;
        string stopScreen,line;
        BagFeeling feeling;
        float expires,delay,still,age;
        bool talking;
        TalkingBag speaker;
        StoryPlate subtitle;
        TMP_Text words;
        BagMurmur murmur;

        void ResetJourney()
        {
            EndAside();
            ClearPrint();
            seenBlood=0;
            heard.Clear();
            considered=null;
            lastStop=-2;
            nextAside=0;
        }

        internal void GiveBagTime(float seconds)=>nextAside=Mathf.Max(nextAside,Time.unscaledTime+seconds);

        void Offer(Stop stop,int floor,float wait,string text,BagFeeling mood=None)
        {
            if(story==null || story.MouthSewn || !story.Read(3) || heard.Contains(stop) || floor<lastStop+2 ||
               heard.Count>=(floor>=14?4:3) || Time.unscaledTime<nextAside || Reading)return;
            EndAside();
            pendingStop=stop;
            stopScreen=Route;
            stopFloor=floor;
            delay=wait;
            still=age=0;
            line=text;
            feeling=mood;
            expires=Time.unscaledTime+8;
        }

        void AlongPath(MapNode node,bool changed)
        {
            // 9층은 별도 단서가 있다. 입장 대화와 보스 앞, 다음 방에 가방의 할 말이 있으면 양보한다.
            if(node==null || !map.CanSelect(node) || node.Floor is 1 or 3 or 6 or 9 or 12 or 13 || node.Floor==8 || (node.Floor is 10 or 11) || node.Floor==14 && (story?.Hunt==true || story?.Final=="bread") ||
               node.Type is not (NodeType.Fight or NodeType.Random))return;
            if(map.Current?.Type==NodeType.MidBoss)
                Offer(Stop.Bridge,node.Floor,2.1f,story.Tone(
                    "휴, 다리보다 네가 더 떨더라.","우리 둘 다 무사하네.","손 좀 줘 봐. 얼마나 세졌나 보게."));
            else if(changed || node.Type==NodeType.Random || ui.LowHealth)
                Offer(Stop.Fork,node.Floor,changed?1.15f:2.35f,
                    ui.LowHealth?story.Tone("잠깐 앉았다 갈까?","천천히 가자. 잠깐만 더.","또 비틀거리네. 손 줘 봐."):
                    node.Type==NodeType.Random?story.Tone("이번엔 내가 앞을 볼게.","잠깐. 내가 먼저 볼게.","저쪽에서 뭐가 움직였어."):
                    story.Tone("지도 좀 내려 봐. 나도 보게.","내려가는 길 기억해 둬.","또 싸우게? 손은 안 떨려?"));
        }

        void Campfire()
        {
            if(story==null)return;
            bool last=Floor==map.Data.FloorCount-1;
            string text=last ? story.Tone(
                restAmount>0?"눈 좀 붙여. 내가 망볼게.":"내일은 내가 줄 설게. 넌 앉아 있어.",
                "",
                restAmount>0?"자. 손은 내가 움직일게.":"벌써 가려고? 눈도 못 뜨면서."):
                restAmount>0 ? story.Tone("장갑 벗어 봐. 또 쓸렸지?","네 장갑, 아직 멀쩡하지?",story.Read(10)?"손 안 펴도 돼. 내가 닦을게.":"그 손, 불에 좀 더 녹여."):
                story.Tone("그럼 나만 좀 내려놔.","여기 좀 더 있어도 돼?",story.Read(10)?"쉬어. 내가 망볼게.":"그럼 조금만 더 가자.");
            Offer(last?Stop.Fire:Stop.Camp,Floor,1.6f,text);
        }

        void AtMarket(int change,ItemCategory kind)
        {
            if(story==null || change==0)return;
            string text=change>0 ? story.Tone(
                story.Read(6)?"빵값은 따로 챙겨 둬.":"어깨 좀 가벼워졌어?",
                "빵값은 내가 챙겨 놨어.",story.Read(10)?"왼손으로 받아. 오른쪽은 바빠.":"떨어뜨리기 전에 넣어 둬."):
                kind==ItemCategory.Weapon ? story.Tone("손에 맞아? 한번 쥐어 봐.","조심해. 또 장갑 찢어져.",story.Read(10)?"손잡이만 돌려 봐. 내가 쥐어 볼게.":"이건 좀 굵네. 손 아프겠어."):
                story.Tone("내가 안 떨어지게 잡고 있을게.","응. 잘 넣어 뒀어.",story.Read(10)?"주머니는 내가 열어 줄게.":"가벼운 건 위에 둘게.");
            Offer(Stop.Market,Floor,.32f,text,story.Mood(Tease,Listen,Watch));
        }

        void AfterForge()
        {
            if(story==null)return;
            Offer(Stop.Anvil,Floor,.4f,story.Tone("뜨거워! 좀 식혀서 넣어.","불똥 튀잖아. 뒤로 좀 와.",story.Read(10)?"불똥 튀어. 왼손 치워.":"한 번만 휘둘러 봐."),
                  story.Mood(Startle,Listen,Threat));
        }

        void AfterTrail()
        {
            if(story==null || deltaHp==0)return;
            Offer(Stop.Trail,Floor,1.25f,deltaHp<0?
                story.Tone("발목은? 디딜 수 있어?","아까부터 절뚝거리잖아.","손은 안 다쳤지?"):
                story.Tone("이제 좀 살 것 같아?","……이제야 숨 좀 쉬겠네.","그래. 다시 힘이 좀 도네."));
        }

        void EndAside()
        {
            if(subtitle && subtitle.gameObject.activeSelf)subtitle.gameObject.SetActive(false);
            if(speaker)speaker.EndJourneyLine();
            speaker=null;
            pendingStop=Stop.None;
            talking=false;
        }

        void JourneyTick()
        {
            if(story==null)return;
            if(story.MouthSewn){if(talking || pendingStop!=Stop.None)EndAside();return;}
            if(story.Hunt || bloodFloor!=0)BloodOnRoad();
            if(Route=="map" && considered!=routes.Selected){
                bool changed=considered!=null && routes.Selected!=null && considered.Floor==routes.Selected.Floor;
                EndAside();
                considered=routes.Selected;
                AlongPath(considered,changed);
            }
            if(pendingStop==Stop.None)return;
            bool onMap=stopScreen=="map";
            if(Route!=stopScreen || Reading || onMap && (routes.Entering || !map.CanSelect(considered)) ||
               !talking && (Time.unscaledTime>expires || Time.unscaledTime<nextAside)){
                EndAside();
                return;
            }
            float dt=Mathf.Min(.1f,Time.unscaledDeltaTime);
            bool clear=!Root.CapturesGameInput && !(ui.tooltip && ui.tooltip.panel.gameObject.activeInHierarchy)
                && (!onMap || routes.ReadingPath) && (stopScreen!="shop" || market.Selected==null)
                && (stopScreen!="forge" || !forge.Busy);
            if(!clear){
                if(talking)EndAside();
                still=0;
                return;
            }
            if(!talking){
                still+=dt;
                if(still<delay)return;
                if(pendingStop is Stop.Market or Stop.Anvil){
                    var actor=ui.VisibleBag;
                    if(!actor || !actor.JourneyLine(line,feeling))return;
                    speaker=actor;
                }else ShowSubtitle(onMap);
                heard.Add(pendingStop);
                lastStop=stopFloor;
                GiveBagTime(45);
                talking=true;
            }
            age+=dt;
            if(speaker){
                if(!speaker.JourneySpeaking || age>4)EndAside();
            }else{
                float duration=2.45f+line.Length*.042f;
                if(age>=duration){EndAside();return;}
                words.maxVisibleCharacters=Root.reduceMotion?int.MaxValue:5+Mathf.FloorToInt(age/.047f);
                float alpha=Root.reduceMotion?1:Mathf.Clamp01(Mathf.Min(age/.13f,(duration-age)/.24f));
                words.alpha=alpha;
                subtitle.canvasRenderer.SetAlpha(alpha);

                murmur.Tick(this,line,words.maxVisibleCharacters-5,dt,Root.reduceMotion,.58f);
            }
        }

        // 9층 단서와 같은 글꼴을 사용한다. 지나가는 말은 눌러야 할 버튼처럼 보이지 않게 한다.
        void ShowSubtitle(bool onMap)
        {
            if(!subtitle){
                var template=Resources.Load<UnityEngine.UI.Button>("GameLab/Story/StoryHint");
                var hint=Instantiate(template,Page.transform,false);
                hint.enabled=false;
                subtitle=hint.GetComponent<StoryPlate>();
                subtitle.shadow=true;
                subtitle.raycastTarget=false;
                words=hint.GetComponentInChildren<TMP_Text>(true);
                words.raycastTarget=false;
                words.fontSize=26;
                words.enableAutoSizing=true;
                words.fontSizeMin=22;
                words.fontSizeMax=26;
                UiWidget.Place(words.rectTransform,new Rect(36,24,566,58));
            }
            subtitle.transform.SetParent(Page.transform,false);
            subtitle.transform.SetAsLastSibling();
            float x=onMap?RunMapLayout.Axis:584;
            UiWidget.Place(subtitle.rectTransform,new Rect(x-319,onMap?424:840,638,106));
            words.text="<color=#FFD287>가방</color>   "+line;
            subtitle.gameObject.SetActive(true);
            murmur=default;
        }
    }

    public sealed partial class TalkingBag
    {
        internal bool JourneySpeaking {get;private set;}
        bool AtCounter=>Owner && Owner.Run && Owner.Run.Conversation!=null && Owner.Run.Route is "shop" or "forge";

        internal bool JourneyLine(string text,BagFeeling mood)
        {
            if(!isActiveAndEnabled || !AtCounter || aside || Poked || Arriving || Folded ||
               grid.IsDragging || sincePlaced<1.66f || face.Directed || face.Speaking || speechAnchor.gameObject.activeSelf)return false;
            Comment(text,null);
            if(!aside)return false;
            attitude=mood;
            expressionTime=0;
            voice=default;
            JourneySpeaking=true;
            return true;
        }

        internal void EndJourneyLine()
        {
            if(JourneySpeaking)EndExpression();
        }

        void JourneyPose(float dt,bool reduced)
        {
            expressionTime+=dt;
            var pose=BagActing.Pose(attitude,expressionTime,face.Aim());
            face.Tick(dt,reduced,pose,true);
            voice.Tick(Owner.Run,speech.text,speech.maxVisibleCharacters,dt,reduced,.62f);
            if(expressionTime>2.65f && !face.Speaking)EndExpression();
        }
    }
}
