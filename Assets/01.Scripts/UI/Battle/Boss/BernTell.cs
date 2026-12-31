using OZGL4.Monsters;
using UnityEngine;
using static OZGL4.Monsters.BossMove;

namespace GameLab.UI
{
    internal readonly partial struct BossTell
    {
        static BossTell BernTell(MonsterEncounter battle, BattleSymbols art, int slot)
        {
            var turn = battle.Boss;
            bool Burns(int index) => turn.AfterBurn(index, battle.UnitAt(index).CurrentHp, battle.Condition(index)) == 0;
            if (Burns(0))
                return new BossTell(art.inspect, "화상", "격파", turn.Move.Name(),
                    "턴을 끝내면 베른이 쓰러지고 무기도 사라집니다.", "");
            if (slot > 0 && Burns(slot))
                return new BossTell(art.inspect, "화상", "소멸", turn.Role(slot).Name(),
                    "행동하기 전에 불타 사라집니다.", "");
            int amount = battle.PreviewDamage(slot);
            if (slot > 0)
            {
                var role = turn.Role(slot);
                bool aim = role == BossAlly.Bram && turn.Wave == 1 || role == BossAlly.LanceEcho && !turn.DelayedLance;
                bool heal = role is BossAlly.StaffEcho or BossAlly.Ine;
                string summary = role switch
                {
                    BossAlly.BladeEcho => "베른이 직격을 받을 때마다 한 번씩 벱니다. 두 번까지 기억합니다.",
                    BossAlly.GreatEcho => "베른의 베기가 막혀도 대검은 떨어집니다.",
                    BossAlly.LanceEcho => aim ? "다음 턴에 장검이 지나간 뒤 창이 날아옵니다." : "이번 턴에 장검이 지나간 뒤 창이 날아옵니다.",
                    BossAlly.StaffEcho => "대검이 떨어진 뒤 베른의 체력을 12 회복합니다.",
                    BossAlly.Ethan => "매 턴 두 번 벱니다. 첫 베기를 막아도 두 번째 칼이 들어옵니다.",
                    BossAlly.Roth => turn.Intercepts ? "베른을 겨눈 첫 직격을 대신 맞습니다. 살아 있으면 창으로 찌릅니다." :
                        "방패를 내렸습니다. 쓰러뜨리면 창도 멈춥니다.",
                    BossAlly.Bram => aim ? "다음 내 차례를 끝내면 떨어집니다. 그 전에 대검을 깨면 피해를 막습니다." : "이번 턴에 떨어집니다. 대검을 깨뜨려 막으세요.",
                    BossAlly.Ine => "무기들의 공격이 끝나면 베른의 체력을 10 회복합니다.",
                    _ => ""
                };
                if (role.IsEcho()) summary += "\n직접 한 번 맞히면 사라집니다.";
                string label = heal ? "회복" : aim ? "조준" : role == BossAlly.Roth && turn.Intercepts ? "호위" : "공격";
                string value = aim ? "다음 턴" : amount.ToString();
                if (heal)
                {
                    var knight = battle.UnitAt(0);
                    int after = turn.AfterBurn(0, knight.CurrentHp, battle.Condition(0));
                    int gain = Mathf.Min(knight.MaxHp - after, role == BossAlly.Ine ? 10 : 12);
                    value = gain == 0 ? "0" : $"+{gain}";
                }
                return new BossTell(heal ? art.heal : aim ? art.inspect : art.sword, label, value, role.Name(), summary, "");
            }
            if (turn.Move == Rally)
                return new BossTell(art.inspect, "집결", $"{turn.Wave}/2", Rally.Name(),
                    "네 무기가 최대 두 턴 동안 대신 싸웁니다.\n베른을 기절시키거나 쓰러뜨리면 무기들도 멈춥니다.", "");
            string hint = turn.Arm switch
            {
                BernArm.Lance => "베른을 두 번 직접 맞히면 돌진 대신 짧게 찌릅니다.",
                BernArm.Greatsword => "이번 턴에 그로기를 3 쌓거나 베른이 취약하면 충격파만 남습니다.",
                BernArm.Staff => "마나를 모두 쓰면 혼불이 붙습니다.",
                _ => "첫 베기를 전부 막으면 두 번째 베기가 멈춥니다."
            };
            string detail = turn.Move switch
            {
                Falling => "대검을 직접 치면 베기 뒤에 떨어질 대검을 없앱니다.",
                Memory => "장검이 베른이 맞은 횟수만큼 벱니다. 장검을 직접 치면 멈춥니다.",
                Watch => "창을 직접 쳐서 다음 턴의 투창을 끊을 수 있습니다.",
                Prayer => "지팡이를 직접 치면 베른의 회복을 막습니다.",
                Draw => "첫 장비로 베른을 직접 맞혀야 방패 밀치기를 막습니다.",
                Overlap => "서로 다른 장비 두 개를 쓰면 뒤따르는 검기가 사라집니다.",
                Muster => "마나가 두 칸 이상이면 대검이 떨어집니다. 한 칸만 남기세요.",
                Brand => "마지막 장비로 베른을 직접 때리지 않으면 낙인이 터집니다.",
                _ when turn.DelayedLance && turn.Alive(1) => "베기가 끝나면 창이 날아옵니다.",
                _ => ""
            };
            Sprite icon = turn.Arm == BernArm.Staff ? art.staff : art.sword;
            string weapon = turn.Arm == BernArm.Lance ? "창방패" : turn.Arm.Name();
            return new BossTell(icon, weapon, amount.ToString(), turn.Move.Name(),
                detail.Length > 0 ? $"{hint}\n{detail}" : hint, "");
        }
    }
}
