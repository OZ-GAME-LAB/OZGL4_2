#if UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;
using OZGL4.Monsters;

namespace OZGL4.MonsterTest
{
    [RequireComponent(typeof(MonsterMotion))]
    public sealed class BossArena : MonoBehaviour, IMonsterArenaView
    {
        [SerializeField] Camera view;
        [SerializeField] Collider player;
        [SerializeField] MonsterUnit boss;
        [SerializeField, Min(1)] int attack = 20, block = 10;
        internal int Attack => attack;
        internal int Block => block;
        MonsterDbArena arena;
        MonsterMotion motion;
        float until;
        string notice;
        Color tint;
        MonsterTurnPlanner Slot => arena.Slots[0];

        void Awake() => MonsterDbArena.TryStart(this, view, player.transform, new[] { boss }, boss.Grade);

        public void Bind(MonsterDbArena owner)
        {
            arena = owner;
            motion = GetComponent<MonsterMotion>();
        }

        public void ResetView() { motion.Cancel(); until = 0; }
        public void TickView() { }

        internal string Status
        {
            get
            {
                var s = Slot;
                var row = s.Source.Record;
                string warning = s.HideIn switch
                {
                    0 => "행동 예고 숨김",
                    1 => "다음 턴 예고 숨김",
                    > 1 => $"{s.HideIn}턴 후 예고 숨김",
                    _ => $"사용 {s.ItemUses}/{row.specialValue}" +
                         (s.ItemUses == row.specialValue - 1 ? "  다음 사용 시 턴 종료" : "")
                };
                if (s.SelfPower > 0) warning += $"   강화 +{s.SelfPower}% ({s.PowerTurns}턴)";
                if (s.Reflect > 0) warning += $"   반사 {s.Reflect}% ({s.ReflectTurns}턴)";
                return warning;
            }
        }

        void Show(string message, Color color)
        {
            until = Time.time + .65f;
            notice = message;
            tint = color;
        }

        internal void Flash(int damage, int reflected)
        {
            bool active = Slot.Reflect > 0 && !boss.IsDead;
            Show($"-{damage}" + (active ? $"   ↩ -{reflected}" : ""), active ? Color.cyan : Color.yellow);
        }

        public void DrawView(float scale, Rect field)
        {
            if (Time.time >= until) return;
            float t = (until - Time.time) / .65f;
            Vector2 pos = field.center - Vector2.up * (1 - t) * 65;
            Color old = GUI.color;
            GUI.color = new Color(tint.r, tint.g, tint.b, t);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6;
                Vector2 p = pos + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (45 + 85 * (1 - t));
                GUI.DrawTexture(new Rect(p.x, p.y, 7, 7), Texture2D.whiteTexture);
            }
            GUI.Label(new Rect(pos.x - 135, pos.y - 24, 270, 48), notice,
                new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 28 });
            GUI.color = old;
        }

        public IEnumerator Animate(MonsterActionResolver.Step step, Func<int> impact)
        {
            bool issued = false;
            MonsterActionResolver.Step Next()
            {
                if (issued) return null;
                issued = true;
                return step;
            }
            return motion.Animate(Next, player, () => arena.Done, _ =>
            {
                int value = impact();
                Show(step.Strike ? $"-{value}" : $"{value}%", step.Strike ? Color.yellow : Color.cyan);
            });
        }
    }
}
#endif
