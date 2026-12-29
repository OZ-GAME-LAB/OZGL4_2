using System.Collections;
using System.Collections.Generic;
using OZGL4.BattleCore;
using UnityEngine;

namespace OZGL4.Monsters
{
    // 복제 씬에서 외형과 연출만 관리한다. 전투 상태는 변경하지 않는다.
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(BattleDemo))]
    public sealed class ChaTierView : MonoBehaviour
    {
        public Transform player, ground;

        // 12/18 전찬우 수정 · 개별 타격 직후 체력·방어도 보관
        // readonly Queue<(MonsterUnit unit, MonsterActionKey action, MonsterUnit recipient)> attacks = new();
        readonly Queue<(MonsterUnit unit, MonsterActionKey action, MonsterUnit recipient, PlayerHit? hit)> attacks = new();
        internal readonly struct PlayerHit
        {
            internal readonly int hp, block, damage;
            internal readonly bool guarded;
            internal readonly MonsterUnit attacker;
            internal PlayerHit(PlayerStatus status, int loss, MonsterUnit attacker, bool guarded)
            {
                this.attacker = attacker;
                this.guarded = guarded;
                hp = status.CurrentHp;
                block = status.CurrentBlock;
                damage = loss;
            }
        }
        PlayerStatus vitals;
        bool blocked;
        void RecordBlock(int amount, int _) => blocked = amount > 0;
        PlayerHit? activeHit;
        // 12/26 전찬우 · 방어 연출에 실제 공격자를 전달. AI 검토 시 사용자에게 공유.
        internal MonsterUnit IncomingAttacker => activeHit?.attacker;
        int pendingHits;
        internal event System.Action<PlayerHit> HitPresented;
        internal event System.Action StrikeStarting; // 12/22 신영준 ·막기 타이밍 추가
        internal bool PendingHits => pendingHits > 0;
        internal bool Tracks(BattleController battle) =>
            current != null && current == battle && vitals && target && isActiveAndEnabled && (models.Count > 0 || knights != null);
        readonly Dictionary<MonsterUnit, (FishmanHands hands, ChaRoleMotion role, MonsterFooting.ActionIK feet)> models = new();
        readonly List<MonsterEntrancePlayer> entrances = new();
        readonly List<FishmanMotion> school = new();
        FishmanPattern fishPlan;
        int? beforeStone;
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
        internal bool PlayingActions => playback != null || knights?.Playing == true;

        internal void StartKnightStrike(MonsterUnit unit)
        {
            blocked = false;
            activeHit = new PlayerHit(vitals, 0, unit, false);
            StrikeStarting?.Invoke();
        }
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
            knights?.Dispose();
            if (current?.Knights != null) current.Knights.Playback = null;
            knights = null;
            if (vitals) vitals.Damaged -= RecordBlock;
            if (fishPlan != null) fishPlan.CounterStoneStarting -= ReserveStone;
            fishPlan = null;
            beforeStone = null;
            blocked = false;
            if (formation) formation.Clear();
            EndEntrances();
            // 12/20 전찬우 · 이전 전투의 모션 구독 해제 · AI 검토 시 사용자에게 공유
            foreach (var (state, show) in groggy) state.GroggyChanged -= show;
            groggy.Clear();
            QueueItemContact = null;
            if (current != null)
            {
                current.EnemyActed -= ShowAttack;
                current.EnemyDied -= ShowDefeat;
            }
            foreach (var visual in defeats)
                if (visual) Destroy(visual);
            defeats.Clear();
            current = null;
            foreach (var unit in models.Keys)
                if (unit) unit.PresentationRequested -= QueueAction;
            boss?.Dispose();
            boss = null;
            dragon?.Dispose();
            dragon = null;
            spells?.Cancel();
            foreach (var phase in phases) phase.Dispose();
            phases.Clear();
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
            attacks.Clear();
            if (motion) motion.Cancel();
        }

        // 12/18 전찬우 수정 · 경사지의 개별 접지 높이
        internal float GroundAt(Vector3 point) => ground.position.y +
            (ground.TryGetComponent<Terrain>(out var terrain) ? terrain.SampleHeight(point) : 0f);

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
            current = battle;
            foreach (var enemy in battle.Enemies)
            {
                var unit = demo.Stage.GetUnit(enemy.Slot);
                if (!unit || !unit.TryGetComponent<MonsterAppearance>(out var view)) continue;
                // view.SetGround(ground.position.y);
                float height = GroundAt(unit.transform.position);
                view.SetGround(height);
                var hands = view.TwoHandCast || (view.TryGetComponent<MonsterSpeedProfile>(out var p) &&
                    (p.Select(MonsterActionKey.Attack, 0)?.hands == true || p.Select(MonsterActionKey.Heal, 0)?.hands == true))
                    ? FishmanHands.Bind(view.Model) : null;
                var role = view.HasRoleMotion ? new ChaRoleMotion(view, unit.Type, view.Model) : null;
                unit.PresentationRequested += QueueAction;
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
                if (art || unit.Grade == MonsterGrade.MidBoss)
                {
                    if (!formation) formation = gameObject.AddComponent<DragonFormation>();
                    formation.Track(enemy.Slot, view, art);
                }
                var entry = MonsterEntrancePlayer.Begin(view, height, enemy.Slot);
                if (entry != null) entrances.Add(entry);
            }
            if (vitals && school.Count > 0) vitals.Damaged += RecordBlock;
            if (fishPlan != null) fishPlan.CounterStoneStarting += ReserveStone;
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
                if (current == battle && state.Exposed && unit && !unit.IsDead && view && view.isActiveAndEnabled)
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

        void ShowDefeat(int slot)
        {
            var unit = demo.Stage.GetUnit(slot);
            if (!unit || !models.ContainsKey(unit) || !unit.TryGetComponent<MonsterAppearance>(out var view)) return;
            // var visual = view.PlayDefeatVisual(transform, ground.position.y);
            EndEntrances();
            var visual = view.PlayDefeatVisual(transform, GroundAt(unit.transform.position));
            if (visual) defeats.Add(visual);
        }

        // 코어가 피해 계산을 끝낸 뒤 발생하는 이벤트다. 연출에서 피해를 호출하지 않는다.
        void ShowAttack(EnemyTurnStep step)
        {
            if (knights != null)
            {
                if (activeHit is { } hit)
                {
                    activeHit = null;
                    HitPresented?.Invoke(new PlayerHit(vitals,step.PlayerDamage,hit.attacker,blocked));
                }
                return;
            }
            var unit = demo.Stage.GetUnit(step.Slot);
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
                // Attack and Heal already arrive through the hit or presentation path.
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
                return;
            }
            if (!target) return;
            // 12/18 전찬우 수정 · 과잉 피해를 제외한 실제 감소량
            // QueueAction(unit, MonsterActionKey.Attack, null);
            Enqueue(unit, MonsterActionKey.Attack, null, step.PlayerDamage);
        }

        void ReserveStone(int damage)
        {
            // 패배로 즉시 종료되는 공격에는 후속 투척이 없다.
            if (QueueItemContact == null || !Tracks(current) || current.Phase != BattlePhase.PlayerTurn ||
                damage <= 0 || damage >= vitals.CurrentHp + vitals.CurrentBlock) return;
            beforeStone = vitals.CurrentHp;
            pendingHits++;
        }

        void QueueAction(MonsterUnit unit, MonsterActionKey action, MonsterUnit recipient)
        {
            // 전투 수치는 가방이 한 번 확정한다. 검이 닿으면 돌을 던지고, 돌이 닿으면 그 결과를 표시한다.
            if (action == MonsterActionKey.Attack && unit.FormationSlot != null && current?.Phase == BattlePhase.PlayerTurn)
            {
                var owner = current;
                PlayerHit? result = beforeStone is int hp ? new PlayerHit(vitals, hp - vitals.CurrentHp, unit, blocked) : null;
                beforeStone = null;
                blocked = false;
                void Throw()
                {
                    if (owner != current) return;
                    if (unit && !unit.IsDead) QueueMotion(unit, action, recipient, result);
                    else if (result is PlayerHit hit) Present(hit);
                }
                if (QueueItemContact != null) QueueItemContact(Throw);
                else Throw();
                return;
            }
            Enqueue(unit, action, recipient, 0);
        }

        // 12/18 전찬우 수정 · 전부 막은 공격도 같은 모션 경로 사용
        void Enqueue(MonsterUnit unit, MonsterActionKey action, MonsterUnit recipient, int damage)
        {
            PlayerHit? hit = null;
            if (action == MonsterActionKey.Attack && Tracks(current))
            {
                hit = new PlayerHit(vitals, damage, unit, blocked);
                blocked = false;
                pendingHits++;
            }
            QueueMotion(unit, action, recipient, hit);
        }

        void QueueMotion(MonsterUnit unit, MonsterActionKey action, MonsterUnit recipient, PlayerHit? hit)
        {
            EndEntrances();
            if (action == MonsterActionKey.Attack && unit.ResolvedAction == MonsterActionKey.HeavyAttack &&
                unit.TryGetComponent<MonsterSpeedProfile>(out var profile) &&
                (profile.CastFor(MonsterActionKey.HeavyAttack) != null ||
                 profile.Performance(MonsterActionKey.HeavyAttack) || profile.Select(MonsterActionKey.HeavyAttack, 0) != null))
                action = MonsterActionKey.HeavyAttack;
            attacks.Enqueue((unit, action, recipient, hit));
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
        }

        void Update()
        {
            foreach (var phase in phases) phase.BeforeAnimation();
        }

        // 대기 모션이 평가된 뒤에만 시전 자세를 얹는다.
        void LateUpdate()
        {
            if (knights != null) { knights.Tick(); return; }
            for (int i = entrances.Count - 1; i >= 0; i--)
            {
                if (entrances[i].Tick()) continue;
                entrances[i].Finish();
                entrances.RemoveAt(i);
            }
            boss?.Tick();
            float lift = 0;
            if (dragon != null && dragon.Playing)
                foreach (var phase in phases)
                    if (phase.Owns(activeView))
                        lift = phase.GroundedLift;
            dragon?.Tick(lift);
            spells?.Tick();
            if (phases.Count > 0)
            {
                if (playback == null && PendingPhase() != null)
                    playback = StartCoroutine(PlayAttacks());
                foreach (var phase in phases)
                    phase.Tick(dragon?.Frame ?? 0, spells?.Frame ?? 0);
            }
            // 12/26 전찬우 · 보스 페이즈 갱신 후 진형과 선택 표시가 동일한 입장 상태를 보도록 통일. AI 검토 시 사용자에게 공유.
            // if (formation) formation.Follow(activeView, entrances.Count > 0);
            if (formation) formation.Follow(activeView, PlayingEntrances);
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
        void OnDestroy() => spells?.Dispose();

        BossPhasePlayback PendingPhase()
        {
            if (current == null || current.Finished || entrances.Count > 0 || phases.Count == 0) return null;
            var encounter = demo.EncounterPreview?.ItemTarget;
            foreach (var phase in phases)
                if (phase.Pending(encounter)) return phase;
            return null;
        }

        bool PairedStrike(MonsterUnit unit)
        {
            foreach (var next in attacks)
                if (next.unit == unit) return next.action == MonsterActionKey.Attack;
            return false;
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
                // 이전 턴에 예약된 공격과 적중 처리를 끝낸 뒤 전환한다.
                if (attacks.Count == 0)
                {
                    if (FinishingFish())
                    {
                        yield return null;
                        continue;
                    }
                    var next = PendingPhase();
                    if (next == null) break;
                    next.Begin();
                    while (next.Changing) yield return null;
                    continue;
                }
                // 12/18 전찬우 수정 · 모션 취소 시에도 미표시 결과만 반영
                // var (unit, action, recipient) = attacks.Dequeue();
                var (unit, action, recipient, hit) = attacks.Dequeue();
                activeHit = hit;
                try
                {
                    if (!unit || !unit.TryGetComponent<MonsterAppearance>(out var view)) continue;
                    // while (unit && !unit.IsDead && view && view.Reacting) yield return null;
                    // 12/20 전찬우 · 일어나는 도중 공격 모션이 겹치는 문제 방지 · AI 검토 시 사용자에게 공유
                    if (view.IsGroggy) view.SetGroggy(false);
                    while (unit && !unit.IsDead && view && view.isActiveAndEnabled && (view.Reacting || view.IsGroggy))
                        yield return null;
                    if (!unit || unit.IsDead || !view || !view.isActiveAndEnabled) continue;
                    if (!models.TryGetValue(unit, out var model)) continue;
                    var (hands, role, feet) = model;
                    activeView = view;
                    if (action == MonsterActionKey.HeavyAttack)
                        foreach (var phase in phases)
                            if (phase.Matches(unit)) phase.Striking = true;
                    feet?.Reset();
                    view.ActionFeet = feet;
                    if (activeHit.HasValue) StrikeStarting?.Invoke(); // 12/22 신영준 추가 막기 타이밍 
                    if (unit.FormationSlot != null && unit.TryGetComponent<FishmanMotion>(out var fish))
                    {
                        // 같은 동작의 후속타만 이어 쓴다. 다른 멀록의 준비와 직전 동작의 회수는 겹칠 수 있다.
                        while (fish && fish.Playing && !fish.PairPending) yield return null;
                        if (!fish || !fish.isActiveAndEnabled || unit.IsDead) continue;
                        fish.Begin(action, recipient, fish.CanPair && PairedStrike(unit), hit?.guarded == true, Contact);
                        while (fish && fish.Waiting) yield return null;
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
                        if (dragon.Begin(unit, view, recipient, target, GroundAt(unit.transform.position),
                            profile.dragonVfx, cast, Contact))
                        {
                            while (dragon != null && dragon.Playing) yield return null;
                            continue;
                        }
                    }
                    if (profile && profile.Performance(action))
                        yield return spells.Play(unit, view, hands, action, recipient, target, role, Contact, profile);
                    else if (profile && profile.Select(action, 0) is { } variant)
                        yield return spells.Play(unit, view, hands, action, recipient, target, role, Contact, profile, variant);
                    else if (role == null && action == MonsterActionKey.Attack && (unit.Type != MonsterType.Magic || hands == null))
                        // yield return motion.ShowStrike(unit, target);
                        yield return motion.ShowStrike(unit, target, Contact);
                    else
                        // yield return spells.Play(unit, view, hands, action, recipient, target, role);
                        yield return spells.Play(unit, view, hands, action, recipient, target, role, Contact);
                }
                finally
                {
                    foreach (var phase in phases) phase.Striking = false;
                    ReleaseFeet();
                    Contact();
                }
            }
            playback = null;
        }
    }
}
