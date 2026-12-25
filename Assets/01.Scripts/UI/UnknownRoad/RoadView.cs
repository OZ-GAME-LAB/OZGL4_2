using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.RoadKind;

namespace GameLab.UI
{
    public sealed partial class RoadView : MonoBehaviour
    {
        [Serializable] public class Pick
        {
            public Button button;
            public Image art;
            public RoadShade light;
            public TMP_Text label;
        }
        [Serializable] public class Offer
        {
            public Image first, second;
            public TMP_Text caption, name;
        }

        public CanvasGroup veil, controls;
        public RawImage backdrop, emblem;
        public Texture[] scenes;
        public GameObject[] pages;
        public TalkingBag bag;
        public TMP_Text floor, title, story, note, footer, summary;
        public RectTransform heading;
        public Button left, right, collect;
        public TMP_Text leftLabel, rightLabel, collectLabel;
        public Image[] winnings;
        public Image treasure, food;
        public TMP_Text gearChoice, gearName, ranks, stat, count, options, odds, foodName, facts;
        public TMP_Text quantity;
        public TMP_Text[] chance, gains;
        public Image[] marks;
        public RawImage spool;
        public Pick[] gems, lamps, seals;
        public Offer kept, possible;
        public GameObject ledger;
        public TMP_Text terms;
        public RoadAtlas atlas;
        public RoadDesk desk;
        int preview;
        public RawImage coin, purse;
        public TMP_Text signWords;
        public RoadLight lightShow;
        public RoadDrag morsel, silk;

        RunSession run;
        RoadEncounter e;
        Action accept;
        bool busy;
        UiRoot Root => run.ui.root;
        BagInventory Bag => run.ui.testBag.Inventory;
        InventoryLibrary Art => run.ui.inventory.library;
        static readonly string[] Titles = { "불안정한 마력 부여", "안감 속 금실", "보석상의 내기", "한 입만!", "달샘에 던진 금화", "지워진 이정표" };
        internal static string TitleOf(RoadKind kind) => Titles[(int)kind - 1];
        static readonly string[] Greetings = { "제일 아끼는 장비가 뭐야?", "그거 내 실밥 아니지?", "하나는 꼭 쥐고 있어.", "저거 한 입만 먹어 봐도 돼?", "귀 기울여 봐.", "" };
        static readonly string[] Colors = { "홍옥", "청옥", "녹옥" };
        static readonly Color Honey = new Color32(255, 211, 131, 255);
        static readonly Color Ivory = new Color32(255, 238, 201, 255);
        static readonly Color Faint = new Color32(202, 184, 163, 210);
        static string Gold(string text) => "<color=#FFD087>" + text + "</color>";
        Sprite Icon(ItemData data) => Art.Find(data)?.sprite ?? data.Icon;
        Sprite Icon(int id) => Icon(e.Item(id));
        string NameOf(int id) => e.Item(id).Data.displayName;

        void Awake()
        {
            left.onClick.AddListener(() => Act(false));
            right.onClick.AddListener(() => Act(true));
            collect.onClick.AddListener(Confirm);
            bag.grid.Chosen += SelectGear;
            void Bind(Pick[] list, bool sign)
            {
                for (int i = 0; i < list.Length; i++)
                {
                    int k = i;
                    list[i].button.onClick.AddListener(() => { if (sign) PreviewSeal(k); else Select(k); });
                }
            }
            Bind(gems, false);
            Bind(lamps, false);
            Bind(seals, true);
            silk.view = morsel.view = this;
        }

