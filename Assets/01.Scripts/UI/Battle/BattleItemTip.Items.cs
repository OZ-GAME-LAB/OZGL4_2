using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using OZGL4.BattleCore;

namespace GameLab.UI
{
    public sealed partial class BattleItemTip
    {
        internal void Inspect(BagEntry entry,BagItem item,ItemTipStyle style,string context="",int quote=-1,
            bool warning=false,int bowCells=-1,BagInventory bag=null,InventoryLibrary library=null,(int gold,string reason)? trade=null)
        {
            var d=item.Record;
            int cost=d.category!=ItemCategory.Consumable && ItemLinks.CanUse(d) && d.Effect is not (EffectKey.BladeWheel or EffectKey.RemedyPouch)
                ? d.manaCost : -1;
            Begin(entry,item,cost,beforeBattle:true,choice:style);
            int amount=InventoryActions.BaseAmount(item);
            bool placed=bag!=null && bag.Find(item.Uid)==item;
            bool guard=d.Effect is EffectKey.Block or EffectKey.Crescent;
            var sources=new List<BagItem>();
            int added=0;
            if(placed && (ItemLinks.Direct(item) || guard))
            {
                foreach(var gem in bag.Items)
                {
                    bool match=gem.Record.Effect switch
                    {
                        EffectKey.AdjacentAttackBonus=>ItemLinks.Direct(item) && ItemLinks.Trace(bag,gem).Contains(item),
                        EffectKey.ColumnAttackBonus=>ItemLinks.Direct(item) && InventoryActions.Affects(gem,item),
                        EffectKey.RowBlockBonus=>ItemLinks.Shield(item) && InventoryActions.Affects(gem,item),
                        _=>false
                    };
                    if(!match)continue;
                    sources.Add(gem);
                    added+=InventoryActions.BaseAmount(gem);
                }
            }
            int gems=added;
            if(d.Effect==EffectKey.WindBow)
            {
                if(bowCells<0 && placed)bowCells=ItemLinks.Shot(bag,item).open;
                if(bowCells>0)
                {
                    Bonus("빈칸 "+bowCells+"개",bowCells);
                    added+=bowCells;
                    if(bowCells>=2 && item.Enhancement>0){Bonus("첫 사격",2);added+=2;}
                }
                else if(bowCells==0)Note("화살 경로","빈칸 없음");
            }
            if(placed && d.Effect is EffectKey.WindBow or EffectKey.SteelCrossbow)
            {
                var shot=ItemLinks.Shot(bag,item);
                if(shot.prism!=null)Row(shot.prism.Record.displayName,"화살 방향 전환",Picture(shot.prism));
                if(shot.gate!=null)
                    Row(shot.gate.Record.displayName+" · "+shot.distance+"칸",shot.Effect switch
                    {
                        ItemLinks.Passage.Burn=>"화상 2 × 2턴",
                        ItemLinks.Passage.Stagger=>"그로기 +2",
                        _=>"적 공격력 −3 · 1턴"
                    },Picture(shot.gate));
                if(shot.crystal!=null)Row(shot.crystal.Record.displayName,"그로기 +2 · 턴당 1회",Picture(shot.crystal));
            }
            if(placed && d.id==11019 && ItemLinks.Pocket(bag,item) is {} cut)
            {
                Cut(cut,Picture(cut));
                added+=8;
            }
            if(placed && d.id==11027)
            {
                int walls=ItemLinks.Wall(bag,item);
                if(walls>0){Bonus("벽에 닿은 칸 "+walls+"개",walls);added+=walls;}
            }
            if(d.id==11020){Bonus("매 턴 첫 타",4);added+=4;}
            if(d.id==11025 && placed)
            {
                Meal(bag.LastMeal,true);
                if(meal is 0 or 1)added+=meal==0?1:3;
                MealRow(bag.LastMeal);
            }
            if(item.Awakened)
            {
                Note("마나 4부터","추가 마나 1당 피해 +8");
            }
            else if(ItemText.HasRoll(d.id))
            {
                if(gems>0)RollRange(gems);
                if(d.id==11018)Note("두 번째부터",$"기본 피해 {3+item.Enhancement}");
                if(d.id==11024)Note("두 번째부터",$"피해 {7+item.Enhancement} · 그로기 +1");
            }
            else if(ItemLinks.Direct(item))
            {
                string origin=added>0 && (d.id is 11020 or 11025 || sources.Count>0 || item.Enhancement>0 && bowCells>=2)
                    ?"첫 타 기본":"기본";
                Sum("피해",amount,amount+added,origin);
            }
            else if(guard)Armor(amount,amount+added,gems);
            else if(d.Effect==EffectKey.Gate)PassageRules();
            else if(d.Effect==EffectKey.RemedyPouch)
            {
                Metric("작은 회복약",$"{item.Bottles} / {d.value}병");
                if(item.Bottles>0)Row("한 병당 회복",$"체력 +{item.HealPerBottle}");
            }
            else if(d.Effect==EffectKey.PulseCore && placed)
            {
                var linked=ItemLinks.Trace(bag,item);
                if(linked.Count==0)Warning("화살표 방향에 발동할 장비가 없습니다.");
                else Row("전류 경로",string.Join(" · ",linked.Select(i=>i.Record.displayName)));
            }
            // 가방에 놓인 공명관은 옆에 놓인 보석 수와 더해지는 수치를 보여 준다.
            else if(d.Effect==EffectKey.ResonancePipe && placed)
            {
                int near=ItemLinks.Resonators(bag,item);
                if(near==0)Warning("상하좌우에 보석을 놓으세요.");
                else Row($"인접한 보석 {near}개",$"다음 무기 · 방패 +{ItemLinks.Resonance(bag,item)}");
            }
            // 과열관은 거리에 따라 줄어드는 수치를 보여 준다.
            else if(d.Effect==EffectKey.OverheatPipe)Row($"바로 다음 칸 +{d.value}","한 칸마다 −1");
            else if(d.Effect==EffectKey.BladeWheel && placed)
            {
                var groups=ItemLinks.NearbyWeapons(bag,item).GroupBy(v=>v.Record.FamilyId).ToArray();
                if(groups.Length==0)Warning("룰렛 옆에 직격 무기를 놓으세요.");
                else Candidates(groups,Picture);
            }
            if(d.id==11016)
            {
                Row("힘","턴당 최대 2 · 보유 한도 5");
                Note("채굴 · 빈칸 필요",$"직접 처치 100% · 기절 중 {BattlePack.StaggerMiningChance}%");
            }
            if(d.id==Gauntlet.Id && !item.Awakened)
            {
                int next=Mathf.Min(item.Kills+1,Gauntlet.MaxKills);
                Row($"직접 처치 {item.Kills}/{Gauntlet.MaxKills}",item.Kills>=Gauntlet.MaxKills?"성장 완료":
                    $"다음 피해 {Gauntlet.Power(next)+item.Enhancement}");
            }
            if(d.Effect is EffectKey.PulseCore or EffectKey.BladeWheel)
                Note("사용 제한","턴당 1회");
            if(d.id==13015)OpalRule();
            if(d.id==11016)Note("홍옥 · 녹옥","직격마다 발동");
            if(d.id==Gauntlet.FadedShard && !rule.text.Contains("연계"))Note("보석 연계","없음");
            foreach(var group in sources.GroupBy(g=>(g.Record.id,g.Enhancement)))
                Source(group.First(),group.Count(),Picture(group.First()));
            forge=context is "마력 부여 가능" or "마력 부여 불가" or "최대 단계";
            if(forge && !warning && item.Enhancement<InventoryActions.MaxEnhancement)
            {
                var effect=ItemText.Forge(item,item.Enhancement,0);
                Row("강화 전",effect.before);
                Row($"+{item.Enhancement+1} 강화 후",effect.after,null,true);
                if(!string.IsNullOrEmpty(effect.note))Note(effect.note);
            }
            if(context=="주운 장비")Row("가방에 먹이면","이번 모험 최대 마나 +1",null,true);
            if(context=="최대 마나 한도")Warning("최대 마나가 한도에 도달해 먹일 수 없습니다.");
            selling=context is "판매가" or "판매 불가";
            if(trade is { } transaction)
            {
                if(!string.IsNullOrEmpty(transaction.reason))Warning(transaction.reason);
                else balance=MerchantCounter.AfterBalance(transaction.gold,selling?quote:-quote);
            }
            if(context=="판매가")price=quote;
            else if(quote>=0)Add(warning?Group.Warning:Group.Note,context,quote+" G");
            else if(warning && context!="판매 불가")Warning(context);
            FinishBody();

            Sprite Picture(BagItem source)=>library?library.Find(source)?.sprite:source.Data.Icon;
        }

