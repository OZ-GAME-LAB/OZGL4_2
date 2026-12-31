namespace OZGL4.Monsters
{
    public sealed partial class MonsterEncounter
    {
        // HUD는 전투 판정에 사용한 수치와 남은 턴만 읽는다.
        internal (int power,int turns) PartyAttack => (battle.Power,battle.PowerTurns);
        internal (int amount,int turns) AdventurerExposure => (battle.Vulnerability,battle.VulnerabilityTurns);

        // 첫 타만 약해지거나 베른의 두 번째 베기가 취소될 수 있는 때에는 합계만 표시한다.
        internal bool EqualHits(int slot) =>
            battle.FirstStrikeReduction == 0 && Condition(slot).DrainReduction == 0 &&
            (slot != 0 || !Boss.Bern || battle.Hero && battle.Hero.CurrentBlock == 0);

        // Read the same team modifier and individual suppression used by StrikePower.
        internal bool HasAllyPower(int slot) =>
            !Finished && slot >= 0 && slot < slots.Length && !slots[slot].Unit.IsDead &&
            battle.Power > 0 && !battle.Conditions[slot].SuppressPower;
    }
}
