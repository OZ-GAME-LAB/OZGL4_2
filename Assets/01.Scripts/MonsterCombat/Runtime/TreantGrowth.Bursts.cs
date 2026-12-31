using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;
using static OZGL4.Monsters.TreantRole;

namespace OZGL4.Monsters
{
    public sealed partial class TreantGrowth
    {
        public AudioClip rollSound, sinkSound, riseSound, jumpSound, footSound, heavyFall;
        public ParticleSystem splinters, motes, ripple;
        // 같은 숲의 횃불 두 겹과 기존 빛점 재질을 쓴다. 파티클은 해당 프리팹에만 둔다.
        public ParticleSystem flame, fireCore, fireflies;
        public Transform coal;
        ParticleSystem.Particle[] lights;
        float flightClock;
        BossMoveArt forest;
        int marks;

        // 성장 메시에서 떼어 둔 조각이다. 맞은 프레임의 손가락 또는 팔 위치에서 시작한다.
        // 아래로 떨어질 때만 지면에 한 번 부딪힌 뒤 작아진다. 전투 판정이나 난수에는 관여하지 않는다.
        struct Splint
        {
            public Vector3 at, velocity, size, axis;
            public Quaternion turn;
            public float spin, age, duration, floor;
            public int section;
        }

        Splint[] chips;
        int cursor, chipCount, crackIndex;
        MaterialPropertyBlock chipLayer;
        Transform[] fractureRig, rootLeftRig, rootRightRig;
        Material grainMaterial;

        void PrepareSplinters()
        {
            cursor = chipCount = crackIndex = 0;
            if (!soles || !soles.splinters || soles.scales is not { Length: > 0 } ||
                soles.splinters.subMeshCount != soles.scales.Length) return;
            chips ??= new Splint[14];
            if (Vines)
            {
                rootLeftRig = leftRoots.bones;
                rootRightRig = rightRoots.bones;
            }
            else fractureRig = bark.bones;
            grainMaterial = role == Sap ? leaves.sharedMaterial : body.sharedMaterial;
            chipLayer ??= new MaterialPropertyBlock();
            chipLayer.SetFloat(shootId, .788f);
            chipLayer.SetFloat(grainId, role == Ward ? .795f : role == Husk ? .907f : 0);
            chipLayer.SetVector(lightId, role switch
            {
                Sap => new Vector4(.736f, .426f, .075f, .278f),
                Edge => new Vector4(.759f, .153f, .011f, .592f),
                Knuckle => new Vector4(.49f, .116f, .009f, .625f),
                Husk => new Vector4(.142f, .222f, .075f, .673f),
                Ward => new Vector4(.129f, .182f, .071f, .625f),
                _ => new Vector4(.084f, .123f, .069f, .625f)
            });
            if (role == Sap) chipLayer.SetFloat(breezeId, 0);
        }

