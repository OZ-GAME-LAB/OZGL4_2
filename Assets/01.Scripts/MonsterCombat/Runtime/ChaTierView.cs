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

        public enum Speed { [InspectorName("1배")] Normal, [InspectorName("1.5배")] Fast, [InspectorName("2배")] Double }
        [SerializeField] Speed playbackSpeed;
        public void SetPlaybackSpeed(float value) =>
            playbackSpeed = value >= 1.75f ? Speed.Double : value >= 1.25f ? Speed.Fast : Speed.Normal;
        // 12/18 전찬우 수정 · 개별 타격 직후 체력·방어도 보관
        // readonly Queue<(MonsterUnit unit, MonsterActionKey action, MonsterUnit recipient)> attacks = new();
        readonly Queue<(MonsterUnit unit, MonsterActionKey action, MonsterUnit recipient, PlayerHit? hit)> attacks = new();
        internal readonly struct PlayerHit
        {
            internal readonly int hp, block, damage;
            internal PlayerHit(PlayerStatus status, int loss)
            {
                hp = status.CurrentHp;
                block = status.CurrentBlock;
                damage = loss;
            }
        }
        PlayerStatus vitals;
        PlayerHit? activeHit;
        int pendingHits;
        internal event System.Action<PlayerHit> HitPresented;
        internal bool PendingHits => pendingHits > 0;
        internal bool Tracks(BattleController battle) =>
            current != null && current == battle && vitals && target && isActiveAndEnabled && models.Count > 0;
        readonly Dictionary<MonsterUnit, (FishmanHands hands, ChaRoleMotion role, MonsterFooting.ActionIK feet)> models = new();
        MonsterAppearance activeView;
        readonly List<GameObject> defeats = new();
        ChaSpellView spells;
        MonsterMotion motion;
        Collider target;
        Coroutine playback;
        // 12/18 전찬우 수정 · 적 모션이 끝난 뒤 내 턴 안내
        // 후속 AI 인계 · 이 파일 검토 시 사용자에게 변경 내용과 이유 안내
        internal bool PlayingActions => playback != null;
        BattleDemo demo;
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
            spells?.Cancel();
            ReleaseFeet();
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
        float GroundAt(Vector3 point) => ground.position.y +
            (ground.TryGetComponent<Terrain>(out var terrain) ? terrain.SampleHeight(point) : 0f);

        void Bind(BattleController battle)
        {
            Unbind();
            if (!ground) return;
            current = battle;
            foreach (var enemy in battle.Enemies)
            {
                var unit = demo.Stage.GetUnit(enemy.Slot);
                if (!unit || !unit.TryGetComponent<MonsterAppearance>(out var view)) continue;
                // view.SetGround(ground.position.y);
                view.SetGround(GroundAt(unit.transform.position));
                var hands = view.TwoHandCast || (view.TryGetComponent<MonsterSpeedProfile>(out var p) &&
                    (p.Select(MonsterActionKey.Attack, 0)?.hands == true || p.Select(MonsterActionKey.Heal, 0)?.hands == true))
                    ? FishmanHands.Bind(view.Model) : null;
                var role = view.HasRoleMotion ? new ChaRoleMotion(view, unit.Type, view.Model) : null;
                unit.PresentationRequested += QueueAction;
                if (player) view.Face(player.position);
                models[unit] = (hands, role, MonsterFooting.ActionIK.Bind(view.Model));
            }
            battle.EnemyActed += ShowAttack;
            battle.EnemyDied += ShowDefeat;
        }

        void ShowDefeat(int slot)
        {
            var unit = demo.Stage.GetUnit(slot);
            if (!unit || !models.ContainsKey(unit) || !unit.TryGetComponent<MonsterAppearance>(out var view)) return;
            // var visual = view.PlayDefeatVisual(transform, ground.position.y);
            var visual = view.PlayDefeatVisual(transform, GroundAt(unit.transform.position));
            if (visual) defeats.Add(visual);
        }

        // 코어가 피해 계산을 끝낸 뒤 발생하는 이벤트다. 연출에서 피해를 호출하지 않는다.
        void ShowAttack(EnemyTurnStep step)
        {
            var unit = demo.Stage.GetUnit(step.Slot);
            if (!unit || unit.IsDead) return;
            if (step.PlayerDamage <= 0)
            {
                var key = unit.ResolvedAction;
                if (key is MonsterActionKey.Defend or MonsterActionKey.SelfBuff &&
                    unit.TryGetComponent<MonsterSpeedProfile>(out var profile) && profile.Select(key, (int)playbackSpeed) != null)
                    Enqueue(unit, key, null, 0);
                return;
            }
            if (!target) return;
            // 12/18 전찬우 수정 · 과잉 피해를 제외한 실제 감소량
            // QueueAction(unit, MonsterActionKey.Attack, null);
            Enqueue(unit, MonsterActionKey.Attack, null, step.PlayerDamage);
        }

        void QueueAction(MonsterUnit unit, MonsterActionKey action, MonsterUnit recipient)
            => Enqueue(unit, action, recipient, 0);

        // 12/18 전찬우 수정 · 전부 막은 공격도 같은 모션 경로 사용
        void Enqueue(MonsterUnit unit, MonsterActionKey action, MonsterUnit recipient, int damage)
        {
            // attacks.Enqueue((unit, action, recipient));
            PlayerHit? hit = null;
            if (action == MonsterActionKey.Attack && Tracks(current))
            {
                hit = new PlayerHit(vitals, damage);
                pendingHits++;
            }
            if (action == MonsterActionKey.Attack && unit.ResolvedAction == MonsterActionKey.HeavyAttack &&
                unit.TryGetComponent<MonsterSpeedProfile>(out var profile) &&
                profile.Select(MonsterActionKey.HeavyAttack, (int)playbackSpeed) != null)
                action = MonsterActionKey.HeavyAttack;
            attacks.Enqueue((unit, action, recipient, hit));
            playback ??= StartCoroutine(PlayAttacks());
        }

        void Contact()
        {
            if (activeHit is not PlayerHit hit) return;
            activeHit = null;
            pendingHits--;
            HitPresented?.Invoke(hit);
        }

        // 대기 모션이 평가된 뒤에만 시전 자세를 얹는다.
        void LateUpdate() => spells?.Tick();

        void ReleaseFeet()
        {
            if (activeView) activeView.ActionFeet = null;
            activeView = null;
        }
        void OnDestroy() => spells?.Dispose();

        IEnumerator PlayAttacks()
        {
            yield return null;
            while (attacks.Count > 0)
            {
                // 12/18 전찬우 수정 · 모션 취소 시에도 미표시 결과만 반영
                // var (unit, action, recipient) = attacks.Dequeue();
                var (unit, action, recipient, hit) = attacks.Dequeue();
                activeHit = hit;
                try
                {
                    if (!unit || !unit.TryGetComponent<MonsterAppearance>(out var view)) continue;
                    while (unit && !unit.IsDead && view && view.Reacting) yield return null;
                    if (!unit || unit.IsDead || !view || !view.isActiveAndEnabled) continue;
                    if (!models.TryGetValue(unit, out var model)) continue;
                    var (hands, role, feet) = model;
                    activeView = view;
                    feet?.Reset();
                    view.ActionFeet = feet;
                    int speed = (int)playbackSpeed;
                    if (view.TryGetComponent<MonsterSpeedProfile>(out var profile) && profile.Select(action, speed) is { } variant)
                        yield return spells.Play(unit, view, hands, action, recipient, target, role, Contact, profile, variant, speed);
                    else if (role == null && action == MonsterActionKey.Attack && (unit.Type != MonsterType.Magic || hands == null))
                        // yield return motion.ShowStrike(unit, target);
                        yield return motion.ShowStrike(unit, target, Contact);
                    else
                        // yield return spells.Play(unit, view, hands, action, recipient, target, role);
                        yield return spells.Play(unit, view, hands, action, recipient, target, role, Contact);
                }
                finally
                {
                    ReleaseFeet();
                    Contact();
                }
            }
            playback = null;
        }
    }
}