        internal void OpalRule()
        {
            Row("발동 조건","단검 눈 2 · 홀 파랑 · 주사위 빨강 1");
            Note("할인 대상","마나 2 이상인 직격 무기 · 턴당 1회");
        }
        internal void Blocked(string reason,string source)
        {
            locked=true;
            Add(Group.Warning,source,"사용 불가");
            Note(reason);
            FinishBody();
        }

        int explained;
        internal void Bonus(string label,int delta)
        {
            explained+=delta;
            Add(Group.Damage,label,"피해 "+Delta(delta));
        }

        internal void ManaDiscount(int original)=>baseCost=original;

        // 확정된 합계와 개별 출처의 차이만 적어 앞에서 표시한 효과를 두 번 더하지 않는다.
        internal void Balance(int basis,BattlePack.Strike hit)
        {
            // 상태와 직업 특성은 눈이나 남은 마나에 따라 달라진다. 그 값을 다른 눈까지 더한 것처럼 표시하지 않는다.
            // 실제 결과는 상단에 두고, 고정 보너스만으로 그 결과를 재현할 수 없을 때는 표에 기본값만 적는다.
            if(hit.power!=basis+tableBonus)tableBonus=0;
            int raw=hit.unmodifiedPower+hit.traitDamage;
            int rest=raw-basis-explained;
            if(rest!=0)Bonus("추가 전투 효과",rest);
            if(hit.power!=raw)Bonus("상태 효과",hit.power-raw);
            if(basis==hit.power && lines.Exists(line=>line.group==Group.Damage))statLabel="총 피해";
        }