        void Splinter(bool broken)
        {
            if (shown < .064f || !soles || !soles.splinters || chips == null || Hidden || !grainMaterial) return;
            struckAt = Time.time;
            bool root = Vines;
            bool flower = role == Sap;
            float power = broken ? 1 : .689f;
            int n = broken ? Min(10, soles.scales.Length) : flower ? 2 : 3;
            float speed = flower ? .617f : root ? .921f : role switch
            {
                Ward => 1.075f, Husk => 1.023f, Edge => 1.251f, _ => 1.128f
            };
            // 둘째 턴에는 손날이 선 쪽만 자란다. 반대 손은 세 번째 턴부터 함께 부서진다.
            bool blade = role == Edge && shown < .714f && soles.scales.Length == 10;
            if (blade) n = Min(5, n);
            var facing = ProjectOnPlane(battleLens.transform.position - transform.position, up).normalized;
            int first = crackIndex * 3;
            crackIndex++;
            for (int i = 0; i < n; i++)
            {
                int idx = blade ? 2 * ((first + i) % 5) : (first + i) % soles.scales.Length;
                ref readonly var piece = ref soles.scales[idx];
                var rig = root ? (piece.left ? rootLeftRig : rootRightRig) : fractureRig;
                if (rig == null || (uint)piece.joint >= rig.Length || !rig[piece.joint]) continue;
                var joint = rig[piece.joint];
                float fraction = root ? (piece.left ? leftRoots : rightRoots).GetBlendShapeWeight(0) / 100 : shown;
                float split = root ? .4827f : .5f;
                var centre = fraction <= split ? Vector3.Lerp(piece.seed, piece.half, fraction / split) :
                    Vector3.Lerp(piece.half, piece.full, (fraction - split) / (1 - split));
                var position = joint.TransformPoint(centre);
                float soilHeight = stage.GroundAt(position) + .036f;
                if (position.y < soilHeight) continue;
                // 피격 시야 쪽으로 조금 벌린다. 가까운 동료의 몸을 가리지 않도록 수평 속도에 한도를 둔다.
                var normal = joint.rotation * piece.normal;
                if (flower) normal = Vector3.Slerp(normal, facing, .274f).normalized;
                float phase = idx * 2.39996f + crackIndex * .631f;
                var radial = ProjectOnPlane(position - transform.position, up).normalized;
                var outwards = (normal * .72f + facing * .47f + Cross(facing, up) * (.73f * Sin(phase)) + radial * .217f).normalized;
                float scatter = .531f + .469f * Cos(phase);
                float kick = (.698f + scatter * .967f) * speed * (flower ? .624f : 1);
                float spread = power * (1.066f + .797f * (.5f + .5f * Sin(phase - .697f)));
                float size = (broken ? .99f : .696f) * Mathf.Lerp(.648f, 1f, shown);
                if (flower) size *= 1.227f;
                ref var chip = ref chips[cursor];
                cursor = (cursor + 1) % chips.Length;
                chipCount = Min(chips.Length, chipCount + 1);
                chip = new Splint
                {
                    at = position, size = joint.lossyScale * size, turn = joint.rotation,
                    velocity = ClampMagnitude(ProjectOnPlane(outwards, up) * (speed * spread), 2.25f) + up * kick,
                    axis = (outwards + .86f * Cross(up, outwards) + up * Sin(phase + .52f)).normalized,
                    spin = (flower ? 268 + 479 * scatter : 367 + 371 * scatter) * (idx % 2 == 0 ? 1 : -1),
                    duration = (flower ? 1.023f : broken ? .764f : .643f) + .123f * scatter,
                    section = idx, floor = soilHeight
                };
            }
        }

        void ShowSplinters()
        {
            if (chipCount == 0) return;
            if (Hidden || !grainMaterial || !soles || !soles.splinters)
            {
                chipCount = 0;
                return;
            }
            var draw = new RenderParams(grainMaterial)
            {
                camera = battleLens, matProps = chipLayer, receiveShadows = true,
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On, lightProbeUsage = body.lightProbeUsage
            };
            float gravity = role == Sap ? 6.58f : 17.6f;
            float elapsed = Min(.111f, Time.deltaTime);
            int alive = 0;
            for (int i = 0; i < chipCount; i++)
            {
                ref var chip = ref chips[(cursor + chips.Length - 1 - i) % chips.Length];
                if (chip.age >= chip.duration) continue;
                alive++;
                float t = chip.age;
                var pos = chip.at + chip.velocity * t - up * (.5f * gravity * t * t);
                float spinTime = t;
                if (pos.y < chip.floor)
                {
                    float y = chip.velocity.y;
                    float impactSpeed = Sqrt(y * y + 2 * gravity * (chip.at.y - chip.floor));
                    float land = (y + impactSpeed) / gravity;
                    float after = t - land;
                    float bounceTime = Min(after, .34f * impactSpeed / gravity);
                    pos = chip.at + chip.velocity * (land + .296f * bounceTime);
                    pos.y = chip.floor + Max(0, (.17f * impactSpeed - gravity * .5f * bounceTime) * bounceTime);
                    spinTime = land + .34f * bounceTime;
                }
                if (role == Sap)
                {
                    // 꽃잎은 떨어지면서 공기를 타고 한 번 휘어진다.
                    float sway = Sin(PI * t / chip.duration);
                    float seed = chip.section * 2.39996f;
                    pos += battleLens.transform.right * (.133f * sway * Sin(8.63f * t + seed));
                    pos.y += .063f * sway * (.5f + .5f * Sin(11 * t + seed));
                }
                float fade = 1 - Ease(.643f, 1, t / chip.duration);
                var rotation = Quaternion.AngleAxis(chip.spin * spinTime, chip.axis) * chip.turn;
                Graphics.RenderMesh(draw, soles.splinters, chip.section, Matrix4x4.TRS(pos, rotation, chip.size * fade));
                chip.age += elapsed;
            }
            if (alive == 0) chipCount = 0;
        }


