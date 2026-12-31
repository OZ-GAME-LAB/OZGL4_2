using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    public sealed partial class BernKnight
    {
        static readonly int Manifest = Shader.PropertyToID("_Manifest");
        static readonly int Heat = Shader.PropertyToID("_Heat");

        Renderer[] steel;
        Renderer buckler;
        MaterialPropertyBlock gleam;
        PlayerStatus bearer;
        AnimationClip Guard => Gathering ? sustain : guards[(int)Equipped];
        bool shielded, braced;
        float guardOpen, crack, held, reveal;
        internal bool ManaSpent => bearer && bearer.CurrentMp == 0;
        internal bool Warded => shielded && shield.gameObject.activeSelf;
        internal float HeatLevel => held;

        void PrepareStance()
        {
            bearer = stage.player ? stage.player.GetComponent<PlayerStatus>() : null;
            gleam ??= new MaterialPropertyBlock();
            steel ??= new Renderer[weapons.Length];
            for (int i = 0; i < weapons.Length; i++) steel[i] = weapons[i].GetComponent<Renderer>();
            buckler = shield.GetComponent<Renderer>();
            braced = false;
            hailed = 0;
            held = guardOpen = crack = 0;
            reveal = 1;
            ticket = null;
            spirit = null;
            seconds = ShiftAge = 0;
            swapping = Changing = summoning = continuous = continuation = false;
        }

        void ReleaseStance()
        {
            bearer = null;
            ticket = null;
            impact = null;
            spirit = null;
            if (steel != null)
                foreach (var blade in steel) if (blade) blade.SetPropertyBlock(null);
            if (buckler) buckler.SetPropertyBlock(null);
        }

        void MarkOrder()
        {
            ClearBonds();
            shielded = Equipped == BernArm.Lance || Order.Move == BossMove.Draw;
            guardOpen = crack = 0;
            ShowSteel(!Gathering && !view.IsGroggy);
        }

        void ShowSteel(bool show)
        {
            for (int i = 0; i < weapons.Length; i++)
            {
                bool active = show && i == (int)Equipped;
                if (weapons[i].activeSelf != active) weapons[i].SetActive(active);
            }
            bool guard = show && shielded;
            if (shield.gameObject.activeSelf != guard) shield.gameObject.SetActive(guard);
        }

        void Temper(Renderer part, float intact = 1)
        {
            if (!part) return;
            part.GetPropertyBlock(gleam);
            gleam.SetFloat(Manifest, reveal * intact);
            gleam.SetFloat(Heat, held + .42f * Sin(PI * intact));
            part.SetPropertyBlock(gleam);
        }

        void Dress(bool quiet)
        {
            DressWeapon(quiet);
            Illuminate(quiet);
        }

        void DressWeapon(bool quiet)
        {
            if (!view || view.Dying || Order == null) return;
            float dt = quiet ? 1 : Time.deltaTime;
            braced = view.IsGroggy;
            float rate = view.Reacting ? 11 : 6;
            float opening = Order.Move == BossMove.Draw ? Order.Opened ? 1 : 0 : Min(2, Order.Direct) * .5f;
            guardOpen = MoveTowards(guardOpen, opening, rate * dt);
            bool reduced = Equipped == BernArm.Greatsword && Order.OffBalance(battle.Encounter.Condition(0));
            crack = MoveTowards(crack, reduced ? 1 : 0, dt * 6);
            bool live = !braced && !Gathering;
            ShowSteel(live);
            if (!live) return;
            float rise = 0;
            if (swapping)
            {
                float p = seconds / duration;
                if (!quiet && duration > .2f)
                {
                    rise = Span(.02f, .31f, .61f, .95f, p);
                    reveal = p < .36f ? 1 - Fade(.03f, .338f, p) : Fade(.36f, .78f, p);
                }
                else reveal = 1;
            }
            else reveal = 1;
            float heat = Max(rise * .73f, Awakened ? .28f : .13f);
            if (!quiet && ticket != null && !spirit)
                heat = Max(heat, Span(WeaponMoment - .37f, WeaponMoment - .052f, WeaponMoment + .043f, WeaponMoment + .24f, seconds));
            if (Changing) heat = Max(heat, Span(0, 1.28f, 3.28f, 4.28f, ShiftAge));
            held = MoveTowards(held, heat, dt * 8.6f);
            Temper(steel[(int)Equipped]);
            if (shielded)
            {
                PositionShield();
                // 발도는 첫 장비로 막았을 때만 방패의 빛이 꺼진다.
                if (Order.Move == BossMove.Draw && Order.Opened)
                {
                    float limit = ticket != null || brokenShield > .63f ? 1 : .62f;
                    brokenShield = MoveTowards(brokenShield, limit, dt * 5.18f);
                }
                Temper(buckler, 1 - brokenShield);
            }
        }

        // 기본 돌진은 정면에서 버티고, 두 번째 직격 뒤에는 왼쪽을 열어 창을 내민다.
        void PositionShield()
        {
            var tr = view.Model.transform;
            bool thrust = ticket?.Blow == BernBlow.Thrust && !spirit;
            float flare = thrust ? Span(.12f, .67f, .98f, 1.13f, seconds / hitAt) : 0;
            float strike = ticket?.Blow is BernBlow.Charge or BernBlow.Bash && !spirit
                ? Span(.12f, .55f, .74f, .99f, seconds / hitAt) : 0;
            float conjure = Changing ? Span(2.44f, 2.786f, 3.616f, 4.22f, ShiftAge) : 0;
            float opened = Max(Max(guardOpen, flare), .794f * conjure);
            float tilt = -7 - 24 * strike - 19 * opened - 8 * guardOpen;
            Vector3 ahead = tr.rotation * Quaternion.Euler(-7 - 8 * flare, -17 - 41 * opened - 43 * strike, 0) * Vector3.forward;
            if (thrust && !still)
                ahead = Quaternion.AngleAxis(-42 * Span(-.211f, -.092f, .139f, .332f, seconds - hitAt), tr.up) * ahead;
            var up = Quaternion.AngleAxis(tilt, ahead) * tr.up;
            var grip = shieldHand.TransformPoint(new Vector3(-.1076f, .0559f, .0187f));
            Vector3 center = grip + (ahead * .118f - tr.up * (.033f + opened * .058f)) * tr.lossyScale.y;
            if (thrust) center -= tr.right * (.072f * flare * tr.lossyScale.y);
            shield.SetPositionAndRotation(center, Quaternion.LookRotation(ahead, up));
        }

        void Brace(float weight = 1)
        {
            var tr = view.Model.transform;
            float hurt = view.RecoilTime;
            // 명중 직후 상체가 먼저 밀리고 멈춘 자세에서 한 번만 되받는다. 발과 무기의 기준점은 유지한다.
            float push = hurt < 0 ? 0 : stage.ReducePatternMotion?.Invoke() == true
                ? Span(0, .072f, .105f, .405f, hurt)
                : 1.38f * Span(0, .038f, .065f, .237f, hurt) - .16f * Span(.198f, .257f, .269f, .376f, hurt);
            float ease = Gathering ? 0 : weight;
            float roll = Equipped switch
            {
                BernArm.Lance => (guardOpen * 9 - push * 7) * ease,
                BernArm.Greatsword => crack * 9 * ease,
                _ => 0
            };
            if (Abs(roll) + Abs(push) > .001f)
            {
                var lean = Quaternion.AngleAxis(roll, tr.forward) * Quaternion.AngleAxis(-push * 10, tr.right);
                chest.rotation = lean * chest.rotation;
            }
            if (shielded && guardOpen > .001f)
            {
                var upper = shieldHand.parent.parent;
                upper.rotation = Quaternion.AngleAxis(-guardOpen * 18 * ease, tr.up) * upper.rotation;
            }
            if (Equipped == BernArm.Greatsword && crack > .001f)
            {
                var angle = Quaternion.AngleAxis(-18 * crack * ease, tr.up);
                chest.rotation = angle * chest.rotation;
            }
        }

        static float Loop(AnimationClip clip, bool quiet = false)
            => quiet ? .2f * clip.length : Repeat(Time.time, clip.length);

        void Rest(bool quiet)
        {
            var guard = Guard;
            if (!guard) return;
            view.SamplePresentation(null, 0, 0, guard, Loop(guard, quiet), 1, Vector3.zero);
            Brace();
        }
    }
}
