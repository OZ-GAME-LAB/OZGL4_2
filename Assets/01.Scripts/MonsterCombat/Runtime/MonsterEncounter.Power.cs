namespace OZGL4.Monsters
{
    public sealed partial class MonsterEncounter
    {
        // Read the same team modifier and individual suppression used by StrikePower.
        internal bool HasAllyPower(int slot) =>
            !Finished && slot >= 0 && slot < slots.Length && !slots[slot].Unit.IsDead &&
            battle.Power > 0 && !battle.Conditions[slot].SuppressPower;
    }
}