        void BeginPass()
        {
            marks = 0;
            forest ??= BossMoveArt.Load();
        }

        // 각 소리는 한 번만 넘긴다. 빠른 전투에서도 접촉음 직전에 출발음이 두 겹으로 몰리지 않게 한다.
        void PassBeat(float time)
        {
            if (quiet || !stage.CombatAudio || stage.CombatAudio.HasModal) return;
            bool fast = FastAction;
            bool at(float point, int bit)
            {
                if (time < point || (marks & bit) != 0) return false;
                marks |= bit;
                return true;
            }
            switch (route)
            {
                case TreantTravel.Wheel:
                    if (at(.02f, 1))
                    {
                        Accent(rollSound, Ram ? .69f : .59f);
                        DisturbSoil(home, Ram ? .81f : .698f);
                    }
                    if (at(retreat + .027f, 2))
                    {
                        if (!fast) Accent(rollSound, .446f);
                        DisturbSoil(away, .718f);
                    }
                    if (at(inbound * .90f, 4)) DisturbSoil(away, Ram ? .838f : .722f);
                    if (at(retreat + outbound - .028f, 8))
                    {
                        DisturbSoil(home, Ram ? .875f : .792f);
                        Accent(footSound, fast ? .271f : Ram ? .327f : .283f);
                    }
                    return;
                case TreantTravel.Tunnel:
                    if (at(.055f, 1)) Accent(sinkSound, fast ? .46f : .61f);
                    if (at(retreat + .041f, 2)) Accent(riseSound, fast ? .31f : .654f);
                    if (at(inbound * .59f, 4)) DisturbSoil(away, .488f);
                    if (at(retreat + outbound * .53f, 8)) DisturbSoil(home, .422f);
                    break;
                case TreantTravel.Leap:
                    if (at(.036f, 1)) Accent(jumpSound, .447f);
                    if (at(inbound * .323f, 2)) DisturbSoil(home, .54f);
                    if (at(retreat + .013f, 4) && !fast) Accent(jumpSound, .333f);
                    if (at(length - .048f, 8)) DisturbSoil(home, .64f);
                    break;
            }
            if (at(length - .049f, 16) && !fast)
                Accent(footSound, route == TreantTravel.Leap || Ram ? .199f : .128f);
        }

        // 에셋의 카메라, 빛, 소리나 전체 프리팹은 생성하지 않는다. 필요한 방출기만 각 개체에서 재사용한다.
        sealed class Burst
        {
            internal ParticleSystem template;
            internal ParticleSystem particles;
            internal bool active;
        }
        readonly List<Burst> pool = new(7);
        bool Hidden => quiet || !stage || !battleLens || stage.CombatAudio && stage.CombatAudio.HasModal;
        void Puff(ParticleSystem source, Vector3 at, Quaternion rotation, float width, Color tint, int count)
        {
            if (!source || Hidden) return;
            Burst burst = null;
            foreach (var p in pool)
                if (!p.active && p.template == source && p.particles) { burst = p; break; }
            if (burst == null)
            {
                if (pool.Count >= 14) return;
                burst = new Burst { template = source, particles = Instantiate(source, stage.transform) };
                pool.Add(burst);
            }
            var dust = burst.particles;
            dust.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            dust.transform.SetPositionAndRotation(at, rotation);
            dust.transform.localScale = one * width;
            dust.gameObject.layer = stage.gameObject.layer;
            dust.useAutoRandomSeed = false;
            dust.randomSeed = (uint)(9251 + 61 * count + Slot * 39 + seenRound * 19);
            var main = dust.main;
            main.loop = main.playOnAwake = false;
            main.startDelay = 0;
            main.startColor = tint;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.stopAction = ParticleSystemStopAction.None;
            var emission = dust.emission;
            emission.enabled = false;
            dust.gameObject.SetActive(true);
            dust.Play(false);
            dust.Emit(count);
            burst.active = true;
        }

