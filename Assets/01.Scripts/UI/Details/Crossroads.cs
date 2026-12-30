using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI
{
    public sealed partial class RoadView
    {
        internal RoadEncounter ActiveEvent => e;
        internal RectTransform PayoutTable => gemPrizes;
        internal Offer[] StoneOffers => gemRewards;
        internal Image[] StoneSettings => gemFocus;
        internal Image[] KeptStones => gemChecks;
        internal TMP_Text AmountAtRisk => threadLoss;
        internal bool WaitingForChoice => !busy;
        internal bool EatingItem => chewing;
    }
}

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        static bool Pointed(Component target)
        {
            if (!target || !target.gameObject.activeInHierarchy)
                return false;
            if (EventSystem.current && EventSystem.current.currentSelectedGameObject == target.gameObject)
                return true;
            var mouse = Mouse.current;
            return mouse != null && RectTransformUtility.RectangleContainsScreenPoint(R(target), mouse.position.ReadValue(), target is Graphic g && g.canvas ? g.canvas.worldCamera : null);
        }

        // The sweep uses the sprite alpha, including the transparent edge and packed UVs.
        sealed class Polish
        {
            readonly Image source, copy;
            readonly Material mat;
            static readonly int Phase = Shader.PropertyToID("_Phase");
            internal Polish(UiDetails kit, Image source)
            {
                this.source = source;
                copy = kit.Icon(source.transform, "Edge light", source.sprite, 1, 1);
                copy.color = new Color32(255, 235, 184, 223);
                var rt = copy.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.sizeDelta = Vector2.zero;
                mat = new Material(kit.sheen);
                kit.materials.Add(mat);
                copy.material = mat;
                copy.enabled = false;
            }

            internal void Update(float phase)
            {
                bool lit = source.enabled && source.overrideSprite && phase > 0 && phase < 1;
                if (copy.enabled != lit)
                    copy.enabled = lit;
                if (!lit)
                    return;
                var sprite = source.overrideSprite;
                if (copy.sprite != sprite)
                    copy.sprite = sprite;
                copy.preserveAspect = source.preserveAspect;
                var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
                mat.SetVector("_Crop", new Vector4(uv.x, uv.y, uv.z - uv.x, uv.w - uv.y));
                mat.SetFloat(Phase, phase);
            }
        }

        void DecorateRoad(RoadView road)
        {
            bool original = road.lightShow.enabled;
            Listen(road, open =>
            {
                var e = road.ActiveEvent;
                if (e == null)
                    return;
                bool collected = road.collect.gameObject.activeSelf;
                bool local = e.kind switch
                {
                    RoadKind.Gems => true,
                    RoadKind.Well => !collected,
                    RoadKind.Thread => !collected || e.lost,
                    RoadKind.Meal => !collected || e.fed,
                    _ => false
                };
                road.lightShow.enabled = original && !local;
            }, () => road.lightShow.enabled = original);
            SetStones(road);
            SetPool(road);
            SetSpool(road);
            SetHearth(road);
            EtchGear(road);
            Bookmarks(road);
        }

        // Read the presented page. During a roll the next outcome is already in the model.
        static Transform Page(RoadView road, RoadKind kind) => road.pages[(int)kind - 1].transform;
        static void Tint(RoadShade light, Color tint)
        {
            light.start = tint;
            light.SetVerticesDirty();
        }

        static void Chain(Inlay m, Vector2 from, Vector2 to, float sag, float power, int links)
        {
            var bend = At(0, -sag * 1.33333f);
            var b = Vector2.Lerp(from, to, .33f) + bend;
            var c = Vector2.Lerp(from, to, .67f) + bend;
            m.Silk(from, b, c, to, Amber, power * .69f, 1.06f);
            for (int j = 1; j < links; j++)
            {
                var p = Along(from, b, c, to, j / (float)links);
                m.Bead(p.x, p.y, j % 4 == 0 ? 1.94f : 1.24f, Amber, power);
            }
        }

        readonly struct OriginalRect
        {
            readonly RectTransform rect;
            readonly Vector2 min, max, pivot, at, size;
            public OriginalRect(Component original)
            {
                rect = R(original);
                min = rect.anchorMin;
                max = rect.anchorMax;
                pivot = rect.pivot;
                at = rect.anchoredPosition;
                size = rect.sizeDelta;
            }

            public void Restore()
            {
                rect.anchorMin = min;
                rect.anchorMax = max;
                rect.pivot = pivot;
                rect.sizeDelta = size;
                rect.anchoredPosition = at;
            }
        }
    }
}
