namespace GameLab.UI
{
    internal static class ItemText
    {
        internal static string Summary(BagItem item)
        {
            if(item.Awakened)return Rule(item);
            var d=item.Record;
            int amount=InventoryActions.BaseAmount(item);
            if(item.Enhancement==0 || !InventoryActions.ChangesEffect(d))return Summary(d,amount);
            return $"{Stat(d,amount)} · {Trait(d,true)}";
        }

        internal static string Summary(ItemRecord d,int n)
        {
            if(HasRoll(d.id)){
                return d.id switch {
                    11018=>$"첫 타 피해 {2+n-d.value}·{4+n-d.value}·{6+n-d.value}·{8+n-d.value}",
                    11024=>$"첫 타 피해 {3+n-d.value}·{9+n-d.value}·{15+n-d.value}",
                    _=>$"피해 {DamageRange(d,n-d.value)} · 마나 1~3"
                };
            }
            if(d.id is 12008 or 12010)return $"방어도 {n} · {Compact(d)}";
            if(d.id is 13015 or 13016 or 13017 or 13019 or 13020 or 13021 or 13024 or ItemLinks.PrismId)return Compact(d);
            return d.effectKey switch {
                "PhysicalDamage" or "ArcaneDamage" or "SiegeHammer" or "WindBow" or "SteelCrossbow" or "Flail" or "Censer"=>$"피해 {n} · {Compact(d)}",
                "Crescent"=>$"방어도 {n} · 방패 사용 후 +{d.value}",
                "MassWeaken"=>$"모든 적 공격력 -{n}",
                "Pierce"=>$"방어 무시 피해 {n}",
                "Block"=>$"이번 턴 방어도 +{n}",
                "Heal"=>$"체력 {n} 회복",
                "Mana"=>$"마나 {n} 회복",
                "Burn"=>$"{d.duration}턴 동안 매 턴 피해 {n}",
                "Boost"=>$"{d.duration}턴 동안 첫 직격 +{n}",
                "Weaken"=>$"{d.duration}턴 동안 적 공격력 -{n}",
                "SealBuff"=>"이번 턴 적의 첫 강화 차단",
                "SealedPact"=>"보석 획득 · 다음 상점까지 가방에 고정",
                "ArenaToken"=>"다음 상점에서 무기 목록 1회 교체",
                "None" when d.id==Gauntlet.FadedShard=>"세 가지 빛이 어른거립니다.",
                "WedgeAmber"=>$"그로기 1~9일 때 인접 무기 그로기 +{n}",
                "RemedyPouch"=>$"회복약 {d.value}병 보관 · 클릭 시 한 병 사용",
                "TwinRuby"=>$"인접 무기 교대 시 두 번째 직격 +{n}",
                "EchoPearl"=>$"인접한 봉과 지팡이의 여운 최대 {n}겹",
                "Feather"=>$"빈칸 인접 시 첫 피격 방어도 +{n}",
                // "PulseCore"=>$"장비 2개 이상 연쇄 시 마나 {n} 절약",
                "PulseCore"=>"남은 마나를 전류로 방출 · 지나는 장비 발동",
                "StraightPipe"=>"직선으로 연결 · 코어와 홍옥 효과 전달",
                "ElbowPipe"=>"연결 방향을 직각으로 전환",
                // "ForkPipe"=>"두 갈래로 분기 · 시계 방향 발동",
                "ForkPipe"=>"두 갈래로 분기 · 전류를 반씩 나눔",
                "ChargePipe"=>$"직선으로 연결 · 지나는 전류 +{n}",
                "ValvePipe"=>"T자의 열린 쪽으로 전류 전부 전달 · 전투 중 누르면 전환",
                "CopyPipe"=>$"직선으로 연결 · 다음 장비를 {n}% 효과로 추가 발동",
                "ResetPipe"=>$"직선으로 연결 · 전류를 {n}로 초기화 · 이미 쓴 무기 재발동",
                "CrossPipe"=>"가로와 세로 전류가 섞이지 않고 교차",
                "ResonancePipe"=>$"직선으로 연결 · 인접한 보석 하나당 다음 무기 피해나 방패 방어도 +{n}",
                "OverheatPipe"=>$"직선으로 연결 · 가까운 무기 피해와 방패 방어도 최대 +{n}",
                "Gate"=>"거리에 따라 화상 · 그로기 · 약화",
                "Ember"=>$"{d.duration}턴 동안 매 턴 화상 피해 {n}",
                "Moonwell"=>$"턴마다 마나 회복 +{n} · 중복 불가",
                "GamblerDie"=>$"서로 다른 직격 무기 2종 이상 · 무작위 첫 타 +{n}",
                "BladeWheel"=>$"인접 무기 추첨 · 추가 1종당 +{n}%",
                "AdjacentAttackBonus"=>$"턴마다 인접 무기 첫 직격 +{n}",
                "ColumnAttackBonus"=>$"턴마다 같은 열 무기 첫 직격 +{n}",
                "RowBlockBonus"=>$"턴마다 같은 행 첫 방패 방어도 +{n}",
                _=>d.description
            };
        }

