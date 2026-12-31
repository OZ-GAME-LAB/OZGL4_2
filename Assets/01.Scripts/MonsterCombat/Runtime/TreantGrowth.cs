using System;
using UnityEngine;
using static UnityEngine.Mathf;
using static OZGL4.Monsters.TreantRole;

namespace OZGL4.Monsters
{
    public enum TreantRole { None, Knuckle, Ward, Sap = 4, Root, Husk, Edge, Hook }

    // 몸통, 팔다리와 뼈대는 원본을 쓴다. 껍질과 가지 한 벌만 같은 뼈에 붙여서 키운다.
    [DefaultExecutionOrder(75), DisallowMultipleComponent, RequireComponent(typeof(MonsterUnit))]
    public sealed partial class TreantGrowth : MonoBehaviour
    {
        public TreantRole role;
        bool Vines => TreantTurn.Binds(role);
        bool Protector => TreantTurn.Protects(role);
        public SkinnedMeshRenderer leftRoots, rightRoots;
        public SkinnedMeshRenderer body, bark, leaves;
        public Transform pelvis, leftFoot, rightFoot, leftPalm, rightPalm;
        public AnimationClip strike, heavy, prepare, mend;
        public AnimationClip tuck, offhand;
        public BossPhaseAsset leap;
        public TreantTravel travel;
        public AudioClip growSound, releaseSound, crackSound, swingSound, landSound;
        public AudioClip signature, clasp;
        public TreantSoles soles;
        public AudioClip[] rind;
        AudioClip edgeCut, edgeShort;
        int shell, touch;
        int woundFrame = -1;
        internal bool ItemWound => woundFrame == Time.frameCount;
        internal bool HoldingImpact { get; set; }
        internal bool AwaitingContact => HoldingImpact && (move == null || !impact);
        internal bool HasPresenter { get; private set; }
        internal int Slot { get; private set; }
        internal bool IsMoving => move != null && isActiveAndEnabled;

        ChaTierView stage;
        MonsterAppearance model;
        MonsterUnit unit;
        TreantTurn turn;
        MonsterActionResolver.Step move;
        Action hit;
        Collider victim;
        MonsterUnit recipient;
        bool quiet, wind, impact, prepared, thornCue;
        bool plantedCue, pulledCue;
        // 테스트 전투에는 보스의 동작 줄이기 콜백이 없다. HUD가 연결된 뒤에도 현재 설정을 읽는다.
        bool ReduceMotion => stage.CombatAudio && stage.CombatAudio.reduceMotion;
        float desired, shown, starting, age, change, length, contactTime, windTime;
        int waiting, seenRound;
        Vector3 direction;

        internal void Bind(ChaTierView owner, TreantTurn battle, int slot, MonsterUnit actor, MonsterAppearance view)
        {
            stage = owner;
            model = view;
            turn = battle;
            unit = actor;
            Slot = slot;
            HasPresenter = true;
            seenRound = battle.Round;
            shell = battle.Bark(slot);
            touch = slot;
            woundFrame = -1;
            hasFootprints = false;
            quiet = ReduceMotion || owner.ReducePatternMotion?.Invoke() == true;
            foreach (var clip in new[] { strike, heavy, prepare, mend, tuck, offhand })
                if (clip) view.AddPresentationClip(clip);
            if (role == Edge)
            {
                // 보스가 쓰는 짧은 휘두름과 나무가 공기를 가르는 소리를 준비한다.
                if (!edgeCut) edgeCut = Resources.Load<AudioClip>("GameLab/Boss/Beats/Tail");
                if (!edgeShort) edgeShort = Resources.Load<AudioClip>("GameLab/Boss/Beats/CastBark");
            }
            BindHands();
            SetGrowth(turn.Growth(slot));
            desired = shown;
            PrepareEffects();
            FindAdornments();
            leafHeight = float.NaN;
            ColourBark();
            PrepareSplinters();
            SetBreeze();
        }

        internal void Unbind()
        {
            if (model && model.ActionFeet == feet) model.ActionFeet = null;
            EndTransit();
            ClearBursts();
            if (role == Sap)
            {
                FillTrunk(0);
                CoatTrunk(Vector4.zero);
            }
            HideHabitat();
            HasPresenter = HoldingImpact = false;
            move = null;
            hit = null;
            Carry = null;
            turn = null;
            stage = null;
            waiting = 0;
        }

