using System;
using OZGL4.Growth;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static GameLab.UI.MasteryArt;

namespace GameLab.UI
{
    // 모험가 선택과 모험 종료가 같은 프리팹을 사용한다. 적용 전에는 지갑을 건드리지 않는다.
    public sealed partial class AdventurerSheet : MonoBehaviour
    {
        [Serializable]
        public sealed class Pips
        {
            public RectTransform position;
            public RawImage edge, face, glow;
        }

        [Serializable]
        public sealed class Ability
        {
            public CanvasGroup group;
            public RawImage inlay, icon, halo, rim;
            public TMP_Text title, description, metric, current, target, final, priceLabel, price, complete;
            public Pips[] pips;
            public GameObject comparison;
            public Button detail, minus, plus;
            public RectTransform medallion;
        }

        [Header("모험가")]
        public RectTransform page, orbit, backLink, lightRing;
        public RawImage portrait, starlight;
        public Texture2D adventurer, original, berserker, assassin, heart, crest;
        public CanvasGroup modal, hero, profile, footer, content;
        public Button back, previous, next, history, apply, cancel;
        public GameObject pendingLook, inactiveLook;
        public TMP_Text nameplate, trait, character, level, remaining, points, caption, cost, toast;
        public RawImage emblem;
        public RectTransform leftRule, rightRule, divider;
        public MasteryMeter meter;
        public Ability[] rows;
        public AudioClip switchHero, spend, confirm;
        [Header("시작 무기")]
        public GameObject promotion, fullyPromoted;
        public RawImage equipped, upcoming;
        public RectTransform arrow;
        public TMP_Text equippedName, upcomingName, requirement, difference, power;
        public int[] gearIds;
        public Texture2D[] gearIcons;

        UiRoot root;
        ThreadWallet wallet;
        AdventurerMastery saved;
        MasteryRanks draft;
        long revision;
        int number, pendingStep;
        bool report;
        float elapsed, switched, used, noticeTime, applyTime;
        int struck;
        int H => number - 1;
        int Reserved => draft.Spent - saved.ranks.Spent;
        int Left => saved.Points - draft.Spent;
        bool Open => root && root.NavigationScope == transform;
        bool Ready => Open && !closing && (dismissing || !dialog.gameObject.activeSelf) && elapsed >= .30f && switched >= .16f;
        static float Ease(float f) => 1 - Mathf.Pow(1 - Mathf.Clamp01(f), 3);

        internal static void Show(UiRoot owner, ThreadWallet wallet, int number, bool fromResult, RawImage enteringPortrait = null)
        {
            if (!owner || owner.IsBlocked || wallet == null || !wallet.CanTrain(number)) return;
            var sheet = owner.popupLayer.GetComponentInChildren<AdventurerSheet>(true);
            if (!sheet)
            {
                var source = Resources.Load<AdventurerSheet>("GameLab/AdventurerSheet");
                sheet = Instantiate(source, owner.popupLayer, false);
            }
            if (owner.NavigationScope == sheet.transform) return;
            sheet.root = owner;
            sheet.wallet = wallet;
            sheet.report = fromResult;
            sheet.elapsed = owner.reduceMotion ? 1 : 0;
            sheet.dialog.gameObject.SetActive(false);
            sheet.content.interactable = sheet.content.blocksRaycasts = true;
            owner.OpenModal(sheet.gameObject, null, sheet.Back);
            sheet.BeginJourney(enteringPortrait, number);
            sheet.Select(number);
            sheet.caption.text = fromResult ? "결과로 돌아가기" : "모험가 선택";
            Anchor(sheet.backLink, fromResult ? 1589 : 1625);
            sheet.backLink.sizeDelta = new Vector2(fromResult ? 211 : 175, sheet.backLink.sizeDelta.y);
            sheet.Sample(0);
            owner.PlayButton(sheet.switchHero);
        }

