using System.Collections.Generic;
using System.Linq;
using Dungeon;
using OZGL4.BattleCore;
using OZGL4.Collection;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        BagInventory observedBag;
        BattleController watched;
        bool CountsForBags => Collecting && Endless && !terminal && !(arena && arena.Running) &&
            (map.Current?.Type != NodeType.Arena || CanCheckpoint);

        void ObserveBagAwards()
        {
            StopObservingAwards();
            if (!Collecting || !Endless) return;
            observedBag = Bag;
            observedBag.Expanded += ExpandedForAward;
            observedBag.ItemAdded += ItemForAward;
            observedBag.GauntletAwakened += AwakenedForAward;
            observedBag.DiscardCommitted += DiscardedForAward;
            map.NodeCompleted += RoadCompleted;
        }

        void StopObservingAwards()
        {
            if (observedBag != null)
            {
                observedBag.Expanded -= ExpandedForAward;
                observedBag.ItemAdded -= ItemForAward;
                observedBag.GauntletAwakened -= AwakenedForAward;
                observedBag.DiscardCommitted -= DiscardedForAward;
                observedBag = null;
            }
            if (map) map.NodeCompleted -= RoadCompleted;
            StopWatchingBoss();
        }

        void BagArrival(MapNode node)
        {
            if (!Collecting || !Endless || node != map.Current || node.Type == NodeType.Arena) return;
            bool delivery = node.Floor == 15 && Bag.Items.Any(item => item.DeliveryLoop == loop &&
                item.Record.category == ItemCategory.Consumable);
            collection.Arrive(loop, node.Floor, delivery);
            CheckBagAwards();
        }

        void ExpandedForAward(IReadOnlyList<Vector2Int> cells)
        {
            if (!CountsForBags || cells.Count == 0 || departure.expansionCount >= 3) return;
            departure.expansionCount++;
            collection.Progress(departure);
            CheckBagAwards();
        }

        void ClassBagForFloor(MapNode node)
        {
            if (node == null || node != map.Current || node.Floor != BagRules.ClassBagFloor ||
                !CountsForBags || !player || player.IsDead || !player.TryGetComponent(out PlayerAnimation visual)) return;
            collection.CompleteFloor(departure.runId, node.Floor, visual.Adventurer);
            CheckBagAwards();
        }

        void RoadCompleted(MapNode node)
        {
            if (node.Type is NodeType.Rest or NodeType.Shop or NodeType.Random) ClassBagForFloor(node);
            if (node.Type == NodeType.Random) RoomForBags(node, false);
        }

        void RoomForBags(MapNode node, bool rest)
        {
            if (!CountsForBags || node != map.Current || player.IsDead) return;
            string key = loop + "/" + node.Floor + "/" + node.Lane;
            if (rest)
            {
                if (departure.lastRest == key || departure.restCount >= 3) return;
                departure.lastRest = key;
                departure.restCount++;
            }
            else
            {
                if (departure.lastRoad == key || departure.roadCount >= 3) return;
                departure.lastRoad = key;
                departure.roadCount++;
            }
            collection.Progress(departure);
            CheckBagAwards();
        }

        void DiscardedForAward(int count)
        {
            if (!CountsForBags || trading || count < 10) return;
            collection.Inventory(count, false, false);
            CheckBagAwards();
        }

        void ItemForAward(BagItem item)
        {
            //  거래는 판매자 쪽 제거까지 성공한 다음에 확인한다.
            if (CountsForBags && !trading) CheckShards(item);
        }

        void CheckShards(BagItem item)
        {
            if (Gauntlet.Socket(item.Record.id) < 0 || collection.HasSkin("sun") ||
                Bag.Items.Select(i => Gauntlet.Socket(i.Record.id)).Where(i => i >= 0).Distinct().Count() != 4) return;
            collection.Inventory(0, true, false);
            CheckBagAwards();
        }

        void AwakenedForAward()
        {
            // 각성 확정 자체가 소모 직전에 서로 다른 네 조각을 가졌다는 증거다.
            if (!CountsForBags) return;
            collection.Inventory(0, true, true);
            CheckBagAwards();
        }

        void WatchBoss()
        {
            StopWatchingBoss();
            if (!CountsForBags) return;
            int id = map.Current?.Type switch
            {
                NodeType.MidBoss => BagRules.Treant,
                NodeType.FinalBoss => BagRules.Dragon,
                _ => 0
            };
            if (id == 0 || !battle.Enemies.Any(e => e.MonsterId == id)) return;
            watched = battle;
            var record = watched.BossRecord = new BossRecord(id, player.CurrentHp, player.MaxHp, battle.Turn);
            watched.TurnStarted += record.StartTurn;
            player.HpChanged += record.Health;
            player.Healed += record.Healed;
            player.Damaged += WatchGuard;
        }

        void WatchGuard(int blocked, int damage)
        {
            if (watched?.Phase == BattlePhase.EnemyTurn) watched.BossRecord.Blocked(blocked, damage);
        }

        void StopWatchingBoss()
        {
            if (watched == null) return;
            var record = watched.BossRecord;
            watched.TurnStarted -= record.StartTurn;
            if (player)
            {
                player.HpChanged -= record.Health;
                player.Healed -= record.Healed;
                player.Damaged -= WatchGuard;
            }
            watched.BossRecord = null;
            watched = null;
        }

        void RecordBagVictory(bool victory)
        {
            // 전투는 승리 시점에 저장한다. 획득 연출은 전리품 정리가 끝나면 이어진다.
            if (victory && battle.Phase == BattlePhase.Won) ClassBagForFloor(map.Current);
            if (watched == null) return;
            var report = watched.BossRecord.Finish(player.CurrentHp, watched.Turn);
            bool same = watched == battle;
            StopWatchingBoss();
            if (!victory || !same || !CountsForBags || !battle.Enemies.Any(e => e.MonsterId == report.monster && e.IsDead)) return;
            collection.Victory(departure, loop, Floor, report);
            CheckBagAwards();
        }
    }
}