        static readonly Quaternion Sky = Quaternion.FromToRotation(Vector3.forward, up);
        static readonly Color Sand = new(.61f, .513f, .38f, .435f);
        static readonly Color Sapwood = new(1, .723f, .319f, .727f);

        void DisturbSoil(Vector3 at, float scale)
        {
            if (Hidden) return;
            forest ??= BossMoveArt.Load();
            if (!forest) return;
            at.y = stage.GroundAt(at) + .053f;
            Puff(forest.grit, at, Sky, scale, Sand, 11);
            if (scale > .456f) Puff(forest.pebbles, at, Sky, scale * .854f, new Color(.676f, .571f, .393f, .835f), 8);
        }

        void CoverBurst(Vector3 point)
        {
            if (Hidden) return;
            Puff(splinters, point, Sky, .515f, new Color(.837f, .678f, .439f, .428f), 5);
            Puff(motes, point, Sky, .41f, Sapwood, 8);
        }

        void StrikeBurst(bool heal, bool big)
        {
            if (Hidden) return;
            var at = target - direction * .188f;
            var floor = at;
            floor.y = stage.GroundAt(floor) + .07f;
            if (heal || role == Sap)
            {
                Puff(motes, at, Sky, heal ? .76f : .448f, new Color(.902f, .963f, .381f, .88f), heal ? 15 : 7);
                return;
            }
            if (Vines)
            {
                // 발 구르기의 둥근 파동과 달리, 뿌리는 땅이 갈라진 한 점에서 위로 튄다.
                DisturbSoil(floor, big ? .611f : .487f);
                if (!move.FullyBlocked)
                    Puff(splinters, floor + Vector3.up * .204f, Sky, big ? .697f : .513f,
                        new Color(.736f, .599f, .322f, .644f), big ? 9 : 5);
            }
            else if (Footfall)
            {
                DisturbSoil(floor, .938f);
                Puff(ripple, floor, Quaternion.identity, 1.103f, new Color(.944f, .803f, .553f, .613f), 1);
            }
            else if (Sweeping)
            {
                Puff(motes, at, Sky, .549f, new Color(1, .332f, .069f, .788f), move.FullyBlocked ? 7 : 11);
            }
            else if (big && (role == Edge || Ram || role == Knuckle))
            {
                const float radius = .783f;
                DisturbSoil(floor, radius);
                Puff(ripple, floor, Quaternion.identity, radius, new Color(.863f, .742f, .459f, .48f), 1);
            }
            if (move.FullyBlocked)
            {
                if (move.Fracture > 0) CoverBurst(at);
                return;
            }
            if (role is Root or Hook)
                Puff(motes, at, Sky, big ? .65f : .511f, Sapwood, big ? 14 : 8);
            else if (!Footfall)
            {
                float size = big ? .791f : role == Ward ? .477f : .564f;
                Puff(splinters, at, Sky, size, new Color(.893f, .742f, .513f, .477f), big ? 7 : 5);
            }
        }

        bool showingRoots, stepped, lifted;
        Vector3 footprint;
        float pressedAt = -10, pressure;

        void StepDust(float time)
        {
            if (stepped || Hidden || route != TreantTravel.Default ||
                !(Raising || Vines || Footfall || role == Sap && !Mending)) return;

            float clearance = Footfall ? rightLift : leftLift;
            // 3배속에서 공중 자세를 건너뛰면 타격 직전의 실제 발바닥 높이로 다시 확인한다.
            if (!float.IsFinite(clearance) || clearance > .057f ||
                !lifted && time < windTime * length - .031f || time < swing * .296f) return;
            // 척추가 먼저 내려가는 뿌리 찍기는 앞발과 손끝의 먼지를 구분한다.
            stepped = true;
            var foot = Footfall ? rightFoot : leftFoot;
            PrintSand(foot, Footfall ? .72f : Raising ? .485f : role == Sap ? .398f : .38f);
        }

