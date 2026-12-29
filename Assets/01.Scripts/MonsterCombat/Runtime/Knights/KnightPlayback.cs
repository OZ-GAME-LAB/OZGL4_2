using System;
using System.Collections;
using System.Linq;
using OZGL4.BattleCore;
using OZGL4.Monsters.Knights.Visual;
using UnityEngine;

namespace OZGL4.Monsters.Knights
{
    // 기존 전장 카메라와 슬롯에서 16차 포즈를 직접 샘플링한다.
    internal sealed class KnightPlayback : IDisposable
    {
        readonly ChaTierView view;
        readonly KnightRole[] roles;
        readonly KnightCombat combat;
        readonly KnightBattle fight;
        readonly bool[] active;
        readonly bool[] fallen;
        readonly int[] pose;
        readonly Coroutine[] reactions;
        readonly BattleDemo demo;
        int acting = -1;
        bool playing, disposed;
        int queuedFalls;
        Coroutine turn;
        float clock;
        internal bool Playing => playing || queuedFalls>0 || active.Any(a => a);
        internal int ContactFrame { get; private set; } = -1;

        internal KnightPlayback(ChaTierView view, BattleDemo demo, KnightCombat combat)
        {
            this.view = view;
            this.demo = demo;
            this.combat = combat;
            fight = combat.Fight;
            roles = demo.Stage.Spawned.Select(x=>x.Unit.GetComponent<KnightRole>()).ToArray();
            active = new bool[roles.Length];
            fallen = new bool[roles.Length];
            pose = new int[roles.Length];
            reactions = new Coroutine[roles.Length];
        }

        NativeActor Actor(int i)
        {
            var role = roles[i];
            if (role.Actor != null) return role.Actor;
            var root = role.transform;
            var at = root.position;
            at.y = view.GroundAt(at);
            root.position = at;
            var offset = Vector3.ProjectOnPlane(view.player.position - at, Vector3.up);
            if (offset.sqrMagnitude > .01f) root.rotation = Quaternion.LookRotation(offset);
            var actor = role.BindVisual(Camera.main, view.GroundAt);
            actor.destination = view.player;
            return actor;
        }

        internal void Tick()
        {
            if (disposed || !view.ground || !view.player) return;
            clock += Time.deltaTime;
            for (int i=0; i<roles.Length; i++)
            {
                if (active[i] || acting == i || !roles[i] || !roles[i].gameObject.activeInHierarchy) continue;
                var actor = Actor(i);
                var slot = fight.State(i);
                if (slot.Body) actor.Frame(slot.Charged ? 332 : 21-21*Mathf.Cos(clock*1.3f+i*.6f));
                else if (fallen[i] && slot.Form == Form.Soul) actor.SoulFrame(108+Mathf.RoundToInt(12*Mathf.Sin(clock*1.8f+i)),false,pose[i]);
            }
        }

        internal void OnEvent(Receipt e, Action<Action> atContact)
        {
            if (disposed || e.Actual < 0) return;
            int i = e.Actual;
            bool death = e.Kind == Signal.Death;
            bool remove = e.Kind == Signal.Removed;
            bool cover = e.Kind == Signal.BlockedFor;
            bool hit = e.Kind == Signal.Hit && e.Amount > 0;
            if (!death && !remove && !cover && !hit && e.Kind != Signal.Revived) return;
            if (cover)
            {
                BeginReaction(i, Cover(i));
                return;
            }
            bool last = death && fight.State(i).Form == Form.Out;
            bool lethal = hit && !fight.State(i).Body;
            if (lethal) return;
            void Show()
            {
                if (disposed || !roles[i] || !roles[i].gameObject.activeInHierarchy) return;
                if (death || remove || e.Kind == Signal.Revived)
                    BeginReaction(i, Soul(i, death, last, remove));
                else if (fight.State(i).Body)
                {
                    var actor = Actor(i);
                    actor.StartHit();
                    if (e.Requested >= 0 && e.Requested != i)
                        BeginReaction(i, CoverReturn(i));
                }
            }
            if (atContact == null) Show();
            else if (death || remove)
            {
                ++queuedFalls;
                atContact(() => { --queuedFalls; Show(); });
            }
            else atContact(Show);
        }

