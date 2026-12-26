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
                ItemLinks.Trace(pack.Inventory,source,edge:(from,to)=>parents[to]=from);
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
            if (relay.Outcomes.Any(o=>o.TraitDamage>0 || o.TraitStagger>0))
            {
                var hits=relay.Outcomes;
                string Range(int low,int high)=>low==high?low.ToString():$"{low}~{high}";
                if (hits.Any(o=>o.TraitDamage>0))
                    forecast.Row(battle.Pack.IsBerserker?"끓는 피":"그림자 연격",
                        "피해 +"+Range(hits.Min(o=>o.TraitDamage),hits.Max(o=>o.TraitDamage)));
                if (hits.Any(o=>o.TraitStagger>0))
                    forecast.Row("그림자 연격","그로기 +"+Range(hits.Min(o=>o.TraitStagger),hits.Max(o=>o.TraitStagger)));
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
                forecast.Row($"{i+1}   {node.Record.displayName}",value,Badge(node),true);
            }
            if(limit<guaranteed)forecast.Row($"외 {guaranteed-limit}개");
            if(guaranteed<plan.steps.Count)forecast.Row("대상이 쓰러지면 다음 공격은 건너뜁니다.");
            string countText=HasRoll?$"{guaranteed}회 발동":$"장비 {guaranteed}개 발동";
            if(pipe)forecast.End("맥동 코어 연결",$"{guaranteed}개 발동");
            else if(varied && relay.Outcomes.Count==1)forecast.End(countText,$"마나 {relay.Outcomes[0].ManaSpent} 사용");
            else if(plan.MayAwaken)forecast.End(countText,$"마나 {plan.cost} 사용");
            else forecast.End(countText,guaranteed>1?"마나 1 절약":"단일 발동");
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
                for(int i=0;i<guaranteed;i++)
                {
                    var end=steps[i].Source;
                    branch.Clear();
                    for(var node=end;parents.TryGetValue(node,out var parent) && reached.Add(node);node=parent)
                        branch.Add(node);
                    for(int j=branch.Count-1;j>=0;j--)
                    {
                        var to=branch[j];
                        var from=parents[to];
                        parents.TryGetValue(from,out var previous);
                        relayView.Connect(from,Inlet(from,to),to,time,previous);
                        time+=.091f;
                    }
                    bool shared=relay.Outcomes.Any(o=>o.RolledWeapon==end);
                    relayView.Mark(end,i+1,(i+1).ToString(),time-.019f,model,shared);
                    if(end==relay.Plan.Wheel)rollAt=time;
                    time+=.116f;
                }
            }
            if(!HasRoll)return;
            foreach(var choice in relay.Outcomes)
            {
                var gear=choice.RolledWeapon;
                var wheel=relay.Plan.Wheel;
                relayView.Connect(wheel,Inlet(wheel,gear),gear,rollAt,null);
                relayView.Mark(gear,0,Chance(choice.ChanceDenominator),rollAt+.072f,model,reached.Contains(gear));
            }
        }
    }
}
