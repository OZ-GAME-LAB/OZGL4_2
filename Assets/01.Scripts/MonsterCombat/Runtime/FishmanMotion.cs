using UnityEngine;
using Move = OZGL4.Monsters.EncounterSet.Move;
using Key = MonsterActionKey;
using Take = OZGL4.Monsters.FishmanArt.Take;

namespace OZGL4.Monsters
{
    // 몬스터 본체와 타깃 콜라이더는 고정한다. 전투에서 이미 확정한 행동만 시각화한다.
    [DefaultExecutionOrder(80)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MonsterAppearance))]
    public sealed class FishmanMotion : MonoBehaviour
    {
        [SerializeField] FishmanArt art;
        [SerializeField] Transform projectile, chest, tip;
        [Tooltip("돌진할 때 몸이나 방패가 닿는 거리를 모델 기준으로 조절합니다.")]
        [SerializeField, Range(-.6f, .6f)] float approach;
        [SerializeField, Range(-1f, 2f)] float gearExposure;
        [Header("멀록 자세 보정")]
        [SerializeField, Range(.6f, 1.5f)] float breathRate = 1;
        [SerializeField, Range(0, 1f)] float poseWeight = 1;
        [SerializeField, Range(0, 1.5f)] float stanceDepth = 1;
        [SerializeField, Range(-.16f, .16f)] float gripHeight;
        [SerializeField, Range(.72f, 1.22f)] float cupWidth = 1;
        [SerializeField, Range(.5f, 1.5f)] float impactWeight = 1;
        Move style;
        readonly FishmanEffects effects = new();
        MonsterAppearance view;
        ChaTierView stage;
        FishmanPattern pattern;
        int slot;
        Transform recipient;
        System.Action contact;
        Take take;
        float elapsed, last, ready, inhale;
        float queuedAt = -1, liftFrame;
        Vector3 adjustment, source, playerHome;
        Quaternion facing;
        float scale, turn, guardedStart;
        bool guard;
        Collider body;
        AdventurerGuard shield;
        ClockworkActor clockwork;
        bool waiting, first, paired, linked;
        FishmanStance stance;
        FishmanHands hands;
        float breathStart, held, releaseHold, letGo;
        float Breath => (Time.time - breathStart) * breathRate * 3.34f;
        Renderer droplet;
        MonsterUnit unit;
        int heldHp;
        bool draining;
        Vector3 heldCenter;
        float splashTime = -1;
        Transform castPoint;
        Vector3 carryDirection;
        Vector3 load;
        float lean, spread;
        bool projectileReleased;
        Vector3 flightStart, flightAxis, launchSize;
        Quaternion launchRotation;
        float watch;

        // 가시를 세운 상태가 끝까지 웅크린 공격 준비처럼 보이지 않도록 착지 자세를 유지한다.
        static float GuardWeight(float progress) => .39f * Mathf.SmoothStep(0, 1, progress);

        internal bool Place(SkinnedMeshRenderer[] skins, Mesh mesh, Vector3? offset, float idle, MonsterFooting.ActionIK feet)
        {
            if (!stage || stance == null || !isActiveAndEnabled) return false;
            bool active = Playing && offset.HasValue;
            var pressure = active ? load : Vector3.zero;
            float tilt = active ? lean : 0;
            float posture = idle * poseWeight;
            float support = posture;
            if (art.prepareFrame > 0)
            {
                if (active) support = Mathf.Max(support, poseWeight * releaseHold);
                else if (offset.HasValue) support = poseWeight;
                else if (view.Reacting && !view.Dying)
                    support = Mathf.Max(support, poseWeight * (ready > 0 ? HoldWeight : letGo));
            }
            if (hands != null && !view.IsGroggy && support > 0)
                SetWeight(ref pressure, ref tilt, support * stanceDepth);
            bool grounded = stance.Place(skins, mesh, offset.GetValueOrDefault(), idle, feet, pressure, tilt,
                active && projectileReleased ? projectile : null);
            if (grounded && hands != null && !view.IsGroggy && posture > 0 &&
                !(castPoint && !active && offset.HasValue))
                hands.Guard(style, view.Facing, castPoint ? castPoint : tip, Breath, posture, gripHeight);
            return grounded;
        }

        // 팔을 움직이기 전에 두 발 사이로 무게를 옮긴다. 발 높이는 기존 접지 처리에서 유지한다.
        void SetWeight(ref Vector3 pressure, ref float tilt, float weight)
        {
            float phase = Breath;
            float inhale = Mathf.Sin(phase);
            float sway = Mathf.Sin(phase * .5f - .3f);
            (float down, float advance, float bow) = style switch
            {
                Move.Taunt => (.075f, .057f, 8f),
                Move.Double => (.085f, .05f, 10f),
                Move.Stone => (.059f, -.045f, -6f),
                Move.Spike => (.049f, .018f, 3f),
                Move.Drain => (.044f, -.047f, -4f),
                Move.Spear => (.067f, -.042f, -5f),
                Move.Heal6 => (.034f, -.024f, -10f),
                _ => (.055f, .037f, 4f)
            };
            pressure += new Vector3(.037f * sway, -.025f * inhale - down,
                advance + .025f * Mathf.Sin(phase - .46f)) * weight;
            tilt += (bow + 3.5f * inhale) * weight;
        }

        internal bool Playing => take != null;
        internal Vector3? StationaryCrown { get; private set; }
        // 이 프레임에 전용 최종 자세가 대기 자세를 완전히 대체하는 경우에만 중간 접지를 생략한다.
        internal bool SamplesPose => stage && !stage.PlayingEntrances && isActiveAndEnabled &&
            (Playing || ready >= 1f && pattern != null && (art.guardFrame > 0 || art.prepareFrame > 0));
        internal bool Waiting => waiting;
        internal bool PairPending => paired && first;
        internal bool CanPair => art.alternate != null && art.alternate.clip && art.alternate.second >= 0;

        internal void Bind(ChaTierView owner, FishmanPattern plan, int index)
        {
            stage = owner;
            pattern = plan;
            slot = index;
            view = GetComponent<MonsterAppearance>();
            scale = Mathf.Abs(view.Facing.lossyScale.y);
            source = transform.position;
            source.y = owner.GroundAt(source);
            unit = GetComponent<MonsterUnit>();
            var hitBox = unit.VisualRoot;
            StationaryCrown = null;
            if (hitBox)
            {
                hitBox.position = source;
                // 장비와 돌진 자세에 영향을 받지 않는 편성 자리의 피격 영역을 사용한다.
                if (hitBox.TryGetComponent<BoxCollider>(out var box))
                    StationaryCrown = hitBox.TransformPoint(box.center + Vector3.up * (box.size.y * .5f));
            }
            playerHome = owner.player ? owner.player.position : Vector3.zero;
            body = owner.player ? owner.player.GetComponentInChildren<Collider>(true) : null;
            facing = view.Facing.rotation;
            stance = new FishmanStance(owner, view, index);
            stance.ExposeGear(view.Model.transform, gearExposure);
            if (art.guardFrame > 0) stance.BindGuard(view.Model.transform);
            // 편성에 지정한 고유 기술을 기준으로 기본 자세를 정한다. 회차와 순서에는 의존하지 않는다.
            var member = unit.FormationSlot;
            style = member == null ? Move.Hit : System.Array.Find(member.Cycle, move => move != Move.Hit);
            hands = FishmanHands.Bind(view.Model, groundGear: true);
            breathStart = Time.time - index * .43f;
            // 물방울은 손 장비와 달리 모델 아래에서 독립적으로 날아가는 시전 소품이다.
            if (projectile && art.prepareFrame > 0)
            {
                if (projectile.parent == view.Model.transform)
                    droplet = projectile.GetComponentInChildren<MeshRenderer>(true);
                else
                {
                    castPoint = projectile.Find("CastPoint");
                    if (castPoint)
                    {
                        carryDirection = (facing * new Vector3(.20f, .51f, 1f)).normalized;
                        // 머리 위 투창 공간은 고정 기준에 한 번만 반영한다.
                        StationaryCrown += Vector3.up * (.095f * scale);
                    }
                }
            }
        }

        internal void Clear()
        {
            StationaryCrown = null;
            contact = null;
            take = null;
            stage = null;
            pattern = null;
            waiting = paired = first = linked = false;
            ready = inhale = guardedStart = 0;
            queuedAt = -1;
            spread = 0;
            stance?.ResetDisplay();
            stance = null;
            hands = null;
            held = releaseHold = letGo = watch = 0;
            projectileReleased = false;
            if (droplet) droplet.enabled = true;
            heldHp = 0;
            splashTime = -1;
            unit = null;
            droplet = null;
            castPoint = null;
        }

        void OnDisable() => Clear();

        Vector3 Local(Vector3 target) => Quaternion.Inverse(facing) * (target - source) / scale;
        Matrix4x4 Space => Matrix4x4.TRS(source, facing, Vector3.one * scale);

        // 두 번째 작살은 같은 돌진 클립 안에서 이어진다. 첫 타와 사이의 돌은 각자 별도의 확정 결과다.
        internal void Begin(Key action, MonsterUnit ally, bool twice, bool guarded, System.Action hit)
        {
            draining = action == Key.ManaBurn;
            heldHp = 0;
            contact = hit;
            guard = guarded;
            shield = guard && stage.player ? stage.player.GetComponent<AdventurerGuard>() : null;
            clockwork = guard && stage.player ? stage.player.GetComponent<ClockworkActor>() : null;
            waiting = true;
            if (PairPending)
            {
                linked = true;
                return;
            }

            recipient = ally ? ally.transform : null;
            Vector3 delta = Local(recipient ? recipient.position : stage.player.position);
            float distance = new Vector2(delta.x, delta.z).magnitude;
            take = art.attack;
            if (action == Key.Heal && recipient)
                take = delta.x < 0 ? art.reverse : art.special;
            else if (action == Key.Taunt || action == Key.ManaBurn)
                take = art.special;
            else if (twice || (!CanPair && art.alternate?.clip &&
                     distance > .5f * (art.attack.distance + art.alternate.distance)))
                take = art.alternate;

            if (take == null || !take.clip || !view.AddPresentationClip(take.clip))
            {
                waiting = false;
                take = null;
                contact = null;
                return;
            }
            paired = twice;
            first = linked = false;
            adjustment = Vector3.zero;
            turn = 0;
            if (recipient)
            {
                delta.y = (stage.GroundAt(recipient.position) - source.y) / scale;
                adjustment = delta - take.target;
                turn = Vector3.SignedAngle(take.target, Vector3.ProjectOnPlane(delta, Vector3.up), Vector3.up);
            }
            guardedStart = art.guardFrame > 0 && take != art.special ? ready : 0;
            // 앞 개체가 공격하는 동안 예고 자세만 완성한다. 기존 적중 시계는 대기열 진입 값을 쓴다.
            liftFrame = castPoint && queuedAt >= 0 ? art.prepareFrame * Mathf.SmoothStep(0, 1, ready) : 0;
            float clock = queuedAt >= 0 ? queuedAt : ready;
            queuedAt = -1;
            elapsed = art.prepareFrame > 0 ? Mathf.SmoothStep(0, 1, clock) * art.prepareFrame : 0;
            held = castPoint && ready > 0 ? 1f : HoldWeight;
            last = -1;
            ready = 0;
        }

        // 실제 피격 이펙트의 기준점. 막기가 예약된 경우 현재 들고 있는 방패를 따라간다.
        Vector3 Aim()
        {
            if (guard && shield && shield.isActiveAndEnabled) return shield.Surface;
            if (guard && clockwork && clockwork.isActiveAndEnabled) return clockwork.ShieldPoint;
            var center = stage.player.position;
            var direction = Vector3.ProjectOnPlane(source - center, Vector3.up).normalized;
            float height = body && body.bounds.size.y > 0 ? body.bounds.size.y * .55f : .99f;
            return center + Vector3.up * height + direction * (guard ? .57f : .18f);
        }

        // 손과 창을 따로 떼지 않고 상체 전체를 기울여 창끝을 맞춘다.
        void AimSpear(float at)
        {
            float gap = Mathf.Abs(at - take.contact);
            if (take.second >= 0) gap = Mathf.Min(gap, Mathf.Abs(at - take.second));
            if (gap >= 14) return;
            float weight = Mathf.SmoothStep(1, 0, gap / 14);
            var reach = tip.position - chest.position;
            var aim = Aim();
            var turnToTarget = Quaternion.FromToRotation(reach, aim - chest.position);
            var tilt = Quaternion.RotateTowards(Quaternion.identity, turnToTarget, 15f);
            chest.rotation = Quaternion.Slerp(Quaternion.identity, tilt, weight) * chest.rotation;
        }

        // 투창과 물방울의 첫 예고는 착지 후반에 준비한다. 입력이 풀린 뒤 다시 준비하지 않는다.
        internal float OpeningPose(float progress)
        {
            if (!stage || !isActiveAndEnabled || pattern == null) return 0;
            // 착지 회복 중에 역할별 대기로 이행해 첫 입력 시점에 자세가 갈아 끼워지지 않게 한다.
            if (art.prepareFrame > 0 && pattern.Preparing(slot))
                ready = Mathf.InverseLerp(.39f, .84f, progress);
            return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.32f, .61f, progress));
        }

        // 공용 착지 자세에서 팔이 안쪽으로 돌아도 투창의 날은 기존 손잡이를 중심으로 전방을 유지한다.
        // 준비 자세가 완성되기 전에 원래 시전 클립에 방향을 돌려준다.
        internal void SettleGrip()
        {
            if (!castPoint || ready >= 1 || carryDirection == Vector3.zero) return;
            // 긴 자루를 든 개체는 수면을 뚫고 나온 뒤 몸을 앞쪽으로 숙여 착지한다.
            // 상승 구간만 낮추고 착지점과 수면 아래에서 나오는 첫 위치는 유지한다.
            var arc = view.Facing.position - source;
            float rise = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-1.80f, .08f, arc.y / scale));
            view.Facing.position -= Vector3.up * (.46f * Mathf.Max(0, arc.y - .02f))
                + Vector3.ProjectOnPlane(arc, Vector3.up) * (.61f * rise);
            var grip = projectile.parent;
            var axis = castPoint.position - projectile.position;
            var turn = Quaternion.FromToRotation(axis, carryDirection);
            var fade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.64f, 1, ready));
            grip.rotation = Quaternion.Slerp(turn, Quaternion.identity, fade) * grip.rotation;
        }

        void LateUpdate()
        {
            if (!stage || !view || !view.isActiveAndEnabled) return;
            if (stage.PlayingEntrances)
            {
                // 먼저 착지한 개체도 마지막 개체가 등장할 때까지 같은 자세를 유지한다.
                if (ready > 0 && !view.Reacting && !view.IsGroggy) Signal(0);
                return;
            }
            float step = Time.deltaTime * FishmanArt.FramesPerSecond;
            // 취소된 주문은 목표 지점에 효과를 남기지 않는다. 손에서 흩어지는 물보라만 표시한다.
            bool interrupted = view.Reacting || view.IsGroggy;
            if (!stage.PlayingActions || interrupted) queuedAt = -1;
            else if (!Playing && ready > 0 && queuedAt < 0) queuedAt = ready;
            if (art.guardFrame > 0)
            {
                // 판정은 턴 시작에 확정되므로 도발하는 동안은 발을 디디는 시점을 기준으로 편다.
                bool rising = Playing && take == art.special && !interrupted;
                bool armed = pattern != null && pattern.Thorns(slot) > 0;
                if (rising) spread = Mathf.InverseLerp(art.guardFrame * .43f, art.guardFrame * 1.25f, elapsed);
                else spread = Mathf.MoveTowards(spread, armed ? 1 : 0, step / (armed ? 22 : 12));
                stance.Spread(spread);
            }
            if (droplet)
            {
                bool preparing = !Playing && pattern != null && pattern.Preparing(slot);
                bool visible = !interrupted && (Playing || preparing);
                if (droplet.enabled != visible) droplet.enabled = visible;
                if (!preparing && heldHp > 0 && !Playing && !view.Dying && !view.IsGroggy &&
                    unit.CurrentHp > 0 && unit.CurrentHp < heldHp)
                    splashTime = 0;
                if (!visible) heldHp = 0;
                if (splashTime >= 0)
                {
                    // 기존 물탄의 파편만 재사용한다. 명중 콜백과 적중 대상에는 접근하지 않는다.
                    var burst = Matrix4x4.TRS(heldCenter, facing, Vector3.one * (.62f * scale))
                              * Matrix4x4.Translate(-art.special.target);
                    effects.Draw(art.special, art.special.contact + 1 + splashTime, burst, Vector3.zero, true);
                    splashTime += step;
                    if (splashTime > 17 || view.Dying) splashTime = -1;
                }
            }
            if (interrupted)
            {
                // 소품은 바로 감추고, 피격 클립으로 넘어가는 동안 팔의 보정만 풀어 준다.
                if (ready > 0) letGo = HoldWeight;
                if (letGo > 0 && !view.IsGroggy && !view.Dying)
                {
                    Hold(letGo, false);
                    letGo = Mathf.MoveTowards(letGo, 0, step / (castPoint ? 6f : 8f));
                }
                ready = 0;
                if (!view.Dying && !view.IsGroggy) hands?.KeepAbove(stage.GroundAt(view.Facing.position), false);
                if (Playing)
                {
                    take = null;
                    waiting = paired = false;
                    contact = null;
                }
                return;
            }
            letGo = 0;
            if (Playing) Sample(step);
            else if (pattern != null && (!stage.PlayingActions || ready > 0)) Signal(step);
            if (style == Move.Stone && hands != null)
            {
                var ally = stage.IncomingAttacker;
                float target = 0;
                if (!Playing && ally && ally.transform != transform)
                {
                    var aim = ally.transform.position - transform.position;
                    float yaw = Vector3.SignedAngle(facing * Vector3.forward, Vector3.ProjectOnPlane(aim, Vector3.up), Vector3.up);
                    target = Mathf.Clamp(yaw, -27, 27);
                }
                watch = Mathf.MoveTowards(watch, target, step * 2.4f);
                hands.Watch(watch);
            }
            hands?.KeepAbove(stage.GroundAt(view.Facing.position), Playing && projectileReleased);
            if (inhale > 0)
            {
                // 치유 대상은 시전자 쪽으로 돌지 않고 가슴만 살짝 들어 올린다.
                inhale = Mathf.Max(0, inhale - step);
                chest.localRotation *= Quaternion.Euler(-3f * Mathf.Sin(inhale * Mathf.PI / 32f), 0, 0);
            }
        }

        void Signal(float step)
        {
            bool spines = art.guardFrame > 0;
            if (!spines && art.prepareFrame <= 0) return;
            bool on = spines ? pattern.Thorns(slot) > 0 : pattern.Preparing(slot);
            ready = Mathf.MoveTowards(ready, on ? 1f : 0f, step / (on ? 24 : 10));
            if (ready <= 0 || !view.AddPresentationClip(art.special.clip)) return;
            // 도발이 끝나면 가시를 세운 자세만 유지한다. 도발 동작 전체를 다시 감지 않는다.
            float frame = spines ? art.guardFrame : art.prepareFrame * Mathf.SmoothStep(0, 1, ready);
            float blend = spines ? GuardWeight(ready) : Mathf.SmoothStep(0, 1, ready * 1.5f);
            view.SamplePresentation(null, 0, 0, art.special.clip, frame / FishmanArt.FramesPerSecond, blend, Vector3.zero);
            if (castPoint) hands?.Carry(view.Facing, castPoint, Breath, poseWeight, Mathf.SmoothStep(0, 1, ready), gripHeight);
            if (!spines && on && art.special.release >= 0)
            {
                var shift = droplet ? Hold(HoldWeight, true) : Vector3.zero;
                if (droplet && ready > .15f)
                {
                    heldHp = unit.CurrentHp;
                    heldCenter = projectile.position;
                }
                effects.Draw(art.special, frame, FlowSpace(shift, HoldWeight), Vector3.zero);
            }
        }

        Matrix4x4 FlowSpace(Vector3 shift, float weight)
        {
            var basis = Matrix4x4.Translate(shift) * Space;
            if (!droplet || weight <= 0) return basis;
            var center = projectile.position;
            var spin = Quaternion.AngleAxis(42f * Mathf.Sin(Breath * 1.65f) * weight, view.Facing.forward);
            return Matrix4x4.TRS(center, spin, Vector3.one) * Matrix4x4.Translate(-center) * basis;
        }

        float HoldWeight => art.prepareFrame > 0 ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.40f, .95f, ready)) : 0;

        Vector3 Hold(float weight, bool visible)
        {
            if (hands == null || weight <= 0) return Vector3.zero;
            if (castPoint)
                hands.Carry(view.Facing, castPoint, Breath, weight * poseWeight, 1, gripHeight);
            if (!droplet) return Vector3.zero;
            var shift = hands.Cup(view.Facing, projectile, Breath, weight * poseWeight, cupWidth);
            if (visible)
            {
                projectile.position += shift;
                float flow = Breath * 1.8f;
                float pulse = .12f * Mathf.Sin(flow - .6f) * weight;
                projectile.localScale = Vector3.Scale(projectile.localScale,
                    new Vector3(1 + weight * .09f + pulse, 1 + weight * .08f - pulse, 1 + weight * .09f + pulse));
                projectile.rotation = Quaternion.AngleAxis(28f * Mathf.Sin(flow) * weight, view.Facing.forward) * projectile.rotation;
            }
            return shift;
        }

        // 원본 60 Hz 구간에 맞춰 무게 이동을 더한다. 적중과 투사체 이탈 프레임에서는 보정량이 0이다.
        static float Beat(float time, float start, float peak, float end)
        {
            if (time <= start || time >= end) return 0;
            float t = time < peak ? (time - start) / (peak - start) : (end - time) / (end - peak);
            return Mathf.SmoothStep(0, 1, t);
        }

        void Momentum(float at, Vector3 path)
        {
            float hit = take.release >= 0 ? take.release : take.contact;
            float wind = Beat(at, hit - 20, hit - 7, hit);
            float follow = Beat(at, hit, hit + 5, hit + 15);
            float rebound = Beat(at, hit + 5, hit + 15, hit + 28);
            if (take.second > 0)
            {
                wind += Beat(at, take.second - 20, take.second - 7, take.second);
                follow += Beat(at, take.second, take.second + 5, take.second + 15);
                rebound += Beat(at, take.second + 5, take.second + 15, take.second + 28);
            }
            if (recipient || hit < 0) wind = follow = rebound = 0;
            float stride = Mathf.Max(0, path.y - take.path[0].y);
            float stop = 0, push = 0, settle = 0;
            if (take.release < 0 && take.contact >= 0 && !recipient)
            {
                // 같은 돌진 거리에서 밀어내기, 제동과 복귀의 박자를 이동 곡선에서 읽는다.
                int f = Mathf.Clamp(Mathf.RoundToInt(at), 0, take.Last);
                float before = take.advance[Mathf.Max(0, f - 7)];
                float after = take.advance[Mathf.Min(take.Last, f + 7)];
                float accel = after + before - 2 * take.advance[f];
                if (after >= before)
                {
                    push = Mathf.Clamp01(accel * 2.5f);
                    stop = Mathf.Clamp01(-accel * 2.5f);
                }
                else settle = Mathf.Clamp01(accel * 2.5f);
            }
            float power = impactWeight * (take.release >= 0 ? .9f : 1.08f);
            // 준비, 이탈, 회수 사이에 체중이 먼저 움직이고 어깨가 늦게 돌아오게 한다.
            lean = (follow * 9f - wind * 7.5f - rebound * 4.5f) * power + 6f * stop - 5f * settle;
            // 방패를 앞세워 숙이는 원본 동작은 꼬리가 지면에 가깝다. 상체 반동과 골반 하강량을 분리한다.
            float hipLoad = style == Move.Heal6 || style == Move.Taunt ? power * .42f : power;
            load.y = stride * .43f - (.057f * push + .075f * stop + .058f * settle)
                   - hipLoad * (.084f * wind + .064f * follow + .027f * rebound);
            load.z = .055f * (stop - push) - .06f * settle + hipLoad * (.075f * follow - .078f * wind - .044f * rebound);
        }

        // 원본 클립이 복귀 자세를 섞는 동안에도 이미 손을 떠난 물체는 손목을 따라가지 않는다.
        // 적중 기준은 돌과 물은 중심, 투창은 창끝이다. 시간은 전투가 사용하는 클립 마커와 같다.
        float ArcHeight => castPoint ? .048f : droplet ? .039f : .094f;

        void Fly(float at)
        {
            if (at < take.release) return;
            if (at == take.release)
            {
                flightStart = castPoint ? castPoint.position : projectile.position;
                flightAxis = flightStart - projectile.position;
                launchRotation = projectile.rotation;
                launchSize = projectile.localScale;
            }
            float after = at - take.contact;
            if (after > 5)
            {
                // 다음 돌은 회수하는 손이 허리로 내려올 때 드러낸다.
                if (style == Move.Stone)
                    projectile.localScale = launchSize * Mathf.SmoothStep(.001f, 1, Mathf.InverseLerp(5, take.Last - take.contact, after));
                return;
            }
            var goal = Space.MultiplyPoint3x4(take.target + adjustment);
            var delta = goal - flightStart;
            float t = Mathf.InverseLerp(take.release, take.contact, at);
            float u = t * (.88f + .12f * t);
            float bend = ArcHeight * Vector3.ProjectOnPlane(delta, Vector3.up).magnitude;
            var aim = flightStart + delta * u + Vector3.up * (4f * u * (1f - u) * bend);
            if (castPoint)
            {
                var axis = delta + Vector3.up * (4 * bend * (1 - 2 * u));
                var turn = Quaternion.FromToRotation(flightAxis, axis);
                projectile.rotation = Quaternion.Slerp(Quaternion.identity, turn, Mathf.SmoothStep(0, 1, t * 3.4f)) * launchRotation;
                projectile.position += aim - castPoint.position;
            }
            else
            {
                projectile.position = aim;
                if (style == Move.Stone)
                {
                    float fade = Mathf.SmoothStep(1, 0, after / 2.5f);
                    projectile.localScale = launchSize * Mathf.Max(.001f, fade);
                    projectile.rotation = Quaternion.AngleAxis(270 * u, view.Facing.right) * launchRotation;
                }
            }
        }

        void Sample(float step)
        {
            // 프레임이 건너뛰어도 놓는 순간과 닿는 순간에 원본 자세를 한 번씩 노출한다.
            float at = Mathf.Min(elapsed, take.Last);
            if (last < take.release && at >= take.release) at = take.release;
            int marker = !first ? take.contact : paired ? take.second : -1;
            if (marker >= 0 && last < marker && at >= marker) at = marker;
            if (paired && first && !linked && at >= take.second - 8)
                elapsed = at = take.second - 8;
            // 가시 방어 상태에서 돌진할 때 대기를 한 프레임 거치면 팔과 머리가 반대편으로 튄다.
            float blendIn = guardedStart > 0 ? 18f : 15f;
            // 투창을 이미 든 채 기다렸다면 착수할 때 팔과 상체가 과거 프레임으로 되감기지 않게 한다.
            float poseFrame = Mathf.Max(at, liftFrame);
            float weight = Mathf.SmoothStep(0, 1, Mathf.Min(poseFrame / blendIn, (take.Last - at) / 22f));
            // 타격 뒤 플레이어의 방패가 젖혀지더라도 공격자의 몸이 방패를 따라 끌려가지 않게 한다.
            if (!recipient && take.contact >= 0 && (!first || paired))
            {
                var desired = Local(Aim()) - take.target;
                // 반격 투석은 모험가가 아직 제자리로 돌아가는 도중에 시작할 수 있다.
                // 이탈 때 복귀 지점을 앞질러 겨누고 적중 순간에는 현재 위치를 따른다.
                if (style == Move.Stone && !guard && take.release >= 0)
                {
                    float t = Mathf.InverseLerp(take.release, take.contact, at);
                    desired += (Local(playerHome) - Local(stage.player.position)) * (.68f * (1 - t));
                }
                adjustment = last < 0 || take.release >= 0 ? desired :
                    Vector3.MoveTowards(adjustment, desired, step * .045f);
            }
            var travel = Vector3.ProjectOnPlane(adjustment, Vector3.up);
            if (!recipient && take.contact >= 0) travel.z += approach;
            var path = take.Travel(at, travel);
            projectileReleased = take.release >= 0 && at >= take.release && at <= take.contact + 5;
            // 손, 효과와 하체의 보정이 같은 비율로 풀린 뒤에 원래 이탈 프레임에 닿는다.
            releaseHold = 0;
            if (held > 0 && at < take.release)
            {
                // 투창은 머리 위에서 준비한 뒤 뒤로 당긴다. 팔을 먼저 내렸다 다시 들지 않는다.
                float start = castPoint ? art.prepareFrame + 10 : art.prepareFrame;
                float end = castPoint ? take.release - 1 : Mathf.Min(art.prepareFrame + 19, take.release);
                releaseHold = held * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(start, end, at));
            }
            Momentum(at, path);
            var offset = facing * (path * scale);
            offset.y = stage.GroundAt(source + offset) - source.y;
            float fromGuard = at < blendIn ? GuardWeight(guardedStart) : 0;
            view.SamplePresentation(fromGuard > 0 ? art.special.clip : null, art.guardFrame / FishmanArt.FramesPerSecond,
                fromGuard, take.clip, poseFrame / FishmanArt.FramesPerSecond, weight, offset);
            if (recipient)
            {
                float gaze = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(18, 70, at))
                           * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(take.Last, take.contact, at));
                view.Facing.rotation = Quaternion.AngleAxis(turn * gaze, Vector3.up) * facing;
            }
            if (tip && !recipient && take.contact >= 0) AimSpear(at);
            var shift = Hold(releaseHold, true);
            if (castPoint && at < take.release + 11)
                hands?.Throw(view.Facing, castPoint, at, take.release, poseWeight);
            FishmanEffects.Flight flight = default;
            if (take.release >= 0 && projectile)
            {
                if (droplet && !draining)
                {
                    // 일반 물탄은 짧고 작은 물살로, 마나 소모는 크게 둥근 예고를 유지한다.
                    float weightShot = Mathf.SmoothStep(0, 1, at / 15f);
                    projectile.localScale *= 1 - .27f * weightShot;
                }
                Fly(at);
                if (at >= take.release)
                    flight = new FishmanEffects.Flight(Local(flightStart), take.target + adjustment,
                        ArcHeight, Mathf.InverseLerp(take.release, take.contact, at),
                        droplet ? (draining ? .81f : .58f) : 1f);
            }
            effects.Draw(take, at, FlowSpace(shift, releaseHold), adjustment, false, flight);
            if (marker >= 0 && at == marker && last < marker)
            {
                if (recipient && recipient.TryGetComponent<FishmanMotion>(out var receiving)) receiving.inhale = 32;
                if (first) paired = false;
                first = true;
                waiting = false;
                var apply = contact;
                contact = null;
                apply?.Invoke();
                if (!Playing) return;
            }
            if (take.contact < 0 && at >= take.Last * .43f) waiting = false;
            last = at;
            elapsed = at + step;
            if (at < take.Last) return;
            view.Facing.rotation = facing;
            waiting = paired = false;
            take = null;
            contact = null;
        }
    }
}
