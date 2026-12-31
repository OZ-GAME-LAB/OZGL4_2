using GameLab.UI;
using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    public sealed partial class BernKnight
    {
        public BernProcession procession;
        public AnimationClip vow;
        float shotTime;
        BossShot? closeUp;
        BernArm carriedIntoShot;
        internal BernArm Successor => battle?.Encounter?.Boss?.Arm ?? Equipped;

        internal void Direct(BossShot mode, float age)
        {
            if (!stage || !view || mode == BossShot.Fall) return;
            if (closeUp != mode) carriedIntoShot = Equipped;
            closeUp = mode;
            shotTime = age;
        }

        internal void Dismiss()
        {
            if (closeUp == null) return;
            closeUp = null;
            shotTime = 0;
            if (!this || !view || view.Dying || !view.isActiveAndEnabled || !stage) return;
            Equipped = carriedIntoShot;
            MarkOrder();
            if (!view.IsGroggy && !view.Reacting)
            {
                Rest(false);
                Dress(false);
            }
            ribbon.Clear();
        }

        // 카메라가 기록한 시각으로만 평가한다. 도입부와 승리 연출은 턴 판정에 참여하지 않는다.
        void StageVow()
        {
            float t = shotTime;
            var guard = guards[(int)carriedIntoShot];
            float light, arrival, echo;
            if (closeUp == BossShot.Intro)
            {
                float posture = Clamp01((t - .48f) / 2.83f);
                float revealSword = Fade(2.694f, 3.39f, t);
                float rest = Fade(4.177f, 4.887f, t);
                float at = Lerp(.035f, 1.658f, InverseLerp(2.778f, 4.754f, t));
                float stowed = posture * (vow.length - .001f);
                if (t < 3.81f) Blend(vow, stowed, salute, at, revealSword, Vector3.zero);
                else Blend(salute, at, guard, Loop(guard), rest, Vector3.zero);
                light = Fade(.412f, 1.39f, t);
                bool armed = t > 3.007f;
                Equipped = armed ? carriedIntoShot : BernArm.Sword;
                shielded = armed && (Equipped == BernArm.Lance || Order.Move == BossMove.Draw);
                arrival = carriedIntoShot == BernArm.Sword ? 1 : armed ?
                    Fade(3.006f, 3.451f, t) : 1 - Fade(2.638f, 3.005f, t);
                echo = Span(1.14f, 1.67f, 1.775f, 2.237f, t) * .82f +
                    Span(3.27f, 3.77f, 3.934f, 4.55f, t);
            }
            else
            {
                float saluteAt = Lerp(.041f, 1.833f, InverseLerp(.342f, 2.026f, t));
                float bow = Fade(1.71f, 2.549f, t);
                if (t < 1.71f)
                    Blend(guard, Loop(guard), sheathe, saluteAt, Fade(.068f, .492f, t), Vector3.zero);
                else Blend(sheathe, saluteAt, vow, (1 - Fade(1.71f, 3.38f, t)) * (vow.length - .001f),
                    bow, Vector3.zero);
                light = 1 - .32f * Fade(2.8f, 3.64f, t);
                echo = Span(.217f, .697f, .913f, 1.858f, t);
                if (t > 1.399f)
                {
                    Equipped = BernArm.Sword;
                    shielded = false;
                }
                arrival = t < 1.399f ? 1 - Fade(.736f, 1.397f, t) : Fade(1.69f, 2.375f, t);
            }

            ShowSteel(true);
            reveal = arrival;
            held = .092f + .866f * echo;
            Temper(steel[(int)Equipped]);
            if (shielded)
            {
                PositionShield();
                Temper(buckler);
            }
            Illuminate(false);
            if (heart)
            {
                heart.GetPropertyBlock(ink);
                ink.SetFloat(FlameFade, light);
                ink.SetFloat(Heat, echo);
                heart.SetPropertyBlock(ink);
                ember.intensity *= light;
                wisps.GetPropertyBlock(ink);
                ink.SetFloat(MoteStrength, light * (.49f + echo));
                wisps.SetPropertyBlock(ink);
            }
        }

        void DressShift()
        {
            if (!Changing || still || !procession) return;
            float t = ShiftAge;
            var next = Successor;
            Vector3 anchor = transform.position;
            anchor.y = stage.GroundAt(anchor);
            var forward = Vector3.ProjectOnPlane(stage.AdventurerHome - anchor, Vector3.up);
            procession.Shift(t, Equipped, weapons[(int)Equipped].transform, Tip,
                anchor, Quaternion.LookRotation(forward), chest.position);
            held = .12f + .88f * Span(.12f, 1.58f, 2.97f, 4.217f, t);
            bool came = t >= 2.45f;
            int index = came ? (int)next : (int)Equipped;
            float visible = came ? Fade(2.45f, 2.989f, t) : 1 - Fade(.433f, .699f, t);
            for (int i = 0; i < weapons.Length; i++)
            {
                bool drawn = i == index && visible > .001f;
                if (weapons[i].activeSelf != drawn) weapons[i].SetActive(drawn);
            }
            bool guard = came ? next == BernArm.Lance || battle.Encounter.Boss.Move == BossMove.Draw : shielded;
            guard &= visible > .001f;
            if (guard != shield.gameObject.activeSelf) shield.gameObject.SetActive(guard);
            reveal = visible;
            Temper(steel[index]);
            if (guard)
            {
                PositionShield();
                Temper(buckler);
            }
            if (came)
            {
                // 2페이즈 첫 무기를 잡은 뒤에는 전환이 한 번 더 보이지 않게 한다.
                BernArm before = Equipped;
                Equipped = next;
                Illuminate(false);
                Equipped = before;
            }
            else Illuminate(false);
        }
    }
}
