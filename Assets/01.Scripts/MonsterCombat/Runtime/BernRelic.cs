using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    // 살아 있는 장비에만 붙는 광원. 본체가 움직여도 바닥 인장과 피격 지점은 제자리에 남는다.
    [DisallowMultipleComponent, DefaultExecutionOrder(157), RequireComponent(typeof(BossCompanion))]
    public sealed class BernRelic : MonoBehaviour
    {
        public Renderer seal, coils, flecks, polish, edge;
        public Transform pommel;
        public BernRibbon ribbon;
        public Light glimmer;
        MaterialPropertyBlock ink;
        BossCompanion member;

        [Header("The four weapons")]
        public Renderer steel, shield;
        public Renderer escort, omen;
        static readonly int CrestColor = Shader.PropertyToID("_Oath");
        static readonly int Ghost = Shader.PropertyToID("_Specter");
        static readonly int Heat = Shader.PropertyToID("_Heat");
        static readonly int Manifest = Shader.PropertyToID("_Manifest");
        static readonly int BeamStart = Shader.PropertyToID("_From");
        static readonly int BeamEnd = Shader.PropertyToID("_To");
        static readonly int Flow = Shader.PropertyToID("_Age");
        static readonly int Level = Shader.PropertyToID("_Power");
        static readonly int Ebb = Shader.PropertyToID("_Pulse");
        static readonly int Count = Shader.PropertyToID("_Arm");
        static readonly int Release = Shader.PropertyToID("_Ascend");
        float signal, field, priority;

        Vector3 shieldRest;
        Quaternion shieldAngle;
        bool holdingShield;
        float tether;
        static Color Accent(int arm) => arm switch
        {
            1 => new Color(.044f, .938f, 1.629f),
            2 => new Color(.517f, .286f, 1.884f),
            3 => new Color(.038f, 1.335f, 1.434f),
            _ => new Color(.335f, .757f, 1.657f)
        };

        void Steel(int arm, float time, float pulse, float flash, bool quiet, float intact)
        {
            if (!steel) return;
            // 대기 중에도 외곽과 손잡이를 읽을 수 있도록 금속 반사는 남긴다.
            var color = Accent(arm) * Mathf.Lerp(.531f, 1, priority);
            float t = quiet ? .33f : time;
            float beat = .5f - .5f * Cos(3.01f * t + arm);
            bool echo = member.Role.IsEcho();
            float heat = .059f + .142f * beat + .504f * flash;
            heat += priority * (member.Threat ? .51f : .367f);
            ink.Clear();
            ink.SetColor(CrestColor, color);
            ink.SetFloat(Ghost, Lerp(echo ? .84f : .493f, echo ? 1 : .746f, priority));
            ink.SetFloat(Heat, heat);
            ink.SetFloat(Manifest, intact);
            steel.SetPropertyBlock(ink);
            if (!shield) return;
            bool interposing = member.Defending;
            var level = interposing ? 1 : 0;
            tether = quiet ? level : MoveTowards(tether, level, Time.deltaTime * 4.971f);
            ink.SetColor(CrestColor, Color.Lerp(color, new Color(1.618f, .872f, .235f), tether));
            ink.SetFloat(Heat, .541f * heat + .132f * tether);
            ink.SetFloat(Ghost, echo ? .84f : .347f);
            shield.SetPropertyBlock(ink);
            if (!escort) return;
            bool lit = tether > .001f && member.OathAnchor;
            if (escort.enabled != lit) escort.enabled = lit;
            if (!lit) return;
            float shine = (.884f + .097f * beat + .123f * pulse) * tether * intact;
            Vector3 from = shield.transform.position + Vector3.up * .119f;
            Vector3 to = member.OathAnchor.position;
            ink.Clear();
            ink.SetVector(BeamStart, from);
            ink.SetVector(BeamEnd, to);
            ink.SetFloat(Flow, t);
            ink.SetFloat(Ebb, pulse);
            ink.SetFloat(Level, shine);
            escort.SetPropertyBlock(ink);
        }

        // 줄의 한쪽 끝은 장비에 붙인다. 베른의 흉갑과 모험가의 자리는 매 프레임 따로 읽는다.
        void Inscription(Vector3 hilt, Vector3 tip, float shine, float t, bool quiet, bool swinging)
        {
            if (!omen) return;
            bool enabledNow = false;
            int count = 0;
            float strength = 1;
            Vector3 anchor = tip;
            switch (member.Role)
            {
                case BossAlly.StaffEcho:
                case BossAlly.Ine:
                    if (member.OathAnchor)
                    {
                        enabledNow = true;
                        hilt = Vector3.Lerp(hilt, tip, .9f);
                        anchor = member.OathAnchor.position;
                        strength = swinging ? 1.137f : .691f;
                    }
                    break;
                case BossAlly.LanceEcho:
                    enabledNow = !swinging && member.Grip > .74f;
                    hilt = tip;
                    anchor = member.Sight;
                    count = member.Threat ? 1 : 2;
                    strength = count == 2 ? .868f : 1.107f;
                    break;
                case BossAlly.BladeEcho:
                    count = member.Stored;
                    enabledNow = count > 0 && !swinging;
                    hilt = Vector3.Lerp(hilt, tip, .627f);
                    break;
                case BossAlly.GreatEcho:
                case BossAlly.Bram:
                    enabledNow = !swinging;
                    hilt = tip;
                    count = member.Threat ? 1 : 2;
                    strength = count == 2 ? .487f : .938f;
                    break;
            }
            // 발사 순간에는 조준선이 검격을 덮지 않게 곧장 거둔다.
            float target = enabledNow ? strength : 0;
            signal = quiet || swinging || !enabledNow ? target : MoveTowards(signal, target, Time.deltaTime * 6.7f);
            float power = signal * shine;
            bool active = power > .005f;
            if (omen.enabled != active) omen.enabled = active;
            if (!active) return;
            ink.Clear();
            ink.SetVector(BeamStart, hilt);
            ink.SetVector(BeamEnd, anchor);
            ink.SetFloat(Flow, t);
            ink.SetFloat(Count, count);
            ink.SetFloat(Release, quiet ? 0 : member.Unravel);
            ink.SetFloat(Level, power);
            omen.SetPropertyBlock(ink);
        }

        void Awake()
        {
            member = GetComponent<BossCompanion>();
            if (shield) shield.transform.GetLocalPositionAndRotation(out shieldRest, out shieldAngle);
            ink = new MaterialPropertyBlock();
        }

        void LateUpdate()
        {
            if (!member || !member.Role.IsArm() || !member.Ornament)
            {
                priority = 0;
                seal.enabled = coils.enabled = flecks.enabled = polish.enabled = edge.enabled = false;
                glimmer.enabled = false;
                if (escort) escort.enabled = false;
                if (omen) omen.enabled = false;
                ribbon.Clear();
                return;
            }

            int arm = (int)member.Role.Weapon();
            member.Radiance(out float t, out float shine, out float pulse, out bool quiet, out bool swinging);
            // 앞 무기가 사라지는 프레임에는 두 자루가 동시에 강조되지 않게 한다.
            priority = !member.InFront ? 0 : quiet || swinging ? 1 :
                MoveTowards(Max(.535f, priority), 1, Time.deltaTime * 4.91f);
            float strength = Lerp(.736f, 1.264f, priority);
            shine *= Lerp(strength, 1, Clamp01(pulse));
            // 창은 찌르거나 던져도 방패는 주인의 자리를 지킨다. 회수되면 원래 손잡이에 붙인다.
            bool separate = swinging || member.Role == BossAlly.LanceEcho && member.Grip > .45f;
            if (shield && (separate || holdingShield))
            {
                holdingShield = separate;
                if (separate)
                    shield.transform.SetPositionAndRotation(member.Rest + member.GuardRotation * shieldRest,
                        member.GuardRotation * shieldAngle);
                else shield.transform.SetLocalPositionAndRotation(shieldRest, shieldAngle);
            }
            Vector3 start = pommel.position;
            Vector3 tip = member.Origin;
            float amount = member.Role.IsEcho() ? .76f : 1;
            float turn = quiet ? 0 : Sin(t * 3.04f + arm);
            float cut = member.StrokePower;
            float flash = Max(pulse, swinging ? .194f + .731f * cut : 0);
            float split = member.Fracture;
            float intact = 1 - SmoothStep(0, 1, InverseLerp(.061f, .702f, split));
            Steel(arm, t, pulse, flash, quiet, intact);
            Inscription(start, tip, shine * intact, t, quiet, swinging);
            float width = arm == 0 ? .205f : arm == 1 ? .138f : arm == 2 ? .273f : .195f;
            // 장검은 가드부터, 창은 창날에만 빛이 맺힌다. 몸통까지 빛나면 손잡이와 날이 바뀌어 보인다.
            float margin = arm switch { 0 => .21f, 1 => .694f, 2 => .183f, _ => .692f };
            Vector3 edgeStart = Vector3.Lerp(start, tip, margin);
            float length = BernInk.Axis(edge, edgeStart, tip, width);
            BernInk.Write(edge, ink, t, shine * intact * (.82f + .315f * flash), flash, arm, length);
            float coil = BernInk.Axis(coils, arm == 1 ? edgeStart : start, tip, arm == 1 ? .692f : .903f);
            BernInk.Write(coils, ink, t, shine * intact * (.83f + .4f * flash) * (arm == 1 ? .64f : 1), flash, arm, coil);
            // 파편은 맞은 자리에서 날아간다. 사라지는 무기의 축소나 회전을 따라가지 않는다.
            if (split <= 0 || field <= 0) field = BernInk.Axis(flecks, start, tip, 1.27f);
            BernInk.Write(flecks, ink, t, shine * (.81f + pulse * .64f), flash, arm, field, scatter: split);
            BernInk.Point(polish, Vector3.LerpUnclamped(start, tip, arm == 3 ? .896f : .983f), (.246f + .103f * priority + .066f * turn + .176f * flash) * (arm == 1 ? .723f : 1));
            BernInk.Write(polish, ink, t, shine * intact * (.716f + flash), flash, arm);
            BernInk.Write(seal, ink, t, amount * shine * (.39f + .22f * priority + flash * .251f), pulse, arm);
            glimmer.enabled = shine > .08f;
            glimmer.color = Color.Lerp(new Color(.025f,.329f,1), Accent(arm), .487f);
            glimmer.transform.position = member.Rest - Vector3.up * .735f;
            glimmer.intensity = shine * (.583f + turn * .104f + .65f * pulse);
            if (quiet) ribbon.Clear();
            else ribbon.Stroke(Time.deltaTime, Vector3.Lerp(start, tip, arm == 1 ? .783f : .231f), tip,
                arm == 2 ? .204f : .149f, cut * (arm == 2 ? .76f : .64f), 0);
        }
    }
}