        void Awake()
        {
            back.onClick.AddListener(Back);
            previous.onClick.AddListener(() => Move(-1));
            next.onClick.AddListener(() => Move(1));
            history.onClick.AddListener(History);
            cancel.onClick.AddListener(() =>
            {
                if (!Ready) return;
                draft = saved.ranks;
                struck = -1;
                highlights.Clear();
                PaintRows();
                root.PlayButton();
            });
            apply.onClick.AddListener(Apply);
            for (int i = 0; i < rows.Length; i++)
            {
                int row = i;
                rows[i].detail.onClick.AddListener(() => Inspect(row));
                if (i == 3) continue;
                rows[i].minus.onClick.AddListener(() => Shift(row, -1));
                rows[i].plus.onClick.AddListener(() => Shift(row, 1));
            }
            WireDialog();
        }

        void OnDisable()
        {
            ReleasePortrait();
            wallet = null;
            root = null;
        }

        int Neighbor(int step)
        {
            for (int i = 1; i < 6; i++)
            {
                int candidate = (H + 6 + step * i) % 6 + 1;
                if (wallet.CanTrain(candidate)) return candidate;
            }
            return number;
        }

        void Move(int step)
        {
            if (!Ready || report || Neighbor(step) == number) return;
            if (Reserved > 0) { AskDiscard(step); return; }
            TurnPage(step);
            root.PlayButton(switchHero);
        }

        void Back()
        {
            if (!Open || closing || dismissing) return;
            if (dialog.gameObject.activeSelf) { CloseDialog(); return; }
            if (Reserved > 0) { AskDiscard(0); return; }
            Exit();
        }

        void Exit()
        {
            root.PlayButton();
            if (root.reduceMotion) { Finish(); return; }
            closing = true;
            content.interactable = content.blocksRaycasts = false;
        }

        void Select(int who)
        {
            number = who;
            saved = wallet.Mastery(number);
            draft = saved.ranks;
            revision = wallet.Revision;
            switched = root.reduceMotion ? 1 : 0;
            if (!departed) spinBase = -17;
            confirmed = 0;
            autoRaised = false;
            highlights.Clear();
            used = applyTime = 2;
            struck = -1;
            toast.gameObject.SetActive(false);
            previous.gameObject.SetActive(!report && Neighbor(-1) != number);
            next.gameObject.SetActive(!report && Neighbor(1) != number);

            nameplate.text = character.text = MasteryText.Heroes[H];
            trait.text = MasteryText.Traits[H];
            ShowTrait(emblem, number, adventurer, original, berserker, assassin);
            float half = trait.preferredWidth * .5f;
            Anchor(emblem.rectTransform, 432 - half - 12);
            Anchor(leftRule, 432 - half - 116);
            Anchor(rightRule, 432 + half + 107);
            Fit(portrait, Portrait(number), 1200, 673);
            starlight.texture = Portrait(number, true);
            level.text = $"Lv.{saved.Level}";
            float x = 915 + character.preferredWidth + 20;
            Anchor(level.rectTransform, x + 57);
            x += level.preferredWidth + 24;
            Anchor(divider, x);
            Anchor(remaining.rectTransform, x + 168);
            remaining.text = saved.Level == AdventurerMastery.MaxLevel ? "최고 레벨" :
                $"다음 레벨까지  {AdventurerMastery.Threshold(saved.Level + 1) - saved.experience} XP";
            meter.Display(saved.experience);
            PaintWeapon();
            PaintRows();
        }

        Texture2D Gear(int id)
        {
            int index = Array.IndexOf(gearIds, id);
            if (index >= 0) return gearIcons[index];
            if (DataManager.Instance && DataManager.Instance.TryGetItem(id, out var data) && data && data.Icon)
                return data.Icon.texture;
            return null;
        }

        ItemRecord Weapon(RawImage image, int id)
        {
            var t = Gear(id);
            Fit(image, t, 57, 57, t && t.width < t.height * .65f ? -28 : 0);
            return DataManager.Instance && DataManager.Instance.TryGetItem(id, out var item) && item
                ? item.Data : default;
        }

