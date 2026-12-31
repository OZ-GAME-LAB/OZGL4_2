using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    // 장면용 무기에는 충돌체와 체력이 없다. 전투에 합류하는 기사는 별도 MonsterUnit으로 등록한다.
    [DisallowMultipleComponent]
    public sealed class BernProcession : MonoBehaviour
    {
        public Renderer[] blades, rims, marks;
        public Renderer[] souls, streams;
        public Transform palm;
        public Renderer guard, wheel, lantern, path, beads;
        public Light beacon;
        public Transform soul, neck;
        public Renderer sparks;
        public Light ember;
        public GameObject[] steel;
        public GameObject shield;
        MaterialPropertyBlock ink;
        static readonly int Manifest = Shader.PropertyToID("_Manifest");
        static readonly int Heat = Shader.PropertyToID("_Heat");
        static readonly int Veil = Shader.PropertyToID("_Veil");
        static readonly int Flame = Shader.PropertyToID("_Fade");
        static readonly int Glow = Shader.PropertyToID("_Intensity");
        Renderer heart;
        Vector3 release;
        Quaternion startAngle;
        float disarmed;
        bool caught;

        internal Vector3 Dropped { get; private set; }
        internal Vector3 SealOrigin { get; private set; }
        internal Vector3 Spirit { get; private set; }
        static float Ease(float a, float b, float value) => SmoothStep(0, 1, InverseLerp(a, b, value));
        static float Length(int id) => id switch { 1 => 1.323f, 2 => 1.725f, 3 => 1.249f, _ => 1.25f };

        internal void Finish()
        {
            if (souls != null) foreach (var part in souls) if (part) part.enabled = false;
            if (streams != null) foreach (var part in streams) if (part) part.enabled = false;
            foreach (var part in blades) part.enabled = false;
            foreach (var part in rims) part.enabled = false;
            foreach (var part in marks) part.enabled = false;
            guard.enabled = lantern.enabled = wheel.enabled = path.enabled = beads.enabled = false;
            beacon.enabled = false;
            caught = false;
        }

        void Project(Renderer part, Vector3 at, Quaternion turn, float size, float opacity, float warmth)
        {
            if (opacity < .004f)
            {
                part.enabled = false;
                return;
            }
            part.enabled = true;
            var tr = part.transform;
            tr.SetPositionAndRotation(at, turn);
            tr.localScale = Vector3.one * (size / tr.parent.lossyScale.y);
            ink.Clear();
            ink.SetFloat(Manifest, opacity);
            ink.SetFloat(Heat, warmth);
            part.SetPropertyBlock(ink);
        }

        void Arsenal(int id, Vector3 grip, Quaternion angle, float size, float strength, float light, float time)
        {
            Project(blades[id], grip, angle, size, strength, light);
            var end = grip + angle * Vector3.up * (Length(id) * size);
            float span = BernInk.Axis(rims[id], grip, end, id == 2 ? .419f : .272f);
            BernInk.Write(rims[id], ink, time, strength * (.495f + .619f * light), light, id, span, 1);
            if (id == 1)
            {
                var offset = angle * new Vector3(.238f, .129f, .081f);
                Project(guard, grip + offset, angle * Quaternion.Euler(0, 0, 180), size * .737f, strength, light);
            }
            var foot = end + Vector3.up * .11f;
            BernInk.Point(marks[id], foot, .294f + .237f * light);
            BernInk.Write(marks[id], ink, time, strength * .703f, light, id);
        }

        void Seal(Vector3 center, Quaternion turn, int arm, float t, float level, float wave)
        {
            BernInk.Point(wheel, center + Vector3.up * .029f, 2.86f + Max(0, wave) * .369f);
            wheel.transform.rotation = turn * Quaternion.Euler(90, 0, 0);
            BernInk.Write(wheel, ink, t, level, wave, arm);
        }

        void TravelingLight(Vector3 source, Vector3 tip, float size, float power, float heat, float t)
        {
            Spirit = tip;
            BernInk.Point(lantern, tip, size);
            BernInk.Write(lantern, ink, t, power, power, 0, 1, 1, heat);
            float span = BernInk.Axis(path, source, tip, .718f);
            BernInk.Write(path, ink, t, power * .927f, power, 0, span, 1, heat);
            span = BernInk.Axis(beads, source, tip, 1.18f);
            BernInk.Write(beads, ink, t, power, power, 0, span, 1, heat);
            beacon.transform.position = tip;
            beacon.enabled = power > .01f;
            beacon.intensity = power * 2.93f;
            beacon.color = Color.Lerp(new Color(.086f, .347f, 1), new Color(1, .404f, .114f), heat);
        }

        // 무기는 손에서 벗어나는 프레임의 위치와 각도에서 출발한다. 바닥 바로 앞에서 기사단의 인장이 받는다.
        internal void Shift(float t, BernArm arm, Transform carried, Transform tip, Vector3 origin, Quaternion basis, Vector3 chest)
        {
            ink ??= new MaterialPropertyBlock();
            int id = (int)arm;
            if (!caught)
            {
                release = carried.position;
                startAngle = Quaternion.FromToRotation(Vector3.up, (tip.position - release).normalized);
                float distance = (tip.position - release).magnitude;
                disarmed = distance / Length(id);
                caught = t >= .486f;
            }
            float descent = InverseLerp(.489f, 1.392f, t);
            float fall = descent * descent * (1.338f - .338f * descent);
            float stop = Ease(1.371f, 1.758f, t);
            float call = Ease(1.609f, 2.726f, t);
            float withdraw = Ease(3.316f, 4.155f, t);
            float presence = Ease(.487f, .66f, t) * (1 - withdraw);
            float speed = Ease(.462f, 1.414f, t);
            float strike = Exp(-8 * Max(0, t - 1.372f)) * Ease(1.256f, 1.388f, t);
            float n = 1 + .08f * Sin(23 * t) * strike;
            // 목표 회전이 180도를 지날 때마다 보간 방향이 바뀌지 않도록 낙하 축을 먼저 정한다.
            Quaternion landing = basis * Quaternion.Euler(-16, 19, 156);
            Quaternion spin = Quaternion.Slerp(startAngle, landing, speed);
            spin = Quaternion.AngleAxis(-38 * speed * (1 - speed), Vector3.up) * spin;
            var finalSpin = basis * Quaternion.Euler(-9, -20, 188);
            spin = Quaternion.Slerp(spin, finalSpin, call);
            Vector3 nail = origin + basis * new Vector3(1.252f, .111f, .838f);
            SealOrigin = nail;
            float size = Lerp(disarmed, 1.09f, fall);
            Vector3 desired = nail - spin * Vector3.up * (Length(id) * size);
            Vector3 grip = Vector3.Lerp(release, desired, fall);
            grip.y += Sin(PI * descent) * .296f;
            grip += basis * new Vector3(.03f * fall, .297f * stop, -.126f * stop);
            Vector3 rising = origin + basis * new Vector3(1.797f, 2.367f + .075f * Sin(4.17f * t), -.429f);
            grip = Vector3.Lerp(grip, rising, call);
            grip.y += withdraw * .799f;
            Dropped = grip + spin * Vector3.up * (Length(id) * size);
            Arsenal(id, grip, spin, size * n, presence, .376f + .487f * strike, t);
            Seal(origin, basis, id, t, .916f * Ease(.35f, 1.37f, t) * (1 - withdraw), strike + call * .297f);
            var fire = Vector3.Lerp(nail, chest, Ease(1.55f, 2.64f, t));
            var life = Ease(.954f, 1.397f, t) * (1 - Ease(2.441f, 2.934f, t));
            TravelingLight(nail, fire, .458f + .64f * strike, life, 0, t);
        }

        internal void Entrance(float t, Vector3 origin, Quaternion basis, Vector3 center)
        {
            ink ??= new MaterialPropertyBlock();
            float flow = Ease(.257f, 1.412f, t);
            float charge = Ease(0, .352f, t) * (1 - Ease(1.254f, 1.779f, t));
            Vector3 source = origin + basis * new Vector3(.287f, .045f, .917f);
            var point = Vector3.Lerp(source, center, flow);
            point += basis * new Vector3(.333f * Sin(PI * flow), .089f, .38f * Sin(PI * flow));
            TravelingLight(source, point, .466f, charge, flow * .51f, t);
            float wave = Ease(.769f, 1.912f, t) * (1 - Ease(3.922f, 4.87f, t));
            Seal(origin, basis, 0, t, .697f * wave, 1 - wave);
            for (int i = 0; i < 4; i++)
            {
                float start = 1.82f + .093f * i;
                float rise = Ease(start, start + .792f, t);
                float fade = Ease(3.146f + i * .061f, 3.986f + i * .063f, t);
                float light = rise * (1 - fade);
                float sign = i < 2 ? 1 : -1;
                float x = sign * (i == 0 || i == 3 ? 2.36f : 1.237f);
                Vector3 at = origin + basis * new Vector3(x, -.572f + 3.32f * rise + .113f * Sin(t * 4 + i), -.91f);
                Quaternion spin = basis * Quaternion.Euler(-11, 12 * sign + 84 * (1 - rise), 180 + sign * 15);
                Arsenal(i, at, spin, .881f, light, .131f, t);
            }
        }

        internal void Depart(float t, Vector3 origin, Quaternion basis, bool fallen)
        {
            ink ??= new MaterialPropertyBlock();
            if (!fallen)
            {
                float salute = Ease(1.298f, 2.167f, t);
                var source = origin + basis * new Vector3(.152f, .1f, .756f);
                var end = Vector3.Lerp(soul.position, source, salute);
                float intensity = Ease(1.298f, 1.77f, t) * (1 - Ease(2.488f, 3.167f, t));
                TravelingLight(source, end, .583f, intensity, .094f, t);
                Seal(origin, basis, 0, t, intensity * .531f, salute);
                return;
            }

            // 왼손에 받아 낸 불씨가 네 갈래로 흩어지고 빈 갑옷만 제자리에 남는다.
            float rise = Ease(1.164f, 1.832f, t);
            float release = Ease(1.773f, 2.496f, t);
            float flare = Ease(.98f, 1.559f, t) * (1 - Ease(1.81f, 2.371f, t));
            var spark = neck.position + Vector3.up * .23f;
            var center = palm ? palm.position + basis * new Vector3(.117f, .163f, .095f) : spark;
            var offering = Vector3.Lerp(spark, center, rise);
            offering.y += .158f * Sin(PI * rise);
            var bright = origin + basis * new Vector3(-.231f, 2.647f, .972f);
            var star = Vector3.Lerp(offering, bright, release);
            TravelingLight(spark, star, .478f + .084f * release, flare, 0, t);
            Seal(origin, basis, 0, t, .74f * flare, rise);
            if (souls != null && souls.Length == 4 && streams != null && streams.Length == 4)
                UnbindOath(t, origin, basis, star);

            if (!heart) heart = soul.GetComponent<Renderer>();
            foreach (var gear in steel)
                if (gear.activeSelf) gear.SetActive(false);
            if (shield.activeSelf) shield.SetActive(false);
            ink.Clear();
            ink.SetFloat(Flame, 1 - rise);
            ink.SetFloat(Veil, 1);
            ink.SetFloat(Heat, .22f + rise * .36f);
            heart.SetPropertyBlock(ink);
            ink.Clear();
            ink.SetFloat(Glow, .691f * (1 - release));
            sparks.SetPropertyBlock(ink);
            ember.color = new Color(.17f, .659f, 1f);
            ember.intensity = (1 - rise) * 1.52f;
        }

        void UnbindOath(float t, Vector3 origin, Quaternion basis, Vector3 star)
        {
            for (int i = 0; i < 4; i++)
            {
                float age = t - 1.749f - i * .037f;
                float strength = Ease(0, .237f, age) * (1 - Ease(1.103f, 1.498f, age));
                float reveal = Ease(.208f, .706f, age);
                float x = i < 2 ? 1 : -1;
                bool outer = i == 0 || i == 3;
                Vector3 At(float elapsed)
                {
                    float u = Ease(0, 1.219f, elapsed);
                    var aim = origin + basis * new Vector3(x * (outer ? 2.764f : 1.138f),
                        outer ? 2.078f : 3.082f, x * (outer ? .354f : .141f));
                    var turn = basis * new Vector3(x * .216f, outer ? .04f : .08f, x * .279f);
                    return Vector3.Lerp(star, aim, u) + turn * Sin(u * PI);
                }
                var tip = At(age);
                float radius = Lerp(outer ? .407f : .307f, outer ? .484f : .423f, reveal);
                BernInk.Point(souls[i], tip, radius);
                BernInk.Write(souls[i], ink, t + i, strength, reveal, i);
                var span = BernInk.Axis(streams[i], At(age - .218f), tip, .223f);
                BernInk.Write(streams[i], ink, t + i, strength, .74f * strength, i, span, 1);
            }
        }
    }
}
