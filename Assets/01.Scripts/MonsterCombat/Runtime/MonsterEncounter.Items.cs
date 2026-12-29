using System;
using OZGL4.BattleCore;

namespace OZGL4.Monsters
{
    // 12/18 전찬우 추가 · 아이템 상태 수신·직격·추가 피해 · AI 확인 시 사용자에게 변경 안내
    public sealed partial class MonsterEncounter
    {
        // 12/18 전찬우 수정 · 방어 전 피해 예측 · AI 확인 시 사용자에게 변경 안내
        internal int IncomingDamage => Finished ? 0 : Knights != null ? PendingDamage : battle.Incoming();
        internal MonsterCondition Condition(int slot) =>
            slot>=0 && slot<slots.Length ? battle.Conditions[slot] : null;
        internal bool Spell(int slot) => slots[slot].Source.Record.type == global::MonsterType.Magic;
        internal bool Guarded(int slot) => slots[slot].Guard > 0;

        public bool Accepts(EffectKey key) => key is EffectKey.Burn or EffectKey.Weaken;
        public bool Apply(int slot,BattleStatus status,out string result)
        {
            result = "유효한 대상이 없습니다.";
            var state=Condition(slot);
            if (state == null || Finished || slots[slot].Unit.IsDead || !Accepts(status.Key) || status.Amount<=0) return false;
            state.Apply(status);
            result = status.Key==EffectKey.Burn ? $"화상 {state.Burn}" : $"약화 {state.Weakness}";
            return true;
        }
        public void ClearStatuses()
        {
            for (int i=0;i<slots.Length;i++) battle.Conditions[i] = new MonsterCondition();
        }

        internal int DirectHit(int slot,int amount,bool magic,bool pierce,int percent,bool preview)
        {
            // 12/21 전찬우 · 아이템 직접 타격 대상 통일 · AI 검토 시 사용자에게 공유
            // if (phase!=Phase.Player || Finished || ForceEndRequested || Condition(slot)==null ||
            //     slots[slot].Unit.IsDead || (ForcedTarget>=0 && ForcedTarget!=slot)) return 0;
            if (phase!=Phase.Player || Finished || ForceEndRequested) return 0;
            if (Knights != null && !preview)
            {
                int actual=Knights.Actual(slot);
                if (actual<0) return 0;
                int power=Knights.IsSoul(actual) ? 0 : battle.HitPower(actual,amount,magic,pierce,percent,false);
                return Knights.Direct(Knights.Fight.Select(slot),power,false);
            }
            if (!battle.CanTarget(slot)) return 0;
            return preview ? Math.Clamp(battle.HitPower(slot,amount,magic,pierce,percent),0,slots[slot].Unit.CurrentHp)
                : battle.Hit(slot,amount,magic,pierce,percent);
        }

        // 12/19 전찬우 · 연속 사용 중 적 상태와 턴 종료 조건 조회 · AI 확인 시 사용자에게 변경 안내
        internal int ProjectPower(int slot, int power, bool magic, bool pierce, int percent, bool exposed) =>
            battle.HitPower(slot, power, magic, pierce, percent, exposed);

        internal int ReflectedDamage(int slot, int damage) => battle.ReflectedDamage(slot, damage);

        internal bool ForcesEndAfter(int slot, int uses)
        {
            var enemy = slots[slot];
            var data = enemy.Source.Record;
            return data.specialKey == MonsterSpecialKey.ForceEndTurn && enemy.ItemUses + uses >= data.specialValue;
        }

        internal static int ExtraPower(int amount, bool exposed) => exposed ? amount * 3 / 2 : amount;

        internal int ExtraHit(int slot,int amount, OZGL4.Monsters.Knights.Origin origin = OZGL4.Monsters.Knights.Origin.Splash)
        {
            if (Finished || Condition(slot)==null || slots[slot].Unit.IsDead || amount<=0) return 0;
            // return slots[slot].Unit.TakeDamage(Condition(slot).Exposed ? amount*3/2 : amount);
            if (Knights != null) return Knights.Extra(slot, ExtraPower(amount, Condition(slot).Exposed),origin);
            return slots[slot].Unit.TakeDamage(ExtraPower(amount, Condition(slot).Exposed));
        }
    }
}
