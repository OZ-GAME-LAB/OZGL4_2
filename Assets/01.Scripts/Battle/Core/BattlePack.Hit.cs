using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

using OZGL4.Monsters;

namespace OZGL4.BattleCore
{
    // 12/18 전찬우 추가 · 직격 예측과 실제 공격 계산 공유 · AI 확인 시 사용자에게 변경 안내
    public sealed partial class BattlePack
    {
        // 가방에 맡긴 첫 공격. 미리보기는 복사본에서만 소모한다.
        int borrowedPower;
        internal void LendAttack()=>borrowedPower=5;

        public sealed class Strike
        {
            public int power,damage,stagger;
            internal int beforeShield;
            internal ItemBeat beat;
            internal bool core;
            public ItemLinks.ProjectilePath path;
            public int TotalStagger => stagger + path.ExtraStagger;
            public bool pierce,magic,bowBonus;
            internal bool twin;
            internal bool amber, spellBonus, swap, resonance, early, chain;
            internal int ignoreGuard, traitArmor;
            internal int unmodifiedPower, furyUsed, traitDamage, traitStagger;
            public bool resonates;
            public int strength;
            public bool combo;
            public readonly List<BagItem> links=new();
        }

        bool Twin(BagItem gem,BagItem item) => !twinBonus && previous!=null &&
            previous.Record.FamilyId!=item.Record.FamilyId && ItemLinks.Touches(gem,item) && ItemLinks.Touches(gem,previous);

        // 12/19 전찬우 · 각성 타격별 실제 소모량 반영 · AI 확인 시 사용자에게 변경 안내
        // public Strike Predict(BagItem item,int slot,int percent=100)
        // 피해 예측은 각 대상의 준비 횟수만 복사해서 쓴다. 실제 자세는 소모하지 않는다.
        FishmanPattern.Contact Response(int slot, BagItem item) =>
            enemies.Fish == null || projection?.Targets[slot].Intercepted == true ||
            (projection != null && Condition(slot).SkipAction)
                ? FishmanPattern.Contact.Hit
                : enemies.Fish.Intercept(slot, item.Data.AttackStyle == AttackStyle.Melee);

        public Strike Predict(BagItem item,int slot,int percent=100,int mana=-1) =>
            Predict(item,slot,percent,mana,true,false,0,false);

