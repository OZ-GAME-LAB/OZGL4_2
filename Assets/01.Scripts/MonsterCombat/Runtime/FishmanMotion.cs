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
    public sealed partial class FishmanMotion : MonoBehaviour
    {
        [SerializeField] FishmanArt art;
        [SerializeField] FishmanPosture customPose;
        FishmanPosture activePose;
        [SerializeField] Material mendCurrent;
        [SerializeField] Material marshDust;
        [SerializeField] Material wake;
        [SerializeField] Transform staff;
        [SerializeField] FishmanTide tide;
        Camera tideCamera;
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
        [Tooltip("창을 받치는 앞손과 뒷손의 간격입니다. 0이면 기존 한손 자세를 사용합니다.")]
        [SerializeField, Range(0, .65f)] float spearSpan;
        [Tooltip("찌르기 가속량. 준비, 접촉, 착지에는 원래 박자를 유지합니다.")]
        [SerializeField, Range(0, .85f)] float spearDrive;
        [Tooltip("물방울을 두 손에 모아 밀어내는 자세와 뒷발의 체중 이동량입니다.")]
        [SerializeField, Range(0, 1)] float tideCast;
        [Tooltip("동료에게 치유의 물길을 보내는 팔 동작과 몸의 회전량입니다.")]
        [SerializeField, Range(0, 1)] float boardBeat;
        [Tooltip("방패를 세울 때의 몸 지지와 밀어붙인 다음의 회수 동작입니다.")]
        [SerializeField, Range(0, 1)] float shieldDrive;
        [Tooltip("돌을 쥔 손 반대편으로 내딛고 투척한 뒤 체중을 거둡니다.")]
        [SerializeField, Range(0, 1)] float slingDrive;
        [Tooltip("투척 직전 앞발의 딛기와 투척 후 뒷발 발끝 밀기입니다.")]
        [SerializeField, Range(0, 1)] float lanceStride;
        [SerializeField, Min(.01f)] float castRangeScale = 1f;
        [SerializeField, Range(0,2)] int releaseStyle;
        [Tooltip("가시복 몸통박치기와 가시 방어의 디딤과 관성입니다.")]
        [SerializeField,Range(0,1)] float rushWeight;
        bool Inflating => rushWeight > 0 && style == Move.Spike;
        bool Javelin => lanceStride > 0 && style == Move.Spear;
        [Tooltip("돌 던지기 준비는 살리고 뿌리는 순간과 돌의 비행만 가속한다.")]
        [SerializeField,Range(0,1)] float stoneTempo;
        // 60Hz 원본 동작 기준. 0은 손을 펴는 순간이고 -15는 무릎을 들고 어깨를 감는 시점이다.
        static readonly AnimationCurve PitchSpeed = new(
            new Keyframe(-30, 1.18f), new Keyframe(-16, 1.06f), new Keyframe(-10, 1.58f),
            new Keyframe(-3, 2.44f), new Keyframe(4, 1.92f), new Keyframe(12, 1.44f),
            new Keyframe(19, .89f), new Keyframe(27, 1.21f));
        // 연속 지원은 짧게 감아서 던진다. 창이 몇 번 찌르든 투척자의 박자는 일정하다.
        static readonly AnimationCurve VolleySpeed = new(
            new Keyframe(-30, 2.87f), new Keyframe(-16, 2.47f), new Keyframe(-10, 3.29f),
            new Keyframe(-3, 5.04f), new Keyframe(4, 3.94f), new Keyframe(12, 3.07f),
            new Keyframe(19, 2.52f), new Keyframe(27, 2.94f));
        bool volley;

        // 가로는 타격 사이의 시간, 세로는 원본 클립 진행률. 접선이 구간별 재생 배율이다.
        // 접촉 후 버티고 창을 거두면서 가속한다. 팔꿈치를 접는 순간 감속했다가 다시 찌른다.
        static readonly AnimationCurve ThrustCycle = new(
            new Keyframe(0, 0, .47f, .47f), new Keyframe(.115f, .05f, .55f, .55f),
            new Keyframe(.37f, .332f, 1.38f, 1.38f), new Keyframe(.68f, .655f, .80f, .80f),
            new Keyframe(.89f, .91f, 1.39f, 1.39f), new Keyframe(1, 1, .43f, .43f));
        float cycleAge;
        bool Slinging => slingDrive > 0 && style == Move.Stone;
        [Tooltip("돌팔매의 양팔 길이입니다. 손과 돌은 원래 크기를 유지합니다.")]
        [SerializeField, Range(1, 1.25f)] float armReach = 1;
        // Prop은 원본 동작에 묶여 있다. 그립은 부모 손잡이 좌표계, 크기는 원본 메시의 배수다.
        [SerializeField] Vector3 rockGrip;
        [SerializeField, Min(0)] float rockSize;

        void SeatRock()
        {
            if (!projectile || rockSize <= 0) return;
            // weapon_left가 이미 손바닥 안에 있으므로 예전 돌의 추가 오프셋은 절반만 쓴다.
            projectile.localPosition = rockGrip * .48f;
            projectile.localScale = Vector3.one * rockSize;
        }
        bool Shielded => shieldDrive > 0 && style == Move.Taunt;
        bool Mending => boardBeat > 0 && style == Move.Heal6;
        bool Casting => tideCast > 0 && style == Move.Drain;

        // 행동 선택은 팀 전체의 다음 순환을 먼저 갱신한다. 실제 시전자가 기다리는 동안
        // 이미 만든 물방울만 유지한다. 피격 취소, 사망, 그로기는 기존 판정을 즉시 따른다.
        bool HasSignal => pattern != null && (pattern.Preparing(slot) ||
            (Casting && stage.PlayingActions && queuedAt > 0 && heldHp > 0 && unit.CurrentHp == heldHp));
        Move style;
        bool Coupled => style == Move.Double && tip && spearDrive > 0;
        bool Braced => spearSpan > 0 && style == Move.Hit && tip;
        FishmanEffects.StoneChips chips;
        readonly FishmanEffects effects = new();
        MonsterAppearance view;
        ChaTierView stage;
        FishmanPattern pattern;
        int slot;
        Transform recipient;
        FishmanMotion healingTarget;
        System.Action contact;
        Take take;
        float elapsed, last, ready, inhale;
        float queuedAt = -1, liftFrame;
        Vector3 adjustment, source, playerHome;
        Quaternion facing;
        float scale, guardedStart;
        bool guard;
        Collider body;
        AdventurerGuard shield;
        ClockworkActor clockwork;
        bool waiting, first, paired, linked;
        FishmanStance stance;
        FishmanHands hands;
        float breathStart, held, releaseHold, letGo;
        float Breath
        {
            get
            {
                float t = (Time.time - breathStart) * breathRate * 3.01f;
                return t + .16f * Mathf.Sin(.5f * t - .4f) + .12f * Mathf.Sin(t);
            }
        }
        Renderer droplet;
        MonsterUnit unit;
        int heldHp;
        bool draining;
        Vector3 heldCenter;
        float splashTime = -1;
        Transform castPoint;
        Vector3 carryDirection;
        Vector3 load;
        float lean, spread, air, flareLeft;
        int lastPoints;
        // 같은 2연격의 두 번째 직후부터 다음 찌르기까지 이어 붙인다.
        AnimationClip recovery;
        bool again;
        int stab;
        int thrusts;
        PlayerBattlePresenter ownerSwing;
        PlayerAnimation hero;
        [SerializeField] AnimationClip evade;
        float skipFrame, skipWeight, stepAge = -1, warmup, strikeAge, releaseWait;
        bool dodging, returnPending, answering;
        // 잔물결은 마지막 멀록까지 재생한다. 먼저 착지한 멀록은 첫 공격부터 방패를 들거나 몸을 뺀다.
        bool RespondingOnEntry => !view.EnteringField && (ownerSwing || riposting || brace > 0 || stepAge >= 0);
        bool Landing => stage.PlayingEntrances && !RespondingOnEntry;

        internal bool ReactionPending => isActiveAndEnabled &&
            (returnPending || (answering && waiting) || castingStance || riposting);

        internal void Anticipate(PlayerBattlePresenter striker)
        {
            if (!unit || !unit.IsElite || Playing || pattern == null) return;
            if (Coupled && pattern.CanParry(slot))
            {
                // 직전 원거리 피격의 남은 복귀 구간만 방패를 드는 자세로 흡수한다.
                if (view.Reacting) view.RecoverForFishmanVolley();
                ownerSwing = striker;
                return;
            }
            if (!Slinging || !pattern.CanDodge(slot)) return;
            ownerSwing = striker;
            if (striker) striker.TryGetComponent(out hero);
            warmup = 0;
        }

        void Sidestep(int index)
        {
            if (slot != index || !Slinging || !unit || unit.IsDead || view.IsGroggy) return;
            dodging = true;
            returnPending = pattern.ReturningStone && stage && stage.TracksForStone;
            if (stepAge < 0) BeginStep();
            strikeAge = 0;
        }

        void BeginStep()
        {
            stepAge = skipFrame = strikeAge = releaseWait = 0;
            foley?.Skip(stage.CombatAudio, false);
        }

        void SkipAside(float step)
        {
            if (view.Dying || view.IsGroggy || view.Reacting || !evade)
            {
                ownerSwing = null;
                hero = null;
                stepAge = -1;
                skipWeight = 0;
                dodging = returnPending = answering = false;
                return;
            }
            // 원본 Dodge 0~60프레임. 상체가 뒤로 빠지는 15프레임을 피격 시각에 맞춘다.
            if (!dodging && ownerSwing && ownerSwing.IsPlayingAction && pattern?.CanDodge(slot) == true)
            {
                warmup += step;
                float u = Mathf.InverseLerp(.53f,1,ownerSwing.SwingProgress);
                if (u > .01f && warmup > 1 && stepAge < 0) BeginStep();
                if (stepAge >= 0)
                    skipFrame = Mathf.MoveTowards(skipFrame,Mathf.Max(skipFrame,15 * u),step * 1.31f);
            }
            else if (!dodging && stepAge >= 0)
            {
                skipFrame = Mathf.MoveTowards(skipFrame,0,step);
                if (skipFrame <= 0) stepAge = -1;
            }
            if (stepAge < 0) { skipWeight = 0; return; }
            float previous = skipFrame;
            stepAge += step;
            if (dodging)
            {
                strikeAge += step;
                skipFrame = Mathf.MoveTowards(skipFrame,Mathf.Min(60,15 + .94f * strikeAge),step * 1.48f);
                if (previous < 24 && skipFrame >= 24) foley?.Skip(stage.CombatAudio,true);
            }
            // 도약의 정점부터 팔을 미리 걷어 올린다. 착지 뒤에는 던지기의 앞발에 힘을 싣는다.
            float settle = answering && Playing ? Mathf.InverseLerp(3,20,strikeAge) :
                Mathf.InverseLerp(32,60,skipFrame);
            skipWeight = Mathf.SmoothStep(0,1,Mathf.Min(skipFrame / 6f,1 - settle));
            if (skipFrame > 4 && skipFrame < 40 && marshDust && CanSpray())
            {
                var sole = source + facing * Vector3.back * (.76f * scale);
                effects.Silt(marshDust,tideCamera,skipFrame < 24 ? skipFrame-4 : skipFrame-24,
                    skipFrame < 24 ? source : sole,facing,scale,skipFrame < 24 ? .52f : .42f,skipFrame >= 24);
            }
            if (dodging && !returnPending && (skipFrame >= 60 || settle >= 1))
            {
                ownerSwing = null;
                stepAge = -1;
                skipWeight = 0;
                dodging = false;
            }
        }
        float EvadeTime => evade.length * skipFrame / 60;
        float SkipHeight => .125f * scale * skipWeight * Beat(skipFrame,9,16,24);


        Vector2? footwork;
        float retreat, arrive;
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
            if (Slinging)
            {
                hands?.FitArms(armReach);
                if (!active) SeatRock();
            }
            var pressure = active ? load : Vector3.zero;
            float tilt = active ? lean : 0;
            float posture = idle * poseWeight * (1 - skipWeight);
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
            Vector2 plant = Vector2.zero;
            if (offset.HasValue && !view.Reacting && !view.IsGroggy)
            {
                if (!active || recipient || ((take.release >= 0 || take.contact < 0) && offset.Value.sqrMagnitude < .0001f))
                    plant = Vector2.one;
                else if (arrive > retreat && (elapsed < take.contact || elapsed >= retreat))
                {
                    // 출발과 착지의 보폭 안에서만 원래 서 있던 발을 따라간다.
                    float away = Vector3.ProjectOnPlane(offset.Value, Vector3.up).magnitude / Mathf.Max(.001f, scale);
                    plant = Vector2.one * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.045f, .87f, away)));
                }
                else if (guardedStart > 0) plant = Vector2.one * (1 - Mathf.SmoothStep(0, 1, elapsed / 18f));
            }
            // 공통 피격이 재생되면 전용 준비 자세의 지지 가중치만 같은 속도로 푼다.
            if (Casting && view.Reacting && !view.Dying && !view.IsGroggy)
                plant = Vector2.one * Mathf.SmoothStep(0, 1, ready > 0 ? HoldWeight : letGo);
            if (skipWeight > 0)
            {
                feet = null;
                plant *= 1 - skipWeight;
                pressure *= 1 - skipWeight;
                tilt *= 1 - skipWeight;
            }
            bool grounded = stance.Place(skins, mesh, offset.GetValueOrDefault(), idle, feet, pressure, tilt,
                active && projectileReleased ? projectile : null, plant, active && (Braced || Coupled) ? footwork : null,
                Slinging && offset.HasValue && !view.Reacting && !view.IsGroggy ? slingDrive * (1 - skipWeight) :
                active && Inflating ? rushWeight :
                active && Shielded && take.contact < 0 ? shieldDrive :
                    Casting && !view.IsGroggy && (view.Reacting ? plant.x > 0 : offset.HasValue) ? tideCast : 0,
                active && Casting ? Beat(elapsed, take.release - 24, take.release + 3, take.release + 32) : 0,
                active && (Mending || Shielded) && !recipient ? footwork : null,
                active && Mending && recipient, Shielded, active && Shielded && take.contact < 0 ? elapsed : -1f,
                active && Slinging && take.release >= 0 ? elapsed - take.release : -100f, slingDrive * (1 - skipWeight),
                active && Coupled ? Mathf.Max(0, take.second - take.contact) : -1f,
                Javelin && offset.HasValue && !view.Reacting && !view.Dying && !view.IsGroggy
                    ? new Vector2(active ? elapsed - take.release : -100f, lanceStride * (active
                        ? Mathf.Max(held,Mathf.SmoothStep(0,1,elapsed/14f)) : HoldWeight)) : null,
                active && Inflating ? new Vector2(take.contact>=0 ? elapsed-take.contact : elapsed, take.contact<0 ? -rushWeight : rushWeight) : null);
            if (grounded && hands != null)
                hands.Breathe(view.Facing, style, Breath, view.Reacting || view.IsGroggy ? 0f : posture);
            if (grounded && hands != null && !view.IsGroggy && posture > 0 &&
                !(castPoint && !active && offset.HasValue))
            {
                if (Javelin) hands.Lance(view.Facing, castPoint, Breath, -80, 0, posture, releaseStyle);
                else if (Braced) hands.SpearGuard(view.Facing, tip, Breath, posture, gripHeight, spearSpan);
                else hands.Guard(style, view.Facing, castPoint ? castPoint : tip, Breath, posture, gripHeight, Slinging, Inflating ? spread : 0);
            }
            if (Braced && hands != null)
            {
                bool supported = grounded && !active && !view.Reacting && idle >= .999f;
                bool flinch = grounded && view.Reacting && !view.Dying && !view.IsGroggy;
                hands.ReleaseSupport(supported, flinch);
                stance.ReleaseTwist(supported, flinch, idle);
            }
            if (grounded && Slinging && !view.Reacting && !view.IsGroggy && !view.Dying)
            {
                if (!active) hands?.PitchStone(slingDrive * posture, view.Facing, -30);
            }
            if (grounded && (Braced || Coupled || Casting || Mending || Shielded || Slinging || Javelin || Inflating) && !Playing)
                stance.Recover(view.Reacting, !view.Dying && !view.IsGroggy, idle, Shielded || Slinging || Coupled || Javelin || Inflating || Braced || Mending || Casting, Slinging || Javelin || Casting, Casting, Inflating);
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
            if (Braced)
            {
                // 앞다리에 체중을 싣고 상체가 숨을 들이켤 때 골반은 작은 반대 움직임을 준다.
                pressure += new Vector3(-.016f + .026f * sway, -.141f + .018f * inhale,
                    .051f + .021f * Mathf.Sin(phase - .42f)) * weight;
                tilt += (4.5f - 2.4f * inhale) * weight;
                return;
            }
            pressure += new Vector3(.048f * sway, -.031f * inhale - down,
                advance + .025f * Mathf.Sin(phase - .46f)) * weight;
            tilt += (bow + 3.5f * inhale) * weight;
        }

        internal Vector3 StanceCenter => stance?.StanceCenter ?? transform.position;
        internal int Slot => slot;
        internal bool Playing => take != null;
        internal Vector3? StationaryCrown { get; private set; }
        // 이 프레임에 전용 최종 자세가 대기 자세를 완전히 대체하는 경우에만 중간 접지를 생략한다.
        internal bool SamplesPose => stage && !Landing && isActiveAndEnabled &&
            (Playing || (castingStance && poseAge > 0) || riposting ||
                ready >= 1f && pattern != null && (art.guardFrame > 0 || art.prepareFrame > 0));
        internal bool Waiting => waiting;
        internal bool PairPending => paired && first;

        // 연속 투척의 끝과 다음 투척의 시작은 같은 대기 자세다. 새 돌이 준비됐을 때만 두 자세를 한 프레임에 잇는다.
        internal bool NextStoneReady => volley && Slinging && take != null && !waiting && elapsed >= take.Last;

        float ThrustInterval => 27f / (1f + .175f * Mathf.Clamp(thrusts - 2, 0, 4));

        // 찌르기 직전에 돌을 쥔 손을 당긴다. 60Hz 기준 준비 10프레임 중 앞 6프레임만 겹친다.
        internal bool Extending => waiting && paired && take != null &&
            (first ? cycleAge >= ThrustInterval - 6f : elapsed >= take.contact - 7f);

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
            stance = new FishmanStance(owner, view, index) { Royal = unit.IsElite };
            stance.ExposeGear(view.Model.transform, gearExposure);
            if (art.guardFrame > 0) stance.BindGuard(view.Model.transform);
            // 편성에 지정한 고유 기술을 기준으로 기본 자세를 정한다. 회차와 순서에는 의존하지 않는다.
            var member = unit.FormationSlot;
            style = member == null ? Move.Hit : System.Array.Find(member.Cycle, move => move != Move.Hit);
            if (Braced) stance.Stride = .065f;
            else if (Coupled) stance.Stride = .050f;
            else if (Casting) stance.Stride = .019f;
            else if (Mending) stance.Stride = .036f;
            else if (Shielded) stance.Stride = .038f;
            else if (Slinging) stance.Stride = .026f;
            else if (Javelin) stance.Stride = .026f;
            else if (Inflating) stance.Stride = .041f;
            stance.UseSteps = member != null
                && (Coupled || Inflating || Javelin || Slinging || Mending);
            hands = FishmanHands.Bind(view.Model, groundGear: true);
            activePose = customPose != null && customPose.Bind(view.Model.transform, view.Facing, style, scale)
                ? customPose : null;
            breathStart = Time.time - index * .43f;
            foley = stance.UseSteps ? new FishmanFoley(style, index, unit.IsElite) : null;
            chips = Slinging && projectile ? new FishmanEffects.StoneChips(projectile) : null;
            BindStance();
            if (Slinging && unit.IsElite && pattern != null)
            {
                if (evade) view.AddPresentationClip(evade);
                pattern.Dodged += Sidestep;
            }
            if (foley == null && (Coupled || Inflating || Javelin || Slinging) && !mudStep)
                mudStep = Resources.Load<AudioClip>("CombatContacts/PlainStep");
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
                        carryDirection = (facing * new Vector3(.20f, Javelin ? -.04f : .51f, 1f)).normalized;
                        // 머리 위 투창 공간은 고정 기준에 한 번만 반영한다.
                        StationaryCrown += Vector3.up * (.095f * scale);
                    }
                }
            }
        }

        internal void Clear()
        {
            ClearStance();
            chips = null;
            StationaryCrown = null;
            effects.ResetSpray();
            contact = null;
            take = null;
            stage = null;
            foley = null;
            healingTarget = null;
            recipient = null;
            if (pattern != null) pattern.Dodged -= Sidestep;
            pattern = null;
            waiting = paired = first = linked = false;
            ready = inhale = guardedStart = 0;
            queuedAt = -1;
            spread = air = flareLeft = 0;
            if (recovery) Destroy(recovery);
            recovery = null;
            stab = lastPoints = 0;
            again = false;
            skipFrame = skipWeight = 0;
            stepAge = -1;
            ownerSwing = null;
            hero = null;
            dodging = returnPending = answering = false;
            stance?.ResetDisplay();
            stance = null;
            hands = null;
            activePose = null;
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
        internal void Begin(Key action, MonsterUnit ally, int strikes, bool guarded, System.Action hit, bool rapidSupport = false)
        {
            bool twice = strikes > 1;
            volley = rapidSupport;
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
                again = twice && unit.IsElite && Coupled && recovery;
                return;
            }

            recipient = ally ? ally.transform : null;
            Vector3 delta = Local(recipient ? recipient.position : stage.player.position);
            float distance = new Vector2(delta.x, delta.z).magnitude;
            // 체형 축소로 같은 편성에서 투창의 근거리/원거리 클립이 뒤바뀌지 않게 한다.
            // Local의 실제 이동량은 원래 단위로 유지한다.
            if (Javelin) distance *= castRangeScale;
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
            if (strikes > 2 && unit.IsElite && Coupled && !recovery)
            {
                // 같은 클립에서 서로 다른 두 시점을 샘플링하기 위한 전투 중의 보조 트랙.
                recovery = Instantiate(take.clip);
                recovery.hideFlags = HideFlags.HideAndDontSave;
                if (!view.AddPresentationClip(recovery)) { Destroy(recovery); recovery = null; }
            }
            again = false;
            stab = 0;
            thrusts = twice && Coupled ? strikes : 0;
            answering = returnPending;
            returnPending = false;
            effects.ResetSpray();
            activePose?.Begin(view, take);
            ReadReturn();
            paired = twice;
            first = linked = false;
            adjustment = Vector3.zero;
            // 좌우 주문 클립의 원래 박자는 유지한다. 방향과 거리는 물길에만 전달한다.
            healingTarget = null;
            if (action == Key.Heal && recipient) recipient.TryGetComponent(out healingTarget);
            guardedStart = art.guardFrame > 0 && take != art.special ? ready : 0;
            // 앞 개체가 공격하는 동안 예고 자세만 완성한다. 기존 적중 시계는 대기열 진입 값을 쓴다.
            liftFrame = castPoint && queuedAt >= 0 ? art.prepareFrame * Mathf.SmoothStep(0, 1, ready) : 0;
            float clock = queuedAt >= 0 ? queuedAt : ready;
            queuedAt = -1;
            elapsed = art.prepareFrame > 0 ? Mathf.SmoothStep(0, 1, clock) * art.prepareFrame : 0;
            // 공격자가 복귀하는 동안 돌이 손을 떠나게 한다. 뒤로 뛸 때 이미 끝낸 준비만큼만 겹친다.
            if (answering) elapsed = Mathf.Max(elapsed, take.release - 20);
            // 피격 뒤 준비 도중 바로 차례가 오면 다리가 완전히 앉은 자세로 튀지 않도록
            // 예고에서 보인 만큼만 넘긴다. 창을 놓는 자세와 공격 시계는 유지한다.
            held = Javelin ? Mathf.SmoothStep(0, 1, ready) : castPoint && ready > 0 ? 1f : HoldWeight;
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
            if (RespondingOnEntry) return 1;
            // 착지 회복 중에 역할별 대기로 이행해 첫 입력 시점에 자세가 갈아 끼워지지 않게 한다.
            if (Braced || Coupled || Casting || Mending || Shielded || Slinging || Javelin || Inflating) stance?.BeforeLanding(progress);
            if (art.prepareFrame > 0 && pattern.Preparing(slot))
                ready = Mathf.InverseLerp(.39f, .84f, progress);
            return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.32f, .61f, progress));
        }

        // 공용 착지 자세에서 팔이 안쪽으로 돌아도 투창의 날은 기존 손잡이를 중심으로 전방을 유지한다.
        // 준비 자세가 완성되기 전에 원래 시전 클립에 방향을 돌려준다.
        internal void SettleGrip()
        {
            if (Braced || Coupled || Casting || Mending || Shielded || Slinging || Javelin || Inflating) stance?.AfterLanding();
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

        void Puff(float step, bool interrupted)
        {
            bool rising = Playing && take == art.special && !interrupted;
            int remaining = pattern?.Points(slot) ?? 0;
            bool armed = remaining > 0;
            // 실제 가시 반격을 소모한 첫 피격만 한 번 더 세운다. 턴 만료와 그로기는 제외한다.
            if (view.Dying || view.IsGroggy) flareLeft = 0;
            else if (lastPoints > remaining && view.Reacting && spread > 0)
            {
                flareLeft = 16;
                foley?.Reflect(stage.CombatAudio);
            }
            lastPoints = remaining;
            if (stance.Royal)
            {
                // 마지막 반격 뒤 부기가 빠지는 동안 이미 접힌 옆 가시가 다시 펴지지 않게 한다.
                bool folded = remaining == 1 || (remaining == 0 && spread > 0 && stance.SideFan < 1);
                bool keepBack = folded && !rising && !(Playing && take.contact >= 0);
                stance.SideFan = Mathf.MoveTowards(stance.SideFan, keepBack ? 0 : 1, step / 10f);
            }

            // 도발하며 발을 디뎌야 부푼다. 앞 동료의 행동 중에는 미리 방어 자세를 잡지 않는다.
            if (rising) spread = Mathf.Max(spread, Mathf.InverseLerp(art.guardFrame * .43f, art.guardFrame * 1.25f, elapsed));
            else if (flareLeft <= 8 && (!armed || spread > 0 || !stage.PlayingActions))
                spread = Mathf.MoveTowards(spread, armed ? 1 : 0, step / (armed ? 22 : 16));

            // 가슴이 먼저 움직이고 배가 늦게 따라온다. 공격이 시작돼도 들이쉰 숨을 한 프레임에 빼지 않는다.
            float target = !Playing && !interrupted && !view.Dying ? Mathf.Sin(Breath - .53f) : 0;
            air = Mathf.MoveTowards(air, target, step * .088f);
            float flare = flareLeft > 0 ? Beat(16 - flareLeft, -1, 3, 16) : 0;
            if (flareLeft>0 && Inflating && chest && CanSpray())
            {
                if (flareLeft == 16) reboundOrigin = chest.position;
                var spray = effects.BeginSpray(tideCamera);
                spray.Spines(reboundOrigin, facing*Vector3.forward, 16-flareLeft, scale, true);
                spray.Flush(wake);
            }
            flareLeft = Mathf.Max(0, flareLeft - step);
            // 박치기는 멈춤과 접촉 프레임을 확정한 후 RollShell에서 한 번만 갱신한다.
            if (!Playing || !Inflating || take.contact < 0 || interrupted)
                stance.Spread(spread, air, spread * (stance.Royal ? .92f + .08f * flare : .81f + .19f * flare));
        }

        void LateUpdate()
        {
            if (!stage || !view || !view.isActiveAndEnabled) return;
            if (Slinging && (view.IsGroggy || view.Dying || Landing))
                hands?.FitArms(armReach);
            if (Landing)
            {
                if (ready > 0 && !view.Reacting && !view.IsGroggy) Signal(0);
                return;
            }
            if (chips != null && chips.Active)
                chips.Draw(stage, CanSpray() ? tideCamera : null, Time.deltaTime, effects, wake);
            float step = Time.deltaTime * FishmanArt.FramesPerSecond;
            // 취소된 주문은 목표 지점에 효과를 남기지 않는다. 손에서 흩어지는 물보라만 표시한다.
            bool interrupted = view.Reacting || view.IsGroggy;
            if (interrupted || view.Dying) CancelStance();
            if (!stage.PlayingActions || interrupted) queuedAt = -1;
            else if (!Playing && ready > 0 && queuedAt < 0) queuedAt = ready;
            if (art.guardFrame > 0) Puff(step, interrupted);
            if (droplet)
            {
                bool preparing = !Playing && HasSignal;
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
            if (Slinging && unit.IsElite && (ownerSwing || stepAge >= 0 || interrupted)) SkipAside(step);
            if (interrupted)
            {
                activePose?.Reset();
                // 소품은 바로 감추고, 피격 클립으로 넘어가는 동안 팔의 보정만 풀어 준다.
                if (ready > 0) letGo = HoldWeight;
                if (letGo > 0 && !view.IsGroggy && !view.Dying)
                {
                    Hold(letGo, false);
                    letGo = Mathf.MoveTowards(letGo, 0, step / (Javelin ? 16f : castPoint ? 6f : 8f));
                }
                ready = 0;
                if (Javelin && !view.Dying && !view.IsGroggy) hands?.SeatLance(castPoint);
                if (!view.Dying && !view.IsGroggy) hands?.KeepAbove(stage.GroundAt(view.Facing.position), false);
                if (Playing)
                {
                    take = null;
                    waiting = paired = false;
                    contact = null;
                }
                if (!view.Dying && !view.IsGroggy)
                    stance.FinishStep(source, facing, style, null, 0, view.RecoilTime);
                return;
            }
            var sampled = take;
            letGo = 0;
            bool response = !Playing && SampleStance(step);
            if (Playing) Sample(step);
            else if (!response)
            {
                if (skipWeight > 0 && evade)
                    view.SamplePresentation(null, 0, 0, evade, EvadeTime, skipWeight, Vector3.up * SkipHeight);
                else if (pattern != null && (!stage.PlayingActions || ready > 0)) Signal(step);
            }

            // 돌은 손 본의 자식이다. 손을 떠나면 발 고정과 팔로스루가 끝난 뒤에도 탄도 위에 둔다.
            bool inFlight = Slinging && Playing && projectileReleased && projectile;
            var rockPosition = inFlight ? projectile.position : Vector3.zero;
            var rockRotation = inFlight ? projectile.rotation : Quaternion.identity;
            if (Javelin && !Playing && !view.Dying) hands?.SeatLance(castPoint);
            if (style == Move.Stone && hands != null)
            {
                var ally = stage.IncomingAttacker;
                float target = 0;
                if (!response && !Playing && ally && ally.transform != transform)
                {
                    var aim = ally.transform.position - transform.position;
                    float yaw = Vector3.SignedAngle(facing * Vector3.forward, Vector3.ProjectOnPlane(aim, Vector3.up), Vector3.up);
                    target = Mathf.Clamp(yaw, -27, 27);
                }
                watch = Mathf.MoveTowards(watch, target, step * 2.4f);
                hands.Watch(watch);
            }
            if (!(Playing && Inflating && take.contact>=0 && last>take.contact-44 && last<take.contact))
                hands?.KeepAbove(stage.GroundAt(view.Facing.position), Playing && projectileReleased);
            if (activePose != null && !view.Dying)
            {
                if (!response) activePose.Apply(Time.deltaTime, art, take, last, tip, hands);
                if ((style == Move.Hit || style == Move.Double) && Playing && marshDust)
                {
                    if (!tideCamera || !tideCamera.isActiveAndEnabled) tideCamera = Camera.main;
                    activePose.Silt(last, effects, marshDust, tideCamera, stage);
                }
            }
            if (Slinging && hands != null && !view.Dying)
            {
                // 손에 있을 때만 감싼다. 날아가는 돌은 상체 보정의 영향을 받지 않는다.
                float grip = 1f;
                if (Playing)
                {
                    if (last < take.release) grip = 1f;
                    else if (last <= take.contact)
                        grip = last == take.release ? .8f : 0f;
                    else grip = Mathf.SmoothStep(0,1,Mathf.InverseLerp(5f,9f,last-take.contact));
                }
                hands.GripStone(projectile,grip);
            }
            if (!view.Dying) stance.FinishStep(source, facing, style, sampled, last, -1, skipWeight);

            SetStaff();
            if (inhale > 0)
            {
                // 치유 대상은 시전자 쪽으로 돌지 않고 가슴만 살짝 들어 올린다.
                inhale = Mathf.Max(0, inhale - step);
                chest.localRotation *= Quaternion.Euler(-3f * Mathf.Sin(inhale * Mathf.PI / 32f), 0, 0);
            }
            if (response) ShowStanceEffects();
            else if (Slinging && dodging && strikeAge < 14 && skipWeight > 0 && CanSpray())
            {
                var spray = effects.BeginSpray(tideCamera);
                spray.Slipstream(StanceCenter, facing, 9 + strikeAge, scale, true);
                spray.Flush(wake);
            }
            if (inFlight) projectile.SetPositionAndRotation(rockPosition, rockRotation);
        }

        // 지팡이의 매듭은 왼손에 고정하고 끝 장식만 몸의 회전과 주문 동작을 따른다.
        void SetStaff()
        {
            if (!staff || !Mending || hands == null) return;
            float cast = recipient && Playing ? last - take.contact : -140f;
            float gather = Beat(cast, -85, -39, -7);
            float offer = Beat(cast, -36, -9, 21);
            float fall = Beat(cast, -4, 19, 48);
            float roll = .066f * Mathf.Sin(Breath * .5f - 1.30f);
            var body = view.Facing;
            var rod = Vector3.up + body.right * (-.36f + roll + .31f * gather + .23f * offer - .095f * fall)
                + body.forward * (.14f - .17f * gather + .19f * offer + .25f * fall);
            var eye = Vector3.ProjectOnPlane(body.forward - .23f*body.right, rod);
            staff.rotation = Quaternion.LookRotation(eye,rod);
        }

        void Signal(float step)
        {
            bool spines = art.guardFrame > 0;
            if (!spines && art.prepareFrame <= 0) return;
            bool on = spines ? pattern.Thorns(slot) > 0 : HasSignal;
            ready = Mathf.MoveTowards(ready, on ? 1f : 0f, step / (on ? 24 : spines ? 18 : 10));
            if (ready <= 0 || !view.AddPresentationClip(art.special.clip)) return;
            // 도발이 끝나면 가시를 세운 자세만 유지한다. 도발 동작 전체를 다시 감지 않는다.
            // 종료 뒤 준비 클립을 급히 되감지 않는다. 소품과 예고 효과는 기존 프레임을 따라간다.
            float part = Mathf.SmoothStep(0, 1, ready);
            float frame = spines ? art.guardFrame : art.prepareFrame * part;
            float blend = spines ? GuardWeight(ready) : Javelin ? .32f * part : part;
            float pose = spines ? frame : art.prepareFrame;
            view.SamplePresentation(null, 0, 0, art.special.clip, pose / FishmanArt.FramesPerSecond, blend, Vector3.zero);
            if (Javelin) hands?.Lance(view.Facing, castPoint, Breath, -80, part, poseWeight, releaseStyle);
            else if (castPoint) hands?.Carry(view.Facing, castPoint, Breath, poseWeight, part, gripHeight);
            if (!spines && on && art.special.release >= 0)
            {
                // 먼저 빈손을 모은다. 양손이 자리를 잡은 뒤에만 물이 자라난다.
                if (droplet) projectile.localScale *= .86f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.32f, .87f, ready));
                float cradle = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.04f, .78f, ready));
                var shift = droplet ? Hold(cradle, true) : Vector3.zero;
                if (droplet && ready > .15f)
                {
                    heldHp = unit.CurrentHp;
                    heldCenter = projectile.position;
                }
                effects.Draw(art.special, frame, FlowSpace(shift, droplet ? cradle : HoldWeight), Vector3.zero, waterShot:Casting);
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

        Vector3 Hold(float weight, bool visible, float frame = -1)
        {
            if (hands == null || weight <= 0) return Vector3.zero;
            if (Javelin && frame < 0) hands.Lance(view.Facing, castPoint, Breath, -80, 1, weight * poseWeight, releaseStyle);
            else if (castPoint && !Javelin)
                hands.Carry(view.Facing, castPoint, Breath, weight * poseWeight, 1, gripHeight);
            if (!droplet) return Vector3.zero;
            var shift = Casting
                ? hands.Pour(view.Facing, projectile, Breath, weight * poseWeight, cupWidth,
                    frame >= 0 ? Mathf.Max(0, frame - art.prepareFrame) : 0,
                    frame >= 0 ? take.release - art.prepareFrame : 26)
                : hands.Cup(view.Facing, projectile, Breath, weight * poseWeight, cupWidth);
            if (visible && (!Casting || frame < 0 || frame <= take.release))
            {
                if (Casting && activePose != null)
                {
                    float hold = frame < 0 ? 1 : 1 - Mathf.SmoothStep(0, 1,
                        Mathf.InverseLerp(art.prepareFrame, take.release - 2, frame));
                    shift += activePose.Cradle(projectile.position + shift, hold * weight);
                }
                projectile.position += shift;
                float flow = Breath * 1.8f;
                float pulse = (Casting ? .074f : .12f) * Mathf.Sin(flow - .6f) * weight;
                projectile.localScale = Vector3.Scale(projectile.localScale,
                    new Vector3(1 + weight * .09f + pulse, 1 + weight * .08f - pulse, 1 + weight * .09f + pulse));
                projectile.rotation = Quaternion.AngleAxis(28f * Mathf.Sin(flow) * weight, view.Facing.forward) * projectile.rotation;
            }
            return shift;
        }

        // 원본 60 Hz 구간에 맞춰 무게 이동을 더한다. 적중과 투사체 이탈 프레임에서는 보정량이 0이다.
        internal static float Beat(float time, float start, float peak, float end)
        {
            if (time <= start || time >= end) return 0;
            float t = time < peak ? (time - start) / (peak - start) : (end - time) / (end - peak);
            return Mathf.SmoothStep(0, 1, t);
        }

        // 이동 곡선에서 복귀 구간을 한 번만 읽는다. 공격, 가방, 연타 시계는 건드리지 않는다.
        void ReadReturn()
        {
            retreat = arrive = 0;
            if (take.release >= 0 || recipient || take.contact < 0) return;
            var x = take.advance;
            int end = take.Last;
            while (end > 0 && x[end] <= .001f) end--;
            int start = end;
            while (start > 0 && x[start] < .999f) start--;
            // 거리 보정 곡선보다 실제 클립의 발이 먼저 물러나는 경우를 함께 본다.
            int lastHit = Mathf.Max(take.second, take.contact);
            while (start > lastHit + 10 && take.path[start - 1].z > take.path[start].z + .0003f) start--;
            if (start < lastHit + 10 || end <= start + 3) return;
            retreat = start;
            arrive = Mathf.Min(take.Last, end + 1);
        }

        // 무기를 회수한 다음 첫 발로 바닥을 밀고, 돌아와 무게를 받는 시간을 빌린다.
        float ReturnFrame(float at)
        {
            if (arrive <= retreat || at <= retreat - 10 || at >= arrive + 10) return at;
            float t = Mathf.Lerp(retreat, arrive, Mathf.InverseLerp(retreat - 3, arrive + 4, at));
            float blend = Mathf.Min((at - retreat + 10) / 7f, (arrive + 10 - at) / 6f);
            return Mathf.Lerp(at, t, Mathf.SmoothStep(0, 1, blend));
        }

        void Momentum(float at, Vector3 path)
        {
            load = Vector3.zero;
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
                int f = Mathf.Clamp(Mathf.RoundToInt(ReturnFrame(at)), 0, take.Last);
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

            // 발을 고정한 채 골반이 먼저 장력을 받고, 어깨는 발사 후 뒤따른다.
            float extent = Mathf.SmoothStep(0, 1, Mathf.Min(at / 10f, (take.Last - at) / 15f));
            float effort = impactWeight * extent;
            if (recipient)
            {
                float gather = Beat(at, hit - 84, hit - 36, hit);
                float send = Beat(at, hit - 24, hit - 1, hit + 22);
                float exhale = Beat(at, hit + 3, hit + 22, hit + 56);
                load += effort * new Vector3(.016f * gather - .023f * send,
                    -.037f * gather + .033f * send - .018f * exhale,
                    -.032f * gather + .043f * send - .018f * exhale);
                lean += effort * (3.6f * gather - 4.5f * send + 3.1f * exhale);
            }
            else if (hit < 0)
            {
                float mark = art.guardFrame > 0 ? art.guardFrame : take.Last * .61f;
                float gather = Beat(at, 0, mark * .64f, mark);
                float brace = Beat(at, mark - 14, mark + 2, mark + 26);
                float catchWeight = Beat(at, mark + 5, mark + 25, mark + 53);
                load += effort * new Vector3(0, -.035f * gather + .028f * brace - .036f * catchWeight,
                    -.042f * gather + .067f * brace - .038f * catchWeight);
                lean += effort * (6f * gather - 8f * brace + 4f * catchWeight);
            }
            else
            {
                // 중심축은 양손 투척, 편손 투척, 돌진에서 서로 다른 방향으로 실린다.
                float strength = style == Move.Spike ? .42f : style == Move.Stone ? .68f : 1f;
                float loadSide = style == Move.Stone || style == Move.Taunt ? -1 : 1;
                float turnWeight = effort * strength;
                load.x += loadSide * turnWeight * (.049f * wind - .055f * follow + .019f * rebound);
                load.z += turnWeight * (-.046f * wind + .024f * follow - .039f * rebound);
                lean += turnWeight * (-3.8f * wind + 3.8f * follow - 2f * rebound);
                if (arrive > retreat)
                {
                    float set = Beat(at, retreat - 14, retreat - 5, retreat + 5);
                    float land = Beat(at, arrive - 4, arrive + 5, arrive + 18);
                    float lift = Beat(at, arrive + 5, arrive + 15, arrive + 27);
                    load += effort * new Vector3(0, -.056f * set - .054f * land, .071f * set - .045f * land);
                    lean += effort * (6.5f * set - 5f * land + 3.1f * lift);
                }
            }
        }

        // 원본 클립이 복귀 자세를 섞는 동안에도 이미 손을 떠난 물체는 손목을 따라가지 않는다.
        // 적중 기준은 돌과 물은 중심, 투창은 창끝이다. 시간은 전투가 사용하는 클립 마커와 같다.
        float ArcHeight => castPoint ? .048f : droplet ? .039f : Slinging ? .099f : .094f;

        void Fly(float at)
        {
            if (Slinging) SeatRock();
            if (at < take.release) return;
            if (at == take.release)
            {
                flightStart = castPoint ? castPoint.position : projectile.position;
                flightAxis = flightStart - projectile.position;
                launchRotation = projectile.rotation;
                launchSize = projectile.localScale;
            }
            float after = at - take.contact;
            if (after > (Slinging ? 2.5f : 5))
            {
                // 다음 돌은 회수하는 손이 허리로 내려올 때 드러낸다.
                if (style == Move.Stone)
                    projectile.localScale = launchSize * Mathf.SmoothStep(.001f, 1, Mathf.InverseLerp(5f, Slinging ? 9f : take.Last - take.contact, after));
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
                    float fade = Mathf.SmoothStep(1, 0, after / (chips == null ? 2.5f : 1.34f));
                    float clear = Mathf.SmoothStep(1, Slinging ? 1.06f : 1.32f, Mathf.InverseLerp(0, Slinging ? .36f : .24f, t));
                    projectile.localScale = launchSize * (Mathf.Max(.001f, fade) * clear);
                    projectile.rotation = Quaternion.AngleAxis(270 * u, view.Facing.right) * launchRotation;
                }
            }
        }

        FishmanFoley foley;
        AudioClip mudStep;
        float lastAccent = -1f;

        // 공용 타격음에 손을 놓고 발을 딛는 소리만 보탠다.
        void Accents(float frame)
        {
            var ui = stage ? stage.CombatAudio : null;
            if (foley != null)
            {
                if (!Mending || recipient) foley.Sample(ui, take, last, frame, linked, guard, art.guardFrame, again, stab);
                return;
            }
            if (!ui || ui.HasModal || !ui.style || !ui.style.sounds || ui.style.sounds.items is not { } kit) return;
            float rate = Mathf.Clamp(Time.timeScale, .5f, 3f);
            void Sound(float cue, AudioClip clip, float volume, float lead = 0f)
            {
                float sample = Mathf.Max(0, cue - lead * Mathf.Min(rate, 2f));
                if (!clip || last >= sample || frame < sample) return;
                float now = Time.unscaledTime;
                if (now - lastAccent < .052f) volume *= .46f;
                if (rate > 1.75f) volume *= .71f;
                if (ui.PlayAccent(clip, volume)) lastAccent = now;
            }
            int hit = take.contact;
            if (Coupled && hit > 0)
            {
                Sound(hit - 24, mudStep, .18f, 2f);
                Sound(hit, kit.axe, .39f, 8f);
                if (take.second > hit && linked) Sound(take.second, kit.air, .32f, 4f);
                Sound(take.Last - 26, mudStep, .21f, 1f);
            }
            else if (Slinging && take.release > 0)
            {
                Sound(take.release - 6, mudStep, .14f, 1f);
                Sound(take.release, kit.air, .235f, 2f);
                Sound(hit, kit.buckler, .108f, 1f);
            }
            else if (Mending && recipient && hit > 0)
            {
                Sound(hit - 32, kit.liquid, .175f, 3f);
                Sound(hit, kit.prayer, .225f, 6f);
            }
            else if (Inflating)
            {
                if (hit < 0)
                {
                    Sound(take.Last * .22f, kit.gust, .24f, 4f);
                    Sound(take.Last * .43f, kit.brass, .148f, 2f);
                }
                else
                {
                    Sound(hit - 20, mudStep, .31f, 2f);
                    Sound(hit, kit.bass, .25f, 2f);
                    Sound(hit + 40, mudStep, .26f, 2f);
                }
            }
            else if (Javelin && take.release > 0)
            {
                Sound(take.release - 12f, mudStep, .21f, 1f);
                Sound(take.release, kit.sweep, .32f, 5f);
            }
        }

        // 예고 중에는 잔상을 띄우지 않는다. 발사와 접촉은 실제 판정 시계를 따른다.
        bool CanSpray()
        {
            if (!wake || stage.ReducePatternMotion?.Invoke() == true) return false;
            if (!tideCamera || !tideCamera.isActiveAndEnabled) tideCamera = Camera.main;
            return tideCamera;
        }

        Vector3 reboundOrigin;

        void DrawWake(float frame)
        {
            if (!wake || !Coupled && !Slinging && !Javelin && !Inflating) return;
            var heading = facing*Vector3.forward;
            if (take.contact < 0)
            {
                float rise = frame-art.guardFrame+8;
                if (!Inflating || rise<0 || rise>27 || !chest || !CanSpray()) return;
                var guardSpray = effects.BeginSpray(tideCamera);
                guardSpray.Spines(chest.position,heading,rise,scale,false);
                guardSpray.Flush(wake);
                return;
            }

            bool heavy = linked && take.second > take.contact && frame >= take.second-11;
            float tick = frame-(heavy ? take.second : take.contact);
            bool airborne = (Slinging || Javelin) && take.release >= 0;
            if (tick>25 || (!airborne && tick<(Inflating ? -29 : -11)) ||
                (airborne && frame<take.release) || !CanSpray()) return;

            var spray = effects.BeginSpray(tideCamera);
            var target = Space.MultiplyPoint3x4(take.target+adjustment);
            var axis = heading;
            if (Coupled && tip)
            {
                axis = (tip.position-tip.parent.position).normalized;
                if (Vector3.Dot(axis,heading) < 0) axis = -axis;
                spray.Thrust(tip.position,axis,tick,scale,guard,heavy);
                // 창날과 충돌면 사이에만 반사광이 생긴다.
                target = Vector3.Lerp(tip.position,target,.76f);
            }
            else if (airborne && projectile)
            {
                float fraction = Mathf.InverseLerp(take.release,take.contact,frame);
                var delta = target-flightStart;
                float hump = ArcHeight*Vector3.ProjectOnPlane(delta,Vector3.up).magnitude;
                float u = fraction*(.88f+.12f*fraction);
                axis = (delta+Vector3.up*(4f*hump*(1-2*u))).normalized;
                if (tick<0) spray.Cast(flightStart,delta,hump,axis,fraction,scale,Javelin);
            }
            else if (Inflating && stance != null)
                spray.Rush(stance.ShellCenter,heading,stance.ShellPitch,tick,scale);
            if (tick >= 0)
                spray.Impact(style,target,axis,tick,scale,guard,heavy);
            spray.Flush(wake);
        }

        void Sample(float step)
        {
            // 프레임이 건너뛰어도 놓는 순간과 닿는 순간에 원본 자세를 한 번씩 노출한다.
            float at = Mathf.Min(elapsed, take.Last);
            if (answering && last < take.release && at >= take.release - 4 &&
                hero && hero.Combo && hero.Combo.enabled && !hero.Combo.Returning && releaseWait < 55)
            {
                at = take.release - 4;
                releaseWait += step;
            }
            if (last < take.release && at >= take.release) at = take.release;
            int marker = !first ? take.contact : paired ? take.second : -1;
            if (marker >= 0 && last < marker && at >= marker) at = marker;
            // 신호용 시간은 항상 앞으로 흐르게 두고, 한 발을 회수하는 동안의 관성은 자세에서 처리한다.
            float signalFrame = at;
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
            float movement = ReturnFrame(at);
            var path = recipient ? Vector3.zero : take.Travel(movement, travel);
            bool thrust = tip && !recipient && take.release < 0 && (style == Move.Hit || style == Move.Double);
            if (thrust)
            {
                // 돌진이 끝나는 지점과 실제로 찌르는 지점을 분리한다. 마지막 보폭은 반동이 풀릴 때 이어 딛는다.
                float stride = Beat(at, .14f * take.contact, .52f * take.contact, take.contact - 2);
                path.z -= Mathf.Min(.69f, take.distance * .17f) * stride;
                float recover = Beat(at, take.contact + 2, take.contact + 24, take.contact + 42);
                if (take.second > 0)
                    recover += Beat(at, take.second + 2, take.second + 26, take.second + 43);
                float reach = Beat(at, take.contact - 7, take.contact, take.contact + 3);
                if (take.second > 0) reach += Beat(at, take.second - 7, take.second, take.second + 3);
                path.z += (style == Move.Double ? .027f : -.015f) * reach - .13f * recover;
            }
            else if (arrive > retreat)
            {
                float hit = take.contact;
                float guardDistance = style == Move.Spike ? .30f : style == Move.Taunt ? .138f : .10f;
                float aim = Beat(at, hit - 33, hit - 10, hit);
                float recoil = Beat(at, hit, hit + 12, hit + 32);
                int index = (int)movement;
                float advance = Mathf.Lerp(take.advance[index], take.advance[Mathf.Min(index + 1, take.Last)], movement - index);
                path.z -= guardDistance * advance + .18f * aim + .09f * recoil;
                if (style == Move.Spike)
                {
                    // 몸통 중심은 지나치지 않게 비켜서 한쪽 어깨로 들이받는다.
                    float shoulder = Beat(at, hit - 29, hit + 2, hit + 40);
                    path.x -= .128f * shoulder * advance;
                }
            }
            projectileReleased = take.release >= 0 && at >= take.release && at <= take.contact + (Slinging ? 2.5f : 5);
            // 손, 효과와 하체의 보정이 같은 비율로 풀린 뒤에 원래 이탈 프레임에 닿는다.
            releaseHold = 0;
            if (!Casting && held > 0 && at < take.release)
            {
                // 투창은 머리 위에서 준비한 뒤 뒤로 당긴다. 팔을 먼저 내렸다 다시 들지 않는다.
                float start = castPoint ? art.prepareFrame + 10 : art.prepareFrame;
                float end = castPoint ? take.release - 1 : Mathf.Min(art.prepareFrame + 19, take.release);
                releaseHold = held * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(start, end, at));
            }
            if (Casting && take.release >= 0)
            {
                // 고인 물은 양손에서 준비되고 손을 떠난 다음에만 기존 투사체 궤도로 넘긴다.
                float gather = held > 0 ? held : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(4, art.prepareFrame - 2, at));
                releaseHold = Mathf.Max(gather, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(art.prepareFrame, take.release - 5, at)));
                releaseHold *= 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(take.release + 14, take.release + 56, at));
            }
            Momentum(at, path);
            if (Casting)
            {
                float prepare = Beat(at, art.prepareFrame, take.release - 12, take.release);
                float send = Beat(at, take.release - 11, take.release + 4, take.release + 23);
                float settle = Beat(at, take.release + 5, take.release + 23, take.release + 47);
                load = .44f * load + new Vector3(.024f * prepare - .036f * send, -.06f * prepare - .053f * send,
                    -.054f * prepare + .055f * send - .040f * settle) * tideCast;
                lean = .43f * lean + tideCast * (-4.7f * prepare + 6.7f * send - 3.8f * settle);
            }
            footwork = null;
            if (Shielded && take.contact >= 0)
            {
                float dt = at - take.contact;
                float guardIn = Beat(dt,-27,-10,0);
                float driveIn = Beat(dt,-9,0,10);
                float check = Beat(dt,0,8,22);
                float recover = Beat(dt,17,37,52);
                path.z += (-.022f*driveIn - .118f*check)*shieldDrive;
                load += new Vector3(.016f*guardIn - .038f*driveIn,
                    .044f*guardIn - .041f*check - .027f*recover,
                    -.041f*guardIn + .023f*driveIn - .032f*check + .067f*recover)*shieldDrive;
                float strike = take.Travel(take.contact, travel).z - .138f - .022f*shieldDrive;
                footwork = new Vector2(dt, strike-path.z);
            }
            if (Inflating && take.contact >= 0)
            {
                float dt = at-take.contact;
                float coil = Beat(dt,-45,-33,-20);
                float dash = Beat(dt,-34,-20,-7);
                float strike = Beat(dt,-12,0,9);
                float rebound = Beat(dt,0,8,22);
                float home = Beat(dt,19,35,47);
                // 한 번의 추진으로 충돌까지 간다. 예전 이동 클립의 중간 감속과 재출발을 제거한다.
                float exit = Mathf.SmoothStep(0,1,Mathf.InverseLerp(14,42,dt));
                float u = Mathf.InverseLerp(-34,0,dt);
                float drive = u*u*(2.32f-1.32f*u);
                Vector3 impact = take.Travel(take.contact,travel);
                stance.StopPoint = (Vector3.ProjectOnPlane(impact, Vector3.up) - Vector3.forward * 1.285f) * scale;
                var chase = impact * (drive*(1-exit));
                chase.z += -.455f*drive*(1-exit)-.142f*coil+.064f*Beat(dt,-4,.5f,3)
                    -.058f*Beat(dt,-4,-.4f,0)
                    -.83f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,10,dt))*(1-exit);
                chase.x += -.113f*strike-.054f*dash+.078f*home;
                float ease = Mathf.SmoothStep(0,1,Mathf.Min((dt+47)/8,(57-dt)/13));
                path.z = Mathf.Lerp(path.z,chase.z,ease*rushWeight);
                path.x = Mathf.Lerp(path.x,chase.x,ease*rushWeight);
                // 말린 채 어깨로 먼저 받고, 접촉 뒤의 거리는 한 번만 연다.
                float compress = Beat(dt,-2,7,15);
                float settleBack = Beat(dt,10,18,29);
                lean += rushWeight*(7*coil+5*dash-5*strike-14*compress+3*rebound+5*settleBack-5*home+2*Beat(dt,32,41,55));
                // 첫 반동은 어깨가 흡수한다. 찍힘 이전과 발을 회수할 구간은 원래 시각과 일치한다.
                poseFrame -= rushWeight * 1.9f * Beat(dt,0,6,22);
            }
            if (Mending && !recipient)
            {
                float strike = take.Travel(take.contact, travel).z - .10f;
                float brake = Beat(at, take.contact - 19, take.contact - 7, take.contact + 1);
                float punch = Beat(at, take.contact - 8, take.contact, take.contact + 12);
                float catchUp = Beat(at, take.contact + 24, take.contact + 41, take.contact + 56);
                // 손잡이에 붙은 판자가 먼저 닿도록 어깨를 틀고, 반동이 풀릴 때 뒷발로 무게를 옮긴다.
                path.x -= (.235f * punch + .073f * brake) * boardBeat;
                load.z += (.12f * brake - .095f * punch + .184f * catchUp) * boardBeat;
                load.y += (.053f * brake - .045f * punch - .032f * catchUp) * boardBeat;
                footwork = new Vector2(at - take.contact, strike - path.z);
            }
            if (Coupled && thrust)
            {
                float mark = take.Travel(take.contact, travel).z + .027f;
                float a = at - take.contact;
                float b = at - (take.second > take.contact ? take.second : take.contact);
                // 마지막 보폭에서 창날 길이만큼 더 들어간다. 발 고정점도 함께 옮겨 지지발이 밀리지 않게 한다.
                float plantZ = mark + .16f + (take.second > 0 ? .218f : .245f) / Mathf.Max(.01f,scale);
                float fade = Mathf.SmoothStep(0, 1, Mathf.Min((a + 38f) / 18f, (47f - b) / 19f));
                path.z = Mathf.Lerp(path.z, plantZ + .26f * (path.z - mark), fade);
                footwork = new Vector2(a, plantZ - path.z);
                stance.StopPoint = new Vector3(take.Travel(take.contact, travel).x, 0, plantZ) * scale;
                float gap = take.second > take.contact ? Beat(a, 7, 25, 48) : 0;
                float press = Beat(b, -12, -4, 0);
                // 단타와 연격의 복귀 구간은 서로 길이가 다르다.
                float home = b - (take.second > 0 ? 0 : 8);
                float brake = Beat(home, 24, 35, 46);
                float rise = Beat(home, 40, 53, 67);
                load.z += .094f * brake + .142f * rise - .054f * gap;
                load.y += -.040f * brake + .038f * rise - .026f * gap + .016f * press;
                lean += 2.2f * press - 2.4f * brake;
                // 앞발이 고정된 연격 사이에는 골반을 너무 일찍 뒤로 당기지 않는다.
                if (take.second > 0)
                {
                    float balance = Beat(a, 6, 17, 30);
                    // 2타는 낮은 위치에서 팔을 먼저 당긴 뒤 일어난다. 1타와 2타의 몸통 궤적을 분리한다.
                    float low=Beat(b,-29,-15,-1);
                    load.y -= .069f*low;
                    load.x += .043f*low;
                    load.z += .038f * balance;
                    load.y -= .023f * balance;
                }
                float Settle(float d) => .105f*Beat(d,-24,-10,-.3f) - .104f*Beat(d,.2f,6.6f,14);
                // 허리가 먼저 쏠리지 않게 지지발보다 몸통 반동을 조금 늦춘다.
                float Receive(float d) => Beat(d,1.7f,8,16);
                float absorb=Receive(a)+(take.second>0?Receive(b):0f);
                load.y -= .036f*absorb;
                load.x -= .025f*absorb;
                float Wind(float d) => 1.31f*Beat(d,-21,-10,-.1f) - .72f*Beat(d,.1f,5f,12);
                load.z += Settle(a);
                poseFrame += Wind(a);
                if (take.second>0)
                {
                    // 접촉 바로 앞에서 힘을 빼지 않는다. 팔은 먼저 튕겨 나오고 골반은 낮게 받는다.
                    float cut = Beat(a,-11,-2.87f,0);
                    float catchUp = Beat(a,0,2.91f,8.3f);
                    load.z += -.051f*cut+.056f*catchUp;
                    load.y += .043f*cut-.064f*Beat(a,.3f,5.4f,13)-.094f*Beat(a,6,23,46);
                    lean += 5.9f*catchUp+8.7f*Beat(a,7,23,44);
                    poseFrame -= .72f*cut+.16f*catchUp;
                }
                if (take.second > 0)
                {
                    load.z += Settle(b);
                    poseFrame += Wind(b)-1.56f*Beat(b,-12,-3.1f,0);
                }
            }
            if (Braced && thrust)
            {
                // 실제 찌르기 자세를 기준으로 남은 거리와 시간을 측정한다. 같은 값으로 좌우 발을 딛는다.
                float strike = take.Travel(take.contact, travel).z - .015f;
                float near = at-take.contact;
                float brakeEarly = Mathf.SmoothStep(0,1,(near+48)/15) * (1-Mathf.SmoothStep(0,1,(near+22)/14));
                path.z = Mathf.Lerp(path.z,strike-.283f,brakeEarly);

                footwork = new Vector2(at - take.contact, strike - path.z);
                // 회수할 때 몸이 발보다 먼저 뒤로 빠져 무릎이 잠기지 않도록 골반을 안쪽에 남긴다.
                float brake = Beat(at, take.contact + 25, take.contact + 37, take.contact + 46);
                float plant = Beat(at, take.contact + 37, take.contact + 51, take.Last - 8);
                load.y += -.058f * brake + .043f * plant;
                load.z += .065f * brake + .186f * plant;
                // 창을 밀기 직전 먼저 발을 싣고, 회수는 몸통이 뒤로 빠지기 전에 뒤꿈치부터 가볍게 풀어 준다.
                float delta = at - take.contact;
                float sink = Beat(delta, -16f, -6f, -.5f);
                float release = Beat(delta, 3f, 9.3f, 16f);
                load.z += .086f * sink + .052f * release;
                load.y += .019f * sink - .045f * release;
                // 팔꿈치를 반 박자 먼저 풀고 끝점은 원본 프레임에 남긴다.
                poseFrame += 1.17f * Beat(delta, -26, -18, -11) + 1.44f * Beat(delta, -12, -7, -1.5f)
                           - .51f * Beat(delta, -5, -2, 0)
                           - .54f * Beat(delta, 0, 7.5f, 16);
            }
            if (Slinging && take.release > 0)
            {
                // 등과 어깨가 골반을 따라가는 작은 시간차를 원본 클립에 더한다.
                float stoneAge=at-take.release;
                poseFrame += .52f*Beat(stoneAge,-28,-21,-13) + .94f*Beat(stoneAge,-14,-8,0)
                            - .66f*Beat(stoneAge,0,7,16);
            }
            float fromGuard = at < blendIn ? GuardWeight(guardedStart) : 0;
            var travelClip = fromGuard > 0 ? art.special.clip : null;
            float travelTime = art.guardFrame / FishmanArt.FramesPerSecond;
            activePose?.Travel(take, at, travel, ref path, ref travelClip, ref travelTime, ref fromGuard, ref weight);
            if (skipWeight > 0 && evade)
            {
                travelClip = evade;
                travelTime = EvadeTime;
                fromGuard = 1;
                weight = 1 - skipWeight;
            }
            if (stab > 0 && recovery && at < take.contact + 18)
            {
                // 2타의 반동에서 1타 뒤의 회수 자세로 0.3초 동안 넘어간다.
                float age = at - take.contact;
                float mix = 1 - Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,18,age));
                float frame = Mathf.Min(take.Last,take.second + age);
                path = Vector3.Lerp(path,take.Travel(frame,travel),mix);
                travelClip = recovery;
                travelTime = frame / FishmanArt.FramesPerSecond;
                fromGuard = 1;
                weight = 1 - mix;
            }
            var offset = facing * (path * scale);
            offset.y = stage.GroundAt(source + offset) - source.y + (skipWeight > 0 ? SkipHeight : 0);
            view.SamplePresentation(travelClip, travelTime, fromGuard, take.clip,
                poseFrame / FishmanArt.FramesPerSecond, weight, offset);
            if (hands != null && !Casting && !(recipient && Mending))
                hands.Action(style, view.Facing, take, at, recipient, poseWeight * impactWeight * (1 - skipWeight));
            if (Mending && hands != null)
            {
                hands.MendBeat(view.Facing, take, at, recipient, recipient ? recipient.position : Aim(), boardBeat * poseWeight);
                // 피격 직후라도 다음 공격이 시작될 수 있다. 기존 공통 피격의 마지막 자세에서 준비로 연결한다.
                stance.Recover(false, at < 17, 0, true);
            }
            if (thrust && hands != null)
            {
                float pulse = Beat(at, take.contact - 12, take.contact, take.contact + 12);
                float kick = Beat(at, take.contact, take.contact + 6, take.contact + 22);
                if (take.second > 0)
                {
                    pulse += Beat(at, take.second - 13, take.second, take.second + 12);
                    kick += Beat(at, take.second, take.second + 7, take.second + 23);
                }
                float engage = Mathf.SmoothStep(0, 1, Mathf.Min(at / 10f, (take.Last - at) / 14f));
                float delay = Beat(at, take.contact - 6, take.contact + 4, take.contact + 19);
                if (take.second > 0) delay += Beat(at, take.second - 5, take.second + 3, take.second + 20);
                hands.Thrust(view.Facing, tip, style == Move.Double, pulse, kick, delay, engage * poseWeight);
                if (Coupled || Braced)
                {
                    float age = at - take.contact;
                    float gap = take.second > 0 ? take.second - take.contact : 0;
                    float linger = gap>0 ? Beat(age,10,25,gap-12) : 0;
                    bool secondStroke = gap > 0 && age > gap * .5f;
                    if (secondStroke) age -= gap;
                    bool shortDraw = secondStroke && thrusts > stab + 2;
                    bool closing = secondStroke && thrusts > 2 && thrusts == stab + 2;
                    hands.Sequence(view.Facing, tip, Coupled, age, engage * poseWeight, linger, secondStroke, shortDraw, closing);
                }
            }
            if (tip && !recipient && take.contact >= 0) AimSpear(at);
            at = signalFrame;
            Accents(at);
            if (Shielded && hands != null)
            {
                hands.Wall(view.Facing,take,at,shieldDrive * poseWeight);
                stance.Recover(false, at < 17, 0, true);
            }
            if (Inflating) stance.Recover(false, at < 20, 0, true, rush:true);
            if (Coupled && thrust) stance.Recover(false, at < 17, 0, true);
            if (Braced && thrust && hands != null)
            {
                var enter = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(12, 31, at));
                var exit = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(88, 103, at));
                float arc = enter > 0 ? Beat(at, 0, 11, 31) : Beat(at, 88, 109, take.Last);
                hands.CarrySpear(view.Facing, tip, Breath, Mathf.Max(enter, exit) * poseWeight,
                    gripHeight, spearSpan, arc, enter > 0, true, at - take.contact);
                stance.Recover(false, at < 17, 0, true);
            }
            if (Slinging && hands != null)
            {
                hands.PitchStone(slingDrive * poseWeight * (1 - skipWeight), view.Facing, at - take.release);
                stance.Recover(false, at < 17, 0, true, true);
            }
            if (Casting) stance.Recover(false, at < 48, 0, true, true, true);
            var shift = Hold(releaseHold, true, at);
            if (Javelin)
            {
                // 창은 바로 날아가고, 빈손만 팔의 관성을 따라 뒤늦게 접는다.
                float age = at - take.release;
                float armTime = age - 1.35f * lanceStride * Beat(age, 0, 12, 26);
                hands?.Lance(view.Facing, castPoint, Breath, armTime, Mathf.Max(held, Mathf.SmoothStep(0,1,at/17))
                    * Mathf.SmoothStep(0,1,(take.Last-at)/21f), poseWeight, releaseStyle);
                stance.Recover(false,at < 17,0,true,true);
                if (at < 21) hands?.SeatLance(castPoint);
            }
            else if (castPoint)
                hands?.Throw(view.Facing, castPoint, at, take.release, poseWeight);
            if (Inflating && take.contact>=0) stance.RollShell(at-take.contact, rushWeight, spread, air);
            FishmanEffects.Flight flight = default;
            if (take.release >= 0 && projectile)
            {
                if (droplet)
                {
                    float squeeze = Beat(at, take.release - 29, take.release - 8, take.release + 1);
                    float open = Mathf.SmoothStep(.86f, 1f, Mathf.InverseLerp(take.release - 9, take.release + 4, at));
                    projectile.localScale *= open - .071f * squeeze;
                }
                if (droplet && !draining)
                {
                    // 일반 물탄은 짧고 작은 물살로, 마나 소모는 크게 둥근 예고를 유지한다.
                    float weightShot = Mathf.SmoothStep(0, 1, at / 15f);
                    projectile.localScale *= 1 - .27f * weightShot;
                }
                if (Casting)
                {
                    // 보조 손이 물결을 감쌀 때 생기는 팽창만 줄인다. 날아갈 때는 진행 방향으로 늘린다.
                    float swell = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(art.prepareFrame - 1, take.release - 2, at));
                    float stream = Beat(at, take.release, take.release + 6, take.contact);
                    float flatten = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(take.contact - 5, take.contact, at));
                    projectile.localScale *= 1f - .337f * swell + .15f * stream + .069f * flatten;
                }
                Fly(at);
                if (at >= take.release)
                    flight = new FishmanEffects.Flight(Local(flightStart), take.target + adjustment,
                        ArcHeight, Mathf.InverseLerp(take.release, take.contact, at),
                        droplet ? (draining ? .79f : .62f) : Slinging ? .72f : 1f, style);
            }
            DrawWake(at);
            if (recipient && healingTarget && healingTarget.view && healingTarget.chest && hands != null)
            {
                // 이동하는 아군의 실제 상체를 따라간다. 팔 동작과 실제 회복 판정은 원래 시계를 쓴다.
                if (mendCurrent && (!tideCamera || !tideCamera.isActiveAndEnabled))
                    tideCamera = Camera.main;
                if (mendCurrent && tideCamera && tide && stage.ReducePatternMotion?.Invoke() != true)
                    tide.Schedule(mendCurrent, tideCamera, at - take.contact, hands, staff,
                        healingTarget.chest, healingTarget.view.Facing, scale, healingTarget);
                else
                    effects.Mend(take, at, staff ? FishmanTide.Jewel(staff) : hands.SendPoint, healingTarget.chest.position,
                        healingTarget.view.Facing.forward, scale);
            }
            else effects.Draw(take, at,
                Casting && at >= take.release ? Space : FlowSpace(shift, releaseHold), adjustment, false, flight, Casting,
                wake && (Coupled || Slinging || Javelin || Inflating) && stage.ReducePatternMotion?.Invoke() != true);
            if (Inflating && take.contact>=0 && marshDust && stance != null)
            {
                float dt = at - take.contact;
                if (!tideCamera || !tideCamera.isActiveAndEnabled) tideCamera = Camera.main;
                if(dt < 40)
                {
                    var surface=stance.ShellPad;
                    if(dt>=7.5f && dt<11.5f && stance.TryGetFooting(out var leadSole,out _))
                        surface=leadSole;
                    effects.ShellTrace(marshDust,tideCamera,dt,surface,stance.ShellGap,facing,scale);
                }
                else if(dt>=40 && dt<62 && stance.TryGetFooting(out _,out var b))
                    effects.Silt(marshDust,tideCamera,dt-40,b,facing,scale,.73f,true);
            }
            else if (Coupled && thrust && marshDust && stance != null)
            {
                float front = at-take.contact+9;
                float catchUp = take.second>0 ? at-take.second+6 : -1;
                float age = catchUp>=0?catchUp:front;
                if(age>=0 && age<19 && stance.TryGetFooting(out var lead, out var support))
                {
                    if (!tideCamera || !tideCamera.isActiveAndEnabled) tideCamera = Camera.main;
                    effects.Silt(marshDust,tideCamera,age,lead,facing,scale,catchUp>=0?.69f:.83f,false);
                }
            }
            else if (Slinging && marshDust && stance != null)
            {
                float land = at - (take.release - 6f);
                if (land >= 0 && land < 25f && stance.TryGetFooting(out _,out var lead))
                {
                    if (!tideCamera || !tideCamera.isActiveAndEnabled) tideCamera = Camera.main;
                    effects.Silt(marshDust,tideCamera,land,lead,facing,scale,.86f,false);
                }
            }
            else if (Shielded && marshDust && stance != null)
            {
                float stamp = take.contact < 0 ? take.Last*.61f : take.contact - 11f;
                bool home = take.contact >= 0 && at >= take.contact+43f;
                float age = at - (home ? take.contact + 43f : stamp);
                if (age >= 0 && age < 25f && stance.TryGetFooting(out var a, out var b))
                {
                    if (!tideCamera || !tideCamera.isActiveAndEnabled) tideCamera = Camera.main;
                    if (take.contact < 0 && hands != null && hands.TryKnock(out var edge))
                        effects.Knock(marshDust, tideCamera, age, edge, facing, scale);
                    effects.Silt(marshDust,tideCamera,age,home ? b : a,facing,scale,
                        take.contact < 0 ? 1 : home ? .76f : .88f, home);
                }
            }
            else if (take.contact < 0 && (style == Move.Spike || style == Move.Taunt))
            {
                float brace = art.guardFrame > 0 ? art.guardFrame : take.Last * .61f;
                float planted = at - brace;
                if (planted >= 0 && planted < 21 && stance != null && stance.TryGetFooting(out var a, out var b))
                    effects.Plant(art.attack, planted, a, b, facing, scale, style == Move.Spike);
            }
            if (marker >= 0 && at == marker && last < marker)
            {
                if (chips != null && contact != null && take.release >= 0 && CanSpray())
                {
                    var hit = Space.MultiplyPoint3x4(take.target + adjustment);
                    chips.Break(hit, hit - flightStart, scale, guard);
                }
                if (recipient && healingTarget) healingTarget.inhale = 32;
                bool repeat = first && again;
                if (first) paired = repeat;
                first = true;
                waiting = false;
                var apply = contact;
                contact = null;
                if (repeat)
                {
                    again = linked = false;
                    stab++;
                    at = take.contact;
                }
                apply?.Invoke();
                if (!Playing) return;
            }
            // 도발을 보고 난 뒤 다음 동료가 출발한다. 피해나 코어의 타격 시간은 바꾸지 않는다.
            if (take.contact < 0 && at >= (Shielded ? take.Last * .61f + 6 : take.Last * .43f))
                waiting = false;
            last = at;
            if (Coupled && thrust && paired && first)
            {
                // 60Hz 기준 2타는 27프레임, 3타는 23, 4타는 20. 진입과 마지막 복귀에는 적용하지 않는다.
                if (at == take.contact) cycleAge = 0;
                cycleAge += step;
                float phase = Mathf.Clamp01(cycleAge / ThrustInterval);
                float next = Mathf.Lerp(take.contact, take.second, ThrustCycle.Evaluate(phase));
                step = next - at;
            }
            else if (Coupled && thrust)
            {
                float mid = at + step*.5f;
                float age = mid-take.contact;
                bool pair = take.second > take.contact;
                float lastHit = pair ? take.second : take.contact;
                float settle = mid-lastHit;
                // 첫발을 내딛고 창을 뻗은 뒤, 방패에 중심을 남겨 다음 찌르기를 준비한다.
                float stride = .18f*Beat(mid,8,23,37) + .22f*Beat(age,-17,-7,-1);
                float check = Beat(age,-1,2.8f,10f);
                float rhythm = 1f + spearDrive*stride - .29f*check;
                if (pair)
                {
                    if (thrusts > 2) rhythm -= .075f * Beat(settle, 0, 4, 14);
                    rhythm += .22f*Beat(settle,-12,-4,-.5f) - .28f*Beat(settle,-1,3,11);
                }
                rhythm += .48f*Beat(settle,10,34,68);
                step *= rhythm;
                float left = (first && pair ? take.second : take.contact) - at;
                if (left>0 && left<step*2.4f)
                    step = left / Mathf.Clamp(Mathf.RoundToInt(left/step),1,3);
            }
            if (Braced && thrust && spearDrive > 0)
            {
                // 하나의 시간축으로 다가가기, 관통점, 반동과 원위치 복귀를 평가한다.
                float mid = at + step * .5f;
                float rush = Beat(mid, 12f, 29f, 47f);
                float drive = Beat(mid, 31f, take.contact - 9f, take.contact);
                float collect = Beat(mid, take.contact + 8f, take.contact + 25f, take.Last - 5f);
                step *= 1 + spearDrive * (.63f * rush + drive + .47f * collect);
            }
            if (Casting)
            {
                float mid = at + step * .5f;
                float gather = Beat(mid, 1, 22, art.prepareFrame);
                float press = Beat(mid, take.release - 14, take.release - 6, take.release);
                float flightBeat = Beat(mid, take.release, take.release + 6, take.contact);
                float rest = Beat(mid, take.contact + 8, take.contact + 48, take.Last - 8);
                step *= 1 + tideCast * (.68f * gather + .24f * press + .52f * flightBeat + 1.96f * rest);
            }
            if (Mending)
            {
                float mid = at + step * .5f;
                float cue = take.contact;
                float drive = recipient
                    ? .17f * Beat(mid, 3, 41, cue - 25) + .20f * Beat(mid, cue + 10, cue + 54, take.Last - 4)
                    : .36f * Beat(mid, 5, cue - 21, cue - 9) + .52f * Beat(mid, cue + 10, cue + 33, take.Last - 8);
                step *= 1 + boardBeat * drive;
            }
            if (Shielded)
            {
                float mid = at + step*.5f;
                // 도발은 공격 대기가 짧아서 다른 아군이 달려 나오기 전에 판자를 울린다.
                float drive = take.contact >= 0
                    ? .52f*Beat(mid,5,23,35) + .59f*Beat(mid,61,80,113)
                    : 2.09f*Beat(mid,9,26,67) + 1.46f*Beat(mid,9,44,77)
                        + .31f*Beat(mid,62,71,89) + .59f*Beat(mid,96,122,take.Last-3);
                step *= 1 + shieldDrive*drive;
            }
            if (Inflating && !recipient)
            {
                float mid = at+step*.5f;
                float dt = mid-take.contact;
                // 몸을 말 때 잠시 낮아지고 부딪힌 뒤 눌렸다가 뒷발로 버티면서 일어난다.
                float pace = take.contact >= 0
                    ? -.24f*Beat(dt,-47,-35,-22) + .15f*Beat(dt,-24,-11,-2)
                        - .48f*Beat(dt,-3,2,10) - .19f*Beat(dt,6,14,21)
                        + .09f*Beat(dt,21,31,45) - .12f*Beat(dt,41,47,62)
                    : .10f*Beat(mid,6,24,41) - .19f*Beat(mid,38,57,76) + .09f*Beat(mid,82,108,take.Last-3);
                step *= 1f + rushWeight*pace;
            }
            if (Javelin && take.release >= 0)
            {
                float dt = at + step*.5f - take.release;
                if (at < take.release)
                {
                    float gather = Beat(dt,-48,-23,-10);
                    float drive = Beat(dt,-14,-5,0);
                    step *= 1f + lanceStride * (-.16f*gather+.21f*drive);
                    float left = take.release - at;
                    if (left < step*2.4f) step = left/Mathf.Clamp(Mathf.RoundToInt(left/step),1,3);
                }
                else if (at < take.contact)
                {
                    // 창은 손에서 빠르게 벗어나지만 몸을 일으키는 회수까지 가속하지 않는다.
                    float left = take.contact-at;
                    float speed = step*(1f+.23f*lanceStride);
                    step = left / Mathf.Max(1, Mathf.RoundToInt(left/speed));
                }
                else
                    step *= 1f + lanceStride * (-.20f*Beat(dt,12,22,33) + .14f*Beat(dt,34,56,77));
            }
            if (Slinging && stoneTempo > 0 && take.release >= 0)
            {
                // 앞발이 닿은 뒤 어깨가 풀리며 가속하고, 빈손이 몸을 가로지를 때 다시 감속한다.
                var speed = volley ? VolleySpeed : PitchSpeed;
                float dt = at - take.release;
                float mid = dt + step * .5f * Mathf.Lerp(1f, speed.Evaluate(dt), stoneTempo);
                step *= Mathf.Lerp(1f, speed.Evaluate(mid), stoneTempo);
                float next = at < take.release ? take.release : at < take.contact ? take.contact : take.Last;
                float left = next-at;
                if (left>0 && left<step*2.25f)
                    step = left/Mathf.Clamp(Mathf.RoundToInt(left/step),1,3);
            }
            elapsed = at + step;
            if (at < take.Last) return;
            view.Facing.rotation = facing;
            waiting = paired = false;
            take = null;
            contact = null;
        }
    }
}