        internal static string GemRule(EffectKey key,int amount) => key switch
        {
            EffectKey.AdjacentAttackBonus=>$"이 보석에 닿거나 관으로 이어진 무기의 직격 피해가 {amount} 늘어납니다. 매 턴 한 번만 발동하지만 광맥 곡괭이는 매번 적용됩니다.",
            EffectKey.ColumnAttackBonus=>$"같은 세로줄 무기의 직격 피해가 {amount} 늘어납니다. 매 턴 한 번만 발동하지만 광맥 곡괭이는 매번 적용됩니다.",
            EffectKey.RowBlockBonus=>$"매 턴 같은 가로줄에서 처음 방패를 쓸 때 방어도를 {amount} 더 얻습니다.",
            _=>string.Empty
        };

        // 판정에서 돌려준 사유를 툴팁 문체로만 맞춘다. 봉인 힌트와 새 사유는 원문 그대로 둔다.
        internal static string Failure(string value)=>value switch
        {
            "지금은 사용할 수 없어."=>"지금은 사용할 수 없습니다.",
            "이번 턴에 코어를 이미 썼어."=>"이번 턴에 코어를 이미 썼습니다.",
            "전류가 지나갈 길에 장비를 놓아 줘."=>"전류가 흐르는 길에 장비를 놓으세요.",
            "이번 턴에 룰렛을 이미 돌렸어."=>"이번 턴에 룰렛을 이미 돌렸습니다.",
            "룰렛 옆에 직격 무기를 놓아 줘."=>"룰렛 옆에 직격 무기를 놓으세요.",
            "주머니에 회복약이 없어."=>"주머니에 작은 회복약을 넣으세요.",
            "이미 체력이 가득 찼어."=>"체력이 가득 찼습니다.",
            "공격할 대상이 없어."=>"공격할 대상이 없습니다.",
            _=>value
        };

        internal static string Rule(BagItem item) => Describe(item,false);