        Strike Predict(BagItem item,int slot,int percent,int mana,bool manual,bool core,int stone,bool paid)
        {
            var d=item.Record;
            // var hit=new Strike { power=d.value+Math.Max(0,item.Enhancement-1),
            if (!paid && KnightState != null) slot = KnightState.Redirect(slot);
            int power=InventoryActions.AttackPower(item,mana<0?actor.CurrentMp:mana);
            var hit=new Strike { power=power,
                pierce=piercing || d.Effect==EffectKey.Pierce,
                magic=d.Effect is EffectKey.ArcaneDamage or EffectKey.Censer };
            if (!Alive(slot)) return hit;
            bool plus=item.Enhancement>0;
            bool fresh=!first.Contains(item);
            hit.stagger=d.FamilyId switch {
                11004=>4,11006 or 11007=>2,11009=>3,
                11015=>2,11017=>0,
                11010=>plus && fresh ? 7:6,11012=>plus && fresh ? 4:3,
                11013=>2,11014 or 14005=>0,_=>1
            };
            int used = mana >= 0 ? mana : item.Awakened ? actor.CurrentMp : ManaCost(item,core);
            hit.core = core;
            PredictForge(item,slot,hit,manual,stone,used,paid);
            power = hit.power;
            PredictGrowth(item,slot,hit);
            if (d.FamilyId==11001 && previous==item && slot==previousSlot && !swordBonus)
            {
                hit.power+=plus?4:2;
                hit.combo=true;
            }
            // if (d.id==11007) hit.power+=2*Rage(item);
            if (!IsBerserker && d.FamilyId==11007) hit.power+=2*Rage(item);
            if (d.Effect==EffectKey.Flail && !flailBonus) hit.power+=Math.Min(lastBlocked,plus?6:4);
            if (d.Effect is EffectKey.WindBow or EffectKey.SteelCrossbow)
            {
                var shot=ItemLinks.Shot(bag,item,Captured);
                hit.path=shot;
                if (d.Effect==EffectKey.WindBow)
                {
                    hit.bowBonus=fresh && plus && shot.open>=2;
                    hit.power+=shot.open+(hit.bowBonus?2:0);
                }
            }
            if (plus && d.FamilyId==11003 && fresh && HasGuard(slot)) hit.stagger+=2;
            if (!ItemLinks.LeavesEcho(item))
            {
                if (adventurer == 3 && !spellSpent && echo > 0 && d.category == ItemCategory.Weapon &&
                    item.Data.AttackStyle == AttackStyle.Melee)
                {
                    hit.stagger += 2;
                    hit.spellBonus = true;
                }
                hit.power+=EchoDamage;
                if (echoPlus) hit.stagger+=2;
            }
            if (!boosted) hit.power+=boost;
            hit.power+=borrowedPower;
            // 공명관을 지난 전류로 발동한 무기는 옆에 놓인 보석 수만큼 더 강하게 때린다.
            // 과열관을 지난 전류라면 남은 열만큼 더 강하게 때린다.
            if (ItemLinks.Direct(item)) hit.power+=tuned+heated;
            foreach(var (die,weapon) in rolls)
            {
                if(weapon!=item || spent.Contains(die) || BoundByTree(die))continue;
                hit.power+=die.Record.value;
                hit.links.Add(die);
            }
            if (ItemLinks.Direct(item))
            {
                foreach (var gem in bag.Items)
                {
                    if(gem.Record.category!=ItemCategory.Gem || freshGems.Contains(gem) || BoundByTree(gem) || SpentFor(gem,item))continue;
                    if(gem.Record.Effect==EffectKey.TwinRuby && !hit.twin && Twin(gem,item))hit.twin=true;
                    else if(!Boosts(gem,item))continue;
                    hit.power+=InventoryActions.BaseAmount(gem);
                    hit.links.Add(gem);
                }
            }
            // 12/26 전찬우 · 장비와 연계 계산 후, 영구 강화와 적 보정 전 한 번만 적용. AI 검토 시 사용자에게 공유.
            ApplyGems(item,slot,hit,used);
            hit.unmodifiedPower=hit.power;
            PreviewTalent(item, slot, power, used, hit);
            hit.power+=hit.traitDamage;
            hit.stagger+=hit.traitStagger;
            // 복제관의 추가 발동이면 그로기도 비율만큼만 쌓는다.
            hit.stagger=Share(hit.stagger);
            hit.power=battle.Statuses.ModifyPlayerDamage(hit.power);
            if (Response(slot, item) != FishmanPattern.Contact.Hit)
            {
                hit.damage = hit.stagger = 0;
                hit.path = default;
                return hit;
            }
            if (projection == null)
                hit.damage = enemies.DirectHit(slot,hit.power,hit.magic,hit.pierce,percent,true,hit.ignoreGuard,spare:d.id==11020);
            else
            {
                hit.beforeShield = enemies.ProjectStrike(slot, hit.power, hit.magic, hit.pierce, percent,
                    Condition(slot), hit.ignoreGuard, projection.Turn, Condition(0));
                hit.damage = Math.Clamp(projection.Turn?.Absorb(slot, hit.beforeShield, false) ??
                    Trees?.Absorb(slot, hit.beforeShield, false) ?? hit.beforeShield,
                    0, Math.Max(0, projection.Targets[slot].Hp - (d.id==11020?1:0)));
            }
            if (hit.power > 0 && CurrentBoss?.Role(slot).IsEcho() == true) hit.damage = 1;
            return hit;
        }

