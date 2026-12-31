using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    public sealed partial class BernKnight
    {
        [Header("Oath of the four")]
        public BernRibbon ribbon;
        public Renderer edge, star, cinders, runes, votive, cipher, heart, wisps;
        public Light ember, reflection;

        static readonly int FlameVeil = Shader.PropertyToID("_Veil");
        static readonly int FlameLift = Shader.PropertyToID("_Lift");
        static readonly int FlameClock = Shader.PropertyToID("_SampleTime");
        static readonly int FlameFade = Shader.PropertyToID("_Fade");
        static readonly int MoteStrength = Shader.PropertyToID("_Intensity");

        MaterialPropertyBlock ink;
        Vector3 flameCenter, flameSize, previousCollar;
        Quaternion flameDirection;
        Vector2 sway;
        float pulseAge, mantle, ignition, fuel;
        bool tended;

        void Kindle()
        {
            if (!ribbon || !heart || !fire) return;
            ink ??= new MaterialPropertyBlock();
            ribbon.Clear();
            if (!tended)
            {
                flameSize = fire.localScale;
                flameCenter = fire.localPosition;
                flameDirection = fire.localRotation;
                tended = true;
            }
            previousCollar = throat.position;
            pulseAge = fuel = ignition = 0;
            sway = Vector2.zero;
            mantle = Awakened ? 1 : 0;
            GatherLight();
        }

        void Douse()
        {
            Extinguish();
            SettleLight();
            spectator = null;
            if (impactFlame) impactFlame.Release();
            if (!tended) return;
            if (fire)
            {
                fire.SetLocalPositionAndRotation(flameCenter, flameDirection);
                fire.localScale = flameSize;
            }
            if (heart) heart.SetPropertyBlock(null);
            if (wisps) wisps.SetPropertyBlock(null);
            if (ribbon) ribbon.Clear();
        }

        void Illuminate(bool quiet)
        {
            if (!tended || !view || view.Dying || !stage) return;
            float dt = Time.deltaTime;
            if (!quiet) pulseAge += dt;
            float t = pulseAge;
            int slot = (int)Equipped;
            float beat = 0;
            bool action = ticket != null && !spirit;
            bool staff = slot == (int)BernArm.Staff && !Gathering;
            float moment = Changing ? Span(.18f, 1.75f, 2.915f, 4.28f, ShiftAge) : 0;
            float stageGlow = Awakened ? Changing ? Fade(.512f, 2.5f, ShiftAge) : 1 : 0;
            mantle = quiet ? stageGlow : MoveTowards(mantle, stageGlow, dt * 3.6f);
            if (action)
                beat = Span(.012f, WeaponMoment - .056f, WeaponMoment + .059f, WeaponMoment + .33f, seconds);
            float glow = Max(moment, Max(beat, held * .69f));
            float flourish = quiet ? 0 : .5f + .5f * Sin(3.67f * t + Sin(1.871f * t));
            float cost = action ? ticket.Blow == BernBlow.Ignition ? 1 : 0 : ManaSpent ? 1 : 0;
            ignition = MoveTowards(ignition, staff ? cost : 0, quiet ? 1 : dt * 7);
            bool marked = Order.Move == BossMove.Brand && !Changing && !Gathering && !closeUp.HasValue;
            bool branded = marked && Secondary && !swapping && !braced && (ticket == null || ticket.Blow != BernBlow.Flare);
            if (marked) ignition = 1;
            float energy = braced ? .02f : staff ? swapping ? reveal : 1 : 0;
            if (marked) energy = branded ? reveal : 0;
            fuel = MoveTowards(fuel, energy, quiet ? 1 : dt * 6.9f);
            DrawHeart(quiet, glow, flourish);
            Mantle(quiet, glow);

            float level = (Gathering || braced || !Tip.gameObject.activeInHierarchy) ? 0 : reveal;
            Vector3 hilt = weapons[slot].transform.position;
            Vector3 top = Tip.position;
            HoldBonds(quiet, level, hilt, top, flourish);
            float w = slot switch { 0 => .187f, 1 => .21f, 2 => .319f, _ => .229f };
            Vector3 cap = Vector3.Lerp(hilt, top, slot switch { 1 => .76f, 3 => .614f, _ => .097f });
            var length = BernInk.Axis(edge, cap, top, w * (1 + glow * .13f));
            float baseGlow = slot switch { 0 => .55f, 1 => .36f, 2 => .23f, _ => .15f };
            BernInk.Write(edge, ink, t, level * (baseGlow + .36f * glow + .12f * mantle), glow, slot, length, mantle);
            float glint = quiet ? .13f : Pow(Clamp01(.5f - .5f * Cos(t * 2.96f)), 10);
            bool casting = staff && !marked &&
                (action ? ticket.Blow == BernBlow.Ignition : ManaSpent);
            float dash = casting ? 1 : slot == 3 ? .85f : .961f;
            var sparkle = Vector3.Lerp(hilt, top, dash);
            BernInk.Point(star, sparkle, .197f + .21f * glow + .15f * glint);
            BernInk.Write(star, ink, t, level * (.185f + .49f * glint + .56f * glow), Max(glint, glow), slot, 1, mantle, ignition);
            float span = BernInk.Axis(cinders, hilt, top, 1.19f);
            BernInk.Write(cinders, ink, t, level * (.16f + .25f * mantle + .74f * glow), glow, slot, span, mantle);
            float dist = BernInk.Axis(runes, hilt, top, 1.05f);
            bool tied = Order.Bond && Secondary && !swapping && !braced && !closeUp.HasValue;
            int other = tied ? (int)Order.Move.Echo() : slot;
            float linked = tied ? 1 : .05f + .62f * mantle;
            BernInk.Write(runes, ink, t, level * (glow + .48f * linked), glow, other, dist, mantle);

            Vector3 palmWisp = palm.position + view.Model.transform.up * (.31f + flourish * .046f);
            if (marked) palmWisp = top + Vector3.up * (.047f + .041f * flourish);
            float focus = fuel;
            if (casting)
            {
                palmWisp = top;
                if (action) focus *= 1 - Fade(hitAt * .59f, hitAt * .86f, seconds);
            }
            else if (action && staff)
            {
                if (ticket.Blow == BernBlow.Wait)
                {
                    float retreat = Fade(.04f, hitAt + .15f, seconds);
                    palmWisp = Vector3.Lerp(palmWisp, hilt, retreat) + Vector3.up * (.56f * Sin(PI * retreat));
                    focus *= 1 - Fade(.21f, .498f, seconds);
                }
                else
                {
                    float release = Fade(.13f, hitAt * .638f, seconds);
                    palmWisp = Vector3.Lerp(palmWisp, sparkle, release);
                    focus *= 1 - Fade(hitAt * .59f, hitAt * .86f, seconds);
                }
            }
            float radius = .391f + .053f * flourish + .135f * ignition + .212f * glow;
            BernInk.Point(votive, palmWisp, radius);
            BernInk.Write(votive, ink, t, focus * (.78f + .524f * glow), glow, slot, 1, mantle, ignition);
            DrawCipher(quiet, moment, focus, palmWisp, other, level);
            float moved = Vector3.SqrMagnitude(top - hilt);
            float trail = 0;
            if (action && !quiet && moved > .16f)
            {
                trail = ticket.Blow switch
                {
                    BernBlow.Cut or BernBlow.ReturnCut or BernBlow.ThinBlade =>
                        Span(hitAt - .174f, hitAt - .091f, hitAt + .056f, hitAt + .127f, seconds) * 1.168f,
                    BernBlow.Thrust => Span(hitAt - .213f, hitAt - .089f, hitAt + .03f, hitAt + .101f, seconds) * .47f,
                    BernBlow.Cleave or BernBlow.Rumble =>
                        Span(WeaponMoment - .212f, WeaponMoment - .127f, WeaponMoment + .018f, WeaponMoment + .087f, seconds) * .76f,
                    _ => 0
                };
            }
            if (quiet) ribbon.Clear();
            else
            {
                // 대검은 칼날 바깥쪽만 남겨 타격 직후의 두 손과 모험가가 가려지지 않게 한다.
                var inside = slot == 2 ? Vector3.Lerp(hilt, top, .324f) : cap;
                ribbon.Stroke(dt, inside, top, slot == 2 ? .179f : .157f, trail, 0);
            }
        }

        void DrawHeart(bool quiet, float glow, float shimmer)
        {
            var q = fire.parent.rotation * flameDirection;
            var lift = Quaternion.FromToRotation(q * Vector3.up, Vector3.up);
            var along = Quaternion.Slerp(Quaternion.identity, lift, braced ? .91f : .63f) * q;
            var root = fire.parent.TransformPoint(flameCenter - flameDirection * Vector3.up * (.428f * flameSize.y));
            var velocity = Quaternion.Inverse(along) * (throat.position - previousCollar);
            previousCollar = throat.position;
            float rate = quiet ? 1 : 1 - Exp(-Time.deltaTime * 12);
            var drift = Vector2.ClampMagnitude(new Vector2(-velocity.x, -velocity.z) * 1.4f, .169f);
            sway = Vector2.Lerp(sway, quiet ? Vector2.zero : drift, rate);
            float flame = braced ? .533f : 1.065f + .19f * mantle + .195f * glow;
            fire.rotation = along;
            fire.localScale = Vector3.Scale(flameSize, new Vector3(1.06f + .081f * glow, 1.08f, 1)) * flame;
            fire.position = root + along * Vector3.up * (.428f * fire.lossyScale.y);
            ink.Clear();
            ink.SetVector(FlameLift, new Vector4(sway.x * .35f, sway.y * .35f, sway.x, sway.y));
            ink.SetFloat(Heat, glow);
            ink.SetFloat(FlameVeil, mantle);
            ink.SetFloat(FlameFade, braced ? .84f : 1);
            ink.SetFloat(FlameClock, pulseAge);
            heart.SetPropertyBlock(ink);
            ink.Clear();
            ink.SetFloat(FlameClock, pulseAge);
            ink.SetFloat(MoteStrength, braced ? .18f : .795f + .22f * glow);
            wisps.SetPropertyBlock(ink);
            ember.color = Color.Lerp(new Color(1, .574f, .19f), new Color(.17f, .56f, 1), mantle);
            ember.intensity = (1.15f + shimmer * .295f + .376f * glow) * flame;
        }

        void DrawCipher(bool quiet, float moment, float focus, Vector3 orb, int arm, float level)
        {
            bool wrap = Order.Bond && Secondary && !Gathering && !braced && !swapping && !closeUp.HasValue;
            float value = Max(wrap ? .48f : 0, moment);
            var focusPoint = moment > .01f ? chest.position : Vector3.Lerp(weapons[(int)Equipped].transform.position, Tip.position, .376f);
            float radius = moment > .01f ? 1.72f * moment + .49f : .385f;
            var axis = view.Model.transform.forward;
            BernInk.Point(cipher, focusPoint - axis * .17f, radius);
            cipher.transform.rotation = Quaternion.LookRotation(axis, Vector3.up);
            BernInk.Write(cipher, ink, pulseAge, value * level, moment, arm, 1, mantle);
            reflection.transform.position = focus > .15f ? orb : Vector3.Lerp(Tip.position, chest.position, .4f) + Vector3.up * .24f;
            reflection.intensity = focus > .15f ? focus * 1.99f : (quiet ? .36f : .34f + held * 1.48f) * level;
            reflection.enabled = reflection.intensity > .05f;
            reflection.color = Color.Lerp(new Color(.119f, .459f, 1), new Color(1, .15f, .04f), ignition * focus);
        }
    }
}
