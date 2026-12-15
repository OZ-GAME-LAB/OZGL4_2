#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Key = MonsterActionKey;
using Step = OZGL4.Monsters.MonsterActionResolver.Step;

namespace OZGL4.MonsterTest
{
    public sealed partial class MonsterTestArena : IMonsterArenaView
    {
        MonsterDbArena session;

        void IMonsterArenaView.Bind(MonsterDbArena arena)
        {
            session = arena;
            referenceOrthographicSize = battleCamera.orthographicSize;
            referenceViewport = battleCamera.rect;
            homes = monsters.Select(m => m.transform.localPosition).ToArray();
            states = monsters.Select(m => m.CreateState()).ToArray();
            CreateSelectionRing();
        }

        void IMonsterArenaView.ResetView()
        {
            ClearCharge();
            ResetStage();
        }

        void IMonsterArenaView.TickView()
        {
            if (preparedSupport >= 0 && (session.Done || !states[preparedSupport].IsAlive)) ClearCharge();
            UpdateStrike();
            UpdateHeal();
            UpdateManaSiphon();
            UpdateCharge();
            ShowSelection(session.Selected, !session.Done);
        }

        void IMonsterArenaView.DrawView(float scale, Rect field)
        {
            layoutHeight = Screen.height;
            layout = new HudLayout(field, scale);
            CreateStyles();
            DrawStage();
            DrawManaSiphon();
        }

        IEnumerator IMonsterArenaView.Animate(Step step, Func<int> impact)
        {
            var actor = states[Array.IndexOf(session.Slots, step.Actor)];
            Task task;
            if (step.Strike)
            {
                MonsterHit Apply()
                {
                    int block = session.Hero.Block;
                    int amount = impact();
                    return new MonsterHit(amount, block - session.Hero.Block);
                }
                task = AnimateAttack(actor, step.Actor.Released ? MonsterAction.HeavyAttack : MonsterAction.Attack,
                    Apply, CancellationToken.None);
            }
            else switch (step.Action.key)
            {
                case Key.Heal:
                    task = AnimateHeal(actor, states[step.Target], impact, CancellationToken.None);
                    break;
                case Key.ManaBurn:
                    task = AnimateManaBurn(actor, impact, CancellationToken.None);
                    break;
                case Key.ChargeHeavyAttack:
                    task = AnimateCharge(actor, impact, CancellationToken.None);
                    break;
                default:
                    impact();
                    yield return new WaitForSeconds(.24f);
                    yield break;
            }
            while (!task.IsCompleted) yield return null;
            task.GetAwaiter().GetResult();
        }
    }
}
#endif