        // 표가 없는 도감과 장비 상세에서도 수치와 발동 조건을 읽을 수 있게 한다.
        internal static string Describe(BagItem item,bool card)
        {
            var d=item.Record;
            int amount=InventoryActions.BaseAmount(item),rank=item.Enhancement;
            bool plus=rank>0;
            switch(d.FamilyId)
            {
                case 11001:return $"이 검으로 같은 적을 연달아 베면 두 번째 피해가 {(plus?4:2)} 늘어납니다. 턴당 한 번입니다.";
                case 11002:return plus?"다음 내 턴까지 여운을 1겹 남깁니다. 다음 직격에 피해를 3 더합니다.":"이번 턴에 여운을 1겹 남겨 다음 직격에 피해를 3 더합니다.";
                case 11003:return plus?"방어를 무시합니다. 방어 중인 적을 맞히면 이번 턴 다음 직격도 방어를 무시합니다. 첫 타로 방어를 뚫으면 그로기를 2 더 쌓습니다.":"적의 방어를 무시합니다. 방어 중인 적을 맞히면 이번 턴 다음 직격도 방어를 무시합니다.";
                case 11004:return $"이 검으로 적을 기절시키면 양옆의 적에게도 그로기를 {(plus?3:2)}씩 쌓습니다.";
                case 11005:return $"{d.duration}턴 동안 화상 피해를 {amount}씩 줍니다. 이미 불붙은 적을 맞히면 양옆의 적도 {(plus?3:2)}턴 동안 2씩 받습니다.";
                case 11006:return $"적에게 표식을 남깁니다. 이번 턴 다음 직격으로 옆의 적을 맞히면 표식이 있는 적에게 {(plus?"피해 4와 그로기 2":"피해 4")}를 줍니다.";
                case 11007:return "체력을 잃을 때마다 분노가 1겹씩 쌓입니다. 최대 3겹을 모아 공격할 때 한 겹당 피해를 2 더합니다."+(plus?" 3겹을 쓰면 1겹이 남습니다.":"");
                case 11008:return "다음 내 턴까지 여운을 2겹 남깁니다. 다음 직격에 "+(plus?"피해 6과 그로기 2를":"피해 6을")+" 더합니다.";
                case 11009:return "낫 안쪽 한 칸을 비우면 양옆의 적에게도 "+(plus?"피해 4와 그로기 1을":"피해 4를")+" 줍니다.";
                case 11010:return plus?"매 턴 첫 타는 그로기를 7, 이후에는 6씩 쌓습니다.":"그로기를 6 쌓습니다. 10이 되면 적의 다음 행동을 막습니다.";
                case 11011:return "화살이 빈칸을 한 칸 지날 때마다 피해가 1 늘어납니다."+(plus?" 매 턴 첫 사격이 빈칸을 2칸 이상 지나면 피해를 2 더합니다.":"");
                case 11012:return plus?"매 턴 첫 사격은 그로기를 4, 이후에는 3씩 쌓습니다.":"빈칸 수와 관계없이 사격할 때마다 그로기를 3 쌓습니다.";
                case 11013:return $"지난 적 턴에 막은 피해만큼 첫 타의 피해가 최대 {(plus?6:4)} 늘어납니다.";
                case 11014:return "남은 화상을 한 번 소모해 그 피해를 즉시 줍니다."+(plus?" 매 턴 첫 폭발은 피해가 2 늘어납니다.":"");
                case 11015:return "매 턴 첫 타에 울림을 남깁니다. 그 턴에 다른 종류의 무기로 같은 적에게 그로기를 쌓으면 2 더 쌓입니다.";
                case 11016:return card?"내 턴이 시작되면 옆 보석 하나당 힘을 1 모읍니다. 매 턴 첫 타에 힘만큼 피해를 더합니다.":
                    $"턴 시작 시 옆 보석당 힘 +1 (턴당 최대 2, 총 {OZGL4.BattleCore.BattlePack.MaxPickStrength})\n"+
                    "매 턴 첫 타에 힘만큼 피해를 더합니다.\n"+
                    $"보석 채굴(빈칸 필요) · 처치 100% / 기절한 적 {OZGL4.BattleCore.BattlePack.StaggerMiningChance}%";
                case Gauntlet.Id:
                    if(item.Awakened)return $"남은 마나를 모두 씁니다. {Gauntlet.SnapMana} 이상이면 강화 공격을 합니다.";
                    if(item.Kills>=Gauntlet.MaxKills)return "권갑이 완성됐습니다. 이제 적을 처치해도 피해가 늘지 않습니다.";
                    return "이 장갑으로 적을 직접 처치하면 기본 피해가 오릅니다. 장갑이 여러 개여도 한 전투에 두 번까지 성장합니다.";
                case 11018:return card?"매 턴 첫 타의 피해는 단검의 눈으로 정합니다. 다른 무기로 먼저 직격하면 눈이 한 번 뒤집힙니다.":
                    $"매 턴 첫 타 피해는 눈에 따라 {2+rank}·{4+rank}·{6+rank}·{8+rank} 중 하나입니다. 다른 무기로 먼저 맞히면 2와 8, 4와 6의 눈이 바뀝니다. 이후 피해는 {3+rank}입니다.";
                case 11019:return "가위를 직접 쓰면 두 날 사이의 소모품을 잘라 피해를 8 더합니다. 잘린 물건의 효과는 발동하지 않습니다.";
                case 11020:return "매 턴 첫 타에 피해를 4 더합니다. 직격으로는 적의 체력을 1까지만 줄일 수 있습니다.";
                case 11021:return "인접한 다른 무기의 직격으로 적이 기절하면 그 적에게 피해를 4 더 줍니다. 턴당 한 번입니다.";
                case 11023:return "약화된 적을 맞히면 2턴 동안 약화 수치만큼 화상 피해를 줍니다. 피해는 최대 3이며 턴당 한 번 발동합니다.";
                case 11024:return card?"매 턴 이 홀로 처음 공격할 때 뽑은 보석에 따라 피해와 그로기가 정해집니다.":
                    $"매 턴 첫 타에 세 보석 중 하나를 뽑습니다. 파랑은 피해 {3+rank}와 그로기 5, 금빛은 {9+rank}와 2, 빨강은 {15+rank}와 1입니다. 이후에는 피해 {7+rank}와 그로기 1을 줍니다.";
                case 11025:return "송곳을 넣어 두면 가방이 마지막 먹이를 기억합니다. 전투마다 송곳의 첫 타에 그 효과가 붙습니다."+
                    (card?"":" 무기는 피해 +3, 방어구는 방어도 +3, 보석은 그로기 +2, 소모품과 보조는 약화 2. 먹이가 없으면 피해 +1.");
                case 11026:return "이 검으로 마나 1을 써서 마나가 0이 되면 방어도를 4 얻습니다. 턴당 한 번입니다.";
                case 11027:return "칼등이 가방 벽이나 잠긴 칸에 닿으면 한 칸당 피해가 1씩, 최대 3까지 늘어납니다.";
                case 11029:return "사용한 여운 한 겹마다 양옆의 적에게 피해를 2씩 줍니다. 한쪽에 최대 4까지 줍니다.";
                case 11030:return "화상으로 적의 체력이 줄면 잔열이 최대 2겹까지 쌓입니다. 잔열을 모두 써서 한 겹당 피해를 2 더합니다.";
                case 11031:return "적의 공격을 완전히 막을 때마다 반격이 최대 2겹까지 쌓입니다. 반격을 모두 써서 한 겹당 피해 2와 그로기 1을 더합니다.";
                case 11034:return "내 턴이 시작될 때와 던진 직후에 굴립니다. 빨간 눈은 피해를, 상아색 눈은 마나 소모를 정합니다."+
                    (card?"":$" 피해 {3+rank}~{13+rank}, 마나 1~3.");
                case 12001:return (card?"":$"방어도를 {amount} 얻습니다. ")+"같은 턴에는 다른 나무 방패를 써도 얻는 방어도가 1씩 줄어듭니다. 최소 1은 얻습니다.";
                case 12003:return "주문 피해를 전부 막으면 막은 만큼, 최대 4까지 적에게 돌려줍니다. 턴당 한 번입니다.";
                case 12005:return "남은 방어도를 최대 5까지 다음 내 턴으로 넘깁니다.";
                case 12007:return $"이번 턴에 방패를 먼저 썼다면 방어도를 {d.value} 더 얻습니다.";
                case 12008:return "적이 내 방어도를 모두 깎으면 다음 내 턴에 그 적의 공격력을 1턴 동안 2 낮춥니다.";
                case 12010:return "화상으로 적의 체력이 줄면 잔열이 최대 2겹까지 쌓입니다. 잔열을 모두 써서 한 겹당 방어도를 3 더 얻습니다.";
                case 13010:return "전투 시작 시 상하좌우에 빈칸이 있으면 적이 처음 공격하기 직전에 방어도를 4 얻습니다. 여러 개를 놓아도 한 번만 적용됩니다.";
                case 13011:return "이 보석에 닿은 서로 다른 계열의 무기로 연속 공격하면 두 번째 직격에 피해를 3 더합니다. 턴당 한 번입니다.";
                case 13012:return "이 진주에 닿은 마법봉과 지팡이는 여운을 최대 3겹까지 쌓습니다. 한 겹당 다음 직격 피해가 3 늘어납니다.";
                case 13013:return "적의 그로기가 1~9일 때 보석 옆 무기로 그로기를 쌓으면 2 더 쌓입니다. 여러 개를 놓아도 턴당 한 번입니다.";
                case Gauntlet.FadedShard:return d.description;
                case 13015:return "대각선 무기의 첫 타에 최저 눈이 나오면 다른 대각선 무기의 다음 직격에 마나를 1 덜 씁니다."+
                    (card?"":" 마나를 2 이상 쓰는 무기에 턴당 한 번 적용됩니다.");
                case 13016:return "같은 가로줄에서 방패를 쓰면 같은 세로줄 무기의 다음 직격에 그로기를 2 더합니다. 턴당 한 번입니다.";
                case 13017:return "옆 향로가 화상으로 적의 체력을 깎으면 잔열을 1겹 더 얻습니다. 턴당 한 번, 최대 2겹까지 쌓입니다."+
                    (card?"":" 화덕 갈퀴나 대장장이 앞치마가 필요합니다.");
                case 13019:return "같은 세로줄 무기가 여운을 2겹 이상 쓰면 다음 내 턴에 1겹을 돌려받습니다. 여운이 남아 있으면 발동하지 않습니다.";
                case 13020:return "옆 무기가 분노를 2겹 이상 쓰면 맞은편 무기의 다음 직격에 피해를 4 더합니다. 다음 내 턴이 끝나면 사라집니다.";
                case 13021:return "변환문을 지난 화살이 이 수정에 닿으면 그로기를 2 더 쌓습니다. 턴당 한 번입니다.";
                case 13024:return "보석 옆의 소모품을 쓰거나 가위로 자르면 보석에 닿은 무기의 다음 직격에 피해를 3 더합니다. 턴당 한 번입니다.";
                case 14003:return $"{d.duration}턴 동안 매 턴 첫 직격에 피해를 {amount} 더합니다. 여러 병을 마셔도 피해량은 늘지 않습니다.";
                case 14005:return $"적의 방어를 무시하고 피해를 {amount} 줍니다.";
                case 15001:return "남은 마나를 모두 전류로 바꿔 화살표 방향의 장비를 차례로 씁니다. 전류가 모자란 장비는 건너뜁니다.";
                case 15002:return "마주 보는 두 칸을 연결해 맥동 코어의 전류와 홍옥의 공격 효과를 전달합니다.";
                case 15003:return "전류와 홍옥의 공격 효과를 직각으로 꺾어 전달합니다. 전투 전에 돌려서 방향을 맞추세요.";
                // case 15004:return "전류를 두 갈래로 반씩 나눕니다. 홀수면 남는 1은 사라집니다. 전류가 1이면 시계 방향 첫 갈래로만 흐릅니다.";
                case 15004:return "전류와 공명관의 추가 수치를 두 갈래로 반씩 나눕니다. 홀수면 남는 1은 사라집니다. 1이면 시계 방향 첫 갈래로만 흐릅니다.";
                case 15005:return "화살이 처음 통과한 문만 발동합니다. 무기에서 문까지의 거리에 따라 효과가 달라집니다.";
                case 15006:return $"{d.duration}턴 동안 화상 피해를 {amount}씩 줍니다. 여러 번 써도 피해량은 늘지 않습니다.";
                case 15007:return $"내 턴이 시작될 때 마나를 {amount} 더 회복합니다. 최대 마나는 그대로입니다. 여러 개를 놓아도 하나만 적용됩니다.";
                case 15008:return "작은 회복약을 끌어 담아 두면 전투 중 주머니를 눌러 한 병씩 마실 수 있습니다."+
                    (card?"":$" 현재 {item.Bottles}/{d.value}병.");
                case 15009:return $"서로 다른 직격 무기 2종 이상에 닿으면 매 턴 하나를 뽑습니다. 뽑힌 무기의 첫 직격에 피해를 {amount} 더합니다.";
                case 15010:return $"인접한 직격 무기 중 하나를 뽑아 씁니다. 두 종류부터 한 종류가 늘 때마다 직격 피해가 {amount}% 늘어납니다.";
                case ItemLinks.PrismId:return "열린 면으로 들어온 화살을 직각으로 한 번 꺾습니다. 프리즘은 빈칸으로 세지 않습니다.";
                case 15101:return $"지나는 전류를 {amount} 늘립니다. 여러 개를 지나도 한 번만 늘어나며 초기화관을 지나면 다시 적용됩니다.";
                case 15102:return "열린 쪽으로 전류를 모두 보냅니다. 전투 중에 마나를 쓰지 않고 눌러 방향을 바꿀 수 있습니다.";
                case 15103:return $"다음 장비를 전류 소모 없이 한 번 더 발동합니다. 두 번째 효과는 원래의 {amount}%입니다.";
                case 15104:return $"전류를 {amount}로 되돌립니다. 이미 쓴 무기와 증폭관, 공명관, 과열관도 다시 쓸 수 있습니다.";
                case 15105:return "가로와 세로 전류가 섞이지 않고 그대로 지나갑니다. 방향마다 한 번씩 지날 수 있습니다.";
                case 15106:return $"상하좌우에 놓인 보석 하나당 다음 무기의 피해나 방패의 방어도가 {amount} 늘어납니다. 여러 개를 지나면 더해지고, 갈림관에서는 반씩 나눕니다.";
                case 15107:return $"지나간 전류로 쓰는 무기의 피해와 방패의 방어도가 늘어납니다. 바로 다음 칸은 {amount}, 한 칸 멀어질 때마다 1씩 줄어듭니다.";
                case 16001:return "보석을 미리 받습니다. 다음 상점까지 계약서를 옮기거나 버리거나 가방에 먹일 수 없습니다.";
                case 16002:return "투기장 무기 대신 받는 증표입니다. 다음 상점에서 무기 목록을 한 번 바꿀 수 있습니다.";
            }
            return d.Effect switch
            {
                EffectKey.AdjacentAttackBonus or EffectKey.ColumnAttackBonus or EffectKey.RowBlockBonus => GemRule(d.Effect,amount),
                EffectKey.Weaken=>$"{d.duration}턴 동안 적 하나의 공격력을 {amount} 낮춥니다.",
                EffectKey.Heal=>$"체력을 {amount} 회복합니다.",
                EffectKey.Mana=>$"마나를 {amount} 회복합니다. 최대치는 넘지 않습니다.",
                EffectKey.SealBuff=>"선택한 적이 이번 턴에 받는 첫 강화를 막습니다.",
                EffectKey.MassWeaken=>$"{d.duration}턴 동안 모든 적의 공격력을 {amount} 낮춥니다.",
                _=>d.description
            };
        }

