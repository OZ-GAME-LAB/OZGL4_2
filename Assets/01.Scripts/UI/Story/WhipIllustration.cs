using GameLab.Illustrations;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // A coming-soon card never gets focus. Give only its visible side portrait a live surface.
    public sealed partial class AdventureGate
    {
        void Start()
        {
            foreach (var card in travellers)
            {
                if (!card.comingSoon || card.live != null || !card.art ||
                    card.art.texture is not Texture2D painting || painting.name != "Whip07") continue;
                card.art.gameObject.AddComponent<WhipIllustration>().Bind(card, painting);
            }
        }
    }

    [DisallowMultipleComponent]
    sealed class WhipIllustration : MonoBehaviour
    {
        static readonly int Locked = Shader.PropertyToID("_Locked");
        AdventureGate.Portrait card;
        RawImage image;
        UiRoot root;
        Texture2D painting;
        Rect crop;
        LiveIllustration view;
        Material original, paper;
        double elapsed, nextFrame;

        internal void Bind(AdventureGate.Portrait portrait, Texture2D source)
        {
            card = portrait;
            image = portrait.art;
            root = GetComponentInParent<UiRoot>();
            painting = source;
            crop = image.uvRect;
        }

        void OnDisable() => Release();

        void Release()
        {
            if (image && view != null && image.texture == view.Surface)
            {
                image.texture = painting;
                image.uvRect = crop;
            }
            if (paper)
            {
                if (image && image.material == paper) image.material = original;
                Destroy(paper);
            }
            paper = original = null;
            view?.Dispose();
            view = null;
            elapsed = nextFrame = 0;
        }

        void LateUpdate()
        {
            if (!image || !image.isActiveAndEnabled || !card.comingSoon || card.live != null ||
                !root || root.reduceMotion || !card.visibility || card.visibility.alpha <= 0 ||
                image.canvasRenderer.cull || image.canvasRenderer.GetInheritedAlpha() <= 0)
            {
                if (view != null) Release();
                return;
            }
            try
            {
                if (view == null)
                {
                    if (image.texture != painting) return;
                    var brush = Resources.Load<Material>("GameLab/AdventurerArt/Whip");
                    var focus = Resources.Load<Shader>("GameLab/AdventurerArt/AdventurerFocus");
                    if (!brush || !focus || !focus.isSupported || !brush.shader || !brush.shader.isSupported ||
                        SystemInfo.graphicsShaderLevel < 40 || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf))
                    {
                        enabled = false;
                        return;
                    }
                    view = LiveIllustration.Open("Whip", brush, painting, crop, true);
                    paper = new Material(focus) { hideFlags = HideFlags.DontSave };
                    paper.SetFloat(Locked, 1);
                    image.texture = view.Frame(0, true, false);
                    image.uvRect = new Rect(0, 0, 1, 1);
                    nextFrame = 1d / 30;
                }
                if (image.material != paper)
                {
                    original = image.material == image.defaultMaterial ? null : image.material;
                    image.material = paper;
                }
                // Only the foreground modal advances. Keep the highlighted portrait's full frame rate.
                var front = root.NavigationScope;
                if (!front || !transform.IsChildOf(front)) return;
                elapsed += Mathf.Min(Time.unscaledDeltaTime, .125f);
                if (elapsed < nextFrame && view.Surface.IsCreated()) return;
                view.Frame(elapsed, true, false);
                nextFrame = (System.Math.Floor(elapsed * 30) + 1) / 30;
            }
            catch (System.Exception error)
            {
                Release();
                enabled = false;
                Debug.LogWarning($"채찍 모험가 원화를 표시합니다. {error.Message}", this);
            }
        }
    }
}
