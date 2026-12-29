using System.Collections.Generic;
using System.Linq;
using OZGL4.BattleCore;
using UnityEngine;

namespace GameLab.UI
{
    internal sealed partial class BattleGuide
    {
        static string Change(int from,string to,bool gain=false) =>
            $"{from}  <size=84%>→</size>  <color={(gain?"#86DAD1":"#FFAC8D")}>{to}</color>";

        void DrawInspection()
        {
            var entry=inspected;
            var item=entry.source;
            var pack=battle.Pack;
            if(item==null || pack==null)
            {
                var data=entry.definition.Data;
                bool attack=data.Effect is EffectKey.PhysicalDamage or EffectKey.Pierce;
                if(attack && selected>=0 && player.CanUseMp(entry.cost)){
                    var target=battle.Enemies[selected];
                    int damage=battle.Statuses.ModifyPlayerDamage(entry.magnitude);
                    demoDamage=source?.PreviewHit(target.Slot,damage)??Mathf.Min(damage,target.Hp);
                }
                if(forecast && status.ItemTips && BattleItemTip.Resolve(entry) is { } sample){
                    forecast.Begin(entry,sample,entry.cost);
                    forecast.Row(attack?$"기본 피해 {entry.magnitude}":ItemText.Compact(data));
                    forecast.FinishBody();
                }
                return;
            }
            var d=item.Record;
            if (pack.IsBound(item))
            {
                if (forecast && status.ItemTips)
                {
                    forecast.Begin(entry,item,-1);
                    forecast.Rule.text = BattlePack.VineHint;
                    forecast.Row("덩굴 봉인", "사용 불가");
                    forecast.FinishBody();
                }
                return;
            }
            var enemy=selected>=0?battle.Enemies[selected]:null;
            int slot=enemy?.Slot??-1;
            // 단일 결과만 적 명패에 반영
            // var plan=ItemLinks.CanUse(d)?pack.Preview(item,slot):null;
            // if(hit!=null && plan is {Valid:true})plates[selected].Predict(hit.damage);
            var prediction=ItemLinks.CanUse(d)?pack.Forecast(item,slot):null;
            var plan=prediction?.Plan;
            if(prediction?.Outcomes.Count==1)projected=prediction.Outcomes[0];
            PrepareLinks(item,pack,slot);
            bool drawTip=forecast && status.ItemTips;
            bool projectile=d.Effect is EffectKey.WindBow or EffectKey.SteelCrossbow;
            var hit=(drawTip || projectile) && enemy!=null && !enemy.IsDead && (ItemLinks.Direct(item)||d.Effect==EffectKey.Pierce)
                ?pack.Predict(item,slot):null;
            if(projectile || d.Effect==EffectKey.Gate || d.id is 13021 or ItemLinks.PrismId)PrepareShots(item,pack,slot,hit);
            PrepareRelay(item,pack,slot,prediction);
            if(!drawTip)return;
            if(relay!=null){RelayTip(entry);return;}
            int mana=plan==null || d.Effect==EffectKey.RemedyPouch ||
                (item.Awakened && player.CurrentMp<=0) ||
                (plan.steps.Count==0 && plan.cost==0) ? -1 : plan.cost;
            forecast.Begin(entry,item,mana);
            // 직접 누를 수 없는 장비의 발동 방법 안내
            if (pack.CoreOnly(item)) forecast.Row("맥동 코어로만 발동");
            if (projected?.BossIncoming is int risk && source is { IntentHidden:false } &&
                (projected.ForcedEnd || risk != source.ItemTarget.IncomingDamage || projected.Block != player.CurrentBlock))
                forecast.Row(projected.ForcedEnd ? "강제 종료 시 피해" : "턴 종료 시 피해",
                    Mathf.Max(0, risk - projected.Block).ToString());
            if (projected?.Turn != null && slot > 0 && projected.Targets[slot].Hp == 0)
            {
                if (projected.Turn.Role(slot) == OZGL4.Monsters.BossAlly.Scale) forecast.Row("비늘 제단", "방어도 +14");
                if (projected.Targets[0].Damage > 0) forecast.Row("본체 피해", projected.Targets[0].Damage.ToString());
            }
            if (pack.IsBerserker && d.FamilyId==11007)
                forecast.Rule.text=item.Enhancement>0
                    ? "쌓은 분노를 모두 씁니다.\n한 칸당 피해 +10% (최소 2).\n3칸을 쓰면 1칸이 남습니다."
                    : "쌓은 분노를 모두 씁니다.\n한 칸당 피해 +10% (최소 2).\n3칸을 쓰면 마나 1을 돌려받습니다.";

            if(plan==null)
            {
                Passive(item,pack,slot);
                return;
            }
            if(hit!=null && d.id==11024 && pack.StonesReady){
                for(int i=1;i<=3;i++){
                    var pair=BattlePack.Stone(i);
                    var result=prediction.Outcomes.FirstOrDefault(o=>o.StoneRoll==i && o.StoneUsed);
                    var name=i==1?"파랑":i==2?"금빛":"빨강";
                    string number=result!=null?$"피해 {result.Targets[slot].Damage}":$"기본 {pair.power+item.Enhancement}";
                    forecast.Row($"{name}  1/3",$"{number} · 그로기 {pair.stagger}");
                }
                forecast.FinishBody();
                return;
            }
            if(hit!=null && d.category==ItemCategory.Weapon)Weapon(item,pack,hit,slot);
            if(!plan.Valid && plan.MissingMana==0){
                forecast.End(plan.error,"",true,true);
                return;
            }
            if(hit!=null){
                forecast.FinishBody();
                return;
            }
            if(plan.MissingMana>0 && d.Effect is EffectKey.BladeWheel or EffectKey.PulseCore){
                if(d.Effect==EffectKey.BladeWheel){
                    foreach(var group in plan.Options){
                        var weapon=group.First();
                        forecast.Row(weapon.Record.displayName,Chance(plan.Options.Count),Badge(weapon),true);
                    }
                    forecast.End($"무기 {plan.Options.Count}종",plan.WheelBonus==0?"기본 피해":$"직격 피해 +{plan.WheelBonus}%");
                }else{
                    // int count=plan.steps.Count;
                    // 복제관으로 두 번 발동하는 장비도 한 줄로 보여 준다.
                    var linked=plan.steps.Distinct().ToList();
                    int count=linked.Count;
                    // const int visible=5;
                    const int visible=RelayRows;
                    // foreach(var step in plan.steps.Take(visible))
                    foreach(var step in linked.Take(visible))
                        forecast.Row(step.Record.displayName,"연결됨",Badge(step),true);
                    // if(count>visible)forecast.Row($"외 {count-visible}개");
                    // 발동할 수 있는 장비가 없으면 모자란 마나를 알려 준다.
                    if(count==0){forecast.End(plan.error,"",true,true);return;}
                    forecast.FinishBody();
                }
                return;
            }
            int amount=InventoryActions.BaseAmount(item);
            switch(d.Effect)
            {
                case EffectKey.Block:
                case EffectKey.Crescent:
                    var links=new List<BagItem>();
                    int guard=pack.Guard(item,links);
                    Links(links);
                    Links(spentLinks,true);
                    forecast.End($"방어도 +{guard}",Change(player.CurrentBlock,(player.CurrentBlock+guard).ToString(),true));
                    break;
                case EffectKey.RemedyPouch:
                case EffectKey.Heal:
                    int hp=player.CurrentHp;
                    int next=projected?.Hp??Mathf.Min(player.MaxHp,hp+amount);
                    forecast.End(hp==next?"최대 체력":$"체력 +{next-hp}",Change(hp,next.ToString(),true));
                    break;
                case EffectKey.Mana:
                    int mp=player.CurrentMp;
                    int after=Mathf.Min(player.MaxMp,mp+amount);
                    forecast.End(mp==after?"최대 마나":$"마나 +{after-mp}",Change(mp,after.ToString(),true));
                    break;
                case EffectKey.Burn:
                    forecast.End(Target(selected),$"화상 {InventoryActions.BaseAmount(item)} × {d.duration}턴");
                    break;
                case EffectKey.Weaken:
                case EffectKey.MassWeaken:
                    forecast.End(d.Effect==EffectKey.MassWeaken?"적 전체":Target(selected),$"공격력 -{amount}");
                    break;
                default:
                    forecast.End(BattlePack.NeedsTarget(item)?Target(selected):"나",ItemText.Compact(d));
                    break;
            }
        }

