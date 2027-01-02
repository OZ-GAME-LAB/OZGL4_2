using System.Collections.Generic;
using System.Linq;
using OZGL4.BattleCore;
using UnityEngine;

namespace GameLab.UI
{
    internal sealed partial class BattleGuide
    {
        void ReactionRows(BattlePack.Outcome after)
        {
            if (after == null) return;
            if (after.ReactionDamage + after.ReactionBlocked > 0)
                forecast.Row("즉시 반격", $"방어 -{after.ReactionBlocked}  체력 -{after.ReactionDamage}");
            if (after.EnemyDamage is int damage)
            {
                string cost = after.ManaLoss > 0 ? $"  마나 -{after.ManaLoss}" : "";
                forecast.Row("이대로 턴 종료", (damage > 0 ? $"체력 -{damage}" : "피해 없음") + cost);
            }
        }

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
                    forecast.Begin(entry,sample,entry.cost,choice:root?root.ItemStyle:ItemTipStyle.C);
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
                    forecast.Begin(entry,item,-1,choice:root?root.ItemStyle:ItemTipStyle.C);
                    forecast.Blocked(pack.BindingHint(item),pack.BindingName(item));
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
            // 기계기사가 장비를 직접 누르면 연쇄 전용이다. 직접 사용 시에만 생기는 절단과 할인은 넣지 않는다.
            if(pack.CoreOnly(item))
            {
                forecast.Inspect(entry,item,root?root.ItemStyle:ItemTipStyle.C,"맥동 코어에 연결해 발동하세요.",
                    warning:true,bowCells:d.Effect==EffectKey.WindBow?hit?.path.open??-1:-1);
                return;
            }
            int mana=plan==null || d.category==ItemCategory.Consumable || d.Effect==EffectKey.RemedyPouch ||
                (item.Awakened && player.CurrentMp<=0) ||
                (plan.steps.Count==0 && plan.cost==0) ? -1 : plan.cost;
            forecast.Begin(entry,item,mana,choice:root?root.ItemStyle:ItemTipStyle.C);
            ReactionRows(projected);
            if(hit?.beat.discount==true && mana>=0)forecast.ManaDiscount(pack.RawMana(item));
            if(projected?.Steps.Count>0)
            {
                var step=projected.Steps[0];
                // 충전은 다음 장비에 적용되므로 현재 타격 수치와 분리한다.
                foreach(var set in step.Links.Where(g=>g.Record.id is 13015 or 13016 or 13020 or 13024)
                    .GroupBy(g=>g.Record.id))
                {
                    int armed=set.Count()-(hit?.links.Count(g=>g.Record.id==set.Key)??0);
                    if(armed>0)forecast.Charging(set.Last(),armed,Badge(set.Last()));
                }
            }
            if(plan is { MissingMana:>0 })
                forecast.Warning($"마나 {plan.MissingMana} 부족 · 현재 {player.CurrentMp} / 필요 {plan.cost}");
            if(d.id==13015)forecast.OpalRule();
            if(d.category==ItemCategory.Consumable)
            {
                if(d.Effect==EffectKey.Heal && player.CurrentHp>=player.MaxHp)forecast.Warning("체력이 가득 차 회복 없이 소모됩니다.");
                else if(d.Effect==EffectKey.Mana && player.CurrentMp>=player.MaxMp)forecast.Warning("마나가 가득 차 회복 없이 소모됩니다.");
            }
            if (projected?.BossIncoming is int risk && source is { IntentHidden:false } &&
                (projected.ForcedEnd || risk != source.ItemTarget.IncomingDamage || projected.Block != player.CurrentBlock))
                forecast.Row(projected.ForcedEnd ? "강제 종료 시 피해" : "턴 종료 시 피해",
                    Mathf.Max(0, risk - projected.Block).ToString());
            if (projected?.Turn != null && slot > 0 && projected.Targets[slot].Hp == 0)
            {
                if (projected.Turn.Role(slot) == OZGL4.Monsters.BossAlly.Scale) forecast.Row("비늘 제단", "보호막 +14");
                if (projected.Targets[0].Damage > 0) forecast.Row("본체 피해", projected.Targets[0].Damage.ToString());
            }
            if (pack.IsBerserker && d.FamilyId==11007)
                forecast.Rule.text="분노를 모두 써서 피해를 늘립니다. 3칸을 쓰면 턴당 한 번 마나를 1 돌려받습니다."+
                    (item.Enhancement>0?" 3칸을 쓸 때마다 1칸이 남습니다.":"");

