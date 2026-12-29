using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OZGL4.BattleCore;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameLab.UI
{
    internal sealed partial class BattleGuide
    {
        readonly Dictionary<BagItem,BagItem> parents=new();
        // 각 아이템으로 전류가 들어온 구간
        readonly Dictionary<BagItem,ItemLinks.CurrentLeg> legs=new();
        readonly List<BagItem> branch=new();
        readonly HashSet<BagItem> reached=new();
        BattleRelayView relayView;
        BattlePack.UseForecast relay;
        BagItem relaySource,lastRelay;
        float relayStart,relayLeft;
        int guaranteed;

        void PrepareRelay(BagItem item,BattlePack pack,int slot,BattlePack.UseForecast prediction)
        {
            var key=item.Record.Effect;
            var source=item;
            if(ItemLinks.IsPipe(key))
            {
                source=null;
                foreach(var core in pack.Inventory.Items)
                {
                    if(core.Record.Effect!=EffectKey.PulseCore)continue;
                    branch.Clear();
                    ItemLinks.Trace(pack.Inventory,core,branch);
                    if(!branch.Contains(item))continue;
                    if(source!=null)return;
                    source=core;
                }
                if(source==null)return;
                prediction=pack.Forecast(source,slot);
            }
            else if(key!=EffectKey.PulseCore && key!=EffectKey.BladeWheel)return;
            if(prediction==null || prediction.Outcomes.Count==0)return;
            var steps=prediction.Outcomes[0].Steps;
            // 추첨에 따라 뒤쪽의 발동 여부가 갈리면 공통 순번까지만 표시
            guaranteed=0;
            foreach(var step in steps)
            {
                bool all=true;
                foreach(var option in prediction.Outcomes)
                    if(option.Steps.Count<=guaranteed || option.Steps[guaranteed].Source!=step.Source){all=false;break;}
                if(!all)break;
                guaranteed++;
            }
            if(guaranteed==0)return;
            if(source.Record.Effect==EffectKey.PulseCore)
                // ItemLinks.Trace(pack.Inventory,source,edge:(from,to)=>parents[to]=from);
                // 가진 마나로 실제 전류가 지나갈 구간만 표시한다.
                foreach(var leg in prediction.Plan.legs)
                {
                    parents[leg.to]=leg.from;
                    legs[leg.to]=leg;
                }
            relay=prediction;
            relaySource=source;
            if(source==lastRelay && Time.unscaledTime-relayLeft<.09f)linksAt=relayStart;
            else relayStart=linksAt;
        }

        void ResetRelay()
        {
            if(relaySource!=null)
            {
                lastRelay=relaySource;
                relayLeft=Time.unscaledTime;
            }
            if(relayView)relayView.gameObject.SetActive(false);
            relay=null;
            relaySource=null;
            parents.Clear();
            legs.Clear();
            branch.Clear();
            reached.Clear();
        }

        // 같은 경로의 두 칸 사이에서만 강조 유지
        bool AtRelaySeam()
        {
            if(!relayView || !relayView.gameObject.activeSelf || Mouse.current==null || parents.Count==0)return false;
            var canvas=grid.content.GetComponentInParent<Canvas>();
            var camera=canvas && canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(grid.content,Mouse.current.position.ReadValue(),camera,out var local))return false;
            foreach(var view in grid.Items)
            {
                if(!view.isActiveAndEnabled || view.entry?.source!=relaySource)continue;
                var offset=view.entry.position-relaySource.Position;
                foreach(var edge in parents)
                {
                    if(!ItemLinks.IsPipe(edge.Key.Record.Effect) || !reached.Contains(edge.Key))continue;
                    var first=grid.CellCenter(edge.Key.Position+offset);
                    var last=grid.CellCenter(edge.Value.Position+offset);
                    Vector2 gap=local-(Vector2)grid.content.InverseTransformPoint((first+last)*.5f);
                    if(gap.magnitude<grid.Pitch*.36f && (edge.Key.Position.x==edge.Value.Position.x?
                        Mathf.Abs(gap.y):Mathf.Abs(gap.x))<BagGrid.ItemGap)return true;
                }
                break;
            }
            return false;
        }

        bool HasRoll=>relay.Outcomes[0].RolledWeapon!=null;
        static string Chance(int denominator)=>(100m/denominator).ToString("0.#",CultureInfo.InvariantCulture)+"%";

        void RelayTip(BagEntry entry)
        {
            var steps=relay.Outcomes[0].Steps;
            var plan=relay.Plan;
            bool pipe=ItemLinks.IsPipe(entry.source.Record.Effect);
            bool wheel=entry.source==plan.Wheel;
            bool varied=relay.Outcomes.Any(o=>o.ManaSpent!=plan.cost);
            forecast.Begin(entry,entry.source,pipe?-1:plan.cost,limit:varied);
            // 직접 누를 수 없는 룰렛의 발동 방법 안내
            if (battle.Pack.CoreOnly(entry.source)) forecast.Row("맥동 코어로만 발동");
            if (relay.Outcomes.Any(o=>o.TraitDamage>0 || o.TraitStagger>0))
            {
                var hits=relay.Outcomes;
                string Range(int low,int high)=>low==high?low.ToString():$"{low}~{high}";
                if (hits.Any(o=>o.TraitDamage>0))
                    forecast.Row(battle.Pack.TraitName,
                        "피해 +"+Range(hits.Min(o=>o.TraitDamage),hits.Max(o=>o.TraitDamage)));
                if (hits.Any(o=>o.TraitStagger>0))
                    forecast.Row(battle.Pack.TraitName,"그로기 +"+Range(hits.Min(o=>o.TraitStagger),hits.Max(o=>o.TraitStagger)));
                forecast.Row("남은 마나",Range(hits.Min(o=>o.Mp),hits.Max(o=>o.Mp)));
            }
            if(wheel)
            {
                foreach(var group in relay.Outcomes.GroupBy(o=>(o.RolledWeapon.Record.id,o.RolledWeapon.Awakened)))
                {
                    var o=group.First();
                    int count=group.Count();
                    var name=o.RolledWeapon.Record.displayName+(count==1?"":"  ×"+count);
                    string mana=varied?$"<color=#D8C6AE>마나 {o.ManaSpent}</color>    ":"";
                    forecast.Row(name,mana+(count>1?"각 ":"")+Chance(o.ChanceDenominator),Badge(o.RolledWeapon),true);
                }
                forecast.End($"무기 {plan.Options.Count}종",plan.WheelBonus==0?"기본 피해":$"직격 피해 +{plan.WheelBonus}%");
                return;
            }

            int limit=guaranteed>5?4:guaranteed;
            for(int i=0;i<limit;i++)
            {
                var step=steps[i];
                var node=step.Source;
                string value=step.Cost==0?"무료":$"마나 {step.Cost}";
                if(step.Item.Awakened && node!=plan.Wheel && relay.Outcomes.Any(o=>o.Steps[i].Cost!=step.Cost))
                    value="추첨에 따라 변동";
                if(node==plan.Wheel)
                    value=relay.Outcomes.Count==1?step.Item.Record.displayName:$"무기 {plan.Options.Count}종 중 하나";
                // 복제관이 추가한 발동은 마나 대신 효과 비율을 보여 준다.
                if(step.Copier!=null)value=$"추가 발동 · 효과 {step.Copier.Record.value}%";
                forecast.Row($"{i+1}   {node.Record.displayName}",value,Badge(node),true);
            }
            // 갈림관에서 두 갈래로 나뉜 전류를 시계 방향 순서로 보여 준다. 추첨에 따라 양이 바뀔 수 있으면 숫자는 뺀다.
            foreach(var fork in plan.splits)
                if(!pipe || entry.source==fork.Key)
                    forecast.Row(fork.Key.Record.displayName,HasRoll?"전류를 반씩":$"전류 {fork.Value.first} · {fork.Value.second}",Badge(fork.Key),true);
            // 증폭관이 전류를 늘리면 그 양을, 이미 늘어난 전류가 지나는 증폭관이면 적용되지 않는다는 것을 알려 준다.
            var charger=plan.Charger;
            if(charger!=null && (!pipe || entry.source==charger))
                forecast.Row(charger.Record.displayName,$"전류 +{charger.Record.value}",Badge(charger),true);
            else if(charger!=null && entry.source.Record.Effect==EffectKey.ChargePipe)
                forecast.Row("이미 늘어난 전류는 더 늘지 않습니다.");
            if(entry.source.Record.Effect==EffectKey.ValvePipe)forecast.Row("누르면 열린 쪽이 바뀝니다.");
            // 전류가 모자라 발동하지 못하는 장비가 있으면 알려 준다.
            if(plan.Skipped)forecast.Row("전류가 모자란 장비는 지나칩니다.");
            if(limit<guaranteed)forecast.Row($"외 {guaranteed-limit}개");
            // 뽑힌 무기의 마나에 따라 뒤에서 발동할 장비가 바뀔 수 있다.
            if(guaranteed<plan.steps.Count && relay.Outcomes.Count>1)forecast.Row("추첨에 따라 이후 발동이 달라집니다.");
            // else if(guaranteed<plan.steps.Count)forecast.Row("대상이 쓰러지면 다음 공격은 건너뜁니다.");
            // 대상이 쓰러지면 다음 적으로 이어지므로, 턴이 끝나거나 전투가 끝날 때만 남은 장비가 멈춘다고 알려 준다.
            else if(guaranteed<plan.steps.Count)
                forecast.Row(relay.Outcomes[0].ForcedEnd?"턴이 끝나 남은 장비는 멈춥니다.":"전투가 끝나 남은 장비는 멈춥니다.");
            // string countText=HasRoll?$"{guaranteed}회 발동":$"장비 {guaranteed}개 발동";
            // 같은 장비가 두 번 발동할 수 있으면 장비 수 대신 발동 횟수로 적는다.
            bool repeats=steps.Take(guaranteed).Any(s=>s.Copier!=null);
            string countText=HasRoll || repeats?$"{guaranteed}회 발동":$"장비 {guaranteed}개 발동";
            if(pipe)forecast.End("맥동 코어 연결",repeats?$"{guaranteed}회 발동":$"{guaranteed}개 발동");
            else if(varied && relay.Outcomes.Count==1)forecast.End(countText,$"마나 {relay.Outcomes[0].ManaSpent} 사용");
            else if(plan.MayAwaken)forecast.End(countText,$"마나 {plan.cost} 사용");
            // else forecast.End(countText,guaranteed>1?"마나 1 절약":"단일 발동");
            else if(relay.Outcomes.Count>1)forecast.End(countText,$"마나 {plan.cost} 사용");
            else forecast.End(countText,plan.Leftover>0?$"남은 전류 {plan.Leftover}":"전류 모두 사용");
        }

        static Vector2Int Inlet(BagItem from,BagItem to)
        {
            foreach(var cell in to.OccupiedCells())
                if((from.Position-cell).sqrMagnitude==1)return cell;
            return to.Position;
        }

        void PreviewRelay(Material style,bool reduced)
        {
            if(!relayView || !relayView.gameObject.activeSelf)
            {
                foreach(var view in grid.Items)
                {
                    if(!view.isActiveAndEnabled || view.entry?.source!=relaySource)continue;
                    if(!relayView)relayView=BattleRelayView.Attach(grid,style);
                    relayView.Begin(grid,view.entry.position-relaySource.Position);
                    BuildRelay();
                    relayView.Show();
                    break;
                }
            }
            if(relayView)relayView.Reveal(Time.unscaledTime-relayStart,reduced);
        }

        void BuildRelay()
        {
            var steps=relay.Outcomes[0].Steps;
            var model=forecast?forecast.Caption:null;
            float time=0,rollAt=0;
            reached.Clear();
            if(relaySource.Record.Effect==EffectKey.PulseCore)
            {
                // 아직 그리지 않은 앞 구간부터 end 까지 차례로 잇는다.
                void Extend(BagItem end)
                {
                    branch.Clear();
                    for(var node=end;parents.TryGetValue(node,out var parent) && reached.Add(node);node=parent)
                        branch.Add(node);
                    for(int j=branch.Count-1;j>=0;j--)
                    {
                        var leg=legs[branch[j]];
                        (Vector2Int,Vector2Int)? before=legs.TryGetValue(leg.from,out var past) ? (past.exit,past.entry) : null;
                        relayView.Connect(leg.from,leg.exit,leg.entry,leg.to,time,before);
                        time+=.091f;
                        // 전류를 늘려 준 증폭관에 늘어난 양을 표시한다.
                        if(branch[j]==relay.Plan.Charger)
                            relayView.Mark(branch[j],1,"+"+branch[j].Record.value,time-.019f,model,false);
                    }
                }
                for(int i=0;i<guaranteed;i++)
                {
                    var end=steps[i].Source;
                    // branch.Clear();
                    // for(var node=end;parents.TryGetValue(node,out var parent) && reached.Add(node);node=parent)
                    //     branch.Add(node);
                    // for(int j=branch.Count-1;j>=0;j--)
                    // {
                    //     var to=branch[j];
                    //     var from=parents[to];
                    //     parents.TryGetValue(from,out var previous);
                    //     relayView.Connect(from,Inlet(from,to),to,time,previous);
                    //     time+=.091f;
                    // }
                    Extend(end);
                    // 추가 발동은 순번이 겹치지 않도록 장비 대신 복제관에 늘어난 횟수를 표시한다.
                    if(steps[i].Copier!=null)
                    {
                        relayView.Mark(steps[i].Copier,1,"+1",time-.019f,model,false);
                        time+=.116f;
                        continue;
                    }
                    bool shared=relay.Outcomes.Any(o=>o.RolledWeapon==end);
                    relayView.Mark(end,i+1,(i+1).ToString(),time-.019f,model,shared);
                    if(end==relay.Plan.Wheel)rollAt=time;
                    time+=.116f;
                }
                // 추첨이 없을 때만 남은 전류의 끝이 정해지므로 벽까지 이어 그린다.
                if(!HasRoll)
                    foreach(var tail in relay.Plan.ends)
                    {
                        Extend(tail.from);
                        relayView.Drain(tail,time);
                        time+=.091f;
                    }
            }
            if(!HasRoll)return;
            foreach(var choice in relay.Outcomes)
            {
                var gear=choice.RolledWeapon;
                var wheel=relay.Plan.Wheel;
                // relayView.Connect(wheel,Inlet(wheel,gear),gear,rollAt,null);
                relayView.Connect(wheel,wheel.Position,Inlet(wheel,gear),gear,rollAt,null);
                relayView.Mark(gear,0,Chance(choice.ChanceDenominator),rollAt+.072f,model,reached.Contains(gear));
            }
        }
    }
}