        internal void Armor(int basis,int total,int gems,int current=0)
        {
            if(current>0)
            {
                Metric("보호막",(current+total).ToString());
                baseName="현재";
                startValue=current.ToString();
                bonusName="획득량";
                bonusValue=Delta(total);
                if(total!=basis || gems>0)Add(Group.Damage,subject.Record.displayName,"보호막 +"+basis);
            }
            else
            {
                Metric("획득 보호막","+"+total);
                if(total!=basis)
                {
                    baseName="기본";
                    startValue=basis.ToString();
                    bonusName=total<basis?"감소량":"추가 보호막";
                    bonusValue=Delta(total-basis);
                }
            }
            int rest=total-basis-gems;
            if(rest==0)return;
            string name=subject.Record.id switch {
                12010=>"잔열",12007 when rest==subject.Record.value=>"방패 연계",
                12001 when rest<0=>"반복 사용",_=>"전투 효과"
            };
            Add(Group.Damage,name,"보호막 "+Delta(rest));
        }
        internal void Cut(BagItem cut,Sprite icon)
        {
            explained+=8;
            Add(Group.Damage,cut.Record.displayName+" 절단","피해 +8",icon);
            Warning(cut.Record.displayName+" 소멸 · 효과 없음");
        }

        internal static string MealName(int index)=>index switch
        {
            0=>"없음",1=>"무기",2=>"방어구",3=>"보석",_=>"소모품·보조"
        };
        internal static string MealBonus(int index)=>index switch
        {
            0=>"피해 +1",1=>"피해 +3",2=>"보호막 +3",3=>"그로기 +2",_=>"약화 2 · 1턴"
        };

