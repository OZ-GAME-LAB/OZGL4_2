using System.Collections.Generic;
using System.Linq;
using OZGL4.BattleCore;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameLab.UI
{
    internal sealed partial class BattleGuide
    {
        // readonly Dictionary<BagItem,BagItem> parents=new();
        // 예상 전류가 지나갈 구간과, 그중 경로에 그린 구간의 순번
        readonly List<ItemLinks.CurrentLeg> legs=new();
        readonly HashSet<int> drawn=new();
        // 같은 자리에 겹쳐 그리지 않도록 이미 그린 선의 양 끝을 담는다.
        readonly HashSet<(Vector2Int exit,Vector2Int entry)> lines=new();
        readonly List<BagItem> branch=new();
        readonly HashSet<BagItem> reached=new();
        BattleRelayView relayView;
        BattlePack.UseForecast relay;
        BagItem relaySource,lastRelay;
        float relayStart,relayLeft;
        int guaranteed;
        // 코어 미리보기에 한 번에 보여 주는 장비와 관의 최대 개수
        const int RelayRows=4;
        // 가방 위에 그리는 예상 전류 길의 최대 길이. 코어에서 나온 전류가 지나는 관과 장비를 하나씩 세고 빈칸은 세지 않는다.
        const int RelaySteps=4;

        // index 번째 구간이 코어에서 몇 번째로 지나는 관이나 장비인지 센다. 갈림관 뒤에서는 갈래마다 따로 이어서 센다.
        static int Distance(IReadOnlyList<ItemLinks.CurrentLeg> legs,int index)
        {
            int count=0;
            for(;index>=0;index=legs[index].previous)count++;
            return count;
        }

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
                    ItemLinks.Trace(pack.Inventory,core,branch,blocked: pack.Captured);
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
                legs.AddRange(prediction.Plan.legs);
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
            // parents.Clear();
            legs.Clear();
            drawn.Clear();
            lines.Clear();
            branch.Clear();
            reached.Clear();
        }

        // 같은 경로의 두 칸 사이에서만 강조 유지
        bool AtRelaySeam()
        {
            // if(!relayView || !relayView.gameObject.activeSelf || Mouse.current==null || parents.Count==0)return false;
            if(!relayView || !relayView.gameObject.activeSelf || Mouse.current==null || drawn.Count==0)return false;
            var canvas=grid.content.GetComponentInParent<Canvas>();
            var camera=canvas && canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(grid.content,Mouse.current.position.ReadValue(),camera,out var local))return false;
            foreach(var view in grid.Items)
            {
                if(!view.isActiveAndEnabled || view.entry?.source!=relaySource)continue;
                var offset=view.entry.position-relaySource.Position;
                // foreach(var edge in parents)
                // {
                //     if(!ItemLinks.IsPipe(edge.Key.Record.Effect) || !reached.Contains(edge.Key))continue;
                //     var first=grid.CellCenter(edge.Key.Position+offset);
                //     var last=grid.CellCenter(edge.Value.Position+offset);
                //     Vector2 gap=local-(Vector2)grid.content.InverseTransformPoint((first+last)*.5f);
                //     if(gap.magnitude<grid.Pitch*.36f && (edge.Key.Position.x==edge.Value.Position.x?
                //         Mathf.Abs(gap.y):Mathf.Abs(gap.x))<BagGrid.ItemGap)return true;
                // }
                foreach(int index in drawn)
                {
                    var leg=legs[index];
                    if(!ItemLinks.IsPipe(leg.to.Record.Effect))continue;
                    var first=grid.CellCenter(leg.entry+offset);
                    var last=grid.CellCenter(leg.exit+offset);
                    Vector2 gap=local-(Vector2)grid.content.InverseTransformPoint((first+last)*.5f);
                    if(gap.magnitude<grid.Pitch*.36f && (leg.entry.x==leg.exit.x?
                        Mathf.Abs(gap.y):Mathf.Abs(gap.x))<BagGrid.ItemGap)return true;
                }
                break;
            }
            return false;
        }

        bool HasRoll=>relay.Outcomes[0].RolledWeapon!=null;

        void RelayTip(BagEntry entry)
        {
            var steps=relay.Outcomes[0].Steps;
            var plan=relay.Plan;
            bool pipe=ItemLinks.IsPipe(entry.source.Record.Effect);
            bool wheel=entry.source==plan.Wheel;
            bool varied=relay.Outcomes.Any(o=>o.ManaSpent!=plan.cost);
            forecast.Begin(entry,entry.source,pipe?-1:plan.cost,limit:varied,choice:root?root.ItemStyle:ItemTipStyle.C);
            if (relay.Outcomes.Count == 1) ReactionRows(relay.Outcomes[0]);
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
                int Paid(BagItem weapon)=>relay.Outcomes.First(o=>o.RolledWeapon==weapon).ManaSpent;
                forecast.Candidates(plan.Options,Badge,varied?Paid:null);
                forecast.End($"무기 {plan.Options.Count}종",plan.WheelBonus==0?"기본 피해":$"직격 피해 +{plan.WheelBonus}%");
                return;
            }

            // int limit=guaranteed>5?4:guaranteed;
            // 앞에서부터 정해진 개수까지만 보여 준다. 장비가 적어 자리가 남으면 관의 효과도 보여 준다.
            int limit=Mathf.Min(guaranteed,RelayRows);
            int room=RelayRows-limit;
            for(int i=0;i<limit;i++)
            {
                var step=steps[i];
                var node=step.Source;
                string value=step.Cost==0?"전류 소모 없음":$"전류 −{step.Cost}";
                if(step.Item.Awakened && node!=plan.Wheel && relay.Outcomes.Any(o=>o.Steps[i].Cost!=step.Cost))
                    value="추첨에 따라 변동";
                if(node==plan.Wheel)
                    value=relay.Outcomes.Count==1?step.Item.Record.displayName:$"무기 {plan.Options.Count}종 중 하나";
                // 복제관이 추가한 발동은 마나 대신 효과 비율을 보여 준다.
                if(step.Copier!=null)value=$"추가 발동 · 효과 {step.Copier.Record.value}%";
                forecast.Row($"{i+1}   {node.Record.displayName}",value,Badge(node),true);
                // 공명관과 과열관이 이 장비에 더해 주는 수치. 관이 여러 개면 개수와 합계를 보여 준다.
                if(step.Copier==null)
                {
                    string gain=node.Record.category==ItemCategory.Armor?"보호막":"피해";
                    Boost(step.Tuning,gain);
                    Boost(step.Heat,gain);
                }
                void Boost(ItemLinks.Bonus bonus,string stat)
                {
                    if(bonus.pipes==null)return;
                    var first=bonus.pipes[0];
                    forecast.Row(first.Record.displayName+(bonus.pipes.Length>1?$" {bonus.pipes.Length}개":""),
                        $"{stat} +{bonus.amount}",Badge(first),nested:true);
                }
                // 추첨의 모든 결과에서 이 장비가 실제로 받는 효과만 해당 순번 아래에 놓는다.
                if(relay.Outcomes.Any(o=>o.Steps[i].Item!=step.Item))continue;
                var links=step.Links.Where(link=>relay.Outcomes.All(o=>o.Steps[i].Links.Contains(link)));
                foreach(var group in links.GroupBy(link=>(link.Record.id,link.Enhancement)))
                {
                    var gem=group.First();
                    if(gem.Record.id is 13015 or 13016 or 13020 or 13024)
                    {
                        // 같은 전류 안에서 방금 충전된 보석도 다음 장비에 적용될 수 있다.
                        bool arms=gem.Record.id switch {
                            13015=>!step.Beat.discount,13016=>ItemLinks.Shield(step.Item),
                            13024=>step.Item.Record.category==ItemCategory.Consumable || step.Beat.cut!=null,
                            13020=>!battle.Pack.Charged(gem) && !steps.Take(i).Any(s=>s.Links.Contains(gem)),
                            _=>false
                        };
                        if(arms){forecast.Charging(gem,group.Count(),Badge(gem),true);continue;}
                        if(gem.Record.id==13020 && group.Count()>1)
                        {
                            forecast.Source(gem,1,Badge(gem),nested:true);
                            forecast.Charging(gem,1,Badge(gem),true);
                            continue;
                        }
                    }
                    if(gem.Record.Effect==EffectKey.EchoPearl)
                        forecast.Row(gem.Record.displayName,"여운 중첩",Badge(gem),nested:true);
                    else forecast.Source(gem,group.Count(),Badge(gem),nested:true);
                }
            }
            // 갈림관에서 두 갈래로 나뉜 전류를 시계 방향 순서로 보여 준다. 추첨에 따라 양이 바뀔 수 있으면 숫자는 뺀다.
            foreach(var fork in plan.splits)
                // if(!pipe || entry.source==fork.Key)
                if(pipe?entry.source==fork.Key:room-->0)
                    forecast.Row(fork.Key.Record.displayName,HasRoll?"전류를 반씩":$"전류 {fork.Value.first} · {fork.Value.second}",Badge(fork.Key),true);
            // 증폭관이 전류를 늘리면 그 양을, 이미 늘어난 전류가 지나는 증폭관이면 적용되지 않는다는 것을 알려 준다.
            // 초기화관이 작동하면 바뀐 전류의 양을 보여 준다.
            var charger=plan.Charger;
            // if(charger!=null && (!pipe || entry.source==charger))
            //     forecast.Row(charger.Record.displayName,$"전류 +{charger.Record.value}",Badge(charger),true);
            // else if(charger!=null && entry.source.Record.Effect==EffectKey.ChargePipe)
            foreach(var change in plan.boosts.GroupBy(p=>p))
            {
                if(pipe?entry.source!=change.Key:room--<=0)continue;
                var data=change.Key.Record;
                string amount=data.Effect==EffectKey.ResetPipe?$"전류를 {Mathf.Max(1,data.value)}로 초기화":
                    $"전류 +{data.value}"+(change.Count()>1?$" × {change.Count()}회":"");
                forecast.Row(data.displayName,amount,Badge(change.Key),true);
            }
            if(charger!=null && entry.source.Record.Effect==EffectKey.ChargePipe && !plan.boosts.Contains(entry.source))
                forecast.Row("이미 늘어난 전류는 더 늘지 않습니다.");
            if(entry.source.Record.Effect==EffectKey.ResetPipe)forecast.Row("이미 쓴 무기도 다시 발동합니다.");
            if(entry.source.Record.Effect==EffectKey.CrossPipe)forecast.Row("가로와 세로 전류가 섞이지 않습니다.");
            // 공명관 옆에 놓인 보석 수와 다음 무기나 방패에 더해지는 수치를 보여 준다.
            if(entry.source.Record.Effect==EffectKey.ResonancePipe)
            {
                int gems=ItemLinks.Resonators(battle.Pack.Inventory,entry.source,battle.Pack.Captured);
                if(gems==0)forecast.Row("상하좌우에 보석이 없습니다.");
                else
                {
                    // 초기화관을 지나 다시 지나가면 지나간 횟수도 함께 보여 준다.
                    int hits=plan.legs.Count(leg=>leg.to==entry.source);
                    forecast.Row($"인접한 보석 {gems}개",$"다음 무기 · 방패 +{ItemLinks.Resonance(battle.Pack.Inventory,entry.source,battle.Pack.Captured)}"+
                        (hits>1?$" × {hits}회":""));
                    if(!plan.tuners.Any(t=>t.From(entry.source)))forecast.Row("이번 전류에서는 적용되지 않습니다.");
                }
            }
            // 과열관의 수치가 거리에 따라 줄어드는 규칙과, 이번 전류에서 쓰이는지를 보여 준다.
            if(entry.source.Record.Effect==EffectKey.OverheatPipe)
            {
                forecast.Row($"바로 다음 칸 +{entry.source.Record.value}","한 칸마다 −1");
                if(!plan.heats.Any(h=>h.From(entry.source)))forecast.Row("이번 전류에서는 적용되지 않습니다.");
            }
            // 전류가 모자라 발동하지 못하는 장비가 있으면 알려 준다.
            if(plan.Skipped)forecast.Row("전류가 모자란 장비는 지나칩니다.");
            if(limit<guaranteed)forecast.Note($"이어서 {guaranteed-limit}회 더 발동");
            // 같은 장비가 두 번 이상 발동하면 장비 수 대신 발동 횟수로 적는다.
            bool repeats=steps.Take(guaranteed).GroupBy(s=>s.Source).Any(g=>g.Count()>1);
            // 뽑힌 무기의 마나에 따라 뒤에서 발동할 장비가 바뀔 수 있다.
            if(guaranteed<plan.steps.Count && relay.Outcomes.Count>1)forecast.Row("추첨에 따라 이후 발동이 달라집니다.");
            // else if(guaranteed<plan.steps.Count)forecast.Row("대상이 쓰러지면 다음 공격은 건너뜁니다.");
            // 대상이 쓰러지면 다음 적으로 이어지므로, 턴이 끝나거나 전투가 끝날 때만 남은 장비가 멈춘다고 알려 준다.
            else if(guaranteed<plan.steps.Count)
                forecast.Row(relay.Outcomes[0].ForcedEnd?"턴이 끝나 남은 장비는 멈춥니다.":"전투가 끝나 남은 장비는 멈춥니다.");
            // string countText=HasRoll?$"{guaranteed}회 발동":$"장비 {guaranteed}개 발동";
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
            drawn.Clear();
            lines.Clear();
            if(relaySource.Record.Effect==EffectKey.PulseCore)
            {
                // 길이 제한 안에 있어서 그리는 구간인지 확인한다.
                bool Near(int index)=>Distance(legs,index)<=RelaySteps;
                // 아직 그리지 않은 앞 구간부터 end 번째 구간까지 차례로 잇는다. 길이 제한을 넘는 구간은 그리지 않는다.
                void Extend(int end)
                {
                    while(!Near(end))end=legs[end].previous;
                    var path=new List<ItemLinks.CurrentLeg>();
                    for(;end>=0 && drawn.Add(end);end=legs[end].previous)path.Add(legs[end]);
                    for(int j=path.Count-1;j>=0;j--)
                    {
                        var leg=path[j];
                        (Vector2Int,Vector2Int)? before=null;
                        if(leg.previous>=0)before=(legs[leg.previous].exit,legs[leg.previous].entry);
                        // 같은 고리를 다시 도는 구간은 이미 그린 선을 그대로 둔다.
                        if(!lines.Add((leg.exit,leg.entry)))continue;
                        relayView.Connect(leg.from,leg.exit,leg.entry,leg.to,time,before);
                        time+=.091f;
                        // 전류를 늘려 준 증폭관에는 늘어난 양을, 초기화관에는 바뀐 양을 표시한다.
                        // if(branch[j]==relay.Plan.Charger)
                        if(reached.Add(leg.to) && relay.Plan.boosts.Contains(leg.to))
                            relayView.Mark(leg.to,1,(leg.to.Record.Effect==EffectKey.ResetPipe?"→":"+")+leg.to.Record.value,time-.019f,model,false);
                    }
                }
                // 그린 길 안에서 전류가 돌아와 다시 발동하는 횟수. 복제관이 추가한 발동은 세지 않는다.
                int Times(int count,BagItem gear)
                {
                    int times=0;
                    for(int j=0;j<count;j++)
                        if(steps[j].Source==gear && steps[j].Copier==null && Near(relay.Plan.arrivals[j]))times++;
                    return times;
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
                    Extend(relay.Plan.arrivals[i]);
                    // 그리지 않은 장비에는 순번도 표시하지 않는다.
                    if(!Near(relay.Plan.arrivals[i]))continue;
                    // 추가 발동은 순번이 겹치지 않도록 장비 대신 복제관에 늘어난 횟수를 표시한다.
                    if(steps[i].Copier!=null)
                    {
                        relayView.Mark(steps[i].Copier,1,"+1",time-.019f,model,false);
                        time+=.116f;
                        continue;
                    }
                    // 장비의 수치를 늘린 공명관과 과열관에는 관마다 만드는 가장 큰 수치를 한 번만 표시한다.
                    foreach(var tuner in steps[i].Tuning.pipes ?? System.Array.Empty<BagItem>())
                        if(!steps.Take(i).Any(s=>s.Tuning.From(tuner)))
                            relayView.Mark(tuner,1,"+"+ItemLinks.Resonance(battle.Pack.Inventory,tuner,battle.Pack.Captured),time-.019f,model,false);
                    foreach(var heater in steps[i].Heat.pipes ?? System.Array.Empty<BagItem>())
                        if(!steps.Take(i).Any(s=>s.Heat.From(heater)))
                            relayView.Mark(heater,1,"+"+heater.Record.value,time-.019f,model,false);
                    bool shared=relay.Outcomes.Any(o=>o.RolledWeapon==end);
                    // 다시 발동하는 장비에는 처음 순번을 그대로 두고, 위쪽에 전체 발동 횟수를 한 번만 더한다.
                    int nth=Times(i+1,end);
                    if(nth>1)
                    {
                        if(nth==2 && !shared)
                        {
                            int total=Times(guaranteed,end);
                            relayView.Mark(end,total,"×"+total,time-.019f,model,true,false);
                        }
                        time+=.116f;
                        continue;
                    }
                    relayView.Mark(end,i+1,(i+1).ToString(),time-.019f,model,shared);
                    if(end==relay.Plan.Wheel)rollAt=time;
                    time+=.116f;
                }
                // 추첨이 없을 때만 남은 전류의 끝이 정해지므로 벽까지 이어 그린다.
                if(!HasRoll)
                    foreach(var tail in relay.Plan.ends)
                    {
                        Extend(tail.leg);
                        // 벽까지 가는 선은 제한 길이를 다 쓰지 않은 길에만 잇는다.
                        if(Distance(legs,tail.leg)>=RelaySteps)continue;
                        relayView.Drain(tail,time);
                        time+=.091f;
                    }
            }
            // if(!HasRoll)return;
            // 룰렛까지 그린 길이 닿지 않으면 추첨 확률도 표시하지 않는다.
            if(!HasRoll || relaySource!=relay.Plan.Wheel && !reached.Contains(relay.Plan.Wheel))return;
            foreach(var family in relay.Plan.Options)
            foreach(var gear in family)
            {
                var wheel=relay.Plan.Wheel;
                // relayView.Connect(wheel,Inlet(wheel,gear),gear,rollAt,null);
                relayView.Connect(wheel,wheel.Position,Inlet(wheel,gear),gear,rollAt,null);
                relayView.Mark(gear,0,BattleItemTip.Chance(relay.Plan.Options.Count*family.Count()),rollAt+.072f,model,reached.Contains(gear));
            }
        }
    }
}
