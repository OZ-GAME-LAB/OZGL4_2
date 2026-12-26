using UnityEngine;

namespace GameLab.UI
{
    internal sealed partial class CombatShards
    {
        // 모험가의 무기와 명중 파편을 같은 메시에 그린다.
        PlayerAnimation wielder;
        PlayerAttackMotion attack;
        UiRoot hud;
        Camera lens;
        Transform hand;
        AttackStyle style;
        ImpactPath weapon;
        Vector3 departure, flightAxis;
        bool tracing, adventurerStrike, launched, hasFlightAxis;

        internal void Trace(PlayerAnimation actor, PlayerAttackMotion motion, UiRoot ui, Camera view, AttackStyle type, Color tint)
        {
            var avatar = actor.VisualAnimator;
            if (!avatar || !avatar.isHuman) return;
            hand = avatar.GetBoneTransform(type == AttackStyle.Ranged ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            if (!hand) return;
            form = actor.GetComponent<AdventurerMotion>();
            samples = 0;
            following = false;

            wielder = actor;
            attack = motion;
            lens = view;
            hud = ui;
            style = type;
            dye = tint;
            launched = hasFlightAxis = false;
            tracing = true;
            mesh.Clear();
            renderer.enabled = true;
            ticked = -1;
        }

        void EndTrace()
        {
            tracing = following = false;
            form = null;
            wielder = null;
            attack = null;
            hand = null;
            lens = null;
            hud = null;
        }

        void TickTrace()
        {
            if (!attack || !attack.isActiveAndEnabled || !attack.CanTraceWeapon || !wielder ||
                wielder.Adventurer != 1 || !wielder.VisualAnimator || !lens || !hand ||
                !hud || hud.reduceMotion || hud.HasModal || hud.IsBlocked)
            {
                EndTrace();
                hasFlightAxis = false;
                renderer.enabled = false;
                return;
            }

            var animator = wielder.VisualAnimator;
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            var tr = lens.transform;
            right = tr.right;
            up = tr.up;
            eye = -tr.forward;
            var local = BeginMesh();
            float t = state.normalizedTime;
            if (style == AttackStyle.Melee)
            {
                if (state.IsName("Base Layer.Attack") && t > .23f)
                    Sword(local, t);
            }
            else if (style == AttackStyle.Ranged && state.IsName("Base Layer.AttackRanged") ||
                     style == AttackStyle.Magic && state.IsName("Base Layer.AttackMagic"))
            {
                // Range_Attack, Magic_Attack의 OnAttackImpacted 지점. 가방 UI의 준비율과 다르다.
                bool bow = style == AttackStyle.Ranged;
                Aim(local, t, bow);
                Flight(local, Mathf.InverseLerp(bow ? AdventurerMotion.BowRelease : AdventurerMotion.SpellRelease,
                    bow ? AdventurerMotion.BowHit : AdventurerMotion.SpellHit, t), bow);
            }
            Upload();
        }

        float PixelAt(Vector3 point)
        {
            float depth = lens.orthographic ? 1f : Vector3.Dot(point - lens.transform.position, -eye);
            return depth / (540f * lens.projectionMatrix.m11);
        }

        struct Sample
        {
            internal Vector3 grip, edge;
            internal float phase;
        }
        readonly Sample[] history = new Sample[24];
        int samples;
        AdventurerMotion form;
        bool following;

        void Sword(Matrix4x4 local, float t)
        {
            if (!form || !form.enabled || t < .234f || t > .463f) return;
            var grip = hand.position;
            var tip = form.Tip;
            var edge = tip - grip;
            if (edge.sqrMagnitude < .02f) return;
            // 명중 정지 중에는 마지막 표본을 그대로 쓴다. 칼이 지나가며 남긴 면은 반동까지 이어진다.
            float life = Mathf.Lerp(.045f, .074f, Mathf.InverseLerp(.309f, .391f, t));
            while (samples >= history.Length || samples > 1 && history[1].phase < t - life)
            {
                samples--;
                System.Array.Copy(history, 1, history, 0, samples);
            }
            if (t <= .389f && (samples == 0 || history[samples - 1].phase < t - .00001f))
                history[samples++] = new Sample { grip = grip, edge = edge, phase = t };
            float glow = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.238f, .283f, t))
                * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.34f, .415f, t)));
            float pixel = pixelSize;
            pixelSize = PixelAt(tip);
            Line(local, grip + edge * .06f, tip + edge * .02f, 4.1f, new Color(1,.46f,.05f), .64f * glow);
            pixelSize = pixel;
            int first = points.Count;
            for (int j = 1; j < samples; j++)
            {
                var a = history[j - 1];
                var b = history[j];
                int steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Angle(a.edge, b.edge) / 4), 1, 30);
                for (int k = j == 1 ? 0 : 1; k <= steps; k++)
                {
                    float u = (float)k / steps;
                    float phase = Mathf.Lerp(a.phase, b.phase, u);
                    float age = Mathf.Clamp01(1 - (t - phase) / life);
                    var hilt = Vector3.Lerp(a.grip, b.grip, u);
                    var ray = Vector3.Slerp(a.edge, b.edge, u);
                    float power = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.246f,.289f,phase))
                        * (1 - Mathf.SmoothStep(0,1,Mathf.InverseLerp(.33f,.389f,phase)));
                    float width = (.25f + .75f * age) * (.29f + .46f * power);
                    var shade = new Color(1, .376f, .045f, power);
                    int m = points.Count;
                    points.Add(local.MultiplyPoint3x4(hilt + ray * (1.058f - width)));
                    points.Add(local.MultiplyPoint3x4(hilt + ray * 1.058f));
                    uv.Add(new Vector4(age, 0, 3, phase));
                    uv.Add(new Vector4(age, 1, 3, phase));
                    colors.Add(shade);
                    colors.Add(shade);
                    if (m == first) continue;
                    indices.Add(m - 2); indices.Add(m); indices.Add(m - 1);
                    indices.Add(m - 1); indices.Add(m); indices.Add(m + 1);
                }
            }
        }

        void FollowBlade(Matrix4x4 local)
        {
            if (form && form.enabled && wielder && wielder.Adventurer == 1 && lens && hand &&
                hud && !hud.reduceMotion && !hud.HasModal && !hud.IsBlocked)
            {
                var state = wielder.VisualAnimator.GetCurrentAnimatorStateInfo(0);
                if (state.IsName("Base Layer.Attack") && state.normalizedTime < .463f)
                {
                    Sword(local, state.normalizedTime);
                    return;
                }
            }
            EndTrace();
        }

        void Aim(Matrix4x4 local, float t, bool bow)
        {
            if (!form || !form.enabled) return;
            float release = bow ? AdventurerMotion.BowRelease : AdventurerMotion.SpellRelease;
            float gather = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(bow ? .056f : .206f, release, t));
            if (gather <= 0 || t > release + .04f) return;
            var point = bow ? form.ArrowRest : hand.position;
            pixelSize = PixelAt(point);
            var color = bow ? new Color(1,.51f,.085f) : dye;
            float strength = gather * (1 - Mathf.InverseLerp(release, release + .04f, t));
            if (bow)
            {
                var nock = Vector3.Lerp(form.Nock, (form.Top + form.Bottom) * .5f, Mathf.InverseLerp(release, release + .024f, t));
                Line(local, form.Top, nock, 1.25f, color, .48f * strength);
                Line(local, form.Bottom, nock, 1.25f, color, .48f * strength);
                if (t <= release)
                    Line(local, nock, point + (attack.AttackTarget - point).normalized * .23f, 1.72f, color, .67f * gather);
            }
            else
            {
                point += eye * .065f;
                for (int i = 0; i < 11; i++)
                {
                    float a = i * 2.4f + 2.6f * gather;
                    float u = Mathf.Clamp01(gather * 1.42f - (i % 5) * .104f);
                    float radius = (1 - u * u) * (17 + i % 3 * 5);
                    var ray = (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * pixelSize;
                    var drop = point + ray * radius;
                    Line(local, drop + ray * 7, drop, 2.6f, color, Mathf.Sin(u * Mathf.PI) * .74f);
                }
            }
            Line(local, point - up * (pixelSize * 14), point + up * (pixelSize * 5), 3, color, .68f * strength);
            Line(local, point - right * (pixelSize * 11), point + right * (pixelSize * 5), 5, color, .63f * strength);
        }

        void Flight(Matrix4x4 local, float t, bool bow)
        {
            if (t <= 0) return;
            if (!launched)
            {
                departure = bow && form && form.enabled ? form.ArrowRest : hand.position;
                flightAxis = (attack.AttackTarget - departure).normalized;
                launched = hasFlightAxis = true;
            }
            var axis = Vector3.ProjectOnPlane(flightAxis, eye).normalized;
            var side = Vector3.Cross(axis, eye);
            var head = Vector3.Lerp(departure, attack.AttackTarget, t);
            pixelSize = PixelAt(head);
            if (!bow) head += side * (pixelSize * 21 * 4 * t * (1 - t));
            float distance = Mathf.Min(bow ? 94 : 76, (head - departure).magnitude / pixelSize);
            var along = axis * pixelSize;
            var across = side * pixelSize;
            var tail = head - along * distance;
            var bend = bow ? Vector3.zero : across * (9 * (2 * t - 1));
            Ribbon(local, tail, head, bend, bow ? 2.5f : 4f, .88f);
            Ribbon(local, tail, head, bend, bow ? 7 : 12, .19f);
            if (bow)
            {
                Line(local, head - along * 32, head + along * 1.5f, 1.65f, Color.white, .97f);
                for (int s = -1; s <= 1; s += 2)
                    Line(local, head - along * 14 + across * (s * 4), head, 1.55f, dye, .94f);
            }
            else
            {
                // 두 가닥이 한 번만 교차하고 작은 물방울이 뒤에 남는다.
                for (int s = -1; s <= 1; s += 2)
                    Ribbon(local, tail - across * (9 * s), head, bend + across * (s * 7), 1.8f, .58f);
                Line(local, head - along * 20, head + along * 5, 9, dye, .88f);
                Line(local, head - across * 11, head + across * 4, 2.1f, Color.white, .72f);
            }
            for (int i = 0; i < (bow ? 9 : 18); i++)
            {
                float u = Mathf.Repeat(i * .618034f + t * 1.8f, 1);
                var mote = head - along * (distance * u) + across * (Mathf.Sin(i * 14.3f) * u * (bow ? 8 : 19));
                Line(local, mote - along * (bow ? 7 : 4), mote, 1.9f, dye, .86f * (1 - u));
            }
        }

        void ContactEdge(Matrix4x4 local, float time)
        {
            bool bow = weapon == ImpactPath.Shot;
            float t = Mathf.Clamp01(time / (bow ? .092f : .145f));
            if (t >= 1) return;
            float open = 1 - Mathf.Pow(1 - t, 3);
            float fade = 1 - Mathf.SmoothStep(0, 1, t);
            var along = stroke * pixelSize;
            var across = Vector3.Cross(stroke, eye) * pixelSize;
            if (weapon == ImpactPath.Magic)
            {
                for (int i = 0; i < 3; i++)
                {
                    float theta = t * 1.4f + i * 2.0944f;
                    var r = (right * Mathf.Cos(theta) + up * Mathf.Sin(theta)) * (pixelSize * (5 + 30 * open));
                    var side = Vector3.Cross(r, eye);
                    Ribbon(local, origin + r, origin + side, (r + side) * .27f, 2.5f, fade * .75f);
                }
                return;
            }
            // 검기의 호가 이미 남는 동안은 좁은 접촉광만 준다.
            if (!bow && following)
            {
                Line(local, origin - along * 41, origin + along * 18, 3.2f, new Color(1,.42f,.04f), fade);
                Line(local, origin + across * 19, origin - across * 6, 2.6f, dye, fade * fade);
                return;
            }
            var start = origin - along * (bow ? 79 - 86 * open : 84 - 98 * open);
            var end = origin + along * (bow ? 11 + 29 * open : 16 + 60 * open);
            var bend = bow ? Vector3.zero : -across * (14 * (1 - t));
            Ribbon(local, start, end, bend, 4, fade);
            Ribbon(local, start, end, bend, 10, .23f * fade);
            Line(local, origin + across * 26, origin - across * 9, 2.8f, dye, fade * fade);
        }

        void Ribbon(Matrix4x4 local, Vector3 start, Vector3 end, Vector3 bend, float width, float alpha)
        {
            const int steps = 10;
            Color color = dye;
            color.a = alpha;
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                var p = Vector3.Lerp(start, end, u) + bend * (4 * u * (1 - u));
                var tangent = end - start + bend * (4 - 8 * u);
                var span = Vector3.Cross(tangent, eye).normalized * (pixelSize * width);
                int k = points.Count;
                points.Add(local.MultiplyPoint3x4(p - span));
                points.Add(local.MultiplyPoint3x4(p + span));
                uv.Add(new Vector4(u, -1, 2, 1));
                uv.Add(new Vector4(u, 1, 2, 1));
                colors.Add(color);
                colors.Add(color);
                if (i == 0) continue;
                indices.Add(k - 2); indices.Add(k); indices.Add(k - 1);
                indices.Add(k - 1); indices.Add(k); indices.Add(k + 1);
            }
        }
    }
}
