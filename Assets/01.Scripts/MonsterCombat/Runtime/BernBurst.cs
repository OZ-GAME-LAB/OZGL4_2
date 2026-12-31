using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    // 한 타에 한 번만 터뜨린다. 공격 자세가 풀려도 바닥의 금과 돌가루는 자기 수명을 다한다.
    [DisallowMultipleComponent]
    public sealed class BernBurst : MonoBehaviour
    {
        public Renderer cracks, glints, gravel, flare, ward;
        public Light lantern;
        MaterialPropertyBlock ink;
        Vector3 spot, floor;
        int seal;
        float glow, heat, age, scale, period;
        bool live, stones, fractured, muted, prayer, guarded, dropped;
        // Aftermath의 _Pulse가 같은 순서로 불티와 섬광의 형태를 고른다.
        internal enum Kind { None, Cut, Point, Shield, Stone, Fire, Block }
        Kind kind;
        Vector3 strikeAxis;
        Quaternion wardFacing;

        internal void Release()
        {
            live = false;
            if (ward) ward.enabled = false;
            cracks.enabled = glints.enabled = gravel.enabled = flare.enabled = false;
            lantern.enabled = false;
        }

        internal void Strike(Vector3 point, Vector3 atGround, int crest, float weight, float warmth,
            bool slam, bool heal, bool quiet, bool blocked, Vector3 source, Transform eye, Kind style, Vector3 directionOfTravel, bool plunge = false)
        {
            ink ??= new MaterialPropertyBlock();
            spot = point;
            floor = atGround;
            seal = crest;
            heat = warmth;
            stones = slam && !quiet;
            dropped = stones && plunge;
            guarded = blocked && !heal;
            fractured = !quiet && (slam || warmth > .3f && !heal && !guarded);
            if (ward && !quiet && (guarded || heal))
            {
                var normal = eye ? -eye.forward : Vector3.forward;
                var facing = Vector3.ProjectOnPlane(source - atGround, Vector3.up);
                if (facing.sqrMagnitude < .01f) facing = Vector3.forward;
                strikeAxis = facing.normalized;
                var direction = Vector3.Dot(strikeAxis, normal) < 0 ? -strikeAxis : strikeAxis;
                wardFacing = Quaternion.LookRotation(guarded ? Vector3.Slerp(normal, direction, .52f) : normal);
            }
            kind = quiet ? Kind.None : guarded ? Kind.Block : style;
            Vector3 along = guarded ? strikeAxis : directionOfTravel;
            if (along.sqrMagnitude < .0001f) along = Vector3.forward;
            var up = Abs(along.normalized.y) > .994f ? Vector3.right : Vector3.up;
            glints.transform.rotation = flare.transform.rotation = Quaternion.LookRotation(along, up);
            scale = weight;
            glow = quiet ? .47f : slam ? .796f : 1;
            period = quiet ? .206f : slam ? 1.138f : heal ? .724f : .671f;
            muted = quiet;
            prayer = heal;
            live = true;
            age = 0;
            Paint();
        }

        internal void Advance(float dt)
        {
            if (!live || dt <= 0) return;
            age += dt;
            if (age >= period) Release();
            else Paint();
        }

        void Paint()
        {
            float time = age / period;
            if (ward)
            {
                float lifetime = prayer ? .71f : .458f;
                if (!muted && (guarded || prayer) && age < lifetime)
                {
                    float fill = age / lifetime;
                    float arc = prayer ? 1.206f : .979f + .182f * Min(1, scale);
                    // 회복광의 중심은 가슴에 남기고 십자가만 흉갑 앞으로 빼서 가리지 않게 한다.
                    Vector3 place = prayer
                        ? spot + wardFacing * new Vector3(0, -.097f, .678f)
                        : floor + Vector3.up * .878f + strikeAxis * (.38f + .213f * fill);
                    BernInk.Point(ward, place, arc);
                    ward.transform.rotation = wardFacing;
                    BernInk.Write(ward, ink, fill, prayer ? .781f : .95f, prayer ? 1 : 0, seal);
                }
                else if (ward.enabled) ward.enabled = false;
            }
            float radius = (dropped ? 2.014f : stones ? 1.81f : 1.34f) * scale;
            if (fractured)
            {
                BernInk.Point(cracks, floor, radius * 1.145f);
                cracks.transform.rotation = Quaternion.Euler(90, 29 * seal, 0);
                BernInk.Write(cracks, ink, time, glow * (.616f + .134f * scale), dropped ? 1 : 0, seal, radius, 0, heat);
            }
            else cracks.enabled = false;
            if (stones)
            {
                BernInk.Point(gravel, floor, 1);
                BernInk.Write(gravel, ink, time * 1.11f, glow, 0, seal, radius * .936f, 0, heat);
            }
            else gravel.enabled = false;
            Vector3 sparks = stones ? Vector3.Lerp(floor, spot, .388f) : prayer ? spot - Vector3.up * .386f : spot;
            BernInk.Point(glints, sparks, 1);
            float power = muted ? 0 : prayer ? .684f : guarded ? .886f : .96f;
            BernInk.Write(glints, ink, time, power, (int)kind, seal, radius * (prayer ? .62f : .91f), 0, heat);
            float flash = Clamp01(age / (prayer ? .504f : .264f));
            BernInk.Point(flare, spot, Max(1, scale));
            BernInk.Write(flare, ink, flash, flash < 1 ? glow * (prayer ? .643f : 1.032f) : 0,
                (int)kind, seal, scale * 1.128f, 0, heat);
            lantern.transform.position = spot + Vector3.up * .31f;
            lantern.color = prayer ? new Color(.03f, .903f, .724f) : guarded
                ? new Color(1, .637f, .202f)
                : Color.Lerp(new Color(.109f, .427f, 1), new Color(1, .23f, .018f), heat);
            lantern.range = 2.48f + scale * .46f;
            float fade = 1 - Clamp01(age / (prayer ? .613f : .353f));
            lantern.intensity = (3.58f + scale * 2.74f) * glow * fade * fade;
            lantern.enabled = !muted && lantern.intensity > .03f;
        }
    }
}
