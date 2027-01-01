using System.Collections.Generic;
using System.Text;
using OZGL4.Monsters;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class BattleIntentView
    {
        readonly struct Effect
        {
            internal readonly BattleMark mark;
            internal readonly string shortName,title,body;
            internal readonly int priority;
            internal Effect(BattleMark mark,string caption,string name,string text,int priority)
            {
                this.mark=mark;
                shortName=caption;
                title=name;
                body=text;
                this.priority=priority;
            }
        }

        sealed class Notes
        {
            internal readonly List<Effect> active = new(8);
            internal BattlePlate plate;
            internal int guard, mirror, turns, recipient = -1, heal, bark;
            internal bool dirty;
            internal string moreTitle, moreBody;
            internal bool Has(BattleMark mark) => active.Exists(e=>e.mark==mark);
            internal void Add(BattleMark mark,string label,string title,string body,int priority)
            {
                int at=0;
                for (int i=0;i<active.Count;i++)
                {
                    if (active[i].mark==mark) { active.RemoveAt(i); break; }
                }
                while (at<active.Count && active[at].priority<=priority) at++;
                active.Insert(at,new Effect(mark,label,title,body,priority));
                dirty=true;
            }
            internal void Remove(BattleMark mark)
            {
                for(int i=active.Count-1;i>=0;i--)
                    if(active[i].mark==mark){ active.RemoveAt(i); dirty=true; }
            }
        }

        Notes[] notes;
        bool lastTips;
        BattleMarkStrip playerEffect;
        // 취약은 플레이어에게 한 번만 표시한다. 방패가 올라와도 수치와 겹치지 않는 자리다.
        void UpdatePlayerEffect()
        {
            if (!hud.Readout) return;
            if (source.ItemTarget.AdventurerExposure.amount<=0 || battle.Finished)
            {
                if(playerEffect && playerEffect.Visible>0) playerEffect.Arrange(25,0,0,false);
                return;
            }
            var anchor=(RectTransform)hud.Readout.transform;
            if (!playerEffect) playerEffect=anchor.GetComponentInChildren<BattleMarkStrip>(true);
            if (!playerEffect) playerEffect=Instantiate(Resources.Load<BattleMarkStrip>("GameLab/BattleMarkStrip"),anchor,false);
            float width=hud.ItemTips ? 25 : 46;
            playerEffect.Arrange(width,0,1,!hud.ItemTips);
            UiWidget.Place(playerEffect.Frame,new Rect(hud.ItemTips ? 332 : 335,hud.ItemTips ? 6 : -6,width,23));
            playerEffect.Draw(0,BattleMark.Broken,hud.ItemTips ? null : "취약");
        }

        internal RectTransform MarkFrame(int index) =>
            notes != null && (uint)index<notes.Length && notes[index].plate?.Rows.Marks is { } badges && badges ? badges.Frame : null;

        internal void Prepare(int index, BattlePlate plate)
        {
            var n=notes[index];
            n.plate=plate;
            n.active.Clear();
            n.recipient=-1;
            n.heal=n.bark=0;
            n.dirty=true;
            actions[index]=default;
        }

        internal void Clear(int index)
        {
            if(notes==null)return;
            var n=notes[index];
            n.active.Clear();
            n.recipient=-1;
            n.plate?.Rows.Effects(0,false);
            n.plate=null;
            n.dirty=false;
            actions[index]=default;
            if(shown==index) HideTip();
        }

        internal void Queue(int i,(bool interrupted,int guard,int reflect,int turns) state)
        {
            var n=notes[i];
            n.guard=state.guard;
            n.mirror=state.reflect;
            n.turns=state.turns;
        }

        internal void AfterAction(int i)
        {
            var n=notes[i];
            if (n.plate==null)return;
            if (n.guard>0 && !n.Has(BattleMark.Defense))
                n.Add(BattleMark.Defense,"방어","방어 "+n.guard+"%","관통 공격을 제외한 피해를 줄입니다.",2);
            if (n.mirror>0 && !n.Has(BattleMark.Mirror))
                n.Add(BattleMark.Mirror,"반사","반사 "+n.mirror+"%","처치하지 못하면 피해가 돌아옵니다."+Duration(n.turns),1);
            n.recipient=-1;
            n.dirty=true;
        }

        internal void Recovered(int i)
        {
            notes[i].Remove(BattleMark.Broken);
            if (notes[i].plate?.Symbol == BattleMark.Stun) notes[i].plate.Rows.Reveal(false);
        }

        internal void ShowCover(int i,int points)
        {
            if(notes==null || (uint)i>=notes.Length || notes[i].plate==null)return;
            var n=notes[i];
            var trees=source.ItemTarget.Trees;
            if(trees!=null)n.bark=points;
            if(trees==null || trees.Role(battle.Enemies[i].Slot)==TreantRole.Husk)
                n.plate.ShowBarrier(points);
            n.dirty=true;
        }

        // 수호목은 옆 동료만, 철갑 수호목은 자신도 같은 잔량으로 지킨다.
        // 명중 대기 중에는 아직 닿지 않은 다음 타격의 소모량을 앞당기지 않는다.
        string TreeEscort(int i,TreantTurn trees)
        {
            var n=notes[i];
            var enemies=battle.Enemies;
            int slot=enemies[i].Slot;
            bool self=trees.Role(slot)==TreantRole.Husk;
            bool gives=n.bark>0 && !trees.Resting(slot) && trees.HasNeighbour(slot);
            n.Remove(BattleMark.Escort);
            string title=gives ? $"호위 중  ·  보호막 {n.bark}" : "호위받는 중";
            string body=!gives ? "" : self
                ? "자신과 양옆 동료가 보호막을 함께 씁니다.\n동료가 받는 피해 중 직격 피해만 대신 막습니다."
                : "양옆 동료가 받는 직격 피해를 대신 막습니다.\n수호목을 직접 공격하면 이 보호막을 무시합니다.";
            for(int j=0;j<enemies.Count;j++)
            {
                var other=notes[j];
                if(other.plate==null || other.bark<=0)continue;
                int neighbour=enemies[j].Slot;
                if(!trees.Covers(neighbour,slot))continue;
                if(body.Length>0)body+="\n";
                body+=$"{other.plate.Name}의 보호막이 직격 피해를 {other.bark}까지 대신 막습니다.";
            }
            if(body.Length==0)return null;
            n.Add(BattleMark.Escort,"호위",title,body,0);
            return gives && !self ? n.bark.ToString() : null;
        }

        internal void Healing(int i,int slot,int amount)
        {
            notes[i].recipient=slot;
            notes[i].heal=amount;
        }

        // 회복을 받는 쪽과 쓰는 쪽의 갱신 순서가 다르므로 한 프레임의 입력을 모은 뒤 표시한다.
        internal void RefreshMarks()
        {
            if(notes==null)return;
            bool redraw=lastTips!=hud.ItemTips;
            for(int i=0;i<notes.Length;i++) redraw |= notes[i].dirty;
            if(!redraw)return;
            lastTips=hud.ItemTips;
            UpdatePlayerEffect();
            for (int i=0;i<notes.Length;i++)
            {
                var n=notes[i];
                if (n.plate==null)continue;
                string stock=source?.ItemTarget.Trees is {} trees && i<battle.Enemies.Count ? TreeEscort(i,trees) : null;
                int total=0;
                foreach(var healer in notes)
                    if(healer.recipient>=0 && i<battle.Enemies.Count && healer.recipient==battle.Enemies[i].Slot)
                        total+=healer.heal;
                // 기사는 첫 예고 때 회복 대상을 정한다. 부활할 영혼도 대상이 될 수 있다.
                if (source?.ItemTarget.Knights == null) n.Remove(BattleMark.Heal);
                if (total>0)
                {
                    int amount=Mathf.Min(total,n.plate.Maximum-n.plate.ShownHp);
                    if(amount>0)n.Add(BattleMark.Heal,"회복",$"회복 대상  +{amount}",
                        source?.ItemTarget.Fish != null
                            ? "주술사가 이 적의 체력을 회복합니다.\n먼저 처치하면 회복이 취소됩니다."
                            : "적 턴에 체력을 회복합니다. 행동 전에 대상이 바뀔 수 있습니다.",1);
                }
                var row=n.plate.Rows;
                // 강화 가시복이 도발한 동안은 흔적만 보고도 몇 번 더 반격하는지 읽게 한다.
                int thorns = n.Has(BattleMark.Thorns) && source?.ItemTarget.Fish is {} fish &&
                    i < battle.Enemies.Count && fish.Elite(battle.Enemies[i].Slot)
                    ? fish.Points(battle.Enemies[i].Slot) : 0;
                bool stance = source?.ItemTarget.Fish != null && (n.Has(BattleMark.Shield) || n.Has(BattleMark.Wing));
                row.Effects(n.active.Count,!lastTips,stock!=null || thorns>0 || stance);
                var bar=row.Marks;
                for(int j=0;j<bar.Visible;j++)
                {
                    bool extra=j==bar.Visible-1 && bar.Visible<n.active.Count;
                    Effect e=n.active[j];
                    if(extra)bar.Draw(j,BattleMark.More,"+"+(n.active.Count-j));
                    else if(e.mark==BattleMark.Escort && stock!=null)
                        bar.Draw(j,e.mark,lastTips ? stock : "호위 "+stock);
                    else if(e.mark==BattleMark.Thorns && thorns>0 && lastTips)
                        bar.Draw(j,e.mark,thorns.ToString());
                    else if(stance && lastTips && e.mark is BattleMark.Shield or BattleMark.Wing)
                        bar.Draw(j,e.mark,"1");
                    else bar.Draw(j,e.mark,lastTips ? null : e.shortName);
                }
                n.moreTitle = n.moreBody = null;
                n.dirty=false;
            }
        }

        (Sprite symbol,string title,string message) EffectHint(int i, int j)
        {
            var n=notes[i];
            var bar=n.plate.Rows.Marks;
            if(j<0 || j>=bar.Visible || j>=n.active.Count)return default;
            if(j==bar.Visible-1 && bar.Visible<n.active.Count)
            {
                if(n.moreBody != null) return (Glyph(BattleMark.More),n.moreTitle,n.moreBody);
                var lines=new StringBuilder();
                for(int k=j;k<n.active.Count;k++)
                {
                    if (k!=j) lines.Append('\n');
                    lines.Append(n.active[k].title).Append("  ·  ").Append(n.active[k].body);
                }
                n.moreTitle="추가 효과 "+(n.active.Count-j)+"개";
                n.moreBody=lines.ToString();
                return (Glyph(BattleMark.More),n.moreTitle,n.moreBody);
            }
            var e=n.active[j];
            return (Glyph(e.mark),e.title,e.body);
        }
    }
}