        internal static bool ShowTier(ItemRecord d) =>
            d.WeaponTier > 0 || d.category is ItemCategory.Armor or ItemCategory.Gem or ItemCategory.Support;

        internal static string Category(ItemRecord d) => d.category switch
        {
            ItemCategory.Weapon => "무기",
            ItemCategory.Armor => "방어",
            ItemCategory.Gem => "보석",
            ItemCategory.Consumable => "소모품",
            ItemCategory.Support => "보조",
            ItemCategory.Event => "이벤트",
            _ => string.Empty
        };

        internal static string UnlockTiers(ItemRecord d) => WeaponTiers.SingleRank(d.id)>0 ? Tier(d) : WeaponTiers.First(d.weaponType) switch
        {
            1 => "1~3티어",
            2 => "2~3티어",
            3 => "3티어",
            _ => ""
        };

        internal static string Tier(ItemRecord d) => $"{(int)d.tier + 1}티어";
        internal static string Type(ItemRecord d) =>
            ShowTier(d) ? $"{Category(d)}   ·   {Tier(d)}" : Category(d);

        internal static string Compact(ItemRecord d) => d.FamilyId switch {
            11018=>"첫 피해 2 · 4 · 6 · 8",11019=>"소모품 절단 +8",11020=>"첫 타 +4 · 체력 1 남김",
            11021=>"옆 무기 그로기 시 +4",11023=>"약화를 화상으로",11024=>"첫 피해 3 · 9 · 15",
            11025=>"먹은 물건에 따라 첫 타 강화",11026=>"마지막 마나로 방어도 +4",
            11027=>"칼등이 닿은 벽마다 +1",11029=>"여운으로 양옆 공격",11030=>"잔열당 피해 +2",
            11031=>"완전 방어 시 반격 축적",11034=>"피해 3~13 · 마나 1~3",
            12008=>"방어가 깨지면 약화 2",12010=>"잔열당 방어도 +3",
            13015=>"대각선 최저 눈으로 다른 무기 마나 −1",13016=>"가로 방패 → 세로 그로기 +2",
            13017=>"옆 향로로 잔열 +1",13019=>"같은 세로줄 여운 1 회수",
            13020=>"분노로 반대편 피해 +4",13021=>"변환된 화살 그로기 +2",
            13024=>"소모품 사용 후 피해 +3",ItemLinks.PrismId=>"화살을 직각으로 굴절",
            11001=>"연속 베기 +2",11002=>"여운 +1",11003=>"방어 관통",11004=>"그로기 확산",11005=>$"화상 {d.value} × {d.duration}턴",
            11006=>"표식 피해 4",11007=>"분노당 +2",11008=>"여운 +2",11009=>"양옆 피해 4",11010=>"그로기 6",
            11011=>"빈칸당 +1",11012=>"그로기 3",11013=>"막은 피해 추가",11014=>"화상 1회 당김",
            11015=>"울림으로 그로기 +2",11016=>"옆 보석으로 힘 축적 · 채굴",11017=>Gauntlet.Progress(d.value),
            Gauntlet.FadedShard=>"빛바랜 조각",
            13013=>"인접 무기 그로기 +2",
            12001=>"방어도 +5",12002=>"약화 2 × 2",12003=>"주문 반사",12004=>"강화 1회 차단",12005=>"최대 5 이월",
            12006=>"약화 2",12007=>$"방패 사용 후 방어도 +{d.value}",
            13010=>"빈칸과 인접 시 +4",13011=>"서로 다른 무기 연속 사용",13012=>"인접한 봉·지팡이",
            14003=>"첫 타 +3 × 2턴",14004=>"약화 3 × 2",
            // 15001=>"연쇄 마나 −1",15002=>"직선으로 연결",15003=>"직각으로 연결",15004=>"위부터 시계 방향",
            // 15001=>"마나 전부 방출",15002=>"직선으로 연결",15003=>"직각으로 연결",15004=>"위부터 시계 방향",
            15001=>"마나 전부 방출",15002=>"직선으로 연결",15003=>"직각으로 연결",15004=>"전류를 두 갈래로 나눔",
            15101=>$"전류 +{d.value} · 한 번만",
            15102=>"누르면 열린 쪽 전환",15103=>$"다음 장비 +1회 · {d.value}%",
            15104=>$"전류 {d.value} · 무기 한 번 더",
            15105=>"가로 · 세로 각각 통과",15106=>$"보석당 무기 · 방패 +{d.value}",
            15107=>$"무기 · 방패 최대 +{d.value}",
            15005=>"화상 · 그로기 · 약화",15006=>"화상 2 × 2",15007=>"중복 적용 불가",15008=>"회복약 4병",
            15009=>"첫 직격 +2",15010=>"종류당 +20%",16001=>"다음 상점에서 해제",16002=>"상점에서 무기 교체",
            _=>d.description
        };
        internal static bool HasRoll(int id) => id is 11018 or 11024 or 11034;
        internal static string DamageRange(ItemRecord data, int plus) => data.id switch {
            11018=>$"{2+plus}~{8+plus}",
            11024=>$"{3+plus}~{15+plus}",
            11034=>$"{3+plus}~{13+plus}",
            _=>InventoryActions.BaseAmount(data,plus).ToString()
        };
        static string Stat(ItemRecord d,int value) => d.Effect switch {
            _ when d.id is 11018 or 11024=>$"첫 타 피해 {DamageRange(d,value-d.value)}",
            _ when d.id==11034=>$"피해 {DamageRange(d,value-d.value)}",
            EffectKey.Block or EffectKey.Crescent=>$"기본 방어도 {value}",
            EffectKey.Weaken=>$"적 공격력 −{value}",
            EffectKey.MassWeaken=>$"모든 적 공격력 −{value}",
            EffectKey.RowBlockBonus=>$"방어도 +{value}",
            EffectKey.AdjacentAttackBonus or EffectKey.ColumnAttackBonus=>$"첫 직격 피해 +{value}",
            EffectKey.Burn=>$"화상 {value} × {d.duration}턴",
            _=>$"기본 피해 {value}"
        };

