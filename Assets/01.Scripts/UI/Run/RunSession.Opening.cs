using OZGL4.BattleCore;
using System.Collections.Generic;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        public UnityEngine.UI.RawImage lootStage;
        public Material lootMaterial;
        public bool Opening => ui && ui.Loot?.Opening == true;
        internal bool CanPlayLootCue => sequence == null && !ShowingBagAward;
    }

    // 일반 전투와 미리보기 모두 같은 상자 연출을 쓴다.
    internal sealed class LootOpening
    {
        internal readonly UiShowcase ui;
        internal readonly Material lootMaterial;
        internal readonly RunLootAudio lootAudio;
        readonly UnityEngine.UI.RawImage lootStage;
        readonly RunChest coffer;
        readonly RunCoin coin;
        readonly System.Func<int, bool> collect;
        readonly System.Func<int> balance;
        readonly string area;
        internal bool GoldOnly { get; }
        internal int OfferedGold { get; }
        internal bool HasCoins
        {
            get
            {
                foreach(var chest in rewards)if(chest.gold>0)return true;
                return false;
            }
        }
        readonly BattleRewards.Chest[] rewards;
        UiRoot Root => ui.root;
        internal LootOpening(UiShowcase owner, UnityEngine.UI.RawImage stage, Material material,
            RunChest container, RunCoin money, RunLootAudio sounds, BattleRewards.Chest[] drops,
            string caption, System.Func<int, bool> take, System.Func<int> read)
        {
            ui = owner;
            lootStage = stage;
            lootMaterial = material;
            coffer = container;
            coin = money;
            lootAudio = sounds;
            rewards = drops;
            GoldOnly = drops.Length > 0 && System.Array.TrueForAll(drops,c=>c.items.Length==0 && c.gold>0);
            foreach (var drop in drops) OfferedGold+=drop.gold;
            area = caption;
            collect = take;
            balance = read;
        }

        internal void LootHeader()
        {
            if (!ui.inventory.Sorting) return;
            var caption = rewards.Length == 1 && !string.IsNullOrEmpty(rewards[0].title) ? rewards[0].title : $"상자 {rewards.Length}개";
            var header = ui.currentPanel.Find("panel_j-header_0").texts;
            header[0].text = string.IsNullOrEmpty(area) ? caption : area + "   /   " + caption;
            header[1].text = "전리품";
            ui.inventory.ShowFloorCount(balance());
        }

        internal bool Collect(int index)
        {
            if (ui.Loot != this || Opening || !ui.inventory.Sorting || index < 0 || index >= rewards.Length) return false;
            if (!collect(index)) return false;
            LootHeader();
            if (GoldOnly) ui.inventory.PresentTrayActions(false);
            lootAudio.Play(Root, RunLootAudio.Cue.Purse);
            return true;
        }

        RunLootView view;
        readonly System.Random placement = new();
        List<RunChest> boxes => ui.chestPool;
        List<RunCoin> piles => ui.coinPool;
        readonly List<Vector2> destinations = new();
        public bool Opening { get; private set; }
        bool rareLoot;
        internal float Elapsed=>openingTime;
        float openingTime, openDuration;
        float[] offsets;
        Vector2[] origins;

        internal void BeginOpening()
        {
            ui.Loot = this;
            lootAudio.Prepare();
            LootHeader();
            var desk = ui.inventory;
            lootStage.gameObject.SetActive(true);
            view = new RunLootView(lootStage, lootMaterial);
            desk.Stage.Loot = view;
            desk.Stage.PrepareLanding(desk.picks);
            if (boxes.Count == 0) boxes.Add(coffer);
            int count = rewards.Length, slot = 0;
            origins = new Vector2[count];
            offsets = new float[count];
            var from = new Vector2[System.Linq.Enumerable.Sum(rewards, r => r.items.Length)];
            var at = new float[from.Length];
            destinations.Clear();
            for (int i = 0; i < count; i++)
            {
                int row = Mathf.Min(4, count - i / 4 * 4);
                int column = i % 4;
                float x = (column - (row - 1) * .5f) * (row == 4 ? 256 : 305);
                float y = row == 4 ? (Mathf.Abs(x) < 200 ? 40 : -26) : row == 3 && column == 1 ? 39 : 0;
                var p = new Vector2(x, y - 72);
                offsets[i] = i / 4 * 2.72f + column * .20f;
                origins[i] = p;
                for (int j = 0; j < rewards[i].items.Length; j++, slot++)
                {
                    from[slot] = p + Vector2.up * 8;
                    // 소멸 직후부터 순서대로 착지
                    at[slot] = offsets[i] + RunChest.Vanish + .02f - RunLootView.Flight + Mathf.Min(.15f, j * .04f);
                }
                if (i >= boxes.Count) boxes.Add(UnityEngine.Object.Instantiate(coffer, desk.floor));
                if (i >= piles.Count) piles.Add(UnityEngine.Object.Instantiate(coin, desk.floor));
                piles[i].gameObject.SetActive(false);
                float side = placement.Next(2) == 1 ? -1 : 1;
                var aim = count == 1 ? new Vector2(side * placement.Next(150, 335), placement.Next(-185, 90)) :
                    new Vector2(p.x + side * placement.Next(41, 120), placement.Next(-212, 114));
                destinations.Add(CoinSpace(i, aim));
            }
            for (int i = 0; i < count; i++)
            {
                var item = rewards[i];
                float size = Mathf.Min(4, count - i / 4 * 4) switch { 1 => 1.15f, 2 => 1.04f, 3 => .96f, _ => .81f };
                if (!Root.reduceMotion) boxes[i].Prepare(item.grade, origins[i], size);
            }
            for (int i = 0; i < count; i++) PlacePile(i);
            lootStage.transform.SetAsLastSibling();
            openDuration = offsets[count - 1] + 2.02f;
            // 여러 상자가 열려도 보상이 모두 공개되는 순간 한 번만 알린다.
            rareLoot = System.Array.Exists(rewards, chest => chest.grade == 3 ||
                System.Array.Exists(chest.items, item => item && item.Data.tier == ItemTier.Tier3));
            openingTime = 0;
            Opening = true;
            desk.PresentTrayActions(true);
            if (Root.reduceMotion) { SkipOpening(); return; }
            desk.Stage.BeginReveal(from, at, DrawOpening);
            desk.Stage.Project(desk.picks);
            coffer.skip.gameObject.SetActive(true);
            coffer.skip.onClick.AddListener(SkipOpening);
            Root.SetTarget(SkipOpening);
        }

        void PlacePile(int i)
        {
            var item = rewards[i];
            if (item.gold > 0) piles[i].Place(this, i, item.grade, item.gold, origins[i] + Vector2.up * 21, destinations[i]);
        }

        internal void RestorePiles()
        {
            if (ui.Loot != this || Opening) return;
            var desk = ui.inventory;
            desk.Stage.Loot = view;
            desk.Stage.PrepareLanding(desk.picks);
            desk.Stage.EndReveal(desk.picks);
            foreach (var pile in piles) pile.gameObject.SetActive(false);
            destinations.Clear();
            for (int i = 0; i < rewards.Length; i++)
            {
                destinations.Add(CoinSpace(i, origins[i] + Vector2.down * 140));
                if (rewards[i].gold == 0) continue;
                PlacePile(i);
                piles[i].Land();
            }
            LootHeader();
        }

        internal float CoinRoom(Vector2 point, Vector2 half)
        {
            float room = float.PositiveInfinity;
            foreach (var c in piles)
            {
                if (!c || !c.Available) continue;
                var d = point - c.Position;
                room = Mathf.Min(room, Mathf.Max(Mathf.Abs(d.x) - half.x - 66, Mathf.Abs(d.y) - half.y - 49));
            }
            return room;
        }

        internal Vector2 CoinSpace(int index, Vector2 aim)
        {
            var d = ui.inventory;
            bool moving = index < destinations.Count;
            var area = d.floor.rect;
            Vector2 Bound(Vector2 p) => new(Mathf.Clamp(p.x, area.xMin + 69, area.xMax - 69),
                Mathf.Clamp(p.y, area.yMin + 60, area.yMax - 90));
            float Room(Vector2 point)
            {
                float space = 1000;
                foreach (var other in d.picks)
                {
                    if (!other || !other.isActiveAndEnabled || !other.icon.enabled) continue;
                    var v = point - (Vector2)d.floor.InverseTransformPoint(other.transform.position);
                    var span = other.Extent * .5f + (moving ? new Vector2(66, 49) : new Vector2(90, 75));
                    space = Mathf.Min(space, Mathf.Max(Mathf.Abs(v.x) - span.x, Mathf.Abs(v.y) - span.y));
                }
                for (int j = 0; j < destinations.Count; j++)
                {
                    if (j == index || rewards[j].gold == 0) continue;
                    var v = point - destinations[j];
                    space = Mathf.Min(space, Mathf.Max(Mathf.Abs(v.x) - 125, Mathf.Abs(v.y) - 99));
                }
                return space;
            }
            var origin = Bound(aim);
            var best = origin;
            float score = Room(best);
            if (moving)
            {
                // 재드롭은 포인터 우선, 겹칠 때만 가까운 빈자리 탐색
                for (float radius = 12; score < 6 && radius <= 240; radius += 12)
                {
                    for (int k = 0; k < 16; k++)
                    {
                        float angle = k * Mathf.PI / 8;
                        var candidate = Bound(origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                        float room = Room(candidate);
                        if (room > score) { score = room; best = candidate; }
                    }
                }
                destinations[index] = score >= 0 ? best : destinations[index];
                return destinations[index];
            }
            for (int j = 1; j <= 264 && score < 15; j++)
            {
                float angle = j * 2.39996f;
                var candidate = Bound(aim + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Mathf.Sqrt(j) * 55);
                float room = Room(candidate);
                if (room > score) { score = room; best = candidate; }
            }
            return best;
        }

        internal void AdvanceOpening(float delta)
        {
            if (!Opening) return;
            if (Root.reduceMotion || !ui.inventory.Sorting) { SkipOpening(); return; }
            openingTime += delta;
            if (openingTime >= openDuration) { SkipOpening(); return; }
            for (int i = 0; i < rewards.Length; i++)
            {
                float t = openingTime - offsets[i];
                if (t < 0 || t - delta >= 1.95f) continue;
                float gain = i == 0 ? 1 : .76f;
                if (t >= .245f && t - delta < .245f) lootAudio.Play(Root, RunLootAudio.Cue.Land, gain);
                if (t >= .40f && t - delta < .40f) lootAudio.Play(Root, RunLootAudio.Cue.Lock, gain);
                if (t >= .565f && t - delta < .565f) lootAudio.Play(Root, RunLootAudio.Cue.Open, gain);
                if (t >= 1.44f && t - delta < 1.44f) lootAudio.Play(Root, RunLootAudio.Cue.Spill, gain);
            }
            ui.inventory.Stage.RevealTime = openingTime;
        }

        void DrawOpening()
        {
            for (int i = 0; i < rewards.Length; i++)
            {
                float t = openingTime - offsets[i];
                boxes[i].Paint(view, t);
                if (piles[i].gameObject.activeSelf) piles[i].Fly(view, t);
            }
        }

        // 종료 시에는 버튼이나 전리품 판이 먼저 사라질 수 있어 입력 해제와 마지막 장면 표시를 분리한다.
        bool StopOpening()
        {
            if (!Opening) return false;
            Opening = false;
            if (coffer && coffer.skip)
            {
                coffer.skip.onClick.RemoveListener(SkipOpening);
                coffer.skip.gameObject.SetActive(false);
            }
            if (ui && Root) Root.SetTarget(null);
            foreach (var box in boxes) if (box) box.gameObject.SetActive(false);
            return true;
        }

        internal void SkipOpening()
        {
            if (!StopOpening()) return;
            foreach (var pile in piles) if (pile.gameObject.activeInHierarchy) pile.Land();
            var d = ui.inventory;
            if (d.Stage) d.Stage.EndReveal(d.picks);
            d.PresentTrayActions(false);
            if (!rareLoot || !CanAnnounce || !Root.Feedback.rare) return;
            // 건너뛰면 착지와 공개가 한 프레임에 몰린다. 첫 충격이 지난 뒤 한 번만 울린다.
            if (openingTime < openDuration)
            {
                Root.SuppressClick();
                ui.StartCoroutine(AnnounceAfterLanding(Root.reduceMotion ? .12f : .23f));
            }
            else Root.PlayContact(Root.Feedback.rare, .84f);
        }

        bool CanAnnounce => ui && ui.Loot == this && ui.inventory.Sorting && Root &&
            !Root.muted && Root.volume > 0 && !Root.HasModal && !Root.IsBlocked &&
            (!ui.Run || ui.Run.CanPlayLootCue);

        System.Collections.IEnumerator AnnounceAfterLanding(float wait)
        {
            yield return new WaitForSecondsRealtime(wait);
            if (CanAnnounce && !Root.Dragging)
                Root.PlayAccent(Root.Feedback.rare, .84f);
        }
        internal void EndOpening()
        {
            if (ui && ui.Loot == this) ui.Loot = null;
            StopOpening();
            foreach (var pile in piles) if (pile) pile.gameObject.SetActive(false);
            destinations.Clear();
            if (ui && ui.inventory && ui.inventory.Stage && ui.inventory.Stage.Loot == view)
            {
                ui.inventory.Stage.CancelReveal();
                ui.inventory.Stage.Loot = null;
            }
            view?.Dispose();
            view = null;
            if (lootStage) lootStage.gameObject.SetActive(false);
        }
    }
}
