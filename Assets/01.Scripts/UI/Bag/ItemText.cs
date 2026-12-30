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
            if(d.id is 11018 or 11024 or 11034){
                string extra=n>d.value?$"  +{n-d.value}":"";
                return Compact(d)+extra;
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
                "SealBuff"=>"이번 턴에 적의 첫 강화 차단",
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
            EffectKey.AdjacentAttackBonus=>$"매 턴 연결된 무기의 첫 직격에\n피해를 {amount} 더합니다.\n곡괭이엔 직격마다 더합니다.",
            EffectKey.ColumnAttackBonus=>$"매 턴 같은 열 무기의 첫 직격에\n피해를 {amount} 더합니다.\n곡괭이엔 직격마다 더합니다.",
            EffectKey.RowBlockBonus=>$"매 턴 같은 행에서 처음 방패를 쓰면\n방어도를 {amount} 더 얻습니다.",
            _=>string.Empty
        };

        internal static string Rule(BagItem item)
        {
            var d=item.Record;
            int amount=InventoryActions.BaseAmount(item);
            bool plus=item.Enhancement>0;
            string special=d.id switch{
                11018=>"매 턴 첫 피해는 2, 4, 6, 8 중 하나입니다.\n다른 무기로 먼저 치면 2↔8, 4↔6으로\n뒤집힙니다. 단검은 두 번째부터 피해 3.",
                11019=>$"기본 피해는 {amount}입니다. 직접 사용할 때\n두 날 사이의 소모품을 자르면 피해가 8 늘고\n소모품 효과는 발동하지 않습니다.",
                11020=>$"매 턴 첫 타는 피해 {amount+4}, 이후에는 {amount}.\n직격으로는 적을 처치할 수 없습니다.",
                11021=>"인접한 다른 무기의 직격으로 적이 그로기에\n빠지면 그 적에게 추가 피해를 4 줍니다.\n턴마다 한 번 발동합니다.",
                11023=>"약해진 적을 맞히면 약화 수치만큼\n화상을 2턴 동안 겁니다. 최대 3까지,\n턴마다 한 번 발동합니다.",
                11024=>"매 턴 첫 공격은 보석 하나가 정합니다.\n파랑, 금빛, 빨강 순으로 피해는 3, 9, 15,\n그로기는 5, 2, 1입니다. 이후엔 피해 7.",
                11025=>"마지막 먹이에 따라 전투 첫 타가 변합니다.\n무기 피해 +3, 방어구 방어 +3, 보석 그로기 +2.\n소모품·보조는 약화 2, 먹이가 없으면 피해 +1.",
                11026=>"마지막 마나 1을 쓰면 방어도 +4.\n턴마다 한 번 발동합니다.",
                11027=>"칼등이 가방 벽이나 잠긴 칸에 닿으면\n한 칸당 피해 +1, 최대 +3.",
                11029=>"사용한 여운 한 겹마다 양옆 적에게\n피해를 2씩 줍니다. 한쪽에 최대 4.",
                11030=>"화상으로 적의 체력이 줄면 잔열이\n두 겹까지 쌓입니다. 잔열을 모두 써서\n한 겹마다 피해가 2 늘어납니다.",
                11031=>"적의 공격을 완전히 막을 때마다 반격이\n두 겹까지 쌓입니다. 모두 써서 한 겹마다\n피해가 2, 그로기가 1 늘어납니다.",
                11034=>"내 턴이 시작될 때와 던진 뒤에 굴립니다.\n빨강은 피해를 늘리고 상아는 마나를 아낍니다.\n두 눈이 모두 6이면 피해 13에 마나 1입니다.",
                12008=>$"이번 턴 방어도 +{amount}. 적이 방어도를\n모두 깎으면 다음 내 턴에 그 적에게\n약화 2를 한 턴 동안 겁니다.",
                12010=>$"기본 방어도 +{amount}. 잔열을 모두 써서\n한 겹마다 3 더 얻습니다. 화상으로 적의\n체력이 줄면 잔열이 두 겹까지 쌓입니다.",
                13015=>"대각선 무기의 첫 눈이 가장 낮으면\n다른 대각선 무기의 마나를 1 아낍니다.\n기본 비용 2 이상, 턴마다 한 번.",
                13016=>"같은 가로줄에서 방패를 쓰면 같은 세로줄\n무기의 다음 직격에 그로기가 2 늘어납니다.\n턴마다 한 번 발동합니다.",
                13017=>"옆 향로가 화상을 앞당겨 피해를 주면\n잔열을 한 겹 더 얻습니다. 턴마다 한 번,\n잔열은 두 겹까지 쌓입니다.",
                13019=>"같은 세로줄 무기가 여운을 두 겹 이상\n쓰면 다음 내 턴에 한 겹을 돌려받습니다.\n남은 여운이 있으면 발동하지 않습니다.",
                13020=>"옆 무기가 분노를 두 겹 이상 쓰면\n반대편 무기의 다음 직격 피해가 4 늘어납니다.\n다음 내 턴이 끝나면 사라집니다.",
                13021=>"변환문을 지난 화살이 수정에 닿으면\n그로기 +2. 턴마다 한 번 발동합니다.",
                13024=>"옆의 소모품을 쓰거나 가위로 자르면\n옆 무기의 다음 직격 피해가 3 늘어납니다.\n턴마다 한 번 발동합니다.",
                ItemLinks.PrismId=>"열린 면으로 들어온 화살을\n직각으로 한 번 꺾습니다.\n프리즘은 빈칸으로 세지 않습니다.",
                _=>null
            };
            if(special!=null)return special;
            return d.Effect switch
            {
                EffectKey.AdjacentAttackBonus or EffectKey.ColumnAttackBonus or EffectKey.RowBlockBonus => GemRule(d.Effect,amount),
                EffectKey.Block when d.id==12001=>$"처음에는 방어도를 {amount} 얻습니다.\n같은 턴에 나무 방패를 쓸 때마다\n1씩 줄어듭니다. (최소 1)",
                EffectKey.Block when d.id==12003=>"주문 피해를 전부 막으면\n최대 4까지 되돌려 줍니다.",
                EffectKey.Block when d.id==12005=>"남은 방어도 중 최대 5를\n다음 턴으로 넘깁니다.",
                EffectKey.Block=>$"이번 턴에 방어도를 {amount} 얻습니다.",
                EffectKey.Weaken=>$"{d.duration}턴 동안 적 하나의 공격력을\n{amount} 낮춥니다.",
                EffectKey.Heal=>$"체력을 {amount} 회복합니다.\n사용한 자리는 빈칸이 됩니다.",
                EffectKey.Mana=>$"마나를 {amount} 회복합니다.\n최대치는 넘지 않습니다.",
                EffectKey.Gate=>"투사체가 문을 통과하면 무기와의\n거리에 따라 효과가 달라집니다.",
                EffectKey.WindBow=>plus?"빈칸당 피해 +1. 첫 사격이 빈칸을\n2개 이상 지나면 피해를 2 더합니다.":"화살이 빈칸을 지날 때마다\n피해가 1 증가합니다.",
                EffectKey.SteelCrossbow=>plus?"첫 사격은 그로기를 4 쌓고\n그 뒤로는 3씩 쌓습니다.":"빈칸 수와 관계없이 매 사격마다\n그로기를 3 쌓습니다.",
                // EffectKey.PulseCore=>"화살촉 방향으로 이어진 장비와\n룰렛을 차례로 씁니다. 두 번 이상\n발동하면 마나를 1 아낍니다.",
                EffectKey.PulseCore=>"남은 마나를 모두 전류로 내보냅니다.\n벽까지 흐르며 장비마다 마나만큼 쓰고\n모자란 장비는 그냥 지나갑니다.",
                EffectKey.ChargePipe=>$"마주 보는 두 칸을 잇고 지나가는\n전류를 {d.value} 늘립니다. 여러 개여도\n코어를 쓸 때마다 한 번입니다.",
                EffectKey.ValvePipe=>"전류를 나누지 않고 두 갈래 중 열린\n쪽으로만 보냅니다. 전투 중 누르면\n마나 없이 열린 쪽이 바뀝니다.",
                EffectKey.CopyPipe=>$"지나간 전류가 다음에 발동하는 장비를\n전류 소모 없이 한 번 더 발동합니다.\n추가 발동의 효과는 {d.value}%입니다.",
                EffectKey.ResetPipe=>$"지나는 전류를 {d.value}로 만듭니다. 그 뒤로는\n이미 쓴 무기에 닿으면 다시 공격하고\n증폭관도 다시 적용됩니다.",
                EffectKey.EchoPearl=>"인접한 마법봉과 지팡이의 여운이\n최대 3겹까지 쌓입니다.",
                EffectKey.WedgeAmber=>"적의 그로기가 1~9일 때 인접 무기가\n쌓는 그로기가 2 늘어납니다.\n황옥이 여러 개여도 턴당 한 번입니다.",
                EffectKey.TwinRuby=>"인접한 두 무기를 번갈아 쓰면\n두 번째 직격 피해가 3 증가합니다.\n턴마다 한 번 발동합니다.",
                EffectKey.GamblerDie=>"서로 다른 직격 무기 2종 이상에\n닿으면 매 턴 하나를 뽑습니다.\n뽑힌 무기의 첫 직격 피해 +2.",
                EffectKey.BladeWheel=>"인접한 직격 무기 중 하나를 씁니다.\n두 번째 종류부터 한 종류당\n직격 피해가 20% 증가합니다.",
                EffectKey.RemedyPouch=>$"작은 회복약  {item.Bottles} / {d.value}병\n전투 중 누르면 한 병을 마십니다.",
                EffectKey.Crescent=>$"이번 턴에 방패를 먼저 썼다면\n방어도를 {d.value} 더 얻습니다.",
                EffectKey.Flail=>$"지난 턴에 막은 피해만큼 첫 타격이\n강해집니다. 최대 +{(plus?6:4)}까지 적용됩니다.",
                EffectKey.SealBuff=>"선택한 적이 이번 턴에 받는\n첫 강화를 막습니다.",
                EffectKey.MassWeaken=>$"이번 턴에 모든 적의 공격력을\n{amount} 낮춥니다.",
                EffectKey.Burn=>$"{d.duration}턴 동안 화상 피해를 {amount}씩 줍니다.\n이미 불붙은 적을 맞히면 양옆 적도\n{(plus?3:2)}턴 동안 불이 붙습니다.",
                _=>d.FamilyId switch {
                    11001=>$"같은 적을 연속으로 베면\n두 번째 피해가 {(plus?4:2)} 증가합니다.\n턴마다 한 번 발동합니다.",
                    11002=>plus?"여운 1겹이 다음 내 턴까지 남아\n다음 직격에 피해를 3 더합니다.":"이번 턴에 여운 1겹을 남겨\n다음 직격에 피해를 3 더합니다.",
                    11003=>plus?"방어를 무시합니다. 첫 공격으로\n방어를 뚫으면 그로기 +2.\n다음 직격도 방어를 무시합니다.":"적의 방어를 무시합니다.\n방어 중인 적을 맞히면\n다음 직격도 방어를 무시합니다.",
                    11004=>$"적을 그로기 상태로 만들면\n양옆 적도 그로기가 {(plus?3:2)} 쌓입니다.",
                    11006=>plus?"표식을 남깁니다. 이번 턴의 다음\n직격이 옆 적을 맞히면 표식이 있는\n적에게 피해 4와 그로기 2를 줍니다.":"표식을 남깁니다. 이번 턴의\n다음 직격이 옆 적을 맞히면\n표식이 있는 적도 피해를 4 받습니다.",
                    11007=>plus?"체력을 잃으면 분노 +1, 최대 3.\n한 겹당 피해를 2 더합니다.\n3겹을 쓰면 1겹이 남습니다.":"체력을 잃으면 분노가 1 쌓입니다.\n최대 3까지 모아 공격할 때 쓰고\n한 겹당 피해를 2 더합니다.",
                    11008=>plus?"다음 내 턴까지 여운 2겹을 남겨\n다음 직격에 피해 6과 그로기 2를\n더합니다.":"여운 2겹이 다음 내 턴까지 남아\n다음 직격에 피해를 6 더합니다.",
                    11009=>plus?"낫 안쪽 한 칸을 비워 두면\n양옆 적에게도 피해 4와\n그로기 1을 줍니다.":"낫 안쪽 한 칸을 비워 두면\n양옆 적에게도 피해를 4씩 줍니다.",
                    11010=>plus?"첫 공격은 그로기를 7 쌓고\n그 뒤로는 6씩 쌓습니다.":"그로기를 6 쌓습니다. 10을 채우면\n적의 다음 행동을 막습니다.",
                    11015=>"매 턴 첫 타에 울림을 남깁니다.\n같은 턴에 다른 종류의 무기로 그 적의\n그로기를 쌓으면 2만큼 더 쌓입니다.",
                    11016=>"홍옥·녹옥은 직격마다 발동합니다.\n가방에 빈칸이 있어야 보석을 캡니다.\n처치 시 확정, 그로기 중엔 35%.",
                    Gauntlet.FadedShard=>"빛에 비추면 안쪽에 세 가지 색이\n어른거립니다.",
                    11017 when item.Awakened=>"남은 마나를 모두 씁니다.\n3 이상이면 강화 공격이 나갑니다.",
                    11017=>item.Kills>=Gauntlet.MaxKills?"권갑이 완성됐습니다.\n더는 처치로 강해지지 않습니다.":"직접 처치하면 기본 피해가 오릅니다.\n전투당 두 번, 권갑 하나당 여섯 번까지\n강해집니다.",
                    11014=>plus?"남은 화상 피해 한 번을 즉시 줍니다.\n첫 공격에는 화상 피해를 2 더합니다.":"남은 화상 피해 한 번을\n즉시 줍니다.",
                    14003=>"2턴 동안 매 턴 첫 직격에\n피해를 3 더합니다.",
                    14005=>$"적의 방어를 무시하고 피해를 {amount} 줍니다.\n한 번 쓰면 사라집니다.",
                    15002=>"마주 보는 두 칸을 이어\n맥동 코어와 홍옥의 효과를\n반대쪽으로 전달합니다.",
                    15003=>"연결 방향을 직각으로 꺾습니다.\n전투 전에 돌려서 맞춰 두세요.",
                    // 15004=>"들어온 방향을 뺀 두 갈래로\n힘을 보냅니다. 위쪽부터\n시계 방향으로 발동합니다.",
                    15004=>"전류를 두 갈래로 반씩 나눕니다.\n홀수면 남는 1은 사라집니다. 1이면\n시계 방향 첫 갈래로만 흐릅니다.",
                    15006=>$"{d.duration}턴 동안 화상 피해를 {amount}씩 줍니다.\n여러 번 써도 피해량은 같습니다.",
                    15007=>"턴마다 마나를 1 더 회복합니다.\n최대 마나는 그대로입니다.",
                    16001=>"보석을 미리 받습니다.\n다음 상점에 도착할 때까지\n계약서가 가방에 고정됩니다.",
                    16002=>"투기장 무기 대신 받는 증표입니다.\n다음 상점에서 무기 목록을\n한 번 바꿀 수 있습니다.",
                    _=>d.description
                }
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
            13015=>"대각선 최저 눈에 마나 −1",13016=>"가로 방패 → 세로 그로기 +2",
            13017=>"옆 향로로 잔열 +1",13019=>"같은 세로줄 여운 1 회수",
            13020=>"분노로 반대편 피해 +4",13021=>"변환된 화살 그로기 +2",
            13024=>"소모품 사용 후 피해 +3",ItemLinks.PrismId=>"화살을 직각으로 굴절",
            11001=>"연속 베기 +2",11002=>"여운 +1",11003=>"방어 관통",11004=>"그로기 확산",11005=>$"화상 {d.value} × {d.duration}",
            11006=>"표식 피해 4",11007=>"분노당 +2",11008=>"여운 +2",11009=>"양옆 피해 4",11010=>"그로기 6",
            11011=>"빈칸당 +1",11012=>"그로기 3",11013=>"막은 피해 추가",11014=>"화상 1회 당김",
            11015=>"울림으로 그로기 +2",11016=>"인접 보석으로 성장 · 채굴",11017=>Gauntlet.Progress(d.value),
            Gauntlet.FadedShard=>"빛바랜 조각",
            13013=>"인접 무기 그로기 +2",
            12001=>"방어도 +5",12002=>"약화 2 × 2",12003=>"주문 반사",12004=>"강화 1회 차단",12005=>"최대 5 이월",
            12006=>"약화 2",12007=>"방패 뒤에 두 배",
            13010=>"빈칸과 인접 시 +4",13011=>"서로 다른 무기 연속 사용",13012=>"인접한 봉·지팡이",
            14003=>"첫 타 +3 × 2턴",14004=>"약화 3 × 2",
            // 15001=>"연쇄 마나 −1",15002=>"직선으로 연결",15003=>"직각으로 연결",15004=>"위부터 시계 방향",
            // 15001=>"마나 전부 방출",15002=>"직선으로 연결",15003=>"직각으로 연결",15004=>"위부터 시계 방향",
            15001=>"마나 전부 방출",15002=>"직선으로 연결",15003=>"직각으로 연결",15004=>"전류를 반씩 나눔",
            15101=>$"전류 +{d.value} · 한 번만",
            15102=>"누르면 열린 쪽 전환",15103=>$"다음 장비 +1회 · {d.value}%",
            15104=>$"전류 {d.value} · 무기 한 번 더",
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
            _ when HasRoll(d.id)=>$"피해 {DamageRange(d,value-d.value)}",
            EffectKey.Block or EffectKey.Crescent=>$"기본 방어도 {value}",
            EffectKey.Weaken=>$"적 공격력 -{value}",
            EffectKey.MassWeaken=>$"모든 적 공격력 -{value}",
            EffectKey.RowBlockBonus=>$"방어도 +{value}",
            EffectKey.AdjacentAttackBonus or EffectKey.ColumnAttackBonus=>$"첫 직격 피해 +{value}",
            EffectKey.Burn=>$"화상 {value} × {d.duration}턴",
            _=>$"기본 피해 {value}"
        };

        static string Trait(ItemRecord data,bool plus) => data.FamilyId switch {
            11001=>plus?"연속 베기 +4":"연속 베기 +2",
            11002=>plus?"다음 내 턴까지 여운":"이번 턴에만 여운",
            11003=>plus?"첫 방어 관통 시 그로기 +2":"방어 관통",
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
                    11011=>"화살이 빈칸을 2칸 이상 지나면 발동",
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
                else if(item.Awakened)note="마나 2 기준  ·  실제 피해는 소모한 마나에 따라 달라져요.";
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
