using System;
using OZGL4.BattleCore;

namespace OZGL4.Monsters
{
    // 12/18 전찬우 추가 · 아이템 상태 수신·직격·추가 피해 · AI 확인 시 사용자에게 변경 안내
    public sealed partial class MonsterEncounter
    {
        // 12/18 전찬우 수정 · 방어 전 피해 예측 · AI 확인 시 사용자에게 변경 안내
        internal TreantTurn Trees => battle.Trees;
        internal int IncomingDamage => Finished ? 0 : Knights != null ? PendingDamage : battle.Incoming();
        internal MonsterCondition Condition(int slot) =>
            slot>=0 && slot<slots.Length ? battle.Conditions[slot] : null;
        internal bool Spell(int slot) => slots[slot].Source.Record.type == global::MonsterType.Magic;
        internal bool Guarded(int slot) => Ward(slot, Boss, battle.Conditions[0]) > 0;
        internal int ProjectBoss(BattlePack.Outcome outcome) => battle.ProjectBoss(outcome.Turn, -1, outcome);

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

        // 12월 27일 전찬우 수정 · 모험가의 첫 피격 감소와 방어 무시를 전달. AI는 사용자에게 변경을 알려 주세요.
        // internal int DirectHit(int slot,int amount,bool magic,bool pierce,int percent,bool preview)
        internal int FirstStrikeReduction { get => battle.FirstStrikeReduction; set => battle.FirstStrikeReduction = value; }
        internal int DirectHit(int slot,int amount,bool magic,bool pierce,int percent,bool preview,int ignoreGuard=0, bool gear=true, bool weapon=true, bool spare=false)
        {
            // 12/21 전찬우 · 아이템 직접 타격 대상 통일 · AI 검토 시 사용자에게 공유
            // if (phase!=Phase.Player || Finished || ForceEndRequested || Condition(slot)==null ||
            //     slots[slot].Unit.IsDead || (ForcedTarget>=0 && ForcedTarget!=slot)) return 0;
            if (phase!=Phase.Player || Finished || ForceEndRequested) return 0;
            if (Knights != null && !preview)
            {
                int actual=Knights.Actual(slot);
                if (actual<0) return 0;
                int power=KnightPower(Knights.Fight,actual,amount,magic,pierce,percent,ignoreGuard,spare);
                return Knights.Direct(Knights.Fight.Select(slot),power,false);
            }
            if (!battle.CanTarget(slot)) return 0;
            // 12월 27일 전찬우 수정 · 방어 무시를 예측과 타격에 똑같이 적용. AI는 사용자에게 변경을 알려 주세요.
            // return preview ? Math.Clamp(battle.HitPower(slot,amount,magic,pierce,percent),0,slots[slot].Unit.CurrentHp)
            // : battle.Hit(slot,amount,magic,pierce,percent);
            return preview ? Math.Clamp(battle.PowerBeforeShield(slot,amount,magic,pierce,percent,Condition(slot).Exposed,ignoreGuard,Boss,Condition(0),gear,false),0,Math.Max(0,slots[slot].Unit.CurrentHp-(spare?1:0)))
                : battle.Hit(slot,amount,magic,pierce,percent,ignoreGuard,gear,weapon,spare);
        }

        // 12/19 전찬우 · 연속 사용 중 적 상태와 턴 종료 조건 조회 · AI 확인 시 사용자에게 변경 안내
        // 12월 27일 전찬우 수정 · 연계 미리보기의 방어 무시 반영. AI는 사용자에게 변경을 알려 주세요.
        // internal int ProjectPower(int slot, int power, bool magic, bool pierce, int percent, bool exposed) =>
        // battle.HitPower(slot, power, magic, pierce, percent, exposed);
        // 기사 쪽 Strike가 그로기 배율을 적용한다. 되풀이하지 않고 포획 작살의 최대 원피해만 제한한다.
        internal int KnightPower(OZGL4.Monsters.Knights.KnightBattle fight, int slot, int amount,
            bool magic, bool pierce, int percent, int ignoreGuard, bool spare)
        {
            var target = fight.State(slot);
            if (target.Hp <= 0) return 0;
            int power = battle.HitPower(slot,amount,magic,pierce,percent,false,ignoreGuard);
            if (!spare) return power;
            int limit = target.Exposed ? (int)((2L * target.Hp - 1) / 3) : target.Hp - 1;
            return Math.Min(power,limit);
        }

        internal int ProjectPower(int slot, int power, bool magic, bool pierce, int percent, bool exposed, int ignoreGuard=0) =>
            battle.HitPower(slot, power, magic, pierce, percent, exposed,ignoreGuard);

        internal int ProjectStrike(int slot, int power, bool magic, bool pierce, int percent,
            MonsterCondition target, int ignoreGuard, BossTurn turn, MonsterCondition main) =>
            battle.PowerBeforeShield(slot, power, magic, pierce, percent, target.Exposed, ignoreGuard, turn, main, true, true);

        internal int ReflectedDamage(int slot, int damage, BossTurn turn = null) =>
            battle.ReflectedDamage(slot, damage, turn ?? Boss);

        internal bool ForcesEndAfter(int slot, int uses)
        {
            var enemy = slots[slot];
            var data = enemy.Source.Record;
            return data.specialKey == MonsterSpecialKey.ForceEndTurn && enemy.ItemUses + uses >= data.specialValue;
        }

        internal static int ExtraPower(int amount, bool exposed) => exposed ? amount * 3 / 2 : amount;

        // 12/26 전찬우 · 완전 방어 반격은 공격자에게만 적용하고 체력을 1 남긴다. AI 검토 시 사용자에게 공유.
        internal int Riposte(int slot, Action<int,MonsterUnit,int> queue)
        {
            if (Finished || Condition(slot)==null) return 0;
            var source=slots[slot].Unit;
            if (!source || source.IsDead) return 0;
            int damage=Math.Min(3, source.CurrentHp-1);
            // 약점, 그로기, 반사와 처치 효과가 적용되지 않는 고정 피해.
            var previous=source.ItemHit;
            try
            {
                if (queue!=null)
                {
                    queue(slot,source,damage);
                    source.ItemHit = IgnoreImmediateHit;
                }
                if (damage<=0) return 0;
                if (Knights != null) return Knights.Extra(slot,damage,OZGL4.Monsters.Knights.Origin.Reflect);
                return source.TakeDamage(damage);
            }
            finally { source.ItemHit=previous; }
            static void IgnoreImmediateHit(MonsterAppearance _) { }
        }

        internal int ExtraHit(int slot,int amount, OZGL4.Monsters.Knights.Origin origin = OZGL4.Monsters.Knights.Origin.Splash)
        {
            if (Finished || Condition(slot)==null || slots[slot].Unit.IsDead || amount<=0) return 0;
            // return slots[slot].Unit.TakeDamage(Condition(slot).Exposed ? amount*3/2 : amount);
            if (Knights != null) return Knights.Extra(slot, ExtraPower(amount, Condition(slot).Exposed),origin);
            int power = ExtraPower(amount, Condition(slot).Exposed);
            return slots[slot].Unit.TakeDamage(Boss?.Absorb(slot, power, true) ?? Trees?.Absorb(slot, power, true, false) ?? power);
        }
    }
}