        void Weapon(BagItem item,BattlePack pack,BattlePack.Strike hit,int slot)
        {
            var d=item.Record;
            if(item.Awakened && player.CurrentMp<=0)
            {
                forecast.Row("기본 피해","남은 마나에 따라 결정");
                return;
            }
            int power=InventoryActions.AttackPower(item,player.CurrentMp);
            string stat=d.Effect switch {
                EffectKey.WindBow=>$"빈칸 {hit.path.open}개  <color=#FFDB98>+{hit.path.open}</color>",
                EffectKey.Censer=>pack.Condition(slot).Burn>0?"화상 추가 발동":"화상 없음",
                _ when d.FamilyId==11007=>$"분노 {pack.Rage(item)} / 3",
                _ when hit.stagger>0=>$"그로기 +{hit.stagger}",
                _=>""
            };
            var beat=hit.beat;
            switch(d.id){
                case 11018: power=beat.face+item.Enhancement;
                    if(pack.CanFlip)forecast.Row("다른 무기로 먼저 맞히면",$"피해 {10-beat.face+item.Enhancement}");
                    break;
                case 11019:forecast.Row(beat.cut==null?"날 사이가 비어 있음":beat.cut.Record.displayName,beat.cut==null?"절단 없음":"절단 시 피해 +8");break;
                case 11020:if(beat.bonus>0)forecast.Row("이번 턴 첫 타","피해 +4");break;
                case 11023:if(beat.burn>0)forecast.Row("약화에 불붙이기",$"화상 {beat.burn} · 2턴");break;
                case 11025:
                    if(beat.firstMeal)forecast.Row("마지막 먹이",beat.meal switch {
                        ItemCategory.Weapon=>"무기 · 피해 +3",ItemCategory.Armor=>"방어구 · 방어도 +3",
                        ItemCategory.Gem=>"보석 · 그로기 +2",null=>"없음 · 피해 +1",_=>"약화 2 · 1턴"
                    });
                    break;
                case 11026:if(beat.block>0)forecast.Row("마지막 마나","방어도 +4");break;
                case 11027:forecast.Row($"벽에 닿은 칸 {beat.layers}개",$"피해 +{beat.layers}");break;
                case 11029:if(beat.splinter>0)forecast.Row("양옆 적",$"각각 피해 {beat.splinter}");break;
                case 11030:forecast.Row($"잔열 {beat.layers}겹",$"피해 +{beat.layers*2}");break;
                case 11031:forecast.Row($"반격 {beat.layers}겹",$"피해 +{beat.layers*2}");break;
                case 11034:
                    var dice=beat.dice;
                    power=dice.Power+item.Enhancement;
                    forecast.Row($"빨강 {dice.red} · 상아 {dice.ivory}",$"{dice.Name}  {dice.Power} ÷ {dice.Mana} = {dice.Power/(float)dice.Mana:0.##}");
                    break;
            }
            forecast.Row($"기본 피해 {power}",stat);
            bool lethal=hit.damage>=battle.Enemies[slot].Hp;
            if (hit.traitDamage>0)
                forecast.Row(hit.furyUsed>0?$"끓는 피  {hit.furyUsed}칸":pack.TraitName,$"피해 +{hit.traitDamage}");
            if (hit.traitStagger>0) forecast.Row(pack.TraitName,$"그로기 +{hit.traitStagger} 포함");
            if (hit.ignoreGuard>0 && !hit.pierce) forecast.Row("틈새 베기",$"방어 {hit.ignoreGuard}% 무시");
            if (hit.traitArmor>0) forecast.Row("연속 교대",$"방어도 +{hit.traitArmor}");
            if (projected!=null && pack.IsSuccubus && projected.Block>player.CurrentBlock && projected.Turn?.Role(slot)!=OZGL4.Monsters.BossAlly.Scale)
                forecast.Row("핏빛 장막",$"방어도 +{projected.Block-player.CurrentBlock}");
            if (hit.spellBonus) forecast.Row("마력 공명","그로기 +2 포함");
            if (projected!=null && projected.Hp>player.CurrentHp)
                forecast.Row(projected.Turn?.Role(slot)==OZGL4.Monsters.BossAlly.Flower?"수액":"피의 갈증",$"체력 +{projected.Hp-player.CurrentHp}");
            if (projected!=null && !item.Awakened && (hit.traitDamage>0 || hit.traitStagger>0))
                forecast.Row(hit.furyUsed==3?"마나 1 회복 후":"남은 마나",$"{player.CurrentMp} → {projected.Mp}");
            if(hit.resonates)forecast.Row("울림 발동","그로기 +2 포함");
            if(d.id==11016)
            {
                int strength=pack.PickStrength(item);
                forecast.Row($"모은 힘 {strength} / {BattlePack.MaxPickStrength}",hit.strength>0?$"첫 타 피해 +{hit.strength}":
                    strength>0?"첫 타 사용함":"첫 타 보너스 없음");
                if(strength<BattlePack.MaxPickStrength){
                    int gain=pack.PickGain(item);
                    forecast.Row("다음 턴 · 인접 보석",gain>0?$"힘 +{gain}":"힘 증가 없음");
                }
                var status=pack.Condition(slot);
                bool target=pack.MiningTarget(item,slot);
                int chance=target && hit.damage>0 ? pack.MiningChance(lethal,status.Exposed) : 0;
                string state=!pack.HasMiningSpace?"가방이 가득 차서 채굴 불가":
                    !target?"채굴 대상 아님":
                    hit.damage<=0?"직접 피해 필요":
                    chance==100?"처치 · 보석 1개 확정":
                    chance>0?$"그로기 · 보석 {chance}%":
                    status.Stagger+hit.TotalStagger>=10?$"다음 타격부터 {BattlePack.StaggerMiningChance}%":"처치 또는 그로기 필요";
                forecast.Row("채굴",state);
            }
            if(item.Awakened)
            {
                int mp=player.CurrentMp;
                if(mp>0)forecast.Row(mp>=Gauntlet.SnapMana?"강화 공격":"일반 공격",$"마나 {mp} → {projected?.Mp??0}");
            }
            else if(d.id==Gauntlet.Id)
            {
                int next=item.Kills+1;
                int gain=Gauntlet.Power(next)-d.value;
                forecast.Row($"직접 처치 {item.Kills} / {Gauntlet.MaxKills}",item.Kills>=Gauntlet.MaxKills?"성장 완료":
                    !pack.CanGrow(item,slot)?"이번 전투 성장 마감":
                    lethal && projected!=null?$"다음 피해 {power} → {power+gain}":
                    Gauntlet.Evolves(next)?$"다음 처치 시 {Gauntlet.Name(next)}":$"처치 시 피해 +{gain}");
            }
            if(hit.bowBonus)forecast.Row("첫 사격 강화","피해 +2");
            if(hit.combo)forecast.Row("연속 베기",item.Enhancement>0?"피해 +4":"피해 +2");
            if(pack.Echo>0 && !ItemLinks.LeavesEcho(item))forecast.Row($"여운 {pack.Echo}겹",$"피해 +{pack.EchoDamage}");
            Links(hit.links);
            Links(spentLinks,true);
            if(ItemLinks.LeavesEcho(item))
            {
                var pearl=pack.Inventory.Items.FirstOrDefault(g=>g.Record.Effect==EffectKey.EchoPearl && ItemLinks.Touches(g,item));
                if(pearl!=null)forecast.Row("메아리 진주 연계",$"여운 {pack.Echo} / 3",Badge(pearl),true);
            }
            var condition=pack.Condition(slot);
            if(condition.Exposed)forecast.Row("기절 상태","피해 ×1.5");
            else if(!lethal && condition.Stagger+hit.TotalStagger>=10)forecast.Row("기절","다음 행동 차단");
            int reflect=source.ActiveEffects(slot).reflect*hit.damage/100;
            if(reflect>0 && hit.damage<battle.Enemies[selected].Hp)
                forecast.Row("반사 피해",$"<color=#FFAC8D>{Mathf.Max(0,reflect-player.CurrentBlock)}</color>");
        }

