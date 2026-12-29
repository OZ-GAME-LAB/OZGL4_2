using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 입장 전과 경기 사이에 같은 대진표를 사용한다. 보상 추첨은 정산할 때만 한다.
    public sealed class ArenaBoard : MonoBehaviour
    {
        [Serializable] public struct Bout
        {
            public GameObject row;
            public Image emblem;
            public TMP_Text stage, prize, mark;
            public GameObject focus;
        }

        [SerializeField] RectTransform sheet, seal;
        [SerializeField] CanvasGroup fade;
        [SerializeField] TMP_Text title, place, balance, health, stakes, detail, forward, back;
        [SerializeField] Button proceed, leave;
        [SerializeField] Sprite normal, elite, boss;
        [SerializeField] Image venueArt;
        [SerializeField] Sprite invitation;
        [SerializeField] AudioClip invite, victory;
        [SerializeField] Bout[] bouts;
        internal TMP_Text Venue => place;
        internal TMP_Text Earnings => balance;
        internal float HeaderWidth => seal.rect.width + SealGap + place.GetPreferredValues(place.text).x;
        const float SealGap = 14;
        UiRoot root;
        Action<bool> choose;
        bool between;
        float open;
        TMP_Text nextMark;

        void Awake()
        {
            leave.onClick.AddListener(()=>Answer(false));
            proceed.onClick.AddListener(()=>Answer(true));
        }

        static string Prize(ArenaRun.WinReward reward)
        {
            if (reward == null) return "보상 없음";
            var text = new StringBuilder();
            if (reward.gold>0) text.Append(reward.gold).Append(" G");
            if (reward.items!=null)
                foreach (var it in reward.items)
                {
                    if (text.Length>0) text.Append("   ·   ");
                    if (it.kind==ArenaRun.RewardItemKind.SpecificItem)
                    {
                        if (DataManager.Instance && DataManager.Instance.TryGetItem(it.itemId,out var item))
                            text.Append(item.Data.displayName);
                        else text.Append("지정 아이템");
                    }
                    else
                    {
                        text.Append((int)it.tier+1).Append("티어 ");
                        text.Append(it.kind==ArenaRun.RewardItemKind.RandomWeapon ? "무기" : "아이템");
                    }
                    if (it.count>1) text.Append(" ×").Append(it.count);
                }
            return text.Length>0 ? text.ToString() : "보상 없음";
        }

        internal void Present(RunSession run, bool pause, Action<bool> resolve)
        {
            var arena=run.arena;
            Present(run.ui.root, arena.FightCount, arena.GetFight, arena.RewardAt,
                pause ? arena.Wins : 0, pause ? run.Floor : run.routes.Selected.Floor,
                run.player.CurrentHp, run.player.MaxHp, run.ArenaThreads, resolve);
        }

        internal void Present(UiRoot owner, int count, Func<int,ArenaRun.Fight> fight,
            Func<int,ArenaRun.WinReward> reward, int wins, int floor, int hp, int maxHp,
            long threads, Action<bool> resolve)
        {
            root=owner;
            bool pause=wins>0;
            choose=resolve;
            between=pause;
            if (venueArt) venueArt.overrideSprite=pause ? null : invitation;
            open=0;
            nextMark=null;
            place.text=pause ? $"투기장    /    {wins}승" : $"제{floor}층    /    연속 전투";
            float span=place.GetPreferredValues(place.text).x;
            seal.anchoredPosition=new Vector2(-(span+SealGap)*.5f,232);
            place.rectTransform.anchoredPosition=new Vector2((seal.rect.width+SealGap)*.5f,232);
            title.text=pause ? "계속 도전할까요?" : "투기장";
            health.text=$"현재 체력    {hp} / {maxHp}";
            int gold=0;
            for(int i=0;i<bouts.Length;i++)
            {
                var row=bouts[i];
                row.row.SetActive(i<count);
                if (i>=count) continue;
                var grade=fight(i).grade;
                string name=grade switch {
                    MonsterGrade.Elite=>"엘리트", MonsterGrade.MidBoss=>"중간 보스",
                    MonsterGrade.FinalBoss=>"최종 보스", _=>"일반 전투" };
                row.emblem.sprite=grade==MonsterGrade.Elite?elite:grade==MonsterGrade.Normal?normal:boss;
                row.stage.text=$"{i+1}전    {name}";
                row.prize.text=Prize(reward(i));
                row.mark.rectTransform.localScale=Vector3.one;
                row.mark.text=i<wins?"승리":i==wins?"다음 경기":"";
                row.mark.color=i<wins ? new Color32(129,220,190,255) : new Color32(253,206,120,255);
                row.focus.SetActive(i==wins);
                if(i==wins) nextMark=row.mark;
                if (i<wins) gold+=reward(i)?.gold??0;
            }
            balance.text=pause ? $"모은 상자 {wins}개   ·   {gold} G 포함" : "승리할 때마다 상자 한 개";
            stakes.text=pause ? $"획득한 재봉실   +{threads}개" : "모험당 한 번만 참가할 수 있습니다.";
            detail.text=pause ? "패배하면 모험이 끝나고 모은 상자를 잃습니다." :
                "경기 사이에 체력 회복은 없습니다. 패배하면 모험이 끝납니다.";
            back.text=pause ? "보상 받고 나가기" : "지도로 돌아가기";
            forward.text=pause ? $"{wins+1}전 도전" : "투기장 입장";
            root.OpenModal(gameObject,leave.gameObject,Cancel);
            root.PlayAccent(pause ? victory : invite,pause ? .55f : .45f);
            Draw();
        }

        void Cancel()
        {
            // 승리 뒤 Esc가 정산이나 다음 경기로 연결되지 않게 한다.
            if(!between) Answer(false);
        }
        void Answer(bool next)
        {
            if (choose==null || root.NavigationScope!=transform || open<.24f) return;
            var callback=choose;
            choose=null;
            root.PlayButton();
            root.DismissModal();
            callback(next);
        }
        void Update()
        {
            open+=Mathf.Min(Time.unscaledDeltaTime,.08f);
            Draw();
        }
        void Draw()
        {
            if(nextMark) {
                float pulse=root.reduceMotion?0:Mathf.Sin(Mathf.PI*Mathf.Clamp01((open-.32f)/.66f));
                nextMark.color=Color.Lerp(new Color32(253,206,120,255),Color.white,pulse);
                nextMark.rectTransform.localScale=Vector3.one*(1+.08f*pulse);
            }
            float t=root.reduceMotion?1:Mathf.Clamp01(open/.32f);
            float ease=1-Mathf.Pow(1-t,3);
            var area=((RectTransform)transform).rect.size;
            sheet.localScale=Vector3.one*Mathf.Min(area.x/1920,area.y/1080)*(.966f+.034f*ease);
            sheet.anchoredPosition=new Vector2(0,-28*(1-ease));
            fade.alpha=Mathf.Min(1,t*1.45f);
            fade.interactable=open>=.24f;
        }
        void OnDisable() => choose=null;
    }
}
