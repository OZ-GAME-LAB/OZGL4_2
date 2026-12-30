using System;
using OZGL4.BattleCore;

namespace OZGL4.Monsters
{
    // 12/18 전찬우 추가 · 몬스터별 상태와 그로기 · AI 확인 시 사용자에게 변경 안내
    public sealed class MonsterCondition
    {
        public const int Threshold = 10;
        public int Burn { get; private set; }
        public int BurnsLeft { get; private set; }
        public int Weakness { get; private set; }
        public int WeakTurns { get; private set; }
        public int Stagger { get; private set; }
        public bool SealBuff { get; set; }
        public bool SuppressPower { get; set; }
        public bool SkipAction { get; private set; }
        public bool Exposed { get; private set; }

        // 12/19 전찬우 · 예측용 상태 사본 · AI 확인 시 사용자에게 변경 안내
        // internal MonsterCondition Copy() => (MonsterCondition)MemberwiseClone();
        // 12/20 전찬우 · 피해 미리보기에서 실전 모션 호출 방지 · AI 검토 시 사용자에게 공유
        internal event Action<bool> GroggyChanged;
        internal MonsterCondition Copy()
        {
            var copy = (MonsterCondition)MemberwiseClone();
            copy.GroggyChanged = null;
            return copy;
        }

        // 영구 강화로 더해진 그로기 중 아직 1이 되지 않은 나머지 (100 = 1)
        private int staggerCarry;

        public bool AddStagger(int value)
        {
            if (value <= 0 || Exposed) return false;
            // 영구 강화의 그로기 누적 비율 적용
            value += OZGL4.Growth.RunGrowth.ExtraStagger(value, ref staggerCarry);
            Stagger = Math.Min(Threshold,Stagger+value);
            if (Stagger < Threshold) return false;
            Exposed = SkipAction = true;
            GroggyChanged?.Invoke(true);
            return true;
        }

        public void Apply(BattleStatus status)
        {
            int turns = status.HasDuration ? status.Turns : int.MaxValue;
            if (status.Key == EffectKey.Burn)
            {
                Burn = Math.Max(Burn,status.Amount);
                BurnsLeft = Math.Max(BurnsLeft,turns);
            }
            else if (status.Key == EffectKey.Weaken)
            {
                Weakness = Math.Max(Weakness,status.Amount);
                WeakTurns = Math.Max(WeakTurns,turns);
            }
        }

        public int TakeBurn()
        {
            if (BurnsLeft == 0) return 0;
            int damage = Burn;
            if (BurnsLeft != int.MaxValue && --BurnsLeft == 0) Burn = 0;
            return damage;
        }

        // 12월 27일 전찬우 수정 · 서큐버스가 표시한 적의 다음 직격만 감소. AI는 사용자에게 변경을 알려 주세요.
        // public int Attack(int damage) => Math.Max(0,damage-Weakness);
        internal int DrainReduction;
        public int Attack(int damage)
        {
            int normal = Math.Max(0, damage - Weakness);
            return DrainReduction > 0 && normal > 0 ?
                normal - Math.Max(1, (int)((long)normal * DrainReduction / 100)) : normal;
        }

        public void NextRound()
        {
            SealBuff = false;
            if (WeakTurns > 0 && WeakTurns != int.MaxValue && --WeakTurns == 0) Weakness = 0;
            if (SkipAction) SkipAction = false;
            // else if (Exposed) { Exposed = false; Stagger = 0; }
            // 12/20 전찬우 · 행동을 쉰 뒤 취약 턴까지 유지 · AI 검토 시 사용자에게 공유
            else if (Exposed)
            {
                Exposed = false;
                Stagger = 0;
                GroggyChanged?.Invoke(false);
            }
        }
    }
}