        internal void Open(RunSession owner, RoadEncounter encounter, Action commit)
        {
            run = owner;
            e = encounter;
            accept = commit;
            busy = true;
            int k = (int)e.kind - 1;
            bool sign = e.kind == Sign;
            bag.Owner = run.ui;
            bag.gameObject.SetActive(!sign);
            for (int i = 0; i < pages.Length; i++) pages[i].SetActive(k == i);
            ledger.SetActive(e.kind is Gems or Well);
            backdrop.texture = scenes[k];
            backdrop.color = sign ? new Color32(32, 19, 20, 255) : Color.white;
            backdrop.uvRect = new Rect(0, 0, 1, 1);
            preview = -1;
            purse.enabled = e.kind == Well;
            emblem.uvRect = new Rect(k % 3 / 3f, k < 3 ? .5f : 0, 1f / 3, .5f);
            floor.text = $"제{run.Floor}층    /    {run.map.Data.FloorCount}층";
            title.text = Titles[k];
            heading.gameObject.SetActive(!sign);
            emblem.enabled = !sign;
            if (sign) foreach (var seal in seals) seal.button.interactable = true;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            if (!sign)
            {
                bag.Configure(false, new Rect(332, -85, 364, 76), Greetings[k], "", "", Root.reduceMotion);
                bag.fold.gameObject.SetActive(false);
                bag.ask.interactable = false;
                bag.grid.CanDrag = false;
                bag.grid.FitAllCells = true;
                Grid();
            }
            clock = 0;
            controls.alpha = 1;
            coin.gameObject.SetActive(false);
            Render();
            StartCoroutine(Appear());
        }

        void Grid()
        {
            bag.grid.Present(Bag.OpenCells, null, Bag.Items.Select(i => Art.Present(i, Root.reduceMotion)).ToArray(), Bag.UsedCount);
            bag.SetStatus(e.kind switch
            {
                Thread => $"재봉실    {run.Threads.Balance}개",
                Meal => $"최대 마나    {run.player.MaxMp}",
                _ => $"보유 골드    {run.combat.Gold.Gold} G"
            });
        }

        void SelectGear(string id)
        {
            if (busy || e.done || e.kind != Enchant) return;
            int index = e.equipment.FindIndex(i => i.Uid.ToString() == id);
            if (index < 0) { bag.Say("아직 더 강해질 수 있는 장비를 골라 줘."); return; }
            Select(index);
        }

        void Select(int index)
        {
            if (busy || e.done || index == e.chosen) return;
            e.Choose(index);
            Root.Play(Root.style.sounds.select);
            Render();
            lightShow.Burst(Focus(), Honey, .45f);
        }

        void PreviewSeal(int index)
        {
            if (busy || e.done || preview == index) return;
            preview = index;
            Root.Play(Root.style.sounds.select);
            Render();
            lightShow.Burst(Focus(), Honey, .55f);
        }

        internal bool CanPull => !busy && !e.done && (e.kind == Thread || e.kind == Meal && run.player.CanIncreaseMaxMp);
        internal void Act(bool second)
        {
            if (busy || e.done || second && e.kind == Meal && !run.player.CanIncreaseMaxMp) return;
            if (second && e.kind == Well && !e.CanThrow(run.combat.Gold)) return;
            if (e.kind == Sign)
            {
                if (preview < 0) return;
                if (!second) { PreviewSeal(-1); return; }
                second = preview == 1;
            }
            busy = true;
            StartCoroutine(PlayChoice(second));
        }

        void Confirm()
        {
            if (!e.done || busy || accept == null) return;
            busy = true;
            StartCoroutine(Depart());
        }

        static void Position(Component c, float x, float y)
        {
            ((RectTransform)c.transform).anchoredPosition = new Vector2(x, -y);
        }

