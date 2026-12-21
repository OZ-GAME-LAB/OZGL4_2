using Dungeon;
using GameLab.UI;
using OZGL4.BattleCore;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Linq;

namespace GameLab.Editor
{
    // Play 중 타이틀에서만 실행. 지도와 편성을 그대로 사용하고 이전 층의 방 이벤트만 생략한다.
    public static class BossRehearsal
    {
        const string Menu = "GameLab/UI/보스 연출/";
        const string Tree = Menu + "트렌트 입장";
        const string Dragon = Menu + "흑룡 입장";
        const string Clear = Menu + "격파 확인용 일격";
        const string Lose = Menu + "보스 승리 확인";
        static RunSession active;
        static int expectedFight;
        static bool testingLoss;

        static RunSession Session()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isPaused ||
                SceneManager.GetActiveScene().name is not ("BuildScene" or "DEV_UIIntegration")) return null;
            return Object.FindFirstObjectByType<RunSession>();
        }

        [MenuItem(Tree,true),MenuItem(Dragon,true)]
        public static bool Ready()
        {
            var run = Session();
            return run && run.Route=="title" && run.rooms.isActiveAndEnabled && !run.ui.root.CapturesGameInput;
        }

        [MenuItem(Tree)] public static void Treant() => Enter(NodeType.MidBoss);
        [MenuItem(Dragon)] public static void BlackDragon() => Enter(NodeType.FinalBoss);

        static void Enter(NodeType type)
        {
            if (!Ready()) return;
            var run = Session();
            run.flow.NewGame();
            var map = run.map;
            map.Generate(0);
            var boss = map.Data.Floors.SelectMany(f=>f).First(n=>n.Type==type);
            run.rooms.enabled = false;
            try
            {
                while (!map.CanSelect(boss))
                {
                    if (map.Available.Count==0 || map.Available[0].Floor>=boss.Floor || !map.Select(map.Available[0]))
                        throw new System.InvalidOperationException("No path to boss");
                    map.CompleteCurrent();
                }
            }
            finally { run.rooms.enabled = true; }
            active = run;
            expectedFight = run.FightNumber+1;
            testingLoss = false;
            run.ui.Show("map");
            run.routes.Pick(boss);
            run.routes.Travel();
        }

        [MenuItem(Clear,true),MenuItem(Lose,true)]
        public static bool CanStrike() => !testingLoss && active && active == Session() && expectedFight==active.FightNumber && active.Route=="battle" &&
            !active.ui.root.CapturesGameInput && active.battlePanel.gameObject.activeInHierarchy &&
            active.combat.Battle?.Phase==BattlePhase.PlayerTurn;

        [MenuItem(Lose)]
        public static void TestLoss()
        {
            if (!CanStrike()) return;
            active.StartCoroutine(PlayUntilAttack(active, active.combat.Battle));
        }

        // 일부 보스는 첫 턴을 준비 동작으로 쓴다. 실제 공격이 나올 때까지 턴을 넘긴다.
        static System.Collections.IEnumerator PlayUntilAttack(RunSession run, BattleController battle)
        {
            testingLoss = true;
            try
            {
                var motion = run.combat.GetComponent<OZGL4.Monsters.MonsterMotion>();
                for (int i=0; i<8 && run.combat.Battle==battle && run.Route=="battle" &&
                    battle.Phase==BattlePhase.PlayerTurn; i++)
                {
                    var player = run.player;
                    player.TakeDamage(player.CurrentHp + player.CurrentBlock - 1);
                    run.combat.EndTurn();
                    if (battle.Finished) yield break;
                    yield return new WaitForSecondsRealtime(1.46f);
                    while (motion && motion.Busy && !battle.Finished) yield return null;
                }
            }
            finally { testingLoss = false; }
        }

        [MenuItem(Clear)]
        public static void Strike()
        {
            if (CanStrike())
                active.combat.Battle.UseItem(new BattleItemEffect(0, damage:100000),0,out _);
        }
    }
}
