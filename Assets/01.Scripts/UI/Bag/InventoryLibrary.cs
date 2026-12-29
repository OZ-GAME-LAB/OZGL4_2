using System;
using UnityEngine;

namespace GameLab.UI
{
    [Serializable]
    public sealed class ItemAppearance
    {
        public ItemData item;
        public Sprite sprite;
        [Tooltip("바닥에 놓인 모습. 비워 두면 정면 이미지를 사용합니다.")]
        public Sprite groundSprite;
        public Mesh model;
        public Material modelMaterial;
        [Tooltip("바닥에서 가장 긴 변의 길이입니다. 1920×1080 기준이며 0이면 종류별 기본값을 씁니다.")]
        [Min(0)] public float floorLength;
        [Range(0.3f,1.2f)] public float scale = 0.9f;
        [Tooltip("칸 기준 중심 이동. 오른쪽, 위쪽이 양수입니다.")]
        public Vector2 offset;
        [Tooltip("베기 동작의 손잡이와 날 끝. 정면 이미지 중심은 (0, 0), 오른쪽 위는 (0.5, 0.5)")]
        public Vector2 grip, edge;
        [Tooltip("도감과 상점에서만 적용하는 아이콘 배율입니다.")]
        [Range(.5f,1.1f)] public float catalogScale = 1f;
        public bool preview;
    }

    [CreateAssetMenu(menuName = "GameLab/UI/Inventory Library")]
    public sealed class InventoryLibrary : ScriptableObject
    {
        public ItemAppearance[] entries;
        public Sprite daggerFaces, diceFaces;
        public Mesh rubyDie, ivoryDie;
        [UnityEngine.Serialization.FormerlySerializedAs("bud")] public ItemAppearance iron;
        [UnityEngine.Serialization.FormerlySerializedAs("bloom")] public ItemAppearance oath;
        public ItemAppearance infinity;
        [Tooltip("밸브관의 아래쪽 갈래가 열린 모습입니다. 위쪽이 열린 모습은 아이템 목록의 그림을 씁니다.")]
        public ItemAppearance valveDown;
        // 밸브관의 아래쪽 갈래가 열렸을 때의 그림. 위쪽이 열렸거나 그림이 없으면 null
        ItemAppearance Turned(BagItem item) => item.ValveTurn!=0 && valveDown?.sprite ? valveDown : null;
        public ItemAppearance Find(BagItem item)=>item.Awakened && infinity?.item==item.Data ?
            infinity : Find(item.Data,item.Kills);
        public ItemAppearance Find(ItemData data,int kills)
        {
            if(kills>=Gauntlet.MaxKills && oath?.item==data)return oath;
            if(kills>=Gauntlet.IronKills && iron?.item==data)return iron;
            return Find(data);
        }
        public Sprite[] backgrounds;
        public Material[] enhancement;
        public Sprite neutral;
        public InventoryDropStage dropStage;

        public ItemAppearance Find(ItemData data)
        {
            if (!data || entries == null) return null;
            int id = data.Data.id;
            foreach (var entry in entries)
                if (entry?.item && (entry.item == data || entry.item.Data.id == id)) return entry;
            return null;
        }

        public Material Effect(int rank,bool reduceMotion) =>
            !reduceMotion && rank>0 && rank<=enhancement.Length ? enhancement[rank-1] : null;

        public BagEntry Present(BagItem item, bool reduceMotion)
        {
            // var a = Find(item) ?? new ItemAppearance { item = item.Data, sprite = item.Data.Icon };
            var a = Turned(item) ?? Find(item) ?? new ItemAppearance { item = item.Data, sprite = item.Data.Icon };
            var d = item.Record;
            var cells = new System.Collections.Generic.List<Vector2Int>();
            foreach (var p in item.OccupiedCells()) cells.Add(p-item.Position);
            return new BagEntry {
                diceLibrary = d.id == 11034 ? this : null,
                faces = d.id == 11018 ? daggerFaces : d.id == 11034 ? diceFaces : null,
                source = item, id = item.Uid.ToString(), title = d.displayName, cost = -1, position = item.Position,
                size = item.Size, cells = cells.Count == d.width*d.height ? null : cells.ToArray(),
                trim = neutral, icon = a?.sprite ? a.sprite : item.Data.Icon, appearance = a,
                tilt = -90 * item.QuarterTurns, rank = item.Enhancement,
                effect = Effect(item.Enhancement,reduceMotion)
            };
        }
    }
}
