using System;
using OZGL4.BattleCore;
using static OZGL4.Monsters.TreantRole;
using Key = MonsterActionKey;

namespace OZGL4.Monsters
{
    // 실전과 조준 미리보기가 같은 규칙을 사용한다. 모델이나 가방 실물은 미리보기에서 바꾸지 않는다.
    internal sealed class TreantTurn
    {
        struct Tree
        {
            internal TreantRole role;
            internal int bark;
            internal bool broken, spilt, stuck, denied, grown, ready, interrupted, committedCover;
            internal BagItem bound;
        }

        readonly MonsterTurnPlanner[] actors;
        readonly MonsterActionResolver resolver;
        Tree[] trees;
        BattlePack.Outcome preview;
        internal int Round => resolver.Round;
        internal TreantRole Role(int i) => trees[i].role;
        internal bool Broken(int i) => trees[i].broken;
        internal bool Spilt(int i) => trees[i].spilt;
        internal bool Denied(int i) => trees[i].denied;
        internal BagItem Watched { get; private set; }
        internal static bool Binds(TreantRole role) => role is Root or Hook;
        internal static bool Protects(TreantRole role) => role is Ward or Husk;
        // 0.82에서 세 손가락이 모두 열린다. 1은 이미 물건을 쥔 모양이다.
        internal const float OpenRoots = .82f;
        bool CanReach(int i) => Binds(Role(i)) && trees[i].grown && Held(i) == null &&
            Growth(i) >= OpenRoots && HasAlly(i);
        internal bool Waiting(int i) => trees[i].ready && CanSnare(Watched) && CanReach(i);
        internal int Bark(int i) => trees[i].bark;
        internal const int CoverLimit = 9;
        internal int Capacity(int i) => Role(i) == Husk ? 12 : CoverLimit;
        internal bool Adjacent(int i) => i >= 0 && i < trees.Length && Hp(i) > 0;
        internal bool HasNeighbour(int i) => Adjacent(i - 1) || Adjacent(i + 1);
        internal MonsterUnit Neighbour(int i) => Adjacent(i) ? actors[i].Unit : null;
        internal bool Raising(int i) => Protects(Role(i)) && Bark(i) == 0 && HasNeighbour(i);
        internal bool SealedCover(int i) => Raising(i) && State(i).SealBuff;
        internal bool Resting(int i) => State(i).SkipAction;
        internal void CommitCover()
        {
            for (int i = 0; i < trees.Length; ++i) trees[i].committedCover = Raising(i);
        }

        internal bool Covers(int i, int target) => Protects(Role(i)) && Active(i) && Bark(i) > 0 &&
            Math.Abs(i - target) == 1 && Adjacent(target);
        internal int Raise(int i)
        {
            if (!Active(i) || !Raising(i)) return 0;
            return trees[i].bark = Capacity(i);
        }
        internal bool Healing(int i) => Role(i) == Sap && Round is 3 or 5;
        internal bool Burrowing(int i) => Binds(Role(i)) && Binding;
        internal bool Interrupted(int i) => Burrowing(i) && trees[i].interrupted;
        internal bool Binding => Round is 2 or 4;