        static string Trait(ItemRecord data,bool plus) => data.FamilyId switch {
            11001=>plus?"연속 베기 +4":"연속 베기 +2",
            11002=>plus?"다음 내 턴까지 여운":"이번 턴에만 여운",
            11003=>plus?"첫 타로 방어 관통 시 그로기 +2":"방어 관통",
            11004=>plus?"양옆 그로기 +3":"양옆 그로기 +2",
            11005=>plus?"양옆 화상 3턴":"양옆 화상 2턴",
            11006=>plus?"표식 피해 4 · 그로기 +2":"표식 피해 4",
            11007=>plus?"3겹 사용 후 분노 1겹":"3겹 사용 후 분노 0겹",
            11008=>plus?"여운 피해 6 · 그로기 +2":"여운 피해 6",
            11009=>plus?"양옆 피해 4 · 그로기 +1":"양옆 피해 4",
            11010=>plus?"첫 타 그로기 7":"첫 타 그로기 6",
            11011=>plus?"첫 사격 피해 +2":"첫 사격 추가 피해 없음",
            11012=>plus?"첫 타 그로기 4":"첫 타 그로기 3",
            11013=>plus?"막은 피해 최대 +6":"막은 피해 최대 +4",
            11014=>plus?"첫 폭발 피해 +2":"첫 폭발 추가 피해 없음",
            _=>Compact(data)
        };

