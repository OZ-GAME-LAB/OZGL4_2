using OZGL4.Monsters;
using static OZGL4.Monsters.TreantRole;

namespace GameLab.UI
{
    internal sealed partial class BattleGuide
    {
        internal void ShowCover(int index, int points)
        {
            if ((uint)index >= (uint)plates.Length) return;
            if (details) details.ShowCover(index, points);
            else if (source?.ItemTarget.Trees?.Role(battle.Enemies[index].Slot) != TreantRole.Ward)
                plates[index].ShowBarrier(points);
        }
    }

    internal readonly struct TreantTell
    {
        internal readonly string Intent, Tip, Mark;
        internal TreantTell(string intent, string tip, string mark = null)
        {
            Intent = intent;
            Tip = tip;
            Mark = mark;
        }

        static TreantTell Vine(TreantTurn state, int slot)
        {
            if (state.Interrupted(slot))
                return new("공격 차단", "뿌리가 끊겨 이번 턴에는 공격하지 못합니다.", "뿌리 끊김");
            bool heavy = state.Burrowing(slot);
            string who = state.Role(slot) == Hook ? "가시 덩굴목" : "덩굴목";
            string action = heavy ? "뿌리 솟기" : "뿌리 찌르기";
            string stop = heavy ? "\n체력까지 깎으면 뿌리 공격도 끊깁니다." : "";
            static string Mark(BagItem item, string verb) =>
                (item.Record.displayName.Length <= 7 ? item.Record.displayName : "아이템") + " " + verb;
            if (state.Held(slot) is { } held)
                return new(action, $"{held.Record.displayName} 속박 중. {who}을 치면 돌려받습니다.{stop}", Mark(held, "속박"));
            if (state.Waiting(slot))
                return new(action, $"뿌리가 자랐습니다. 다른 적을 먼저 치면 아이템을 뺏깁니다.\n{who}을 먼저 치세요. 체력을 깎으면 공격도 멈춥니다.", Mark(state.Watched, "노림"));
            if (heavy)
                return new(action, $"뿌리를 땅에 박아 발밑을 찌릅니다.\n지금 {who}의 체력을 깎으면 멈춥니다.", "직격으로 차단");
            return state.Round is 1 or 3
                ? new(action, state.HasAlly(slot) ? "뿌리가 자란 뒤 동료를 먼저 치면 물건을 잡습니다.\n무기는 잡지 않습니다." :
                    "다음 턴에 굵은 뿌리가 솟습니다.\n혼자일 때는 아이템을 잡지 않습니다.")
                : new(action, "땅속으로 뿌리를 뻗어 발밑을 찌릅니다.");
        }

        internal static TreantTell Read(TreantTurn state, int slot)
        {
            if (state == null) return default;
            if (TreantTurn.Binds(state.Role(slot))) return Vine(state, slot);
            int bark = state.Bark(slot);
            return state.Role(slot) switch
            {
                Knuckle when state.Broken(slot) => new("주먹질", "옹이가 부러져 더는 강해지지 않습니다.", "옹이 파손"),
                Knuckle when state.Round == 1 => new("주먹질", "다음 턴에 오른손이 커집니다.\n커진 주먹을 전부 막으면 옹이가 부러집니다."),
                Knuckle => new("옹이 강타", "강타를 전부 막으면 옹이목이 체력을 12 잃습니다.\n옹이가 깨져 다음 턴부터 공격력이 3으로 줄어듭니다.", "완전 방어로 파손"),
                Ward when !state.HasNeighbour(slot) => new("밀치기", "옆에 지킬 동료가 없어 직접 공격합니다."),
                Ward when bark > 0 => new("밀치기", $"양옆 동료가 직접 맞는 피해를 합쳐서 {bark}까지 막습니다.\n수호목을 직접 공격하면 뿌리를 피할 수 있습니다.", $"보호막 {bark}"),
                Ward when state.SealedCover(slot) => new("방벽 차단", "가면이 이번 방벽을 막습니다.\n수호목은 공격도 보호막 회복도 하지 못합니다.", "보호막 0"),
                Ward => new("뿌리 방벽", $"이번에는 공격을 쉬고 보호막을 {TreantTurn.CoverLimit} 회복합니다.\n동료가 공격받을 때마다 뿌리를 솟게 해 막습니다.", "보호막 0"),
                Sap when state.Spilt(slot) => new("회복 취소", "수액을 쏟아 이번 턴에는 행동하지 않습니다.", "수액을 쏟음"),
                Sap when state.Healing(slot) && state.Recipient() < 0 => new("회복 대기", "다친 나무가 생기면 체력을 9까지 회복합니다.\n꽃등목이 직접 피해를 받으면 회복이 취소됩니다."),
                Sap when state.Healing(slot) => new("수액 회복", "체력을 가장 많이 잃은 나무를 9까지 회복합니다.\n꽃등목이 직접 피해를 받으면 회복이 취소됩니다.", "직격으로 차단"),
                Sap when state.Round < 5 => new("씨앗 던지기", "3턴과 5턴에는 공격 대신 다친 나무를 회복합니다."),
                Sap => new("씨앗 던지기", "수액을 다 써서 이제는 씨앗만 던집니다."),
                Husk when state.SealedCover(slot) => new("방벽 차단", "가면이 껍질 성장을 막았습니다.\n이번 턴에는 공격하지 않습니다.", "보호막 0"),
                Husk when state.Raising(slot) => new("뿌리 방벽", "공격을 쉬고 보호막을 12까지 채웁니다.\n껍질이 자신과 바로 옆 동료를 함께 지킵니다.", "보호막 0"),
                Husk when bark > 0 && state.HasNeighbour(slot) => new("돌진", $"보호막 {bark}로 자신과 옆 동료를 지킵니다.\n전부 깨면 돌진 대신 껍질을 다시 키웁니다.", $"보호막 {bark}"),
                Husk when bark > 0 => new("돌진", $"보호막이 {bark} 남았습니다.\n혼자일 때 깨면 다시 자라지 않습니다.", $"보호막 {bark}"),
                Husk when state.Round == 1 => new("발구르기", "다음 내 차례에 보호막 12가 생깁니다.\n지금 올빼미 가면을 쓰면 자라지 않습니다."),
                Husk when state.Denied(slot) => new("발구르기", "가면이 껍질 성장을 막았습니다.", "생장 차단"),
                Husk => new("발구르기", "가슴 껍질이 깨져 돌진하지 못합니다.", "껍질 파손"),
                Edge when state.Broken(slot) => new("후려치기", "손날이 부러져 더는 강해지지 않습니다.", "손날 파손"),
                Edge when state.Round == 1 => new("후려치기", "손날이 자라면서 공격력이 2턴에 9, 3턴에 14가 됩니다.\n공격을 전부 막으면 손날이 부러집니다."),
                Edge when state.Round == 2 => new("손날 베기", "전부 막으면 손날이 부러지고 잿불 옹이목이 체력을 12 잃습니다.\n못 막으면 다음 턴에 14로 내려찍습니다.", "손날 성장"),
                Edge => new("내려찍기", "전부 막으면 손날이 부러집니다.\n잿불 옹이목은 체력을 12 잃고 다음 턴을 쉽니다.", "손날 완성"),
                _ => default
            };
        }
    }
}
