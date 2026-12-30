using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.RoadKind;

namespace GameLab.UI
{
    public sealed partial class RoadView
    {
        float clock, opening;
        bool chewing;

        static float Ease(float t) => 1 - Mathf.Pow(1 - Mathf.Clamp01(t), 3);
        static float Sine(float t) => Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
        static void Scale(Component c, float scale) => c.transform.localScale = Vector3.one * scale;
        static void Tilt(Component c, float degrees) => c.transform.localRotation = Quaternion.Euler(0, 0, degrees);

        Vector2 Focus() => e.kind switch
        {
            Enchant => new Vector2(1036, 415),
            Thread => new Vector2(1245, 393),
            Meal => new Vector2(1245, 425),
            Well => new Vector2(915 + e.chosen * 220, 395),
            Gems => Vector2.Scale(((RectTransform)gems[e.chosen].button.transform.parent).anchoredPosition, new Vector2(1, -1)),
            _ => atlas.Focus
        };

        IEnumerator Animate(float seconds, Action<float> sample)
        {
            if (!Root.reduceMotion)
                for (float t = 0; t < 1; t += Mathf.Min(Time.unscaledDeltaTime, .08f) / seconds)
                {
                    sample(t);
                    yield return null;
                }
            sample(1);
        }

        void Update()
        {
            if (e == null) return;
            if (e.kind==Gems && !e.done && gemPrizes.gameObject.activeInHierarchy){
                var mouse=UnityEngine.InputSystem.Mouse.current;
                bool show=!busy && (UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject==right.gameObject ||
                    mouse!=null && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)right.transform,mouse.position.ReadValue(),rightLabel.canvas.worldCamera));
                if(gemOdds[0].gameObject.activeSelf!=show)
                    foreach(var hint in gemOdds)hint.gameObject.SetActive(show);
            }
            if(Root.reduceMotion)return;
            clock += Time.unscaledDeltaTime;
            if (busy) return;
            float wave = Mathf.Sin(clock * 2.4f);
            if (e.kind == Meal && !e.fed) Tilt(food, wave * 2);
            if (e.kind == Thread) Tilt(spool, wave * 3);
            if (e.kind == Enchant) Scale(treasure, 1 + wave * .021f);
            if (e.kind is not (Gems or Well)) return;
            var picks = e.kind == Gems ? gems : lamps;
            for (int i = 0; i < picks.Length; i++)
            {
                var pick = picks[i];
                float lift = Mathf.Sin(clock * 2 + i * 1.7f);
                bool alive = pick.button.interactable || e.kind == Well && pick.light.enabled;
                float target = pick.light.enabled ? 1.085f : 1;
                Scale(pick.art, Mathf.Lerp(pick.art.transform.localScale.x, target, Time.unscaledDeltaTime * 12));
                pick.art.rectTransform.anchoredPosition = new Vector2(0, alive ? lift * 5 + (pick.light.enabled ? 10 : 0) : -12);
                if (pick.light.enabled) Scale(pick.light, 1 + lift * .06f);
            }
        }

        void LateUpdate()
        {
            if (!chewing || Root.reduceMotion) return;
            var pose = bag.face.Pose;
            pose.blink = Mathf.Max(pose.blink, Mathf.Clamp01(.15f - opening) * 5);
            pose.mouth = opening;
            pose.zip = -9 * opening;
            bag.face.ShowMeal(pose, opening);
        }

        IEnumerator Appear()
        {
            controls.interactable = false;
            var page = pages[(int)e.kind - 1].transform;
            var point = Focus();
            foreach (var group in new[] { gems, lamps })
                foreach (var pick in group) { Scale(pick.art, 1); pick.art.rectTransform.anchoredPosition = Vector2.zero; }
            run.lootAudio.Play(Root, RunLootAudio.Cue.Open, .46f);
            yield return Animate(.48f, t =>
            {
                float f = Ease(t);
                veil.alpha = Mathf.Clamp01(t * 2.8f);
                Scale(backdrop, 1.04f - f * .04f);
                Scale(page, e.kind == Sign ? 1 : .932f + .068f * f);
                controls.alpha = Mathf.Clamp01(t * 2.2f - 1.2f);
                Tilt(emblem, -24 * (1 - f));
            });
            if (e.jackpot) Celebrate();
            else lightShow.Burst(point, Honey, .65f);
            Enable();
        }

        void Enable()
        {
            controls.alpha = 1;
            controls.interactable = true;
            busy = false;
        }

        IEnumerator Depart()
        {
            controls.interactable = false;
            yield return Animate(.2f, t => veil.alpha = 1 - t);
            var next = accept;
            accept = null;
            gameObject.SetActive(false);
            next();
        }

        IEnumerator PlayChoice(bool second)
        {
            controls.interactable = false;
            Root.Play(Root.style.sounds.select);
            int held = e.chosen;
            if (e.kind == Sign)
            {
                yield return Imprint(second);
                yield break;
            }
            bool eat = second && e.kind == Meal;
            bool pull = second && e.kind == Thread;
            bool toss = second && e.kind == Well;
            bool roll = second && e.kind == Gems;
            bool forge = e.kind == Enchant;
            var start = Focus();
            // 한 번 뽑은 결과를 연출에서 공개한다. 재생 중에는 추가로 추첨하지 않는다.
            e.Resolve(second, Bag, run.player, run.combat.Gold);
            if (LeavingWell)
            {
                yield return Depart();
                yield break;
            }
            if (forge && second)
            {
                var id = e.chosen;
                int last = -1;
                yield return Animate(.76f, t =>
                {
                    int index = Mathf.FloorToInt(Ease(t) * 10) % e.equipment.Count;
                    if (t >= .91f) index = id;
                    if (index == last) return;
                    last = index;
                    var item = e.equipment[index];
                    treasure.sprite = Art.Find(item)?.sprite ?? item.Data.Icon;
                    bag.grid.Highlight(item.Uid.ToString());
                    gearName.text = item.Record.displayName;
                    ranks.text = stat.text = "";
                    gearChoice.text = "마력이 향하는 곳은…";
                    run.lootAudio.Play(Root, RunLootAudio.Cue.Lock, .25f);
                });
            }
            if (toss) coin.gameObject.SetActive(true);
            if (eat) { chewing = true; Root.Play(run.ui.inventory.feeding.zipper); }
            if (pull || forge) run.lootAudio.Play(Root, RunLootAudio.Cue.Lift, .72f);
            var home = food.rectTransform.anchoredPosition;
            bool bite = false;
            float duration = eat ? 1.04f : toss || roll ? .74f : pull || forge ? .61f : .18f;
            yield return Animate(duration, t =>
            {
                controls.alpha = 1 - Mathf.Clamp01(t * 4);
                if (forge)
                {
                    Scale(treasure, 1 + .16f * Sine(t));
                    Tilt(treasure, 7 * Sine(t) * Mathf.Sin(11 * t));
                }
                if (pull)
                {
                    Tilt(spool, 22 * Sine(t) * Mathf.Sin(12 * t));
                    Scale(spool, 1 + .16f * Sine(t));
                }
                if (roll) for (int i = 0; i < 3; i++)
                {
                    if (i == held) continue;
                    var art = gems[i].art;
                    float f = Mathf.Clamp01((t - (i == 2 ? .15f : 0)) / .85f);
                    art.rectTransform.anchoredPosition = Vector2.up * (68 * Sine(f));
                    art.transform.localScale = new Vector3(Mathf.Abs(Mathf.Cos(f * Mathf.PI * 3)), 1, 1);
                    if (f > .33f) art.sprite = Icon(RoadEncounter.Gems[e.stones[i], 2]);
                }
                if (toss)
                {
                    Vector2 p = Vector2.Lerp(new Vector2(959, 690), start, t) - Vector2.up * (190 * Sine(t));
                    Position(coin, p.x, p.y);
                    coin.transform.localScale = new Vector3(Mathf.Abs(Mathf.Cos(t * 16)), 1, 1);
                    Tilt(coin, 280 * t);
                    Tilt(lamps[held].art, -9 * Sine(t));
                }
                if (eat)
                {
                    var jaw = bag.face.jaw.rectTransform;
                    var local = food.transform.parent.InverseTransformPoint(jaw.TransformPoint(jaw.rect.center));
                    var dest = new Vector2(local.x + 960, local.y - 540);
                    float f = Mathf.SmoothStep(0, 1, Mathf.Min(1, t / .6f));
                    food.rectTransform.anchoredPosition = Vector2.Lerp(home, dest, f) + Vector2.up * (150 * Sine(f));
                    Tilt(food, 107 * f);
                    Scale(food, 1 - f * f);
                    opening = Mathf.Clamp01(t * 5) * (1 - Mathf.SmoothStep(0, 1, (t - .44f) * 7)) +
                        .42f * Sine((t - .63f) * 5) + .22f * Sine((t - .83f) * 6);
                    if (!bite && t >= .56f)
                    {
                        bite = true;
                        Root.Play(run.ui.inventory.feeding.crunch);
                        bag.React(BagReaction.Close, false);
                        lightShow.Burst(new Vector2(dest.x, -dest.y), Honey, .74f);
                    }
                }
            });
            chewing = false;
            if (toss)
            {
                coin.gameObject.SetActive(false);
                Tilt(lamps[held].art, 0);
            }
            if ((toss || forge) && backdrop.TryGetComponent<LivingBackdrop>(out var painting))
                painting.Respond(start.x, 1);
            if (eat)
            {
                food.rectTransform.anchoredPosition = home;
                Tilt(food, 0);
                Scale(food, 1);
                Root.Play(run.ui.inventory.feeding.gulpSound);
            }
            if (forge || eat) Grid();
            if (toss) bag.SetStatus($"보유 골드    {run.combat.Gold.Gold} G");
            Render();
            bool miss = e.lost || toss && !e.jackpot;
            if (e.jackpot) Celebrate();
            else
            {
                run.lootAudio.Play(Root, miss ? RunLootAudio.Cue.Lock : RunLootAudio.Cue.Spill, .65f);
                lightShow.Burst(start, miss ? new Color32(255, 120, 80, 255) : toss ? Color.cyan : Honey, miss ? .69f : 1);
            }
            bag.React(miss ? BagReaction.Hurt : BagReaction.Open, false);
            bag.Say(e.kind switch
            {
                Meal when e.fed => BagFeeding.MealLine(new BagItem(0, e.Item(e.meal), Vector2Int.zero)),
                Thread when e.lost => "…내 실밥은 멀쩡하지?",
                Thread when !e.done => "더 당겨 볼 거야?",
                Well when e.lost => "저기 하나만 남았네…",
                Well when !e.done => e.CanThrow(run.combat.Gold) ? "저건 가짜였네." : "금화가 모자라네.",
                Enchant => "이제 좀 든든한데?",
                _ => e.jackpot ? "우와! 이거 진짜 우리 거야?" : "여기 잘 넣어 둘게."
            });
            yield return Animate(.4f, t =>
            {
                controls.alpha = Ease(t);
                if (e.done) Scale(summary, .93f + .07f * Ease(t));
                if(pull && !e.done){
                    float light=Sine(t);
                    threadLoss.color=Color.Lerp(new Color32(255,175,134,255),Color.white,light);
                    Scale(leftLabel,1+.06f*light);
                }
            });
            Enable();
        }

        IEnumerator Imprint(bool rest)
        {
            var pick = seals[rest ? 1 : 0];
            var stamp = atlas.pin;
            var to = atlas.Focus;
            var local = stamp.transform.parent.InverseTransformPoint(pick.art.transform.position);
            Vector2 from = new(local.x + 960, 540 - local.y);
            stamp.sprite = pick.art.sprite;
            stamp.gameObject.SetActive(!Root.reduceMotion);
            foreach (var seal in seals) seal.light.enabled = false;
            var shadow = pick.art.color;
            pick.art.color = new Color(1, 1, 1, .24f);
            signWords.text = rest ? "휴식처 도장을 찍습니다." : "상점 도장을 찍습니다.";
            bool landed = false;
            if (!Root.reduceMotion) run.lootAudio.Play(Root, RunLootAudio.Cue.Lift, .54f);
            yield return Animate(e.newBranch ? 1.43f : 1.22f, t =>
            {
                float fly = Mathf.Clamp01(t / .41f);
                float settle = Mathf.Clamp01((t - .41f) / .17f);
                float travel = Mathf.SmoothStep(0, 1, fly * 1.18f);
                float lift = Sine(fly);
                float plunge = Mathf.SmoothStep(0, 1, (fly - .75f) * 4);
                float pressure = Sine(settle) * (1 - settle);
                Vector2 point = Vector2.Lerp(from, to, travel);
                point.y -= 145 * lift + 46 * Mathf.Sin(fly * 1.57f) * (1 - plunge);
                Position(stamp, point.x, point.y);
                Scale(stamp, Mathf.Lerp(1.045f + .26f * lift, .51f, plunge) * (1 - .24f * pressure));
                Tilt(stamp, -12 * lift + 4 * Mathf.Sin(2 * Mathf.PI * fly));
                stamp.color = new Color(1, 1, 1, 1 - Mathf.Clamp01(settle * 1.55f));
                controls.alpha = 1 - Mathf.Clamp01(t * 6);
                float labels = 1 - Mathf.SmoothStep(0, 1, t * 4);
                foreach (var option in seals)
                {
                    option.label.alpha = labels;
                    var ink = option.art.color;
                    ink.a = (option == pick ? .24f : 1) * labels;
                    option.art.color = ink;
                }
                if (!landed && fly >= 1)
                {
                    landed = true;
                    // 도장이 닿을 때 한 번만 확정한다. 미리보기 중에는 현재 칸과 다음 층을 건드리지 않는다.
                    e.Resolve(rest, Bag, run.player, run.combat.Gold);
                    run.lootAudio.Play(Root, RunLootAudio.Cue.Land, .87f);
                    lightShow.Burst(to, Honey, .83f);
                }
                float reach = Mathf.SmoothStep(0, 1, (t - .43f) / .5f);
                float rise = Mathf.SmoothStep(0, 1, t * 6) * (1 - settle);
                atlas.Press(rise, pressure, 1 - Mathf.Clamp01(t * 5) + reach);
                lightShow.Seal(point, to, t);
            });
            foreach (var option in seals)
            {
                option.art.color = shadow;
                option.label.alpha = 1;
            }
            stamp.gameObject.SetActive(false);
            Render();
            yield return Animate(.28f, t =>
            {
                controls.alpha = Ease(t);
                Scale(summary, .94f + .06f * Ease(t));
            });
            Enable();
        }

        void Celebrate()
        {
            run.lootAudio.Play(Root, RunLootAudio.Cue.Spill);
            lightShow.Burst(Focus(), new Color32(255, 223, 125, 255), 1.65f);
        }
    }
}
