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
        private readonly Collider[] hitboxes = new Collider[3];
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
        private float scale, width, height;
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
            for (int i = 0; i < units.Length; i++)
            {
                hitboxes[i] = units[i].GetComponentInChildren<BoxCollider>();
                homes[i] = units[i].transform.position;
            }
            homes[Hero] = player.position;
            view.transform.position += view.transform.up * .55f;
            Battle = new EliteBattle(units);
            Resize();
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
            view.orthographicSize = Mathf.Max(4.15f, 7.4f / view.aspect);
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
            foreach (var unit in units) unit.gameObject.SetActive(true);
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
                step = next;
                Transform source = next.Actor ? next.Actor.transform : player;
                Transform target = next.Target ? next.Target.transform : player;
                Vector3 start = source.position;
                Vector3 delta = target.position - start;
                bool melee = next.Action == EliteAction.PhysicalAttack || next.Action == EliteAction.Steal;
                float duration = next.Action == EliteAction.Steal ? 1.4f : melee ? .96f : .76f;
                float contact = melee ? .5f : 1f;
                // Axis-aligned unit cubes touch when their largest horizontal separation is one.
                float reach = 1f - 1f / Mathf.Max(1, Mathf.Abs(delta.x), Mathf.Abs(delta.z));
                bool applied = false;
                progress = 0;
                while (progress < 1)
                {
                    float t = progress;
                    if (melee)
                    {
                        float lunge = Mathf.Pow(Mathf.Sin(Mathf.PI * t), 3);
                        source.position = start + delta * (reach * lunge)
                            + Vector3.up * (.2f * Mathf.Sin(Mathf.PI * lunge));
                        source.localScale = new Vector3(1, 1 - .1f * Mathf.Sin(t * Mathf.PI * 4), 1);
                    }
                    else source.position = start + Vector3.up * (.18f * Mathf.Sin(Mathf.PI * t));

                    if (!applied && t >= contact)
                    {
                        ApplyImpact(next, target.position);
                        applied = true;
                    }
                    yield return null;
                    float tick = Mathf.Min(1, t + frameSeconds / duration);
                    progress = !applied && t < contact ? Mathf.Min(contact, tick) : tick;
                }
                source.position = start;
                source.localScale = Vector3.one;
                if (!applied) ApplyImpact(next, target.position);
                step = null;
                for (float pause = 0; pause < .29f; pause += frameSeconds) yield return null;
            }
        }

        private void ApplyImpact(EliteStep action, Vector3 position)
        {
            int previous = Battle.PlayerGold;
            int amount = action.Apply();
            stolen = action.Action == EliteAction.Steal ? amount : 0;
            lastHit = Time.time;
            impact = action.Action == EliteAction.Buff || action.Action == EliteAction.Taunt
                ? action.Actor.transform.position : position;
            hitColor = Tint(action.Action);
            popup = action.Action switch
            {
                EliteAction.PhysicalAttack or EliteAction.MagicAttack => $"−{amount} HP",
                EliteAction.Steal => amount > 0 ? $"−{amount} G" : Battle.PlayerGuarding ? "탈취 차단" : "골드 없음",
                EliteAction.Interrupt => "시전 차단",
                EliteAction.ManaBurn => $"−{amount} MP",
                EliteAction.Heal => $"+{amount} HP",
                EliteAction.Buff => action.Targets.Count == 0 ? "대상 없음" : "공명 +4",
                _ => Describe(action.Action, amount)
            };
            if (Battle.PlayerGold > previous) popup += $"  +{Battle.PlayerGold - previous} G 회수";
            foreach (var unit in units)
                if (unit.IsDead) unit.gameObject.SetActive(false);
        }

        private static string Describe(EliteAction action, int amount) => action switch
        {
            EliteAction.Steal => "탈취 5 G",
            EliteAction.Curse => "취약 +50%",
            EliteAction.Buff => "공격 강화 +4",
            EliteAction.Guard => "방어 50%",
            EliteAction.Taunt => "도발",
            EliteAction.ManaBurn => "마나번 1",
            EliteAction.Heal => $"회복 +{amount}",
            EliteAction.Interrupt => "차단",
            _ => $"공격 {amount}"
        };
    }
}
