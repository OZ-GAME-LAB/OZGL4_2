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
        [SerializeField] ButtonPalette commandPalette;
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
        [SerializeField] Offer[] gemRewards;
        [SerializeField] RectTransform gemPrizes;
        [SerializeField] Image[] gemChecks;
        [SerializeField] Image[] gemFocus;
        [SerializeField] TMP_Text[] gemOdds;
        [SerializeField] TMP_Text threadLoss;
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
        Color darkLamp;
        UiRoot Root => run.ui.root;
        BagInventory Bag => run.ui.testBag.Inventory;
        InventoryLibrary Art => run.ui.inventory.library;
        static readonly string[] Titles = { "불안정한 마력 부여", "안감 속 금실", "보석상의 내기", "한 입만!", "달샘에 던진 금화", "지워진 이정표" };
        internal static string TitleOf(RoadKind kind) => kind == RoadKind.Bern ? "영혼기사 베른" : Titles[(int)kind - 1];
        static readonly string[] Greetings = { "제일 아끼는 장비가 뭐야?", "그거 내 실밥 아니지?", "하나는 꼭 쥐고 있어.", "저거 한 입만 먹어 봐도 돼?", "어느 게 진짜일까?", "" };
        static readonly string[] Colors = { "홍옥", "청옥", "녹옥" };
        static readonly Color Honey = new Color32(255, 211, 131, 255);
        static readonly Color Ivory = new Color32(255, 238, 201, 255);
        static readonly Color Faint = new Color32(202, 184, 163, 210);
        static string Gold(string text) => "<color=#FFD087>" + text + "</color>";
        Sprite Icon(ItemData data) => Art.Find(data)?.sprite ?? data.Icon;
        Sprite Icon(int id) => Icon(e.Item(id));
        string NameOf(int id) => e.Item(id).Data.displayName;

        readonly struct CommandLabel
        {
            readonly TMP_Text label;
            readonly float size, minimum, maximum;
            readonly bool fits;
            readonly TextAlignmentOptions alignment;

            readonly Color ink;
            readonly ColorBlock colors;
            readonly Image.Type type;
            readonly float scale;

            internal CommandLabel(TMP_Text caption, Button button)
            {
                ink = caption.color;
                colors = button.colors;
                type = button.image.type;
                scale = button.image.pixelsPerUnitMultiplier;
                label = caption;
                size = label.fontSize;
                minimum = label.fontSizeMin;
                maximum = label.fontSizeMax;
                fits = label.enableAutoSizing;
                alignment = label.alignment;
            }

            internal void Present(Button button, Sprite outline)
            {
                var tint = colors;
                var frame = button.image;
                frame.overrideSprite = outline;
                label.color = outline ? ButtonFinish.WaitingInk : ink;
                if (outline)
                {
                    tint.disabledColor = ButtonFinish.WaitingFrame;
                    frame.type = outline.border == Vector4.zero ? Image.Type.Simple : Image.Type.Sliced;
                    ButtonSurface.Fit(frame);
                }
                else
                {
                    frame.type = type;
                    frame.pixelsPerUnitMultiplier = scale;
                }
                button.colors = tint;
            }

            internal void SetCompact(bool compact)
            {
                label.enableAutoSizing = compact || fits;
                label.fontSizeMax = compact ? 24 : maximum;
                label.fontSizeMin = compact ? 21 : minimum;
                label.fontSize = compact ? 24 : size;
                label.alignment = compact ? TextAlignmentOptions.Midline : alignment;
            }
        }
        CommandLabel leftCommand, rightCommand;
        bool signCommands;

        // Open runs before Awake when the room prefab is still inactive.
        void LayoutCommands(bool sign)
        {
            if (sign == signCommands) return;
            if (sign)
            {
                leftCommand = new CommandLabel(leftLabel, left);
                rightCommand = new CommandLabel(rightLabel, right);
            }
            else
            {
                leftCommand.Present(left, null);
                rightCommand.Present(right, null);
            }
            leftCommand.SetCompact(sign);
            rightCommand.SetCompact(sign);
            signCommands = sign;
        }

        void Awake()
        {
            left.onClick.AddListener(() => Act(false));
            right.onClick.AddListener(() => { if (e.kind != Well) Act(true); });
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
            darkLamp = lamps[0].button.colors.disabledColor;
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
            LayoutCommands(sign);
            bag.Owner = run.ui;
            bag.gameObject.SetActive(!sign);
            for (int i = 0; i < pages.Length; i++) pages[i].SetActive(k == i);
            ledger.SetActive(e.kind == Well);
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
            if (busy || e.done) return;
            if (e.kind == Well)
            {
                // 첫 등불도 즉시 누를 수 있다. 선택한 자리와 비용을 한 번에 확정한다.
                if ((uint)index >= e.spent.Length || e.spent[index] || !e.CanThrow(run.combat.Gold)) return;
                e.Choose(index);
                lamps[index].light.enabled = true;
                Act(true);
                return;
            }
            if (index == e.chosen) return;
            e.Choose(index);
            Root.Play(Root.style.sounds.select);
            Render();
            lightShow.Burst(Focus(), Honey, .45f);
            if (e.kind == Enchant && backdrop.TryGetComponent<LivingBackdrop>(out var painting))
                painting.Respond(Focus().x, .38f);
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
            if (e.kind == Meal) InspectMeal(false);
            busy = true;
            StartCoroutine(PlayChoice(second));
        }

        bool LeavingWell => e.kind == Well && e.done && !e.jackpot && !e.lost;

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
            float gap = sign ? 130 : e.kind == Well ? 0 : 180;
            Position(left, center - gap, y);
            Position(right, center + gap, y);
            var buttonSize = sign ? new Vector2(236, 76) : new Vector2(338, 79);
            ((RectTransform)left.transform).sizeDelta = ((RectTransform)right.transform).sizeDelta = buttonSize;
            leftLabel.rectTransform.anchoredPosition = rightLabel.rectTransform.anchoredPosition =
                new Vector2(buttonSize.x, -buttonSize.y) * .5f;
            leftLabel.rectTransform.sizeDelta = rightLabel.rectTransform.sizeDelta = new Vector2(buttonSize.x - 33, 56);
            left.gameObject.SetActive(!e.done);
            right.gameObject.SetActive(!e.done && e.kind != Well);
            left.interactable = !sign || preview >= 0;
            right.interactable = e.kind switch
            {
                Meal => run.player.CanIncreaseMaxMp,
                Well => false,
                Sign => preview >= 0,
                _ => true
            };
            if (sign)
            {
                var outline = preview < 0 && commandPalette ? commandPalette.Fit(ButtonArt.Secondary, buttonSize) : null;
                leftCommand.Present(left, outline);
                rightCommand.Present(right, outline);
            }
            collect.gameObject.SetActive(e.done && !LeavingWell);
            Position(collect, center, sign ? 755 : y);
            Position(summary, center, e.kind == Well && !e.jackpot ? 601 : sign ? 530 : e.kind == Enchant ? 695 : 764);
            summary.gameObject.SetActive(e.done);
            Position(footer, center, sign ? (e.done ? 633 : 891) : 966);
            footer.text = e.kind == Well && e.done && e.Paid > 0 ? $"{Gold($"사용한 골드  {e.Paid} G")}     ·     경험치 +6" :
                (e.kind != Gems || e.done) && e.gold > 0 ? $"{Gold($"+{e.gold} G")}     ·     경험치 +6" : "경험치 +6";
            gemPrizes.gameObject.SetActive(e.kind==Gems && !e.done);
            threadLoss.gameObject.SetActive(e.kind==Thread && !e.done);
            note.gameObject.SetActive(!e.done && e.kind is not (Enchant or Gems));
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
            food.raycastTarget = !e.done && e.kind == Meal;
            spool.raycastTarget = !e.done;
            lightShow.Present(e.kind, Focus(), e.done, Root.reduceMotion);
        }

        void Forge()
        {
            var selected = e.Gear;
            bag.grid.Highlight(selected.Uid.ToString());
            int from = e.done ? e.before : selected.Enhancement;
            int to = e.done ? selected.Enhancement : from + 1;
            story.text = e.done ? "장비에 깃든 마력이 한층 선명해졌습니다." : "가방에서 장비를 고르세요.";
            treasure.sprite = Art.Find(selected)?.sprite ?? selected.Data.Icon;
            treasure.material = Art.Effect(selected.Enhancement, Root.reduceMotion);
            gearChoice.text = e.done ? "마력 부여 완료" : "직접 고르면";
            gearName.text = selected.Record.displayName;
            ranks.text = $"+{from}    →    {Gold("+" + to)}";
            var diff = ItemText.Forge(selected, from, 0);
            stat.text = e.done ? ItemText.Summary(selected) : $"{diff.before}  →  {Gold(diff.after)}";
            count.text = e.done ? "" : "무작위 후보";
            var capped = e.equipment.Any(i=>i.Enhancement==2);
            bool compact=e.equipment.Count>4 || e.equipment.Count(i=>i.Enhancement==2)>2;
            options.text = e.done ? "" : string.Join("    ·    ", e.equipment.Take(4).Select(i =>
                i.Record.displayName + (i.Enhancement==2 && !compact ? Gold("  +2 → +3") : ""))) +
                (e.equipment.Count > 4 ? $"    외 {e.equipment.Count - 4}개" : "");
            odds.text = !e.done && capped && compact ? "최대 +3" : "";
            leftLabel.text = "선택한 장비   +1";
            rightLabel.text = "무작위 장비   +2";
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
            note.text = $"성공하면  {Gold(RoadEncounter.More(e.threads) + "개")}";
            Position(note,1107,783);
            note.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,240);
            threadLoss.text=$"실패하면  {e.threads}개 잃음";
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
                : "남길 보석을 고르세요.";
            for (int i = 0; i < 3; i++)
            {
                var pick = gems[i];
                bool match = e.done ? e.stones[i] == e.Color : i == e.chosen;
                pick.art.sprite = Icon(RoadEncounter.Gems[e.stones[i], 2]);
                pick.light.enabled = match;
                bool keptGem = match && !e.done;
                gemChecks[i].enabled = keptGem;
                pick.label.margin = keptGem ? new Vector4(24, 0, 0, 0) : Vector4.zero;
                pick.label.color = match ? Honey : Ivory;
                pick.label.text = Colors[e.stones[i]];
                if (e.done) continue;

                var prize = gemRewards[i];
                bool current = e.Matches == i + 1;
                gemFocus[i].enabled = current;
                prize.caption.text = (current ? "현재 " : "") + (i + 1) + "개";
                prize.caption.color = current ? new Color32(255, 221, 160, 255) : new Color32(226, 195, 157, 255);
                prize.first.sprite = Icon(RoadEncounter.Gems[e.Color, i]);
                if (i == 2) prize.second.sprite = Icon(RoadEncounter.Gems[e.Color, 3]);
                prize.name.text = $"{RoadEncounter.PrizeGold(i + 1)} G";
                prize.name.color = current ? new Color32(255, 229, 169, 255) : new Color32(255, 224, 173, 255);
                gemOdds[i].gameObject.SetActive(false);
            }
            leftLabel.text = "지금 챙기기";
            rightLabel.text = "두 개 다시 뽑기";
        }

        internal void InspectMeal(bool show)
        {
            if (!run || e?.kind != Meal) return;
            if (!show || e.done || busy || Root.HasModal)
            {
                run.ui.tooltip.Hide();
                return;
            }
            var item = new BagItem(0, e.Item(e.meal), Vector2Int.zero);
            run.ui.tooltip.InspectItem(Root, Art.Present(item, Root.reduceMotion), "주운 장비", food.rectTransform, beside: true);
        }

        void Eat()
        {
            var data = e.Item(e.meal).Data;
            story.text = e.fed ? "가방이 마지막 한 조각까지 꿀꺽 삼켰습니다." : "모닥불 옆에서 장비를 주웠습니다. 장비에 마우스를 올려 효과를 확인하세요.";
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
            var wallet = run.combat.Gold;
            bool canToss = e.CanThrow(wallet);
            for (int i = 0; i < lamps.Length; i++)
            {
                var pick = lamps[i];
                pick.art.sprite = Icon(RoadEncounter.WellLamp);
                // 정답을 공개한 뒤에는 입력만 막는다. 골드 부족과 이미 틀린 자리도 구분한다.
                bool answer = (e.jackpot || e.lost) && i == e.lamp;
                var colors = pick.button.colors;
                colors.disabledColor = answer ? Color.white :
                    !e.done && !e.spent[i] ? new Color32(169, 175, 190, 205) : darkLamp;
                pick.button.colors = colors;
                pick.button.interactable = canToss && !e.spent[i];
                pick.light.enabled = answer;
                pick.label.text = e.spent[i] ? "꺼짐" : answer && e.lost ? "정답" : "";
            }
            if (e.done)
            {
                story.text = e.jackpot ? "진짜 등불을 찾았습니다!" :
                    e.lost ? "기회를 모두 썼습니다. 마지막에 남은 등불이 진짜였습니다." : "달샘을 떠납니다.";
                if (e.jackpot)
                {
                    note.gameObject.SetActive(true);
                    Position(note, 1245, 562);
                    note.text = "달샘 등불을 가방에 넣으면 두 번째 턴부터 <color=#9CE6F0>매 턴 마나를 1 더 회복</color>합니다.";
                }
                return;
            }

            string guide = e.turns == 0 ? "등불 네 개 중 진짜 하나를 찾아보세요." :
                canToss ? "가짜 등불이 꺼졌습니다. 다른 등불을 골라 보세요." : "가짜 등불이 꺼졌습니다.";
            story.text = $"{guide}      남은 기회  {Gold($"{RoadEncounter.Chances - e.turns}번")}";
            terms.text = Gold("달샘 등불") + "을 가방에 넣으면 두 번째 턴부터 <color=#9CE6F0>매 턴 마나를 1 더 회복</color>합니다.";
            ShowOffer(kept, 0, 0, "이번 도전 비용", e.NextCost);
            ShowOffer(possible, RoadEncounter.WellLamp, RoadEncounter.WellRuby, "성공 보상", 0);
            string Price(int turn)
            {
                string value = $"{RoadEncounter.Cost(turn)} G";
                if (turn == e.turns) return Gold($"<b>{value}</b>");
                return turn < e.turns ? $"<color=#9298A3>{value}</color>" : value;
            }
            string cost = $"{Price(0)}   →   {Price(1)}   →   {Price(2)}";
            note.text = canToss ? $"등불을 누르면 골드를 씁니다.      {cost}" :
                $"<color=#FFB693>도전하려면 {e.NextCost - wallet.Gold} G가 더 필요합니다.</color>      {cost}";
            leftLabel.text = "나가기";
            rightLabel.text = "";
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
                Well when !e.jackpot => e.lost ? "진짜 등불을 찾지 못했습니다" : "",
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
            collectLabel.text = e.kind == Well && e.lost ? "나가기" : e.drops.Count > 0 ? "전리품 정리" : "보상 받기";
        }
        public RawImage manaDrop;
    }
}
