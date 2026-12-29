using OZGL4.Monsters;
using UnityEngine;
using static UnityEngine.Mathf;
using static OZGL4.Monsters.BossMove;
using static GameLab.UI.BossParticles;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        void Illuminate(Vector3 p, Color c, float energy)
        {
            if (!glow || energy < glow.intensity) return;
            glow.color = c / Max(.1f, c.maxColorComponent);
            glow.transform.position = p + Vector3.up * .24f;
            glow.intensity = energy;
        }

        static readonly Color Topsoil = new(.45f, .32f, .196f);
        bool specialContact;

        void GroundCast(BossBeat step, Vector3 player, Vector3 hand, float t, float after)
        {
            var move = step.Move;
            float u = step.Phase;
            bool resin = move == Bark;
            bool piercing = move == Pitch;
            bool bound = move == Roots && change == 0;
            var axis = facing * Vector3.forward;
            var palm = move == Roots && leftHand ? (leftHand.position + hand) * .5f : hand;
            var dye = move == Roots && bound ? new Color(.78f, 1.54f, .314f) : Amber;
            float wind = SmoothStep(0, 1, InverseLerp(.056f, step.ReleaseAt * .91f, u));
            float travel = InverseLerp(step.ReleaseAt, step.ContactAt, u);
            float age = InverseLerp(step.ReleaseAt, 1, u);
            float charge = wind * (1 - SmoothStep(0, 1, travel * 2));
            if (bound) matter.Roots(heroAnchor, 1);
            if (resin && change < 2) matter.Husk(change, 1 - SmoothStep(0, 1, after));
            if (charge > .01f)
            {
                particles.DrawIn(palm + stageEye * .58f, dye, t, charge * .83f, 1.12f);
                Illuminate(palm, dye, charge * 16);
            }
            if (!launched)
            {
                handoff = palm + axis * (piercing ? .56f : .21f);
                if (!piercing) handoff.y = floor.transform.position.y + floor.SampleHeight(handoff) + .08f;
                launched = u >= step.ReleaseAt;
                if (launched)
                {
                    Sound(Cue(piercing ? Accent.Sting : Accent.Thud), piercing ? .52f : .56f);
                    if (!piercing)
                    {
                        LoosenEarth(handoff, .84f);
                        matter.Break(handoff, move, resin ? 1.23f : 1.04f);
                        particles.Impact(handoff, t, .81f);
                    }
                }
            }
            if (piercing)
            {
                var target = player + Vector3.up * .86f;
                float size = wind * (1 - SmoothStep(0, 1, after * 6));
                var point = matter.Barbs(handoff, target, travel, size);
                if (launched) particles.Wake(point, u, Amber, .063f, .389f, size);
                Illuminate(point, Amber, 13 * size);
            }
            else if (launched)
            {
                float force = step.Soft ? .63f : 1;
                bool bare = resin ? change >= 2 : !bound;
                var crest = matter.Uproot(handoff, heroAnchor, travel, after, resin, bare);
                float lift = 1 - SmoothStep(0, 1, after * 2.3f);
                particles.Loam(handoff, axis, age, 1.02f, Topsoil, .98f);
                particles.Loam(crest, axis, .13f + .74f * age, .67f, Topsoil, force * lift);
                particles.Opening(handoff + Vector3.up * .23f, age * 1.86f, dye, .93f);
                Illuminate(crest + Vector3.up * .56f, dye, (bare ? 14 : 19) * lift * force);
            }
        }

        void EclipseCast(BossBeat step, Vector3 middle, Vector3 mouth, float t)
        {
            float u = step.Phase;
            float pull = SmoothStep(0, 1, InverseLerp(.089f, .394f, u));
            // Pull the sphere into the gap behind the teeth. Interpolate on the
            // head-to-lip vector so the seat follows both jaw opening and boss scale.
            var exit = head ? Vector3.Lerp(head.position, mouth, .851f) : mouth;
            var throat = head ? Vector3.Lerp(head.position, mouth, .72f) : mouth;
            var core = Vector3.Lerp(Sun(), exit, pull) + (Vector3.up * .53f - stageRight * .52f) * Sin(PI * pull);
            float pressure = SmoothStep(0, 1, InverseLerp(.311f, step.ReleaseAt, u));
            float bleed = 1 - SmoothStep(0, 1, InverseLerp(step.ReleaseAt, .672f, u));
            float size = (1 - .82f * pull) * (.22f + .78f * bleed);
            if (step.Power <= 0)
            {
                float disperse = SmoothStep(0, 1, InverseLerp(.11f, step.ContactAt, u));
                var spent = Sun() + Vector3.up * (.77f * disperse);
                matter.Singularity(spent, 0, 1 - disperse, stageRight, 0);
                particles.Occult(spent, t, 1 - disperse);
                particles.Opening(spent, InverseLerp(.31f, 1, u), Iris, .67f);
                return;
            }
            float stop = 1 - SmoothStep(0, 1, InverseLerp(.731f, .811f, u));
            matter.Singularity(core, Min(3, step.SavedMana), size * stop, stageRight, pull);
            particles.Occult(core, t, size * stop);
            particles.DrawIn(exit, Iris, t, pressure * (.26f + .86f * bleed) * stop, 1.66f);
            if (pressure > .01f && stop > .005f)
                particles.DrawIn(exit, new Color(1.663f,.78f,2.68f), t, pressure * stop, .45f);
            if (u >= step.ReleaseAt && stop > 0)
            {
                if (!launched)
                {
                    Sound(Cue(Accent.Spit), .49f);
                    launched = true;
                }
                float edge = InverseLerp(step.ReleaseAt, step.ContactAt, u);
                var tip = Vector3.Lerp(exit, middle, edge);
                float energy = SmoothStep(0, 1, edge * 2.6f) * stop;
                float pulse = .99f + .064f * Sin(71 * t) + .055f * Cos(43 * t);
                matter.Jet(throat, tip, energy * pulse * 1.08f);
                particles.ArcLight(throat, tip, t, energy * .72f * pulse);
                particles.DrawIn(exit, new Color(2.62f, 1.59f, 3.57f), t, .81f * energy, .49f);
                if (step.Landed)
                    particles.DrawIn(middle, step.Blocked ? Glacier : Iris, t, energy * .86f, .91f);
            }
            Illuminate(core, Iris, (4.7f + 7.8f * pressure) * stop);
        }

        readonly Vector3[] launchers = new Vector3[4];

        BossTurn reportedDrain, reportedVine, reportedWeakness;

        void ReportVine(BossTurn state, BossBeat next)
        {
            if (next?.DelaysResult == true || state == reportedVine || state.BoundItem == null || root.HasModal) return;
            if (next != null)
            {
                if (!next.Entrance || next.Move != Grove || next.Phase < next.ReleaseAt) return;
            }
            else if (actors.PlayingActions || hud.turnBanner.ShowingEnemy ||
                battle.Phase != OZGL4.BattleCore.BattlePhase.PlayerTurn) return;
            var bag = hud.panel.bag;
            if (!bag) return;
            reportedVine = state;
            var name = state.BoundItem.Record.displayName;
            bool vowel = !string.IsNullOrEmpty(name) && name[^1] is >= '가' and <= '힣' && (name[^1] - '가') % 28 == 0;
            bag.Say($"{name}{(vowel ? "가" : "이")} 덩굴에 묶였어!", true);
        }

        // The short summon can finish without drawing its particles.
        void ReportDrain(BossTurn state, BossBeat next, Vector3 chest)
        {
            if (next?.DelaysResult == true || state == reportedDrain || state.ManaDrained <= 0 || root.HasModal) return;
            if (next != null)
            {
                if (!next.Entrance || next.Move != Nest || next.Phase < next.ReleaseAt) return;
            }
            else if (actors.PlayingActions || hud.turnBanner.ShowingEnemy ||
                battle.Phase != OZGL4.BattleCore.BattlePhase.PlayerTurn) return;

            reportedDrain = state;
            int drained = state.ManaDrained;
            var tint = new Color32(150, 224, 255, 255);
            if (hud.Project(heroAnchor + Vector3.up * 1.99f, out var mark))
                hud.Impact($"마나 -{drained}", mark, tint, still);
            if (hud.Project(chest + lens.transform.right * .63f, out var sink))
                hud.Impact($"마나 {drained} 흡수", sink, tint, still);
            var bag = hud.panel.bag;
            if (bag) bag.Say($"흑룡이 마나를 {drained} 흡수했어!", true);
            if (!still) Sound(Cue(Accent.DrawIn), .41f);
        }

        void CallCompanions(BossBeat step, Vector3 chest, Vector3 mouth, Vector3 hand, float t)
        {
            var state = encounter.Boss;
            if (state == null) return;
            var up = Vector3.up;
            var left = leftHand ? leftHand.position : chest;
            bool eggs = step.Move == Nest;
            bool clap = step.Move == Sap;
            bool pillars = step.Move == Altar;
            float u = step.Phase;
            float launch = step.ReleaseAt;
            float ready = SmoothStep(0, 1, InverseLerp(.048f, launch, u));
            var palm = (hand + left) * .5f + stageEye * .53f;
            var focus = dragon ? mouth : palm;
            float aura = ready * (1 - SmoothStep(0, 1, InverseLerp(launch, step.ContactAt, u)));
            if (aura > .001f)
            {
                particles.DrawIn(focus, dragon ? Cinder : Nectar, t, aura, clap ? 1.64f : 1.29f);
                Illuminate(focus, dragon ? Cinder : Nectar, 19 * aura);
            }
            for (int i = 1; i <= 3; i++)
            {
                if (!state.Alive(i) || !encounter.UnitAt(i)) continue;
                var foot = encounter.UnitAt(i).transform.position;
                foot.y = floor.transform.position.y + floor.SampleHeight(foot) + .085f;
                var dye = Tint(state.Role(i));
                if (!launched)
                {
                    var from = i == 1 ? left : i == 2 ? hand : palm;
                    launchers[i] = dragon || clap ? focus : from + stageEye * .56f;
                }
                float start = launch + (i - 1) * .014f;
                float land = Min(.86f, step.ContactAt + (i - 1) * .039f);
                float flight = InverseLerp(start, land, u);
                float life = InverseLerp(land, 1, u);
                float pulse = 1 - SmoothStep(0, 1, life);
                if (pillars)
                {
                    var root = Vector3.Lerp(origin, foot, .147f);
                    Vector3 crest = Vector3.Lerp(root, foot, flight);
                    crest.y = floor.transform.position.y + floor.SampleHeight(crest) + .11f;
                    if (flight > 0 && life < .49f)
                    {
                        float power = SmoothStep(0, 1, flight * 2) * (1 - SmoothStep(0, 1, life * 2));
                        particles.Loam(crest, (foot - root).normalized, .12f + .63f * flight, .68f, Topsoil, power);
                        particles.DrawIn(crest, dye, t, power, .86f);
                        matter.Seed(crest, up, power * .89f, dye, i, true);
                        Illuminate(crest, dye, 18 * power);
                    }
                }
                else
                {
                    var end = foot + up * (eggs ? 1.23f : .12f);
                    var dir = end - launchers[i];
                    var curve = stageRight * (i == 1 ? -.56f : i == 2 ? .56f : 0) + up * (eggs ? .69f : clap ? .53f : 1.16f);
                    var p = Vector3.Lerp(launchers[i], end, flight) + curve * Sin(flight * PI);
                    float gain = ready * (1 - SmoothStep(0, 1, life * (eggs ? 3.83f : 6)));
                    if ((dragon || clap) && flight <= 0) gain = 0;
                    if (gain > .002f)
                    {
                        var travel = dir + curve * (PI * Cos(flight * PI));
                        matter.Seed(p, travel, gain, dye, i, eggs);
                        if (flight > 0) particles.Comet(p, travel, t, dye, gain, i);
                        Illuminate(p, dye, gain * 17);
                    }
                }
                if (life <= 0) continue;
                matter.Arrival(foot, life, dragon, i);
                bool cool = dragon && i == 2;
                if (!dragon || cool) matter.Blossom(foot, life, dye, i, cool);
                if (eggs) matter.Nest(foot, i == 1, SmoothStep(0, 1, life * 2));
                if (dragon && !cool) particles.Kindling(foot + up * .17f, t, pulse);
                float dust = eggs ? InverseLerp(.18f, 1, life) : life;
                particles.Loam(foot, facing * Vector3.forward, dust, .71f, Topsoil, .84f);
                particles.Opening(foot + up * .28f, life * 1.27f, dye, .76f);
                Illuminate(foot, dye, pulse * 16);
            }
            if (!launched && u >= launch)
            {
                launched = true;
                Sound(Cue(clap ? Accent.Buckle : dragon ? Accent.Spit : Accent.Surge), clap ? .5f : .39f);
            }
        }

        void Underfoot(BossBeat step, Vector3 chest, float t, float after)
        {
            float u = step.Phase;
            float contact = step.ContactAt;
            var up = Vector3.up;
            if (step.Move == Roots)
            {
                var caster = leftHand ? leftHand.position : chest;
                float tension = SmoothStep(0, 1, InverseLerp(.096f, contact, u))
                    * (1 - SmoothStep(0, 1, after * 1.57f));
                float hold = 1 - SmoothStep(0, 1, InverseLerp(.15f, .929f, after));
                matter.Roots(heroAnchor, hold, tension);
                particles.DrawIn(caster + stageEye * .46f, Nectar, t, tension * .68f, .941f);
                if (u < contact)
                {
                    float thread = InverseLerp(.151f, contact, u);
                    var pulse = Vector3.Lerp(caster, heroAnchor + up * .4f, thread);
                    var surge = Sin(PI * thread);
                    particles.Comet(pulse, heroAnchor - caster, t, Nectar, surge * .74f, 3);
                    Illuminate(pulse, Nectar, 9 * surge);
                }
                else
                {
                    matter.Blossom(heroAnchor, after, Nectar, 3, false);
                    particles.Loam(heroAnchor, facing * Vector3.forward, after, .69f, Topsoil, .72f);
                }
                particles.DrawIn(heroAnchor + up * .64f, Nectar, t, tension * .47f, 1.17f);
                Illuminate(heroAnchor, Nectar, 12 * tension);
                return;
            }
            float lift = InverseLerp(step.ReleaseAt, 1, u);
            float rumble = SmoothStep(0, 1, InverseLerp(.128f, contact, u));
            float weight = 1 - SmoothStep(0, 1, InverseLerp(.23f, 1, after));
            var foot = step.StampingFoot;
            matter.Tremor(heroAnchor, facing, 3, (1.18f + .59f * rumble) * weight, true);
            matter.SplitEarth(heroAnchor, (1.24f + .26f * rumble) * weight);
            if (!launched && u >= step.ReleaseAt)
            {
                launched = true;
                handoff = foot;
                handoff.y = floor.transform.position.y + floor.SampleHeight(foot) + .136f;
                matter.Break(handoff, Quake, .79f);
                Sound(Cue(Accent.Thud), .48f);
            }
            if (launched)
            {
                particles.Loam(handoff, facing * Vector3.forward, lift, .86f, Topsoil, .96f);
                particles.Opening(handoff, lift * 1.91f, Amber, .63f);
                float travel = (u - step.ReleaseAt) / (contact - step.ReleaseAt);
                matter.ShockFront(handoff, heroAnchor, travel);
                matter.Upheaval(heroAnchor, facing, InverseLerp(contact - .026f, .989f, u));
                particles.Loam(heroAnchor, facing * Vector3.forward, after, 1.17f, Topsoil, 1.13f);
            }
            Illuminate(heroAnchor, Amber, (8 + 18 * rumble) * weight);
        }

        int fired, impacted;
        readonly Vector3[] origins = new Vector3[3];

        void CommandVolley(BossBeat step, float t)
        {
            float time = step.RainTime;
            var tip = step.TailTip;
            float energy = SmoothStep(0, 1, InverseLerp(.164f, .625f, time)) *
                (1 - SmoothStep(0, 1, InverseLerp(BossBeat.RainRelease, 1.126f, time)));
            if (!launched && time >= .494f)
            {
                launched = true;
                Sound(Cue(Accent.Tail), .62f);
            }
            particles.Wake(tip, step.Phase, new Color(3.2f, .49f, .071f), .094f, .416f, energy);
            if (energy > .004f)
            {
                particles.Kindling(tip, t, .78f * energy);
                Illuminate(tip, Cinder, 21 * energy);
                float flash = Sin(PI * InverseLerp(.526f, .826f, time));
                var first = MeteorAt(step.DropSlot(0), t);
                if (flash > .002f) particles.Transfer(tip, first, t * 1.43f, Cinder, flash * .62f, .175f);
            }

            for (int i = 0; i < step.RainCount; ++i)
            {
                int slot = step.DropSlot(i);
                float age = time - BossBeat.RainRelease - i * BossBeat.RainGap;
                if (age < 0 && age > -.00001f) age = 0;
                var at = PyreAt(slot);
                var start = MeteorAt(slot, t);
                if (i >= step.RainShots || age < 0)
                {
                    // A shortened queue (e.g. a lethal first hit) never launches the unused coals.
                    float hold = i < step.RainShots ? 1 : 1 - InverseLerp(.78f, .96f, step.Phase);
                    matter.Meteor(start, slot, hold);
                    particles.Meteor(start, t, slot, hold);
                    particles.PyreMarker(at, t, slot, .58f * hold);
                    if (i < step.RainShots && age > -.119f)
                        particles.Kindling(start, t, SmoothStep(0, 1, 1 + age / .119f));
                    continue;
                }
                if (fired <= i)
                {
                    origins[slot] = start;
                    fired = i + 1;
                    var jet = i == 0 ? Accent.Cinder1 : i == 1 ? Accent.Cinder2 : Accent.Cinder3;
                    Sound(Cue(jet), i == 0 ? .57f : .51f);
                    if (i == 0) HeatBurst(tip, (start - tip).normalized, .51f);
                    HeatBurst(start, (at - start).normalized, .28f);
                }
                start = origins[slot];
                float flight = age / BossBeat.RainFlight;
                float after = InverseLerp(BossBeat.RainFlight, BossBeat.RainFlight + .396f, age);
                if (after >= 1) continue;
                float streak = 1 - SmoothStep(0, 1, after * 2.35f);
                var stop = at + Vector3.up * .32f;
                var bow = Vector3.up * .72f + stageRight * ((slot - 1) * .344f);
                var rock = particles.Fireball(start, stop, bow, flight, streak);
                matter.Meteor(rock, slot, 1 - InverseLerp(0, .182f, after));
                particles.Meteor(rock, t, slot, streak, (start - stop) * SmoothStep(0, 1, flight * 3));
                particles.PyreMarker(at, t, slot, (.58f + .24f * Clamp01(flight)) * streak);
                Illuminate(rock, Cinder, 23 * streak);
                if (i >= step.DropsLanded) continue;
                bool blocked = step.Shielded(i);
                float force = i + 1 == step.RainShots ? 1 : .76f;
                var flash = blocked ? Glacier : Cinder;
                if (!blocked)
                {
                    matter.Spall(at, after * .84f, true, .73f * force);
                    float ageAtHit = Max(0, age - BossBeat.RainFlight);
                    particles.CinderBlast(at + Vector3.up * .16f, ageAtHit, slot,
                        i + 1 == step.RainShots ? 1.16f : .92f, true);
                    Illuminate(stop, Amber, 37 * force * Exp(-15 * ageAtHit));
                }
                particles.Shock(at, after, 2.17f * force, flash, .65f * force);
                particles.Opening(stop, after, flash, 1.16f * force);
                Illuminate(stop, flash, (1 - after) * 21 * force);
            }
        }

        void PerformBeat(BossBeat step, Vector3 player, Vector3 chest, Vector3 mouth, float t)
        {
            if (!art) art = BossMoveArt.Load();
            if (step.IsSupport)
            {
                if (step.StrikingSupport || step.HasGift) Assist();
                else if (step.Landed && !sounded)
                {
                    sounded = true;
                    hud.Impact("최대 체력", hud.DamageOrigin(0), new Color(.66f, .96f, .19f), false);
                    LandSound(step);
                }
                return;
            }
            if (step.Move == Wing && step.Ally == BossAlly.None)
            {
                WingAttack();
                return;
            }
            WindUp(step);
            float u = step.Phase, contact = step.ContactAt;
            float after = InverseLerp(contact, 1, u);
            float hold = Sin(PI * u);
            var middle = player + Vector3.up * .87f;
            var groundHit = heroAnchor;
            var hand = rightHand ? rightHand.position : chest;
            var move = step.Move;
            var ally = step.Ally;
            bool pet = ally != BossAlly.None;
            bool punches = step.GroundStrike;
            var hue = pet ? Tint(ally) : move switch
            {
                Drain or Grove or Sap => Nectar, Rain or Altar or Nest => Cinder,
                Wing => Glacier, Mirror or Eclipse => Iris, _ => Amber
            };
            if (step.Entrance)
            {
                CallCompanions(step, chest, mouth, hand, t);
                if (step.Following)
                {
                    if (move == Grove) Snatch(encounter.Boss);
                    if (move == Nest) Siphon(encounter.Boss);
                }
            }
            else if (pet || move == Pitch && !punches)
            {
                bool throwing = !pet;
                bool ember = ally == BossAlly.Ember;
                var start = step.Origin;
                if (throwing && !launched) start = BarkGrip(hand, out barkRelease);
                float release = throwing ? step.ReleaseAt : .34f;
                if (!throwing)
                {
                    float gain = SmoothStep(0, 1, InverseLerp(.008f, release, u));
                    start += (middle - start).normalized * (ember ? .24f : .12f);
                    if (!launched) particles.DrawIn(start, hue, t, gain * .87f, .62f);
                }
                float flight = InverseLerp(release, contact, u);
                if (!launched)
                {
                    handoff = start;
                    launched = u >= release;
                    if (launched && throwing) Sound(Cue(Accent.CastBark), .61f);
                    if (launched && !throwing && !ember)
                        Sound(Cue(ally == BossAlly.Shell ? Accent.CastBark : Accent.Sting), .37f);
                }
                float arc = throwing ? .55f : .24f;
                var p = Vector3.Lerp(handoff, middle, flight) + Vector3.up * (Sin(flight * PI) * arc);
                var velocity = middle - handoff + Vector3.up * (arc * PI * Cos(flight * PI));
                bool bounce = throwing && step.Blocked;
                // The returning shard strikes the leading edge of the breast as the trunk bends forward.
                var bark = bounce ? chest + (middle - chest).normalized * .88f + stageEye * .91f : chest;
                float back = bounce ? SmoothStep(0, 1, InverseLerp(.02f, step.ReturnAt, after)) : 0;
                if (bounce && step.Landed)
                    p = Vector3.Lerp(middle, bark, back) + Vector3.up * (.36f * Sin(PI * back));
                float scale = bounce ? 1 - InverseLerp(step.ReturnAt, step.ReturnAt + .07f, after)
                    : 1 - InverseLerp(0, .15f, after);
                if (!throwing) scale *= SmoothStep(0, 1, InverseLerp(.034f, release, u));
                if (art)
                {
                    var dir = throwing ? middle - handoff : velocity;
                    var rot = dir.sqrMagnitude > .001f ? Quaternion.LookRotation(dir) : facing;
                    if (throwing)
                    {
                        var axis = (stageRight + Vector3.up * .32f - stageEye * .18f).normalized;
                        float roll = flight * 319 + back * 243;
                        var angle = Quaternion.AngleAxis(roll, axis) * barkRelease;
                        float seam = .38f + .43f * Sin(flight * PI)
                            + (bounce && step.Landed ? .75f * (1 - back) : 0);
                        matter.LooseBark(p, angle, scale, seam);
                    }
                    else if (ally == BossAlly.Bud)
                        matter.Seed(p, velocity, .79f * scale, Nectar, 1, false);
                    else if (ally == BossAlly.Shell)
                        matter.LooseBark(p, Quaternion.AngleAxis(313 * flight, stageRight) * rot, .55f * scale, .29f);
                    else if (ember)
                        Prop(ref fireball, art.ember, p, rot, .18f * scale);
                    else
                    {
                        // Spine is modelled from the root along +Y with a forward-curved tip.
                        // Roll about the flight tangent and let the point arrive on the hit frame.
                        var point = new Vector3(0, .84f, .176f);
                        var spin = rot * Quaternion.AngleAxis(75 + 196 * flight, Vector3.forward)
                            * Quaternion.FromToRotation(point, Vector3.forward);
                        float extent = (ally == BossAlly.Spines ? .72f : .61f) * scale;
                        var shaft = p - spin * point * (extent * (.41f + .59f * flight * flight));
                        Prop(ref thorn, art.thorn, shaft, spin, extent);
                        p = shaft + spin * point * (extent * .143f);
                    }
                }
                if (ember) particles.Meteor(p, t, 4, scale * .81f, handoff - middle);
                if (launched && scale > 0)
                {
                    if (pet) particles.Comet(p, velocity, t, hue, scale * (ember ? .79f : .48f), step.Part);
                    particles.Wake(p, u, bounce && step.Landed ? Glacier : hue,
                        throwing ? .083f : .136f, throwing ? .49f : .28f, scale * .91f);
                }
                if (bounce && step.Settled)
                {
                    if (!rebound)
                    {
                        SnapResin(bark, 1.21f);
                        matter.Break(bark, Pitch, 1.31f);
                        Sound(Cue(Accent.Splinter), .62f);
                    }
                    rebound = true;
                    float burst = InverseLerp(step.ReturnAt, 1, after);
                    particles.Opening(bark, burst, Amber, 1.43f);
                    Illuminate(bark, Amber, 32f * (1 - burst));
                }
                Illuminate(p, hue, (ember ? 21 : throwing ? 6 : 11) * scale);
            }
            else if (punches)
                GroundCast(step, player, hand, t, after);
            else switch (move)
            {
                case Roots:
                case Quake:
                    Underfoot(step, chest, t, after);
                    break;
                case Drain:
                    bool reversed = step.Landed && step.Blocked;
                    float path = step.Landed ? InverseLerp(0, step.ReturnAt, after) : 1 - u / contact;
                    float shrink = 1 - SmoothStep(0, 1, InverseLerp(step.ReturnAt, 1, after));
                    var juice = reversed ? Amber : Nectar;
                    var knot = chest + stageEye * .63f;
                    var seed = matter.Siphon(middle, knot, (.74f + .43f * hold) * shrink,
                        SmoothStep(0, 1, path), reversed, !step.Landed);
                    var flow = step.Landed ? knot - middle : middle - knot;
                    particles.Comet(seed, flow, t, juice, .77f * shrink, 1);
                    particles.DrawIn(knot, juice, t, hold * shrink * .61f, 1.06f);
                    if (reversed)
                        particles.DrawIn(middle, Glacier, t, 1 - SmoothStep(0, 1, after * 2.7f), .94f);
                    if (step.Settled && step.BossHpChange != 0)
                    {
                        if (!rebound)
                        {
                            rebound = true;
                            matter.Break(knot, Drain, reversed ? .95f : .51f);
                            Sound(Cue(reversed ? Accent.Splinter : Accent.Surge), reversed ? .49f : .41f);
                        }
                        particles.Opening(knot, InverseLerp(step.ReturnAt, 1, after), juice, 1.38f);
                    }
                    Illuminate(seed, juice, shrink * (16 + 12 * hold));
                    break;
                case Dive when step.Part == 0:
                    float approach = InverseLerp(0, contact, u);
                    if (!launched && approach >= .68f)
                    {
                        launched = true;
                        Sound(Cue(Accent.Downrush), .63f);
                    }
                    float strike = Sin(PI * InverseLerp(.24f, 1, approach));
                    float fade = 1 - SmoothStep(0, 1, after);
                    var axis = facing * Vector3.forward;
                    matter.Landing(heroAnchor, facing, fade);
                    matter.Foreclaws(fade, strike);
                    particles.Downwash(chest, facing, (u - contact) * 1.8f, hold * .68f);
                    particles.Wake(step.LeadingClaw, u, Amber, .084f, .44f, strike * .83f);
                    Illuminate(heroAnchor, Cinder, (13 + hold * 7) * fade);
                    if (step.Landed)
                    {
                        particles.Loam(heroAnchor - axis * .64f, axis, after, 1.19f, new Color(.36f,.18f,.11f), 1.27f);
                        if (!step.Blocked) particles.Fissure(heroAnchor, facing, t, .87f * fade);
                    }
                    break;
                case Dive:
                    if (!launched && u >= .346f)
                    {
                        launched = true;
                        Sound(Cue(Accent.Tail), .47f);
                    }
                    var tip = step.TailTip;
                    float sweep = SmoothStep(0, 1, InverseLerp(.316f, contact - .046f, u))
                        * (1 - SmoothStep(0, 1, InverseLerp(.055f, .29f, after)));
                    particles.Wake(tip, u, new Color(3.19f, .691f, .16f), .081f, .53f, sweep);
                    if (sweep > .063f)
                    {
                        particles.Kindling(tip, t, sweep * .47f);
                        Illuminate(tip, Amber, sweep * 24);
                    }
                    if (step.Landed)
                        particles.Loam(heroAnchor, facing * Vector3.right, after * 1.5f, .89f, Topsoil, .84f);
                    break;
                case Mirror:
                    MirrorWings(player, t, 1 - SmoothStep(0, 1, InverseLerp(.062f, .74f, u)));
                    break;
                case Rain:
                    if (step.Power <= 0) break;
                    CommandVolley(step, t);
                    if (!step.Landed || impacted >= step.DropsLanded) return;
                    impacted = step.DropsLanded;
                    sounded = false;
                    groundHit = PyreAt(step.DropSlot(impacted - 1));
                    middle = groundHit + Vector3.up * .32f;
                    break;
                case Eclipse:
                    EclipseCast(step, middle, mouth, t);
                    break;
            }
            if (!step.Landed) return;
            bool empty = step.Dissipates;
            bool body = step.Entrance || empty;
            bool heavy = !pet && (move is Rain or Quake || move == Dive && step.Part == 0);
            Color hit = step.Blocked ? Glacier : hue;
            if (!sounded)
            {
                sounded = true;
                if (move != Mirror || pet) LandSound(step);
                if (!body && !step.Blocked)
                {
                    if (heavy) LoosenEarth(groundHit, move == Rain ? .81f : 1.28f);
                    if (ally == BossAlly.Ember || !pet && move is Rain or Eclipse)
                        HeatBurst(middle, Vector3.up - facing * Vector3.forward * .4f, pet ? .63f : .94f);
                    if (heavy) particles.Impact(groundHit, t, move == Rain ? .69f : .83f, dragon);
                    float amount = pet ? .36f : step.Soft ? .57f : heavy ? .88f : .69f;
                    var at = move is Dive or Quake ? heroAnchor + Vector3.up * .17f : middle;
                    matter.Break(at, ally is BossAlly.Spines or BossAlly.Thorn or BossAlly.Shell ? Bark : move, amount);
                }
            }
            if (empty || step.Entrance || move == Rain && !pet) return;
            if (heavy && move != Quake && !step.Blocked)
                matter.Spall(groundHit, after * .84f, dragon, step.Soft ? .51f : .92f);
            if (heavy && move != Quake || step.Blocked)
                particles.Shock(groundHit, after, pet ? 1.14f : step.Soft ? 1.66f : 2.31f, hit, .73f);
            var target = body ? chest : middle;
            particles.Opening(target, after, hit, pet ? .67f : heavy ? 1.25f : 1);
            Illuminate(target, hit, (1 - after) * (pet ? 12 : 24));
        }
    }
}