        void PrintSand(Transform foot, float strength)
        {
            if (Hidden || !foot || !TryGetComponent<MonsterSpeedProfile>(out var profile) || !profile.treantVfx) return;
            soil ??= new TreantGround(stage.transform, profile.treantVfx);
            // 뿌리처럼 넓은 발바닥의 바깥 가장자리에 닿은 모래만 퍼진다.
            var near = Vector3.ProjectOnPlane(-battleLens.transform.forward, up).normalized;
            var outside = Vector3.ProjectOnPlane(foot.position - transform.position, up).normalized;
            float span = role switch
            {
                Root or Hook => .197f, Sap => .208f, Ward or Husk => .317f, _ => .238f
            };
            footprint = foot.position + near * span + outside * (span * .36f);
            footprint.y = stage.GroundAt(footprint);
            pressure = strength * (Vines || role == Sap ? .83f : .92f);
            pressedAt = Time.time;
            DisturbSoil(footprint, pressure * 1.058f);
        }

        void TraceSoil(float t)
        {
            if (Hidden || t > (quake ? 1.86f : RootReturnEnd + .48f)) return;
            if (soil == null && TryGetComponent<MonsterSpeedProfile>(out var p) && p.treantVfx)
                soil = new TreantGround(stage.transform, p.treantVfx);
            showingRoots = soil != null;
            if (quake)
            {
                if (soil != null) soil.Stamp(battleLens, origin, target, t);
                else wood.ShockFront(origin, target, t);
            }
            else soil?.RootStrike(battleLens, leftHole, rightHole, target, t, piercing,
                (t - RootReturn) / (RootReturnEnd - RootReturn));
        }

        Transform[] adornment;
        float[] flameSize;

        // 몸의 갈라진 결은 어깨를 따르고 그 위에서 타는 불은 위쪽으로 피어오른다.
        void FindAdornments()
        {
            if (adornment != null || !body || role is not (Knuckle or Ward or Edge or Husk)) return;
            var list = new List<Transform>(4);
            foreach (var fx in GetComponentsInChildren<ParticleSystem>(true))
                if (fx.name.StartsWith("Cleft ", System.StringComparison.Ordinal) ||
                    fx.name.StartsWith("Canopy ", System.StringComparison.Ordinal))
                    list.Add(fx.transform);
            adornment = list.ToArray();
            if (role is not (Knuckle or Edge)) return;
            flameSize = new float[adornment.Length];
            for (int i = 0; i < adornment.Length; ++i)
                flameSize[i] = adornment[i].localScale.x;
        }

        void ShowAdornments(bool visible)
        {
            if (adornment == null) return;
            for (int i = 0; i < adornment.Length; ++i)
            {
                var part = adornment[i];
                if (!part) continue;
                if (part.gameObject.activeSelf != visible) part.gameObject.SetActive(visible);
                if (!visible || role is not (Knuckle or Edge)) continue;
                part.rotation = Quaternion.identity;
                part.localScale = one * (flameSize[i] * (1 + .164f * shown));
            }
        }

        void HideHabitat()
        {
            ShowAdornments(false);
            if (leftRoots) leftRoots.enabled = false;
            if (rightRoots) rightRoots.enabled = false;
            if (fireflies && fireflies.particleCount > 0) fireflies.Clear(false);
            if (flame && flame.gameObject.activeSelf) flame.gameObject.SetActive(false);
            if (fireCore && fireCore.gameObject.activeSelf) fireCore.gameObject.SetActive(false);
        }

