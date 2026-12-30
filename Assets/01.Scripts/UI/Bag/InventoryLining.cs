using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    [RequireComponent(typeof(Image)), DisallowMultipleComponent]
    public sealed class InventoryLining : BaseMeshEffect
    {
        int category;
        bool unavailable;

        internal void SetUnavailable(bool value)
        {
            if (unavailable == value) return;
            unavailable = value;
            graphic.SetVerticesDirty();
        }

        public static void Bind(Image frame, Sprite trim, ItemRecord item)
        {
            frame.sprite = trim;
            var lining = frame.GetComponent<InventoryLining>();
            int next = (int)item.category + 1;
            if (lining.category == next) return;
            lining.category = next;
            frame.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            // BagFootprint supplies cell coordinates for bent shapes. Rectangles use one ellipse.
            var rect = graphic.rectTransform.rect;
            var vertex = default(UIVertex);
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                if (vertex.uv0.z < 2)
                {
                    vertex.uv0.z = Mathf.InverseLerp(rect.yMin, rect.yMax, vertex.position.y);
                    vertex.uv0.w = Mathf.InverseLerp(rect.xMin, rect.xMax, vertex.position.x);
                }
                // Keep the sprite UVs and share a material. The first half of each category stores X.
                // The sign marks insufficient mana without changing the item's footprint or material.
                float packed = category + .5f * vertex.uv0.w;
                vertex.uv0.w = unavailable ? -packed : packed;
                mesh.SetUIVertex(vertex, i);
            }
        }
    }
}