        // 조준과 실제 사용은 같은 상태를 읽고, 모델과 소리는 해당 타격이 닿은 뒤에만 갱신한다.
        internal int AfterItem(Action<Action> atImpact, bool wounded, MonsterUnit target)
        {
            if (!HasPresenter || !isActiveAndEnabled) return 0;
            if (unit.IsDead)
            {
                if (wounded && shown > .064f && chips != null)
                    atImpact(() => { if (this && HasPresenter && isActiveAndEnabled) Splinter(true); });
                return 0;
            }
            float next = turn.Growth(Slot);
            var captured = turn.Held(Slot);
            int absorbed = Max(0, shell - turn.Bark(Slot));
            shell = turn.Bark(Slot);
            if (waiting == 0 && captured == hostage && Approximately(next, desired) && !wounded && absorbed == 0)
            {
                // 같은 프레임의 두 번째 공격은 동료의 뿌리가 전부 막을 수도 있다.
                if (target == unit) atImpact(() => { if (this) woundFrame = -1; });
                return 0;
            }
            if (absorbed > 0 && Protector && waiting == 0 && !Guarding && target && target != unit)
                ReachFor(target);
            waiting++;
            atImpact(() =>
            {
                if (!this || !HasPresenter || !isActiveAndEnabled) return;
                waiting = Max(0, waiting - 1);
                woundFrame = wounded ? Time.frameCount : -1;
                if (wounded && absorbed == 0 && rind is { Length: > 0 })
                    Accent(rind[touch++ % rind.Length], .58f);
                if (absorbed > 0 && Protector && target && target != unit) Cover(target);
                if (wounded || absorbed > 0) Splinter(next < .01f);
                Catch(captured);
                Shift(next);
            });
            return absorbed;
        }

        void SetGrowth(float amount)
        {
            shown = Clamp01(amount);
            if (role == Sap) FillTrunk(shown);
            if (!bark) return;
            // 덩굴목의 성장 부위는 손가락 자체다. 이전 손등 갈퀴는 이중으로 그리지 않는다.
            bark.enabled = shown > .008f && !Joined;
            if (!bark.enabled) return;
            bark.SetBlendShapeWeight(0, shown * 100);
            // 뻗을 때와 거둘 때만 휘고 땅을 짚으면 원래 모양으로 돌아온다.
            if (Vines && bark.sharedMesh.blendShapeCount > 1)
                bark.SetBlendShapeWeight(1, quiet ? 0 : 400 * shown * (1 - shown));
        }

        void Shift(float next)
        {
            if (Approximately(next, desired)) return;
            bool breaks = next < desired && next < .01f;
            if (Vines && next > desired && move == null) pulledCue = false;
            starting = shown;
            desired = next;
            change = 0;
            if (next > starting)
            {
                float gain = role switch
                {
                    Hook => next < 1 ? .21f : .4f,
                    Root => .54f,
                    Sap => next < 1 ? .3f : .42f,
                    _ => .46f
                };
                // 손에 감길 때는 Snatch의 잠금음이 성장을 대신한다.
                if (!Vines || hostage == null || quiet || next < .99f) Accent(growSound, gain);
                Bloom();
            }
            else if (breaks && role is Ward or Husk or Edge or Knuckle)
            {
                Accent(crackSound, role is Edge or Knuckle ? .64f : .58f);
                Split();
            }
            else if (role is Root or Hook or Sap)
            {
                if (role == Sap && !turn.Spilt(Slot)) return;
                // 찌른 뒤 자연히 접힐 때만 이미 들린 회수음을 생략한다.
                if (!(Vines && pulledCue && next == 0 && starting <= TreantTurn.OpenRoots &&
                      !turn.Interrupted(Slot) && !unit.IsDead && move == null))
                    Accent(releaseSound, role == Sap ? .71f : .32f);
                pulledCue = false;
                Shed();
            }
            else if (role is Ward or Husk)
            {
                Accent(landSound, .32f);
                Chip();
            }
        }

        void Grow()
        {
            if (Approximately(shown, desired)) return;
            float duration = desired < starting ? (desired < .01f ? .171f : .122f) : .438f;
            if (desired > starting)
            {
                if (role == Sap) duration = desired < .9f ? .797f : 1.036f;
                else if (Vines) duration = role == Hook ? .626f : .588f;
                else if (role == Edge) duration = desired < .8f ? .551f : .607f;
                else if (role == Husk) duration = .614f;
                else if (role is Ward or Knuckle) duration = .543f;
            }
            if (desired < starting)
            {
                if (role == Sap) duration = turn.Spilt(Slot) ? .486f : .592f;
                if (Vines) duration = .251f;
            }
            change = Min(1, change + Time.deltaTime / (quiet ? .092f : duration));
            float u = change * change * (3 - 2 * change);
            SetGrowth(Lerp(starting, desired, u));
        }

