using System.Collections;
using System.Collections.Generic;
using OZGL4.BattleCore;
using UnityEngine;

namespace OZGL4.Monsters
{
    internal enum MonsterCue
    {
        Swing, Ripple, Armor, Veil, Cleave, Stride, Branch, Roots, Wing, Gale, Frost, Bolt, Thunder,
        Roar, Ember, Land, HeavyLand, Heal, Charge, Ward, Weaken, Rally,
        Growth, Fault, Inhale, Ascend, Pilfer, Tide, Spray, Thrust, RiseWing
    }

    // 복제 씬에서 외형과 연출만 관리한다. 전투 상태는 변경하지 않는다.
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(BattleDemo))]
    public sealed class ChaTierView : MonoBehaviour
    {
        public Transform player, ground;
        internal bool PhaseTwo => current?.Encounter?.Boss != null;
        internal BossBeat PatternBeat { get; private set; }
        // Original breath and slam clips run outside PatternBeat.
        // Keep the identity that was committed, even if the next turn is already in the model.
        internal BossMove PlayingMove { get; private set; }
        internal MonsterActionKey? PlayingKey { get; private set; }
        internal DragonPlayback Airborne => dragon;
        internal float SpellFrame => spells?.Frame ?? 0;
        internal float SpellImpact => spells?.ImpactFrame ?? 0;
        internal bool ShowOffering => ReducePatternMotion != null && !Quiet;
        internal int BreathWave => dragon?.Wave ?? 1;
        internal float BreathLift => PlayingCharged && !Quiet ? dragon?.Framing ?? 0 : 0;
        internal bool PlayingCharged { get; private set; }
        internal Vector3 FlightAnchor { get; set; }
        // 판정이 다음 턴으로 넘어간 뒤에도 화면은 현재 처리할 무기를 가리킨다.
        internal BossAlly QueuedWeapon =>
            attacks.Count > 0 && attacks.Peek().ticket is { } next ? next.Ally : BossAlly.None;

        internal bool TailFollows => attacks.Count != 0 && attacks.Peek().ticket is { Move: BossMove.Dive, Part: 1 };
        internal float HatchAge { get; private set; } = -1;
        BossMoveArt moveArt;
        BernKnight bern;
        internal (BernBlow blow, Vector3 direction, bool summoned)? BernContact => bern ? bern.ContactNow : knights?.WeaponContact;
        internal AnimationClip HatchPose => moveArt ? moveArt.uncoil : null;
        int revealed;
        // Input stays locked across the phase cut. That lock must not shorten the next cast.
        internal GameLab.UI.UiRoot MotionUi { get; set; }
        internal float ActionSpeed => MotionUi ? MotionUi.AttackSpeed : 1f;
        internal float MotionStep(float untilHit, float dt) =>
            dt * GameLab.UI.BattlePace.Around(ActionSpeed, untilHit, dt);
        internal System.Func<bool> ReducePatternMotion;
        bool Quiet => ReducePatternMotion?.Invoke() == true;

        // Read the same fracture curve as TreantGround. A riposte can hold the pose
        // mid-strike, so the returning roots cannot run on a second timer.
        internal bool TreantReturn(out Vector3 foot, out float phase)
        {
            foot = default;
            phase = 0;
            if (spells == null || !activeView || !activeView.Facing ||
                !activeView.TryGetComponent<MonsterSpeedProfile>(out var profile) ||
                !profile.treantVfx || !profile.treantVfx.leaping) return false;
            var leap = profile.phaseAsset;
            float frame = spells.Frame;
            if (!leap || leap.fracture == null || frame < leap.landing || frame >= leap.fracture.Length - 1)
                return false;
            foot = activeView.Facing.position;
            int i = (int)frame;
            phase = Mathf.Lerp(leap.fracture[i], leap.fracture[i + 1], frame - i);
            return true;
        }

        // Only targets that can be interrupted must arrive before the player can act.
        // Held attacks (including rain) stay with their committed enemy action.
        bool FanningWings()
        {
            if (current == null || current.Finished || PlayingActions || Quiet) return false;
            var encounter = current.Encounter;
            return encounter?.Boss is { Move: BossMove.Wing } turn && !turn.Broken(encounter.Condition(0));
        }

        bool ArrivalPending()
        {
            if (current == null || current.Finished || revealed == current.Turn) return false;
            var turn = current.Encounter?.Boss;
            return turn != null && (turn.Spawns || turn.HasTargets && turn.Round > 1 &&
                (HasNewPet(1) || HasNewPet(2)));
        }

        bool HasNewPet(int slot)
        {
            var unit = demo.Stage.GetUnit(slot);
            return unit && !unit.IsDead && unit.TryGetComponent<BossCompanion>(out var member) && member.Arrived == current.Turn;
        }

        internal void RevealCompanions()
        {
            if (current == null || current.Finished) return;
            revealed = current.Turn;
            for (int i = 1; i < current.Enemies.Count; i++)
            {
                var unit = demo.Stage.GetUnit(i);
                if (unit && unit.TryGetComponent<BossCompanion>(out var member)) member.Reveal(Quiet);
            }
        }

        IEnumerator Perform(MonsterUnit actor, MonsterAppearance view, BossMove move, MonsterActionResolver.Step ticket)
        {
            if (bern && move.IsBern() && ticket != null)
            {
                PlayingMove = move;
                PlayingKey = ticket.Action.key;
                bool chain = attacks.Count > 0 && attacks.Peek().unit == actor && attacks.Peek().ticket?.Move == move;
                yield return bern.Perform(actor, ticket, chain, Quiet, Contact);
                while (counterSlot >= 0) yield return null;
                yield break;
            }
            if (!moveArt) moveArt = BossMoveArt.Load();
            if (!moveArt)
            {
                if (ticket == null) RevealCompanions();
                yield break;
            }
            // The resolver still commits one result per hit. Count only this cast's
            // uninterrupted run, since a lethal hit can truncate it at any point.
            int shots = 0;
            if (ticket is { Move: BossMove.Rain, Ally: BossAlly.None, RainCount: > 0 })
            {
                shots = 1;
                foreach (var next in attacks)
                {
                    if (shots >= ticket.RainCount || next.unit != actor ||
                        next.ticket is not { Move: BossMove.Rain, Ally: BossAlly.None } drop ||
                        drop.Part != ticket.Part + shots || drop.RainCount != ticket.RainCount) break;
                    shots++;
                }
            }
            else if (ticket is { Move: BossMove.Eclipse, Ally: BossAlly.None } && activeHit.HasValue)
            {
                shots = 1;
                foreach (var next in attacks)
                {
                    if (next.unit != actor || !next.hit.HasValue ||
                        next.ticket is not { Move: BossMove.Eclipse, Ally: BossAlly.None } ray ||
                        ray.Part != ticket.Part + shots) break;
                    shots++;
                }
            }
            var beat = new BossBeat(this, moveArt, actor, view, move, ticket, Quiet, Contact, shots,
                ReducePatternMotion != null ? current?.Encounter?.Boss : null);
            PatternBeat = beat;
            try
            {
                while (PatternBeat == beat && !beat.Done)
                {
                    yield return null;
                    if (PatternBeat != beat || !beat.NextDrop || counterSlot >= 0) continue;
                    var next = attacks.Dequeue();
                    activeHit = next.hit;
                    beat.FollowDrop(next.ticket);
                    if (activeHit.HasValue) StrikeStarting?.Invoke();
                }
                if (ticket == null) RevealCompanions();
                while (counterSlot >= 0) yield return null;
            }
            finally
            {
                if (actor && actor.TryGetComponent<BossCompanion>(out var member)) member.Queued = false;
                beat.ReleaseFlight();
                PatternBeat = null;
            }
        }


        // 12/18 전찬우 수정 · 개별 타격 직후 체력·방어도 보관
        // readonly Queue<(MonsterUnit unit, MonsterActionKey action, MonsterUnit recipient)> attacks = new();
        readonly Queue<(MonsterUnit unit, MonsterActionKey action, MonsterUnit recipient, PlayerHit? hit, MonsterActionResolver.Step ticket, bool flameAltar, BossMove pattern, bool mark)> attacks = new();
        readonly AttackMarker marker = new();
        FishmanMotion markedFish;
        internal readonly struct PlayerHit
        {
            internal readonly int hp, block, damage, fury;
            internal readonly bool guarded;
            internal readonly MonsterUnit attacker;
            internal PlayerHit(PlayerStatus status, int loss, MonsterUnit attacker, bool guarded, int fury)
            {
                this.attacker = attacker;
                this.guarded = guarded;
                this.fury = fury;
                hp = status.CurrentHp;
                block = status.CurrentBlock;
                damage = loss;
            }
        }
        PlayerStatus vitals;
        bool blocked;
        void RecordBlock(int amount, int _) => blocked = amount > 0;
        internal bool DirectHit => activeHit.HasValue && activeHit.Value.damage > 0;

        PlayerHit? activeHit;
        // 12/26 전찬우 · 방어 연출에 실제 공격자를 전달. AI 검토 시 사용자에게 공유.
        internal MonsterUnit IncomingAttacker => activeHit?.attacker;
        int pendingHits;
        // The boss stage can voice an authored action at the same sample as the
        // default accent. Ambient signals and phase transitions keep the common kit.
        internal System.Func<MonsterCue, bool> BossAccent;
        internal event System.Action<MonsterCue> Cued;
        internal bool PassedCue(MonsterCue cue) => (cues & (1u << (int)cue)) != 0;
        uint cues;

        // 클립의 해당 동작을 처음 지날 때만 재생한다. 반격 대기나 배속 전환으로 같은 시각을 다시 지날 수 있다.
        internal void Cue(MonsterCue cue, float frame, float beat, float lead = 0, bool audible = true)
        {
            uint bit = 1u << (int)cue;
            if ((cues & bit) != 0 || frame < Mathf.Max(1, beat - lead * Mathf.Clamp(Time.timeScale, .5f, 2.5f)))
                return;
            // 빠른 재생에서 건너뛴 소리도 시점은 지나갔다. 감속한 뒤에 뒤늦게 울리지 않게 한다.
            cues |= bit;
            if (audible && (PlayingKey == null || BossAccent?.Invoke(cue) != true))
                Cued?.Invoke(cue);
        }

        internal event System.Action<int> StanceShown;
        internal void RevealStance(int slot) => StanceShown?.Invoke(slot);
        internal event System.Action<PlayerHit> HitPresented;
        internal event System.Action<int, int, int> MonsterHealthPresented;
        internal event System.Action StrikeStarting; // 12/22 신영준 ·막기 타이밍 추가
        internal GameLab.UI.UiRoot CombatAudio { get; set; }
        internal GameLab.UI.InventoryLibrary EquipmentArt { get; set; }
        internal bool TracksForStone => Tracks(current) && current.Phase == BattlePhase.PlayerTurn;
        internal bool FishBusy
        {
            get
            {
                if (fishPlan == null) return false;
                foreach (var fish in school)
                    if (fish && fish.ReactionPending) return true;
                return false;
            }
        }
        internal bool PendingHits => pendingHits > 0;
        MonsterUnit onStage;
        // 전투 판정이 한 프레임에 끝나도 마지막 연타가 남아 있는 적은 예고를 유지한다.
        internal bool Presenting(MonsterUnit unit)
        {
            if (!unit || !PlayingActions) return false;
            if (onStage == unit) return true;
            foreach (var queued in attacks)
                if (queued.unit == unit) return true;
            return false;
        }
        internal bool Tracks(BattleController battle) =>
            current != null && current == battle && vitals && target && isActiveAndEnabled && (models.Count > 0 || knights != null);
        readonly Dictionary<MonsterUnit, (FishmanHands hands, ChaRoleMotion role, MonsterFooting.ActionIK feet)> models = new();
        MonsterSignals signals;

        readonly List<MonsterEntrancePlayer> entrances = new();
        readonly List<FishmanMotion> school = new();
        FishmanPattern fishPlan;
        int? beforeCounter;
        // 12/20 전찬우 · 각 몬스터의 그로기 진입과 회복을 실전 판정에 연결 · AI 검토 시 사용자에게 공유
        readonly List<(MonsterCondition state, System.Action<bool> show)> groggy = new();
        internal System.Action<System.Action> QueueItemContact { get; set; }
        MonsterAppearance activeView;
        readonly List<GameObject> defeats = new();
        ChaSpellView spells;
        DragonPlayback dragon;
        readonly List<BossPhasePlayback> phases = new();
        TreantGuardPlayback boss;
        MonsterMotion motion;
        Collider target;
        Coroutine playback;
        // 12/18 전찬우 수정 · 적 모션이 끝난 뒤 내 턴 안내
        // 후속 AI 인계 · 이 파일 검토 시 사용자에게 변경 내용과 이유 안내
        internal bool PlayingEntrances => entrances.Count > 0;
        Knights.KnightPlayback knights;
        internal bool PlayingActions => playback != null || (bern && bern.Pending) || knights?.Playing == true;

        internal void StartKnightStrike(MonsterUnit unit)
        {
            blocked = false;
            activeHit = new PlayerHit(vitals, 0, unit, false, current?.Pack?.Fury ?? 0);
            StrikeStarting?.Invoke();
        }
        internal event System.Action BossShiftStarting;
        internal event System.Action<float> BossShiftPosed;
        internal float BossShiftTime { get; private set; } = -1;
        BattleDemo demo;
        DragonFormation formation;
        BattleController current;

        void OnEnable()
        {
            demo = GetComponent<BattleDemo>();
            spells ??= new ChaSpellView(transform, models.Keys);
            if (!motion) motion = gameObject.AddComponent<MonsterMotion>();
            if (player) target = player.GetComponentInChildren<Collider>(true);
            if (player) vitals = player.GetComponent<PlayerStatus>();
            demo.BattleStarted += Bind;
            if (demo.Battle != null) Bind(demo.Battle);
        }

        void OnDisable()
        {
            demo.BattleStarted -= Bind;
            Unbind();
        }

        void Unbind()
        {
            marker.Restore();
            markedFish = null;
            knights?.Dispose();
            if (current?.Knights != null) current.Knights.Playback = null;
            knights = null;
            if (vitals) vitals.Damaged -= RecordBlock;
            if (fishPlan != null)
            {
                fishPlan.CounterStoneStarting -= ReserveCounter;
                fishPlan.CounterSpearStarting -= ReserveCounter;
            }
            fishPlan = null;
            beforeCounter = null;
            blocked = false;
            signals?.Clear();
            if (bern) bern.Unbind();
            bern = null;

            if (formation) formation.Clear();
            EndEntrances();
            // 12/20 전찬우 · 이전 전투의 모션 구독 해제 · AI 검토 시 사용자에게 공유
            foreach (var (state, show) in groggy) state.GroggyChanged -= show;
            signalPriority = 0;

            groggy.Clear();
            ReleaseRiposte();
            counterHits.Clear();
            QueueItemContact = null;
            if (current != null)
            {
                if (current.Pack!=null) current.Pack.RiposteQueued-=QueueRiposte;
                current.EnemyActed -= ShowAttack;
                current.EnemyDied -= ShowDefeat;
                if (current.Encounter?.Actors == this) current.Encounter.Actors = null;
            }
            foreach (var visual in defeats)
                if (visual) Destroy(visual);
            defeats.Clear();
            standing.Clear();
            current = null;
            foreach (var unit in models.Keys)
            {
                if (!unit) continue;
                unit.PresentationRequested -= QueueAction;
                if (unit.TryGetComponent<TreantGrowth>(out var tree)) tree.Unbind();
            }
            boss?.Dispose();
            boss = null;
            dragon?.Dispose();
            dragon = null;
            spells?.Cancel();
            foreach (var phase in phases) phase.Dispose();
            phases.Clear();
            BossShiftTime = -1;
            ReleaseFeet();
            foreach (var fish in school)
                if (fish) fish.Clear();
            school.Clear();
            models.Clear();
            // 12/18 전찬우 수정 · 전투 해제 시 진행 중인 적중 알림 취소
            activeHit = null;
            pendingHits = 0;
            if (playback != null) StopCoroutine(playback);
            playback = null;
            PlayingMove = BossMove.None;
            PlayingKey = null;
            PlayingCharged = false;
            attacks.Clear();
            onStage = null;
            PatternBeat?.ReleaseFlight();
            PatternBeat = null;
            revealed = 0;
            if (motion) motion.Cancel();
        }

        // 12/18 전찬우 수정 · 경사지의 개별 접지 높이
        internal float GroundAt(Vector3 point) => ground.position.y +
            (ground.TryGetComponent<Terrain>(out var terrain) ? terrain.SampleHeight(point) : 0f);

        internal Vector3 AdventurerHome { get; private set; }

        void Bind(BattleController battle)
        {
            Unbind();
            if (battle.Knights != null)
            {
                current = battle;
                knights = battle.Knights.Playback = new Knights.KnightPlayback(this,demo,battle.Knights);
                if (vitals) vitals.Damaged += RecordBlock;
                battle.EnemyActed += ShowAttack;
                return;
            }
            if (!ground) return;
            if (player) AdventurerHome = player.position;
            current = battle;
            if (battle.Encounter != null) battle.Encounter.Actors = this;
            foreach (var enemy in battle.Enemies)
            {
                var unit = demo.Stage.GetUnit(enemy.Slot);
                if (!unit || !unit.TryGetComponent<MonsterAppearance>(out var view)) continue;
                // view.SetGround(ground.position.y);
                float height = GroundAt(unit.transform.position);
                view.MotionStage = this;
                view.SetGround(height);
                view.IdlePhase = enemy.Slot switch { 1 => .34f, 2 => .69f, _ => 0f };
                var hands = view.TwoHandCast || (view.TryGetComponent<MonsterSpeedProfile>(out var p) &&
                    (p.Select(MonsterActionKey.Attack, 0)?.hands == true || p.Select(MonsterActionKey.Heal, 0)?.hands == true))
                    ? FishmanHands.Bind(view.Model) : null;
                var role = view.HasRoleMotion ? new ChaRoleMotion(view, unit.Type, view.Model) : null;
                unit.PresentationRequested += QueueAction;
                if (battle.Encounter?.Trees is { } trees && unit.TryGetComponent<TreantGrowth>(out var tree))
                    tree.Bind(this, trees, enemy.Slot, unit, view);
                BindGroggy(battle, enemy.Slot, unit, view);
                if (player) view.Face(player.position);
                if (unit.FormationSlot != null && unit.TryGetComponent<FishmanMotion>(out var fish))
                {
                    fishPlan ??= demo.EncounterPreview?.ItemTarget?.Fish;
                    fish.Bind(this, fishPlan, enemy.Slot);
                    school.Add(fish);
                }
                models[unit] = (hands, role, MonsterFooting.ActionIK.Bind(view.Model));
                var art = view.TryGetComponent<MonsterSpeedProfile>(out var layout) ? layout.dragonVfx : null;
                if (layout && layout.phaseAsset)
                    phases.Add(new BossPhasePlayback(this, enemy.Slot, unit, view, layout));
                if (unit.TryGetComponent<BernKnight>(out var knight))
                {
                    bern = knight;
                    bern.Bind(this, battle, view);
                }
                else if (art || unit.Grade == MonsterGrade.MidBoss)
                {
                    if (!formation) formation = gameObject.AddComponent<DragonFormation>();
                    formation.Track(enemy.Slot, view, art);
                }
                var entry = MonsterEntrancePlayer.Begin(view, height, enemy.Slot);
                if (entry != null) entrances.Add(entry);
            }
            if (vitals && school.Count > 0) vitals.Damaged += RecordBlock;
            if (fishPlan != null)
            {
                fishPlan.CounterStoneStarting += ReserveCounter;
                fishPlan.CounterSpearStarting += ReserveCounter;
            }
            if (battle.Pack!=null) battle.Pack.RiposteQueued+=QueueRiposte;
            battle.EnemyActed += ShowAttack;
            battle.EnemyDied += ShowDefeat;
        }

        // 12/20 전찬우 · 연쇄 타격은 해당 아이템 접촉 때만 진입, 처치 후 재생 방지 · AI 검토 시 사용자에게 공유
        void BindGroggy(BattleController battle, int slot, MonsterUnit unit, MonsterAppearance view)
        {
            var state = battle.Pack?.Condition(slot);
            if (state == null) return;

            void Enter()
            {
                if (current == battle && state.Exposed && unit && !unit.IsDead && !unit.HoldingImpact && view && view.isActiveAndEnabled)
                    view.SetGroggy(true);
            }
            void Show(bool active)
            {
                if (!active)
                {
                    if (view && view.IsGroggy) view.SetGroggy(false);
                }
                else if (QueueItemContact != null) QueueItemContact(Enter);
                else Enter();
            }
            state.GroggyChanged += Show;
            groggy.Add((state, Show));
            if (state.Exposed) Enter();
        }

        // 동시에 뜨는 짧은 신호는 한 소리로 묶고 턴 종료음이 지나간 뒤에 들려준다.
        int signalPriority;
        float signalAt;
        MonsterCue signalCue;

        void SoundSignal(MonsterActionKey key)
        {
            var (priority, cue) = key switch
            {
                MonsterActionKey.StealGold => (4, MonsterCue.Pilfer),
                MonsterActionKey.ManaBurn or MonsterActionKey.DamageTakenUp => (3, MonsterCue.Weaken),
                MonsterActionKey.Taunt => (2, MonsterCue.Rally),
                _ => (1, MonsterCue.Ward)
            };
            if (priority <= signalPriority) return;
            signalPriority = priority;
            signalCue = cue;
            signalAt = Time.time + .135f;
        }

        void ShowDefeat(int slot)
        {
            var unit = demo.Stage.GetUnit(slot);
            if (!unit || unit.HoldingImpact || !models.ContainsKey(unit) || !unit.TryGetComponent<MonsterAppearance>(out var view)) return;
            // var visual = view.PlayDefeatVisual(transform, ground.position.y);
            EndEntrances();
            // var visual = view.PlayDefeatVisual(transform, GroundAt(unit.transform.position));
            // if (visual) defeats.Add(visual);
            // 연쇄 공격 중이면 몸을 세워 두었다가 쓰러뜨린 장비가 닿는 순간 넘어뜨린다.
            bool stand = HoldsFall(slot);
            var visual = view.PlayDefeatVisual(transform, GroundAt(unit.transform.position), stand);
            if (!visual) return;
            defeats.Add(visual);
            if (!stand) return;
            standing.Add(visual);
            var body = view.DefeatVisual;
            QueueItemContact(() =>
            {
                standing.Remove(visual);
                if (visual && body) body.Collapse();
            });
        }

        // 판정은 끝났지만 아직 넘어지지 않고 서 있는 몸
        readonly List<GameObject> standing = new();
        internal bool WaitingForFall => standing.Count > 0;

        // 쓰러지는 모습을 아이템이 닿을 때까지 미룰지 확인한다.
        // 보스전의 마지막 적은 전용 처치 연출이 바로 이어지므로 미루지 않는다.
        internal bool HoldsFall(int slot)
        {
            if (QueueItemContact == null || current == null) return false;
            if (current.Setup.Grade is not (MonsterGrade.MidBoss or MonsterGrade.FinalBoss)) return true;
            foreach (var enemy in current.Enemies)
                if (enemy.Slot != slot && !enemy.IsDead) return true;
            // return false;
            // 연쇄의 뒤쪽 공격이 보스를 쓰러뜨리면 그 공격이 닿을 때까지 세워 둔다.
            return HoldLastFall?.Invoke() == true;
        }

        // 지금 판정하는 공격이 연쇄 차례를 기다리는지 알려 준다.
        internal System.Func<bool> HoldLastFall { get; set; }
        // 플레이어의 연쇄 공격이 끝나지 않아 적의 행동과 보스 변신을 미뤄야 하는지 알려 준다.
        internal System.Func<bool> HoldActions { get; set; }

        // 코어가 피해 계산을 끝낸 뒤 발생하는 이벤트다. 연출에서 피해를 호출하지 않는다.
        void ShowAttack(EnemyTurnStep step)
        {
            if (knights != null)
            {
                if (activeHit is { } hit)
                {
                    activeHit = null;
                    HitPresented?.Invoke(new PlayerHit(vitals,step.PlayerDamage,hit.attacker,blocked, current?.Pack?.Fury ?? 0));
                }
                return;
            }
            var unit = demo.Stage.GetUnit(step.Slot);
            if (fishPlan != null && unit && !unit.IsDead && step.Ticket is { Mended: > 0, Action: { key: MonsterActionKey.Heal } } mend)
            {
                Enqueue(unit, MonsterActionKey.Heal, demo.Stage.GetUnit(mend.Target), 0, mend);
                return;
            }
            if (fishPlan != null && unit && !unit.IsDead && step.Ticket?.Action.key == MonsterActionKey.SelfBuff &&
                unit.TryGetComponent<FishmanMotion>(out var caster))
            {
                if (unit.ResolvedActionBlocked) return;
                caster.ConcealStance = true;
                Enqueue(unit, MonsterActionKey.SelfBuff, null, 0, step.Ticket);
                return;
            }
            if (unit && step.Ticket is { TreeRole: not TreantRole.None } tree)
            {
                if (unit.ResolvedActionBlocked) return;
                Enqueue(unit, tree.Strike ? MonsterActionKey.Attack : tree.Action.key,
                    tree.Target >= 0 ? demo.Stage.GetUnit(tree.Target) : null, step.PlayerDamage, tree);
                return;
            }
            if (unit && step.Ticket is { Custom: true } move)
            {
                if (unit.ResolvedActionBlocked) return;
                if (move.Ally == BossAlly.None && move.Move is BossMove.Grove or BossMove.Sap or BossMove.Nest) return;
                if (move.Ally != BossAlly.None && unit.TryGetComponent<BossCompanion>(out var member))
                    member.Queued = true;
                var key = move.Strike && move.Action.value > 0 ? MonsterActionKey.Attack : MonsterActionKey.SelfBuff;
                bool original = move.Ally == BossAlly.None && move.Move is BossMove.Altar or BossMove.Slam;
                // Preserve the altar result on this cast. The encounter can advance while the view is playing.
                bool flameAltar = original && move.Move == BossMove.Altar &&
                    current?.Encounter?.Boss is { Move: BossMove.Altar } turn && turn.Alive(1);
                Enqueue(unit, key, null, step.PlayerDamage, original ? null : move, flameAltar);
                return;
            }
            if (!unit || unit.IsDead) return;
            if (step.PlayerDamage <= 0)
            {
                if (unit.ResolvedActionBlocked) return;
                var key = unit.ResolvedAction;
                if (unit.FormationSlot != null && key is MonsterActionKey.Taunt or MonsterActionKey.ManaBurn)
                {
                    Enqueue(unit, key, null, 0);
                    return;
                }
                // 피해와 회복이 이미 전달된 행동은 중복 재생하지 않는다.
                if (unit.TryGetComponent<MonsterSpeedProfile>(out var dragonProfile) &&
                    dragonProfile.CastFor(key) is { Reactive: true })
                {
                    Enqueue(unit, key, null, 0);
                    return;
                }
                if (key is MonsterActionKey.Defend or MonsterActionKey.SelfBuff &&
                    unit.TryGetComponent<MonsterSpeedProfile>(out var profile) &&
                    (profile.Select(key, 0) != null || (key == MonsterActionKey.Defend && profile.leafGuard)))
                    Enqueue(unit, key, null, 0);
                else if (key is MonsterActionKey.Defend or MonsterActionKey.Taunt or MonsterActionKey.ManaBurn
                    or MonsterActionKey.DamageTakenUp or MonsterActionKey.StealGold)
                {
                    // 전용 동작이 없는 보조 행동이다. 턴 대기열과 피해 판정에는 넣지 않는다.
                    if (unit.TryGetComponent<MonsterAppearance>(out var body) && body.Facing && !body.IsGroggy)
                    {
                        signals ??= new MonsterSignals(transform);
                        signals.Show(body, key);
                    }
                    SoundSignal(key);
                }
                return;
            }
            if (!target) return;
            // 12/18 전찬우 수정 · 과잉 피해를 제외한 실제 감소량
            // QueueAction(unit, MonsterActionKey.Attack, null);
            Enqueue(unit, MonsterActionKey.Attack, null, step.PlayerDamage);
        }

        void ReserveCounter(int damage)
        {
            // 마지막 일격도 반격이 실제로 닿을 때까지 피격과 쓰러짐 표시를 함께 보류한다.
            if (QueueItemContact == null || !Tracks(current) || current.Phase != BattlePhase.PlayerTurn ||
                damage <= 0) return;
            beforeCounter = vitals.CurrentHp;
            pendingHits++;
        }

        void QueueAction(MonsterUnit unit, MonsterActionKey action, MonsterUnit recipient)
        {
            // 전투 수치는 가방이 한 번 확정한다. 방패 접촉과 창끝 적중, 회피와 복귀 투척의 시점은 각각 따로 잡는다.
            if (action == MonsterActionKey.Attack && unit.FormationSlot != null && current?.Phase == BattlePhase.PlayerTurn)
            {
                var owner = current;
                PlayerHit? result = beforeCounter is int hp ? new PlayerHit(vitals, hp - vitals.CurrentHp, unit, blocked, current?.Pack?.Fury ?? 0) : null;
                beforeCounter = null;
                blocked = false;
                bool parry = fishPlan?.Parrying == true;
                void ShowResult()
                {
                    if (current == owner && result is PlayerHit hit) Present(hit);
                }
                void Respond()
                {
                    if (owner != current) return;
                    if (unit && !unit.IsDead)
                    {
                        if (!parry) { QueueMotion(unit, action, recipient, result); return; }
                        if (unit.TryGetComponent<FishmanMotion>(out var guard) && guard.Riposte(ShowResult)) return;
                    }
                    ShowResult();
                }
                if (QueueItemContact != null) QueueItemContact(Respond);
                else Respond();
                return;
            }
            Enqueue(unit, action, recipient, 0);
        }

        // 12/18 전찬우 수정 · 전부 막은 공격도 같은 모션 경로 사용
        void Enqueue(MonsterUnit unit, MonsterActionKey action, MonsterUnit recipient, int damage,
            MonsterActionResolver.Step ticket = null, bool flameAltar = false)
        {
            PlayerHit? hit = null;
            if (action == MonsterActionKey.Attack && Tracks(current))
            {
                // hit = new PlayerHit(vitals, damage, unit);
                // 12/26 전찬우 · 적마다 실제 피격 순간의 분노 표시. AI 검토 시 사용자에게 공유.
                hit = new PlayerHit(vitals, damage, unit, blocked, current?.Pack?.Fury ?? 0);
                blocked = false;
                pendingHits++;
            }
            QueueMotion(unit, action, recipient, hit, ticket, flameAltar);
        }

        void QueueMotion(MonsterUnit unit, MonsterActionKey action, MonsterUnit recipient, PlayerHit? hit,
            MonsterActionResolver.Step ticket = null, bool flameAltar = false)
        {
            EndEntrances();
            if (ticket == null && action == MonsterActionKey.Attack && unit.ResolvedAction == MonsterActionKey.HeavyAttack &&
                unit.TryGetComponent<MonsterSpeedProfile>(out var profile) &&
                (profile.CastFor(MonsterActionKey.HeavyAttack) != null ||
                 profile.Performance(MonsterActionKey.HeavyAttack) || profile.Select(MonsterActionKey.HeavyAttack, 0) != null))
                action = MonsterActionKey.HeavyAttack;
            var pattern = ticket == null && current?.Encounter?.Boss is { } turn && unit == demo.Stage.GetUnit(0)
                ? turn.Move : BossMove.None;
            // 일반 전투는 표시가 시작되기 전에 턴이 바뀔 수 있다. 내 턴에 돌아오는 돌팔매는 제외한다.
            bool mark = hit.HasValue && current?.Phase == BattlePhase.EnemyTurn;
            attacks.Enqueue((unit, action, recipient, hit, ticket, flameAltar, pattern, mark));
            playback ??= StartCoroutine(PlayAttacks());
        }

        void Contact()
        {
            if (activeHit is not PlayerHit hit) return;
            activeHit = null;
            Present(hit);
        }

        void Present(PlayerHit hit)
        {
            pendingHits--;
            HitPresented?.Invoke(hit);
            if (!activeView || !hit.attacker || !counterHits.TryGetValue(hit.attacker,out var pending)) return;
            // 광선에 연달아 막아 낸 피해의 반격 판정은 그대로 둔다. 마지막 방어에서만
            // 합계를 표시해 같은 자세로 수십 번 멈추지 않게 한다.
            var ray = PatternBeat;
            if (ray is { EclipseHits: > 0 })
            {
                if (!ray.Blocked || ray.NextDrop && attacks.Peek().ticket.FullyBlocked) return;
                int damage = 0, slot = pending.Peek().slot;
                while (pending.Count > 0) damage += pending.Dequeue().damage;
                pending.Enqueue((slot, damage));
            }
            counterSource=hit.attacker;
            counterSlot=pending.Peek().slot;
            counterAge=0;
            // 12/26 전찬우 · 반격 궤적과 접촉 효과가 같은 몸통 위치를 사용한다. AI 검토 시 사용자에게 공유.
            // activeView.HoldStrike();
            // 트랜트가 내민 손과 어깨는 몸통보다 멀리 앞으로 나온다. 멈춘 순간의 타격점을 유지한다.
            treeCounter = current?.Encounter?.Trees != null && counterSource.TryGetComponent<TreantGrowth>(out var tree)
                ? tree.CounterPoint : null;
            activeView.HoldStrike(treeCounter ?? ray?.EclipseAim ?? dragon?.RipostePoint);
            if (ray is { EclipseHits: > 0, NextDrop: true })
            {
                // 다음 광선이 방어를 깨면 단검 후속 동작이 취소되므로 접촉 시점에 표시한다.
                CounterContact();
                ReleaseRiposte();
                return;
            }
            if (vitals && vitals.TryGetComponent(out PlayerAnimation visual)) assassin=visual.Assassin;
            if (assassin)
            {
                // assassin.AimRiposte(activeView.Facing ? activeView.Facing.position : hit.attacker.transform.position);
                assassin.AimRiposte(activeView.RipostePoint);
                assassin.RiposteImpact+=CounterContact;
            }
        }

        // 12/26 전찬우 · 여러 적의 판정이 먼저 끝나도 각 공격자의 반격만 접촉 시점에 표시. AI 검토 시 사용자에게 공유.
        // A sustained action may trigger a riposte on more than one fully blocked hit.
        readonly Dictionary<MonsterUnit,Queue<(int slot,int damage)>> counterHits=new();
        MonsterUnit counterSource;
        Vector3? treeCounter;
        AssassinActor assassin;
        int counterSlot=-1;
        float counterAge;
        bool counterLanded;
        internal event System.Action<int,int> RipostePresented;

        internal bool WaitingForRiposte(int slot)
        {
            foreach (var result in counterHits.Values)
                if (result.Peek().slot==slot) return true;
            return false;
        }

        void QueueRiposte(int slot,MonsterUnit unit,int damage)
        {
            if (!Tracks(current) || !models.ContainsKey(unit)) return;
            if (!counterHits.TryGetValue(unit, out var queue)) counterHits[unit] = queue = new();
            queue.Enqueue((slot,damage));
        }

        void CounterContact()
        {
            if (counterLanded || counterSlot<0) return;
            counterLanded=true;
            counterAge=0;
            if (counterHits.TryGetValue(counterSource,out var queue))
            {
                var result = queue.Dequeue();
                if (queue.Count == 0) counterHits.Remove(counterSource);
                // 12/26 전찬우 · 반격이 닿은 순간에 명패와 타격 효과만 갱신한다. AI 검토 시 사용자에게 공유.
                // if (activeView) activeView.SampleRiposte(.012f);
                RipostePresented?.Invoke(result.slot,result.damage);
            }
        }

        void ReleaseRiposte()
        {
            if (assassin) assassin.RiposteImpact-=CounterContact;
            if (activeView) activeView.ReleaseStrike();
            assassin=null;
            counterSource=null;
            treeCounter=null;
            counterSlot=-1;
            counterLanded=false;
        }

        /* 12/26 전찬우 · 기존에는 반격 대기 중 적의 모든 모션을 멈췄다. AI 검토 시 사용자에게 공유.
        bool HoldForRiposte()
        {
            if (counterSlot<0) return false;
            counterAge+=Time.deltaTime;
            if (!activeView || activeView.Dying || !counterSource)
            {
                CounterContact();
                ReleaseRiposte();
                return false;
            }
            if (!counterLanded)
            {
                // 연출이 중단되더라도 후속 적과 입력이 막히지 않게 한다.
                if (counterAge < (assassin && assassin.isActiveAndEnabled ? .8f : .385f)) return true;
                CounterContact();
            }
            // 12/26 전찬우 · 몸을 뒤로 밀지 않고 반격이 보인 뒤 원래 공격 동작을 이어 간다. AI 검토 시 사용자에게 공유.
            // if (counterAge < .20f)
            // {
            //     activeView.SampleRiposte(counterAge);
            //     return true;
            // }
            if (counterAge < .20f) return true;
            ReleaseRiposte();
            return false;
        }
        */

        void TickRiposte()
        {
            if (counterSlot < 0) return;
            counterAge += Time.deltaTime;
            if (!activeView || activeView.Dying || !counterSource)
            {
                CounterContact();
                ReleaseRiposte();
                return;
            }
            if (!counterLanded)
            {
                // 연출이 중단되더라도 후속 적과 입력이 막히지 않게 한다.
                if (counterAge < (assassin && assassin.isActiveAndEnabled ? .8f : .385f)) return;
                CounterContact();
            }
            if (counterAge >= .20f) ReleaseRiposte();
        }

        void Update()
        {
            foreach (var phase in phases) phase.BeforeAnimation();
        }

        // 대기 모션이 평가된 뒤에만 시전 자세를 얹는다.
        internal System.Func<bool> HideSignals;

        void LateUpdate()
        {
            if (knights != null) { knights.Tick(); return; }
            if (markedFish && markedFish.Playing && markedFish.isActiveAndEnabled)
                marker.Follow(markedFish.Slot);
            else
            {
                marker.Restore();
                markedFish = null;
            }
            for (int i = entrances.Count - 1; i >= 0; i--)
            {
                if (entrances[i].Tick()) continue;
                entrances[i].Finish();
                entrances.RemoveAt(i);
            }
            if (signals != null && signals.Active) signals.Tick(HideSignals?.Invoke() == true);

            boss?.Tick();
            if (signalPriority != 0 && Time.time >= signalAt)
            {
                signalPriority = 0;
                Cued?.Invoke(signalCue);
            }

            float lift = 0;
            if (dragon != null && dragon.Playing)
                foreach (var phase in phases)
                    if (phase.Owns(activeView))
                        lift = phase.GroundedLift;
            // 12/26 전찬우 · 반격 대기와 적의 공격 재생을 분리해 무기를 거두고 시전을 마치도록 한다. AI 검토 시 사용자에게 공유.
            // if (!HoldForRiposte()) { dragon?.Tick(lift); spells?.Tick(); }
            TickRiposte();
            dragon?.Tick(lift);
            if (activeView)
                foreach (var phase in phases)
                    if (phase.Owns(activeView)) phase.PrepareTreantStrike();

            spells?.Tick();
            bool moving = counterSlot < 0 || PatternBeat is { EclipseHits: > 0 };
            if (moving) PatternBeat?.Tick();
            if (bern)
            {
                if (playback == null && bern.Pending) playback = StartCoroutine(PlayAttacks());
                bern.Pose(counterSlot >= 0, Quiet);
                if (bern.Changing)
                {
                    BossShiftTime = bern.ShiftAge;
                    BossShiftPosed?.Invoke(BossShiftTime);
                }
            }
            if (phases.Count > 0)
            {
                if (playback == null && (PendingPhase() != null || ArrivalPending()))
                    playback = StartCoroutine(PlayAttacks());
                foreach (var phase in phases)
                    phase.Tick(dragon?.Frame ?? 0, spells?.Frame ?? 0, FanningWings());
                if (BossShiftTime>=0) BossShiftPosed?.Invoke(BossShiftTime);
            }
            if (counterSlot < 0 || PatternBeat is { EclipseHits: > 0 }) PatternBeat?.FinishPose();
            // 12/26 전찬우 · 보스 페이즈 갱신 후 진형과 선택 표시가 동일한 입장 상태를 보도록 통일. AI 검토 시 사용자에게 공유.
            // if (formation) formation.Follow(activeView, entrances.Count > 0);
            if (formation) formation.Follow(activeView, PlayingEntrances);
            // 자세와 진형이 확정된 뒤 암살자의 LateUpdate보다 먼저 조준하고, 단검이 닿으면 고정한다.
            if (counterSlot >= 0 && !counterLanded && activeView && assassin)
            {
                activeView.TrackRiposte(treeCounter ?? PatternBeat?.EclipseAim ?? dragon?.RipostePoint);
                assassin.AimRiposte(activeView.RipostePoint);
            }
        }

        void EndEntrances()
        {
            foreach (var entry in entrances) entry.Finish();
            entrances.Clear();
        }

        void ReleaseFeet()
        {
            if (activeView) activeView.ActionFeet = null;
            activeView = null;
        }
        void OnDestroy()
        {
            signals?.Dispose();
            spells?.Dispose();
        }

        BossPhasePlayback PendingPhase()
        {
            if (current == null || current.Finished || entrances.Count > 0 || phases.Count == 0) return null;
            var encounter = demo.EncounterPreview?.ItemTarget;
            foreach (var phase in phases)
                if (phase.Pending(encounter)) return phase;
            return null;
        }

        int StabCount(MonsterUnit unit)
        {
            int count = 1;
            foreach (var next in attacks)
            {
                if (next.action != MonsterActionKey.Attack) break;
                if (next.unit == unit) count++;
                else if (!next.unit || !next.unit.TryGetComponent<FishmanMotion>(out var other) ||
                         fishPlan?.Stone(other.Slot) != true) break;
            }
            return count;
        }

        // 찌르기와 돌팔매는 각자의 원본 클립으로 전진한다. 투척 준비는 창을 뻗을 때 시작하고 돌은 찌른 뒤에 손을 떠난다.
        // 이미 판정된 체력·방어도는 화면에서 피격 순서가 바뀌더라도 앞뒤로 튀지 않게 확정 순서대로 표시한다.
        IEnumerator PlayVolley(FishmanMotion spear, FishmanMotion sling, PlayerHit first)
        {
            var thrower = attacks.Peek().unit;
            // 창이 준비하는 동안 돌팔매가 피격에서 복귀해야 첫 돌부터 실제로 날아간다.
            if (thrower && thrower.TryGetComponent<MonsterAppearance>(out var supportView))
                supportView.RecoverForFishmanVolley();
            var hits = new List<PlayerHit> { first };
            foreach (var item in attacks)
            {
                if (!item.mark || item.action != MonsterActionKey.Attack || item.hit is not PlayerHit hit ||
                    item.unit != (hits.Count % 2 == 1 ? thrower : first.attacker)) break;
                hits.Add(hit);
            }
            var landed = new bool[hits.Count];
            int shown = 0, nextStab = 0, nextRock = 1;
            void Land(int index)
            {
                if (landed[index]) return;
                landed[index] = true;
                while (shown < hits.Count && landed[shown])
                {
                    // 직전 찌르기의 방어 반격을 다음 타격에 중복해서 연결하지 않는다.
                    if (counterSlot >= 0)
                    {
                        CounterContact();
                        ReleaseRiposte();
                    }
                    Contact();
                    if (++shown == hits.Count || current == null) break;
                    activeHit = attacks.Dequeue().hit;
                    StrikeStarting?.Invoke();
                }
            }

            void Advance(FishmanMotion actor, ref int cursor, bool stone)
            {
                // 모션을 생략하거나 중간에 끊은 공격도 표시를 한 번만 마친다.
                if (cursor >= 2 && !landed[cursor - 2])
                {
                    if (actor && actor.isActiveAndEnabled && actor.Waiting) return;
                    Land(cursor - 2);
                }
                if (cursor >= hits.Count || current == null) return;
                if (stone && !landed[cursor - 1] && (cursor >= nextStab || !spear || !spear.Extending)) return;
                int index = cursor;
                if (actor && actor.isActiveAndEnabled && actor.Playing &&
                    !(stone ? actor.NextStoneReady : actor.PairPending)) return;
                cursor += 2;
                if (!actor || !actor.isActiveAndEnabled) { Land(index); return; }
                int count = stone ? 1 : (hits.Count - index + 1) / 2;
                actor.Begin(MonsterActionKey.Attack, null, count, hits[index].guarded, () => Land(index), stone);
            }

            while (current != null && shown < hits.Count)
            {
                Advance(spear, ref nextStab, false);
                Advance(sling, ref nextRock, true);
                yield return null;
            }
        }

        bool FinishingFish()
        {
            foreach (var fish in school)
                if (fish && fish.Playing) return true;
            return false;
        }

        IEnumerator PlayAttacks()
        {
            yield return null;
            while (true)
            {
                // 플레이어의 연쇄 공격이 모두 끝난 뒤에 움직인다.
                while (HoldActions?.Invoke() == true) yield return null;
                // 이전 턴에 예약된 공격과 적중 처리를 끝낸 뒤 전환한다.
                if (attacks.Count == 0)
                {
                    if (bern && bern.Pending)
                    {
                        yield return bern.Change(Quiet, begin =>
                        {
                            // 다른 보스처럼 자세를 마친 프레임에 컷을 닫고 이후 소환은 전투 화면에서 보여 준다.
                            BossShiftTime = begin ? 0 : -1;
                            if (begin) BossShiftStarting?.Invoke();
                        });
                        BossShiftTime = -1;
                        continue;
                    }
                    if (FinishingFish())
                    {
                        yield return null;
                        continue;
                    }
                    var next = PendingPhase();
                    if (next == null)
                    {
                        if (ArrivalPending())
                        {
                            var owner = demo.Stage.GetUnit(0);
                            var turn = current.Encounter.Boss;
                            if (turn.Spawns && owner && owner.TryGetComponent<MonsterAppearance>(out var casting))
                                yield return Perform(owner, casting, turn.Move, null);
                            else
                            {
                                RevealCompanions();
                                if (turn.Hatched && !Quiet)
                                {
                                    try
                                    {
                                        for (HatchAge = 0; HatchAge < .963f; HatchAge += Time.deltaTime)
                                            yield return null;
                                    }
                                    finally { HatchAge = -1; }
                                }
                            }
                        }
                        break;
                    }
                    cues = 0;

                    next.Begin();
                    if (next.Changing) BossShiftStarting?.Invoke();
                    // 변신 자세를 평가할 시각만 공유한다. 컷신을 건너뛰어도 전투의 시간은 그대로 흐른다.
                    while (next.Changing)
                    {
                        BossShiftTime = next.Seconds;
                        yield return null;
                    }
                    BossShiftTime = -1;
                    continue;
                }
                // 12/18 전찬우 수정 · 모션 취소 시에도 미표시 결과만 반영
                // var (unit, action, recipient) = attacks.Dequeue();
                var (unit, action, recipient, hit, ticket, flameAltar, pattern, mark) = attacks.Dequeue();
                activeHit = hit;
                onStage = unit;
                try
                {
                    if (unit && ticket is { Ally: not BossAlly.None })
                    {
                        if (activeHit.HasValue) StrikeStarting?.Invoke();
                        yield return Perform(unit, null, ticket.Move, ticket);
                        continue;
                    }
                    if (!unit || !unit.TryGetComponent<MonsterAppearance>(out var view)) continue;
                    // while (unit && !unit.IsDead && view && view.Reacting) yield return null;
                    // 12/20 전찬우 · 일어나는 도중 공격 모션이 겹치는 문제 방지 · AI 검토 시 사용자에게 공유
                    if (view.IsGroggy) view.SetGroggy(false);
                    while (unit && !unit.IsDead && view && view.isActiveAndEnabled && (view.Reacting || view.IsGroggy))
                        yield return null;
                    if (!unit || (unit.IsDead && !unit.HoldingImpact) || !view || !view.isActiveAndEnabled) continue;
                    if (!models.TryGetValue(unit, out var model)) continue;
                    var (hands, role, feet) = model;
                    activeView = view;
                    cues = 0;
                    if (ticket is { TreeRole: not TreantRole.None } && unit.TryGetComponent<TreantGrowth>(out var tree))
                    {
                        PlayingKey = ticket.Action.key;
                        if (activeHit.HasValue) StrikeStarting?.Invoke();
                        tree.Begin(ticket, target, recipient, Quiet, () =>
                        {
                            Contact();
                            if (ticket.Fracture > 0)
                                MonsterHealthPresented?.Invoke(tree.Slot, -ticket.Fracture, ticket.HealthAtContact);
                            else if (ticket.Mended > 0)
                                MonsterHealthPresented?.Invoke(ticket.Target, ticket.Mended, ticket.HealthAtContact);
                        });
                        while ((tree && tree.IsMoving) || counterSlot >= 0) yield return null;
                        if (tree && tree.HoldingImpact)
                        {
                            tree.HoldingImpact = false;
                            if (unit.IsDead)
                            {
                                unit.gameObject.SetActive(false);
                                ShowDefeat(tree.Slot);
                            }
                            else if (current?.Pack?.Condition(tree.Slot)?.Exposed == true) view.SetGroggy(true);
                        }
                        continue;
                    }
                    if (fishPlan != null && action == MonsterActionKey.SelfBuff &&
                        unit.TryGetComponent<FishmanMotion>(out var caster))
                    {
                        // 연타와 지원 공격이 제자리로 돌아온 뒤 지금 순서의 멀록만 준비한다.
                        while (FinishingFish()) yield return null;
                        PlayingKey = action;
                        if (caster) caster.StartStance();
                        while (FishBusy) yield return null;
                        continue;
                    }
                    if (ticket != null && (fishPlan == null || action != MonsterActionKey.Heal))
                    {
                        if (activeHit.HasValue) StrikeStarting?.Invoke();
                        yield return Perform(unit, view, ticket.Move, ticket);
                        continue;
                    }
                    PlayingKey = action;
                    PlayingMove = pattern;
                    PlayingCharged = flameAltar;
                    if (action == MonsterActionKey.HeavyAttack)
                        foreach (var phase in phases)
                            if (phase.Matches(unit)) phase.Striking = true;
                    feet?.Reset();
                    view.ActionFeet = feet;
                    if (activeHit.HasValue) StrikeStarting?.Invoke(); // 12/22 신영준 추가 막기 타이밍 
                    if (unit.FormationSlot != null && unit.TryGetComponent<FishmanMotion>(out var fish))
                    {
                        // 같은 동작의 후속타만 이어 쓴다. 다른 멀록의 준비와 직전 동작의 회수는 겹칠 수 있다.
                        // 새 투석이 이전 투석의 복귀를 기다리는 동안 이전 공격자의 원이 남지 않게 한다.
                        if (mark && markedFish != fish) markedFish = null;
                        while (fish && fish.Playing && !fish.PairPending) yield return null;
                        if (!fish || !fish.isActiveAndEnabled || unit.IsDead) continue;
                        // 마나번·도발 준비가 먼저 시작돼도 직전 공격자가 복귀하는 동안은 원을 유지한다.
                        if (mark) markedFish = fish;
                        else if (markedFish == fish) markedFish = null;
                        int strikes = fish.CanPair ? StabCount(unit) : 1;
                        if (strikes > 1 && mark && hit is PlayerHit lead &&
                            attacks.Peek() is { mark: true, hit: not null, unit: var nextUnit } &&
                            nextUnit && nextUnit.TryGetComponent<FishmanMotion>(out var sling) &&
                            fishPlan?.Stone(sling.Slot) == true)
                            yield return PlayVolley(fish, sling, lead);
                        else
                        {
                            System.Action contact = Contact;
                            if (action == MonsterActionKey.Heal && ticket is { Mended: > 0 } heal)
                                contact = () => MonsterHealthPresented?.Invoke(heal.Target, heal.Mended, heal.HealthAtContact);
                            fish.Begin(action, recipient, strikes, hit?.guarded == true, contact);
                            while (fish && fish.Waiting) yield return null;
                        }
                        continue;
                    }
                    view.TryGetComponent<MonsterSpeedProfile>(out var profile);
                    if (action == MonsterActionKey.Defend && profile && profile.leafGuard)
                    {
                        boss ??= new TreantGuardPlayback(this);
                        if (boss.Begin(unit, view, profile))
                        {
                            while (boss != null && boss.Playing) yield return null;
                            continue;
                        }
                    }
                    if (profile && profile.CastFor(action) is { } cast)
                    {
                        dragon ??= new DragonPlayback(transform);
                        int hits = 1;
                        if (flameAltar)
                        {
                            foreach (var part in attacks)
                            {
                                if (part.unit != unit || !part.flameAltar || hits >= 3) break;
                                hits++;
                            }
                        }
                        if (dragon.Begin(unit, view, recipient, target, GroundAt(unit.transform.position),
                            profile.dragonVfx, cast, Contact, flameAltar, hits))
                        {
                            // 12/26 전찬우 · 짧은 시전이 먼저 끝나도 단검이 닿기 전에는 다음 적으로 넘어가지 않는다. AI 검토 시 사용자에게 공유.
                            // while (dragon != null && dragon.Playing) yield return null;
                            while ((dragon != null && dragon.Playing) || counterSlot >= 0)
                            {
                                yield return null;
                                // Keep the single original flight. Each committed impact has its
                                // own HP, block and fury snapshot. Never invent a hit after death.
                                if (counterSlot >= 0 || dragon == null || !dragon.NeedsWave) continue;
                                var part = attacks.Dequeue();
                                activeHit = part.hit;
                                dragon.ArmWave(Contact);
                                if (activeHit.HasValue) StrikeStarting?.Invoke();
                            }
                            continue;
                        }
                    }
                    if (profile && profile.Performance(action))
                        yield return spells.Play(unit, view, hands, action, recipient, target, role, Contact, profile);
                    else if (profile && profile.Select(action, 0) is { } variant)
                        yield return spells.Play(unit, view, hands, action, recipient, target, role, Contact, profile, variant);
                    else if (role == null && action == MonsterActionKey.Attack && (unit.Type != MonsterType.Magic || hands == null))
                        // yield return motion.ShowStrike(unit, target);
                        yield return motion.ShowStrike(unit, target, Contact, ActionSpeed);
                    else
                        // yield return spells.Play(unit, view, hands, action, recipient, target, role);
                        yield return spells.Play(unit, view, hands, action, recipient, target, role, Contact);
                    // 12/26 전찬우 · 제자리 공격이 끝난 뒤 남은 반격도 완료하고 다음 적을 재생한다. AI 검토 시 사용자에게 공유.
                    while (counterSlot >= 0) yield return null;
                }
                finally
                {
                    PlayingMove = BossMove.None;
                    PlayingKey = null;
                    PlayingCharged = false;
                    foreach (var phase in phases) phase.Striking = false;
                    // 12/26 전찬우 · 중단되거나 화면에 모델이 없는 공격도 표시 대기를 남기지 않는다. AI 검토 시 사용자에게 공유.
                    // ReleaseFeet();
                    // Contact();
                    Contact();
                    CounterContact();
                    ReleaseRiposte();
                    if (unit && counterHits.Remove(unit,out var remaining))
                        while (remaining.Count > 0)
                        {
                            var missed = remaining.Dequeue();
                            RipostePresented?.Invoke(missed.slot,missed.damage);
                        }
                    ReleaseFeet();
                    onStage = null;
                }
            }
            playback = null;
        }
    }
}
