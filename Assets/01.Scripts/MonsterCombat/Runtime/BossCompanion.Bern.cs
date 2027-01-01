using UnityEngine;

namespace OZGL4.Monsters
{
    public sealed partial class BossCompanion
    {
        // 소환 순번은 죽은 자리를 건너뛰어도 유지한다. 명패와 클릭 영역은 부유하는 칼끝을 따라가지 않는다.
        void PlaceArm(Camera camera)
        {
            Vector3 right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
            Vector3 depth = Vector3.Cross(right, Vector3.up);
            var offset = Role.IsEcho() ? new Vector2(-3.42f, -.52f) : Slot switch
            {
                1 => new Vector2(-4.52f, .02f),
                2 => new Vector2(-3.07f, -3.72f),
                3 => new Vector2(.79f, -3.823f),
                _ => new Vector2(3.83f, -.589f)
            };
            Vector3 foot = owner.transform.position + right * offset.x + depth * offset.y;
            foot.y = stage.GroundAt(foot);
            transform.SetPositionAndRotation(foot, Quaternion.LookRotation(-depth));
            if (owner) owner.TryGetComponent(out bearer);
            transform.localScale = Vector3.one;
            anchored = true;
            shattered = false;
        }

        // 수명이 끝나도 체력은 0이 된다. 실제 마지막 일격이 닿은 경우에만 무기를 깬다.
        bool shattered;
        internal float Fracture => shattered && !reduced ? Mathf.Clamp01(exit / .343f) : 0;
        int armContacts;
        BernKnight bearer;
        internal bool FinishingArm => Role.IsArm() && (Queued || armContacts > 0 || shown);
        internal bool FloatingWeapon => Role.IsArm();
        internal bool Threat => demo && demo.Battle?.Encounter?.Boss is { } turn &&
            (Role == BossAlly.Bram && turn.Wave == 2 || Role == BossAlly.GreatEcho ||
             Role == BossAlly.LanceEcho && turn.DelayedLance);
        internal bool Defending => Role == BossAlly.Roth && !wielded && !dying &&
            (armContacts > 0 || demo && demo.Battle?.Encounter?.Boss?.Intercepts == true);
        internal Transform OathAnchor => bearer && !bearer.FinalStroke ? bearer.chest : null;
        internal Vector3 Sight => stage ? stage.AdventurerHome + Vector3.up * .824f : Rest;
        internal int Stored => Role == BossAlly.BladeEcho && demo && demo.Battle?.Encounter?.Boss is { } order
            && order.Move == BossMove.Memory ? Mathf.Min(order.Direct, 2) : 0;
        internal float Unravel => dying ? Ease(.012f, .275f, exit) : 0;

        // 연쇄 장비는 피해를 먼저 확정한다. 연출까지 앞당기면 모험가가 빈 공간을 공격한다.
        void ReactArm(bool destroyed)
        {
            void Touch()
            {
                armContacts--;
                if (!this || !shown || dying || !stage || !owner) return;
                if (owner.TryGetComponent<BernKnight>(out var knight))
                {
                    if (destroyed)
                    {
                        knight.foley?.Play(BernCue.Rout);
                        if (Role == BossAlly.Bram) knight.BreakOath(body.position);
                    }
                    else if (Role.Weapon() == BernArm.Lance) knight.foley?.Play(BernCue.Catch);
                }
                if (destroyed)
                {
                    shattered = true;
                    BeginExit();
                }
                else recoil = .33f;
            }
            armContacts++;
            if (stage && stage.QueueItemContact != null) stage.QueueItemContact(Touch);
            else Touch();
        }