        // 꽃등목이 피격을 마치면 원본이 대기 자세로 섞이는 동안 양팔을 다시 샘플하지 않는다.
        const float SapRelease = .16f;
        float sapRest;

        void LateUpdate()
        {
            if (HasPresenter && stage) ShowSplinters();
            if (!HasPresenter || !stage || !model || !model.isActiveAndEnabled || model.Dying)
            {
                HideHabitat();
                return;
            }
            if (!stage.PlayingActions && waiting == 0 && !HoldingImpact && !unit.IsDead)
            {
                RefreshMotion(ReduceMotion || stage.ReducePatternMotion?.Invoke() == true);
                seenRound = turn.Round;
                shell = turn.Bark(Slot);
                Catch(turn.Held(Slot));
                Shift(turn.Growth(Slot));
            }
            Grow();
            Snatch();
            if (Vines) EaseGrip();
            if (role == Sap)
            {
                if (move != null || unit.IsDead || stage.PlayingEntrances || model.IsGroggy) sapRest = 0;
                else if (model.Reacting)
                {
                    sapRest = SapRelease;
                    crownReturn = MoveTowards(crownReturn, 0, Time.deltaTime * 3.6f);
                }
                else sapRest = Max(0, sapRest - Time.deltaTime);
            }
            // 기절은 풀렸어도 취약은 한 턴 더 남는다. 다시 보호할 수 있다면 수호목도 일어난다.
            if (model.IsGroggy && (IsMoving || Protector && !turn.Resting(Slot) && !stage.PlayingActions))
                model.SetGroggy(false);
            if (!stage.PlayingEntrances && !model.IsGroggy && !model.Reacting)
            {
                if (move != null) Perform();
                else if (Vines && steal < 1) LiftItem();
                else if (Protector && Guarding) CatchBlow();
                else if (role == Sap && shown > .001f && sapRest <= 0) CrownPose();
                else SeatSoles();
            }
            else if (role == Sap)
            {
                // 피격은 원래 동작으로 받되 가지를 갑자기 접지 않는다. 꺾인 줄기만 꽃잎보다 늦게 내려온다.
                if (model.Reacting && !stage.PlayingEntrances && !unit.IsDead && !model.IsGroggy && shown > 0)
                    LiftBranches(1, true);
                else crownReturn = 0;
            }
            HoldContact();
            if (move == null) SettleGround();
            if (Vines)
            {
                TendRoots();
                if (plantPending) PlantRoots();
            }
            else if (role == Edge) RestEdge();
            SwayLeaves();
            LightGrain();
            TickEffects();
            TickBursts();
        }

        internal void Begin(MonsterActionResolver.Step ticket, Collider hero, MonsterUnit ally, bool reduced, Action impactCallback)
        {
            victim = hero;
            move = ticket;
            recipient = ally;
            RefreshMotion(reduced || ReduceMotion);
            hit = impactCallback;
            wind = impact = prepared = stepped = thornCue = false;
            plantedCue = pulledCue = plantPending = false;
            age = 0;
            direction = Vector3.ProjectOnPlane(Destination - transform.position, Vector3.up).normalized;
            Shift(ticket.Growth);
            PlanAction(ticket.Action.key == MonsterActionKey.HeavyAttack, !ticket.Strike);
        }

        static float Ease(float a, float b, float t) => SmoothStep(0, 1, InverseLerp(a, b, t));
        bool FastAction => Time.timeScale * stage.ActionSpeed > 1.76f;

        // 땅속으로 가는 뿌리와 씨앗·수액이 날아가는 동안에는 발사 시점의 실제 시간을 쓴다.
        // 근접과 방어도 회복은 접촉, 원거리는 발사 전과 명중 후를 공통 배속 기준으로 삼는다.
        float ActionStep(float dt)
        {
            // 가시가 땅으로 돌아갈 때까지는 팔과 지면이 같은 시계를 쓴다.
            if (Vines && !quiet && prepared && age < uprootAt) return dt;
            if (!CloseStrike && prepared && !impact) return dt;
            float until = (CloseStrike || impact ? contactTime : windTime) * length - age;
            return stage.MotionStep(until, dt);
        }

