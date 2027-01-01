using OZGL4.Monsters;
using Move = OZGL4.Monsters.EncounterSet.Move;
using Step = OZGL4.Monsters.MonsterActionResolver.Step;

namespace GameLab.UI
{
    // 고정된 순번이 없는 돌팔매와 회복 대기에도 명패와 설명이 같은 예고를 쓴다.
    internal readonly struct FishmanTell
    {
        internal readonly BattleMark Mark;
        internal readonly string Caption, Amount, Timing, Title, Tip;

        FishmanTell(BattleMark mark, string caption, string amount, string tip,
            string title = null, string timing = "이번턴")
        {
            Mark = mark;
            Caption = caption;
            Amount = amount;
            Timing = timing;
            Title = title ?? caption;
            Tip = tip;
        }

        internal static FishmanTell Read(MonsterEncounter fight, int slot, Step step, bool stopped,
            BattleIntentView details)
        {
            if (fight?.Fish is not { } fish || fight.Finished || fight.IntentHidden ||
                fight.UnitAt(slot) == null) return default;
            var move = fish.Planned(slot);
            string next = fish.WillPrepare(slot) && !fight.Condition(slot).SealBuff
                ? fish.Stone(slot) ? "\n자기 차례가 끝날 때 회피를 준비합니다." : "\n두 번 찌르고 돌아와 방패 반격을 준비합니다."
                : "";
            if (stopped)
                return move == Move.Spear
                    ? new(BattleMark.Stop, "투창 차단", "", "직접 공격으로 이번 턴의 투창을 막았습니다.", timing: "")
                    : default;

            switch (move)
            {
                case Move.Stone:
                    if (!fish.Supporting(slot))
                    {
                        int damage = fight.PreviewDamage(slot);
                        return new(BattleMark.Stone, "돌팔매", damage.ToString(),
                            $"혼자 남아 자기 차례에 돌을 한 발 던집니다. 피해 {damage}." +
                            (fish.CanDodge(slot) ? "\n근접 공격을 피하면 별도로 반격합니다." : next));
                    }
                    int power = fish.StoneHit(slot);
                    if (fish.Elite(slot))
                    {
                        var tip = $"다른 멀록이 공격할 때마다 돌을 한 발 던집니다.\n" +
                            (fish.CanDodge(slot) ? "근접을 피하면 물러나는 모험가에게 한 발만 던집니다."
                             : next.Length > 0 ? next.TrimStart('\n') : "두 턴마다 회피를 한 번 준비합니다.");
                        return new(BattleMark.Stone, "돌팔매", power.ToString(), tip, timing: "지원");
                    }
                    return new(BattleMark.Stone, "돌팔매", power.ToString(),
                        $"다른 멀록이 공격할 때마다 돌을 한 발 던집니다.\n한 발당 피해 {power}. 이 멀록을 기절시키면 멈춥니다.",
                        timing: "지원");
                case Move.Spike:
                    if (fish.Elite(slot))
                        return new(BattleMark.Taunt, "가시 도발", "",
                            $"다음 턴에는 이 적만 공격할 수 있습니다.\n직격을 버티면 두 번까지 반격합니다. 가시 피해 {fish.SpikePower(slot)}.");
                    return new(BattleMark.Taunt, "가시 도발", "",
                        $"다음 턴에는 이 적만 공격할 수 있습니다.\n첫 직격을 버티면 한 번만 반격합니다. 가시 피해 {fish.SpikePower(slot)}.");
                case Move.Heal6:
                    if (step == null)
                        return fish.WaitingForAlly(slot)
                            ? new(BattleMark.Heal, "회복 대기", "", "턴 시작 때 다친 동료가 없어 이번 턴은 쉽니다.\n자신은 회복하지 않습니다.")
                            : new(BattleMark.Stop, "회복 취소", "", "동료가 쓰러졌거나 체력이 가득 찼습니다.\n이번 턴에는 다른 동료를 고르지 않습니다.");
                    if (step.Target >= 0 && details && details.Recipient(step.Target) is { } ally)
                    {
                        int gain = System.Math.Min(step.Action.value, ally.MaxHp - ally.Hp);
                        return new(BattleMark.Heal, "회복", "+" + gain,
                            $"{ally.Name}의 체력을 {gain} 회복합니다.\n턴 시작 때 체력을 가장 많이 잃은 동료를 골랐습니다.",
                            "동료 회복");
                    }
                    return default;
            }

            if (step?.Strike != true) return default;
            int total = fight.PreviewDamage(slot);
            string value = total.ToString();
            if (move == Move.Spear)
                return fish.CancelOnAttack(slot)
                    ? new(BattleMark.Spear, "투창 대기", value,
                        $"아무 적이나 한 번 직접 공격하면 투창을 끊습니다.\n그대로 두면 창을 던집니다. 예상 피해 {total}.")
                    : new(BattleMark.Spear, "투창 확정", value,
                        $"혼자 턴을 시작해 맞아도 창을 던집니다.\n기절시키면 막을 수 있습니다. 예상 피해 {total}.");

            string follow = fish.WithSupport ? "\n공격할 때마다 돌팔매 멀록이 돌을 한 발 던집니다." : "";
            if (move == Move.Hit && fish.Puffer(slot))
                return new(BattleMark.Heavy, "박치기", value,
                    $"몸을 부풀려 들이받습니다. 피해 {total}." + follow, "몸통박치기");
            if (move == Move.Double)
            {
                int strength = MonsterActionResolver.StrikePower(step, fight.Condition(slot), default);
                bool pair = strength > 0 && total == 2 * strength;
                return new(BattleMark.Spear, "찌르기", pair ? strength + "×2" : "총 " + value,
                    (pair ? $"창으로 두 번 찌릅니다. 한 번에 피해 {strength}, 총 피해 {total}."
                        : $"남은 찌르기의 예상 피해는 총 {total}입니다.") + follow + next, "연속 찌르기");
            }
            if (move == Move.Hit)
                return new(BattleMark.Spear, "찌르기", value, $"창으로 한 번 찌릅니다. 피해 {total}." + follow, "창 찌르기");
            return default;
        }
    }
}