        Sprite Badge(BagItem gem)
        {
            foreach(var view in grid.Items)
                if(view.isActiveAndEnabled && view.entry.source==gem)return view.entry.icon;
            return gem.Data.Icon;
        }

        void Links(List<BagItem> links,bool used=false)
        {
            if(links.Count==0)return;
            foreach(var group in links.GroupBy(i=>i.Record.id))
            {
                var first=group.First();
                string label=first.Record.displayName+(group.Count()>1?$" ×{group.Count()}":"")+" 연계";
                if(used)
                {
                    forecast.Row(label,"이번 턴 사용함",Badge(first));
                    continue;
                }
                string linked=first.Record.id switch {
                    11021=>"여진 피해 +4",13015=>"마나 −1",13016 or 13021=>"그로기 +2 포함",
                    13017=>"잔열 +1",13019=>"다음 턴 여운 +1",13020=>"피해 +4",13024=>"피해 +3",
                    ItemLinks.PrismId=>"직각 굴절",_=>null
                };
                if(linked!=null){forecast.Row(label,linked,Badge(first),true);continue;}
                int bonus=group.Sum(i=>InventoryActions.BaseAmount(i));
                if(first.Record.Effect==EffectKey.WedgeAmber)
                {
                    forecast.Row(label,$"그로기 +{bonus} 포함",Badge(first),true);
                    continue;
                }
                forecast.Row(label,first.Record.Effect==EffectKey.RowBlockBonus?
                    $"방어도 +{bonus}":BattlePack.Repeats(inspected.source,first)?
                    $"직격마다 피해 +{bonus}":$"첫 직격 피해 +{bonus}",Badge(first),true);
            }
        }

