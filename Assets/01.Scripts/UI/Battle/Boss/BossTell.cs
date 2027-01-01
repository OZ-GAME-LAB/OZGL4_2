using OZGL4.Monsters;
using UnityEngine;
using static OZGL4.Monsters.BossMove;

namespace GameLab.UI
{
    // The short live label, the hover explanation and the announcement all read the same turn.
    internal readonly partial struct BossTell
    {
        internal readonly Sprite Icon;
        internal readonly string Short, Value, Title, Tip, Hint;

        BossTell(Sprite icon, string label, string value, string title, string tip, string hint)
        {
            Icon = icon;
            Short = label;
            Value = value;
            Title = title;
            Tip = tip;
            Hint = hint;
        }

        internal static bool Read(MonsterEncounter battle, BattleSymbols art, int slot, out BossTell result)
        {
            result = default;
            var turn = battle?.Boss;
            if (turn == null || battle.Finished || battle.Condition(slot)?.SkipAction == true) return false;
            var main = battle.Condition(0);
            var move = turn.Move;
            var role = turn.Role(slot);
            if (turn.Bern)
            {
                if (main.SkipAction || slot != 0 && !turn.Alive(slot)) return false;
                result = BernTell(battle, art, slot);
                return true;
            }
            bool broken = turn.Broken(main);
            bool held = turn.Covered == slot && slot > 0;
            if (slot > 0)
            {
                if (!turn.Alive(slot)) return false;
                string name = role.Name();
                string wing = !held ? "" : broken ? "\n보호가 풀려 이번 턴에 행동하지 못합니다." : "\n흑룡의 날개가 직격 피해를 절반으로 줄입니다.";
                var (symbol, caption, amount, description) = role switch
                {
                    BossAlly.Bud => (art.sword, "꽃씨", battle.PreviewDamage(slot).ToString(),
                        "꽃씨를 쏘고 트렌트의 체력을 4 회복시킵니다."),
                    BossAlly.Thorn => (art.sword, "가시", battle.PreviewDamage(slot).ToString(),
                        turn.BoundItem is { } bound ?
                        $"매 턴 가시를 쏩니다. 처치하면 {bound.Record.displayName}에 감긴 덩굴이 풀립니다." :
                        "매 턴 가시를 쏩니다. 무기는 덩굴에 묶이지 않습니다."),
                    BossAlly.Shell => (art.sword, "껍질", battle.PreviewDamage(slot).ToString(),
                        "껍질을 던집니다. 다음 내 차례에 트렌트가 보호막 4를 얻습니다."),
                    BossAlly.Ash => (art.shield, "보호막", BossTurn.Protection(role).ToString(),
                        $"다음 내 차례에 흑룡이 보호막 {BossTurn.Protection(role)}을 얻습니다. 한 턴 동안 유지됩니다."),
                    BossAlly.Flower when turn.Bloom => (art.heal, "만개", "+8", "지금 깨면 체력을 12 회복하고 트렌트에게 그로기를 3 쌓습니다. 남겨 두면 트렌트의 체력을 8 회복시키고 시듭니다."),
                    BossAlly.Flower => (art.heal, "회복", "+4", "깨면 체력을 8 회복합니다. 남겨 두면 트렌트의 체력을 4 회복시키고 꽃이 핍니다."),
                    BossAlly.Spines => (art.sword, "가시", battle.PreviewDamage(slot).ToString(), "먼저 깨면 트렌트에게 피해를 6 줍니다. 남겨 두면 가시를 쏘고 시듭니다."),
                    BossAlly.Fireball => (art.staff, "불덩이", "", "터뜨리면 양옆 불덩이에 피해를 2씩 줍니다.\n근접 공격으로 터뜨리면 모험가도 피해를 3 받습니다."),
                    BossAlly.FireEgg => (art.sword, "부화", "1턴", "내 차례가 돌아오면 불씨용이 태어납니다. 지금 알을 깨면 부화를 막습니다."),
                    BossAlly.AshEgg => (art.shield, "부화", "1턴", "내 차례가 돌아오면 잿빛용이 태어납니다. 지금 알을 깨면 부화를 막습니다."),
                    BossAlly.Ember => (art.sword, "불똥", battle.PreviewDamage(slot).ToString(), "매 턴 불똥을 한 발 쏩니다."),
                    BossAlly.Flame => (art.sword, "화염", $"+{turn.FlameBonus}", $"브레스가 세 번 적중하며 총 피해가 {turn.FlameBonus} 늘어납니다. 제단을 깨면 브레스가 한 번만 적중하고 흑룡이 피해 10을 받습니다."),
                    BossAlly.Scale => (art.shield, "방어", "", "다음 턴에 흑룡이 관통을 제외한 직격 피해를 50% 덜 받습니다. 먼저 깨면 흑룡의 방어를 막고 보호막을 14 얻습니다."),
                    _ => (art.inspect, "", "", "")
                };
                if (held && broken)
                {
                    symbol = art.inspect;
                    caption = "행동 불가";
                    amount = "";
                }
                result = new BossTell(symbol, caption, amount, name, description + wing, "");
                return true;
            }
            if (move == None) return false;
            int total = battle.PreviewDamage(0);
            string damage = total.ToString();
            int need = Mathf.Max(0, 3 - (main.Stagger - turn.StartStagger));
            string next = "", power = "", defense = "";
            if (move is Heat or Fog && !turn.Hidden && battle.Preview(0) is { } step)
            {
                // An open weak point is an opportunity now. The dragon can still
                // have another breath scheduled for its own turn.
                if (move == Heat && step.Strike)
                {
                    next = step.Actor.Released || step.Action.key == MonsterActionKey.HeavyAttack
                        ? "공중 브레스" : "공격";
                    power = damage;
                }
                else if (!step.Strike && step.Action.key == MonsterActionKey.Defend)
                {
                    next = "방어";
                    defense = $"\n{step.Action.turns}턴 동안 관통 공격을 제외한 피해를 {step.Action.value}% 덜 받습니다.";
                }
                else next = step.Strike ? $"공격 {damage}" : step.Action.key switch
                {
                    MonsterActionKey.SelfBuff => $"강화 {step.Action.value}%",
                    _ => step.Action.displayName
                };
            }
            BossTell Show(Sprite icon, string brief, string amount, string hint, string tip) =>
                new BossTell(icon, brief, amount, move.Name(), tip+defense, hint);
            result = move switch
            {
                Grove when !turn.Alive(1) && !turn.Alive(2) && !turn.Alive(3) =>
                    Show(art.inspect, "지휘 중단", "", "", "묘목이 모두 쓰러져 이번 턴에는 행동할 수 없습니다."),
                Grove => Show(art.heal, "묘목 지휘", "", "남은 묘목이 적 턴에 행동합니다.",
                    "묘목이 차례로 공격합니다. 꽃지기는 트렌트를 치유하고 껍질지기는 보호막을 줍니다. 가시묘목을 처치하면 덩굴이 풀립니다."),
                Sap when !turn.Alive(1) && !turn.Alive(2) =>
                    Show(art.inspect, "토템 파괴", "", "", "두 토템이 모두 부서졌습니다."),
                Sap => Show(art.heal, "토템", "", "토템을 깨면 힘을 빼앗습니다.",
                    "치유 토템을 깨면 체력을 회복합니다. 가시 토템을 깨면 트렌트에게 피해를 6 줍니다."),
                Roots => Show(art.sword, turn.Cut ? "주먹" : "옥죄기", damage, "서로 다른 장비 2개",
                    turn.Cut ? "뿌리가 풀려 주먹만 남았습니다." : "서로 다른 장비 두 개를 사용하면 뿌리가 풀려 주먹 공격만 남습니다."),
                Pitch => Show(art.sword, "투척", damage, "첫 타를 막아 되치기",
                    "껍질을 던진 뒤 주먹을 뻗어 가시를 쏩니다. 껍질을 전부 막으면 트렌트에게 피해 12를 돌려줍니다."),
                Slam => Show(art.sword, "내려찍기", damage, "그로기 3으로 여진 끊기",
                    broken ? "여진을 막았습니다. 첫 충격만 남았습니다." : $"그로기를 {need} 더 쌓으면 다음 턴 여진이 사라집니다. 기절시키면 두 타격이 모두 취소됩니다."),
                Quake => Show(art.staff, "여진", damage, "균열에서 여진이 일어납니다.", "지난 턴에 생긴 균열이 터집니다. 트렌트를 기절시키면 여진을 막을 수 있습니다."),
                Fog when turn.Hidden => Show(art.inspect, "행동 미공개", "", "방패로 기척 드러내기",
                    "방패로 보호막을 얻으면 행동이 드러납니다. 그 뒤 처음으로 무기를 맞히면 그로기가 2 더 쌓입니다."),
                Fog => Show(art.inspect, next, "", "", turn.Spent ? "기척을 읽고 추가 그로기를 쌓았습니다." :
                    "다음 무기로 트렌트를 직접 맞히면 그로기가 2 더 쌓입니다."),
                Bark => Show(art.shield, turn.Direct < 2 ? "송진" : "주먹", damage, "직격 2회로 송진 깨기",
                    turn.Direct >= 2 ? "갑옷이 깨져 그로기가 3 쌓였습니다." : $"직격 피해가 절반으로 줄었습니다. {2-turn.Direct}번 더 맞히면 깨집니다. 관통도 횟수에 포함됩니다."),
                Drain => Show(art.heal, "강탈", damage, "전부 막아 역류시키기",
                    "트렌트가 빼앗은 체력만큼 최대 10까지 회복합니다. 전부 막으면 피해 6을 돌려줍니다."),
                Nest when !turn.Alive(1) && !turn.Alive(2) =>
                    Show(art.inspect, "부화 차단", "", "", "두 알을 모두 깨서 새끼용이 깨어나지 않습니다."),
                Nest => Show(art.inspect, "알 품기", "", "턴이 끝나면 남은 알이 부화합니다.",
                    "알 두 개를 소환할 때 마나를 최대 2칸 빼앗습니다. 턴이 끝나면 남은 알이 부화합니다. 불씨용은 공격하고 잿빛용은 흑룡을 보호합니다."),
                Altar => Show(art.staff, turn.Alive(1) ? "강화 브레스" : "브레스", damage, "제단의 힘 빼앗기",
                    "화염 제단이 남아 있으면 브레스가 세 번 적중합니다. 화염 제단을 깨면 흑룡에게 피해 10을 주고, 비늘 제단을 깨면 보호막을 14 얻습니다."),
                Dive => Show(art.sword, "급강하", damage, "착지를 막아 꼬리 피하기",
                    "착지 공격을 전부 막으면 꼬리가 빗나갑니다. 보호막이 충분하면 예상 피해에서 꼬리 공격이 빠집니다."),
                Wing when broken => Show(art.shield, "돌풍", damage, "날개 보호 해제", turn.Alive(turn.Covered)
                    ? $"돌풍이 약해졌습니다. {turn.Role(turn.Covered).Name()}은 이번 턴에 행동할 수 없습니다."
                    : "날개의 보호가 풀려 돌풍이 약해졌습니다."),
                Wing => Show(art.shield, "돌풍", damage, "그로기 3으로 날개 열기",
                    $"날개가 관통을 제외한 직격 피해를 50% 줄입니다. 그로기를 {need} 더 쌓으면 보호가 풀리고 돌풍이 약해집니다."),
                Mirror => Show(art.shield, turn.Direct == 0 ? "거울" : turn.Direct == 1 ? "틈새" : "파편",
                    turn.Direct == 0 ? "50%" : turn.Direct == 1 ? "+4" : "", "약한 무기로 먼저 공격하세요.",
                    "흑룡이 첫 직격 피해의 절반을 반사합니다. 이번 턴에 한 번 더 맞히면 피해를 4 더 줍니다."),
                Heat => Show(art.sword, next, power, "첫 장비로 역린 노리기",
                    turn.Gear > 0 ? "이번 턴은 역린이 닫혔습니다." : "첫 장비로 흑룡을 직접 맞히면 피해 10을 더 줍니다. 다른 장비를 먼저 써도 기회가 사라집니다."),
                Rain when turn.Rain == 0 => Show(art.inspect, "불비 차단", "", "", "불덩이를 모두 터뜨려 불비가 취소됐습니다."),
                Rain => Show(art.staff, $"불비 {turn.Rain}", damage, "원거리나 마법으로 터뜨리세요.",
                    "다음 적 턴에 남은 불덩이가 차례로 날아옵니다.\n터뜨리면 양옆 불덩이에 피해를 2씩 줍니다.\n근접 공격으로 터뜨리면 모험가도 피해를 3 받습니다."),
                Eclipse => Show(art.gem, "일식", total > 1 ? $"1×{total}" : damage, "턴이 끝날 때 마나를 남겨 두세요.",
                    "광선에 맞을 때마다 피해를 1씩 받습니다.\n턴을 마칠 때 남긴 마나 한 칸당 10타를 막습니다."),
                _ => default
            };
            return result.Icon;
        }
    }
}