        void PaintWeapon()
        {
            int threshold = AdventurerKit.NextTier(number, saved.Level);
            var current = Weapon(equipped, AdventurerKit.At(number, saved.Level).Weapon);
            equippedName.text = current.displayName;
            equippedName.color = threshold == 0 ? Gold : Cream;
            promotion.SetActive(threshold != 0);
            fullyPromoted.SetActive(threshold == 0);
            if (threshold == 0)
            {
                power.text = $"기본 피해  {current.value}";
                return;
            }
            var after = Weapon(upcoming, AdventurerKit.At(number, threshold).Weapon);
            Anchor(arrow, (1126 + equippedName.preferredWidth + 1348) * .5f);
            upcomingName.text = after.displayName;
            requirement.text = $"Lv.{threshold} 자동 승급";
            difference.text = $"기본 피해  {current.value} → {after.value}";
        }

        void SetIcon(RawImage image, string key)
        {
            image.enabled = true;
            image.uvRect = new Rect(0, 0, 1, 1);
            image.rectTransform.localRotation = Quaternion.identity;
            if (key == "special")
            {
                ShowTrait(image, number, adventurer, original, berserker, assassin);
                image.rectTransform.sizeDelta = Vector2.one * 50;
            }
            else if (key == "heart")
            {
                image.texture = heart;
                image.uvRect = new Rect(0, 2f / 3, .25f, 1f / 3);
                image.rectTransform.sizeDelta = Vector2.one * 51;
            }
            else if (key == "crest") Fit(image, crest, 61, 61);
            else if (int.TryParse(key, out int id))
                Fit(image, Gear(id), 46, 56, id is 11001 or 11002 or 11004 or 11006 or 11007 ? -26 : 0);
        }

        void Shift(int row, int delta)
        {
            var prior = draft;
            if (!Ready || (delta < 0 && draft[row] <= saved.ranks[row]) || !draft.Shift(row, delta, saved.Points)) return;
            used = 0;
            struck = row;
            toast.gameObject.SetActive(false);
            PaintRows();
            autoRaised = draft.Passive > prior.Passive;
            void Spark(int index, float delay)
            {
                int slot = Math.Max(prior[index], draft[index]) - 1;
                highlights.Touch(index, rows[index].pips[slot].position.anchoredPosition.x, elapsed, delta<0, delay);
            }
            if (!root.reduceMotion)
            {
                Spark(row, 0);
                if (autoRaised || prior.Passive > draft.Passive) Spark(3, .11f);
            }
            root.PlayButton(delta > 0 ? spend : null);
        }