        void TickHabitat(bool visible)
        {
            if (role == Edge && coal && flame && fireCore)
            {
                if (flame.gameObject.activeSelf != visible)
                {
                    flame.gameObject.SetActive(visible);
                    fireCore.gameObject.SetActive(visible);
                }
                if (!visible) return;
                // 화염의 밑동만 팔에 붙인다. 이동 중에도 불꽃은 위를 향한다.
                var place = coal.position;
                flame.transform.SetPositionAndRotation(place, Quaternion.identity);
                fireCore.transform.SetPositionAndRotation(place, Quaternion.identity);
                float s = .647f + .202f * shown;
                flame.transform.localScale = fireCore.transform.localScale = one * s;
                return;
            }
            if (role != Sap || !fireflies) return;
            if (!visible)
            {
                fireflies.Clear(false);
                return;
            }
            lights ??= new ParticleSystem.Particle[6];
            flightClock += Min(Time.deltaTime, Time.unscaledDeltaTime * 1.33f);
            var side = battleLens.transform.right;
            var face = battleLens.transform.forward;
            var center = Vector3.Lerp(pelvis.position, Crown, .57f) - face * .184f;
            // 꽃이 맺히기 시작하면 반딧불 두 마리는 양손을 따라간다. 나머지 한 마리는 몸통에 둔다.
            float ascent = Ease(.36f, .986f, shown);
            float opening = ascent * (desired > starting && desired > .95f ? Ease(.275f, .938f, change) : 1);
            for (int i = 0; i < 3; i++)
            {
                float seed = i * 2.398f + .314f * Slot;
                float t = flightClock * (.759f + i * .123f) + seed;
                float radius = .668f + .228f * Sin(t * 1.718f + seed) + .146f * shown;
                float x = radius * Cos(t) + .123f * Sin(3.74f * t);
                float y = .336f * Sin(1.531f * t + seed) + .097f * Sin(4.637f * t) + i * .071f;
                float z = .49f * Sin(t) - .21f;
                var position = center + side * x + up * y + face * z;
                float shine = .062f + .938f * Pow(.5f + .5f * Cos(2.65f * t + seed), 1.87f);
                if (i < 2 && opening > 0)
                {
                    var palm = i == 0 ? leftPalm : rightPalm;
                    float away = Dot(palm.position - center, side) < 0 ? -1 : 1;
                    var twig = palm.position + side * (.278f * away + x * .327f) +
                        up * (.053f + .697f * y) + face * (.289f * z - .182f);
                    position = Vector3.Lerp(position, twig, opening);
                    shine = Mathf.Lerp(shine, .213f + .787f * shine, opening);
                }
                float size = .766f + shine * .257f + shown * .14f;
                for (int j = 0; j < 2; j++)
                {
                    ref var light = ref lights[i * 2 + j];
                    light.position = position;
                    light.startLifetime = light.remainingLifetime = 1;
                    light.startSize = (j == 0 ? .192f : .048f) * size;
                    light.startColor = j == 0 ? new Color(.704f, 1, .16f, .313f * shine)
                        : new Color(.944f, 1, .53f, shine);
                }
            }
            fireflies.SetParticles(lights, lights.Length);
        }

        void TickBursts()
        {
            // 반동사는 공격 전에 정해진다. 불은 주먹이 실제로 깨져 성장이 풀릴 때 꺼진다.
            bool visible = !Hidden && !stage.PlayingEntrances && body.enabled &&
                (!unit.IsDead || HoldingImpact && desired > .01f);
            if (role is Sap or Edge) TickHabitat(visible);
            if (adornment != null) ShowAdornments(visible);
            if (showingRoots && soil != null && (Hidden || SoilPhase < 0 ||
                SoilPhase >= (quake ? 1.86f : RootReturnEnd + .48f)))
            {
                showingRoots = false;
                soil.Clear();
            }
            if (pressedAt > -10 && soil != null)
            {
                float since = Hidden ? 1 : Time.time - pressedAt;
                soil.Footprint(battleLens, footprint, since, pressure, 4877 + 31 * Slot, showingRoots);
                if (since >= .384f) pressedAt = -10;
            }
            foreach (var burst in pool)
            {
                if (!burst.active || !burst.particles) continue;
                if (!Hidden && burst.particles.particleCount > 0) continue;
                burst.particles.gameObject.SetActive(false);
                burst.active = false;
            }
        }

        void ClearBursts()
        {
            foreach (var burst in pool)
                if (burst.particles) Destroy(burst.particles.gameObject);
            pool.Clear();
            chipCount = 0;
            pressedAt = -10;
            showingRoots = false;
        }
    }
}