        void Perform()
        {
            bool frozen = model.HoldingRiposte;
            if (!frozen) age = Min(length, age + ActionStep(Time.deltaTime));
            float u = Clamp01(age / length);
            bool heal = move.Action.key == MonsterActionKey.Heal;
            bool big = move.Action.key == MonsterActionKey.HeavyAttack;
            // 배속이 빨라도 첫 타격 프레임은 원본 클립의 해당 키에서 표시한다.
            float sample = !impact && u >= contactTime ? contactTime * length :
                !prepared && route != TreantTravel.Wheel && u >= windTime ? windTime * length : age;
            SampleAction(sample);
            StepDust(sample);
            // 회복음에서 물방울이 맺히는 약 0.4초 지점을 수액이 닿는 순간에 맞춘다.
            float untilHit = (contactTime - u) * length;
            // 손날은 짧게 스친다. 3배속에서는 긴 낙하음의 중심이 타격 뒤에 오므로 짧은 바람을 쓴다.
            bool cut = Sweeping && edgeCut;
            bool quick = !cut && role == Edge && FastAction && edgeShort;
            // 검과 같은 방식으로 타격 직전에 원래 속도로 돌아오는 시간을 뺀다.
            float lead = .148f * Time.timeScale;
            lead += Max(0, stage.ActionSpeed - 1) * Max(0, lead - .096f);
            // 발바닥이 닿는 순간과 나무가 꽂히는 마찰음을 원음의 앞 여백만큼 앞당긴다.
            float untilPlant = windTime * length - age;
            bool sped = Time.timeScale > 1.76f;
            if (!plantedCue && !frozen && !quiet && (Footfall || Vines) &&
                untilPlant <= (Footfall ? .084f : .05f) * Time.timeScale)
            {
                plantedCue = true;
                if (Footfall) Accent(landSound, .4f);
                else if (!sped && rind is { Length: >= 3 })
                    Accent(rind[role == Root ? 1 : 2], role == Root ? .27f : .23f);
            }
            bool playWind = heal ? untilHit <= .406f * Time.timeScale
                : Vines && sped ? untilHit <= (role == Root ? .135f : .157f) * Time.timeScale
                : cut || quick ? untilHit <= lead
                : u >= windTime * (Vines ? .91f : .76f);
            if (!wind && playWind)
            {
                wind = true;
                if (cut) Accent(edgeCut, .397f);
                else if (quick) Accent(edgeShort, big ? .463f : .323f);
                else if (Footfall)
                {
                    if (!sped) Accent(signature, .32f);
                    if (quiet) Accent(landSound, .28f);
                }
                else if (!Raising && (!Ram || !FastAction))
                    Accent(heal ? landSound : swingSound, heal ? .77f : Ram ? .293f : big ? .53f : .37f);
            }
            if (!prepared && u >= windTime)
            {
                prepared = true;
                if (!CloseStrike) Cast(heal);
                if (Raising && move.RestoredBark > 0 && !quiet && !FastAction)
                    Accent(riseSound, .254f);
            }
            // 두 갈래 가시가 닿을 때 기존 관통음의 짧은 마찰이 겹친다. 지나간 소리는 뒤늦게 붙이지 않는다.
            if (!thornCue && role == Hook && big && signature && untilHit > 0 && untilHit <= (sped ? .099f : .086f) * Time.timeScale)
            {
                thornCue = true;
                Accent(signature, .517f);
            }
            if (!impact && u >= contactTime)
            {
                impact = true;
                if (Raising) RaiseWall();
                else Land(heal, big);
                hit?.Invoke();
                if (move.Fracture > 0)
                {
                    Splinter(true);
                    Shift(0);
                }
            }
            if (Vines && impact && !frozen)
            {
                if (!quiet && !pulledCue && age >= uprootAt - (sped ? 0 : .08f))
                {
                    pulledCue = true;
                    Accent(releaseSound, sped ? .2f : .268f);
                }
                // 첫 공격을 거두면서 긴 손이 자란다. 예고할 물건이 있을 때는 배속과
                // 무관하게 성장 동작을 마친 뒤 턴을 넘긴다. 별도 입력 잠금은 쓰지 않는다.
                if (turn.Round != seenRound && turn.Waiting(Slot) && (quiet || age >= uprootAt))
                {
                    Shift(TreantTurn.OpenRoots);
                    if (u >= 1 && !Approximately(shown, TreantTurn.OpenRoots)) return;
                }
            }
            if (u >= 1 && !frozen)
            {
                if (model.ActionFeet == feet) model.ActionFeet = null;
                Arrive();
                move = null;
                hit = null;
            }
        }
    }
}
