using OZGL4.Monsters;
using System.Collections.Generic;
using System;
using OZGL4.BattleCore;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        // Collect actual combat notifications, not the text or screen coordinates
        // of other damage numbers. All effects released in one frame share its clock.
        sealed class RelayValue
        {
            public BossTurn turn;
            public BattleValue kind;
            public int slot, amount, hp, source;
            public float born, due;
            public bool reflected, flying;
            public Vector2 at;
            public Action refresh;
        }

        readonly List<RelayValue> relays = new(6);
        bool relayActive => !disposed && !closing && !battle.Finished && battle.Phase == BattlePhase.PlayerTurn && !ShortCast() && !root.HasModal && observed != null && observed == encounter.Boss && matter != null && hud && hud.isActiveAndEnabled;
        internal bool Resolving => relays.Count > 0 || returningItem;

        internal bool Holding(int slot)
        {
            for (int i = 0; i < relays.Count; i++)
                if (relays[i].slot == slot)
                    return true;
            return false;
        }

        internal bool HoldingPlayer => Holding(-1) || relayActive && (battle.RewardSource is BossAlly.Flower or BossAlly.Scale || observed.ReturningHit);

        internal bool RelayPlayer(BattleValue kind, int amount, Action refresh)
        {
            if (kind == BattleValue.Block && relayActive && observed is { Move: BossMove.Roots, Cut: false } && battle.RewardSource == BossAlly.None)
                Resonate(Foley.Parry);
            if (!relayActive || battle.RewardSource != (kind == BattleValue.Heal ? BossAlly.Flower : BossAlly.Scale))
                return false;
            if (amount > 0)
                relays.Add(new RelayValue { turn = observed, born = clock, due = .37f, kind = kind, amount = amount, slot = -1, refresh = refresh });
            return true;
        }

        internal bool RelayReflection(int blocked, int damage, Action refresh)
        {
            if (!relayActive || !observed.ReturningHit || damage <= 0 && blocked <= 0)
                return false;
            relays.Add(new RelayValue { turn = observed, born = clock, due = .229f, kind = BattleValue.Hurt, reflected = true, amount = damage, slot = -1, refresh = refresh });
            return true;
        }

        internal bool Relay(int slot, int amount, int hp, Action refresh)
        {
            if (!relayActive || battle.RewardSource is not (BossAlly.Spines or BossAlly.Flame or BossAlly.Fireball))
                return false;
            var signal = new RelayValue
            {
                turn = observed,
                born = clock,
                due = .37f,
                kind = BattleValue.Damage,
                slot = slot,
                amount = amount,
                hp = hp,
                at = hud.DamageOrigin(slot),
                refresh = refresh
            };
            if (battle.RewardSource == BossAlly.Fireball)
            {
                int target = slot - 1;
                int distance = 4;
                for (int i = 0; i < 3; i++)
                {
                    if ((battle.BlastRoots & (1 << i)) == 0 || Abs(i - target) >= distance)
                        continue;
                    distance = Abs(i - target);
                    signal.source = target + (i > target ? 1 : -1);
                }

                if (distance is not (1 or 2))
                    return false;
                signal.due = .205f * distance;
            }

            relays.Add(signal);
            return true;
        }

        void SettleValues(bool flush)
        {
            for (int i = 0; i < relays.Count;)
            {
                var value = relays[i];
                if (!flush && value.turn == encounter.Boss && clock - value.born < value.due)
                {
                    i++;
                    continue;
                }

                relays.RemoveAt(i);
                if (value.turn != encounter.Boss || battle.Finished)
                    continue;
                if (value.slot >= 0)
                {
                    if (value.hp > 0)
                        hud.Guide?.ShowHealth(value.slot, value.hp);
                    hud.ShowValue(BattleValue.Damage, value.amount, value.at, still);
                    if (value.slot > 0 && !still && value.hp == 0)
                    {
                        int at = value.slot - 1;
                        var core = cores[at];
                        emberFalls[at] = (core, clock, observed.RainMask & ((1 << at) >> 1 | (1 << at) << 1), true);
                        HeatBurst(core, Vector3.up, .85f);
                        Sound(Cue(at == 0 ? Accent.Cinder2 : Accent.Cinder3), .44f);
                        popped |= 1 << at;
                    }
                }
                else
                {
                    var point = value.reflected ? actors.player.position + Vector3.up * 2.09f : heroAnchor + Vector3.up * 2.05f;
                    if (hud.Project(point, out var at))
                    {
                        if (!value.reflected)
                            hud.ShowValue(value.kind, value.amount, at, still);
                        else if (value.amount > 0)
                            hud.ReflectionValue(value.amount, at, still);
                        else
                            hud.Impact("막기", at, new Color32(170, 218, 255, 255), still);
                    }
                }

                value.refresh?.Invoke();
            }
        }

        int popped;
        static Foley OrbSound(int i) => i == 0 ? Foley.OrbLeft : i == 1 ? Foley.OrbMiddle : Foley.OrbRight;
        static Foley SplashSound(int i, bool broken) => broken ? (i == 0 ? Foley.ChainLeft : i == 1 ? Foley.ChainMiddle : Foley.ChainRight) : (i == 0 ? Foley.SplashLeft : i == 1 ? Foley.SplashMiddle : Foley.SplashRight);
        void BlastChain()
        {
            for (int slot = 0; slot < 3; slot++)
                if ((popped & (1 << slot)) != 0)
                    matter.Break(cores[slot], BossMove.Rain, .949f);
            popped = 0;
            foreach (var signal in relays)
            {
                if (signal.slot <= 0)
                    continue;
                int i = signal.slot - 1;
                var start = signal.due - .205f;
                float t = clock - signal.born - frameDelta;
                bool broken = signal.hp <= 0;
                if (broken)
                {
                    matter.Meteor(cores[i], i, 1, .338f);
                    particles.Meteor(cores[i], clock, i, 1, Vector3.zero);
                }

                if (t < start)
                    continue;
                if (!signal.flying && t >= signal.due - (broken ? .171f : .166f))
                {
                    signal.flying = true;
                    Resonate(SplashSound(i, broken));
                }

                float front = InverseLerp(start, signal.due, t);
                var a = cores[signal.source];
                var b = cores[i];
                var axis = Vector3.Cross(Vector3.up, b - a).normalized;
                var energy = new Color(2.33f, .521f, .045f);
                var molten = new Color(2.71f, 1.18f, .11f);
                for (int j = 0; j < 3; j++)
                {
                    Vector3 Path(float u) => Vector3.Lerp(a, b, u) + (Vector3.up * (.23f + .22f * j) + axis * .21f * (j - 1)) * Sin(PI * u);
                    Trace(q => Path(Lerp(Max(0, front - .57f), front, q)), .072f + j * .04f, 2, front, j == 0 ? molten : energy, Sin(PI * front) * 1.71f, 13);
                    Glint(Path(front), .247f, 0, 5, front, molten, .961f);
                }
            }
        }

        bool returningItem;
        Vector3 freedItem;
        void OnBroken(BossAlly role)
        {
            switch (role)
            {
                case BossAlly.Thorn:
                    if (!heldArt?.model || !tile || !tile.icon || !canopy)
                        break;
                    returningItem = true;
                    freedItem = matter.LastCaptive;
                    OpenVine();
                    Resonate(Foley.Unbind);
                    break;
                case BossAlly.FireEgg:
                    Resonate(Foley.Amber);
                    break;
                case BossAlly.AshEgg:
                    Resonate(Foley.Cinder);
                    break;
                case BossAlly.Flower:
                case BossAlly.Spines:
                case BossAlly.Scale:
                case BossAlly.Flame:
                    Resonate(Foley.Splinter);
                    Resonate(role switch
                    {
                        BossAlly.Flower => Foley.Remedy,
                        BossAlly.Spines => Foley.Briar,
                        BossAlly.Scale => Foley.Cover,
                        _ => Foley.Reversal
                    });
                    break;
            }
        }

        void RewardPath(Fracture part, int slot, float delta)
        {
            float t = part.age - delta;
            bool guarding = part.role == BossAlly.Scale;
            bool affects = part.role is BossAlly.Spines or BossAlly.Flame;
            bool returning = part.role == BossAlly.Thorn && returningItem;
            if (!returning && !guarding && !affects && part.role != BossAlly.Flower)
                return;
            float arrive = returning ? .528f : .37f;
            float u = Ease(.017f, arrive, t);
            if (t >= arrive || part.age >= .61f)
            {
                if (t - delta < arrive || returning)
                {
                    Sound(Cue(affects ? Accent.Splinter : returning ? Accent.Release : guarding ? Accent.Facets : Accent.Surge), returning ? .27f : .35f);
                    if (returning)
                    {
                        EndVine();
                        returningItem = false;
                    }
                }

                return;
            }

            if (returning)
            {
                var dock = tile && tile.icon ? tile.icon.rectTransform : null;
                var canvas = dock ? dock.GetComponentInParent<Canvas>()?.rootCanvas : null;
                Vector2 target = dock && canvas ? RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, dock.TransformPoint(dock.rect.center)) : (Vector2)lens.WorldToScreenPoint(bagPoint);
                var dest = lens.ScreenToWorldPoint(new Vector3(target.x, target.y, lens.WorldToScreenPoint(playerCenter).z - 1f));
                Vector3 Path(float a) => Vector3.Lerp(freedItem, dest, a) + lens.transform.up * (Sin(PI * a) * 2.21f);
                var where = Path(u);
                var fade = Ease(.265f, .486f, 1 - u);
                DrawVine(freedItem, where, 0, 1, 1 - u, 0, true);
                CarriedModel(where, fade * (1 + .22f * Sin(PI * u)), -Sin(u * PI), 2.26f);
                Trace(q => Path(u * Lerp(.24f, 1, q)), .316f, 0, u * 5, fresh, Sin(u * PI) * .71f);
                Glint(where, .386f, 0, 5, u, fresh, fade);
                return;
            }

            var to = affects ? breast : playerCenter;
            var tint = guarding ? frost : affects ? new Color(2.43f, .57f, .071f) : new Color(.47f, 1.04f, .16f);
            var side = Vector3.Cross(Vector3.up, to - part.at).normalized;
            Vector3 Track(float r) => Vector3.Lerp(part.at, to, r) + (Vector3.up * 1.02f + side * (slot == 1 ? .48f : -.42f)) * Sin(PI * r);
            Trace(q => Track(Lerp(Max(0, u - .72f), u, q)), .263f, 0, u * 3, tint, Sin(u * PI) * 1.39f);
            Glint(Track(u), .54f, 0, 5, u, tint, Sin(u * PI) * 1.33f);
        }
    }
}
