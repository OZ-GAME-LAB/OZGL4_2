using OZGL4.Monsters;
using UnityEngine;
using static UnityEngine.Mathf;
using static OZGL4.Monsters.BossMove;
using static GameLab.UI.BossParticles;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        BossTurn observed;
        BossBeat beat, lastVitals;
        BossMoveArt art;
        GameObject thorn, fireball;
        Quaternion barkRelease;
        Transform grip;
        Vector3 handoff, flareAt;
        Color response;
        float flareAge = 10;
        int change;
        bool launched, sounded, hadWard, afterSlam;
        readonly bool[] alive = new bool[4];
        readonly Vector3[] positions = new Vector3[4];
        // A sweep can shatter both altars at once. Track each transfer and its destination separately.
        struct Fracture
        {
            public BossAlly role;
            public Vector3 at;
            public float age;
        }
        readonly Fracture[] fragments = new Fracture[4];

        void ClearProps()
        {
            if (thorn) thorn.SetActive(false);
            if (fireball) fireball.SetActive(false);
        }

        void Prop(ref GameObject prop, GameObject prefab, Vector3 at, Quaternion spin, float size)
        {
            if (!prefab || size <= .005f)
            {
                if (prop) prop.SetActive(false);
                return;
            }
            if (!prop) prop = Object.Instantiate(prefab, stage.transform);
            if (!prop.activeSelf) prop.SetActive(true);
            prop.transform.SetPositionAndRotation(at, spin);
            prop.transform.localScale = Vector3.one * size;
        }

        void Respond(Vector3 at, Color tint, AudioClip clip)
        {
            flareAt = at;
            flareAge = 0;
            response = tint;
            if (!still) Sound(clip, .53f);
        }

        static int ProgressOf(BossTurn state, MonsterCondition main, int mana) => state.Move switch
        {
            Roots => state.Cut ? 1 : 0, Bark or Mirror => Min(2, state.Direct),
            Rain => state.RainMask, Fog => state.Revealed ? 1 : 0, Heat => Min(1, state.Gear),
            Wing or Slam => state.Broken(main) ? 1 : 0, Eclipse => Min(3, mana), _ => 0
        };

        Vector3 BarkGrip(Vector3 palm, out Quaternion tilt)
        {
            if (!grip && rightHand)
                grip = System.Array.Find(rightHand.GetComponentsInChildren<Transform>(true), b => b.name == "TreantRDigit22");
            var across = facing * Vector3.right;
            var aim = facing * Vector3.forward;
            var branch = grip ? grip.position - palm : Vector3.down * .47f;
            var axis = branch.sqrMagnitude > .0001f ? branch.normalized : Vector3.down;
            var outward = (aim * .62f - across * .34f + stageEye * .52f).normalized;
            var grasp = Vector3.ProjectOnPlane(-axis, outward);
            if (grasp.sqrMagnitude < .003f) grasp = Vector3.up;
            tilt = Quaternion.LookRotation(outward, Vector3.Slerp(Vector3.up, grasp.normalized, .47f))
                * Quaternion.Euler(-8, -16, 32) * Quaternion.Euler(-24, -120, 0);
            return palm + branch * .57f + stageEye * .39f + aim * .33f;
        }

        // Freeze the source once per telegraph. Flinching, a melee dash and the camera
        // must not displace a suspended projectile or drag its mark along the floor.
        Vector3? eclipseAnchor;

        Vector3 Sun()
        {
            if (!eclipseAnchor.HasValue)
            {
                // Lock the sphere just outside the near side of the boss's base.
                var near = Vector3.Cross(stageRight, Vector3.up);
                if (Vector3.Dot(near, stageEye) < 0) near = -near;
                var p = origin + stageRight * .081f + near * 4.07f;
                p.y = floor.transform.position.y + floor.SampleHeight(p) + 1.33f;
                eclipseAnchor = p;
            }
            return eclipseAnchor.Value;
        }

        Vector3 PyreAt(int i) => heroAnchor + stageRight * ((i - 1) * .76f);

        // Store world-space origins before the simulation advances to the next
        // turn. A melee lunge or a new target must never drag the warning along.
        // The flare stays where the ball broke, even while the attacker retreats.
        readonly (Vector3 at, float started, int neighbours, bool active)[] emberFalls =
            new (Vector3, float, int, bool)[3];

        void PaintEmbers()
        {
            if (!dragon || !second) return;
            for (int i = 0; i < emberFalls.Length; i++)
            {
                var burst = emberFalls[i];
                if (!burst.active) continue;
                float age = clock - burst.started;
                if (age >= .64f || closing || still || age < 0)
                {
                    emberFalls[i] = default;
                    continue;
                }
                if (root.HasModal) continue;
                particles.CinderBlast(burst.at, age, i, 1, false);
                if (age < .32f)
                {
                    Illuminate(burst.at, Amber, 54 * Exp(-age * 12));
                    for (int slot = 0; slot < cores.Length; ++slot)
                        if ((burst.neighbours & (1 << slot)) != 0)
                            particles.EmberSpray(burst.at, cores[slot], age, slot);
                }
            }
        }

        readonly Vector3[] cores = new Vector3[3];
        BossTurn arrayOwner;
        void AnchorRain(BossTurn turn)
        {
            if (arrayOwner == turn) return;
            arrayOwner = turn;
            for (int i = 0; i < 3; ++i)
            {
                var unit = encounter.UnitAt(i + 1);
                if (unit && unit.TryGetComponent<BossCompanion>(out var part) && part.Orb)
                    cores[i] = part.Core;
                else
                {
                    var p = BossCompanion.OrbBase(heroAnchor, origin, stageRight, i);
                    p.y = actors.GroundAt(p) + BossCompanion.OrbHeight(i);
                    cores[i] = p;
                }
            }
        }

        Vector3 MeteorAt(int i, float t) =>
            cores[i] + Vector3.up * (still ? 0 : .048f * Sin(t * 4.7f + i * 2));

        void RainWarning(BossTurn state, float t, float pulse)
        {
            AnchorRain(state);
            for (int i = 0; i < 3; i++)
            {
                if (!state.Alive(i + 1)) continue;
                var p = MeteorAt(i, t);
                float seed = still ? 1 : InverseLerp(.012f, .344f, elapsed - (i == 1 ? 0 : i == 0 ? .051f : .104f));
                float lit = SmoothStep(0, 1, seed);
                if (seed < 1)
                    particles.DrawIn(p, Cinder, t, .51f * Sin(PI * seed), .73f);
                bool focus = hud.AimingAt(i + 1);
                bool hover = hud.MonsterFocus?.Hovered(i + 1) == true;
                matter.Meteor(p, i, lit);
                particles.Meteor(p, t, i, lit * (still ? .61f : 1));
                if (focus || hover)
                {
                    var stone = p;
                    stone.y = actors.GroundAt(p) + .032f;
                    if (hover && !focus) particles.PyreMarker(stone, t, i, .78f * lit);
                    if (!still) particles.Kindling(p, t, .34f * lit);
                    Illuminate(p, Amber, (hover ? 17 : 14) * pulse * lit);
                }
                else if (i == 1 || state.Rain == 1) Illuminate(p, Cinder, pulse * 10 * lit);
                if (!still) particles.PyreMarker(PyreAt(i), t, i, .51f * lit);
            }
        }

        float crackAge, shatterAge;

        Vector3 MirrorCenter
        {
            get
            {
                var at = origin + facing * Vector3.forward * 3.71f - stageRight * .32f;
                at.y = floor.transform.position.y + floor.SampleHeight(at) + 2.07f;
                return at;
            }
        }

        void MirrorWings(Vector3 player, float t, float strength)
        {
            if (strength < .002f || change > 1 && shatterAge >= .36f) return;
            var normal = (stageEye + facing * Vector3.forward * .94f).normalized;
            var center = MirrorCenter;
            float age = change > 1 ? shatterAge : crackAge;
            float open = change == 0 ? 0 : SmoothStep(0, 1, InverseLerp(.049f, .34f, crackAge));
            bool broken = change > 1;
            float release = broken ? SmoothStep(0, 1, shatterAge / .36f) : 0;
            float flash = 1 - SmoothStep(0, 1, age / .24f);
            if (age < .54f) center -= normal * (.142f * Sin(age * 27) * Exp(-age * 10));
            particles.MirrorWings(center, normal, t, strength, open, release, flash);
            var hue = Color.Lerp(Iris, Amber, open);
            Illuminate(center + normal * .08f, hue, strength * (1 - release) *
                (1.13f - .61f * open + 5 * flash));
            if (change == 1 && age < .344f)
                particles.Ricochet(center, player + Vector3.up * .86f, age);
        }

        void Signals(BossTurn state, Vector3 player, Vector3 chest, Vector3 mouth, float t)
        {
            int mana = run.player ? run.player.CurrentMp : 0;
            int next = ProgressOf(state, encounter.Condition(0), mana);
            if (observed != state)
            {
                if (state.Bloom && state.Alive(1)) Sound(Cue(Accent.Surge), .5f);
                if (state.Move == Wing && next == 0 && !still)
                    Sound(Cue(Accent.ScaleLock), .4f);
                afterSlam = state.Move == Quake && observed is { Move: Slam, Delivered: true };
                observed = state;
                weaknessHeard = false;
                if (state.Move == Wing) Resonate(Foley.Windup);
                else if (state.Move == Heat) Resonate(Foley.Scales);
                eclipseAnchor = null;
                crackAge = shatterAge = 4;
                planted = uprooted = false;
                change = next;
                hadWard = state.Shield > 0;
                for (int i = 1; i < alive.Length; i++) alive[i] = state.Alive(i);
            }
            if (!weaknessHeard && state is { Move: Fog, Revealed: true, Spent: true })
            {
                weaknessHeard = true;
                Resonate(Foley.Reveal);
            }
            if (change != next)
            {
                ScoreChange(state);
                if (state.Move == Mirror)
                {
                    if (next == 1) crackAge = 0;
                    else shatterAge = 0;
                }
                if (state.Move is Wing or Bark)
                {
                    bool wing = state.Move != Bark;
                    var part = matter.PlateCenter(wing, next == 1 ? 1 : -1);
                    if (!wing) SnapResin(part, 1);
                    matter.Break(part, state.Move, wing ? .76f : 1.1f);
                    if (state.Move == Wing || next - change == 2)
                    {
                        if (!wing) SnapResin(matter.PlateCenter(false, 1), .83f);
                        matter.Break(matter.PlateCenter(wing, next == 1 ? -1 : 1), state.Move, wing ? .76f : 1);
                    }
                }
                if (state.Move == Rain)
                {
                    int broken = change & ~next;
                    bool first = true;
                    for (int i = 0; i < 3; i++)
                    {
                        if ((broken & (1 << i)) == 0 || Holding(i + 1)) continue;
                        Resonate(OrbSound(i));
                        Soften(.646f, .21f);
                        var at = MeteorAt(i, t);
                        int sides = ((1 << i) << 1) | ((1 << i) >> 1);
                        emberFalls[i] = (at, clock, next & sides, true);
                        matter.Break(at, Rain, 1.06f);
                        HeatBurst(at, Vector3.up, .97f);
                        if (first)
                        {
                            Sound(Cue(Accent.Flare), .48f);
                            Sound(Cue(Accent.Pyre), .37f);
                        }
                        first = false;
                    }
                }
                if (state.Move == Slam && next == 1) matter.Break(heroAnchor + Vector3.up * .12f, Slam, .77f);
                if (state.Move == Roots) matter.Break(heroAnchor + Vector3.up * .57f, Roots, .67f);
                switch (state.Move)
                {
                    case Roots: Respond(heroAnchor + Vector3.up * .85f, Nectar, Cue(Accent.Splinter)); break;
                    case Fog: Respond(chest + stageEye * 1.51f, Nectar, Cue(Accent.Release)); break;
                    case Mirror:
                        Sound(Cue(next == 1 ? Accent.Facets : Accent.Shatter), next == 1 ? .43f : .38f);
                        break;
                    case Heat:
                        var throat = matter.ReverseScale(0);
                        if (state.HeatedHit)
                        {
                            HeatBurst(throat, stageEye, .66f);
                            matter.Break(throat, Heat, .67f);
                            Respond(throat, Cinder, Cue(Accent.Flare));
                        }
                        else
                        {
                            // The first action closed the weak point without hitting it.
                            flareAge = 0;
                            flareAt = throat;
                            response = Color.clear;
                            Sound(Cue(Accent.Buckle), .28f);
                        }
                        break;
                    case Bark: Respond(matter.PlateCenter(false, next == 1 ? 1 : -1), Amber, Cue(next == 2 ? Accent.Splinter : Accent.Buckle)); break;
                    case Slam: Respond(heroAnchor + Vector3.up * .18f, Amber, Cue(Accent.Release)); break;
                    case Wing: Respond(matter.PlateCenter(true, -1), Glacier, Cue(Accent.Shatter)); break;
                    case Eclipse: Respond(Sun(), Iris, tick); break;
                }
                change = next;
            }
            if (hadWard && state.Shield == 0)
            {
                hadWard = false;
                Respond(chest, Glacier, Cue(Accent.Shatter));
            }
            float growth = SmoothStep(0, 1, InverseLerp(0, .49f, elapsed));
            float pulse = .88f + .12f * Sin(t * 5);
            var talon = rightHand ? rightHand.position : chest;
            var right = stageRight;
            var face = chest + stageEye * 1.19f;
            if (state.Shield > 0)
            {
                matter.Ward(pulse);
                particles.Rime(chest, 1.92f, pulse * .88f, t);
            }
            if (!state.Hidden && !encounter.Condition(0).SkipAction)
            {
                switch (state.Move)
                {
                    case Roots:
                        float vine = state.Cut ? 1 - InverseLerp(0, .34f, flareAge) : growth;
                        matter.Roots(heroAnchor, vine);
                        Illuminate(heroAnchor + Vector3.up * .18f, Nectar, vine * pulse * 1.92f);
                        break;
                    case Pitch:
                        var rim = BarkGrip(talon, out var angle);
                        matter.LooseBark(rim, angle, growth, .41f * pulse);
                        Illuminate(rim, Amber, 4.4f * pulse);
                        break;
                    case Slam:
                        if (next == 0)
                        {
                            int stagger = Clamp(encounter.Condition(0).Stagger - state.StartStagger, 0, 3);
                            matter.Tremor(heroAnchor, facing, 3 - stagger, growth, false);
                            matter.SplitEarth(heroAnchor, .86f * growth);
                            Illuminate(heroAnchor, Amber, growth * pulse * 14);
                        }
                        if (leftHand) matter.AmberFlecks(leftHand.position, .67f, pulse);
                        matter.AmberFlecks(talon, .67f, pulse);
                        break;
                    case Quake:
                        QuakeWarning(growth, pulse, afterSlam);
                        break;
                    case Fog:
                        if (!state.Spent && veiledTurn == null) matter.Leaves(chest, pulse * .48f);
                        break;
                    case Bark:
                        if (state.Direct < 2)
                        {
                            matter.Husk(state.Direct, growth);
                            Illuminate(matter.PlateCenter(false, -1), Amber, 3.6f * pulse);
                        }
                        break;
                    case Drain:
                        var drainFrom = player + Vector3.up * .84f;
                        var knot = chest + stageEye * .63f;
                        matter.Siphon(drainFrom, knot, growth * .72f, -1, false);
                        particles.DrawIn(knot, Nectar, t, .37f * growth, .97f);
                        Illuminate(knot, Nectar, 6 * pulse);
                        break;
                    case Dive:
                        matter.Foreclaws(growth, 0);
                        matter.Landing(heroAnchor, facing, growth);
                        Illuminate(heroAnchor + Vector3.up * .12f, Cinder, growth * pulse * 15);
                        break;
                    case Wing:
                        if (next == 0)
                        {
                            int strain = encounter.Condition(0).Stagger - state.StartStagger;
                            matter.Wings(growth, strain);
                            var point = matter.PlateCenter(true, -1);
                            var wind = Vector3.ProjectOnPlane(heroAnchor - origin, Vector3.up).normalized;
                            for (int s = -1; s <= 1; s += 2)
                                particles.WingDraft(chest, matter.PlateCenter(true, s), wind, s, t, growth * (.85f - .19f * strain), 0);
                            Illuminate(point, Glacier, 6 * pulse);
                            if (elapsed < .63f)
                            {
                                float sweep = InverseLerp(.05f, .63f, elapsed);
                                for (int side = -1; side <= 1; side += 2)
                                {
                                    var palm = matter.PlateCenter(true, side);
                                    var trail = Vector3.Lerp(chest, palm, sweep);
                                    particles.Rime(trail, .49f, .57f * Sin(PI * sweep), t);
                                }
                            }
                            if (state.Covered > 0 && state.Alive(state.Covered) && encounter.UnitAt(state.Covered) is { } guarded)
                            {
                                var escort = matter.Cover(guarded.transform);
                                particles.Rime(escort, .86f, .93f * growth, t);
                                particles.Transfer(matter.PlateCenter(true, -1), escort, t * .67f, Glacier, pulse * .58f, .36f);
                            }
                        }
                        break;
                    case Mirror:
                        MirrorWings(player, t, growth);
                        break;
                    case Heat:
                        float open = state.Gear == 0 ? growth :
                            1 - InverseLerp(0, state.HeatedHit ? .126f : .348f, flareAge);
                        if (open > 0)
                        {
                            var scale = matter.ReverseScale(open);
                            particles.Kindling(scale, t, open * .655f);
                            Illuminate(scale, Cinder, 8 * pulse * open);
                        }
                        break;
                    case Rain:
                        RainWarning(state, t, pulse);
                        break;
                    case Eclipse:
                        var sunset = Sun();
                        Illuminate(sunset, Iris, 4.7f * pulse);
                        matter.Singularity(sunset, Min(3, mana), growth, stageRight, 0);
                        particles.Occult(sunset, t, growth);
                        break;
                }
            }
            bool split = false;
            for (int i = 1; i <= 3; i++)
            {
                var role = state.Role(i);
                if (role is BossAlly.None or BossAlly.Fireball) continue;
                Color tint = Tint(role);
                if (state.Alive(i) && encounter.UnitAt(i) is { } unit && !unit.IsDead)
                {
                    var p = unit.ProjectileOrigin(unit.transform.position + Vector3.up * .73f);
                    positions[i] = p;
                    var foot = unit.transform.position;
                    float radius = role is BossAlly.Ember or BossAlly.Ash ? 1.19f : .96f;
                    particles.Sanctuary(foot, radius, t, i, tint, pulse);
                    if (role is BossAlly.FireEgg or BossAlly.AshEgg)
                        Illuminate(foot + Vector3.up * .54f, tint, 6 * pulse);
                    switch (role)
                    {
                        case BossAlly.Flame or BossAlly.Scale:
                            bool hot = role == BossAlly.Flame;
                            var jewel = p + Vector3.up * (.21f + .093f * Sin(3.7f * t));
                            if (hot) matter.Meteor(jewel, 7, pulse, .224f);
                            else particles.Rime(jewel, .44f, pulse, t);
                            particles.Offering(jewel, t, tint, hot, pulse);
                            particles.Transfer(p, hot ? mouth : face + right * .87f, t, tint, 1, hot ? .61f : .49f);
                            break;
                        case BossAlly.Bud or BossAlly.Flower:
                            particles.Transfer(p, chest, t, Nectar, .23f, .54f);
                            matter.Sap(p, chest, .82f, false);
                            break;
                        case BossAlly.FireEgg or BossAlly.AshEgg:
                            matter.Nest(foot, role == BossAlly.FireEgg, growth);
                            break;
                        case BossAlly.Ash or BossAlly.Shell:
                            particles.Rime(p, .69f, pulse, t); break;
                    }
                }
                else if (alive[i])
                {
                    alive[i] = false;
                    fragments[i] = new Fracture { role = role, at = positions[i] };
                    OnBroken(role);
                    var material = role switch
                    {
                        BossAlly.Spines or BossAlly.Thorn => Bark,
                        BossAlly.Flower or BossAlly.Bud => Sap,
                        BossAlly.Ash or BossAlly.AshEgg or BossAlly.Scale or BossAlly.Shell => Wing,
                        _ => Heat
                    };
                    if (role is BossAlly.Flame or BossAlly.FireEgg or BossAlly.Ember)
                        HeatBurst(positions[i], Vector3.up, .9f);
                    else if (role is BossAlly.Scale or BossAlly.AshEgg or BossAlly.Ash)
                        LoosenEarth(positions[i], .78f);
                    else if (role == BossAlly.Thorn && art && props[i] && matter.Holder == props[i])
                    {
                        var freed = matter.LastCaptive;
                        matter.Break(freed, Grove, .51f);
                        Puff(art.crack, freed, Vector3.up, .36f, new Color(.83f, 1, .34f, .81f), 9);
                    }
                    matter.Break(positions[i], material, .68f);
                    Sound(BrokenClip(role), split ? .33f : .54f);
                    split = true;
                }
            }
        }

        // The original breath plays after the encounter has released the altar slots.
        void Fractures(float dt, Vector3 player, Vector3 chest)
        {
            for (int i = 1; i < fragments.Length; i++)
            {
                ref var part = ref fragments[i];
                if (part.role == BossAlly.None) continue;
                part.age += dt;
                float u = Clamp01(part.age / .61f);
                var tint = Tint(part.role);
                particles.Opening(part.at, u, tint, 1.22f);
                RewardPath(part, i, dt);
                if (part.role is BossAlly.Flame or BossAlly.Scale or BossAlly.Flower or BossAlly.Spines)
                {
                    var target = part.role is BossAlly.Flame or BossAlly.Spines ? chest : player + Vector3.up * .87f;
                    particles.Reward(part.at, target, u, tint, i);
                    if (u > .61f)
                    {
                        float arrived = InverseLerp(.61f, 1, u);
                        particles.Opening(target, arrived, tint, .72f);
                        Illuminate(target, tint, 11 * (1 - arrived));
                    }
                }
                if (u >= 1) part = default;
            }
        }

        static Color Tint(BossAlly role) => role switch
        {
            BossAlly.Flame or BossAlly.FireEgg or BossAlly.Ember => Cinder,
            BossAlly.Scale or BossAlly.AshEgg or BossAlly.Ash or BossAlly.Shell => Glacier,
            BossAlly.Flower or BossAlly.Bud => Nectar, _ => Amber
        };

        readonly BossCompanion[] props = new BossCompanion[4];

        void DrawCompanions(BossTurn state)
        {
            for (int i = 1; i <= 3; i++)
            {
                // The encounter advances before the last thorn fires. Keep drawing the
                // outgoing actor until its own exit finishes, including a simultaneous swap.
                var part = props[i];
                var unit = state.Role(i) != BossAlly.None ? encounter.UnitAt(i) : null;
                if (unit && (!part || part.transform != unit.transform))
                {
                    if (part && part.Queued) matter.Ornament(part);
                    props[i] = part = unit.GetComponent<BossCompanion>();
                }
                if (!part || !part.Ornament) continue;
                matter.Ornament(part);
                if (part.Role == BossAlly.Thorn && !HoldingVine(state) && part.Grip > 0 && state.BoundItem is { } item &&
                    state.Role(i) == BossAlly.Thorn && run.ui.inventory && run.ui.inventory.library)
                {
                    var held = run.ui.inventory.library.Find(item);
                    if (held?.model && held.modelMaterial)
                    {
                        matter.Captive(part, held);
                        particles.PollenKnot(matter.LastCaptive, part.Grip, clock);
                    }
                }
            }
        }

        bool cracked;
        Vector3 plantedAt;
        bool planted, uprooted;

        void ReturningRoots(Vector3 target, float wave, bool tremor)
        {
            float light = tremor ? 11 + 26 * wave : 0;
            if (actors.TreantReturn(out var feet, out float phase))
            {
                if (phase < .26f)
                {
                    planted = true;
                    plantedAt = feet;
                    plantedAt.y = origin.y;
                }
                if (planted)
                {
                    if (!uprooted && phase >= .235f)
                    {
                        uprooted = true;
                        Sound(Cue(Accent.Rise), .41f);
                    }
                    matter.Burrow(plantedAt, origin, phase);
                    float gather = SmoothStep(0, 1, InverseLerp(.12f, .32f, phase));
                    float settle = 1 - SmoothStep(0, 1, InverseLerp(.59f, .86f, phase));
                    var crest = Vector3.Lerp(plantedAt, origin, SmoothStep(0, 1, InverseLerp(.23f, .58f, phase)));
                    target = Vector3.Lerp(target, crest + Vector3.up * .51f, gather);
                    light = Lerp(light, 37 * settle, gather);
                }
            }
            if (light > .01f) Illuminate(target, Amber, light);
        }

        void QuakeWarning(float growth, float pulse, bool continuing)
        {
            // The aftershock reopens the same fault. Keep its rim through the turn banner.
            float residual = continuing ? 1 - growth : 0;
            matter.Tremor(heroAnchor, facing, 3, .95f * residual + 1.18f * growth, true);
            matter.SplitEarth(heroAnchor, residual + 1.24f * growth);
            Illuminate(heroAnchor, Amber, 11 * residual + growth * pulse * 19);
        }

        BossTurn veiledTurn;
        Vector3 mistAt;
        float mist, clearing;

        // A normal enemy action takes over as soon as the player passes. Let the last
        // pocket of fog clear in world space even when there is no custom attack beat.
        void PaintMist(float t, float dt)
        {
            if (dragon || !second || closing || shift >= 0 || still || root.HasModal || matter == null)
            {
                veiledTurn = null;
                return;
            }
            var state = encounter.Boss;
            bool hidden = state is { Hidden: true } && !actors.PlayingActions &&
                battle.Phase == OZGL4.BattleCore.BattlePhase.PlayerTurn && !hud.turnBanner.ShowingEnemy &&
                !encounter.Condition(0).SkipAction;
            if (hidden)
            {
                if (state != veiledTurn)
                {
                    veiledTurn = state;
                    mistAt = (heart ? heart.position : origin + Vector3.up * 1.72f) + stageEye * .44f;
                    mist = clearing = 0;
                }
                mist = MoveTowards(mist, 1, dt / .39f);
            }
            else
            {
                if (veiledTurn == null) return;
                clearing += dt / (veiledTurn.Revealed ? .59f : .48f);
                if (clearing >= 1) { veiledTurn = null; return; }
            }
            float gain = SmoothStep(0, 1, mist);
            float clear = SmoothStep(0, 1, clearing);
            particles.CanopyMist(mistAt, t, clear, gain);
            matter.Leaves(mistAt, gain * (1 - clear));
        }

        bool PaintPattern(float t, float delta)
        {
            PaintMist(t, delta);
            if (matter != null && second && !closing && shift < 0 && !still && !root.HasModal && encounter.Boss != null)
                DrawCompanions(encounter.Boss);
            if (matter != null && !closing && !still && !root.HasModal && actors.HatchAge >= 0)
            {
                ClearProps();
                if (!cracked) { Sound(Cue(Accent.Hatch), .68f); Resonate(Foley.Hatch); }
                cracked = true;
                float age = actors.HatchAge;
                for (int i = 1; i <= 2; ++i)
                {
                    if (encounter.Boss?.Alive(i) != true || !encounter.UnitAt(i)) continue;
                    var at = encounter.UnitAt(i).transform.position;
                    var tint = Tint(encounter.Boss.Role(i));
                    float u = InverseLerp(.123f, .92f, age - (i - 1) * .062f);
                    if (u <= 0) continue;
                    float plume = 1 - SmoothStep(0, 1, u * 1.94f);
                    if (i == 1) particles.Kindling(at + Vector3.up * .42f, t, plume);
                    else matter.Blossom(at, u, tint, i, true);
                    particles.Loam(at, facing * Vector3.forward, u, .66f, Topsoil, .91f);
                    particles.Opening(at + Vector3.up * .67f, u * 1.35f, tint, .86f);
                    Illuminate(at, tint, plume * 11);
                }
                return true;
            }
            cracked = false;
            if (!second || closing || shift >= 0 || actors.PatternBeat == null && actors.PlayingActions)
            {
                ClearProps();
                if (second && dragon && !closing && shift < 0 && !still && !root.HasModal && matter != null)
                    Offering();
                // Breaking the aftershock clears the fissures under the player, but the
                // original strike still needs its underground return to the boss slot.
                if (second && !closing && shift < 0 && !still && !root.HasModal &&
                    observed is { Move: Slam } && matter != null && actors.player)
                {
                    var target = heroAnchor;
                    float wave = Clamp01(1 - Abs(contactTime - .19f) * 2.44f);
                    if (observed.Delivered)
                    {
                        matter.Tremor(target, facing, 3, .95f + .38f * wave, contactTime < .89f || encounter.Boss?.Move == Quake);
                        matter.SplitEarth(target, 1 + .76f * wave);
                    }
                    ReturningRoots(target, wave, observed.Delivered);
                }
                return false;
            }
            var state = encounter.Boss;
            if (state == null || !actors.player) return false;
            var next = actors.PatternBeat;
            if (next != null && next != lastVitals && next.BossHpChange != 0 && (!next.IsSupport || still) && next.Settled &&
                !root.HasModal && encounter.UnitAt(0) is { } owner && owner && !owner.IsDead)
            {
                // Only refresh this plate. The next turn's intent is still secret.
                lastVitals = next;
                hud.Guide?.ShowHealth(0, owner.CurrentHp);
                hud.ShowValue(next.BossHpChange < 0 ? BattleValue.Damage : BattleValue.Heal,
                    Abs(next.BossHpChange), hud.DamageOrigin(0), still);
            }
            var chest = heart ? heart.position : origin + Vector3.up * 1.72f;
            chest += stageEye * .44f;
            if (state.Move == Nest && (next?.Following != true || still)) ReportDrain(state, next, chest);
            if (state.Move == Grove) ReportVine(state, next);
            if (state.Revealed && !state.Spent && state != reportedWeakness && !root.HasModal &&
                !actors.PlayingActions && !hud.turnBanner.ShowingEnemy &&
                battle.Phase == OZGL4.BattleCore.BattlePhase.PlayerTurn &&
                !(hud.itemCue && hud.itemCue.Presenting) && hud.Project(chest, out var point))
            {
                reportedWeakness = state;
                hud.Impact("약점 노출", point, new Color32(255, 216, 124, 255), still);
            }
            bool custom = state.Move != None;
            if (state.Move == Rain && matter != null && !actors.PlayingActions &&
                battle.Phase == OZGL4.BattleCore.BattlePhase.PlayerTurn)
            {
                AnchorRain(state);
                if (still || root.HasModal) RainWarning(state, t, 1);
            }
            if (still || root.HasModal || matter == null)
            {
                ClearProps();
                return custom;
            }
            var player = actors.player.position;
            var mouth = dragon && head ? Muzzle(head, jaw) : chest;
            flareAge += delta;
            crackAge += delta;
            shatterAge += delta;
            if (next != beat)
            {
                ClearProps();
                particles.ResetWake();
                beat = next;
                actionAccents.Clear();
                shotOriginSet = supportGiven = false;
                beatSounds.Clear();
                liftedDust = 0;
                clawImpact = false;
                launched = sounded = winding = rebound = false;
                fired = impacted = 0;
            }
            if (next != null)
            {
                ScoreStep(next);
                PerformBeat(next, player, chest, mouth, t);
            }
            else if (!hud.turnBanner.ShowingEnemy && battle.Phase == OZGL4.BattleCore.BattlePhase.PlayerTurn)
            {
                Signals(state, player, chest, mouth, t);
                if (state.Move == Wing) WingTell(state);
            }
            else if (state.Move == Quake && observed is { Move: Slam, Delivered: true })
                QuakeWarning(0, 1, true);
            Fractures(delta, player, chest);
            if (response.a > 0 && flareAge < .59f) particles.Opening(flareAt, flareAge / .59f, response, 1);
            return custom;
        }
    }
}
