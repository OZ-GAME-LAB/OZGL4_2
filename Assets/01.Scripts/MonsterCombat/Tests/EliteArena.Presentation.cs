#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using Step = OZGL4.Monsters.MonsterActionResolver.Step;
using Key = MonsterActionKey;

namespace OZGL4.MonsterTest
{
    public sealed partial class EliteArena : IMonsterArenaView
    {
        MonsterDbArena session;

        void IMonsterArenaView.Bind(MonsterDbArena arena)
        {
            session = arena;
            PrepareBodies();
        }

        void IMonsterArenaView.ResetView()
        {
            popup = null;
            step = null;
            stolen = 0;
            for (int i = 0; i < units.Length; i++) units[i].transform.position = homes[i];
        }

        void IMonsterArenaView.TickView() => frameSeconds = Time.deltaTime;

        void IMonsterArenaView.DrawView(float factor, Rect viewport)
        {
            scale = factor;
            field = viewport;
            width = Screen.width / scale;
            height = Screen.height / scale;
            if (text == null)
            {
                font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" }, 18);
                text = new GUIStyle(GUI.skin.label) { font = font, padding = new RectOffset(), clipping = TextClipping.Clip };
            }
            DrawEffects();
            DrawPopup();
        }

        static EliteAction ToAnimation(Step ticket)
        {
            if (ticket.Strike) return ticket.Actor.Unit.Type == OZGL4.Monsters.MonsterType.Magic
                ? EliteAction.MagicAttack : EliteAction.PhysicalAttack;
            return ticket.Action.key switch
            {
                Key.StealGold => EliteAction.Steal,
                Key.AllyDamageUp => EliteAction.Buff,
                Key.DamageTakenUp => EliteAction.Curse,
                Key.Heal => EliteAction.Heal,
                Key.Taunt => EliteAction.Taunt,
                Key.ManaBurn => EliteAction.ManaBurn,
                Key.Defend => EliteAction.Guard,
                _ => throw new InvalidOperationException($"엘리트 연출 누락 {ticket.Action.key}")
            };
        }

        IEnumerator IMonsterArenaView.Animate(Step ticket, Func<int> impactAction)
        {
            var target = ticket.Target >= 0 ? units[ticket.Target] : null;
            var allies = ticket.Action.key == Key.AllyDamageUp
                ? units.Where(u => !u.IsDead && u != ticket.Actor.Unit).ToArray() : null;
            return AnimateStep(new EliteStep(ToAnimation(ticket), ticket.Actor.Unit, target,
                ticket.Action.value, impactAction, allies));
        }
    }
}
#endif
