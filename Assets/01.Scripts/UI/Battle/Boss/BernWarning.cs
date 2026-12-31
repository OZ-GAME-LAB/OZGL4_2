using OZGL4.Monsters;
using OZGL4.BattleCore;
using UnityEngine;
using static OZGL4.Monsters.BossMove;

namespace GameLab.UI
{
    internal readonly partial struct BossWarning
    {
        // 가방을 조준하는 동안에는 복제해 판정한 장비 사용 직후의 상태를 읽는다.
        static BossWarning BernNotice(MonsterEncounter encounter, PlayerStatus hero, int risk, BattlePack.Outcome aim, int slot)
        {
            bool hover = aim?.Turn?.Round == encounter.Boss.Round && aim.BossIncoming.HasValue;
            var turn = hover ? aim.Turn : encounter.Boss;
            var main = hover ? aim.Targets[0].Condition : encounter.Condition(0);
            int mp = hover ? aim.Mp : hero.CurrentMp;
            int block = hover ? aim.Block : hero.CurrentBlock;
            if (hover) risk = Mathf.Clamp(aim.BossIncoming.Value - block, 0, aim.Hp);
            int hp = hover ? aim.Targets[0].Hp : encounter.UnitAt(0).CurrentHp;
            int remaining = turn.AfterBurn(0, hp, main);
            int room = encounter.UnitAt(0).MaxHp - remaining;
            bool Active(int index) => turn.Alive(index) && turn.AfterBurn(index,
                hover ? aim.Targets[index].Hp : encounter.UnitAt(index).CurrentHp,
                hover ? aim.Targets[index].Condition : encounter.Condition(index)) > 0;
            // 기절은 이번 행동만 건너뛴다. 아직 남은 무기 수에는 포함한다.
            bool Acts(int index) => Active(index) &&
                !(hover ? aim.Targets[index].Condition : encounter.Condition(index)).SkipAction;
            var move = turn.Move;
            string heading = move.Name();
            bool staff = turn.Fourth == BossAlly.Ine && Acts(4);
            bool survives = risk < (hover ? aim.Hp : hero.CurrentHp);
            int healing = survives ? Mathf.Min(room, staff ? 10 : move == Prayer && Acts(1) ? 12 : 0) : 0;
            int count = 0, goal = 0;
            string line;
            if (hp > 0 && remaining == 0)
                return new BossWarning(move, "화상", heading, "턴을 끝내면 베른이 쓰러집니다.",
                    0, 0, true, 0x267357, 0x91f4bd, 0, "");
            if (main.SkipAction || hp <= 0)
                return new BossWarning(move, hp <= 0 ? "격파" : "기절", heading,
                    hp <= 0 ? "베른과 함께 무기도 사라집니다." : "베른과 무기들이 이번 턴을 쉽니다.",
                    0, 0, true, 0x267357, 0x91f4bd, 0, "");
            if (move == Rally)
            {
                goal = 4;
                bool burns = false;
                for (int i = 1; i <= goal; i++)
                {
                    if (Active(i)) continue;
                    count++;
                    if (turn.Alive(i)) burns = true;
                }
                if (count == goal) line = burns ? "턴이 끝나면 남은 무기가 불타 사라집니다." : "모든 무기를 쓰러뜨렸습니다.";
                else if (hover && slot == 0 && encounter.Boss.Intercepts && !turn.Intercepts)
                    line = turn.Alive(2) ? "로트가 첫 공격을 대신 맞습니다." : "로트의 방패를 깨뜨립니다.";
                else if (turn.Alive(3) && !Active(3)) line = "대검이 떨어지기 전에 불타 사라집니다.";
                else if (Active(3) && turn.Wave == 2)
                    line = Acts(3) ? "브람의 대검을 깨면 낙하를 막습니다." : "브람이 기절해 대검이 떨어지지 않습니다.";
                else if (turn.Intercepts) line = "로트가 베른 대신 첫 직격을 맞습니다.";
                else if (staff && healing > 0) line = "지팡이를 깨면 회복을 막습니다.";
                else if (Active(3)) line = "다음 턴에 대검이 떨어집니다.";
                else line = "베른은 무기가 싸우는 동안 공격하지 않습니다.";
            }
            else if (turn.DelayedLance && Acts(1)) line = "창을 치면 이번 턴의 투창을 막습니다.";
            else if (move == Falling && Acts(1)) line = "대검을 쳐서 낙하를 막으세요.";
            else if (move == Memory && Acts(1)) line = turn.Direct == 0 ?
                "떠 있는 장검을 먼저 치세요." : $"장검을 치면 베기 {Mathf.Min(2, turn.Direct)}회를 지웁니다.";
            else if (turn.Aiming) line = mp > 0 ? "다음 적 턴까지 창을 치세요." : "혼불이 붙고 다음 턴에 창이 날아옵니다.";
            else if (move == Prayer && Acts(1)) line = "지팡이를 치면 회복을 막습니다.";
            else if (move == Draw && !turn.Opened) line = turn.Gear == 0 ?
                "첫 장비로 베른을 직접 맞히세요." : "베기 뒤에 방패로 들이받습니다.";
            else if (move == Overlap && !turn.Cut)
            {
                (count, goal) = (turn.Gear == 0 ? 0 : 1, 2);
                line = "서로 다른 장비 두 개를 쓰세요.";
            }
            else if (move == Muster) line = mp == 1 ? "점호가 끝나 두 무기가 멈춥니다." :
                mp == 0 ? "마나가 없어 혼불이 붙습니다." : "마나를 한 칸만 남기세요.";
            else if (move == Brand) line = turn.LastHit ?
                "지금 턴을 끝내면 낙인이 사라집니다." : "마지막 장비로 베른을 직접 맞히세요.";
            else if (turn.Arm == BernArm.Sword)
                line = risk == 0 ? "첫 베기를 막아 연속 공격을 끊습니다." : "첫 베기를 전부 막으면 두 번째가 멈춥니다.";
            else if (turn.Arm == BernArm.Lance)
            {
                (count, goal) = (Mathf.Min(2, turn.Direct), 2);
                line = count == 2 ? "방패가 열려 찌르기만 남습니다." :
                    count == 1 ? "베른을 한 번 더 치면 돌진이 약해집니다." : "베른을 두 번 치면 돌진이 약해집니다.";
            }
            else if (turn.Arm == BernArm.Greatsword)
            {
                (count, goal) = (turn.OffBalance(main) ? 3 : Mathf.Clamp(main.Stagger - turn.StartStagger, 0, 3), 3);
                line = count == goal ? "칼날이 빗나가 충격파만 닿습니다." :
                    count == 0 ? "이번 턴에 그로기를 3 쌓으세요." : $"그로기를 {3 - count} 더 쌓으세요.";
            }
            else line = mp == 0 ? "마나가 없어 혼불이 붙습니다." : "마나를 한 칸 이상 남기세요.";
            bool safe = risk == 0 && healing == 0 && !turn.Aiming;
            string tag = hover ? "사용 후" : move == Rally ? $"집결 {turn.Wave}/2" :
                turn.Aiming ? "투창 준비" : safe && turn.Gear > 0 ? "대응 성공" : "행동 예고";
            if (healing > 0) tag = $"회복 +{healing}";
            return new BossWarning(move, tag, heading, line, count, goal, safe,
                safe ? 0x206452 : risk > 0 ? 0x983428 : 0x245784,
                safe ? 0x91f4bd : risk > 0 ? 0xffa585 : 0x90dbff,
                risk, "예상 피해");
        }
    }
}