        void Render()
        {
            bool sign = e.kind == Sign;
            float center = sign ? RunMapLayout.Axis : 1245;
            float y = sign ? 795 : e.kind == Enchant ? 813 : e.kind == Thread ? 873 : 893;
            float gap = sign ? 130 : 180;
            Position(left, center - gap, y);
            Position(right, center + gap, y);
            var buttonSize = sign ? new Vector2(244, 74) : new Vector2(338, 79);
            ((RectTransform)left.transform).sizeDelta = ((RectTransform)right.transform).sizeDelta = buttonSize;
            leftLabel.rectTransform.anchoredPosition = rightLabel.rectTransform.anchoredPosition =
                new Vector2(buttonSize.x, -buttonSize.y) * .5f;
            leftLabel.rectTransform.sizeDelta = rightLabel.rectTransform.sizeDelta = new Vector2(buttonSize.x - 33, 56);
            left.gameObject.SetActive(!e.done);
            right.gameObject.SetActive(!e.done);
            left.interactable = !sign || preview >= 0;
            right.interactable = e.kind switch
            {
                Meal => run.player.CanIncreaseMaxMp,
                Well => e.CanThrow(run.combat.Gold),
                Sign => preview >= 0,
                _ => true
            };
            collect.gameObject.SetActive(e.done);
            Position(collect, center, sign ? 755 : y);
            Position(summary, center, sign ? 530 : e.kind == Enchant ? 695 : 764);
            summary.gameObject.SetActive(e.done);
            Position(footer, center, sign ? (e.done ? 633 : 891) : 966);
            footer.text = e.Paid > 0 ? $"{Gold($"보유 골드 -{e.Paid} G")}     ·     경험치 +6" :
                e.gold > 0 ? $"{Gold($"+{e.gold} G")}     ·     경험치 +6" : "경험치 +6";
            footer.gameObject.SetActive(e.done || e.kind is not (Gems or Well));
            note.gameObject.SetActive(!e.done && e.kind != Enchant);
            note.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, sign ? 610 : 1081);
            Position(note, center, sign ? 682 : e.kind == Thread ? 783 : e.kind == Meal ? 777 : 805);
            switch (e.kind)
            {
                case Enchant: Forge(); break;
                case Thread: Pull(); break;
                case Gems: Bet(); break;
                case Meal: Eat(); break;
                case Well: Wish(); break;
                case Sign: Stamp(); break;
            }
            foreach (var icon in winnings) icon.gameObject.SetActive(false);
            manaDrop.gameObject.SetActive(e.fed);
            if (e.done) Result();
            foreach (var pick in e.kind == Well ? lamps : gems) pick.art.raycastTarget = !e.done;
            food.raycastTarget = !e.done && run.player.CanIncreaseMaxMp;
            spool.raycastTarget = !e.done;
            lightShow.Present(e.kind, Focus(), e.done, Root.reduceMotion);
        }

        void Forge()
        {
            var selected = e.Gear;
            bag.grid.Highlight(selected.Uid.ToString());
            int from = e.done ? e.before : selected.Enhancement;
            int to = e.done ? selected.Enhancement : from + 1;
            story.text = e.done ? "장비에 깃든 마력이 한층 선명해졌습니다." : $"가방에서 장비를 고르거나, {Gold("무작위로")} 한 개에 마력을 부여하세요.";
            treasure.sprite = Art.Find(selected)?.sprite ?? selected.Data.Icon;
            treasure.material = Art.Effect(selected.Enhancement, Root.reduceMotion);
            gearChoice.text = e.done ? "마력 부여 완료" : "직접 고르면";
            gearName.text = selected.Record.displayName;
            ranks.text = $"+{from}    →    {Gold("+" + to)}";
            var diff = ItemText.Forge(selected, from, 0);
            stat.text = e.done ? ItemText.Summary(selected) : $"{diff.before}  →  {Gold(diff.after)}";
            count.text = e.done ? "" : $"무작위 후보    {e.equipment.Count}개";
            options.text = e.done ? "" : string.Join("    ·    ", e.equipment.Take(4).Select(i =>
                i.Record.displayName + (i.Enhancement > 0 ? " +" + i.Enhancement : ""))) +
                (e.equipment.Count > 4 ? $"    외 {e.equipment.Count - 4}개" : "");
            odds.text = e.done ? "" : $"각 1/{e.equipment.Count}    ·    +2 장비는 +3까지 오릅니다. +3 장비는 제외됩니다.";
            leftLabel.text = "선택한 장비 +1";
            rightLabel.text = "무작위 장비 1개 +2";
        }

        void Pull()
        {
            story.text = e.done ? e.lost ? "실이 툭 끊어졌습니다. 원래 갖고 있던 재봉실은 그대로입니다." : "조심스레 감은 금실을 가방 안쪽에 넣었습니다."
                : $"낡은 외투에서 금실이 풀려 나옵니다. 성공할 때마다 {Gold("1.5배")}로 늘어납니다.";
            spool.color = e.lost ? new Color32(148, 128, 121, 180) : Color.white;
            quantity.text = $"{e.threads}개";
            int n = e.threads;
            for (int i = 0; i < 3; i++)
            {
                Color tint = i == e.turns && !e.done ? Honey : Faint;
                marks[i].color = chance[i].color = gains[i].color = tint;
                chance[i].text = $"{RoadEncounter.Odds[i]}%";
                if (i < e.turns) gains[i].text = e.lost && i == e.turns - 1 ? "끊어짐" : "성공";
                else gains[i].text = e.done ? "" : $"{n = RoadEncounter.More(n)}개";
            }
            if (e.done) return;
            note.text = $"성공하면 {Gold(RoadEncounter.More(e.threads) + "개")}     ·     <color=#FFAF86>실패하면 이번에 감은 {e.threads}개를 모두 잃습니다.</color>";
            leftLabel.text = $"{e.threads}개 챙기기";
            rightLabel.text = $"금실 당기기    {RoadEncounter.Odds[e.turns]}%";
        }

