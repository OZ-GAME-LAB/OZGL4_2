using TMPro;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        const int ReplyLeft=998;
        public CanvasGroup[] answerGroups;
        TMP_Text line;
        int printed,letters,bubbleCount;
        bool writing;
        float letterWait,repliesTime,tickWait,hesitation;

        void StartLine(bool instant)
        {
            // 가방의 말풍선은 BagFace가 입 모양과 함께 진행한다.
            age=repliesTime=tickWait=0;
            printed=bubbleCount=voiced=0;
            line=shot=="letterInk"?progress:detail.text.Length>0?detail:caption;
            caption.maxVisibleCharacters=detail.maxVisibleCharacters=int.MaxValue;
            line.useMaxVisibleDescender=false;
            line.ForceMeshUpdate(true);
            letters=line.textInfo.characterCount;
            writing=true;
            skip.interactable=true;
            if(instant || root.reduceMotion){
                FinishLine(true);
                if(!instant && beat.who=="가방"){
                    for(int i=0;i<beat.text.Length;i++){
                        if(!char.IsLetterOrDigit(beat.text[i]))continue;
                        Ink(beat.text[i],beat.text,i);
                        break;
                    }
                }
                return;
            }
            line.maxVisibleCharacters=0;
            float start=shot switch{
                "freed"=>.36f,"feast" when HoldingBite=>1.33f,"feast"=>2.51f,"inside"=>.57f,"door" or "dawn" or "again"=>.32f,
                "reach"=>.64f,"wrist"=>.29f,"ring" or "ledger"=>.37f,
                "outpost" or "rain"=>.26f,_=>HuntShot.PreRoll(shot)
            };
            letterWait=line==detail?.11f:Mathf.Max(beat.silence,start-shotTime);
        }

        void FinishLine(bool instant=false)
        {
            if(hesitation>0 || Bag.face.Speaking)Bag.Say(beat.text,true);
            hesitation=0;
            line.maxVisibleCharacters=int.MaxValue;
            writing=false;
            skip.interactable=!Choosing;
            advance.enabled=!Choosing && !Waiting && !QuietCut;
            age=0;
            if(!Choosing)return;
            repliesTime=instant || root.reduceMotion?1:0;
            for(int i=0;i<beat.options.Length;i++)choices[i].gameObject.SetActive(true);
            if(SignalChoice)choices[0].gameObject.SetActive(false);
            ShowReplies();
        }

        void ShowReplies()
        {
            if(answerGroups==null || answerGroups.Length<beat.options.Length)return;
            for(int i=0;i<beat.options.Length;i++){
                if(SignalChoice && i==0)continue;
                var group=answerGroups[i];
                float k=1-Mathf.Pow(1-Mathf.Clamp01((repliesTime-i*.047f)/.18f),3);
                group.alpha=k;
                group.interactable=group.blocksRaycasts=k>.48f;
                var box=(RectTransform)group.transform;
                var pos=box.anchoredPosition;
                pos.x=ReplyLeft+box.rect.width*box.pivot.x+22*(1-k);
                box.anchoredPosition=pos;
            }
        }

        void TickLine()
        {
            if(book.activeSelf)return;
            float dt=PageDelta;
            if(!writing){
                if(Choosing && repliesTime<1){
                    repliesTime=root.reduceMotion?1:repliesTime+dt;
                    ShowReplies();
                }
                return;
            }
            if(root.reduceMotion){FinishLine(true);return;}
            if(hesitation>0){
                if(hidden)return;
                hesitation-=dt;
                if(hesitation<=0){
                    Bag.face.Look(Vector2.zero,.8f);
                    Bag.Say(beat.text);
                }
                return;
            }
            tickWait-=dt;
            if(beat.who=="가방" && beat.art==null){
                var text=Bag.speech.text;
                int now=Mathf.Min(Bag.speech.maxVisibleCharacters,text.Length);
                for(int i=bubbleCount;i<now;i++)Ink(text[i],text,i);
                bubbleCount=now;
                if(Bag.face.Speaking)return;
            }
            if(letters==0){FinishLine();return;}
            // TMP가 문장 전체를 먼저 배치한다. 공백과 서식 태그가 표시 시간을 늘리지 않게 한다.
            letterWait-=dt;
            int was=printed;
            while(printed<letters && letterWait<=0){
                char c=line.textInfo.characterInfo[printed++].character;
                if(char.IsWhiteSpace(c))continue;
                Ink(c,line==caption?line.text:null,printed-1);
                if(VowCut.Pair(shot) && c==','){letterWait+=.316f;continue;}
                if(shot=="vowSorry"){letterWait+=printed==1?.245f:printed==2?.196f:.14f;continue;}
                // ‘툭’이 들린 프레임에 두 번째 글자도 맞춘다.
                if(c=='.' && printed==2 && (shot is "sleeveTwice" or "answerTwice")){
                    letterWait+=.41f;
                    continue;
                }
                letterWait+=c switch{
                    '…'=>.18f,',' or '，'=>.117f,'.' or '?' or '!'=>.158f,
                    _=>line==detail?.033f:beat.who=="가방"?.051f:.044f
                };
            }
            if(printed>=letters)FinishLine();
            else if(printed!=was)line.maxVisibleCharacters=printed;
        }

        void Ink(char c,string text,int index)
        {
            if(hidden || !char.IsLetterOrDigit(c) || VowCut.Soft(shot))return;
            if(HoldingBite || StoryHands.Unsewing(shot) || story.Final=="bread" && shot is "holdOpen" or "seam")return;
            if(text!=null && beat.who=="가방"){
                // 짧은 대답의 끝음은 앞 음절이 잦아들 때부터 허용한다.
                bool last=index+1==text.Length || char.IsPunctuation(text[index+1]);
                if(tickWait<=(last?.039f:0) && pen && Gain>0)Murmur(c,text,index);
                return;
            }
            if(tickWait>0)return;
            tickWait=.093f;
            LetterSound(c);
        }
    }
}
