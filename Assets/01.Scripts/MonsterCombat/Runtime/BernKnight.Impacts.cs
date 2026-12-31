using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    public sealed partial class BernKnight
    {
        public BernBurst impactFlame;
        public Renderer omen, comet, jet, helix, shadowBlade, fallingSword;
        public Light witchLight;
        public BernRibbon flight;
        const float FireTravel = .286f, GroundTravel = .214f;
        float LaunchTime => hitAt - FireTravel;
        float WeaponMoment => still || ticket == null ? hitAt : ticket.Blow switch
        {
            BernBlow.Ignition => LaunchTime,
            BernBlow.Rumble => hitAt - GroundTravel,
            _ => hitAt
        };
        bool launched;
        Vector3 launch, destination;

        void Extinguish()
        {
            if (!omen) return;
            omen.enabled = comet.enabled = jet.enabled = helix.enabled = false;
            shadowBlade.enabled = fallingSword.enabled = false;
            witchLight.enabled = false;
            flight.Clear();
        }

        int Crest => spirit ? (int)ticket.Ally.Weapon() : ticket.Blow switch
        {
            BernBlow.ThinBlade => 0,
            BernBlow.Bash => 1,
            BernBlow.Plunge => 2,
            BernBlow.Flare => 3,
            _ => (int)Equipped
        };

        Vector3 Recipient
        {
            get
            {
                if (ticket.Blow == BernBlow.Restore) return chest.position + Vector3.up * .21f;
                var feet = stage.AdventurerHome;
                float height = ticket.Blow is BernBlow.Rumble or BernBlow.Cleave or BernBlow.Plunge ? .345f : .845f;
                return feet + Vector3.up * height + (ticket.FullyBlocked ? view.Model.transform.forward * -.33f : Vector3.zero);
            }
        }

        // 판정 시점에만 쓰는 시각 정보다. 목표로부터 오래된 대기 궤적을 빼지 않는다.
        bool tracing;
        Vector3 previousEdge, flightDirection;

        void TraceEdge()
        {
            if (touched || still || !ticket.Strike) return;
            var point = spirit ? spirit.Origin :
                ticket.Blow == BernBlow.ThinBlade && shadowBlade && shadowBlade.enabled ?
                shadowBlade.transform.TransformPoint(Vector3.up * 1.25f) : Tip.position;
            if (tracing && (point - previousEdge).sqrMagnitude > .00016f)
                flightDirection = point - previousEdge;
            previousEdge = point;
            tracing = true;
        }

        (BernBurst.Kind style, Vector3 axis) ImpactDirection(Vector3 target)
        {
            Vector3 from = spirit ? spirit.Rest : transform.position;
            Vector3 ahead = Vector3.ProjectOnPlane(target - from, Vector3.up).normalized;
            Vector3 blade = flightDirection.sqrMagnitude < .0001f ? view.Model.transform.right : flightDirection.normalized;
            return ticket.Blow switch
            {
                BernBlow.Cut or BernBlow.ReturnCut or BernBlow.ThinBlade => (BernBurst.Kind.Cut, blade),
                BernBlow.Charge or BernBlow.Bash => (BernBurst.Kind.Shield, ahead),
                BernBlow.Thrust or BernBlow.Spear => (BernBurst.Kind.Point, ahead),
                BernBlow.Cleave or BernBlow.Rumble or BernBlow.Plunge => (BernBurst.Kind.Stone, ahead),
                BernBlow.Ignition or BernBlow.Flare => (BernBurst.Kind.Fire, ahead),
                _ => (BernBurst.Kind.None, ahead)
            };
        }

        // ChaTierView가 피격을 통지하는 동안에만 실제 공격의 운동 방향을 넘긴다.
        // 다음 무기로 교체한 뒤에는 이전 칼날의 궤적을 사용하지 않는다.
        internal (BernBlow blow, Vector3 direction, bool summoned)? ContactNow
        {
            get
            {
                if (!touched || still || seconds != hitAt || ticket is not { Strike: true }) return null;
                return (ticket.Blow, ImpactDirection(Recipient).axis, spirit != null);
            }
        }

        void ContactLight(bool quiet)
        {
            if (!impactFlame || ticket.Blow is BernBlow.Wait or BernBlow.Aim) return;
            bool block = ticket.FullyBlocked;
            bool heal = ticket.Blow == BernBlow.Restore;
            if (heal && ticket.BossHpChange <= 0) return;
            bool slam = ticket.Blow is BernBlow.Cleave or BernBlow.Rumble or BernBlow.Plunge;
            bool burn = ticket.Blow is BernBlow.Ignition or BernBlow.Flare;
            var target = Recipient;
            var ground = target;
            ground.y = stage.GroundAt(ground) + .032f;
            float power = ticket.Blow switch
            {
                BernBlow.Cleave => 1.687f,
                BernBlow.Rumble => 1.24f,
                BernBlow.Ignition => 1.619f,
                BernBlow.Plunge => 1.262f,
                BernBlow.Charge or BernBlow.Spear => 1.293f,
                BernBlow.Restore => 1.36f,
                _ => spirit ? .832f : 1.047f
            };
            var (style, axis) = ImpactDirection(target);
            impactFlame.Strike(target, ground, Crest, power * (block ? .771f : 1),
                burn && !block ? 1 : block ? .64f : 0, slam, heal, quiet, block,
                spirit ? spirit.Rest : transform.position, spectator, style, axis, ticket.Blow == BernBlow.Plunge);
        }

        void PrepareMagic()
        {
            launched = tracing = false;
            flightDirection = Vector3.zero;
            Extinguish();
        }

        // 대검에서 갈라진 장검은 반대쪽에서 파고든다. 한가운데를 지나고 나서야 빛이 걷힌다.
        (Vector3 direction, Vector3 end) SecondEdge(Transform knight, Vector3 target)
        {
            var line = (knight.forward + Vector3.up * .139f).normalized;
            var side = (knight.right + Vector3.up * .489f).normalized;
            var normal = Vector3.Cross(line, side).normalized;
            float elapsed = seconds - hitAt;
            float time = Clamp(elapsed / (elapsed < 0 ? .225f : .201f), -1, 1);
            float curve = Sin(PI * .5f * time);
            float swing = -curve * 72;
            if (ticket.FullyBlocked && elapsed > 0) swing = 26 * Fade(0, .157f, elapsed);
            var direction = Quaternion.AngleAxis(swing, normal) * line;
            float radius = ticket.FullyBlocked ? 2.24f : 1.773f;
            Vector3 anchor = target - line * radius;
            float vanish = Fade(.054f, .329f, elapsed);
            anchor += Vector3.up * (.92f * curve * curve + .57f * vanish);
            anchor -= knight.forward * (1.25f * vanish);
            return (direction, anchor + direction * 2.25f);
        }

        // 충격파는 칼끝이 바닥을 찍은 자리에서 출발한다. 금은 파동이 지난 부분에만 남긴다.
        // 같은 타격에서는 공중 인장을 쓰지 않으므로 그 메시를 돌려 바닥에 눕힌다.
        void GroundWave(float front, int arm)
        {
            float age = seconds - WeaponMoment;
            float fade = 1 - Fade(.274f, .613f, age);
            Vector3 first = launch;
            first.y -= .034f;
            Vector3 last = destination;
            last.y = stage.GroundAt(last) + .044f;
            Vector3 road = last - first;
            if (fade <= 0 || road.sqrMagnitude < .005f)
            {
                omen.enabled = false;
                return;
            }
            float distance = road.magnitude;
            BernInk.Point(omen, (first + last) * .5f, distance * .5f + .9f);
            omen.transform.rotation = Quaternion.LookRotation(road, Vector3.up);
            BernInk.Write(omen, ink, age, .94f * fade, 2 + front, arm, distance);
        }

        void ShapeMagic(bool quiet)
        {
            if (!omen || !tended) return;
            if (quiet || still)
            {
                Extinguish();
                return;
            }
            var blow = ticket.Blow;
            bool heal = blow == BernBlow.Restore;
            bool aim = blow == BernBlow.Aim;
            bool fireball = blow == BernBlow.Ignition;
            bool brand = blow == BernBlow.Flare;
            bool splinter = blow == BernBlow.ThinBlade;
            bool breach = blow == BernBlow.Rumble;
            bool rain = blow == BernBlow.Plunge && !spirit;
            bool shot = fireball || heal || breach;
            bool upright = aim || heal || rain || fireball || brand || splinter;
            if (!upright && !shot) return;
            var unit = view.Model.transform;
            var target = Recipient;
            float dt = Time.deltaTime;
            float lead = heal ? .53f : breach ? GroundTravel : FireTravel;
            float f = InverseLerp(hitAt - lead, hitAt, seconds);
            // 혼불과 마법진은 같은 끝점을 따라가고 발사한 순간에만 월드 좌표를 고정한다.
            var touch = !fireball && spirit ? spirit.Origin : Tip.position;
            float hot = brand || fireball ? 1 : 0;
            float progress = Clamp01(seconds / hitAt);
            int arm = Crest;
            if (upright)
            {
                float gate = Span(.012f, hitAt * .47f, hitAt * .81f, hitAt + .139f, seconds);
                if (fireball) gate *= 1 - Fade(LaunchTime - .065f, LaunchTime + .062f, seconds);
                Vector3 origin = brand || rain ? target : splinter ? touch + Vector3.up * .31f : touch;
                if (rain) origin += Vector3.up * 2.36f;
                float width = rain ? 1.616f : aim ? .84f : splinter ? .644f : 1.047f;
                BernInk.Point(omen, origin, width);
                BernInk.Write(omen, ink, progress, gate * .77f, 0, arm, width * (.804f + progress * .222f), 0, hot);
            }
            if (rain || splinter)
            {
                var blade = rain ? fallingSword : shadowBlade;
                float alpha = Span(.031f, hitAt * .433f, hitAt + .065f, hitAt + .317f, seconds);
                float lift = InverseLerp(hitAt - .421f, hitAt, seconds);
                float reach = rain ? 1.46f : 1.73f;
                var axis = (Vector3.down + unit.forward * .174f).normalized;
                Vector3 tip = target + axis * (.27f - 3.079f * (1 - lift * lift));
                if (splinter) (axis, tip) = SecondEdge(unit, target);
                var start = tip - axis * reach * (rain ? 1.725f : 1.25f);
                var spin = Quaternion.AngleAxis(rain ? 24 + 71 * lift : 138, axis);
                var rotation = spin * Quaternion.FromToRotation(Vector3.up, axis);
                blade.transform.SetPositionAndRotation(start, rotation);
                blade.transform.localScale = Vector3.one * (reach / blade.transform.parent.lossyScale.y);
                blade.enabled = alpha > .005f;
                ink.Clear();
                ink.SetFloat(Manifest, alpha);
                ink.SetFloat(Heat, progress);
                blade.SetPropertyBlock(ink);
                flight.Stroke(dt, start, tip, .256f, alpha * (1 - Fade(hitAt, hitAt + .07f, seconds)), 0);
                float span = BernInk.Axis(helix, start, tip, 1.22f);
                BernInk.Write(helix, ink, pulseAge, alpha, progress, arm, span, 1);
            }
            if (!shot) return;
            if (!launched && seconds >= hitAt - lead)
            {
                launch = touch;
                if (breach)
                {
                    launch.y = stage.GroundAt(launch) + .078f;
                }
                destination = target;
                launched = true;
                ReleaseSound();
            }
            var velocity = launched ? destination - launch : target - touch;
            float s = heal ? f : f * (.52f + .48f * f);
            if (breach && launched) GroundWave(s, arm);
            Vector3 center = launched ? launch + velocity * s : touch;
            Vector3 right = Vector3.Cross(velocity.normalized, Vector3.up);
            // 바닥의 잔광을 따라가다 모험가의 발목에서만 솟는다.
            if (breach && launched) center.y = launch.y + velocity.y * s * s * s;
            var arc = breach ? Vector3.zero : Vector3.up * (heal ? 1.037f : .62f) + right * (heal ? .446f : .11f);
            center += arc * Sin(PI * s);
            float energy = Span(breach ? hitAt - lead : .07f, hitAt - lead * .52f, hitAt - .018f, hitAt + .094f, seconds);
            float radius = (heal ? .653f : breach ? .347f : .803f) * (.531f + .569f * progress);
            if (fireball)
            {
                float compress = Span(LaunchTime - .166f, LaunchTime - .047f, LaunchTime, LaunchTime + .086f, seconds);
                radius *= (1 - compress * .362f);
                energy *= .59f + .472f * Fade(LaunchTime - .109f, LaunchTime + .076f, seconds);
            }
            BernInk.Point(comet, center, radius);
            BernInk.Write(comet, ink, pulseAge, energy * (heal ? .828f : 1.331f), s, arm, 1, 0, hot);
            float spanTail = (heal ? 1.03f : breach ? 1.216f : 1.74f) * Span(0, .32f, .88f, 1, s);
            var tangent = velocity + arc * (PI * Cos(PI * s));
            if (breach) tangent.y *= s * s;
            Vector3 tail = center - tangent.normalized * Min(spanTail, (center - launch).magnitude);
            float core = BernInk.Axis(jet, tail, center, breach ? .28f : .395f);
            float plasma = energy * Clamp01(spanTail * 4) * (breach ? .48f : 1);
            BernInk.Write(jet, ink, pulseAge, plasma, s, arm, core, 1, hot);
            float twist = BernInk.Axis(helix, tail, center, .891f);
            BernInk.Write(helix, ink, pulseAge, plasma, s, arm, twist, 1, hot);
            witchLight.transform.position = center;
            witchLight.enabled = energy > .08f;
            witchLight.intensity = energy * (breach ? 2.24f : 3.86f);
            witchLight.color = fireball ? new Color(1, .206f, .034f) : new Color(.135f, .532f, 1);
        }
    }
}
