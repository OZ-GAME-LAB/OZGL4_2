using GameLab.Tools.StageMapSlicer;
using OZGL4.BattleCore;
using UnityEngine;

namespace OZGL4.Monsters
{
    [DisallowMultipleComponent, RequireComponent(typeof(MonsterUnit), typeof(MonsterAppearance))]
    public sealed partial class BernKnight : MonoBehaviour
    {
        public StageLightingSettings sanctuary;
        internal GameLab.Scenery.BernChapel Chapel { get; set; }
        public MonsterUnit[] spirits;
        public GameObject[] weapons;
        public Transform shield, fire, chest;
        public Transform[] tips;
        public AnimationClip[] guards, strikes;
        public AnimationClip[] retreats = System.Array.Empty<AnimationClip>();
        public AnimationClip invocation, salute, kneel, walk;
        public AnimationClip sustain, command, gatherFire, kindle, ascend, sheathe;
        public Transform palm, shieldHand, throat;
        internal (string tag, string name) Sign { get; private set; }
#if UNITY_EDITOR
        internal BossMove Practice;
#endif
        internal int Turn { get; private set; }
        internal bool Awakened { get; private set; }
        internal bool Changing { get; private set; }
        internal float ShiftAge { get; private set; }
        internal BernArm Equipped { get; private set; }
        internal bool Gathering { get; private set; }
        internal BossTurn Order { get; private set; }
        internal MonsterUnit Spirit(BossAlly role) => spirits[(int)role.Weapon()];
        internal Transform Tip => tips[(int)Equipped];

        ChaTierView stage;
        BattleController battle;
        MonsterAppearance view;

        internal void Bind(ChaTierView owner, BattleController controller, MonsterAppearance model)
        {
            stage = owner;
            battle = controller;
            view = model;
            foreach (var clip in guards) view.AddPresentationClip(clip);
            foreach (var clip in strikes) view.AddPresentationClip(clip);
            if (retreats != null) foreach (var clip in retreats) view.AddPresentationClip(clip);
            view.AddPresentationClip(invocation);
            view.AddPresentationClip(salute);
            view.AddPresentationClip(kneel);
            view.AddPresentationClip(walk);
            view.AddPresentationClip(sustain);
            view.AddPresentationClip(command);
            view.AddPresentationClip(gatherFire);
            view.AddPresentationClip(kindle);
            view.AddPresentationClip(ascend);
            view.AddPresentationClip(sheathe);
            view.AddPresentationClip(vow);
            closeUp = null;
            Turn = 0;
            Awakened = controller.Encounter.IsSecondPhase(0);
            Listen();
            PrepareStance();
            Kindle();
            ShowOrder();
        }

        internal void Unbind()
        {
            Sign = default;
            if (view) view.HitGuard = null;
            closeUp = null;
            if (procession) procession.Finish();
            foley?.Silence();
            EndOath();
            Douse();
            ReleaseStance();
            stage = null;
            view = null;
            battle = null;
            Order = null;
        }

        void ShowOrder()
        {
            Order = battle.Encounter.Boss;
            Turn = Order.Round;
            Equipped = Order.Arm;
            Gathering = Order.Move == BossMove.Rally;
            view.HitGuard = Guard;
            MarkOrder();
        }
    }
}
