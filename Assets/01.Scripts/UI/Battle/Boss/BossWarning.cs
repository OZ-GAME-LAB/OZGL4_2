using OZGL4.Monsters;
using OZGL4.BattleCore;
using UnityEngine;
using static OZGL4.Monsters.BossMove;

namespace GameLab.UI
{
    internal readonly partial struct BossWarning
    {
        internal readonly BossMove Mark;
        internal readonly string Tag, Title, Response, RiskLabel;
        internal readonly int Risk;
        internal readonly int Dark, Light, Count, Goal;
        internal readonly bool Done;

        // Reflected damage depends on the player's next hit. A zero from the
        // enemy attack preview would misleadingly suggest it is safe to strike.
        internal string Status => Mark switch
        {
            Rain when RiskLabel == "적 턴 피해" => "적 턴 피해 0",
            Mirror when Goal > 0 => Count switch { 0 => "반사 50%", 1 => "피해 +4", _ => "반사 종료" },
            Eclipse when Goal > 0 => $"마나 {Count} / {Goal}",
            Nest when Goal > 0 => $"남은 알 {Goal - Count}개",
            Grove when Goal > 0 => $"묘목 {Goal - Count}마리",
            Sap when Goal > 0 => $"토템 {Goal - Count}개",
            _ => "피해 없음"
        };

        BossWarning(BossMove mark, string tag, string title, string response, int count, int goal, bool done, int dark, int light, int risk, string riskLabel)
        {
            Mark = mark;
            Tag = tag;
            Title = title;
            Response = response;
            Count = count;
            Goal = goal;
            Done = done;
            Dark = dark;
            Light = light;
            Risk = risk;
            RiskLabel = riskLabel;
        }

        // Read the action queue here. On the enemy turn the resolver may already
        // have a different intent, or even a different set of living allies.
        internal static (string tag, string name) Performing(ChaTierView view)
        {
            if (view.HatchAge >= 0) return ("부화", "새끼용");
            if (view.PatternBeat is { } beat)
            {
                if (beat.Entrance) return ("소환", beat.Move.Name());
                if (beat.Ally != BossAlly.None)
                    return beat.Ally switch
                    {
                        BossAlly.Bud => ("공격", "꽃지기 · 회복"),
                        BossAlly.Shell => ("공격", "껍질지기 · 보호"),
                        BossAlly.Flower => ("회복", beat.Ally.Name()),
                        BossAlly.Ash => ("보호", beat.Ally.Name()),
                        _ => ("공격", beat.Ally.Name())
                    };
                // The mirror reflects on contact during the player's turn. The
                // remaining glass only fades here, without a second cast.
                if (beat.Move == Mirror) return default;
                if (beat.Dissipates) return ("저지", beat.Move.Name());
                return beat.Move switch
                {
                    Roots when beat.Part == 0 => ("발동", "주먹 공격"),
                    Pitch when beat.Part == 1 => ("연계", "가시 발사"),
                    Pitch when beat.Blocked && beat.Landed => ("반격", "껍질 되치기"),
                    Drain when beat.Blocked && beat.Landed => ("반격", "수액 역류"),
                    Bark => ("발동", "주먹 내려치기"),
                    Dive when beat.Part == 1 => ("연계", "꼬리 휘두르기"),
                    Wing when beat.Soft => ("약화", Wing.Name()),
                    Eclipse => ("필살기", beat.Move.Name()),
                    Rain => ("발동", beat.RainCount switch { 3 => "불비 3연타", 2 => "불비 2연타", _ => "불비" }),
                    _ => ("발동", beat.Move.Name())
                };
            }
            return view.PlayingMove switch
            {
                Altar when view.PlayingCharged => ("발동", $"강화 브레스  {view.BreathWave} / 3"),
                Altar => ("발동", "브레스"),
                Slam => ("발동", Slam.Name()),
                Fog or Heat or None => view.PlayingKey switch
                {
                    MonsterActionKey.Attack => ("발동", "공격"),
                    MonsterActionKey.HeavyAttack when view.PlayingMove == Heat => ("발동", "공중 브레스"),
                    MonsterActionKey.HeavyAttack => ("발동", "강공격"),
                    MonsterActionKey.SelfBuff => ("발동", "공격 강화"),
                    MonsterActionKey.Defend => ("발동", "방어"),
                    MonsterActionKey.ReflectBuff => ("발동", "반사"),
                    _ => default
                },
                _ => default
            };
        }

        static string ClosedScale(BagItem first)
        {
            if (first == null) return "첫 장비로 흑룡을 맞히지 못해 역린이 닫혔습니다.";
            var name = first.Record.displayName;
            if (string.IsNullOrEmpty(name) || name.Length > 12)
                return "첫 장비로 흑룡을 맞히지 못해 역린이 닫혔습니다.";
            bool vowel = name[^1] is >= '가' and <= '힣' && (name[^1] - '가') % 28 == 0;
            return $"{name}{(vowel ? "를" : "을")} 먼저 써서 역린이 닫혔습니다.";
        }

        internal static bool Active(BossTurn state) => state != null &&
            (state.Move != None || state.Hatched && (state.Alive(1) || state.Alive(2)) || state.Bloom && state.Alive(1));

        internal static BossWarning Read(MonsterEncounter encounter, PlayerStatus hero, int risk,
            BattlePack.Outcome aim = null, int slot = -1)
        {
            var state = encounter.Boss;
            if (state.Bern) return BernNotice(encounter, hero, risk, aim, slot);
            var main = encounter.Condition(0);
            var move = state.Move;
            bool left = state.Alive(1), right = state.Alive(2), center = state.Alive(3);
            int live = (left ? 1 : 0) + (right ? 1 : 0) + (center ? 1 : 0);
            int stagger = Mathf.Clamp(main.Stagger - state.StartStagger, 0, 3);
            int direct = Mathf.Min(2, state.Direct);
            int mp = Mathf.Min(3, hero.MaxMp);
            int first = encounter.FirstPatternHit;
            bool stopped = first > 0 && hero.CurrentBlock >= first;
            string title = move.Name();
            int own = encounter.PreviewDamage(0);
            bool ember = left && state.Left == BossAlly.Ember;
            int sparks = ember ? encounter.PreviewDamage(1) : 0;
            bool aiming = aim != null && aim.Turn?.Round == state.Round;
            string riskLabel = move == Mirror && sparks > 0 ? "불똥" : "예상 피해";
            BossWarning Notice(string tag, string line, int count = 0, int goal = 0, bool clear = false,
                bool hide = false, string label = null)
            {
                (int dark, int light) = clear ? (0x267357, 0x91f4bd) : tag switch
                {
                    "기회" => (0x946021, 0xffd772),
                    "행동 예고" or "부화 예고" or "개화" or "파괴 시" or "반사 중" => (0x86589d, 0xf2b8ff),
                    "은폐" => (0x466778, 0xc6e8f3),
                    "보호 중" => (0x236698, 0x8cdbff),
                    _ => (0xb43022, 0xff9460)
                };
                var mark = move == None ? state.Bloom ? Sap : Nest : move;
                return new BossWarning(mark, tag, label ?? title, line, count, goal, clear, dark, light, hide ? -1 : risk, riskLabel);
            }
            if (main.SkipAction && move != None)
                return risk > 0 ? Notice("주의", "보스가 기절해도 소환물은 공격합니다.")
                    : Notice("기절", "보스가 이번 턴에 행동할 수 없습니다.", clear: true);

            // Aiming replaces just the response. The upper number still belongs
            // to the enemy turn. Never ask a simulated reveal for a hidden attack.
            if (slot == 1 && state.Bloom && left)
                return Notice("이번 턴", "치유 토템 파괴 시 체력 +12  ·  트렌트 그로기 +3",
                    hide: state.Hidden, label: "치유 토템");
            if (aiming && move is Rain or Mirror && aim.RecoilLoss + aim.RecoilBlocked > 0)
            {
                if (aim.BossIncoming is int pending)
                {
                    risk = Mathf.Clamp(pending - aim.Block, 0, aim.Hp);
                    if (move == Rain) riskLabel = "적 턴 피해";
                }
                string cause = move == Rain ? "폭발" : "반사";
                string hit = aim.RecoilBlocked == 0 ? $"{cause} 피해 {aim.RecoilLoss}" :
                    $"{cause} 피해 {aim.RecoilBlocked} 방어  ·  체력 손실 {aim.RecoilLoss}";
                return Notice("사용 시", hit, move == Rain ? 3 - state.Rain : 0, move == Rain ? 3 : 2);
            }
            if (aiming && move == Eclipse && aim.Mp != hero.CurrentMp && aim.BossIncoming is int blast)
            {
                risk = Mathf.Clamp(blast - aim.Block, 0, aim.Hp);
                return Notice("사용 후", risk > 0 ? $"마나 {aim.Mp}칸이 남아 광선을 {blast}번 맞습니다." :
                    $"마나 {aim.Mp}칸  ·  턴이 끝나도 피해를 받지 않습니다.",
                    Mathf.Min(mp, aim.Mp), mp, risk == 0);
            }
            if (move == Altar && slot > 0 && state.Alive(slot))
            {
                var altar = state.Role(slot);
                if (aiming && aim.BossIncoming is int incoming && !aim.Turn.Alive(slot))
                {
                    risk = Mathf.Clamp(incoming - aim.Block, 0, aim.Hp);
                    riskLabel = "남은 피해";
                    return Notice("파괴 시", altar == BossAlly.Flame ?
                        "화염 제단 파괴  ·  브레스가 한 번만 적중합니다." :
                        "비늘 제단 파괴  ·  보호막 +14", 2 - live, 2, risk == 0);
                }
                return Notice("조준", altar == BossAlly.Flame ? "화염 제단을 깨면 브레스가 한 번만 적중합니다." :
                    "비늘 제단을 깨면 보호막을 14 얻습니다.", 2 - live, 2);
            }
            return move switch
            {
                Grove when live == 0 => Notice("처치", "묘목을 모두 처치했습니다.", 3, 3, true),
                Grove when state.BoundItem != null =>
                    Notice("덩굴 봉인", "가시묘목을 처치하면 아이템을 다시 쓸 수 있습니다.", 3 - live, 3),
                Grove => Notice("행동 예고", (left, center) switch
                {
                    (true, true) => "묘목이 공격하며 트렌트를 치유하고 보호합니다.",
                    (true, _) => "꽃지기가 공격하며 트렌트의 체력을 4 회복시킵니다.",
                    (_, true) => "껍질지기가 공격하며 트렌트에게 보호막을 줍니다.",
                    _ => "가시묘목이 매 턴 가시를 쏩니다."
                }, 3 - live, 3),
                Sap when live == 0 => Notice("파괴", "토템을 모두 파괴했습니다.", 2, 2, true),
                Sap => Notice("파괴 시", left && right ? "치유 토템  내 체력 +8  ·  가시 토템  트렌트 체력 -6" :
                    left ? "지금 깨면 체력을 8, 다음 턴에 깨면 12 회복합니다." :
                    "가시 토템을 깨면 트렌트가 피해를 6 받습니다.", 2 - live, 2),
                Roots when state.Cut => Notice("해제", "뿌리가 풀려 주먹 공격만 남았습니다.", 2, 2, true),
                Roots => Notice("예고", state.Gear == 0 ? "서로 다른 장비 두 개를 쓰면 뿌리가 풀립니다." :
                    "다른 장비를 한 번 더 쓰면 뿌리가 풀립니다.", Mathf.Min(1, state.Gear), 2),
                Pitch when first <= 0 => Notice("약화", "껍질 피해가 사라져 가시 공격만 남았습니다."),
                Pitch when stopped => Notice("반격 준비", own > first ?
                    $"껍질 되치기  ·  남은 가시 피해 {own - first}" : "껍질을 되받아치면 가시 피해도 없습니다.", clear: risk == 0),
                Pitch => Notice("예고", $"보호막이 {first} 이상이면 껍질을 되받아칩니다."),
                Slam when state.Broken(main) => Notice("여진 차단", own > 0 ?
                    $"이번 턴 내려찍기 {own}  ·  다음 턴 여진 차단" : "내려찍기와 다음 턴 여진을 막았습니다.", 3, 3, risk == 0),
                Slam => Notice("예고", $"그로기를 {3-stagger} 더 쌓으면 여진을 막습니다.", stagger, 3),
                Quake => Notice("예고", "트렌트를 기절시키면 여진이 멈춥니다."),
                Fog when state.Hidden && state.BoundItem?.Record.Effect is EffectKey.Block or EffectKey.Crescent =>
                    Notice("은폐", "가시묘목을 처치하면 봉인된 방패를 쓸 수 있습니다.", hide: true),
                Fog when state.Hidden && state.Bloom && left =>
                    Notice("은폐", "방패로 안개를 걷으세요. 곧 토템이 시듭니다.", hide: true),
                Fog when state.Hidden => Notice("은폐", "방패로 보호막을 얻으면 행동이 드러납니다.", hide: true),
                Fog when state.Spent => Notice("포착", "약점을 맞혀 그로기가 2 더 쌓였습니다.", clear: true),
                Fog when state.Bloom && left => Notice("개화", "치유 토템 파괴 시 체력 +12  ·  트렌트 그로기 +3"),
                Fog => Notice("기회", "무기로 맞히면 그로기가 2 더 쌓입니다."),
                Bark when direct == 2 => Notice("파괴", "갑옷이 깨져 그로기가 3 쌓였습니다.", 2, 2, true),
                Bark => Notice("보호 중", direct == 0 ? "직격 피해를 절반 막습니다. 두 번 맞히면 깨집니다." :
                    "한 번 더 맞히면 갑옷이 깨집니다.", direct, 2),
                Drain when first <= 0 => Notice("약화", "트렌트가 체력을 빼앗을 수 없습니다.", clear: true),
                Drain when stopped => Notice("반격 준비", "흡수를 막고 트렌트에게 피해 6을 돌려줍니다.", clear: true),
                Drain => Notice("예고", $"보호막이 {first} 이상이면 흡수를 막고 반격합니다."),
                Nest when live == 0 => Notice("차단", "알을 모두 깨서 부화를 막았습니다.", 2, 2, true),
                Nest => Notice("부화 예고", left && right ? (state.ManaDrained > 0 ?
                    $"마나 {state.ManaDrained}칸을 빼앗겼습니다. 턴이 끝나면 알이 부화합니다." :
                    "턴이 끝나면 남은 알에서 새끼용이 나옵니다.") :
                    left ? "불씨 알을 깨면 불씨용의 공격을 막습니다." :
                    "알이 부화하면 잿빛용이 흑룡을 보호합니다.", 2 - live, 2),
                Altar when live == 0 => Notice("파괴", "두 제단을 파괴해 브레스가 약해졌습니다.", 2, 2, true),
                Altar when left => Notice("예고", right ?
                    "화염 제단을 깨면 브레스가 한 번만 적중합니다." :
                    "비늘 제단이 부서졌습니다. 화염 제단을 노리세요.", 2 - live, 2, label: "강화 브레스 3연타"),
                Altar => Notice("약화", "비늘 제단을 깨면 보호막을 14 얻습니다.", 1, 2, label: "브레스"),
                Dive when first <= 0 => Notice("약화", "착지 피해는 없습니다. 꼬리에 대비하세요."),
                Dive when stopped => Notice("방어 준비", "착지를 막을 수 있습니다. 꼬리 공격도 빗나갑니다.", clear: true),
                Dive when own > first => Notice("예고", $"착지 {first} → 꼬리 {own - first}  ·  착지를 막으면 꼬리도 피합니다."),
                Dive => Notice("예고", $"보호막이 {first} 이상이면 착지 공격을 막습니다."),
                Wing when ember && state.Sleeps(1, main) => Notice("보호 해제",
                    $"약해진 돌풍 {own}  ·  불씨용의 불똥 취소", 3, 3, risk == 0),
                Wing when sparks > 0 => Notice("예고",
                    $"돌풍 {own} + 불똥 {sparks}  ·  그로기 {3-stagger} 추가 시 불똥 취소", stagger, 3),
                Wing when state.Broken(main) => Notice("약화", state.Alive(state.Covered) ?
                    $"돌풍이 약해지고 {state.Role(state.Covered).Name()}은 행동할 수 없습니다." : "보호가 풀려 돌풍이 약해졌습니다.", 3, 3, true),
                Wing => Notice("예고", $"그로기를 {3-stagger} 더 쌓으면 돌풍이 약해집니다.", stagger, 3),
                Mirror when direct == 0 => Notice("반사 중", "첫 직격 피해의 50%가 즉시 돌아옵니다.", 0, 2),
                Mirror when direct == 1 => Notice("기회", "다음 직격은 반사 없이 피해를 4 더 줍니다.", 1, 2),
                Mirror => Notice("파괴", "두 번째 직격에 피해 4가 추가됐습니다.", 2, 2, true),
                Heat when state.Gear == 0 => Notice("기회", "첫 장비로 흑룡을 맞히면 피해를 10 더 줍니다."),
                Heat => Notice("종료", state.HeatedHit ? "역린을 맞혀 피해 10이 추가됐습니다." : ClosedScale(state.FirstGear),
                    clear: state.HeatedHit),
                Rain when state.Rain == 0 => Notice("차단", "불덩이를 모두 터뜨려 불비가 취소됐습니다.", 3, 3, true),
                Rain => Notice("예고", state.Rain == 1 ? "다음 적 턴에 마지막 불덩이가 날아옵니다." :
                    "다음 적 턴에 남은 불덩이가 차례로 날아옵니다.", 3 - state.Rain, 3,
                    label: state.Rain == 3 ? "불비 3연타" : state.Rain == 2 ? "불비 2연타" : "불비"),
                Eclipse when hero.CurrentMp >= mp => Notice("안전", $"턴이 끝날 때 마나가 {mp}칸 이상이면 안전합니다.",
                    mp, mp, true),
                Eclipse => Notice("예고", $"광선을 막으려면 마나가 {mp - hero.CurrentMp}칸 더 필요합니다.",
                    hero.CurrentMp, mp),
                _ when state.Bloom && left => Notice("개화", "토템 파괴 시 체력 +12  ·  트렌트 그로기 +3", label: "치유 토템"),
                _ => Notice("행동 예고", left && right ? "불씨용은 공격하고 잿빛용은 흑룡을 보호합니다." :
                    left ? "불씨용이 매 턴 불똥을 쏩니다." : "잿빛용이 흑룡에게 보호막을 줍니다.", label: "새끼용")
            };
        }
    }
}
