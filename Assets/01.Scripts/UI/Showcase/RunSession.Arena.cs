using Dungeon;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        ArenaBoard board;
        bool HasBoard => Root && Root.style && Root.style.arenaBoard;
        ArenaBoard Board => board ? board : board = Instantiate(Root.style.arenaBoard, Root.popupLayer, false);

        void OfferArenaPath()
        {
            if (Endless && arena && arena.CanEnter && HasBoard && arena.FightCount > 0)
                ChallengePaths.OfferArena(map.Data, map.Current);
        }

        void ShowInvitation()
        {
            var selected=routes.Selected;
            if (!arena || !arena.CanEnter || !HasBoard || !map.CanSelect(selected) || Root.CapturesGameInput) return;
            Board.Present(this, false, enter =>
            {
                if (!enter || routes.Selected!=selected || !arena.CanEnter || !map.CanSelect(selected)) return;
                routes.Travel();
            });
        }

        void StartChallenge()
        {
            if (!arena || !arena.CanEnter || !HasBoard || arena.FightCount==0)
            {
                // 유효하지 않은 외부 요청도 보상 없는 통과나 막다른 길을 만들지 않는다.
                map.Current.Type = NodeType.Fight;
                flow.ShowBattle(map.Current);
                return;
            }
            flow.ShowArenaStage();
            arena.PackForLoot = true;
            if (arena.StartArena()) return;
            arena.PackForLoot = false;
            map.Current.Type = NodeType.Fight;
            flow.ShowBattle(map.Current);
        }

        void Intermission()
        {
            if (map.Current?.Type != NodeType.Arena || !HasBoard) { arena.ContinueArena(); return; }
            StartCoroutine(OpenNextBout());
        }

        System.Collections.IEnumerator OpenNextBout()
        {
            // 빠른 전투에서 화면 전환이 끝나기 전에 승리해도 선택창을 놓치지 않는다.
            while (Root.IsBlocked && arena.Running) yield return null;
            if (!arena.Running || arena.State != ArenaRun.ArenaState.Intermission) yield break;
            ui.tooltip.Hide();
            Board.Present(this, true, advance =>
            {
                if (!arena.Running || arena.State != ArenaRun.ArenaState.Intermission) return;
                if (advance) arena.ContinueArena();
                else arena.Retreat();
            });
        }

        internal long ArenaThreads => journal?.Amount(ThreadSource.Arena) ?? 0;
        void ShowArenaSummary()
        {
            var prizes=arena.LastRewards?.Boxes;
            rewards=new Chest[prizes?.Count ?? 0];
            for (int i=0;i<rewards.Length;i++)
            {
                int grade=Mathf.Min(3,i+1);
                rewards[i]=new Chest { grade=grade, title=ChestTitle(grade),
                    gold=prizes[i].Gold, items=prizes[i].Drops.ToArray() };
            }
            paid=false;
            resolving=true;
            StartReward();
        }
    }
}
