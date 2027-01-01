using OZGL4.Monsters;
using UnityEngine;

namespace GameLab.Scenery
{
    // 일반 전투, 투기장, 에디터 미리보기에서 최종 선택한 지형을 따른다.
    [DisallowMultipleComponent, AddComponentMenu("")]
    public sealed class BattleSceneryBinding : MonoBehaviour
    {
        internal ChaTierView actors;
        internal (Dungeon.MapController route, GameLab.UI.BattleStageDirector director) map;
        Transform ground;
        GameObject scenery;

        void LateUpdate()
        {
            var next = actors ? actors.ground : null;
            if (ReferenceEquals(ground, next)) return;
            Clear();
            ground = next;
            if (!ground || !ground.TryGetComponent<Terrain>(out var terrain)) return;
            // 종족별 프리팹에는 원래의 소품과 지면까지 함께 저장되어 있다.
            var details = ground.GetComponentInParent<BattleSceneryDetails>();
            if (details)
            {
                details.Bind(map.director);
                return;
            }
            var data = terrain.terrainData;
            if (!data) return;
            var layout = Resources.Load<BattleSceneryLayout>(BattleScenerySettings.Folder + data.name);
            if (layout && layout.source == data) scenery = layout.Place(terrain);
        }

#if UNITY_EDITOR
        internal void RestoreOriginal()
        {
            enabled = false;
            Clear();
            Destroy(this);
        }
#endif

        void OnDestroy() => Clear();

        void Clear()
        {
            if (!scenery) return;
            scenery.SetActive(false);
            Destroy(scenery);
            scenery = null;
        }
    }
}
