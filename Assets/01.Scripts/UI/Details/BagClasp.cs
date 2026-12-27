using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;
using System.Linq;

namespace GameLab.UI.Details
{
    // Change the existing arrow mesh, not the joint. BagDeformation continues to own
    // the leather, the way it sways and the brass loop that sits around this sprite.
    sealed class ClaspDirection : BaseMeshEffect
    {
        float angle, highlight;
        internal void Set(float fold, float focus)
        {
            if (Mathf.Abs(angle - fold) < .001f && Mathf.Abs(highlight - focus) < .001f)
                return;
            angle = fold;
            highlight = focus;
            graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive())
                return;
            var p = graphic.rectTransform.rect.center;
            var rotation = Quaternion.Euler(0, 0, -180 * angle);
            var v = new UIVertex();
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref v, i);
                var at = (Vector2)v.position - p;
                v.position = (Vector3)p + rotation * (at * (1 + .135f * highlight) + Vector2.up * (highlight * .95f));
                mesh.SetUIVertex(v, i);
            }
        }
    }

    public sealed partial class UiDetails
    {
        void OpenClasp(TalkingBag bag)
        {
            var fold = bag.fold;
            var focus = Watch(fold);
            var arrow = bag.rig.GetComponentsInChildren<Image>(true).First(i => i.name == "fold-bag");
            var direction = arrow.gameObject.AddComponent<ClaspDirection>();
            float hot = 0;
            Listen(bag, first =>
            {
                if (Run.Guiding || !fold.isActiveAndEnabled)
                {
                    direction.Set(0, 0);
                    return;
                }

                float extent = 1 - Mathf.Clamp01(bag.body.rect.height / TalkingBag.FoldTravel);
                float aim = focus.Held ? -.62f : fold.IsInteractable() && focus.Hot ? 1 : 0;
                hot = Calm ? 0 : Mathf.MoveTowards(hot, aim, Time.unscaledDeltaTime * 9);
                direction.Set(Calm ? (bag.Folded ? 1 : 0) : Mathf.SmoothStep(0, 1, extent), hot);
            }, () =>
            {
                hot = 0;
                direction.Set(0, 0);
            });
        }
    }
}