        void PaintRows()
        {
            points.text = Left.ToString();
            points.color = Left > 0 ? Gold : Beige;
            cost.text = Reserved.ToString();
            cancel.gameObject.SetActive(Reserved > 0);
            apply.interactable = Reserved > 0 && wallet.Available;
            pendingLook.SetActive(Reserved > 0);
            inactiveLook.SetActive(Reserved == 0);
            for (int i = 0; i < 4; i++)
            {
                var a = rows[i];
                int start = saved.ranks[i], rank = draft[i], cap = MasteryRanks.Cap(i);
                bool auto = i == 3, changed = rank > start, full = rank == cap;
                a.inlay.gameObject.SetActive(changed);
                a.rim.color = changed ? Mint : Gold;
                a.halo.color = changed ? new Color(.41f, .92f, .79f, .25f) : new Color(.96f, .61f, .23f, .11f);
                SetIcon(a.icon, MasteryText.Icons[H][i]);
                a.title.text = MasteryText.Titles[H][i];
                a.description.text = MasteryText.Short[H][i];
                a.description.color = changed ? Mint : Beige;
                a.metric.text = MasteryText.Metrics[H][i];
                float x = 1011 + a.title.preferredWidth + 22;
                for (int j = 0; j < a.pips.Length; j++)
                {
                    var p = a.pips[j];
                    bool paid = j < start, preview = j >= start && j < rank;
                    Anchor(p.position, x + j * 18);
                    p.edge.color = paid ? Gold : preview ? Mint : (Color)new Color32(171, 123, 65, 194);
                    p.face.color = paid ? (Color)new Color32(255, 243, 187, 255) :
                        preview ? (Color)new Color32(188, 255, 237, 255) : (Color)new Color32(45, 28, 29, 255);
                    p.glow.enabled = paid || preview;
                    p.glow.color = preview ? new Color(.42f,.92f,.79f,.22f) : new Color(1,.74f,.32f,.22f);
                }
                var values = MasteryText.Values[H][i];
                bool final = full && !changed;
                a.comparison.SetActive(!final);
                a.final.gameObject.SetActive(final);
                a.current.text = a.final.text = values[start];
                a.target.text = values[full || changed ? rank : rank + 1];
                if (auto)
                {
                    a.priceLabel.text = full ? "누적 투자" : "다음 강화";
                    a.price.text = $"{draft.Spent} / {Math.Min(9, (rank + 1) * 3)}P";
                    a.complete.text = full ? "최고 단계" : "자동 강화";
                    continue;
                }
                int fee = MasteryRanks.Price(i, rank);
                bool low = Left < fee;
                a.priceLabel.text = changed ? "선택 비용" : full ? "투자 완료" : low ? $"{fee - Left}P 부족" : "비용";
                a.priceLabel.color = changed ? Mint : low ? Coral : Beige;
                a.price.text = (changed ? MasteryRanks.Total(i, rank) - MasteryRanks.Total(i, start) :
                    full ? MasteryRanks.Total(i, rank) : fee).ToString();
                a.price.color = changed ? Mint : Gold;
                a.complete.gameObject.SetActive(final);
                a.minus.gameObject.SetActive(!final);
                a.plus.gameObject.SetActive(!final);
                a.minus.interactable = changed;
                a.plus.interactable = !full && !low;
                a.minus.GetComponent<ButtonSurface>().caption.color = changed ? Gold : new Color(.69f, .62f, .56f, .46f);
                a.plus.GetComponent<ButtonSurface>().caption.color = !full && !low ? Gold : new Color(.69f, .62f, .56f, .46f);
            }
        }

        void Apply()
        {
            if (!Ready || Reserved <= 0) return;
            Save(draft);
        }

        void Save(MasteryRanks allocation)
        {
            if (revision != wallet.Revision)
            {
                Select(number);
                Notice("포인트가 바뀌어 다시 불러왔습니다.", false);
                return;
            }
            if (!wallet.Allocate(number, revision, allocation))
            {
                Notice("저장하지 못했습니다. 다시 시도해 주세요.", false);
                return;
            }
            confirmed = 0;
            for (int i=0; i<4; ++i)
                if (allocation[i] > saved.ranks[i]) confirmed |= 1 << i;
            saved = wallet.Mastery(number);
            draft = saved.ranks;
            revision = wallet.Revision;
            PaintRows();
            spinBase += 17*Ease(Mathf.Max(0,applyTime-.14f)/.85f);
            applyTime = 0;
            highlights.Confirm(confirmed);
            root.PlayAccent(confirm, .57f);
            Notice(allocation.Active ? "강화를 적용했습니다." : "포인트를 돌려받았습니다.", true);
        }

        void Notice(string message, bool success)
        {
            toast.alpha = 1;
            toast.text = message;
            toast.color = success ? Mint : Coral;
            noticeTime = 0;
            toast.gameObject.SetActive(true);
        }

        void Update()
        {
            if (!root || !Open) return;
            Sample(Mathf.Min(.075f, MotionDelta));
        }

        void Sample(float dt)
        {
            AdjustPage();
            bool still = root.reduceMotion;
            elapsed += dt;
            switched += dt;
            used += dt;
            applyTime += dt;
            noticeTime += dt;
            AnimateJourney(dt, still);
            if (closing && (still || leaving >= Departure)) { Finish(); return; }
            if (toast.gameObject.activeSelf)
            {
                float rise = still ? 1 : Ease(noticeTime/.23f);
                toast.alpha = rise * (1 - Mathf.SmoothStep(0, 1, (noticeTime - 1.45f) / .52f));
                toast.rectTransform.anchoredPosition = new Vector2(1358, -1019-9*(1-rise));
                if (noticeTime > 2) toast.gameObject.SetActive(false);
            }
            if (dialog.gameObject.activeSelf) SampleDialog(dt, still);
        }
    }
}