            if(plan==null)
            {
                Passive(item,pack,slot);
                return;
            }
            // 체력이 가득 차서 쓸 수 없어도 주머니에 몇 병이 남았는지는 보여 준다.
            if(d.Effect==EffectKey.RemedyPouch)
                forecast.Row("남은 회복약",$"{item.Bottles} / {d.value}병");
            if(hit!=null && d.id==11024 && pack.StonesReady){
                var outcomes=prediction.Outcomes.Where(o=>o.StoneUsed).OrderBy(o=>o.StoneRoll).ToArray();
                if(outcomes.Length==3)
                {
                    // 적의 방어, 남은 체력, 보석과 그로기 누적을 반영한 각 갈래의 실제 예측값.
                    int current=pack.Condition(slot).Stagger;
                    string Groggy(BattlePack.TargetForecast result)
                    {
                        if(result.Hp==0)return "처치";
                        if(pack.Condition(slot).Exposed)return "기절 중";
                        if(result.Condition.Exposed)return "기절";
                        return "+"+Mathf.Max(0,result.Condition.Stagger-current);
                    }
                    var targets=outcomes.Select(o=>o.Targets[slot]).ToArray();
                    forecast.Stones(targets.Select(t=>t.Damage.ToString()).ToArray(),targets.Select(Groggy).ToArray());
                    var opal=outcomes[0].Steps[0].Links.FirstOrDefault(g=>g.Record.id==13015 && !hit.links.Contains(g));
                    if(opal!=null)forecast.Row(opal.Record.displayName,"파랑을 뽑으면 충전",Badge(opal));
                }
                Links(hit.links);
                Links(spentLinks,true);
                forecast.Note("두 번째부터",$"피해 {7+item.Enhancement} · 그로기 +1");
                if(!plan.Valid && plan.MissingMana==0)forecast.Warning(ItemText.Failure(plan.error));
                forecast.FinishBody();
                return;
            }
            if(hit!=null)Weapon(item,pack,hit,slot);
            if(!plan.Valid && plan.MissingMana==0){
                forecast.End(ItemText.Failure(plan.error),warning:true);
                return;
            }
            if(hit!=null){
                forecast.FinishBody();
                return;
            }
            if(plan.MissingMana>0 && d.Effect is EffectKey.BladeWheel or EffectKey.PulseCore){
                if(d.Effect==EffectKey.BladeWheel){
                    forecast.Candidates(plan.Options,Badge);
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
                    if(count>visible)forecast.Note($"그 외 장비 {count-visible}개");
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
                    forecast.Armor(amount,guard,links.Sum(InventoryActions.BaseAmount),player.CurrentBlock);
                    Links(links);
                    Links(spentLinks,true);
                    forecast.FinishBody();
                    break;
                case EffectKey.RemedyPouch:
                case EffectKey.Heal:
                    if(d.Effect==EffectKey.RemedyPouch)amount=item.HealPerBottle;
                    int hp=player.CurrentHp;
                    int next=projected?.Hp??Mathf.Min(player.MaxHp,hp+amount);
                    forecast.Recovery("체력",hp,next,amount);
                    break;
                case EffectKey.Mana:
                    int mp=player.CurrentMp;
                    int after=projected?.Mp??Mathf.Min(player.MaxMp,mp+amount);
                    forecast.Recovery("마나",mp,after,amount);
                    break;
                case EffectKey.Ember:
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
            string origin="기본";
            var beat=hit.beat;
            if(d.Effect==EffectKey.WindBow && hit.path.open>0)
                forecast.Bonus($"빈칸 {hit.path.open}개",hit.path.open);
            if(d.Effect==EffectKey.Censer)
                forecast.Row("화상",pack.Condition(slot).Burn>0?"1회 즉시 발동":"불붙은 적 필요");
            if(d.FamilyId==11007 && !pack.IsBerserker && pack.Rage(item)>0)
                forecast.Bonus($"분노 {pack.Rage(item)}겹",pack.Rage(item)*2);
            switch(d.id)
            {
                case 11018:
                    forecast.Dagger(beat.face,pack.CanFlip);
                    power=beat.face+item.Enhancement;
                    origin=beat.face==3?"두 번째부터":pack.CanFlip?$"단검 눈 {beat.face}":$"뒤집힌 눈 {beat.face}";
                    if(pack.CanFlip)forecast.Row("다른 무기로 먼저 맞히면",$"기본 피해 {10-beat.face+item.Enhancement}");
                    break;
                case 11019:
                    if(beat.cut!=null)forecast.Cut(beat.cut,Badge(beat.cut));
                    else forecast.Note("절단할 소모품 없음");
                    break;
                case 11020:if(beat.bonus>0)forecast.Bonus("이번 턴 첫 타",beat.bonus);break;
                case 11023:if(beat.burn>0)forecast.Row("약화에 불붙이기",$"화상 {beat.burn} × 2턴");break;
                case 11024:forecast.SpentStone();origin="두 번째부터";break;
                case 11025:
                    forecast.Meal(beat.meal,beat.firstMeal);
                    if(beat.firstMeal)forecast.MealRow(beat.meal);
                    else forecast.Note("첫 공격 효과 사용함");
                    break;
                case 11026:if(beat.block>0)forecast.Row("마지막 마나","보호막 +4");break;
                case 11027:if(beat.layers>0)forecast.Bonus($"벽에 닿은 칸 {beat.layers}개",beat.layers);break;
                case 11029:if(beat.splinter>0)forecast.Row("양옆 적",$"각각 피해 {beat.splinter}");break;
                case 11030:if(beat.layers>0)forecast.Bonus($"잔열 {beat.layers}겹",beat.layers*2);break;
                case 11031:if(beat.layers>0)forecast.Bonus($"반격 {beat.layers}겹",beat.layers*2);break;
                case 11034:
                    forecast.Dice(beat.dice,pack.RawMana(item));
                    power=beat.dice.Power+item.Enhancement;
                    origin=$"빨간 눈 {beat.dice.red}";
                    break;
            }
            forecast.Sum("피해",power,hit.power,origin);
            if(projected!=null)
            {
                var target=projected.Targets[slot];
                if(target.Damage!=hit.power || target.Extra>0)
                    forecast.Row("대상 체력 감소",target.Extra>0?$"{target.Damage} · 추가 피해 {target.Extra} 포함":target.Damage.ToString(),null,true);
            }
            bool lethal=hit.damage>=battle.Enemies[slot].Hp;
            if (hit.traitDamage>0)
                forecast.Bonus(hit.early?"끓는 피 2칸 · 3칸 효과":hit.furyUsed>0?$"끓는 피 {hit.furyUsed}칸":pack.TraitName,hit.traitDamage);

            if (hit.ignoreGuard>0 && !hit.pierce) forecast.Row("틈새 베기",$"방어 {hit.ignoreGuard}% 무시");
            if (hit.traitArmor>0) forecast.Row("연속 교대",$"보호막 +{hit.traitArmor}");
            if (projected!=null && pack.IsSuccubus && projected.Block>player.CurrentBlock && projected.Turn?.Role(slot)!=OZGL4.Monsters.BossAlly.Scale)
                forecast.Row("핏빛 장막",$"보호막 +{projected.Block-player.CurrentBlock}");

            if (projected!=null && projected.Hp>player.CurrentHp)
                forecast.Row(projected.Turn?.Role(slot)==OZGL4.Monsters.BossAlly.Flower?"수액":"피의 갈증",$"체력 +{projected.Hp-player.CurrentHp}");
            if (projected!=null && !item.Awakened && (hit.traitDamage>0 || hit.traitStagger>0))
                forecast.Row(hit.furyUsed==3 && projected.Mp>player.CurrentMp-projected.ManaSpent?"마나 1 회복 후":"사용 후 마나",$"{player.CurrentMp} → {projected.Mp}");
            if(!pack.Condition(slot).Exposed && !lethal)
            {
                int bonus=hit.links.Sum(i=>i.Record.id is 13016 or 13021?2:
                    i.Record.Effect==EffectKey.WedgeAmber?i.Record.value:0);
                if(hit.traitStagger>0){forecast.Stun(pack.TraitName,hit.traitStagger);bonus+=hit.traitStagger;}
                if(hit.spellBonus){forecast.Stun("마력 공명",2);bonus+=2;}
                if(hit.resonates){forecast.Stun("울림",2);bonus+=2;}
                if(d.id==11025 && beat.firstMeal && beat.meal==ItemCategory.Gem)bonus+=2;
                if(d.id==11031 && beat.layers>0){forecast.Stun("반격",beat.layers);bonus+=beat.layers;}
                if(hit.path.ExtraStagger>0){forecast.Stun("변환문",hit.path.ExtraStagger,Badge(hit.path.gate));bonus+=hit.path.ExtraStagger;}
                int total=hit.TotalStagger;
                int gained=(projected?.Targets[slot].Condition.Stagger??0)-pack.Condition(slot).Stagger;
                if(gained>total)
                {
                    forecast.Stun("추가 누적",gained-total);
                    bonus+=gained-total;
                    total=gained;
                }
                forecast.Stagger(total,bonus);
            }
            if(d.id==11016)
            {
                int strength=pack.PickStrength(item);
                string hint=$"모은 힘 {strength} / {BattlePack.MaxPickStrength}";
                if(hit.strength>0)forecast.Bonus(hint,hit.strength);
                else forecast.Row(hint,strength>0?"첫 타 사용함":"첫 타 보너스 없음");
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
                forecast.Charge(mp);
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
            if(hit.bowBonus)forecast.Bonus("첫 사격 강화",2);
            if(hit.combo)forecast.Bonus("연속 베기",item.Enhancement>0?4:2);
            if(pack.Echo>0 && !ItemLinks.LeavesEcho(item))forecast.Bonus($"여운 {pack.Echo}겹",pack.EchoDamage);
            Links(hit.links,ignoreStagger:lethal || pack.Condition(slot).Exposed);
            forecast.Balance(power,hit);
            Links(spentLinks,true);
            if(projected?.Steps.Count>0)
                foreach(var other in projected.Steps[0].Links)
                    if(other.Record.id is 11021 or 13017 or 13019)forecast.Source(other,1,Badge(other));
            if(hit.path.prism!=null)forecast.Source(hit.path.prism,1,Badge(hit.path.prism));
            if(hit.path.gate!=null && !lethal && hit.path.Effect is ItemLinks.Passage.Burn or ItemLinks.Passage.Weaken)
                forecast.Row(hit.path.gate.Record.displayName,hit.path.Effect==ItemLinks.Passage.Burn?"화상 2 × 2턴":"적 공격력 −3 · 1턴",Badge(hit.path.gate));
            if(ItemLinks.LeavesEcho(item))
            {
                var pearl=pack.Inventory.Items.FirstOrDefault(g=>g.Record.Effect==EffectKey.EchoPearl && ItemLinks.Touches(g,item));
                if(pearl!=null)forecast.Row("메아리 진주 연계",$"여운 {pack.Echo} / 3",Badge(pearl),true);
            }
            var condition=pack.Condition(slot);
            if(condition.Exposed)forecast.Row("기절 상태","피해 ×1.5");
            else if(!lethal && (projected?.Targets[slot].Condition.Exposed??(condition.Stagger+hit.TotalStagger>=OZGL4.Monsters.MonsterCondition.Threshold)))
                forecast.Row("기절","다음 행동 차단");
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

        void Links(IReadOnlyList<BagItem> links,bool used=false,bool ignoreStagger=false)
        {
            if(links.Count==0)return;
            foreach(var group in links.GroupBy(i=>(i.Record.id,i.Enhancement)))
            {
                var first=group.First();
                if(ignoreStagger && first.Record.id is 13013 or 13016 or 13021)continue;
                forecast.Source(first,group.Count(),Badge(first),used);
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
            forecast.FinishBody();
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
                    else {
                        forecast.Row(chosen.Record.displayName,pack.Spent(item)?"이번 턴 사용함":$"첫 직격 피해 +{d.value}",Badge(chosen));
                        forecast.FinishBody();
                    }
                    return;
                // 코어에 이어지지 않은 공명관도 옆에 놓인 보석 수를 보여 준다.
                case EffectKey.ResonancePipe:
                    int gems=ItemLinks.Resonators(bag,item,pack.Captured);
                    if(gems==0)forecast.End("인접한 보석 없음","상하좌우에 보석 필요",true);
                    else forecast.End($"인접한 보석 {gems}개",$"다음 무기 · 방패 +{ItemLinks.Resonance(bag,item,pack.Captured)}");
                    return;
                // 코어에 이어지지 않은 과열관은 수치가 줄어드는 규칙을 보여 준다.
                case EffectKey.OverheatPipe:forecast.End($"바로 다음 칸 +{d.value}","한 칸마다 −1");return;
                case EffectKey.Moonwell:forecast.End("마나 상한",player.MaxMp.ToString());return;
                case EffectKey.Feather:forecast.End("전투 시작 조건",ItemLinks.HasSpace(bag,item)?"인접 빈칸 있음":"인접 빈칸 필요");return;
            }
            if(d.id==ItemLinks.PrismId || d.id==13021){
                if(shots.Count>0)forecast.Row(shots[0].weapon.Record.displayName,d.id==13021?"그로기 +2":"경로 전환");
                forecast.End(d.id==ItemLinks.PrismId?"굴절 경로":"변환된 화살",pack.UsedLink(d.id)?"이번 턴 사용함":shots.Count==0?"연결 안 됨":$"{shots.Count}개 연결");
                return;
            }
            if(d.id==Gauntlet.FadedShard){forecast.FinishBody();return;}
            if(d.category==ItemCategory.Gem)
            {
                var links=d.Effect==EffectKey.RowBlockBonus?partners.Where(ItemLinks.Shield).ToList():partners;
                if(links.Count>0)forecast.Row(string.Join("  ·  ",links.Take(3).Select(i=>i.Record.displayName))+
                    (links.Count>3?$" 외 {links.Count-3}개":""));
                if(d.Effect==EffectKey.TwinRuby){TwinStatus(item,pack);return;}
                if(d.id==13017 && !bag.Items.Any(gear=>gear.Record.id is 11030 or 12010 && !pack.IsBound(gear)))
                {
                    forecast.End("잔열을 모을 장비가 없습니다.",warning:true);
                    return;
                }
                if(d.id is 13015 or 13016 or 13017 or 13019 or 13020 or 13024){
                    string bonus=d.id switch{
                        13015=>"마나 −1",13016=>"그로기 +2",13017=>"잔열 +1",13019=>"여운 +1",13020=>"피해 +4",_=>"피해 +3"
                    };
                    if(links.Count==0 && !pack.Charged(item) && !pack.UsedLink(d.id))
                    {
                        string need=d.id switch {
                            13015=>"대각선에 무기 필요",13016=>"가로줄에 방패 · 세로줄에 무기",
                            13017=>"옆에 잿빛 향로 필요",13019=>"같은 세로줄에 무기 필요",
                            13020=>"마주 보는 무기 두 개 필요",_=>"옆에 소모품과 무기 필요"
                        };
                        forecast.End("연결 안 됨",need,true);
                        return;
                    }
                    string state=pack.Charged(item)?"충전됨":pack.UsedLink(d.id)?"이번 턴 사용함":"조건 대기";
                    forecast.End(state,bonus);
                    return;
                }
                if(links.Count==0)
                {
                    forecast.End("연결 안 됨",d.Effect==EffectKey.RowBlockBonus?"같은 가로줄에 방패 필요":
                        d.Effect==EffectKey.ColumnAttackBonus?"같은 세로줄에 무기 필요":
                        d.Effect==EffectKey.EchoPearl?"마법봉 또는 지팡이 필요":"인접한 직격 무기 필요",true);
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
                    EffectKey.WedgeAmber when slot<0 || pack.Condition(slot).Stagger is <1 or >=10=>"대상 그로기 1~9 필요",
                    EffectKey.WedgeAmber=>"그로기 +2",
                    EffectKey.RowBlockBonus=>$"보호막 +{InventoryActions.BaseAmount(item)}",
                    _=>$"피해 +{InventoryActions.BaseAmount(item)}"
                };
                forecast.End($"{links.Count}개 연계",effect);
                return;
            }
            forecast.FinishBody();
        }
    }
}
