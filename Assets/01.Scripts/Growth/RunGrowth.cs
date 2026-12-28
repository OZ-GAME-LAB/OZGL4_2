using System;
using System.Linq;
using System.Collections.Generic;
using Dungeon;
using GameLab.UI;
using UnityEngine;

namespace OZGL4.Growth
{
    /// <summary>
    /// 이번 판에 적용되는 영구 강화와 잠긴 아이템.
    /// 무한 모드를 시작할 때 한 번 읽어 판이 끝날 때까지 유지한다. 스토리 모드는 강화 없이 진행 상황에 맞춰 장비를 연다.
    /// 전투·전리품 코드는 이 클래스만 읽는다.
    /// </summary>
    public static class RunGrowth
    {
        /// <summary>직격 피해 증가 (%)</summary>
        public static int DamagePercent { get; private set; }

        /// <summary>그로기 누적 증가 (%)</summary>
        public static int StaggerPercent { get; private set; }

        /// <summary>전리품이 하나 더 나올 확률 (%)</summary>
        public static int LuckPercent { get; private set; }

        static readonly HashSet<int> locked = new HashSet<int>();
        static readonly HashSet<int> extra = new(), tierLocks = new();
        internal static readonly HashSet<int> Exchanges = new();
        internal static bool ItemRules {get;private set;}
        internal static string RunKey {get;private set;}
        internal static bool Owned(int id) => extra.Contains(id);
        internal static bool TierAllowed(int id) => !tierLocks.Contains(id);
        internal static void StoryWin() => locked.ExceptWith(ItemProgress.Trove);
        internal static void RefreshTiers(GrowthSave s)
        {
            foreach(int id in ItemProgress.Families)
                for(int rank=2;rank<=3;rank++)
                {
                    int key=WeaponTiers.Id(id,rank);
                    if(ItemProgress.Open(s,key))tierLocks.Remove(key);
                    else tierLocks.Add(key);
                }
        }

        // 강화와 잠금이 없는 상태로 되돌린다. 플레이 모드에 들어갈 때도 불린다
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Clear()
        {
            DamagePercent = StaggerPercent = LuckPercent = 0;
            locked.Clear();
            extra.Clear();tierLocks.Clear();Exchanges.Clear();
            ItemRules=false;RunKey=null;
        }

        /// <summary>새 판 준비: 플레이어 상태가 초기화된 직후에 부른다</summary>
        internal static void Begin(GrowthLedger ledger, GrowthCatalog catalog, PlayerStatus player)
        {
            Clear();
            var state=ledger.Items;
            RunKey=Guid.NewGuid().ToString("N");
            ItemRules=true;
            locked.UnionWith(ItemProgress.Managed);
            if (!RunMode.Endless) return;
            locked.ExceptWith(ItemProgress.Story);
            if(state!=null)
            {
                extra.UnionWith(ItemProgress.Extras.Concat(ItemProgress.Specials).Where(state.Owns));
                Exchanges.UnionWith(state.trials);
                RefreshTiers(state);
            }

            DamagePercent = ledger.SavedBonus(MemoryUpgrade.DirectDamage);
            StaggerPercent = ledger.SavedBonus(MemoryUpgrade.Stagger);
            LuckPercent = ledger.SavedBonus(MemoryUpgrade.Luck);
            if(!ledger.IsUnlocked(15001))locked.Add(15001);

            // 최대치가 늘어난 만큼 채운 상태로 시작
            player.IncreaseMaxHp(ledger.SavedBonus(MemoryUpgrade.Health));
            if (player.IncreaseMaxMp(ledger.SavedBonus(MemoryUpgrade.Mana)) > 0) player.RefillMp();
        }

        /// <summary>이번 판의 강화 효과와 잠긴 아이템을 저장용으로 꺼낸다</summary>
        internal static OZGL4.Save.GrowthSaveState CaptureRun()
        {
            var ids = new int[locked.Count];
            locked.CopyTo(ids);
            return new OZGL4.Save.GrowthSaveState { damage = DamagePercent, stagger = StaggerPercent, luck = LuckPercent, locked = ids,
                itemRules=ItemRules, runKey=RunKey, extra=extra.ToArray(), tierLocks=tierLocks.ToArray(), exchanges=Exchanges.ToArray() };
        }

        /// <summary>저장된 판을 시작할 때의 강화 효과로 되돌린다. 그 뒤에 산 강화는 다음 새 판부터 적용된다</summary>
        internal static bool ValidItems(OZGL4.Save.GrowthSaveState save) =>
            !save.itemRules || (Guid.TryParseExact(save.runKey,"N",out _) &&
                save.extra!=null && save.tierLocks!=null && save.exchanges!=null &&
                save.extra.All(ItemProgress.Separate) && save.exchanges.All(ItemProgress.Separate));

        internal static void RestoreRun(OZGL4.Save.GrowthSaveState save)
        {
            Clear();
            ItemRules=save.itemRules;RunKey=save.runKey;
            extra.UnionWith(save.extra??Array.Empty<int>());
            tierLocks.UnionWith(save.tierLocks??Array.Empty<int>());
            Exchanges.UnionWith(save.exchanges??Array.Empty<int>());
            DamagePercent = save.damage;
            StaggerPercent = save.stagger;
            LuckPercent = save.luck;
            foreach (int id in save.locked) locked.Add(WeaponTiers.UnlockId(id));
        }

        /// <summary>직격 피해에 강화 비율을 더한다. 소수점은 올림</summary>
        public static int BoostDamage(int damage)
        {
            if (damage <= 0 || DamagePercent <= 0) return damage;
            long bonus = ((long)damage * DamagePercent + 99) / 100;
            return (int)Math.Min(int.MaxValue, damage + bonus);
        }

        /// <summary>
        /// 이번 그로기 누적에 더할 정수 값. 1이 안 되는 나머지는 carry 에 모아 두었다가 다음 누적 때 쓴다.
        /// 예: +10% 로 4를 네 번 쌓으면 세 번째에 1이 더해진다.
        /// </summary>
        public static int ExtraStagger(int value, ref int carry)
        {
            if (value <= 0 || StaggerPercent <= 0) return 0;
            long total = carry + (long)value * StaggerPercent;
            carry = (int)(total % 100);
            return (int)Math.Min(1000, total / 100);
        }

        /// <summary>행운 판정: 전리품을 하나 더 줄지</summary>
        public static bool RollLuck(System.Random random) => LuckPercent > 0 && random.Next(100) < LuckPercent;

        /// <summary>이번 판의 전리품·이벤트·상점에 나올 수 있는 아이템인지</summary>
        public static bool CanAppear(int itemId) => !locked.Contains(WeaponTiers.UnlockId(itemId)) && TierAllowed(itemId);
    }

    /// <summary>상점과 전리품이 보는 해금 상태. 이번 판을 시작할 때의 상태만 알려 주고 구매는 받지 않는다</summary>
    internal sealed class RunItemFilter : IItemUnlocks
    {
        public bool IsUnlocked(int itemId) => RunGrowth.CanAppear(itemId);

        public bool TryGetPrice(int itemId, out long price)
        {
            price = 0;
            return false;
        }

        public bool TryUnlock(int itemId, long expectedRevision, out string reason)
        {
            reason = "타이틀에서 해금할 수 있어요.";
            return false;
        }
    }
}