        // 같은 항목을 전후로 비교하고, 조건부 연계는 아래에 표시
        internal static (string before,string after,string note) Forge(BagItem item,int rank,int gems)
        {
            var data=item.Record;
            int current=InventoryActions.BaseAmount(data,rank);
            string before,after,note="";
            if(InventoryActions.ChangesEffect(data) && rank==0)
            {
                before=Trait(data,false);
                after=Trait(data,true);
                note=data.FamilyId switch {
                    11004=>"그로기를 일으키면 양옆 적에게 적용",
                    11005=>"이미 화상인 적을 공격하면 양옆으로 확산",
                    11009=>"낫 안쪽 한 칸을 비워 두면 발동",
                    11011=>"매 턴 첫 사격이 빈칸을 2칸 이상 지나면 발동",
                    11014=>"처음으로 화상을 터뜨릴 때 발동",
                    _=>Stat(data,current)+" 유지"
                };
            }
            else
            {
                before=Stat(data,current);
                after=Stat(data,InventoryActions.BaseAmount(data,rank+1));
                if(HasRoll(data.id))note=data.id==11034?"마나 비용과 눈이 나올 확률은 그대로입니다.":"첫 타와 이후 공격이 모두 강해집니다.";
                else if(InventoryActions.ChangesEffect(data))note=Trait(data,true)+" 유지";
                else if(item.Awakened)note="마나 2 기준입니다. 실제 피해는 소모한 마나에 따라 달라집니다.";
                else if(data.Effect==EffectKey.Crescent)note=$"방패 사용 후 방어도 +{data.value} 유지";
                else if(data.Effect==EffectKey.Weaken)note=$"{data.duration}턴 동안 적 하나에게 적용";
                else if(data.Effect==EffectKey.MassWeaken)note=$"{data.duration}턴 동안 적 전체에 적용";
            }
            if(gems>0)
            {
                string when=data.Effect==EffectKey.Block?"첫 방어":data.id==11016?"직격마다":"첫 직격";
                if(note.Length>0)note+="    ·    ";
                note+=$"{when} 보석 연계 +{gems}";
            }
            return (before,after,note);
        }
    }
}