        int BasicPower(int amount) => battle.Statuses.ModifyPlayerDamage(amount+echo*3+borrowedPower+(boosted?0:boost));
        internal int Basic(int slot,int amount)
        {
            bool exposed=Condition(slot).Exposed;
            int damage=enemies.DirectHit(slot,BasicPower(amount),false,piercing,100,false,gear:false,weapon:false);
            if(projection==null && damage>0)
                Record?.Hit(battle.Turn,null,!Alive(slot),exposed,false,false,echo,bag);
            return damage;
        }

        internal void FinishBasic(int slot)
        {
            previous=null;
            SpendDirect(slot);
        }

        void SpendDirect(int slot)
        {
            borrowedPower=0;
            piercing=false;
            if(boost>0)boosted=true;
            if (mark>=0 && Adjacent(mark,slot,CurrentBoss?.HasTargets==true) && Alive(mark))
            {
                Extra(mark,4);
                if(markPlus && Alive(mark)) Condition(mark).AddStagger(2);
            }
            mark=-1;
            if (echoPlus && Alive(slot)) Condition(slot).AddStagger(2);
            echo=storedEcho=0;
            echoPlus=false;
        }

        // ItemLinks.ProjectilePath Attack(BagItem item,int slot,int percent,List<BagItem> links)
        ItemLinks.ProjectilePath Attack(BagItem item,int slot,int percent,List<BagItem> links,int cost,bool manual,bool core)
        {
            var d=item.Record;
            bool plus=item.Enhancement>0;
            // var hit=Predict(item,slot,percent);
            var fight = KnightState;
            if (fight != null)
            {
                slot = fight.ResolveTarget(knightTarget,followUp);
                if (slot < 0) throw new InvalidOperationException("기사 타격 대상 만료");
            }
            var response = Response(slot, item);
            if (response != FishmanPattern.Contact.Hit)
            {
                // 한 번의 직격만 소모한다. 피격, 그로기, 관통과 적중 보상은 실행하지 않는다.
                bool melee = item.Data.AttackStyle == AttackStyle.Melee;
                BrokeMelee = melee;
                StrikeEvaded = true;
                previous = null;
                if (projection == null) enemies.AfterStrike(slot, response);
                else
                {
                    projection.Targets[slot].Intercepted = true;
                    ProjectReaction(slot, response);
                }
                return default;
            }
            int stone = 0;
            if (d.id==11024 && !forge.stones)
            {
                stone = projection?.StoneRoll ?? random.Next(1,4);
                if (projection != null) projection.StoneUsed = true;
            }
            var hit=Predict(item,slot,percent,cost,manual,core,stone,true);
            int consumedRage = IsBerserker ? hit.furyUsed : Rage(item);
            int knightPower = 0;
            if (fight != null)
            {
                knightPower = enemies.KnightPower(fight,slot,hit.power,hit.magic,hit.pierce,percent,hit.ignoreGuard,d.id==11020);
                if (projection != null)
                {
                    int hp = fight.State(slot).Hp;
                    if (!fight.Strike(knightTarget,fight.NextInput,knightPower,followUp:followUp))
                        throw new InvalidOperationException("기사 예측 대상 만료");
                    hit.damage = hp - fight.State(slot).Hp;
                    if (hp == 0) return hit.path;
                }
                else if (fight.State(slot).Form == Monsters.Knights.Form.Soul)
                {
                    enemies.Knights.Direct(knightTarget,0,followUp);
                    return hit.path;
                }
            }
            // 12/19 전찬우 · 그로기 진입타 제외, 처치와 추첨 구분 · AI 확인 시 사용자에게 변경 안내
            // bool canMine=projection==null && CanMine(item,slot);
            bool canMine=projection==null && MiningTarget(item,slot);
            bool exposed=canMine && Condition(slot).Exposed;
            bool wasExposed=Condition(slot).Exposed;
            bool guard=HasGuard(slot);
            bool maker=ItemLinks.LeavesEcho(item);
            // 화살이 닿기 전의 체력을 쓴다. 화상, 연쇄, 반사 피해는 이 경로에 포함되지 않는다.
            bool wounded = adventurer == 4 && battle.GetEnemy(slot) is EnemyState victim &&
                (projection?.Targets[slot].Hp ?? victim.Hp) < victim.MaxHp;
            if (projection != null)
            {
                projection.Turn?.Absorb(slot, hit.beforeShield, true);
                Trees?.Absorb(slot, hit.beforeShield, true);
                ProjectHit(slot, hit.damage);
                Trees?.Hit(slot, hit.damage);
                if (Alive(slot)) projection.Turn?.Hit(slot, Condition(0), d.category == ItemCategory.Weapon);
            }
            else
            {
                // 같은 공격의 미리보기에서 방어만 제외한다. 관통이나 반올림으로 피해가 같다면 일반 타격이다.
                if (guard && !hit.pierce && hit.ignoreGuard < 100 && hit.damage > 0 &&
                    hit.damage < enemies.DirectHit(slot, hit.power, hit.magic, false, percent, true, 100))
                    GuardedStrikeSlot = slot;
                int applied = fight == null
                    ? enemies.DirectHit(slot,hit.power,hit.magic,hit.pierce,percent,false,hit.ignoreGuard,weapon:d.category==ItemCategory.Weapon,spare:d.id==11020)
                    : enemies.Knights.Direct(knightTarget,knightPower,followUp);
                // 12/19 전찬우 · 실제로 준 피해만 채굴과 처치에 반영 · AI 확인 시 사용자에게 변경 안내
                hit.damage=applied;
                if(applied>0 && Record!=null && d.category==ItemCategory.Weapon)
                {
                    if(slot==0)Record.bosses.Add(d.FamilyId);
                    Record.Hit(battle.Turn,item,!Alive(slot),wasExposed,
                        d.id==11018 && forge.flipped && !forge.dagger && hit.beat.face>=6,
                        hit.path.gate!=null,maker?0:echo,bag);
                }
                battle.ItemDamage(slot,applied);
                if (applied > 0 && !battle.IsCompanion(slot) && battle.FirstBody(slot) && battle.BossRecord != null && battle.GetEnemy(slot) is { IsDead: true } killed)
                    battle.BossRecord.DirectKill(killed.MonsterId, hit.magic && d.category == ItemCategory.Weapon &&
                        item.Data.AttackStyle == AttackStyle.Magic);
            }
            Drain(slot, hit.damage, wounded, d.id==11020 || d.Effect is EffectKey.WindBow or EffectKey.SteelCrossbow, cost);
            links.AddRange(hit.links);
            // 곡괭이는 홍옥·녹옥의 다른 무기 몫을 남김
            foreach(var link in hit.links)
            {
                if(Repeats(item,link) || !spent.Add(link) || projection!=null)continue;
                if(link.Record.Effect is not (EffectKey.AdjacentAttackBonus or EffectKey.ColumnAttackBonus))continue;
                foreach(var target in bag.Items)
                    if(target.Record.FamilyId==11016 && Boosts(link,target)){pickLinks.Add(link);break;}
            }
            if (hit.twin) twinBonus=true;
            if (hit.combo) swordBonus=true;
            if (d.Effect==EffectKey.Flail) flailBonus=true;
            // if (d.id==11007) anger[item]=plus && Rage(item)==3?1:0;
            StrikeFury=hit.early ? 3 : hit.furyUsed;
            if (IsBerserker)
            {
                if (hit.furyUsed>0)
                {
                    if (hit.furyUsed==3 && !refundSpent) refundDue=true;
                    fury = hit.early || plus && d.FamilyId==11007 && hit.furyUsed==3 ? 1 : 0;
                }
            }
            else if (d.FamilyId==11007) anger[item]=plus && Rage(item)==3?1:0;
            CommitTalent(item, slot, hit);
            if (projection!=null)
            {
                projection.TraitDamage+=hit.traitDamage;
                projection.TraitStagger+=hit.traitStagger;
            }
            previous=item;
            previousSlot=slot;
            bool canStagger=projection==null && slot==0 && Alive(slot) && !Condition(slot).Exposed;
            bool broke = Alive(slot) && Condition(slot).AddStagger(hit.stagger);
            if(canStagger && hit.stagger>0)Record?.bosses.Add(d.FamilyId);
            if (broke && d.FamilyId==11004)
                // Neighbors(slot,n=>Condition(n).AddStagger(plus?3:2));
                Neighbors(slot,n=>Condition(n).AddStagger(Share(plus?3:2)));
            // ResolveGrowth(item,slot,hit,canMine);
            ResolveGrowth(item,slot,hit,canMine,exposed);
            CommitForge(item,slot,hit,links,consumedRage,broke);
            bool keepEcho=echoPlus;
            echoPlus=false;
            int savedEcho=echo, savedCarry=storedEcho;
            SpendDirect(slot);
            if (maker)
            {
                // int layers=d.FamilyId==11008?2:1;
                int layers=Share(d.FamilyId==11008?2:1);
                var pearl=bag.Items.FirstOrDefault(i=>i.Record.Effect==EffectKey.EchoPearl && !BoundByTree(i) && ItemLinks.Touches(i,item));
                if (pearl!=null) links.Add(pearl);
                echo=pearl!=null ? Math.Min(3,savedEcho+layers) : Math.Max(savedEcho,layers);
                storedEcho=savedCarry;
                if (plus || layers==2)
                {
                    storedEcho=pearl!=null?Math.Min(3,savedCarry+layers):Math.Max(savedCarry,layers);
                    echoUntil=battle.Turn+1;
                }
                echoPlus=keepEcho || (plus && layers==2);
            }
            if (d.FamilyId==11006 && Alive(slot)) {mark=slot;markPlus=plus;}
            if (d.FamilyId==11003 && guard) piercing=true;
            if (d.FamilyId==11009)
            {
                var local=Vector2Int.one;
                var size=new Vector2Int(2,3);
                for(int i=0;i<item.QuarterTurns;i++)
                {
                    local=BagItem.TurnCell(local,size,1);
                    size=new Vector2Int(size.y,size.x);
                }
                var cell=item.Position+local;
                if (bag.IsOpen(cell) && bag.ItemAt(cell)==null)
                    Neighbors(slot,n=>{Extra(n,4);if(plus && Alive(n))Condition(n).AddStagger(1);});
            }
            if (hit.path.gate!=null && Alive(slot)) ApplyPassage(slot,hit.path);
            if (d.Effect==EffectKey.Censer && Alive(slot) && Condition(slot).Burn>0)
            {
                if(projection==null)Record?.Pulled();
                BurnTick(slot,Condition(slot).TakeBurn()+(plus && !first.Contains(item)?2:0),item,links);
                first.Add(item);
            }
            if(d.Effect!=EffectKey.Censer)first.Add(item);
            if (enemies.Fish != null)
            {
                if (projection == null) enemies.AfterStrike(slot);
                else ProjectReaction(slot);
            }
            return hit.path;
        }

        // 12/18 전찬우 추가 · 무기 직격 후 첫 변환문 효과 1회 · AI 확인 시 사용자에게 변경 안내
        void ApplyPassage(int slot,ItemLinks.ProjectilePath path)
        {
            switch (path.Effect)
            {
                case ItemLinks.Passage.Burn: Status(slot,EffectKey.Burn,2,2); break;
                case ItemLinks.Passage.Stagger: Condition(slot).AddStagger(Share(path.ExtraStagger)); break;
                case ItemLinks.Passage.Weaken: Status(slot,EffectKey.Weaken,3,1); break;
            }
        }
    }
}
