using System;
using System.Collections.Generic;
using Dungeon;
using GameLab.UI;
using UnityEngine;

namespace OZGL4.Growth
{
    /// <summary>
    /// 이번 판에 적용되는 영구 강화와 잠긴 아이템.
    /// 무한 모드를 시작할 때 한 번 읽어 판이 끝날 때까지 유지한다. 스토리 모드에서는 모두 0이고 잠긴 아이템도 없다.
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

        // 강화와 잠금이 없는 상태로 되돌린다. 플레이 모드에 들어갈 때도 불린다
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Clear()
        {
            DamagePercent = StaggerPercent = LuckPercent = 0;
            locked.Clear();
        }

        /// <summary>새 판 준비: 플레이어 상태가 초기화된 직후에 부른다</summary>
        internal static void Begin(GrowthLedger ledger, GrowthCatalog catalog, PlayerStatus player)
        {
            Clear();
            if (!RunMode.Endless) return;

            DamagePercent = ledger.SavedBonus(MemoryUpgrade.DirectDamage);
            StaggerPercent = ledger.SavedBonus(MemoryUpgrade.Stagger);
            LuckPercent = ledger.SavedBonus(MemoryUpgrade.Luck);
            foreach (GrowthCatalog.Unlock item in catalog.unlocks)
                if (!ledger.IsUnlocked(item.itemId)) locked.Add(item.itemId);

            // 최대치가 늘어난 만큼 채운 상태로 시작
            player.IncreaseMaxHp(ledger.SavedBonus(MemoryUpgrade.Health));
            if (player.IncreaseMaxMp(ledger.SavedBonus(MemoryUpgrade.Mana)) > 0) player.RefillMp();
        }

        /// <summary>이번 판의 강화 효과와 잠긴 아이템을 저장용으로 꺼낸다</summary>
        internal static OZGL4.Save.GrowthSaveState CaptureRun()
        {
            var ids = new int[locked.Count];
            locked.CopyTo(ids);
            return new OZGL4.Save.GrowthSaveState { damage = DamagePercent, stagger = StaggerPercent, luck = LuckPercent, locked = ids };
        }

        /// <summary>저장된 판을 시작할 때의 강화 효과로 되돌린다. 그 뒤에 산 강화는 다음 새 판부터 적용된다</summary>
        internal static void RestoreRun(OZGL4.Save.GrowthSaveState save)
        {
            Clear();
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
        public static bool CanAppear(int itemId) => !locked.Contains(WeaponTiers.UnlockId(itemId));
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