        void ShowOffer(Offer offer, int id, int extra, string caption, int money)
        {
            offer.first.sprite = id == 0 ? null : Icon(id);
            offer.first.enabled = id != 0;
            offer.second.enabled = extra != 0;
            if (extra != 0) offer.second.sprite = Icon(extra);
            offer.caption.text = caption + (id != 0 && money > 0 ? Gold($"    {money} G") : "");
            offer.name.text = id == 0 ? Gold($"{money} G") : NameOf(id) + (extra != 0 ? " · " + NameOf(extra) : "");
        }

        void Bet()
        {
            story.text = e.done ? e.jackpot ? "세 보석이 같은 빛으로 물들었습니다!" : $"남겨 둔 {Colors[e.Color]}과 같은 색이 {e.Matches}개입니다."
                : $"하나를 남기고 두 개를 다시 뽑을 수 있습니다. {Gold("남긴 색만")} 셉니다.";
            int crown = RoadEncounter.Gems[e.Color, 2], weapon = RoadEncounter.Gems[e.Color, 3];
            for (int i = 0; i < 3; i++)
            {
                var pick = gems[i];
                bool match = e.done ? e.stones[i] == e.Color : i == e.chosen;
                pick.art.sprite = Icon(RoadEncounter.Gems[e.stones[i], 2]);
                pick.light.enabled = match;
                pick.label.color = match ? Honey : Ivory;
                pick.label.text = Colors[e.stones[i]] + (match && !e.done ? "    ·    남기기" : "");
            }
            terms.text = e.done ? "" : "한 개면 조각과 10 G     ·     두 개면 보석과 22 G     ·     세 개면 장비까지";
            ShowOffer(kept, e.Prize, 0, "지금 챙기면", e.Price);
            ShowOffer(possible, crown, weapon, "세 개를 맞히면", 66);
            leftLabel.text = "지금 챙기기";
            rightLabel.text = "두 개 다시 뽑기";
            note.text = $"경험치 +6      ·      다시 뽑은 둘 다 {Colors[e.Color]}일 확률 {Gold("1/9")}    ·    하나만 4/9    ·    없음 4/9";
        }

        void Eat()
        {
            var data = e.Item(e.meal).Data;
            story.text = e.fed ? "가방이 마지막 한 조각까지 꿀꺽 삼켰습니다." : "모닥불 옆에서 장비를 주웠습니다. 가방이 지퍼를 쩍 벌립니다.";
            food.sprite = Icon(e.meal);
            food.enabled = !e.fed;
            foodName.text = e.fed ? "한 입에 꿀꺽!" : data.displayName;
            facts.text = e.fed ? $"{data.displayName}  ·  이번 모험 동안 최대 마나 +1" : $"{ItemText.Summary(data, data.value)}    ·    마나 {data.manaCost}    ·    수납칸 {data.ShapeText.Count(c => c == '1')}칸";
            note.text = right.interactable ? "주운 장비를 지퍼로 끌어다 먹이면 이번 모험 동안 최대 마나가 1 늘어납니다." : "최대 마나가 한도에 도달했습니다. 장비를 챙기세요.";
            leftLabel.text = "장비 챙기기";
            rightLabel.text = right.interactable ? "먹이기    최대 마나 +1" : "최대 마나 도달";
        }

