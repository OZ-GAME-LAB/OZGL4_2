using System.Collections;
using OZGL4.Monsters;
using UnitType = global::OZGL4.Monsters.MonsterType;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OZGL4.MonsterTest
{
    public sealed partial class EliteArena : MonoBehaviour
    {
        [SerializeField] private Camera view;
        [SerializeField] private Transform player;
        [SerializeField] private MonsterUnit[] units;

        public EliteBattle Battle { get; private set; }
        private readonly Vector3[] homes = new Vector3[4];
        private readonly Collider[] hitboxes = new Collider[Hero + 1];
        private EliteStep step;
        private IEnumerator motion;
        private float frameSeconds;
        private float progress;
        private float lastHit;
        private Vector3 impact;
        private string popup;
        private Color hitColor;
        private int stolen;
        private int lastWidth, lastHeight;
        private float scale, width, height, stageSize;
        private Rect field;
        private const int Hero = 3;
        private static readonly string[] Specials = { "황금 갈고리", "취약의 낙인", "공명 연결" };
        private static readonly string[] Counters =
        {
            "방어로 탈취 차단  ·  처치 시 골드 회수",
            "물리 타격으로 낙인 차단  ·  취약 시 피해 +50%",
            "마법 타격으로 연결 차단  ·  처치 시 강화 해제"
        };

        private void Awake()
        {
#if UNITY_EDITOR
            if (MonsterDbArena.TryStart(this, view, player, units, MonsterGrade.Elite)) return;
#endif
            PrepareBodies();
            Battle = new EliteBattle(units);
            Battle.StateChanged += RefreshUnits;
            Resize();
        }

        private void PrepareBodies()
        {
            for (int i = 0; i < units.Length; i++)
            {
                hitboxes[i] = units[i].GetComponentInChildren<BoxCollider>();
                homes[i] = units[i].transform.position;
            }
            homes[Hero] = player.position;
            hitboxes[Hero] = player.GetComponentInChildren<BoxCollider>();
            stageSize = view.orthographicSize;
            view.transform.position += view.transform.up * .55f;
        }

        private void RefreshUnits()
        {
            foreach (var unit in units)
                if (unit.IsDead) unit.HideDefeated();
        }

        private Collider Hitbox(MonsterUnit unit) =>
            hitboxes[unit ? System.Array.IndexOf(units, unit) : Hero];

        private Vector3 Aim(MonsterUnit unit)
        {
            Vector3 center = Hitbox(unit).bounds.center;
            return unit ? unit.HitPoint(center) : center;
        }

        private void Resize()
        {
            lastWidth = Mathf.Max(1, Screen.width);
            lastHeight = Mathf.Max(1, Screen.height);
            scale = Mathf.Min(lastWidth / 960f, lastHeight / 640f);
            width = lastWidth / scale;
            height = lastHeight / scale;
            field = new Rect(0, 62, width, height - 258);
            view.rect = new Rect(0, 196 / height, 1, field.height / height);
            view.aspect = width / field.height;
            view.orthographicSize = stageSize * Mathf.Max(1f, (16f / 9f) / view.aspect);
        }

        private void Update()
        {
            AdvanceMotion(Time.deltaTime);
            if (lastWidth != Screen.width || lastHeight != Screen.height) Resize();
            if (Battle.IsBusy || Battle.IsOver || Mouse.current == null ||
                !Mouse.current.leftButton.wasPressedThisFrame) return;
            Vector2 pos = Mouse.current.position.ReadValue();
            if (!view.pixelRect.Contains(pos)) return;
            Ray ray = view.ScreenPointToRay(pos);
            for (int i = 0; i < 3; i++)
                if (!units[i].IsDead && hitboxes[i].Raycast(ray, out _, 100f))
                {
                    Battle.Select(units[i]);
                    break;
                }
        }

        public void ResetEncounter(UnitType focus, bool weighted)
        {
            if (Battle.IsBusy) return;
            Battle.Restart(focus, weighted);
            foreach (var unit in units) unit.ResetAppearance();
            popup = null;
            logOffset = 0;
        }

        public void Command(EliteMove move)
        {
            if (motion != null || !Battle.CanPlay(move)) return;
            motion = Resolve(move);
            AdvanceMotion(0);
        }

        private void AdvanceMotion(float seconds)
        {
            if (motion == null) return;
            frameSeconds = seconds;
            if (!motion.MoveNext()) motion = null;
        }

        private IEnumerator Resolve(EliteMove move)
        {
            logOffset = 0;
            foreach (var next in Battle.Play(move))
            {
                var animation = AnimateStep(next);
                while (animation.MoveNext()) yield return null;
            }
        }

        private IEnumerator AnimateStep(EliteStep next)
        {
            step = next;
            Transform source = next.Actor ? next.Actor.transform : player;
            Vector3 start = source.position;
            Collider body = Hitbox(next.Actor);
            Transform visual = next.Actor ? next.Actor.VisualRoot : null;
            if (visual && (visual == source || !visual.IsChildOf(source) || body.transform.IsChildOf(visual)))
                visual = null;
            Vector3 scaleBefore = visual ? visual.localScale : Vector3.one;
            bool melee = next.Action == EliteAction.PhysicalAttack || next.Action == EliteAction.Steal;
            bool ranged = next.Action == EliteAction.MagicAttack || next.Action == EliteAction.ManaBurn;
            var look = next.Actor && (melee || ranged) ? next.Actor.GetComponent<MonsterAppearance>() : null;
            float duration = next.Action == EliteAction.Steal ? 1.4f : melee ? .96f : .76f;
            float contact = melee ? .5f : 1f;
            Vector3 offset = melee ? MonsterContact.Offset(body.bounds, Hitbox(next.Target).bounds) : Vector3.zero;
            if (look && melee) offset = look.LimitApproach(body.bounds, Hitbox(next.Target).bounds, offset);
            float travel = look && melee ? look.TravelTime(offset.magnitude) : 0;
            const float flight = .38f;
            float launch = look ? travel + look.Windup : 0;
            if (look)
            {
                duration = launch + (ranged ? Mathf.Max(flight, look.FollowThrough) : look.FollowThrough + travel);
                contact = (launch + (ranged ? flight : 0)) / duration;
            }
            bool applied = false;
            progress = 0;
            float clock = 0;
            while (clock < 1)
            {
                if (!applied && next.IsInvalid)
                    break;
                float t = progress = clock;
                if (look)
                {
                    float time = duration * t;
                    float fraction = time <= launch ? look.Advance(time, travel) : 1 - look.Return(time - launch, travel);
                    source.position = start + offset * fraction;
                    progress = ranged ? Mathf.Clamp01((time - launch) / flight)
                        : t < contact ? .5f * t / contact : .5f + .5f * (t - contact) / (1 - contact);
                }
                else if (melee)
                {
                    float lunge = Mathf.Pow(Mathf.Sin(Mathf.PI * t), 3);
                    source.position = start + offset * lunge
                        + Vector3.up * (.2f * Mathf.Sin(Mathf.PI * lunge));
                    if (visual) visual.localScale = Vector3.Scale(scaleBefore,
                        new Vector3(1, 1 - .1f * Mathf.Sin(t * Mathf.PI * 4), 1));
                }
                else source.position = start + Vector3.up * (.18f * Mathf.Sin(Mathf.PI * t));

                if (!applied && t >= contact)
                {
                    ApplyImpact(next, Aim(next.Target));
                    applied = true;
                }
                yield return null;
                float tick = Mathf.Min(1, t + frameSeconds / duration);
                clock = !applied && t < contact ? Mathf.Min(contact, tick) : tick;
            }
            if (look) look.FinishAction();
            source.position = start;
            if (visual) visual.localScale = scaleBefore;
            if (!applied && !next.IsInvalid) ApplyImpact(next, Aim(next.Target));
            step = null;
            for (float pause = 0; pause < .29f; pause += frameSeconds) yield return null;
        }

        private void ApplyImpact(EliteStep action, Vector3 position)
        {
            int previous = Battle?.PlayerGold ?? 0;
            bool guarding = Battle?.PlayerGuarding ?? false;
#if UNITY_EDITOR
            if (session) guarding = session.Hero.Guarded;
#endif
            int amount = action.Apply();
            stolen = action.Action == EliteAction.Steal ? amount : 0;
            lastHit = Time.time;
            impact = action.Action == EliteAction.Buff || action.Action == EliteAction.Taunt
                ? action.Actor.transform.position : position;
            hitColor = Tint(action.Action);
            popup = action.Action switch
            {
                EliteAction.PhysicalAttack or EliteAction.MagicAttack => $"−{amount} HP",
                EliteAction.Steal => amount > 0 ? $"−{amount} G" : guarding ? "탈취 차단" : "골드 없음",
                EliteAction.Interrupt => "시전 차단",
                EliteAction.ManaBurn => $"−{amount} MP",
                EliteAction.Heal => $"+{amount} HP",
                EliteAction.Buff => action.Targets.Count == 0 ? "대상 없음" : $"공명 +{amount}",
                _ => Describe(action.Action, amount)
            };
            if (Battle == null && action.Action == EliteAction.Buff) popup = $"공격 강화 +{amount}%";
            if (Battle != null && Battle.PlayerGold > previous) popup += $"  +{Battle.PlayerGold - previous} G 회수";
        }

        private static string Describe(EliteAction action, int amount) => action switch
        {
            EliteAction.Steal => $"탈취 {amount} G",
            EliteAction.Curse => $"취약 +{amount}%",
            EliteAction.Buff => $"공격 강화 +{amount}",
            EliteAction.Guard => $"방어 {amount}%",
            EliteAction.Taunt => "도발",
            EliteAction.ManaBurn => $"마나번 {amount}",
            EliteAction.Heal => $"회복 +{amount}",
            EliteAction.Interrupt => "차단",
            _ => $"공격 {amount}"
        };
    }
}