        void Passage()
        {
            string[] weapons=new string[3];
            foreach(var (other,shot) in shots)
            {
                int row=Mathf.Min(shot.distance,3)-1;
                weapons[row]=weapons[row]==null?other.Record.displayName:"여러 무기";
            }
            forecast.PassageRules(weapons);
            forecast.End("처음 통과한 문만 발동합니다.",note:true);
        }

        void Passive(BagItem item,BattlePack pack,int slot)
        {
            var d=item.Record;
            var bag=pack.Inventory;
            switch(d.Effect)
            {
                case EffectKey.Gate:Passage();return;
                case EffectKey.GamblerDie:
                    var chosen=pack.ChosenWeapon(item);
                    if(chosen==null)forecast.End("서로 다른 직격 무기 2종 필요",note:true);
                    else forecast.End(chosen.Record.displayName,pack.Spent(item)?"이번 턴 사용함":$"첫 직격 피해 +{d.value}");
                    return;
                case EffectKey.Moonwell:forecast.End("턴당 마나 회복",$"+{pack.ManaRefill}");return;
                case EffectKey.Feather:forecast.End("첫 피격",ItemLinks.HasSpace(bag,item)?$"방어도 +{d.value}":"인접 빈칸 필요");return;
            }
            if(d.id==ItemLinks.PrismId || d.id==13021){
                if(shots.Count>0)forecast.Row(shots[0].weapon.Record.displayName,d.id==13021?"그로기 +2":"경로 전환");
                forecast.End(d.id==ItemLinks.PrismId?"굴절 경로":"변환된 화살",pack.UsedLink(d.id)?"이번 턴 사용함":shots.Count==0?"연결 안 됨":$"{shots.Count}개 연결");
                return;
            }
            if(d.id==Gauntlet.FadedShard){forecast.End("보석 조각","효과 없음");return;}
            if(d.category==ItemCategory.Gem)
            {
                var links=partners;
                if(links.Count>0)forecast.Row(string.Join("  ·  ",links.Take(3).Select(i=>i.Record.displayName))+
                    (links.Count>3?$" 외 {links.Count-3}개":""));
                if(d.Effect==EffectKey.TwinRuby){TwinStatus(item,pack);return;}
                if(d.id is 13015 or 13016 or 13017 or 13019 or 13020 or 13024){
                    string bonus=d.id switch{
                        13015=>"마나 −1",13016=>"그로기 +2",13017=>"잔열 +1",13019=>"여운 +1",13020=>"피해 +4",_=>"피해 +3"
                    };
                    string state=pack.Charged(item)?"충전됨":pack.UsedLink(d.id)?"이번 턴 사용함":links.Count==0?"연결 안 됨":"조건 대기";
                    forecast.End(state,bonus);
                    return;
                }
                int picks=links.Count(i=>BattlePack.Repeats(i,item));
                if(picks>0)
                {
                    int bonus=InventoryActions.BaseAmount(item);
                    if(links.Count>picks)forecast.Row("다른 무기",pack.Spent(item)?"이번 턴 사용함":$"첫 직격 피해 +{bonus}");
                    forecast.End("광맥 곡괭이",$"직격마다 피해 +{bonus}");
                    return;
                }
                string effect=d.Effect switch {
                    EffectKey.EchoPearl=>$"여운 {pack.Echo} / 3",
                    _ when pack.Spent(item)=>"이번 턴 사용함",
                    EffectKey.WedgeAmber when links.Count==0=>"인접 무기 필요",
                    EffectKey.WedgeAmber when slot<0 || pack.Condition(slot).Stagger is <1 or >=10=>"대상 그로기 1~9 필요",
                    EffectKey.WedgeAmber=>"그로기 +2",
                    EffectKey.RowBlockBonus=>$"방어도 +{InventoryActions.BaseAmount(item)}",
                    _=>$"피해 +{InventoryActions.BaseAmount(item)}"
                };
                forecast.End(links.Count==0?"연계 없음":$"{links.Count}개 연계",effect);
                return;
            }
            string label=d.id==16001?"봉인 기간":d.category==ItemCategory.Event?"이벤트":"연결 장치";
            forecast.End(label,ItemText.Compact(d));
        }
    }
}
