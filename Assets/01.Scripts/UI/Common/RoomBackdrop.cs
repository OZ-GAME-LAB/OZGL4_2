using GameLab.Illustrations;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // Keep the sprite or RawImage on its original Graphic. Only the visible room owns a surface.
    [DisallowMultipleComponent]
    public sealed class RoomBackdrop : MonoBehaviour
    {
        const string Art = "GameLab/RoomArt/";
        static readonly int Source = Shader.PropertyToID("_Source");
        static readonly int Surface = Shader.PropertyToID("_Surface");

        // The layout desk and expansion desk share one painting, but have different moving parts.
        enum Placement { Painting, BagLayout, Invitation }
        [SerializeField] Placement placement;
        static readonly int Resolve = Shader.PropertyToID("_Resolve");
        static readonly int Veil = Shader.PropertyToID("_Veil");
        bool refreshInvitation, syncInvitation;

        Graphic image;
        UiRoot root;
        Texture observed;
        Material display, previous;
        LiveIllustration view;
        bool checkedSource;
        double elapsed;

        void OnEnable()
        {
            if (placement == Placement.Invitation) refreshInvitation = true;
            else image = GetComponent<Graphic>();
            root = GetComponentInParent<UiRoot>();
        }

        // The invitation is instantiated below Screens on the first encounter, then reused.
        // Wait until the hierarchy is complete. Search only when a child has changed.
        void OnTransformChildrenChanged()
        {
            if (placement == Placement.Invitation && !image) refreshInvitation = true;
        }

        void BindInvitation()
        {
            refreshInvitation = false;
            for (int i = transform.childCount - 1; i >= 0; --i)
            {
                var page = transform.GetChild(i);
                if (page.childCount == 0) continue;
                var chapel = page.Find("Vespers");
                if (!chapel || !chapel.TryGetComponent<RawImage>(out var art) ||
                    !art.texture || art.texture.name != "BernVigil") continue;
                image = art;
                return;
            }
        }

        // Keep the invitation's focus and exit fade under the control of the original page.
        void SyncInvitation()
        {
            if (!syncInvitation || !previous) return;
            display.SetFloat(Resolve, previous.GetFloat(Resolve));
            display.SetFloat(Veil, previous.GetFloat(Veil));
        }

        void OnDisable()
        {
            Release();
            observed = null;
            checkedSource = false;
        }

        void Release()
        {
            if (display)
            {
                if (image && image.material == display) image.material = previous;
                Destroy(display);
            }
            previous = display = null;
            syncInvitation = false;
            view?.Dispose();
            view = null;
            elapsed = 0;
        }

        void Open(Texture painting)
        {
            // The road shares its Graphic with LivingBackdrop. Leave every other encounter alone.
            if (!(painting is Texture2D) || SystemInfo.graphicsShaderLevel < 40 ||
                !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32)) return;
            var id = painting.name switch
            {
                "Zenith" => "Zenith",
                "observatory" => "Starlight",
                "LeatherWorkshop" => placement == Placement.BagLayout ? "Stitch" : "Leather",
                "atelier" => "Afterglow",
                "BernVigil" when placement == Placement.Invitation => "Vigil",
                "Workshop" => "Orrery",
                "Camp" => "Supper",
                "Tailor" => "Brocade",
                "Jeweller" => "Balance",
                _ => null
            };
            if (id == null) return;
            var brush = Resources.Load<Material>(Art + id);
            if (!brush || !brush.shader || !brush.shader.isSupported || brush.GetTexture(Source) != painting) return;
            bool invitation = id == "Vigil";
            var frame = Resources.Load<Material>(Art + (invitation ? "VigilFrame" : "Frame"));
            if (!frame || !frame.shader || !frame.shader.isSupported) return;
#if UNITY_EDITOR
            // Compile before replacing the still, even on the first visit with an empty shader cache.
            UnityEditor.ShaderUtil.CompilePass(brush, 0, false);
            UnityEditor.ShaderUtil.CompilePass(frame, 0, false);
            if (UnityEditor.ShaderUtil.ShaderHasError(brush.shader) ||
                UnityEditor.ShaderUtil.ShaderHasError(frame.shader)) return;
#endif
            bool light = SystemInfo.graphicsMemorySize is > 0 and <= 2048 ||
                         Application.targetFrameRate is > 0 and <= 30;
            view = LiveIllustration.Open(id, brush, painting, new Rect(0, 0, 1, 1), light);
            var first = view.Frame(0, true, false, true);
            display = new Material(frame) { hideFlags = HideFlags.DontSave };
            display.SetTexture(Surface, first);
            previous = image.material == image.defaultMaterial ? null : image.material;
            syncInvitation = invitation && previous && previous.HasProperty(Resolve) && previous.HasProperty(Veil);
            SyncInvitation();
            image.material = display;
        }

        void LateUpdate()
        {
            if (refreshInvitation) BindInvitation();
            if (!image)
            {
                if (view != null) Release();
                return;
            }
            bool visible = image.isActiveAndEnabled && image.canvas && image.canvas.isActiveAndEnabled &&
                           !image.canvasRenderer.cull && image.canvasRenderer.GetInheritedAlpha() > 0;
            var painting = visible && !(root && root.reduceMotion) ? image.mainTexture : null;
            if (painting != observed)
            {
                Release();
                observed = painting;
                checkedSource = false;
            }
            if (!painting) return;
            try
            {
                if (!checkedSource)
                {
                    checkedSource = true;
                    Open(painting);
                    return;
                }
                if (view == null) return;
                SyncInvitation();
                // 성장창이 모험가 선택창을 덮을 때는 앞쪽 하늘만 그린다.
                var front = root && root.HasModal ? root.NavigationScope : null;
                bool blocked = root && root.IsBlocked || front && !transform.IsChildOf(front);
                if (!blocked) elapsed += Time.captureDeltaTime > 0 ? Time.captureDeltaTime : Time.unscaledDeltaTime;
                view.Frame(elapsed, !blocked || !view.Surface.IsCreated(), false);
            }
            catch (System.Exception e)
            {
                Release();
                Debug.LogWarning($"배경 원화로 복귀 ({painting.name}) {e.Message}", this);
            }
        }
    }
}
