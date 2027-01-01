using GameLab.UI;
using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    public sealed partial class BernKnight
    {
        [Header("Oath of the fallen")]
        public Renderer diadem, shroud;
        public Renderer[] messengers;
        static readonly int BeamStart = Shader.PropertyToID("_From");
        static readonly int BeamEnd = Shader.PropertyToID("_To");
        static readonly int FlightAt = Shader.PropertyToID("_Pulse");
        static readonly int FlightId = Shader.PropertyToID("_Arm");
        static readonly int BeamPower = Shader.PropertyToID("_Power");
        Transform spectator;
        Vector3 lastPosition;
        float gust, undrawn;

        void GatherLight()
        {
            var director = stage.GetComponent<BattleStageDirector>();
            spectator = director && director.view ? director.view.transform : null;
            lastPosition = chest.position;
            gust = undrawn = 0;
        }

        void SettleLight()
        {
            if (diadem) diadem.enabled = false;
            if (shroud) shroud.enabled = false;
            if (messengers != null)
                foreach (var arc in messengers) if (arc) arc.enabled = false;
        }

        void Mantle(bool quiet, float kick)
        {
            if (!diadem || !shroud || !spectator) return;
            if (!Awakened || closeUp == BossShot.Intro || view.Dying)
            {
                if (diadem.enabled || shroud.enabled) SettleLight();
                lastPosition = chest.position;
                return;
            }
            float dt = Time.deltaTime;
            float movement = Clamp01((chest.position - lastPosition).magnitude / Max(.01f, dt * 7.2f));
            gust = Lerp(gust, movement, quiet ? 0 : 1 - Exp(-dt * 8.2f));
            lastPosition = chest.position;
            bool gathering = summoning || Gathering;
            undrawn = MoveTowards(undrawn, gathering ? 1 : 0, quiet ? 1 : dt * 4.37f);
            float onset = Changing ? Fade(3.24f, 4.157f, ShiftAge) : 1;
            if (closeUp == BossShot.Triumph) onset *= 1 - Fade(.02f, 1.49f, shotTime);
            var tr = view.Model.transform;
            Vector3 head = Vector3.Lerp(throat.position, fire.position, .446f);
            float time = quiet ? 0 : pulseAge;
            float motion = quiet ? 0 : gust;
            float flaring = quiet ? 0 : kick;
            float soul = braced ? .125f : 1;
            float strength = onset * soul;
            float cape = quiet ? 0 : strength * (.64f + .22f * motion + .262f * flaring);
            if (cape > .001f)
            {
                BernInk.Point(shroud, Vector3.Lerp(chest.position, throat.position, .66f) - tr.forward * .082f, 1);
                shroud.transform.rotation = Quaternion.LookRotation(tr.forward, tr.up);
            }
            BernInk.Write(shroud, ink, time, cape, flaring, 0, 1, 0, motion);

            float radius = (.924f + .023f * Sin(time * 2.44f) + .125f * flaring)
                * (1 - .118f * motion) * Lerp(.82f, 1, onset);
            var eye = spectator.rotation;
            Vector3 center = head + spectator.forward * .727f;
            var origin = Vector3.Lerp(head, center, .912f);
            float power = strength * (.568f - undrawn * .36f + .179f * flaring) * (1 - .32f * motion);
            BernInk.Point(diadem, center, 1.54f * radius);
            diadem.transform.rotation = eye;
            BernInk.Write(diadem, ink, time, power, flaring, 0, 1, undrawn);
            Depart(quiet, origin, radius, eye);
        }


        // 무기 네 자루의 실제 소환 위치를 쓴다. 방어 자세나 흔들림으로 목표가 바뀌지 않는다.
        void Depart(bool quiet, Vector3 center, float radius, Quaternion basis)
        {
            if (messengers == null) return;
            // 취약한 턴에 소환하면 무릎을 꿇은 상태에서도 네 혼이 각각의 무기로 흩어진다.
            bool rally = !quiet && summoning && duration > .4f;
            for (int i = 0; i < messengers.Length; i++)
            {
                Renderer stream = messengers[i];
                if (!stream) continue;
                float t = (seconds - .489f - i * .084f) / .698f;
                if (!rally || t <= 0 || t >= 1.35f || i + 1 >= battle.Encounter.UnitCount)
                {
                    if (stream.enabled) stream.enabled = false;
                    continue;
                }
                var unit = battle.Encounter.UnitAt(i + 1);
                if (!unit || unit.IsDead)
                {
                    stream.enabled = false;
                    continue;
                }
                float phase = i switch { 0 => -1.211f, 1 => -.389f, 2 => .389f, _ => 1.211f };
                Vector3 from = center + basis * new Vector3(Sin(phase), Cos(phase), 0) * radius;
                Vector3 to = unit.transform.position + Vector3.up * 1.18f;
                float level = Span(0, .191f, .881f, 1.319f, t);
                ink.Clear();
                ink.SetVector(BeamStart, from);
                ink.SetVector(BeamEnd, to);
                ink.SetFloat(FlightAt, t);
                ink.SetFloat(FlightId, i);
                ink.SetFloat(BeamPower, .886f * level);
                if (!stream.enabled) stream.enabled = true;
                stream.SetPropertyBlock(ink);
            }
        }
    }
}