        void Wish()
        {
            story.text = e.done ? e.jackpot ? "금화가 닿자 달빛이 등불에 깃들었습니다." : e.lost ? "마지막 등불도 꺼졌습니다. 금화는 모두 샘에 가라앉았습니다." : "남은 금화를 주머니에 담았습니다."
                : $"진짜는 {Gold("네 개 중 하나")}입니다. 등불을 챙기면 두 번째 턴부터 마나를 1 더 회복합니다.";
            for (int i = 0; i < 4; i++)
            {
                var pick = lamps[i];
                pick.art.sprite = Icon(15007);
                pick.button.interactable = !e.spent[i];
                pick.light.enabled = e.done ? e.jackpot && i == e.lamp : i == e.chosen;
                pick.label.text = e.spent[i] ? "꺼짐" : pick.light.enabled ? e.done ? "달샘 등불" : "선택" : "";
            }
            terms.text = e.done ? "" : $"경험치 +6    ·    남은 기회 {3 - e.turns}번    ·    다음 성공 확률 {Gold($"1/{4 - e.turns}")}";
            ShowOffer(kept, 0, 0, "지금 챙기면", e.Purse);
            ShowOffer(possible, 15007, 13001, "불이 붙으면", Mathf.Max(0, e.Purse - e.NextCost));
            if (e.done) return;
            note.text = e.FromWallet == 0
                ? $"주운 40 G에서 10 → 15 → 25 G 순서로 던집니다. 마지막엔 보유 골드 {Gold("10 G")}도 씁니다."
                : right.interactable
                    ? $"샘에서 주운 {e.Purse} G와 {Gold($"보유 골드 {e.FromWallet} G")}를 던집니다. 실패하면 돌려받지 못합니다."
                    : $"보유 골드가 {e.FromWallet - run.combat.Gold.Gold} G 부족합니다. 남은 {e.Purse} G를 챙기세요.";
            leftLabel.text = $"{e.Purse} G 챙기기";
            rightLabel.text = right.interactable ? $"{e.NextCost} G 던지기" : "골드 부족";
        }

        void Stamp()
        {
            atlas.Draw(run, e, preview, Root.reduceMotion);
            int next = run.Floor + 1;
            signWords.text = e.done ? "잉크가 말랐습니다.\n다음 층에서 어느 길로 갈지 고르세요." :
                e.newBranch ? $"도장을 골라 {next}층 왼쪽에\n새 길을 내세요." :
                $"{next}층 왼쪽 전투를\n어느 장소로 바꿀까요?";
            for (int i = 0; i < seals.Length; i++)
            {
                var seal = seals[i];
                seal.button.transform.parent.gameObject.SetActive(!e.done);
                seal.light.enabled = preview == i;
                Scale(seal.art, preview == i ? 1.045f : 1);
                seal.label.color = preview == i ? Honey : Ivory;
            }
            note.text = preview < 0 ? "오른쪽 전투는 그대로 남습니다." :
                $"{run.Floor + 1}층 왼쪽 길    ·    " + Gold(preview == 0 ? "상점" : "휴식처");
            leftLabel.text = "도장 지우기";
            rightLabel.text = "길 확정";
        }

        void Result()
        {
            ledger.SetActive(false);
            summary.text = e.kind switch
            {
                Enchant => $"{e.Gear.Record.displayName}    +{e.before}   →   {Gold("+" + e.Gear.Enhancement)}",
                Thread => e.lost ? "이번 층의 재봉실  0개" : $"재봉실  +{e.threads}개",
                Meal when e.fed => $"최대 마나    {e.mana}   →   {Gold(run.player.MaxMp.ToString())}",
                Well when !e.jackpot => $"남은 금화   {e.gold} G",
                Sign => $"{run.Floor + 1}층 왼쪽 길   ·   " + (e.target.Type == Dungeon.NodeType.Rest ? "휴식처" : "상점"),
                _ => string.Join("    ·    ", e.drops.Select(d => d.Data.displayName))
            };
            for (int i = 0; i < winnings.Length; i++)
            {
                bool show = i < e.drops.Count && e.kind != Meal;
                winnings[i].gameObject.SetActive(show);
                if (!show) continue;
                winnings[i].sprite = Icon(e.drops[i]);
                Position(winnings[i], 1245 + (e.drops.Count > 1 ? (i == 0 ? -74 : 74) : 0), 645);
            }
            collectLabel.text = e.kind == Well && e.lost ? "경험치 받기" : e.drops.Count > 0 ? "전리품 정리" : "보상 받기";
        }
        public RawImage manaDrop;
    }
}
