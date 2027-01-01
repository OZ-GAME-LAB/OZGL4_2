using System;
using System.Collections;
using System.Linq;
using OZGL4.BattleCore;
using OZGL4.Monsters.Knights.Visual;
using UnityEngine;

namespace OZGL4.Monsters.Knights
{
    // 한 슬롯의 동작·소리·판정은 같은 기사 동작표를 따른다.
    internal sealed partial class KnightPlayback : IDisposable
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
            var terrain = view.ground.GetComponent<Terrain>();
            float level = view.ground.position.y;
            float Floor(Vector3 p) => level + terrain.SampleHeight(p);
            var actor = role.BindVisual(Camera.main, terrain ? Floor : null);
            actor.flatGround = !terrain;
            actor.destination = view.player;
            actor.reducedMotion = view.CombatAudio && view.CombatAudio.reduceMotion;
            return actor;
        }

        int movingGuard=-1, movingTo=-1;
        PlayerBattlePresenter striker;
        float readyAt, readyFrame;

        // 공격을 시작한 시점에는 시각적으로만 반응한다. 공격이 취소되면 엄호가 소모되지 않는다.
        internal void Anticipate(int slot, PlayerBattlePresenter source)
        {
            if (disposed || !source || !view.player || !view.ground || playing) return;
            int i=combat.Actual(slot);
            if (i<0 || active[i] || !roles[i] || !roles[slot]) return;
            if (i==slot)
            {
                if(combat.IsSoul(slot)) Actor(i).claimedAt=Time.time;
                return;
            }
            if (movingGuard==i && movingTo==slot && striker==source) return;
            var guard=Actor(i);
            guard.EndHit();
            guard.SetPose(KnightPose.Intercept,Actor(slot));
            movingGuard=i;
            movingTo=slot;
            striker=source;
            readyAt=Time.time;
            readyFrame=0;
        }

        void ClearGuard()
        {
            movingGuard=movingTo=-1;
            striker=null;
        }

        bool ShowGuard(int i,NativeActor guard)
        {
            if (i!=movingGuard) return false;
            float elapsed=Time.time-readyAt;
            if (elapsed>2.1f || !striker || playing || combat.Actual(movingTo)!=i)
            {
                ClearGuard();
                return false;
            }
            // 일부 동작은 준비 자세가 끝나기 전까지 이전 타격의 진행도를 반환한다.
            float limit=elapsed*view.ActionSpeed/.294f;
            float windup=Mathf.Max(Mathf.Min(.73f,elapsed/.409f),striker.SwingProgress*1.22f);
            readyFrame=Mathf.Max(readyFrame,Mathf.Min(1,Mathf.Min(limit,windup))*12);
            guard.Frame(readyFrame);
            return true;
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
                actor.reducedMotion = view.CombatAudio && view.CombatAudio.reduceMotion;
                // 이미 정해진 엄호와 치유만 표시한다. 방패가 움직이면 대상 문양은 걷힌다.
                bool aid = slot.Intent == Move.Cover || slot.Intent == Move.Heal10;
                actor.helped = aid && slot.Body && !slot.Spent && !slot.Stunned && slot.Cancel.Length == 0 &&
                    fight.Phase == Phase.Player && slot.Aim >= 0 && roles[slot.Aim] &&
                    roles[slot.Aim].gameObject.activeInHierarchy &&
                    fight.State(slot.Aim).Generation == slot.AimGeneration ? roles[slot.Aim].Actor : null;
                if (slot.Body)
                {
                    if (!ShowGuard(i,actor)) actor.AtRest(slot,clock+i*.33f);
                }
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
            bool hit = e.Kind == Signal.Hit && (e.Amount > 0 || e.Requested>=0 && e.Requested!=i);
            if (e.Kind==Signal.Stagger)
            {
                void Lower()
                {
                    if (!disposed && roles[i] && fight.State(i).Body && fight.State(i).Stunned)
                        Actor(i).LowerGuard();
                }
                if (atContact==null) Lower(); else atContact(Lower);
                return;
            }
            if (e.Kind==Signal.OrbBroken)
            {
                Actor(i).pendingBreak=true;
                void Break()
                {
                    if (disposed || !roles[i] || !fight.State(i).Body) return;
                    Actor(i).Shatter();
                    Sound(roles[i].Arsenal.fracture,.375f);
                }
                if (atContact==null) Break(); else atContact(Break);
                return;
            }
            if (e.Kind==Signal.Healing)
            {
                if (roles[i] && roles[i].gameObject.activeInHierarchy)
                    Actor(i).mending=Time.time;
                return;
            }
            if (!death && !remove && !cover && !hit && e.Kind != Signal.Revived) return;
            if (cover)
            {
                var guard=Actor(i);
                float at=movingGuard==i && movingTo==e.Requested ? readyFrame : 0;
                ClearGuard();
                guard.SetPose(KnightPose.Intercept,Actor(e.Requested));
                guard.Frame(at);
                BeginReaction(i, Cover(i,at));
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
                    if (e.Requested >= 0 && e.Requested != i && actor.UnderCover)
                    {
                        actor.parried=true;
                        actor.Frame(13);
                        if(e.Amount>0) actor.StartHit();
                        Sound(roles[i].Arsenal.stop,.405f);
                        BeginReaction(i, CoverReturn(i));
                    }
                    else if(e.Amount>0) actor.StartHit();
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

        IEnumerator Cover(int i,float start)
        {
            var actor = Actor(i);
            for (float f=start; f<start+150; f+=Time.deltaTime*60)
            {
                actor.Frame(Mathf.Min(f,13));
                // 아이템 투사체의 비행 시간이 달라도 실제 접촉 전에는 방패를 내리지 않는다.
                yield return null;
            }
        }

        IEnumerator CoverReturn(int i)
        {
            var actor = Actor(i);
            bool braced=true;
            for (float f=13; f<actor.take.End; f+=Time.deltaTime*60*GameLab.UI.BattlePace.After(view.ActionSpeed,(f-13)/60f))
            {
                if (braced && f>=21) { actor.EndHit(); braced=false; }
                actor.Frame(f);
                yield return null;
            }
            actor.Frame(actor.take.End);
        }

        IEnumerator Soul(int i, bool death, bool last, bool remove)
        {
            var actor = Actor(i);
            actor.EndHit();
            actor.RestoreGuard();
            actor.test=0;
            actor.trim=0;
            if (death)
            {
                // 엄호하다 쓰러진 기사의 혼은 원래 자리에서 다시 일어난다.
                if (actor.UnderCover) actor.Frame(13);
                pose[i]=Mathf.RoundToInt(actor.frame);
            }
            var kit=roles[i].Arsenal;
            if (death) Sound(kit.wane,.344f);
            else if (remove) Sound(kit.clang,.367f);
            else Sound(kit.drawSoul,.264f);
            int start = death ? 18 : remove ? 117 : 169;
            int end = death ? last ? 82 : 88 : remove ? 173 : 249;
            // 흩어질 때의 첫 반동과 부활 직전의 결합을 남겨 둔다.
            int contact = death ? 18 : remove ? 118 : 242;
            bool clasp=!death && !remove;
            // 장화와 흉갑이 먼저 맞물리고, 마지막 쇳소리는 긴 무기의 손잡이가 닿을 때 난다.
            bool boot=clasp && Time.timeScale*view.ActionSpeed<1.58f;
            bool cuirass=clasp && Time.timeScale*view.ActionSpeed<2.48f;
            for (float f=start; ; f+=60*view.MotionStep((contact-f)/60,Time.deltaTime))
            {
                actor.SoulFrame(Mathf.Min((int)f,end),remove,pose[i],last);
                if (boot && f>=195) {
                    Sound(kit.lightMail,.112f);
                    boot=false;
                }
                if (cuirass && f>=214) {
                    Sound(kit.hollowMail,.161f);
                    cuirass=false;
                }
                if (clasp && f>=contact-2)
                {
                    Sound(kit.catchSoul,.416f);
                    combat.PresentReassembly(i);
                    clasp=false;
                }
                if (f>=end) break;
                yield return null;
            }
            fallen[i]=death;
            if (last || remove)
            {
                roles[i].ReleaseVisual();
                roles[i].gameObject.SetActive(false);
            }
            else if (!death)
            {
                actor.ClearSoul();
                actor.AtRest(fight.State(i),clock+i*.33f);
            }
        }

        // 기존 기사의 연기 두 개를 전투 하나에서 공유한다. 베기와 영혼 연출은 가리지 않는다.
        GameObject smokeRoot;
        KnightShadow.Smoke trail, veil;

        void Fog(NativeActor actor)
        {
            float u=actor.smokeAge;
            if (u<=0 || u>=1)
            {
                if (smokeRoot && smokeRoot.activeSelf) smokeRoot.SetActive(false);
                return;
            }
            if (!smokeRoot)
            {
                var source=actor.veil;
                if (!source.smokeIn || !source.smokeOut) return;
                smokeRoot=new GameObject("Knight step");
                smokeRoot.transform.SetParent(view.transform,true);
                smokeRoot.SetActive(false);
                trail=new KnightShadow.Smoke(source.smokeOut,smokeRoot.transform,false);
                veil=new KnightShadow.Smoke(source.smokeIn,smokeRoot.transform,true);
            }
            if (!smokeRoot.activeSelf) smokeRoot.SetActive(true);
            var forward=actor.Face.forward;
            float t=actor.returning ? u*50 : 1+u*32;
            trail.Draw(actor.smokePoint,forward,!actor.returning,t,actor.smokeSize,actor.returning?.584f:.422f);
            var here=actor.room.spot;
            veil.Draw(here,forward,true,actor.returning?t:0,actor.smokeSize*.915f,.472f);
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
                var role=roles[step.Owner];
                var timing=KnightTiming.For(role.Arsenal,role.Spec,fight.State(step.Owner),step);
                if (timing.End==0)
                {
                    if (!battle.PlayEnemyStep()) break;
                    continue;
                }
                acting=step.Actor;
                var actor=Actor(acting);
                actor.ReleaseHit();
                if (step.Swing==1)
                    actor.SetPose(timing.Pose,step.Aim>=0?Actor(step.Aim):null);
                int prev=timing.Start-1;
                bool attack=KnightBattle.Attacks(step);
                if (attack) view.StartKnightStrike(demo.Stage.GetUnit(acting));
                for (float f=timing.Start; ; f=timing.Advance(f,Time.deltaTime,view.ActionSpeed))
                {
                    int current=Mathf.Min((int)f,timing.End);
                    bool land=timing.Crossed(prev,current);
                    if (land) current=timing.Contact;
                    if (!active[acting])
                    {
                        actor.Frame(land?current:Mathf.Min(f,timing.End));
                        Fog(actor);
                        Cues(actor,role.Arsenal,timing,step.Swing,prev,current);
                    }
                    if (land)
                    {
                        ContactFrame=current;
                        // 공용 피격 알림에 이번 한 타의 궤적만 건넨다. 회복과 완전 방어에는 쓰지 않는다.
                        int hp = fight.Health, block = fight.Block, manaLoss = fight.ManaLoss;
                        if (attack) ArmContact(actor, timing, step.Swing, hp);
                        try
                        {
                            if (!battle.PlayEnemyStep()) throw new InvalidOperationException("기사 타격 순서 오류");
                            if (attack && !disposed)
                            {
                                bool hurt=fight.Health<hp, guard=fight.Block<block;
                                // 피해를 전부 막아도 실제로 다음 턴 마나가 줄어든 경우에만 반짝인다.
                                actor.drained = fight.ManaLoss > manaLoss;
                                actor.Land(timing.Contact,hurt,guard);
                                if (actor.drained) Sound(role.Arsenal.drain,.237f);
                                if (hurt) Ring(role.Arsenal,timing.Pose,step.Swing,guard,actor.drained);
                                else if (guard) Sound(role.Arsenal.stop,.235f);
                            }
                        }
                        finally { impact = null; }
                    }
                    prev=current;
                    yield return null;
                    if (current==timing.End || disposed) break;
                }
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
            ClearGuard();
            disposed=true;
            trail?.Dispose();
            veil?.Dispose();
            if (smokeRoot) UnityEngine.Object.Destroy(smokeRoot);
            if (view && turn!=null) view.StopCoroutine(turn);
            for (int i=0;i<roles.Length;i++)
                if (view && reactions[i]!=null) view.StopCoroutine(reactions[i]);
            playing=false;
            Array.Clear(active,0,active.Length);
        }
    }
}
