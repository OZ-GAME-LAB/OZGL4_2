using System;
using Dungeon;
using OZGL4.Monsters;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        const int BernChance = 20;
        BernInvitation invitation;

        // 기사 지역을 정하는 편성표를 공유한다. 전투와 이정표의 경로 추첨에는 손대지 않는다.
        bool KnightRoad(MapNode node)
        {
            if (node == null || node.Type != NodeType.Random || node.Floor >= map.Data.FloorCount ||
                node.RoadEvent != 0 || !combat || !combat.TryGetComponent<BattleStageDirector>(out var stage))
                return false;
            var catalog = stage.catalog;
            return catalog && catalog.third && catalog.tierThreeStart > 0 && node.Floor >= catalog.tierThreeStart &&
                catalog.third.TryGetPrefab(21001, out var soldier) && soldier.TryGetComponent<KnightVeil>(out _);
        }

        internal static bool RollBern(MapData data, MapNode node)
        {
            foreach (var floor in data.Floors)
                foreach (var old in floor)
                    if (old.Visited && old.RoadEvent == (int)RoadKind.Bern) return false;
            if (RoadMap.StampTarget(data, node) != null) return false;
            int seed = unchecked(data.Seed * 397 ^ node.Floor * 1789 ^ node.Lane * 97 ^ 0x42e731);
            return new System.Random(seed).Next(100) < BernChance;
        }

        internal bool TryInviteBern(MapNode node, RoadKind choice)
        {
            if (choice != default && choice != RoadKind.Bern || !KnightRoad(node) ||
                choice == default && !RollBern(map.Data, node)) return false;
            if (!invitation)
            {
                var panel = Resources.Load<BernInvitation>("GameLab/Boss/BernInvitation");
                if (!panel || !panel.Ready)
                {
                    Debug.LogWarning("베른의 입장 화면을 불러오지 못해 기존 사건을 진행합니다.", this);
                    return false;
                }
                invitation = Instantiate(panel, Root.screens, false);
            }
            MonsterFormationSet.Member[] formation;
            try
            {
                var book = invitation.book;
                formation = book.Select(book.groups[0], DataManager.Instance);
                if (formation.Length != 1 || formation[0].record.id != BernPattern.Id ||
                    !formation[0].prefab.TryGetComponent<BernKnight>(out var knight) || !knight.sanctuary)
                    throw new InvalidOperationException("베른의 편성과 폐예배당 연결을 확인하세요.");
                // 회차 배율은 출전 사본에만 적용한다. 에셋과 테스트 전투는 원본을 유지한다.
                var source = formation[0];
                formation[0] = new MonsterFormationSet.Member
                {
                    prefab = source.prefab, record = RunMode.ForEncounter(source.record)
                };
            }
            catch (InvalidOperationException error)
            {
                Debug.LogWarning($"베른을 배치할 수 없어 기존 사건을 진행합니다. {error.Message}", this);
                return false;
            }

            finishRoom = map.CompleteCurrent;
            ui.Park();
            invitation.Present(Root, node.Floor, player.CurrentHp, player.MaxHp, PracticeRun, RoadSymbol(NodeType.Random), Decide);
            return true;

            void Decide(bool fight)
            {
                if (!this || node != map.Current || finishRoom == null || resolving || fighting) return;
                var leave = finishRoom;
                finishRoom = null;
                node.RoadEvent = (int)RoadKind.Bern;
                if (fight)
                {
                    // 승패와 방 완료는 현재 모험의 전투 흐름에 맡긴다.
                    rooms.StartRoadBattle(node, formation);
                    return;
                }

                // 거절하면 칸만 마친다. 미지의 길의 경험치나 전투 보상은 주지 않는다.
                leave();
                ui.Show("map");
            }
        }
    }
}