        void BeginReaction(int i, IEnumerator next)
        {
            if (reactions[i] != null) view.StopCoroutine(reactions[i]);
            active[i] = true;
            reactions[i] = view.StartCoroutine(ReactionSequence(i,next));
        }

        IEnumerator ReactionSequence(int i,IEnumerator next)
        {
            yield return next;
            reactions[i] = null;
            active[i] = false;
        }

        IEnumerator Cover(int i)
        {
            for (float f=230; f<290; f+=Time.deltaTime*60)
            {
                Actor(i).Frame(Mathf.Min(f,289));
                yield return null;
            }
            Actor(i).Frame(289);
        }

        IEnumerator CoverReturn(int i)
        {
            var actor = Actor(i);
            for (float f=290; f<420; f+=Time.deltaTime*60)
            {
                actor.Frame(f);
                yield return null;
            }
        }

        IEnumerator Soul(int i, bool death, bool last, bool remove)
        {
            var actor = Actor(i);
            actor.EndHit();
            actor.test=0;
            actor.trim=0;
            if (death) pose[i]=Mathf.RoundToInt(actor.frame);
            int start = death ? 18 : remove ? 117 : 169;
            int end = death ? last ? 82 : 88 : remove ? 173 : 249;
            for (float f=start; ; f+=Time.deltaTime*60)
            {
                actor.SoulFrame(Mathf.Min((int)f,end),remove,pose[i],last);
                if (f>=end) break;
                yield return null;
            }
            fallen[i]=death;
            if (last || remove)
            {
                roles[i].ReleaseVisual();
                roles[i].gameObject.SetActive(false);
            }
            else if (!death) actor.ClearSoul();
        }

        internal void PlayTurn(BattleController battle)
        {
            playing = true;
            turn = view.StartCoroutine(Play(battle));
        }

        IEnumerator Play(BattleController battle)
        {
            yield return null;
            while (!disposed && fight.Next() is { } step)
            {
                while (active.Any(x=>x)) yield return null;
                if (step.Move == Move.Order && step.Cancel.Length==0)
                {
                    acting=step.Owner;
                    Actor(acting).ReleaseHit();
                    for (float f=230;f<=420;f+=Time.deltaTime*60)
                    {
                        Actor(acting).Frame(f);
                        yield return null;
                    }
                    acting=-1;
                }
                var timing=KnightTiming.For(fight.Room,step);
                if (timing.End==0)
                {
                    if (!battle.PlayEnemyStep()) break;
                    continue;
                }
                acting=step.Actor;
                var actor=Actor(acting);
                actor.ReleaseHit();
                actor.trim=timing.Trim;
                int prev=timing.Start-1;
                bool attack=KnightBattle.Attacks(step);
                if (attack) view.StartKnightStrike(demo.Stage.GetUnit(acting));
                for (float f=timing.Start; ; f+=Time.deltaTime*KnightTiming.Fps)
                {
                    int current=Mathf.Min((int)f,timing.End);
                    bool land=timing.Crossed(prev,current);
                    if (land) current=timing.Contact;
                    if (!active[acting]) actor.Frame(current);
                    if (land)
                    {
                        ContactFrame=current;
                        if (!battle.PlayEnemyStep()) throw new InvalidOperationException("기사 타격 순서 오류");
                    }
                    prev=current;
                    yield return null;
                    if (current==timing.End || disposed) break;
                }
                actor.trim=0;
                acting=-1;
            }
            if (disposed) yield break;
            // 마지막 Next로 공용 전투 쪽 턴 커서도 닫는다.
            if (fight.Phase == Phase.Enemy && battle.PlayEnemyStep())
                throw new InvalidOperationException("남은 기사 행동");
            battle.FinishEnemyTurn();
            playing=false;
            turn=null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed=true;
            if (view && turn!=null) view.StopCoroutine(turn);
            for (int i=0;i<roles.Length;i++)
                if (view && reactions[i]!=null) view.StopCoroutine(reactions[i]);
            playing=false;
            Array.Clear(active,0,active.Length);
        }
    }
}