        internal static string Chance(int denominator)=>(100m/denominator).ToString("0.#",System.Globalization.CultureInfo.InvariantCulture)+"%";

        // 무기 종류를 먼저 뽑는다. 홀의 보석처럼 뽑은 뒤에 갈리는 결과는 후보 수에 포함하지 않는다.
        internal void Candidates(IReadOnlyList<IGrouping<int,BagItem>> families,System.Func<BagItem,Sprite> picture,
            System.Func<BagItem,int> manaCost=null)
        {
            foreach(var family in families)
            foreach(var group in family.GroupBy(w=>(w.Record.id,w.Awakened,w.Enhancement,w.Kills,cost:manaCost?.Invoke(w))))
            {
                var item=group.First();
                int count=group.Count();
                string name=item.Record.displayName+(item.Enhancement>0?$" +{item.Enhancement}":"")+(count>1?$" ×{count}":"");
                string mana=group.Key.cost is int cost?$"<color=#D8C6AE>마나 {cost}</color>    ":"";
                string chance=(count>1?"각 ":"")+Chance(families.Count*family.Count());
                Row(name,mana+chance,picture(item));
            }
        }

        internal void Source(BagItem item,int count,Sprite icon,bool spent=false,bool nested=false)
        {
            var d=item.Record;
            string label=d.displayName+(item.Enhancement>0?$" +{item.Enhancement} 강화":"")+(count>1?$" ×{count}":"");
            if(spent){Add(Group.Spent,label,"이번 턴 사용함",icon);return;}
            int amount=InventoryActions.BaseAmount(item)*count;
            (Group group,string value)=d.id switch
            {
                11021=>(Group.Other,"여진 피해 +4"),
                13015=>(Group.Cost,"마나 소모 −1"),
                13016 or 13021=>(Group.Stagger,"그로기 +2"),
                13017=>(Group.Other,"잔열 +1"),
                13019=>(Group.Other,"다음 턴 여운 +1"),
                13020=>(Group.Damage,"피해 +4"),
                13024=>(Group.Damage,"피해 +3"),
                ItemLinks.PrismId=>(Group.Other,"화살 방향 전환"),
                _ when d.Effect==EffectKey.WedgeAmber=>(Group.Stagger,"그로기 +"+amount),
                _ when d.Effect==EffectKey.RowBlockBonus=>(Group.Damage,"보호막 +"+amount),
                _=>(Group.Damage,"피해 +"+amount)
            };
            if(!nested && group==Group.Damage && d.Effect!=EffectKey.RowBlockBonus)
            {
                int gain=d.id==13024?3:d.id==13020?4:amount;
                tableBonus+=gain;
                explained+=gain;
            }
            Add(nested?Group.Other:group,label,value,icon,false,nested);
        }

        internal void MealRow(ItemCategory? kind)
        {
            int pick=MealIndex(kind);
            if(pick==0 || pick==1)explained+=pick==0?1:3;
            Add(pick==3?Group.Stagger:pick is 0 or 1?Group.Damage:Group.Other,
                "마지막 먹이 · "+MealName(pick),MealBonus(pick));
        }

        internal void Charging(BagItem gem,int count,Sprite icon,bool nested=false)
        {
            string name=gem.Record.displayName+(count>1?$" ×{count}":"");
            Add(nested?Group.Other:Group.Note,name,"사용 후 충전",icon,false,nested);
        }

        internal void Stun(string label,int amount,Sprite icon=null)=>
            Add(Group.Stagger,label,"그로기 +"+amount,icon);

        internal void Stagger(int total,int extra)
        {
            if(total<=0)return;
            if(extra>0 && extra<=total)Add(Group.Total,"그로기 합계",$"<color=#D8BE9D>기본 +{total-extra} → </color>+{total}",null,true);
            else Add(Group.Stagger,"그로기","+"+total);
        }
    }
}