        internal static TreantTurn Create(MonsterTurnPlanner[] slots, MonsterActionResolver owner)
        {
            TreantTurn turn = null;
            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i].Unit.TryGetComponent<TreantGrowth>(out var tree) || tree.role == None) continue;
                turn ??= new TreantTurn(slots, owner);
                turn.trees[i].role = tree.role;
                var actor = slots[i];
                actor.ScriptedIntent = _ => actor.Source.Attack;
            }
            return turn;
        }

        TreantTurn(MonsterTurnPlanner[] slots, MonsterActionResolver owner)
        {
            actors = slots;
            resolver = owner;
            trees = new Tree[slots.Length];
        }

        internal TreantTurn Copy(BattlePack.Outcome state)
        {
            var copy = (TreantTurn)MemberwiseClone();
            copy.preview = state;
            copy.trees = (Tree[])trees.Clone();
            return copy;
        }

        int Hp(int i) => preview == null ? actors[i].Unit.CurrentHp : preview.Targets[i].Hp;
        MonsterCondition State(int i) => preview == null ? resolver.Conditions[i] : preview.Targets[i].Condition;
        bool Active(int i) => Hp(i) > 0 && !State(i).SkipAction;
        internal bool HasAlly(int slot)
        {
            for (int i = 0; i < trees.Length; i++)
                if (i != slot && Hp(i) > 0) return true;
            return false;
        }

        internal void BeforeRefill()
        {
            for (int i = 0; i < trees.Length; i++)
            {
                if (Round == 1 && Role(i) == Husk) trees[i].denied = State(i).SealBuff;
                // NextRound가 기절을 해제하기 전에 손에서 놓은 아이템을 기록한다.
                if (!Binds(Role(i))) continue;
                // 앞 턴에 기절해 손을 키우지 못했다면 일어나자마자 물건을 낚지 않는다.
                trees[i].grown = Round is 1 or 3 && Active(i) && trees[i].bound == null;
                if (!Active(i)) trees[i].bound = null;
            }
        }

        internal void Prepare()
        {
            Watched = null;
            for (int i = 0; i < trees.Length; i++)
            {
                ref var t = ref trees[i];
                if (Round == 1) t = new Tree { role = t.role };
                t.spilt = t.ready = t.interrupted = t.committedCover = false;
                // 이미 잡은 아이템은 턴이 넘어가도 손에 남는다.
                if (!Binds(t.role) || !Active(i)) t.bound = null;
                if (Hp(i) == 0) continue;
                if (t.stuck)
                {
                    t.stuck = false;
                    State(i).AddStagger(MonsterCondition.Threshold);
                }
                // 홀로 나온 철갑 수호목은 둘째 턴에만 껍질을 두른다. 동료가 있으면 자신의 행동으로 채운다.
                if (Round == 2 && t.role == Husk && !t.denied && !HasNeighbour(i)) t.bark = Capacity(i);
                if (t.role == Ward && !HasNeighbour(i)) t.bark = 0;
            }
        }

        internal int Strength(int slot)
        {
            if (Round >= 2 && !Broken(slot))
            {
                switch (Role(slot))
                {
                    case Root when Burrowing(slot): return 6;
                    case Hook when Burrowing(slot): return 8;
                    case Knuckle: return 9;
                    case Edge: return Round == 2 ? 9 : 14;
                    case Husk when Bark(slot) > 0: return 9;
                }
            }
            return actors[slot].Unit.AttackDamage;
        }

        internal int Incoming()
        {
            int sum = 0, cover = resolver.FirstStrikeReduction;
            for (int i = 0; i < trees.Length; i++)
            {
                if (!Active(i) || Healing(i) || trees[i].committedCover || Raising(i) || Interrupted(i)) continue;
                int power = State(i).Attack(Strength(i));
                sum += power - power * cover / 100;
                cover = 0;
            }
            return sum;
        }

        internal int Recipient()
        {
            int best = -1, loss = 0;
            for (int i = 0; i < trees.Length; i++)
            {
                int missing = actors[i].Unit.MaxHp - Hp(i);
                if (Hp(i) <= 0 || missing <= loss) continue;
                best = i;
                loss = missing;
            }
            return best;
        }

        internal MonsterActionResolver.Step Plan(int i)
        {
            if (Interrupted(i) || trees[i].committedCover && !HasNeighbour(i)) return null;
            var actor = actors[i];
            var action = actor.Source.Attack;
            int target = -1;
            if (Raising(i))
            {
                action.key = Key.Defend;
                action.target = MonsterActionTarget.Self;
                action.displayName = "뿌리 방벽";
                action.value = Capacity(i);
            }
            else if (Healing(i))
            {
                if (Spilt(i) || (target = Recipient()) < 0) return null;
                action.key = Key.Heal;
                action.target = MonsterActionTarget.OneAlly;
                action.displayName = "수액 회복";
                action.value = 9;
            }
            else if (Strength(i) > actor.Unit.AttackDamage)
            {
                action.key = Key.HeavyAttack;
                action.value = Strength(i) * 100 / actor.Unit.AttackDamage;
                action.displayName = Role(i) switch { Root or Hook => "뿌리 솟기", Knuckle => "옹이 강타", Edge => "내려찍기", _ => "돌진" };
            }
            return new MonsterActionResolver.Step(actor, action, target, false)
            {
                TreeRole = Role(i), Growth = Growth(i)
            };
        }

        internal float Growth(int i)
        {
            if (Hp(i) == 0 || (Round == 1 && Role(i) != Ward)) return 0;
            return Role(i) switch
            {
                Knuckle => Broken(i) ? 0 : 1,
                Edge => Broken(i) ? 0 : Round == 2 ? .55f : 1,
                Root or Hook => Held(i) != null ? 1 : Burrowing(i) && Active(i) && !Interrupted(i) ? OpenRoots : 0,
                Sap => Healing(i) && !Spilt(i) && Active(i) ? 1 : Round is 2 or 4 ? .4f : 0,
                Ward => Active(i) && HasNeighbour(i) && Bark(i) > 0 ? .46f + .54f * Bark(i) / CoverLimit : 0,
                Husk => Bark(i) > 0 ? .48f + .52f * Bark(i) / 12 : 0,
                _ => 0
            };
        }

        // 옆 수호목의 방어도만큼 먼저 막는다. 철갑 수호목은 본체도 같은 방어도로 지킨다. 반동, 화상, 연쇄에서 튄 피해는 직격이 아니다.
        internal int Absorb(int slot, int incoming, bool commit, bool direct = true)
        {
            int left = incoming;
            if (direct)
                for (int i = 0; i < trees.Length && left > 0; i++)
                    if (Covers(i, slot)) left = Spend(i, left, commit);
            if (Role(slot) == Husk) left = Spend(slot, left, commit);
            return left;
        }

        int Spend(int slot, int amount, bool commit)
        {
            int taken = Math.Min(amount, Bark(slot));
            if (commit) trees[slot].bark -= taken;
            return amount - taken;
        }

        internal void Hit(int i, int damage)
        {
            if (Binds(Role(i)))
            {
                trees[i].bound = null;
                if (trees[i].ready) Watched = null;
                trees[i].ready = false;
            }
            if (Burrowing(i) && damage > 0) trees[i].interrupted = true;
            if (Healing(i) && damage > 0) trees[i].spilt = true;
        }

        internal void OnBlock(int i, MonsterActionResolver.Step ticket)
        {
            if (Role(i) is not (Edge or Knuckle) || ticket.Action.key != Key.HeavyAttack || Broken(i)) return;
            ref var t = ref trees[i];
            t.broken = true;
            t.stuck = t.role == Edge && Round >= 3;
            var unit = actors[i].Unit;
            // HP는 여기서 확정한다. 마지막 손날이 닿을 때까지 모델만 남긴다.
            if (unit.TryGetComponent<TreantGrowth>(out var growth) && growth.HasPresenter)
                growth.HoldingImpact = true;
            ticket.Fracture = unit.TakeDamage(12);
        }

        // 가방에서 빼거나 복사하지 않는다. 같은 보석이 여럿이어도 예고한 실물 한 개만 잡는다.
        internal static bool CanSnare(BagItem item)
        {
            if (item == null || item.Locked) return false;
            var record = item.Record;
            if (record.Effect == EffectKey.PulseCore ||
                record.Effect == EffectKey.RemedyPouch && (item.Bottles <= 0 || item.HealPerBottle <= 0)) return false;
            return record.category is ItemCategory.Armor or ItemCategory.Gem or ItemCategory.Consumable or
                ItemCategory.Support || record.category == ItemCategory.Event && ItemLinks.CanUse(record);
        }

        internal void PrepareHook(BagItem item)
        {
            if (!Binding || !CanSnare(item) || Watched != null) return;
            for (int i = 0; i < trees.Length; i++)
                if (Held(i) != null) return;
            for (int i = 0; i < trees.Length; i++)
            {
                if (!CanReach(i)) continue;
                trees[i].ready = true;
                Watched = item;
                return;
            }
        }

        internal BagItem Held(int i) => Binds(Role(i)) && Active(i) ? trees[i].bound : null;

        internal BagItem Captured
        {
            get
            {
                for (int i = 0; i < trees.Length; ++i)
                    if (Held(i) is { } item) return item;
                return null;
            }
        }

        internal TreantRole Holder(BagItem gear)
        {
            if (gear != null)
                for (int i = 0; i < trees.Length; i++)
                    if (Held(i) == gear) return Role(i);
            return None;
        }

        internal void CancelWatch()
        {
            Watched = null;
            for (int i = 0; i < trees.Length; i++) trees[i].ready = false;
        }

        internal void Used(BagItem item, int slot, bool usable)
        {
            if (!Binding || !ItemLinks.Direct(item)) return;
            for (int i = 0; i < trees.Length; i++)
            {
                if (!Binds(Role(i))) continue;
                ref var t = ref trees[i];
                if (!t.ready) continue;
                if (usable && slot != i && Waiting(i) && Holder(Watched) == None) t.bound = Watched;
                t.ready = false;
                Watched = null;
            }
        }
    }
}