        bool wielded;
        float poised;
        internal void Radiance(out float time, out float shine, out float pulse, out bool quiet, out bool swinging)
        {
            quiet = reduced;
            swinging = wielded;
            time = quiet ? .11f : Mathf.Max(0, age);
            if (quiet)
            {
                shine = shown ? .92f : 0;
                pulse = 0;
                return;
            }
            shine = shown ? Ease(.015f, .227f, age) * (dying ? 1 - Ease(.039f, .361f, exit) : 1) : 0;
            float born = Ease(0, .129f, age) * (1 - Ease(.131f, .479f, age));
            pulse = Mathf.Max(born, Mathf.Sin(Mathf.PI * recoil / .33f));
            if (dying) pulse = Mathf.Max(pulse, 1 - Ease(0, .164f, exit));
        }
        internal Transform Relic => body;
        internal bool InFront => !dying && shown && bearer && bearer.LeadingWeapon() == Role;
        internal float StrokePower => wielded && bearer ? bearer.FlightLight(this) : 0;
        internal Vector3 Rest => transform.TransformPoint(basePosition + Vector3.up * poised);
        internal Quaternion GuardRotation => transform.rotation * baseRotation;
        internal Quaternion GripRotation
        {
            get
            {
                Quaternion held = GuardRotation;
                if (Role is BossAlly.Bram or BossAlly.GreatEcho && poised > 0)
                {
                    var toward = Vector3.ProjectOnPlane(Sight - Rest, Vector3.up).normalized;
                    var point = (toward * .734f - Vector3.up).normalized;
                    var aligned = Quaternion.FromToRotation(held * Vector3.up, point) * held;
                    return Quaternion.Slerp(held, aligned, Ease(.012f,.336f,poised));
                }
                if (Role != BossAlly.LanceEcho || !emitter) return held;
                Vector3 shaft = Quaternion.Inverse(body.rotation) * (Origin - body.position);
                Vector3 direction = Sight - Rest;
                if (shaft.sqrMagnitude < .0001f || direction.sqrMagnitude < .0001f) return held;
                var sighted = Quaternion.FromToRotation(held * shaft, direction) * held;
                return Quaternion.Slerp(held, sighted, reduced ? 1 : Ease(.197f, .807f, age));
            }
        }
        internal void RaiseBlade(float lift)
        {
            if (wielded && Role == BossAlly.Bram) poised = .336f * Mathf.Clamp01(lift);
        }
        internal void Wield(bool value)
        {
            Queued = wielded = value;
            if (!value && body)
            {
                body.localPosition = basePosition + Vector3.up * poised;
                body.rotation = GripRotation;
                body.localScale = baseScale;
            }
        }

        void DriftArm(float dt, float size)
        {
            recoil = Mathf.Max(0, recoil - dt);
            if (wielded) return;
            float bob = reduced ? 0 : Mathf.Sin(age * 2.42f + Slot * 1.56f);
            float outOfGround = reduced ? 0 : 1 - Ease(0, .49f, age);
            float raise = Threat && Role.Weapon() == BernArm.Greatsword ? .336f : 0;
            // 집결의 첫 턴에는 조준 동작이 검을 뒤집는다. 다음 턴까지 칼끝 방향을 유지한다.
            if (Role != BossAlly.Bram || reduced)
                poised = reduced ? raise : Mathf.MoveTowards(poised, raise, dt * .862f);
            float impact = reduced ? 0 : Mathf.Sin(Mathf.PI * recoil / .33f);
            float drop = dying ? Ease(.025f, .305f, exit) : 0;
            body.localScale = baseScale * Mathf.Max(.0001f, size);
            body.localPosition = basePosition + new Vector3(.036f * bob, bob * .092f + poised - outOfGround * 1.14f - drop * .68f,
                -.23f * impact);
            float swing = Role == BossAlly.LanceEcho ? .135f : 1;
            body.localRotation = Quaternion.Euler(-15 * impact, 3.7f * bob * swing + 73f * outOfGround, 2.7f * bob * swing + drop * 40)
                * (Role == BossAlly.LanceEcho || poised > 0
                    ? Quaternion.Inverse(transform.rotation) * GripRotation : baseRotation);
        }
    }
}
